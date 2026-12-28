using AIchatREVIT.Agent;

namespace AIchatREVIT.Chat.Tables
{
    /// <summary>
    /// Con số khách gặp của đợt N8 (gợi ý câu lệnh mẫu, "Làm lại câu trước", đính kèm bảng), để ở một chỗ cho dễ đổi.
    /// Số đề xuất của <c>docs/nang-cap/ke-hoach.md</c> mục 6 (số 37–41), chờ chủ dự án duyệt; số thêm của đợt ghi trong
    /// bảng "Con số chờ chủ dự án duyệt" của <c>docs/ban-giao/nc8.md</c>.
    /// </summary>
    public static class PromptLimits
    {
        /// <summary>Số 37: khung chat trống hiện tối đa ngần này câu gợi ý.</summary>
        public const int MaxPromptSuggestions = 6;

        /// <summary>Số 38: bảng đính kèm tối đa ngần này dòng dữ liệu (không tính dòng tiêu đề); hơn thì bỏ phần cuối, có báo.</summary>
        public const int MaxTableRows = 500;

        /// <summary>Số 39: tối đa ngần này cột; hơn thì bỏ các cột bên phải, có báo.</summary>
        public const int MaxTableColumns = 20;

        /// <summary>Số 40: ô dài hơn ngần này ký tự bị cắt (thêm "…"), có báo.</summary>
        public const int MaxTableCellChars = 200;

        /// <summary>Số 41: file bảng (.csv, .txt, .xlsx) tối đa 5 MB, giống giới hạn file .docx của Skill vẽ.</summary>
        public const long MaxTableFileBytes = 5L * 1024 * 1024;

        /// <summary>Số 41: phần giải nén THẬT SỰ đọc được của một file .xlsx tối đa 20 MB (chặn bom zip).</summary>
        public const long MaxXlsxUncompressedBytes = 20L * 1024 * 1024;

        /// <summary>
        /// Số thêm của đợt N8: bảng đổi thành chữ (Markdown) tối đa ngần này ký tự, hơn thì bỏ bớt dòng cuối, có báo. Bằng 60%
        /// giới hạn một tin nhắn gửi Claude (<see cref="ClaudeCodeLimits.MaxPromptLength"/>), để còn chỗ cho lời dặn kèm bảng.
        /// </summary>
        public const int MaxTableMarkdownChars = ClaudeCodeLimits.MaxPromptLength * 6 / 10;

        // ---------------- số kỹ thuật, khách không thấy ----------------

        /// <summary>File .xlsx có quá ngần này mục nén thì coi là hỏng (bảng thường có dưới 30 mục).</summary>
        internal const int MaxXlsxEntries = 1000;

        /// <summary>Bộ đệm đọc file / giải nén.</summary>
        internal const int ReadBufferBytes = 81920;

        /// <summary>Số dòng đầu dùng để đoán dấu phân cách của file CSV.</summary>
        internal const int DelimiterSampleRecords = 50;
    }
}
