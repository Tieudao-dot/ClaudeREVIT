namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của đợt LV1: thẻ xác nhận của cổng an toàn nằm trong khung chat (thay hộp TaskDialog của Revit). Nội dung từng thẻ (câu hỏi, nút)
    /// do <c>SafetyTexts</c> và <c>ImageConsentTexts</c> ở Tools.Core dựng; ở đây chỉ có khung thẻ. Lời văn mới chờ chủ dự án duyệt
    /// (bảng "Lời văn chờ duyệt" trong <c>docs/ban-giao/lv1-at.md</c>).
    /// </summary>
    public static partial class ChatTexts
    {
        public const string ApprovalCardName = "Thẻ xác nhận";

        /// <summary>Dòng nhắc cố định dưới các nút của thẻ.</summary>
        public const string ApprovalHint = "Claude đang chờ bạn. Hãy bấm một nút ở thẻ này trước khi gửi tin mới hoặc làm việc khác.";

        /// <summary>Hiện khi khách gõ / gửi tin lúc thẻ còn mở: tin đó chưa được gửi.</summary>
        public const string ApprovalFinishFirst = "Tin của bạn chưa được gửi: hãy bấm một nút ở thẻ phía trên trước (Đồng ý, Không hoặc Đóng).";

        /// <summary>Nút duy nhất của thẻ thông báo.</summary>
        public const string NoticeClose = "Đóng";

        public static string ApprovalMorePending(int count) => count == 1 ? "Còn 1 thẻ nữa đang chờ sau thẻ này." : "Còn " + count + " thẻ nữa đang chờ sau thẻ này.";
    }
}
