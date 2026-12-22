using System;
using System.Collections.Generic;

namespace AIchatREVIT.Chat.Projects
{
    public enum ReadStatus
    {
        Full,
        Partial,
        Unreadable,
    }

    public enum ReadReason
    {
        None,
        UnsupportedType,
        TooLarge,
        UnsafeName,
        PdfNotAvailable,

        /// <summary>Số thứ tự không có, hay file không còn.</summary>
        NotFound,

        /// <summary>Từ lúc liệt kê, đường dẫn đã thành lối tắt hay ra ngoài thư mục dự án.</summary>
        Unsafe,

        /// <summary>Không mở được: không có quyền, đang bị khoá, ổ mạng lỗi.</summary>
        CannotOpen,

        TimedOut,
        Damaged,

        /// <summary>File có mật khẩu, hoặc là định dạng Office cũ đổi đuôi.</summary>
        Protected,

        /// <summary>Không phải file chữ.</summary>
        NotText,

        /// <summary>Không phải UTF-8 / UTF-16 (vd Windows-1258, ANSI).</summary>
        NotUnicode,

        /// <summary>Không có chữ nào.</summary>
        NoText,

        /// <summary>TM2: chương trình đọc PDF tắt bất thường.</summary>
        ReaderFailed,

        /// <summary>TM2: chữ nghi sai do font cũ.</summary>
        SuspectFont,
    }

    [Flags]
    public enum ReadNotes
    {
        None = 0,

        // Chỉ để biết, không làm kết quả thành "một phần".
        Macro = 1,
        ExternalLinks = 1 << 1,
        HiddenSheet = 1 << 2,
        DatesAsNumbers = 1 << 3,
        MergedCells = 1 << 4,
        TrackedChanges = 1 << 5,

        /// <summary>TM2: nhắc kiểm số liệu với bản gốc.</summary>
        CheckOriginal = 1 << 6,

        // Có phần không đọc được: kết quả là "một phần".
        FormulaWithoutValue = 1 << 10,
        CellsCut = 1 << 11,

        /// <summary>Word: hình, hộp chữ, công thức, chú thích… không lấy được.</summary>
        ContentDropped = 1 << 12,

        /// <summary>Word: đầu trang, chân trang hay chú thích cuối có chữ mà không lấy.</summary>
        HeadersNotRead = 1 << 13,

        /// <summary>Quá dài: chỉ đọc tới <see cref="DocumentContent.LastSheet"/> dòng <see cref="DocumentContent.LastRow"/>.</summary>
        CutShort = 1 << 14,
    }

    /// <summary>Nội dung đọc được của một file, chia phần.</summary>
    public sealed class DocumentContent
    {
        private const ReadNotes Missing = ReadNotes.FormulaWithoutValue | ReadNotes.CellsCut | ReadNotes.ContentDropped | ReadNotes.HeadersNotRead | ReadNotes.CutShort;

        private DocumentContent(ReadStatus status, ReadReason reason, ReadNotes notes, IReadOnlyList<string> parts, int chars)
        {
            Status = status;
            Reason = reason;
            Notes = notes;
            Parts = parts;
            CharCount = chars;
        }

        public ReadStatus Status { get; }

        public ReadReason Reason { get; }

        public ReadNotes Notes { get; }

        public IReadOnlyList<string> Parts { get; }

        public int CharCount { get; }

        /// <summary>Excel bị cắt: trang tính và dòng cuối đã đọc.</summary>
        public string? LastSheet { get; private set; }

        public int LastRow { get; private set; }

        public static DocumentContent Unreadable(ReadReason reason) => new DocumentContent(ReadStatus.Unreadable, reason, ReadNotes.None, new string[0], 0);

        /// <summary>Kết quả từ chữ đã lấy (cả bộ đọc PDF của TM2 dùng): không có chữ thì "không đọc được".</summary>
        public static DocumentContent FromText(string text, ReadNotes notes, string? lastSheet = null, int lastRow = 0)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return Unreadable(ReadReason.NoText);
            }

            ReadStatus status = (notes & Missing) != 0 ? ReadStatus.Partial : ReadStatus.Full;
            return new DocumentContent(status, ReadReason.None, notes, Split(text, ProjectLimits.PartChars), text.Length)
            {
                LastSheet = lastSheet,
                LastRow = lastRow,
            };
        }

        /// <summary>Chia theo dòng; dòng dài hơn một phần thì cắt, không cắt giữa cặp surrogate. Nối các phần lại đúng bằng chữ gốc.</summary>
        internal static IReadOnlyList<string> Split(string text, int size)
        {
            var parts = new List<string>();
            int start = 0;
            while (text.Length - start > size)
            {
                int newline = text.LastIndexOf('\n', start + size - 1, size);
                int end = newline >= start ? newline + 1 : start + size;
                if (char.IsHighSurrogate(text[end - 1]) && end - 1 > start)
                {
                    end--;
                }

                parts.Add(text.Substring(start, end - start));
                start = end;
            }

            parts.Add(text.Substring(start));
            return parts;
        }
    }

    /// <summary>Điểm cắm bộ đọc PDF (TM2). Nhận byte đã kiểm đường dẫn và cỡ; không nhận đường dẫn.</summary>
    public interface IPdfTextReader
    {
        DocumentContent Read(byte[] content, System.Threading.CancellationToken token);
    }
}
