using System;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Agent;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;

namespace AIchatREVIT.Chat.Attachments
{
    /// <summary>Ảnh đã thu nhỏ và mã hoá lại, sẵn để gửi.</summary>
    public sealed class PreparedImage
    {
        public PreparedImage(byte[] bytes, string mediaType)
        {
            Bytes = bytes ?? throw new ArgumentNullException(nameof(bytes));
            MediaType = mediaType ?? throw new ArgumentNullException(nameof(mediaType));
        }

        public byte[] Bytes { get; }

        public string MediaType { get; }
    }

    /// <summary>
    /// Giải mã, thu nhỏ (cạnh dài tối đa <see cref="AttachmentLimits.MaxImageLongEdge"/>) và mã hoá lại ảnh. Add-in dùng WPF
    /// (<c>WpfImagePreparer</c>). Được gọi trên luồng nền.
    /// </summary>
    public interface IImagePreparer
    {
        /// <summary>Kích thước gốc đã đọc từ đầu file và đã kiểm. Ảnh không mở được thì ném ngoại lệ bất kỳ.</summary>
        PreparedImage Prepare(byte[] content, int width, int height);
    }

    /// <summary>Hộp chọn file cho nút "Đính kèm file".</summary>
    public interface IAttachmentPicker
    {
        /// <summary>Đường dẫn các file khách chọn; rỗng nếu bấm Huỷ.</summary>
        string[] PickAttachmentFiles();
    }

    /// <summary>Kết quả đọc một file: hoặc phần đính kèm, hoặc câu báo lỗi cho khách.</summary>
    public sealed class AttachmentLoadResult
    {
        private AttachmentLoadResult(TurnAttachment? attachment, string? error)
        {
            Attachment = attachment;
            Error = error;
        }

        public TurnAttachment? Attachment { get; }

        public string? Error { get; }

        internal static AttachmentLoadResult Ok(TurnAttachment attachment) => new AttachmentLoadResult(attachment, null);

        internal static AttachmentLoadResult Fail(string error) => new AttachmentLoadResult(null, error);
    }

