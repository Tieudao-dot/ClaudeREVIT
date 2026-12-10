using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M3
{
    /// <summary>
    /// Bước test M3 (agent test, không viết M3): thử phá hai lệnh cầu thang và hình học. Chiếu nghỉ dự phòng (khi Revit không tự dựng
    /// được) không được chồng lên thân vế ở mọi kiểu nối, không chỉ chữ L vuông và chữ U; tầng quá gần cho thang xoắn bị từ chối có lý
    /// do; số cực lớn, chuỗi dài, ký tự điều khiển, vế chạm mép, nối lệch vài mm.
    /// </summary>
    public sealed class M3KiemLaiTests
    {
        private const double Width = 1100;

        private static readonly IUnitConverter Units = new M3GeometryTests.RadianUnits();

        private const string Spiral = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":5000,\"y_mm\":5000},\"radius_mm\":1000,\"start_angle_deg\":0";

        private static PathPoint P(double x, double y, bool arc = false) => new PathPoint(new XY(x, y), arc);

        private static IReadOnlyList<IReadOnlyList<PathPoint>> Runs(params PathPoint[][] runs) => runs.Select(r => (IReadOnlyList<PathPoint>)r).ToList();

        private static string Sketched(string runs, double width = Width) =>
            "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":" + width.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"runs\":" + runs + "}";

        public static IEnumerable<object[]> Joints() => new[]
        {
            // Tên, vế dưới, vế trên.
            new object[] { "L vuông", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(2500, 3000) } },
            new object[] { "L trái", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(-2500, 3000) } },
            new object[] { "góc 45°", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(2000, 5000) } },
            new object[] { "góc 60°", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(2598.08, 4500) } },
            new object[] { "thẳng qua góc chung", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(0, 6000) } },
            new object[] { "U sát mép", new[] { P(0, 0), P(0, 3000) }, new[] { P(1100, 3000), P(1100, 0) } },
            new object[] { "U cách 1300", new[] { P(0, 0), P(0, 3000) }, new[] { P(1300, 3000), P(1300, 0) } },
            new object[] { "chiếu nghỉ thẳng ngắn hơn bề rộng", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3800), P(0, 6000) } },
            new object[] { "chiếu nghỉ thẳng dài hơn bề rộng", new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 4800), P(0, 7000) } },
            new object[] { "chiếu nghỉ thẳng lệch ngang", new[] { P(0, 0), P(0, 3000) }, new[] { P(300, 3800), P(300, 6000) } },
            new object[] { "U chéo (vế trên đi chếch)", new[] { P(0, 0), P(0, 3000) }, new[] { P(1300, 3000), P(2000, 0) } },
        };

        /// <summary>
        /// Chiếu nghỉ dự phòng phải (1) không lấn vào thân vế dưới hay vế trên (thử dày đặc các điểm bên trong đa giác; thân co vào
        /// 1 mm, chạm mép thì được), (2) phủ hai đầu đường bậc ở chỗ nối (đường bậc cuối vế dưới, đường bậc đầu vế trên), (3) ngược
        /// chiều kim đồng hồ, có diện tích. Kiểu nối không có đa giác an toàn thì danh sách rỗng (chỉ dựng được nếu Revit tự dựng).
        /// </summary>
        [Theory]
        [MemberData(nameof(Joints))]
        public void FallbackLanding_NeverOverlapsTheRuns_AndJoinsBothRisers(string name, PathPoint[] lower, PathPoint[] upper)
        {
            SketchedLayout layout = SketchedRunGeometry.Layout(Runs(lower, upper), Width, Units);
            IReadOnlyList<XY> landing = Assert.Single(layout.Landings);
            if (name.StartsWith("U chéo", StringComparison.Ordinal) && landing.Count == 0)
            {
                return;
            }

            Assert.True(PlanGeometry.SignedArea(landing) > 1, name + ": ngược chiều kim đồng hồ, có diện tích");
            foreach (XY sample in Samples(landing))
            {
                Assert.False(StrictlyInsideStraightBody(layout.Runs[0], sample), name + ": điểm " + sample + " của chiếu nghỉ nằm trong thân vế dưới");
                Assert.False(StrictlyInsideStraightBody(layout.Runs[1], sample), name + ": điểm " + sample + " của chiếu nghỉ nằm trong thân vế trên");
            }

            SketchedRunCurves low = SketchedRunGeometry.RunCurves(layout.Runs[0], Width, 2);
            SketchedRunCurves up = SketchedRunGeometry.RunCurves(layout.Runs[1], Width, 2);
            PlanCurve top = low.Risers[low.Risers.Count - 1];
            PlanCurve bottom = up.Risers[0];
            foreach (XY p in new[] { top.Start, top.End, bottom.Start, bottom.End })
            {
                Assert.True(InsideOrOnConvex(landing, p), name + ": điểm " + p + " của đường bậc ở chỗ nối nằm ngoài chiếu nghỉ");
            }
        }

        /// <summary>Kiểu nối không có đa giác an toàn (chữ U lệch cao): Revit không tự dựng được thì lệnh báo lỗi có lý do, không để gì lại.</summary>
        [Fact]
        public void NoSafeFallbackLanding_AndNoAutomaticLanding_IsRefused_LeavingNothing()
        {
            // Chữ U nhưng vế trên bắt đầu cao hơn đầu vế dưới 400 mm: hình chữ nhật đẩy thêm một bề rộng lấn vào thân vế trên.
            const string runs = "[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],[{\"x_mm\":1300,\"y_mm\":3400},{\"x_mm\":1300,\"y_mm\":400}]]";
            SketchedLayout layout = SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1300, 3400), P(1300, 400) }), Width, Units);
            Assert.Empty(Assert.Single(layout.Landings));

            using (var h = new ToolHarness())
            {
                // Revit tự dựng được: vẫn làm.
                JsonValue ok = h.Ok(StairsSketchTools.CreateSketchedStairs, Sketched(runs));
                Assert.Equal(new[] { "automatic" }, ok["landings"].Items.Select(l => l.AsString));
                h.Revit.Undo();

                string before = h.Revit.Fingerprint();
                h.Revit.M3NoAutomaticLanding = true;
                string error = h.Fail(StairsSketchTools.CreateSketchedStairs, Sketched(runs));
                Assert.Contains("between runs[0] and runs[1]", error);
                Assert.EndsWith("Nothing was changed.", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs) }, h.Revit.RolledBack);
            }
        }

        /// <summary>Chữ L vuông và chữ U giữ đúng hình cũ (ô vuông bề rộng × bề rộng; hình chữ nhật phủ hai đầu vế).</summary>
        [Fact]
        public void FallbackLanding_OfAnLAndAU_KeepsItsShape()
        {
            IReadOnlyList<XY> l = Assert.Single(SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3000), P(2500, 3000) }), Width, Units).Landings);
            Assert.Equal(Width * Width, PlanGeometry.SignedArea(l), 3);
            IReadOnlyList<XY> u = Assert.Single(SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(1300, 3000), P(1300, 0) }), Width, Units).Landings);
            Assert.Equal(2400 * Width, PlanGeometry.SignedArea(u), 3);

            // Chiếu nghỉ thẳng: đúng phần giữa hai đầu vế (800 mm), không lấn vào vế.
            IReadOnlyList<XY> straight = Assert.Single(SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(0, 3800), P(0, 6000) }), Width, Units).Landings);
            Assert.Equal(800 * Width, PlanGeometry.SignedArea(straight), 3);
            Assert.Equal(3000, straight.Min(p => p.Y), 6);
            Assert.Equal(3800, straight.Max(p => p.Y), 6);
        }

        [Fact]
        public void SpiralStairs_BetweenLevelsTooClose_AreRefusedWithAReason()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Levels.Add(new LevelInfo(901, "Mezzanine", h.Revit.Mm(150)));
                string before = h.Revit.Fingerprint();
                string spiral = h.Fail(StairsSpiralTools.CreateSpiralStairs, Spiral.Replace("\"top_level\":\"Level 2\"", "\"top_level\":\"Mezzanine\"") + "}");
                Assert.Contains("1 riser", spiral);
                Assert.Contains("at least 2", spiral);
                Assert.EndsWith("Nothing was changed.", spiral);
                string sketched = h.Fail(StairsSketchTools.CreateSketchedStairs, Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}]]").Replace("\"top_level\":\"Level 2\"", "\"top_level\":\"Mezzanine\""));
                Assert.Contains("too few", sketched);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Equal(0, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void HugeNumbers_LongText_AndControlCharacters_AreRefusedBeforeTheGate()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                foreach (string bad in new[]
                {
                    Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":1e400") + "}",
                    Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":-1000") + "}",
                    Spiral.Replace("\"radius_mm\":1000", "\"radius_mm\":0") + "}",
                    Spiral.Replace("\"start_angle_deg\":0", "\"start_angle_deg\":-1e400") + "}",
                    Spiral + ",\"width_mm\":1e400}",
                    Spiral + ",\"width_mm\":-900}",
                    Spiral.Replace("\"y_mm\":5000", "\"y_mm\":-1e400") + "}",
                    Spiral + ",\"clockwise\":\"yes\"}",
                    Spiral + ",\"stairs_type\":\"" + new string('x', 200000) + "\"}",
                    Spiral.Replace("\"Level 1\"", "\"Level 1\\u0000\\u202e\"") + "}",
                })
                {
                    string error = h.Fail(StairsSpiralTools.CreateSpiralStairs, bad);
                    Assert.True(error.Length < 20000, "lỗi không được lặp lại chuỗi quá dài: " + error.Length);
                }

                foreach (string bad in new[]
                {
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":1e400}]]"),
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}]]").Replace("\"width_mm\":1100", "\"width_mm\":1e400"),
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}]]", 0),
                    Sketched("[]"),
                    Sketched("[[]]"),
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0}]]"),
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":0}]]"),
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000,\"arc_through\":true}]]"),
                    Sketched("[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000,\"z_mm\":5}]]"),
                    Sketched("[" + string.Join(",", Enumerable.Range(0, ToolLimits.MaxSketchedRuns + 1).Select(i => "[{\"x_mm\":" + (i * 3000) + ",\"y_mm\":0},{\"x_mm\":" + (i * 3000) + ",\"y_mm\":3000}]")) + "]"),
                    Sketched("[[" + string.Join(",", Enumerable.Range(0, ToolLimits.MaxStairsPathPoints + 1).Select(i => "{\"x_mm\":0,\"y_mm\":" + (i * 100) + "}")) + "]]"),
                })
                {
                    string error = h.Fail(StairsSketchTools.CreateSketchedStairs, bad);
                    Assert.True(error.Length < 20000, "lỗi không được lặp lại chuỗi quá dài: " + error.Length);
                }

                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Confirmation.Asked);
                Assert.Empty(h.Revit.Committed);
            }
        }

        /// <summary>Vế sau bắt đầu lệch vài mm khỏi điểm cuối vế trước (Claude làm tròn): không thành chiếu nghỉ góc, bị từ chối có lý do.</summary>
        [Fact]
        public void ACornerMissedByAFewMillimetres_IsRefused_NotBuiltAsOverlappingRuns()
        {
            string error = Assert.Throws<ToolException>(() => SketchedRunGeometry.Layout(Runs(new[] { P(0, 0), P(0, 3000) }, new[] { P(3, 3000), P(2500, 3000) }), Width, Units)).Message;
            Assert.Contains("overlap", error);
            Assert.EndsWith("Nothing was changed.", error);
        }

        /// <summary>
        /// Vế rất ngắn cạnh vế rất dài: phần chia theo tỉ lệ dưới một mặt bậc vẫn phải được làm tròn lên một mặt bậc (ít nhất 2 bậc
        /// mỗi vế), tổng vẫn đúng số bậc (cấy lỗi "cho vế 0 mặt bậc" ở bước test M3 không test nào bắt).
        /// </summary>
        [Fact]
        public void AShortRunBesideAVeryLongOne_StillGetsTwoRisers()
        {
            int[] risers = SketchedRunGeometry.AllocateRisers(new[] { 600.0, 30000.0 }, 22, 250, Units);
            Assert.Equal(new[] { 2, 20 }, risers);
            risers = SketchedRunGeometry.AllocateRisers(new[] { 30000.0, 550.0, 30000.0 }, 22, 250, Units);
            Assert.All(risers, r => Assert.True(r >= 2));
            Assert.Equal(22, risers.Sum());
        }

        /// <summary>Bốn vế, mỗi vế 50 điểm có cung: hình học vẫn tính được (không treo vì kiểm chồng nhau).</summary>
        [Fact]
        public void FourRunsOfFiftyPoints_WithArcs_AreLaidOut()
        {
            var runs = new List<PathPoint[]>();
            for (int r = 0; r < ToolLimits.MaxSketchedRuns; r++)
            {
                double x = r * 3000;
                var points = new List<PathPoint>();
                for (int i = 0; i < ToolLimits.MaxStairsPathPoints; i++)
                {
                    // Đường lượn sóng rất nhẹ: điểm chẵn trên trục, điểm lẻ là điểm giữa cung lệch 1 mm (gần thẳng, tiếp tuyến gần liền).
                    points.Add(P(x + (i % 2 == 1 ? 1 : 0), i * 200, i % 2 == 1 && i < ToolLimits.MaxStairsPathPoints - 1));
                }

                runs.Add(points.ToArray());
            }

            try
            {
                SketchedRunGeometry.Layout(Runs(runs.ToArray()), Width, Units);
            }
            catch (ToolException ex)
            {
                // Được phép từ chối (góc gấp giữa các cung), nhưng phải là lỗi có lý do, không phải treo hay lỗi lạ.
                Assert.EndsWith("Nothing was changed.", ex.Message);
            }
        }

        /// <summary>Lệnh theo nét và lệnh xoắn liên tiếp trong một lượt: mỗi lệnh một bước Ctrl+Z, Ctrl+Z hai lần về như cũ.</summary>
        [Fact]
        public void TwoStairsInOneTurn_AreTwoUndoSteps()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                h.Ok(StairsSpiralTools.CreateSpiralStairs, Spiral + "}");
                h.Ok(StairsSketchTools.CreateSketchedStairs, M3SketchedTests.LShape);
                Assert.Equal(2, h.Revit.UndoSteps);
                Assert.Equal(2, h.Revit.ElementsOf("Stairs").Count());
                h.Revit.Undo();
                h.Revit.Undo();
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        /// <summary>
        /// Phần Revit thật (không chạy được ở đây) kiểm tĩnh thêm những chỗ cấy lỗi mà <c>M3StaticTests</c> không bắt: chiều quay và góc
        /// đầu truyền đúng cho cả <c>CreateSpiralRun</c> lẫn lần chỉnh góc; tầng quá gần bị từ chối trước <c>CreateSpiralRun</c>; chiếu
        /// nghỉ dự phòng rỗng thì báo lỗi trước khi dựng; chiếu nghỉ dựng ở đỉnh vế dưới (cao độ tương đối).
        /// </summary>
        [Fact]
        public void RevitWriterM3_PassesDirectionAndElevations_AndRefusesMissingShapes()
        {
            string writer = string.Join("\n", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitWriter.M3.cs")).Split('\n')
                .Select(line => line.TrimStart().StartsWith("//", StringComparison.Ordinal) ? string.Empty : line));
            string spiral = Body(writer, "public CreatedSpiralStairs CreateSpiralStairs(");
            Assert.Equal(2, Regex.Matches(spiral, @"center, radius, request\.StartAngle, (included|adjusted), request\.Clockwise, StairsRunJustification\.Center\)").Count);
            Assert.DoesNotContain("!request.Clockwise", spiral);
            int few = spiral.IndexOf("if (needed < 2)", StringComparison.Ordinal);
            int fewThrow = spiral.IndexOf("throw SpiralRunGeometry.TooFewRisers(needed, stairs.Height, Units);", StringComparison.Ordinal);
            int create = spiral.IndexOf("StairsRun.CreateSpiralRun(", StringComparison.Ordinal);
            Assert.True(few > 0 && fewThrow > few && create > fewThrow, "thang xoắn: tầng quá gần (dưới 2 bậc) phải bị từ chối trước CreateSpiralRun");

            string landing = Body(writer, "private string M3Landing(");
            int empty = landing.IndexOf("if (polygon.Count < 3)", StringComparison.Ordinal);
            int emptyThrow = landing.IndexOf("throw SketchedRunGeometry.NoLanding(index);", StringComparison.Ordinal);
            int loop = landing.IndexOf("new CurveLoop()", StringComparison.Ordinal);
            Assert.True(empty > 0 && emptyThrow > empty && loop > emptyThrow, "chiếu nghỉ: không có đa giác dự phòng thì báo lỗi trước khi dựng");
            Assert.Contains("StairsLanding.CreateSketchedLanding(_doc, stairsId, loop, lower.TopElevation)", landing);
        }

        private static string Body(string text, string signature)
        {
            int start = text.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature);
            int open = text.IndexOf('{', start);
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return text.Substring(open, i - open + 1);
                }
            }

            throw new InvalidOperationException("không tìm thấy cuối thân hàm " + signature);
        }

        private static bool StrictlyInsideStraightBody(IReadOnlyList<PlanCurve> path, XY p)
        {
            foreach (PlanCurve c in path)
            {
                Assert.False(c.IsArc, "test chỉ dựng vế thẳng");
                XY t = c.TangentAt(0);
                double along = ((p.X - c.Start.X) * t.X) + ((p.Y - c.Start.Y) * t.Y);
                double across = (-(p.X - c.Start.X) * t.Y) + ((p.Y - c.Start.Y) * t.X);
                if (along > 1 && along < c.Length - 1 && Math.Abs(across) < (Width / 2) - 1)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Điểm rải đều bên trong đa giác lồi (quạt tam giác từ đỉnh đầu, lưới toạ độ trọng tâm).</summary>
        private static IEnumerable<XY> Samples(IReadOnlyList<XY> polygon)
        {
            const int n = 24;
            for (int k = 1; k + 1 < polygon.Count; k++)
            {
                XY a = polygon[0], b = polygon[k], c = polygon[k + 1];
                for (int i = 0; i <= n; i++)
                {
                    for (int j = 0; i + j <= n; j++)
                    {
                        double u = (double)i / n, v = (double)j / n, w = 1 - u - v;
                        yield return new XY((a.X * w) + (b.X * u) + (c.X * v), (a.Y * w) + (b.Y * u) + (c.Y * v));
                    }
                }
            }
        }

        private static bool InsideOrOnConvex(IReadOnlyList<XY> polygon, XY p)
        {
            for (int i = 0; i < polygon.Count; i++)
            {
                XY a = polygon[i];
                XY b = polygon[(i + 1) % polygon.Count];
                double cross = ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
                if (cross < -1e-6 * Math.Max(1, a.DistanceTo(b)))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
