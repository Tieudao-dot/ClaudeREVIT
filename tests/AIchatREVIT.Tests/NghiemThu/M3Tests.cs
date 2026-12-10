using System;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools.M3;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3 (cầu thang xoắn, cầu thang theo nét): ba kịch bản nghiệm thu của kế hoạch, chạy qua đủ đường khung
    /// chat → Claude giả (tiến trình thật) → MCP HTTP 127.0.0.1 → hàng đợi luồng chính → cổng an toàn thật → nhật ký lệnh → Revit giả.
    /// Loại thang giả mặc định: 22 bậc giữa Level 1 và Level 2 (bậc cao tối đa 190 mm, mặt bậc 250 mm).
    /// </summary>
    public sealed class M3Tests
    {
        /// <summary>"Đặt cầu thang xoắn bán kính 1000 tâm (5000, 5000) từ Level 1 lên Level 2": một cầu thang, một bước hoàn tác.</summary>
        [Fact]
        public async Task DatCauThangXoan_BanKinh1000_Tam5000_5000()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r => r.Nc2RailingsPerStairs = 2);
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Đặt cầu thang xoắn bán kính 1000 tâm (5000, 5000) từ Level 1 lên Level 2",
                    NghiemThuRig.Call(StairsSpiralTools.CreateSpiralStairs,
                        "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":5000,\"y_mm\":5000},\"radius_mm\":1000,\"start_angle_deg\":0}"),
                    "@say Đã đặt cầu thang xoắn 22 bậc.");

                JsonValue result = turn.Tool(StairsSpiralTools.CreateSpiralStairs).Json;
                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(4000, result["height_mm"].AsDouble);
                Assert.Equal(1000, result["radius_mm"].AsDouble);
                Assert.Equal(5000, result["center"]["x_mm"].AsDouble);
                Assert.Equal(5000, result["center"]["y_mm"].AsDouble);
                Assert.Equal(false, result["clockwise"].AsBoolean);
                Assert.True(result["included_angle_deg"].AsDouble > 0);
                Assert.Equal(2, result["railings"].AsInt64);
                Assert.Equal(new[] { ToolNames.TransactionName(StairsSpiralTools.CreateSpiralStairs) }, turn.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, rig.OnMain(r => r.CommittedScopes.ToList()));
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Log, e => e.Tool == StairsSpiralTools.CreateSpiralStairs);

                // Một Ctrl+Z bỏ cả cầu thang lẫn lan can Revit tự tạo.
                Assert.Equal(ToolNames.TransactionName(StairsSpiralTools.CreateSpiralStairs), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>
        /// "Cầu thang chữ L rộng 1100: vế 1 từ (0,0) lên (0,3000), quay phải tới (2500,3000)": hai vế, chiếu nghỉ góc, số bậc chia
        /// theo chiều dài, một bước hoàn tác.
        /// </summary>
        [Fact]
        public async Task CauThangChuL_Rong1100()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Cầu thang chữ L rộng 1100: vế 1 từ (0,0) lên (0,3000), quay phải tới (2500,3000)",
                    NghiemThuRig.Call(StairsSketchTools.CreateSketchedStairs, M3SketchedTests.LShape),
                    "@say Đã vẽ cầu thang chữ L hai vế.");

                JsonValue result = turn.Tool(StairsSketchTools.CreateSketchedStairs).Json;
                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(new long[] { 12, 10 }, result["runs"].Items.Select(r => r["risers"].AsInt64!.Value));
                Assert.Equal(new[] { "automatic" }, result["landings"].Items.Select(l => l.AsString));
                Assert.False(result["corner_note"].IsMissing);
                Assert.Equal(new[] { ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs) }, turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Log, e => e.Tool == StairsSketchTools.CreateSketchedStairs);
                Assert.Equal(2, rig.OnMain(r => r.M3LastRuns.Count));

                Assert.Equal(ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>"Cầu thang cong theo cung": một vế đi theo nửa vòng tròn, biên là hai cung đồng tâm.</summary>
        [Fact]
        public async Task CauThangCong_TheoCung()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Vẽ cầu thang cong theo cung bán kính 2000 từ (0,0) qua (2000,2000) tới (4000,0)",
                    NghiemThuRig.Call(StairsSketchTools.CreateSketchedStairs, M3SketchedTests.Curved),
                    "@say Đã vẽ cầu thang cong.");

                JsonValue result = turn.Tool(StairsSketchTools.CreateSketchedStairs).Json;
                JsonValue run = Assert.Single(result["runs"].Items);
                Assert.Equal(22, run["risers"].AsInt64);
                Assert.Equal(Math.Round(Math.PI * 2000, 1), run["length_mm"].AsDouble);
                Assert.True(rig.OnMain(r => r.M3LastRuns.Single().Left.Single().IsArc));
                Assert.Equal(new[] { ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs) }, turn.Committed);

                Assert.Equal(ToolNames.TransactionName(StairsSketchTools.CreateSketchedStairs), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>Thang xoắn quá một vòng: Claude nhận lỗi kèm bán kính tối thiểu, mô hình không đổi, không có bước hoàn tác.</summary>
        [Fact]
        public async Task CauThangXoan_QuaMotVong_BaoBanKinhToiThieu()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync(
                    "Đặt cầu thang xoắn bán kính 600 rộng 600 tâm (0, 0)",
                    NghiemThuRig.Call(StairsSpiralTools.CreateSpiralStairs,
                        "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"center\":{\"x_mm\":0,\"y_mm\":0},\"radius_mm\":600,\"start_angle_deg\":0,\"width_mm\":600}"),
                    "@say Bán kính quá nhỏ.");

                ToolMemory call = turn.Tool(StairsSpiralTools.CreateSpiralStairs);
                Assert.True(call.IsError);
                Assert.Contains("at least", call.Text);
                Assert.Empty(turn.Committed);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }
    }
}
