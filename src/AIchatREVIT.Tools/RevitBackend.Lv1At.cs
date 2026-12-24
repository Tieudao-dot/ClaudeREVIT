using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1 (cổng trong khung chat): liệt kê id phần tử mô hình để đối chiếu kế hoạch tạo mới của lệnh gộp
    /// (<see cref="ToolContext.Write{T}"/>). Sàn, trần, mái sinh phần tử phụ của phác thảo (lỗi dùng thử S4): bỏ chúng theo
    /// <see cref="PlanCount.IsSketchHelper"/>, KHÔNG nới <see cref="SafetyLimits.PlanOvershootAllowed"/>. Luật mới chưa thử lại trên Revit thật.
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyCollection<long>? ModelElementIds()
        {
            Document doc = Doc;
            List<Element> elements = new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements().ToList();
            var sketchMembers = new HashSet<long>(elements.OfType<Sketch>().SelectMany(s => s.GetAllElements()).Select(RevitCompat.IdValue));
            return elements
                .Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model
                    && !PlanCount.IsSketchHelper(e is Sketch || e is SketchPlane, e is CurveElement, sketchMembers.Contains(RevitCompat.IdValue(e.Id)),
                        RevitCompat.IdValue(e.Category.Id) == (long)BuiltInCategory.OST_SketchLines))
                .Select(e => RevitCompat.IdValue(e.Id))
                .ToList();
        }
    }
}
