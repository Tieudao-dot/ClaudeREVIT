using System.IO;
using System.Linq;
using System.Xml.Linq;
using AIchatREVIT.Chat;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Đợt UX 3, sửa sau ảnh CI (chốt 22/12/2026): tin dài gập đúng 12 dòng (L3), Trợ giúp chỉ cuộn bằng vùng thẻ (L4), ô chọn theo
    /// theme (L5). Phần WPF không chạy được trên máy test nên kiểm bằng cách đọc mã.
    /// </summary>
    public sealed class Ux3FixTests
    {
        private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

        private static string Source(params string[] parts) => File.ReadAllText(RepoLayout.PathOf(new[] { "src" }.Concat(parts).ToArray()));

        // ---------------- L3 ----------------

        [Theory]
        [InlineData(12, null)]
        [InlineData(13, 180.0)]
        [InlineData(500, 180.0)]
        public void LineHeight15_TwelveStayOpen_ThirteenAreCutAfterTheTwelfth(int lines, double? folded)
        {
            var paragraph = new FoldBlock(lines * 15, 0, 0, 15);
            Assert.Equal(lines, paragraph.Lines);
            Assert.Equal(folded, Ux3Layout.CollapsedHeight(new[] { paragraph }, Ux3Limits.MessageCollapseLines));
        }

        [Fact]
        public void LineHeight15_AcrossHeadingListCodeAndParagraphs()
        {
            FoldBlock[] blocks =
            {
                new FoldBlock(20 + 4, 0, 4, 20), // tiêu đề một dòng
                new FoldBlock(15 * 2 + 4, 0, 4, 15), // dòng danh sách tự xuống
                new FoldBlock(14 * 3 + 10 + 4, 5, 5 + 4, 14), // khối mã 3 dòng
                new FoldBlock(15 * 7, 0, 0, 15), // đoạn 7 dòng: còn chỗ 6
            };
            Assert.Equal(24 + 34 + 56 + 6 * 15, Ux3Layout.CollapsedHeight(blocks, 12));
        }

        [Fact]
        public void LineSpacingEstimate_WouldMissTheThirteenthLine()
        {
            // Lỗi cũ: 13 dòng cao 15 chia cho 15,96 ra 12 dòng nên không gập.
            Assert.Null(Ux3Layout.CollapsedHeight(new[] { new FoldBlock(13 * 15, 0, 0, 15.96) }, 12));
        }

        [Fact]
        public void LineHeightOf_TakesTheTallest_AndFlagsMixedFonts()
        {
            Assert.Equal(15, Ux3Layout.LineHeightOf(new[] { 15.0, 15.0 }, out bool same));
            Assert.False(same);
            Assert.Equal(16, Ux3Layout.LineHeightOf(new[] { 15.0, 16.0 }, out bool mixed));
            Assert.True(mixed);
        }

        [Fact]
        public void FoldingBody_MeasuresTheRealLine_WithFormattingModeAndDpi()
        {
            string code = Source("AIchatREVIT.Chat", "Controls", "FoldingBody.cs");
            Assert.DoesNotContain(".LineSpacing;", code);
            Assert.DoesNotContain("* family.LineSpacing", code);
            Assert.Contains("new FormattedText(", code);
            Assert.Contains("TextOptions.GetTextFormattingMode(", code);
            Assert.Contains("VisualTreeHelper.GetDpi(this).PixelsPerDip", code);
        }

        // ---------------- L4 ----------------

        [Fact]
        public void HelpPanel_HasNoScrollerOrCapOfItsOwn_AndOpensAtItsTop()
        {
            XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "HelpPanel.xaml"));
            Assert.DoesNotContain(doc.Descendants(), e => e.Name.LocalName == "ScrollViewer");
            Assert.DoesNotContain(doc.Descendants().Attributes(), a => a.Name.LocalName == "MaxHeight");
            Assert.Contains("TopCards.ScrollToVerticalOffset(panel.TransformToAncestor(content)", Source("AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
        }

        // ---------------- L5 ----------------

        [Fact]
        public void ComboBox_HasAThemedStyle_WithItsNamedParts()
        {
            XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Theming", "Styles", "RevitStyles.xaml"));
            XElement Implicit(string type) => doc.Root!.Elements().Single(e => e.Name.LocalName == "Style"
                && e.Attribute(Xaml + "Key") == null && (string?)e.Attribute("TargetType") == "{x:Type " + type + "}");
            XElement box = Implicit("ComboBox");
            Implicit("ComboBoxItem");
            foreach (string part in new[] { "PART_EditableTextBox", "PART_Popup" })
            {
                Assert.Single(box.Descendants(), e => (string?)e.Attribute(Xaml + "Name") == part);
            }

            Assert.Contains(box.Descendants(), e => e.Name.LocalName == "ItemsPresenter");
            string xaml = box.ToString();
            foreach (string key in new[] { "CR.InputBackground", "CR.InputBorder", "CR.FocusBorder", "CR.Text", "CR.TextDisabled", "CR.PanelBackground" })
            {
                Assert.Contains("{DynamicResource " + key + "}", xaml);
            }
        }
    }
}
