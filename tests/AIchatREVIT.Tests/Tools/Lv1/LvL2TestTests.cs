using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Bước test LV1-L2 (agent chưa viết phần nào của luồng L2): thử phá <c>create_room_layout</c> (kế hoạch tạo mới khớp số thật, không sửa
    /// phần tử có sẵn, dung sai 5 mm, số liệu độc), lệnh đọc không đổi mô hình, và trần ở dự án có hai loại tầng khác gốc cao độ.
    /// </summary>
    public sealed class LvL2TestTests
    {
        private const double Te = 200;
        private const double Ti = 200;

        private static string Room(string name, double x, double y, double w, double h) =>
            "{\"name\":\"" + name + "\",\"x_mm\":" + x.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"y_mm\":" + y.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ",\"w_mm\":" + w.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"h_mm\":" + h.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";

        private static double Num(JsonValue v) => v.AsDouble!.Value;

        // ---------------- kế hoạch tạo mới khớp số thật ----------------

        [Fact]
        public void Layout_DeclaredPlan_EqualsWhatWasReallyCreated_OnRandomGrids()
        {
            var random = new Random(20261211);
            for (int round = 0; round < 25; round++)
            {
                using (var h = new ToolHarness())
                {
                    int cols = random.Next(1, 5);
                    int rows = random.Next(1, 4);
                    bool floors = random.Next(2) == 0;
                    bool makeRooms = random.Next(3) != 0;
                    var rooms = new List<string>();
                    for (int c = 0; c < cols; c++)
                    {
                        for (int r = 0; r < rows; r++)
                        {
                            rooms.Add(Room("R" + c + "_" + r, c * 3200, r * 4200, 3000, 4000));
                        }
                    }

                    int before = h.Revit.Elements.Count(e => !e.IsType);
                    string args = "{\"level\":\"Level 1\",\"floors\":" + (floors ? "true" : "false") + ",\"create_rooms\":" + (makeRooms ? "true" : "false") + ",\"rooms\":[" + string.Join(",", rooms) + "]}";
                    h.Confirmation.Answer = true;
                    JsonValue result = h.Ok(RoomLayoutTools.CreateRoomLayout, args);
                    int created = h.Revit.Elements.Count(e => !e.IsType) - before;
                    long reported = result["created"]["walls"].AsInt64!.Value + result["created"]["floors"].AsInt64!.Value + result["created"]["rooms"].AsInt64!.Value;
                    Assert.Equal(reported, created);
                    Assert.Equal(created, h.Log.Last.ElementCount);
                    Assert.Equal(new[] { "AIchatREVIT: create_room_layout" }, h.Revit.Committed);
                    if (created > 50)
                    {
                        Assert.Single(h.Confirmation.Asked); // đúng một thẻ kế hoạch
                    }
                    else
                    {
                        Assert.Empty(h.Confirmation.Asked);
                    }
                }
            }
        }

        [Fact]
        public void Layout_NextToExistingWalls_CreatesNewOnes_AndNeverEditsTheOldOnes()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"size_basis\":\"axis\",\"floors\":true,\"rooms\":[" + Room("A", 0, 0, 3000, 4000) + "]}");
                h.NewTurn();
                string[] old = h.Revit.Fingerprint().Split('\n').Where(l => l.Length > 0 && char.IsDigit(l[0])).ToArray();
                int oldCount = h.Revit.Elements.Count(e => !e.IsType);

                // Phòng mới dùng chung đúng đường x = 3000 với phòng A đã có: tường mới vẽ thêm, tường cũ giữ nguyên.
                JsonValue result = h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"size_basis\":\"axis\",\"floors\":true,\"rooms\":[" + Room("B", 3000, 0, 3000, 4000) + "]}");
                Assert.Equal(4, result["created"]["walls"].AsInt64);
                string[] now = h.Revit.Fingerprint().Split('\n');
                foreach (string line in old)
                {
                    Assert.Contains(line, now);
                }

                Assert.Equal(oldCount + 4 + 1 + 1, h.Revit.Elements.Count(e => !e.IsType));
                Assert.Equal(h.Log.Last.ElementCount, 6);
            }
        }

        [Fact]
        public void Layout_NameAlreadyUsedByAnExistingRoom_DoesNotChangeTheOldRoom()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + Room("A", 0, 0, 3000, 4000) + "]}");
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                string[] oldLines = before.Split('\n').Where(l => l.Length > 0 && char.IsDigit(l[0])).ToArray();
                // Cùng tên ở chỗ khác: lệnh không đổi phòng cũ (hoặc chạy thêm một phòng, hoặc từ chối), nhưng phòng cũ phải còn nguyên.
                McpToolResult r = h.Call(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + Room("A", 9000, 0, 3000, 4000) + "]}");
                string[] now = h.Revit.Fingerprint().Split('\n');
                foreach (string line in oldLines)
                {
                    Assert.Contains(line, now);
                }

                Assert.NotNull(r.Text);
            }
        }

        // ---------------- hình học: dung sai, số độc ----------------

        [Theory]
        [InlineData(4.9, true)]
        [InlineData(5.0, true)]
        [InlineData(5.1, false)]
        public void Axis_GapBetweenRooms_IsMergedOnlyWithinTheFiveMillimetreTolerance(double gap, bool merged)
        {
            LayoutResult result = RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("B", 3000 + gap, 0, 3000, 3000),
            }, LayoutBasis.Axis, Te, Ti);
            Assert.Equal(merged ? 1 : 0, result.InteriorCount);
        }

        [Theory]
        [InlineData(4.9, true)]
        [InlineData(5.0, true)]
        [InlineData(5.1, false)]
        public void Clear_GapBetweenRooms_IsASharedWallOnlyWithinTheToleranceOfTheWallThickness(double extra, bool shared)
        {
            // Khe = bề dày tường trong + extra: trong dung sai thì là tường chung; ngoài thì mỗi phòng có tường ngoài riêng.
            LayoutResult result = RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("B", 3000 + Ti + extra, 0, 3000, 3000),
            }, LayoutBasis.Clear, Te, Ti);
            Assert.Equal(shared ? 1 : 0, result.InteriorCount);
        }

        [Fact]
        public void RoomsTouchingOnlyAtACorner_ShareNoWall()
        {
            LayoutResult result = RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("A", 0, 0, 3000, 3000), new LayoutRoom("B", 3000, 3000, 3000, 3000),
            }, LayoutBasis.Axis, Te, Ti);
            Assert.Equal(0, result.InteriorCount);
            Assert.Equal(8, result.ExteriorCount);
        }

        [Fact]
        public void NestedRooms_AreRefused_AsOverlap()
        {
            ToolException e = Assert.Throws<ToolException>(() => RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("Big", 0, 0, 8000, 8000), new LayoutRoom("Small", 2000, 2000, 1000, 1000),
            }, LayoutBasis.Axis, Te, Ti));
            Assert.Contains("overlap", e.Message);
            Assert.Throws<ToolException>(() => RoomLayoutGeometry.Compute(new[]
            {
                new LayoutRoom("Big", 0, 0, 8000, 8000), new LayoutRoom("Small", 2000, 2000, 1000, 1000),
            }, LayoutBasis.Clear, Te, Ti));
        }

        [Theory]
        [InlineData("1e999")]
        [InlineData("-1e999")]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("1e12")]
        [InlineData("-3000")]
        [InlineData("0")]
        public void Layout_PoisonedNumbers_AreRefused_AndChangeNothing(string w)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string json = "{\"level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":" + w + ",\"h_mm\":3000}]}";
                if (w == "NaN" || w == "Infinity")
                {
                    Assert.ThrowsAny<JsonParseException>(() => JsonParser.Parse(json)); // không phải JSON hợp lệ: bộ đọc từ chối trước khi tới lệnh
                }
                else
                {
                    Assert.True(h.Call(RoomLayoutTools.CreateRoomLayout, json).IsError);
                }

                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void Layout_SixtyRooms_AreAccepted_WithTheCardCountMatchingReality()
        {
            using (var h = new ToolHarness())
            {
                var rooms = new List<string>();
                for (int i = 0; i < ToolLimits.MaxLayoutRooms; i++)
                {
                    rooms.Add(Room("R" + i, (i % 10) * 3200, (i / 10) * 4200, 3000, 4000));
                }

                JsonValue result = h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":[" + string.Join(",", rooms) + "]}");
                long total = result["created"]["walls"].AsInt64!.Value + 60 + 60;
                Assert.Equal(total, h.Revit.Elements.Count(e => !e.IsType));
                Assert.Equal(total, h.Confirmation.Asked.Single().Plan!.Total);
                Assert.True(total <= 300);
            }
        }

        // ---------------- lệnh đọc không đổi mô hình ----------------

        [Fact]
        public void ReadCommands_OpenNoTransaction_AndLeaveTheModelAlone()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + Room("A", 0, 0, 3000, 4000) + "," + Room("B", 3200, 0, 3000, 4000) + "]}");
                int commits = h.Revit.Committed.Count;
                string before = h.Revit.Fingerprint();
                h.Ok(ResolvePointsTools.ResolvePoints, "{\"refs\":[\"room:A\",\"between:A:B\",\"room:A:corner:NE\",\"wall:nope\",\"zzz\"]}");
                h.Ok(RoomTools.ListRooms, "{\"with_boundary\":true}");
                Assert.Equal(commits, h.Revit.Committed.Count);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void ResolvePoints_SixtyLongBadReferences_StayUnderTheResultCap()
        {
            using (var h = new ToolHarness())
            {
                string longName = new string('x', ToolLimits.MaxNameLength - 8);
                var refs = Enumerable.Range(0, ToolLimits.MaxResolveRefs).Select(i => "\"room:" + longName + i.ToString("D2") + "\"").ToList();
                McpToolResult r = h.Call(ResolvePointsTools.ResolvePoints, "{\"refs\":[" + string.Join(",", refs) + "]}");
                Assert.True(r.Text.Length <= ToolLimits.MaxResultChars, "kết quả dài " + r.Text.Length);
                Assert.False(string.IsNullOrEmpty(r.Text));
            }
        }

        // ---------------- chiều mở cửa nhất quán giữa hai lệnh ----------------

        [Fact]
        public void SwingIntoARoom_GivesTheSameFacing_InBothCommands()
        {
            using (var h = new ToolHarness())
            {
                JsonValue layout = h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + Room("A", 0, 0, 3000, 4000) + "," + Room("B", 3200, 0, 3000, 4000) + "]}");
                long wall = layout["walls"].Items.Single(w => w["kind"].AsString == "interior")["id"].AsInt64!.Value;
                h.NewTurn();
                foreach (string target in new[] { "A", "B" })
                {
                    JsonValue byRoom = h.Ok(OpeningsByRoomTools.PlaceOpeningsByRoom,
                        "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"room\":\"A\",\"wall\":\"between:B\",\"swing_into\":\"" + target + "\"}]}");
                    JsonValue plain = h.Ok(ToolNames.PlaceDoorWindow,
                        "{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall + ",\"offset_mm\":1000,\"swing_toward_room\":\"" + target + "\"}]}");
                    Assert.Equal(Num(byRoom["openings"][0]["facing"]["x"]), Num(plain["doors"][0]["facing"]["x"]), 3);
                    Assert.Equal(Num(byRoom["openings"][0]["facing"]["y"]), Num(plain["doors"][0]["facing"]["y"]), 3);
                }
            }
        }

        [Theory]
        [InlineData("left:-5")]
        [InlineData("left:0")]
        [InlineData("right:99999")]
        [InlineData("middle")]
        public void OpeningsByRoom_BadAt_IsRefused_AndChangesNothing(string at)
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + Room("A", 0, 0, 3000, 4000) + "," + Room("B", 3200, 0, 3000, 4000) + "]}");
                h.NewTurn();
                string before = h.Revit.Fingerprint();
                h.Fail(OpeningsByRoomTools.PlaceOpeningsByRoom,
                    "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"door\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"room\":\"A\",\"wall\":\"between:B\",\"at\":\"" + at + "\"}]}");
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        // ---------------- trần: tầng khác gốc cao độ ----------------

        [Fact]
        public void Ceiling_DefaultHeight_UsesTheGeometricStoreyHeight_WhenElevationBasesDiffer()
        {
            using (var h = new ToolHarness())
            {
                // Tầng 2 thuộc loại tầng đo từ gốc khác: Elevation 4000 nhưng cao độ hình học thật 5500 (tầng 1: 0 / 0). Tầng thật cao 5500 mm.
                h.Revit.Levels[1] = new LevelInfo(2, "Level 2", h.Revit.Mm(4000)) { ProjectElevation = h.Revit.Mm(5500) };
                h.Ok(RoomLayoutTools.CreateRoomLayout, "{\"level\":\"Level 1\",\"rooms\":[" + Room("A", 0, 0, 3000, 4000) + "]}");
                h.NewTurn();
                JsonValue ceiling = h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"]}")["ceilings"][0];
                Assert.Equal(5000, Num(ceiling["height_mm"]), 3); // 5500 − 500
                Assert.Equal(5000, Num(ceiling["z_mm"]), 3);
                // Trần cao 4800 vẫn thấp hơn tầng trên (5500): không được từ chối vì số Elevation (4000).
                h.NewTurn();
                Assert.Equal(4800, Num(h.Ok(CeilingTools.CreateCeiling, "{\"level\":\"Level 1\",\"rooms\":[\"A\"],\"height_mm\":4800}")["ceilings"][0]["height_mm"]), 3);
            }
        }
    }
}
