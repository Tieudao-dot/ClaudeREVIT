using System;
using System.IO;
using System.Text;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Đọc byte thành chữ: chỉ UTF-8 và UTF-16 có BOM. Bảng mã khác (Windows-1258, ANSI) thì không đoán.</summary>
    internal static class TextDecoding
    {
        /// <summary>Đọc hết luồng nếu không quá <paramref name="maxBytes"/>; quá thì null (file đang được ghi thêm cũng vậy).</summary>
        public static byte[]? ReadUpTo(Stream stream, long maxBytes)
        {
            if (stream.Length > maxBytes)
            {
                return null;
            }

            using (var output = new MemoryStream())
            {
                var buffer = new byte[81920];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > maxBytes)
                    {
                        return null;
                    }

                    output.Write(buffer, 0, read);
                }

                return output.ToArray();
            }
        }

        /// <summary>Chữ, hoặc null nếu byte không hợp lệ.</summary>
        public static string? Decode(byte[] content)
        {
            try
            {
                if (content.Length >= 2 && content[0] == 0xFF && content[1] == 0xFE)
                {
                    return content.Length % 2 != 0 ? null : new UnicodeEncoding(false, false, true).GetString(content, 2, content.Length - 2);
                }

                if (content.Length >= 2 && content[0] == 0xFE && content[1] == 0xFF)
                {
                    return content.Length % 2 != 0 ? null : new UnicodeEncoding(true, false, true).GetString(content, 2, content.Length - 2);
                }

                int skip = content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF ? 3 : 0;
                return new UTF8Encoding(false, true).GetString(content, skip, content.Length - skip);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
