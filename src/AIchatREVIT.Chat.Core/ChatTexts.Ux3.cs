namespace AIchatREVIT.Chat
{
    /// <summary>Chữ của đợt UX 3 (bảng lời văn: <c>docs/ban-giao/ux3.md</c>).</summary>
    public static partial class ChatTexts
    {
        public const string CopyCode = "Chép mã";
        public const string CopyCodeToolTip = "Chép đoạn mã này.";
        public const string Copied = "Đã chép";

        public const string NewMessages = "↓ Có tin mới";
        public const string NewMessagesToolTip = "Xuống cuối cuộc trò chuyện.";

        /// <summary>Dòng dưới bảng bị cắt bớt (ít nhất một trong hai số lớn hơn 0).</summary>
        public static string TableMore(int hiddenRows, int hiddenColumns)
        {
            string rows = hiddenRows > 0 ? hiddenRows + " hàng" : string.Empty;
            string columns = hiddenColumns > 0 ? hiddenColumns + " cột" : string.Empty;
            string both = rows.Length > 0 && columns.Length > 0 ? rows + " và " + columns : rows + columns;
            return "Còn " + both + ", bấm Chép để lấy cả bảng.";
        }

        /// <summary>Thời gian đã chạy đứng sau chữ trạng thái: " · 0:42", từ một giờ là " · 1:02:03".</summary>
        public static string Elapsed(System.TimeSpan elapsed)
        {
            long total = elapsed.Ticks > 0 ? (long)elapsed.TotalSeconds : 0;
            long hours = total / 3600;
            long minutes = total / 60 % 60;
            string seconds = (total % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            return hours > 0
                ? " · " + hours + ":" + minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" + seconds
                : " · " + minutes + ":" + seconds;
        }
    }
}
