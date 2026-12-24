using System.Globalization;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ tiếng Việt khách thấy của thư mục dự án (TM3): thẻ hỏi trước khi đọc, dòng báo, tên lệnh ở dòng trạng thái, dòng ghi vào file
    /// quy tắc. Chờ chủ dự án duyệt: bảng trong <c>docs/ban-giao/tmda-3.md</c>.
    /// </summary>
    public static partial class ChatTexts
    {
        public const string ProjectReadYes = "Đọc";

        public const string ProjectReadNo = "Không đọc";

        public const string ProjectListToolName = "Xem danh sách file dự án";

        public const string ProjectReadToolName = "Đọc file dự án";

        public const string ProjectIdeasToolName = "Đề xuất ý từ tài liệu";

        public const string ProjectRulesToolName = "Đọc quy tắc dự án";

        /// <summary>Dòng nhắc trong file quy tắc cạnh ý rút từ PDF.</summary>
        public const string ProjectIdeaCheckPdf = "kiểm lại số liệu với bản gốc";

        public const string ProjectRulesUnavailable =
            "Mình chưa mở được dữ liệu dự án, nên lần này mình vẽ mà không kèm quy tắc dự án.";

        public static string ProjectReadQuestion(int count, string project) =>
            "Mình sắp đọc " + ProjectNumber(count) + " file trong thư mục dự án «" + project + "». Nội dung các file này sẽ được gửi đi để phân tích, "
            + "giống như tin nhắn bạn gõ.";

        public static string ProjectReadMoreQuestion(int read, int count, string project) =>
            "Mình đã đọc khoảng " + ProjectNumber(read) + " ký tự. Đọc tiếp " + ProjectNumber(count) + " file còn lại trong thư mục dự án «" + project
            + "»? Nội dung sẽ được gửi đi để phân tích, giống như tin nhắn bạn gõ.";

        public static string ProjectReadRevitWarning(int count, long bytes) =>
            "Trong đó có " + ProjectNumber(count) + " file Revit (tổng " + ProjectMegabytes(bytes) + "): mình nhờ chính Revit này mở ngầm một bản sao rồi "
            + "đóng, không lưu. Trong lúc mở, Revit sẽ bận, bạn chưa thao tác được và khó dừng giữa chừng. "
            + "File đời cũ hơn mở lâu hơn.";

        /// <summary>Phần trong ngoặc của một file Revit trên thẻ hỏi: dung lượng, đời lưu, nhóm làm việc.</summary>
        public static string ProjectRevitFileDetail(long bytes, int year, bool workshared, bool central) =>
            " (" + ProjectMegabytes(bytes)
            + (year > 0 ? ", lưu bằng Revit " + year.ToString(CultureInfo.InvariantCulture) : ", chưa rõ đời lưu")
            + (central ? ", file trung tâm" : workshared ? ", file nhóm làm việc" : string.Empty) + ")";

        private static string ProjectMegabytes(long bytes) =>
            (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " MB";

        public static string ProjectDamagedRules(string names) =>
            "Mình không đọc được quy tắc dự án " + names + ", nên quy tắc này chưa được áp dụng.";

        public static string ProjectIdeaSource(string file, string? where) =>
            string.IsNullOrEmpty(where) ? "Nguồn: " + file : "Nguồn: " + file + ", " + where;

        private static string ProjectNumber(int value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');
    }
}
