using System;
using System.IO;
using System.Text.RegularExpressions;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Bước khép K3: cặp sự kiện đóng file của Revit khớp bằng <c>DocumentId</c> qua <see cref="DocumentCloseTracker"/>, dùng ở cả
    /// <c>HistoryHost</c> (N7) và <c>PromptHost</c> (N8). Trước K3, <c>PromptHost</c> đặt tình trạng mô hình về "không rõ" ngay ở
    /// <c>DocumentClosing</c> (huỷ được): khách bấm Cancel ở hộp "lưu thay đổi?" thì file vẫn mở mà gợi ý câu mẫu theo "không rõ".
    /// </summary>
    public sealed class DocumentCloseTrackerTests
    {
        [Fact]
        public void ClosedSuccessfully_ReturnsTheKeyOnce()
        {
            var tracker = new DocumentCloseTracker();
            tracker.Closing(7, "doc:1");
            Assert.Equal(1, tracker.PendingCount);

            Assert.Equal("doc:1", tracker.Closed(7, succeeded: true));
            Assert.Equal(0, tracker.PendingCount);
            Assert.Null(tracker.Closed(7, succeeded: true)); // không báo đóng hai lần
        }

        [Fact]
        public void CancelledClose_ReturnsNothing_AndALaterRealCloseStillWorks()
        {
            var tracker = new DocumentCloseTracker();
            tracker.Closing(7, "doc:1");
            Assert.Null(tracker.Closed(7, succeeded: false)); // Cancel ở hộp "lưu thay đổi?": file vẫn mở
            Assert.Equal(0, tracker.PendingCount);

            tracker.Closing(7, "doc:1");
            Assert.Equal("doc:1", tracker.Closed(7, succeeded: true));
        }

        [Fact]
        public void ClosedWithoutClosing_ReturnsNothing()
        {
            var tracker = new DocumentCloseTracker();
            Assert.Null(tracker.Closed(3, succeeded: true));
            Assert.Null(tracker.Closed(3, succeeded: false));
        }

        [Fact]
        public void TwoFilesClosingAtOnce_AreMatchedByTheirOwnId()
        {
            var tracker = new DocumentCloseTracker();
            tracker.Closing(1, "doc:A");
            tracker.Closing(2, "doc:B");

            Assert.Null(tracker.Closed(1, succeeded: false)); // A huỷ đóng
            Assert.Equal("doc:B", tracker.Closed(2, succeeded: true));
            Assert.Equal(0, tracker.PendingCount);
        }

        [Fact]
        public void Clear_ForgetsEverything()
        {
            var tracker = new DocumentCloseTracker();
            tracker.Closing(1, "doc:A");
            tracker.Clear();
            Assert.Null(tracker.Closed(1, succeeded: true));
            Assert.Throws<ArgumentNullException>(() => tracker.Closing(1, null!));
        }

        [Fact]
        public void Static_PromptHost_ResetsTheModelStateOnlyWhenRevitReallyClosedTheFile()
        {
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "PromptHost.cs"));
            Assert.Contains("DocumentClosed += OnDocumentClosed;", host);
            Assert.Contains("DocumentClosed -= OnDocumentClosed;", host);
            Assert.Contains("new DocumentCloseTracker()", host);

            string closing = Body(host, "OnDocumentClosing");
            Assert.DoesNotContain("SetSnapshot", closing);
            Assert.DoesNotContain("_activeDocument = null", closing);
            Assert.Contains("Closing.Closing(e.DocumentId,", closing);

            string closed = Body(host, "OnDocumentClosed");
            int status = closed.IndexOf("Closing.Closed(e.DocumentId, e.Status == RevitAPIEventStatus.Succeeded)", StringComparison.Ordinal);
            int reset = closed.IndexOf("Tracker.SetSnapshot(PromptModelSnapshot.Unknown)", StringComparison.Ordinal);
            Assert.True(status >= 0 && reset > status, "chỉ đặt lại tình trạng mô hình khi Revit báo đóng xong (Status Succeeded)");
            Assert.Contains("_activeKey", closed); // chỉ khi file đóng là file đang xem
        }

        [Fact]
        public void Static_BothHosts_MatchTheCloseEventsTheSameWay()
        {
            // Một cách khớp cặp sự kiện cho cả hai nơi nghe; không tự giữ bảng DocumentId riêng.
            // Lỗi F5: phần của lịch sử (trước ở HistoryHost.cs) nay ở HistoryEventRouter.cs.
            string router = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "History", "HistoryEventRouter.cs"));
            Assert.Contains("private readonly DocumentCloseTracker _closing = new DocumentCloseTracker();", router);
            Assert.DoesNotContain("Dictionary<int,", router);
            Assert.Contains("_closing.Clear();", router);

            foreach (string name in new[] { "PromptHost.cs", "UndoHost.cs" })
            {
                string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", name));
                Assert.Contains("private static readonly DocumentCloseTracker Closing = new DocumentCloseTracker();", host);
                Assert.DoesNotContain("Dictionary<int,", host);
                Assert.Contains("Closing.Clear();", host);
            }

            // Ngoài ba nơi này (lịch sử, gợi ý, sổ bước hoàn tác của đợt LV1-HT), add-in không nghe sự kiện đóng file.
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("src", "AIchatREVIT.Addin"), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (name == "HistoryHost.cs" || name == "PromptHost.cs" || name == "UndoHost.cs" || file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
                {
                    continue;
                }

                Assert.DoesNotMatch(@"DocumentClos(ing|ed)\s*[+-]=", File.ReadAllText(file));
            }
        }

        private static string Body(string source, string method)
        {
            Match match = Regex.Match(source, @"private static void " + method + @"\(object\? sender, [A-Za-z]+ e\)\s*\{");
            Assert.True(match.Success, "không thấy hàm " + method);
            int depth = 0;
            for (int i = match.Index + match.Length - 1; i < source.Length; i++)
            {
                depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return source.Substring(match.Index, i - match.Index + 1);
                }
            }

            throw new InvalidOperationException("hàm không đóng ngoặc");
        }
    }
}
