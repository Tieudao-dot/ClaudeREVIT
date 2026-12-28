using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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

        /// <summary>
        /// Ghi PDF của skill ra <paramref name="pdfPath"/> (file do add-in đặt tên trong thư mục tạm), <b>không</b> chạy trên luồng
        /// gọi: luồng giao diện của Revit không bao giờ phải chờ máy in (bước gộp giai đoạn 4, 5, 6 sửa lỗi 16 của bước test giai
        /// đoạn 5). Task xong khi file đã ghi. Lỗi: <see cref="SkillException"/>. Huỷ (<paramref name="cancellation"/>) hay quá
        /// <see cref="SkillLimits.PdfRenderTimeout"/>: lệnh in bị huỷ ở máy in; huỷ thì ném <see cref="OperationCanceledException"/>,
        /// quá hạn thì ném <see cref="SkillException"/>.
        /// </summary>
        Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation);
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

                    // PDF không xuất đồng bộ: tạo PDF có thể chờ máy in lâu, phải đi qua ExportPdfAsync để không chặn luồng gọi.
                    throw new InvalidOperationException("PDF: dùng SkillExporter.ExportPdfAsync.");
                default:
                    throw new ArgumentOutOfRangeException(nameof(format));
            }
        }

        /// <summary>
        /// Xuất PDF: dựng trong thư mục tạm của add-in (ngoài luồng gọi, xem <see cref="ISkillPdfRenderer.RenderAsync"/>) rồi chép ra
        /// nơi người dùng chọn. Huỷ hay lỗi thì không ghi gì ra nơi đó, thư mục tạm của lần này bị xoá.
        /// </summary>
        public static async Task<string> ExportPdfAsync(SkillDocument document, string path, SkillFileStore store, ISkillPdfRenderer? pdf, CancellationToken cancellation)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }

            if (pdf == null || !pdf.IsAvailable(out _))
            {
                throw new SkillException(SkillErrors.WriteFailed("máy này chưa tạo được PDF."));
            }

            string folder = store.NewTempFolder(document.Name);
            try
            {
                string temporary = store.WriteTemp(folder, document.Name + ".pdf", Array.Empty<byte>());
                await pdf.RenderAsync(document, temporary, cancellation).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                store.WriteExport(path, SkillFileStore.ReadBytes(temporary, long.MaxValue));
                return path;
            }
            finally
            {
                store.DiscardTempFolder(folder);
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
