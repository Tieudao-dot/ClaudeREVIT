using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L1: phần đọc Revit mới (lớp cấu tạo của loại, vật liệu, ngữ cảnh get_model_info, cao độ Z của phần tử). Chỉ đọc,
    /// luồng chính. Chưa chạy trên Revit thật (<c>docs/checklist-lv1.md</c>, phần L1). Hàm Revit API dùng ở đây có cùng chữ ký ở cả
    /// bốn đời 2024–2027 (kiểm bằng cách build bốn đời với gói tham chiếu Nice3point).
    /// </summary>
    public sealed partial class RevitBackend
    {
        public ModelContext Lv1L1GetModelContext()
        {
            Document doc = Doc;
            var context = new ModelContext { SelectionCount = _selection?.Invoke()?.Count ?? 0 };
            View? view = doc.ActiveView;
            if (view != null)
            {
                context.ActiveViewId = RevitCompat.IdValue(view.Id);
                if (!view.IsTemplate && view.ViewType != ViewType.Schedule && view.ViewType != ViewType.DrawingSheet)
                {
                    context.ActiveViewScale = view.Scale;
                }
            }

            ProjectInfo? info = doc.ProjectInformation;
            if (info != null)
            {
                context.ProjectName = info.Name;
                context.ProjectNumber = info.Number;
                context.ProjectAddress = info.Address;
                context.ProjectClient = info.ClientName;
                context.ProjectStatus = info.Status;
            }

            context.HasTitleBlockType = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsElementType().GetElementCount() > 0;
            try
            {
                context.WarningCount = doc.GetWarnings().Count;
            }
            catch (System.Exception)
            {
                context.WarningCount = null;
            }

            return context;
        }

        /// <summary>Các lớp cấu tạo của loại tường / sàn / mái / trần (rỗng nếu không có, vd tường kính).</summary>
        internal static IReadOnlyList<LayerInfo> LayersOf(Document doc, HostObjAttributes type)
        {
            CompoundStructure? structure = type.GetCompoundStructure();
            if (structure == null)
            {
                return new LayerInfo[0];
            }

            var layers = new List<LayerInfo>();
            foreach (CompoundStructureLayer layer in structure.GetLayers())
            {
                string material = doc.GetElement(layer.MaterialId) is Material m ? m.Name : "<by category>";
                layers.Add(new LayerInfo(material, layer.Width, FunctionName(layer.Function)));
            }

            return layers;
        }

        internal static string FunctionName(MaterialFunctionAssignment function)
        {
            switch (function)
            {
                case MaterialFunctionAssignment.Structure: return "structure";
                case MaterialFunctionAssignment.Substrate: return "substrate";
                case MaterialFunctionAssignment.Insulation: return "insulation";
                case MaterialFunctionAssignment.Finish1: return "finish1";
                case MaterialFunctionAssignment.Finish2: return "finish2";
                case MaterialFunctionAssignment.Membrane: return "membrane";
                default: return "other";
            }
        }

        private static TypeInfo HostType(Document doc, HostObjAttributes type, TypeKind kind, string fallbackCategory) =>
            new TypeInfo(RevitCompat.IdValue(type.Id), kind, type.FamilyName, type.Name, type.Category?.Name ?? fallbackCategory)
            {
                Thickness = type.GetCompoundStructure()?.GetWidth(),
                Layers = LayersOf(doc, type),
            };

        private static IReadOnlyList<TypeInfo> MaterialTypes(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(Material)).Cast<Material>()
                .Select(m =>
                {
                    Color? color = m.Color;
                    bool hasColor = color != null && color.IsValid;
                    return new TypeInfo(RevitCompat.IdValue(m.Id), TypeKind.Material, "Material", m.Name, "Materials")
                    {
                        ColorHex = hasColor
                            ? "#" + color!.Red.ToString("X2", CultureInfo.InvariantCulture) + color.Green.ToString("X2", CultureInfo.InvariantCulture) + color.Blue.ToString("X2", CultureInfo.InvariantCulture)
                            : null,
                        TransparencyPercent = m.Transparency,
                    };
                })
                .ToList();

        /// <summary>Cao độ Z của phần tử: hộp bao (Z thấp nhất / cao nhất) và độ lệch chân / đỉnh so với tầng nếu là tường hoặc cột.</summary>
        internal static ZExtent? ZOf(Element element)
        {
            BoundingBoxXYZ? box = element.get_BoundingBox(null);
            if (box == null)
            {
                return null;
            }

            var z = new ZExtent { MinZ = box.Min.Z, MaxZ = box.Max.Z };
            if (element is Wall)
            {
                z.BaseOffset = element.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET)?.AsDouble();
                z.TopOffset = RevitCompat.TopLevelId(element) != null ? element.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET)?.AsDouble() : null;
            }
            else if (element.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM) is Parameter baseOffset && baseOffset.StorageType == StorageType.Double)
            {
                z.BaseOffset = baseOffset.AsDouble();
                Parameter? topOffset = element.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM);
                z.TopOffset = topOffset != null && topOffset.StorageType == StorageType.Double ? topOffset.AsDouble() : (double?)null;
            }

            return z;
        }
    }
}
