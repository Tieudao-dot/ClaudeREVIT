using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA7
{
    /// <summary>Test độc lập việc A7: những đường có thể bỏ sót va chạm hay nói "sạch" sai, đối chiếu vét cạn viết riêng.</summary>
    public sealed class ClashAuditTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        private FakeRevit R => _h.Revit;

        public void Dispose() => _h.Dispose();

        private const string WallBeam = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}";

        private JsonValue Check(string extra = "", string sets = WallBeam) => _h.Ok("check_3d", "{" + sets + extra + "}");

        private static List<JsonValue> Items(JsonValue result) => result["items"].Items.ToList();

        private static string V(JsonValue result) => result["verdict"].AsString!;

        private static string Warning(JsonValue result) => result["warning"].IsMissing ? string.Empty : result["warning"].AsString!;

        /// <summary>Máng cáp, ống thành mỏng xuyên qua dầm: thể tích nhỏ so với diện tích nhưng là va chạm thật.</summary>
        [Fact]
        public void ThinWalledShapesGoingRightThrough_AreClashes()
        {
            // Thành dày 1,5 mm, rộng 300, xuyên 200: 6V/A khoảng 4,5 mm nhưng xuyên hết.
            double volume = 1.5 * 300 * 200;
            double area = 2 * ((1.5 * 300) + (1.5 * 200) + (300 * 200));
            var piece = new VsA7Piece(volume, area, new ViewBox3(default, new Vec3(200, 300, 100)));
            Assert.Equal(100, ClashGeometry.Depth(piece), 9);
            Assert.Equal(100, ClashGeometry.Depth(new VsA7Piece(volume, area, new ViewBox3(default, new Vec3(200, 300, 100))) { Width = 200 }), 9);
        }

        [Fact]
        public void FlatSliver_UsesItsOwnWidth_NotTheTiltedBox()
        {
            var sliver = new VsA7Piece(1, 200, new ViewBox3(default, new Vec3(7, 7, 10))) { Width = 0.01 };
            Assert.Equal(0.01, ClashGeometry.Depth(sliver), 9);
        }

        [Fact]
        public void JoinedPairThatStillOverlaps_IsReportedAndFlagged()
        {
            FakeElement wall = R.VsA7Add("Walls", "W", 0, 0, 0, 5000, 200, 3000);
            FakeElement beam = R.VsA7Add("Structural Framing", "B", 100, 0, 2000, 3000, 200, 2300);
            R.VsA7Join(wall, beam);
            Assert.Equal(1, Check()["skipped"]["joined"].AsInt64); // Join đã cắt bỏ phần chồng: không báo
            R.VsA7JoinedStillOverlapping.Add((wall.Id, beam.Id));
            JsonValue result = Check();
            Assert.Equal("clashes_found", V(result));
            Assert.True(Assert.Single(Items(result))["joined_in_revit"].AsBoolean);
            Assert.Equal(0, result["skipped"]["joined"].AsInt64);
        }

        [Fact]
        public void ClosedWorksets_AreNeverClean()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            R.VsA7Add("Structural Framing", "B", 5000, 0, 0, 6000, 200, 300);
            R.VsA7ClosedWorksets.Add(0);
            JsonValue host = Check();
            Assert.Equal("incomplete", V(host));
            Assert.Contains("workset", Warning(host));

            R.VsA7ClosedWorksets.Clear();
            var link = new FakeRevit.FakeLink(900, "KC.rvt");
            R.VsA7FakeLinks.Add(link);
            R.VsA7Add("Structural Framing", "L", 5000, 0, 0, 6000, 200, 300, link);
            R.VsA7ClosedWorksets.Add(900);
            JsonValue linked = Check(sets: "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"links\"}");
            Assert.Equal("incomplete", V(linked));
            Assert.Contains("KC.rvt", Warning(linked));
        }

        [Fact]
        public void NestedAttachedLinks_AreNotClean_AndLinksLeftOutAreNamed()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            R.VsA7Add("Structural Framing", "B", 5000, 0, 0, 6000, 200, 300);
            R.VsA7FakeLinks.Add(new FakeRevit.FakeLink(900, "KC.rvt") { NestedLinks = true });

            // Chỉ soát mô hình đang mở: phải nói file liên kết không nằm trong lượt soát.
            JsonValue host = Check();
            Assert.Equal("no_clash_found", V(host));
            Assert.Equal("KC.rvt", Assert.Single(host["linked_files_not_checked"].Items).AsString);
            Assert.Contains("linked", Warning(host), StringComparison.OrdinalIgnoreCase);

            JsonValue linked = Check(sets: "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"links\"}");
            Assert.Equal("incomplete", V(linked));
            Assert.Contains("nested", Warning(linked));
            Assert.True(linked["linked_files_not_checked"].IsMissing);
        }

        /// <summary>Tường dựng tại chỗ hay DirectShape (nhất là file từ IFC) thuộc category Walls vẫn phải được soát khi hỏi "wall".</summary>
        [Fact]
        public void WallShapedElementsThatAreNotRevitWalls_AreStillChecked()
        {
            FakeElement shape = R.VsA7Add("Walls", "DirectShape", 0, 0, 0, 1000, 200, 3000);
            shape.Extra[FakeRevit.VsA7NotWallClassKey] = true;
            R.VsA7Add("Structural Framing", "B", 500, 0, 2000, 2000, 200, 2300);
            JsonValue result = Check();
            Assert.Equal("clashes_found", V(result));
            Assert.Equal(shape.Id, Assert.Single(Items(result))["a"]["id"].AsInt64);
        }

        [Fact]
        public void ARunThatStartsAlreadyOverTime_StillMovesForward()
        {
            for (int i = 0; i < 4; i++)
            {
                R.VsA7Add("Walls", "W" + i, i * 3000, 0, 0, (i * 3000) + 1000, 200, 3000);
                R.VsA7Add("Structural Framing", "B" + i, (i * 3000) + 500, 0, 2000, (i * 3000) + 1500, 200, 2300);
            }

            R.VsA7Clock = () => TimeSpan.FromMinutes(10); // đọc phần tử đã quá hạn
            string cursor = string.Empty;
            var seen = new HashSet<long>();
            for (int call = 0; call < 10; call++)
            {
                JsonValue result = Check(cursor.Length == 0 ? string.Empty : ",\"continue_from\":\"" + cursor + "\"");
                seen.UnionWith(Items(result).Select(i => i["a"]["id"].AsInt64!.Value));
                if (result["continue_from"].IsMissing)
                {
                    Assert.Equal(4, seen.Count);
                    return;
                }

                Assert.True(result["pairs_checked"].AsInt64 >= 1);
                Assert.NotEqual("no_clash_found", V(result));
                cursor = result["continue_from"].AsString!;
            }

            Assert.Fail("continue_from never finishes");
        }

        [Fact]
        public void MovingAnElementOrChangingTolerance_InvalidatesTheCursor()
        {
            var walls = new List<FakeElement>();
            for (int i = 0; i < 5; i++)
            {
                walls.Add(R.VsA7Add("Walls", "W" + i, i * 3000, 0, 0, (i * 3000) + 1000, 200, 3000));
                R.VsA7Add("Structural Framing", "B" + i, (i * 3000) + 500, 0, 2000, (i * 3000) + 1500, 200, 2300);
            }

            int reads = 0;
            R.VsA7Clock = () => TimeSpan.FromSeconds(++reads * 40);
            string cursor = Check()["continue_from"].AsString!;
            R.VsA7Clock = null;
            Assert.Contains("continue_from does not match", _h.Fail("check_3d", "{" + WallBeam + ",\"tolerance_mm\":50,\"continue_from\":\"" + cursor + "\"}"));

            // Cùng danh sách cặp nhưng phần tử đã dời một chút.
            walls[0].Extra[FakeRevit.VsA7BoxKey] = new ViewBox3(new Vec3(0, 0, 0), new Vec3(R.Mm(900), R.Mm(200), R.Mm(3000)));
            Assert.Contains("continue_from does not match", _h.Fail("check_3d", "{" + WallBeam + ",\"continue_from\":\"" + cursor + "\"}"));
        }

        /// <summary>Vét cạn viết riêng: liên kết xoay 90·k độ, lật, tịnh tiến; dung sai và khoảng hở; chia lượt theo giờ và chia trang.</summary>
        [Theory]
        [InlineData(1, 0, 0)]
        [InlineData(2, 0, 40)]
        [InlineData(3, 1, 0)]
        [InlineData(4, 3, 120)]
        [InlineData(5, 2, 300)]
        [InlineData(6, 0, 0)]
        public void RandomLinkedModel_MatchesBruteForce_AcrossCursorsAndPages(int seed, int turns, int clearance)
        {
            var r = new Random(seed);
            bool mirror = seed % 2 == 0;
            int ox = r.Next(-20, 20) * 100, oy = r.Next(-20, 20) * 100, oz = r.Next(-4, 4) * 100;
            int[] axisX = turns == 0 ? new[] { 1, 0 } : turns == 1 ? new[] { 0, 1 } : turns == 2 ? new[] { -1, 0 } : new[] { 0, -1 };
            int[] axisY = { -axisX[1] * (mirror ? -1 : 1), axisX[0] * (mirror ? -1 : 1) };
            var link = new FakeRevit.FakeLink(900, "KC.rvt")
            {
                Transform = new VsA7Transform(new Vec3(R.Mm(ox), R.Mm(oy), R.Mm(oz)), new Vec3(axisX[0], axisX[1], 0), new Vec3(axisY[0], axisY[1], 0), new Vec3(0, 0, 1)),
            };
            R.VsA7FakeLinks.Add(link);

            int[] Cube() => new[] { r.Next(-12, 12) * 130, r.Next(-12, 12) * 130, r.Next(0, 10) * 130, r.Next(1, 7) * 130, r.Next(1, 7) * 130, r.Next(1, 7) * 130 };
            (double Lo, double Hi) Span(double p, double q) => (Math.Min(p, q), Math.Max(p, q));
            var walls = new List<(long Id, (double, double)[] B)>();
            var beams = new List<(long Id, (double, double)[] B)>();
            for (int i = 0; i < 45; i++)
            {
                int[] w = Cube();
                FakeElement wall = R.VsA7Add("Walls", "W" + i, w[0], w[1], w[2], w[0] + w[3], w[1] + w[4], w[2] + w[5]);
                walls.Add((wall.Id, new (double, double)[] { (w[0], w[0] + w[3]), (w[1], w[1] + w[4]), (w[2], w[2] + w[5]) }));
                int[] b = Cube();
                FakeElement beam = R.VsA7Add("Structural Framing", "B" + i, b[0], b[1], b[2], b[0] + b[3], b[1] + b[4], b[2] + b[5], link);
                (double X, double Y) Map(double x, double y) => (ox + (axisX[0] * x) + (axisY[0] * y), oy + (axisX[1] * x) + (axisY[1] * y));
                var p = Map(b[0], b[1]);
                var q = Map(b[0] + b[3], b[1] + b[4]);
                beams.Add((beam.Id, new[] { Span(p.X, q.X), Span(p.Y, q.Y), (oz + b[2], (double)(oz + b[2] + b[5])) }));
            }

            const int Tolerance = 5;
            var expected = new HashSet<(long, long)>();
            var borderline = new HashSet<(long, long)>(); // cách đúng bằng khoảng hở: sai số dấu phẩy quyết, bỏ khỏi so sánh
            foreach (var w in walls)
            {
                foreach (var b in beams)
                {
                    double[] o = Enumerable.Range(0, 3).Select(k => Math.Min(w.B[k].Item2, b.B[k].Item2) - Math.Max(w.B[k].Item1, b.B[k].Item1)).ToArray();
                    bool clash = o.All(v => v > Tolerance);
                    double distance = Math.Sqrt(o.Sum(v => Math.Pow(Math.Max(0, -v), 2)));
                    bool near = clearance > 0 && distance < clearance - 0.001;
                    if (clearance > 0 && !clash && Math.Abs(distance - clearance) <= 0.001)
                    {
                        borderline.Add((w.Id, b.Id));
                    }

                    if (clash || near)
                    {
                        expected.Add((w.Id, b.Id));
                    }
                }
            }

            string sets = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"links\"}" + (clearance > 0 ? ",\"clearance_mm\":" + clearance : "");
            var found = new List<(long, long)>();
            string cursor = string.Empty;
            int calls = 0;
            while (true)
            {
                Assert.True(++calls < 500);
                string resume = cursor.Length == 0 ? string.Empty : ",\"continue_from\":\"" + cursor + "\"";
                int reads = 0;
                R.VsA7Clock = () => TimeSpan.FromSeconds(++reads * 7); // mỗi lượt chỉ soát một phần
                var chunk = new List<(long, long)>();
                int offset = 0;
                string next = string.Empty;
                while (true)
                {
                    reads = 0;
                    JsonValue page = Check(resume + ",\"limit\":7,\"offset\":" + offset, sets);
                    chunk.AddRange(Items(page).Select(i => (i["a"]["id"].AsInt64!.Value, i["b"]["id"].AsInt64!.Value)));
                    next = page["continue_from"].IsMissing ? string.Empty : page["continue_from"].AsString!;
                    if (page["next_offset"].IsMissing)
                    {
                        break;
                    }

                    offset = (int)page["next_offset"].AsInt64!.Value;
                }

                found.AddRange(chunk);
                if (next.Length == 0)
                {
                    break;
                }

                cursor = next;
            }

            Assert.NotEmpty(expected);
            Assert.Equal(found.Count, found.Distinct().Count());
            Assert.Equal(expected.OrderBy(x => x), found.Where(p => !borderline.Contains(p)).OrderBy(x => x));
        }
    }
}
