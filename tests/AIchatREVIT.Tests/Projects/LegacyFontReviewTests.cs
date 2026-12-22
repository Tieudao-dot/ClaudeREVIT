using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// TM2, bước test độc lập lượt hai: canh báo nhầm trên mẫu tự viết (ngoại ngữ, chữ hoa có dấu, ký hiệu, công thức, đường
    /// dẫn) và ranh giới của cách xét từng dòng.
    /// </summary>
    public sealed class LegacyFontReviewTests
    {
        private static readonly LegacyFontDetector Detector = new LegacyFontDetector();

        private static bool Suspect(string text, bool declared = false) => Detector.IsSuspect(text, declared, CancellationToken.None);

        private static readonly string Half = string.Join("\n", Enumerable.Repeat(
            "Cộng hòa xã hội chủ nghĩa Việt Nam\nTường bao ngoài dày 220, tường ngăn dày 110.\nSàn bê tông cốt thép đổ tại chỗ, mác 250.\n"
            + "Toàn bộ cửa đi dùng gỗ nhóm ba, sơn màu nâu.\nGhi chú: kích thước tính đến tim tường.", 6));

        private static string Inside(string line) => Half + "\n" + line + "\n" + Half;

        private static readonly string[] MustRead =
        {
            "The contractor shall verify all dimensions on site before fabrication.",
            "Reinforced concrete slab, 150 mm thick, grade C30/37 with mesh A393.",
            "Door schedule: D01 900x2100, D02 800x2100, window W03 1200x1400.",
            "Les façades côté sud sont protégées par des brise-soleil en aluminium.",
            "L'épaisseur de l'isolant est de 120 mm ; à vérifier auprès de l'ingénieur.",
            "Coût prévisionnel : 1 250 € HT, août à décembre, goûter à côté.",
            "Dämmung der Außenwände: Stärke 160 mm, Wärmeleitfähigkeit geprüft.",
            "Die Türöffnungen sind für Rollstühle ausgeführt, Höhe über dem Estrich.",
            "Größe, Maßstab, Fußboden, Schallschutz, Lüftungsöffnung.",
            "La ejecución de la cimentación se realizará según el diseño aprobado por el señor arquitecto.",
            "Año 2026: pequeñas modificaciones en la instalación eléctrica del baño.",
            "A instalação elétrica não está concluída; são três pavimentos com sótão.",
            "Fundações em betão armado, pé-direito de 2,70 m, até à cobertura.",
            "Yttervägg med isolering, dörröppning 900 mm, målad på båda sidor.",
            "Bærende vægge i beton, gulvvarme på første sal, højde målt fra færdigt gulv.",
            "Þak og veggir úr steinsteypu, hæð miðuð við gólf.",
            "Søjler og bjælker udføres i stål; se tegning nr. 4.",
            "Il solaio è in latero-cemento, l'altezza è già definita, però va verificata.",
            "Ściany nośne z cegły, stropy żelbetowe, więźba dachowa drewniana.",
            "Základová deska z železobetonu, tloušťka 250 mm, výztuž podle výkresu.",
            "Ø110 uPVC, Ø8@200, ±0.000, +3.600, -0,450, 45°, 25 m², 3 m³, 80 µm, 2×4, ½\", ¾\".",
            "M16×60 8.8, S355JR, I200×100×5,5×8, L50×50×5, C150×50×20×2,0, HEB 300.",
            "σ = N/A ≤ [σ]; τ = Q·S/(I·b); M = q·l²/8 ≈ 12,5 kN·m",
            "C:\\Du an\\Nha o\\Ban ve\\KC-01.dwg  D:/Projects/2026/TM.pdf \\\\server\\share\\hồ sơ.xlsx",
            "https://example.com/a?b=1&c=%C3%A9#mục",
            "=SUM(B2:B10)*1,1  =IF(A1>0;\"Đạt\";\"Không\")  ROUND(x×y÷2; 3)",
            "Cong trinh nha o rieng le, tuong bao day 220, san be tong cot thep.",
            "Bang khoi luong thep mong: Ø10, Ø12, Ø16.",
            "AutoCAD® 2025 · Revit™ · Windows© · SketchUp®",
            "• Đầu mục một ▪ đầu mục hai ► đầu mục ba ✓ ✗ → ← ↔ ≥ ≤ ≠",
            "§ 5.2 ¶ 3 † ‡ ¤ ¥ £ ¢ ¦ ¬ ¯ ´ ¨ ¸ º ª ¿ ¡ « » ‹ ›",
            "1/2 ¼ ½ ¾ ¹ ² ³ µ ± × ÷ ° ‰ № ℃ Ω Δ α β γ φ π",
            "Ký hiệu: Đ1, S2, W3, WC, VK, BTCT, M250, B20, CB300-V, SD390.",
            "Zürich, Genève, São Paulo, Malmö, Łódź, Kraków, Reykjavík, Ærø.",
            "Øvre og nedre flens på bjælken; Åben dør; Ærlig talt.",
            "naïve Noël Citroën maïs aïeul Moët ambiguë",
            "João, Conceição, informações, opções, ações, mãos, pães, limões.",
            "Müller, Schäfer, Köhler, Jürgen, Björn, Håkan, Sørensen, François, Hélène.",
            "jalousie à côté du bâtiment où l'île déjà prête sèche à côté",
            "Año nuevo, niño, mañana, señal, diseño, cañería, peldaño, baño, tamaño.",
            "Señalización y peldaños: diseño de cañerías para baños pequeños.",
            "Ñandú, piñón, muñón, riñón, añil, leña, uña.",
            "Öl, Ähre, Übung, möbliert, Höhenmaß, Türschlösser, Kühlräume, Fön",
            "Ça va très bien, façade reçue, garçon, leçon, maçonnerie.",
            "Maçonnerie en pierre ; reçu du maçon ; façon de façonner la façade.",
            "ÄUSSERE WÄNDE, ÖFFNUNGEN UND TÜRSTÜRZE PRÜFEN",
            "ÉLÉVATION CÔTÉ JARDIN – DÉTAIL DE L'ACROTÈRE",
            "CIMENTACIÓN, DRENAJE Y PEQUEÑAS MODIFICACIONES ELÉCTRICAS",
            "FUNDAÇÕES, INSTALAÇÕES E INSPEÇÃO DAS VEDAÇÕES",
            "SØYLER, BJÆLKER OG VÆGGE – SE TEGNING",
            "YTTERVÄGGAR, DÖRRÖPPNINGAR OCH FÖNSTERBLECK",
            "ZÁKLADOVÁ DESKA – VÝZTUŽ A TLOUŠŤKA PODLE VÝKRESU",
            "ŚCIANY NOŚNE, WIĘŹBA DACHOWA I ŁAWY FUNDAMENTOWE",
            "DÖŞEME KALINLIĞI, ÇATI EĞİMİ VE YAĞMUR OLUĞU",
            "ÞAK OG VEGGIR ÚR STEINSTEYPU, HÆÐ MIÐUÐ VIÐ GÓLF",
            "Sika® Jotun® Dulux® Hörmann Geberit® Häfele Würth® Kärcher® Nippon©",
            "STT | Hãng | Häfele® | Würth® | Lefèvre | Møller",
            "M = q·l²/8; N = n·m + t·n + b·n (kN·m); σ = M/W; h·b³/12",
            "Lớp phủ 80 µm ±5 µm; dòng 30 µA; 5 µg/m³; λ = 0,04 W·m⁻¹·K⁻¹",
            "Ø8 Ø10 Ø12 ØA ØB ±0,000 m² m³ 4×6 ÷ ½ ¼ ¾ §5 №7",
            "Ống ØN110, ØT90, ØxL = 60×3000; sai số ±2 mm; 45°",
            "p = F/A [N/mm²]; µ·N ≤ R; γ·h·B²; α×β÷γ; Δt·c·m",
            "© 2026 ACME® GmbH & Co. KG · Straße 5 · D-80331 München",
        };

        [Fact]
        public void ForeignCapitalsSymbolsAndFormulas_AreNeverSuspect()
        {
            var wrong = new List<string>();
            foreach (string line in MustRead.Concat(MustRead.Select(l => l.ToUpperInvariant())).Concat(MustRead.Select(l => l.Normalize(NormalizationForm.FormD))))
            {
                if (Suspect(line) || Suspect(Inside(line)) || Suspect(Inside(line), true))
                {
                    wrong.Add(line);
                }
            }

            Assert.True(wrong.Count == 0, string.Join(" // ", wrong));
            Assert.False(Suspect(string.Join("\n", MustRead)));
        }

        // Tiếng TCVN3 nghi: "c\u00ABng" (công), "kh\u00ABng" (không) có dấu hiệu mạnh; "ch\u00F1" (chủ), "v\u00EDi" (với) không.
        // Ba con số 3 tiếng / 1 dấu hiệu mạnh / 60% đổi thì sửa các dòng dưới đây theo.
        [Theory]
        [InlineData("c\u00ABng kh\u00ABng ch\u00F1 v\u00EDi", true)] // 4 nghi, 2 mạnh
        [InlineData("c\u00ABng kh\u00ABng ch\u00F1", true)] // 3 nghi: vừa đủ
        [InlineData("c\u00ABng kh\u00ABng", false)] // 2 nghi
        [InlineData("c\u00ABng ch\u00F1 v\u00EDi ch\u00F1", true)] // 1 mạnh: vừa đủ
        [InlineData("ch\u00F1 v\u00EDi ch\u00F1 v\u00EDi", false)] // không dấu hiệu mạnh
        [InlineData("c\u00ABng kh\u00ABng ch\u00F1 v\u00EDi nền cột", true)] // 4 trên 6 tiếng có dấu
        [InlineData("c\u00ABng kh\u00ABng ch\u00F1 v\u00EDi nền cột dầm", false)] // 4 trên 7: dưới 60%
        [InlineData("c\u00ABng kh\u00ABng\nch\u00F1 v\u00EDi", false)] // hai dòng không cộng vào nhau
        [InlineData("c\u00ABng kh\u00ABng\rch\u00F1 v\u00EDi", false)]
        [InlineData("c\u00ABng kh\u00ABng\u2028ch\u00F1 v\u00EDi", false)]
        [InlineData("c\u00ABng kh\u00ABng\u2029ch\u00F1 v\u00EDi", false)]
        [InlineData("c\u00ABng kh\u00ABng | ch\u00F1 v\u00EDi", true)] // hai ô của một dòng thì cộng
        [InlineData("nền cột dầm sàn mái | c\u00ABng kh\u00ABng ch\u00F1 v\u00EDi | nền cột", true)] // riêng một ô tự đủ
        [InlineData("k\u00DDch t\u00DDnh k\u00DDch t\u00DDnh", true)] // chữ hoa có dấu giữa tiếng
        [InlineData("m\u00B7n t\u00B7n b\u00B7n c\u00B7m h\u00B7n l\u00B7m", false)] // tích hai ký hiệu trong công thức
        public void OneLineInAGoodFile(string line, bool suspect)
        {
            Assert.False(Suspect(Half));
            Assert.Equal(suspect, Suspect(Inside(line)));
        }

        [Fact]
        public void TheLastLineWithoutNewline_IsAlsoJudged() =>
            Assert.True(Suspect(Half + "\n" + Half + "\nc\u00ABng kh\u00ABng ch\u00F1 v\u00EDi"));
    }
}
