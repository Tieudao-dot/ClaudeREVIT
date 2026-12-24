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

        public IReadOnlyList<M1Element> M1ListElements(ElementCategoryDef category, IReadOnlyList<string> parameterNames)
        {
            Document doc = Doc;
            return M1Collect(doc, category)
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

        /// <summary>Phần tử (không phải loại) có thể thuộc loại; lọc đúng loại ở lớp lệnh (<see cref="ElementCatalog.Matches"/>).</summary>
        private static IEnumerable<Element> M1Collect(Document doc, ElementCategoryDef category)
        {
            if (category.Match == CategoryMatch.OtherFamily)
            {
                // Tấm kính, đố của tường kính không thuộc nhóm family (bước MT).
                return new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WhereElementIsNotElementType().ToElements()
                    .Where(e => e.Category is Category category && !RevitCompat.IsCurtainWallPart(category));
            }

            if (category.Has("OST_Walls"))
            {
                return new FilteredElementCollector(doc).OfClass(typeof(Wall)).ToElements();
            }

            return category.RevitCategories.SelectMany(name => RevitCompat.BuiltIn(name) is BuiltInCategory builtIn
                ? new FilteredElementCollector(doc).OfCategory(builtIn).WhereElementIsNotElementType().ToElements()
                : new List<Element>());
        }

        /// <summary>Điều phần tử cho biết về loại của nó (danh mục quyết định loại).</summary>
        internal static ElementFacts M1FactsOf(Element element)
        {
            var facts = new ElementFacts { IsType = element is ElementType };
            if (element is ElementType)
            {
                return facts;
            }

            // Tường không có Category (hiếm) vẫn là tường, như trước đợt danh mục.
            facts.RevitCategory = element is Wall ? "OST_Walls" : RevitCompat.OstName(element.Category);
            facts.IsWall = element is Wall;
            facts.IsCurtainWall = element is Wall wall && wall.WallType?.Kind == WallKind.Curtain;
            facts.IsModelFamily = element is FamilyInstance && element.Category?.CategoryType == CategoryType.Model;
            return facts;
        }

        private static M1Element M1Read(Document doc, Element element, IReadOnlyList<string> parameterNames)
        {
            Element? type = doc.GetElement(element.GetTypeId());
            var result = new M1Element(RevitCompat.IdValue(element.Id), element.Category?.Name ?? "(no category)", M1NameOf(element, type))
            {
                Facts = M1FactsOf(element),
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

            if (element is FamilyInstance instance && ToolPacks.AsksRoom(result.Facts.RevitCategory))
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
        /// số thông số mang đúng tên đó mà lệnh không phân biệt được (<see cref="M1Parameter.CountAmbiguous"/>).
        /// <para>
        /// S6 (dùng thử 24/12/2026, Revit 2024): cột kết cấu có HAI thông số có sẵn cùng tên "Base Offset" (và "Top Offset"). Trùng giữa các
        /// thông số có sẵn không phải lỗi của dự án: chọn cái <c>Element.LookupParameter</c> trả, đúng cái <c>set_parameter</c> và lúc ghi dùng.
        /// </para>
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
            List<Parameter> sameName = matches.Where(p => string.Equals(p.Definition.Name, parameter.Definition.Name, StringComparison.Ordinal)).ToList();
            int builtIn = sameName.Count(p => p.Definition is InternalDefinition definition && definition.BuiltInParameter != BuiltInParameter.INVALID);
            int same = M1Parameter.CountAmbiguous(builtIn, sameName.Count - builtIn);
            if (sameName.Count > 1)
            {
                parameter = element.LookupParameter(parameter.Definition.Name) ?? parameter;
            }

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

        internal static string M1NameOf(Element element, Element? type)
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

        internal static Level? M1LevelOf(Document doc, Element element)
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
