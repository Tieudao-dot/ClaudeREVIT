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

        // ---------------- đợt B: thanh nút một dòng (ý 8), khối "Bắt đầu nhanh" (ý 9), gợi ý một dòng (ý 16) ----------------

        /// <summary>Chữ trên nút đầu thanh (chốt 22/12/2026). Tên đầy đủ <see cref="NewConversation"/> vẫn dùng ở tên đọc màn hình và các chỗ khác.</summary>
        public const string NewConversationButtonText = "Cuộc mới";

        public const string MoreMenu = "Thêm ▾";
        public const string MoreMenuName = "Thêm";
        public const string MoreMenuToolTip = "Mở Skill vẽ, Lịch sử, Mẫu câu.";

        public const string QuickStartTitle = "Bắt đầu nhanh";
        public const string QuickStartHelp = "Xem trợ giúp";
        public const string HelpSeeQuickStart = "Xem các câu ở khối “Bắt đầu nhanh”";

        /// <summary>Chữ trên nút "+N" ở cuối dòng gợi ý (N = số câu đang ẩn).</summary>
        public static string HiddenSuggestions(int hidden) => "+" + hidden.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static string HiddenSuggestionsToolTip(int hidden) =>
            "Xem cả danh sách gợi ý (còn " + hidden.ToString(System.Globalization.CultureInfo.InvariantCulture) + " câu chưa hiện).";

        // ---------------- đợt C: giờ trên tin (ý 11), gập tin dài của khách (ý 12) ----------------

        public const string ShowMore = "Xem thêm";
        public const string ShowLess = "Thu gọn";

        /// <summary>Giờ máy của một tin: "14:32"; khác ngày với <paramref name="now"/> thì "21/12/2026 14:32" (như danh sách cuộc trò chuyện).</summary>
        public static string MessageTime(System.DateTimeOffset time, System.DateTimeOffset now)
        {
            System.DateTime local = time.ToLocalTime().DateTime;
            string format = local.Date == now.ToLocalTime().DateTime.Date ? "HH:mm" : "dd/MM/yyyy HH:mm";
            return local.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
        }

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
