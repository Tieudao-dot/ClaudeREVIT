using System;
using System.Globalization;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Mọi chữ tiếng Việt mà phần nối Claude Code gửi lên khung chat (thông báo lỗi, dòng trạng thái, dòng tài khoản).
    /// Sửa lời văn ở đây. Chữ của chính khung chat nằm ở AIchatREVIT.Chat.Core/ChatTexts.cs.
    /// Không dùng tên hay logo của Anthropic / Claude Code làm tên sản phẩm: chỉ mô tả "AIchatREVIT chạy Claude Code".
    /// </summary>
    public static class AgentTexts
    {
        public const string ModeDescription = "";

        public const string InstallHint =
            "Cài Claude Code bằng trình cài chính thức của Anthropic: mở PowerShell rồi chạy `irm https://claude.ai/install.ps1 | iex` "
            + "(hướng dẫn đầy đủ: https://code.claude.com/docs/en/setup). Cài xong, bấm **Kiểm lại** ở trên khung chat.";

        public const string UpdateHint = "Mở PowerShell rồi chạy `claude update`, xong bấm **Kiểm lại** ở trên khung chat.";

        // Dòng trạng thái trong lúc chạy.
        public const string StatusStarting = "Đang mở Claude Code…";
        public const string StatusWaiting = "Đang chờ AIchatREVIT trả lời…";
        public const string StatusAnswering = "Đang trả lời…";

        public static string StatusUsingTool(string toolName) => "AIchatREVIT đang dùng lệnh " + toolName + "…";

        public static string StatusRetrying(int attempt, int maxRetries) =>
            "Chưa nối được máy chủ, đang thử lại (lần " + N(attempt) + (maxRetries > 0 ? "/" + N(maxRetries) : string.Empty) + ")…";

        // Tin hệ thống trong lúc chạy.
        public const string NoticeRetrying =
            "AIchatREVIT chưa nối được máy chủ (mạng chậm, mất mạng hoặc máy chủ bận) và đang tự thử lại. Bấm Dừng nếu không muốn chờ.";

        public static string NoticeStillWaiting(TimeSpan waited) =>
            "AIchatREVIT đã " + N((int)Math.Round(waited.TotalMinutes < 1 ? 1 : waited.TotalMinutes)) + " phút chưa gửi gì thêm. Có thể mình đang nghĩ lâu; bấm Dừng nếu không muốn chờ.";

        public static string NoticeOnDemandToolsUnavailable(ClaudeVersion minimum) =>
            "Tuỳ chọn thử nghiệm \"nạp lệnh theo nhu cầu\" cần Claude Code từ bản " + minimum + " trở lên; bản trên máy cũ hơn nên lượt này vẫn nạp đủ lệnh như thường.";

        public static string NoticeMcpNotConnected(string status) =>
            "AIchatREVIT chưa nối được với Revit (trạng thái: " + status + "). Mình vẫn trả lời được nhưng chưa thao tác được mô hình.";

        public static string NoticeMcpStartFailed(string reason) =>
            "AIchatREVIT chưa mở được kết nối với Revit (" + reason + "). Mình vẫn trả lời được nhưng chưa thao tác được mô hình. "
            + "Hãy đóng rồi mở lại Revit; nếu vẫn báo lỗi này, hãy báo người hỗ trợ.";

        public const string NoticeMcpMissing = "AIchatREVIT không nạp kết nối với Revit. Mình vẫn trả lời được nhưng chưa thao tác được mô hình.";

        public static string Completed(TimeSpan duration, double? costUsd)
        {
            string text = "xong sau " + Seconds(duration);
            if (costUsd.HasValue && costUsd.Value > 0)
            {
                text += ", Claude Code ước tính " + costUsd.Value.ToString("0.0000", CultureInfo.InvariantCulture).Replace('.', ',') + " USD theo giá API";
            }

            return text;
        }

        // Lỗi (hiện sau chữ "Lỗi: " của khung chat).
        public const string NotInstalled = "Chưa tìm thấy Claude Code trên máy này. AIchatREVIT cần Claude Code để trả lời. " + InstallHint;

        public static string VersionTooOld(ClaudeVersion installed, ClaudeVersion minimum) =>
            "Claude Code trên máy là bản " + installed + ", cũ hơn bản tối thiểu AIchatREVIT cần (" + minimum + "). " + UpdateHint;

        public static string VersionUnrecognized(string path) =>
            "Chương trình tìm thấy ở " + path + " không trả lời như Claude Code (có thể là ứng dụng khác trùng tên, hoặc bản cài bị hỏng). "
            + "Cài lại Claude Code: " + InstallHint;

        public static string CannotRun(string detail) =>
            "Không chạy được Claude Code (" + detail + "). Thử cài lại Claude Code; nếu vẫn lỗi, chụp màn hình gửi người hỗ trợ.";

        public const string NotLoggedIn = "Claude Code chưa đăng nhập, hoặc phiên đăng nhập đã hết hạn. Bấm **Đăng nhập** ở trên khung chat rồi gửi lại câu hỏi.";

        public const string NotLoggedInMaybeNewVersion =
            " Nếu bạn đã đăng nhập mà vẫn gặp lỗi này: bản Claude Code trên máy mới hơn bản AIchatREVIT đã đối chiếu và có thể đã đổi cách "
            + "chạy nền (không dùng đăng nhập bằng gói nữa). Hãy báo người hỗ trợ.";

        public const string AccountBlocked =
            "Tài khoản Claude đang bị tạm khoá, hoặc tổ chức của tài khoản không cho dùng Claude Code. Đăng nhập tài khoản khác, hoặc hỏi quản trị của tổ chức.";

        /// <summary>Đầu câu báo hết hạn mức; ClaudeErrorMapper nhận ra loại lỗi này bằng đầu câu (đợt UX 2, đợt C, U12: nút "Tiếp tục việc dở").</summary>
        public const string UsageLimitPrefix = "Đã hết hạn mức sử dụng của gói Claude trong lúc này.";

        public static string UsageLimit(DateTimeOffset? resetsAt)
        {
            string text = UsageLimitPrefix;
            if (resetsAt.HasValue)
            {
                DateTime local = resetsAt.Value.ToLocalTime().DateTime;
                text += " Hạn mức làm mới lúc " + local.ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture) + ".";
            }

            return text + " Chờ hạn mức làm mới, hoặc nâng gói / mua thêm lượt dùng trên trang tài khoản Claude, rồi gửi lại câu hỏi.";
        }

        public const string OutOfCredits =
            "Tài khoản Claude hết tín dụng hoặc có vấn đề thanh toán. Kiểm tra trang thanh toán của tài khoản Claude rồi gửi lại câu hỏi.";

        public const string ServerBusy = "Máy chủ đang quá tải hoặc gặp lỗi. Chờ vài phút rồi gửi lại câu hỏi.";

        public const string Network =
            "Không nối được máy chủ. Kiểm tra mạng Internet (và proxy hay tường lửa của công ty nếu có) rồi gửi lại câu hỏi.";

        public const string ModelUnavailable = "Mô hình đang chọn hiện không dùng được với tài khoản này. Thử lại sau, hoặc báo người hỗ trợ.";

        /// <summary>Đợt UX: khách đã chọn một model riêng trong Cài đặt mà Claude Code không dùng được.</summary>
        public const string ModelUnavailableChosen =
            "Mô hình bạn chọn trong Cài đặt không dùng được với tài khoản này (có thể tên không đúng hoặc gói của bạn chưa có mô hình đó). "
            + "Mở Cài đặt, đổi Mô hình về \"Theo mặc định\" rồi gửi lại câu hỏi.";

        /// <summary>Đợt UX: gói tài khoản không dùng được Claude Code (vd gói Free).</summary>
        public const string PlanNotUsable =
            "Gói tài khoản Claude này không dùng được Claude Code. AIchatREVIT cần gói Pro, Max hoặc Ultra. "
            + "Bấm Đăng xuất trong Cài đặt để đổi sang tài khoản có gói phù hợp, hoặc nâng gói trên trang tài khoản Claude.";

        /// <summary>Bước test tổng thể: cuộc trò chuyện (hoặc một tin nhắn) dài quá cửa sổ ngữ cảnh của Claude. Claude Code báo
        /// "Context limit reached", "Prompt is too long", "Conversation too long"; lệnh /compact, /clear của nó không dùng được
        /// trong add-in (đã tắt lệnh gạch chéo).</summary>
        public const string ConversationTooLong = "Cuộc trò chuyện này đã dài quá mức AIchatREVIT đọc được trong một lần. Bấm \"Cuộc mới\" rồi gửi lại yêu cầu, nhắc lại các thông tin cần thiết (tầng, loại, kích thước…).";

        /// <summary>Feedback F6: dòng trạng thái lúc Claude Code đang tự nén phần trò chuyện cũ.</summary>
        public const string StatusCompacting = "AIchatREVIT đang tóm tắt phần trò chuyện cũ…";

        /// <summary>Feedback F6: một dòng tin sau khi Claude Code đã tự nén.</summary>
        public const string NoticeCompacted =
            "Cuộc trò chuyện đã dài nên mình vừa tóm tắt phần cũ để chat tiếp. Mình có thể quên vài chi tiết, bạn nhắc lại nếu cần nhé.";

        public const string AnswerTooLong = "Câu trả lời dài quá mức AIchatREVIT cho phép nên bị cắt. Hãy hỏi gọn hơn hoặc chia nhỏ yêu cầu.";

        public static string StartupTimeout(TimeSpan waited) =>
            "AIchatREVIT không khởi động được sau " + Seconds(waited) + ". Thử gửi lại; nếu vẫn lỗi, khởi động lại máy hoặc cài lại Claude Code.";

        public static string AbnormalExit(int exitCode, string? detail) =>
            "AIchatREVIT dừng bất thường (mã thoát " + exitCode.ToString(CultureInfo.InvariantCulture) + ")"
            + (string.IsNullOrEmpty(detail) ? "." : ": " + detail) + " Thử gửi lại câu hỏi; nếu vẫn lỗi, chụp màn hình gửi người hỗ trợ.";

        public const string NoResult = "AIchatREVIT dừng mà không gửi câu trả lời. Thử gửi lại câu hỏi; nếu vẫn lỗi, chụp màn hình gửi người hỗ trợ.";

        public const string ResumeFailed =
            " Không mở lại được cuộc trò chuyện trước nên AIchatREVIT đã bắt đầu cuộc trò chuyện mới: gửi lại câu hỏi (mình không nhớ các tin trước).";

        public static string UnsupportedOption(ClaudeVersion? installed) =>
            "Claude Code trên máy" + (installed.HasValue ? " (bản " + installed.Value + ")" : string.Empty)
            + " không nhận một tuỳ chọn mà AIchatREVIT dùng. " + UpdateHint + " Nếu vẫn lỗi, báo người hỗ trợ.";

        public const string ConfigFileInvalid =
            "File cấu hình của Claude Code trên máy (.claude.json trong thư mục người dùng) bị hỏng. Mở PowerShell, chạy `claude` để Claude Code chỉ cách sửa, rồi gửi lại câu hỏi.";

        public const string CliTooOldForAnthropic = "Anthropic yêu cầu cập nhật Claude Code trên máy này. " + UpdateHint;

        public static string OrganizationPolicy(string reason) =>
            "Cài đặt quản lý của tổ chức không cho Claude Code chạy lúc này (lý do: " + reason + "). Hỏi quản trị máy hoặc của tổ chức.";

        public static string WorkspaceFailed(string detail) =>
            "Không tạo được thư mục làm việc của AIchatREVIT (" + detail + "). Kiểm tra ổ đĩa còn chỗ trống rồi thử lại.";

        public static string PromptTooLong(int length, int max) =>
            "Câu hỏi dài " + N(length) + " ký tự, quá giới hạn " + N(max) + " ký tự. Hãy rút gọn hoặc chia thành nhiều câu.";

        /// <summary>Feedback F2: Claude Code hoặc máy chủ từ chối ảnh. Lượt sau vẫn chạy bình thường.</summary>
        public const string ImageRejected =
            "Mình chưa gửi được ảnh này. Bạn thử ảnh khác hoặc gửi tin không kèm ảnh. Nếu ảnh nào cũng vậy, hãy cập nhật Claude Code: mở PowerShell rồi chạy `claude update`.";

        public static string Failed(string detail) =>
            "AIchatREVIT báo lỗi: " + detail + " Thử gửi lại câu hỏi; nếu vẫn lỗi, chụp màn hình gửi người hỗ trợ.";

        // Dòng tài khoản ở trên khung chat.
        public const string AccountChecking = "Đang kiểm Claude Code và tài khoản…";
        public const string AccountNotInstalled = "Chưa cài Claude Code trên máy";
        public const string AccountNotInstalledWillInstall = "Chưa cài Claude Code trên máy (bấm Đăng nhập để AIchatREVIT cài giúp)";
        public const string LoginStartFailed = "không mở được lệnh đăng nhập của Claude Code";
        public const string AccountLoggedOut = "Chưa đăng nhập Claude Code";
        public const string AccountLoginWaiting = "Đang chờ đăng nhập trong cửa sổ lệnh…";
        public const string AccountLoggingOut = "Đang đăng xuất…";
        public const string AccountUnknown = "Không đọc được trạng thái tài khoản";

        public const string MethodClaudeAi = "Đã đăng nhập bằng tài khoản Claude (gói Pro, Max, Team…)";
        public const string MethodApiKey = "Đang dùng API key (trả theo lượng dùng)";
        public const string MethodApiKeyHelper = "Đang dùng API key do cấu hình apiKeyHelper cấp";
        public const string MethodOAuthToken = "Đang dùng mã đăng nhập dài hạn (biến môi trường)";
        public const string MethodThirdParty = "Đang dùng Claude qua nhà cung cấp đám mây (Bedrock, Vertex, Foundry…)";

        public static string MethodOther(string method) => "Đã đăng nhập (cách đăng nhập: " + method + ")";

        public static string WithVersion(string text, ClaudeVersion? version) =>
            version.HasValue ? text + " · Claude Code " + version.Value : text;

        public const string LoginStarted =
            "Một cửa sổ lệnh màu đen của Claude Code sẽ mở ra và trình duyệt sẽ mở trang đăng nhập Claude. Đăng nhập trên trình duyệt; nếu trang "
            + "hiện một mã, dán mã đó vào cửa sổ lệnh rồi bấm Enter. Đăng nhập xong, cửa sổ lệnh tự đóng (hoặc bấm Enter để đóng).";

        public const string LoginDone = "Đăng nhập Claude Code xong.";
        public const string LoginNotDone = "Chưa đăng nhập được: cửa sổ đăng nhập đã đóng mà Claude Code vẫn chưa đăng nhập. Bấm **Đăng nhập** để thử lại.";
        public const string LogoutDone = "Đã đăng xuất Claude Code trên máy này.";

        public static string LogoutFailed(int exitCode) =>
            "Lệnh đăng xuất của Claude Code báo lỗi (mã thoát " + exitCode.ToString(CultureInfo.InvariantCulture) + "). Bấm **Kiểm lại** để xem trạng thái.";

        // Đợt UX (nhóm A): gói tài khoản, đăng nhập ẩn, cài Claude Code, đăng xuất kèm mở trình duyệt.
        public static string PlanName(AccountPlan plan)
        {
            switch (plan)
            {
                case AccountPlan.Free:
                    return "Free";
                case AccountPlan.Pro:
                    return "Pro";
                case AccountPlan.Max:
                    return "Max";
                case AccountPlan.Ultra:
                    return "Ultra";
                case AccountPlan.Team:
                    return "Team";
                case AccountPlan.Enterprise:
                    return "Enterprise";
                case AccountPlan.Console:
                    return "API (Console)";
                case AccountPlan.Other:
                    return "khác";
                default:
                    return string.Empty;
            }
        }

        public static string LoggedInWithPlan(AccountPlan plan) =>
            plan == AccountPlan.Free
                ? "Đã đăng nhập · gói Free (không dùng được Claude Code)"
                : "Đã đăng nhập · gói " + PlanName(plan);

        public const string StatusPreparing = "Đang chuẩn bị (tải Claude Code từ Anthropic)…";
        public const string StatusLoginBrowser = "Đang chờ bạn đăng nhập trên trình duyệt…";
        public const string StatusLoginPasteCode = "Đang chờ đăng nhập trong cửa sổ lệnh (dán mã nếu trang đăng nhập hiện mã)…";

        public static string PhaseText(AccountPhase phase)
        {
            switch (phase)
            {
                case AccountPhase.Preparing:
                    return StatusPreparing;
                case AccountPhase.WaitingForBrowser:
                    return StatusLoginBrowser;
                case AccountPhase.NeedsCodePaste:
                    return StatusLoginPasteCode;
                default:
                    return string.Empty;
            }
        }

        public const string LoginPlanNotUsable =
            "Đăng nhập xong, nhưng gói tài khoản này là gói Free và không dùng được Claude Code. AIchatREVIT cần gói Pro, Max hoặc Ultra. "
            + "Bấm Đăng xuất để đổi sang tài khoản khác.";

        public static string LoginTimedOut(TimeSpan waited) =>
            "Chưa đăng nhập xong sau " + Math.Round(waited.TotalMinutes).ToString("0", CultureInfo.InvariantCulture)
            + " phút nên AIchatREVIT thôi chờ. Bấm **Đăng nhập** để thử lại.";

        public const string InstallCommand = "irm https://claude.ai/install.ps1 | iex";

        public const string InstallFailedHint =
            "Bạn có thể tự cài: mở PowerShell, chạy lệnh ở dưới (nút Chép lệnh), rồi bấm Đăng nhập lại.";

        public const string InstallBlocked =
            "Không chạy được trình cài Claude Code. Máy này có thể đang chặn PowerShell hoặc chặn tải từ claude.ai (phần mềm diệt virus, "
            + "chính sách công ty, mạng). " + InstallFailedHint;

        public static string InstallExited(int exitCode) =>
            "Trình cài Claude Code báo lỗi (mã thoát " + exitCode.ToString(CultureInfo.InvariantCulture) + "). " + InstallFailedHint;

        public static string InstallTimedOut(TimeSpan waited) =>
            "Cài Claude Code chưa xong sau " + Math.Round(waited.TotalMinutes).ToString("0", CultureInfo.InvariantCulture) + " phút nên AIchatREVIT thôi chờ. " + InstallFailedHint;

        public const string InstallNotFoundAfter =
            "Trình cài đã chạy xong nhưng AIchatREVIT vẫn chưa thấy Claude Code trên máy. " + InstallFailedHint;

        public const string InstallWindowsOnly = "Cài Claude Code tự động chỉ làm được trên Windows. " + InstallFailedHint;

        public const string InstallSignatureBad =
            "Claude Code vừa cài nhưng chữ ký số của file không phải của Anthropic, PBC (hoặc không kiểm được), nên AIchatREVIT không dùng file này để bảo đảm an toàn. "
            + "Hãy tự cài Claude Code theo hướng dẫn chính thức rồi bấm Đăng nhập lại.";

        public const string InstallDone = "Đã cài xong Claude Code.";

        public const string LogoutBrowserHint = "Để đổi tài khoản, bấm Đăng xuất ở trang Claude vừa mở trên trình duyệt, rồi bấm Đăng nhập trong Cài đặt.";

        public const string LogoutBrowserFailed = "Không mở được trình duyệt. Mở https://claude.ai, bấm Đăng xuất ở đó nếu muốn đổi tài khoản.";

        public static string UsageWarning(int? usedPercent, DateTimeOffset? resetsAt)
        {
            string text = "Sắp hết hạn mức sử dụng của gói Claude";
            if (usedPercent.HasValue)
            {
                text += " (đã dùng khoảng " + usedPercent.Value.ToString(CultureInfo.InvariantCulture) + "%)";
            }

            text += ".";
            if (resetsAt.HasValue)
            {
                text += " Hạn mức làm mới lúc " + resetsAt.Value.ToLocalTime().DateTime.ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture) + ".";
            }

            return text;
        }

        public static string CommandTimedOut(string command, TimeSpan waited) =>
            "Lệnh " + command + " của AIchatREVIT không trả lời sau " + Seconds(waited) + ".";

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Seconds(TimeSpan duration)
        {
            double seconds = duration.TotalSeconds;
            return seconds < 10
                ? seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " giây"
                : Math.Round(seconds).ToString("0", CultureInfo.InvariantCulture) + " giây";
        }
    }
}
