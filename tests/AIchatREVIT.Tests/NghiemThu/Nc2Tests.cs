using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt nâng cấp N2 (dầm, mái, cầu thang): ba kịch bản nghiệm thu của kế hoạch, chạy qua đủ đường khung chat → Claude giả
    /// (tiến trình thật) → MCP HTTP 127.0.0.1 → hàng đợi luồng chính → cổng an toàn thật → nhật ký lệnh → Revit giả.
    /// </summary>
    public sealed class Nc2Tests
    {
        /// <summary>"Đặt dầm 300×600 nối các đầu cột trục A": Claude đọc trục và cột, nối các cột trên trục A bằng dầm ở Level 2.</summary>
        [Fact]
        public async Task DatDam300x600_NoiCacDauCotTrucA()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync(
                    "Vẽ lưới trục 5x4 cách 6m và đặt cột ở mọi giao điểm",
                    NghiemThuRig.Call(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000,6000,6000,6000],\"y_spacings_mm\":[6000,6000,6000]}}"),
                    NghiemThuRig.Call(ToolNames.PlaceColumns, GridColumns()),
                    "@say Xong.");
                rig.Chat.NewConversation();
                string before = rig.OnMain(r => r.Fingerprint());

                // Claude đọc trục A và các cột trên trục đó (bài nghiệm thu dựng lời gọi từ đúng kết quả Claude nhận được).
                Turn read = await rig.SayAsync(
                    "Đọc trục và cột",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"grid\"}"),
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"column\"}"),
                    "@say Đã đọc.");
                JsonValue gridA = read.Tools[0].Json["elements"].Items.Single(g => g["name"].AsString == "A");
                double y = gridA["start"]["y_mm"].AsDouble!.Value;
                List<double> xs = read.Tools[1].Json["elements"].Items
                    .Where(c => c["location"]["y_mm"].AsDouble == y)
                    .Select(c => c["location"]["x_mm"].AsDouble!.Value)
                    .OrderBy(x => x)
                    .ToList();
                Assert.Equal(5, xs.Count);

                string segments = string.Join(",", Enumerable.Range(0, xs.Count - 1).Select(i =>
                    "{\"start\":{\"x_mm\":" + Num(xs[i]) + ",\"y_mm\":" + Num(y) + "},\"end\":{\"x_mm\":" + Num(xs[i + 1]) + ",\"y_mm\":" + Num(y) + "}}"));
                Turn turn = await rig.SayAsync(
                    "Đặt dầm 300×600 nối các đầu cột trục A",
                    NghiemThuRig.Call(BeamTools.CreateBeams, "{\"level\":\"Level 2\",\"beam_type\":\"300 x 600mm\",\"segments\":[" + segments + "]}"),
                    "@say Đã đặt 4 dầm 300×600 trên trục A.");

                JsonValue result = turn.Tool(BeamTools.CreateBeams).Json;
                Assert.Equal(4, result["created"].AsInt64);
                Assert.Equal("M_Concrete-Rectangular Beam: 300 x 600mm", result["beam_type"].AsString);
                Assert.All(result["beams"].Items, b => Assert.Equal(6000, b["length_mm"].AsDouble));
                Assert.Equal(new[] { ToolNames.TransactionName(BeamTools.CreateBeams) }, turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Log, e => e.Tool == BeamTools.CreateBeams);
                Assert.Equal(4, rig.OnMain(r => r.ElementsOf("Structural Framing").Count()));

                // Một Ctrl+Z bỏ cả 4 dầm.
                Assert.Equal(ToolNames.TransactionName(BeamTools.CreateBeams), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>"Lợp mái dốc 30° có đua 600 mm theo tường bao tầng 2": Claude đọc tường Level 2 rồi lợp mái theo đường tường.</summary>
        [Fact]
        public async Task LopMaiDoc30_Dua600_TheoTuongBaoTang2()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync(
                    "Vẽ tường bao tầng 2 hình chữ nhật 10 × 8 m",
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"segments\":["
                        + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":0}},"
                        + "{\"start\":{\"x_mm\":10000,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":8000}},"
                        + "{\"start\":{\"x_mm\":10000,\"y_mm\":8000},\"end\":{\"x_mm\":0,\"y_mm\":8000}},"
                        + "{\"start\":{\"x_mm\":0,\"y_mm\":8000},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}"),
                    "@say Xong.");
                rig.Chat.NewConversation();
                string before = rig.OnMain(r => r.Fingerprint());

                Turn read = await rig.SayAsync(
                    "Đọc tường tầng 2",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"wall\",\"level\":\"Level 2\"}"),
                    "@say Đã đọc.");
                List<JsonValue> walls = read.Tools[0].Json["elements"].Items.ToList();
                Assert.Equal(4, walls.Count);
                string boundary = string.Join(",", walls.Select(w =>
                    "{\"x_mm\":" + Num(w["start"]["x_mm"].AsDouble!.Value) + ",\"y_mm\":" + Num(w["start"]["y_mm"].AsDouble!.Value) + "}"));

                Turn turn = await rig.SayAsync(
                    "Lợp mái dốc 30° có đua 600 mm theo tường bao tầng 2",
                    NghiemThuRig.Call(RoofTools.CreateRoof, "{\"level\":\"Level 2\",\"boundary\":[" + boundary + "],\"slope_deg\":30,\"overhang_mm\":600}"),
                    "@say Đã lợp mái dốc 30°, đua 600 mm.");

                JsonValue result = turn.Tool(RoofTools.CreateRoof).Json;
                Assert.False(result["flat"].AsBoolean);
                Assert.Equal("slope_deg 30", result["slope_source"].AsString);
                Assert.Equal(600, result["overhang_mm"].AsDouble);
                Assert.Equal(Math.Round(11.2 * 9.2, 3), result["outline_area_m2"].AsDouble);
                Assert.All(result["edges"].Items, e => Assert.Equal(30, e["slope_deg"].AsDouble));
                double[] xs = result["edges"].Items.Select(e => e["start"]["x_mm"].AsDouble!.Value).ToArray();
                Assert.Equal(-600, xs.Min());
                Assert.Equal(10600, xs.Max());

                Assert.Equal(new[] { ToolNames.TransactionName(RoofTools.CreateRoof) }, turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Single(rig.OnMain(r => r.ElementsOf("Roofs").ToList()));

                Assert.Equal(ToolNames.TransactionName(RoofTools.CreateRoof), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>
        /// "Đặt thang thẳng rộng 1200 từ Level 1 lên Level 2 tại (2000, 3000) hướng lên trên": một cầu thang, một bước hoàn tác,
        /// số bậc theo loại thang; Revit tự tạo lan can thì báo số lan can.
        /// </summary>
        [Fact]
        public async Task DatThangThang_Rong1200_TuLevel1LenLevel2()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.OnMain(r => r.Nc2RailingsPerStairs = 2);
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Đặt thang thẳng rộng 1200 từ Level 1 lên Level 2 tại (2000, 3000) hướng lên trên",
                    NghiemThuRig.Call(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":2000,\"y_mm\":3000},\"direction_deg\":90,\"width_mm\":1200}"),
                    "@say Đã đặt cầu thang 22 bậc.");

                JsonValue result = turn.Tool(StairsTools.CreateStairs).Json;
                Assert.Equal(22, result["risers"].AsInt64);
                Assert.Equal(4000, result["height_mm"].AsDouble);
                Assert.Equal(1200, result["width_mm"].AsDouble);
                Assert.Equal(5250, result["run_length_mm"].AsDouble);
                Assert.Equal(2, result["railings"].AsInt64);
                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, turn.Committed);
                Assert.Equal(new[] { WriteScope.StairsEdit }, rig.OnMain(r => r.CommittedScopes.ToList()));
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Log, e => e.Tool == StairsTools.CreateStairs);

                // Một Ctrl+Z bỏ cả cầu thang lẫn lan can Revit tự tạo.
                Assert.Equal(ToolNames.TransactionName(StairsTools.CreateStairs), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>Cầu thang lỗi giữa chừng: Claude nhận lỗi rõ, mô hình không còn gì, không có bước hoàn tác nào.</summary>
        [Fact]
        public async Task CauThang_LoiGiuaChung_KhongConGi()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                rig.OnMain(r => r.FailAtWrite = 1);

                Turn turn = await rig.SayAsync(
                    "Đặt thang thẳng từ Level 1 lên Level 2",
                    NghiemThuRig.Call(StairsTools.CreateStairs, "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":0}"),
                    "@say Không đặt được.");

                Assert.True(turn.Tool(StairsTools.CreateStairs).IsError);
                Assert.Empty(turn.Committed);
                Assert.Equal(new[] { ToolNames.TransactionName(StairsTools.CreateStairs) }, turn.RolledBack);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        private static string Num(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string GridColumns()
        {
            IEnumerable<string> points = from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 4) select "{\"x_mm\":" + (x * 6000) + ",\"y_mm\":" + (y * 6000) + "}";
            return "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + string.Join(",", points) + "]}";
        }
    }
}
