using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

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

        public FoldingBody()
        {
            ClipToBounds = true;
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

            child.Measure(new Size(constraint.Width, double.PositiveInfinity));
            Size size = child.DesiredSize;
            double? folded = IsCollapsible ? Ux3Layout.CollapsedHeight(Blocks(), Ux3Limits.MessageCollapseLines) : null;
            SetValue(IsOverflowingKey, folded.HasValue);
            return folded.HasValue && !IsExpanded ? new Size(size.Width, folded.Value) : size;
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            Child?.Arrange(new Rect(0, 0, arrangeSize.Width, Child.DesiredSize.Height));
            return arrangeSize;
        }

        /// <summary>Số đo các khối của <see cref="MarkdownView"/> (đã đo xong).</summary>
        private List<FoldBlock> Blocks()
        {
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
                System.Windows.Media.FontFamily family = TextElement.GetFontFamily(block);
                double size = TextElement.GetFontSize(block);
                if (block is Border code)
                {
                    // Khối mã: phông đều nét, viền và đệm không phải dòng chữ.
                    top += code.Padding.Top + code.BorderThickness.Top;
                    bottom += code.Padding.Bottom + code.BorderThickness.Bottom;
                    if (TryFindResource(Theming.ThemeKeys.CodeFont) is System.Windows.Media.FontFamily codeFamily
                        && TryFindResource(Theming.ThemeKeys.CodeFontSize) is double codeSize)
                    {
                        family = codeFamily;
                        size = codeSize;
                    }
                }

                blocks.Add(new FoldBlock(block.DesiredSize.Height, top, bottom, size * family.LineSpacing));
            }

            return blocks;
        }
    }
}
