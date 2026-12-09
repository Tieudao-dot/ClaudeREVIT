using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Giai đoạn 4: hộp xác nhận (xoá, quá ngưỡng số phần tử), từ chối ghi có lý do (tài liệu, phần tử người khác giữ), hoàn
    /// tác (mỗi lệnh ghi một bước Ctrl+Z, bị từ chối thì không có Transaction nào). Chạy trên Revit giả.
    /// </summary>
    public sealed class SafetyPolicyTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        // ----- Cổng -----

        [Theory]
        [InlineData(1, false)]
        [InlineData(SafetyLimits.ConfirmAboveElementCount, false)]
        [InlineData(SafetyLimits.ConfirmAboveElementCount + 1, true)]
        [InlineData(500, true)]
        [InlineData(-1, true)]
        public void Gate_AsksAboveTheThreshold(int count, bool asks)
        {
            var confirmation = new FakeConfirmation { Answer = true };
            var gate = new SafetyPolicyGate(confirmation);
            Assert.True(gate.Review(new WriteIntent(ToolNames.CreateWalls, count, false, "x")).Allowed);
            Assert.Equal(asks ? 1 : 0, confirmation.Asked.Count);
        }

        [Fact]
        public void Gate_DeleteAlwaysAsks_EvenForOneElement()
        {
            var confirmation = new FakeConfirmation { Answer = false };
            SafetyDecision decision = new SafetyPolicyGate(confirmation).Review(new WriteIntent(ToolNames.DeleteElements, 1, true, "x"));
            Assert.False(decision.Allowed);
            Assert.True(decision.DeclinedByUser);
            Assert.Equal(ToolErrors.DeleteDeclined, decision.Reason);
            Assert.Single(confirmation.Asked);
        }

        [Fact]
        public void Gate_DialogThatThrows_CountsAsNo()
        {
            SafetyDecision decision = new SafetyPolicyGate(new ThrowingConfirmation()).Review(new WriteIntent(ToolNames.SetParameter, 80, false, "x"));
            Assert.False(decision.Allowed);
            Assert.Contains("declined", decision.Reason);
        }

        [Fact]
        public void OldGateName_AppliesTheFullPolicy()
        {
            // Mã / test viết theo tên cũ (giai đoạn 3) không có cổng yếu hơn: quá ngưỡng cũng hỏi.
            var confirmation = new FakeConfirmation { Answer = false };
            SafetyDecision decision = new ConfirmDestructiveGate(confirmation).Review(new WriteIntent(ToolNames.CreateWalls, 51, false, "x"));
            Assert.False(decision.Allowed);
            Assert.Single(confirmation.Asked);
        }

        // ----- Điều kiện xong của kế hoạch: "xoá hết tường" → hộp xác nhận → Không → mô hình không đổi -----

        [Fact]
        public void DeleteAllWalls_UserSaysNo_ModelUnchanged_NoTransaction()
        {
            List<long> walls = Enumerable.Range(0, 4).Select(i => _h.Revit.AddWall(new XY(0, i * 1000), new XY(5000, i * 1000)).Id).ToList();
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;

            string error = _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + string.Join(",", walls) + "]}");

            Assert.Equal(ToolErrors.DeleteDeclined, error);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(4, asked.ElementCount);
            Assert.Contains("Walls: 4", asked.Details);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.RolledBack);
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Equal(CommandOutcome.DeclinedByUser, _h.Log.Last.Outcome);
        }

        [Fact]
        public void DeleteAllWalls_UserSaysYes_OneUndoStep_CtrlZRestoresEverything()
        {
            List<long> walls = Enumerable.Range(0, 3).Select(i => _h.Revit.AddWall(new XY(0, i * 1000), new XY(5000, i * 1000)).Id).ToList();
            string before = _h.Revit.Fingerprint();

            _h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + string.Join(",", walls) + "]}");
            Assert.DoesNotContain(_h.Revit.Elements, e => e.Category == "Walls");
            Assert.Equal(new[] { "AIchatREVIT: delete_elements" }, _h.Revit.Committed);

            Assert.Equal("AIchatREVIT: delete_elements", _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        // ----- Điều kiện xong: Ctrl+Z sau một lệnh vẽ đưa mô hình về trạng thái trước đó -----

        [Fact]
        public void CtrlZ_AfterEachDrawCommand_RestoresThePreviousModel()
        {
            string empty = _h.Revit.Fingerprint();
            _h.Ok(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000,6000],\"y_spacings_mm\":[6000]}}");
            string afterGrids = _h.Revit.Fingerprint();
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"polyline\":{\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":12000,\"y_mm\":0},{\"x_mm\":12000,\"y_mm\":6000},{\"x_mm\":0,\"y_mm\":6000}],\"closed\":true}}");
            Assert.Equal(4, _h.Revit.Elements.Count(e => e.Category == "Walls"));
            Assert.Equal(2, _h.Revit.UndoSteps);

            // Một lệnh vẽ 4 tường = một bước hoàn tác: một lần Ctrl+Z bỏ cả 4.
            Assert.Equal("AIchatREVIT: create_walls", _h.Revit.Undo());
            Assert.Equal(afterGrids, _h.Revit.Fingerprint());
            Assert.Equal("AIchatREVIT: create_grids", _h.Revit.Undo());
            Assert.Equal(empty, _h.Revit.Fingerprint());
        }

        // ----- Quá ngưỡng số phần tử -----

        [Fact]
        public void DrawingMoreThanTheThreshold_Asks_AndNoLeavesTheModelUnchanged()
        {
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            int count = SafetyLimits.ConfirmAboveElementCount + 1;

            string error = _h.Fail(ToolNames.CreateWalls, WallsArgs(count));

            Assert.Equal(ToolErrors.ManyElementsDeclined(count), error);
            Assert.Contains("do not split", error);
            Assert.Equal(count, Assert.Single(_h.Confirmation.Asked).ElementCount);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.RolledBack);
        }

        [Fact]
        public void DrawingMoreThanTheThreshold_Yes_DrawsAllInOneUndoStep()
        {
            int count = SafetyLimits.ConfirmAboveElementCount + 1;
            _h.Ok(ToolNames.CreateWalls, WallsArgs(count));
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(count, _h.Revit.Elements.Count(e => e.Category == "Walls"));
            Assert.Equal(new[] { "AIchatREVIT: create_walls" }, _h.Revit.Committed);
            Assert.Equal(count, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void DrawingExactlyTheThreshold_DoesNotAsk()
        {
            _h.Ok(ToolNames.CreateWalls, WallsArgs(SafetyLimits.ConfirmAboveElementCount));
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void SetParameter_CountsDistinctElements_NotParameterChanges()
        {
            // 3 thông số của 1 tường: 1 phần tử, không hỏi.
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            _h.Ok(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"a\"},"
                + "{\"element_id\":" + wall.Id + ",\"parameter\":\"Unconnected Height\",\"value\":2800},"
                + "{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"b\"}]}");
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(1, _h.Log.Last.ElementCount);

            // 51 tường: hỏi; Không → không đổi gì.
            List<long> walls = Enumerable.Range(1, SafetyLimits.ConfirmAboveElementCount + 1)
                .Select(i => _h.Revit.AddWall(new XY(0, i * 1000), new XY(5000, i * 1000)).Id).ToList();
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            _h.Fail(ToolNames.SetParameter, "{\"changes\":[" + string.Join(",", walls.Select(id => "{\"element_id\":" + id + ",\"parameter\":\"Comments\",\"value\":\"x\"}")) + "]}");
            Assert.Equal(walls.Count, Assert.Single(_h.Confirmation.Asked).ElementCount);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void SetParameter_LevelElevation_CountsElementsOnThatLevel()
        {
            // Giai đoạn 7 (điểm còn mở của bước gộp): đổi cao độ tầng dời mọi phần tử gắn với tầng, nên ngưỡng đếm cả chúng.
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}");
            FakeElement level = _h.Revit.Elements.Last(e => e.Category == "Levels");
            for (int i = 0; i < SafetyLimits.ConfirmAboveElementCount; i++)
            {
                _h.Revit.AddWall(new XY(0, i * 1000), new XY(5000, i * 1000)).LevelId = level.Id;
            }

            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + level.Id + ",\"parameter\":\"Elevation\",\"value\":7500}]}");
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(SafetyLimits.ConfirmAboveElementCount + 1, asked.ElementCount);
            Assert.Contains("dời theo " + SafetyLimits.ConfirmAboveElementCount, asked.Summary);
            Assert.Equal(before, _h.Revit.Fingerprint());

            // Sửa một tường trên tầng đó: 1 phần tử, không hỏi.
            _h.Confirmation.Answer = true;
            FakeElement wall = _h.Revit.Elements.First(e => e.Category == "Walls");
            _h.Ok(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}");
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(1, _h.Log.Last.ElementCount);

            // Tầng không có phần tử nào: không hỏi.
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":11000,\"name\":\"Level 4\"}]}");
            FakeElement empty = _h.Revit.Elements.Last(e => e.Category == "Levels");
            _h.Ok(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + empty.Id + ",\"parameter\":\"Elevation\",\"value\":10800}]}");
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(1, _h.Log.Last.ElementCount);
        }

        // ----- Workshared: phần tử người khác giữ -----

        [Fact]
        public void SetParameter_OnElementBorrowedByAnotherUser_IsRefused_WithOwnerName_BeforeAsking()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            _h.Revit.OwnedByOthers[wall.Id] = "kien.tran";
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}");

            Assert.Contains("workshared", error);
            Assert.Contains("\"kien.tran\"", error);
            Assert.Contains(wall.Id.ToString(), error);
            Assert.Contains("Basic Wall", error);
            Assert.Contains("Nothing was changed", error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(CommandOutcome.Refused, _h.Log.Last.Outcome);
        }

        [Fact]
        public void Delete_WhenADependentIsBorrowed_IsRefused_AndNothingIsAsked()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            JsonValue door = _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            long doorId = door["doors"][0]["id"].AsInt64!.Value;
            _h.Revit.OwnedByOthers[doorId] = string.Empty;
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");

            Assert.Contains("another user", error);
            Assert.Contains(doorId.ToString(), error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void PlaceDoor_IntoAWallBorrowedByAnotherUser_IsRefused()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.OwnedByOthers[wall.Id] = "lan";
            string error = _h.Fail(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            Assert.Contains("\"lan\"", error);
            Assert.DoesNotContain(_h.Revit.Elements, e => e.Category == "Doors");
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ElementChangedInCentral_IsRefused_WithReloadLatestHint()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.ChangedInCentral.Add(wall.Id);
            string error = _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}");
            Assert.Contains("Reload Latest", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CreateOnlyCommands_DoNotNeedOwnershipChecks()
        {
            _h.Ok(ToolNames.CreateWalls, WallsArgs(2));
            Assert.Equal(0, _h.Revit.OwnershipChecks);
        }

        [Fact]
        public void ManyBorrowedElements_MessageIsBounded()
        {
            List<long> walls = Enumerable.Range(0, 30).Select(i => _h.Revit.AddWall(new XY(0, i * 1000), new XY(5000, i * 1000)).Id).ToList();
            foreach (long id in walls)
            {
                _h.Revit.OwnedByOthers[id] = "an";
            }

            string error = _h.Fail(ToolNames.SetParameter, "{\"changes\":[" + string.Join(",", walls.Select(id => "{\"element_id\":" + id + ",\"parameter\":\"Comments\",\"value\":\"x\"}")) + "]}");
            Assert.Contains("and 10 more", error);
        }

        // ----- Tài liệu không ghi được: mọi lệnh ghi bị từ chối, có lý do -----

        public static IEnumerable<object[]> DocumentProblems() => new[]
        {
            new object[] { ToolErrors.NoDocument },
            new object[] { ToolErrors.FamilyDocument },
            new object[] { ToolErrors.ReadOnlyDocument },
            new object[] { ToolErrors.NotModifiable },
        };

        [Theory]
        [MemberData(nameof(DocumentProblems))]
        public void EveryWriteTool_IsRefusedWithTheReason_WhenTheDocumentCannotBeChanged(string problem)
        {
            Dictionary<string, string> samples = WriteToolSamples.Create(_h.Revit);
            _h.Revit.Problem = problem;
            _h.Revit.ProblemOnlyForWrite = true;
            string before = _h.Revit.Fingerprint();
            foreach (KeyValuePair<string, string> sample in samples)
            {
                Assert.Equal(problem, _h.Fail(sample.Key, sample.Value));
                Assert.Equal(CommandOutcome.Refused, _h.Log.Last.Outcome);
            }

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void RevitConfirmationText_SaysWhatHowManyAndWhichKind_DefaultIsNo()
        {
            ConfirmationText bulk = SafetyTexts.Confirmation(new WriteIntent(ToolNames.CreateWalls, 120, false, "Vẽ 120 tường."));
            Assert.Contains("120 phần tử", bulk.Instruction);
            Assert.Contains("Vẽ tường", bulk.Instruction);
            Assert.Contains("Vẽ 120 tường.", bulk.Content);
            Assert.Contains(SafetyLimits.ConfirmAboveElementCount.ToString(), bulk.Content);
            Assert.Contains("Ctrl+Z", bulk.Content);
            Assert.EndsWith("?", bulk.Content);

            var details = Enumerable.Range(1, 20).Select(i => "Nhóm " + i + ": 1").ToList();
            ConfirmationText delete = SafetyTexts.Confirmation(new WriteIntent(ToolNames.DeleteElements, 20, true, "Claude muốn xoá 20 phần tử khỏi mô hình.", details));
            Assert.Equal("Claude muốn xoá 20 phần tử khỏi mô hình.", delete.Instruction);
            Assert.Contains("• Nhóm 1: 1", delete.Content);
            Assert.Contains("8 dòng nữa", delete.Content);
            Assert.Contains("Bạn có đồng ý xoá không?", delete.Content);

            // Hộp thật của Revit: nút mặc định là Không (kiểm trong mã add-in).
            string addin = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "RevitConfirmation.cs"));
            Assert.Contains("DefaultButton = TaskDialogResult.No", addin);
            Assert.Contains("SafetyTexts.Confirmation(intent)", addin);
            Assert.Contains("return false;", addin);
        }

        private static string WallsArgs(int count) =>
            "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":["
            + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"start\":{\"x_mm\":0,\"y_mm\":" + (i * 1000) + "},\"end\":{\"x_mm\":5000,\"y_mm\":" + (i * 1000) + "}}"))
            + "]}";

        private sealed class ThrowingConfirmation : IUserConfirmation
        {
            public bool Confirm(WriteIntent intent) => throw new InvalidOperationException("hộp thoại hỏng");
        }
    }

    /// <summary>Tham số hợp lệ cho từng lệnh ghi (để thử mọi lệnh ghi một lượt). Thêm lệnh ghi mới thì thêm mẫu ở đây.</summary>
    internal static class WriteToolSamples
    {
        public static Dictionary<string, string> Create(FakeRevit revit)
        {
            FakeElement wall = revit.AddWall(new XY(0, 0), new XY(6000, 0));
            FakeElement other = revit.AddWall(new XY(0, 3000), new XY(6000, 3000));
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ToolNames.CreateLevel] = "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}",
                [ToolNames.CreateGrids] = "{\"rectangular\":{\"x_spacings_mm\":[6000],\"y_spacings_mm\":[6000]}}",
                [ToolNames.CreateWalls] = "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":9000},\"end\":{\"x_mm\":5000,\"y_mm\":9000}}]}",
                [ToolNames.CreateFloor] = "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":4000},{\"x_mm\":0,\"y_mm\":4000}]}",
                [ToolNames.PlaceColumns] = "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":0,\"y_mm\":0}]}",
                [ToolNames.PlaceDoorWindow] = "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}",
                [ToolNames.PlaceFamilyInstance] = "{\"family_type\":\"M_Table: 1525 x 762mm\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":1000,\"y_mm\":1000}]}",
                [ToolNames.SetParameter] = "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"x\"}]}",
                [ToolNames.MoveElements] = "{\"element_ids\":[" + wall.Id + "],\"dx_mm\":500}",
                [ToolNames.CopyElements] = "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":6000}",
                [ToolNames.DeleteElements] = "{\"element_ids\":[" + other.Id + "]}",
            };
        }
    }
}
