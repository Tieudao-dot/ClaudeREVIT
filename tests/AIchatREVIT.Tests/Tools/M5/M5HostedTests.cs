using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M5
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: <c>place_hosted_families</c> trên Revit giả. Tường: vị trí theo khoảng cách từ đầu tường, cao độ từ
    /// chân tường, mặt ngoài / trong; sàn (mặt trên), trần (mặt dưới): theo điểm mặt bằng. Điểm ngoài chủ bị từ chối trước khi ghi;
    /// family theo tầng chỉ sang <c>place_family_instance</c>; một bước Ctrl+Z cho cả lần đặt.
    /// </summary>
    public sealed class M5HostedTests : IDisposable
    {
        private const string Lamp = "M_Wall Lamp: Standard";

        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        private static string Id(FakeElement element) => element.Id.ToString(CultureInfo.InvariantCulture);

        private static string Place(string type, params string[] instances) =>
            "{\"family_type\":\"" + type + "\",\"instances\":[" + string.Join(",", instances) + "]}";

        [Fact]
        public void OnAWall_AlongAndElevation_OneUndoStep_ReturnsActualValues()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = _h.Revit.Fingerprint();

            JsonValue result = _h.Ok(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp,
                "{\"host_id\":" + Id(wall) + ",\"along_mm\":1500,\"elevation_mm\":1800}",
                "{\"host_id\":" + Id(wall) + ",\"along_mm\":4500,\"elevation_mm\":1800,\"side\":\"interior\"}"));

            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal("hosted", result["placement"].AsString);
            List<JsonValue> items = result["instances"].Items.ToList();
            Assert.Equal(new double?[] { 1500, 4500 }, items.Select(i => i["location"]["x_mm"].AsDouble));
            Assert.All(items, i => Assert.Equal(0, i["location"]["y_mm"].AsDouble));
            Assert.All(items, i => Assert.Equal(1800, i["elevation_mm"].AsDouble));
            Assert.All(items, i => Assert.Equal("wall", i["host"].AsString));
            Assert.Equal(new[] { "exterior", "interior" }, items.Select(i => i["side"].AsString));

            List<FakeElement> placed = _h.Revit.Elements.Where(e => e.HostId == wall.Id).ToList();
            Assert.Equal(2, placed.Count);
            Assert.All(placed, e => Assert.Equal(_h.Revit.Mm(1800), e.Z, 9));
            Assert.Equal(new[] { ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies) }, _h.Revit.Committed);
            Assert.Equal(2, _h.Log.Last.ElementCount);
            Assert.Empty(_h.Confirmation.Asked);

            Assert.Equal(ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies), _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void OnAWall_OutsideTheWall_IsRefusedBeforeAnyWrite()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(3000, 0));
            string before = _h.Revit.Fingerprint();

            Assert.Contains("beyond the end of wall", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":3001}")));
            Assert.Contains("3000 mm long", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":3001}")));
            Assert.Contains("3000 mm high", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":100,\"elevation_mm\":3100}")));
            Assert.Contains("outside wall", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":100,\"elevation_mm\":-1}")));
            Assert.Contains("along_mm is required", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"elevation_mm\":100}")));
            Assert.Contains("x_mm does not apply", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":100,\"x_mm\":1,\"y_mm\":1}")));
            Assert.Contains("rotation_deg does not apply", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":100,\"rotation_deg\":90}")));

            // Một mục sai trong danh sách: cả lệnh bị từ chối, mục đúng cũng không đặt.
            string error = _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp,
                "{\"host_id\":" + Id(wall) + ",\"along_mm\":100}", "{\"host_id\":" + Id(wall) + ",\"along_mm\":9000}"));
            Assert.StartsWith("instances[1]", error);

            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CurvedWalls_MissingHosts_AndOtherElements_AreRefused()
        {
            FakeElement curved = _h.Revit.AddWall(new XY(0, 0), new XY(3000, 0));
            _h.Revit.M5MakeCurved(curved);
            FakeElement grid = _h.Revit.AddElement("Grids", "A", null, new XY(0, 0), new XY(1, 1));

            Assert.Contains("curved", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(curved) + ",\"along_mm\":100}")));
            Assert.Contains("does not exist", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":987654,\"along_mm\":100}")));
            Assert.Contains("not a wall, floor or ceiling", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(grid) + ",\"x_mm\":0,\"y_mm\":0}")));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void LevelBasedDoorAndColumnTypes_PointToTheRightTool()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(3000, 0));
            string at = "{\"host_id\":" + Id(wall) + ",\"along_mm\":100}";
            Assert.Contains("use place_family_instance", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place("M_Table: 1525 x 762mm", at)));
            Assert.Contains("place_door_window (kind=door)", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place("M_Single-Flush: 0915 x 2134mm", at)));
            Assert.Contains("place_door_window (kind=window)", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place("M_Fixed: 0915 x 1220mm", at)));
            Assert.Contains("place_columns", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place("M_Rectangular Column: 457 x 457mm", at)));
            Assert.Contains("list_types", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place("No Such Family: X", at)));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void OnFloorsAndCeilings_PointMustBeInsideTheOutline()
        {
            FakeElement floor = _h.Revit.M5AddSlab("Floors", new[] { new XY(0, 0), new XY(5000, 0), new XY(5000, 4000), new XY(0, 4000) });
            FakeElement ceiling = _h.Revit.M5AddSlab("Ceilings", new[] { new XY(0, 0), new XY(5000, 0), new XY(5000, 4000), new XY(0, 4000) }, 2700);
            TypeInfo light = _h.Revit.AddType(TypeKind.Family, "M_Ceiling Light - Flat Round", "60W", "Lighting Fixtures");
            light.Placement = PlacementKind.WorkPlane;
            string type = light.FullName;

            JsonValue result = _h.Ok(HostedFamilyTools.PlaceHostedFamilies, Place(type,
                "{\"host_id\":" + Id(ceiling) + ",\"x_mm\":2500,\"y_mm\":2000,\"rotation_deg\":90}",
                "{\"host_id\":" + Id(floor) + ",\"x_mm\":5000,\"y_mm\":4000}"));
            List<JsonValue> items = result["instances"].Items.ToList();
            Assert.Equal("work_plane", result["placement"].AsString);
            Assert.Equal(new[] { "ceiling", "floor" }, items.Select(i => i["host"].AsString));
            Assert.Equal(2700, items[0]["z_mm"].AsDouble);
            Assert.Equal(0, items[1]["z_mm"].AsDouble);
            Assert.Equal(2500, items[0]["location"]["x_mm"].AsDouble);
            Assert.True(items[0]["along_mm"].IsMissing);
            Assert.Single(_h.Revit.Committed);

            string error = _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(type, "{\"host_id\":" + Id(floor) + ",\"x_mm\":5001,\"y_mm\":100}"));
            Assert.Contains("is outside floor", error);
            Assert.Contains("(0, 0) to (5000, 4000) mm", error);
            Assert.Contains("x_mm and y_mm are required", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(type, "{\"host_id\":" + Id(floor) + "}")));
            Assert.Contains("give both x_mm and y_mm", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(type, "{\"host_id\":" + Id(floor) + ",\"x_mm\":1}")));
            Assert.Contains("along_mm does not apply", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(type, "{\"host_id\":" + Id(floor) + ",\"x_mm\":1,\"y_mm\":1,\"along_mm\":1}")));
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void Inside_CountsHoles_AndEdges()
        {
            var outer = new List<XY> { new XY(0, 0), new XY(10, 0), new XY(10, 10), new XY(0, 10) };
            var hole = new List<XY> { new XY(4, 4), new XY(6, 4), new XY(6, 6), new XY(4, 6) };
            var face = new List<IReadOnlyList<XY>> { outer, hole };
            Assert.True(HostedFamilyTools.Inside(face, new XY(1, 1)));
            Assert.False(HostedFamilyTools.Inside(face, new XY(5, 5)));
            Assert.True(HostedFamilyTools.Inside(face, new XY(4, 5))); // trên cạnh lỗ: vẫn trên mặt
            Assert.True(HostedFamilyTools.Inside(face, new XY(10, 5)));
            Assert.False(HostedFamilyTools.Inside(face, new XY(10.0001, 5)));
            Assert.False(HostedFamilyTools.Inside(new List<IReadOnlyList<XY>>(), new XY(0, 0)));
        }

        [Fact]
        public void ManyInstances_AskFirst_AndAFailureHalfwayRollsBackEverything()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(60000, 0));
            string many = Place(Lamp, Enumerable.Range(0, SafetyLimits.ConfirmAboveElementCount + 1)
                .Select(i => "{\"host_id\":" + Id(wall) + ",\"along_mm\":" + (i * 100) + "}").ToArray());
            _h.Confirmation.Answer = false;
            _h.Fail(HostedFamilyTools.PlaceHostedFamilies, many);
            Assert.Equal(SafetyLimits.ConfirmAboveElementCount + 1, Assert.Single(_h.Confirmation.Asked).ElementCount);
            Assert.Empty(_h.Revit.Committed);

            _h.NewTurn();
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAtWrite = 2;
            _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(Lamp, "{\"host_id\":" + Id(wall) + ",\"along_mm\":100}", "{\"host_id\":" + Id(wall) + ",\"along_mm\":200}"));
            Assert.Equal(new[] { ToolNames.TransactionName(HostedFamilyTools.PlaceHostedFamilies) }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void TooManyInstances_AreRefusedBySchema()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(60000, 0));
            string many = Place(Lamp, Enumerable.Range(0, ToolLimits.MaxHostedInstances + 1)
                .Select(i => "{\"host_id\":" + Id(wall) + ",\"along_mm\":" + (i * 10) + "}").ToArray());
            Assert.Contains("instances", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, many));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }
    }
}
