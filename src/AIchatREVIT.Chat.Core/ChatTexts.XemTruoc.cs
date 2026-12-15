using System.Globalization;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của đợt N10: nút "Xem trước" cạnh nút Gửi, thẻ nhắc khi đang bật, thẻ "Sẽ làm" với "Làm thật" / "Thôi". Mọi câu ở đây
    /// là lời văn mới chờ chủ dự án duyệt (bảng "Lời văn chờ duyệt" trong <c>docs/ban-giao/nc10.md</c>).
    /// </summary>
    public static partial class ChatTexts
    {
        public const string PreviewToggle = "Xem trước";

        public const string PreviewToggleToolTip =
            "Bật: AIchatREVIT chỉ kể sẽ làm gì, mô hình không đổi. Xong lượt, bấm “Làm thật” để vẽ đúng các bước đó.";

        /// <summary>Thẻ nhắc khi đang bật (để khách không quên tắt).</summary>
        public const string PreviewReminder =
            "Đang bật Xem trước: AIchatREVIT chỉ liệt kê việc sẽ làm, mô hình không đổi. Bấm “Xem trước” lần nữa để tắt.";

        public const string PreviewCardTitle = "Sẽ làm";

        /// <summary>Giới hạn ghi rõ cho khách (kế hoạch N10).</summary>
        public const string PreviewCardLimit =
            "Bước nào cần kết quả của bước trước (ví dụ cửa đặt vào bức tường vừa vẽ) thì chỉ được mô tả bằng lời, chưa có số đo thật.";

        /// <summary>Lượt xem trước không có lệnh ghi nào.</summary>
        public const string PreviewCardNothing = "AIchatREVIT không định thay đổi gì trong mô hình ở lượt này.";

        public const string PreviewRun = "Làm thật";

        public const string PreviewRunToolTip =
            "Tắt Xem trước và nhờ AIchatREVIT làm đúng các bước trên. Xoá hay thay đổi nhiều phần tử vẫn hỏi lại như thường.";

        public const string PreviewDismiss = "Thôi";

        public const string PreviewDismissToolTip = "Đóng thẻ này, không làm gì.";

        /// <summary>Tin gửi khi bấm "Làm thật" (khách thấy trong khung chat, Claude cũng nhận đúng câu này).</summary>
        public const string PreviewRunMessage = "Hãy làm đúng các bước vừa xem trước.";

        /// <summary>Dòng cuối thẻ khi có nhiều bước hơn số dòng hiện được.</summary>
        public static string PreviewMore(int hidden) => "… và " + hidden.ToString(CultureInfo.InvariantCulture) + " bước nữa.";
    }
}
