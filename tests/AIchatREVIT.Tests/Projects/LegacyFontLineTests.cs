using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// TM2 lượt ba: xét từng dòng / ô (chủ dự án duyệt 22/12/2026). Mẫu tự viết. Bộ mã hoá TCVN3 / VNI dùng chung với
    /// <see cref="LegacyFontTests"/>.
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class LegacyFontLineTests
    {
        private readonly ITestOutputHelper _output;

        public LegacyFontLineTests(ITestOutputHelper output) => _output = output;

        private static readonly LegacyFontDetector Detector = new LegacyFontDetector();

        private static bool Suspect(string text) => Detector.IsSuspect(text, CancellationToken.None);

        /// <summary>Dòng nước ngoài, ký hiệu, công thức dễ nhầm: không phải tiếng Việt.</summary>
        private static readonly string[] Tricky =
        {
            // Tên người, địa danh.
            "François Lefèvre, Hélène Béranger, Jérôme Dévé, Zoë Noël, Benoît Côté, Gaëlle Le Goût",
            "Château-Thierry, Orléans, Besançon, Nîmes, Évreux, Sète, Mâcon, Lô, Crépy-en-Valois",
            "Jürgen Müller, Björn Schäfer, Jörg Weiß, Götz Löwe, Käthe Krüger, Sören Möller",
            "Köln, Düsseldorf, München, Lübeck, Würzburg, Göttingen, Tübingen, Saarbrücken, Maß Straße",
            "João Gonçalves, Antônio Simões, Inês Brandão, Conceição Araújo, Sebastião Magalhães",
            "São Paulo, Brasília, Belém, Maceió, Goiânia, Florianópolis, Vitória, Ribeirão Preto",
            "Bjørn Sørensen, Jørgen Kjær, Åse Håkonsen, Øystein Bråten, Märta Sjöström, Þór Jónsson",
            "Malmö, Västerås, Göteborg, Tromsø, Ålesund, Jyväskylä, Hämeenlinna, Kópavogur, Reykjavík",
            "Antonín Dvořák, Jiří Černý, Růžena Šťastná, Václav Němec, Plzeň, Ústí, Žďár, Třebíč",
            "Łukasz Wałęsa, Zbigniew Żółć, Małgorzata Wójcik, Łódź, Gdańsk, Kraków, Świętokrzyski",
            "Señor Muñoz Ibáñez, Peña, Núñez, Logroño, A Coruña, Cádiz, Málaga, Córdoba",
            // Danh mục hãng, vật liệu.
            "Sika® Jotun® Dulux® Hörmann Geberit® Grohe® Häfele Blum® Würth® Kärcher® Nippon©",
            "Vật tư nhập: Saint-Gobain Weber®, Lafarge Béton, Schüco, Reynaers, Dörken, Møller",
            "Gạch Đồng Tâm®, thép Hòa Phát®, sơn Kova©, kính Viglacera®, xi măng Hà Tiên®",
            "STT | Hãng | Häfele® | Würth® | Lefèvre | Møller | Sörensen | Dörken",
            // Ký hiệu, đơn vị, công thức.
            "Ø8 Ø10 Ø12 Ø14 Ø16 ØA ØB ØC ±0,00 m² m³ µm µ °C ×2 4×6 ÷ ½ ¼ ¾",
            "Ống ØN110, ØT90, ØxL = 60×3000; sai số ±2 mm; diện tích 25 m²; thể tích 3 m³; 45°",
            "M = q·l²/8; N = n·m + t·n + b·n + c·m (kN·m); σ = M/W; h·b³/12; α×β÷γ",
            "F = m·a; P = U·I; Q = c·m·Δt; V = a·b·h; W = b·h²/6; µ ≤ 0,3; R ≥ 5 N·mm",
            "Lớp phủ 80µm ±5µm; dòng 30µA; tụ 10µF; 2µs; 5µg/m³; λ = 0,04 W·m⁻¹·K⁻¹",
            "§5.2 ¶3 · №7 « loại A » £ € ¥ ¤ ¦ ¨ ¯ ´ ¸ ª º ¹ ² ³ ¼ ½ ¾ ¿ ¡ × ÷ ¬",
            // Ký hiệu đường kính và đơn vị viết hoa (chủ dự án chốt 22/12/2026). Viết thẳng ký tự: net48 và net10 đổi "µ" sang chữ
            // hoa khác nhau.
            "ỐNG ØA ØC DÀY 5 µM",
            "Ø8 Ø10 Ø12 Ø14 Ø16 ØA ØB ØC ±0,00 M² M³ µM µ °C ×2 4×6 ÷ ½ ¼ ¾",
            "ØA1 ØD20 ØB2 ØN100 ØC ØE: 5 µM, 30 µA, 10 µF, 2 µS, 5 µG, 3 µL, 4 µH, 6 µN, 7 µW, 8 µT, 9 µV",
            "ĐƯỜNG KÍNH ØA | ØB | ØC | 2 µPA | 3 µMOL | 4 µRAD | 5 µPa",
            // Ký hiệu kỹ thuật kèm một chữ cái (mục 16 dòng 8).
            "Bu lông 4×M16, 6×M20, 8×M24",
            "Cáp 3×C10 3×C16 3×C25",
            "Thép 2×T12 2×T16 2×T20",
            "Nhịp 3÷A 4÷A 5÷A",
            "Ren ½N ¾N ¼N",
            "Dung sai ±A ±N ±C, ±0,5",
            "4×a 6×a 8×a",
            "®A ®B ®C ®N",
            "¼ ½ ¾ A½ B¾ C¼",
            "4×M16 ±N ®A 3÷A ½N ©M ¶A «B» N° ²A ³B ·C",
        };

        private static readonly string[] Good =
        {
            "Cộng hòa xã hội chủ nghĩa Việt Nam", "Tường bao ngoài dày 220, tường ngăn dày 110.",
            "Chiều cao tầng một là 3600, các tầng còn lại 3300.", "Sàn bê tông cốt thép đổ tại chỗ, mác 250.",
            "Toàn bộ cửa đi dùng gỗ nhóm ba, sơn màu nâu.", "Ghi chú: kích thước tính đến tim tường.",
        };

        /// <summary>Dòng được mã hoá TCVN3 / VNI rồi chèn vào file tốt; dòng nào cũng từ 4 tiếng.</summary>
        private static readonly string[] Inserted =
        {
            "Cộng hòa xã hội chủ nghĩa Việt Nam", "Độc lập - Tự do - Hạnh phúc",
            "Tường bao ngoài dày 220, tường ngăn dày 110.", "Chiều cao tầng một là 3600, các tầng còn lại 3300.",
            "Sàn bê tông cốt thép đổ tại chỗ, mác 250.", "Toàn bộ cửa đi dùng gỗ nhóm ba, sơn màu nâu.",
            "Lưới trục đặt tên bằng chữ theo phương đứng.", "Cao độ hoàn thiện nền tầng trệt cao hơn sân 450.",
            "Mái dốc hai phía, lợp ngói đỏ, độ dốc ba mươi phần trăm.", "Ghi chú: kích thước tính đến tim tường.",
            "Bản vẽ kiến trúc phần móng và kết cấu.", "Chủ đầu tư phê duyệt trước khi thi công.",
            "Nhà vệ sinh lát gạch chống trượt, hạ cốt 50.", "Cầu thang rộng 900, bậc cao 170, mặt bậc 260.",
            "Hệ thống thoát nước mưa đi ngầm trong hộp kỹ thuật.", "Vật liệu hoàn thiện theo bảng thống kê kèm theo.",
            "Đơn vị tư vấn thiết kế chịu trách nhiệm về bản vẽ.", "Lan can ban công cao 1100, chấn song thép hộp.",
            "Mặt đứng chính quay về hướng nam, có ô văng che nắng.", "Quy định đặt ký hiệu phòng và đánh số cửa sổ.",
        };

        [Fact]
        public void TrickyLines_AreNeverSuspect_AloneOrInsideAGoodFile()
        {
            string good = string.Join("\n", Enumerable.Repeat(string.Join("\n", Good), 10));
            var wrong = new List<string>();
            List<string> lines = Tricky.Concat(Tricky.Select(l => l.ToUpperInvariant())).Concat(Good).ToList();
            foreach (string line in lines)
            {
                foreach (string text in new[] { line, good + "\n" + line + "\n" + good, string.Join("\n", Enumerable.Repeat(line, 30)) })
                {
                    if (Suspect(text) || Detector.IsSuspect(text, true, CancellationToken.None))
                    {
                        wrong.Add(line);
                        break;
                    }
                }
            }

            _output.WriteLine("Báo nhầm theo dòng: " + wrong.Count + "/" + lines.Count);
            Assert.True(wrong.Count == 0, string.Join(" // ", wrong));
            Assert.False(Suspect(string.Join("\n", Tricky)));
            Assert.False(Suspect(string.Join(" | ", Tricky)));
        }

        /// <summary>
        /// Câu TCVN3 thật, viết thẳng ký tự: "µ" là "à", "§" là "Đ", "×" là "ì", "®" là "đ", "·" là "ã". Luật bỏ ký hiệu kỹ thuật
        /// không được làm lọt các câu này.
        /// </summary>
        [Theory]
        [InlineData("B¶ MA TÝT Vµ S¥N MéT N¦íC LãT, HAI N¦íC PHñ.")]
        [InlineData("§µI CäC §ÆT S¢U MéT MÐT SO VíI MÆT §ÊT.")]
        [InlineData("èNG THO¸T N¦íC M¦A §¦êNG KÝNH 114 §I TRONG HéP.")]
        [InlineData("RANH §ÊT Vµ Lé GIíI THEO GIÊY PHÐP §¦îC CÊP.")]
        [InlineData("KÝCH TH¦íC TÝNH §ÕN TIM TRôC, §¥N VÞ Lµ MI LI MÐT.")]
        [InlineData("§¬n gi¸ ®· gåm vËn chuyÓn vµ l¾p ®Æt.")]
        [InlineData("V× sao g× còng ®· ®o ®¹c ®Çy ®ñ.")]
        public void RealLegacySentences_WithThoseSymbols_AreStillCaught(string line)
        {
            string good = string.Join("\n", Enumerable.Repeat(string.Join("\n", Good), 5));
            Assert.True(Suspect(line), line);
            Assert.True(Suspect(good + "\n" + line + "\n" + good), line);
        }

        /// <summary>Khoảng trục, kích thước: "×", "÷" đứng đầu tiếng hay dạng chữ, dấu, chữ HOA (mục 16 dòng 9).</summary>
        private static readonly string[] Dimensions =
        {
            "Trục B÷C, M÷N, T÷P", "Kích thước B×T, D×C", "Kích thước B×T, D×C, M×N", "3×CH, 4×NG", "3×CH, 4×NG, 5×NH",
            "Bu lông 4×M16, 6×M20, 8×M24", "nhịp 3÷a 4÷b",
        };

        [Fact]
        public void DimensionLines_AreNeverSuspect_EvenAWholeFileOfThem()
        {
            string good = string.Join("\n", Enumerable.Repeat(string.Join("\n", Good), 5));
            var texts = new List<string> { string.Join("\n", Dimensions), string.Join(" | ", Dimensions) };
            foreach (string line in Dimensions)
            {
                string many = string.Join("\n", Enumerable.Repeat(line, 100));
                texts.AddRange(new[] { line, good + "\n" + line + "\n" + good, many, good + "\n" + many + "\n" + good });
            }

            foreach (string text in texts)
            {
                Assert.False(Suspect(text), text);
                Assert.False(Detector.IsSuspect(text, true, CancellationToken.None), text);
            }
        }

        [Theory]
        [InlineData("Khe lón gi÷a hai khèi nhµ réng 50.")]
        [InlineData("KHE LóN GI÷A HAI KHèI NHµ RéNG 50.")]
        public void ALineNeedingTheDivisionSign_IsStillCaughtInAGoodFile(string line)
        {
            string good = string.Join("\n", Enumerable.Repeat(string.Join("\n", Good), 5));
            Assert.True(Suspect(good + "\n" + line + "\n" + good), line);
        }

        [Theory]
        [InlineData("V÷a m¸c 75")] // chữ, dấu, chữ thường: vẫn là căn cứ
        [InlineData("§×N §×M nhµ")] // đúng dạng kích thước nhưng còn ký tự font cũ khác: xét theo ký tự đó
        public void ShortLegacyText_WithThoseSigns_IsStillCaught(string line) => Assert.True(Suspect(line), line);

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void OneToThreeLegacyLines_AreCaught_AnywhereInAGoodFile(bool vni)
        {
            Func<string, string> encode = vni ? (Func<string, string>)LegacyFontTests.ToVni : LegacyFontTests.ToTcvn;
            List<string> good = Enumerable.Repeat(Good, 10).SelectMany(x => x).ToList(); // 60 dòng tốt
            var caught = new int[4];
            var tried = new int[4];
            var missed = new HashSet<string>();
            foreach (int count in new[] { 1, 2, 3 })
            {
                for (int start = 0; start < Inserted.Length; start++)
                {
                    List<string> bad = Enumerable.Range(start, count).Select(i => Inserted[i % Inserted.Length]).ToList();
                    for (int position = 0; position <= good.Count; position += 6)
                    {
                        var lines = new List<string>(good);
                        lines.InsertRange(position, bad.Select(encode));
                        tried[count]++;
                        if (Suspect(string.Join("\n", lines)))
                        {
                            caught[count]++;
                        }
                        else if (count == 1)
                        {
                            missed.Add(bad[0]);
                        }
                    }
                }
            }

            _output.WriteLine((vni ? "VNI" : "TCVN3") + " chèn 1/2/3 dòng: " + caught[1] + "/" + tried[1] + ", " + caught[2] + "/" + tried[2] + ", " + caught[3] + "/" + tried[3]);
            _output.WriteLine("Dòng đơn lọt (" + missed.Count + "/" + Inserted.Length + "): " + string.Join(" // ", missed));
            // Từ 2 dòng: bắt hết. Một dòng đơn: với mức chốt 3 tiếng nghi, 1 dấu hiệu mạnh thì 20 câu mẫu này không câu nào lọt.
            Assert.Equal(tried[2], caught[2]);
            Assert.Equal(tried[3], caught[3]);
            Assert.Empty(missed);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ALegacyCellOrTableRow_IsCaught(bool vni)
        {
            Func<string, string> encode = vni ? (Func<string, string>)LegacyFontTests.ToVni : LegacyFontTests.ToTcvn;
            string rows = string.Join("\n", Enumerable.Range(1, 40).Select(i => i + ": " + Good[i % Good.Length] + " | " + Good[(i + 1) % Good.Length] + " |"));
            const string Cell = "Toàn bộ cửa đi dùng gỗ nhóm ba, sơn màu nâu";

            // Một ô font cũ trong một hàng mà các ô kia là tiếng Việt đúng và dài hơn.
            string row = "41: " + string.Join(" | ", Good) + " | " + encode(Cell) + " |";
            Assert.True(Suspect(rows + "\n" + row + "\n" + rows));
            Assert.True(Suspect(rows + "\r\n" + encode(Cell) + "\r\n" + rows));
        }

        [Fact]
        public void TwentyMillionCharacters_AndOneEndlessLine_StayLinear()
        {
            const string Sentence = "Tường bao ngoài dày hai trăm hai mươi | ";
            string Big(int chars, string end) => string.Concat(Enumerable.Repeat(Sentence + end, chars / (Sentence.Length + end.Length)));
            TimeSpan Time(string text)
            {
                var watch = Stopwatch.StartNew();
                Assert.False(Suspect(text));
                return watch.Elapsed;
            }

            foreach (string end in new[] { "\n", string.Empty })
            {
                TimeSpan large = Time(Big(20_000_000, end));
                _output.WriteLine((end.Length == 0 ? "Một dòng" : "Nhiều dòng") + " 20 triệu: " + large.TotalMilliseconds + " ms");
                Assert.True(large < TimeSpan.FromSeconds(40), large.ToString());
            }

            Assert.True(Time(new string('é', 20_000_000)) < TimeSpan.FromSeconds(40));
        }
    }
}
