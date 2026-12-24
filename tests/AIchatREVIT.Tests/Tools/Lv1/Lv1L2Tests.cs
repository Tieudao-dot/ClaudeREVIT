using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L2 "Thông minh": <c>create_room_layout</c>, <c>place_openings_by_room</c>, <c>resolve_points</c>, <c>create_ceiling</c>, và nâng cấp
    /// <c>place_door_window</c> (chiều mở, từ cuối tường, theo điểm), <c>list_rooms</c> (biên, phòng kề), <c>create_rooms</c> (tự động), số Z theo
    /// <c>ProjectElevation</c>, khoét sàn của <c>create_stairs</c> tính là sửa sàn có sẵn. Chạy trên Revit giả; đơn vị giả có hệ số lạ nên số nào
    /// không qua bộ đổi đơn vị thì sai ngay. Tường mặc định 200 mm dày: hai phòng thông thuỷ cách nhau 200 mm.
    /// </summary>
    public sealed class Lv1L2Tests
    {
        private const string TwoRooms = "\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000},{\"name\":\"B\",\"x_mm\":3200,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000}]";

        private static JsonValue Layout(ToolHarness h, string extra = "") =>
            h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\"," + TwoRooms + extra + "}");

        private static long InteriorWallId(JsonValue layout) =>
            layout["walls"].Items.Single(w => w["kind"].AsString == "interior")["id"].AsInt64!.Value;

        private static double Num(JsonValue v) => v.AsDouble!.Value;

        [Fact]
        public void Limits_AreTheProposedNumbers_OfTheOwnerApprovalTable()
        {
            Assert.Equal(60, ToolLimits.MaxLayoutRooms);
            Assert.Equal(5, ToolLimits.LayoutToleranceMm);
            Assert.Equal(500, ToolLimits.CeilingBelowStoreyMm);
            Assert.Equal(2600, ToolLimits.MinDefaultCeilingHeightMm);
            Assert.Equal(2000, ToolLimits.MinCeilingHeightMm);
            Assert.Equal(500, ToolLimits.MinRoomSideMm);
            Assert.Equal(60, ToolLimits.MaxCeilings);
            Assert.Equal(60, ToolLimits.MaxResolveRefs);
            Assert.Equal(60, ToolLimits.MaxRoomBoundaryPoints);
            Assert.Equal(100, ToolLimits.MaxRoomOpenings);
            Assert.Equal(100, ToolLimits.OpeningEdgeClearanceMm);
        }

        // ======================= create_room_layout =======================

        [Fact]
        public void RoomLayout_BuildsWallsFloorsAndRooms_InOneUndoStep_WithExactNetSizes()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = Layout(h, ",\"floors\":true");
                Assert.Equal(5, result["created"]["walls"].AsInt64);
                Assert.Equal(2, result["created"]["floors"].AsInt64);
                Assert.Equal(2, result["created"]["rooms"].AsInt64);
                Assert.Equal(new[] { "AIchatREVIT: create_room_layout" }, h.Revit.Committed);
                Assert.Equal(4, result["walls"].Items.Count(w => w["kind"].AsString == "exterior"));

                // Thông thuỷ 3000 × 4000, tường 200: tim tường ngoài lùi 100 mm ra ngoài; tường chung ở giữa khe (x = 3100).
                JsonValue middle = result["walls"].Items.Single(w => w["kind"].AsString == "interior");
                Assert.Equal(3100, Num(middle["start"]["x_mm"]), 3);
                Assert.Equal(-100, Num(middle["start"]["y_mm"]), 3);
                Assert.Equal(4200, Num(middle["length_mm"]), 3);
                Assert.Equal(new[] { "A", "B" }, middle["rooms"].Items.Select(r => r.AsString).OrderBy(x => x));
                JsonValue roomA = result["rooms"].Items.Single(r => r["name"].AsString == "A");
                Assert.Equal(-100, Num(roomA["axis_min"]["x_mm"]), 3);
                Assert.Equal(3100, Num(roomA["axis_max"]["x_mm"]), 3);
                Assert.True(roomA["room_id"].AsInt64 > 0);
                Assert.True(roomA["floor_id"].AsInt64 > 0);
                Assert.Contains("create_room_layout", result["undo"].AsString);

                Assert.Equal("AIchatREVIT: create_room_layout", h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void RoomLayout_DeclaresAPlanBuiltByCode_SmallPlansAskNothing()
        {
            using (var h = new ToolHarness())
            {
                Layout(h, ",\"floors\":true");
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(9, h.Log.Last.ElementCount); // 5 tường + 2 sàn + 2 phòng
            }
        }

        [Fact]
        public void RoomLayout_BigPlan_AsksOnceWithTheListOfWhatWillBeCreated_AndDeclineChangesNothing()
        {
            using (var h = new ToolHarness())
            {
                // Lưới 4 × 4 phòng: 4 tường ngoài + 24 tường trong + 16 sàn + 16 phòng = 60 phần tử, quá ngưỡng 50.
                var rooms = new List<string>();
                for (int c = 0; c < 4; c++)
                {
                    for (int r = 0; r < 4; r++)
                    {
                        rooms.Add("{\"name\":\"R" + c + r + "\",\"x_mm\":" + (c * 3200) + ",\"y_mm\":" + (r * 4200) + ",\"w_mm\":3000,\"h_mm\":4000}");
                    }
                }

                string arguments = "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":[" + string.Join(",", rooms) + "]}";
                h.Confirmation.Answer = false;
                string before = h.Revit.Fingerprint();
                string refused = h.Fail(RoomLayoutTools.CreateRoomLayout, arguments);
                Assert.Contains("declined", refused);
                Assert.Equal(before, h.Revit.Fingerprint());
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.NotNull(asked.Plan);
                Assert.Equal(60, asked.Plan!.Total);
                Assert.Equal(new[] { "tường", "sàn", "phòng" }, asked.Plan.Items.Select(i => i.Label));
                Assert.Equal(new[] { 28, 16, 16 }, asked.Plan.Items.Select(i => i.Count));

                h.Confirmation.Answer = true;
                h.NewTurn();
                JsonValue done = h.Ok(RoomLayoutTools.CreateRoomLayout, arguments);
                Assert.Equal(28, done["created"]["walls"].AsInt64);
                Assert.Equal(2, h.Confirmation.Asked.Count); // một câu hỏi mỗi lần, không hỏi lại ngưỡng 50
            }
        }

        [Fact]
        public void RoomLayout_AxisBasis_AndTypes_UseEachTypeForItsWalls()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(RoomLayoutTools.CreateRoomLayout,
                    "{\"level\":\"Level 1\",\"size_basis\":\"axis\",\"exterior_type\":\"Exterior - Brick\",\"interior_type\":\"Basic Wall: Generic - 200mm\",\"create_rooms\":false,"
                    + "\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000},{\"name\":\"B\",\"x_mm\":3000,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000}]}");
                Assert.Equal(0, result["created"]["rooms"].AsInt64);
                Assert.Equal("Basic Wall: Exterior - Brick", result["exterior_type"].AsString);
                Assert.Equal(3000, Num(result["walls"].Items.Single(w => w["kind"].AsString == "interior")["start"]["x_mm"]), 3);
                IReadOnlyList<FakeElement> walls = h.Revit.ElementsOf("Walls");
                Assert.Equal(4, walls.Count(w => w.Name.Contains("Exterior - Brick")));
                Assert.Equal(1, walls.Count(w => w.Name.Contains("Generic - 200mm")));
            }
        }

        [Theory]
        [InlineData("{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000},{\"name\":\"B\",\"x_mm\":2000,\"y_mm\":1000,\"w_mm\":3000,\"h_mm\":3000}],\"size_basis\":\"axis\"}", "overlap")]
        [InlineData("{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000},{\"name\":\"B\",\"x_mm\":3000,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}]}", "gap")]
        [InlineData("{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000},{\"name\":\"a\",\"x_mm\":4000,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}]}", "unique")]
        [InlineData("{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":100,\"h_mm\":3000}]}", "at least")]
        [InlineData("{\"level\":\"Level 9\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}]}", "Level 9")]
        [InlineData("{\"level\":\"Level 1\",\"exterior_type\":\"No such\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}]}", "No such")]
        [InlineData("{\"level\":\"Level 1\",\"height_mm\":3000,\"top_level\":\"Level 2\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}]}", "height_mm")]
        public void RoomLayout_BadInput_IsRefusedWithAReason_AndChangesNothing(string arguments, string reason)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(RoomLayoutTools.CreateRoomLayout, arguments);
                Assert.Contains(reason, error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void RoomLayout_MoreThanSixtyRooms_IsRefusedBySchema()
        {
            using (var h = new ToolHarness())
            {
                string rooms = string.Join(",", Enumerable.Range(0, ToolLimits.MaxLayoutRooms + 1).Select(i =>
                    "{\"name\":\"R" + i + "\",\"x_mm\":" + (i * 4000) + ",\"y_mm\":0,\"w_mm\":3000,\"h_mm\":3000}"));
                Assert.Contains("rooms", h.Fail(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + rooms + "]}"));
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void RoomLayout_RoomThatTurnsOutOpen_RollsBackEverything()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc1SilentOpenRooms = true;
                // Một tường dựng trước ở giữa phòng làm Revit giả không tìm thấy vùng kín đúng: ép kết quả "hở" bằng khoá giả.
                h.Revit.Lv1L2ForceOpenRoomResult = true;
                string before = h.Revit.Fingerprint();
                string error = h.Fail(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\"," + TwoRooms + "}");
                Assert.Contains("not enclosed", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        // ======================= place_openings_by_room =======================

        private static string Door(string room, string wall, string extra = "") =>
            "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"room\":\"" + room + "\",\"wall\":\"" + wall + "\"" + extra + "}]}";

        [Fact]
        public void OpeningsByRoom_DoorBetweenTwoRooms_IsCentredOnTheSharedWall_AndOpensIntoTheChosenRoom()
        {
            using (var h = new ToolHarness())
            {
                JsonValue layout = Layout(h);
                long wallId = InteriorWallId(layout);
                h.NewTurn();

                JsonValue intoB = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B", ",\"swing_into\":\"B\""));
                JsonValue door = Assert.Single(intoB["openings"].Items);
                Assert.Equal(wallId, door["wall_id"].AsInt64);
                Assert.Equal(2100, Num(door["offset_mm"]), 3);
                Assert.Equal(new[] { "A", "B" }, door["between"].Items.Select(x => x.AsString));
                Assert.Equal(3100, Num(door["location"]["x_mm"]), 3);
                Assert.Equal(2000, Num(door["location"]["y_mm"]), 3);
                // Cánh mở về +x (sang B): mặt trước quay về -x (quy ước: cánh mở ngược mặt trước).
                Assert.Equal(-1, Num(door["facing"]["x"]), 3);

                JsonValue intoA = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B", ",\"at\":\"right:500\",\"swing_into\":\"A\""));
                Assert.Equal(1, Num(intoA["openings"][0]["facing"]["x"]), 3);
                Assert.Equal(500, Num(intoA["openings"][0]["offset_mm"]), 3); // nhìn từ trong A vào tường (hướng +x), bên phải là phía nam: cách đầu tường (phía nam) 500

                JsonValue left = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("B", "between:A", ",\"at\":\"left:600\""));
                // Nhìn từ trong B vào tường chung (hướng -x), bên trái là phía nam: cách đầu nam của đoạn chung 600.
                Assert.Equal(600, Num(left["openings"][0]["offset_mm"]), 3);
                Assert.Equal(new[] { "AIchatREVIT: create_room_layout", "AIchatREVIT: place_openings_by_room", "AIchatREVIT: place_openings_by_room", "AIchatREVIT: place_openings_by_room" },
                    h.Revit.Committed);
            }
        }

        [Fact]
        public void OpeningsByRoom_ExteriorAndSideWalls_FindTheRightWall()
        {
            using (var h = new ToolHarness())
            {
                Layout(h);
                h.NewTurn();
                // Cửa sổ trên tường ngoài hướng nam của A: giữa phần của A (A rộng từ x = -100 đến 3100: tâm 1500).
                JsonValue window = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom, "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"window\",\"type\":\"M_Fixed: 0915 x 1220mm\","
                    + "\"room\":\"A\",\"wall\":\"exterior:S\",\"sill_height_mm\":900}]}");
                JsonValue item = window["openings"][0];
                Assert.Equal(1500, Num(item["location"]["x_mm"]), 3);
                Assert.Equal(-100, Num(item["location"]["y_mm"]), 3);
                Assert.Equal(900, Num(item["sill_height_mm"]), 3);
                Assert.False(item["between"].HasValue);

                JsonValue west = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "side:W"));
                Assert.Equal(-100, Num(west["openings"][0]["location"]["x_mm"]), 3);
                JsonValue anyExterior = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("B", "exterior"));
                Assert.Equal(1, anyExterior["created"].AsInt64);
            }
        }

        [Theory]
        [InlineData("between:Z", "no enclosed, placed room")]
        [InlineData("exterior:N,", "N, E, S or W")]
        [InlineData("diagonal", "between:<room>")]
        public void OpeningsByRoom_BadWallSelector_IsRefused(string wall, string reason)
        {
            using (var h = new ToolHarness())
            {
                Layout(h);
                string before = h.Revit.Fingerprint();
                Assert.Contains(reason, h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", wall)));
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void OpeningsByRoom_RoomsThatDoNotShareAWall_UnknownRoom_NoExterior_AndTooShortSpans_AreExplained()
        {
            using (var h = new ToolHarness())
            {
                // C đứng riêng, cách xa A và B; A không có tường ngoài hướng đông (đó là tường chung với B).
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000},"
                    + "{\"name\":\"B\",\"x_mm\":3200,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000},{\"name\":\"C\",\"x_mm\":20000,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000}]}");
                h.NewTurn();
                string apart = h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:C"));
                Assert.Contains("do not share a wall", apart);
                Assert.Contains("\"B\"", apart); // gợi ý phòng kề
                Assert.Contains("no exterior wall facing E", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "exterior:E")));
                Assert.Contains("Rooms here", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("Nope", "exterior")));
                Assert.Contains("keep it within", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B", ",\"at\":\"left:50\"")));
                Assert.Contains("keep it within", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B", ",\"at\":\"left:99999\"")));
                Assert.Contains("center, left:<mm> or right:<mm>", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B", ",\"at\":\"middle\"")));
                Assert.Contains("is not \"A\"", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B", ",\"swing_into\":\"C\"")));
                Assert.Contains("doors only", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"window\",\"type\":\"M_Fixed\",\"room\":\"A\","
                    + "\"wall\":\"exterior\",\"swing_into\":\"outside\"}]}"));
            }
        }

        [Fact]
        public void OpeningsByRoom_NoRoomsYet_SaysHowToCreateThem()
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "exterior"));
                Assert.Contains("create_room_layout", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void OpeningsByRoom_AmbiguousRoomNames_AskForTheNumber()
        {
            using (var h = new ToolHarness())
            {
                Layout(h);
                h.Revit.Nc1AddRoom(1, new XY(1500, 2000), "A", "dup"); // phòng thứ hai tên A (cùng vùng: biên giống)
                string error = h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "exterior"));
                Assert.Contains("rooms are called \"A\"", error);
                Assert.Contains("number", error);
            }
        }

        [Fact]
        public void OpeningsByRoom_WorksharedWall_OwnedByAnotherUser_IsRefused()
        {
            using (var h = new ToolHarness())
            {
                long wall = InteriorWallId(Layout(h));
                h.NewTurn();
                h.Revit.OwnedByOthers[wall] = "someone";
                int committed = h.Revit.Committed.Count;
                Assert.Contains("someone", h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom, Door("A", "between:B")));
                Assert.Equal(committed, h.Revit.Committed.Count);
            }
        }

        // ======================= place_door_window (nâng cấp) =======================

        private static long AddWallTo(ToolHarness h) =>
            h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[8000,0]}]}")["walls"][0]["id"].AsInt64!.Value;

        private static string DoorWindow(long wall, string opening) =>
            "{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall + "," + opening + "}]}";

        [Fact]
        public void DoorWindow_FromEnd_FromCenter_AtPoint_AndTheOldFormStillWorks()
        {
            using (var h = new ToolHarness())
            {
                long wall = AddWallTo(h);
                Assert.Equal(1000, Num(h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":1000"))["doors"][0]["offset_mm"]), 3);
                JsonValue end = h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":1000,\"from\":\"end\""))["doors"][0];
                Assert.Equal(7000, Num(end["offset_mm"]), 3);
                Assert.Equal(7000, Num(end["location"]["x_mm"]), 3);
                JsonValue centre = h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":0,\"from\":\"center\""))["doors"][0];
                Assert.Equal(4000, Num(centre["location"]["x_mm"]), 3);
                JsonValue point = h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"at_point\":[2500,900]"))["doors"][0];
                Assert.Equal(2500, Num(point["location"]["x_mm"]), 3);
                Assert.Equal(2500, Num(point["offset_mm"]), 3);
            }
        }

        [Fact]
        public void DoorWindow_Flips_ReportFacingAndHand_AndSwingTowardARoom()
        {
            using (var h = new ToolHarness())
            {
                long wall = AddWallTo(h);
                JsonValue plain = h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":1000"))["doors"][0];
                Assert.Equal(1, Num(plain["facing"]["y"]), 3); // mặt trước mặc định bên trái chiều tường (+y)
                Assert.Equal(1, Num(plain["hand"]["x"]), 3);

                JsonValue flipped = h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":2000,\"flip_hand\":true,\"flip_facing\":true"))["doors"][0];
                Assert.Equal(-1, Num(flipped["facing"]["y"]), 3);
                Assert.Equal(-1, Num(flipped["hand"]["x"]), 3);

                // Phòng nằm ở phía bắc (y > 0) của tường: cánh mở về bắc, mặt trước quay về nam.
                h.Revit.AddWall(new XY(0, 0), new XY(8000, 0));
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"size_basis\":\"axis\",\"rooms\":[{\"name\":\"North\",\"x_mm\":0,\"y_mm\":10000,\"w_mm\":4000,\"h_mm\":4000}]}");
                JsonValue toward = h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":3000,\"swing_toward_room\":\"North\""))["doors"][0];
                Assert.Equal(-1, Num(toward["facing"]["y"]), 3);
            }
        }

        [Theory]
        [InlineData("\"offset_mm\":1000,\"at_point\":[1000,0]", "offset_mm")]
        [InlineData("\"sill_height_mm\":0", "offset_mm")]
        [InlineData("\"at_point\":[20000,0]", "beyond")]
        [InlineData("\"offset_mm\":9000,\"from\":\"end\"", "outside wall")]
        [InlineData("\"offset_mm\":1000,\"swing_toward_room\":\"Nowhere\"", "no enclosed")]
        public void DoorWindow_BadPlacement_IsRefused_AndChangesNothing(string opening, string reason)
        {
            using (var h = new ToolHarness())
            {
                long wall = AddWallTo(h);
                string before = h.Revit.Fingerprint();
                Assert.Contains(reason, h.Fail(ToolNames.PlaceDoorWindow, DoorWindow(wall, opening)));
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void DoorWindow_WindowCannotSwing_AndCurvedWallCannotMeasureFromTheEnd()
        {
            using (var h = new ToolHarness())
            {
                long wall = AddWallTo(h);
                Assert.Contains("doors only", h.Fail(ToolNames.PlaceDoorWindow, "{\"kind\":\"window\",\"type\":\"M_Fixed: 0915 x 1220mm\",\"openings\":[{\"wall_id\":" + wall
                    + ",\"offset_mm\":1000,\"flip_hand\":true}]}"));
                h.Revit.Find(wall)!.Extra["nc1.curved"] = true;
                Assert.Contains("straight wall", h.Fail(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":1000,\"from\":\"end\"")));
                Assert.Equal(1000, Num(h.Ok(ToolNames.PlaceDoorWindow, DoorWindow(wall, "\"offset_mm\":1000"))["doors"][0]["offset_mm"]), 3);
            }
        }

        // ======================= create_ceiling =======================

        [Fact]
        public void Ceiling_DefaultsToStoreyHeightMinus500_PerRoom_OneUndoStep()
        {
            using (var h = new ToolHarness())
            {
                Layout(h);
                h.NewTurn();
                JsonValue result = h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\",\"B\"]}");
                Assert.Equal(2, result["created"].AsInt64);
                Assert.Equal(3500, Num(result["ceilings"][0]["height_mm"]), 3); // tầng 4000 − 500
                Assert.Equal(3500, Num(result["ceilings"][0]["z_mm"]), 3);
                Assert.Equal("A", result["ceilings"][0]["for"].AsString);
                Assert.True(Num(result["ceilings"][0]["area_m2"]) > 0);
                Assert.Equal("AIchatREVIT: create_ceiling", h.Revit.Committed.Last());
                Assert.Equal(2, h.Revit.ElementsOf("Ceilings").Count);
            }
        }

        [Fact]
        public void Ceiling_HeightRules_DefaultFloor2600_ExplicitMinimum_AndStoreyLimit()
        {
            using (var h = new ToolHarness())
            {
                Layout(h);
                h.NewTurn();
                // Tầng 2 không có tầng trên: 3000 − 500 = 2500 → nâng lên 2600.
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 2\",\"rooms\":[{\"name\":\"Up\",\"x_mm\":0,\"y_mm\":20000,\"w_mm\":3000,\"h_mm\":3000}]}");
                h.NewTurn();
                Assert.Equal(2600, Num(h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 2\",\"rooms\":[\"Up\"]}")["ceilings"][0]["height_mm"]), 3);
                Assert.Equal(2700, Num(h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"],\"height_mm\":2700}")["ceilings"][0]["height_mm"]), 3);
                Assert.Contains("unit mistake", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"],\"height_mm\":1500}"));
                Assert.Contains("reaches the level above", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"],\"height_mm\":4000}"));

                // Tầng thấp: 2500 mm giữa hai tầng thì không đặt được mặc định 2600.
                h.Revit.Levels.Add(new LevelInfo(3, "Level 3", h.Revit.Mm(6500)));
                h.Revit.Levels.Add(new LevelInfo(4, "Level 4", h.Revit.Mm(9000)));
                Assert.Contains("too low", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 3\",\"boundary\":[[0,0],[3000,0],[3000,3000],[0,3000]]}"));
            }
        }

        [Fact]
        public void Ceiling_FromAnOutline_AndTheBadCases()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"boundary\":[[0,0],[5000,0],[5000,4000],[0,4000]]}");
                Assert.Equal("outline", result["ceilings"][0]["for"].AsString);
                Assert.Equal(20, Num(result["ceilings"][0]["area_m2"]), 3);

                Layout(h);
                string before = h.Revit.Fingerprint();
                Assert.Contains("exactly one", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"],\"boundary\":[[0,0],[5000,0],[5000,4000]]}").ToLowerInvariant());
                Assert.Contains("listed twice", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\",\"a\"]}"));
                Assert.Contains("no enclosed", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"Z\"]}"));
                Assert.Contains("ceiling_type", h.Fail(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"ceiling_type\":\"Nope\",\"rooms\":[\"A\"]}"));
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        // ======================= resolve_points =======================

        private static void Grids(ToolHarness h) =>
            h.Ok(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000,6000],\"y_spacings_mm\":[4000],\"origin\":[1000,2000]}}");

        [Fact]
        public void ResolvePoints_Grids_Rooms_Walls_AndOffsets()
        {
            using (var h = new ToolHarness())
            {
                Grids(h); // trục số 1..3 theo x = 1000, 7000, 13000; trục chữ A, B theo y = 2000, 6000
                JsonValue wallLayout = Layout(h);
                h.NewTurn();
                long wall = InteriorWallId(wallLayout);
                JsonValue result = h.Ok(ResolvePointsTools.ResolvePoints, "{\"refs\":[\"A/1\",\"grid:B∩2\",\"A/3@500,-300\",\"room:A:corner:SW\",\"room:B:corner:NE\",\"room:A\","
                    + "\"room:B:center\",\"between:A:B\",\"wall:" + wall + ":start\",\"wall:" + wall + ":end\",\"wall:" + wall + ":mid\"],\"level\":\"Level 1\"}");
                JsonValue points = result["points"];
                Assert.Equal(11, result["resolved"].AsInt64);
                Assert.Equal(0, result["failed"].AsInt64);
                void At(int i, double x, double y)
                {
                    Assert.Equal(x, Num(points[i]["x_mm"]), 1);
                    Assert.Equal(y, Num(points[i]["y_mm"]), 1);
                }

                At(0, 1000, 2000);
                At(1, 7000, 6000);
                At(2, 13500, 1700);
                At(3, -100, -100);   // góc tây nam của phòng A (hộp bao của biên giả theo tim tường: −100)
                At(4, 6300, 4100);
                At(5, 1500, 2000);
                At(6, 4700, 2000);
                At(7, 3100, 2000);
                At(8, 3100, -100);
                At(9, 3100, 4100);
                At(10, 3100, 2000);
            }
        }

        [Fact]
        public void ResolvePoints_ErrorsAreReportedPerReference_OthersStillResolve()
        {
            using (var h = new ToolHarness())
            {
                Grids(h);
                Layout(h);
                JsonValue result = h.Ok(ResolvePointsTools.ResolvePoints, "{\"refs\":[\"A/1\",\"A/B\",\"Q/1\",\"1/2\",\"room:Z\",\"room:A:wall\",\"between:A:Q\",\"wall:1:mid\",\"A/1@x,y\",\"nonsense\"]}");
                Assert.Equal(1, result["resolved"].AsInt64);
                Assert.Equal(9, result["failed"].AsInt64);
                JsonValue points = result["points"];
                Assert.Contains("parallel", points[1]["error"].AsString);
                Assert.Contains("no grid named \"Q\"", points[2]["error"].AsString);
                Assert.Contains("parallel", points[3]["error"].AsString);
                Assert.Contains("no enclosed", points[4]["error"].AsString);
                Assert.Contains("corner:SW", points[5]["error"].AsString);
                Assert.Contains("no enclosed", points[6]["error"].AsString);
                Assert.Contains("not a straight wall", points[7]["error"].AsString);
                Assert.Contains("two numbers", points[8]["error"].AsString);
                Assert.Contains("not a reference I know", points[9]["error"].AsString);
                Assert.Equal(1, h.Revit.Committed.Count(c => c.EndsWith("create_room_layout", StringComparison.Ordinal))); // resolve_points không ghi gì
            }
        }

        [Fact]
        public void ResolvePoints_IsReadOnly_AndNeedsAtLeastOneReference()
        {
            using (var h = new ToolHarness())
            {
                Assert.False(ToolCatalog.CreateAll().Single(t => t.Name == ResolvePointsTools.ResolvePoints).Writes);
                Assert.Contains("refs", h.Fail(ResolvePointsTools.ResolvePoints, "{\"refs\":[]}"));
                Assert.Empty(h.Revit.Committed);
            }
        }

        // ======================= list_rooms (biên, phòng kề), create_rooms (tự động) =======================

        [Fact]
        public void ListRooms_WithBoundary_GivesPolygonWallIdsAndNeighbours_OnlyOnRequest()
        {
            using (var h = new ToolHarness())
            {
                JsonValue layout = Layout(h);
                JsonValue plain = h.Ok(RoomTools.ListRooms, "{}");
                Assert.False(plain["rooms"][0]["boundary_mm"].HasValue);

                JsonValue withBoundary = h.Ok(RoomTools.ListRooms, "{\"with_boundary\":true}");
                JsonValue a = withBoundary["rooms"].Items.Single(r => r["name"].AsString == "A");
                Assert.Equal(4, a["boundary_mm"].Items.Count());
                Assert.Equal(new[] { "B" }, a["neighbors"].Items.Select(x => x.AsString));
                Assert.Contains(InteriorWallId(layout), a["wall_ids"].Items.Select(x => x.AsInt64!.Value));
                Assert.Equal(4, a["wall_ids"].Items.Count());
                Assert.Equal(-100, Num(a["boundary_mm"][0][0]), 3);
            }
        }

        [Fact]
        public void ListRooms_ARoomThatIsNotEnclosed_HasNoBoundary_ButSaysWhy()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc1AddRoom(1, new XY(100, 100), "Hở", "9");
                JsonValue room = h.Ok(RoomTools.ListRooms, "{\"with_boundary\":true}")["rooms"][0];
                Assert.Contains("not enclosed", room["boundary_note"].AsString);
                Assert.False(room["boundary_mm"].HasValue);
            }
        }

        private static void BuildTwoClosedBoxes(ToolHarness h)
        {
            h.Revit.AddWall(new XY(0, 0), new XY(4000, 0));
            h.Revit.AddWall(new XY(4000, 0), new XY(4000, 4000));
            h.Revit.AddWall(new XY(4000, 4000), new XY(0, 4000));
            h.Revit.AddWall(new XY(0, 4000), new XY(0, 0));
            h.Revit.AddWall(new XY(10000, 0), new XY(14000, 0));
            h.Revit.AddWall(new XY(14000, 0), new XY(14000, 4000));
            h.Revit.AddWall(new XY(14000, 4000), new XY(10000, 4000));
            h.Revit.AddWall(new XY(10000, 4000), new XY(10000, 0));
        }

        [Fact]
        public void CreateRooms_Auto_PlacesARoomInEveryEnclosedAreaThatHasNone()
        {
            using (var h = new ToolHarness())
            {
                BuildTwoClosedBoxes(h);
                JsonValue first = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                Assert.Equal(2, first["created"].AsInt64);
                Assert.True(first["auto"].AsBoolean);
                Assert.Equal(2, h.Log.Last.ElementCount);
                Assert.Equal(2, h.Revit.ElementsOf("Rooms").Count);

                // Lần hai: hết vùng kín chưa có phòng, không ghi gì.
                int committed = h.Revit.Committed.Count;
                JsonValue second = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                Assert.Equal(0, second["created"].AsInt64);
                Assert.Equal(committed, h.Revit.Committed.Count);
            }
        }

        [Fact]
        public void CreateRooms_Auto_RefusesWhenTheCountIsUnknown_OrRevitMakesMoreThanCounted_AndSkipsAnAreaZeroRoom()
        {
            using (var h = new ToolHarness())
            {
                BuildTwoClosedBoxes(h);
                string before = h.Revit.Fingerprint();
                h.Revit.Lv1L2CountReturnsNull = true;
                Assert.Contains("could not count", h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}"));
                h.Revit.Lv1L2CountReturnsNull = false;

                h.Revit.Lv1L2CountBias = -1; // bộ đếm báo 1 trong khi thật có 2: tạo nhiều hơn kế hoạch → hoàn tác cả lệnh
                string exceeded = h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                Assert.Contains("plan", exceeded.ToLowerInvariant());
                h.Revit.Lv1L2CountBias = 0;

                h.Revit.Lv1L2AutoMakesOpenRoom = true;
                h.Revit.Lv1L2CountBias = 1;
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);

                // S9 (chủ dự án duyệt 24/12/2026, thay cho huỷ cả lệnh): giữ hai phòng hợp lệ, bỏ riêng phòng diện tích 0 và báo số vùng bị bỏ.
                JsonValue partial = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                Assert.Equal(2, partial["created"].AsInt64);
                Assert.Equal(1, partial["skipped_areas"].AsInt64);
            }
        }

        [Fact]
        public void CreateRooms_AutoAndRooms_AreMutuallyExclusive_AndOldFormUnchanged()
        {
            using (var h = new ToolHarness())
            {
                BuildTwoClosedBoxes(h);
                Assert.Contains("exactly one", h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true,\"rooms\":[{\"point\":[2000,2000]}]}").ToLowerInvariant());
                Assert.Contains("auto is false", h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":false}"));
                JsonValue old = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"rooms\":[{\"point\":[2000,2000],\"name\":\"Kitchen\"}]}");
                Assert.False(old["auto"].HasValue);
                Assert.Equal(1, old["created"].AsInt64);
            }
        }

        // ======================= số Z theo ProjectElevation =======================

        [Fact]
        public void ZNumbers_UseTheProjectElevation_WhenTheElevationBaseIsNotTheOrigin()
        {
            using (var h = new ToolHarness())
            {
                // Gốc cao độ của dự án lệch 1500 mm so với gốc nội bộ: Level.Elevation (cho khách đọc) vẫn 0 / 4000, Z hình học lệch 1500.
                h.Revit.Levels[0] = new LevelInfo(1, "Level 1", 0) { ProjectElevation = h.Revit.Mm(1500) };
                h.Revit.Levels[1] = new LevelInfo(2, "Level 2", h.Revit.Mm(4000)) { ProjectElevation = h.Revit.Mm(5500) };

                JsonValue levels = h.Ok(ToolNames.ListLevels, "{}")["levels"];
                Assert.Equal(0, Num(levels[0]["elevation_mm"]), 3);
                Assert.Equal(1500, Num(levels[0]["project_elevation_mm"]), 3);
                Assert.Equal(4000, Num(levels[1]["elevation_mm"]), 3);

                JsonValue walls = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"base_offset_mm\":100,\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}");
                Assert.Equal(1600, Num(walls["base_z_mm"]), 3);
                Assert.Equal(5500, Num(walls["top_z_mm"]), 3);
                Assert.Equal(1650, Num(h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"offset_mm\":150,\"boundary\":[[0,0],[5000,0],[5000,5000],[0,5000]]}")["top_z_mm"]), 3);
                JsonValue beam = h.Ok(BeamTools.CreateBeams, "{\"level\":\"Level 1\",\"beam_type\":\"" + BeamType(h) + "\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0],\"start_offset_mm\":3000,\"end_offset_mm\":2500}]}");
                Assert.Equal(4500, Num(beam["beams"][0]["start_z_mm"]), 3);
                Assert.Equal(4000, Num(beam["beams"][0]["end_z_mm"]), 3);

                Layout(h);
                Assert.Equal(1500 + 3500, Num(h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"]}")["ceilings"][0]["z_mm"]), 3);
            }
        }

        [Fact]
        public void ZNumbers_WhenTheOriginsCoincide_ListLevelsStaysAsBefore()
        {
            using (var h = new ToolHarness())
            {
                JsonValue level = h.Ok(ToolNames.ListLevels, "{}")["levels"][0];
                Assert.False(level["project_elevation_mm"].HasValue);
            }
        }

        private static string BeamType(ToolHarness h) => h.Revit.Types.First(t => t.Kind == TypeKind.Beam).FullName;

        // ======================= khoét sàn của create_stairs là sửa sàn có sẵn =======================

        private const string StairsUp = "\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[2000,3000],\"direction_deg\":90";

        [Fact]
        public void Stairs_CutFloorAbove_CountsTheExistingFloorsItMayCut_AndChecksOwnership()
        {
            using (var h = new ToolHarness())
            {
                var ids = new List<long>();
                for (int i = 0; i < 3; i++)
                {
                    ids.Add(h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 2\",\"boundary\":[[" + (i * 20000) + ",0],[" + ((i * 20000) + 8000) + ",0],[" + ((i * 20000) + 8000) + ",8000],[" + (i * 20000) + ",8000]]}")["id"].AsInt64!.Value);
                }

                h.NewTurn();
                h.Ok(StairsTools.CreateStairs, "{" + StairsUp + "}");
                Assert.Equal(1, h.Log.Last.ElementCount); // không khoét: vẫn một cầu thang

                h.NewTurn();
                int checks = h.Revit.OwnershipChecks;
                h.Ok(StairsTools.CreateStairs, "{" + StairsUp + ",\"cut_floor_above\":true}");
                Assert.Equal(1 + 3, h.Log.Last.ElementCount); // cầu thang + ba sàn có thể bị khoét
                Assert.True(h.Revit.OwnershipChecks > checks);

                // Sàn do người khác giữ thì lệnh khoét bị từ chối, nhưng lệnh không khoét vẫn chạy.
                h.NewTurn();
                h.Revit.OwnedByOthers[ids[1]] = "someone";
                Assert.Contains("someone", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"cut_floor_above\":true}"));
                h.Ok(StairsTools.CreateStairs, "{" + StairsUp + "}");
            }
        }

        [Fact]
        public void Stairs_CutFloorAbove_OverTheThreshold_AsksLikeAnyEditOfExistingElements()
        {
            using (var h = new ToolHarness())
            {
                for (int i = 0; i < SafetyLimits.ConfirmAboveElementCount + 1; i++)
                {
                    h.Revit.AddElement("Floors", "Floor: Generic 150mm", 2).Boundary = new List<XY>
                    {
                        new XY(h.Revit.Mm(i * 100), 0), new XY(h.Revit.Mm((i * 100) + 50), 0), new XY(h.Revit.Mm((i * 100) + 50), h.Revit.Mm(50)),
                    };
                }

                h.NewTurn();
                h.Ok(StairsTools.CreateStairs, "{" + StairsUp + "}");
                Assert.Empty(h.Confirmation.Asked);

                h.NewTurn();
                h.Confirmation.Answer = false;
                string before = h.Revit.Fingerprint();
                Assert.Contains("declin", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"cut_floor_above\":true}").ToLowerInvariant());
                Assert.Single(h.Confirmation.Asked);
                Assert.Equal(1 + SafetyLimits.ConfirmAboveElementCount + 1, h.Confirmation.Asked[0].ElementCount);
                Assert.Equal(before.Length, h.Revit.Fingerprint().Length);
            }
        }
    }
}