    /// <summary>
    /// Đọc file đính kèm (feedback F2). Loại file xét theo NỘI DUNG, không theo đuôi. Word chỉ lấy chữ bằng
    /// <see cref="DocxReader"/> (không chạy macro, không mở liên kết hay nội dung nhúng, cấm DTD). Chỉ giữ tên file, không giữ đường dẫn.
    /// </summary>
    public static class AttachmentLoader
    {
        /// <summary>Tên file để hiện và gửi đi: bỏ đường dẫn, ký tự điều khiển và ký tự làm hỏng markdown, cắt ngắn.</summary>
        public static string DisplayName(string pathOrName)
        {
            string name = pathOrName ?? string.Empty;
            int slash = name.LastIndexOfAny(new[] { '/', '\\' });
            name = name.Substring(slash + 1);
            var clean = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (char.IsControl(c) || c == '\u2028' || c == '\u2029' || (c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069'))
                {
                    continue;
                }

                clean.Append("[]<>*`|".IndexOf(c) >= 0 ? '_' : c);
            }

            name = clean.ToString().Trim();
            if (name.Length > AttachmentLimits.MaxNameLength)
            {
                string extension = Path.GetExtension(name);
                extension = extension.Length > 8 ? string.Empty : extension;
                name = name.Substring(0, AttachmentLimits.MaxNameLength - extension.Length - 1) + "…" + extension;
            }

            return name.Length == 0 ? "file" : name;
        }

        public static AttachmentLoadResult LoadFile(string path, IImagePreparer? preparer)
        {
            string name = DisplayName(path);
            byte[] content;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > AttachmentLimits.MaxFileBytes)
                    {
                        return AttachmentLoadResult.Fail(ChatTexts.AttachTooLarge(name));
                    }

                    using (var buffer = new MemoryStream())
                    {
                        var chunk = new byte[81920];
                        int read;
                        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                        {
                            buffer.Write(chunk, 0, read);
                            if (buffer.Length > AttachmentLimits.MaxFileBytes)
                            {
                                return AttachmentLoadResult.Fail(ChatTexts.AttachTooLarge(name));
                            }
                        }

                        content = buffer.ToArray();
                    }
                }
            }
            catch (Exception)
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachReadFailed(name));
            }

            return Load(name, content, preparer);
        }

        public static AttachmentLoadResult Load(string fileName, byte[] content, IImagePreparer? preparer)
        {
            string name = DisplayName(fileName);
            if (content.Length > AttachmentLimits.MaxFileBytes)
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachTooLarge(name));
            }

            bool png = StartsWith(content, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
            bool jpeg = StartsWith(content, 0xFF, 0xD8, 0xFF);
            if (png || jpeg)
            {
                return LoadImage(name, content, png, preparer);
            }

            if (StartsWith(content, 0x25, 0x50, 0x44, 0x46))
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachPdf(name));
            }

            if (StartsWith(content, 0x50, 0x4B, 0x03, 0x04) && name.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
            {
                return LoadDocument(name, content);
            }

            return AttachmentLoadResult.Fail(ChatTexts.AttachUnsupported(name));
        }

        private static AttachmentLoadResult LoadImage(string name, byte[] content, bool png, IImagePreparer? preparer)
        {
            if (!TryReadSize(content, png, out int width, out int height))
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachImageBad(name));
            }

            if (width > AttachmentLimits.MaxSourceImageEdge || height > AttachmentLimits.MaxSourceImageEdge
                || (long)width * height > AttachmentLimits.MaxSourceImagePixels)
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachImageTooBig(name));
            }

            if (preparer == null)
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachImageBad(name));
            }

            try
            {
                PreparedImage image = preparer.Prepare(content, width, height);
                return image.Bytes.Length == 0 || image.Bytes.Length > AttachmentLimits.MaxEncodedImageBytes
                    ? AttachmentLoadResult.Fail(ChatTexts.AttachImageTooBig(name))
                    : AttachmentLoadResult.Ok(TurnAttachment.Image(name, image.Bytes, image.MediaType));
            }
            catch (Exception)
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachImageBad(name));
            }
        }

        private static AttachmentLoadResult LoadDocument(string name, byte[] content)
        {
            string text;
            try
            {
                text = DocxReader.Read(content, AttachmentLimits.MaxFileBytes, AttachmentLimits.MaxDocxUncompressedBytes).Markdown;
            }
            catch (SkillException ex)
            {
                return AttachmentLoadResult.Fail(ex.Message == SkillErrors.DocxNoText
                    ? ChatTexts.AttachDocumentNoText(name)
                    : ChatTexts.AttachDocumentBad(name));
            }
            catch (Exception)
            {
                return AttachmentLoadResult.Fail(ChatTexts.AttachDocumentBad(name));
            }

            bool truncated = text.Length > AttachmentLimits.MaxDocumentChars;
            return AttachmentLoadResult.Ok(TurnAttachment.Document(name, truncated ? Cut(text, AttachmentLimits.MaxDocumentChars) : text, truncated));
        }

        /// <summary>Cắt không chẻ đôi một cặp ký tự UTF-16.</summary>
        internal static string Cut(string text, int length) =>
            text.Substring(0, length > 0 && char.IsHighSurrogate(text[length - 1]) ? length - 1 : length);

        /// <summary>Đọc rộng, cao từ đầu file PNG hoặc JPEG mà không giải mã ảnh.</summary>
        internal static bool TryReadSize(byte[] data, bool png, out int width, out int height)
        {
            width = height = 0;
            if (png)
            {
                // 8 byte chữ ký, 4 byte độ dài, "IHDR", rộng, cao (big-endian).
                if (data.Length < 24 || data[12] != 'I' || data[13] != 'H' || data[14] != 'D' || data[15] != 'R')
                {
                    return false;
                }

                long w = ((long)data[16] << 24) | ((long)data[17] << 16) | ((long)data[18] << 8) | data[19];
                long h = ((long)data[20] << 24) | ((long)data[21] << 16) | ((long)data[22] << 8) | data[23];
                width = (int)Math.Min(w, int.MaxValue);
                height = (int)Math.Min(h, int.MaxValue);
                return width > 0 && height > 0;
            }

            int i = 2;
            while (i + 3 < data.Length)
            {
                if (data[i] != 0xFF)
                {
                    return false;
                }

                byte marker = data[i + 1];
                if (marker == 0xFF)
                {
                    i++;
                    continue;
                }

                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                {
                    i += 2;
                    continue;
                }

                if (marker == 0xD9 || marker == 0xDA)
                {
                    return false;
                }

                int length = (data[i + 2] << 8) | data[i + 3];
                bool startOfFrame = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (startOfFrame)
                {
                    if (i + 8 >= data.Length)
                    {
                        return false;
                    }

                    height = (data[i + 5] << 8) | data[i + 6];
                    width = (data[i + 7] << 8) | data[i + 8];
                    return width > 0 && height > 0;
                }

                if (length < 2)
                {
                    return false;
                }

                i += 2 + length;
            }

            return false;
        }

        private static bool StartsWith(byte[] data, params byte[] prefix) =>
            data.Length >= prefix.Length && !prefix.Where((b, i) => data[i] != b).Any();
    }
}
