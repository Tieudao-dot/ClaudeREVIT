using System;
using System.IO;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Phần an toàn của giai đoạn 4 trong một phiên Revit, dựng một lần và dùng chung:
    /// <list type="bullet">
    /// <item>cổng an toàn cho mọi lệnh ghi (<see cref="SafetyPolicyGate"/>, hỏi bằng hộp thoại của Revit);</item>
    /// <item>nhật ký lệnh trong <c>%LocalAppData%\AIchatREVIT\logs\</c> (che chữ nhạy cảm bằng <see cref="SensitiveText"/>);</item>
    /// <item>thông báo cho khung chat ("Revit đang bận", "chưa rõ kết quả", "kết nối với Claude đã dừng");</item>
    /// <item>trạng thái màn hình lần chạy đầu (nhớ trong <c>%LocalAppData%\AIchatREVIT\settings\</c>).</item>
    /// </list>
    /// Dựng lười (lần đầu dùng), không ném lỗi: thư mục không ghi được thì nhật ký chỉ bỏ dòng, lựa chọn đồng ý chỉ nhớ trong phiên.
    /// </summary>
    internal static class SafetyServices
    {
        public const string LogFolderName = "logs";

        private const string McpConditionKey = "mcp";

        private static readonly object Sync = new object();
        private static SafetyPolicyGate? _gate;
        private static ICommandLog? _log;
        private static FirstRunState? _firstRun;

        /// <summary>Thông báo chờ hiện trong khung chat.</summary>
        public static ChatNoticeHub Notices { get; } = new ChatNoticeHub();

        /// <summary>Thư mục dữ liệu của add-in: %LocalAppData%\AIchatREVIT.</summary>
        public static string DataDirectory => ClaudeWorkspace.ForCurrentUser().DataDirectory;

        public static string LogDirectory => Path.Combine(DataDirectory, LogFolderName);

        /// <summary>
        /// Cổng an toàn duy nhất của add-in (McpHost truyền cho ToolService; khung chat báo lượt mới qua <see cref="Guard"/> để
        /// cổng cộng dồn số phần tử trong một lượt).
        /// </summary>
        public static SafetyPolicyGate Gate
        {
            get
            {
                lock (Sync)
                {
                    return _gate ?? (_gate = new SafetyPolicyGate(new RevitConfirmation()));
                }
            }
        }

        /// <summary>Nhật ký lệnh: ghi file và chuyển kết quả cần báo sang khung chat.</summary>
        public static ICommandLog Log
        {
            get
            {
                lock (Sync)
                {
                    if (_log == null)
                    {
                        var events = new CommandEvents();
                        events.Recorded += entry =>
                        {
                            string? notice = SafetyTexts.ChatNotice(entry);
                            if (notice != null)
                            {
                                Notices.Post(notice);
                            }
                        };
                        _log = new CommandLogFanOut(new CommandLogFile(LogDirectory, SensitiveText.Redact), events);
                    }

                    return _log;
                }
            }
        }

        /// <summary>Trạng thái màn hình lần chạy đầu (dùng trên luồng giao diện).</summary>
        public static FirstRunState FirstRun
        {
            get
            {
                lock (Sync)
                {
                    if (_firstRun == null)
                    {
                        IFirstRunStore store;
                        try
                        {
                            store = new FirstRunFileStore(DataDirectory);
                        }
                        catch (Exception)
                        {
                            store = new MemoryFirstRunStore();
                        }

                        var privacy = new FirstRunStep(
                            FirstRunTexts.PrivacyStepId,
                            FirstRunTexts.PrivacyVersion,
                            FirstRunTexts.PrivacyTitle,
                            FirstRunTexts.PrivacyParagraphs(LogDirectory, SafetyLimits.ConfirmAboveElementCount),
                            FirstRunTexts.PrivacyAccept,
                            FirstRunTexts.PrivacyAcceptToolTip);

                        // Phần quản lý thiết bị thêm bước kích hoạt vào danh sách này.
                        _firstRun = new FirstRunState(new[] { privacy }, store);
                    }

                    return _firstRun;
                }
            }
        }

        /// <summary>Bọc bên trả lời của khung chat: chưa đồng ý thì không gửi gì; thông báo an toàn hiện trong khung chat.</summary>
        public static IChatBackend Guard(IChatBackend backend)
        {
            FirstRunState firstRun = FirstRun;
            SafetyPolicyGate gate = Gate;
            return RevitImageConsent.CountImageTurns(new GuardedChatBackend(backend, () => firstRun.IsComplete, Notices, gate.BeginTurn)); // N6: số ảnh mỗi lượt
        }

        /// <summary>MCP server thôi nhận kết nối (cổng nghe hỏng, dựng lại không được): báo ở đầu mọi lượt.</summary>
        public static void OnMcpFaulted(string reason)
        {
            Notices.SetCondition(McpConditionKey, SafetyTexts.McpStopped);
            Notices.Post(SafetyTexts.McpStopped);
        }
    }
}
