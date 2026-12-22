using System;
using System.Windows;
using System.Windows.Controls;

namespace AIchatREVIT.Chat.Controls
{
    /// <summary>
    /// Thanh công cụ một dòng (đợt UX 3, ý 8): xếp trái sang phải, không xuống dòng; thiếu chỗ thì chỉ phần tử đầu hẹp lại.
    /// Phép tính ở <see cref="Ux3Layout"/>.
    /// </summary>
    public sealed class ShrinkFirstPanel : Panel
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            if (InternalChildren.Count == 0)
            {
                return new Size();
            }

            double others = 0;
            double height = 0;
            for (int i = 1; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
                others += child.DesiredSize.Width;
                height = Math.Max(height, child.DesiredSize.Height);
            }

            UIElement first = InternalChildren[0];
            first.Measure(new Size(Ux3Layout.FirstItemWidth(availableSize.Width, others), availableSize.Height));
            return new Size(others + first.DesiredSize.Width, Math.Max(height, first.DesiredSize.Height));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double x = 0;
            foreach (UIElement child in InternalChildren)
            {
                child.Arrange(new Rect(x, 0, child.DesiredSize.Width, finalSize.Height));
                x += child.DesiredSize.Width;
            }

            return finalSize;
        }
    }
}
