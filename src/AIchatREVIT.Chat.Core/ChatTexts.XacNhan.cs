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

        /// <summary>
        /// Nhãn cố định trên đầu cửa sổ khi thẻ đang hiện là câu hỏi của trợ lý (<c>ask_user</c>), để phân biệt với thẻ xin phép thật
        /// (chủ dự án chốt 23/12/2026). Do add-in ghi, không lấy chữ nào của trợ lý. Chữ chờ chủ dự án duyệt.
        /// </summary>
        public const string QuestionCardLabel = "Câu hỏi của AIchatREVIT";

        /// <summary>Dòng nhắc cố định dưới các nút của thẻ.</summary>
        public const string ApprovalHint = "AIchatREVIT đang chờ bạn. Hãy bấm một nút ở thẻ này trước khi gửi tin mới hoặc làm việc khác.";

        /// <summary>Hiện khi khách gõ / gửi tin lúc thẻ còn mở: tin đó chưa được gửi.</summary>
        public const string ApprovalFinishFirst = "Tin của bạn chưa được gửi: hãy bấm một nút ở cửa sổ này trước (Đồng ý, Không hoặc Đóng).";

        /// <summary>Như trên cho thẻ nằm trong khung chat (thẻ hoàn tác): lời cũ.</summary>
        public const string ApprovalFinishFirstInPane = "Tin của bạn chưa được gửi: hãy bấm một nút ở thẻ phía trên trước (Đồng ý, Không hoặc Đóng).";

        /// <summary>Nút duy nhất của thẻ thông báo.</summary>
        public const string NoticeClose = "Đóng";

        // ---- Nút "Cho tôi xem" (đợt UX 2, U3). Lời văn mới chờ chủ dự án duyệt (docs/ban-giao/ux2-a.md). ----
        public const string ShowElementsButton = "Cho tôi xem";

        public const string ShowElementsToolTip = "Revit chọn và phóng tới các phần tử này. Không thay đổi gì trong mô hình; thẻ vẫn chờ bạn bấm Đồng ý hoặc Không.";

        public static string ShowElementsResult(AIchatREVIT.Tools.Core.ElementViewResult result, int total)
        {
            if (result != null && result.SwitchedFile)
            {
                return "Bạn đang xem file khác nên mình chưa chọn gì. Thẻ vẫn chờ bạn.";
            }

            if (result == null || result.Failed)
            {
                return "Revit chưa chọn được các phần tử này (có thể chưa mở dự án nào). Thẻ vẫn chờ bạn.";
            }

            if (result.Shown == 0)
            {
                return "Không còn phần tử nào trong số này ở dự án đang mở. Thẻ vẫn chờ bạn.";
            }

            string head = result.Requested < total
                ? "Đã chọn " + result.Shown + " phần tử (trong " + total + " phần tử, chỉ chọn " + result.Requested + " phần tử đầu) trong Revit."
                : "Đã chọn " + result.Shown + " phần tử trong Revit.";
            return result.Missing > 0 ? head + " " + result.Missing + " phần tử không còn trong dự án." : head;
        }

        public static string ApprovalMorePending(int count) => count == 1 ? "Còn 1 thẻ nữa đang chờ sau thẻ này." : "Còn " + count + " thẻ nữa đang chờ sau thẻ này.";
    }
}
