using System.Globalization;
using System.Text;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Bước khép K2 (đợt nâng cấp 1): đưa chữ do Claude đặt (tên tường, tên view, tên sheet…) vào hộp hỏi trong Revit thành đúng
    /// một dòng. Ký tự điều khiển (kể cả xuống dòng, tab), ký tự xuống dòng Unicode (U+2028, U+2029) và ký tự định dạng vô hình
    /// (đảo chiều chữ U+202E…) thành dấu cách, để tên không chèn được dòng giả ("• Không có gì bị xoá") vào hộp hỏi hay đảo chữ
    /// trong đó. Cùng luật với dòng nhật ký (<c>CommandLog</c>). Nhánh của K2 chưa có hàm chung của làn khác (M0); bước gộp gom
    /// về một hàm (ghi ở <c>docs/ban-giao/nc-khep-2.md</c>).
    /// </summary>
    public static class OneLineText
    {
        /// <summary>Chữ một dòng: ký tự điều khiển, xuống dòng Unicode và ký tự định dạng vô hình thành dấu cách; null thành chuỗi rỗng.</summary>
        public static string Flatten(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder? builder = null;
            for (int i = 0; i < text!.Length; i++)
            {
                char c = text[i];
                if (IsHidden(c))
                {
                    if (builder == null)
                    {
                        builder = new StringBuilder(text.Length);
                        builder.Append(text, 0, i);
                    }

                    builder.Append(' ');
                }
                else
                {
                    builder?.Append(c);
                }
            }

            return builder == null ? text : builder.ToString();
        }

        /// <summary>Ký tự không được giữ nguyên trong một dòng hiện cho khách.</summary>
        public static bool IsHidden(char c)
        {
            if (char.IsControl(c))
            {
                return true;
            }

            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
            return category == UnicodeCategory.LineSeparator
                || category == UnicodeCategory.ParagraphSeparator
                || category == UnicodeCategory.Format;
        }
    }
}
