using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1 (sửa hàng loạt, tự đánh số): phần đọc Revit (lớp <see cref="RevitBackend"/> chia nhiều file, xem
    /// RevitBackend.cs). Chỉ đọc, không mở Transaction, không gọi <c>UnitUtils</c>, không <c>#if</c>. Hàm Revit API dùng ở đây
    /// (<c>Element.GetValidTypes(Document, ICollection&lt;ElementId&gt;)</c>, <c>Element.GroupId</c>, <c>WallType.Kind</c>,
    /// <c>FamilyInstance.ToRoom</c> / <c>FromRoom</c> (giai đoạn cuối), <c>SpatialElement.Number</c>, <c>Parameter.HasValue</c>) có cùng
    /// chữ ký ở cả bốn đời (đối chiếu RevitAPI.xml 2024, 2025, 2026, 2027 ngày 10/12/2026), nên M1 không cần <c>RevitCompat.M1.cs</c>.
    /// </summary>
    public sealed partial class RevitBackend
    {
        /// <summary>Thông số chứa tầng của phần tử không có <c>Element.LevelId</c> (dầm, một số cột, cầu thang).</summary>
        private static readonly BuiltInParameter[] M1LevelParameters =
        {
            BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM,
            BuiltInParameter.FAMILY_BASE_LEVEL_PARAM,
            BuiltInParameter.STAIRS_BASE_LEVEL_PARAM,
        };

        public IReadOnlyList<M1Element> M1ListElements(M1Category category, IReadOnlyList<string> parameterNames)
        {
            Document doc = Doc;
            return M1Collect(doc, category)
                .Where(e => M1KindOf(e) == category)
                .Select(e => M1Read(doc, e, parameterNames))
                .ToList();
        }

        public IReadOnlyList<M1Element?> M1DescribeElements(IReadOnlyList<long> ids, IReadOnlyList<string> parameterNames)
        {
            Document doc = Doc;
            return ids.Select(id =>
            {
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                return element == null ? null : M1Read(doc, element, parameterNames);
            }).ToList();
        }

        public M1ParameterNames M1ParameterNamesOf(long elementId)
        {
            Document doc = Doc;
            Element element = FindElement(doc, elementId);
            Element? type = doc.GetElement(element.GetTypeId());
            return new M1ParameterNames(M1Names(element), type == null ? new string[0] : M1Names(type));
        }

        public IReadOnlyList<M1TypeOption> M1ValidTypes(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            ICollection<ElementId> valid;
            try
            {
                valid = Element.GetValidTypes(doc, ids.Select(RevitCompat.ToId).ToList());
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                return new M1TypeOption[0];
            }

            return valid.Select(id => doc.GetElement(id)).OfType<ElementType>()
                .Select(t => new M1TypeOption(RevitCompat.IdValue(t.Id), t.FamilyName ?? string.Empty, t.Name))
                .ToList();
        }

        /// <summary>Phần tử (không phải loại) có thể thuộc nhóm; lọc đúng nhóm bằng <see cref="M1KindOf"/>.</summary>
        private static IEnumerable<Element> M1Collect(Document doc, M1Category category)
        {
            switch (category)
            {
                case M1Category.Wall:
                case M1Category.CurtainWall:
                    return new FilteredElementCollector(doc).OfClass(typeof(Wall)).ToElements();
                case M1Category.Family:
                    return new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WhereElementIsNotElementType().ToElements();
                case M1Category.Column:
                    return M1Instances(doc, BuiltInCategory.OST_Columns).Concat(M1Instances(doc, BuiltInCategory.OST_StructuralColumns));
                default:
                    return M1Instances(doc, M1BuiltIn(category));
            }
        }

        private static IEnumerable<Element> M1Instances(Document doc, BuiltInCategory category) =>
            new FilteredElementCollector(doc).OfCategory(category).WhereElementIsNotElementType().ToElements();

        private static BuiltInCategory M1BuiltIn(M1Category category)
        {
            switch (category)
            {
                case M1Category.Floor:
                    return BuiltInCategory.OST_Floors;
                case M1Category.Ceiling:
                    return BuiltInCategory.OST_Ceilings;
                case M1Category.Roof:
                    return BuiltInCategory.OST_Roofs;
                case M1Category.Beam:
                    return BuiltInCategory.OST_StructuralFraming;
                case M1Category.Door:
                    return BuiltInCategory.OST_Doors;
                case M1Category.Window:
                    return BuiltInCategory.OST_Windows;
                case M1Category.Room:
                    return BuiltInCategory.OST_Rooms;
                case M1Category.Stairs:
                    return BuiltInCategory.OST_Stairs;
                case M1Category.Railing:
                    return BuiltInCategory.OST_StairsRailing;
                default:
                    throw new ArgumentOutOfRangeException(nameof(category));
            }
        }

        /// <summary>Nhóm theo cách của M1, hoặc null (tầng, trục, view, loại, phần tử chú thích…).</summary>
        private static M1Category? M1KindOf(Element element)
        {
            if (element is ElementType)
            {
                return null;
            }

            if (element is Wall wall)
            {
                return wall.WallType?.Kind == WallKind.Curtain ? M1Category.CurtainWall : M1Category.Wall;
            }

            Category? category = element.Category;
            if (category == null)
            {
                return null;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_Doors))
            {
                return M1Category.Door;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_Windows))
            {
                return M1Category.Window;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_Columns) || RevitCompat.IsCategory(category, BuiltInCategory.OST_StructuralColumns))
            {
                return M1Category.Column;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_StructuralFraming))
            {
                return M1Category.Beam;
            }

            foreach (M1Category simple in new[] { M1Category.Floor, M1Category.Ceiling, M1Category.Roof, M1Category.Room, M1Category.Stairs, M1Category.Railing })
            {
                if (RevitCompat.IsCategory(category, M1BuiltIn(simple)))
                {
                    return simple;
                }
            }

            return element is FamilyInstance && category.CategoryType == CategoryType.Model && !RevitCompat.IsCurtainWallPart(category) ? M1Category.Family : (M1Category?)null;
        }

        private static M1Element M1Read(Document doc, Element element, IReadOnlyList<string> parameterNames)
        {
            Element? type = doc.GetElement(element.GetTypeId());
            var result = new M1Element(RevitCompat.IdValue(element.Id), element.Category?.Name ?? "(no category)", M1NameOf(element, type))
            {
                Kind = M1KindOf(element),
                IsType = element is ElementType,
                TypeId = type == null ? (long?)null : RevitCompat.IdValue(type.Id),
                TypeName = type?.Name,
                InGroup = element.GroupId != null && element.GroupId != ElementId.InvalidElementId,
            };

            Level? level = M1LevelOf(doc, element);
            if (level != null)
            {
                result.LevelId = RevitCompat.IdValue(level.Id);
                result.LevelName = level.Name;
            }

            result.Point = M1PointOf(element);
            result.Z = ZOf(element);
            if (element is SpatialElement spatial)
            {
                result.Number = M1Text(spatial.Number);
            }
            else
            {
                result.Number = M1Text(element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString());
            }

            if (element is FamilyInstance instance && (result.Kind == M1Category.Door || result.Kind == M1Category.Window))
            {
                Room? room = instance.ToRoom ?? instance.FromRoom;
                result.RoomNumber = M1Text(room?.Number);
            }

            foreach (string name in parameterNames)
            {
                M1Parameter? parameter = M1ParameterOf(element, name, M1ParameterSource.Instance) ?? (type == null ? null : M1ParameterOf(type, name, M1ParameterSource.Type));
                if (parameter != null && !result.Parameters.ContainsKey(name))
                {
                    result.Parameters[name] = parameter;
                }
            }

            return result;
        }

        /// <summary>
        /// Thông số theo tên, không phân biệt hoa thường (tên đúng kiểu chữ được ưu tiên). <see cref="M1Parameter.SameNameCount"/> là
        /// số thông số mang đúng tên đó trên phần tử.
        /// </summary>
        private static M1Parameter? M1ParameterOf(Element element, string name, M1ParameterSource source)
        {
            List<Parameter> matches = element.Parameters.Cast<Parameter>()
                .Where(p => p.Definition != null && string.Equals(p.Definition.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (matches.Count == 0)
            {
                return null;
            }

            Parameter parameter = matches.FirstOrDefault(p => string.Equals(p.Definition.Name, name.Trim(), StringComparison.Ordinal)) ?? matches[0];
            int same = matches.Count(p => string.Equals(p.Definition.Name, parameter.Definition.Name, StringComparison.Ordinal));
            var result = new M1Parameter(parameter.Definition.Name, source, KindOf(parameter), parameter.IsReadOnly, same)
            {
                HasValue = parameter.HasValue,
                Display = DisplayValue(parameter),
            };
            if (!parameter.HasValue)
            {
                return result;
            }

            switch (parameter.StorageType)
            {
                case StorageType.Double:
                    result.Number = parameter.AsDouble();
                    break;
                case StorageType.Integer:
                    result.Integer = parameter.AsInteger();
                    break;
                case StorageType.String:
                    result.Text = parameter.AsString();
                    break;
                case StorageType.ElementId:
                    ElementId id = parameter.AsElementId();
                    result.HasValue = id != null && id != ElementId.InvalidElementId;
                    result.Integer = id == null ? (long?)null : RevitCompat.IdValue(id);
                    break;
            }

            return result;
        }

        private static IReadOnlyList<string> M1Names(Element element) => element.Parameters.Cast<Parameter>()
            .Where(p => p.Definition != null)
            .Select(p => p.Definition.Name)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        private static string M1NameOf(Element element, Element? type)
        {
            if (element is FamilyInstance instance && instance.Symbol != null)
            {
                return instance.Symbol.FamilyName + ": " + instance.Symbol.Name;
            }

            if (type is ElementType elementType)
            {
                return elementType.FamilyName + ": " + elementType.Name;
            }

            return element.Name;
        }

        private static Level? M1LevelOf(Document doc, Element element)
        {
            if (doc.GetElement(element.LevelId) is Level level)
            {
                return level;
            }

            foreach (BuiltInParameter builtIn in M1LevelParameters)
            {
                Parameter? parameter = element.get_Parameter(builtIn);
                if (parameter != null && parameter.StorageType == StorageType.ElementId && doc.GetElement(parameter.AsElementId()) is Level byParameter)
                {
                    return byParameter;
                }
            }

            return null;
        }

        /// <summary>Điểm đặt; đường định vị thì điểm giữa; phòng chưa đặt (không có vị trí) thì null.</summary>
        private static XY? M1PointOf(Element element)
        {
            if (element.Location is LocationPoint point)
            {
                return new XY(point.Point.X, point.Point.Y);
            }

            if (element.Location is LocationCurve curve && curve.Curve != null && curve.Curve.IsBound)
            {
                XYZ start = curve.Curve.GetEndPoint(0);
                XYZ end = curve.Curve.GetEndPoint(1);
                return new XY((start.X + end.X) / 2, (start.Y + end.Y) / 2);
            }

            if (element is SpatialElement)
            {
                return null;
            }

            return element.get_BoundingBox(null) is BoundingBoxXYZ box
                ? new XY((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2)
                : (XY?)null;
        }

        private static string? M1Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
