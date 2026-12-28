using System;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Một file khách đính kèm vào đúng một tin (feedback F2). Chỉ có tên file (không bao giờ có đường dẫn) và phần đã chuẩn bị:
    /// ảnh đã mã hoá lại, hoặc chữ lấy ra từ file Word.
    /// </summary>
    public sealed class TurnAttachment
    {
        private TurnAttachment(string fileName, byte[]? imageBytes, string? mediaType, string? text, bool truncated)
        {
            FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
            ImageBytes = imageBytes;
            MediaType = mediaType;
            Text = text;
            Truncated = truncated;
        }

        public static TurnAttachment Image(string fileName, byte[] bytes, string mediaType) =>
            new TurnAttachment(fileName, bytes ?? throw new ArgumentNullException(nameof(bytes)), mediaType ?? throw new ArgumentNullException(nameof(mediaType)), null, false);

        public static TurnAttachment Document(string fileName, string text, bool truncated) =>
            new TurnAttachment(fileName, null, null, text ?? throw new ArgumentNullException(nameof(text)), truncated);

        public string FileName { get; }

        public bool IsImage => ImageBytes != null;

        public byte[]? ImageBytes { get; }

        /// <summary>"image/png" hoặc "image/jpeg".</summary>
        public string? MediaType { get; }

        /// <summary>Chữ của tài liệu (Markdown).</summary>
        public string? Text { get; }

        /// <summary>Chữ đã bị cắt vì quá dài.</summary>
        public bool Truncated { get; }
    }
}
