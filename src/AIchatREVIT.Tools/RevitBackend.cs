using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// <see cref="IRevitBackend"/> thật trên một tài liệu Revit. Add-in tạo mới mỗi lần Revit gọi ExternalEvent (trên luồng
    /// chính), với tài liệu đang mở và cách đọc phần tử đang chọn (Selection thuộc RevitAPIUI nên add-in truyền vào).
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). File này giữ phần có từ trước (kể cả đọc mọi <see cref="TypeKind"/>
    /// cho <c>list_types</c> và <see cref="RunWrite{T}"/>); đợt nâng cấp N&lt;N&gt; cài phần đọc mới của mình ở
    /// <c>RevitBackend.Nc&lt;N&gt;.cs</c>. Quy tắc giữ nguyên cho mọi file: chỉ gọi trên luồng chính, không mở Transaction (chỉ
    /// <see cref="RevitTransactions"/>), không gọi <c>UnitUtils</c> (chỉ <see cref="RevitUnitConverter"/>), khác biệt giữa các
    /// đời gọi qua <see cref="RevitCompat"/>.
    /// </para>
    /// </summary>
    public sealed partial class RevitBackend : IRevitBackend
    {
        private readonly Document? _document;
        private readonly Func<ICollection<ElementId>>? _selection;

        private readonly Func<Document?>? _viewing;

        /// <param name="viewing">Tài liệu khách đang xem, hỏi Revit mỗi lần gọi (lệnh ghi bị chặn khi khác <paramref name="document"/>).</param>
        public RevitBackend(Document? document, Func<ICollection<ElementId>>? selection, Func<Document?>? viewing = null)
        {
            _document = document;
            _selection = selection;
            _viewing = viewing;
        }

        public string? DocumentKey => KeyOf(_document);

        public string? DocumentTitle => _document == null || !_document.IsValidObject ? null : _document.Title;

        public string? ActiveDocumentKey => _viewing == null ? DocumentKey : KeyOf(_viewing());

        /// <summary>Mã của tài liệu trong phiên Revit này: <c>GetHashCode</c> giống nhau cho mọi bản thể của cùng tài liệu, kể cả sau khi lưu.</summary>
        public static string? KeyOf(Document? document) =>
            document == null || !document.IsValidObject ? null : "doc:" + document.GetHashCode().ToString(CultureInfo.InvariantCulture);

        public IUnitConverter Units => RevitUnitConverter.Instance;

        private Document Doc => _document ?? throw new ToolException(ToolErrors.NoDocument);

        public string? DocumentProblem(bool forWrite)
        {
            if (_document == null || !_document.IsValidObject)
            {
                return ToolErrors.NoDocument;
            }

            if (_document.IsFamilyDocument)
            {
                return ToolErrors.FamilyDocument;
            }

            if (forWrite && _document.IsReadOnly)
            {
                return ToolErrors.ReadOnlyDocument;
            }

            if (forWrite && _document.IsModifiable)
            {
                // Đã có Transaction khác đang mở: không lồng thêm.
                return ToolErrors.NotModifiable;
            }

            return null;
        }

        public ModelInfo GetModelInfo()
        {
            Document doc = Doc;
            var info = new ModelInfo
            {
                Title = doc.Title,
                RevitVersion = doc.Application.VersionNumber,
                IsWorkshared = doc.IsWorkshared,
                IsReadOnly = doc.IsReadOnly,
            };
            View? view = doc.ActiveView;
            if (view != null)
            {
                info.ActiveViewName = view.Name;
                info.ActiveViewType = view.ViewType.ToString();
                info.ActiveViewLevel = view.GenLevel?.Name;
            }

            info.Counts["walls"] = Count(doc, BuiltInCategory.OST_Walls);
            info.Counts["floors"] = Count(doc, BuiltInCategory.OST_Floors);
            info.Counts["columns"] = Count(doc, BuiltInCategory.OST_Columns) + Count(doc, BuiltInCategory.OST_StructuralColumns);
            info.Counts["doors"] = Count(doc, BuiltInCategory.OST_Doors);
            info.Counts["windows"] = Count(doc, BuiltInCategory.OST_Windows);
            info.Counts["beams"] = Count(doc, BuiltInCategory.OST_StructuralFraming);
            info.Counts["roofs"] = Count(doc, BuiltInCategory.OST_Roofs);
            info.Counts["ceilings"] = Count(doc, BuiltInCategory.OST_Ceilings);
            info.Counts["stairs"] = Count(doc, BuiltInCategory.OST_Stairs);
            info.Counts["rooms"] = Count(doc, BuiltInCategory.OST_Rooms);
            info.Counts["grids"] = new FilteredElementCollector(doc).OfClass(typeof(Grid)).GetElementCount();
            info.Counts["levels"] = new FilteredElementCollector(doc).OfClass(typeof(Level)).GetElementCount();
            return info;
        }

        public IReadOnlyList<LevelInfo> GetLevels() => new FilteredElementCollector(Doc)
            .OfClass(typeof(Level))
            .Cast<Level>()
            .Select(l => new LevelInfo(RevitCompat.IdValue(l.Id), l.Name, l.Elevation) { ProjectElevation = l.ProjectElevation })
            .ToList();

        public IReadOnlyList<string> GetGridNames() => new FilteredElementCollector(Doc)
            .OfClass(typeof(Grid))
            .Cast<Grid>()
            .Select(g => g.Name)
            .ToList();

        public IReadOnlyList<TypeInfo> GetTypes(TypeKind kind)
        {
            Document doc = Doc;
            switch (kind)
            {
                case TypeKind.Wall:
                    return new FilteredElementCollector(doc).OfClass(typeof(WallType)).Cast<WallType>()
                        .Select(t => new TypeInfo(RevitCompat.IdValue(t.Id), kind, t.FamilyName, t.Name, t.Category?.Name ?? "Walls")
                        {
                            Thickness = t.Width,
                            Layers = t.Kind == WallKind.Basic ? LayersOf(doc, t) : new LayerInfo[0],
                        })
                        .ToList();
                case TypeKind.Floor:
                    return new FilteredElementCollector(doc).OfClass(typeof(FloorType)).Cast<FloorType>()
                        .Where(t => !t.IsFoundationSlab)
                        .Select(t => HostType(doc, t, kind, "Floors"))
                        .ToList();
                case TypeKind.Ceiling:
                    return new FilteredElementCollector(doc).OfClass(typeof(CeilingType)).Cast<CeilingType>()
                        .Select(t => HostType(doc, t, kind, "Ceilings"))
                        .ToList();
                case TypeKind.Railing:
                    return TypesOfClass(doc, kind, typeof(Autodesk.Revit.DB.Architecture.RailingType), "Railings");
                case TypeKind.Material:
                    return MaterialTypes(doc);
                case TypeKind.Beam:
                    return SymbolsOf(doc, kind, BuiltInCategory.OST_StructuralFraming);
                case TypeKind.TitleBlock:
                    return SymbolsOf(doc, kind, BuiltInCategory.OST_TitleBlocks);
                case TypeKind.Roof:
                    return new FilteredElementCollector(doc).OfClass(typeof(RoofType)).Cast<RoofType>()
                        .Select(t => HostType(doc, t, kind, "Roofs"))
                        .ToList();
                case TypeKind.Stairs:
                    return TypesOfClass(doc, kind, typeof(Autodesk.Revit.DB.Architecture.StairsType), "Stairs");
                case TypeKind.FloorPlanView:
                    return ViewTypes(doc, kind, ViewFamily.FloorPlan);
                case TypeKind.SectionView:
                    return ViewTypes(doc, kind, ViewFamily.Section);
                case TypeKind.View3D:
                    return ViewTypes(doc, kind, ViewFamily.ThreeDimensional);
                case TypeKind.Dimension:
                    return new FilteredElementCollector(doc).OfClass(typeof(DimensionType)).Cast<DimensionType>()
                        .Where(t => t.StyleType == DimensionStyleType.Linear)
                        .Select(t => Simple(t, kind, "Dimensions"))
                        .ToList();
                case TypeKind.Tag:
                    return new FilteredElementCollector(doc).WherePasses(new ElementMulticategoryFilter(TagCategories)).WhereElementIsElementType()
                        .OfType<ElementType>()
                        .Select(t => Simple(t, kind, "Tags"))
                        .ToList();
                case TypeKind.CurtainWall:
                    // Đợt nâng cấp 2 (M0): chỉ loại tường kính; kind=wall vẫn liệt kê cả các loại này như trước.
                    return new FilteredElementCollector(doc).OfClass(typeof(WallType)).Cast<WallType>()
                        .Where(t => t.Kind == WallKind.Curtain)
                        .Select(t => Simple(t, kind, "Walls"))
                        .ToList();
                case TypeKind.Mullion:
                    return TypesOfClass(doc, kind, typeof(MullionType), "Curtain Wall Mullions");
                default:
                    return new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                        .Where(s => KindOf(s) == kind)
                        .Select(s => new TypeInfo(RevitCompat.IdValue(s.Id), kind, s.FamilyName, s.Name, s.Category?.Name ?? string.Empty)
                        {
                            Placement = PlacementOf(s),
                            IsStructural = RevitCompat.IsCategory(s.Category, BuiltInCategory.OST_StructuralColumns),
                        })
                        .ToList();
            }
        }

        public long? GetDefaultTypeId(TypeKind kind)
        {
            ElementTypeGroup group;
            switch (kind)
            {
                case TypeKind.Wall:
                    group = ElementTypeGroup.WallType;
                    break;
                case TypeKind.Floor:
                    group = ElementTypeGroup.FloorType;
                    break;
                case TypeKind.Roof:
                    group = ElementTypeGroup.RoofType;
                    break;
                case TypeKind.Ceiling:
                    group = ElementTypeGroup.CeilingType;
                    break;
                case TypeKind.Railing:
                    group = ElementTypeGroup.StairsRailingType;
                    break;
                case TypeKind.Stairs:
                    group = ElementTypeGroup.StairsType;
                    break;
                case TypeKind.FloorPlanView:
                    group = ElementTypeGroup.ViewTypeFloorPlan;
                    break;
                case TypeKind.SectionView:
                    group = ElementTypeGroup.ViewTypeSection;
                    break;
                case TypeKind.View3D:
                    group = ElementTypeGroup.ViewType3D;
                    break;
                case TypeKind.Dimension:
                    group = ElementTypeGroup.LinearDimensionType;
                    break;
                default:
                    return null; // dầm, khung tên, tag, family: Revit không có "loại mặc định" chung cho các nhóm này
            }

            ElementId id = Doc.GetDefaultElementTypeId(group);
            return id == null || id == ElementId.InvalidElementId ? (long?)null : RevitCompat.IdValue(id);
        }

        public IReadOnlyList<ElementInfo> GetSelection(int limit, out int total)
        {
            Document doc = Doc;
            ICollection<ElementId> ids = _selection?.Invoke() ?? new List<ElementId>();
            total = ids.Count;
            return ids.Take(limit).Select(id => doc.GetElement(id)).Where(e => e != null).Select(e => Describe(doc, e)).ToList();
        }

        public IReadOnlyList<ElementInfo?> DescribeElements(IReadOnlyList<long> ids, bool withDependents = false)
        {
            Document doc = Doc;
            return ids.Select(id =>
            {
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                if (element == null)
                {
                    return null;
                }

                ElementInfo info = Describe(doc, element);
                if (withDependents)
                {
                    // Element.GetDependentElements (Revit 2018.1+): các phần tử "sẽ bị xoá nếu xoá phần tử này".
                    // Bỏ phần nội bộ của chính phần tử (sketch, mặt phẳng sketch, nét sketch, phần tử không có nhóm): người
                    // dùng không thấy chúng như phần tử riêng, đếm vào chỉ làm con số trong hộp xác nhận khó hiểu.
                    info.DependentIds = element.GetDependentElements(null)
                        .Where(dependentId => IsUserVisible(doc.GetElement(dependentId)))
                        .Select(RevitCompat.IdValue)
                        .Where(dependent => dependent != id)
                        .ToList();
                    info.CanDelete = DocumentValidation.CanDeleteElement(doc, element.Id);
                }

                return info;
            }).ToList();
        }

        public ParameterInfo DescribeParameter(long elementId, string parameterName)
        {
            Document doc = Doc;
            Element element = FindElement(doc, elementId);
            Parameter? parameter = element.LookupParameter(parameterName);
            if (parameter == null)
            {
                Element? type = doc.GetElement(element.GetTypeId());
                if (type?.LookupParameter(parameterName) != null)
                {
                    throw new ToolException("\"" + parameterName + "\" is a type parameter of element " + Id(elementId) + " (type \"" + type.Name + "\"). "
                        + "set_parameter only changes instance parameters, because a type change would affect every element of that type. Nothing was changed.");
                }

                List<string> names = element.Parameters.Cast<Parameter>()
                    .Where(p => p.Definition != null && !p.IsReadOnly)
                    .Select(p => p.Definition.Name)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                throw new ToolException(ToolErrors.NotFound("editable instance parameter", parameterName, names) + " (element " + Id(elementId) + ") Nothing was changed.");
            }

            return new ParameterInfo(parameter.Definition.Name, KindOf(parameter), parameter.IsReadOnly, DisplayValue(parameter));
        }

        public IReadOnlyList<ElementSummary> ListElements(ElementCategoryDef category) => RevitElementQuery.List(Doc, category);

        public IReadOnlyList<ElementSummary?> SummarizeElements(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            return ids.Select(id => RevitElementQuery.Summarize(doc, id)).ToList();
        }

        public string? ElementsProblem(IReadOnlyList<long> elementIds)
        {
            Document doc = Doc;
            if (elementIds == null || elementIds.Count == 0 || !doc.IsWorkshared)
            {
                return null;
            }

            var problems = new List<string>();
            foreach (long id in elementIds.Distinct())
            {
                ElementId elementId = RevitCompat.ToId(id);
                Element? element = doc.GetElement(elementId);
                if (element == null)
                {
                    continue; // lệnh tự báo phần tử không có
                }

                string? name = Describe(doc, element).Name;
                string? owner = RevitCompat.OtherOwner(doc, elementId);
                if (owner != null)
                {
                    problems.Add(ToolErrors.OwnedBy(id, name, owner));
                }
                else if (RevitCompat.ChangedInCentral(doc, elementId))
                {
                    problems.Add(ToolErrors.ChangedInCentral(id, name));
                }
            }

            return problems.Count == 0 ? null : ToolErrors.ElementsNotEditable(problems, problems.Count);
        }

        public IReadOnlyList<long> HostObjectsOf(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            var given = new HashSet<long>(ids);
            var hosts = new List<long>();
            foreach (long id in ids)
            {
                Element? element = doc.GetElement(RevitCompat.ToId(id));
                Element? host = element is FamilyInstance instance ? instance.Host : element is Opening opening ? opening.Host : null;

                // Chỉ tường, sàn, mái, trần: FamilyInstance.Host của phần tử đặt theo tầng là chính tầng đó, không bị sửa khi dời,
                // xoay hay xoá phần tử.
                if (host is HostObject)
                {
                    long hostId = RevitCompat.IdValue(host.Id);
                    if (!given.Contains(hostId) && !hosts.Contains(hostId))
                    {
                        hosts.Add(hostId);
                    }
                }
            }

            return hosts;
        }

        /// <summary>Đợt nâng cấp 2 (M0): thư mục Documents của người dùng Windows (gốc của thư mục xuất).</summary>
        public string ExportBaseFolder => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        public WriteOutcome<T> RunWrite<T>(string toolName, WriteScope scope, Func<IRevitWriter, T> work)
        {
            Document doc = Doc;
            var writer = new RevitWriter(doc);
            return RevitTransactions.Run(doc, toolName, scope, () => work(writer));
        }

        internal static Element FindElement(Document doc, long elementId)
        {
            Element? element = doc.GetElement(RevitCompat.ToId(elementId));
            if (element == null)
            {
                throw new ToolException("Element " + Id(elementId) + " does not exist in the model. Check the id with get_selection. Nothing was changed.");
            }

            return element;
        }

        internal static string? DisplayValue(Parameter parameter)
        {
            if (!parameter.HasValue)
            {
                return null;
            }

            switch (parameter.StorageType)
            {
                case StorageType.String:
                    return parameter.AsString();
                case StorageType.ElementId:
                    return parameter.AsValueString() ?? RevitCompat.IdValue(parameter.AsElementId()).ToString(CultureInfo.InvariantCulture);
                default:
                    return parameter.AsValueString();
            }
        }

        internal static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);

        private static ParameterKind KindOf(Parameter parameter)
        {
            switch (parameter.StorageType)
            {
                case StorageType.Double:
                    ForgeTypeId spec = parameter.Definition.GetDataType();
                    if (SameSpec(spec, SpecTypeId.Length))
                    {
                        return ParameterKind.Length;
                    }

                    if (SameSpec(spec, SpecTypeId.Angle))
                    {
                        return ParameterKind.Angle;
                    }

                    if (SameSpec(spec, SpecTypeId.Area))
                    {
                        return ParameterKind.Area;
                    }

                    if (SameSpec(spec, SpecTypeId.Volume))
                    {
                        return ParameterKind.Volume;
                    }

                    return SameSpec(spec, SpecTypeId.Number) ? ParameterKind.Number : ParameterKind.OtherDouble;
                case StorageType.Integer:
                    return SameSpec(parameter.Definition.GetDataType(), SpecTypeId.Boolean.YesNo) ? ParameterKind.YesNo : ParameterKind.Integer;
                case StorageType.String:
                    return ParameterKind.Text;
                case StorageType.ElementId:
                    return ParameterKind.ElementId;
                default:
                    return ParameterKind.Unsupported;
            }
        }

        /// <summary>So mã loại số đo, bỏ phần phiên bản ("…:length-2.0.0" và "…:length-1.0.0" là một).</summary>
        private static bool SameSpec(ForgeTypeId? a, ForgeTypeId b)
        {
            if (a == null || string.IsNullOrEmpty(a.TypeId))
            {
                return false;
            }

            return string.Equals(Unversioned(a.TypeId), Unversioned(b.TypeId), StringComparison.Ordinal);
        }

        private static string Unversioned(string typeId)
        {
            int dash = typeId.LastIndexOf('-');
            return dash > 0 ? typeId.Substring(0, dash) : typeId;
        }

        /// <summary>Nhóm tag <c>list_types kind=tag</c> liệt kê (đợt nâng cấp N0, cho đợt N4).</summary>
        private static readonly ICollection<BuiltInCategory> TagCategories = new[]
        {
            BuiltInCategory.OST_DoorTags,
            BuiltInCategory.OST_WindowTags,
            BuiltInCategory.OST_RoomTags,
            BuiltInCategory.OST_WallTags,
            BuiltInCategory.OST_ColumnTags,
            BuiltInCategory.OST_StructuralColumnTags,
            BuiltInCategory.OST_StructuralFramingTags,
        };

        /// <summary>Loại family (FamilySymbol) của đúng một nhóm Revit (dầm, khung tên).</summary>
        private static IReadOnlyList<TypeInfo> SymbolsOf(Document doc, TypeKind kind, BuiltInCategory category) =>
            new FilteredElementCollector(doc).OfCategory(category).WhereElementIsElementType().OfType<FamilySymbol>()
                .Select(s => new TypeInfo(RevitCompat.IdValue(s.Id), kind, s.FamilyName, s.Name, s.Category?.Name ?? string.Empty)
                {
                    Placement = PlacementOf(s),
                })
                .ToList();

        private static IReadOnlyList<TypeInfo> TypesOfClass(Document doc, TypeKind kind, Type typeClass, string fallbackCategory) =>
            new FilteredElementCollector(doc).OfClass(typeClass).OfType<ElementType>().Select(t => Simple(t, kind, fallbackCategory)).ToList();

        private static IReadOnlyList<TypeInfo> ViewTypes(Document doc, TypeKind kind, ViewFamily family) =>
            new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                .Where(t => t.ViewFamily == family)
                .Select(t => Simple(t, kind, "Views"))
                .ToList();

        private static TypeInfo Simple(ElementType type, TypeKind kind, string fallbackCategory) =>
            new TypeInfo(RevitCompat.IdValue(type.Id), kind, type.FamilyName, type.Name, type.Category?.Name ?? fallbackCategory);

        private static int Count(Document doc, BuiltInCategory category) =>
            new FilteredElementCollector(doc).OfCategory(category).WhereElementIsNotElementType().GetElementCount();

        private static TypeKind? KindOf(FamilySymbol symbol)
        {
            Category? category = symbol.Category;
            if (category == null)
            {
                return null;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_Doors))
            {
                return TypeKind.Door;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_Windows))
            {
                return TypeKind.Window;
            }

            if (RevitCompat.IsCategory(category, BuiltInCategory.OST_Columns) || RevitCompat.IsCategory(category, BuiltInCategory.OST_StructuralColumns))
            {
                return TypeKind.Column;
            }

            if (category.CategoryType != CategoryType.Model)
            {
                return null; // ký hiệu, khung tên, nhãn…: không đặt bằng lệnh này
            }

            Family? family = symbol.Family;
            return family == null || family.IsInPlace ? (TypeKind?)null : TypeKind.Family;
        }

        private static PlacementKind PlacementOf(FamilySymbol symbol)
        {
            switch (symbol.Family?.FamilyPlacementType)
            {
                case FamilyPlacementType.OneLevelBased:
                    return PlacementKind.OneLevel;
                case FamilyPlacementType.TwoLevelsBased:
                    return PlacementKind.TwoLevels;
                case FamilyPlacementType.OneLevelBasedHosted:
                    return PlacementKind.Hosted;
                case FamilyPlacementType.WorkPlaneBased:
                    return PlacementKind.WorkPlane;
                case FamilyPlacementType.ViewBased:
                    return PlacementKind.ViewBased;
                default:
                    return PlacementKind.Other;
            }
        }

        /// <summary>
        /// Phần tử người dùng thấy như phần tử riêng: không phải sketch, mặt phẳng sketch, nét sketch hay phần tử không có nhóm. Dùng chung cho
        /// số phần tử phụ thuộc ở thẻ xoá và cho việc đếm phần tử mới (<see cref="ModelElementIds"/>).
        /// </summary>
        private static bool IsUserVisible(Element? element)
        {
            if (element == null || element.Category == null || element is Sketch || element is SketchPlane)
            {
                return false;
            }

            return element.Category.BuiltInCategory != BuiltInCategory.OST_SketchLines;
        }

        private static ElementInfo Describe(Document doc, Element element)
        {
            string name;
            if (element is FamilyInstance instance && instance.Symbol != null)
            {
                name = instance.Symbol.FamilyName + ": " + instance.Symbol.Name;
            }
            else if (doc.GetElement(element.GetTypeId()) is ElementType type)
            {
                name = type.FamilyName + ": " + type.Name;
                if (!string.IsNullOrEmpty(element.Name) && element.Name != type.Name)
                {
                    name = element.Name + " (" + name + ")";
                }
            }
            else
            {
                name = element.Name;
            }

            return new ElementInfo(RevitCompat.IdValue(element.Id), element.Category?.Name ?? "(no category)", name)
            {
                LevelName = (doc.GetElement(element.LevelId) as Level)?.Name,
                IsType = element is ElementType,
                IsLevel = element is Level,
            };
        }
    }
}
