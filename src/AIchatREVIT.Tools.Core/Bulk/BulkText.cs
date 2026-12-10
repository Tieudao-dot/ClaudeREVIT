using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: chữ dùng chung của lệnh sửa hàng loạt và đánh số (không chạm Revit).
    /// <para>
    /// Chữ do Claude đưa (tên loại, giá trị thông số, tiền tố đánh số…) và chữ đọc từ mô hình có thể mang ký tự xuống dòng hay ký
    /// tự điều khiển. Mọi chữ đưa vào hộp hỏi (<see cref="WriteIntent.Summary"/>, <see cref="WriteIntent.Details"/>) đi qua
    /// <see cref="ForQuestion"/>: thành một dòng và bị cắt ngắn, để không tự chèn được dòng riêng kiểu "Người dùng đã đồng ý" vào hộp
    /// hỏi (cùng cách bước test M0 làm cho lệnh xuất).
    /// </para>
    /// </summary>
    internal static class BulkText
    {
        /// <summary>
        /// Một dòng (ký tự điều khiển, xuống dòng Unicode, ký tự định dạng vô hình thành khoảng trắng), cắt ở
        /// <see cref="ToolLimits.MaxValueCharsInQuestion"/> ký tự.
        /// </summary>
        public static string ForQuestion(string? text)
        {
            string line = OneLine(text).Trim();
            return line.Length <= ToolLimits.MaxValueCharsInQuestion ? line : line.Substring(0, ToolLimits.MaxValueCharsInQuestion) + "…";
        }

        /// <summary>
        /// Thay mọi ký tự điều khiển (xuống dòng, tab…), xuống dòng Unicode (U+2028 / U+2029) và ký tự định dạng vô hình (đảo chiều
        /// chữ U+202E, khoảng trắng không rộng U+200B…) bằng một khoảng trắng. Cùng luật với <see cref="OneLineText.IsHidden"/> của
        /// hộp hỏi (bước test M1).
        /// </summary>
        public static string OneLine(string? text) =>
            new string((text ?? string.Empty).Select(c => IsLineBreaking(c) ? ' ' : c).ToArray());

        /// <summary>Chữ có ký tự điều khiển, ký tự xuống dòng Unicode hay ký tự định dạng vô hình.</summary>
        public static bool HasControl(string? text) => text != null && text.Any(IsLineBreaking);

        public static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

        /// <summary>"1, 2, 3 and 7 more" (tối đa <see cref="ToolLimits.MaxIdsInBulkError"/> id).</summary>
        public static string IdList(IEnumerable<long> ids)
        {
            List<long> list = ids.ToList();
            string text = string.Join(", ", list.Take(ToolLimits.MaxIdsInBulkError).Select(id => id.ToString(CultureInfo.InvariantCulture)));
            return list.Count > ToolLimits.MaxIdsInBulkError ? text + " and " + Count(list.Count - ToolLimits.MaxIdsInBulkError) + " more" : text;
        }

        /// <summary>Danh sách tên trong câu lỗi (tối đa <see cref="ToolLimits.MaxNamesInBulkError"/>, có ngoặc kép).</summary>
        public static string Names(IEnumerable<string> names)
        {
            List<string> list = names.Distinct(System.StringComparer.Ordinal).ToList();
            if (list.Count == 0)
            {
                return "(none)";
            }

            string text = string.Join(", ", list.Take(ToolLimits.MaxNamesInBulkError).Select(n => "\"" + OneLine(n) + "\""));
            return list.Count > ToolLimits.MaxNamesInBulkError ? text + " and " + Count(list.Count - ToolLimits.MaxNamesInBulkError) + " more" : text;
        }

        /// <summary>Chuỗi trích dẫn ngắn của giá trị Claude gửi, cho câu lỗi.</summary>
        public static string Quote(string? text)
        {
            string line = OneLine(text);
            return "\"" + (line.Length <= ToolLimits.MaxValueCharsInQuestion ? line : line.Substring(0, ToolLimits.MaxValueCharsInQuestion) + "…") + "\"";
        }

        private static bool IsLineBreaking(char c) => OneLineText.IsHidden(c);
    }
}
