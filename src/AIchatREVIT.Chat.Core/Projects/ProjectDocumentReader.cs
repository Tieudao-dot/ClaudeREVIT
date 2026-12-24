using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Đọc nội dung một file theo số thứ tự của lần liệt kê. Ngay trước khi mở, kiểm lại đường dẫn (còn trong thư mục dự án,
    /// không thành lối tắt) và cỡ file; chỉ đọc, không ghi gì. Word dùng <see cref="DocxReader"/>, Excel dùng
    /// <see cref="XlsxTableReader"/>, CSV dùng <see cref="DelimitedTableReader"/>.
    /// </summary>
    public sealed class ProjectDocumentReader
    {
        private readonly IPdfTextReader? _pdf;
        private readonly ISuspectTextDetector _suspect;
        private readonly CloudFolders _cloud;
        private readonly ICadTextReader? _cad;

        private readonly IRevitFileHost? _revit;
        private readonly RevitTempCopies _temp;

        public ProjectDocumentReader(IPdfTextReader? pdf = null, ISuspectTextDetector? suspect = null, CloudFolders? cloud = null, ICadTextReader? cad = null,
            IRevitFileHost? revit = null, RevitTempCopies? temp = null)
        {
            _revit = revit;
            _temp = temp ?? RevitTempCopies.ForCurrentUser();
            _pdf = pdf;
            _cad = cad;
            _suspect = suspect ?? new LegacyFontDetector(); // không quên được: chữ nghi sai không bao giờ tới trợ lý
            _cloud = cloud ?? new CloudFolders();
        }

        /// <summary>Bộ đọc của bản add-in đang chạy: PDF và DWG, DXF đọc bằng chương trình phụ cạnh add-in nếu có.</summary>
        public static ProjectDocumentReader ForAddin(CloudFolders? cloud = null, IRevitFileHost? revit = null)
        {
            var reader = new ProjectDocumentReader(PdfHelperReader.ForAddinFolder(), null, cloud, CadHelperReader.ForAddinFolder(), revit);
            if (revit != null)
            {
                System.Threading.Tasks.Task.Run(reader._temp.Sweep); // bản tạm sót từ lần Revit bị tắt ngang
            }

            return reader;
        }

        public bool RevitAvailable => _revit != null;

        public bool PdfAvailable => _pdf != null;

        public bool CadAvailable => _cad != null;

        /// <summary>Cho test: luồng đọc hiểu nội dung đã dừng hẳn.</summary>
        internal Action? ExtractionEnded { get; set; }

        /// <summary>Cách mở file trong thư mục khách; test chen hành động qua đây.</summary>
        internal GuardedFiles Files { get; } = new GuardedFiles();

        /// <summary>Đọc với hạn chờ đã duyệt (<see cref="ProjectLimits.FileTimeout"/>).</summary>
        public DocumentContent Read(ProjectListing listing, int number, CancellationToken token) =>
            Read(listing, number, ProjectLimits.FileTimeout, token);

        /// <param name="listing">Lần liệt kê của thư mục dự án.</param>
        /// <param name="number">Số thứ tự file.</param>
        /// <param name="timeout">Hạn chờ cả lượt: mở, đọc từ đĩa / ổ mạng và đọc hiểu nội dung. Quá hạn thì việc đang chạy bị huỷ.</param>
        /// <param name="token">Huỷ: ném <see cref="OperationCanceledException"/>.</param>
        public DocumentContent Read(ProjectListing listing, int number, TimeSpan timeout, CancellationToken token)
        {
            ProjectFile? file = listing?.File(number);
            if (file == null)
            {
                return DocumentContent.Unreadable(ReadReason.NotFound);
            }

            if (!file.CanRead)
            {
                return DocumentContent.Unreadable(file.Unreadable);
            }

            if (file.Kind == ProjectFileKind.Pdf && _pdf == null)
            {
                return DocumentContent.Unreadable(ReadReason.PdfNotAvailable);
            }

            if (file.Kind == ProjectFileKind.Cad && _cad == null)
            {
                return DocumentContent.Unreadable(ReadReason.CadNotAvailable);
            }

            if (file.Kind == ProjectFileKind.Revit)
            {
                return ReadRevit(listing!, file, token);
            }

            var watch = Stopwatch.StartNew();
            byte[] bytes;
            try
            {
                (ReadReason reason, byte[]? content) = FolderAccess.Run(cancel => Open(listing!.Root, file, cancel), timeout, token);
                if (content == null)
                {
                    return DocumentContent.Unreadable(reason);
                }

                bytes = content;
            }
            catch (TimeoutException)
            {
                return DocumentContent.Unreadable(ReadReason.TimedOut);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return DocumentContent.Unreadable(ReadReason.CannotOpen);
            }

            TimeSpan left = timeout - watch.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                return DocumentContent.Unreadable(ReadReason.TimedOut);
            }

            try
            {
                return FolderAccess.Run(
                    cancel =>
                    {
                        try
                        {
                            DocumentContent result = Extract(file, bytes, cancel);
                            DocumentContent text = result.Status != ReadStatus.Unreadable && IsSuspect(file.Kind, bytes, string.Concat(result.Parts), cancel)
                                ? DocumentContent.Unreadable(ReadReason.SuspectFont)
                                : result;
                            return WithComments(result, text, cancel);
                        }
                        finally
                        {
                            ExtractionEnded?.Invoke();
                        }
                    },
                    left,
                    token);
            }
            catch (TimeoutException)
            {
                return DocumentContent.Unreadable(ReadReason.TimedOut);
            }
        }

        /// <summary>Góp ý trên PDF: xét font cũ riêng từng mục, nên trang font cũ vẫn cho đọc góp ý gõ bằng Unicode.</summary>
        private DocumentContent WithComments(DocumentContent source, DocumentContent pages, CancellationToken token)
        {
            if (source.Markups.Count == 0 && !source.CommentsTruncated)
            {
                return pages;
            }

            List<PdfComment> comments = PdfComments.Build(source.Markups, token);
            int withheld = PdfComments.Withhold(comments, _suspect, token);
            return DocumentContent.WithComments(pages, source, comments, comments.Count > 0 ? PdfComments.Render(comments) : string.Empty, withheld);
        }

        private bool IsSuspect(ProjectFileKind kind, byte[] bytes, string text, CancellationToken token)
        {
            if (_suspect is ILegacyFontAwareDetector aware && (kind == ProjectFileKind.Word || kind == ProjectFileKind.Excel))
            {
                return aware.IsSuspect(text, LegacyFontNames.Declared(bytes, token), token);
            }

            return _suspect.IsSuspect(text, token);
        }

        private DocumentContent Extract(ProjectFile file, byte[] bytes, CancellationToken token)
        {
            switch (file.Kind)
            {
                case ProjectFileKind.Word:
                    return Word(bytes, token);
                case ProjectFileKind.Excel:
                    return Excel(bytes, token);
                case ProjectFileKind.Csv:
                    return Text(bytes, Path.GetExtension(file.RelativePath).ToLowerInvariant(), token);
                case ProjectFileKind.Text:
                    return Text(bytes, null, token);
                case ProjectFileKind.Pdf:
                    return _pdf!.Read(bytes, token);
                case ProjectFileKind.Cad:
                    return _cad!.Read(bytes, _suspect, token);
                default:
                    return DocumentContent.Unreadable(ReadReason.UnsupportedType);
            }
        }

        private (ReadReason, byte[]?) Open(string root, ProjectFile file, CancellationToken token)
        {
            (ReadReason reason, byte[]? bytes) = OpenGuarded(
                root,
                file,
                stream => TextDecoding.ReadUpTo(stream, ProjectScanner.MaxBytes(file.Kind)),
                token);
            return reason != ReadReason.None ? (reason, null) : bytes == null ? (ReadReason.TooLarge, null) : (ReadReason.None, bytes);
        }

        /// <summary>
        /// Các bước kiểm của mọi lần mở file trong thư mục khách: không đám mây, không lối tắt, trong thư mục dự án (kiểm cả vị
        /// trí thật của file đang mở). <paramref name="use"/> có thể chạy lại khi file đang được thay.
        /// </summary>
        private (ReadReason, T) OpenGuarded<T>(string root, ProjectFile file, Func<FileStream, T> use, CancellationToken token)
        {
            CloudFolders cloud = _cloud;
            string path = Path.GetFullPath(Path.Combine(root, file.RelativePath));
            if (cloud.IsCloud(path))
            {
                return (ReadReason.CloudSynced, default!);
            }

            var top = new DirectoryInfo(root);
            if (!top.Exists)
            {
                return (ReadReason.CannotOpen, default!);
            }

            // Lối tắt ở thư mục cha có thể đã đổi đích từ lúc liệt kê: xét lại vị trí thật.
            CloudFolders.Place place = cloud.Locate(root, file.RelativePath, out _);
            if (place != CloudFolders.Place.Ok)
            {
                return (place == CloudFolders.Place.Cloud ? ReadReason.CloudSynced : ReadReason.CannotOpen, default!);
            }

            if (!SafePaths.IsInside(root, path))
            {
                return (ReadReason.Unsafe, default!);
            }

            // Word, Excel... lưu bằng cách thay file: vắng hay bị giữ một khoảnh khắc thì thử lại cả vòng kiểm → mở → kiểm lại.
            try
            {
                return Files.Read<(ReadReason, T)>(root, path, stream => (ReadReason.None, use(stream)), token);
            }
            catch (UnsafePathException)
            {
                return (ReadReason.Unsafe, default!);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return (ReadReason.NotFound, default!);
            }
        }

        // ---------------- file Revit ----------------

        /// <summary>
        /// Xem nhanh một file Revit (đời lưu, nhóm làm việc), không mở bằng Revit. File đời mới hơn Revit đang chạy thì đánh dấu
        /// không đọc được. Gọi nhiều lần được; không đọc được đầu file thì "chưa rõ".
        /// </summary>
        public void QuickLook(ProjectListing listing, ProjectFile file, CancellationToken token)
        {
            if (file.Kind != ProjectFileKind.Revit || !file.CanRead || file.Revit != null)
            {
                return;
            }

            RevitFileHeader header = RevitFileHeader.Unknown;
            try
            {
                (ReadReason reason, RevitFileHeader? read) = FolderAccess.Run(
                    cancel => OpenGuarded(listing.Root, file, stream => RevitFileHeader.Read(stream, cancel), cancel), ToolLimits.RevitHeaderTimeout, token);
                if (reason == ReadReason.None)
                {
                    header = read!;
                }
            }
            catch (TimeoutException)
            {
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
            }

            file.Revit = header;
            if (_revit != null && _revit.RunningYear > 0 && header.Year > _revit.RunningYear)
            {
                file.Unreadable = ReadReason.NewerRevit;
            }
        }

        /// <summary>
        /// Chép sang thư mục tạm của add-in (file gốc chỉ mở để đọc), rồi nhờ Revit mở ngầm bản tạm trên luồng chính. Bản tạm do
        /// việc trên luồng chính xoá; chỉ xoá ở đây khi việc chưa bao giờ bắt đầu.
        /// </summary>
        private DocumentContent ReadRevit(ProjectListing listing, ProjectFile file, CancellationToken token)
        {
            if (_revit == null)
            {
                return DocumentContent.Unreadable(ReadReason.RevitNotAvailable);
            }

            QuickLook(listing, file, token);
            if (!file.CanRead)
            {
                return DocumentContent.Unreadable(file.Unreadable, file.Revit?.Year ?? 0);
            }

            RevitTempCopies.Copy? copy = null;
            RevitReadRequest? request = null;
            bool running = false; // Revit đã nhận việc: bản tạm thuộc về việc đó, không xoá ở đây
            try
            {
                if (!_temp.HasRoom(file.Size))
                {
                    return DocumentContent.Unreadable(ReadReason.NoDiskSpace);
                }

                copy = _temp.Create(Path.GetFileName(file.RelativePath));
                RevitTempCopies.Copy target = copy;
                long limit = ProjectScanner.MaxBytes(file.Kind, file.RelativePath);
                (ReadReason reason, bool _) = FolderAccess.Run(
                    cancel => OpenGuarded(
                        listing.Root,
                        file,
                        stream =>
                        {
                            target.Write(stream, limit, cancel);
                            return true;
                        },
                        cancel),
                    ToolLimits.RevitCopyTimeout,
                    token);
                if (reason != ReadReason.None)
                {
                    return DocumentContent.Unreadable(reason);
                }

                token.ThrowIfCancellationRequested();
                request = new RevitReadRequest(copy.FilePath, Path.GetFullPath(Path.Combine(listing.Root, file.RelativePath)), copy.Remove);
                RevitReadOutcome outcome = _revit.ReadAsync(request, token).GetAwaiter().GetResult();
                return RevitSummary.Build(outcome, _suspect, token);
            }
            catch (RevitTempCopies.TooLargeException)
            {
                return DocumentContent.Unreadable(ReadReason.TooLarge);
            }
            catch (TimeoutException)
            {
                return DocumentContent.Unreadable(ReadReason.TimedOut);
            }
            catch (RevitBusyException)
            {
                return DocumentContent.Unreadable(ReadReason.RevitBusy);
            }
            catch (OutcomeUnknownException)
            {
                running = true;
                token.ThrowIfCancellationRequested();
                return DocumentContent.Unreadable(ReadReason.RevitStillOpening);
            }
            catch (ToolException)
            {
                return DocumentContent.Unreadable(ReadReason.RevitOpenFailed);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return DocumentContent.Unreadable(IsDiskFull(ex) ? ReadReason.NoDiskSpace : ReadReason.CannotOpen);
            }
            finally
            {
                if (request == null || (!running && !request.Started))
                {
                    copy?.Remove();
                }
            }
        }

        private static bool IsDiskFull(Exception ex) => (ex.HResult & 0xFFFF) == 112 || (ex.HResult & 0xFFFF) == 39 || ex.HResult == 28;

        /// <summary>File Office có mật khẩu (hay .doc / .xls đổi đuôi) là file OLE, không phải zip.</summary>
        private static bool IsOle(byte[] bytes) => bytes.Length >= 4 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0;

        private static DocumentContent Word(byte[] bytes, CancellationToken token)
        {
            if (IsOle(bytes))
            {
                return DocumentContent.Unreadable(ReadReason.Protected);
            }

            try
            {
                DocxReadResult result = DocxReader.ReadDocument(bytes, token);
                ReadNotes notes = ReadNotes.None;
                if (result.Warnings.Contains(SkillErrors.WarningDocxMacro))
                {
                    notes |= ReadNotes.Macro;
                }

                if (result.Warnings.Contains(SkillErrors.WarningDocxTrackedChanges))
                {
                    notes |= ReadNotes.TrackedChanges;
                }

                if (result.Warnings.Contains(SkillErrors.WarningDocxDropped))
                {
                    notes |= ReadNotes.ContentDropped;
                }

                var text = new StringBuilder(result.Markdown);
                DocxPartKind? last = null;
                foreach (DocxExtraPart part in result.Extras)
                {
                    if (text.Length > 0 && text[text.Length - 1] != '\n')
                    {
                        text.Append('\n');
                    }

                    if (part.Kind != last)
                    {
                        text.Append("\n## ").Append(ProjectTexts.WordPart(part.Kind)).Append('\n');
                        last = part.Kind;
                    }

                    text.Append('\n').Append(part.Markdown);
                }

                DocumentContent content = DocumentContent.FromText(text.ToString(), notes);
                content.ExtraParts = result.Extras.Select(p => p.Kind).Distinct().ToList();
                return content;
            }
            catch (SkillException ex)
            {
                return DocumentContent.Unreadable(ex.Message == SkillErrors.DocxNoText ? ReadReason.NoText
                    : ex.Message == SkillErrors.DocxTooLarge || ex.Message == SkillErrors.DocxTooBigUnpacked ? ReadReason.TooLarge
                    : ReadReason.Damaged);
            }
        }

        private static DocumentContent Excel(byte[] bytes, CancellationToken token)
        {
            if (IsOle(bytes))
            {
                return DocumentContent.Unreadable(ReadReason.Protected);
            }

            var text = new StringBuilder();
            string? sheet = null;
            int lastRow = 0;
            bool cut = false;
            var hidden = new List<string>();
            try
            {
                XlsxWorkbookResult book = XlsxTableReader.ReadWorkbook(
                    bytes,
                    (name, isHidden, number, cells) =>
                    {
                        var line = new StringBuilder();
                        line.Append(number).Append(':');
                        int column = 0;
                        foreach (KeyValuePair<int, string> cell in cells)
                        {
                            // Giữ vị trí cột: mỗi cột trống là một dấu "|".
                            token.ThrowIfCancellationRequested();
                            for (; column < cell.Key; column++)
                            {
                                line.Append(" |");
                            }

                            line.Append(' ').Append(TableBuilder.Clean(cell.Value).Replace("|", "\\|")).Append(" |");
                            column++;
                            if ((long)text.Length + line.Length > ProjectLimits.MaxExtractedChars)
                            {
                                break; // một dòng cũng có thể quá lớn: dừng trước khi ghép hết
                            }
                        }

                        string heading = sheet == name ? string.Empty : "## " + (isHidden ? ProjectTexts.HiddenSheet(name) : name) + "\n";
                        if ((long)text.Length + heading.Length + line.Length + 1 > ProjectLimits.MaxExtractedChars)
                        {
                            cut = true;
                            return false;
                        }

                        if (isHidden && heading.Length > 0)
                        {
                            hidden.Add(name);
                        }

                        text.Append(heading).Append(line).Append('\n');
                        sheet = name;
                        lastRow = number;
                        return true;
                    },
                    token);

                ReadNotes notes = (book.HasMacro ? ReadNotes.Macro : 0)
                    | (book.HasExternalLinks ? ReadNotes.ExternalLinks : 0)
                    | (book.HasHiddenSheet ? ReadNotes.HiddenSheet : 0)
                    | (book.Dates ? ReadNotes.DatesAsNumbers : 0)
                    | (book.Merged ? ReadNotes.MergedCells : 0)
                    | (book.MissingValue ? ReadNotes.FormulaWithoutValue : 0)
                    | (book.CellsCut ? ReadNotes.CellsCut : 0)
                    | (cut ? ReadNotes.CutShort : 0);
                DocumentContent content = DocumentContent.FromText(text.ToString(), notes, cut ? sheet : null, cut ? lastRow : 0);
                content.HiddenSheets = hidden;
                return content;
            }
            catch (TableException ex)
            {
                // Giải nén quá ngân sách là file quá lớn, không phải file hỏng.
                return DocumentContent.Unreadable(ex.Message == ChatTexts.TableXlsxTooBigUnpacked ? ReadReason.TooLarge : ReadReason.Damaged);
            }
        }

        /// <summary><paramref name="table"/>: ".csv" / ".tsv" thì tách ô; null là chữ thường, giữ nguyên.</summary>
        private static DocumentContent Text(byte[] bytes, string? table, CancellationToken token)
        {
            string? text = TextDecoding.Decode(bytes);
            bool utf16 = bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF));
            if (!utf16 && Array.IndexOf(bytes, (byte)0) >= 0)
            {
                return DocumentContent.Unreadable(ReadReason.NotText);
            }

            if (text == null)
            {
                return DocumentContent.Unreadable(ReadReason.NotUnicode);
            }

            if (table == null)
            {
                return DocumentContent.FromText(ProjectRuleStore.Normalize(text), ReadNotes.None);
            }

            char delimiter = table == ".tsv" ? '\t' : DelimitedTableReader.Guess(text, token);
            var output = new StringBuilder();
            foreach (List<string> record in DelimitedTableReader.Records(text, delimiter, token))
            {
                if (record.All(c => c.Trim().Length == 0))
                {
                    continue;
                }

                output.Append(string.Join(" | ", record.Select(c =>
                {
                    token.ThrowIfCancellationRequested();
                    return TableBuilder.Clean(c).Replace("|", "\\|");
                }))).Append('\n');
            }

            return DocumentContent.FromText(output.ToString(), ReadNotes.None);
        }
    }
}
