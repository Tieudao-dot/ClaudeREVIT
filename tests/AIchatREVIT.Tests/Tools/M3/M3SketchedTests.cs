using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M3
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: lệnh <c>create_sketched_stairs</c> trên Revit giả (cổng an toàn thật). Loại thang giả mặc định:
    /// 22 bậc (21 mặt bậc, 250 mm) giữa Level 1 và Level 2. Mỗi vế cần ít nhất 2 bậc; số mặt bậc chia theo chiều dài đường đi.
    /// </summary>
    public sealed class M3SketchedTests
    {
        /// <summary>Chữ L rộng 1100 của kế hoạch: vế 1 từ (0,0) lên (0,3000), quay phải tới (2500,3000).</summary>
        internal const string LShape = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":1100,\"runs\":["
            + "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],"
            + "[{\"x_mm\":0,\"y_mm\":3000},{\"x_mm\":2500,\"y_mm\":3000}]]}";

        /// <summary>Chữ U: hai vế cạnh nhau, chiếu nghỉ nối điểm cuối vế 1 với điểm đầu vế 2.</summary>
        internal const string UShape = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":1100,\"runs\":["
            + "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],"
            + "[{\"x_mm\":1300,\"y_mm\":3000},{\"x_mm\":1300,\"y_mm\":0}]]}";

        /// <summary>Thang cong: một vế nửa vòng tròn bán kính 2000 mm qua (2000, 2000).</summary>
        internal const string Curved = "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":1000,\"runs\":["
            + "[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":2000,\"y_mm\":2000,\"arc_through\":true},{\"x_mm\":4000,\"y_mm\":0}]]}";

        [Fact]
        public void LShape_IsOneUndoStep_WithACornerLanding_AndRisersSplitByLength()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                JsonValue result = h.Ok(StairsSketchTools.CreateSketchedStairs, LShape);

                // Chiếu nghỉ góc lấy nửa bề rộng (550 mm) ở cuối vế 1 và đầu vế 2: 2450 và 1950 mm; 20 mặt bậc chia 11 / 9.
                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(4000, result["height_mm"].AsDouble);
                Assert.Equal(1100, result["width_mm"].AsDouble);
                JsonValue[] runs = result["runs"].Items.ToArray();
                Assert.Equal(2, runs.Length);
                Assert.Equal(new long[] { 12, 10 }, runs.Select(r => r["risers"].AsInt64!.Value));
                Assert.Equal(new double[] { 2450, 1950 }, runs.Select(r => r["length_mm"].AsDouble!.Value));
                Assert.Equal(Math.Round(2450.0 / 11, 1), runs[0]["tread_depth_mm"].AsDouble);
                Assert.Equal(0, runs[0]["base_offset_mm"].AsDouble);
                Assert.Equal(Math.Round(12 * 4000.0 / 22, 1), runs[1]["base_offset_mm"].AsDouble);
                Assert.Equal(0, runs[0]["start"]["y_mm"].AsDouble);
                Assert.Equal(2450, runs[0]["end"]["y_mm"].AsDouble);
                Assert.Equal(550, runs[1]["start"]["x_mm"].AsDouble);
                Assert.Equal(2500, runs[1]["end"]["x_mm"].AsDouble);
                Assert.Equal(new[] { "automatic" }, result["landings"].Items.Select(l => l.AsString));
                Assert.Contains("half the width", result["corner_note"].AsString);
                Assert.Contains("Treads of run 1, 2 are shorter than the type's 250 mm", result["tread_note"].AsString);
                Assert.Contains("AIchatREVIT: create_sketched_stairs", result["undo"].AsString);

                // Revit giả nhận hai biên song song cách đường đi đúng nửa bề rộng và đủ đường bậc.
                Assert.Equal(2, h.Revit.M3LastRuns.Count);
                Assert.Equal(new[] { 12, 10 }, h.Revit.M3LastRuns.Select(r => r.Risers.Count));
                Assert.Equal(h.Revit.Mm(-550), h.Revit.M3LastRuns[0].Left[0].Start.X, 6);
                Assert.Equal(h.Revit.Mm(550), h.Revit.M3LastRuns[0].Right[0].Start.X, 6);

                Assert.Equal(new[] { ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs) }, h.Revit.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, h.Revit.CommittedScopes);
                Assert.Equal(1, h.Revit.UndoSteps);
                FakeElement stairs = Assert.Single(h.Revit.ElementsOf("Stairs"));
                Assert.Equal("sketched", stairs.Extra["m3.kind"]);
                Assert.Equal("12;10", stairs.Extra["m3.runs"]);
                Assert.Equal(1, h.Log.Last.ElementCount);

                Assert.Equal(ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs), h.Revit.Undo());
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void UShape_KeepsTheRunsWhole_AndAFallbackLandingIsReported()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(StairsSketchTools.CreateSketchedStairs, UShape);
                Assert.Equal(new long[] { 11, 11 }, result["runs"].Items.Select(r => r["risers"].AsInt64!.Value));
                Assert.Equal(new double[] { 3000, 3000 }, result["runs"].Items.Select(r => r["length_mm"].AsDouble!.Value));
                Assert.Equal(300, result["runs"][1]["tread_depth_mm"].AsDouble);
                Assert.True(result["corner_note"].IsMissing);
                Assert.True(result["tread_note"].IsMissing);
                Assert.Equal(new[] { "automatic" }, result["landings"].Items.Select(l => l.AsString));

                // Revit không tự dựng được chiếu nghỉ: lệnh dựng theo đa giác dự phòng, kết quả nói rõ.
                h.Revit.Undo();
                h.Revit.M3NoAutomaticLanding = true;
                result = h.Ok(StairsSketchTools.CreateSketchedStairs, UShape);
                Assert.Equal(new[] { "sketched" }, result["landings"].Items.Select(l => l.AsString));
                Assert.Equal(1, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void CurvedRun_FollowsTheArc()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(StairsSketchTools.CreateSketchedStairs, Curved);
                JsonValue run = Assert.Single(result["runs"].Items);
                Assert.Equal(22, run["risers"].AsInt64);
                Assert.Equal(Math.Round(Math.PI * 2000, 1), run["length_mm"].AsDouble);
                Assert.Equal(4000, run["end"]["x_mm"].AsDouble);
                Assert.True(result["landings"].Items.Count() == 0);

                // Biên trong / ngoài là cung đồng tâm bán kính 2000 ∓ 500; mỗi đường bậc đi qua tâm cung.
                SketchedRunCurves curves = Assert.Single(h.Revit.M3LastRuns);
                PlanCurve left = Assert.Single(curves.Left);
                PlanCurve right = Assert.Single(curves.Right);
                Assert.NotNull(left.Through);
                Assert.Equal(h.Revit.Mm(1500), Math.Min(left.Radius, right.Radius), 6);
                Assert.Equal(h.Revit.Mm(2500), Math.Max(left.Radius, right.Radius), 6);
                Assert.Equal(h.Revit.Mm(2000), left.Center.X, 6);
                Assert.Equal(0, left.Center.Y, 6);
                Assert.Equal(22, curves.Risers.Count);
                foreach (PlanCurve riser in curves.Risers)
                {
                    double cx = h.Revit.Mm(2000);
                    double cross = ((riser.Start.X - cx) * riser.End.Y) - (riser.Start.Y * (riser.End.X - cx));
                    Assert.Equal(0, cross, 6);
                }
            }
        }

        [Fact]
        public void FailureInTheSecondRun_LeavesNothing()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();

                // Bước dựng: 1 cầu thang, 2 vế 1, 3 vế 2.
                h.Revit.FailAtWrite = 3;
                h.Fail(StairsSketchTools.CreateSketchedStairs, LShape);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(new[] { ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs) }, h.Revit.RolledBack);
                Assert.Empty(h.Revit.Committed);

                // Lỗi ở chiếu nghỉ (bước 4) cũng vậy.
                h.Revit.FailAtWrite = 4;
                h.Fail(StairsSketchTools.CreateSketchedStairs, LShape);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(0, h.Revit.UndoSteps);
            }
        }

        [Fact]
        public void BadWalkingLines_AreRefused_BeforeTheGate_WithReasons()
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string Fail(string json) => h.Fail(StairsSketchTools.CreateSketchedStairs, json);
                string Runs(string runs, double width = 1100) =>
                    "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"width_mm\":" + width + ",\"runs\":[" + runs + "]}";

                Assert.Contains("turns back", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],[{\"x_mm\":0,\"y_mm\":3000},{\"x_mm\":0,\"y_mm\":0}]")));
                Assert.Contains("a landing can join runs at most", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],[{\"x_mm\":5000,\"y_mm\":3000},{\"x_mm\":5000,\"y_mm\":0}]")));
                Assert.Contains("cross or touch", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],[{\"x_mm\":1300,\"y_mm\":3000},{\"x_mm\":-2000,\"y_mm\":1500}]")));
                Assert.Contains("at least one width (1100 mm) apart", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}],[{\"x_mm\":1000,\"y_mm\":3000},{\"x_mm\":1000,\"y_mm\":0}]")));
                Assert.Contains("first and last points of a run cannot be arc_through",
                    Fail(Runs("[{\"x_mm\":0,\"y_mm\":0,\"arc_through\":true},{\"x_mm\":0,\"y_mm\":3000}]")));
                Assert.Contains("bends by", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000},{\"x_mm\":3000,\"y_mm\":3000}]")));
                Assert.Contains("too tight", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":400,\"y_mm\":400,\"arc_through\":true},{\"x_mm\":800,\"y_mm\":0}]")));
                Assert.Contains("closer than", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000},{\"x_mm\":0,\"y_mm\":3001}]")));
                Assert.Contains("width_mm must be between 600 and 3000", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}]", 3500)));
                Assert.Contains("coordinates must be within", Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":2e9}]")));
                Assert.Contains("is not above base_level", Fail(LShape.Replace("\"Level 2\"", "\"Level 1\"")));
                string tooMany = string.Join(",", Enumerable.Range(0, ToolLimits.MaxSketchedRuns + 1)
                    .Select(i => "[{\"x_mm\":" + (i * 2000) + ",\"y_mm\":0},{\"x_mm\":" + (i * 2000) + ",\"y_mm\":3000}]"));
                Assert.Contains("runs", Fail(Runs(tooMany)));
                Assert.Contains("width_mm", Fail("{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"runs\":[[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":3000}]]}"));

                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Confirmation.Asked);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(h.Revit.RolledBack);

                // Vế quá ngắn so với số bậc của loại thang: chỉ biết khi đã có số bậc (trong scope), nên scope huỷ, mô hình không đổi.
                Assert.Contains("shorter than two treads of this stairs type (500 mm)",
                    Fail(Runs("[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":0,\"y_mm\":5000}],[{\"x_mm\":1300,\"y_mm\":5000},{\"x_mm\":1300,\"y_mm\":4700}]")));
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
                Assert.Single(h.Revit.RolledBack);
            }
        }

        [Fact]
        public void ADeclinedGate_ChangesNothing_AndAsksForOneElement()
        {
            using (var h = new ToolHarness())
            {
                h.NewTurn();
                h.Ok(BeamTools.CreateBeams, Nc2.Nc2BeamTests.Beams(SafetyLimits.ConfirmAboveTurnElementCount));
                string middle = h.Revit.Fingerprint();
                h.Confirmation.Answer = false;
                h.Fail(StairsSketchTools.CreateSketchedStairs, LShape);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(WriteScope.StairsEdit, asked.Scope);
                Assert.Equal(1, asked.ElementCount);
                Assert.Equal("Vẽ 1 cầu thang 2 vế rộng 1100 mm từ Level 1 lên Level 2.", asked.Summary);
                Assert.Equal(middle, h.Revit.Fingerprint());
            }
        }
    }
}
