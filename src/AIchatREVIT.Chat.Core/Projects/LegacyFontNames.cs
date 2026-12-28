using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// File Word / Excel có khai font cũ (.Vn..., VNI-...) không: chỉ dò tên trong XML (dạng chữ, không phân tích XML), làm gợi ý
    /// cho bộ nhận chữ sai. Đọc lỗi thì coi như không.
    /// </summary>
    internal static class LegacyFontNames
    {
        /// <summary>Trần giải nén phần được dò (số kỹ thuật).</summary>
        private const int MaxScanBytes = 20 * 1024 * 1024;

        private static readonly Regex Name = new Regex(
            @"(w:ascii|w:hAnsi|w:cs|<name val|<rFont val)=""(\.Vn|VNI[- ])", RegexOptions.CultureInvariant);

        private static readonly string[] Parts = { "word/styles.xml", "word/document.xml", "xl/styles.xml", "xl/sharedStrings.xml" };

        public static bool Declared(byte[] content, CancellationToken token)
        {
            try
            {
                using (var zip = new ZipArchive(new MemoryStream(content, false), ZipArchiveMode.Read))
                {
                    int budget = MaxScanBytes;
                    var chunk = new byte[65536];
                    foreach (string part in Parts)
                    {
                        ZipArchiveEntry? entry = zip.GetEntry(part);
                        if (entry == null)
                        {
                            continue;
                        }

                        using (Stream stream = entry.Open())
                        {
                            // Dò theo khúc, chồng 64 ký tự để tên không bị cắt đôi.
                            string tail = string.Empty;
                            int read;
                            while (budget > 0 && (read = stream.Read(chunk, 0, Math.Min(chunk.Length, budget))) > 0)
                            {
                                token.ThrowIfCancellationRequested();
                                budget -= read;
                                string text = tail + Encoding.UTF8.GetString(chunk, 0, read);
                                if (Name.IsMatch(text))
                                {
                                    return true;
                                }

                                tail = text.Length > 64 ? text.Substring(text.Length - 64) : text;
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is NotSupportedException || ex is ArgumentException)
            {
            }

            return false;
        }
    }
}
