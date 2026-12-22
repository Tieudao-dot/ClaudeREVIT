using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Giới hạn số dấu tổ hợp chồng lên một chữ. Chuẩn hoá Unicode xếp lại dãy dấu chậm theo bình phương: file cố ý vài MB toàn
    /// dấu làm việc đọc chạy quá 5 phút.
    /// </summary>
    public static partial class CombiningMarks
    {
        /// <summary>
        /// Số dấu tối đa liền nhau sau một chữ (chủ dự án chốt 22/12/2026: mức chữ thật không chạm tới). 30 là mức của "Stream-Safe
        /// Text Format", UAX #15; tiếng Việt tách rời tối đa 2 dấu một chữ.
        /// </summary>
        public const int MaxPerLetter = 30;

        /// <summary>Bỏ các dấu từ dấu thứ 31 của mỗi dãy. Không có dãy nào quá thì trả lại đúng chuỗi đưa vào.</summary>
        public static string Limit(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            StringBuilder? output = null;
            int run = 0;
            for (int i = 0; i < text.Length;)
            {
                int width = char.IsSurrogatePair(text, i) ? 2 : 1;
                bool mark = IsMark(text, i, width);
                run = mark ? run + 1 : 0;
                if (run > MaxPerLetter)
                {
                    output = output ?? new StringBuilder(text.Length).Append(text, 0, i);
                }
                else
                {
                    output?.Append(text, i, width);
                }

                i += width;
            }

            return output?.ToString() ?? text;
        }

        /// <summary>
        /// Bảng tự giữ, hoặc bảng của nền (cho dấu Unicode thêm sau này). Cả ba nền cho cùng kết quả.
        /// </summary>
        private static bool IsMark(string text, int index, int width)
        {
            int code = width == 2 ? char.ConvertToUtf32(text, index) : text[index];
            if (IsInTable(code))
            {
                return true;
            }

            // U+1CF2, U+1CF3: Unicode 12 đổi từ dấu thành chữ cái; bảng cũ của .NET Framework 4.8 còn ghi là dấu.
            if (code < 0x300 || code == 0x1CF2 || code == 0x1CF3)
            {
                return false;
            }

            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(text, index);
            return category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark
                || category == UnicodeCategory.EnclosingMark;
        }

        /// <summary>Chỉ tra bảng tự giữ, không hỏi nền.</summary>
        internal static bool IsInTable(int code)
        {
            if (code < 0x300)
            {
                return false;
            }

            // Vị trí chẵn là đầu khoảng, lẻ là ngay sau cuối khoảng.
            int found = Array.BinarySearch(MarkBounds, code);
            return ((found >= 0 ? found : ~found - 1) & 1) == 0;
        }
    }

    /// <summary>Luồng đọc trong bộ nhớ dừng được: mỗi lần bộ đọc XML lấy thêm dữ liệu thì kiểm token.</summary>
    public sealed class CancellableReadStream : MemoryStream
    {
        private readonly CancellationToken _token;

        public CancellableReadStream(byte[] content, CancellationToken token)
            : base(content, false)
        {
            _token = token;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            _token.ThrowIfCancellationRequested();

            // Đọc từng khúc nhỏ để khoảng giữa hai lần kiểm không quá dài.
            return base.Read(buffer, offset, Math.Min(count, 4096));
        }

        public override int ReadByte()
        {
            _token.ThrowIfCancellationRequested();
            return base.ReadByte();
        }
    }
}
