using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>
    /// Bước test M1 (đợt nâng cấp 2, lượt A): thử phá bốn lệnh của M1 do agent test viết (agent chưa viết M1). Mỗi test nêu chỗ
    /// thử: số lạ trong bộ lọc, ký tự lạ trong tiền tố / hậu tố, số mới trùng nhau trong tập, phần tử người khác giữ nhưng không bị
    /// sửa, tường chủ của cửa sổ, cộng dồn qua nhiều lệnh M1 trong một lượt, phần tử trong group với lệnh đánh số.
    /// </summary>
    public sealed class M1KiemLaiTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeRevit Revit => _h.Revit;

        [Theory]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("-Infinity")]
        public void Find_ANumberThatIsNotFinite_IsRefused_NotMatchedAgainstEverything(string value)
        {
            // Mark dạng số so như số với greater_than / less_than; "NaN" từng làm mọi phần tử "lớn hơn" (so với NaN luôn ra 1).
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[0].Params["Mark"].Value = "5";
            doors[1].Params["Mark"].Value = "50";
            doors[2].Params["Mark"].Value = "500";

            string error = _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Mark\",\"op\":\"greater_than\",\"value\":\"" + value + "\"}]}");
            Assert.Contains("needs a number", error);

            // Chiều dài: chữ "NaN" cũng không phải số mm.
            List<FakeElement> windows = M1Scene.Windows(Revit, 2);
            string length = _h.Fail(BulkTools.FindElements, "{\"category\":\"window\",\"where\":[{\"parameter\":\"Sill Height\",\"op\":\"greater_than\",\"value\":\"" + value + "\"}]}");
            Assert.Contains("millimetres", length);
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void Find_AMarkThatReadsLikeInfinity_IsNotANumber()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            doors[0].Params["Mark"].Value = "Infinity";
            doors[1].Params["Mark"].Value = "NaN";
            JsonValue more = _h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Mark\",\"op\":\"greater_than\",\"value\":5}]}");
            JsonValue less = _h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Mark\",\"op\":\"less_than\",\"value\":5}]}");
            Assert.Equal(0, more["total"].AsInt64);
            Assert.Equal(0, less["total"].AsInt64);
        }

        [Fact]
        public void Find_AnElementWithoutTheParameter_MatchesNoCondition_NotEvenNotEquals()
        {
            // Quyết định tự chọn 13 của M1: phần tử không có thông số đó không khớp điều kiện nào (kể cả not_equals, is_empty).
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[0].Params["Fire Rating"] = new FakeParam(ParameterKind.Text, false, "60");
            doors[1].Params["Fire Rating"] = new FakeParam(ParameterKind.Text, false, "90");
            foreach (string op in new[] { "not_equals\",\"value\":\"60", "is_empty", "is_not_empty", "less_than\",\"value\":\"100" })
            {
                JsonValue result = _h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Fire Rating\",\"op\":\"" + op + "\"}]}");
                Assert.DoesNotContain(doors[2].Id, M1Scene.IdsOf(result));
            }
        }

        [Theory]
        [InlineData("\\u202E")] // đảo chiều chữ: "D01" hiện thành "10D"
        [InlineData("\\u200B")] // khoảng trắng vô hình
        [InlineData("\\u2028")]
        [InlineData("\\u0085")]
        [InlineData("\\t")]
        [InlineData("\\u0000")]
        public void Renumber_APrefixOrSuffixWithHiddenCharacters_IsRefused(string hidden)
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            string before = Revit.Fingerprint();
            Assert.Contains("must not contain", _h.Fail(NumberingTools.RenumberElements,
                "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\",\"prefix\":\"D" + hidden + "\"}"));
            Assert.Contains("must not contain", _h.Fail(NumberingTools.RenumberElements,
                "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\",\"suffix\":\"" + hidden + "x\"}"));
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void Renumber_UnusualButVisiblePrefix_IsKeptAsIs_AndTheQuestionIsOneLine()
        {
            // Ký tự lạ nhưng nhìn thấy được (dấu tiếng Việt, ngoặc, gạch chéo, dấu nháy) vẫn được: Mark là chữ tự do.
            List<FakeElement> doors = M1Scene.Doors(Revit, 60);
            _h.Confirmation.Answer = false;
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\",\"prefix\":\"Cửa \\\"Đ\\\"/[\",\"suffix\":\"]·T2\",\"digits\":2}");
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal("Đánh số lại 60 cửa đi: Cửa \"Đ\"/[01]·T2 … Cửa \"Đ\"/[60]·T2.", asked.Summary);
            Assert.DoesNotContain('\n', asked.Summary);

            _h.Confirmation.Answer = true;
            _h.NewTurn();
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors.Take(2)) + ",\"mode\":\"sequence\",\"prefix\":\"Cửa \\\"Đ\\\"/[\",\"suffix\":\"]\"}");
            Assert.Equal(new[] { "Cửa \"Đ\"/[1]", "Cửa \"Đ\"/[2]" }, doors.Take(2).Select(M1Scene.Mark));
        }

        [Fact]
        public void Renumber_ByRoom_NewNumbersThatCollideInsideTheSet_AreRefused()
        {
            // Phòng "1" có 27 cửa (1A … 1Z, 1AA) và phòng "1A" có 1 cửa (1AA): hai cửa cùng số mới. Hiếm, nhưng không được tạo số trùng.
            FakeElement one = Revit.Nc1AddRoom(1, new XY(0, 0), "Room", "1", placed: true);
            FakeElement oneA = Revit.Nc1AddRoom(1, new XY(50000, 0), "Room", "1A", placed: true);
            List<FakeElement> doors = M1Scene.Doors(Revit, 28);
            doors.Take(27).ToList().ForEach(d => M1Scene.InRoom(d, one));
            M1Scene.InRoom(doors[27], oneA);
            string before = Revit.Fingerprint();

            string error = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"by_room\"}");

            Assert.Contains("\"1AA\"", error);
            Assert.Contains("Nothing was changed", error);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void Renumber_ByRoom_RoomNumbersThatDifferOnlyInCase_DoNotCollide()
        {
            FakeElement lower = Revit.Nc1AddRoom(1, new XY(0, 0), "Room", "a1", placed: true);
            FakeElement upper = Revit.Nc1AddRoom(1, new XY(9000, 0), "Room", "A1", placed: true);
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            M1Scene.InRoom(doors[0], lower);
            M1Scene.InRoom(doors[1], upper);
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"by_room\"}");
            Assert.Equal(2, doors.Select(M1Scene.Mark).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void Renumber_ANumberHeldByAnUnplacedRoomOutsideTheSet_IsAConflict()
        {
            FakeElement a = Revit.Nc1AddRoom(1, new XY(0, 0), "Room", "x", placed: true);
            FakeElement b = Revit.Nc1AddRoom(1, new XY(5000, 0), "Room", "y", placed: true);
            FakeElement store = Revit.Nc1AddRoom(1, new XY(0, 0), "Kho", "2", placed: false);
            string error = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { a, b }) + "}");
            Assert.Contains("\"2\" (id " + store.Id + ")", error);
        }

        [Fact]
        public void Renumber_ThreeWayRotationInsideTheSet_IsFine()
        {
            // Đổi chéo A→B, B→C, C→A trong tập: không trùng gì ngoài tập, Đ7 không chặn; một bước hoàn tác.
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[0].Params["Mark"].Value = "D2";
            doors[1].Params["Mark"].Value = "D3";
            doors[2].Params["Mark"].Value = "D1";
            string before = Revit.Fingerprint();
            JsonValue result = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\",\"prefix\":\"D\"}");
            Assert.Equal(new[] { "D1", "D2", "D3" }, doors.Select(M1Scene.Mark));
            Assert.Equal(3, result["renumbered"].AsInt64);
            Assert.Equal(1, Revit.UndoSteps);
            Revit.Undo();
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void Renumber_AnOwnedDoorThatKeepsItsNumber_DoesNotBlockTheOthers()
        {
            // Chỉ phần tử thật sự đổi số mới cần quyền sửa (workshared); cửa giữ nguyên số không bị kiểm.
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[0].Params["Mark"].Value = "1";
            Revit.OwnedByOthers[doors[0].Id] = "lan";
            JsonValue result = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\"}");
            Assert.Equal(2, result["renumbered"].AsInt64);
            Assert.Equal(new[] { "1", "2", "3" }, doors.Select(M1Scene.Mark));
        }

        [Fact]
        public void Renumber_AGroupedDoor_RefusesTheWholeCommand()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[1].Extra[FakeRevit.M1GroupKey] = true;
            string before = Revit.Fingerprint();
            string error = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\"}");
            Assert.Contains("inside a Revit group", error);
            Assert.Contains(doors[1].Id.ToString(), error);
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void ChangeTypes_AnOwnedDoorAlreadyOfTheNewType_DoesNotBlockTheOthers()
        {
            TypeInfo d2 = M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[0].TypeId = d2.Id;
            doors[0].Name = d2.FullName;
            Revit.OwnedByOthers[doors[0].Id] = "lan";
            JsonValue result = _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");
            Assert.Equal(2, result["changed"].AsInt64);
            Assert.Equal(1, result["already_this_type"].AsInt64);
        }

        [Fact]
        public void SetParameters_TheHostWallOfAWindowOwnedByAnotherUser_RefusesEverything()
        {
            // Đổi bậu cửa sổ làm Revit sửa lỗ cắt trên tường chủ: tường người khác giữ thì không sửa gì.
            FakeElement wall = Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            List<FakeElement> windows = M1Scene.Windows(Revit, 2);
            windows.ForEach(w => w.HostId = wall.Id);
            Revit.OwnedByOthers[wall.Id] = "minh";
            string before = Revit.Fingerprint();
            Assert.Contains("minh", _h.Fail(BulkTools.SetParametersByFilter,
                "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":1000}]}"));
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ChangeTypes_OfWalls_ADoorOnTheWallOwnedByAnotherUser_Refuses_WithoutCountingTheDoor()
        {
            // Đổi loại tường làm Revit dựng lại cửa trên tường: cửa người khác giữ thì không đổi gì; cửa không tính vào số trong hộp hỏi.
            List<FakeElement> walls = Enumerable.Range(0, 2).Select(i => Revit.AddWall(new XY(0, i * 3000), new XY(6000, i * 3000))).ToList();
            FakeElement door = M1Scene.Doors(Revit, 1)[0];
            door.HostId = walls[0].Id;
            Revit.OwnedByOthers[door.Id] = "minh";
            string before = Revit.Fingerprint();

            Assert.Contains("minh", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(walls) + ",\"new_type\":\"Exterior - Brick\"}"));
            Assert.Equal(before, Revit.Fingerprint());

            Revit.OwnedByOthers.Clear();
            JsonValue result = _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(walls) + ",\"new_type\":\"Exterior - Brick\"}");
            Assert.Equal(2, result["changed"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void SetParameters_AGroupedElement_RefusesEverything()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 3);
            windows[2].Extra[FakeRevit.M1GroupKey] = true;
            string before = Revit.Fingerprint();
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"a\"}]}");
            Assert.Contains("inside a Revit group", error);
            Assert.Contains(windows[2].Id.ToString(), error);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void SetParameters_ABadValueOnTheLastElementOnly_ChangesNothing()
        {
            // Kiểm MỌI phần tử trước khi ghi: phần tử cuối thiếu thông số thì phần tử đầu cũng không bị sửa.
            List<FakeElement> windows = M1Scene.Windows(Revit, 3);
            windows[2].Params.Remove("Sill Height");
            string before = Revit.Fingerprint();
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":1000}]}");
            Assert.Contains(windows[2].Id.ToString(), error);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void SetParameters_AReadOnlyParameterOnOneOfSixty_IsRefusedBeforeAskingAndBeforeRevitWrites()
        {
            // Chỉ đọc phải bị chặn ở bước kiểm trước (nêu đúng phần tử), không phải để Revit ném lỗi rồi rollback, và không hỏi khách.
            List<FakeElement> windows = M1Scene.Windows(Revit, 60);
            windows[41].Params["Comments"] = new FakeParam(ParameterKind.Text, true, "x");
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"a\"}]}");
            Assert.Contains("read-only", error);
            Assert.Contains(windows[41].Id.ToString(), error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Empty(Revit.RolledBack);
            Assert.Empty(Revit.Committed);
        }

        [Theory]
        [InlineData("\"NaN\"")]
        [InlineData("\"900mm\"")]
        [InlineData("1e400")]
        [InlineData("true")]
        public void SetParameters_ALengthThatIsNotAFiniteNumberOfMillimetres_IsRefused(string value)
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 2);
            string before = Revit.Fingerprint();
            _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":" + value + "}]}");
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void SetParameters_NegativeAndHugeLengths_GoThroughTheSharedConversion()
        {
            // Số âm / rất lớn: M1 dùng chung ParameterConversion của set_parameter; không tự nới hay tự chặn thêm. Ghi lại cách
            // đang chạy để thay đổi sau này phải có chủ ý.
            List<FakeElement> windows = M1Scene.Windows(Revit, 1);
            McpToolResult negative = _h.Call(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":-300}]}");
            McpToolResult single = _h.Call(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + windows[0].Id + ",\"parameter\":\"Sill Height\",\"value\":-300}]}");
            Assert.Equal(single.IsError, negative.IsError);
        }

        [Fact]
        public void CumulativeTurn_ThirtyBySetParametersThenThirtyByRenumber_TheSecondIsAsked_NoAnswerLeavesNumbers()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 30);
            List<FakeElement> doors = M1Scene.Doors(Revit, 30, y: 5000);
            _h.Ok(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"a\"}]}");
            Assert.Empty(_h.Confirmation.Asked);

            _h.Confirmation.Answer = false;
            string before = Revit.Fingerprint();
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\"}");
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(before, Revit.Fingerprint());

            // find_elements (đọc) không cộng vào ngưỡng.
            _h.NewTurn();
            _h.Confirmation.Asked.Clear();
            for (int i = 0; i < 5; i++)
            {
                _h.Ok(BulkTools.FindElements, "{\"category\":\"door\"}");
            }

            _h.Confirmation.Answer = true;
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors.Take(40)) + ",\"mode\":\"sequence\"}");
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void EmptyListsAndLimits_AreRefusedByTheSchema_BeforeRevitIsTouched()
        {
            string[] calls =
            {
                "{\"element_ids\":[],\"new_type\":\"D2\"}",
                "{\"element_ids\":[1],\"new_type\":\"\"}",
            };
            foreach (string call in calls)
            {
                _h.Fail(BulkTools.ChangeTypes, call);
            }

            _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":[1],\"changes\":[]}");
            _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":[1],\"changes\":" + Changes(ToolLimits.MaxBulkParameterChanges + 1) + "}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + IdArray(ToolLimits.MaxRenumberElements + 1) + "}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[1],\"start\":-1}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[1],\"step\":0}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[1],\"digits\":" + (ToolLimits.MaxNumberingDigits + 1) + "}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[1],\"start\":1.5}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[1],\"prefix\":\"\"}");
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[1],\"prefix\":\"" + new string('P', ToolLimits.MaxNumberChars + 1) + "\"}");
            _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"where\":" + Conditions(ToolLimits.MaxFilterConditions + 1) + "}");
            _h.Fail(BulkTools.FindElements, "{\"category\":\"level\"}");
            _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Mark\",\"op\":\"matches\",\"value\":\"x\"}]}");
            Assert.Empty(Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void IdsThatAreNotElements_AreRefused_InEveryWriteCommand()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 1);
            FakeElement type = Revit.AddTypeElement("Doors", M1Scene.DoorTypeName);
            string[] tools = { BulkTools.ChangeTypes, BulkTools.SetParametersByFilter, NumberingTools.RenumberElements };
            string[] tails = { ",\"new_type\":\"D2\"}", ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"a\"}]}", ",\"mode\":\"sequence\"}" };
            for (int i = 0; i < tools.Length; i++)
            {
                Assert.Contains("do not exist", _h.Fail(tools[i], "{\"element_ids\":[" + doors[0].Id + ",987654321]" + tails[i]));
                Assert.Contains("more than once", _h.Fail(tools[i], "{\"element_ids\":[" + doors[0].Id + "," + doors[0].Id + "]" + tails[i]));
                Assert.Contains("types, not elements", _h.Fail(tools[i], "{\"element_ids\":[" + type.Id + "]" + tails[i]));
            }

            Assert.Empty(Revit.Committed);
        }

        private static string IdArray(int count) => "[" + string.Join(",", Enumerable.Range(1, count)) + "]";

        private static string Changes(int count) =>
            "[" + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"parameter\":\"P" + i + "\",\"value\":1}")) + "]";

        private static string Conditions(int count) =>
            "[" + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"parameter\":\"P" + i + "\",\"op\":\"is_empty\"}")) + "]";
    }
}
