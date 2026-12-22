using AIchatREVIT.Skills.Docx;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Chữ tiếng Việt tầng lõi chèn vào nội dung đọc được (trợ lý đọc, khách có thể thấy lại). Chờ chủ dự án duyệt: bảng trong
    /// <c>docs/ban-giao/tmda-1.md</c>.
    /// </summary>
    internal static class ProjectTexts
    {
        public static string HiddenSheet(string name) => name + " (trang ẩn)";

        public static string PdfPage(int number) => "Trang " + number;

        public static string WordPart(DocxPartKind kind)
        {
            switch (kind)
            {
                case DocxPartKind.Header: return "Đầu trang";
                case DocxPartKind.Footer: return "Chân trang";
                case DocxPartKind.Footnotes: return "Chú thích cuối trang";
                default: return "Chú thích cuối tài liệu";
            }
        }
    }
}
