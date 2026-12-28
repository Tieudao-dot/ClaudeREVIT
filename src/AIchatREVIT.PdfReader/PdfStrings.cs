using System.Text;

namespace AIchatREVIT.PdfReader
{
    /// <summary>Giải mã "text string" của PDF (ISO 32000, 7.9.2.2): UTF-16 hay UTF-8 có BOM, còn lại là PDFDocEncoding.</summary>
    internal static class PdfStrings
    {
        /// <summary>PDFDocEncoding khác Latin-1 ở hai dải này (phụ lục D của ISO 32000). Ô không định nghĩa là U+FFFD.</summary>
        private const string Low = "\u02D8\u02C7\u02C6\u02D9\u02DD\u02DB\u02DA\u02DC"; // 0x18..0x1F

        private const string High =
            "\u2022\u2020\u2021\u2026\u2014\u2013\u0192\u2044\u2039\u203A\u2212\u2030\u201E\u201C\u201D\u2018\u2019\u201A\u2122\uFB01\uFB02\u0141\u0152\u0160\u0178\u017D\u0131\u0142\u0153\u0161\u017E\uFFFD\u20AC"; // 0x80..0xA0

        public static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(bytes, 2, (bytes.Length - 2) & ~1);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(bytes, 2, (bytes.Length - 2) & ~1);
            }

            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }

            var text = new char[bytes.Length];
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                text[i] = b >= 0x80 && b <= 0xA0 ? High[b - 0x80] : b >= 0x18 && b <= 0x1F ? Low[b - 0x18] : (char)b;
            }

            return new string(text);
        }
    }
}
