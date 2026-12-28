using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>Vẽ shop B1: khung tên, ô khung tên, view ngoài khung, số kích thước / cao độ / ghi chú trong view. Chỉ đọc, luồng chính.</summary>
    public sealed partial class RevitBackend
    {
        public VsB1SheetFacts VsB1ReadSheet(long sheetId, IReadOnlyList<string> titleFields)
        {
            Document doc = Doc;
            ViewSheet sheet = doc.GetElement(RevitCompat.ToId(sheetId)) as ViewSheet
                ?? throw new ToolException("Sheet " + sheetId + " no longer exists. Call list_views.");
            var facts = new VsB1SheetFacts();
            Element? titleBlock = new FilteredElementCollector(doc, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsNotElementType().FirstElement();
            if (titleBlock != null && doc.GetElement(titleBlock.GetTypeId()) is ElementType type)
            {
                facts.TitleBlock = type.FamilyName + ": " + type.Name;
            }

            foreach (string name in titleFields)
            {
                Parameter? parameter = sheet.LookupParameter(name) ?? titleBlock?.LookupParameter(name) ?? doc.ProjectInformation?.LookupParameter(name);
                facts.Fields[name] = parameter == null ? null
                    : !parameter.HasValue ? string.Empty
                    : parameter.StorageType == StorageType.String ? parameter.AsString() ?? string.Empty
                    : parameter.AsValueString() ?? "-";
            }

            // Tờ có thể có hơn một khung tên: chỉ coi là ngoài khung khi nằm ngoài MỌI khung.
            List<BoundingBoxXYZ> frames = new FilteredElementCollector(doc, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsNotElementType().Select(e => e.get_BoundingBox(sheet)).Where(b => b != null).ToList()!;
            if (frames.Count > 0)
            {
                // Dung sai 1/100 foot (khoảng 3 mm trên giấy): nét khung có bề dày.
                const double Slack = 0.01;
                bool Outside(double minX, double minY, double maxX, double maxY) =>
                    frames.All(f => minX < f.Min.X - Slack || minY < f.Min.Y - Slack || maxX > f.Max.X + Slack || maxY > f.Max.Y + Slack);
                foreach (ElementId id in sheet.GetAllViewports())
                {
                    if (doc.GetElement(id) is Viewport viewport)
                    {
                        XY center = RevitCompat.ViewportCenter(viewport);
                        XY size = RevitCompat.ViewportSize(viewport);
                        if (Outside(center.X - (size.X / 2), center.Y - (size.Y / 2), center.X + (size.X / 2), center.Y + (size.Y / 2)))
                        {
                            facts.OutsideFrame.Add(RevitCompat.IdValue(viewport.ViewId));
                        }
                    }
                }

                foreach (ScheduleSheetInstance instance in new FilteredElementCollector(doc, sheet.Id).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>())
                {
                    if (!instance.IsTitleblockRevisionSchedule && instance.get_BoundingBox(sheet) is BoundingBoxXYZ box && Outside(box.Min.X, box.Min.Y, box.Max.X, box.Max.Y))
                    {
                        facts.OutsideFrame.Add(RevitCompat.IdValue(instance.ScheduleId));
                    }
                }
            }

            return facts;
        }

        public IReadOnlyList<VsB1ViewMarks> VsB1ViewMarks(IReadOnlyList<long> viewIds)
        {
            Document doc = Doc;
            return viewIds.Select(id =>
            {
                var marks = new VsB1ViewMarks();
                ElementId viewId = RevitCompat.ToId(id);
                if (!(doc.GetElement(viewId) is View view) || view.IsTemplate)
                {
                    return marks;
                }

                // SpotDimension cũng thuộc lớp Dimension nên lọc theo category.
                marks.Dimensions = new FilteredElementCollector(doc, viewId).OfCategory(BuiltInCategory.OST_Dimensions).WhereElementIsNotElementType().GetElementCount();
                marks.SpotElevations = new FilteredElementCollector(doc, viewId).OfCategory(BuiltInCategory.OST_SpotElevations).WhereElementIsNotElementType().GetElementCount();
                marks.TextNotes = new FilteredElementCollector(doc, viewId).OfClass(typeof(TextNote)).GetElementCount();
                return marks;
            }).ToList();
        }
    }
}
