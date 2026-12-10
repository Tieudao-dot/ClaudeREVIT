using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Nghiệm thu đợt N10 "Xem trước" qua đường thật (khung chat, lớp chặn lần chạy đầu, Claude Code giả, MCP HTTP 127.0.0.1 có
    /// Bearer, cổng Xem trước bọc cổng an toàn thật, Revit giả): bật "Xem trước", "Vẽ 4 tường bao" → lệnh ghi bị chặn, mô hình
    /// không đổi, không hộp hỏi, thẻ "Sẽ làm" hiện; "Làm thật" → tắt chế độ, Claude nhận đúng câu, 4 tường được vẽ qua cổng an toàn.
    /// Chưa đồng ý màn hình lần chạy đầu thì lượt xem trước cũng không gửi gì.
    /// </summary>
    public sealed class Nc10Tests
    {
        private const string FourWalls = "{\"level\":\"Level 1\",\"height_mm\":3000,\"segments\":["
            + "{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":0}},"
            + "{\"start\":{\"x_mm\":10000,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":8000}},"
            + "{\"start\":{\"x_mm\":10000,\"y_mm\":8000},\"end\":{\"x_mm\":0,\"y_mm\":8000}},"
            + "{\"start\":{\"x_mm\":0,\"y_mm\":8000},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}";

        [Fact]
        public async Task XemTruoc_Ve4TuongBao_RoiLamThat()
        {
            using (var rig = new NghiemThuRig())
            {
                Assert.True(rig.Chat.HasPreview);
                Assert.False(rig.Chat.IsPreviewMode); // mặc định tắt (Đ9)
                rig.Chat.TogglePreviewCommand.Execute(null);
                Assert.True(rig.Chat.ShowPreviewReminder);
                string before = rig.OnMain(r => r.Fingerprint());

                // Lượt xem trước: Claude đọc tầng (chạy thật), gọi vẽ tường (bị chặn, nhận lời dặn), rồi liệt kê kế hoạch.
                Turn preview = await rig.SayAsync(
                    "Vẽ 4 tường bao 10 × 8 m ở Level 1",
                    NghiemThuRig.Call(ToolNames.ListLevels, "{}"),
                    NghiemThuRig.Call(ToolNames.CreateWalls, FourWalls),
                    "@say Sẽ làm: 1. Vẽ 4 tường bao 10 × 8 m ở Level 1, cao 3000 mm.");
                Assert.False(preview.Tool(ToolNames.ListLevels).IsError);
                ToolMemory blocked = preview.Tool(ToolNames.CreateWalls);
                Assert.True(blocked.IsError);
                Assert.StartsWith(PreviewTexts.RefusalPrefix, blocked.Text.Substring(blocked.Text.IndexOf(PreviewTexts.RefusalPrefix, System.StringComparison.Ordinal)));
                Assert.Contains("list the planned steps", blocked.Text);
                Assert.Empty(preview.Committed);
                Assert.Empty(preview.RolledBack);
                Assert.Empty(preview.Asked);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(0, rig.Gate.UnconfirmedInTurn);
                Assert.Equal(CommandOutcome.Refused, preview.Log.Single(e => e.Tool == ToolNames.CreateWalls).Outcome);
                Assert.Empty(preview.Errors);

                // Thẻ "Sẽ làm": một dòng cho lệnh vẽ tường, kèm giới hạn ghi rõ cho khách; "Làm thật" bấm được.
                Assert.True(rig.Chat.HasPreviewCard);
                string line = Assert.Single(rig.Chat.PreviewLines);
                Assert.StartsWith("1. ", line);
                Assert.Contains("tường", line);
                Assert.True(rig.Chat.PreviewHasSteps);
                Assert.True(rig.Chat.RunPreviewCommand.CanExecute(null));
                Assert.True(rig.Chat.IsPreviewMode);

                // "Làm thật": tắt chế độ, gửi đúng câu, mọi lệnh qua cổng an toàn như thường.
                Turn run = await rig.PressAsync(
                    () => rig.Chat.RunPreviewCommand.Execute(null),
                    "@echo-stdin",
                    NghiemThuRig.Call(ToolNames.CreateWalls, FourWalls),
                    "@say Đã vẽ 4 tường bao.");
                Assert.False(rig.Chat.IsPreviewMode);
                Assert.False(rig.Chat.ShowPreviewReminder);
                Assert.False(rig.Chat.HasPreviewCard);
                Assert.Contains(run.Messages, m => m.IsUser && m.Text == ChatTexts.PreviewRunMessage);
                Assert.Contains(ChatTexts.PreviewRunMessage, run.Messages.First(m => m.IsAssistant).Text); // Claude nhận đúng câu
                Assert.False(run.Tool(ToolNames.CreateWalls).IsError, run.Tool(ToolNames.CreateWalls).Text);
                Assert.Equal(new[] { ToolNames.TransactionName(ToolNames.CreateWalls) }, run.Committed);
                Assert.Equal(4, rig.OnMain(r => r.ElementsOf("Walls").Count()));
                Assert.Equal(4, rig.Gate.UnconfirmedInTurn); // lượt thật: cổng an toàn cộng như cũ, không lẫn lượt xem trước
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public async Task XemTruoc_XoaTuong_KhongHoi_MoHinhKhongDoi_LuotSauVanHoi()
        {
            using (var rig = new NghiemThuRig())
            {
                await rig.SayAsync("Vẽ 4 tường bao", NghiemThuRig.Call(ToolNames.CreateWalls, FourWalls), "@say Xong.");
                long[] ids = rig.OnMain(r => r.ElementsOf("Walls").Select(w => w.Id).ToArray());
                string before = rig.OnMain(r => r.Fingerprint());

                rig.Chat.IsPreviewMode = true;
                Turn preview = await rig.SayAsync(
                    "Xoá hết tường",
                    NghiemThuRig.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + string.Join(",", ids) + "]}"),
                    "@say Sẽ xoá 4 tường.");
                Assert.True(preview.Tool(ToolNames.DeleteElements).IsError);
                Assert.Empty(preview.Asked); // xoá luôn hỏi khi chạy thật; xem trước thì chặn trước khi hỏi
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.True(rig.Chat.HasPreviewCard);

                // Khách tắt "Xem trước" và gửi câu khác: xoá chạy qua cổng an toàn, vẫn hỏi; bấm Không thì mô hình không đổi.
                rig.Chat.IsPreviewMode = false;
                rig.Confirmation.Answer = false;
                Turn real = await rig.SayAsync(
                    "Xoá hết tường thật đi",
                    NghiemThuRig.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + string.Join(",", ids) + "]}"),
                    "@say Khách không đồng ý.");
                Assert.False(rig.Chat.HasPreviewCard);
                Assert.Single(real.Asked);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task ChuaDongYLanChayDau_XemTruocCungKhongGuiGi()
        {
            using (var rig = new NghiemThuRig(acceptFirstRun: false))
            {
                rig.Chat.IsPreviewMode = true;
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync(
                    "Vẽ 4 tường bao",
                    NghiemThuRig.Call(ToolNames.CreateWalls, FourWalls),
                    "@say Sẽ vẽ 4 tường.");
                Assert.Empty(turn.Tools); // Claude không chạy
                Assert.Empty(turn.Committed);
                Assert.Empty(turn.Asked);
                Assert.Contains(turn.Errors, m => m.Text.Contains(FirstRunTexts.MustAcceptFirst));
                Assert.False(rig.ToolGate.IsPreviewing); // cổng không được báo lượt nào
                Assert.False(rig.Chat.HasPreviewCard);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }
    }
}
