using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using AIchatREVIT.Chat.Markdown;
using AIchatREVIT.Chat.Theming;

namespace AIchatREVIT.Chat.Controls
{
    /// <summary>
    /// Hiện danh sách khối markdown (đã phân tích ở AIchatREVIT.Chat.Core) bằng TextBlock và ô mã chỉ đọc.
    /// Màu, phông, khoảng cách gọi bằng khoá theme nên đổi sáng / tối ngay. Liên kết chỉ hiện chữ, không bấm được.
    /// </summary>
    public sealed class MarkdownView : ContentControl
    {
        public static readonly DependencyProperty BlocksProperty = DependencyProperty.Register(
            nameof(Blocks),
            typeof(IReadOnlyList<MarkdownBlock>),
            typeof(MarkdownView),
            new PropertyMetadata(null, (d, _) => ((MarkdownView)d).Rebuild()));

        public MarkdownView()
        {
            Focusable = false;
            IsTabStop = false;
        }

        public IReadOnlyList<MarkdownBlock>? Blocks
        {
            get => (IReadOnlyList<MarkdownBlock>?)GetValue(BlocksProperty);
            set => SetValue(BlocksProperty, value);
        }

        private void Rebuild()
        {
            var panel = new StackPanel();
            IReadOnlyList<MarkdownBlock>? blocks = Blocks;
            if (blocks != null)
            {
                for (int i = 0; i < blocks.Count; i++)
                {
                    FrameworkElement element = CreateBlock(blocks[i]);
                    if (i < blocks.Count - 1)
                    {
                        element.SetResourceReference(MarginProperty, ThemeKeys.BlockMargin);
                    }

                    panel.Children.Add(element);
                }
            }

            Content = panel;
        }

        private static FrameworkElement CreateBlock(MarkdownBlock block)
        {
            switch (block.Kind)
            {
                case MarkdownBlockKind.Heading:
                    TextBlock heading = CreateText(block.Inlines);
                    heading.SetResourceReference(TextBlock.FontWeightProperty, ThemeKeys.StrongFontWeight);
                    heading.SetResourceReference(TextBlock.FontSizeProperty, HeadingSizeKey(block.Level));
                    return heading;

                case MarkdownBlockKind.ListItem:
                    return CreateListItem(block);

                case MarkdownBlockKind.CodeBlock:
                    return CreateCodeBlock(block);

                default:
                    return CreateText(block.Inlines);
            }
        }

        private static string HeadingSizeKey(int level)
        {
            switch (level)
            {
                case 1:
                    return ThemeKeys.Heading1FontSize;
                case 2:
                    return ThemeKeys.Heading2FontSize;
                default:
                    return ThemeKeys.Heading3FontSize;
            }
        }

        private static FrameworkElement CreateListItem(MarkdownBlock block)
        {
            var grid = new Grid
            {
                // Lùi vào theo mức của danh sách; số lấy từ file theme.
                Margin = new Thickness(block.Level * RevitTheme.ListIndentPerLevel, 0, 0, 0),
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(RevitTheme.ListMarkerWidth, GridUnitType.Pixel) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var marker = new TextBlock { Text = block.Marker };
            Grid.SetColumn(marker, 0);
            grid.Children.Add(marker);

            TextBlock content = CreateText(block.Inlines);
            Grid.SetColumn(content, 1);
            grid.Children.Add(content);
            return grid;
        }

        private static FrameworkElement CreateCodeBlock(MarkdownBlock block)
        {
            var text = new TextBox { Text = block.Code };
            text.SetResourceReference(StyleProperty, "CR.CodeTextBox");

            var border = new Border { Child = text, SnapsToDevicePixels = true };
            border.SetResourceReference(Border.BackgroundProperty, ThemeKeys.CodeBackground);
            border.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.CodeBorder);
            border.SetResourceReference(Border.BorderThicknessProperty, ThemeKeys.BorderThickness);
            border.SetResourceReference(Border.PaddingProperty, ThemeKeys.CodePadding);
            return border;
        }

        private static TextBlock CreateText(IReadOnlyList<MarkdownInline> inlines)
        {
            var textBlock = new TextBlock { TextWrapping = TextWrapping.Wrap };
            foreach (MarkdownInline inline in inlines)
            {
                switch (inline.Kind)
                {
                    case MarkdownInlineKind.LineBreak:
                        textBlock.Inlines.Add(new LineBreak());
                        break;

                    case MarkdownInlineKind.Code:
                        var code = new Run(inline.Text);
                        code.SetResourceReference(TextElement.FontFamilyProperty, ThemeKeys.CodeFont);
                        code.SetResourceReference(TextElement.BackgroundProperty, ThemeKeys.CodeBackground);
                        ApplyEmphasis(code, inline);
                        textBlock.Inlines.Add(code);
                        break;

                    default:
                        var run = new Run(inline.Text);
                        ApplyEmphasis(run, inline);
                        textBlock.Inlines.Add(run);
                        break;
                }
            }

            return textBlock;
        }

        private static void ApplyEmphasis(Run run, MarkdownInline inline)
        {
            if (inline.Bold)
            {
                // Độ đậm lấy từ file theme (như tiêu đề và nhãn "Bạn" / "Trợ lý"), không viết cứng.
                run.SetResourceReference(TextElement.FontWeightProperty, ThemeKeys.StrongFontWeight);
            }

            if (inline.Italic)
            {
                run.FontStyle = FontStyles.Italic;
            }
        }
    }
}
