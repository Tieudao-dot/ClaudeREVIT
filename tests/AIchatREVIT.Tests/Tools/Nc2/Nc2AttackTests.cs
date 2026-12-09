using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc2
{
    /// <summary>
    /// Bước test N2 (agent khác với agent viết N2): thử lách giới hạn của ba lệnh dầm, mái, cầu thang — tham số ở biên và quá
    /// biên, danh sách quá trần, ngưỡng hỏi lại cộng dồn trong một lượt với mái và cầu thang, lỗi giữa chừng sau khi cầu thang
    /// và lan can giả đã dựng, và tính đúng của đường bao đua mái (mỗi cạnh mới song song, cách cạnh khách đúng
    /// <c>overhang_mm</c>). Mọi lần bị từ chối: mô hình không đổi, không có bước hoàn tác mới, cổng không bị hỏi.
    /// </summary>
    public sealed class Nc2AttackTests
    {
        private const string Rectangle = "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000},{\"x_mm\":0,\"y_mm\":8000}]";

        private const string Levels = "\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0}";

        private const string OneBeam = "\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]";

        public static IEnumerable<object[]> RefusedCalls() => new[]
        {
            // Dầm: danh sách rỗng, toạ độ ngoài 1 000 km, độ lệch cao quá giới hạn, tầng / loại không có, loại của cột.
            new object[] { BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[]}", "segments" },
            new object[] { BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[{\"start\":{\"x_mm\":-2e9,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}", "x_mm" },
            new object[] { BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\"," + OneBeam + ",\"z_offset_mm\":1e7}", "z_offset_mm" },
            new object[] { BeamTools.CreateBeams, "{\"level\":\"Level 9\",\"beam_type\":\"300 x 600mm\"," + OneBeam + "}", "list_levels" },
            new object[] { BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 450mm\"," + OneBeam + "}", "kind=beam" },
            new object[] { BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0}}]}", "end" },

            // Mái: dốc âm / quá 75° (cả theo từng cạnh), đua âm / quá 3 m, quá nhiều điểm, ba điểm thẳng hàng, mũi nhọn quay
            // ngược (cạnh chồng lên nhau), mảnh gần như không có diện tích.
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":-5}", "slope_deg" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":75.01}", "at most 75" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"edge_slopes_deg\":[30,0,76,0]}", "at most 75" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"edge_slopes_deg\":[30,0,-1,0]}", "edge_slopes_deg" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"overhang_mm\":-600}", "overhang_mm" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"overhang_mm\":3000.5}", "at most 3000" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Polygon(ToolLimits.MaxFloorPoints + 1) + "}", "boundary" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0}]}", "almost no area" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":0},{\"x_mm\":5000,\"y_mm\":5000}]}", "around the roof" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0.5}]}", "closer than" },
            new object[] { RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"roof_type\":\"300 x 600mm\",\"boundary\":" + Rectangle + "}", "kind=roof" },

            // Cầu thang: bề rộng sát biên, hướng quá 360°, điểm ngoài 1 000 km, tầng / loại không có, thiếu điểm đầu.
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"width_mm\":599.9}", "at least 600" },
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"width_mm\":3000.1}", "at most 3000" },
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"width_mm\":-1200}", "width_mm" },
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":361}", "direction_deg" },
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"end\":{\"x_mm\":2e9,\"y_mm\":0}}", "x_mm" },
            new object[] { StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 9\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":0}", "list_levels" },
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":0,\"stairs_type\":\"Generic - 400mm\"}", "kind=stairs" },
            new object[] { StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"direction_deg\":0}", "start" },
            new object[] { StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":\"90\"}", "direction_deg" },
        };

        [Theory]
        [MemberData(nameof(RefusedCalls))]
        public void OutOfRangeOrWrongArguments_AreRefused_WithoutTouchingTheModel(string tool, string arguments, string mentions)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail(tool, arguments);
                Assert.True(error.Contains(mentions), error);
                Assert.False(HasVietnameseLetters(error), "lỗi gửi Claude phải là tiếng Anh: " + error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(0, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void ValuesExactlyOnTheLimits_AreAccepted()
        {
            using (var h = new ToolHarness())
            {
                JsonValue roof = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":" + Text(ToolLimits.MaxRoofSlopeDeg)
                    + ",\"overhang_mm\":" + Text(ToolLimits.MaxRoofOverhangMm) + "}");
                Assert.All(roof["edges"].Items, e => Assert.Equal(ToolLimits.MaxRoofSlopeDeg, e["slope_deg"].AsDouble));
                Assert.Equal(ToolLimits.MaxRoofOverhangMm, roof["overhang_mm"].AsDouble);

                JsonValue narrow = h.Ok(StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":-360,\"width_mm\":" + Text(ToolLimits.MinStairsWidthMm) + "}");
                Assert.Equal(ToolLimits.MinStairsWidthMm, narrow["width_mm"].AsDouble);
                JsonValue wide = h.Ok(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":20000,\"y_mm\":0},\"direction_deg\":360,\"width_mm\":"
                    + Text(ToolLimits.MaxStairsWidthMm) + "}");
                Assert.Equal(ToolLimits.MaxStairsWidthMm, wide["width_mm"].AsDouble);

                // Đúng trần số dầm: được, một bước hoàn tác (quá ngưỡng 50 nên hỏi một lần, đồng ý).
                JsonValue beams = h.Ok(BeamTools.CreateBeams, Nc2BeamTests.Beams(ToolLimits.MaxBeams));
                Assert.Equal(ToolLimits.MaxBeams, beams["created"].AsInt64);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(ToolLimits.MaxBeams, asked.ElementCount);
                Assert.Equal(4, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void RoofAfterFiftyBeamsInTheSameTurn_IsAsked_AndNoLeavesTheBeams()
        {
            using (var h = new ToolHarness())
            {
                h.NewTurn();
                h.Ok(BeamTools.CreateBeams, Nc2BeamTests.Beams(SafetyLimits.ConfirmAboveTurnElementCount - 1));
                h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + "}");
                Assert.Empty(h.Confirmation.Asked);
                string middle = h.Revit.Fingerprint();

                // 49 dầm + 1 mái = 50: chưa hỏi. Mái thứ hai là phần tử thứ 51 của lượt: hỏi, từ chối thì không đổi gì.
                h.Confirmation.Answer = false;
                string refused = h.Fail(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"slope_deg\":30}");
                Assert.False(string.IsNullOrWhiteSpace(refused));
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(RoofTools.CreateRoof, asked.ToolName);
                Assert.Equal(1, asked.ElementCount);
                Assert.Equal(SafetyLimits.ConfirmAboveTurnElementCount, asked.EarlierInTurn);
                Assert.Equal("Vẽ 1 mái dốc.", asked.Summary);
                Assert.Equal(middle, h.Revit.Fingerprint());
                Assert.Equal(2, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void ManyStairsUnderTheThreshold_StillAddUpInTheTurn()
        {
            using (var h = new ToolHarness())
            {
                h.NewTurn();
                h.Ok(BeamTools.CreateBeams, Nc2BeamTests.Beams(SafetyLimits.ConfirmAboveTurnElementCount - 2));
                h.Ok(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":100000,\"y_mm\":0},\"direction_deg\":0}");
                h.Ok(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":110000,\"y_mm\":0},\"direction_deg\":0}");
                Assert.Empty(h.Confirmation.Asked);

                h.Confirmation.Answer = false;
                h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":120000,\"y_mm\":0},\"direction_deg\":0}");
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(SafetyLimits.ConfirmAboveTurnElementCount, asked.EarlierInTurn);
                Assert.Equal(2, h.Revit.ElementsOf("Stairs").Count());
            }
        }

        [Fact]
        public void StairsFailingAfterRevitBuiltThemAndTheirRailings_LeaveNothing()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Revit.Nc2RailingsPerStairs = 2;
                h.Revit.Nc2FailAfterStairsBuilt = true;
                string error = h.Fail(StairsTools.CreateStairs, "{" + Levels + ",\"direction_deg\":90}");
                Assert.Contains("nothing was changed", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.ElementsOf("Stairs"));
                Assert.Empty(h.Revit.ElementsOf("Railings"));
                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, h.Revit.RolledBack);
                Assert.Equal(0, h.Revit.UndoSteps);
                Assert.Equal(0, h.Revit.Nc2RailingReads);
            }
        }

        [Fact]
        public void RoofBaseOffset_GoesThroughTheUnitConverter_AndComesBackInMm()
        {
            using (var h = new ToolHarness())
            {
                JsonValue roof = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"base_offset_mm\":-300}");
                Assert.Equal(-300, roof["base_offset_mm"].AsDouble);
                Assert.Equal(h.Revit.Mm(-300), Assert.Single(h.Revit.ElementsOf("Roofs")).Value, 9);
                Assert.Equal(400, roof["thickness_mm"].AsDouble);
            }
        }

        [Fact]
        public void RepeatedClosingPoint_IsDropped_AndEdgeSlopesCountTheRealEdges()
        {
            using (var h = new ToolHarness())
            {
                string closed = "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":0},{\"x_mm\":10000,\"y_mm\":8000},{\"x_mm\":0,\"y_mm\":8000},{\"x_mm\":0,\"y_mm\":0}]";
                JsonValue roof = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + closed + ",\"edge_slopes_deg\":[25,0,25,0]}");
                Assert.Equal(4, roof["edges"].Count);
                Assert.Equal(new[] { true, false, true, false }, roof["edges"].Items.Select(e => e["defines_slope"].AsBoolean == true));
                Assert.Equal("edge_slopes_deg", roof["slope_source"].AsString);

                JsonValue flat = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + Rectangle + ",\"edge_slopes_deg\":[0,0,0,0]}");
                Assert.True(flat["flat"].AsBoolean);
            }
        }

        /// <summary>
        /// Đua mái: với nhiều đa giác (lồi, lõm, chiều kim đồng hồ hay ngược, có điểm thẳng hàng), mỗi cạnh của đường bao mới song
        /// song với cạnh khách nhập, nằm phía ngoài, cách đúng <c>overhang</c>; diện tích lớn hơn.
        /// </summary>
        [Theory]
        [InlineData("0,0 10000,0 10000,8000 0,8000", 600)]
        [InlineData("0,0 0,8000 10000,8000 10000,0", 600)]
        [InlineData("0,0 5000,0 10000,0 10000,8000 0,8000", 450)]
        [InlineData("0,0 12000,0 12000,9000 7000,9000 7000,4000 4000,4000 4000,9000 0,9000", 900)]
        [InlineData("0,0 9000,1000 6000,7000 2500,6500", 3000)]
        [InlineData("0,0 20000,0 0,6000", 1200)]
        public void OverhangOutline_KeepsEveryEdgeParallel_AtTheOverhangDistance_Outside(string points, double overhang)
        {
            List<XY> corners = points.Split(' ').Select(p => p.Split(','))
                .Select(p => new XY(double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture))).ToList();
            List<XY> outline = RoofTools.Outline(corners, overhang);
            Assert.Equal(corners.Count, outline.Count);
            double sign = Math.Sign(PlanGeometry.SignedArea(corners));
            Assert.Equal(sign, Math.Sign(PlanGeometry.SignedArea(outline)));
            Assert.True(Math.Abs(PlanGeometry.SignedArea(outline)) > Math.Abs(PlanGeometry.SignedArea(corners)));

            int n = corners.Count;
            for (int i = 0; i < n; i++)
            {
                XY a = corners[i], b = corners[(i + 1) % n], p = outline[i], q = outline[(i + 1) % n];
                double length = a.DistanceTo(b);
                double ux = (b.X - a.X) / length, uy = (b.Y - a.Y) / length;

                // Song song: hai đầu mới cách đường của cạnh cũ cùng một khoảng (có dấu), bằng overhang, phía ngoài.
                double dp = ((p.X - a.X) * uy) - ((p.Y - a.Y) * ux);
                double dq = ((q.X - a.X) * uy) - ((q.Y - a.Y) * ux);
                Assert.Equal(overhang, sign * dp, 6);
                Assert.Equal(overhang, sign * dq, 6);
            }
        }

        /// <summary>
        /// Lỗ hổng test tìm được bằng cấy lỗi: test cũ chỉ dùng độ dốc xen kẽ [0, 25, 0, 25] — đối xứng, nên ánh xạ cạnh sai khi
        /// đảo chiều đường bao vẫn ra đúng. Ở đây mỗi cạnh một độ dốc khác nhau, đa giác không đối xứng, cả hai chiều: cạnh nào
        /// của Revit (so theo toạ độ hai đầu) cũng phải mang đúng độ dốc của cạnh khách nhập.
        /// </summary>
        [Theory]
        [InlineData("0,0 0,8000 4000,11000 10000,8000 10000,0", "10,20,0,40,50")]
        [InlineData("0,0 10000,0 10000,8000 4000,11000 0,8000", "10,20,0,40,50")]
        [InlineData("0,0 0,6000 9000,6000 9000,0", "0,35,15,0")]
        public void EveryEdgeKeepsItsOwnSlope_WhateverTheDirectionOfTheOutline(string points, string slopes)
        {
            using (var h = new ToolHarness())
            {
                List<XY> corners = points.Split(' ').Select(p => p.Split(','))
                    .Select(p => new XY(double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture))).ToList();
                List<double> degrees = slopes.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToList();
                string boundary = "[" + string.Join(",", corners.Select(c => "{\"x_mm\":" + Text(c.X) + ",\"y_mm\":" + Text(c.Y) + "}")) + "]";
                JsonValue result = h.Ok(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":" + boundary + ",\"edge_slopes_deg\":[" + slopes + "]}");

                int n = corners.Count;
                for (int i = 0; i < n; i++)
                {
                    JsonValue edge = result["edges"][i];
                    Assert.Equal(corners[i].X, edge["start"]["x_mm"].AsDouble);
                    Assert.Equal(corners[(i + 1) % n].Y, edge["end"]["y_mm"].AsDouble);
                    Assert.Equal(degrees[i] > 0, edge["defines_slope"].AsBoolean);
                    if (degrees[i] > 0)
                    {
                        Assert.Equal(degrees[i], edge["slope_deg"].AsDouble);
                    }
                }

                // Phía Revit: cạnh k của đường bao gửi đi (ngược chiều kim đồng hồ) là cạnh nào của khách, theo toạ độ.
                FakeElement roof = Assert.Single(h.Revit.ElementsOf("Roofs"));
                Assert.True(PlanGeometry.SignedArea(roof.Boundary) > 0);
                string[] stored = ((string)roof.Extra["nc2.slopes"]!).Split(';');
                Assert.Equal(n, stored.Length);
                for (int k = 0; k < n; k++)
                {
                    XY a = roof.Boundary[k], b = roof.Boundary[(k + 1) % n];
                    int user = Enumerable.Range(0, n).Single(i => (Same(h, corners[i], a) && Same(h, corners[(i + 1) % n], b))
                        || (Same(h, corners[i], b) && Same(h, corners[(i + 1) % n], a)));
                    if (degrees[user] > 0)
                    {
                        Assert.Equal(Math.Tan(degrees[user] * FakeUnits.Angle), double.Parse(stored[k], CultureInfo.InvariantCulture), 12);
                    }
                    else
                    {
                        Assert.Equal("-", stored[k]);
                    }
                }
            }
        }

        private static bool Same(ToolHarness h, XY userMm, XY internalPoint) =>
            Math.Abs(h.Revit.Mm(userMm.X) - internalPoint.X) < 1e-9 && Math.Abs(h.Revit.Mm(userMm.Y) - internalPoint.Y) < 1e-9;

        private static string Polygon(int count) =>
            "[" + string.Join(",", Enumerable.Range(0, count).Select(i =>
            {
                double angle = 2 * Math.PI * i / count;
                return "{\"x_mm\":" + Text(Math.Round(10000 * Math.Cos(angle), 1)) + ",\"y_mm\":" + Text(Math.Round(10000 * Math.Sin(angle), 1)) + "}";
            })) + "]";

        private static string Text(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Chữ cái có dấu (Latin mở rộng, gồm mọi chữ tiếng Việt); mũi tên hay ký hiệu khác vẫn được.</summary>
        private static bool HasVietnameseLetters(string text) => text.Any(c => (c >= '\u00C0' && c <= '\u024F') || (c >= '\u1E00' && c <= '\u1EFF'));
    }
}
