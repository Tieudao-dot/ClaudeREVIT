using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc1
{
    /// <summary>Đợt nâng cấp N1: <c>create_openings</c> (shaft, lỗ sàn / mái / trần, lỗ tường thẳng).</summary>
    public sealed class Nc1OpeningTests : IDisposable
    {
        private const string Square = "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":2000},{\"x_mm\":0,\"y_mm\":2000}]";

        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public void Shaft_FloorHole_AndWallHole_InOneCall_OneTransaction_WithRealSizes()
        {
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}");
            FakeElement floor = Floor();
            FakeElement wall = _h.Revit.AddWall(new XY(0, 10000), new XY(6000, 10000));
            _h.Revit.Committed.Clear();

            JsonValue result = _h.Ok(OpeningTools.CreateOpenings, "{\"openings\":["
                + "{\"kind\":\"shaft\",\"base_level\":\"Level 1\",\"top_level\":\"Level 3\",\"boundary\":" + Square + "},"
                + "{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":[{\"x_mm\":3000,\"y_mm\":3000},{\"x_mm\":3500,\"y_mm\":3000},{\"x_mm\":3500,\"y_mm\":3800}]},"
                + "{\"kind\":\"wall\",\"wall_id\":" + wall.Id + ",\"offset_mm\":2000,\"width_mm\":1200,\"height_mm\":1500,\"sill_mm\":900}]}");

            Assert.Equal(3, result["created"].AsInt64);
            JsonValue[] openings = result["openings"].Items.ToArray();
            Assert.Equal("shaft", openings[0]["kind"].AsString);
            Assert.Equal("Level 1 → Level 3", openings[0]["levels"].AsString);
            Assert.Equal(4, openings[0]["outline_area_m2"].AsDouble);
            Assert.Equal(8000, openings[0]["perimeter_mm"].AsDouble);
            Assert.Equal(floor.Id, openings[1]["host_id"].AsInt64);
            Assert.Equal(0.2, openings[1]["outline_area_m2"].AsDouble);
            Assert.Equal(1200, openings[2]["width_mm"].AsDouble);
            Assert.Equal(1500, openings[2]["height_mm"].AsDouble);
            Assert.Equal(900, openings[2]["sill_mm"].AsDouble);
            Assert.Equal(new[] { "AIchatREVIT: create_openings" }, _h.Revit.Committed);

            FakeElement shaft = _h.Revit.Elements.Single(e => e.Category == "Shaft Openings");
            Assert.Equal(1, shaft.LevelId);
            FakeElement hole = _h.Revit.Elements.Single(e => e.Category == "Rectangular Straight Wall Opening");
            Assert.Equal(wall.Id, hole.HostId);
            Assert.Equal(1400, _h.Revit.Nc1ToMm(hole.Start.X), 1);
            Assert.Equal(2600, _h.Revit.Nc1ToMm(hole.End.X), 1);

            // Cổng đếm 3 lỗ mở và kiểm quyền sửa hai phần tử chủ (sàn, tường).
            Assert.Equal(3, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void Opening_HostsOwnedByAnotherUser_AreRefusedBeforeWriting()
        {
            FakeElement floor = Floor();
            _h.Revit.OwnedByOthers[floor.Id] = "lan";
            string error = _h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":" + Square + "}]}");
            Assert.Contains("lan", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Opening_WrongKeysTooSmallOutOfWallWrongHostOrLevels_AreRefused_ModelUnchanged()
        {
            FakeElement floor = Floor();
            FakeElement wall = _h.Revit.AddWall(new XY(0, 10000), new XY(6000, 10000));
            FakeElement curved = _h.Revit.AddWall(new XY(0, 20000), new XY(6000, 20000));
            curved.Extra["nc1.curved"] = true;
            FakeElement stacked = _h.Revit.AddWall(new XY(0, 30000), new XY(6000, 30000));
            stacked.Extra["nc1.stacked"] = true;
            string before = _h.Revit.Fingerprint();
            string Wall(long id, string rest) => "{\"openings\":[{\"kind\":\"wall\",\"wall_id\":" + id + "," + rest + "}]}";

            Assert.Contains("needs \"boundary\"", _h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"floor\",\"host_id\":" + floor.Id + "}]}"));
            Assert.Contains("is not used by kind=wall", _h.Fail(OpeningTools.CreateOpenings, Wall(wall.Id, "\"offset_mm\":2000,\"width_mm\":900,\"height_mm\":2000,\"boundary\":" + Square)));
            Assert.Contains("at least 50 mm", _h.Fail(OpeningTools.CreateOpenings, Wall(wall.Id, "\"offset_mm\":2000,\"width_mm\":49,\"height_mm\":2000")));
            Assert.Contains("at least 50 mm", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":40},{\"x_mm\":0,\"y_mm\":40}]}]}"));
            Assert.Contains("6000 mm long", _h.Fail(OpeningTools.CreateOpenings, Wall(wall.Id, "\"offset_mm\":5800,\"width_mm\":900,\"height_mm\":2000")));
            Assert.Contains("only 3000 mm high", _h.Fail(OpeningTools.CreateOpenings, Wall(wall.Id, "\"offset_mm\":2000,\"width_mm\":900,\"height_mm\":2500,\"sill_mm\":900")));
            Assert.Contains("curved", _h.Fail(OpeningTools.CreateOpenings, Wall(curved.Id, "\"offset_mm\":2000,\"width_mm\":900,\"height_mm\":2000")));
            Assert.Contains("stacked", _h.Fail(OpeningTools.CreateOpenings, Wall(stacked.Id, "\"offset_mm\":2000,\"width_mm\":900,\"height_mm\":2000")));
            Assert.Contains("not a wall", _h.Fail(OpeningTools.CreateOpenings, Wall(floor.Id, "\"offset_mm\":2000,\"width_mm\":900,\"height_mm\":2000")));
            Assert.Contains("Use kind=wall", _h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"floor\",\"host_id\":" + wall.Id + ",\"boundary\":" + Square + "}]}"));
            Assert.Contains("does not exist", _h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"floor\",\"host_id\":424242,\"boundary\":" + Square + "}]}"));
            Assert.Contains("must be above base_level", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"shaft\",\"base_level\":\"Level 2\",\"top_level\":\"Level 1\",\"boundary\":" + Square + "}]}"));
            Assert.Contains("crosses itself", _h.Fail(OpeningTools.CreateOpenings,
                "{\"openings\":[{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":2000},{\"x_mm\":2000,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":2000}]}]}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void Opening_FailureAtTheSecondHole_RollsBackTheFirst()
        {
            FakeElement floor = Floor();
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAtWrite = 2;
            string hole = "{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":" + Square + "}";
            _h.Fail(OpeningTools.CreateOpenings, "{\"openings\":[" + hole + "," + hole + "]}");
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(new[] { "AIchatREVIT: create_openings" }, _h.Revit.RolledBack);
        }

        [Fact]
        public void Opening_SixtyHoles_AreAskedFirst_ThenOneUndoRemovesThemAll()
        {
            FakeElement floor = Floor();
            string before = _h.Revit.Fingerprint();
            var holes = new List<string>();
            for (int i = 0; i < 60; i++)
            {
                int x = i * 150;
                holes.Add("{\"kind\":\"floor\",\"host_id\":" + floor.Id + ",\"boundary\":[{\"x_mm\":" + x + ",\"y_mm\":0},{\"x_mm\":" + (x + 100)
                    + ",\"y_mm\":0},{\"x_mm\":" + (x + 100) + ",\"y_mm\":100},{\"x_mm\":" + x + ",\"y_mm\":100}]}");
            }

            JsonValue result = _h.Ok(OpeningTools.CreateOpenings, "{\"openings\":[" + string.Join(",", holes) + "]}");
            Assert.Equal(60, result["created"].AsInt64);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(60, asked.ElementCount);
            Assert.Equal(new[] { floor.Id }, asked.ElementIds);
            Assert.Equal("AIchatREVIT: create_openings", _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void Opening_MovesWithItsWall_AndIsDeletedWithIt()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(OpeningTools.CreateOpenings, "{\"openings\":[{\"kind\":\"wall\",\"wall_id\":" + wall.Id + ",\"offset_mm\":3000,\"width_mm\":1000,\"height_mm\":1000}]}");
            FakeElement hole = _h.Revit.Elements.Single(e => e.HostId == wall.Id);
            _h.Ok(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":1000}");
            Assert.Equal(1000, _h.Revit.Nc1ToMm(hole.Start.Y), 1);
            Assert.Empty(_h.Ok(ToolNames.ListElements, "{\"category\":\"family\"}")["elements"].Items);
        }

        private FakeElement Floor()
        {
            FakeElement floor = _h.Revit.AddElement("Floors", "Floor: Generic 150mm", 1);
            floor.Boundary = new List<XY> { P(0, 0), P(10000, 0), P(10000, 10000), P(0, 10000) };
            return floor;
        }

        private XY P(double x, double y) => new XY(_h.Revit.Mm(x), _h.Revit.Mm(y));
    }
}
