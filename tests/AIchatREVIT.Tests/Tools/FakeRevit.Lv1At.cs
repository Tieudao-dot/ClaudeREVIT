using System.Linq;

namespace AIchatREVIT.Tests.Tools
{
    internal sealed partial class FakeRevit
    {
        /// <summary>
        /// Đợt LV1 (cổng trong khung chat): số phần tử (không tính loại) để cổng đối chiếu kế hoạch tạo mới. <see cref="CountModelElementsReturnsNull"/>
        /// = true giả bản Revit không đếm được.
        /// </summary>
        public bool CountModelElementsReturnsNull { get; set; }

        public int? CountModelElements() => CountModelElementsReturnsNull ? (int?)null : _elements.Count(e => !e.IsType);
    }
}
