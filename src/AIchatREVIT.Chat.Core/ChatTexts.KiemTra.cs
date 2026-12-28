using System;
using System.Globalization;
using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của "Kiểm tra hệ thống" và "Xuất gói báo lỗi" (đợt cải thiện UX, nhóm B). Lời văn là đề xuất, chờ chủ dự án duyệt (bảng
    /// "Lời văn chờ duyệt" của docs/ban-giao/ux-tien-do.md).
    /// </summary>
    public static partial class ChatTexts
    {
        public const string SettingsDiagnosticsHeader = "Kiểm tra hệ thống";

        public const string SettingsDiagnosticsIntro =
            "Kiểm xem Claude Code, tài khoản, kết nối giữa chương trình trả lời và Revit, thư mục dữ liệu có ổn không. Mỗi mục báo Đạt hoặc Lỗi kèm cách sửa. "
            + "Việc kiểm chỉ đọc trạng thái trên máy này, không gửi gì đi đâu.";

        public const string CheckRunButton = "Kiểm tra hệ thống";
        public const string CheckRunButtonToolTip = "Kiểm lần lượt các phần AIchatREVIT cần để chạy.";
        public const string CheckRunning = "Đang kiểm tra…";
        public const string CheckNotRunYet = "Chưa kiểm tra lần nào trong lần mở Revit này.";
        public const string CheckAllGood = "Mọi mục đều Đạt.";

        public static string CheckSomeFailed(int failed) =>
            failed.ToString(CultureInfo.InvariantCulture) + " mục Lỗi: xem cách sửa ở từng mục bên dưới.";

        // Độ dài cuộc trò chuyện (một dòng trong thông tin phiên bản của mục này; chờ chủ dự án duyệt).
        public const string ContextNotMeasured = "Độ dài cuộc trò chuyện: chưa đo (bạn gửi một tin rồi mở lại mục này).";

        public static string ContextMeasured(long tokens, long? window, DateTimeOffset at) =>
            "Độ dài cuộc trò chuyện: " + Thousands(tokens) + " token"
            + (window.HasValue ? " (cửa sổ " + Thousands(window.Value) + ")" : string.Empty)
            + ", đo lúc " + at.ToLocalTime().DateTime.ToString("HH:mm", CultureInfo.InvariantCulture) + ".";

        private static string Thousands(long value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');

        public const string CheckPassed = "Đạt";
        public const string CheckFailed = "Lỗi";
        public const string CheckFixLabel = "Cách sửa:";

        public const string CheckReportHeader = "Kết quả kiểm tra hệ thống AIchatREVIT";

        public static string CheckReportTime(DateTimeOffset time) =>
            "Lúc " + time.ToLocalTime().DateTime.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);

        public const string CheckClaudeTitle = "Claude Code";
        public const string CheckAccountTitle = "Tài khoản Claude";
        public const string CheckMcpTitle = "Kết nối chương trình trả lời với Revit";
        public const string CheckRevitTitle = "Đời Revit và bản add-in";
        public const string CheckDataFolderTitle = "Thư mục dữ liệu của add-in";
        public const string CheckDeviceTitle = "Máy chủ quản lý thiết bị";

        public const string CheckFixRestartRevit = "Đóng hết cửa sổ Revit rồi mở lại. Nếu vẫn lỗi, bấm Xuất gói báo lỗi và gửi file đó cho người hỗ trợ.";

        public static string CheckCouldNotCheck(string errorType) =>
            "Không kiểm được mục này (lỗi " + errorType + ").";

        // Claude Code
        public const string CheckClaudeMissing = "Không tìm thấy Claude Code trên máy này.";

        public const string CheckClaudeFixInstall =
            "Mở phần Tài khoản ở trên và bấm Đăng nhập: AIchatREVIT sẽ cài Claude Code giúp bạn. Nếu không cài được, làm theo lệnh cài tay hiện ở đó, rồi bấm Kiểm tra hệ thống lại.";

        public static string CheckClaudeOk(string version) => "Claude Code bản " + version + " tìm thấy và chạy được.";

        public static string CheckClaudeNewer(string version, string verified) =>
            "Claude Code bản " + version + " chạy được. Bản này mới hơn bản AIchatREVIT đã thử (" + verified + "), thường vẫn dùng bình thường; nếu có gì lạ, báo người hỗ trợ.";

        public static string CheckClaudeTooOld(string version, string minimum) =>
            "Claude Code bản " + version + " cũ hơn bản AIchatREVIT cần (tối thiểu " + minimum + ").";

        public const string CheckClaudeFixUpdate =
            "Cập nhật Claude Code: mở PowerShell, gõ claude update rồi Enter (hoặc cài lại theo hướng dẫn trong phần Tài khoản), sau đó kiểm tra lại.";

        // Tài khoản
        public const string CheckAccountNoService = "Chưa có dịch vụ tài khoản để kiểm.";
        public const string CheckAccountLoggedOut = "Chưa đăng nhập Claude.";
        public const string CheckAccountFixLogin = "Bấm Đăng nhập ở phần Tài khoản phía trên, đăng nhập trên trình duyệt vừa mở.";
        public const string CheckAccountNeedsClaude = "Chưa kiểm được tài khoản vì Claude Code chưa chạy được.";
        public const string CheckAccountUnknown = "Chưa đọc được trạng thái đăng nhập.";
        public const string CheckAccountFixRetry = "Bấm Kiểm lại ở phần Tài khoản. Nếu vẫn không đọc được, Đăng xuất rồi Đăng nhập lại.";
        public const string CheckAccountPlanNotUsable = "Đã đăng nhập nhưng gói tài khoản này không dùng được Claude Code (gói Free).";
        public const string CheckAccountFixPlan = "Nâng cấp lên gói Pro, Max hoặc Ultra, hoặc Đăng xuất rồi đăng nhập bằng tài khoản có gói trả phí.";

        public static string CheckAccountOk(AccountPlan plan)
        {
            string name = AgentTexts.PlanName(plan);
            return name.Length == 0 ? "Đã đăng nhập." : "Đã đăng nhập, gói " + name + ".";
        }

        // MCP
        public const string CheckMcpNotRunning = "Máy chủ nội bộ nối AIchatREVIT với Revit chưa chạy.";

        public const string CheckMcpFix =
            "Đóng hết cửa sổ Revit rồi mở lại. Nếu vẫn lỗi, kiểm phần mềm diệt virus hoặc tường lửa có chặn kết nối nội bộ trên máy này không (127.0.0.1), hoặc gửi gói báo lỗi cho người hỗ trợ.";

        public static string CheckMcpOk(int tools) =>
            "Máy chủ nội bộ đang chạy, " + tools.ToString(CultureInfo.InvariantCulture) + " lệnh sẵn sàng cho AIchatREVIT.";

        // Revit
        public static string CheckRevitDetail(string? running, string? builtFor, string? framework)
        {
            string text = "Revit " + (string.IsNullOrEmpty(running) ? "?" : running) + "; bản add-in này build cho Revit " + (string.IsNullOrEmpty(builtFor) ? "?" : builtFor);
            if (!string.IsNullOrEmpty(framework))
            {
                text += " (" + framework + ")";
            }

            return text + ".";
        }

        public static string CheckRevitFix(string running) =>
            "Bản add-in và Revit đang mở không cùng đời. Cài lại AIchatREVIT bằng bộ cài mới nhất (bộ cài tự chép đúng bản cho Revit " + running + ").";

        // Thư mục dữ liệu
        public const string CheckDataFolderOk = "Ghi được vào thư mục dữ liệu (%LocalAppData%\\AIchatREVIT).";
        public const string CheckDataFolderUnknown = "Không xác định được thư mục dữ liệu của add-in.";

        public static string CheckDataFolderFailed(string errorType) =>
            "Không ghi được vào thư mục dữ liệu (%LocalAppData%\\AIchatREVIT; lỗi " + errorType + ").";

        public const string CheckDataFolderFix =
            "Cài đặt, lịch sử chat, skill của bạn và nhật ký lệnh lưu ở thư mục này. Kiểm ổ đĩa còn chỗ trống và thư mục không bị chặn quyền ghi (phần mềm diệt virus, chính sách công ty), rồi thử lại.";

        // Máy chủ quản lý thiết bị
        public const string CheckDeviceNotConnected = "Chưa nối máy chủ quản lý thiết bị (bình thường nếu bạn không dùng tính năng này).";
        public const string CheckDeviceNoNetwork = "Lần hỏi máy chủ quản lý thiết bị gần nhất lỗi: máy không có mạng hoặc bị chặn mạng.";
        public const string CheckDeviceNoAnswer = "Lần hỏi máy chủ quản lý thiết bị gần nhất lỗi: máy chủ không trả lời.";
        public const string CheckDeviceNotReady = "Lần hỏi máy chủ quản lý thiết bị gần nhất lỗi: máy chủ chưa sẵn sàng.";
        public const string CheckDeviceBadData = "Lần hỏi máy chủ quản lý thiết bị gần nhất lỗi: dữ liệu nhận về không đúng.";
        public const string CheckDeviceFixNetwork = "Kiểm kết nối mạng của máy (và tường lửa công ty), rồi kiểm tra lại. Dùng bình thường vẫn được trong thời gian đã cấp phép.";
        public const string CheckDeviceFixServer = "Thử lại sau ít phút. Nếu vẫn lỗi, báo người quản lý plugin.";

        public static string CheckDeviceOk(DateTime? lastCheckUtc) =>
            lastCheckUtc.HasValue
                ? "Nối được máy chủ quản lý thiết bị; lần hỏi gần nhất lúc " + lastCheckUtc.Value.ToLocalTime().ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture) + "."
                : "Đã nối máy chủ quản lý thiết bị; chưa có lần hỏi nào trong lần mở Revit này.";

        // Gói báo lỗi
        public const string BundleButton = "Xuất gói báo lỗi";

        public const string BundleButtonToolTip =
            "Tạo một file nén chứa kết quả kiểm tra, nhật ký lệnh và số phiên bản để gửi cho người hỗ trợ. Không có dữ liệu dự án, tên file dự án, nội dung chat, email hay mã đăng nhập.";

        public const string BundleIntro =
            "Gói báo lỗi gồm: kết quả kiểm tra, nhật ký lệnh (chỉ giờ, tên lệnh, kết quả, số phần tử, thời gian chạy; không có tham số hay chi tiết), số phiên bản. Không có dữ liệu dự án, tên file dự án, nội dung chat, email hay mã đăng nhập. "
            + "AIchatREVIT không tự gửi file này đi đâu: bạn tự gửi cho người hỗ trợ.";

        public const string BundleWorking = "Đang tạo gói báo lỗi…";
        public const string SaveBundleTitle = "Lưu gói báo lỗi AIchatREVIT";
        public const string SaveBundleFilter = "File nén (*.zip)|*.zip";

        public static string BundleSaved(string fileName, string folderText) =>
            "Đã lưu gói báo lỗi: " + fileName + " (trong " + folderText + "). Hãy gửi file này cho người hỗ trợ; AIchatREVIT không tự gửi đi đâu.";

        public const string BundleFolderDesktop = "thư mục Desktop";
        public const string BundleFolderOther = "thư mục bạn chọn";

        public static string BundleFailed(string errorType) =>
            "Không tạo được gói báo lỗi (lỗi " + errorType + "). Kiểm ổ đĩa còn chỗ và thử lại, hoặc chụp màn hình kết quả kiểm tra gửi cho người hỗ trợ.";

        // Nội dung file trong gói
        public const string BundleCheckFileName = "kiem-tra-he-thong.txt";
        public const string BundleLogFileName = "nhat-ky-lenh.txt";
        public const string BundleVersionsFileName = "phien-ban.txt";
        public const string BundleErrorFileName = "chan-doan-loi.txt";
        public const string BundleReadmeFileName = "doc-toi.txt";

        public const string BundleReadme =
            "Gói báo lỗi AIchatREVIT.\r\n"
            + "\r\n"
            + "Gồm: kết quả kiểm tra hệ thống, phần cuối nhật ký lệnh (chỉ giờ, tên lệnh, kết quả, số phần tử, thời gian chạy; không có tham số hay chi tiết lệnh), số phiên bản.\r\n"
            + "Nếu có lỗi bất ngờ: thêm chẩn đoán lỗi (giờ, tên lệnh, phiên bản, loại lỗi và chỗ xảy ra trong mã; không có câu báo lỗi hay tham số lệnh).\r\n"
            + "Không gồm: dữ liệu dự án, tên file dự án, nội dung chat hay lịch sử chat, email, mã đăng nhập, đường dẫn thư mục người dùng (đã thay bằng %USERPROFILE%).\r\n"
            + "AIchatREVIT không tự gửi file này đi đâu: người dùng tự gửi cho người hỗ trợ.";

        public const string BundleLogMissing = "(Chưa có nhật ký lệnh.)";
        public const string BundleLogHeader = "# Phần cuối nhật ký lệnh: giờ | tiến trình | lệnh | kết quả | số phần tử | thời gian chạy. Không có tham số và chi tiết của lệnh.";
    }
}
