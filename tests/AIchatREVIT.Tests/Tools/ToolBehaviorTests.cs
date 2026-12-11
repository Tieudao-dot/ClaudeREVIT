using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// 13 lệnh chạy với Revit giả: kết quả đúng (mm), mọi chiều dài đi qua bộ đổi đơn vị, mỗi lệnh ghi đúng một
    /// Transaction tên "AIchatREVIT: &lt;lệnh&gt;", lỗi giữa chừng thì rollback, mọi lời gọi Revit ở luồng chính.
    /// </summary>
    public class ToolBehaviorTests : IDisposable
    {
        private const double K = FakeUnits.Length;
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ----- đọc -----

        [Fact]
        public void GetModelInfo_ReportsLevelsInMm_AndOpensNoTransaction()
        {
            JsonValue info = _h.Ok(ToolNames.GetModelInfo, "{}");
            Assert.Equal("Project1", info["document"].AsString);
            Assert.Equal(4000, info["levels"][1]["elevation_mm"].AsDouble);
            Assert.Equal(4000, info["levels"][0]["height_to_next_mm"].AsDouble);
            Assert.Contains("millimetres", info["units"].AsString);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ListLevels_SortsByElevation()
        {
            _h.Revit.Levels.Insert(0, new LevelInfo(9, "Basement", _h.Revit.Mm(-3000)));
            JsonValue result = _h.Ok(ToolNames.ListLevels, "{}");
            Assert.Equal(new[] { "Basement", "Level 1", "Level 2" }, result["levels"].Items.Select(l => l["name"].AsString));
            Assert.Equal(-3000, result["levels"][0]["elevation_mm"].AsDouble);
        }

        [Fact]
        public void ListTypes_FiltersAndLimits()
        {
            JsonValue walls = _h.Ok(ToolNames.ListTypes, "{\"kind\":\"wall\"}");
            Assert.Equal(3, walls["total"].AsInt64);
            Assert.Equal(200, walls["types"].Items.Single(t => t["name"].AsString == "Basic Wall: Generic - 200mm")["thickness_mm"].AsDouble);

            JsonValue filtered = _h.Ok(ToolNames.ListTypes, "{\"kind\":\"wall\",\"name_contains\":\"brick\",\"limit\":1}");
            Assert.Equal("Basic Wall: Exterior - Brick", filtered["types"][0]["name"].AsString);

            JsonValue limited = _h.Ok(ToolNames.ListTypes, "{\"kind\":\"wall\",\"limit\":1}");
            Assert.Equal(1, limited["returned"].AsInt64);
            Assert.True(limited["note"].HasValue);

            JsonValue families = _h.Ok(ToolNames.ListTypes, "{\"kind\":\"family\"}");
            Assert.Equal("one_level", families["types"].Items.Single(t => t["name"].AsString == "M_Table: 1525 x 762mm")["placement"].AsString);
            Assert.Equal(false, families["types"].Items.Single(t => t["name"].AsString == "M_Wall Lamp: Standard")["placeable"].AsBoolean);
        }

        [Fact]
        public void GetSelection_ListsSelectedElements()
        {
            Assert.Equal("Nothing is selected in Revit.", _h.Ok(ToolNames.GetSelection, "{}")["note"].AsString);
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(1000, 0));
            _h.Revit.Selection.Add(wall.Id);
            JsonValue result = _h.Ok(ToolNames.GetSelection, "{\"limit\":10}");
            Assert.Equal(1, result["total"].AsInt64);
            Assert.Equal(wall.Id, result["elements"][0]["id"].AsInt64);
            Assert.Equal("Walls", result["elements"][0]["category"].AsString);
            Assert.Equal("Level 1", result["elements"][0]["level"].AsString);
        }

        // ----- tầng, trục -----

        [Fact]
        public void CreateLevel_ConvertsElevation_AndRejectsDuplicateNames()
        {
            JsonValue result = _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"},{\"elevation_mm\":11500}]}");
            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(8000 * K, _h.Revit.Levels.Single(l => l.Name == "Level 3").Elevation, 9);
            Assert.Equal(11500, result["levels"][1]["elevation_mm"].AsDouble);
            Assert.Equal(new[] { "AIchatREVIT: create_level" }, _h.Revit.Committed);

            string error = _h.Fail(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":\"level 1\"}]}");
            Assert.Contains("already exists", error);
            string twice = _h.Fail(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":\"A\"},{\"elevation_mm\":9500,\"name\":\"a\"}]}");
            Assert.Contains("used twice", twice);
            string bad = _h.Fail(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":9000,\"name\":\"L:1\"}]}");
            Assert.Contains("does not allow", bad);
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void CreateGrids_Rectangular5x4_At6m()
        {
            // Kịch bản checklist: lưới 5 x 4 trục, bước 6 m.
            JsonValue result = _h.Ok(ToolNames.CreateGrids,
                "{\"rectangular\":{\"x_spacings_mm\":[6000,6000,6000,6000],\"y_spacings_mm\":[6000,6000,6000]}}");
            Assert.Equal(9, result["created"].AsInt64);
            string[] names = result["grids"].Items.Select(g => g["name"].AsString!).ToArray();
            Assert.Equal(new[] { "1", "2", "3", "4", "5", "A", "B", "C", "D" }, names);

            // Trục số dài 3 x 6000 + 2 x 1500 = 21 000 mm; trục chữ dài 4 x 6000 + 2 x 1500 = 27 000 mm.
            Assert.All(result["grids"].Items.Take(5), g => Assert.Equal(21000, g["length_mm"].AsDouble));
            Assert.All(result["grids"].Items.Skip(5), g => Assert.Equal(27000, g["length_mm"].AsDouble));
            JsonValue grid5 = result["grids"][4];
            Assert.Equal(24000, grid5["start"]["x_mm"].AsDouble);
            Assert.Equal(-1500, grid5["start"]["y_mm"].AsDouble);
            Assert.Equal(19500, grid5["end"]["y_mm"].AsDouble);

            FakeElement stored = _h.Revit.Elements.Single(e => e.Category == "Grids" && e.Name == "5");
            Assert.Equal(24000 * K, stored.Start.X, 9);
            Assert.Equal(new[] { "AIchatREVIT: create_grids" }, _h.Revit.Committed);
        }

        [Fact]
        public void CreateGrids_ChecksNamesAndModes()
        {
            _h.Revit.GridNames.Add("A");
            string clash = _h.Fail(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000],\"y_spacings_mm\":[6000]}}");
            Assert.Contains("already used", clash);
            Assert.Contains("first_letter", clash);

            JsonValue ok = _h.Ok(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000],\"y_spacings_mm\":[6000],\"first_letter\":\"H\",\"first_number\":7}}");
            Assert.Equal(new[] { "7", "8", "H", "J" }, ok["grids"].Items.Select(g => g["name"].AsString));

            Assert.Contains("exactly one of", _h.Fail(ToolNames.CreateGrids, "{}"));
            Assert.Contains("not both", _h.Fail(ToolNames.CreateGrids,
                "{\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":5000}}],\"rectangular\":{\"x_spacings_mm\":[1000],\"y_spacings_mm\":[1000]}}"));
            Assert.Contains("shorter than", _h.Fail(ToolNames.CreateGrids, "{\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5,\"y_mm\":0}}]}"));
            Assert.Contains("not a valid grid letter", _h.Fail(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[1000],\"y_spacings_mm\":[1000],\"first_letter\":\"I\"}}"));
            Assert.Contains("at most", _h.Fail(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[" + string.Join(",", Enumerable.Repeat("1000", 60))
                + "],\"y_spacings_mm\":[" + string.Join(",", Enumerable.Repeat("1000", 60)) + "]}}"));
            Assert.Single(_h.Revit.Committed);
        }

        // ----- tường -----

        [Fact]
        public void CreateWalls_ClosedPolyline_UpToNextLevel()
        {
            JsonValue result = _h.Ok(ToolNames.CreateWalls,
                "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":24000,\"y_mm\":0},{\"x_mm\":24000,\"y_mm\":18000},{\"x_mm\":0,\"y_mm\":18000}]}}");
            Assert.Equal(4, result["created"].AsInt64);
            Assert.Equal(new double?[] { 24000, 18000, 24000, 18000 }, result["walls"].Items.Select(w => w["length_mm"].AsDouble));
            Assert.All(result["walls"].Items, w => Assert.Equal(4000, w["height_mm"].AsDouble));
            Assert.All(result["walls"].Items, w => Assert.Equal(200, w["thickness_mm"].AsDouble));
            Assert.Contains("Level 2", result["height_source"].AsString);
            Assert.Equal("Basic Wall: Generic - 200mm", result["wall_type"].AsString);
            Assert.Equal(new[] { "AIchatREVIT: create_walls" }, _h.Revit.Committed);

            Assert.All(_h.Revit.Elements, w => Assert.Equal(2, w.TopLevelId)); // gắn đỉnh vào Level 2 (Top Constraint)
            FakeElement last = _h.Revit.Elements.Last(e => e.Category == "Walls");
            Assert.Equal(new XY(0, 18000 * K), last.Start);
            Assert.Equal(new XY(0, 0), last.End);
        }

        [Fact]
        public void CreateWalls_HeightAndDefaults()
        {
            JsonValue fixedHeight = _h.Ok(ToolNames.CreateWalls,
                "{\"level\":\"Level 1\",\"wall_type\":\"Exterior - Brick\",\"height_mm\":2700,\"base_offset_mm\":100,\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Equal(2700, fixedHeight["walls"][0]["height_mm"].AsDouble);
            Assert.Equal(100, fixedHeight["base_offset_mm"].AsDouble);
            Assert.Equal(300, fixedHeight["walls"][0]["thickness_mm"].AsDouble);
            FakeElement wall = _h.Revit.Elements.Single(e => e.Category == "Walls");
            Assert.Null(wall.TopLevelId);
            Assert.Equal(2700 * K, wall.Value, 9);
            Assert.Equal(100 * K, (double)wall.Params["Base Offset"].Value!, 9);

            // Tầng trên cùng: không có tầng cao hơn → chiều cao mặc định (số chờ duyệt).
            JsonValue top = _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Equal(ToolDefaults.WallHeightMm, top["walls"][0]["height_mm"].AsDouble);
            Assert.Contains("default height", top["height_source"].AsString);
        }

        [Fact]
        public void CreateWalls_ErrorsListWhatExists()
        {
            string level = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Tầng 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Contains("\"Level 1 (0 mm)\"", level);
            Assert.Contains("list_levels", level);

            string type = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"wall_type\":\"Wall 220\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Contains("Basic Wall: Exterior - Brick", type);
            Assert.Contains("list_types", type);

            string ambiguous = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"wall_type\":\"Generic - 200mm\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Contains("more than one", ambiguous);

            string topBelow = _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"top_level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Contains("not above", topBelow);

            Assert.Contains("not both", _h.Fail(ToolNames.CreateWalls,
                "{\"level\":\"Level 1\",\"height_mm\":3000,\"top_level\":\"Level 2\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}"));
            Assert.Contains("exactly one of", _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\"}"));
            Assert.Contains("shorter than", _h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"polyline\":{\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":0}]}}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.Elements);
        }

        [Fact]
        public void CreateWalls_FailureMidway_RollsBackEverything()
        {
            _h.Revit.FailAtWrite = 3;
            string error = _h.Fail(ToolNames.CreateWalls,
                "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":5000},{\"x_mm\":0,\"y_mm\":5000}]}}");
            Assert.Contains("thứ 3", error);
            Assert.Empty(_h.Revit.Elements);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(new[] { "AIchatREVIT: create_walls" }, _h.Revit.RolledBack);

            _h.Revit.FailWithUnexpected = true;
            string unexpected = _h.Fail(ToolNames.CreateWalls,
                "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":5000}]}}");
            Assert.Contains("rolled back", unexpected);
            Assert.Empty(_h.Revit.Elements);
        }

        [Fact]
        public void Warnings_AreReturnedToClaude()
        {
            _h.Revit.WarningsToReport.Add("Highlighted walls overlap.");
            JsonValue result = _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            Assert.Equal("Highlighted walls overlap.", result["warnings"][0].AsString);
            Assert.Contains("Ctrl+Z", result["undo"].AsString);
        }

        // ----- sàn -----

        [Fact]
        public void CreateFloor_ReportsArea_AndNormalisesOrientation()
        {
            // Liệt kê theo chiều kim đồng hồ, lặp điểm đầu ở cuối: lệnh tự bỏ điểm lặp và đảo chiều.
            JsonValue result = _h.Ok(ToolNames.CreateFloor,
                "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":4000},{\"x_mm\":6000,\"y_mm\":4000},{\"x_mm\":6000,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":0}],\"offset_mm\":-50}");
            Assert.Equal(24, result["area_m2"].AsDouble);
            Assert.Equal(24, result["outline_area_m2"].AsDouble);
            Assert.Equal(20000, result["perimeter_mm"].AsDouble);
            Assert.Equal(4, result["corners"].AsInt64);
            Assert.Equal(-50, result["offset_mm"].AsDouble);
            Assert.Equal("Floor: Generic 150mm", result["floor_type"].AsString);
            FakeElement floor = _h.Revit.Elements.Single(e => e.Category == "Floors");
            Assert.True(PlanGeometry.SignedArea(floor.Boundary) > 0);
            Assert.Equal(-50 * K, floor.Value, 9);
        }

        [Fact]
        public void CreateFloor_RejectsBadOutlines()
        {
            Assert.Contains("crosses itself", _h.Fail(ToolNames.CreateFloor,
                "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":5000},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":5000}]}"));
            Assert.Contains("almost no area", _h.Fail(ToolNames.CreateFloor,
                "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0}]}"));
            Assert.Contains("closer than", _h.Fail(ToolNames.CreateFloor,
                "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":1},{\"x_mm\":0,\"y_mm\":4000}]}"));
            _h.Revit.DefaultTypes.Remove(TypeKind.Floor);
            Assert.Contains("no default floor type", _h.Fail(ToolNames.CreateFloor,
                "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":4000}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        // ----- cột, cửa, family -----

        [Fact]
        public void PlaceColumns_HeightFromTopLevelOrHeight()
        {
            JsonValue toLevel = _h.Ok(ToolNames.PlaceColumns,
                "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0,\"rotation_deg\":90}]}");
            Assert.Equal(2, toLevel["created"].AsInt64);
            Assert.All(toLevel["columns"].Items, c => Assert.Equal(4000, c["height_mm"].AsDouble));
            Assert.Equal(6000, toLevel["columns"][1]["location"]["x_mm"].AsDouble);
            FakeElement rotated = _h.Revit.Elements.Last();
            Assert.Equal(90 * FakeUnits.Angle, (double)rotated.Params["Rotation"].Value!, 9);

            JsonValue byHeight = _h.Ok(ToolNames.PlaceColumns,
                "{\"level\":\"Level 1\",\"column_type\":\"M_Rectangular Column: 457 x 457mm\",\"height_mm\":3200,\"base_offset_mm\":200,\"points\":[{\"x_mm\":0,\"y_mm\":0}]}");
            Assert.Equal(3200, byHeight["columns"][0]["height_mm"].AsDouble);
            Assert.Equal(2, _h.Revit.Committed.Count);
            Assert.All(_h.Revit.Committed, name => Assert.Equal("AIchatREVIT: place_columns", name));
        }

        [Fact]
        public void PlaceDoorWindow_PositionsAlongWall()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            JsonValue doors = _h.Ok(ToolNames.PlaceDoorWindow,
                "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            Assert.Equal(1500, doors["doors"][0]["location"]["x_mm"].AsDouble);
            Assert.Equal(wall.Id, doors["doors"][0]["wall_id"].AsInt64);

            JsonValue windows = _h.Ok(ToolNames.PlaceDoorWindow,
                "{\"kind\":\"window\",\"type\":\"M_Fixed: 0915 x 1220mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":4000,\"sill_height_mm\":850}]}");
            Assert.Equal(850, windows["windows"][0]["sill_height_mm"].AsDouble);

            string wrongKind = _h.Fail(ToolNames.PlaceDoorWindow, "{\"kind\":\"window\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":10}]}");
            Assert.Contains("M_Fixed: 0915 x 1220mm", wrongKind);
            Assert.Contains("beyond", _h.Fail(ToolNames.PlaceDoorWindow,
                "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":7000}]}"));
        }

        [Fact]
        public void PlaceFamilyInstance_OnlyLevelBased_AndRedirectsDoors()
        {
            JsonValue result = _h.Ok(ToolNames.PlaceFamilyInstance,
                "{\"family_type\":\"M_Table: 1525 x 762mm\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":1000,\"y_mm\":2000,\"offset_mm\":300}]}");
            Assert.Equal(1000, result["instances"][0]["location"]["x_mm"].AsDouble);
            Assert.Equal(300 * K, _h.Revit.Elements.Last().Value, 9);

            Assert.Contains("place_door_window", _h.Fail(ToolNames.PlaceFamilyInstance,
                "{\"family_type\":\"M_Single-Flush: 0915 x 2134mm\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":0,\"y_mm\":0}]}"));
            Assert.Contains("place_columns", _h.Fail(ToolNames.PlaceFamilyInstance,
                "{\"family_type\":\"300 x 450mm\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":0,\"y_mm\":0}]}"));
            Assert.Contains("hosted", _h.Fail(ToolNames.PlaceFamilyInstance,
                "{\"family_type\":\"M_Wall Lamp: Standard\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":0,\"y_mm\":0}]}"));
        }

        // ----- sửa, xoá -----

        [Fact]
        public void SetParameter_ConvertsByKind_AllOrNothing()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            JsonValue result = _h.Ok(ToolNames.SetParameter,
                "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Unconnected Height\",\"value\":2800},"
                + "{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"AI\"}]}");
            Assert.Equal(2, result["changed"].AsInt64);
            Assert.Equal(2800 * K, (double)wall.Params["Unconnected Height"].Value!, 9);
            Assert.Equal("AI", wall.Params["Comments"].Value);

            // Thay đổi thứ hai sai → không đổi gì cả (kiểm hết trước khi mở Transaction).
            string error = _h.Fail(ToolNames.SetParameter,
                "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Comments\",\"value\":\"new\"},"
                + "{\"element_id\":" + wall.Id + ",\"parameter\":\"Unconnected Height\",\"value\":\"tall\"}]}");
            Assert.Contains("millimetres", error);
            Assert.Equal("AI", wall.Params["Comments"].Value);
            Assert.Single(_h.Revit.Committed);

            Assert.Contains("Comments", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + wall.Id + ",\"parameter\":\"Commnets\",\"value\":\"x\"}]}"));
            Assert.Contains("does not exist", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":999,\"parameter\":\"Comments\",\"value\":\"x\"}]}"));
        }

        [Fact]
        public void ParameterConversion_CoversEveryKind()
        {
            var units = new FakeUnits();
            ParameterSetting Convert(ParameterKind kind, string json) =>
                ParameterConversion.Convert(new ParameterInfo("P", kind, false, "1:100"), JsonParser.Parse(json), units, "v");

            Assert.Equal(1500 * K, Convert(ParameterKind.Length, "1500").Number!.Value, 9);
            Assert.Equal(45 * FakeUnits.Angle, Convert(ParameterKind.Angle, "45").Number!.Value, 9);
            Assert.Equal(2 * FakeUnits.Area, Convert(ParameterKind.Area, "2").Number!.Value, 9);
            Assert.Equal(3 * FakeUnits.Volume, Convert(ParameterKind.Volume, "3").Number!.Value, 9);
            Assert.Equal(0.5, Convert(ParameterKind.Number, "0.5").Number);
            Assert.Equal(1, Convert(ParameterKind.YesNo, "true").Integer);
            Assert.Equal(0, Convert(ParameterKind.YesNo, "0").Integer);
            Assert.Equal(7, Convert(ParameterKind.Integer, "7").Integer);
            Assert.Equal(12, Convert(ParameterKind.ElementId, "12").Integer);
            Assert.Equal("abc", Convert(ParameterKind.Text, "\"abc\"").Text);
            Assert.Equal("12.5", Convert(ParameterKind.Text, "12.5").Text);
            Assert.Equal("1:50", Convert(ParameterKind.OtherDouble, "\"1:50\"").Text);

            Assert.Throws<ToolException>(() => Convert(ParameterKind.Length, "\"1500\""));
            Assert.Throws<ToolException>(() => Convert(ParameterKind.YesNo, "2"));
            Assert.Throws<ToolException>(() => Convert(ParameterKind.Integer, "1.5"));
            Assert.Throws<ToolException>(() => Convert(ParameterKind.Text, "true"));
            Assert.Throws<ToolException>(() => Convert(ParameterKind.OtherDouble, "3"));
            Assert.Throws<ToolException>(() => Convert(ParameterKind.Unsupported, "3"));
        }

        [Fact]
        public void SetParameter_ReadOnly_IsRefused()
        {
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
            long id = _h.Revit.Elements.Single().Id;
            Assert.Contains("read-only", _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + id + ",\"parameter\":\"Area\",\"value\":1}]}"));
        }

        [Fact]
        public void DeleteElements_AsksFirst_DeclineLeavesModelUnchanged()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            int before = _h.Revit.Elements.Count;

            _h.Confirmation.Answer = false;
            string declined = _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");
            Assert.Equal(ToolErrors.DeleteDeclined, declined);
            Assert.Equal(before, _h.Revit.Elements.Count);
            Assert.Single(_h.Confirmation.Asked);
            Assert.True(_h.Confirmation.Asked[0].Destructive);
            Assert.Equal(new[] { "Walls: 1" }, _h.Confirmation.Asked[0].Details);
            Assert.DoesNotContain("AIchatREVIT: delete_elements", _h.Revit.Committed);

            _h.Confirmation.Answer = true;
            JsonValue deleted = _h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");
            Assert.Equal(1, deleted["requested"].AsInt64);
            Assert.Equal(2, deleted["deleted_total"].AsInt64);
            Assert.Contains("dependent", deleted["note"].AsString);
            Assert.Empty(_h.Revit.Elements);
            Assert.Equal("AIchatREVIT: delete_elements", _h.Revit.Committed.Last());
        }

        [Fact]
        public void DeleteElements_MissingOrRepeatedIds_DeleteNothing_AndDoNotAsk()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            Assert.Contains("999", _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + ",999]}"));
            Assert.Contains("more than once", _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "," + wall.Id + "]}"));
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Single(_h.Revit.Elements);
        }

        // ----- tài liệu, bận, lệnh lạ -----

        [Theory]
        [InlineData("no-document")]
        [InlineData("family")]
        [InlineData("read-only")]
        public void DocumentProblems_StopEveryWriteTool(string problem)
        {
            _h.Revit.Problem = problem == "no-document" ? ToolErrors.NoDocument : problem == "family" ? ToolErrors.FamilyDocument : ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = problem == "read-only";
            // Đợt nâng cấp N0: mẫu nào chỉ để kiểm schema (có cả hai khoá loại trừ nhau, lệnh tự từ chối trước khi tới Revit) thì
            // bỏ qua theo chính lệnh, thay cho danh sách viết cứng; với 16 lệnh có từ trước, đúng bốn mẫu đó như trước.
            var skipped = new List<string>();
            foreach (KeyValuePair<string, string> sample in SchemaTests.ValidSamples)
            {
                ToolSpec spec = ToolCatalog.CreateAll().Single(t => t.Name == sample.Key);
                if (RefusedBeforeRevit(spec, sample.Value))
                {
                    skipped.Add(sample.Key);
                    continue; // mẫu có cả hai khoá loại trừ nhau (chỉ để kiểm schema)
                }

                bool isRead = !spec.Writes;
                AIchatREVIT.Mcp.McpToolResult result = _h.Call(sample.Key, sample.Value);
                if (isRead && problem == "read-only" && sample.Key == InspectTools.InspectElement)
                {
                    // Đợt LV1 (luồng L3): mẫu của inspect_element nêu một phần tử mà mô hình trống này không có: lệnh đọc vẫn tới Revit
                    // (tài liệu chỉ đọc không chặn lệnh đọc) và Revit trả "không có phần tử".
                    Assert.True(result.IsError);
                    Assert.Contains("does not exist", result.Text);
                }
                else if (isRead && problem == "read-only")
                {
                    Assert.False(result.IsError, sample.Key + ": " + result.Text);
                }
                else
                {
                    Assert.True(result.IsError, sample.Key);
                    Assert.Equal(_h.Revit.Problem, result.Text);
                }
            }

            Assert.Equal(new[] { ToolNames.CreateGrids, ToolNames.CreateWalls, ToolNames.PlaceColumns, ToolNames.CopyElements },
                skipped.Where(name => SchemaTests.CoreToolNames.Contains(name)).ToArray());

            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void RevitBusy_ReturnsBusyError_AndCommandNeverRunsLater()
        {
            using (var h = new ToolHarness(startTimeout: TimeSpan.FromMilliseconds(300)))
            {
                h.Main.Busy = true;
                string error = h.Fail(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000}]}");
                Assert.Contains("Revit is busy", error);

                h.Main.Busy = false;
                h.Main.RunAndWait(() => h.Dispatcher.Drain(h.Revit));
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(2, h.Revit.Levels.Count);
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void UnknownTool_ListsTheRealOnes()
        {
            string error = _h.Fail("run_python", "{}");
            Assert.Contains("create_walls", error);
        }

        [Fact]
        public void EveryLengthGoesThroughTheConverter()
        {
            // Hệ số giả 0,004: nếu lệnh tự nhân chia hay bỏ qua bộ đổi, số lưu trong Revit giả sẽ sai hẳn.
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":2500,\"segments\":[{\"start\":{\"x_mm\":1000,\"y_mm\":2000},\"end\":{\"x_mm\":4000,\"y_mm\":6000}}]}");
            FakeElement wall = _h.Revit.Elements.Single();
            Assert.Equal(new XY(1000 * K, 2000 * K), wall.Start);
            Assert.Equal(new XY(4000 * K, 6000 * K), wall.End);
            Assert.Equal(2500 * K, wall.Value, 9);
            Assert.True(_h.Revit.FakeUnits.Calls > 5);
        }

        /// <summary>Lệnh tự từ chối mẫu này lúc đọc tham số (trên luồng nền, trước khi tới Revit).</summary>
        private static bool RefusedBeforeRevit(ToolSpec spec, string json)
        {
            try
            {
                spec.Prepare(AIchatREVIT.Json.JsonParser.Parse(json));
                return false;
            }
            catch (ToolException)
            {
                return true;
            }
        }
    }
}
