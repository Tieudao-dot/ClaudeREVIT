using System;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Thư mục dự án và quy tắc dự án: mọi con số khách gặp, để MỘT chỗ. Bảng ở mục 6 và mục 11 của
    /// <c>docs/thu-muc-du-an/ke-hoach.md</c>, chủ dự án duyệt 22/12/2026.
    /// </summary>
    public static class ProjectLimits
    {
        /// <summary>Số dự án tối đa (chủ dự án duyệt 22/12/2026).</summary>
        public const int MaxProjects = 50;

        /// <summary>Số file liệt kê tối đa mỗi thư mục (chủ dự án duyệt 22/12/2026).</summary>
        public const int MaxListedFiles = 2000;

        /// <summary>Số tầng thư mục con đi vào, không tính thư mục gốc (chủ dự án duyệt 22/12/2026).</summary>
        public const int MaxFolderDepth = 8;

        /// <summary>Dung lượng một file Word, Excel, CSV, TXT (chủ dự án duyệt 22/12/2026).</summary>
        public const long MaxDocumentBytes = 5L * 1024 * 1024;

        /// <summary>Dung lượng một file PDF (chủ dự án duyệt 22/12/2026).</summary>
        public const long MaxPdfBytes = 20L * 1024 * 1024;

        /// <summary>Số file mỗi lượt "đọc" (chủ dự án duyệt 22/12/2026). Dùng ở TM3.</summary>
        public const int MaxFilesPerRead = 20;

        /// <summary>Số file mỗi lượt "kiểm tra toàn bộ" (chủ dự án duyệt 22/12/2026). Dùng ở TM3.</summary>
        public const int MaxFilesPerFullCheck = 100;

        /// <summary>Số ý mỗi thẻ "Các ý rút ra" (chủ dự án duyệt 22/12/2026). Dùng ở TM3, TM4.</summary>
        public const int MaxIdeasPerCard = 30;

        /// <summary>Số thẻ "Các ý rút ra" chờ khách cùng lúc; quá thì thẻ mới không hiện (TM4, chờ chủ dự án duyệt).</summary>
        public const int MaxPendingIdeaCards = 10;

        /// <summary>Số file quy tắc mỗi dự án (chủ dự án duyệt 22/12/2026).</summary>
        public const int MaxRuleFiles = 10;

        /// <summary>Độ dài một file quy tắc, tính theo ký tự sau khi chuẩn hoá xuống dòng (chủ dự án duyệt 22/12/2026).</summary>
        public const int MaxRuleChars = 40000;

        /// <summary>Thẻ hỏi trước khi đọc tự hết giờ (chủ dự án duyệt 22/12/2026). Dùng ở TM3.</summary>
        public static readonly TimeSpan ReadConsentTimeout = TimeSpan.FromSeconds(210);

        /// <summary>Thời gian chờ đọc một file PDF (chủ dự án duyệt 22/12/2026). Dùng ở TM2.</summary>
        public static readonly TimeSpan PdfReadTimeout = TimeSpan.FromSeconds(60);

        /// <summary>Đọc khoảng ngần này ký tự thì dừng, tóm tắt ý, hỏi đọc tiếp (chủ dự án duyệt 22/12/2026). Dùng ở TM3.</summary>
        public const int PauseAfterChars = 300000;

        /// <summary>Hạn chờ liệt kê thư mục (ổ mạng chậm), quá thì báo không mở được (chủ dự án duyệt 22/12/2026).</summary>
        public static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(60);

        /// <summary>Hạn chờ đọc một file và ghi file quy tắc vào thư mục dự án (chủ dự án duyệt 22/12/2026).</summary>
        public static readonly TimeSpan FileTimeout = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Công tắc trong mã: lệnh vẽ đầu tiên của cuộc trò chuyện bị trả lại tới khi trợ lý đọc quy tắc dự án đang bật. false thì chỉ
        /// còn dòng mục lục quy tắc trong lời gửi.
        /// </summary>
        public static readonly bool RequireRulesBeforeDrawing = true;

        // ---------------- số kỹ thuật, khách không thấy ----------------

        /// <summary>Số file mỗi trang khi liệt kê cho trợ lý.</summary>
        internal const int ListPageSize = 100;

        /// <summary>Một lần gọi đọc file quá ngần này thì trả phần đã có kèm con trỏ (không để một lệnh chạy quá lâu).</summary>
        internal static readonly TimeSpan ReadCallBudget = TimeSpan.FromSeconds(60);

        /// <summary>Độ dài một ý và ghi chú "trang / phần" trợ lý đề xuất.</summary>
        internal const int MaxIdeaChars = 500;

        internal const int MaxIdeaWhereChars = 100;

        /// <summary>Độ dài một phần nội dung đưa cho trợ lý.</summary>
        internal const int PartChars = 20000;

        /// <summary>
        /// Chặn bộ nhớ: file Excel cố ý trỏ một chuỗi dài hàng triệu lần sinh ra hàng GB chữ. File thật trong giới hạn
        /// <see cref="MaxDocumentBytes"/> không tới mức này; chạm thì kết quả ghi "đọc một phần" tới đâu.
        /// </summary>
        internal const int MaxExtractedChars = 20 * 1024 * 1024;

        /// <summary>Trần bộ nhớ của chương trình đọc PDF. PDF 5 000 trang thử thật dùng khoảng 212 MB.</summary>
        internal const long PdfHelperMemoryBytes = 1024L * 1024 * 1024;

        /// <summary>Trần đầu ra của chương trình đọc PDF: đủ cho <see cref="MaxExtractedChars"/> ký tự UTF-8 kèm dòng đánh dấu.</summary>
        internal const int MaxPdfOutputBytes = 64 * 1024 * 1024;

        /// <summary>Cỡ tối đa của file danh sách dự án.</summary>
        internal const int MaxStoreBytes = 5 * 1024 * 1024;

        /// <summary>Số mục bỏ qua ghi lại chi tiết (vẫn đếm đủ).</summary>
        internal const int MaxSkippedKept = 200;

        /// <summary>Chờ phiên Revit khác nhả khoá file danh sách.</summary>
        internal static readonly TimeSpan StoreLockWait = TimeSpan.FromSeconds(10);
    }
}
