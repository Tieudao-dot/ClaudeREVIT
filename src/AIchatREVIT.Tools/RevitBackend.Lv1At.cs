using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1 (cổng trong khung chat): liệt kê id phần tử mô hình để đối chiếu kế hoạch tạo mới của lệnh gộp
    /// (<see cref="ToolContext.Write{T}"/>). Chưa thử trên Revit thật: bản sàn / mái có thể sinh thêm phần tử phụ ngoài bản phác thảo
    /// đã loại ở đây; nếu thử tay thấy lệnh bị hoàn tác oan thì nới <see cref="SafetyLimits.PlanOvershootAllowed"/>.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyCollection<long>? ModelElementIds()
        {
            Document doc = Doc;
            return new FilteredElementCollector(doc)
                .WhereElementIsNotElementType()
                .Where(e => !(e is Sketch) && !(e is SketchPlane) && e.Category != null && e.Category.CategoryType == CategoryType.Model)
                .Select(e => RevitCompat.IdValue(e.Id))
                .ToList();
        }
    }
}
