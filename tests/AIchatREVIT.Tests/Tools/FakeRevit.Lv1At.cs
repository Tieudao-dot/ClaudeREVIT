using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tests.Tools
{
    internal sealed partial class FakeRevit
    {
        /// <summary>
        /// Đợt LV1 (cổng trong khung chat): id các phần tử (không tính loại) để cổng đối chiếu kế hoạch tạo mới theo id (bước LV1-RS: đếm phần tử
        /// MỚI, không đếm hiệu số). <see cref="ModelElementIdsReturnsNull"/> = true giả bản Revit không liệt kê được.
        /// </summary>
        public bool ModelElementIdsReturnsNull { get; set; }

        public IReadOnlyCollection<long>? ModelElementIds() => ModelElementIdsReturnsNull ? null : _elements.Where(e => !e.IsType).Select(e => e.Id).Concat(FbS4SketchElementIds()).ToList();
    }
}
