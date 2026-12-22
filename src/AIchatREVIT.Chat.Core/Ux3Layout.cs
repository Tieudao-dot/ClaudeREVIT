using System;
using System.Collections.Generic;

namespace AIchatREVIT.Chat
{
    /// <summary>Phép tính bố cục của đợt UX 3, đợt B. Tách khỏi WPF để test được; khung chat chỉ đưa bề rộng đo được vào.</summary>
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
