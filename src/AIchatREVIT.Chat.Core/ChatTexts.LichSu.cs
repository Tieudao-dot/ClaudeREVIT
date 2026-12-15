using System.Globalization;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của lịch sử trò chuyện theo từng file dự án (đợt N7): menu "Lịch sử" trên thanh công cụ và các tin hệ thống. Lời văn
    /// là đề xuất, chờ chủ dự án duyệt (bảng "Lời văn chờ duyệt" của docs/ban-giao/nc7.md).
    /// </summary>
    public static partial class ChatTexts
    {
        public const string HistoryMenu = "Lịch sử";
        public const string HistoryMenuToolTip = "Lịch sử trò chuyện của file dự án đang mở: bật / tắt lưu, xoá.";

        public const string HistoryTurnOff = "Tắt lưu lịch sử trò chuyện";
        public const string HistoryTurnOffToolTip = "Thôi ghi cuộc trò chuyện vào máy. Lịch sử đã lưu trước đó vẫn còn cho tới khi bạn xoá.";
        public const string HistoryTurnOn = "Bật lưu lịch sử trò chuyện";
        public const string HistoryTurnOnToolTip = "Ghi cuộc trò chuyện của từng file dự án vào máy này, để mở lại Revit vẫn thấy và AIchatREVIT nhớ tiếp.";

        public const string HistoryClearProject = "Xoá lịch sử của file này";
        public const string HistoryClearProjectToolTip = "Xoá các tin đang hiện và toàn bộ lịch sử đã lưu của file dự án này (kể cả các cuộc cũ); AIchatREVIT bắt đầu cuộc trò chuyện mới.";
        public const string HistoryClearAll = "Xoá toàn bộ lịch sử";
        public const string HistoryClearAllToolTip = "Xoá lịch sử trò chuyện của mọi file dự án trên máy này.";

        public const string HistoryClearProjectTitle = "Xoá lịch sử của file này";
        public const string HistoryClearProjectMessage =
            "Xoá các tin đang hiện và toàn bộ lịch sử trò chuyện đã lưu của file dự án này (kể cả các cuộc trò chuyện cũ trong danh sách)? AIchatREVIT sẽ bắt đầu cuộc trò chuyện mới. Mô hình Revit không đổi.";
        public const string HistoryClearAllTitle = "Xoá toàn bộ lịch sử";
        public const string HistoryClearAllMessage =
            "Xoá lịch sử trò chuyện của mọi file dự án trên máy này? Không lấy lại được. Mô hình Revit không đổi.";
        public const string HistoryDeleteButton = "Xoá";

        public const string HistoryStateOff =
            "Đang tắt lưu lịch sử: đóng Revit là mất cuộc trò chuyện. Lịch sử đã lưu trước đó vẫn còn trên máy cho tới khi bạn xoá.";
        public const string HistoryStateNone = "Chưa mở file dự án nào: cuộc trò chuyện lúc này không được lưu.";

        public static string HistoryStateOn(string fileName) =>
            "Đang lưu lịch sử trò chuyện của \"" + fileName + "\" trên máy này (không gửi đi đâu).";

        public static string HistoryStateUnsaved(string title) =>
            "\"" + title + "\" chưa được lưu: cuộc trò chuyện chỉ giữ tới khi đóng file. Lưu file thì lịch sử được ghi lại.";

        public static string HistoryNowFor(string fileName) => "Khung chat đang theo file \"" + fileName + "\".";

        public static string HistoryRestored(string fileName, int count) =>
            "Lịch sử trò chuyện đã lưu của \"" + fileName + "\" (" + count.ToString(CultureInfo.InvariantCulture) + " tin).";

        public const string HistoryNotResumedUpdated =
            "AIchatREVIT vừa được cập nhật nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, AIchatREVIT không nhớ.";

        public const string HistoryNotResumedOld =
            "Cuộc trò chuyện này đã lâu không dùng nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, AIchatREVIT không nhớ.";

        public const string HistoryUnreadable =
            "Lịch sử đã lưu của file này bị hỏng hoặc không đọc được nên không hiện ra. Cuộc trò chuyện mới sẽ được lưu thay.";

        public const string HistorySaveFailed =
            "Không lưu được lịch sử trò chuyện vào máy (thư mục dữ liệu của AIchatREVIT không ghi được). Khung chat vẫn dùng bình thường.";

        public const string HistorySwitchDeferred =
            "Bạn vừa chuyển sang file dự án khác: khung chat sẽ chuyển theo khi AIchatREVIT trả lời xong câu này.";

        public const string HistoryTurnedOff = "Đã tắt lưu lịch sử trò chuyện. Lịch sử đã lưu trước đó vẫn còn trên máy cho tới khi bạn xoá.";
        public const string HistoryTurnedOn = "Đã bật lưu lịch sử trò chuyện cho từng file dự án.";
        public const string HistoryAllCleared = "Đã xoá toàn bộ lịch sử trò chuyện trên máy này.";
        public const string HistoryClearFailed = "Không xoá hết được lịch sử trò chuyện (có file đang bị giữ hoặc không có quyền). Hãy thử lại sau.";
    }
}
