using System.Globalization;

namespace AIchatREVIT.Chat
{
    /// <summary>Chữ của chế độ "Tự động" (chủ dự án đã duyệt 25/12/2026: docs/tu-dong/cho-duyet.md).</summary>
    public static partial class ChatTexts
    {
        public const string AutoModeToggle = "Tự động";

        public const string AutoModeToolTip = "Trợ lý tự làm đến khi xong, không hỏi lại, kể cả khi xoá.";

        public const string AutoModeReminder =
            "Đang bật Tự động: add-in tự đồng ý thay bạn, kể cả xoá, xuất, đọc file và gửi ảnh. Sai thì chỉ còn Ctrl+Z.";

        /// <summary>Bản của dòng nhắc trên máy không được cấp quyền "Thư mục dự án".</summary>
        public const string AutoModeReminderNoProject =
            "Đang bật Tự động: add-in tự đồng ý thay bạn, kể cả xoá, xuất và gửi ảnh. Sai thì chỉ còn Ctrl+Z.";

        public const string AutoWarningTitle = "Bật chế độ Tự động?";

        public const string AutoWarningMessage =
            "Khi bật, trợ lý làm hết việc mà không hỏi lại. Add-in tự đồng ý thay bạn, kể cả khi xoá phần tử, sửa nhiều phần tử, xuất bản vẽ, "
            + "đọc file trong thư mục dự án và gửi ảnh view. Nếu trợ lý hiểu nhầm thì chỉ còn Ctrl+Z để lấy lại; file đã xuất, lần sửa đã "
            + "phát hành và sổ trình duyệt đã ghi thì Ctrl+Z không lùi được.";

        /// <summary>Bản của lời cảnh báo trên máy không được cấp quyền: bỏ việc đọc file dự án và hai việc chỉ có ở vẽ shop.</summary>
        public const string AutoWarningMessageNoProject =
            "Khi bật, trợ lý làm hết việc mà không hỏi lại. Add-in tự đồng ý thay bạn, kể cả khi xoá phần tử, sửa nhiều phần tử, xuất bản vẽ "
            + "và gửi ảnh view. Nếu trợ lý hiểu nhầm thì chỉ còn Ctrl+Z để lấy lại; file đã xuất thì Ctrl+Z không lùi được.";

        public const string AutoWarningConfirm = "Bật Tự động";

        /// <summary>Số việc hiện tối đa trong báo cáo cuối lượt, và số tên file hiện tối đa mỗi lần đọc.</summary>
        public const int AutoReportMaxLines = 30;

        public const int AutoReportMaxNames = 10;

        public const string AutoFollowUpShown = "AIchatREVIT tự gửi: câu trả lời còn hỏi lại, mình dặn trợ lý tự quyết và làm tiếp.";

        public const string AutoApprovedHeader = "Mình đã tự đồng ý thay bạn:";

        public const string AutoStopped = "Chế độ Tự động: đã dừng giữa chừng.";

        /// <summary>Dòng báo khi một lượt tự động xong; <paramref name="choices"/> là số điều trợ lý ghi là đã tự chọn.</summary>
        public static string AutoModeDone(int choices) => choices > 0
            ? "Chế độ Tự động: xong. Mình tự chọn " + Number(choices) + " điểm, bấm «Xem lại lựa chọn» để xem."
            : "Chế độ Tự động: xong. Mình không phải tự chọn điểm nào.";

        public static string AutoDeleted(int count, string summary) => "Xoá " + Number(count) + " phần tử. " + summary;

        public static string AutoManyElements(int count, string summary) => "Vượt ngưỡng hỏi lại, " + Number(count) + " phần tử. " + summary;

        public static string AutoProjectData(string summary) => "Ghi dữ liệu dự án. " + summary;

        public static string AutoIrreversible(string summary) => "Việc không hoàn tác được. " + summary;

        public static string AutoExported(int count, string summary) => "Cho xuất " + Number(count) + " mục. " + summary;

        public static string AutoReadFiles(int count, string names) => "Cho đọc " + Number(count) + " file: " + names;

        public static string AutoViewImage(int count, string view) => "Cho gửi " + Number(count) + " ảnh của view «" + view + "».";

        /// <summary>Đuôi của một dòng báo cáo khi lệnh được đồng ý rồi báo lỗi.</summary>
        public const string AutoCommandFailed = " (Lệnh sau đó báo lỗi, việc này có thể chưa làm.)";

        public static string AutoFileRefused(string title) => "Không ghi vào file «" + title + "»: bạn đã đổi file sau khi gửi tin.";

        public static string AutoMore(int count) => "… và " + Number(count) + " việc nữa (xem nhật ký lệnh).";

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
