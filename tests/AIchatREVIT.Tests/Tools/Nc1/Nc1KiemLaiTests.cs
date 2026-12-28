using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc1
{
    /// <summary>
    /// Bước test N1 (agent khác agent viết, 09/12/2026): thử lách giới hạn và các lỗi tìm được khi rà mã xoay, lật đối xứng, lỗ
    /// mở, phòng. Chi tiết ở <c>docs/ban-giao/nc1-test.md</c>.
    /// </summary>
    public sealed class Nc1KiemLaiTests : IDisposable
    {
        private const string Axis = ",\"axis\":{\"start\":{\"x_mm\":0,\"y_mm\":5000},\"end\":{\"x_mm\":1000,\"y_mm\":5000}}";

        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ----- workshared: phần tử phụ thuộc và phần tử chủ -----

        [Fact]
        public void Rotate_WallWhoseDoorIsOwnedByAnotherUser_IsRefusedBeforeAskingOrWriting()
        {
            (FakeElement wall, FakeElement door) = WallWithDoor();
            _h.Revit.OwnedByOthers[door.Id] = "lan";
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":30}");

            Assert.Contains("lan", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Theory]
        [InlineData(TransformTools.RotateElements, "\"angle_deg\":30,\"center\":{\"x_mm\":3000,\"y_mm\":0}")]
        [InlineData(TransformTools.MirrorElements, "\"keep_original\":false,\"axis\":{\"start\":{\"x_mm\":3000,\"y_mm\":-1000},\"end\":{\"x_mm\":3000,\"y_mm\":1000}}")]
        [InlineData(TransformTools.MirrorElements, "\"keep_original\":true,\"axis\":{\"start\":{\"x_mm\":3000,\"y_mm\":-1000},\"end\":{\"x_mm\":3000,\"y_mm\":1000}}")]
        public void DoorAlone_WhoseHostWallIsOwnedByAnotherUser_IsRefused_BecauseRevitChangesTheWallToo(string tool, string rest)
        {
            // Xoay / lật một cửa (không chọn tường) làm Revit sửa lỗ cắt trên tường chủ; lật giữ bản gốc đặt bản sao lên tường chủ.
            // Tường do người khác giữ thì Revit từ chối lúc ghi: lệnh phải báo trước, không hỏi khách, không ghi.
            (FakeElement wall, FakeElement door) = WallWithDoor();
            _h.Revit.OwnedByOthers[wall.Id] = "lan";
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(tool, "{\"element_ids\":[" + door.Id + "]," + rest + "}");

            Assert.Contains("lan", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void Rotate_AColumn_DoesNotAskForItsLevel_OnlyForHostObjects()
        {
            // Phần tử đặt theo tầng (cột) không có phần tử chủ là tường / sàn: tầng do người khác giữ không chặn lệnh.
            FakeElement column = _h.Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1, new XY(_h.Revit.Mm(1000), 0));
            _h.Revit.OwnedByOthers[1] = "lan";
            _h.Ok(TransformTools.RotateElements, "{\"element_ids\":[" + column.Id + "],\"angle_deg\":45}");
            Assert.Equal(new[] { "AIchatREVIT: rotate_elements" }, _h.Revit.Committed);
        }

        // ----- lật tại chỗ không được để lại bản sao -----

        [Fact]
        public void MirrorInPlace_WhenRevitCopiesInstead_RollsBackTheWholeCommand_ModelUnchanged()
        {
            FakeElement column = _h.Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1, new XY(_h.Revit.Mm(1000), 0));
            column.Extra["nc1.mirrorCopiesAnyway"] = true;
            string before = _h.Revit.Fingerprint();
            int count = _h.Revit.Elements.Count;

            string error = _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "],\"keep_original\":false" + Axis + "}");

            Assert.Contains("copies", error);
            Assert.Equal(count, _h.Revit.Elements.Count);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(new[] { "AIchatREVIT: mirror_elements" }, _h.Revit.RolledBack);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void MirrorInPlace_KeepsTheSameIds_AndCreatesNothing()
        {
            (FakeElement wall, FakeElement door) = WallWithDoor();
            int count = _h.Revit.Elements.Count;

            JsonValue result = _h.Ok(TransformTools.MirrorElements, "{\"element_ids\":[" + wall.Id + "],\"keep_original\":false" + Axis + "}");

            Assert.Equal(count, _h.Revit.Elements.Count);
            Assert.False(result.ContainsKey("new_ids"));
            Assert.Equal(1, result["mirrored_along"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);
            Assert.Equal(10000, _h.Revit.Nc1ToMm(door.Start.Y), 1);
            Assert.Equal(wall.Id, door.HostId);
        }

        // ----- phòng ở vùng hở (Đ7) -----

        [Fact]
        public void CreateRooms_RevitSilentlyMakesAnOpenRoom_TheCommandStillRollsBackEverything()
        {
            Box(0, 0, 4000, 4000);
            _h.Revit.Nc1SilentOpenRooms = true;
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(RoomTools.CreateRooms,
                "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":2000,\"y_mm\":2000}},{\"point\":{\"x_mm\":9000,\"y_mm\":9000}}]}");

            Assert.Contains("rooms[1].point", error);
            Assert.Contains("rolled back", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.DoesNotContain(_h.Revit.Elements, e => e.Category == FakeRevit.Nc1RoomCategory);
            Assert.Equal(new[] { "AIchatREVIT: create_rooms" }, _h.Revit.RolledBack);
        }

        // ----- con số khách gặp: đổi phải có chủ ý -----

        [Fact]
        public void CustomerFacingNumbers_MatchTheApprovalTable()
        {
            // Bảng "Con số chờ chủ dự án duyệt" của docs/ban-giao/nc1.md (số 1–5, 44 của kế hoạch). Đổi số nào thì sửa cả bảng và test.
            Assert.Equal(500, ToolLimits.MaxTransformIds);
            Assert.Equal(100, ToolLimits.MaxCutOpenings);
            Assert.Equal(50, ToolLimits.MinOpeningSizeMm);
            Assert.Equal(200, ToolLimits.MaxRooms);
            Assert.True(ToolDefaults.RotateAboutSelectionCenter);
            Assert.True(ToolDefaults.MirrorKeepOriginal);
        }

        // ----- cộng dồn trong lượt, nhiều lệnh dưới ngưỡng -----

        [Fact]
        public void MirrorCopies_AndOpenings_SplitIntoSmallCalls_AreCountedTogether_InOneTurn()
        {
            string ids = string.Join(",", Enumerable.Range(0, 30).Select(i => Column(i * 1000, 0).Id));
            _h.NewTurn();
            _h.Ok(TransformTools.MirrorElements, "{\"element_ids\":[" + ids + "]" + Axis + "}");
            Assert.Empty(_h.Confirmation.Asked);

            _h.Confirmation.Answer = false;
            string before = _h.Revit.Fingerprint();
            string holes = string.Join(",", Enumerable.Range(0, 21).Select(i =>
                "{\"kind\":\"shaft\",\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"boundary\":" + Square(100000 + (i * 3000), 0, 1000) + "}"));
            _h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[" + holes + "]}");

            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(21, asked.ElementCount);
            Assert.Equal(30, asked.EarlierInTurn);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        // ----- tham số biên -----

        [Fact]
        public void WallOpening_WithoutSill_StartsAtTheWallBase()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            JsonValue result = _h.Ok(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"wall\",\"wall_id\":" + wall.Id + ",\"offset_mm\":3000,\"width_mm\":1000,\"height_mm\":2000}]}");
            Assert.Equal(0, result["openings"][0]["sill_mm"].AsDouble);
            Assert.Equal(1000, result["openings"][0]["width_mm"].AsDouble);
        }

        [Fact]
        public void BoundaryValues_AreRefused_ModelUnchanged()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            FakeElement column = Column(1000, 1000);
            _h.Revit.Committed.Clear();
            string before = _h.Revit.Fingerprint();
            string w = "{\"openings\":[{\"kind\":\"wall\",\"wall_id\":" + wall.Id;

            Assert.Contains("Invalid arguments", _h.Fail(OpeningTools.CreateOpenings, w + ",\"offset_mm\":-1,\"width_mm\":1000,\"height_mm\":2000}]}"));
            Assert.Contains("Invalid arguments", _h.Fail(OpeningTools.CreateOpenings, w + ",\"offset_mm\":3000,\"width_mm\":-1000,\"height_mm\":2000}]}"));
            Assert.Contains("Invalid arguments", _h.Fail(OpeningTools.CreateOpenings, w + ",\"offset_mm\":3000,\"width_mm\":1000,\"height_mm\":1e300}]}"));
            Assert.Contains("Invalid arguments", _h.Fail(OpeningTools.CreateOpenings, w + ",\"offset_mm\":3000,\"width_mm\":1000,\"height_mm\":2000,\"sill_mm\":-5}]}"));
            Assert.Contains("6000 mm long", _h.Fail(OpeningTools.CreateOpenings, w + ",\"offset_mm\":5800,\"width_mm\":1000,\"height_mm\":2000}]}"));
            Assert.Contains("at least 50", _h.Fail(OpeningTools.CreateOpenings, w + ",\"offset_mm\":3000,\"width_mm\":2,\"height_mm\":2}]}"));
            Assert.Contains("must be above", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"shaft\",\"base_level\":\"Level 2\",\"top_level\":\"Level 2\",\"boundary\":" + Square(0, 0, 2000) + "}]}"));
            Assert.Contains("does not exist", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"floor\",\"host_id\":999999,\"boundary\":" + Square(0, 0, 2000) + "}]}"));
            Assert.Contains("not a floor", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"floor\",\"host_id\":" + column.Id + ",\"boundary\":" + Square(0, 0, 2000) + "}]}"));
            Assert.Contains("not a wall", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"wall\",\"wall_id\":" + column.Id + ",\"offset_mm\":10,\"width_mm\":100,\"height_mm\":100}]}"));
            Assert.Contains("Invalid arguments", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + column.Id + "],\"angle_deg\":-361}"));
            Assert.Contains("Invalid arguments", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + column.Id + "],\"angle_deg\":\"NaN\"}"));
            Assert.Contains("leaves every element where it is", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + column.Id + "],\"angle_deg\":-360}"));
            Assert.Contains("Invalid arguments", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[],\"angle_deg\":45}"));
            Assert.Contains("Invalid arguments", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + column.Id + "],\"angle_deg\":45,\"center\":{\"x_mm\":1e30,\"y_mm\":0}}"));
            Assert.Contains("Invalid arguments", _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "]" + Axis + ",\"keep_original\":\"no\"}"));
            Assert.Contains("Invalid arguments", _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":1,\"y_mm\":1},\"name\":\"a\\u0007b\"}]}"));
            Assert.Contains("Level 9", _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 9\",\"rooms\":[{\"point\":{\"x_mm\":1,\"y_mm\":1}}]}"));
            Assert.Contains("Level 9", _h.Fail(RoomTools.ListRooms, "{\"level\":\"Level 9\"}"));
            Assert.Contains("Invalid arguments", _h.Fail(RoomTools.ListRooms, "{\"limit\":0}"));
            Assert.Contains("Invalid arguments", _h.Fail(RoomTools.ListRooms, "{\"offset\":-1}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ListRooms_OffsetPastTheEnd_ReturnsNoRows_AndNoNextPageNote()
        {
            Box(0, 0, 4000, 4000);
            _h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":2000,\"y_mm\":2000}}]}");
            JsonValue result = _h.Ok(RoomTools.ListRooms, "{\"offset\":50}");
            Assert.Equal(1, result["total"].AsInt64);
            Assert.Equal(0, result["returned"].AsInt64);
            Assert.False(result.ContainsKey("note"));
            Assert.Equal(16, _h.Ok(RoomTools.ListRooms, "{}")["rooms"][0]["area_m2"].AsDouble);
        }

        // ----- phần tử dựng sẵn -----

        private (FakeElement Wall, FakeElement Door) WallWithDoor()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            _h.Revit.Committed.Clear();
            _h.Confirmation.Asked.Clear();
            _h.NewTurn();
            return (wall, _h.Revit.Elements.Single(e => e.Category == "Doors" && e.HostId == wall.Id));
        }

        private FakeElement Column(double xMm, double yMm)
        {
            FakeElement column = _h.Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1,
                new XY(_h.Revit.Mm(xMm), _h.Revit.Mm(yMm)));
            column.TopLevelId = 2;
            return column;
        }

        private void Box(double x0, double y0, double x1, double y1)
        {
            _h.Revit.AddWall(new XY(x0, y0), new XY(x1, y0));
            _h.Revit.AddWall(new XY(x1, y0), new XY(x1, y1));
            _h.Revit.AddWall(new XY(x1, y1), new XY(x0, y1));
            _h.Revit.AddWall(new XY(x0, y1), new XY(x0, y0));
        }

        private static string Square(double x, double y, double size) =>
            "[{\"x_mm\":" + x + ",\"y_mm\":" + y + "},{\"x_mm\":" + (x + size) + ",\"y_mm\":" + y + "},{\"x_mm\":" + (x + size) + ",\"y_mm\":" + (y + size)
            + "},{\"x_mm\":" + x + ",\"y_mm\":" + (y + size) + "}]";
    }
}
