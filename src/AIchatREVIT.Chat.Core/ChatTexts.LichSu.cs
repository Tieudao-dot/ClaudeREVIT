using System.Globalization;
using AIchatREVIT.Chat.History;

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
            "Xoá các tin đang hiện và toàn bộ lịch sử trò chuyện đã lưu của file dự án này (kể cả các cuộc trò chuyện cũ trong danh sách)? AIchatREVIT sẽ bắt đầu cuộc trò chuyện mới. Mô hình Revit không đổi. "
            + "Nếu bạn từng lưu file này thành tên khác, lịch sử dưới tên cũ vẫn còn.";
        public const string HistoryClearAllTitle = "Xoá toàn bộ lịch sử";
        public const string HistoryClearAllMessage =
            "Xoá lịch sử trò chuyện của mọi file dự án trên máy này? Không lấy lại được. Mô hình Revit không đổi.";
        public const string HistoryDeleteButton = "Xoá";

        /// <summary>Bấm Xoá trên thẻ sau khi khung chat đã chuyển khỏi cuộc / file mà thẻ hỏi.</summary>
        public const string HistoryDeleteMoved = "Khung chat đã đổi sang cuộc khác nên mình chưa xoá gì. Bạn bấm xoá lại nhé.";

        /// <summary>Bấm xoá mà file lịch sử đang bị giữ (chủ dự án duyệt 22/12/2026).</summary>
        public const string HistoryDeleteBusy = "Mình chưa xoá được vì lịch sử đang bận. Bạn thử lại sau nhé.";

        /// <summary>Bấm xoá mà thư mục hay file lịch sử là lối tắt (chủ dự án duyệt 22/12/2026).</summary>
        public const string HistoryDeleteLinked = "Thư mục lịch sử là lối tắt nên mình chưa xoá được. Bạn mở thư mục đó để xoá nhé.";

        /// <summary>"Xoá toàn bộ": lịch sử khung chat đã xoá, bản ghi phần mềm nền giữ thì chưa (chủ dự án duyệt 22/12/2026).</summary>
        public const string HistoryCopyRemains =
            "Mình đã xoá lịch sử trong khung chat, nhưng một bản ghi trên máy vẫn còn. Bạn thử lại sau nhé.";

        /// <summary>Như trên, vì Claude Code trên máy quá cũ (chủ dự án duyệt 22/12/2026).</summary>
        public const string HistoryCopyNeedsUpdate =
            "Mình đã xoá lịch sử trong khung chat, nhưng một bản ghi trên máy vẫn còn. Bạn cập nhật Claude Code rồi xoá lại nhé.";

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
            "AIchatREVIT vừa được cập nhật nên mình bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, mình không nhớ.";

        public const string HistoryNotResumedOld =
            "Cuộc trò chuyện này đã lâu không dùng nên AIchatREVIT bắt đầu cuộc trò chuyện mới: các tin ở trên chỉ để xem lại, mình không nhớ.";

        public const string HistoryBusy =
            "Mình chưa mở được lịch sử của file này. Lịch sử cũ vẫn còn, mình sẽ thử lại. Tới lúc đó tin mới chưa được lưu.";

        public const string HistoryRecovered = "Mình mở được lịch sử cũ rồi. Bạn xem trong danh sách các cuộc trò chuyện nhé.";

        public static readonly string HistoryDamaged =
            "Lịch sử cũ của file này bị hỏng nên mình không hiện được. Mình giữ một bản trên máy bạn "
            + HistoryLimits.DamagedKeepDays.ToString(CultureInfo.InvariantCulture) + " ngày.";

        /// <summary>File hỏng mà không được cất vì bản giữ cũ hơn được giữ nguyên.</summary>
        public const string HistoryDamagedOlderCopy =
            "Lịch sử cũ của file này bị hỏng nên mình không hiện được. Trên máy bạn vẫn còn một bản cũ hơn.";

        public const string HistoryLinked = "Thư mục lịch sử là lối tắt nên mình không đọc và không lưu vào đó.";

        public const string HistoryNewer =
            "Lịch sử của file này do bản AIchatREVIT mới hơn lưu nên mình chưa mở được. Lịch sử cũ vẫn còn, tin mới chưa được lưu.";

        /// <summary>Đầu danh sách cuộc trò chuyện khi lịch sử của file đang bận.</summary>
        public const string ConversationsBusy = "Mình chưa mở được lịch sử của file này nên chưa lưu được. Mình sẽ thử lại.";

        /// <summary>Không ghi nhớ được công tắc "Lưu lịch sử".</summary>
        public const string HistorySettingSaveFailed = "Mình chưa ghi nhớ được lựa chọn này. Bạn thử lại sau nhé.";

        public const string HistorySaveFailed = "Mình chưa lưu được cuộc trò chuyện này, sẽ thử lại sau. Bạn vẫn chat bình thường.";

        public const string HistorySwitchDeferred =
            "Bạn vừa chuyển sang file dự án khác: khung chat sẽ chuyển theo khi AIchatREVIT trả lời xong câu này.";

        public const string HistoryTurnedOff = "Đã tắt lưu lịch sử trò chuyện. Lịch sử đã lưu trước đó vẫn còn trên máy cho tới khi bạn xoá.";
        public const string HistoryTurnedOn = "Đã bật lưu lịch sử trò chuyện cho từng file dự án.";
        public const string HistoryAllCleared = "Đã xoá toàn bộ lịch sử trò chuyện trên máy này.";
        public const string HistoryClearFailed = "Mình chưa xoá hết được lịch sử vì có file đang bận. Bạn thử lại sau nhé.";
    }
}
