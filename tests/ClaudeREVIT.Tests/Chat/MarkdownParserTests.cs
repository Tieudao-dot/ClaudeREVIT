using System.Collections.Generic;
using System.Linq;
using ClaudeREVIT.Chat.Markdown;
using Xunit;

namespace ClaudeREVIT.Tests.Chat
{
    /// <summary>Bộ đọc markdown tự viết của khung chat (giai đoạn 1).</summary>
    public sealed class MarkdownParserTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("\n\n  \n")]
        public void Empty_GivesNoBlocks(string? text)
        {
            Assert.Empty(MarkdownParser.Parse(text));
        }

        [Fact]
        public void Paragraphs_AreSplitByBlankLines_AndKeepLineBreaks()
        {
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("dòng một\ndòng hai\n\nđoạn hai");

            Assert.Equal(2, blocks.Count);
            Assert.All(blocks, b => Assert.Equal(MarkdownBlockKind.Paragraph, b.Kind));
            Assert.Equal(
                new[] { MarkdownInline.Plain("dòng một"), MarkdownInline.Break(), MarkdownInline.Plain("dòng hai") },
                blocks[0].Inlines);
            Assert.Equal(new[] { MarkdownInline.Plain("đoạn hai") }, blocks[1].Inlines);
        }

        [Fact]
        public void WindowsLineEndings_AreHandled()
        {
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("a\r\nb\r\n\r\nc");
            Assert.Equal(2, blocks.Count);
            Assert.Equal(3, blocks[0].Inlines.Count);
        }

        [Theory]
        [InlineData("# Một", 1, "Một")]
        [InlineData("## Hai ##", 2, "Hai")]
        [InlineData("### Ba", 3, "Ba")]
        [InlineData("###### Sáu", 3, "Sáu")]
        public void Headings_AreDetected_AndCappedAtLevel3(string text, int level, string content)
        {
            MarkdownBlock block = Assert.Single(MarkdownParser.Parse(text));
            Assert.Equal(MarkdownBlockKind.Heading, block.Kind);
            Assert.Equal(level, block.Level);
            Assert.Equal(new[] { MarkdownInline.Plain(content) }, block.Inlines);
        }

        [Fact]
        public void HashWithoutSpace_IsNotHeading()
        {
            MarkdownBlock block = Assert.Single(MarkdownParser.Parse("#123 không phải tiêu đề"));
            Assert.Equal(MarkdownBlockKind.Paragraph, block.Kind);
        }

        [Fact]
        public void BulletList_WithNesting()
        {
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("- một\n* hai\n  - hai a\n    + hai a i\n+ ba");

            Assert.Equal(5, blocks.Count);
            Assert.All(blocks, b => Assert.Equal(MarkdownBlockKind.ListItem, b.Kind));
            Assert.All(blocks, b => Assert.Equal(MarkdownParser.BulletMarker, b.Marker));
            Assert.Equal(new[] { 0, 0, 1, 2, 0 }, blocks.Select(b => b.Level));
            Assert.Equal("hai a i", Assert.Single(blocks[3].Inlines).Text);
        }

        [Fact]
        public void OrderedList_KeepsNumbers()
        {
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("1. Vẽ lưới trục\n2) Dựng tường\n10. Đặt cửa");
            Assert.Equal(new[] { "1.", "2)", "10." }, blocks.Select(b => b.Marker));
            Assert.Equal("Dựng tường", Assert.Single(blocks[1].Inlines).Text);
        }

        [Fact]
        public void ListItem_ContinuationLine_StaysInSameItem()
        {
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("- dòng đầu\n  dòng tiếp\n- mục hai");
            Assert.Equal(2, blocks.Count);
            Assert.Equal(
                new[] { MarkdownInline.Plain("dòng đầu"), MarkdownInline.Break(), MarkdownInline.Plain("dòng tiếp") },
                blocks[0].Inlines);
        }

        [Fact]
        public void ParagraphThenList_AreSeparateBlocks()
        {
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("Các bước:\n- một\n- hai\n\nXong.");
            Assert.Equal(
                new[] { MarkdownBlockKind.Paragraph, MarkdownBlockKind.ListItem, MarkdownBlockKind.ListItem, MarkdownBlockKind.Paragraph },
                blocks.Select(b => b.Kind));
        }

        [Theory]
        [InlineData("**đậm** chữ")]
        [InlineData("*nghiêng*")]
        [InlineData("-5 độ")]
        [InlineData("--- ")]
        public void TextStartingWithMarkerCharacters_IsNotList(string text)
        {
            Assert.DoesNotContain(MarkdownParser.Parse(text), b => b.Kind == MarkdownBlockKind.ListItem);
        }

        [Fact]
        public void CodeFence_KeepsContentVerbatim_WithLanguage()
        {
            string text = "Mã:\n```csharp\nvar x = 1;  \n\n  **không đậm**\n```\nSau.";
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse(text);

            Assert.Equal(3, blocks.Count);
            MarkdownBlock code = blocks[1];
            Assert.Equal(MarkdownBlockKind.CodeBlock, code.Kind);
            Assert.Equal("csharp", code.Language);
            Assert.Equal("var x = 1;  \n\n  **không đậm**", code.Code);
        }

        [Fact]
        public void UnclosedCodeFence_StillRendersAsCode()
        {
            // Câu trả lời đang hiện dần: khối mã chưa đóng.
            MarkdownBlock code = Assert.Single(MarkdownParser.Parse("```\nđang gõ"));
            Assert.Equal(MarkdownBlockKind.CodeBlock, code.Kind);
            Assert.Equal("đang gõ", code.Code);
        }

        [Fact]
        public void TildeFence_AndLongerFence_Work()
        {
            MarkdownBlock tilde = Assert.Single(MarkdownParser.Parse("~~~\na\n~~~"));
            Assert.Equal("a", tilde.Code);

            MarkdownBlock longer = Assert.Single(MarkdownParser.Parse("````\n```\n````"));
            Assert.Equal("```", longer.Code);
        }

        [Fact]
        public void IndentedFence_RemovesFenceIndent()
        {
            MarkdownBlock code = Assert.Single(MarkdownParser.Parse("  ```\n  a\n    b\n  ```"));
            Assert.Equal("a\n  b", code.Code);
        }

        [Fact]
        public void Inline_BoldItalicCode()
        {
            IReadOnlyList<MarkdownInline> inlines = MarkdownParser.ParseInlines("a **đậm** b *nghiêng* c `mã` d __đậm2__ _ng2_");

            Assert.Equal(
                new[]
                {
                    MarkdownInline.Plain("a "),
                    new MarkdownInline(MarkdownInlineKind.Text, "đậm", bold: true),
                    MarkdownInline.Plain(" b "),
                    new MarkdownInline(MarkdownInlineKind.Text, "nghiêng", italic: true),
                    MarkdownInline.Plain(" c "),
                    new MarkdownInline(MarkdownInlineKind.Code, "mã"),
                    MarkdownInline.Plain(" d "),
                    new MarkdownInline(MarkdownInlineKind.Text, "đậm2", bold: true),
                    MarkdownInline.Plain(" "),
                    new MarkdownInline(MarkdownInlineKind.Text, "ng2", italic: true),
                },
                inlines);
        }

        [Fact]
        public void Inline_NestedEmphasis()
        {
            IReadOnlyList<MarkdownInline> inlines = MarkdownParser.ParseInlines("*nghiêng **cả hai** nghiêng*");
            Assert.Equal(
                new[]
                {
                    new MarkdownInline(MarkdownInlineKind.Text, "nghiêng ", italic: true),
                    new MarkdownInline(MarkdownInlineKind.Text, "cả hai", bold: true, italic: true),
                    new MarkdownInline(MarkdownInlineKind.Text, " nghiêng", italic: true),
                },
                inlines);
        }

        [Theory]
        [InlineData("2 * 3 * 4 = 24")]
        [InlineData("**chưa đóng")]
        [InlineData("`chưa đóng")]
        [InlineData("tên_file_dài.txt")]
        [InlineData("a * b")]
        public void Inline_UnmatchedMarkers_StayLiteral(string text)
        {
            IReadOnlyList<MarkdownInline> inlines = MarkdownParser.ParseInlines(text);
            MarkdownInline only = Assert.Single(inlines);
            Assert.Equal(MarkdownInlineKind.Text, only.Kind);
            Assert.False(only.Bold || only.Italic);
            Assert.Equal(text, only.Text);
        }

        [Fact]
        public void Inline_CodeKeepsMarkersLiteral()
        {
            MarkdownInline code = Assert.Single(MarkdownParser.ParseInlines("`**a** _b_`"));
            Assert.Equal(MarkdownInlineKind.Code, code.Kind);
            Assert.Equal("**a** _b_", code.Text);

            MarkdownInline doubleTick = Assert.Single(MarkdownParser.ParseInlines("`` a`b ``"));
            Assert.Equal("a`b", doubleTick.Text);
        }

        [Fact]
        public void Inline_EscapedMarkers()
        {
            MarkdownInline only = Assert.Single(MarkdownParser.ParseInlines(@"\*không nghiêng\* và \`"));
            Assert.Equal("*không nghiêng* và `", only.Text);
        }

        [Fact]
        public void Inline_LinkShowsTextAndAddress()
        {
            MarkdownInline only = Assert.Single(MarkdownParser.ParseInlines("xem [tài liệu](https://example.com/a)"));
            Assert.Equal("xem tài liệu (https://example.com/a)", only.Text);
        }

        [Fact]
        public void Parse_NeverThrows_OnOddInput()
        {
            string[] samples =
            {
                "*", "**", "***", "`", "``", "```", "[", "[]()", "[a](", "\\", "#", "# ", "- ", "1.", "1. ", "_", "__a", "*a**b*",
                new string('*', 1000), new string('`', 50) + "x", "- " + new string('-', 30),
            };

            foreach (string sample in samples)
            {
                MarkdownParser.Parse(sample);
                MarkdownParser.ParseInlines(sample);
            }
        }

        [Fact]
        public void Parse_LongStreamingText_IsFastEnough()
        {
            string text = string.Join("\n", Enumerable.Repeat("- dòng **đậm** và `mã` và *nghiêng*", 2000));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse(text);
            watch.Stop();
            Assert.Equal(2000, blocks.Count);
            Assert.True(watch.ElapsedMilliseconds < 2000, "Phân tích 2000 dòng mất " + watch.ElapsedMilliseconds + " ms");
        }
    }
}
