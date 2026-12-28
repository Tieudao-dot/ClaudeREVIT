using System;
using System.Collections.Generic;
using System.Linq;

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

        /// <summary>Chữ nghi sai do font cũ (<see cref="ISuspectTextDetector"/>; bộ nhận làm ở TM2).</summary>
        SuspectFont,

        /// <summary>File của OneDrive / ổ đồng bộ đám mây.</summary>
        CloudSynced,

        /// <summary>Thiếu chương trình đọc DWG, DXF.</summary>
        CadNotAvailable,

        /// <summary>DWG đời quá cũ (trước R13).</summary>
        CadUnsupportedVersion,

        /// <summary>Không có phần mở file Revit (chạy ngoài Revit).</summary>
        RevitNotAvailable,

        /// <summary>File lưu bằng Revit đời mới hơn Revit đang chạy (<see cref="DocumentContent.RevitYear"/>).</summary>
        NewerRevit,

        /// <summary>Revit không mở được file.</summary>
        RevitOpenFailed,

        /// <summary>Revit đang bận, chưa mở gì.</summary>
        RevitBusy,

        /// <summary>Mở quá lâu: thôi chờ, Revit vẫn mở tiếp rồi tự đóng.</summary>
        RevitStillOpening,

        /// <summary>Không đủ chỗ đĩa cho bản sao tạm.</summary>
        NoDiskSpace,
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

        /// <summary>PDF: có trang chỉ có ảnh (<see cref="DocumentContent.ImageOnlyPages"/>).</summary>
        ImageOnlyPages = 1 << 15,

        /// <summary>PDF: có trang lỗi (<see cref="DocumentContent.FailedPages"/>).</summary>
        FailedPages = 1 << 16,

        /// <summary>
        /// PDF: có trang không lấy được chữ nào và cũng không có ảnh (<see cref="DocumentContent.EmptyPages"/>): trang trắng, hoặc
        /// bản vẽ mà chữ đã thành nét (chủ dự án chốt 22/12/2026: báo đọc một phần).
        /// </summary>
        EmptyPages = 1 << 17,

        /// <summary>DWG, DXF: có đoạn chữ font cũ không đưa ra (<see cref="DocumentContent.WithheldTexts"/>).</summary>
        CadLegacyText = 1 << 18,

        /// <summary>DWG, DXF: có đối tượng riêng (Civil 3D, AutoCAD MEP, proxy) không đọc được.</summary>
        CadUnsupportedObjects = 1 << 19,

        /// <summary>DWG, DXF: bộ đọc gặp lỗi ở một số đối tượng, hoặc dừng giữa chừng.</summary>
        CadReadErrors = 1 << 20,

        /// <summary>Revit: có phần không đọc được (mục lỗi, hộp thoại lúc mở, không bỏ nạp được liên kết).</summary>
        RevitPartial = 1 << 21,

        /// <summary>Revit: mở với workset đóng.</summary>
        RevitWorksetsClosed = 1 << 22,

        /// <summary>Revit: không đóng được bản mở ngầm.</summary>
        RevitCloseFailed = 1 << 23,

        /// <summary>Revit: file này cũng đang mở trong Revit; đọc bản đã lưu.</summary>
        RevitFileOpen = 1 << 24,

        /// <summary>PDF: có góp ý (ghi chú, đánh dấu); phần đầu nội dung là danh sách góp ý.</summary>
        PdfComments = 1 << 25,

        /// <summary>PDF: chưa lấy được hết góp ý (quá trần, quá giờ, mục hỏng).</summary>
        PdfCommentsIncomplete = 1 << 26,

        /// <summary>PDF: chữ của trang không đưa ra (font cũ), chỉ có góp ý.</summary>
        PdfPageTextWithheld = 1 << 27,

        /// <summary>Word: hình, hộp chữ, công thức, chú thích… không lấy được.</summary>
        ContentDropped = 1 << 12,

        /// <summary>Quá dài: chỉ đọc tới <see cref="DocumentContent.LastSheet"/> dòng <see cref="DocumentContent.LastRow"/>.</summary>
        CutShort = 1 << 14,
    }

    /// <summary>Nội dung đọc được của một file, chia phần.</summary>
    public sealed class DocumentContent
    {
        private const ReadNotes Missing = ReadNotes.FormulaWithoutValue | ReadNotes.CellsCut | ReadNotes.ContentDropped | ReadNotes.CutShort
            | ReadNotes.ImageOnlyPages | ReadNotes.FailedPages | ReadNotes.EmptyPages | ReadNotes.CadLegacyText | ReadNotes.CadUnsupportedObjects
            | ReadNotes.CadReadErrors | ReadNotes.RevitPartial | ReadNotes.PdfCommentsIncomplete | ReadNotes.PdfPageTextWithheld;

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

        /// <summary>Excel: tên các trang ẩn đã đọc (tiêu đề trang trong nội dung cũng ghi rõ).</summary>
        public IReadOnlyList<string> HiddenSheets { get; internal set; } = new string[0];

        /// <summary>Word: phần ngoài thân bài đã đọc.</summary>
        public IReadOnlyList<AIchatREVIT.Skills.Docx.DocxPartKind> ExtraParts { get; internal set; } = new AIchatREVIT.Skills.Docx.DocxPartKind[0];

        /// <summary>DWG, DXF: số đoạn chữ font cũ đã giữ lại.</summary>
        public int WithheldTexts { get; internal set; }

        /// <summary>PDF: tổng số trang (0 nếu không mở được).</summary>
        public int PageCount { get; internal set; }

        /// <summary>PDF: số của các trang chỉ có ảnh (không lấy được chữ).</summary>
        public IReadOnlyList<int> ImageOnlyPages { get; internal set; } = new int[0];

        /// <summary>PDF: số của các trang đọc lỗi.</summary>
        public IReadOnlyList<int> FailedPages { get; internal set; } = new int[0];

        /// <summary>PDF: số của các trang không có chữ và không có ảnh (trang trắng, hoặc bản vẽ chỉ có nét).</summary>
        public IReadOnlyList<int> EmptyPages { get; internal set; } = new int[0];

        /// <summary>PDF quá nhiều chữ (<see cref="ReadNotes.CutShort"/>): trang cuối đã đọc.</summary>
        public int LastPage { get; internal set; }

        /// <summary>PDF: góp ý đã gom (trả lời nằm trong <see cref="PdfComment.Replies"/>). Trống nếu file không có.</summary>
        public IReadOnlyList<PdfComment> Comments { get; private set; } = new PdfComment[0];

        /// <summary>Số phần đầu của <see cref="Parts"/> là danh sách góp ý (0 nếu không có góp ý).</summary>
        public int CommentPartCount { get; private set; }

        /// <summary>PDF: số lời góp ý bị giữ lại vì font cũ.</summary>
        public int WithheldComments { get; private set; }

        /// <summary>PDF: bản ghi thô từ chương trình đọc, chưa gom.</summary>
        internal IReadOnlyList<PdfMarkup> Markups { get; set; } = new PdfMarkup[0];

        internal bool CommentsTruncated { get; set; }

        /// <summary>PDF: có trang dùng font cũ.</summary>
        internal bool LegacyPages { get; set; }

        /// <summary>
        /// Ghép danh sách góp ý vào trước chữ của trang. <paramref name="pages"/> là kết quả của phần chữ: đọc được thì giữ
        /// nguyên các phần chữ; không đọc được (font cũ, chỉ có ảnh) thì chỉ còn góp ý. <paramref name="source"/> là kết quả đầu
        /// tiên của chương trình đọc (số trang, góp ý bị cắt).
        /// </summary>
        internal static DocumentContent WithComments(DocumentContent pages, DocumentContent source, IReadOnlyList<PdfComment> comments, string section, int withheld)
        {
            ReadNotes notes = comments.Count > 0 ? ReadNotes.PdfComments : ReadNotes.None;
            notes |= source.CommentsTruncated || withheld > 0 ? ReadNotes.PdfCommentsIncomplete : ReadNotes.None;
            IReadOnlyList<string> first = comments.Count > 0 ? Split(section, ProjectLimits.PartChars) : new string[0];
            DocumentContent result;
            if (pages.Status != ReadStatus.Unreadable)
            {
                notes |= pages.Notes;
                result = new DocumentContent((notes & Missing) != 0 ? ReadStatus.Partial : ReadStatus.Full, ReadReason.None, notes,
                    first.Concat(pages.Parts).ToList(), section.Length + pages.CharCount);
            }
            else if (first.Count == 0)
            {
                return pages;
            }
            else
            {
                notes |= ReadNotes.CheckOriginal | (source.LegacyPages || pages.Reason == ReadReason.SuspectFont ? ReadNotes.PdfPageTextWithheld : ReadNotes.None)
                    | (source.ImageOnlyPages.Count > 0 ? ReadNotes.ImageOnlyPages : ReadNotes.None)
                    | (source.FailedPages.Count > 0 ? ReadNotes.FailedPages : ReadNotes.None)
                    | (source.EmptyPages.Count > 0 ? ReadNotes.EmptyPages : ReadNotes.None);
                result = new DocumentContent((notes & Missing) != 0 ? ReadStatus.Partial : ReadStatus.Full, ReadReason.None, notes, first, section.Length);
            }

            result.PageCount = source.PageCount;
            result.ImageOnlyPages = source.ImageOnlyPages;
            result.EmptyPages = source.EmptyPages;
            result.FailedPages = source.FailedPages;
            result.LastPage = source.LastPage;
            result.Comments = comments;
            result.CommentPartCount = first.Count;
            result.WithheldComments = withheld;
            return result;
        }

        public static DocumentContent Unreadable(ReadReason reason) => new DocumentContent(ReadStatus.Unreadable, reason, ReadNotes.None, new string[0], 0);

        /// <summary>Như <see cref="Unreadable(ReadReason)"/>, kèm đời Revit đã lưu file.</summary>
        public static DocumentContent Unreadable(ReadReason reason, int revitYear)
        {
            DocumentContent content = Unreadable(reason);
            content.RevitYear = revitYear;
            return content;
        }

        /// <summary>Đời Revit đã lưu file (khi <see cref="Reason"/> là <see cref="ReadReason.NewerRevit"/>).</summary>
        public int RevitYear { get; private set; }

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

    /// <summary>Điểm cắm kiểm chữ nghi sai do font cũ (TCVN3, VNI), áp cho mọi loại file. Bộ nhận làm ở TM2.</summary>
    public interface ISuspectTextDetector
    {
        bool IsSuspect(string text, System.Threading.CancellationToken token);
    }

    /// <summary>Điểm cắm bộ đọc PDF (TM2). Nhận byte đã kiểm đường dẫn và cỡ; không nhận đường dẫn.</summary>
    public interface IPdfTextReader
    {
        DocumentContent Read(byte[] content, System.Threading.CancellationToken token);
    }
}
