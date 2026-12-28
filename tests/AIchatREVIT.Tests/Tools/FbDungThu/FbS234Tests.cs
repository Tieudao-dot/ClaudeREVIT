using System;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Tests.Tools.Lv1Rs;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>Lỗi dùng thử 26.12.6 trên Revit 2024: S2 (lớp sàn / trần), S3 (chép lên tầng), S4 (đếm phần tử phác thảo). Chạy trên Revit giả.</summary>
    public sealed class FbS234Tests : IDisposable
    {
        private const string Door = "0915 x 2134mm";

        private const string OneRoom = "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":[{\"name\":\"Khách\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":4000,\"h_mm\":3000}]}";

        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        // ----- S2 -----

        [Theory]
        [InlineData("floor", "Generic 150mm", false)]
        [InlineData("floor", "Generic 150mm", true)]
        [InlineData("ceiling", null, false)]
        [InlineData("ceiling", null, true)]
        public void CreateType_FloorAndCeiling_WithLayers_Works(string kind, string? basedOn, bool sourceHasNoStructure)
        {
            _h.Revit.SourceTypesHaveNoStructure = sourceHasNoStructure;
            TypeKind typeKind = kind == "floor" ? TypeKind.Floor : TypeKind.Ceiling;
            string source = basedOn ?? _h.Revit.Types.First(t => t.Kind == typeKind).FullName;
            string material = _h.Revit.Types.First(t => t.Kind == TypeKind.Material).TypeName;

            JsonValue result = _h.Ok("create_type", "{\"kind\":\"" + kind + "\",\"name\":\"ST 120\",\"based_on\":\"" + source
                + "\",\"layers\":[{\"material\":\"" + material + "\",\"thickness_mm\":120,\"function\":\"structure\"}]}");

            Assert.NotNull(result);
            Assert.Equal(new[] { "AIchatREVIT: create_type" }, _h.Revit.Committed);
        }

        [Theory]
        [InlineData(TypeKind.Floor, true, true, false)]
        [InlineData(TypeKind.Ceiling, true, true, false)]
        [InlineData(TypeKind.Floor, false, false, true)]
        [InlineData(TypeKind.Ceiling, false, false, true)]
        [InlineData(TypeKind.Wall, true, false, false)]
        [InlineData(TypeKind.Roof, true, false, false)]
        public void LayerStructurePlan_ChangesOnlyFloorAndCeiling(TypeKind kind, bool hasStructure, bool edit, bool noEndCap)
        {
            LayerStructurePlan plan = LayerStructurePlan.For(kind, hasStructure);
            Assert.Equal(edit, plan.EditSourceStructure);
            Assert.Equal(noEndCap, plan.NewStructureNeedsNoEndCap);
        }

        [Fact]
        public void RevitLayer_UsesTheLayerStructurePlan()
        {
            string code = Source("RevitWriter.Lv1L1.cs");
            Assert.Contains("LayerStructurePlan.For(", code);
            Assert.Contains(".SetLayers(layers)", code);
            Assert.Contains("EndCapCondition.NoEndCap", code);
        }

        // ----- S3 -----

        private FakeElement WallWithDoor(double x = 0)
        {
            FakeElement wall = _h.Revit.AddWall(new XY(x, 0), new XY(x + 6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"" + Door + "\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            return wall;
        }

        [Theory]
        [InlineData(0)]
        [InlineData(9000)]
        public void CopyToLevel_WallWithDoor_Works_AndTheDoorMovesWithIt(int dy)
        {
            FakeElement wall = WallWithDoor();
            FakeElement door = _h.Revit.Elements.Single(e => e.HostId == wall.Id);
            _h.Revit.Committed.Clear();

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\",\"dy_mm\":" + dy + "}");

            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(new[] { "AIchatREVIT: copy_elements" }, _h.Revit.Committed);
            FakeElement newWall = _h.Revit.Elements.Single(e => e.Category == "Walls" && e.Id != wall.Id);
            FakeElement newDoor = _h.Revit.Elements.Single(e => e.HostId == newWall.Id);
            Assert.Equal(2, newWall.LevelId);
            Assert.Equal(2, newDoor.LevelId);
            Assert.Equal(door.Z, newDoor.Z, 9);
            Assert.Equal(_h.Revit.Physical(door) + _h.Revit.Mm(4000), _h.Revit.Physical(newDoor), 9);
        }

        /// <summary>N1: Revit chép kèm cửa mà không trả id của cửa. Kết quả nêu cửa ở mục riêng, không lẫn vào id tường.</summary>
        [Theory]
        [InlineData("\"to_level\":\"Level 2\"", 1, "Level 2")]
        [InlineData("\"dy_mm\":9000,\"copies\":2", 2, "Level 1")]
        public void Copy_SaysWhichDoorsCameAlong_WhenRevitLeavesThemOut(string how, int copies, string level)
        {
            FakeElement wall = WallWithDoor();
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"" + Door + "\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":4500}]}");
            _h.Revit.CopyLeavesOutHostedIds = true;

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "]," + how + "}");

            Assert.Equal(copies, result["created"].AsInt64);
            Assert.Equal(copies, result["elements"].Count);
            JsonValue along = result["also_copied_with_them"];
            Assert.Equal(2 * copies, along["count"].AsInt64);
            JsonValue group = Assert.Single(along["groups"].Items);
            Assert.Equal("Doors", group["category"].AsString);
            Assert.Equal(level, group["level"].AsString);
            Assert.Equal(2 * copies, group["count"].AsInt64);
            Assert.Null(group["id"].AsInt64);
        }

        [Fact]
        public void Copy_WithNothingAttached_SaysNothingMore()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.CopyLeavesOutHostedIds = true;
            Assert.DoesNotContain("also_copied_with_them", _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":9000}").ToJson());
        }

        /// <summary>Mục báo thêm đọc sau khi đã ghi xong: đọc lỗi thì lệnh vẫn phải trả thành công, không thì trợ lý chép lần nữa.</summary>
        [Fact]
        public void Copy_StillSucceeds_WhenReadingWhatCameAlongFails()
        {
            FakeElement wall = WallWithDoor();
            _h.Revit.CopyLeavesOutHostedIds = true;
            _h.Revit.FailDescribeFrom = _h.Revit.Elements.Max(e => e.Id) + 1;
            _h.Revit.Committed.Clear();

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":9000}");

            Assert.Equal(1, result["created"].AsInt64);
            Assert.Equal(new[] { "AIchatREVIT: copy_elements" }, _h.Revit.Committed);
            Assert.Contains("could not be read", result["also_copied_with_them"]["note"].AsString);
        }

        /// <summary>N1 không được đổi nghĩa của "$bước.ids": bước sau áp cho tường chép ra thì không được đụng tới cửa đi kèm.</summary>
        [Fact]
        public void RunSteps_IdsOfACopyStep_AreOnlyTheRequestedCopies()
        {
            FakeElement wall = WallWithDoor();
            _h.Revit.CopyLeavesOutHostedIds = true;
            JsonValue result = _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(
                "{\"tool\":\"copy_elements\",\"as\":\"c\",\"args\":{\"element_ids\":[" + wall.Id + "],\"dy_mm\":9000}}",
                "{\"tool\":\"move_elements\",\"args\":{\"element_ids\":\"$c.ids\",\"dx_mm\":100}}"));

            FakeElement copy = _h.Revit.Elements.Single(e => e.Category == "Walls" && e.Id != wall.Id);
            FakeElement door = _h.Revit.Elements.Single(e => e.HostId == copy.Id);
            string step = result["steps"].Items.First()["ids"].ToJson();
            Assert.Contains(copy.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), step);
            Assert.DoesNotContain(door.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), step);
        }

        [Fact]
        public void LevelCopyPlan_CopiesStraightToTheTargetHeight_GroupedByLevelAndTop()
        {
            var sources = new[]
            {
                new LevelCopySource { Id = 1, BaseLevelId = 10, BaseElevation = 0, TopElevation = 4, TopOffset = 0 },
                new LevelCopySource { Id = 2, BaseLevelId = 10, BaseElevation = 0, TopElevation = 8, TopOffset = 0.5 },
                new LevelCopySource { Id = 3, BaseLevelId = 20, BaseElevation = 4 },
                new LevelCopySource { Id = 4, BaseLevelId = 10, BaseElevation = 0 },

                // Cửa trên tường 2 đi cùng tường 2, dù tầng của nó khai khác.
                new LevelCopySource { Id = 5, BaseLevelId = 20, BaseElevation = 4, HostId = 2 },

                // Cửa mà tường chủ không nằm trong danh sách: theo tầng của chính nó.
                new LevelCopySource { Id = 6, BaseLevelId = 20, BaseElevation = 4, HostId = 99 },
            };

            var groups = LevelCopyPlan.Groups(sources, 12);

            Assert.Equal(4, groups.Count);
            LevelCopyGroup second = groups.Single(g => g.Ids.Contains(2));
            Assert.Equal(new long[] { 2, 5 }, second.Ids.OrderBy(i => i));
            Assert.Equal(12, second.Rise);
            Assert.Equal(8, second.TopElevation);
            Assert.Equal(0.5, second.TopOffset);
            LevelCopyGroup upper = groups.Single(g => g.Ids.Contains(3));
            Assert.Equal(new long[] { 3, 6 }, upper.Ids.OrderBy(i => i));
            Assert.Equal(8, upper.Rise);
            Assert.Null(upper.TopElevation);
            Assert.Equal(new long[] { 1 }, groups.Single(g => g.Ids.Contains(1)).Ids);
            Assert.Equal(new long[] { 4 }, groups.Single(g => g.Ids.Contains(4)).Ids);
        }

        [Fact]
        public void LevelCopyPlan_Offset_KeepsTheSamePhysicalHeight()
        {
            // Revit dời bản chép lên 4 m bằng cách tăng độ lệch (tầng giữ nguyên) hoặc tự đổi tầng (độ lệch giữ nguyên): cùng một kết quả.
            Assert.Equal(0.3, LevelCopyPlan.Offset(0, 4.3, 4), 9);
            Assert.Equal(0.3, LevelCopyPlan.Offset(4, 0.3, 4), 9);
        }

        [Fact]
        public void RevitLayer_CopiesToTheLevelThroughThePlan()
        {
            string code = Source("RevitWriter.cs") + Source("RevitWriter.FbS3.cs");
            Assert.Contains("LevelCopyPlan.Groups(", code);
            Assert.Contains("group.Rise", code);
            Assert.DoesNotContain("new XYZ(step.X, step.Y, 0)", code);
        }

        // ----- S3, lấy thêm từ nhánh song song rvt/fb-dung-thu-12-loi -----

        [Fact]
        public void CopyToLevel_WhenRevitAlreadyRelevelsTheCopy_DoesNotAddTheHeightTwice()
        {
            _h.Revit.RevitRelevelsOnCopy = true;
            FakeElement wall = WallWithDoor();

            _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\"}");

            foreach (FakeElement copy in _h.Revit.Elements.Where(e => e.LevelId == 2 && (e.Category == "Walls" || e.Category == "Doors")))
            {
                Assert.Equal(_h.Revit.Mm(4000), _h.Revit.Physical(copy), 9);
            }

            Assert.Equal(2, _h.Revit.Elements.Count(e => e.LevelId == 2 && (e.Category == "Walls" || e.Category == "Doors")));
        }

        [Fact]
        public void CopyToLevel_AnElementRevitAlreadyAttached_NeedsNoOffsetParameter()
        {
            _h.Revit.RevitRelevelsOnCopy = true;
            _h.Revit.NoWritableOffset = true;
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));

            _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\"}");
        }

        [Fact]
        public void CopyToLevel_ACopyThatLosesItsHeight_RollsBackTheWholeCommand()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.IgnoresNewOffset = true;
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\"}");

            Assert.Contains("did not keep its height", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CopyToLevel_UnevenLevels_TheTopStaysOnALevel_AndTheHeightIsKept()
        {
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8400,\"name\":\"Level 3\"}]}");
            JsonValue walls = _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[6000,0]}]}");
            long wallId = walls["walls"][0]["id"].AsInt64!.Value;

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wallId + "],\"to_level\":\"Level 2\"}");

            FakeElement copy = _h.Revit.Find(result["elements"][0]["id"].AsInt64!.Value)!;
            Assert.Equal(_h.Revit.Levels.Single(l => l.Name == "Level 3").Id, copy.TopLevelId);
            Assert.Equal(_h.Revit.Mm(-400), (double)copy.Extra["lv1l1.topOffset"]!, 9); // đỉnh vẫn ở 8000
        }

        [Theory]
        [InlineData(3500, 7000, 7000, 2)] // có tầng đúng cao độ "giữ độ lệch": lấy tầng đó
        [InlineData(3500, 7400, 7400, 2)] // không có: tầng phía trên tầng đích gần đỉnh nhất
        [InlineData(3500, 6000, 9000, 3)] // không có: đo theo đỉnh thật (kể cả độ lệch)
        [InlineData(10500, 14000, 14000, null)] // tầng đích cao nhất: không có tầng nào phía trên
        public void LevelCopyPlan_TopLevelFor(double target, double sameOffset, double top, int? expected) =>
            Assert.Equal(expected, LevelCopyPlan.TopLevelFor(new double[] { 0, 3500, 7000, 10500 }, target, sameOffset, top, 1));

        [Fact]
        public void RevitLayer_ChecksTheHeightAfterAttaching()
        {
            string code = Source("RevitWriter.FbS3.cs");
            Assert.Contains("LevelCopyPlan.Moved(", code);
            Assert.Contains("LevelCopyPlan.HeightNotKept(", code);
            Assert.Contains("LevelCopyPlan.TopLevelFor(", code);
            Assert.Contains("LevelCopyPlan.AlreadyAttached(", code);
        }

        // ----- S8: Revit từ chối lúc xoá dù lần kiểm trước cho phép (lấy từ rvt/fb-dung-thu-12-loi) -----

        [Fact]
        public void Delete_RefusedByRevitDespiteTheCheck_GivesAClearError_AndChangesNothing()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.DeletionCheckMisses = true;
            wall.Extra[FakeRevit.FbUndeletableKey] = true;
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");

            Assert.Contains("Revit does not allow one or more of these elements to be deleted on their own", error);
            Assert.DoesNotContain("elementIds", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void RevitLayer_TurnsARefusedDeletionIntoAClearError()
        {
            string code = Source("RevitWriter.cs");
            int method = code.IndexOf("public int Delete(", StringComparison.Ordinal);
            string body = code.Substring(method, code.IndexOf("public void Move(", StringComparison.Ordinal) - method);
            Assert.Contains("catch (Autodesk.Revit.Exceptions.ArgumentException", body);
            Assert.Contains("ToolErrors.DeleteRefusedByRevit", body);
        }

        // ----- S4: luật hẹp -----

        [Fact]
        public void SketchMembers_OnlyCurvesAreSketchHelpers()
        {
            // Phòng thủ: nếu Sketch.GetAllElements() trả về thứ không phải đường (tường, sàn, cửa…), nó vẫn được đếm.
            Assert.False(PlanCount.IsSketchHelper(false, isCurve: false, belongsToASketch: true, isSketchLine: false));
            Assert.True(PlanCount.IsSketchHelper(false, isCurve: true, belongsToASketch: true, isSketchLine: false));
            Assert.False(PlanCount.IsSketchHelper(false, isCurve: true, belongsToASketch: false, isSketchLine: false));
        }

        // ----- S4 -----

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void RoomLayout_WithFloors_IsNotRolledBack(int rooms)
        {
            string list = string.Join(",", Enumerable.Range(0, rooms).Select(i => "{\"name\":\"P" + i + "\",\"x_mm\":" + (i * 4200) + ",\"y_mm\":0,\"w_mm\":4000,\"h_mm\":3000}"));

            _h.Ok("create_room_layout", "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":[" + list + "]}");

            Assert.Equal(rooms, _h.Revit.Elements.Count(e => e.Category == "Floors"));
            Assert.Equal(new[] { "AIchatREVIT: create_room_layout" }, _h.Revit.Committed);
        }

        [Fact]
        public void RunSteps_WithAFloorAndACeiling_IsNotRolledBack()
        {
            _h.Ok("run_steps", "{\"steps\":[{\"tool\":\"create_floor\",\"args\":{\"level\":\"Level 1\",\"boundary\":[[0,0],[4000,0],[4000,3000],[0,3000]]}},"
                + "{\"tool\":\"create_room_layout\",\"args\":" + OneRoom.Replace("\"x_mm\":0", "\"x_mm\":10000") + "}]}");

            Assert.Equal(2, _h.Revit.Elements.Count(e => e.Category == "Floors"));
        }

        [Fact]
        public void ExtraElements_StillRollBackTheWholeCommand_AndTheErrorSaysWhichKinds()
        {
            _h.Revit.ExtraElementsPerSketch = 1;
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail("create_room_layout", OneRoom);

            Assert.Contains("approved plan", error);
            Assert.Contains("rolled back", error);
            Assert.Contains("New elements by category:", error);
            Assert.Contains("Floors 1", error);
            Assert.Contains("Walls 4", error);
            Assert.Contains("(unknown category) 1", error);
            Assert.DoesNotContain("Khách", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Theory]
        [InlineData(true, false, false, true)]
        [InlineData(false, true, false, true)]
        [InlineData(false, false, true, true)]
        [InlineData(false, false, false, false)] // tường, sàn, cửa, phòng, đường phân phòng, đường mô hình khách vẽ: vẫn đếm
        public void SketchHelpers_AreOnlyTheSketchItsMembersAndSketchLines(bool sketch, bool member, bool sketchLine, bool helper) =>
            Assert.Equal(helper, PlanCount.IsSketchHelper(sketch, member || sketchLine, member, sketchLine));

        [Fact]
        public void RevitLayer_CountsWithTheSketchRule_AndTheLimitIsStillZero()
        {
            string code = Source("RevitBackend.Lv1At.cs");
            Assert.Contains("PlanCount.IsSketchHelper(", code);
            Assert.Contains("GetAllElements()", code);
            Assert.Contains("OST_SketchLines", code);
            Assert.Equal(0, SafetyLimits.PlanOvershootAllowed);
        }

        private static string Source(string file)
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "AIchatREVIT.sln")))
            {
                folder = folder.Parent;
            }

            string path = Path.Combine(folder!.FullName, "src", "AIchatREVIT.Tools", file);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
