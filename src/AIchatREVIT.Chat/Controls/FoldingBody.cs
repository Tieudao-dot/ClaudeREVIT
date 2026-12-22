using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace AIchatREVIT.Chat.Controls
{
    /// <summary>
    /// Phần chữ của một tin, gập được (đợt UX 3, ý 12): dài hơn <see cref="Ux3Limits.MessageCollapseLines"/> dòng thấy được thì chỉ
    /// hiện ngần ấy dòng cho tới khi <see cref="IsExpanded"/>. Chỉ cắt phần hiện ra; chữ của tin không đổi. Chỗ cắt do
    /// <see cref="Ux3Layout.CollapsedHeight"/> tính.
    /// </summary>
    public sealed class FoldingBody : Decorator
    {
        public static readonly DependencyProperty IsCollapsibleProperty = DependencyProperty.Register(
            nameof(IsCollapsible), typeof(bool), typeof(FoldingBody),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public static readonly DependencyProperty IsExpandedProperty = DependencyProperty.Register(
            nameof(IsExpanded), typeof(bool), typeof(FoldingBody),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

        private static readonly DependencyPropertyKey IsOverflowingKey = DependencyProperty.RegisterReadOnly(
            nameof(IsOverflowing), typeof(bool), typeof(FoldingBody), new PropertyMetadata(false));

        public static readonly DependencyProperty IsOverflowingProperty = IsOverflowingKey.DependencyProperty;

        /// <summary>Đổi cỡ chữ của khung chat thì phải đo lại chiều cao dòng.</summary>
        private static readonly DependencyProperty ThemeFontSizeProperty = DependencyProperty.Register(
            "ThemeFontSize", typeof(double), typeof(FoldingBody),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        /// <summary>Chữ thử để đo một dòng: có dấu trên và chân chữ.</summary>
        private const string Probe = "Ăg";

        public FoldingBody()
        {
            ClipToBounds = true;
            SetResourceReference(ThemeFontSizeProperty, Theming.ThemeKeys.BodyFontSize);
        }

        public bool IsCollapsible
        {
            get => (bool)GetValue(IsCollapsibleProperty);
            set => SetValue(IsCollapsibleProperty, value);
        }

        public bool IsExpanded
        {
            get => (bool)GetValue(IsExpandedProperty);
            set => SetValue(IsExpandedProperty, value);
        }

        /// <summary>Tin dài hơn mức gập (nút "Xem thêm / Thu gọn" hiện theo giá trị này).</summary>
        public bool IsOverflowing => (bool)GetValue(IsOverflowingProperty);

        protected override Size MeasureOverride(Size constraint)
        {
            if (!(Child is UIElement child))
            {
                return new Size();
            }

            var unlimited = new Size(constraint.Width, double.PositiveInfinity);
            child.Measure(unlimited);
            double? folded = null;
            if (IsCollapsible)
            {
                List<FoldBlock> blocks = Blocks(out bool relaid);
                if (relaid)
                {
                    child.Measure(unlimited);
                    blocks = Blocks(out _);
                }

                folded = Ux3Layout.CollapsedHeight(blocks, Ux3Limits.MessageCollapseLines);
            }

            Size size = child.DesiredSize;
            SetValue(IsOverflowingKey, folded.HasValue);
            return folded.HasValue && !IsExpanded ? new Size(size.Width, folded.Value) : size;
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            Child?.Arrange(new Rect(0, 0, arrangeSize.Width, Child.DesiredSize.Height));
            return arrangeSize;
        }

        /// <summary>
        /// Số đo các khối của <see cref="MarkdownView"/> (đã đo xong). <paramref name="relaid"/>: có khối vừa được đặt lại chiều cao
        /// dòng, phải đo lại rồi mới đọc số.
        /// </summary>
        private List<FoldBlock> Blocks(out bool relaid)
        {
            relaid = false;
            var blocks = new List<FoldBlock>();
            if (!((Child as ContentControl)?.Content is Panel panel))
            {
                return blocks;
            }

            foreach (UIElement element in panel.Children)
            {
                if (!(element is FrameworkElement block))
                {
                    continue;
                }

                double top = block.Margin.Top;
                double bottom = block.Margin.Bottom;
                double lineHeight;
                if (block is Border code && code.Child is TextBox codeText)
                {
                    // Khối mã: phông đều nét, viền và đệm không phải dòng chữ.
                    top += code.Padding.Top + code.BorderThickness.Top;
                    bottom += code.Padding.Bottom + code.BorderThickness.Bottom;
                    lineHeight = MeasuredLine(codeText, codeText);
                }
                else if (TextOf(block) is TextBlock text)
                {
                    lineHeight = LineOf(text, ref relaid);
                }
                else
                {
                    lineHeight = MeasuredLine(block, block);
                }

                blocks.Add(new FoldBlock(block.DesiredSize.Height, top, bottom, lineHeight));
            }

            return blocks;
        }

        /// <summary>Chữ của một đoạn / tiêu đề, hay phần chữ (cột 1) của một dòng danh sách.</summary>
        private static TextBlock? TextOf(FrameworkElement block)
        {
            if (block is Grid grid)
            {
                foreach (UIElement item in grid.Children)
                {
                    if (item is TextBlock content && Grid.GetColumn(content) == 1)
                    {
                        return content;
                    }
                }
            }

            return block as TextBlock;
        }

        /// <summary>
        /// Chiều cao một dòng của khối chữ. Khối có đoạn khác phông làm dòng cao khác nhau (vd mã trong dòng) thì đặt mọi dòng cao
        /// bằng dòng cao nhất, để chỗ cắt luôn rơi đúng giữa hai dòng.
        /// </summary>
        private double LineOf(TextBlock text, ref bool relaid)
        {
            var heights = new List<double> { MeasuredLine(text, text) };
            foreach (Inline inline in text.Inlines)
            {
                if (inline is Run run)
                {
                    heights.Add(MeasuredLine(run, text));
                }
            }

            double line = Ux3Layout.LineHeightOf(heights, out bool mixed);
            double wanted = mixed ? line : double.NaN;
            if (!wanted.Equals(text.LineHeight))
            {
                if (mixed)
                {
                    text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                    text.LineHeight = line;
                }
                else
                {
                    text.ClearValue(TextBlock.LineStackingStrategyProperty);
                    text.ClearValue(TextBlock.LineHeightProperty);
                }

                // Lớp cha của khối chữ vẫn giữ số đo cũ: đánh dấu đo lại cả đường lên tới phần chữ của tin.
                DependencyObject? node = text;
                while (node is UIElement stale && !ReferenceEquals(node, this))
                {
                    stale.InvalidateMeasure();
                    node = VisualTreeHelper.GetParent(node);
                }

                relaid = true;
            }

            return line;
        }

        /// <summary>
        /// Chiều cao một dòng đo bằng WPF: đúng phông, cỡ, đậm nhạt của <paramref name="font"/>, đúng chế độ Display / Ideal của
        /// <paramref name="host"/> và DPI của khối này. Không tính từ <c>FontFamily.LineSpacing</c>: chế độ Display làm tròn theo
        /// điểm ảnh (Segoe UI 12 ở 100 % cao 15, không phải 15,96).
        /// </summary>
        private double MeasuredLine(DependencyObject font, DependencyObject host)
        {
            var face = new Typeface(
                TextElement.GetFontFamily(font), TextElement.GetFontStyle(font), TextElement.GetFontWeight(font), TextElement.GetFontStretch(font));
            return new FormattedText(
                Probe,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                face,
                TextElement.GetFontSize(font),
                TextElement.GetForeground(font),
                null,
                TextOptions.GetTextFormattingMode(host),
                VisualTreeHelper.GetDpi(this).PixelsPerDip).Height;
        }
    }
}
