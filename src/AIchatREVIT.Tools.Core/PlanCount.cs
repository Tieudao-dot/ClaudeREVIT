using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đếm phần tử để đối chiếu kế hoạch tạo mới (lỗi dùng thử S4). Luật "tạo thừa thì huỷ" giữ nguyên; ở đây chỉ nói phần tử nào là phần
    /// phụ của phác thảo (Revit tự sinh cho sàn, trần, mái…), không phải phần tử mô hình.
    /// </summary>
    public static class PlanCount
    {
        /// <param name="isSketchOrSketchPlane">Chính phác thảo hay mặt phẳng phác.</param>
        /// <param name="isCurve">Là đường (<c>CurveElement</c>): chỉ đường mới được bỏ vì thuộc phác thảo; phần tử khác vẫn đếm.</param>
        /// <param name="belongsToASketch">Nằm trong <c>Sketch.GetAllElements()</c> (đường, mặt phẳng tham chiếu, kích thước của phác thảo).</param>
        /// <param name="isSketchLine">Đường mang kiểu nét &lt;Sketch&gt; (<c>OST_SketchLines</c>); khách không vẽ được đường mô hình kiểu này.</param>
        public static bool IsSketchHelper(bool isSketchOrSketchPlane, bool isCurve, bool belongsToASketch, bool isSketchLine) =>
            isSketchOrSketchPlane || isSketchLine || (isCurve && belongsToASketch);

        /// <summary>
        /// Phần nối vào câu lỗi "tạo thừa": mọi phần tử mới đếm theo category (tên category của Revit, không tên phần tử của dự án), để lần
        /// thử trên máy thật biết ngay loại nào bị đếm thừa.
        /// </summary>
        public static string Describe(IEnumerable<ElementSummary?> added)
        {
            List<string> counts = added
                .GroupBy(e => e == null || string.IsNullOrEmpty(e.Category) ? "(unknown category)" : e.Category, StringComparer.Ordinal)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key, StringComparer.Ordinal)
                .Take(ToolLimits.MaxListItems)
                .Select(g => g.Key + " " + g.Count().ToString(CultureInfo.InvariantCulture))
                .ToList();
            return " New elements by category: " + string.Join(", ", counts) + ".";
        }
    }
}
