using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Giai đoạn 7: sáu tình huống lỗi của kế hoạch gốc, chạy từ khung chat tới chữ khách thấy (tiếng Việt, có hướng dẫn làm gì
    /// tiếp), qua tiến trình Claude giả và MCP thật. Dòng JSON báo lỗi dựng theo trang headless và trang lỗi của Claude Code
    /// (đọc 09/12/2026, đối chiếu <c>claude --help</c> bản 2.1.340): trường <c>error</c> của tin assistant, sự kiện
    /// <c>system/api_retry</c> có <c>error_status</c> null khi không có trả lời HTTP, <c>rate_limit_event</c>, câu báo lỗi trong
    /// kết quả.
    /// </summary>
    public sealed class TinhHuongLoiTests
    {
        private const string Sid = StreamSamples.SessionId;

        // ---------------- 1. Chưa cài Claude Code ----------------

        [Fact]
        public async Task ChuaCaiClaudeCode_BaoCachCai_KhongDungToiRevit()
        {
            using (var rig = new NghiemThuRig(locateClaude: () => null))
            {
                Turn turn = await rig.SayAsync("Mô hình này có những level nào?", new string[0], wrap: false);

                ChatMessageViewModel error = Assert.Single(turn.Errors);
                Assert.Equal(ChatTexts.NoticeErrorPrefix + AgentTexts.NotInstalled, error.Text);
                Assert.Contains("Chưa tìm thấy Claude Code", error.Text);
                Assert.Contains("Kiểm lại", error.Text); // có hướng dẫn làm gì tiếp
                Assert.Empty(turn.Tools);
                Assert.Empty(rig.Recorded.Entries);
                Assert.Empty(rig.Revit.Committed);
                Assert.True(rig.Chat.CanSend || rig.Chat.InputText.Length == 0);
                Assert.False(rig.Chat.IsRunning); // khung chat sẵn sàng gửi lại
            }
        }

        // ---------------- 2. Chưa đăng nhập ----------------

        [Fact]
        public async Task ChuaDangNhap_BaoBamDangNhap_KhongHienChuTiengAnh()
        {
            using (var rig = new NghiemThuRig())
            {
                Turn turn = await rig.SayAsync(
                    "Tạo Level 3 ở cao độ 7,2 m",
                    new[] { StreamSamples.Init, StreamSamples.AssistantNotLoggedIn, StreamSamples.ResultNotLoggedIn, "@exit 1" },
                    wrap: false);

                ChatMessageViewModel error = Assert.Single(turn.Errors);
                Assert.Equal(ChatTexts.NoticeErrorPrefix + AgentTexts.NotLoggedIn, error.Text);
                Assert.Contains("Đăng nhập", error.Text);
                Assert.DoesNotContain(turn.Messages, m => m.Text.Contains("Please run /login"));
                Assert.Empty(rig.Revit.Committed);
            }
        }

        // ---------------- 3. Mất mạng giữa chừng ----------------

        [Fact]
        public async Task MatMangGiuaChung_GiuPhanDaLam_BaoKiemTraMang()
        {
            using (var rig = new NghiemThuRig())
            {
                Turn turn = await rig.SayAsync(
                    "Tạo Level 3 ở cao độ 7,2 m rồi vẽ lưới trục",
                    new[]
                    {
                        StreamSamples.Init,
                        StreamSamples.MessageStart,
                        StreamSamples.TextDelta("Tôi tạo Level 3 trước. "),
                        NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}"),
                        StreamSamples.ApiRetryNetwork,
                        "{\"type\":\"system\",\"subtype\":\"api_retry\",\"attempt\":2,\"max_retries\":10,\"retry_delay_ms\":1000,\"error_status\":null,\"error\":\"unknown\",\"session_id\":\"" + Sid + "\"}",
                        Result("Connection dropped (ECONNRESET)"),
                        "@exit 1",
                    },
                    wrap: false);

                // Phần đã làm trước khi mất mạng còn nguyên, đúng một Transaction; phần sau chưa làm, không có gì dở dang.
                Assert.Equal(new[] { "AIchatREVIT: create_level" }, turn.Committed);
                Assert.Equal(0, rig.OnMain(r => r.Elements.Count(e => e.Category == "Grids")));

                // Chữ đã hiện vẫn giữ; có tin "đang thử lại"; cuối lượt báo lỗi mạng bằng tiếng Việt.
                Assert.Contains("Tôi tạo Level 3 trước.", turn.Answer.Text);
                Assert.Contains(AgentTexts.NoticeRetrying, turn.Notices);
                ChatMessageViewModel error = Assert.Single(turn.Errors);
                Assert.Equal(ChatTexts.NoticeErrorPrefix + AgentTexts.Network, error.Text);
                Assert.Contains("Kiểm tra mạng", error.Text);
                Assert.DoesNotContain(turn.Messages, m => m.Text.Contains("ECONNRESET"));
            }
        }

        /// <summary>Các câu báo mất mạng mà Claude Code in (trang lỗi, mục "Unable to connect to API"), không kèm dấu hiệu nào khác.</summary>
        [Theory]
        [InlineData("Unable to connect to API. Check your internet connection")]
        [InlineData("Connection refused — a firewall or proxy may be blocking it (ConnectionRefused)")]
        [InlineData("Can't reach the API server — check your internet or DNS (ENOTFOUND)")]
        [InlineData("Can't reach the API server — check your internet or DNS (FailedToOpenSocket)")]
        [InlineData("No internet route — check your connection or VPN (EHOSTUNREACH)")]
        [InlineData("Couldn't connect through your proxy (ERR_PROXY_TUNNEL) — the proxy refused the tunnel: check its credentials and that it allows this host")]
        [InlineData("Connection dropped (ECONNRESET)")]
        [InlineData("Request timed out. Check your internet connection and proxy settings")]
        [InlineData("API Error: No response from API (waited 3m, then 10m on the retry). If a proxy or gateway on your network holds responses until they complete, raise API_TIMEOUT_MS.")]
        [InlineData("Unable to connect to API (ECONNREFUSED)")]
        [InlineData("Connection lost while your computer was asleep")]
        public void MatMang_MoiCauBaoCuaClaudeCode_DeuRaCauTiengViet(string englishMessage)
        {
            var facts = new TurnFacts
            {
                SawAnyLine = true,
                SawInit = true,
                Result = (ResultEvent)ClaudeStreamParser.Parse(Result(englishMessage))!,
                ExitCode = 1,
            };

            Assert.Equal(AgentTexts.Network, ClaudeErrorMapper.Map(facts)!.Message);
        }

        // ---------------- 4. Hết hạn mức ----------------

        [Fact]
        public async Task HetHanMuc_BaoGioLamMoi_VaCachLamTiep()
        {
            using (var rig = new NghiemThuRig())
            {
                Turn turn = await rig.SayAsync(
                    "Vẽ lưới trục 5 x 4, bước 6 m",
                    new[]
                    {
                        StreamSamples.Init,
                        StreamSamples.RateLimitRejected,
                        "{\"type\":\"assistant\",\"session_id\":\"" + Sid + "\",\"parent_tool_use_id\":null,\"error\":\"rate_limit\","
                            + "\"message\":{\"id\":\"msg_err\",\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"You've hit your session limit · resets 3:45pm\"}]}}",
                        Result("You've hit your session limit · resets 3:45pm"),
                        "@exit 1",
                    },
                    wrap: false);

                ChatMessageViewModel error = Assert.Single(turn.Errors);
                Assert.Equal(ChatTexts.NoticeErrorPrefix + AgentTexts.UsageLimit(DateTimeOffset.FromUnixTimeSeconds(1765296000)), error.Text);
                Assert.Contains("Đã hết hạn mức", error.Text);
                Assert.Contains("Hạn mức làm mới lúc", error.Text);
                Assert.Contains("gửi lại câu hỏi", error.Text);
                Assert.DoesNotContain(turn.Messages, m => m.Text.Contains("session limit"));
                Assert.Empty(rig.Revit.Committed);
            }
        }

        /// <summary>Câu hết hạn mức của Claude Code (trang lỗi, mục "Usage limits") khi không có dấu hiệu nào khác.</summary>
        [Theory]
        [InlineData("You've hit your session limit · resets 3:45pm")]
        [InlineData("You've hit your weekly limit · resets Mon 12:00am")]
        [InlineData("You've hit your limit · resets 3:45pm")]
        [InlineData("You've hit your monthly spend limit")]
        [InlineData("Usage limit reached · wrapping up")]
        public void HetHanMuc_MoiCauBaoCuaClaudeCode_DeuRaCauTiengViet(string englishMessage)
        {
            var facts = new TurnFacts { SawAnyLine = true, SawInit = true, Result = (ResultEvent)ClaudeStreamParser.Parse(Result(englishMessage))!, ExitCode = 1 };
            Assert.Equal(AgentTexts.UsageLimit(null), ClaudeErrorMapper.Map(facts)!.Message);
        }

        /// <summary>Bước test tổng thể: quá cửa sổ ngữ cảnh không phải hết hạn mức ("Context limit reached" từng bị báo nhầm),
        /// và "Prompt is too long" không còn ra câu lỗi chung tiếng Anh.</summary>
        [Theory]
        [InlineData("Context limit reached · /compact or /clear to continue")]
        [InlineData("Prompt is too long")]
        [InlineData("API Error: 400 prompt is too long: 215000 tokens > 200000 maximum")]
        [InlineData("Conversation too long. Press esc twice to go up a few messages and try again.")]
        public void QuaDaiNguCanh_KhongPhaiHetHanMuc(string englishMessage)
        {
            var facts = new TurnFacts { SawAnyLine = true, SawInit = true, Result = (ResultEvent)ClaudeStreamParser.Parse(Result(englishMessage))!, ExitCode = 1 };
            Assert.Equal(AgentTexts.ConversationTooLong, ClaudeErrorMapper.Map(facts)!.Message);
            Assert.Contains(ChatTexts.NewConversationButtonText, AgentTexts.ConversationTooLong);
        }

        [Fact]
        public void HetTinDung_BaoTrangThanhToan()
        {
            var facts = new TurnFacts { SawAnyLine = true, SawInit = true, Result = (ResultEvent)ClaudeStreamParser.Parse(Result("Credit balance is too low"))!, ExitCode = 1 };
            Assert.Equal(AgentTexts.OutOfCredits, ClaudeErrorMapper.Map(facts)!.Message);
        }

        // ---------------- 5. Revit đang bận (mở hộp thoại) ----------------

        [Fact]
        public async Task RevitDangBan_TraRevitDangBan_KhongTreo_KhongChaySau()
        {
            // Hạn nhận 3 giây: lượt "Thử lại" ở cuối phải được Revit giả nhận TRONG hạn này, máy CI bận có lúc chậm hơn 300 ms.
            using (var rig = new NghiemThuRig(busyTimeout: TimeSpan.FromSeconds(3)))
            {
                rig.Main.Busy = true; // Revit đang mở hộp thoại: ExternalEvent không được chạy
                string before = rig.OnMain(r => r.Fingerprint());

                Turn turn = await rig.SayAsync(
                    "Tạo Level 3 ở cao độ 7,2 m",
                    NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}"),
                    NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}"),
                    NghiemThuRig.Call(ToolNames.ListLevels, "{}"),
                    "@say Revit đang bận, bạn đóng hộp thoại rồi bảo tôi thử lại nhé.");

                Assert.All(turn.Tools, t => Assert.True(t.IsError));
                Assert.All(turn.Tools, t => Assert.StartsWith("Revit is busy", t.Text));
                Assert.All(turn.Log, e => Assert.Equal(CommandOutcome.Busy, e.Outcome));

                // Khách thấy câu tiếng Việt có hướng dẫn, mỗi lệnh một lần dù Claude gọi lại cùng lệnh; lượt chat kết thúc, không treo.
                Assert.Equal(3, turn.Tools.Count);
                List<string> busy = turn.Notices.Where(n => n.StartsWith("Revit đang bận", StringComparison.Ordinal)).ToList();
                Assert.Equal(2, busy.Count);
                Assert.Single(busy, n => n.Contains("\"Tạo tầng\""));
                Assert.Single(busy, n => n.Contains("\"Xem danh sách tầng\""));
                string notice = busy[0];
                Assert.Contains("bấm Esc", notice);
                Assert.Contains("nhờ mình thử lại", notice);
                Assert.Empty(turn.Errors);
                Assert.Empty(turn.Committed);

                // Đóng hộp thoại: lệnh cũ đã huỷ hẳn, không tự chạy sau; lần thử lại chạy đúng một lần.
                // Bước test giai đoạn 7: Revit rảnh lại thì "ExternalEvent" chạy (Raise) dù chưa có lệnh mới; lệnh cũ còn trong hàng
                // đợi sẽ chạy lúc này. Trước đây test chỉ so mô hình trước khi Revit được chạy việc, nên lệnh cũ chạy muộn ở lượt
                // thử lại (tạo Level 3 thay cho lệnh mới, lệnh mới báo "đã có") vẫn qua.
                rig.Main.Busy = false;
                rig.Main.Raise();
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(rig.Revit.Committed);
                Turn retry = await rig.SayAsync(
                    "Thử lại đi",
                    NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}"),
                    "@say Đã tạo Level 3.");
                Assert.Equal(new[] { "AIchatREVIT: create_level" }, retry.Committed);
                Assert.False(retry.Tool(ToolNames.CreateLevel).IsError, retry.ToString()); // chính lệnh thử lại đã tạo tầng
                Assert.Equal(CommandOutcome.Success, Assert.Single(retry.Log).Outcome);
                Assert.Equal(new[] { "AIchatREVIT: create_level" }, rig.Revit.Committed); // cả bài: đúng một lần tạo
                Assert.Equal(1, rig.OnMain(r => r.Levels.Count(l => l.Name == "Level 3")));
            }
        }

        // ---------------- 6. Không có tài liệu nào mở ----------------

        [Fact]
        public async Task KhongCoTaiLieuNaoMo_BaoMoDuAn_KhongNemLoiRaRevit()
        {
            using (var rig = new NghiemThuRig())
            {
                rig.Revit.Problem = ToolErrors.NoDocument;
                Turn turn = await rig.SayAsync(
                    "Mô hình này có những level nào?",
                    NghiemThuRig.Call(ToolNames.ListLevels, "{}"),
                    NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}"),
                    "@say Chưa có dự án nào đang mở.");

                Assert.All(turn.Tools, t => Assert.Equal(ToolErrors.NoDocument, t.Text));
                Assert.All(turn.Tools, t => Assert.True(t.IsError));
                Assert.Equal(new[] { CommandOutcome.Error, CommandOutcome.Refused }, turn.Log.Select(e => e.Outcome));
                Assert.Empty(turn.Asked);
                Assert.Empty(rig.Revit.Committed);
                Assert.Empty(rig.Revit.RolledBack);

                string notice = Assert.Single(turn.Notices, n => n == SafetyTexts.NoDocumentNotice);
                Assert.Contains("mở hoặc tạo một dự án", notice);
                Assert.Empty(turn.Errors);
                Assert.Contains("Chưa có dự án", turn.Answer.Text);
            }
        }

        [Fact]
        public void TaiLieuKhacThuong_CoThongBaoTiengViet()
        {
            CommandLogEntry Entry(CommandOutcome outcome, string message) =>
                new CommandLogEntry(DateTimeOffset.Now, ToolNames.CreateLevel, "{}", outcome, null, message, TimeSpan.Zero);

            Assert.Equal(SafetyTexts.NoDocumentNotice, SafetyTexts.ChatNotice(Entry(CommandOutcome.Error, ToolErrors.NoDocument)));
            Assert.Equal(SafetyTexts.NoDocumentNotice, SafetyTexts.ChatNotice(Entry(CommandOutcome.Refused, ToolErrors.NoDocument)));
            Assert.Equal(SafetyTexts.FamilyDocumentNotice, SafetyTexts.ChatNotice(Entry(CommandOutcome.Refused, ToolErrors.FamilyDocument)));
            Assert.Equal(SafetyTexts.ReadOnlyDocumentNotice, SafetyTexts.ChatNotice(Entry(CommandOutcome.Refused, ToolErrors.ReadOnlyDocument)));
            Assert.Null(SafetyTexts.ChatNotice(Entry(CommandOutcome.Error, "No level named \"X\" was found.")));
            Assert.Null(SafetyTexts.ChatNotice(Entry(CommandOutcome.Success, ToolErrors.NoDocument)));
        }

        private static string Result(string message) =>
            "{\"type\":\"result\",\"subtype\":\"success\",\"session_id\":\"" + Sid + "\",\"duration_ms\":900,\"is_error\":true,\"num_turns\":1,"
            + "\"result\":" + JsonWriter.Quote(message) + ",\"total_cost_usd\":0}";
    }
}
