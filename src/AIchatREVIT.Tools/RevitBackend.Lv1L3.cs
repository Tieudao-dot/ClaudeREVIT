using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D": hộp bao ba chiều, chụp góc 3D tạm và tóm tắt hình học một phần tử. Chỉ đọc, trừ
    /// <see cref="ExportLv1L3Angle"/> mở Transaction TẠM luôn huỷ qua <see cref="RunWrite{T}"/> (cùng cách lệnh xuất IFC của đợt nâng cấp
    /// 2): mô hình và danh sách view không đổi, không có bước Ctrl+Z. Các hàm Revit API ở đây (<c>Element.get_BoundingBox</c>,
    /// <c>JoinGeometryUtils.GetJoinedElements / IsCuttingElementInJoin</c>, <c>InstanceVoidCutUtils</c>, <c>SolidSolidCutUtils</c>,
    /// <c>Element.GetMaterialIds</c>) có cùng chữ ký ở cả bốn đời 2024 – 2027 (kiểm RevitAPI.xml của gói Nice3point, 11/12/2026).
    /// </summary>
    public sealed partial class RevitBackend
    {
        /// <summary>Nhóm phần tử mô hình dùng để tính hộp bao của cả mô hình (cùng danh sách với phạm vi hộp cắt của view 3D, N3).</summary>
        private static readonly ICollection<BuiltInCategory> Lv1L3ModelCategories = new[]
        {
            BuiltInCategory.OST_Walls,
            BuiltInCategory.OST_Floors,
            BuiltInCategory.OST_Roofs,
            BuiltInCategory.OST_Columns,
            BuiltInCategory.OST_StructuralColumns,
            BuiltInCategory.OST_StructuralFraming,
            BuiltInCategory.OST_Stairs,
            BuiltInCategory.OST_Doors,
            BuiltInCategory.OST_Windows,
            BuiltInCategory.OST_Ceilings,
            BuiltInCategory.OST_GenericModel,
            BuiltInCategory.OST_Furniture,
        };

        /// <summary>Tên lệnh <c>get_view_image</c>: Transaction tạm của việc chụp góc 3D mang tên bước Ctrl+Z của lệnh đó (bị huỷ nên khách không thấy).</summary>
        private const string Lv1L3ImageToolName = "get_view_image";

        public ViewBox3? GetLv1L3ModelBox()
        {
            var boxes = new List<ViewBox3>();
            foreach (Element element in new FilteredElementCollector(Doc).WherePasses(new ElementMulticategoryFilter(Lv1L3ModelCategories)).WhereElementIsNotElementType())
            {
                ViewBox3? box = Lv1L3Box(element);
                if (box != null)
                {
                    boxes.Add(box);
                }
            }

            return ViewBox3.Union(boxes);
        }

        public ViewBox3 GetLv1L3ElementsBox(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            var boxes = new List<ViewBox3>();
            foreach (long id in ids)
            {
                Element element = FindElement(doc, id);
                ViewBox3? box = element is ElementType || element is View ? null : Lv1L3Box(element);
                if (box == null)
                {
                    throw new ToolException("Element " + Id(id) + " has no 3D shape (it is a type, a view, a level or an annotation), so a box cannot be built around it. "
                        + "Use element ids of walls, floors, roofs, columns and similar. Nothing was changed.");
                }

                boxes.Add(box);
            }

            return ViewBox3.Union(boxes) ?? throw new ToolException("No element ids were given. Nothing was changed.");
        }

        public void ExportLv1L3Angle(Lv1L3AngleShot shot, int pixelSize, string folder)
        {
            // Transaction tạm luôn huỷ: view 3D tạm biến mất cùng nó. Không qua cổng ghi vì mô hình không đổi; việc hỏi người dùng
            // (ViewImagePolicy) đã xong ở get_view_image trước khi tới đây.
            RunWrite(Lv1L3ImageToolName, WriteScope.ExportTemporaryTransaction, writer =>
            {
                ((RevitWriter)writer).ExportLv1L3AngleImage(shot, pixelSize, folder);
                return true;
            });
        }

        public Lv1L3Inspection InspectLv1L3Element(long elementId)
        {
            Document doc = Doc;
            Element element = FindElement(doc, elementId);
            if (element is ElementType || element is View || element is Level || element is Grid)
            {
                throw new ToolException("Element " + Id(elementId) + " is a " + (element.Category?.Name ?? element.GetType().Name)
                    + " (a type, view, level or grid), not a model element with a shape. Use list_elements or find_elements to get ids of walls, floors, roofs, columns and so on.");
            }

            var info = new Lv1L3Inspection
            {
                Id = elementId,
                Category = element.Category?.Name ?? "(no category)",
                Name = Lv1L3NameOf(doc, element),
                Box = Lv1L3Box(element),
            };

            if (doc.GetElement(element.LevelId) is Level level)
            {
                info.LevelName = level.Name;
            }

            if (RevitCompat.TopLevelId(element) is ElementId topId && doc.GetElement(topId) is Level top)
            {
                info.TopLevelName = top.Name;
            }

            Lv1L3ReadSolids(element, info);
            Lv1L3ReadJoins(doc, element, info);
            info.Cuts = Lv1L3Ids(() => InstanceVoidCutUtils.GetElementsBeingCut(element)).Union(Lv1L3Ids(() => SolidSolidCutUtils.GetSolidsBeingCut(element))).ToList();
            info.CutBy = Lv1L3Ids(() => InstanceVoidCutUtils.GetCuttingVoidInstances(element)).Union(Lv1L3Ids(() => SolidSolidCutUtils.GetCuttingSolids(element))).ToList();
            info.Materials = element.GetMaterialIds(false).Select(m => doc.GetElement(m) as Material).Where(m => m != null).Select(m => m!.Name)
                .Distinct(StringComparer.Ordinal).ToList();
            return info;
        }

        private static ViewBox3? Lv1L3Box(Element element)
        {
            BoundingBoxXYZ? box = element.get_BoundingBox(null);
            if (box == null)
            {
                return null;
            }

            return new ViewBox3(new Vec3(box.Min.X, box.Min.Y, box.Min.Z), new Vec3(box.Max.X, box.Max.Y, box.Max.Z));
        }

        private static string Lv1L3NameOf(Document doc, Element element)
        {
            if (element is FamilyInstance instance && instance.Symbol != null)
            {
                return instance.Symbol.FamilyName + ": " + instance.Symbol.Name;
            }

            if (doc.GetElement(element.GetTypeId()) is ElementType type)
            {
                return type.FamilyName + ": " + type.Name;
            }

            return element.Name;
        }

        /// <summary>Thể tích tổng, số mặt và mặt lớn nhất của mọi khối đặc của phần tử (family lồng đọc qua <c>GetInstanceGeometry</c>).</summary>
        private static void Lv1L3ReadSolids(Element element, Lv1L3Inspection info)
        {
            GeometryElement? geometry = element.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false });
            if (geometry == null)
            {
                return;
            }

            double volume = 0;
            int faces = 0;
            double largest = 0;
            Vec3? normal = null;
            bool any = false;
            foreach (Solid solid in Lv1L3Solids(geometry, 0))
            {
                any = true;
                volume += solid.Volume;
                foreach (Face face in solid.Faces)
                {
                    faces++;
                    double area = face.Area;
                    if (area > largest)
                    {
                        largest = area;
                        normal = face is PlanarFace planar ? new Vec3(planar.FaceNormal.X, planar.FaceNormal.Y, planar.FaceNormal.Z) : (Vec3?)null;
                    }
                }
            }

            if (any)
            {
                info.Volume = volume;
                info.FaceCount = faces;
                info.LargestFaceArea = largest;
                info.LargestFaceNormal = normal;
            }
        }

        private static IEnumerable<Solid> Lv1L3Solids(GeometryElement geometry, int depth)
        {
            foreach (GeometryObject item in geometry)
            {
                if (item is Solid solid && solid.Volume > 0 && solid.Faces.Size > 0)
                {
                    yield return solid;
                }
                else if (item is GeometryInstance instance && depth < 8)
                {
                    foreach (Solid inner in Lv1L3Solids(instance.GetInstanceGeometry(), depth + 1))
                    {
                        yield return inner;
                    }
                }
            }
        }

        private static void Lv1L3ReadJoins(Document doc, Element element, Lv1L3Inspection info)
        {
            List<ElementId> joinedIds;
            try
            {
                joinedIds = JoinGeometryUtils.GetJoinedElements(doc, element).ToList();
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return; // loại phần tử này không có nối hình học
            }

            info.JoinedTotal = joinedIds.Count;
            var joined = new List<Lv1L3Joined>();
            foreach (ElementId id in joinedIds.Take(ToolLimits.MaxInspectJoined))
            {
                Element? other = doc.GetElement(id);
                if (other == null)
                {
                    continue;
                }

                string role = "joined";
                try
                {
                    if (JoinGeometryUtils.IsCuttingElementInJoin(doc, element, other))
                    {
                        role = "cuts";
                    }
                    else if (JoinGeometryUtils.IsCuttingElementInJoin(doc, other, element))
                    {
                        role = "cut_by";
                    }
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException)
                {
                    // Không biết bên nào cắt: giữ "joined".
                }

                joined.Add(new Lv1L3Joined(RevitCompat.IdValue(id), other.Category?.Name ?? "(no category)", Lv1L3NameOf(doc, other), role));
            }

            info.Joined = joined;
        }

        /// <summary>Id trả về của một hàm cắt; phần tử không thuộc loại hỗ trợ thì Revit ném lỗi: coi như không có.</summary>
        private static List<long> Lv1L3Ids(Func<IEnumerable<ElementId>> read)
        {
            try
            {
                return read().Select(RevitCompat.IdValue).Distinct().OrderBy(i => i).ToList();
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                return new List<long>();
            }
        }
    }
}
