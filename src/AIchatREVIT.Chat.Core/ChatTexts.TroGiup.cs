using System.Collections.Generic;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của đợt UX 2, đợt A: bảng Trợ giúp trong khung chat (U6), phím tắt (U13). Mọi câu ở đây là lời văn mới chờ chủ dự án duyệt
    /// (bảng "Lời văn mới chờ chủ dự án duyệt" trong <c>docs/ban-giao/ux2-a.md</c>). Bảng Trợ giúp là chữ tĩnh của add-in, không lấy gì từ
    /// máy chủ và không bao giờ gửi tới AIchatREVIT. Thêm hay đổi khả năng của add-in thì sửa các dòng "AIchatREVIT làm được" ở đây cho khớp.
    /// </summary>
    public static partial class ChatTexts
    {
        // ---------------- nút và khung ----------------

        public const string HelpButton = "?";

        public const string HelpButtonToolTip = "Trợ giúp: AIchatREVIT làm được gì, câu mẫu, phím tắt. Cũng mở được bằng cách gõ /giup hoặc ? rồi bấm Gửi.";

        public const string HelpButtonName = "Trợ giúp";

        public const string HelpPanelName = "Bảng Trợ giúp";

        public const string HelpTitle = "Trợ giúp";

        public const string HelpClose = "Đóng";

        public const string HelpCloseToolTip = "Đóng bảng Trợ giúp.";

        // Lệnh gõ ở ô nhập mở bảng Trợ giúp (không gửi gì cho Claude).
        public const string HelpCommandSlash = "/giup";

        public const string HelpCommandQuestion = "?";

        // ---------------- 5 phút đầu ----------------

        public const string HelpFirstMinutesTitle = "5 phút đầu";

        public const string HelpFirstMinutesIntro = "Bấm một câu để điền vào ô nhập (chưa gửi). Sửa nếu cần rồi bấm Gửi.";

        public const string HelpExampleToolTip = "Điền câu này vào ô nhập (chưa gửi).";

        public static readonly IReadOnlyList<string> HelpExamples = new[]
        {
            "Đọc thông tin mô hình và liệt kê các tầng kèm cao độ.",
            "Liệt kê các phần tử đang chọn kèm loại của chúng.",
            "Vẽ tường bao hình chữ nhật 12 × 8 m ở Level 1, cao 3 m.",
        };

        // ---------------- Claude làm được ----------------

        public const string HelpCanDoTitle = "AIchatREVIT làm được";

        /// <summary>Bỏ cả dòng này trên máy không được cấp quyền "Thư mục dự án".</summary>
        public const string HelpProjectLine =
            "Dự án: gắn file Revit với thư mục hồ sơ, đọc tài liệu rồi giữ quy tắc chung cho cả dự án (bấm nút hình thư mục).";

        public static readonly IReadOnlyList<string> HelpCanDoLines = new[]
        {
            "Dựng: lưới trục, tầng, tường, sàn, trần, mái, cột, dầm, cầu thang, cửa, phòng; dựng cả tầng hay cả nhà từ danh sách phòng.",
            "Sửa: đổi loại hay thông số, dời, sao chép, xoay, lật, xoá; sửa hàng loạt và đánh số phần tử.",
            "Bản vẽ: tạo view, sheet, bảng thống kê, ghi kích thước và tag.",
            "Xuất file: PDF, DWG, IFC, Excel (vào thư mục Xuất của add-in).",
            "Kiểm tra: đọc thông tin mô hình, liệt kê phần tử, kiểm lỗi mô hình, xem ảnh view (hỏi bạn trước).",
            "Skill vẽ: dặn AIchatREVIT vẽ theo bài hướng dẫn của bạn (bấm Thêm ▾ rồi Skill vẽ, hoặc gõ / rồi chọn skill).",
            HelpProjectLine,
        };

        // ---------------- Claude không làm / sẽ hỏi lại ----------------

        public const string HelpCannotTitle = "AIchatREVIT không làm hoặc sẽ hỏi lại";

        public static readonly IReadOnlyList<string> HelpCannotLines = new[]
        {
            "Không chạy mã, macro hay script nào trong Revit.",
            "Chưa làm điện nước, điều hoà (MEP).",
            "Xoá phần tử, sửa nhiều phần tử một lúc, xuất file: luôn hiện thẻ hỏi bạn Đồng ý hay Không trước khi làm. Thẻ có nút Cho tôi xem để Revit chọn đúng các phần tử đó.",
            "Dựng cả tầng hay cả nhà: hiện danh sách việc sẽ làm, bạn đồng ý một lần rồi mới làm.",
            "Không làm được trong file chỉ đọc, trong trình soạn family, hay phần tử người khác đang giữ (file làm việc chung).",
            "Làm xong thấy sai: bấm Hoàn tác trong khung chat, hoặc Ctrl+Z trong Revit.",
        };

        // ---------------- phím tắt ----------------

        public const string HelpShortcutsTitle = "Phím tắt trong khung chat";

        public static readonly IReadOnlyList<string> HelpShortcutLines = new[]
        {
            "Enter: gửi. Shift+Enter: xuống dòng.",
            "Esc: Dừng việc AIchatREVIT đang làm.",
            "Mũi tên lên (ô nhập đang trống): gọi lại câu bạn gửi trước để sửa.",
            "Ctrl+Shift+N: cuộc trò chuyện mới (đang chạy thì hỏi lại trước).",
            "Ctrl + lăn chuột: đổi cỡ chữ. Ctrl+0: về 100%. Cũng chỉnh được ở Cài đặt.",
            "Muốn mở khung chat bằng bàn phím: trong Revit vào Tab View, User Interface, Keyboard Shortcuts, tự gán phím cho nút AIchatREVIT trên ribbon (add-in không tự gán được).",
        };

        // ---------------- liên hệ hỗ trợ ----------------

        public const string HelpSupportTitle = "Cần hỗ trợ";

        public const string HelpSupportLine = "Mở Cài đặt, mục Kiểm tra hệ thống: xem add-in đang thiếu gì và bấm Xuất gói báo lỗi, rồi gửi file đó cho người cung cấp add-in. Gói báo lỗi đã che thông tin cá nhân và không tự gửi đi đâu.";

        // ---------------- "Đã dùng skill" dưới câu trả lời (U15) ----------------

        public const string UsedSkillsLabel = "Đã dùng skill:";

        public const string UsedSkillToolTip = "Mở skill này để xem nội dung.";

        // ---------------- phím tắt: hỏi khi đang chạy ----------------

        public const string NewConversationRunningTitle = "Cuộc trò chuyện mới";

        public const string NewConversationRunningMessage = "AIchatREVIT đang làm việc. Bắt đầu cuộc trò chuyện mới sẽ dừng việc đó. Dừng và bắt đầu cuộc trò chuyện mới?";

        public const string NewConversationRunningConfirm = "Dừng và bắt đầu mới";
    }
}
