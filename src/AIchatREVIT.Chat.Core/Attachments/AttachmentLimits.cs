namespace AIchatREVIT.Chat.Attachments
{
    /// <summary>
    /// CHỖ DUY NHẤT ghi các con số của phần đính kèm (feedback F2) mà khách gặp. Bảng "Câu chữ, con số chờ chủ dự án duyệt":
    /// docs/ban-giao/fb-dinh-kem.md.
    /// </summary>
    public static class AttachmentLimits
    {
        /// <summary>Số file tối đa mỗi tin (chủ dự án chốt).</summary>
        public const int MaxFiles = 5;

        /// <summary>Cỡ tối đa mỗi file ảnh hoặc Word, trước khi xử lý (chủ dự án chốt: 10 MB).</summary>
        public const int MaxFileBytes = 10 * 1024 * 1024;

        /// <summary>Cạnh dài tối đa của ảnh gửi đi (điểm ảnh).</summary>
        public const int MaxImageLongEdge = 2000;

        /// <summary>Cỡ tối đa của một ảnh sau khi mã hoá lại (byte). 5 ảnh dạng base64 cộng chữ vẫn dưới 10 MB.</summary>
        public const int MaxEncodedImageBytes = 1200 * 1000;

        /// <summary>Ảnh gốc lớn hơn thế này (cạnh, hoặc tổng điểm ảnh) thì không giải mã.</summary>
        public const int MaxSourceImageEdge = 20000;

        public const long MaxSourceImagePixels = 50L * 1000 * 1000;

        /// <summary>Số ký tự chữ tối đa lấy từ một file Word.</summary>
        public const int MaxDocumentChars = 40000;

        /// <summary>Số ký tự chữ tối đa của mọi file Word trong một tin.</summary>
        public const int MaxTotalDocumentChars = 80000;

        /// <summary>Phần giải nén tối đa đọc từ một file Word (byte). Chặn bom nén.</summary>
        public const long MaxDocxUncompressedBytes = 30L * 1024 * 1024;

        /// <summary>Tên file dài nhất hiện và gửi đi (ký tự).</summary>
        public const int MaxNameLength = 80;
    }
}
