using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using AIchatREVIT.Chat.Skills;
using AIchatREVIT.Skills;

namespace AIchatREVIT.PdfProbe
{
    /// <summary>
    /// Thăm dò bộ in PDF của Skill vẽ (giai đoạn 5) trên Windows. Tham số: --out &lt;thư mục&gt; (ghi pdf-probe-&lt;nền&gt;.txt và file
    /// PDF vừa tạo). Kiểm: máy có máy in "Microsoft Print to PDF"; tạo được file; file bắt đầu bằng %PDF; có bảng ToUnicode (chữ
    /// thật, chọn / tìm được); bảng đó có các chữ tiếng Việt có dấu của bài thử. Mã thoát 0 khi đạt hết, 2 khi máy không có máy in
    /// PDF, 1 khi có lỗi khác. Chữ in ra là ASCII để log CI đọc được.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string outDir = Path.Combine(Path.GetTempPath(), "aichatrevit-pdf-probe-" + Guid.NewGuid().ToString("N"));
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--out")
                {
                    outDir = args[i + 1];
                }
            }

            Directory.CreateDirectory(outDir);
            string framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
            string tag = Environment.Version.Major >= 5 ? "net" + Environment.Version.Major : "net48";
            var report = new StringBuilder();
            report.AppendLine("AIchatREVIT PDF probe");
            report.AppendLine("utc=" + DateTime.UtcNow.ToString("o"));
            report.AppendLine("framework=" + framework);
            report.AppendLine("os=" + Environment.OSVersion.VersionString);
            int exit = Run(outDir, tag, report);
            report.AppendLine("exit=" + exit);

            string text = report.ToString();
            Console.Write(text);
            File.WriteAllText(Path.Combine(outDir, "pdf-probe-" + tag + ".txt"), text, new UTF8Encoding(false));
            return exit;
        }

        private static int Run(string outDir, string tag, StringBuilder report)
        {
            var renderer = new XpsPdfRenderer();
            if (!renderer.IsAvailable(out string reason))
            {
                report.AppendLine("printer=missing");
                report.AppendLine("reason=" + Ascii(reason));
                return 2;
            }

            report.AppendLine("printer=present");
            var document = new SkillDocument(
                "thu-pdf",
                "Kiểm tra tiếng Việt: lưới trục, tầng, tường bao.",
                "# Lưới trục và tầng\n\nDựng **3 tầng** cao 3600 mm; bước trục 6000 mm. Đường định vị ở giữa tường.\n\n"
                + "## Các bước\n\n1. Đọc mô hình trước.\n2. Hỏi lại những gì còn thiếu.\n\n- Ấn định cao độ; ẩn hiện; dữ liệu\n- Tường bao ngoài, sàn kín, ổn định\n\n"
                + "```\ncreate_grids x_spacings_mm=[6000, 6000]\n```\n\nCuối lượt: tóm tắt đã tạo những gì; kiểm lại kết quả, ghi rõ chỗ khác (để ý mép trục).\n\n"
                + "Bảng chữ: a à á ả ã ạ ă ằ ắ ẳ ẵ ặ â ầ ấ ẩ ẫ ậ e è é ẻ ẽ ẹ ê ề ế ể ễ ệ i ì í ỉ ĩ ị o ò ó ỏ õ ọ ô ồ ố ổ ỗ ộ ơ ờ ớ ở ỡ ợ "
                + "u ù ú ủ ũ ụ ư ừ ứ ử ữ ự y ỳ ý ỷ ỹ ỵ đ Đ Ă Â Ê Ô Ơ Ư Ấ Ệ Ở Ự.\n");

            string pdf = Path.Combine(outDir, "thu-pdf-" + tag + ".pdf");
            if (File.Exists(pdf))
            {
                File.Delete(pdf);
            }

            DateTime started = DateTime.UtcNow;
            bool ranAsync;
            try
            {
                // Bước gộp giai đoạn 4, 5, 6: tạo PDF chạy trên luồng STA riêng, luồng gọi (luồng giao diện của Revit) không phải chờ.
                System.Threading.Tasks.Task render = renderer.RenderAsync(document, pdf, System.Threading.CancellationToken.None);
                ranAsync = !render.IsCompleted;
                report.AppendLine("async=" + (ranAsync ? "yes" : "no"));
                render.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                report.AppendLine("render=failed");
                report.AppendLine("error=" + ex.GetType().Name + ": " + Ascii(ex.Message));
                if (ex.InnerException != null)
                {
                    report.AppendLine("inner=" + ex.InnerException.GetType().Name + ": " + Ascii(ex.InnerException.Message));
                }

                return 1;
            }

            report.AppendLine("render=ok seconds=" + (DateTime.UtcNow - started).TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            if (!File.Exists(pdf))
            {
                report.AppendLine("file=missing");
                return 1;
            }

            byte[] bytes = File.ReadAllBytes(pdf);
            report.AppendLine("file=ok bytes=" + bytes.Length);
            bool header = bytes.Length > 4 && Encoding.ASCII.GetString(bytes, 0, 4) == "%PDF";
            report.AppendLine("header=" + (header ? "%PDF" : "bad"));

            List<string> texts = new List<string> { Encoding.GetEncoding("ISO-8859-1").GetString(bytes) };
            texts.AddRange(InflatedStreams(bytes));
            report.AppendLine("streams=" + (texts.Count - 1));
            bool toUnicode = texts.Any(t => t.Contains("/ToUnicode"));
            report.AppendLine("tounicode=" + (toUnicode ? "yes" : "no"));
            string cmaps = string.Join("\n", texts.Where(t => t.Contains("beginbfchar") || t.Contains("beginbfrange")));
            report.AppendLine("cmaps=" + (cmaps.Length > 0 ? "yes" : "no"));

            // Mọi chữ không phải ASCII của bài thử (đủ dấu tiếng Việt) phải có trong bảng ToUnicode (bfchar / bfrange).
            HashSet<char> mapped = MappedCharacters(cmaps);
            string expectedText = (document.Name + document.Description + document.Body).Normalize(NormalizationForm.FormC);
            List<char> expected = expectedText.Where(c => c > 127 && !char.IsWhiteSpace(c)).Distinct().OrderBy(c => c).ToList();
            List<char> missing = expected.Where(c => !mapped.Contains(c)).ToList();
            report.AppendLine("mapped=" + mapped.Count);
            report.AppendLine("vietnamese=" + (missing.Count == 0
                ? "all " + expected.Count
                : "missing " + string.Join(" ", missing.Select(c => "U+" + ((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)))
                    + " of " + expected.Count));
            bool cancelled = ProbeCancel(renderer, document, outDir, tag, report);
            return header && toUnicode && missing.Count == 0 && ranAsync && cancelled ? 0 : 1;
        }

        /// <summary>Huỷ ngay sau khi bắt đầu: phải kết thúc bằng huỷ (không treo, không báo xong), trong hạn ngắn.</summary>
        private static bool ProbeCancel(XpsPdfRenderer renderer, SkillDocument document, string outDir, string tag, StringBuilder report)
        {
            string pdf = Path.Combine(outDir, "huy-pdf-" + tag + ".pdf");
            using (var cancel = new System.Threading.CancellationTokenSource())
            {
                DateTime started = DateTime.UtcNow;
                System.Threading.Tasks.Task render = renderer.RenderAsync(document, pdf, cancel.Token);
                cancel.Cancel();
                try
                {
                    bool finished = render.Wait(TimeSpan.FromSeconds(30));
                    report.AppendLine("cancel=" + (finished ? "not-cancelled" : "hung"));
                    return false;
                }
                catch (AggregateException ex) when (ex.InnerException is OperationCanceledException)
                {
                    report.AppendLine("cancel=ok seconds=" + (DateTime.UtcNow - started).TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                    return true;
                }
                catch (AggregateException ex)
                {
                    report.AppendLine("cancel=failed error=" + ex.InnerException?.GetType().Name + ": " + Ascii(ex.InnerException?.Message ?? string.Empty));
                    return false;
                }
            }
        }

        /// <summary>Chữ Unicode mà các bảng ToUnicode ánh xạ tới (đọc beginbfchar và beginbfrange, mã UTF-16BE dạng hex).</summary>
        private static HashSet<char> MappedCharacters(string cmaps)
        {
            var result = new HashSet<char>();
            foreach (System.Text.RegularExpressions.Match block in System.Text.RegularExpressions.Regex.Matches(cmaps, @"beginbfchar(.*?)endbfchar", System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                foreach (System.Text.RegularExpressions.Match pair in System.Text.RegularExpressions.Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"))
                {
                    AddHex(result, pair.Groups[2].Value, 0);
                }
            }

            foreach (System.Text.RegularExpressions.Match block in System.Text.RegularExpressions.Regex.Matches(cmaps, @"beginbfrange(.*?)endbfrange", System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                foreach (System.Text.RegularExpressions.Match range in System.Text.RegularExpressions.Regex.Matches(block.Groups[1].Value, @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*(<[0-9A-Fa-f]+>|\[[^\]]*\])"))
                {
                    int lo = Convert.ToInt32(range.Groups[1].Value, 16);
                    int hi = Convert.ToInt32(range.Groups[2].Value, 16);
                    string target = range.Groups[3].Value;
                    if (target.StartsWith("<", StringComparison.Ordinal))
                    {
                        for (int i = 0; i <= hi - lo && i < 65536; i++)
                        {
                            AddHex(result, target.Trim('<', '>'), i);
                        }
                    }
                    else
                    {
                        foreach (System.Text.RegularExpressions.Match item in System.Text.RegularExpressions.Regex.Matches(target, @"<([0-9A-Fa-f]+)>"))
                        {
                            AddHex(result, item.Groups[1].Value, 0);
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>Thêm chữ của một mã UTF-16BE dạng hex (cộng <paramref name="offset"/> vào đơn vị mã cuối, như bfrange).</summary>
        private static void AddHex(HashSet<char> result, string hex, int offset)
        {
            for (int i = 0; i + 4 <= hex.Length; i += 4)
            {
                int unit = Convert.ToInt32(hex.Substring(i, 4), 16);
                if (i + 4 >= hex.Length)
                {
                    unit += offset;
                }

                if (unit >= 0 && unit <= 0xFFFF)
                {
                    result.Add((char)unit);
                }
            }
        }

        /// <summary>Giải nén các stream FlateDecode trong file PDF (bỏ 2 byte đầu của zlib); stream không giải nén được thì bỏ qua.</summary>
        private static IEnumerable<string> InflatedStreams(byte[] pdf)
        {
            string raw = Encoding.GetEncoding("ISO-8859-1").GetString(pdf);
            int index = 0;
            while (true)
            {
                int start = raw.IndexOf("stream", index, StringComparison.Ordinal);
                if (start < 0)
                {
                    yield break;
                }

                int dataStart = start + "stream".Length;
                if (dataStart < raw.Length && raw[dataStart] == '\r')
                {
                    dataStart++;
                }

                if (dataStart < raw.Length && raw[dataStart] == '\n')
                {
                    dataStart++;
                }

                int end = raw.IndexOf("endstream", dataStart, StringComparison.Ordinal);
                if (end < 0)
                {
                    yield break;
                }

                index = end + "endstream".Length;
                if (start >= 3 && raw.Substring(start - 3, 3) == "end")
                {
                    continue;
                }

                string? inflated = TryInflate(pdf, dataStart, end - dataStart);
                if (inflated != null)
                {
                    yield return inflated;
                }
            }
        }

        private static string? TryInflate(byte[] pdf, int offset, int length)
        {
            if (length <= 2)
            {
                return null;
            }

            try
            {
                using (var input = new MemoryStream(pdf, offset + 2, length - 2))
                using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    deflate.CopyTo(output);
                    return Encoding.GetEncoding("ISO-8859-1").GetString(output.ToArray());
                }
            }
            catch (InvalidDataException)
            {
                return null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        private static string Ascii(string text)
        {
            var builder = new StringBuilder();
            foreach (char c in text.Normalize(NormalizationForm.FormD))
            {
                if (c < 128)
                {
                    builder.Append(c);
                }
                else if (c == 'đ' || c == 'Đ')
                {
                    builder.Append('d');
                }
            }

            return builder.ToString();
        }
    }
}
