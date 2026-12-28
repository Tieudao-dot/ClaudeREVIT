using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using AIchatREVIT.Skills;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace AIchatREVIT.PdfReader
{
    /// <summary>
    /// Đọc MỘT file PDF: toàn bộ byte vào qua stdin, chữ từng trang ra qua stdout. Không nhận tham số, đường dẫn hay lệnh;
    /// không mở file, không dùng mạng, không ghi file. Định dạng đầu ra (dòng kết thúc bằng LF, bên đọc:
    /// AIchatREVIT.Chat.Core/Projects/PdfHelperOutput.cs):
    /// <code>
    /// AICHATPDF 1
    /// status ok | password | damaged | toobig
    /// pages N            (chỉ khi ok)
    /// T trang số-byte    rồi đúng ngần ấy byte UTF-8 và một LF: chữ của trang
    /// I trang            trang chỉ có ảnh
    /// E trang            trang không có chữ, không có ảnh
    /// F trang            trang lỗi
    /// L trang            trang có chữ của font cũ (.Vn..., VNI...) nên chữ lấy ra sai
    /// C trang            dừng ở đây vì quá nhiều chữ: trang này và các trang sau chưa đọc
    /// M trang số-byte    ngay sau mục của trang: một ghi chú / đánh dấu trên trang (các trường ở <see cref="Markups"/>), rồi LF
    /// X trang            có ghi chú của trang này không lấy được (quá trần, quá giờ, mục hỏng)
    /// end
    /// </code>
    /// </summary>
    internal static class Program
    {
        /// <summary>Bằng ProjectLimits.MaxPdfBytes của add-in.</summary>
        private const int MaxInputBytes = 20 * 1024 * 1024;

        /// <summary>Bằng ProjectLimits.MaxExtractedChars của add-in.</summary>
        private const int MaxChars = 20 * 1024 * 1024;

        /// <summary>Số kỹ thuật: PDF trong 20 MB không tới mức này.</summary>
        private const int MaxPages = 100000;

        /// <summary>
        /// Số kỹ thuật: tự tắt sau ngần này, phòng khi add-in (hay Revit) mất trước khi kịp tắt chương trình này. Add-in chờ tối
        /// đa 60 giây mỗi file.
        /// </summary>
        private const int SelfExitMilliseconds = 75000;

        /// <summary>Số chữ tối thiểu của font cũ trên một trang để báo.</summary>
        private const int LegacyLetters = 3;

        private static readonly Regex LegacyFont = new Regex(@"^([A-Z]{6}\+)?(\.Vn|VNI[- ])", RegexOptions.CultureInvariant);

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private static int Main()
        {
            HideCrashDialogs();
            using (new Timer(_ => Environment.Exit(3), null, SelfExitMilliseconds, Timeout.Infinite))
            {
                try
                {
                    using (Stream output = new BufferedStream(Console.OpenStandardOutput()))
                    {
                        Write(output, "AICHATPDF 1\n");
                        byte[]? content = ReadInput();
                        if (content == null)
                        {
                            Write(output, "status toobig\nend\n");
                        }
                        else
                        {
                            Extract(content, output);
                        }
                    }

                    return 0;
                }
                catch (Exception)
                {
                    // Không in nội dung lỗi: có thể chứa chữ của tài liệu. Add-in coi mã khác 0 là file này không đọc được.
                    return 2;
                }
            }
        }

        private static byte[]? ReadInput()
        {
            using (Stream input = Console.OpenStandardInput())
            using (var buffer = new MemoryStream())
            {
                var chunk = new byte[81920];
                int read;
                while ((read = input.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (buffer.Length + read > MaxInputBytes)
                    {
                        return null;
                    }

                    buffer.Write(chunk, 0, read);
                }

                return buffer.ToArray();
            }
        }

        private static void Extract(byte[] content, Stream output)
        {
            PdfDocument document;
            try
            {
                document = PdfDocument.Open(content);
            }
            catch (PdfDocumentEncryptedException)
            {
                Write(output, "status password\nend\n");
                return;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                Write(output, "status damaged\nend\n");
                return;
            }

            using (document)
            {
                int pages = document.NumberOfPages;
                if (pages < 0 || pages > MaxPages)
                {
                    Write(output, "status damaged\nend\n");
                    return;
                }

                Write(output, "status ok\npages " + pages + "\n");
                var markups = new Markups(document);
                long chars = 0;
                for (int number = 1; number <= pages; number++)
                {
                    string text;
                    bool images = false;
                    bool legacy;
                    Page? page = null;
                    legacy = false;
                    try
                    {
                        page = document.GetPage(number);
                        legacy = HasLegacyLetters(page);
                        string raw = page.Letters.Count == 0 ? string.Empty : ContentOrderTextExtractor.GetText(page) ?? string.Empty;
                        text = Clean(raw);
                        if (text.Trim().Length == 0)
                        {
                            images = page.NumberOfImages > 0;
                        }
                    }
                    catch (Exception ex) when (!(ex is OutOfMemoryException))
                    {
                        Write(output, "F " + number + "\n");

                        // Trang lỗi chữ vẫn có thể còn góp ý; không mở được trang thì báo "chưa lấy hết".
                        if (page == null)
                        {
                            Write(output, "X " + number + "\n");
                        }
                        else
                        {
                            WriteMarkups(output, markups, page, legacy);
                        }

                        continue;
                    }

                    if (legacy)
                    {
                        Write(output, "L " + number + "\n");
                    }

                    if (text.Trim().Length == 0)
                    {
                        Write(output, (images ? "I " : "E ") + number + "\n");
                        WriteMarkups(output, markups, page, legacy);
                        continue;
                    }

                    chars += text.Length;
                    if (chars > MaxChars)
                    {
                        Write(output, "C " + number + "\n");
                        break;
                    }

                    byte[] bytes = Utf8.GetBytes(text);
                    Write(output, "T " + number + " " + bytes.Length + "\n");
                    output.Write(bytes, 0, bytes.Length);
                    Write(output, "\n");
                    WriteMarkups(output, markups, page, legacy);
                    output.Flush();
                }

                Write(output, "end\n");
            }
        }

        /// <summary>Ghi chú đọc sau chữ của trang: hỏng ở đây không làm mất chữ.</summary>
        private static void WriteMarkups(Stream output, Markups markups, Page page, bool legacy)
        {
            List<string> records;
            bool truncated;
            try
            {
                records = markups.Read(page, legacy, out truncated);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                records = new List<string>();
                truncated = true;
            }

            foreach (string record in records)
            {
                byte[] bytes = Utf8.GetBytes(record);
                Write(output, "M " + page.Number + " " + bytes.Length + "\n");
                output.Write(bytes, 0, bytes.Length);
                Write(output, "\n");
            }

            if (truncated)
            {
                Write(output, "X " + page.Number + "\n");
            }
        }

        /// <summary>Bỏ nửa cặp surrogate và mã không phải ký tự (chuẩn hoá sẽ ném lỗi), giới hạn dấu chồng, chuẩn hoá NFC, xuống dòng LF.</summary>
        private static string Clean(string text)
        {
            var clean = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    int code = char.ConvertToUtf32(c, text[i + 1]);
                    if ((code & 0xFFFE) == 0xFFFE)
                    {
                        clean.Append('\uFFFD');
                    }
                    else
                    {
                        clean.Append(c).Append(text[i + 1]);
                    }

                    i++;
                }
                else if (char.IsSurrogate(c) || c >= 0xFFFE || (c >= 0xFDD0 && c <= 0xFDEF))
                {
                    clean.Append('\uFFFD');
                }
                else if (c != '\r')
                {
                    clean.Append(c);
                }
            }

            return CombiningMarks.Limit(clean.ToString()).Normalize(NormalizationForm.FormC);
        }

        /// <summary>
        /// Font .VnTime, VNI-Times... chứa chữ Việt ở mã Latin-1: chữ lấy ra mang mã từ U+0080 đến U+00FF là chữ sai.
        /// </summary>
        private static bool HasLegacyLetters(Page page)
        {
            int count = 0;
            foreach (Letter letter in page.Letters)
            {
                if (letter.FontName != null && letter.Value != null && LegacyFont.IsMatch(letter.FontName)
                    && letter.Value.Any(c => c >= '\u0080' && c <= '\u00FF' && c != '\u00A0') && ++count >= LegacyLetters)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Write(Stream output, string line)
        {
            byte[] bytes = Utf8.GetBytes(line);
            output.Write(bytes, 0, bytes.Length);
        }

        /// <summary>Sập thì tắt luôn, không hiện hộp thoại của Windows (SEM_FAILCRITICALERRORS, SEM_NOGPFAULTERRORBOX, SEM_NOOPENFILEERRORBOX).</summary>
        private static void HideCrashDialogs()
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                SetErrorMode(0x0001 | 0x0002 | 0x8000);
            }
        }

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint SetErrorMode(uint uMode);
    }
}
