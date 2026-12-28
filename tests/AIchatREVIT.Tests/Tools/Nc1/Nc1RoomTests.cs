using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc1
{
    /// <summary>Đợt nâng cấp N1: <c>create_rooms</c> (Đ7: vùng hở thì từ chối cả lệnh) và <c>list_rooms</c>.</summary>
    public sealed class Nc1RoomTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public void CreateRoom_InAClosedArea_ReturnsAreaInM2_AndPerimeterInMm()
        {
            Box(0, 0, 6000, 5000);
            JsonValue result = _h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":3000,\"y_mm\":2500},\"name\":\"Phòng khách\",\"number\":\"101\"}]}");

            JsonValue room = result["rooms"][0];
            Assert.Equal(30, room["area_m2"].AsDouble);
            Assert.Equal(22000, room["perimeter_mm"].AsDouble);
            Assert.Equal("Phòng khách", room["name"].AsString);
            Assert.Equal("101", room["number"].AsString);
            Assert.Equal(30, result["total_area_m2"].AsDouble);
            Assert.Equal(new[] { "AIchatREVIT: create_rooms" }, _h.Revit.Committed);
            Assert.Equal(1, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void CreateRooms_TwoAreasSplitByAnInnerWall_EachGetsItsOwnArea_AndAutoNumbers()
        {
            Box(0, 0, 8000, 5000);
            _h.Revit.AddWall(new XY(3000, 0), new XY(3000, 5000)); // tường ngăn chữ T với hai tường dài
            JsonValue result = _h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":1000,\"y_mm\":1000}},{\"point\":{\"x_mm\":6000,\"y_mm\":1000}}]}");

            Assert.Equal(15, result["rooms"][0]["area_m2"].AsDouble);
            Assert.Equal(25, result["rooms"][1]["area_m2"].AsDouble);
            Assert.Equal("1", result["rooms"][0]["number"].AsString);
            Assert.Equal("2", result["rooms"][1]["number"].AsString);
            Assert.Equal("Room", result["rooms"][0]["name"].AsString);
        }

        [Fact]
        public void CreateRooms_OnePointInAnOpenArea_RefusesTheWholeCommand_ModelUnchanged()
        {
            Box(0, 0, 6000, 5000);
            _h.Revit.AddWall(new XY(10000, 0), new XY(16000, 0));
            _h.Revit.AddWall(new XY(16000, 0), new XY(16000, 5000));
            _h.Revit.AddWall(new XY(16000, 5000), new XY(10000, 5000)); // hở một cạnh
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":3000,\"y_mm\":2500}},{\"point\":{\"x_mm\":13000,\"y_mm\":2500}}]}");

            Assert.Contains("rooms[1].point", error);
            Assert.Contains("not inside an area fully enclosed", error);
            Assert.Contains("nothing was changed", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(new[] { "AIchatREVIT: create_rooms" }, _h.Revit.RolledBack);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CreateRooms_TwoPointsInTheSameArea_RefusesTheWholeCommand()
        {
            Box(0, 0, 6000, 5000);
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":1000,\"y_mm\":1000}},{\"point\":{\"x_mm\":5000,\"y_mm\":4000}}]}");
            Assert.Contains("rooms[1].point", error);
            Assert.Contains("already has room", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CreateRooms_PointInAnExistingRoom_OrDuplicateNumbers_AreRefusedBeforeAskingOrWriting()
        {
            Box(0, 0, 6000, 5000);
            Box(10000, 0, 16000, 5000);
            FakeElement existing = _h.Revit.Nc1AddRoom(1, new XY(3000, 2500), "Bếp", "101");
            Assert.NotEmpty(existing.Boundary);
            string before = _h.Revit.Fingerprint();

            string inside = _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":1000,\"y_mm\":1000}}]}");
            Assert.Contains("is inside room " + existing.Id, inside);
            Assert.Contains("Bếp", inside);
            Assert.Contains("already has number \"101\"", _h.Fail(RoomTools.CreateRooms,
                "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":13000,\"y_mm\":2500},\"number\":\"101\"}]}"));
            Assert.Contains("used twice", _h.Fail(RoomTools.CreateRooms,
                "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":13000,\"y_mm\":2500},\"number\":\"7\"},{\"point\":{\"x_mm\":13000,\"y_mm\":1000},\"number\":\"7\"}]}"));
            Assert.Contains("is the same as rooms[0].point", _h.Fail(RoomTools.CreateRooms,
                "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":13000,\"y_mm\":2500}},{\"point\":{\"x_mm\":13000,\"y_mm\":2500}}]}"));
            Assert.Contains("control characters", _h.Fail(RoomTools.CreateRooms,
                "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":13000,\"y_mm\":2500},\"name\":\"a\\u0007b\"}]}"));
            Assert.Contains("Level 9", _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 9\",\"rooms\":[{\"point\":{\"x_mm\":13000,\"y_mm\":2500}}]}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.RolledBack);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void CreateRooms_SixtyRooms_AsksFirst_NoChangesNothing_ThenOneUndoRemovesAll()
        {
            string points = string.Join(",", Enumerable.Range(0, 60).Select(i =>
            {
                Box(i * 5000, 0, (i * 5000) + 4000, 4000);
                return "{\"point\":{\"x_mm\":" + ((i * 5000) + 2000) + ",\"y_mm\":2000}}";
            }));
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            _h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[" + points + "]}");
            Assert.Equal(60, Assert.Single(_h.Confirmation.Asked).ElementCount);
            Assert.Equal(before, _h.Revit.Fingerprint());

            _h.NewTurn();
            _h.Confirmation.Answer = true;
            JsonValue result = _h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[" + points + "]}");
            Assert.Equal(60, result["created"].AsInt64);
            Assert.Equal(960, result["total_area_m2"].AsDouble);
            Assert.Equal("AIchatREVIT: create_rooms", _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void ListRooms_ReportsEnclosedOpenAndUnplacedRooms_WithAreasAndLevels()
        {
            Box(0, 0, 6000, 5000);
            _h.Revit.Nc1AddRoom(1, new XY(3000, 2500), "Ngủ", "201");
            _h.Revit.Nc1AddRoom(1, new XY(50000, 50000), "Hở", "202");
            _h.Revit.Nc1AddRoom(2, new XY(0, 0), "Chưa đặt", "301", placed: false);

            JsonValue all = _h.Ok(RoomTools.ListRooms, "{}");
            Assert.Equal(3, all["total"].AsInt64);
            Assert.Equal(1, all["enclosed"].AsInt64);
            Assert.Equal(1, all["not_enclosed"].AsInt64);
            Assert.Equal(1, all["not_placed"].AsInt64);
            JsonValue[] rooms = all["rooms"].Items.ToArray();
            Assert.Equal(new[] { "enclosed", "not_enclosed", "not_placed" }, rooms.Select(r => r["status"].AsString));
            Assert.Equal(30, rooms[0]["area_m2"].AsDouble);
            Assert.Equal(22000, rooms[0]["perimeter_mm"].AsDouble);
            Assert.Equal("Level 1", rooms[0]["level"].AsString);
            Assert.Equal(3000, rooms[0]["location"]["x_mm"].AsDouble);
            Assert.Equal(0, rooms[1]["area_m2"].AsDouble);
            Assert.False(rooms[2]["location"].HasValue);

            JsonValue level2 = _h.Ok(RoomTools.ListRooms, "{\"level\":\"Level 2\"}");
            Assert.Equal("301", Assert.Single(level2["rooms"].Items)["number"].AsString);
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ListRooms_Pages_AndStaysUnderTheResultLimit()
        {
            for (int i = 0; i < 250; i++)
            {
                _h.Revit.Nc1AddRoom(1, new XY(i * 100000, 0), "Room with a fairly long name number " + i, "R-" + i, placed: false);
            }

            JsonValue first = _h.Ok(RoomTools.ListRooms, "{\"limit\":200}");
            Assert.Equal(250, first["total"].AsInt64);
            Assert.True(first.ToJson().Length < ToolLimits.MaxResultChars);
            long returned = first["returned"].AsInt64!.Value;
            Assert.Contains("offset=" + returned, first["note"].AsString);
            JsonValue next = _h.Ok(RoomTools.ListRooms, "{\"limit\":200,\"offset\":" + returned + "}");
            Assert.Equal(250 - returned, next["returned"].AsInt64);
            Assert.StartsWith("Invalid arguments", _h.Fail(RoomTools.ListRooms, "{\"limit\":201}"));
        }

        [Fact]
        public void ListRooms_EmptyModel_SaysSo()
        {
            JsonValue result = _h.Ok(RoomTools.ListRooms, "{}");
            Assert.Equal(0, result["total"].AsInt64);
            Assert.Contains("no rooms", result["note"].AsString);
        }

        private void Box(double x0, double y0, double x1, double y1)
        {
            _h.Revit.AddWall(new XY(x0, y0), new XY(x1, y0));
            _h.Revit.AddWall(new XY(x1, y0), new XY(x1, y1));
            _h.Revit.AddWall(new XY(x1, y1), new XY(x0, y1));
            _h.Revit.AddWall(new XY(x0, y1), new XY(x0, y0));
        }
    }
}
