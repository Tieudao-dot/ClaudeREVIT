using System;
using System.Collections.Generic;
using System.IO;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Device;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Phần an toàn của giai đoạn 4 trong một phiên Revit, dựng một lần và dùng chung:
    /// <list type="bullet">
    /// <item>cổng an toàn cho mọi lệnh ghi (<see cref="SafetyPolicyGate"/>, hỏi bằng thẻ trong khung chat, đợt LV1);</item>
    /// <item>nhật ký lệnh trong <c>%LocalAppData%\AIchatREVIT\logs\</c> (che chữ nhạy cảm bằng <see cref="SensitiveText"/>);</item>
    /// <item>thông báo cho khung chat ("Revit đang bận", "chưa rõ kết quả", "kết nối với Claude đã dừng");</item>
    /// <item>trạng thái màn hình giới thiệu / lần chạy đầu (nhớ trong <c>%LocalAppData%\AIchatREVIT\settings\</c>).</item>
    /// </list>
    /// Dựng lười (lần đầu dùng), không ném lỗi: thư mục không ghi được thì nhật ký chỉ bỏ dòng, lựa chọn đồng ý chỉ nhớ trong phiên.
    /// </summary>
    internal static class SafetyServices
    {
        public const string LogFolderName = "logs";

        private const string McpConditionKey = "mcp";

        private static readonly object Sync = new object();
        private static SafetyPolicyGate? _gate;
        private static ApprovalBroker? _approvals;
        private static PreviewGate? _toolGate;
        private static FileSwitchGate? _fileSwitch;
        private static IChatPreviewSession? _preview;
        private static ICommandLog? _log;
        private static FirstRunState? _firstRun;

        /// <summary>Thông báo chờ hiện trong khung chat.</summary>
        public static ChatNoticeHub Notices { get; } = new ChatNoticeHub();

        /// <summary>Thư mục dữ liệu của add-in: %LocalAppData%\AIchatREVIT.</summary>
        public static string DataDirectory => ClaudeWorkspace.ForCurrentUser().DataDirectory;

        public static string LogDirectory => Path.Combine(DataDirectory, LogFolderName);

        /// <summary>
        /// Đợt LV1: người trung gian đưa câu hỏi của cổng an toàn (xác nhận lệnh, hỏi xem ảnh view) vào THẺ trong khung chat. Chưa gắn khung
        /// chat (chưa dựng, đã đóng) thì mọi câu hỏi là "Không". <c>ChatPaneHost</c> gắn khung chat vào đây.
        /// </summary>
        public static ApprovalBroker Approvals
        {
            get
            {
                lock (Sync)
                {
                    return _approvals ?? (_approvals = new ApprovalBroker(auto: AutoTurn));
                }
            }
        }

        /// <summary>Công tắc của chế độ "Tự động": chỉ khung chat (AutoChatBackend) bật, theo từng lượt.</summary>
        public static AutoTurn AutoTurn { get; } = new AutoTurn();

        /// <summary>Feedback F3: nơi đưa câu hỏi của trợ lý (<c>ask_user</c>) lên cửa sổ thẻ; không dính gì tới cổng an toàn.</summary>
        public static QuestionBroker Questions { get; } = new QuestionBroker(ChatTexts.WindowClose);

        /// <summary>Feedback F3: những điều trợ lý đã tự chọn trong lượt (<c>record_choice</c>).</summary>
        public static ChoiceLog Choices { get; } = new ChoiceLog();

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
                    return _gate ?? (_gate = new SafetyPolicyGate(Approvals));
                }
            }
        }

        /// <summary>
        /// Đợt N10: cổng McpHost truyền cho ToolService — cổng "Xem trước" bọc NGOÀI <see cref="Gate"/>. Tắt xem trước (mặc định)
        /// thì mọi lệnh ghi đi thẳng vào cổng an toàn; bật thì mọi lệnh ghi bị chặn trước khi hỏi khách và trước khi mở Transaction.
        /// </summary>
        public static PreviewGate ToolGate
        {
            get
            {
                lock (Sync)
                {
                    return _toolGate ?? (_toolGate = new PreviewGate(Gate));
                }
            }
        }

        /// <summary>Thẻ "ghi vào file này?" khi khách đổi file sau khi gửi tin (McpHost gắn vào ToolService; <see cref="Guard"/> báo lượt mới).</summary>
        public static FileSwitchGate FileSwitch
        {
            get
            {
                lock (Sync)
                {
                    return _fileSwitch ?? (_fileSwitch = new FileSwitchGate(Approvals));
                }
            }
        }

        /// <summary>Đợt N10: phía khung chat của <see cref="ToolGate"/> (nút "Xem trước", thẻ "Sẽ làm"; <see cref="Guard"/> báo lượt mới).</summary>
        public static IChatPreviewSession Preview
        {
            get
            {
                lock (Sync)
                {
                    PreviewGate toolGate = ToolGate;
                    return _preview ?? (_preview = new DelegateChatPreviewSession(toolGate.StartChatTurn, toolGate.TakePlanLines));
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
                        // Lỗi S12: lỗi bất ngờ ghi thêm loại lỗi và stack vào logs\errors.log (đi qua cùng đối tượng nhật ký).
                        System.Reflection.Assembly assembly = typeof(SafetyServices).Assembly;
                        var errors = new ErrorLogFile(LogDirectory,
                            () => System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(assembly)?.InformationalVersion,
                            () => DeviceHost.RunningRevitVersion ?? DiagnosticsInfo.BuiltForRevitVersion(assembly),
                            redact: SensitiveText.RedactKeepingLongNames);
                        _log = new CommandLogFanOut(new CommandLogFile(LogDirectory, SensitiveText.Redact), events, errors);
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

                        // Từ 15/12/2026: bước đầu là màn hình GIỚI THIỆU (nút "Bắt đầu" chỉ để đóng, không hỏi đồng ý dữ liệu, không chặn gửi tin).
                        // Chữ ở AddinInfo; liên hệ chỉ là liên hệ ghi sẵn (từ 15/12/2026 không đọc liên hệ của Sheet nữa).
                        var intro = new FirstRunStep(
                            FirstRunTexts.IntroStepId,
                            FirstRunTexts.IntroVersion,
                            AddinInfo.ProductName,
                            AddinInfo.IntroLines(IntroVersionText()),
                            FirstRunTexts.IntroAccept,
                            FirstRunTexts.IntroAcceptToolTip);

                        // Quản lý thiết bị mức 1: bước "dữ liệu gửi cho chủ plugin" (spec.md mục 12), chỉ khi bản add-in đã nối
                        // máy chủ quản lý. Bản chưa nối (bản thử) không có bước này nên không có gì để đồng ý.
                        var steps = new List<FirstRunStep> { intro };
                        if (DeviceHost.Service.Config.IsConnected)
                        {
                            DeviceHost.Service.Load();
                            steps.Add(new FirstRunStep(
                                DeviceTexts.FirstRunStepId,
                                DeviceTexts.FirstRunStepVersion,
                                DeviceTexts.FirstRunTitle,
                                DeviceTexts.FirstRunParagraphs(DeviceHost.Service.Machine.MachineName, DeviceHost.Service.Machine.WindowsUser),
                                DeviceTexts.FirstRunAccept,
                                DeviceTexts.FirstRunAcceptToolTip,
                                FirstRunTexts.NotYetAcceptedFooter));
                        }

                        _firstRun = new FirstRunState(steps, store);
                    }

                    return _firstRun;
                }
            }
        }

        /// <summary>Số phiên bản add-in đang cài để hiện ở màn hình giới thiệu; null khi chưa đọc được.</summary>
        public static string? IntroVersionText()
        {
            try
            {
                string installed = DeviceHost.Service.Machine.AddinVersion;
                return DeviceVersion.IsValid(installed) ? installed : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Các dòng mục Cài đặt > Giới thiệu, tính lại mỗi lần mở bảng (số phiên bản có thể mới đổi). Liên hệ là liên hệ ghi sẵn, không đọc Sheet.</summary>
        public static IReadOnlyList<string> IntroLines() => AddinInfo.IntroLines(IntroVersionText());

        /// <summary>
        /// Gửi tin được chưa. Bản không nối máy chủ quản lý: luôn được (màn hình giới thiệu không chặn). Bản có quản lý thiết bị:
        /// giữ hành vi cũ, phải đồng ý bước "Dữ liệu add-in gửi cho chủ plugin" trước (chờ chủ dự án chốt, C3).
        /// </summary>
        public static bool CanSend() => !DeviceHost.Service.Config.IsConnected || DeviceDataStepAccepted;

        /// <summary>
        /// Khách đã đồng ý bước "Dữ liệu add-in gửi cho chủ plugin" (quản lý thiết bị) chưa: chưa thì add-in không tự hỏi máy chủ
        /// quản lý. Gọi được từ luồng nền.
        /// </summary>
        public static bool DeviceDataStepAccepted => FirstRun.IsAccepted(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion);

        /// <summary>
        /// Bọc bên trả lời của khung chat: chưa đồng ý bước dữ liệu thiết bị (chỉ bản có quản lý thiết bị) thì không gửi gì; máy chưa được dùng (quản lý thiết bị) thì lượt mới không
        /// chạy; thông báo an toàn hiện trong khung chat.
        /// </summary>
        public static IChatBackend Guard(IChatBackend backend)
        {
            SafetyPolicyGate gate = Gate;
            backend = ProjectHost.Wrap(backend); // thư mục dự án: trong cùng, chỉ chạy khi lượt thật sự được gửi đi
            backend = DeviceHost.Guard(backend);
            backend = new TurnDocumentChatBackend(backend, FileSwitch.StartChatTurn); // file lúc gửi tin, cho thẻ "ghi vào file này?"
            backend = new PreviewChatBackend(backend, Preview); // N10: báo cổng xem trước khi lượt bắt đầu (sau màn hình lần chạy đầu)

            // Lượt mới: cổng an toàn đếm lại số phần tử cộng dồn; đợt nâng cấp 2 (M5, nối ở bước gộp GB): số lần nạp family của
            // load_family cũng đếm theo lượt chat (không theo cả phiên Revit).
            return RevitImageConsent.CountImageTurns(new GuardedChatBackend(backend, CanSend, Notices, () =>
            {
                gate.BeginTurn();
                FamilyLibrarySession.Shared.NewChatMessage();
            })); // N6: số ảnh mỗi lượt
        }

        /// <summary>MCP server thôi nhận kết nối (cổng nghe hỏng, dựng lại không được): báo ở đầu mọi lượt.</summary>
        public static void OnMcpFaulted(string reason)
        {
            Notices.SetCondition(McpConditionKey, SafetyTexts.McpStopped);
            Notices.Post(SafetyTexts.McpStopped);
        }
    }
}
