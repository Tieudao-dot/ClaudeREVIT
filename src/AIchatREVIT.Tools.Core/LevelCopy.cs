using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Chép phần tử lên tầng khác (<c>copy_elements</c> với <c>to_level</c>): phần tính toán không cần Revit (đơn vị nội bộ).</summary>
    public static class LevelCopy
    {
        /// <summary>
        /// Tầng nên giữ đỉnh của bản sao: tầng phía trên tầng đích gần đỉnh nhất. Null khi đỉnh đã ràng đúng tầng đó, hay phía trên tầng đích không
        /// có tầng nào (để nguyên, hình đã đúng). Nơi gọi bù độ lệch để đỉnh không dời.
        /// </summary>
        /// <param name="levels">Cao độ mọi tầng; kết quả là vị trí trong danh sách này.</param>
        /// <param name="target">Cao độ tầng đích (tầng chân của bản sao).</param>
        /// <param name="currentTop">Cao độ tầng đang giữ đỉnh.</param>
        /// <param name="top">Cao độ thật của đỉnh.</param>
        /// <param name="tolerance">Sai số coi là cùng cao độ.</param>
        public static int? TopLevelFor(IReadOnlyList<double> levels, double target, double currentTop, double top, double tolerance)
        {
            int? best = null;
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] > target + tolerance && (best == null || Math.Abs(levels[i] - top) < Math.Abs(levels[best.Value] - top)))
                {
                    best = i;
                }
            }

            return best.HasValue && Math.Abs(levels[best.Value] - currentTop) > tolerance ? best : null;
        }

        /// <summary>
        /// Thứ tự đổi tầng đỉnh từ <paramref name="currentTop"/> sang <paramref name="newTop"/> (cao độ hai tầng) để đỉnh không tụt xuống giữa chừng:
        /// true = đặt tầng trước rồi độ lệch (tầng mới cao hơn), false = đặt độ lệch trước. Làm ngược thì đỉnh tạm thời thấp hơn đỉnh thật, có lúc
        /// thấp hơn cả chân (chép tường / cột xuống một tầng) và Revit từ chối.
        /// </summary>
        public static bool SetTopLevelBeforeOffset(double currentTop, double newTop) => newTop > currentTop;
    }
}
