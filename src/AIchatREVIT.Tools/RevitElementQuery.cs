using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Bước test tổng thể: đọc phần tử cho lệnh <c>list_elements</c> và cho kết quả <c>move_elements</c> / <c>copy_elements</c>.
    /// Chỉ đọc (không mở Transaction), chỉ gọi trên luồng chính qua <see cref="RevitBackend"/>. Số đo trả về là đơn vị nội bộ.
    /// </summary>
    internal static class RevitElementQuery
    {
        public static IReadOnlyList<ElementSummary> List(Document doc, ElementCategory category)
        {
            switch (category)
            {
                case ElementCategory.Level:
                    return new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().Select(l => Summarize(doc, l)).ToList();
                case ElementCategory.Grid:
                    return new FilteredElementCollector(doc).OfClass(typeof(Grid)).Cast<Element>().Select(e => Summarize(doc, e)).ToList();
                case ElementCategory.Wall:
                    return new FilteredElementCollector(doc).OfClass(typeof(Wall)).Cast<Element>().Select(e => Summarize(doc, e)).ToList();
                case ElementCategory.Floor:
                    return Instances(doc, BuiltInCategory.OST_Floors).Select(e => Summarize(doc, e)).ToList();
                case ElementCategory.Column:
                    return Instances(doc, BuiltInCategory.OST_Columns).Concat(Instances(doc, BuiltInCategory.OST_StructuralColumns))
                        .Select(e => Summarize(doc, e)).ToList();
                case ElementCategory.Door:
                    return Instances(doc, BuiltInCategory.OST_Doors).Select(e => Summarize(doc, e)).ToList();
                case ElementCategory.Window:
                    return Instances(doc, BuiltInCategory.OST_Windows).Select(e => Summarize(doc, e)).ToList();
                default:
                    // Family nạp được khác: mọi FamilyInstance thuộc nhóm mô hình, trừ cửa đi, cửa sổ, cột.
                    return new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WhereElementIsNotElementType().Cast<FamilyInstance>()
                        .Where(IsOtherFamily)
                        .Select(e => Summarize(doc, e)).ToList();
            }
        }

        public static ElementSummary? Summarize(Document doc, long id)
        {
            Element? element = doc.GetElement(RevitCompat.ToId(id));
            return element == null ? null : Summarize(doc, element);
        }

        private static IEnumerable<Element> Instances(Document doc, BuiltInCategory category) =>
            new FilteredElementCollector(doc).OfCategory(category).WhereElementIsNotElementType().ToElements();

        private static bool IsOtherFamily(FamilyInstance instance)
        {
            Category? category = instance.Category;
            if (category == null || category.CategoryType != CategoryType.Model)
            {
                return false;
            }

            return !RevitCompat.IsCurtainWallPart(category)
                && !RevitCompat.IsCategory(category, BuiltInCategory.OST_Doors)
                && !RevitCompat.IsCategory(category, BuiltInCategory.OST_Windows)
                && !RevitCompat.IsCategory(category, BuiltInCategory.OST_Columns)
                && !RevitCompat.IsCategory(category, BuiltInCategory.OST_StructuralColumns);
        }

        private static ElementSummary Summarize(Document doc, Element element)
        {
            var summary = new ElementSummary(RevitCompat.IdValue(element.Id), element.Category?.Name ?? "(no category)", NameOf(doc, element))
            {
                IsPinned = element.Pinned,
            };

            string? mark = element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString();
            if (!string.IsNullOrEmpty(mark))
            {
                summary.Mark = mark;
            }

            if (element is Level level)
            {
                summary.Elevation = level.Elevation;
                return summary;
            }

            if (doc.GetElement(element.LevelId) is Level baseLevel)
            {
                summary.LevelId = RevitCompat.IdValue(baseLevel.Id);
                summary.LevelName = baseLevel.Name;
            }

            summary.Z = RevitBackend.ZOf(element);
            if (RevitCompat.TopLevelId(element) is ElementId topId && doc.GetElement(topId) is Level topLevel)
            {
                summary.TopLevelId = RevitCompat.IdValue(topLevel.Id);
                summary.TopLevelName = topLevel.Name;
            }

            if (element is Grid grid && grid.Curve != null)
            {
                SetLine(summary, grid.Curve);
            }
            else if (element.Location is LocationPoint point)
            {
                summary.Point = new XY(point.Point.X, point.Point.Y);
            }
            else if (element.Location is LocationCurve curve && curve.Curve != null && curve.Curve.IsBound)
            {
                SetLine(summary, curve.Curve);
            }
            else if (element.get_BoundingBox(null) is BoundingBoxXYZ box)
            {
                summary.Min = new XY(box.Min.X, box.Min.Y);
                summary.Max = new XY(box.Max.X, box.Max.Y);
            }

            return summary;
        }

        private static void SetLine(ElementSummary summary, Curve curve)
        {
            XYZ start = curve.GetEndPoint(0);
            XYZ end = curve.GetEndPoint(1);
            summary.Start = new XY(start.X, start.Y);
            summary.End = new XY(end.X, end.Y);
        }

        private static string NameOf(Document doc, Element element)
        {
            if (element is FamilyInstance instance && instance.Symbol != null)
            {
                return instance.Symbol.FamilyName + ": " + instance.Symbol.Name;
            }

            if (element is Level || element is Grid)
            {
                return element.Name;
            }

            if (doc.GetElement(element.GetTypeId()) is ElementType type)
            {
                return type.FamilyName + ": " + type.Name;
            }

            return element.Name;
        }
    }
}
