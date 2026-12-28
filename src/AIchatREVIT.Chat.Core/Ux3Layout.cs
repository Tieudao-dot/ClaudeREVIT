using System;
using System.Collections.Generic;

namespace AIchatREVIT.Chat
{
    /// <summary>Số đo một khối chữ của tin (đợt UX 3, ý 12): cả chiều cao, phần không phải chữ ở trên / dưới, và chiều cao một dòng.</summary>
    public readonly struct FoldBlock
    {
        public FoldBlock(double height, double top, double bottom, double lineHeight)
        {
            Height = height;
            Top = top;
            Lines = lineHeight > 0 ? Math.Max(1, (int)Math.Round((height - top - bottom) / lineHeight)) : 1;
            LineHeight = lineHeight;
        }

        public double Height { get; }

        public double Top { get; }

        public double LineHeight { get; }

        public int Lines { get; }
    }

    /// <summary>Phép tính bố cục của đợt UX 3, đợt B và C. Tách khỏi WPF để test được; khung chat chỉ đưa bề rộng đo được vào.</summary>
    public static class Ux3Layout
    {
        /// <summary>
        /// Ý 16: bao nhiêu câu đầu danh sách vừa một dòng. Vừa hết thì trả đủ (không cần nút "+N"). Không vừa thì chừa chỗ cho nút
        /// "+N"; ít nhất luôn hiện câu đầu (quá dài thì khung chat cắt bằng "…").
        /// </summary>
        public static int OneLineCount(double available, IReadOnlyList<double> widths, double moreWidth)
        {
            if (widths == null)
            {
                throw new ArgumentNullException(nameof(widths));
            }

            double total = 0;
            foreach (double width in widths)
            {
                total += width;
            }

            if (total <= available)
            {
                return widths.Count;
            }

            int count = 0;
            double used = moreWidth;
            while (count < widths.Count - 1 && used + widths[count] <= available)
            {
                used += widths[count];
                count++;
            }

            return Math.Max(count, Math.Min(1, widths.Count));
        }

        /// <summary>
        /// Ý 12: chiều cao một dòng của khối chữ từ số đo từng phông có trong khối (lấy dòng cao nhất).
        /// <paramref name="mixed"/>: các phông cao khác nhau, phải đặt mọi dòng cao bằng nhau.
        /// </summary>
        public static double LineHeightOf(IReadOnlyList<double> measured, out bool mixed)
        {
            if (measured == null)
            {
                throw new ArgumentNullException(nameof(measured));
            }

            double min = double.MaxValue;
            double max = 0;
            foreach (double height in measured)
            {
                min = Math.Min(min, height);
                max = Math.Max(max, height);
            }

            mixed = measured.Count > 0 && max - min > 0.01;
            return max;
        }

        /// <summary>
        /// Ý 12: chiều cao phần còn thấy khi gập một tin. Đếm số dòng thấy được của từng khối (kể cả dòng tự xuống; khoảng cách,
        /// viền, đệm không tính là dòng); tổng không quá <paramref name="maxLines"/> thì null (không gập), quá thì chiều cao tới hết
        /// dòng thứ <paramref name="maxLines"/>.
        /// </summary>
        public static double? CollapsedHeight(IReadOnlyList<FoldBlock> blocks, int maxLines)
        {
            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            int total = 0;
            foreach (FoldBlock block in blocks)
            {
                total += block.Lines;
            }

            if (maxLines <= 0 || total <= maxLines)
            {
                return null;
            }

            int left = maxLines;
            double height = 0;
            foreach (FoldBlock block in blocks)
            {
                if (block.Lines > left)
                {
                    return left > 0 ? height + block.Top + left * block.LineHeight : height;
                }

                left -= block.Lines;
                height += block.Height;
            }

            return height;
        }

        /// <summary>Ý 8: nút đầu thanh được rộng tối đa ngần này để các nút sau nó luôn còn chỗ trên cùng một dòng.</summary>
        public static double FirstItemWidth(double available, double othersWidth) => Math.Max(0, available - othersWidth);

        /// <summary>Ý 3: chiều cao tối đa của vùng thẻ ghim; chưa biết chiều cao khung thì không giới hạn.</summary>
        public static double TopCardsMaxHeight(double paneHeight) =>
            paneHeight > 0 ? paneHeight * Ux3Limits.TopCardsMaxHeightRatio : double.PositiveInfinity;

        /// <summary>Ý 3: khung cuộn còn cuộn được theo chiều lăn chuột này không (<paramref name="delta"/> dương là lăn lên).</summary>
        public static bool CanScroll(double offset, double scrollable, int delta) =>
            delta > 0 ? offset > 0 : delta < 0 && offset < scrollable;
    }
}
