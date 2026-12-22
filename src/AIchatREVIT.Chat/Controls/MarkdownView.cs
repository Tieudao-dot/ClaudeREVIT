using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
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

        /// <summary>Khối mã có nút "Chép mã" (đợt UX 3, ý 2): bật cho câu trả lời.</summary>
        public static readonly DependencyProperty ShowCodeCopyProperty = DependencyProperty.Register(
            nameof(ShowCodeCopy),
            typeof(bool),
            typeof(MarkdownView),
            new PropertyMetadata(false, (d, _) => ((MarkdownView)d).Rebuild()));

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

        public bool ShowCodeCopy
        {
            get => (bool)GetValue(ShowCodeCopyProperty);
            set => SetValue(ShowCodeCopyProperty, value);
        }

        private void Rebuild()
        {
            var panel = new StackPanel();
            IReadOnlyList<MarkdownBlock>? blocks = Blocks;
            if (blocks != null)
            {
                for (int i = 0; i < blocks.Count; i++)
                {
                    FrameworkElement element = CreateBlock(blocks[i], ShowCodeCopy);
                    if (i < blocks.Count - 1)
                    {
                        element.SetResourceReference(MarginProperty, ThemeKeys.BlockMargin);
                    }

                    panel.Children.Add(element);
                }
            }

            Content = panel;
        }

        private static FrameworkElement CreateBlock(MarkdownBlock block, bool showCodeCopy)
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
                    return CreateCodeBlock(block, showCodeCopy);

                case MarkdownBlockKind.Table:
                    return CreateTable(block.Table!);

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

        private static FrameworkElement CreateCodeBlock(MarkdownBlock block, bool showCopy)
        {
            var text = new TextBox { Text = block.Code };
            text.SetResourceReference(StyleProperty, "CR.CodeTextBox");

            UIElement child = text;
            if (showCopy)
            {
                var copy = new Button
                {
                    Content = ChatTexts.CopyCode,
                    ToolTip = ChatTexts.CopyCodeToolTip,
                    HorizontalAlignment = HorizontalAlignment.Right,
                };
                copy.SetResourceReference(StyleProperty, "CR.TextButton");
                AutomationProperties.SetName(copy, ChatTexts.CopyCode);
                string code = block.Code;
                copy.Click += (_, _) => CopyFeedback.Copy(copy, code, ChatTexts.CopyCode);

                var stack = new StackPanel();
                stack.Children.Add(copy);
                stack.Children.Add(text);
                child = stack;
            }

            var border = new Border { Child = child, SnapsToDevicePixels = true };
            border.SetResourceReference(Border.BackgroundProperty, ThemeKeys.CodeBackground);
            border.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.CodeBorder);
            border.SetResourceReference(Border.BorderThicknessProperty, ThemeKeys.BorderThickness);
            border.SetResourceReference(Border.PaddingProperty, ThemeKeys.CodePadding);
            return border;
        }

        /// <summary>Bảng thật, đường kẻ mảnh; hẹp quá thì cuộn ngang. Chỉ dựng chữ, không có nội dung bấm hay chạy được.</summary>
        private static FrameworkElement CreateTable(MarkdownTable table)
        {
            var grid = new Grid();
            for (int c = 0; c < table.Header.Count; c++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            }

            AddTableRow(grid, table.Header, header: true);
            foreach (IReadOnlyList<IReadOnlyList<MarkdownInline>> row in table.Rows)
            {
                AddTableRow(grid, row, header: false);
            }

            var frame = new Border { Child = grid, HorizontalAlignment = HorizontalAlignment.Left, SnapsToDevicePixels = true };
            frame.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.Border);
            frame.SetResourceReference(Border.BorderThicknessProperty, ThemeKeys.TableOuterBorderThickness);

            var scroller = new ScrollViewer
            {
                Content = frame,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
            };
            scroller.PreviewMouseWheel += ForwardMouseWheel;

            if (table.HiddenRows == 0 && table.HiddenColumns == 0)
            {
                return scroller;
            }

            var note = new TextBlock { Text = ChatTexts.TableMore(table.HiddenRows, table.HiddenColumns), TextWrapping = TextWrapping.Wrap };
            note.SetResourceReference(TextBlock.ForegroundProperty, ThemeKeys.TextSecondary);
            var panel = new StackPanel();
            panel.Children.Add(scroller);
            panel.Children.Add(note);
            return panel;
        }

        private static void AddTableRow(Grid grid, IReadOnlyList<IReadOnlyList<MarkdownInline>> cells, bool header)
        {
            int row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int c = 0; c < cells.Count; c++)
            {
                TextBlock text = CreateText(cells[c]);
                text.SetResourceReference(MaxWidthProperty, ThemeKeys.TableCellMaxWidth);

                var cell = new Border { Child = text };
                cell.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.Border);
                cell.SetResourceReference(Border.BorderThicknessProperty, ThemeKeys.TableCellBorderThickness);
                cell.SetResourceReference(Border.PaddingProperty, ThemeKeys.TableCellPadding);
                if (header)
                {
                    cell.SetResourceReference(Border.BackgroundProperty, ThemeKeys.ChromeBackground);
                    text.SetResourceReference(TextBlock.FontWeightProperty, ThemeKeys.StrongFontWeight);
                }

                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }

        /// <summary>Vùng cuộn ngang của bảng không được giữ lăn chuột: đẩy lên để danh sách tin vẫn cuộn dọc.</summary>
        private static void ForwardMouseWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            if (VisualTreeHelper.GetParent((DependencyObject)sender) is UIElement parent)
            {
                parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = sender });
            }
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
