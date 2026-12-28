using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc2
{
    /// <summary>
    /// Đợt nâng cấp N2: lệnh <c>create_roof</c>. Độ dốc: độ ↔ tỉ số dốc của Revit (tan của góc nội bộ). Revit giả đổi góc bằng hệ
    /// số lạ (<see cref="FakeUnits.Angle"/>), nên tỉ số kỳ vọng tính bằng chính hệ số đó: lệnh nào tự đổi độ → radian bằng tay
    /// thì test đỏ.
    /// </summary>
    public sealed class Nc2RoofTests
    {
        private const string Rectangle = "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000},{\"x_mm\":0,\"y_mm\":8000}]";

        [Fact]
        public void SlopeInDegrees_BecomesRevitsRiseOverRun_AndComesBackInDegrees()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":30}");

                double ratio = Math.Tan(30 * FakeUnits.Angle);
                Assert.False(result["flat"].AsBoolean);
                Assert.Equal("slope_deg 30", result["slope_source"].AsString);
                Assert.Equal(4, result["edges"].Count);
                Assert.All(result["edges"].Items, e =>
                {
                    Assert.Equal(true, e["defines_slope"].AsBoolean);
                    Assert.Equal(30, e["slope_deg"].AsDouble);
                    Assert.Equal(Math.Round(ratio, 4), e["slope_ratio"].AsDouble);
                });

                FakeElement roof = Assert.Single(h.Revit.ElementsOf("Roofs"));
                double[] stored = ((string)roof.Extra["nc2.slopes"]!).Split(';').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Assert.All(stored, s => Assert.Equal(ratio, s, 12));
                Assert.Equal(80, result["outline_area_m2"].AsDouble);
                Assert.Equal(new[] { WriteScope.Normal }, h.Revit.CommittedScopes);
                Assert.Equal(new[] { ToolNames.TransactionName(RoofTools.CreateRoof) }, h.Revit.Committed);

                Assert.Equal(ToolNames.TransactionName(RoofTools.CreateRoof), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void NoSlopeGiven_MakesAFlatRoof_AndSaysSo()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + "}");
                Assert.Equal(true, result["flat"].AsBoolean);
                Assert.Equal("no slope given: flat roof", result["slope_source"].AsString);
                Assert.All(result["edges"].Items, e => Assert.Equal(false, e["defines_slope"].AsBoolean));
                Assert.Equal(0, result["overhang_mm"].AsDouble);
                Assert.Equal("-;-;-;-", h.Revit.ElementsOf("Roofs").Single().Extra["nc2.slopes"]);

                // slope_deg 0 cũng là mái bằng.
                JsonValue zero = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 1\",\"boundary\":" + Rectangle + ",\"slope_deg\":0}");
                Assert.Equal(true, zero["flat"].AsBoolean);
            }
        }

        [Fact]
        public void EdgeSlopes_FollowTheUsersEdges_EvenWhenTheOutlineIsClockwise()
        {
            using (var h = new ToolHarness())
            {
                // Theo chiều kim đồng hồ: cạnh 0 trái, 1 trên, 2 phải, 3 dưới. Dốc ở trên và dưới (hai đầu hồi trái / phải).
                const string clockwise = "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":8000},{\"x_mm\":10000,\"y_mm\":8000},{\"x_mm\":10000,\"y_mm\":0}]";
                JsonValue result = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + clockwise + ",\"edge_slopes_deg\":[0,25,0,25]}");
                bool[] defines = result["edges"].Items.Select(e => e["defines_slope"].AsBoolean!.Value).ToArray();
                Assert.Equal(new[] { false, true, false, true }, defines);
                Assert.Equal(8000, result["edges"][1]["start"]["y_mm"].AsDouble);
                Assert.Equal(8000, result["edges"][1]["end"]["y_mm"].AsDouble);
                Assert.Equal(25, result["edges"][3]["slope_deg"].AsDouble);

                // Revit nhận đường bao ngược chiều kim đồng hồ; cạnh của Revit: phải, trên, trái, dưới.
                FakeElement roof = h.Revit.ElementsOf("Roofs").Single();
                Assert.True(PlanGeometry.SignedArea(roof.Boundary) > 0);
                string[] stored = ((string)roof.Extra["nc2.slopes"]!).Split(';');
                Assert.Equal(new[] { "-", "x", "-", "x" }, stored.Select(s => s == "-" ? "-" : "x"));
                Assert.Equal(h.Revit.Mm(8000), roof.Boundary[1].Y);
                Assert.Equal(h.Revit.Mm(8000), roof.Boundary[2].Y);
            }
        }

        [Theory]
        [InlineData(0, 1, 2, 3)]
        [InlineData(3, 2, 1, 0)]
        public void Overhang_PushesEveryEdgeOutwards_InBothDirections(int a, int b, int c, int d)
        {
            var corners = new[] { new XY(0, 0), new XY(10000, 0), new XY(10000, 8000), new XY(0, 8000) };
            List<XY> ordered = new[] { corners[a], corners[b], corners[c], corners[d] }.ToList();
            List<XY> outline = RoofTools.Outline(ordered, 600);
            Assert.Equal(4, outline.Count);
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(ordered[i].X == 0 ? -600 : 10600, outline[i].X, 6);
                Assert.Equal(ordered[i].Y == 0 ? -600 : 8600, outline[i].Y, 6);
            }

            Assert.Equal(ordered, RoofTools.Outline(ordered, 0));
        }

        [Fact]
        public void Overhang_InTheResult_AndInTheModel()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":30,\"overhang_mm\":600,\"base_offset_mm\":200}");
                Assert.Equal(600, result["overhang_mm"].AsDouble);
                Assert.Equal(200, result["base_offset_mm"].AsDouble);
                Assert.Equal(-600, result["edges"][0]["start"]["x_mm"].AsDouble);
                Assert.Equal(-600, result["edges"][0]["start"]["y_mm"].AsDouble);
                Assert.Equal(10600, result["edges"][0]["end"]["x_mm"].AsDouble);
                Assert.Equal(Math.Round(11.2 * 9.2, 3), result["outline_area_m2"].AsDouble);
                Assert.Equal(400, result["thickness_mm"].AsDouble);
                FakeElement roof = h.Revit.ElementsOf("Roofs").Single();
                Assert.Equal(h.Revit.Mm(200), roof.Value);
                Assert.Contains(roof.Boundary, p => Math.Abs(p.X - h.Revit.Mm(10600)) < 1e-9 && Math.Abs(p.Y - h.Revit.Mm(8600)) < 1e-9);
            }
        }

        [Fact]
        public void ConcaveOutline_OverhangThatClosesTheNotch_IsRefused()
        {
            // Chữ U: khe rộng 1000 mm. Đua 600 mm làm hai mép khe chồng lên nhau; đua 400 mm thì được.
            const string u = "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":9000,\"y_mm\":0},{\"x_mm\":9000,\"y_mm\":6000},{\"x_mm\":5000,\"y_mm\":6000},"
                + "{\"x_mm\":5000,\"y_mm\":2000},{\"x_mm\":4000,\"y_mm\":2000},{\"x_mm\":4000,\"y_mm\":6000},{\"x_mm\":0,\"y_mm\":6000}]";
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + u + ",\"overhang_mm\":600}");
                Assert.Contains("overhang_mm 600 is too large", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Confirmation.Asked);

                JsonValue ok = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + u + ",\"overhang_mm\":400}");
                Assert.Equal(8, ok["edges"].Count);
            }
        }

        [Fact]
        public void BadArguments_AreRefusedBeforeRevitIsTouched()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();

                string crossing = h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":8000}]}");
                Assert.Contains("crosses itself", crossing);
                Assert.Contains("around the roof", crossing);
                Assert.DoesNotContain("floor", crossing);

                Assert.Contains("must be at most 75", h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":80}"));
                Assert.Contains("must be at most 3000", h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"overhang_mm\":3600}"));
                Assert.Contains("not both", h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":30,\"edge_slopes_deg\":[30,0,30,0]}"));
                string count = h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"edge_slopes_deg\":[30,0,30]}");
                Assert.Contains("edge_slopes_deg has 3 values but the boundary has 4 edges", count);
                string type = h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"roof_type\":\"Tile\",\"boundary\":" + Rectangle + "}");
                Assert.Contains("Basic Roof: Generic - 400mm", type);
                Assert.Contains("list_types", type);

                // Điểm cuối lặp điểm đầu được bỏ: 4 cạnh, 4 độ dốc.
                JsonValue closed = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000},"
                    + "{\"x_mm\":0,\"y_mm\":8000},{\"x_mm\":0,\"y_mm\":0}],\"edge_slopes_deg\":[30,0,30,0]}");
                Assert.Equal(4, closed["edges"].Count);
                Assert.Single(h.Revit.Committed);
                Assert.NotNull(h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void FailureHalfway_LeavesNoRoof()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Revit.FailAtWrite = 1;
                h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":30}");
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { ToolNames.TransactionName(RoofTools.CreateRoof) }, h.Revit.RolledBack);
            }
        }

        [Fact]
        public void RequestEdge_IsItsOwnInverse()
        {
            for (int n = 3; n < 9; n++)
            {
                for (int j = 0; j < n; j++)
                {
                    Assert.InRange(RoofTools.RequestEdge(n, j), 0, n - 1);
                    Assert.Equal(j, RoofTools.RequestEdge(n, RoofTools.RequestEdge(n, j)));
                }
            }
        }
    }
}
