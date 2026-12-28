using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M4
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: <c>create_room_separation_lines</c> trên Revit giả. Phòng giả (N1) tính vùng kín theo đường tim tường
    /// và đường phân phòng, như Revit tự tính lại biên phòng.
    /// </summary>
    public sealed class M4RoomSeparationTests
    {
        /// <summary>Tường bao 8000 × 5000 trên Level 1.</summary>
        internal const string Box = "{\"level\":\"Level 1\",\"segments\":["
            + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":8000,\"y_mm\":0}},{\"start\":{\"x_mm\":8000,\"y_mm\":0},\"end\":{\"x_mm\":8000,\"y_mm\":5000}},"
            + "{\"start\":{\"x_mm\":8000,\"y_mm\":5000},\"end\":{\"x_mm\":0,\"y_mm\":5000}},{\"start\":{\"x_mm\":0,\"y_mm\":5000},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}";

        [Fact]
        public void SplittingARoom_ReportsTheSmallerRoom_AndTheNewAreaWithoutARoom()
        {
            using (var h = new ToolHarness())
            {
                FakeElement plan = h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                h.Ok(ToolNames.CreateWalls, Box);
                JsonValue room = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":2000,\"y_mm\":2500},\"name\":\"Khách\"}]}")["rooms"][0];
                Assert.Equal(40, room["area_m2"].AsDouble);
                string before = h.Revit.Fingerprint();

                JsonValue result = h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[5000,0],[5000,5000]]]}");
                Assert.Equal(1, result["created"].AsInt64);
                Assert.Equal("Level 1", result["view"].AsString);
                JsonValue line = Assert.Single(result["lines"].Items);
                Assert.Equal(5000, line["length_mm"].AsDouble);
                Assert.Equal(5000, line["start"]["x_mm"].AsDouble);

                JsonValue changed = Assert.Single(result["rooms_changed"].Items);
                Assert.Equal(room["id"].AsInt64, changed["id"].AsInt64);
                Assert.Equal("Khách", changed["name"].AsString);
                Assert.Equal(40, changed["area_before_m2"].AsDouble);
                Assert.Equal(25, changed["area_after_m2"].AsDouble);
                Assert.True(changed["note"].IsMissing);

                JsonValue open = Assert.Single(result["new_areas_without_room"].Items);
                Assert.Equal(15, open["area_m2"].AsDouble);
                Assert.InRange(open["point"]["x_mm"].AsDouble!.Value, 5000, 8000);
                Assert.InRange(open["point"]["y_mm"].AsDouble!.Value, 0, 5000);

                // 1 đường + 1 mặt phẳng vẽ; đường nằm trên mặt bằng Level 1.
                Assert.Equal(2, h.Log.Last.ElementCount);
                FakeElement separation = Assert.Single(h.Revit.ElementsOf(FakeRevit.M4RoomSeparationCategory));
                Assert.Equal(plan.Id, separation.Extra["m4.view"]);
                Assert.Single(h.Revit.ElementsOf("Sketch Planes"));
                Assert.Contains("AIchatREVIT: create_room_separation_lines", result["undo"].AsString);

                // Điểm trả về dùng được ngay cho create_rooms.
                h.NewTurn();
                JsonValue kitchen = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":" + open["point"].ToJson() + ",\"name\":\"Bếp\"}]}")["rooms"][0];
                Assert.Equal(15, kitchen["area_m2"].AsDouble);

                h.Revit.Undo();
                Assert.Equal(ToolNames.TransactionName(RoomSeparationTools.CreateRoomSeparationLines), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void ClosingAnOpenCorner_ReportsANewArea_AndNoRoomChange()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);

                // Chữ U hở phía trên: đường phân phòng khép lại thành vùng 4000 × 3000.
                h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":3000},\"end\":{\"x_mm\":0,\"y_mm\":0}},"
                    + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":4000,\"y_mm\":0}},{\"start\":{\"x_mm\":4000,\"y_mm\":0},\"end\":{\"x_mm\":4000,\"y_mm\":3000}}]}");
                JsonValue result = h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,3000],[4000,3000]]]}");
                Assert.Empty(result["rooms_changed"].Items);
                Assert.Equal(12, Assert.Single(result["new_areas_without_room"].Items)["area_m2"].AsDouble);
            }
        }

        [Fact]
        public void LevelWithoutAFloorPlan_IsRefused_WithACreateViewsHint()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}");
                Assert.Contains("has no floor plan view", error);
                Assert.Contains("create_views", error);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(before, h.Revit.Fingerprint());

                // Mặt bằng của tầng khác không dùng được.
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 2", 2);
                Assert.Contains("has no floor plan view", h.Fail(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]]]}"));
            }
        }

        [Fact]
        public void ShortOrTooManyLines_AreRefusedBeforeRevit()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                Assert.Contains("lines[1] is shorter than 10 mm",
                    h.Fail(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[[[0,0],[0,5000]],[[0,0],[5,0]]]}"));

                string many = string.Join(",", Enumerable.Range(0, ToolLimits.MaxRoomSeparationLines + 1).Select(i => "[[" + (i * 100) + ",0],[" + (i * 100) + ",1000]]"));
                Assert.Contains("lines", h.Fail(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[" + many + "]}"));
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void ManyLines_AreOneUndoStep_AndAskAbove50()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "Level 1", 1);
                string lines = string.Join(",", Enumerable.Range(0, 50).Select(i => "[[" + (i * 100) + ",0],[" + (i * 100) + ",1000]]"));
                JsonValue result = h.Ok(RoomSeparationTools.CreateRoomSeparationLines, "{\"level\":\"Level 1\",\"lines\":[" + lines + "]}");
                Assert.Equal(50, result["created"].AsInt64);
                Assert.Equal(51, Assert.Single(h.Confirmation.Asked).ElementCount);
                Assert.Equal("Vẽ 50 đường phân phòng trên Level 1.", h.Confirmation.Asked[0].Summary);
                Assert.Equal(50, h.Revit.ElementsOf(FakeRevit.M4RoomSeparationCategory).Count());
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }
    }
}
