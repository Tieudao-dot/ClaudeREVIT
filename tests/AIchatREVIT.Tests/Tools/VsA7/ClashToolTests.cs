using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA7
{
    /// <summary>
    /// Việc A7: <c>check_3d</c> trên Revit giả có khối hộp và file liên kết. Điều kiện xong: mô hình cài sẵn lỗi thì tìm đủ (vị trí, mã phần tử);
    /// mô hình sạch không báo nhầm; chưa soát hết thì không bao giờ nói sạch.
    /// </summary>
    public sealed class ClashToolTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        private FakeRevit R => _h.Revit;

        public void Dispose() => _h.Dispose();

        private JsonValue Check(string arguments) => _h.Ok("check_3d", arguments);

        private static List<JsonValue> Items(JsonValue result) => result["items"].Items.ToList();

        private static (long, long) Ids(JsonValue item) => (item["a"]["id"].AsInt64!.Value, item["b"]["id"].AsInt64!.Value);

        private static string V(JsonValue result) => result["verdict"].AsString!;

        private const string BeamsDoors = "{\"a\":{\"categories\":[\"beam\"]},\"b\":{\"categories\":[\"door\"]}}";

        [Fact]
        public void PlantedErrors_AreAllFound_WithPositionLevelGridAndIds()
        {
            R.AddElement("Grids", "A", start: new XY(R.Mm(0), R.Mm(-1000)), end: new XY(R.Mm(0), R.Mm(10000)));
            R.AddElement("Grids", "1", start: new XY(R.Mm(-1000), R.Mm(0)), end: new XY(R.Mm(10000), R.Mm(0)));

            // Dầm thấp cắt cửa đi ở tầng 1.
            FakeElement door = R.VsA7Add("Doors", "D1", 1000, -100, 0, 1900, 100, 2200);
            FakeElement beam = R.VsA7Add("Structural Framing", "B1", 0, -100, 2100, 6000, 100, 2600);

            // File kết cấu liên kết: cột lệch 150 mm vào giữa tường kiến trúc (mô hình đang mở); phép đổi có tịnh tiến và xoay 90 độ.
            var link = new FakeRevit.FakeLink(900, "KC.rvt")
            {
                Transform = new VsA7Transform(new Vec3(R.Mm(8000), R.Mm(3000), 0), new Vec3(0, 1, 0), new Vec3(-1, 0, 0), new Vec3(0, 0, 1)),
            };
            R.VsA7FakeLinks.Add(link);
            FakeElement wall = R.VsA7Add("Walls", "W1", 4900, 3900, 0, 5100, 8000, 3000);
            // Toạ độ trong file liên kết: điểm (x, y) thành (8000 - y, 3000 + x): cột ở (4850..5150, 4850..5150) của mô hình.
            FakeElement column = R.VsA7Add("Structural Columns", "C1", 1850, 2850, 0, 2150, 3150, 3000, link);

            JsonValue beams = Check(BeamsDoors);
            Assert.Equal("clashes_found", V(beams));
            JsonValue hit = Assert.Single(Items(beams));
            Assert.Equal((beam.Id, door.Id), Ids(hit));
            Assert.Equal("clash", hit["kind"].AsString);
            Assert.Equal(100, hit["depth_mm"].AsDouble);
            Assert.Equal("Level 1", hit["level"].AsString);
            Assert.Equal(new[] { 1450d, 0, 2150 }, hit["at_mm"].Items.Select(n => Math.Round(n.AsDouble!.Value)));
            Assert.Equal(new[] { "1", "A" }, hit["near_grids"].Items.Select(g => g["grid"].AsString));
            Assert.Equal("beam", hit["a"]["category"].AsString);

            JsonValue linked = Check("{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"structural_column\"],\"source\":\"kc\"}}");
            JsonValue found = Assert.Single(Items(linked));
            Assert.Equal((wall.Id, column.Id), Ids(found));
            Assert.Equal("KC.rvt", found["b"]["link"].AsString);
            Assert.Equal(200, found["depth_mm"].AsDouble);
            Assert.Equal(new[] { 5000d, 5000, 1500 }, found["at_mm"].Items.Select(n => Math.Round(n.AsDouble!.Value)));
            Assert.Equal("KC.rvt", Assert.Single(linked["groups"].Items)["link"].AsString);

            // Đúng cũng khi gọi "all": thấy cả lỗi ở mô hình và ở liên kết.
            JsonValue all = Check("{\"a\":{\"categories\":[\"wall\",\"door\",\"beam\"],\"source\":\"all\"},\"b\":{\"categories\":[\"structural_column\",\"door\",\"beam\"],\"source\":\"all\"}}");
            Assert.Equal(2, Items(all).Count);
            Assert.Empty(R.Committed);
            Assert.Equal(0, R.VsA7OpenSessions);
        }

        [Fact]
        public void CleanModel_HasNoClash_AndTouchingJoinedHostedAndSameAreNotReported()
        {
            FakeElement wall = R.VsA7Add("Walls", "W1", 0, 0, 0, 5000, 200, 3000);
            R.VsA7Add("Walls", "W2", 5000, 0, 0, 5200, 4000, 3000); // chạm mặt
            R.VsA7Add("Floors", "F1", 0, 0, -150, 5000, 4000, 0); // chạm mặt đáy
            R.VsA7Add("Doors", "D1", 1000, 0, 0, 1900, 200, 2200, hostId: wall.Id); // cửa trong tường chủ
            FakeElement joined = R.VsA7Add("Walls", "W3", 0, 100, 0, 200, 4000, 3000);
            R.VsA7Join(wall, joined);
            R.VsA7Add("Walls", "W4", 0, 4000, 0, 5000, 4200, 3000);
            R.VsA7Add("Columns", "C1", 2000, 1000, 0, 2300, 1300, 3000);

            string all = "[\"wall\",\"floor\",\"door\",\"column\"]";
            JsonValue result = Check("{\"a\":{\"categories\":" + all + "},\"b\":{\"categories\":" + all + "}}");
            Assert.Equal("no_clash_found", V(result));
            Assert.True(result["complete"].AsBoolean);
            Assert.Empty(Items(result));
            Assert.Equal(1, result["skipped"]["host_and_hosted"].AsInt64);
            Assert.Equal(1, result["skipped"]["joined"].AsInt64);
            Assert.True(result["skipped"]["touching_within_tolerance"].AsInt64 >= 2);
            Assert.True(result["skipped"]["same_element"].AsInt64 >= 6);
            Assert.True(result["warning"].IsMissing);
        }

        [Fact]
        public void Tolerance_SeparatesTouchingFromRealOverlap()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            R.VsA7Add("Columns", "C", 996, 0, 0, 1300, 200, 3000); // chồng 4 mm
            string sets = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"column\"]}";
            Assert.Equal("no_clash_found", V(Check("{" + sets + "}")));
            Assert.Equal("clashes_found", V(Check("{" + sets + ",\"tolerance_mm\":1}")));
        }

        [Fact]
        public void Clearance_ReportsTooClosePairsWithTheGap()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            FakeElement pipe = R.VsA7Add("Structural Framing", "B", 1030, 0, 2000, 3000, 200, 2300); // cách 30 mm
            FakeElement far = R.VsA7Add("Structural Framing", "B2", 1100, 0, 1000, 3000, 200, 1300);
            string sets = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}";
            Assert.Equal("no_clash_found", V(Check("{" + sets + "}")));
            JsonValue result = Check("{" + sets + ",\"clearance_mm\":50}");
            JsonValue hit = Assert.Single(Items(result));
            Assert.Equal("too_close", hit["kind"].AsString);
            Assert.Equal(pipe.Id, hit["b"]["id"].AsInt64);
            Assert.Equal(30, hit["gap_mm"].AsDouble);
            Assert.Equal(0, result["clashes"].AsInt64);
            Assert.Equal(1, result["too_close"].AsInt64);
            Assert.True(far.Id > 0);
        }

        [Fact]
        public void KernelFailure_AndNoGeometry_AreNeverReportedAsClean()
        {
            FakeElement wall = R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            FakeElement beam = R.VsA7Add("Structural Framing", "B", 500, 0, 2000, 2000, 200, 2300);
            R.VsA7Broken.Add((wall.Id, beam.Id));
            string sets = "{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}}";
            JsonValue result = Check(sets);
            Assert.Equal("incomplete", V(result));
            Assert.False(result["complete"].AsBoolean);
            Assert.Equal(1, result["unchecked_pairs"].AsInt64);
            Assert.Contains("could not", result["warning"].AsString);

            R.VsA7Broken.Clear();
            FakeElement empty = R.AddElement("Walls", "không hình");
            JsonValue second = Check(sets);
            Assert.Equal("clashes_found", V(second));
            Assert.False(second["complete"].AsBoolean);
            Assert.Equal(empty.Id, Assert.Single(second["without_geometry"].Items)["id"].AsInt64);
        }

        [Fact]
        public void UnloadedLinks_AreNamed_AndTheResultIsNotClean()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            R.VsA7FakeLinks.Add(new FakeRevit.FakeLink(901, "DIEN.rvt") { Loaded = false });
            R.VsA7FakeLinks.Add(new FakeRevit.FakeLink(902, "KC.rvt"));
            JsonValue result = Check("{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"links\"}}");
            Assert.Equal("incomplete", V(result));
            Assert.Equal("DIEN.rvt", Assert.Single(result["unloaded_links"].Items).AsString);
            Assert.Contains("not loaded", _h.Fail("check_3d", "{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"DIEN\"}}"));
            Assert.Contains("no linked file matches", _h.Fail("check_3d", "{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"xyz\"}}"));
            Assert.Contains("several", _h.Fail("check_3d", "{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"],\"source\":\"rvt\"}}"));
        }

        [Fact]
        public void TwoInstancesOfOneLink_AreCheckedAgainstEachOther()
        {
            var first = new FakeRevit.FakeLink(910, "TANG.rvt");
            var second = new FakeRevit.FakeLink(911, "TANG.rvt")
            {
                Transform = new VsA7Transform(new Vec3(R.Mm(100), 0, 0), new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1)),
            };
            R.VsA7FakeLinks.AddRange(new[] { first, second });
            R.VsA7Add("Walls", "W", 0, 0, 0, 200, 4000, 3000, first);
            R.VsA7Add("Walls", "W", 0, 0, 0, 200, 4000, 3000, second);
            JsonValue result = Check("{\"a\":{\"categories\":[\"wall\"],\"source\":\"TANG\"},\"b\":{\"categories\":[\"wall\"],\"source\":\"TANG\"}}");
            JsonValue hit = Assert.Single(Items(result));
            Assert.Equal(100, hit["depth_mm"].AsDouble);
            Assert.Equal(new[] { "TANG.rvt #1", "TANG.rvt #2" }, new[] { hit["a"]["link"].AsString, hit["b"]["link"].AsString });
        }

        [Fact]
        public void TimeLimit_ReturnsThePartDone_AndContinueFromFinishesTheRest()
        {
            var walls = new List<FakeElement>();
            var beams = new List<FakeElement>();
            for (int i = 0; i < 10; i++)
            {
                walls.Add(R.VsA7Add("Walls", "W" + i, i * 3000, 0, 0, (i * 3000) + 1000, 200, 3000));
                beams.Add(R.VsA7Add("Structural Framing", "B" + i, (i * 3000) + 500, 0, 2000, (i * 3000) + 1500, 200, 2300));
            }

            int reads = 0;
            R.VsA7Clock = () => TimeSpan.FromSeconds(++reads * 30); // hết 90 giây ở lần đọc thứ tư
            string sets = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}";
            JsonValue first = Check("{" + sets + "}");
            Assert.False(first["complete"].AsBoolean);
            Assert.Equal(10, first["pairs_total"].AsInt64);
            Assert.InRange(first["pairs_checked"].AsInt64!.Value, 1, 9);
            Assert.Contains("NOT FULLY CHECKED", first["warning"].AsString);
            Assert.NotEqual("no_clash_found", V(first));

            R.VsA7Clock = null;
            string cursor = first["continue_from"].AsString!;
            JsonValue rest = Check("{" + sets + ",\"continue_from\":\"" + cursor + "\"}");
            Assert.True(rest["complete"].AsBoolean);
            Assert.Equal(10, first["clashes"].AsInt64 + rest["clashes"].AsInt64);
            Assert.Equal(10, Items(first).Concat(Items(rest)).Select(Ids).Distinct().Count());

            // Mô hình đổi giữa hai lần: con trỏ cũ bị từ chối.
            R.VsA7Add("Walls", "mới", 0, 0, 0, 3000, 200, 3000);
            Assert.Contains("continue_from does not match", _h.Fail("check_3d", "{" + sets + ",\"continue_from\":\"" + cursor + "\"}"));
        }

        [Fact]
        public void NothingToCheck_IsNotClean()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            Assert.Equal("nothing_to_check", V(Check("{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"pipe\"]}}")));
        }

        [Fact]
        public void LevelBoxAndIds_NarrowTheSets()
        {
            FakeElement low = R.VsA7Add("Walls", "thấp", 0, 0, 0, 1000, 200, 3000);
            FakeElement high = R.VsA7Add("Walls", "cao", 0, 0, 4000, 1000, 200, 7000);
            R.VsA7Add("Structural Framing", "B1", 500, 0, 2000, 2000, 200, 2300);
            R.VsA7Add("Structural Framing", "B2", 500, 0, 6000, 2000, 200, 6300);
            string sets = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}";
            Assert.Equal(2, Items(Check("{" + sets + "}")).Count);
            Assert.Equal(low.Id, Assert.Single(Items(Check("{" + sets + ",\"level\":\"Level 1\"}")))["a"]["id"].AsInt64);
            Assert.Equal(high.Id, Assert.Single(Items(Check("{" + sets + ",\"box\":{\"min\":[0,0,5000],\"max\":[3000,300,8000]}}")))["a"]["id"].AsInt64);
            Assert.Equal(high.Id, Assert.Single(Items(Check("{\"a\":{\"ids\":[" + high.Id + "]},\"b\":{\"categories\":[\"beam\"]}}")))["a"]["id"].AsInt64);
            Assert.Contains("no model element with id 7", _h.Fail("check_3d", "{\"a\":{\"ids\":[7]},\"b\":{\"categories\":[\"beam\"]}}"));
            Assert.Contains("no level named", _h.Fail("check_3d", "{" + sets + ",\"level\":\"Mái\"}"));
        }

        [Theory]
        [InlineData("{}", "give both a and b")]
        [InlineData("{\"a\":{\"categories\":[\"wall\"]}}", "give both a and b")]
        [InlineData("{\"a\":{},\"b\":{\"categories\":[\"wall\"]}}", "exactly one of categories or ids")]
        [InlineData("{\"a\":{\"categories\":[\"room\"]},\"b\":{\"categories\":[\"wall\"]}}", "rooms have no solid")]
        [InlineData("{\"a\":{\"categories\":[\"grid\"]},\"b\":{\"categories\":[\"wall\"]}}", "unknown category")]
        [InlineData("{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"wall\"]},\"box\":{\"min\":[1,0,0],\"max\":[0,1,1]}}", "lower corner")]
        [InlineData("{\"a\":{\"categories\":[\"wall\"],\"source\":\"links\"},\"b\":{\"categories\":[\"wall\"]}}", "no linked Revit file")]
        [InlineData("{\"show\":{\"ids\":[1]},\"a\":{\"categories\":[\"wall\"]}}", "cannot be combined")]
        public void BadArguments_AreRefusedWithAReason(string arguments, string reason)
        {
            Assert.Contains(reason, _h.Fail("check_3d", arguments));
            Assert.Empty(R.Committed);
        }

        [Fact]
        public void Pages_AreSortedByDepth_AndAHugeResultIsStillValidJson()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 100000, 1000, 3000);
            string longName = new string('x', 2000);
            for (int i = 0; i < 150; i++)
            {
                R.VsA7Add("Structural Framing", longName + i, i * 600, 0, 2000, (i * 600) + 100 + i, 500, 2300);
            }

            string sets = "\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}";
            JsonValue page = Check("{" + sets + ",\"limit\":100}");
            Assert.Equal(150, page["clashes"].AsInt64);
            Assert.InRange(page.ToJson().Length, 1, ToolLimits.MaxResultChars);
            Assert.NotNull(page["next_offset"].AsInt64);
            double[] depths = Items(page).Select(i => i["depth_mm"].AsDouble!.Value).ToArray();
            Assert.Equal(depths.OrderByDescending(d => d), depths);
            JsonValue next = Check("{" + sets + ",\"limit\":100,\"offset\":" + page["next_offset"].AsInt64 + "}");
            Assert.Empty(Items(page).Select(Ids).Intersect(Items(next).Select(Ids)));
        }

        /// <summary>Đối chiếu vét cạn trên mô hình ngẫu nhiên: mọi cặp chồng quá dung sai đều được báo, không báo cặp nào khác.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void RandomModel_FindsExactlyTheRealOverlaps(int seed)
        {
            var r = new Random(seed);
            var walls = new List<(FakeElement E, int[] B)>();
            var beams = new List<(FakeElement E, int[] B)>();
            int[] Random() => new[] { r.Next(0, 40) * 250, r.Next(0, 40) * 250, r.Next(0, 10) * 250, r.Next(1, 8) * 250, r.Next(1, 8) * 250, r.Next(1, 8) * 250 };
            for (int i = 0; i < 60; i++)
            {
                int[] w = Random();
                walls.Add((R.VsA7Add("Walls", "W" + i, w[0], w[1], w[2], w[0] + w[3], w[1] + w[4], w[2] + w[5]), w));
                int[] b = Random();
                beams.Add((R.VsA7Add("Structural Framing", "B" + i, b[0], b[1], b[2], b[0] + b[3], b[1] + b[4], b[2] + b[5]), b));
            }

            var expected = new HashSet<(long, long)>(from w in walls
                                                     from b in beams
                                                     where Enumerable.Range(0, 3).All(k => Math.Min(w.B[k] + w.B[k + 3], b.B[k] + b.B[k + 3]) - Math.Max(w.B[k], b.B[k]) > 5)
                                                     select (w.E.Id, b.E.Id));
            var found = new HashSet<(long, long)>();
            int offset = 0;
            while (true)
            {
                JsonValue page = Check("{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]},\"limit\":100,\"offset\":" + offset + "}");
                found.UnionWith(Items(page).Select(Ids));
                if (page["next_offset"].IsMissing)
                {
                    break;
                }

                offset = (int)page["next_offset"].AsInt64!.Value;
            }

            Assert.NotEmpty(expected);
            Assert.Equal(expected.OrderBy(x => x), found.OrderBy(x => x));
        }

        [Fact]
        public void DemolishedAndSecondaryOptionElements_AreCountedNotChecked()
        {
            R.VsA7Add("Walls", "W", 0, 0, 0, 1000, 200, 3000);
            R.VsA7Add("Structural Framing", "phá", 500, 0, 2000, 2000, 200, 2300).Extra[FakeRevit.VsA7DemolishedKey] = true;
            R.VsA7Add("Structural Framing", "phương án", 500, 0, 2000, 2000, 200, 2300).Extra[FakeRevit.VsA7OptionKey] = true;
            JsonValue result = Check("{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}}");
            Assert.Equal(1, result["skipped"]["demolished_elements"].AsInt64);
            Assert.Equal(1, result["skipped"]["secondary_design_option_elements"].AsInt64);
            Assert.Equal(0, result["clashes"].AsInt64);
        }

        [Fact]
        public void PartsOfOneFamily_AreSkipped()
        {
            FakeElement parent = R.VsA7Add("Furniture", "bộ", 0, 0, 0, 1000, 1000, 1000);
            FakeElement child = R.VsA7Add("Furniture", "con", 0, 0, 0, 500, 500, 500);
            child.Extra[FakeRevit.VsA7SuperKey] = parent.Id;
            JsonValue result = Check("{\"a\":{\"categories\":[\"furniture\"]},\"b\":{\"categories\":[\"furniture\"]}}");
            Assert.Equal(1, result["skipped"]["parts_of_one_family"].AsInt64);
            Assert.Equal("no_clash_found", V(result));
        }

        private sealed class Viewer : IElementViewer
        {
            public List<long> Asked = new List<long>();

            public ElementViewResult Answer = ElementViewResult.Success(1, 1, 0);

            public string? DocumentKey => null;

            public ElementViewResult Show(IReadOnlyList<long> ids)
            {
                Asked.AddRange(ids);
                return Answer;
            }
        }

        [Fact]
        public void Show_SelectsOnlyThroughTheViewer_AndWritesNothing()
        {
            var viewer = new Viewer();
            _h.Service.ElementViewer = viewer;
            JsonValue shown = Check("{\"show\":{\"ids\":[5,6]}}");
            Assert.Equal(new long[] { 5, 6 }, viewer.Asked);
            Assert.Equal(1, shown["shown"].AsInt64);
            viewer.Answer = ElementViewResult.Failure();
            Assert.Contains("could not select", _h.Fail("check_3d", "{\"show\":{\"ids\":[5]}}"));
            _h.Service.ElementViewer = null;
            Assert.Contains("cannot select", _h.Fail("check_3d", "{\"show\":{\"ids\":[5]}}"));
            Assert.Empty(R.Committed);
        }

        [Fact]
        public void Progress_IsReported_AndStopCancelsWithoutLeavingASessionOpen()
        {
            var hub = new ToolProgressHub();
            using (var h = new ToolHarness(progress: hub))
            {
                for (int i = 0; i < 15; i++)
                {
                    h.Revit.VsA7Add("Walls", "W" + i, i * 3000, 0, 0, (i * 3000) + 1000, 200, 3000);
                    h.Revit.VsA7Add("Structural Framing", "B" + i, (i * 3000) + 500, 0, 2000, (i * 3000) + 1500, 200, 2300);
                }

                var seen = new List<int>();
                hub.Changed += info =>
                {
                    if (info != null)
                    {
                        seen.Add(info.Total);
                        if (info.Done == 3)
                        {
                            hub.RequestCancel();
                        }
                    }
                };
                string error = h.Fail("check_3d", "{\"a\":{\"categories\":[\"wall\"]},\"b\":{\"categories\":[\"beam\"]}}");
                Assert.Contains(15, seen);
                Assert.Contains("cancelled", error, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(3, h.Revit.VsA7Intersections);
                Assert.Equal(0, h.Revit.VsA7OpenSessions);
            }
        }

        [Fact]
        public void TheTool_IsReadOnly_AndOnlyInTheShopPack()
        {
            ToolSpec spec = ToolCatalog.CreateEverything().Single(t => t.Name == "check_3d");
            Assert.False(spec.Writes);
            Assert.False(spec.Destructive);
            Assert.DoesNotContain(ToolCatalog.CreateAll(), t => t.Name == "check_3d");
            Assert.Contains("check_3d", ToolPacks.Shop.ToolNames);
        }
    }
}
