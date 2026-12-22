using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// TM2: bộ nhận chữ font cũ. Mẫu tự viết; phần mã hoá TCVN3 / VNI ở đây làm độc lập với bảng trong mã (TCVN3 chép từ bảng
    /// TCVN5712-1 của glibc; VNI ghép theo quy tắc dấu), để test cũng là một lần đối chiếu bảng.
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class LegacyFontTests
    {
        private readonly ITestOutputHelper _output;

        public LegacyFontTests(ITestOutputHelper output) => _output = output;

        // Từng cặp: chữ Unicode, rồi byte TCVN3.
        private const string Tcvn = "\u0102\u00A1\u00C2\u00A2\u00CA\u00A3\u00D4\u00A4\u01A0\u00A5\u01AF\u00A6\u0110\u00A7\u0103\u00A8\u00E2\u00A9\u00EA\u00AA\u00F4\u00AB\u01A1\u00AC\u01B0\u00AD\u0111\u00AE\u00E0\u00B5\u1EA3\u00B6\u00E3\u00B7\u00E1\u00B8\u1EA1\u00B9\u1EB1\u00BB\u1EB3\u00BC\u1EB5\u00BD\u1EAF\u00BE\u1EB7\u00C6\u1EA7\u00C7\u1EA9\u00C8\u1EAB\u00C9\u1EA5\u00CA\u1EAD\u00CB\u00E8\u00CC\u1EBB\u00CE\u1EBD\u00CF\u00E9\u00D0\u1EB9\u00D1\u1EC1\u00D2\u1EC3\u00D3\u1EC5\u00D4\u1EBF\u00D5\u1EC7\u00D6\u00EC\u00D7\u1EC9\u00D8\u0129\u00DC\u00ED\u00DD\u1ECB\u00DE\u00F2\u00DF\u1ECF\u00E1\u00F5\u00E2\u00F3\u00E3\u1ECD\u00E4\u1ED3\u00E5\u1ED5\u00E6\u1ED7\u00E7\u1ED1\u00E8\u1ED9\u00E9\u1EDD\u00EA\u1EDF\u00EB\u1EE1\u00EC\u1EDB\u00ED\u1EE3\u00EE\u00F9\u00EF\u1EE7\u00F1\u0169\u00F2\u00FA\u00F3\u1EE5\u00F4\u1EEB\u00F5\u1EED\u00F6\u1EEF\u00F7\u1EE9\u00F8\u1EF1\u00F9\u1EF3\u00FA\u1EF7\u00FB\u1EF9\u00FC\u00FD\u00FD\u1EF5\u00FE";

        internal static string ToTcvn(string text)
        {
            var map = new Dictionary<char, char>();
            for (int i = 0; i + 1 < Tcvn.Length; i += 2)
            {
                map[Tcvn[i]] = Tcvn[i + 1];
            }

            return string.Concat(text.Select(c => c < 128 ? c : map.TryGetValue(c, out char m) ? m : map[char.ToLowerInvariant(c)]));
        }

        internal static string ToVni(string text)
        {
            var result = new StringBuilder();
            foreach (char c in text)
            {
                if (c < 128)
                {
                    result.Append(c);
                    continue;
                }

                bool upper = char.IsUpper(c);
                string parts = char.ToLowerInvariant(c).ToString().Normalize(NormalizationForm.FormD);
                char letter = parts[0];
                char shape = parts.FirstOrDefault(p => p == '\u0302' || p == '\u0306' || p == '\u031B');
                char tone = parts.FirstOrDefault(p => p == '\u0300' || p == '\u0301' || p == '\u0303' || p == '\u0309' || p == '\u0323');
                int t = tone == '\0' ? 0 : "\u0300\u0301\u0309\u0303\u0323".IndexOf(tone) + 1; // không, huyền, sắc, hỏi, ngã, nặng
                string mapped;
                if (letter == '\u0111')
                {
                    mapped = "\u00F1";
                }
                else if (letter == 'i')
                {
                    mapped = new[] { "i", "\u00EC", "\u00ED", "\u00E6", "\u00F3", "\u00F2" }[t];
                }
                else if (letter == 'y')
                {
                    mapped = new[] { "y", "y\u00F8", "y\u00F9", "y\u00FB", "y\u00F5", "\u00EE" }[t];
                }
                else if (shape == '\u0302')
                {
                    mapped = letter.ToString() + new[] { "\u00E2", "\u00E0", "\u00E1", "\u00E5", "\u00E3", "\u00E4" }[t];
                }
                else if (shape == '\u0306')
                {
                    mapped = letter.ToString() + new[] { "\u00EA", "\u00E8", "\u00E9", "\u00FA", "\u00FC", "\u00EB" }[t];
                }
                else
                {
                    string b = shape == '\u031B' ? (letter == 'o' ? "\u00F4" : "\u00F6") : letter.ToString();
                    mapped = b + new[] { "", "\u00F8", "\u00F9", "\u00FB", "\u00F5", "\u00EF" }[t];
                }

                result.Append(upper ? mapped.ToUpperInvariant() : mapped);
            }

            return result.ToString();
        }

        private static readonly string[] Vietnamese =
        {
            "Cộng hòa xã hội chủ nghĩa Việt Nam",
            "Độc lập - Tự do - Hạnh phúc",
            "Tường bao ngoài dày 220, tường ngăn dày 110.",
            "Chiều cao tầng một là 3600, các tầng còn lại 3300.",
            "Sàn bê tông cốt thép đổ tại chỗ, mác 250.",
            "Toàn bộ cửa đi dùng gỗ nhóm ba, sơn màu nâu.",
            "Lưới trục đặt tên bằng chữ theo phương đứng.",
            "Cao độ hoàn thiện nền tầng trệt cao hơn sân 450.",
            "Mái dốc hai phía, lợp ngói đỏ, độ dốc ba mươi phần trăm.",
            "Ghi chú: kích thước tính đến tim tường.",
            "Bản vẽ kiến trúc phần móng và kết cấu.",
            "Chủ đầu tư phê duyệt trước khi thi công.",
            "Nhà vệ sinh lát gạch chống trượt, hạ cốt 50.",
            "Cầu thang rộng 900, bậc cao 170, mặt bậc 260.",
            "Hệ thống thoát nước mưa đi ngầm trong hộp kỹ thuật.",
            "Vật liệu hoàn thiện theo bảng thống kê kèm theo.",
            "Đơn vị tư vấn thiết kế chịu trách nhiệm về bản vẽ.",
            "Lan can ban công cao 1100, chấn song thép hộp.",
            "Mặt đứng chính quay về hướng nam, có ô văng che nắng.",
            "Quy định đặt ký hiệu phòng và đánh số cửa sổ.",
        };

        private static readonly string[] NotVietnamese =
        {
            "The external walls are 220 mm thick; partitions are 110 mm.",
            "All dimensions are to be checked on site before construction.",
            "Les murs extérieurs ont une épaisseur de 220 mm et sont isolés.",
            "Très près du côté nord, où la dalle a été coulée en béton armé.",
            "Le goût et le coût : voilà ce qui août dû être précisé à côté.",
            "Détail de la façade : élévation générale, échelle réduite.",
            "Die Außenwände sind für die Kühlung geöffnet; schöne Türen überall.",
            "El señor diseñó la cubierta según la sección más económica.",
            "A execução da fundação não está concluída; são três pavimentos.",
            "Ytterväggarna är målade och dörrarna öppnas inåt på båda sidor.",
            "Il piano terra è più alto; però la pendenza è già definita.",
            "Ø8a200, Ø10a150, Ø12, sai số ±5 mm, góc 45°, diện tích 25 m², thể tích 3 m³.",
            "Lớp phủ 80 µm, mô men 120 kN·m, lực 5 N·m, hệ số W·m, AutoCAD® Revit© 2025™.",
            "1: STT | Ø | L (mm) | ½ | ¾ | ¼ | × | ÷ | ≤ ≥ | §5 | £ € ¥ | № 3",
            "• Mục một – “trích dẫn” … ‘đơn’ « ngoặc kép kiểu Pháp »",
        };

        [Fact]
        public void Rates_OnTheSamples()
        {
            var detector = new LegacyFontDetector();
            bool Suspect(string text) => detector.IsSuspect(text, CancellationToken.None);

            int lines = Vietnamese.Length;
            int tcvnLines = Vietnamese.Count(l => Suspect(ToTcvn(l)));
            int vniLines = Vietnamese.Count(l => Suspect(ToVni(l)));
            int tcvnFont = Vietnamese.Count(l => detector.IsSuspect(ToTcvn(l), true, CancellationToken.None));
            int vniFont = Vietnamese.Count(l => detector.IsSuspect(ToVni(l), true, CancellationToken.None));

            // Tài liệu: mọi nhóm 5 dòng liền nhau.
            List<string> documents = Enumerable.Range(0, lines - 4).Select(i => string.Join("\n", Vietnamese.Skip(i).Take(5))).ToList();
            int tcvnDocs = documents.Count(d => Suspect(ToTcvn(d)));
            int vniDocs = documents.Count(d => Suspect(ToVni(d)));
            int upper = documents.Count(d => Suspect(ToVni(d.ToUpperInvariant())));

            List<string> clean = Vietnamese.Concat(Vietnamese.Select(l => l.ToUpperInvariant())).Concat(NotVietnamese)
                .Concat(Vietnamese.Select(l => l.Normalize(NormalizationForm.FormD)))
                .Concat(documents).ToList();
            clean.Add(string.Join("\n", Enumerable.Repeat(string.Join("\n", NotVietnamese), 50)));
            clean.Add(string.Join("\n", Enumerable.Repeat("cô tô hôm ôn thôi mô tơ bê tông sân", 100)));
            List<string> wrong = clean.Where(t => Suspect(t) || detector.IsSuspect(t, true, CancellationToken.None)).ToList();

            _output.WriteLine("TCVN3 dòng đơn: " + tcvnLines + "/" + lines + ", có khai font: " + tcvnFont + "/" + lines);
            _output.WriteLine("VNI dòng đơn: " + vniLines + "/" + lines + ", có khai font: " + vniFont + "/" + lines);
            _output.WriteLine("Đoạn 5 dòng: TCVN3 " + tcvnDocs + "/" + documents.Count + ", VNI " + vniDocs + "/" + documents.Count + ", VNI chữ hoa " + upper + "/" + documents.Count);
            _output.WriteLine("Báo nhầm: " + wrong.Count + "/" + clean.Count);

            _output.WriteLine("Sót TCVN3: " + string.Join(" // ", Vietnamese.Where(l => !Suspect(ToTcvn(l)))));
            _output.WriteLine("Sót VNI: " + string.Join(" // ", Vietnamese.Where(l => !Suspect(ToVni(l)))));
            Assert.True(wrong.Count == 0, "Báo nhầm: " + string.Join(" // ", wrong.Take(5)));
            Assert.Equal(documents.Count, tcvnDocs);
            Assert.Equal(documents.Count, vniDocs);
            Assert.True(tcvnLines >= lines * 8 / 10, "TCVN3 " + tcvnLines);
            Assert.True(vniLines >= lines * 8 / 10, "VNI " + vniLines);
        }

        [Fact]
        public void AMixedDocument_WithOneLegacySection_IsSuspect()
        {
            string good = string.Join("\n", Enumerable.Repeat(string.Join("\n", Vietnamese), 20));
            var detector = new LegacyFontDetector();
            Assert.True(detector.IsSuspect(good + "\n" + ToTcvn(string.Join("\n", Vietnamese)) + "\n" + good, CancellationToken.None));
            Assert.True(detector.IsSuspect(good + "\n" + ToVni(string.Join("\n", Vietnamese)) + "\n" + good, CancellationToken.None));
        }

        [Fact]
        public void GarbageFromAPdfWithoutToUnicode_IsSuspect_ButSymbolBulletsAreNot()
        {
            var detector = new LegacyFontDetector();
            Assert.True(detector.IsSuspect("\uFFFD\uFFFD\uFFFD abc \uFFFD\uFFFD\uFFFD\uFFFD \u0001\u0002\u0003 \uE001\uE002", CancellationToken.None));
            Assert.False(detector.IsSuspect(string.Join("\n", Enumerable.Repeat("\uF0B7 mục\n\uF0D8 ý", 30)), CancellationToken.None));
            Assert.False(detector.IsSuspect("một ký tự lạ \uFFFD trong đoạn dài bình thường", CancellationToken.None));
        }

        [Fact]
        public void Cancelled_Stops_AndAHugeTextIsNotSlow()
        {
            var detector = new LegacyFontDetector();
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                Assert.Throws<OperationCanceledException>(() => detector.IsSuspect("abc", cancel.Token));
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            string big = string.Concat(Enumerable.Repeat("Tường bao ngoài dày hai trăm hai mươi. ", 250000));
            Assert.False(detector.IsSuspect(big, CancellationToken.None));
            Assert.False(detector.IsSuspect(new string('é', 10_000_000), CancellationToken.None));
            _output.WriteLine("20 triệu ký tự: " + watch.ElapsedMilliseconds + " ms");
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(40));
        }

        [Fact]
        public void WordAndExcel_DeclaringALegacyFont_NeedLessEvidence_AndTxtIsCheckedToo()
        {
            const string Short = "Tường và sàn";
            Assert.True(LegacyFontNames.Declared(Zip("word/styles.xml", "<w:rFonts w:ascii=\".VnTime\"/>"), CancellationToken.None));
            Assert.True(LegacyFontNames.Declared(Zip("xl/styles.xml", "<font><name val=\"VNI-Times\"/></font>"), CancellationToken.None));
            Assert.False(LegacyFontNames.Declared(Zip("word/styles.xml", "<w:rFonts w:ascii=\"Times New Roman\"/>"), CancellationToken.None));
            Assert.False(LegacyFontNames.Declared(Encoding.ASCII.GetBytes("không phải zip"), CancellationToken.None));

            using (var box = new ProjectSandbox())
            {
                string sample = string.Join("\n", Vietnamese);
                Assert.Equal(ReadReason.SuspectFont, box.ReadFile("cu.txt", new UTF8Encoding(false).GetBytes(ToTcvn(sample))).Reason);
                Assert.Equal(ReadReason.SuspectFont, box.ReadFile("cu.csv", new UTF8Encoding(false).GetBytes(ToVni(sample))).Reason);
                Assert.Equal(ReadStatus.Full, box.ReadFile("moi.txt", new UTF8Encoding(false).GetBytes(sample + Short)).Status);
            }
        }

        private static byte[] Zip(string name, string content)
        {
            var output = new MemoryStream();
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            using (var writer = new StreamWriter(zip.CreateEntry(name).Open()))
            {
                writer.Write(content);
            }

            return output.ToArray();
        }
    }
}
