using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1, luồng L1 "Z và loại" (11/12/2026): <c>create_material</c>, <c>create_type</c>, và bộ tham số Z (tầng chân / đỉnh, lệch chân /
    /// đỉnh, chiều cao tự do) trong <c>create_walls</c>, <c>create_floor</c>, <c>place_columns</c>, <c>create_beams</c>, <c>create_stairs</c>,
    /// cùng ngữ cảnh <c>get_model_info</c> và hộp bao Z của <c>list_elements</c> / <c>find_elements</c>. Chạy trên Revit giả (không có Revit
    /// thật). Đơn vị giả có hệ số lạ (<see cref="FakeUnits"/>): số nào không đi qua bộ đổi đơn vị thì sai ngay.
    /// </summary>
    public sealed class Lv1L1Tests
    {
        private const string Rect = "[[0,0],[10000,0],[10000,8000],[0,8000]]";

        private static void AddLevel3(ToolHarness h) => h.Revit.Levels.Add(new LevelInfo(3, "Level 3", h.Revit.Mm(8000)));

        private static string Walls(string extra) => "{\"level\":\"Level 1\"," + extra + ",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}";

        // ======================= create_material =======================

        [Fact]
        public void CreateMaterial_AddsPrefix_ListsInListTypes_AndIsOneUndoStep()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(TypeMaterialTools.CreateMaterial, "{\"name\":\"Gạch men\",\"color_rgb\":[200,30,10],\"transparency_percent\":15}");
                Assert.Equal("AIchatREVIT – Gạch men", result["name"].AsString);
                Assert.Equal("#C81E0A", result["color"].AsString);
                Assert.Equal(15, result["transparency_percent"].AsInt64);
                Assert.Contains("AIchatREVIT: create_material", result["undo"].AsString);
                Assert.Equal(new[] { "AIchatREVIT: create_material" }, h.Revit.Committed);

                JsonValue listed = h.Ok(ToolNames.ListTypes, "{\"kind\":\"material\",\"name_contains\":\"Gạch men\"}");
                JsonValue item = Assert.Single(listed["types"].Items);
                Assert.Equal("AIchatREVIT – Gạch men", item["name"].AsString);
                Assert.Equal("#C81E0A", item["color"].AsString);
                Assert.Equal(15, item["transparency_percent"].AsInt64);

                Assert.Equal("AIchatREVIT: create_material", h.Revit.Undo());
                Assert.Empty(h.Ok(ToolNames.ListTypes, "{\"kind\":\"material\",\"name_contains\":\"Gạch men\"}")["types"].Items);
            }
        }

        [Fact]
        public void CreateMaterial_KeepsAnExistingPrefix_AndDefaultsToOpaqueGrey()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(TypeMaterialTools.CreateMaterial, "{\"name\":\"AIchatREVIT – Sơn trắng\"}");
                Assert.Equal("AIchatREVIT – Sơn trắng", result["name"].AsString);
                Assert.Equal("#A0A0A0", result["color"].AsString);
                Assert.Equal(0, result["transparency_percent"].AsInt64);
            }
        }

        [Theory]
        [InlineData("{\"name\":\"X\",\"color_rgb\":[1,2]}")]
        [InlineData("{\"name\":\"X\",\"color_rgb\":[1,2,256]}")]
        [InlineData("{\"name\":\"X\",\"color_rgb\":[-1,2,3]}")]
        [InlineData("{\"name\":\"X\",\"transparency_percent\":101}")]
        [InlineData("{\"name\":\"X\",\"transparency_percent\":-1}")]
        [InlineData("{\"name\":\"\"}")]
        [InlineData("{\"name\":\"bad:name\"}")]
        [InlineData("{\"name\":\"a{b}\"}")]
        public void CreateMaterial_RejectsBadInput_AndChangesNothing(string arguments)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Fail(TypeMaterialTools.CreateMaterial, arguments);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void CreateMaterial_DuplicateName_AndUnknownPattern_AreErrors()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(TypeMaterialTools.CreateMaterial, "{\"name\":\"Sơn\"}");
                string duplicate = h.Fail(TypeMaterialTools.CreateMaterial, "{\"name\":\"sơn\"}");
                Assert.Contains("already exists", duplicate);
                Assert.Contains("list_types kind=material", duplicate);

                string pattern = h.Fail(TypeMaterialTools.CreateMaterial, "{\"name\":\"Mẫu\",\"surface_pattern\":\"No such pattern\"}");
                Assert.Contains("fill pattern", pattern);
                Assert.Equal(new[] { "AIchatREVIT: create_material" }, h.Revit.Committed); // lần lỗi không để lại gì
                Assert.Empty(h.Revit.Committed.Skip(1));

                h.Ok(TypeMaterialTools.CreateMaterial, "{\"name\":\"Mẫu\",\"surface_pattern\":\"Solid fill\",\"cut_pattern\":\"Diagonal crosshatch\"}");
            }
        }

        [Fact]
        public void CreateMaterial_RolledBackWhenRevitFails()
        {
            using (var h = new ToolHarness())
            {
                int types = h.Revit.Types.Count;
                h.Revit.FailAtWrite = 1;
                h.Fail(TypeMaterialTools.CreateMaterial, "{\"name\":\"Hỏng\"}");
                Assert.Equal(types, h.Revit.Types.Count);
                Assert.Contains("AIchatREVIT: create_material", h.Revit.RolledBack);
            }
        }

        // ======================= create_type =======================

        [Fact]
        public void CreateType_Preset220_MakesTheTwoMaterialsAndThreeLayers_AndWallsCanUseIt()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 220\",\"preset\":\"wall_220\"}");
                Assert.Equal("AIchatREVIT – Tường 220", result["name"].AsString);
                Assert.Equal(220, result["total_thickness_mm"].AsDouble);
                Assert.Equal(new[] { "AIchatREVIT – Vữa tô", "AIchatREVIT – Gạch" }, result["created_materials"].Items.Select(m => m.AsString));
                List<JsonValue> layers = result["layers"].Items.ToList();
                Assert.Equal(new[] { 15.0, 190.0, 15.0 }, layers.Select(l => l["thickness_mm"].AsDouble!.Value));
                Assert.Equal(new[] { "finish1", "structure", "finish2" }, layers.Select(l => l["function"].AsString));
                Assert.Equal("AIchatREVIT – Vữa tô", layers[0]["material"].AsString);
                Assert.Equal(new[] { "AIchatREVIT: create_type" }, h.Revit.Committed); // một bước hoàn tác, kể cả hai vật liệu tạo kèm

                // list_types thấy loại mới cùng các lớp; create_walls dùng được ngay.
                JsonValue listed = h.Ok(ToolNames.ListTypes, "{\"kind\":\"wall\",\"name_contains\":\"Tường 220\"}");
                JsonValue type = Assert.Single(listed["types"].Items);
                Assert.Equal("Basic Wall: AIchatREVIT – Tường 220", type["name"].AsString);
                Assert.Equal(220, type["thickness_mm"].AsDouble);
                Assert.Equal(3, type["layers"].Items.Count());
                JsonValue walls = h.Ok(ToolNames.CreateWalls, Walls("\"wall_type\":\"AIchatREVIT – Tường 220\""));
                Assert.Equal("Basic Wall: AIchatREVIT – Tường 220", walls["wall_type"].AsString);
                Assert.Equal(220, walls["walls"][0]["thickness_mm"].AsDouble);

                // Một Ctrl+Z bỏ cả loại lẫn hai vật liệu mới (bước của create_walls nằm trên cùng ngăn xếp: bỏ nó trước).
                Assert.Equal("AIchatREVIT: create_walls", h.Revit.Undo());
                Assert.Equal("AIchatREVIT: create_type", h.Revit.Undo());
                Assert.Empty(h.Ok(ToolNames.ListTypes, "{\"kind\":\"wall\",\"name_contains\":\"Tường 220\"}")["types"].Items);
                Assert.Empty(h.Ok(ToolNames.ListTypes, "{\"kind\":\"material\",\"name_contains\":\"Vữa tô\"}")["types"].Items);
            }
        }

        [Fact]
        public void CreateType_Preset110_ReusesMaterialsThatAlreadyExist()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 220\",\"preset\":\"wall_220\"}");
                JsonValue result = h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 110\",\"preset\":\"wall_110\"}");
                Assert.Equal(110, result["total_thickness_mm"].AsDouble);
                Assert.False(result["created_materials"].HasValue); // vữa tô và gạch đã có, không tạo lại
                Assert.Equal(new[] { 10.0, 90.0, 10.0 }, result["layers"].Items.Select(l => l["thickness_mm"].AsDouble!.Value));
                Assert.Equal(1, h.Ok(ToolNames.ListTypes, "{\"kind\":\"material\",\"name_contains\":\"Gạch\"}")["types"].Items.Count(t => t["name"].AsString == "AIchatREVIT – Gạch"));
            }
        }

        [Theory]
        [InlineData("wall", null)]
        [InlineData("floor", "Floor: Generic 150mm")]
        [InlineData("roof", "Basic Roof: Generic - 400mm")]
        [InlineData("ceiling", null)]
        public void CreateType_Layers_WorkForWallFloorRoofAndCeiling_WithDefaultFunctions(string kind, string? basedOn)
        {
            using (var h = new ToolHarness())
            {
                string based = basedOn == null ? string.Empty : ",\"based_on\":\"" + basedOn + "\"";
                JsonValue result = h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"" + kind + "\",\"name\":\"Mẫu 1\"" + based + ",\"layers\":["
                    + "{\"material\":\"Glass\",\"thickness_mm\":10},{\"material\":\"Brick, Common\",\"thickness_mm\":120},{\"material\":\"Glass\",\"thickness_mm\":20}]}");
                Assert.Equal(150, result["total_thickness_mm"].AsDouble);
                // Lớp dày nhất là kết cấu; lớp trước là finish1, lớp sau là finish2.
                Assert.Equal(new[] { "finish1", "structure", "finish2" }, result["layers"].Items.Select(l => l["function"].AsString));
                JsonValue listed = h.Ok(ToolNames.ListTypes, "{\"kind\":\"" + kind + "\",\"name_contains\":\"Mẫu 1\"}");
                Assert.Equal(150, Assert.Single(listed["types"].Items)["thickness_mm"].AsDouble);
            }
        }

        [Fact]
        public void CreateType_Errors_AreExplainedAndChangeNothing()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                int types = h.Revit.Types.Count;
                string layersAndPreset = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"preset\":\"wall_220\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":10}]}");
                Assert.Contains("exactly one", layersAndPreset);
                string neither = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\"}");
                Assert.Contains("exactly one", neither);
                string floorPreset = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"floor\",\"name\":\"A\",\"preset\":\"wall_220\"}");
                Assert.Contains("walls", floorPreset);
                string material = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"layers\":[{\"material\":\"Cheese\",\"thickness_mm\":10}]}");
                Assert.Contains("Cheese", material);
                Assert.Contains("create_material", material);
                Assert.Contains("Glass", material); // liệt kê vật liệu có sẵn
                string curtain = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"based_on\":\"Curtain Wall: Generic - 200mm\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":10}]}");
                Assert.Contains("basic wall", curtain);
                string noStructure = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":10,\"function\":\"finish1\"},"
                    + "{\"material\":\"Glass\",\"thickness_mm\":10,\"function\":\"finish2\"}]}");
                Assert.Contains("structure", noStructure);
                string partialFunctions = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":10,\"function\":\"structure\"},"
                    + "{\"material\":\"Glass\",\"thickness_mm\":10}]}");
                Assert.Contains("function", partialFunctions);
                h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":0}]}");
                h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":999999}]}");
                h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"door\",\"name\":\"A\",\"preset\":\"wall_220\"}");
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(types, h.Revit.Types.Count);
                Assert.Empty(h.Revit.Committed);

                h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"A\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":10}]}");
                string duplicate = h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"a\",\"layers\":[{\"material\":\"Glass\",\"thickness_mm\":10}]}");
                Assert.Contains("already exists", duplicate);
            }
        }

        [Fact]
        public void CreateType_RollsBackTheNewMaterialsToo_WhenRevitFailsMidway()
        {
            using (var h = new ToolHarness())
            {
                int types = h.Revit.Types.Count;
                h.Revit.FailAtWrite = 3; // hai vật liệu tạo được, lỗi ở bước thứ ba (tạo loại)
                h.Fail(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 220\",\"preset\":\"wall_220\"}");
                Assert.Equal(types, h.Revit.Types.Count);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void CreateType_CountsTheNewMaterialsForTheSafetyGate()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 220\",\"preset\":\"wall_220\"}");
                Assert.Equal(3, h.Log.Last.ElementCount); // 1 loại + 2 vật liệu mới
                h.Ok(TypeMaterialTools.CreateType, "{\"kind\":\"wall\",\"name\":\"Tường 110\",\"preset\":\"wall_110\"}");
                Assert.Equal(1, h.Log.Last.ElementCount);
            }
        }

        // ======================= create_walls: Z =======================

        [Fact]
        public void Walls_TopLevelWithOffset_AndTheZFieldsOfTheResult()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.CreateWalls, Walls("\"top_level\":\"Level 2\",\"top_offset_mm\":-200"));
                Assert.Equal(3800, result["walls"][0]["height_mm"].AsDouble);
                Assert.Equal(0, result["base_z_mm"].AsDouble);
                Assert.Equal(3800, result["top_z_mm"].AsDouble);
                Assert.Equal("Level 1", result["base_level"].AsString);
                Assert.Equal("Level 2", result["top_level"].AsString);
                Assert.Equal(-200, result["top_offset_mm"].AsDouble);
                Assert.Contains("top_offset_mm", result["height_source"].AsString);

                // Không nói tầng đỉnh: lên tầng kế trên, lệch -200 so với tầng đó.
                JsonValue next = h.Ok(ToolNames.CreateWalls, Walls("\"top_offset_mm\":-200"));
                Assert.Equal(3800, next["walls"][0]["height_mm"].AsDouble);
                Assert.Equal("Level 2", next["top_level"].AsString);
            }
        }

        [Fact]
        public void Walls_CanSpanTwoStoreys_AndStartAboveTheLevel()
        {
            using (var h = new ToolHarness())
            {
                AddLevel3(h);
                JsonValue tall = h.Ok(ToolNames.CreateWalls, Walls("\"top_level\":\"Level 3\""));
                Assert.Equal(8000, tall["walls"][0]["height_mm"].AsDouble);
                Assert.Equal(8000, tall["top_z_mm"].AsDouble);

                JsonValue lifted = h.Ok(ToolNames.CreateWalls, Walls("\"base_offset_mm\":300,\"height_mm\":2500"));
                Assert.Equal(300, lifted["base_z_mm"].AsDouble);
                Assert.Equal(2800, lifted["top_z_mm"].AsDouble);
                Assert.False(lifted["top_level"].HasValue); // cao tự do: không bám tầng đỉnh

                // Hộp bao Z đọc lại qua list_elements: chân, đỉnh, lệch.
                JsonValue listed = h.Ok(ToolNames.ListElements, "{\"category\":\"wall\"}");
                JsonValue second = listed["elements"].Items.Single(e => e["id"].AsInt64 == lifted["walls"][0]["id"].AsInt64);
                Assert.Equal(300, second["z_min_mm"].AsDouble);
                Assert.Equal(2800, second["z_max_mm"].AsDouble);
                Assert.Equal(300, second["base_offset_mm"].AsDouble);
                Assert.False(second["top_offset_mm"].HasValue);
                JsonValue first = listed["elements"].Items.Single(e => e["id"].AsInt64 == tall["walls"][0]["id"].AsInt64);
                Assert.Equal(0, first["z_min_mm"].AsDouble);
                Assert.Equal(8000, first["z_max_mm"].AsDouble);
                Assert.Equal(0, first["top_offset_mm"].AsDouble);
            }
        }

        [Fact]
        public void Walls_FindElements_AlsoReturnsTheHeightRange()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(ToolNames.CreateWalls, Walls("\"top_level\":\"Level 2\",\"top_offset_mm\":-100"));
                JsonValue found = h.Ok(BulkTools.FindElements, "{\"category\":\"wall\"}");
                JsonValue wall = Assert.Single(found["elements"].Items);
                Assert.Equal(0, wall["z_min_mm"].AsDouble);
                Assert.Equal(3900, wall["z_max_mm"].AsDouble);
                Assert.Equal(-100, wall["top_offset_mm"].AsDouble);
            }
        }

        [Theory]
        [InlineData("\"height_mm\":3000,\"top_offset_mm\":100", "either")]
        [InlineData("\"height_mm\":3000,\"top_level\":\"Level 2\"", "either")]
        [InlineData("\"top_level\":\"Level 2\",\"top_offset_mm\":-4000", "not above")]
        [InlineData("\"top_level\":\"Level 1\"", "not above")]
        [InlineData("\"top_level\":\"Level 9\"", "Level 9")]
        public void Walls_BadZ_IsRejected_WithAnExplanation_AndNothingChanges(string z, string expect)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(ToolNames.CreateWalls, Walls(z));
                Assert.Contains(expect, error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void Walls_TopOffsetWithoutAnyLevelAbove_IsAnError()
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"top_offset_mm\":-100,\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}");
                Assert.Contains("no level above", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void Walls_BaseLevelIsAnAliasOfLevel_AndOldCallsStillWork()
        {
            using (var h = new ToolHarness())
            {
                JsonValue viaAlias = h.Ok(ToolNames.CreateWalls, "{\"base_level\":\"Level 1\",\"height_mm\":3000,\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}");
                JsonValue viaLevel = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":1000},\"end\":{\"x_mm\":5000,\"y_mm\":1000}}]}");
                Assert.Equal(viaLevel["top_z_mm"].AsDouble, viaAlias["top_z_mm"].AsDouble);
                Assert.Equal("Level 1", viaAlias["level"].AsString);

                // Cả hai cùng nghĩa: giống nhau thì được, khác nhau thì lỗi; không cho cái nào thì lỗi.
                h.Ok(ToolNames.CreateWalls, "{\"level\":\"level 1\",\"base_level\":\"Level 1\",\"height_mm\":3000,\"segments\":[{\"start\":[0,2000],\"end\":[5000,2000]}]}");
                Assert.Contains("differ", h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"base_level\":\"Level 2\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}"));
                Assert.Contains("level", h.Fail(ToolNames.CreateWalls, "{\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}"));
            }
        }

        [Fact]
        public void Walls_Curved_UsesThreePoints_AndReportsTheArcLength()
        {
            using (var h = new ToolHarness())
            {
                // Dây cung 4000, mũi tên 1000: R = 2500, nửa góc = asin(0,8), chiều dài cung = 2 × 0,9273 × 2500 = 4636,4.
                JsonValue result = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":[{\"start\":[0,0],\"end\":[4000,0],\"arc_through\":[2000,1000]}]}");
                JsonValue wall = result["walls"][0];
                Assert.InRange(wall["length_mm"].AsDouble!.Value, 4636.0, 4637.0);
                Assert.Equal(2000, wall["arc_through"]["x_mm"].AsDouble);
                Assert.Equal(1000, wall["arc_through"]["y_mm"].AsDouble);
                Assert.True(h.Revit.Elements.Single(e => e.Id == wall["id"].AsInt64).Extra.ContainsKey("lv1l1.arc"));

                // Điểm thứ ba nằm bên kia dây cung cũng được (cung lớn hơn nửa đường tròn khi điểm ở ngoài đoạn).
                JsonValue major = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":[{\"start\":[0,0],\"end\":[4000,0],\"arc_through\":[2000,-4000]}]}");
                Assert.True(major["walls"][0]["length_mm"].AsDouble > 4000);
            }
        }

        [Theory]
        [InlineData("[2000,2]")]
        [InlineData("[2000,0]")]
        [InlineData("[0,0]")]
        [InlineData("[4000,0]")]
        [InlineData("[9000,3]")]
        public void Walls_Curved_AlmostStraightArc_IsRejected(string through)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":[{\"start\":[0,0],\"end\":[4000,0],\"arc_through\":" + through + "}]}");
                Assert.Contains("almost straight", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Theory]
        [InlineData("center", 0)]
        [InlineData("core_center", 1)]
        [InlineData("finish_exterior", 2)]
        [InlineData("finish_interior", 3)]
        [InlineData("core_exterior", 4)]
        [InlineData("core_interior", 5)]
        public void Walls_LocationLine_IsPassedToRevit(string name, int expected)
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.CreateWalls, Walls("\"height_mm\":3000,\"location_line\":\"" + name + "\""));
                Assert.Equal(name, result["location_line"].AsString);
                Assert.Equal(expected, h.Revit.Elements.Single(e => e.Id == result["walls"][0]["id"].AsInt64).Extra["lv1l1.locationLine"]);
            }
        }

        [Fact]
        public void Walls_ClosedOutlineWithAFaceLine_IsDrawnClockwise_SoTheExteriorFacesOutward()
        {
            using (var h = new ToolHarness())
            {
                const string ccw = "[[0,0],[10000,0],[10000,8000],[0,8000]]";
                const string cw = "[[0,0],[0,8000],[10000,8000],[10000,0]]";
                JsonValue turned = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"location_line\":\"finish_exterior\",\"polyline\":{\"points\":" + ccw + ",\"closed\":true}}");
                Assert.True(turned["drawn_clockwise"].AsBoolean);
                // Sau khi đảo: mỗi tường đi theo chiều kim đồng hồ (diện tích có dấu âm), phía trái (ngoài) quay ra ngoài.
                var corners = turned["walls"].Items.Select(w => new XY(w["start"]["x_mm"].AsDouble!.Value, w["start"]["y_mm"].AsDouble!.Value)).ToList();
                Assert.True(PlanGeometry.SignedArea(corners) < 0);
                Assert.Equal(4, corners.Count);

                JsonValue alreadyCw = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"location_line\":\"finish_interior\",\"polyline\":{\"points\":" + cw + ",\"closed\":true}}");
                Assert.False(alreadyCw["drawn_clockwise"].HasValue);
                Assert.Equal(0, alreadyCw["walls"][0]["start"]["x_mm"].AsDouble);
                Assert.Equal(8000, alreadyCw["walls"][0]["end"]["y_mm"].AsDouble);

                // Vẽ theo tim hoặc không chọn mép: giữ nguyên thứ tự khách đưa. Đường hở: không đảo.
                JsonValue centre = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"location_line\":\"center\",\"polyline\":{\"points\":" + ccw + ",\"closed\":true}}");
                Assert.False(centre["drawn_clockwise"].HasValue);
                Assert.Equal(10000, centre["walls"][0]["end"]["x_mm"].AsDouble);
                JsonValue open = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"height_mm\":3000,\"location_line\":\"finish_exterior\",\"polyline\":{\"points\":" + ccw + "}}");
                Assert.False(open["drawn_clockwise"].HasValue);
                Assert.Equal(3, open["walls"].Items.Count());
                Assert.Equal(10000, open["walls"][0]["end"]["x_mm"].AsDouble);
            }
        }

        [Fact]
        public void Walls_UnknownLocationLine_IsRejected_AndNotGivenMeansRevitsDefault()
        {
            using (var h = new ToolHarness())
            {
                h.Fail(ToolNames.CreateWalls, Walls("\"location_line\":\"outside\""));
                JsonValue result = h.Ok(ToolNames.CreateWalls, Walls("\"height_mm\":3000"));
                Assert.False(result["location_line"].HasValue);
                Assert.False(h.Revit.Elements.Single(e => e.Id == result["walls"][0]["id"].AsInt64).Extra.ContainsKey("lv1l1.locationLine"));
            }
        }

        // ======================= create_floor =======================

        [Fact]
        public void Floor_WithHoles_ReportsTheNetArea()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":" + Rect + ",\"holes\":[[[1000,1000],[3000,1000],[3000,4000],[1000,4000]]]}");
                Assert.Equal(1, result["holes"].AsInt64);
                Assert.Equal(74, result["area_m2"].AsDouble); // 80 m² - 6 m²
                Assert.Equal(74, result["net_area_m2_expected"].AsDouble);
                Assert.Equal(80, result["outline_area_m2"].AsDouble);
                Assert.Equal(1, h.Revit.Elements.Single(e => e.Id == result["id"].AsInt64).Extra["lv1l1.holes"]);

                JsonValue two = h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":" + Rect + ",\"holes\":[[[1000,1000],[2000,1000],[2000,2000],[1000,2000]],[[5000,5000],[7000,5000],[7000,6000],[5000,6000]]]}");
                Assert.Equal(77, two["area_m2"].AsDouble);
            }
        }

        [Theory]
        [InlineData("[[[11000,1000],[12000,1000],[12000,2000],[11000,2000]]]", "inside")] // hoàn toàn ngoài đường bao
        [InlineData("[[[9000,1000],[11000,1000],[11000,2000],[9000,2000]]]", "inside")] // thò ra ngoài
        [InlineData("[[[0,1000],[2000,1000],[2000,2000],[0,2000]]]", "inside")] // chạm cạnh
        [InlineData("[[[1000,1000],[1010,1000],[1010,1010],[1000,1010]]]", "at least")] // quá nhỏ
        [InlineData("[[[1000,1000],[3000,3000],[3000,1000],[1000,3000]]]", "crosses itself")] // tự cắt
        [InlineData("[[[1000,1000],[3000,1000],[3000,3000],[1000,3000]],[[2000,2000],[4000,2000],[4000,4000],[2000,4000]]]", "overlaps")] // hai lỗ chồng nhau
        [InlineData("[[[1000,1000],[6000,1000],[6000,6000],[1000,6000]],[[2000,2000],[3000,2000],[3000,3000],[2000,3000]]]", "overlaps")] // lỗ này nằm trong lỗ kia
        public void Floor_BadHoles_AreRejected(string holes, string expect)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":" + Rect + ",\"holes\":" + holes + "}");
                Assert.Contains(expect, error);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.ElementsOf("Floors"));
            }
        }

        [Fact]
        public void Floor_Slope_GoesThroughTheAngleConverter_AndOffsetSetsTheTopZ()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 2\",\"boundary\":" + Rect + ",\"slope\":{\"from\":[0,0],\"to\":[10000,0],\"angle_deg\":5},\"offset_mm\":-50}");
                Assert.Equal(5, result["slope_deg"].AsDouble);
                Assert.Equal(5, result["slope_applied_deg"].AsDouble);
                Assert.Equal(3950, result["top_z_mm"].AsDouble);
                Assert.Equal(-50, result["offset_mm"].AsDouble);
                double tan = Convert.ToDouble(h.Revit.Elements.Single(e => e.Id == result["id"].AsInt64).Extra["lv1l1.slopeTan"], System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal(Math.Tan(5 * FakeUnits.Angle), tan, 12); // hệ số góc của Revit giả: không tự nhân π/180
            }
        }

        [Theory]
        [InlineData("{\"from\":[0,0],\"to\":[0,0],\"angle_deg\":5}")]
        [InlineData("{\"from\":[0,0],\"to\":[1000,0],\"angle_deg\":0}")]
        [InlineData("{\"from\":[0,0],\"to\":[1000,0],\"angle_deg\":31}")]
        [InlineData("{\"from\":[0,0],\"to\":[1000,0],\"angle_deg\":-5}")]
        [InlineData("{\"from\":[0,0],\"angle_deg\":5}")]
        public void Floor_BadSlope_IsRejected(string slope)
        {
            using (var h = new ToolHarness())
            {
                h.Fail(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":" + Rect + ",\"slope\":" + slope + "}");
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void Floor_OldCalls_StillWork_AndBaseLevelIsAnAlias()
        {
            using (var h = new ToolHarness())
            {
                JsonValue plain = h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":4000},{\"x_mm\":0,\"y_mm\":4000}]}");
                Assert.Equal(20, plain["area_m2"].AsDouble);
                Assert.False(plain["holes"].HasValue);
                JsonValue alias = h.Ok(ToolNames.CreateFloor, "{\"base_level\":\"Level 2\",\"boundary\":" + Rect + ",\"offset_mm\":10}");
                Assert.Equal("Level 2", alias["level"].AsString);
                Assert.Equal(4010, alias["top_z_mm"].AsDouble);
            }
        }

        // ======================= place_columns, create_beams =======================

        [Fact]
        public void Columns_TopOffsetAndBaseOffset_GiveTheRightZ()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"base_offset_mm\":100,\"top_level\":\"Level 2\",\"top_offset_mm\":-300,"
                    + "\"points\":[{\"x_mm\":0,\"y_mm\":0}]}");
                Assert.Equal(3600, result["columns"][0]["height_mm"].AsDouble);
                Assert.Equal(100, result["base_z_mm"].AsDouble);
                Assert.Equal(3700, result["top_z_mm"].AsDouble);
                Assert.Equal(-300, result["top_offset_mm"].AsDouble);
                JsonValue listed = h.Ok(ToolNames.ListElements, "{\"category\":\"column\"}");
                JsonValue column = Assert.Single(listed["elements"].Items);
                Assert.Equal(100, column["z_min_mm"].AsDouble);
                Assert.Equal(3700, column["z_max_mm"].AsDouble);
                Assert.Equal(-300, column["top_offset_mm"].AsDouble);

                // Cách cũ không đổi: lên tầng kế, không lệch.
                JsonValue old = h.Ok(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":5000,\"y_mm\":0}]}");
                Assert.Equal(4000, old["columns"][0]["height_mm"].AsDouble);
                Assert.Equal(4000, old["top_z_mm"].AsDouble);
            }
        }

        [Fact]
        public void Columns_FreeHeight_AndBadTopOffset()
        {
            using (var h = new ToolHarness())
            {
                JsonValue free = h.Ok(ToolNames.PlaceColumns, "{\"base_level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"height_mm\":2500,\"points\":[{\"x_mm\":0,\"y_mm\":0}]}");
                Assert.Equal(2500, free["top_z_mm"].AsDouble);
                Assert.False(free["top_level"].HasValue);
                Assert.Contains("either", h.Fail(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"height_mm\":2500,\"top_offset_mm\":10,\"points\":[{\"x_mm\":0,\"y_mm\":0}]}"));
                Assert.Contains("not above", h.Fail(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"top_offset_mm\":-9000,\"points\":[{\"x_mm\":0,\"y_mm\":0}]}"));
            }
        }

        [Fact]
        public void Beams_EachEndHasItsOwnHeight_AndTheOldOffsetStillWorks()
        {
            using (var h = new ToolHarness())
            {
                JsonValue sloping = h.Ok(BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"z_offset_mm\":-100,\"segments\":["
                    + "{\"start\":[0,0],\"end\":[6000,0],\"start_offset_mm\":0,\"end_offset_mm\":600},{\"start\":[0,1000],\"end\":[6000,1000]}]}");
                JsonValue beams = sloping["beams"];
                Assert.Equal(0, beams[0]["start_level_offset_mm"].AsDouble);
                Assert.Equal(600, beams[0]["end_level_offset_mm"].AsDouble);
                Assert.Equal(4000, beams[0]["start_z_mm"].AsDouble);
                Assert.Equal(4600, beams[0]["end_z_mm"].AsDouble);
                Assert.Equal(-100, beams[1]["start_level_offset_mm"].AsDouble); // không khai riêng: lấy z_offset_mm chung
                Assert.Equal(3900, beams[1]["end_z_mm"].AsDouble);

                JsonValue alias = h.Ok(BeamTools.CreateBeams, "{\"base_level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[{\"start\":[0,2000],\"end\":[6000,2000]}]}");
                Assert.Equal(4000, alias["beams"][0]["start_z_mm"].AsDouble);
            }
        }

        // ======================= create_stairs =======================

        private const string StairsUp = "\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[2000,3000],\"direction_deg\":90";

        [Fact]
        public void Stairs_AddRailings_WhenRevitMadeNone_AndNotWhenTurnedOff()
        {
            using (var h = new ToolHarness())
            {
                JsonValue added = h.Ok(StairsTools.CreateStairs, "{" + StairsUp + "}");
                Assert.Equal(1, added["railings"].AsInt64);
                Assert.Equal(1, added["railings_added"].AsInt64);
                Assert.Contains("two presses", added["railings_added_note"].AsString);
                Assert.Equal("Railing: Handrail - Rectangular", h.Revit.ElementsOf("Railings").Single().Name);

                JsonValue off = h.Ok(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[9000,3000],\"direction_deg\":90,\"railings\":false}");
                Assert.Equal(0, off["railings"].AsInt64);
                Assert.Contains("Place on Stair/Ramp", off["railings_note"].AsString);
                Assert.False(off["railings_added"].HasValue);
            }
        }

        [Fact]
        public void Stairs_RailingType_IsChosenByName_AndNoRailingTypeMeansANote()
        {
            using (var h = new ToolHarness())
            {
                JsonValue chosen = h.Ok(StairsTools.CreateStairs, "{" + StairsUp + ",\"railing_type\":\"Guardrail - Pipe\"}");
                Assert.Equal("Railing: Guardrail - Pipe", h.Revit.ElementsOf("Railings").Single().Name);
                Assert.Equal(1, chosen["railings"].AsInt64);
                Assert.Contains("Nope", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"railing_type\":\"Nope\"}"));
            }

            using (var h = new ToolHarness())
            {
                h.Revit.Types.RemoveAll(t => t.Kind == TypeKind.Railing);
                h.Revit.DefaultTypes.Remove(TypeKind.Railing);
                JsonValue none = h.Ok(StairsTools.CreateStairs, "{" + StairsUp + "}");
                Assert.Equal(0, none["railings"].AsInt64);
                Assert.Contains("no railing type", none["railings_note"].AsString);
            }
        }

        [Fact]
        public void Stairs_ThroughLevels_ContinueTheStairsToMoreStoreys()
        {
            using (var h = new ToolHarness())
            {
                AddLevel3(h);
                JsonValue result = h.Ok(StairsTools.CreateStairs, "{" + StairsUp + ",\"through_levels\":[\"Level 3\"]}");
                Assert.Equal(1, result["levels_connected"].AsInt64);
                Assert.Equal("Level 3", result["through_levels"][0].AsString);
                Assert.Equal(2, h.Revit.ElementsOf("Stairs").Count); // cầu thang của mỗi tầng
                Assert.Equal(2, h.Log.Last.ElementCount); // cổng an toàn đếm cả hai
                Assert.Equal(new[] { "AIchatREVIT: create_stairs" }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, h.Revit.CommittedScopes);
                Assert.Equal("AIchatREVIT: create_stairs", h.Revit.Undo());
                Assert.Empty(h.Revit.ElementsOf("Stairs"));
            }
        }

        [Fact]
        public void Stairs_ThroughLevels_MustBeAboveTheTopLevel_AndDistinct()
        {
            using (var h = new ToolHarness())
            {
                AddLevel3(h);
                Assert.Contains("must be above top_level", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"through_levels\":[\"Level 1\"]}"));
                Assert.Contains("must be above top_level", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"through_levels\":[\"Level 2\"]}"));
                Assert.Contains("twice", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"through_levels\":[\"Level 3\",\"level 3\"]}"));
                Assert.Contains("Level 9", h.Fail(StairsTools.CreateStairs, "{" + StairsUp + ",\"through_levels\":[\"Level 9\"]}"));
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void Stairs_CutFloorAbove_CutsOnlyTheFloorsOverTheStairs()
        {
            using (var h = new ToolHarness())
            {
                // Sàn tầng 2 phủ lên chỗ cầu thang, và một sàn tầng 2 ở xa; sàn tầng 1 không bị khoét.
                h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 2\",\"boundary\":[[0,0],[8000,0],[8000,8000],[0,8000]]}");
                h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 2\",\"boundary\":[[30000,0],[38000,0],[38000,8000],[30000,8000]]}");
                h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":[[0,0],[8000,0],[8000,8000],[0,8000]]}");

                JsonValue result = h.Ok(StairsTools.CreateStairs, "{" + StairsUp + ",\"cut_floor_above\":true}");
                Assert.Equal(1, result["floors_cut"].AsInt64);
                Assert.False(result["floors_cut_note"].HasValue);
                IReadOnlyList<FakeElement> floors = h.Revit.ElementsOf("Floors");
                Assert.Equal(1, floors.Count(f => f.Extra.ContainsKey("lv1l1.stairsCuts")));
                Assert.Equal(2, floors.Single(f => f.Extra.ContainsKey("lv1l1.stairsCuts")).LevelId);

                // Không sàn nào phủ lên cầu thang: báo rõ và gợi ý create_openings.
                JsonValue none = h.Ok(StairsTools.CreateStairs, "{" + StairsUp.Replace("[2000,3000]", "[20000,3000]") + ",\"cut_floor_above\":true}");
                Assert.Equal(0, none["floors_cut"].AsInt64);
                Assert.Contains("create_openings", none["floors_cut_note"].AsString);
            }
        }

        [Fact]
        public void Stairs_DefaultCall_StillMeansOneStairs_NoCuts_NoExtraLevels()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(StairsTools.CreateStairs, "{" + StairsUp + "}");
                Assert.False(result["floors_cut"].HasValue);
                Assert.False(result["levels_connected"].HasValue);
                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(1, h.Log.Last.ElementCount);
            }
        }

        // ======================= get_model_info, list_types =======================

        [Fact]
        public void ModelInfo_GivesTheContextInOneCall()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Selection.Add(h.Ok(ToolNames.CreateWalls, Walls("\"height_mm\":3000"))["walls"][0]["id"].AsInt64!.Value);
                h.Revit.Lv1L1WarningCount = 7;
                JsonValue info = h.Ok(ToolNames.GetModelInfo, "{}");
                Assert.Equal(777, info["active_view"]["id"].AsInt64);
                Assert.Equal(100, info["active_view"]["scale"].AsInt64);
                Assert.Equal(1, info["selection_count"].AsInt64);
                Assert.Equal("Basic Wall: Generic - 200mm", info["default_types"]["wall"].AsString);
                Assert.Equal("Floor: Generic 150mm", info["default_types"]["floor"].AsString);
                Assert.Equal("Basic Roof: Generic - 400mm", info["default_types"]["roof"].AsString);
                Assert.Equal("Compound Ceiling: 600 x 600mm Grid", info["default_types"]["ceiling"].AsString);
                Assert.Equal("Railing: Handrail - Rectangular", info["default_types"]["railing"].AsString);
                Assert.Equal("Fake project", info["project_info"]["name"].AsString);
                Assert.Equal("P-001", info["project_info"]["number"].AsString);
                Assert.False(info["project_info"]["address"].HasValue); // chỉ trường có chữ
                Assert.True(info["has_title_block_type"].AsBoolean);
                Assert.Equal(7, info["warning_count"].AsInt64);
                Assert.Equal(2, info["levels"].Items.Count());
                Assert.Empty(h.Revit.Committed.Skip(1)); // chỉ đọc: chỉ có bước create_walls
            }
        }

        [Fact]
        public void ListTypes_ShowsLayersOfTheNewKinds_AndCeilingRailingKinds()
        {
            using (var h = new ToolHarness())
            {
                Assert.Equal(2, h.Ok(ToolNames.ListTypes, "{\"kind\":\"ceiling\"}")["total"].AsInt64);
                Assert.Equal(2, h.Ok(ToolNames.ListTypes, "{\"kind\":\"railing\"}")["total"].AsInt64);
                JsonValue materials = h.Ok(ToolNames.ListTypes, "{\"kind\":\"material\"}");
                Assert.Contains(materials["types"].Items, m => m["name"].AsString == "Brick, Common" && m["color"].AsString == "#B25E48");
                Assert.False(h.Ok(ToolNames.ListTypes, "{\"kind\":\"floor\"}")["types"][0]["layers"].HasValue); // loại chưa có lớp thì không có khoá layers
            }
        }

        // ======================= hình học thuần (thuộc tính) =======================

        [Fact]
        public void ArcLength_MatchesRadiusTimesAngle_ForRandomArcs()
        {
            var random = new Random(11122026);
            for (int i = 0; i < 400; i++)
            {
                double radius = 500 + (random.NextDouble() * 9500);
                double a = random.NextDouble() * 2 * Math.PI;
                double sweep = 0.1 + (random.NextDouble() * (2 * Math.PI - 0.2)); // 0,1 rad … gần một vòng (cả cung lớn hơn nửa vòng tròn)
                double mid = a + (sweep / 2);
                var start = new XY(radius * Math.Cos(a), radius * Math.Sin(a));
                var end = new XY(radius * Math.Cos(a + sweep), radius * Math.Sin(a + sweep));
                var through = new XY(radius * Math.Cos(mid), radius * Math.Sin(mid));
                double expected = radius * sweep;
                Assert.Equal(expected, Lv1L1Geometry.ArcLength(start, end, through), 6);
                Assert.Equal(expected, Lv1L1Geometry.ArcLength(end, start, through), 6); // đảo đầu cuối: cùng cung
            }

            Assert.Equal(4000, Lv1L1Geometry.ArcLength(new XY(0, 0), new XY(4000, 0), new XY(2000, 0)), 9); // thẳng hàng: dây cung
        }

        [Fact]
        public void StrictlyInside_AgreesWithABruteForceCheck_OnRectanglesAndAnLShape()
        {
            var random = new Random(8122026);
            var rect = new[] { new XY(0, 0), new XY(10000, 0), new XY(10000, 6000), new XY(0, 6000) };
            var lShape = new[] { new XY(0, 0), new XY(8000, 0), new XY(8000, 3000), new XY(3000, 3000), new XY(3000, 8000), new XY(0, 8000) };
            for (int i = 0; i < 2000; i++)
            {
                var p = new XY(Math.Round((random.NextDouble() * 12000) - 1000) + 0.5, Math.Round((random.NextDouble() * 10000) - 1000) + 0.5);
                Assert.Equal(p.X > 0 && p.X < 10000 && p.Y > 0 && p.Y < 6000, Lv1L1Geometry.StrictlyInside(rect, p));
                bool inL = (p.X > 0 && p.X < 8000 && p.Y > 0 && p.Y < 3000) || (p.X > 0 && p.X < 3000 && p.Y > 0 && p.Y < 8000);
                Assert.Equal(inL, Lv1L1Geometry.StrictlyInside(lShape, p));
            }
        }

        // ======================= schema =======================

        [Fact]
        public void NewTools_AreDeclaredWithTheirVietnameseNames_AndTheUpgradedToolsKeepTheirOldRequiredKeys()
        {
            Assert.Equal("Tạo vật liệu", ToolNames.DisplayNames[TypeMaterialTools.CreateMaterial]);
            Assert.Equal("Tạo loại", ToolNames.DisplayNames[TypeMaterialTools.CreateType]);
            ToolSpec walls = ToolCatalog.CreateAll().Single(t => t.Name == ToolNames.CreateWalls);
            Assert.DoesNotContain(walls.Schema.Properties, p => p.IsRequired && p.Name == "level"); // level hoặc base_level: kiểm trong lệnh
            Assert.Contains(walls.Schema.Properties, p => p.Name == "top_offset_mm" && !p.IsRequired);
            Assert.Contains(walls.Schema.Properties, p => p.Name == "base_level" && !p.IsRequired);
            string text = string.Join(" ", ToolCatalog.CreateAll().Where(t => t.Name == TypeMaterialTools.CreateType || t.Name == TypeMaterialTools.CreateMaterial).Select(t => t.Description));
            Assert.Contains(ToolDefaults.CreatedNamePrefix, text);
            Assert.Equal(220, ToolDefaults.Wall220PlasterMm + ToolDefaults.Wall220BrickMm + ToolDefaults.Wall220PlasterMm);
            Assert.Equal(110, ToolDefaults.Wall110PlasterMm + ToolDefaults.Wall110BrickMm + ToolDefaults.Wall110PlasterMm);
        }
    }
}
