using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Bước test giai đoạn 7: lỗi tìm được khi rà lại phần giai đoạn 7 đã làm (bàn giao <c>docs/ban-giao/gd7-test.md</c>).
    /// </summary>
    public sealed class KiemLaiGd7Tests
    {
        /// <summary>
        /// Giai đoạn 7 cho khung chat gộp thông báo giống hệt trong một lượt. Thông báo "chạy xong muộn" của hai lệnh cùng tên
        /// trước đây giống hệt nhau, nên khách chỉ thấy một câu "bấm Ctrl+Z" dù có hai bước hoàn tác. Nay câu ghi giờ chạy xong.
        /// </summary>
        [Fact]
        public async Task HaiLenhCungTenChayXongMuon_TrongMotLuot_KhachThayDuHaiThongBao()
        {
            DateTimeOffset first = new DateTimeOffset(2026, 12, 9, 10, 32, 5, TimeSpan.Zero);
            CommandLogEntry Late(DateTimeOffset time) =>
                new CommandLogEntry(time, ToolNames.CreateWalls, "{}", CommandOutcome.FinishedLateSuccess, 4, null, TimeSpan.FromMinutes(5));

            string a = SafetyTexts.ChatNotice(Late(first))!;
            string b = SafetyTexts.ChatNotice(Late(first.AddMinutes(3)))!;
            Assert.NotEqual(a, b);
            Assert.Contains(first.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), a);
            Assert.Contains("Ctrl+Z", a);

            // Qua đúng đường của add-in: nhật ký lệnh → ChatNoticeHub → GuardedChatBackend → khung chat.
            var hub = new ChatNoticeHub();
            var sink = new RecordingSink();
            var inner = new PostingBackend(() =>
            {
                hub.Post(a);
                hub.Post(b);
                hub.Post(b); // cùng một sự kiện báo hai lần: vẫn chỉ hiện một lần
            });
            var guarded = new GuardedChatBackend(inner, () => true, hub);
            await guarded.RunTurnAsync(new ChatTurnRequest("Vẽ tường"), sink, CancellationToken.None);
            Assert.Equal(new[] { a, b }, sink.Notices);
        }

        /// <summary>
        /// "Xóa hết cột" ở cuộc trò chuyện mới. Bước test giai đoạn 7 dặn Claude nhờ khách chọn rồi đọc get_selection (chưa có lệnh
        /// liệt kê). Bước test tổng thể thêm lệnh <c>list_elements</c> (chủ dự án dặn 09/12/2026): quy tắc nay dặn không đoán id và
        /// tìm id bằng list_elements; get_selection vẫn dùng cho "cái này".
        /// </summary>
        [Fact]
        public void QuyTacChoClaude_KhongDoanId_TimIdBangListElements()
        {
            string rules = RevitRules.Text;
            Assert.DoesNotContain("No tool lists every element of a kind", rules);
            Assert.Contains("never guess ids", rules);
            Assert.Contains("call list_elements with the category", rules);
            Assert.Contains("use get_selection, or list_elements limited to the selection", rules);
            Assert.Contains("not in smaller calls either", rules);
        }

        /// <summary>
        /// Checklist giai đoạn 7 chỉ sang checklist các giai đoạn trước; người thử chỉ có thư mục <c>out/</c> (bản build tải
        /// từ CI) phải thấy đủ các file đó cạnh <c>HUONG-DAN-THU.md</c>.
        /// </summary>
        [Fact]
        public void ChecklistGd7_MoiChecklistDuocNhacToi_DeuDuocChepRaOut()
        {
            string checklist = File.ReadAllText(RepoLayout.PathOf("docs", "checklist-gd7.md"));
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            List<string> referenced = Regex.Matches(checklist, @"checklist-gd(\d+)\.md").Cast<Match>()
                .Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.NotEmpty(referenced);
            foreach (string n in referenced)
            {
                Assert.True(File.Exists(RepoLayout.PathOf("docs", "checklist-gd" + n + ".md")), "Không có checklist-gd" + n + ".md");
                Assert.Contains("'docs/checklist-gd" + n + ".md', 'HUONG-DAN-THU-GD" + n + ".md'", build);
            }

            // Câu 8 cần cùng một cuộc trò chuyện (Claude nhớ id cột từ câu 6); có cách làm khi Claude không biết id.
            Assert.Contains("Cuộc trò chuyện mới", checklist);
            Assert.Contains("Select All Instances", checklist);
        }

        private sealed class PostingBackend : IChatBackend
        {
            private readonly Action _duringTurn;

            public PostingBackend(Action duringTurn)
            {
                _duringTurn = duringTurn;
            }

            public string ModeDescription => "test";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                _duringTurn();
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class RecordingSink : IChatTurnSink
        {
            public List<string> Notices { get; } = new List<string>();

            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text) => Notices.Add(text);

            public void ReportCompleted(string summary)
            {
            }
        }
    }
}
