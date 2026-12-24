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
        public static IReadOnlyList<ElementSummary> List(Document doc, ElementCategoryDef category)
        {
            IEnumerable<Element> elements;
            if (category.Match == CategoryMatch.OtherFamily)
            {
                // Family nạp được khác: mọi FamilyInstance thuộc nhóm mô hình, trừ các category loại ra ở danh mục (cửa đi, cửa sổ, cột).
                elements = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WhereElementIsNotElementType().Cast<FamilyInstance>()
                    .Where(i => IsOtherFamily(i, category.ListExcludes));
            }
            else if (category.Has("OST_Walls"))
            {
                IEnumerable<Wall> walls = new FilteredElementCollector(doc).OfClass(typeof(Wall)).Cast<Wall>();
                elements = category.Match == CategoryMatch.CurtainWall ? walls.Where(w => w.WallType?.Kind == WallKind.Curtain) : walls;
            }
            else if (category.Has("OST_Levels"))
            {
                elements = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Element>();
            }
            else if (category.Has("OST_Grids"))
            {
                elements = new FilteredElementCollector(doc).OfClass(typeof(Grid)).Cast<Element>();
            }
            else
            {
                elements = category.RevitCategories.SelectMany(name => RevitCompat.BuiltIn(name) is BuiltInCategory builtIn
                    ? (IEnumerable<Element>)Instances(doc, builtIn)
                    : new Element[0]);
            }

            return elements.Select(e => Summarize(doc, e, category.LevelFromParameters)).ToList();
        }

        public static ElementSummary? Summarize(Document doc, long id)
        {
            Element? element = doc.GetElement(RevitCompat.ToId(id));
            return element == null ? null : Summarize(doc, element, false);
        }

        private static IEnumerable<Element> Instances(Document doc, BuiltInCategory category) =>
            new FilteredElementCollector(doc).OfCategory(category).WhereElementIsNotElementType().ToElements();

        private static bool IsOtherFamily(FamilyInstance instance, IReadOnlyList<string> excluded)
        {
            Category? category = instance.Category;
            if (category == null || category.CategoryType != CategoryType.Model)
            {
                return false;
            }

            string? name = RevitCompat.OstName(category);
            return !RevitCompat.IsCurtainWallPart(category) && !(name != null && excluded.Contains(name));
        }

        private static ElementSummary Summarize(Document doc, Element element, bool levelFromParameters)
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

            Level? baseLevel = doc.GetElement(element.LevelId) as Level ?? (levelFromParameters ? RevitBackend.M1LevelOf(doc, element) : null);
            if (baseLevel != null)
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
