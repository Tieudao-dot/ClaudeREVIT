using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M4
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: <c>create_curtain_walls</c> trên Revit giả (cổng an toàn thật, hỏi lại trên 50 phần tử). Loại giả:
    /// "Curtain Wall: Storefront" (tường kính, không tự chia lưới), đố "Rectangular Mullion: 50 x 150mm", tường thường
    /// "Basic Wall: Generic - 200mm"; Level 2 cao hơn Level 1 4000 mm.
    /// </summary>
    public sealed class M4CurtainWallTests
    {
        /// <summary>Mặt tiền kính dài 12 m cao 7 m chia ô 1500 × 1750 có đố (kịch bản nghiệm thu).</summary>
        internal const string Facade = "{\"level\":\"Level 1\",\"curtain_type\":\"Curtain Wall: Storefront\",\"height_mm\":7000,"
            + "\"segments\":[[[0,0],[12000,0]]],"
            + "\"grid\":{\"vertical_spacing_mm\":1500,\"horizontal_spacing_mm\":1750,\"mullion_type\":\"Rectangular Mullion: 50 x 150mm\"}}";

        [Fact]
        public void Facade_CountsWallLinesAndMullionsExactly_AsksAbove50_AndIsOneUndoStep()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(CurtainWallTools.CreateCurtainWalls, Facade);

                // 7 đường đứng (1500 … 10500), 3 đường ngang (1750, 3500, 5250); đố: 7 × 4 + 3 × 8 = 52. Tổng 1 + 10 + 52 = 63 > 50.
                JsonValue wall = Assert.Single(result["walls"].Items);
                Assert.Equal(1, result["created"].AsInt64);
                Assert.Equal(12000, wall["length_mm"].AsDouble);
                Assert.Equal(7000, wall["height_mm"].AsDouble);
                Assert.Equal(7, wall["vertical_lines"].AsInt64);
                Assert.Equal(3, wall["horizontal_lines"].AsInt64);
                Assert.Equal(32, wall["cells"].AsInt64);
                Assert.Equal(52, wall["mullions"].AsInt64);
                Assert.Equal(1500, wall["cell_width_mm"].AsDouble);
                Assert.Equal(1500, wall["last_cell_width_mm"].AsDouble);
                Assert.Equal(1750, wall["cell_height_mm"].AsDouble);
                Assert.Equal(1750, wall["top_cell_height_mm"].AsDouble);
                Assert.Equal("Curtain Wall: Storefront", result["curtain_type"].AsString);
                Assert.Equal("Rectangular Mullion: 50 x 150mm", result["mullion_type"].AsString);
                Assert.True(result["grid_note"].IsMissing);
                Assert.Contains("AIchatREVIT: create_curtain_walls", result["undo"].AsString);

                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(63, asked.ElementCount);
                Assert.Equal("Vẽ 1 tường kính, 10 đường lưới, 52 đố.", asked.Summary);
                Assert.Equal(63, h.Log.Last.ElementCount);

                Assert.Single(h.Revit.ElementsOf("Walls"));
                Assert.Equal(10, h.Revit.ElementsOf("Curtain Grids").Count());
                Assert.Equal(52, h.Revit.ElementsOf("Curtain Wall Mullions").Count());
                Assert.Equal(new[] { ToolNames.TransactionName(CurtainWallTools.CreateCurtainWalls) }, h.Revit.Committed);
                Assert.Equal(1, h.Revit.UndoSteps);

                Assert.Equal(ToolNames.TransactionName(CurtainWallTools.CreateCurtainWalls), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void LastCell_IsSmaller_AndALineTooCloseToTheEndIsDropped()
        {
            using (var h = new ToolHarness())
            {
                // 5000 mm: đường ở 1500, 3000, 4500; ô cuối 500 mm. Không đố, không lưới ngang.
                JsonValue wall = h.Ok(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[0,5000]]],\"grid\":{\"vertical_spacing_mm\":1500}}")["walls"][0];
                Assert.Equal(3, wall["vertical_lines"].AsInt64);
                Assert.Equal(0, wall["horizontal_lines"].AsInt64);
                Assert.Equal(500, wall["last_cell_width_mm"].AsDouble);
                Assert.Equal(0, wall["mullions"].AsInt64);
                Assert.True(wall["cell_height_mm"].IsMissing);
                Assert.Equal(4, h.Log.Last.ElementCount); // 1 tường + 3 đường

                // 4505 mm: đường ở 4500 cách đầu kia 5 mm (< 10 mm) thì bỏ, ô cuối 1505 mm.
                h.NewTurn();
                wall = h.Ok(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[4505,0]]],\"grid\":{\"vertical_spacing_mm\":1500}}")["walls"][0];
                Assert.Equal(2, wall["vertical_lines"].AsInt64);
                Assert.Equal(1505, wall["last_cell_width_mm"].AsDouble);
                Assert.Empty(h.Confirmation.Asked);
            }
        }

        [Fact]
        public void FourWalls_With1500Grid_AskFirst_AndARefusalChangesNothing()
        {
            using (var h = new ToolHarness())
            {
                // Mỗi tường 6000 × 3000: 3 đường đứng, 1 đường ngang, đố 3 × 2 + 1 × 4 = 10 → 15 phần tử; bốn tường 60 > 50.
                const string args = "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":["
                    + "[[0,0],[6000,0]],[[6000,0],[6000,6000]],[[6000,6000],[0,6000]],[[0,6000],[0,0]]],"
                    + "\"grid\":{\"vertical_spacing_mm\":1500,\"horizontal_spacing_mm\":1500,\"mullion_type\":\"50 x 150mm\"}}";
                string before = h.Revit.Fingerprint();
                h.Confirmation.Answer = false;
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls, args);
                Assert.Equal(60, Assert.Single(h.Confirmation.Asked).ElementCount);
                Assert.Contains("Vẽ 4 tường kính, 16 đường lưới, 40 đố.", Assert.Single(h.Confirmation.Asked).Summary);
                Assert.NotEmpty(error);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(before, h.Revit.Fingerprint());

                h.NewTurn();
                h.Confirmation.Answer = true;
                JsonValue result = h.Ok(CurtainWallTools.CreateCurtainWalls, args);
                Assert.Equal(4, result["created"].AsInt64);
                Assert.Equal(40, result["walls"].Items.Sum(w => w["mullions"].AsInt64!.Value));
                Assert.Equal(4 + 16 + 40, h.Revit.ElementsOf("Walls").Count() + h.Revit.ElementsOf("Curtain Grids").Count() + h.Revit.ElementsOf("Curtain Wall Mullions").Count());
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void BasicWallType_IsRefused_WithACreateWallsHint()
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Basic Wall: Generic - 200mm\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]]}");
                Assert.Contains("is not a curtain wall type", error);
                Assert.Contains("create_walls", error);

                error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"No Such Type\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]]}");
                Assert.Contains("kind=curtain_wall", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Theory]
        [InlineData("{\"vertical_spacing_mm\":200}", "grid.vertical_spacing_mm must be between 300 and 12000 mm")]
        [InlineData("{\"horizontal_spacing_mm\":12001}", "grid.horizontal_spacing_mm must be between 300 and 12000 mm")]
        [InlineData("{\"mullion_type\":\"50 x 150mm\"}", "grid needs vertical_spacing_mm and/or horizontal_spacing_mm")]
        public void BadGrid_IsRefusedBeforeRevit(string grid, string expected)
        {
            using (var h = new ToolHarness())
            {
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]],\"grid\":" + grid + "}");
                Assert.Contains(expected, error);
                Assert.Contains("Nothing was changed", error);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack); // lỗi trước khi mở Transaction
            }
        }

        [Fact]
        public void TypeWithItsOwnGrid_RefusesAnAddedGrid_ButDrawsWithoutOne()
        {
            using (var h = new ToolHarness())
            {
                long storefront = h.Revit.Types.Single(t => t.Kind == TypeKind.CurtainWall && t.TypeName == "Storefront").Id;
                h.Revit.M4AutoGrid[storefront] = "vertical: Fixed Distance 1500 mm";
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[6000,0]]],\"grid\":{\"vertical_spacing_mm\":1500}}");
                Assert.Contains("already divides itself (vertical: Fixed Distance 1500 mm)", error);
                Assert.Empty(h.Revit.Committed);

                JsonValue result = h.Ok(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"top_level\":\"Level 2\",\"segments\":[[[0,0],[6000,0]]]}");
                Assert.Equal("No grid added; the curtain type's own grid (if any) applies.", result["grid_note"].AsString);
                Assert.Equal(4000, result["walls"][0]["height_mm"].AsDouble);
                Assert.Equal(1, h.Log.Last.ElementCount);
            }
        }

        [Fact]
        public void TooManyGridLinesOnOneWall_OrBothHeightAndTopLevel_AreRefused()
        {
            using (var h = new ToolHarness())
            {
                // 70 m với ô 300 mm: 233 đường đứng > 200.
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[70000,0]]],\"grid\":{\"vertical_spacing_mm\":300}}");
                Assert.Contains("segments[0] would get", error);
                Assert.Contains("at most 200 per wall", error);

                error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"top_level\":\"Level 2\",\"segments\":[[[0,0],[6000,0]]]}");
                Assert.Contains("height_mm", error);
                Assert.Contains("top_level", error);

                error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[5,0]]]}");
                Assert.Contains("segments[0]: the wall is shorter than 10 mm", error);

                error = h.Fail(CurtainWallTools.CreateCurtainWalls,
                    "{\"level\":\"Level 1\",\"curtain_type\":\"Storefront\",\"height_mm\":3000,\"segments\":[[[0,0],[2000000000,0]]]}");
                Assert.Contains("segments[0][1]: write the point as [x, y] in mm", error);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void RevitAddingAnUnexpectedMullion_RollsBackEverything()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Revit.M4ExtraMullion = true;
                string error = h.Fail(CurtainWallTools.CreateCurtainWalls, Facade);
                Assert.Contains("more than the 52 asked for", error);
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(new[] { ToolNames.TransactionName(CurtainWallTools.CreateCurtainWalls) }, h.Revit.RolledBack);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(0, h.Revit.UndoSteps);
            }
        }

        [Theory]
        [InlineData(6000, 1500, new double[] { 1500, 3000, 4500 })]
        [InlineData(6005, 1500, new double[] { 1500, 3000, 4500 })]
        [InlineData(6011, 1500, new double[] { 1500, 3000, 4500, 6000 })]
        [InlineData(1000, 1500, new double[0])]
        public void Positions_AreEvenFromTheStart(double extent, double spacing, double[] expected)
        {
            Assert.Equal(expected, CurtainWallTools.Positions(extent, spacing));
        }
    }
}
