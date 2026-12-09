using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Bước test tổng thể: kịch bản nghiệm thu cho ba việc chủ dự án dặn thêm ngày 09/12/2026, chạy qua đủ đường khung chat →
    /// Claude giả (tiến trình thật) → MCP HTTP → hàng đợi → cổng an toàn thật → Revit giả.
    /// </summary>
    public sealed class BaViecThemTests
    {
        /// <summary>"Xóa hết cột" ở cuộc trò chuyện mới: Claude tìm được 20 cột bằng list_elements rồi xoá, vẫn có hộp xác nhận.</summary>
        [Fact]
        public async Task XoaHetCot_CuocTroChuyenMoi_TimDuIdBangListElements_VanHoiXacNhan()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync("Đặt 20 cột", NghiemThuRig.Call(ToolNames.PlaceColumns, Columns(20)), "@say Đã đặt 20 cột.");
                rig.Chat.NewConversation();

                List<long> columns = rig.OnMain(r => r.Elements.Where(e => e.Category == "Structural Columns").Select(e => e.Id).ToList());
                Assert.Equal(20, columns.Count);
                Turn turn = await rig.SayAsync(
                    "Xóa hết cột",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"column\"}"),
                    NghiemThuRig.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + string.Join(",", columns) + "]}"),
                    "@say Đã xoá 20 cột.");

                JsonValue listed = turn.Tool(ToolNames.ListElements).Json;
                Assert.Equal(20, listed["total"].AsInt64);
                Assert.Equal(columns, listed["elements"].Items.Select(e => e["id"].AsInt64!.Value));
                WriteIntent asked = Assert.Single(turn.Asked);
                Assert.True(asked.Destructive);
                Assert.Equal(20, asked.ElementCount);
                Assert.Equal(new[] { ToolNames.TransactionName(ToolNames.DeleteElements) }, turn.Committed);
                Assert.Empty(rig.OnMain(r => r.Elements.Where(e => e.Category == "Structural Columns").ToList()));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        /// <summary>Nhiều lệnh nhỏ trong một lượt cộng dồn: lệnh làm tổng vượt 50 bị hỏi; lượt sau đếm lại từ 0.</summary>
        [Fact]
        public async Task NhieuLenhNho_TrongMotLuot_CongDon_BiHoi_LuotSauDemLai()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.Confirmation.Answer = false;
                Turn turn = await rig.SayAsync(
                    "Vẽ 60 vách ngăn, chia làm ba lần",
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(20, 0)),
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(20, 30000)),
                    NghiemThuRig.Call(ToolNames.CreateWalls, Walls(20, 60000)),
                    "@say Đã vẽ 40 vách, lần thứ ba bạn đã từ chối.");

                Assert.Equal(2, turn.Committed.Count);
                WriteIntent asked = Assert.Single(turn.Asked);
                Assert.Equal(40, asked.EarlierInTurn);
                Assert.Equal(20, asked.ElementCount);
                Assert.Contains("cộng dồn cả lượt chat này là 60 phần tử", SafetyTexts.Confirmation(asked).Instruction);
                Assert.True(turn.Tools[2].IsError);
                Assert.Contains("already changed in this chat turn", turn.Tools[2].Text);
                Assert.Equal(40, rig.OnMain(r => r.Elements.Count(e => e.Category == "Walls")));

                // Lượt mới (khách gửi tin khác): đếm lại từ 0, 20 vách không bị hỏi.
                Turn next = await rig.SayAsync("Vẽ thêm 20 vách", NghiemThuRig.Call(ToolNames.CreateWalls, Walls(20, 60000)), "@say Đã vẽ.");
                Assert.Empty(next.Asked);
                Assert.Single(next.Committed);
            }
        }

        /// <summary>"Dời cột C3 sang phải 500 mm": Claude đọc lưới trục và cột, tìm cột ở giao trục C-3, dời đúng 500 mm.</summary>
        [Fact]
        public async Task DoiCotC3_SangPhai500mm()
        {
            using (var rig = new NghiemThuRig())
            {
                // Lưới 5 × 4 (trục số 1–5 theo X cách 6000, trục chữ A–D theo Y cách 6000) và một cột ở mỗi giao điểm.
                await rig.SayAsync(
                    "Vẽ lưới trục 5x4 cách 6m và đặt cột ở mọi giao điểm",
                    NghiemThuRig.Call(ToolNames.CreateGrids, "{\"rectangular\":{\"x_spacings_mm\":[6000,6000,6000,6000],\"y_spacings_mm\":[6000,6000,6000]}}"),
                    NghiemThuRig.Call(ToolNames.PlaceColumns, GridColumns()),
                    "@say Xong.");
                rig.Chat.NewConversation();
                long c3 = rig.OnMain(r => r.Elements.Single(e => e.Category == "Structural Columns" && e.Start.X == r.Mm(12000) && e.Start.Y == r.Mm(12000)).Id);
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Dời cột C3 sang phải 500 mm",
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"grid\"}"),
                    NghiemThuRig.Call(ToolNames.ListElements, "{\"category\":\"column\"}"),
                    NghiemThuRig.Call(ToolNames.MoveElements, "{\"element_ids\":[" + c3 + "],\"dx_mm\":500}"),
                    "@say Đã dời cột C3 sang phải 500 mm.");

                JsonValue grids = turn.Tools[0].Json["elements"];
                JsonValue gridC = grids.Items.Single(g => g["name"].AsString == "C");
                JsonValue grid3 = grids.Items.Single(g => g["name"].AsString == "3");
                double x = grid3["start"]["x_mm"].AsDouble!.Value;
                double y = gridC["start"]["y_mm"].AsDouble!.Value;
                JsonValue found = turn.Tools[1].Json["elements"].Items.Single(c => c["location"]["x_mm"].AsDouble == x && c["location"]["y_mm"].AsDouble == y);
                Assert.Equal(c3, found["id"].AsInt64);

                JsonValue moved = turn.Tool(ToolNames.MoveElements).Json;
                Assert.Equal(x + 500, moved["elements"][0]["location"]["x_mm"].AsDouble);
                Assert.Equal(y, moved["elements"][0]["location"]["y_mm"].AsDouble);
                Assert.Equal(new[] { ToolNames.TransactionName(ToolNames.MoveElements) }, turn.Committed);
                Assert.Empty(turn.Asked);

                // Một Ctrl+Z trả cột về chỗ cũ.
                Assert.Equal(ToolNames.TransactionName(ToolNames.MoveElements), rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        /// <summary>"Sao chép tường này lên Level 2": khách chọn tường, Claude đọc phần tử đang chọn rồi chép lên Level 2.</summary>
        [Fact]
        public async Task SaoChepTuongNay_LenLevel2()
        {
            using (var rig = new NghiemThuRig())
            {
                Turn draw = await rig.SayAsync(
                    "Vẽ một bức tường dài 6 m",
                    NghiemThuRig.Call(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}]}"),
                    "@say Xong.");
                long wall = draw.Tool(ToolNames.CreateWalls).Json["walls"][0]["id"].AsInt64!.Value;
                rig.OnMain(r =>
                {
                    r.Selection.Add(wall);
                    return 0;
                });

                Turn turn = await rig.SayAsync(
                    "Sao chép tường này lên Level 2",
                    NghiemThuRig.Call(ToolNames.GetSelection, "{}"),
                    NghiemThuRig.Call(ToolNames.CopyElements, "{\"element_ids\":[" + wall + "],\"to_level\":\"Level 2\"}"),
                    "@say Đã sao chép bức tường lên Level 2.");

                Assert.Equal(wall, turn.Tool(ToolNames.GetSelection).Json["elements"][0]["id"].AsInt64);
                JsonValue copied = turn.Tool(ToolNames.CopyElements).Json;
                Assert.Equal(1, copied["created"].AsInt64);
                JsonValue copy = copied["elements"][0];
                Assert.Equal("Level 2", copy["level"].AsString);
                Assert.Equal(0, copy["start"]["x_mm"].AsDouble);
                Assert.Equal(6000, copy["end"]["x_mm"].AsDouble);
                Assert.NotEqual(wall, copy["id"].AsInt64);
                Assert.Equal(new[] { ToolNames.TransactionName(ToolNames.CopyElements) }, turn.Committed);
                Assert.Equal(2, rig.OnMain(r => r.Elements.Count(e => e.Category == "Walls")));
                double height = rig.OnMain(r => r.Find(wall)!.Value);
                Assert.Equal(height, rig.OnMain(r => r.Find(copy["id"].AsInt64!.Value)!.Value));

                Assert.Equal(ToolNames.TransactionName(ToolNames.CopyElements), rig.Undo());
                Assert.Equal(1, rig.OnMain(r => r.Elements.Count(e => e.Category == "Walls")));
            }
        }

        private static string Columns(int count) =>
            "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"x_mm\":" + (i * 3000) + ",\"y_mm\":0}")) + "]}";

        private static string GridColumns()
        {
            IEnumerable<string> points = from x in Enumerable.Range(0, 5) from y in Enumerable.Range(0, 4) select "{\"x_mm\":" + (x * 6000) + ",\"y_mm\":" + (y * 6000) + "}";
            return "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + string.Join(",", points) + "]}";
        }

        private static string Walls(int count, double y0) =>
            "{\"level\":\"Level 1\",\"segments\":[" + string.Join(",", Enumerable.Range(0, count).Select(i =>
                "{\"start\":{\"x_mm\":0,\"y_mm\":" + (y0 + (i * 1000)) + "},\"end\":{\"x_mm\":4000,\"y_mm\":" + (y0 + (i * 1000)) + "}}")) + "]}";
    }
}
