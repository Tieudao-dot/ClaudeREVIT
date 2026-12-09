using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using AIchatREVIT.Skills.Docx;

namespace AIchatREVIT.Skills
{
    public enum SkillExportFormat
    {
        /// <summary>Một file .md (nội dung SKILL.md).</summary>
        Markdown,

        /// <summary>Thư mục &lt;tên&gt;\SKILL.md (dạng skill của Claude).</summary>
        Folder,

        /// <summary>File nén .zip chứa &lt;tên&gt;/SKILL.md.</summary>
        Zip,

        /// <summary>File Word .docx (bản chuyển đổi).</summary>
        Docx,

        /// <summary>File PDF chỉ đọc (bản chuyển đổi).</summary>
        Pdf,
    }

    /// <summary>Dựng PDF của một skill (bản WPF ở AIchatREVIT.Chat; chỉ chạy được trên Windows có máy in "Microsoft Print to PDF").</summary>
    public interface ISkillPdfRenderer
    {
        /// <summary>Máy này dựng PDF được không; không được thì <paramref name="reason"/> là lời giải thích tiếng Việt.</summary>
        bool IsAvailable(out string reason);

        /// <summary>Ghi PDF của skill ra <paramref name="pdfPath"/> (file do add-in đặt tên trong thư mục tạm). Lỗi thì ném <see cref="SkillException"/>.</summary>
        void Render(SkillDocument document, string pdfPath);
    }

    /// <summary>Xuất skill ra file người dùng chọn. Ghi qua <see cref="SkillFileStore"/> (không ghi vào thư mục của add-in).</summary>
    public static class SkillExporter
    {
        public static string ExtensionOf(SkillExportFormat format)
        {
            switch (format)
            {
                case SkillExportFormat.Markdown:
                    return ".md";
                case SkillExportFormat.Zip:
                    return ".zip";
                case SkillExportFormat.Docx:
                    return ".docx";
                case SkillExportFormat.Pdf:
                    return ".pdf";
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// Xuất. <paramref name="path"/>: file đích (định dạng Folder: thư mục cha, add-in tạo thư mục con mang tên skill).
        /// Trả đường dẫn đã ghi.
        /// </summary>
        public static string Export(SkillDocument document, SkillExportFormat format, string path, SkillFileStore store, ISkillPdfRenderer? pdf)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            switch (format)
            {
                case SkillExportFormat.Markdown:
                    store.WriteExport(path, new UTF8Encoding(false).GetBytes(document.ToMarkdown()));
                    return path;
                case SkillExportFormat.Folder:
                    return store.WriteExportFolder(Path.Combine(path, document.Name), document.ToMarkdown());
                case SkillExportFormat.Zip:
                    store.WriteExport(path, Zip(document));
                    return path;
                case SkillExportFormat.Docx:
                    store.WriteExport(path, DocxWriter.Write(document.ToMarkdown()));
                    return path;
                case SkillExportFormat.Pdf:
                    if (pdf == null || !pdf.IsAvailable(out _))
                    {
                        throw new SkillException(SkillErrors.WriteFailed("máy này chưa tạo được PDF."));
                    }

                    // Dựng PDF trong thư mục tạm của add-in rồi chép ra nơi người dùng chọn.
                    string temporary = store.WriteTemp(store.NewTempFolder(document.Name), document.Name + ".pdf", Array.Empty<byte>());
                    pdf.Render(document, temporary);
                    store.WriteExport(path, SkillFileStore.ReadBytes(temporary, long.MaxValue));
                    return path;
                default:
                    throw new ArgumentOutOfRangeException(nameof(format));
            }
        }

        /// <summary>File nén chứa đúng một mục &lt;tên&gt;/SKILL.md.</summary>
        public static byte[] Zip(SkillDocument document)
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    ZipArchiveEntry entry = zip.CreateEntry(document.Name + "/" + SkillLocations.SkillFileName, CompressionLevel.Optimal);
                    byte[] bytes = new UTF8Encoding(false).GetBytes(document.ToMarkdown());
                    using (Stream output = entry.Open())
                    {
                        output.Write(bytes, 0, bytes.Length);
                    }
                }

                return stream.ToArray();
            }
        }
    }
}
