using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1 (cổng trong khung chat): liệt kê id phần tử mô hình để đối chiếu kế hoạch tạo mới của lệnh gộp
    /// (<see cref="ToolContext.Write{T}"/>). S4 (dùng thử 24/12/2026, Revit 2024): mỗi sàn chữ nhật kéo theo 5 nét sketch, trước đây bị đếm là
    /// phần tử mới nên lệnh có sàn luôn tự huỷ. Nét sketch không phải phần tử người dùng thấy, thẻ xoá cũng không đếm.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyCollection<long>? ModelElementIds()
        {
            Document doc = Doc;
            return new FilteredElementCollector(doc)
                .WhereElementIsNotElementType()
                .Where(e => IsUserVisible(e) && e.Category.CategoryType == CategoryType.Model)
                .Select(e => RevitCompat.IdValue(e.Id))
                .ToList();
        }
    }
}
