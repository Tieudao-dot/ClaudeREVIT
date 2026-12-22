using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;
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
        private const string WordNs = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

        private readonly IPdfTextReader? _pdf;

        public ProjectDocumentReader(IPdfTextReader? pdf = null)
        {
            _pdf = pdf;
        }

        public bool PdfAvailable => _pdf != null;

        /// <param name="listing">Lần liệt kê của thư mục dự án.</param>
        /// <param name="number">Số thứ tự file.</param>
        /// <param name="timeout">Hạn chờ mở và đọc file từ đĩa / ổ mạng.</param>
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

            byte[] bytes;
            try
            {
                (ReadReason reason, byte[]? content) = FolderAccess.Run(_ => Open(listing!.Root, file), timeout, token);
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

            token.ThrowIfCancellationRequested();
            switch (file.Kind)
            {
                case ProjectFileKind.Word:
                    return Word(bytes);
                case ProjectFileKind.Excel:
                    return Excel(bytes, token);
                case ProjectFileKind.Csv:
                    return Text(bytes, Path.GetExtension(file.RelativePath).ToLowerInvariant(), token);
                case ProjectFileKind.Text:
                    return Text(bytes, null, token);
                case ProjectFileKind.Pdf:
                    return _pdf!.Read(bytes, token);
                default:
                    return DocumentContent.Unreadable(ReadReason.UnsupportedType);
            }
        }

        private static (ReadReason, byte[]?) Open(string root, ProjectFile file)
        {
            string path = Path.GetFullPath(Path.Combine(root, file.RelativePath));
            var top = new DirectoryInfo(root);
            if (!top.Exists)
            {
                return (ReadReason.CannotOpen, null);
            }

            if (!SafePaths.IsInside(root, path) || SafePaths.PassesThroughLink(root, path))
            {
                return (ReadReason.Unsafe, null);
            }

            if (!System.IO.File.Exists(path))
            {
                return (ReadReason.NotFound, null);
            }

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                // Kiểm lại sau khi mở: đường dẫn đổi thành lối tắt giữa lúc kiểm và lúc mở thì bỏ, chưa đọc byte nào.
                if (SafePaths.PassesThroughLink(root, path))
                {
                    return (ReadReason.Unsafe, null);
                }

                byte[]? bytes = TextDecoding.ReadUpTo(stream, ProjectScanner.MaxBytes(file.Kind));
                return bytes == null ? (ReadReason.TooLarge, null) : (ReadReason.None, bytes);
            }
        }

        /// <summary>File Office có mật khẩu (hay .doc / .xls đổi đuôi) là file OLE, không phải zip.</summary>
        private static bool IsOle(byte[] bytes) => bytes.Length >= 4 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0;

        private static DocumentContent Word(byte[] bytes)
        {
            if (IsOle(bytes))
            {
                return DocumentContent.Unreadable(ReadReason.Protected);
            }

            try
            {
                DocxReadResult result = DocxReader.Read(bytes);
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

                if (HasHeaderText(bytes))
                {
                    notes |= ReadNotes.HeadersNotRead;
                }

                return DocumentContent.FromText(result.Markdown, notes);
            }
            catch (SkillException ex)
            {
                return DocumentContent.Unreadable(ex.Message == SkillErrors.DocxNoText ? ReadReason.NoText
                    : ex.Message == SkillErrors.DocxTooLarge ? ReadReason.TooLarge
                    : ReadReason.Damaged);
            }
        }

        /// <summary>Đầu trang, chân trang, chú thích cuối có chữ không (<see cref="DocxReader"/> chỉ đọc thân bài).</summary>
        private static bool HasHeaderText(byte[] bytes)
        {
            long budget = SkillLimits.MaxDocxUncompressedBytes;
            try
            {
                using (var zip = new ZipArchive(new MemoryStream(bytes, false), ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = entry.FullName.Replace('\\', '/').ToLowerInvariant();
                        if (!name.StartsWith("word/header", StringComparison.Ordinal) && !name.StartsWith("word/footer", StringComparison.Ordinal)
                            && name != "word/footnotes.xml" && name != "word/endnotes.xml")
                        {
                            continue;
                        }

                        byte[] part;
                        using (Stream stream = entry.Open())
                        using (var memory = new MemoryStream())
                        {
                            var buffer = new byte[81920];
                            int read;
                            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if ((budget -= read) < 0)
                                {
                                    return true;
                                }

                                memory.Write(buffer, 0, read);
                            }

                            part = memory.ToArray();
                        }

                        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                        using (XmlReader reader = XmlReader.Create(new MemoryStream(part, false), settings))
                        {
                            while (reader.Read())
                            {
                                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "t" && reader.NamespaceURI == WordNs && !reader.IsEmptyElement)
                                {
                                    reader.Read();
                                    if (reader.NodeType == XmlNodeType.Text && reader.Value.Trim().Length > 0)
                                    {
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }

                return false;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException || ex is IOException || ex is NotSupportedException)
            {
                return true; // không kiểm được thì không nói là đã đọc hết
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
            try
            {
                XlsxWorkbookResult book = XlsxTableReader.ReadWorkbook(
                    bytes,
                    (name, number, cells) =>
                    {
                        var line = new StringBuilder();
                        line.Append(number).Append(':');
                        int column = 0;
                        foreach (KeyValuePair<int, string> cell in cells)
                        {
                            // Giữ vị trí cột: mỗi cột trống là một dấu "|".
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

                        string heading = sheet == name ? string.Empty : "## " + name + "\n";
                        if ((long)text.Length + heading.Length + line.Length + 1 > ProjectLimits.MaxExtractedChars)
                        {
                            cut = true;
                            return false;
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
                return DocumentContent.FromText(text.ToString(), notes, cut ? sheet : null, cut ? lastRow : 0);
            }
            catch (TableException)
            {
                return DocumentContent.Unreadable(ReadReason.Damaged);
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

            char delimiter = table == ".tsv" ? '\t' : DelimitedTableReader.Guess(text);
            var output = new StringBuilder();
            foreach (List<string> record in DelimitedTableReader.Records(text, delimiter))
            {
                token.ThrowIfCancellationRequested();
                if (record.All(c => c.Trim().Length == 0))
                {
                    continue;
                }

                output.Append(string.Join(" | ", record.Select(c => TableBuilder.Clean(c).Replace("|", "\\|")))).Append('\n');
            }

            return DocumentContent.FromText(output.ToString(), ReadNotes.None);
        }
    }
}
