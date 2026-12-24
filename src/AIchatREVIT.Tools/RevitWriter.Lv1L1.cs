using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L1: ghi Revit cho <c>create_material</c>, <c>create_type</c> (lớp lệnh <c>TypeMaterialTools</c>). Hàm Revit API
    /// dùng ở đây (<c>Material.Create</c>, <c>ElementType.Duplicate</c>, <c>CompoundStructure.CreateSimpleCompoundStructure</c>,
    /// <c>SetNumberOfShellLayers</c>, <c>HostObjAttributes.SetCompoundStructure</c>, <c>FillPatternElement.GetFillPatternElementByName</c>)
    /// có cùng chữ ký ở cả bốn đời 2024–2027 (build bốn đời đạt). Chưa chạy trên Revit thật.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public Lv1L1CreatedMaterial Lv1L1CreateMaterial(Lv1L1MaterialRequest request)
        {
            ElementId id = Material.Create(_doc, request.Name);
            Material material = (Material)_doc.GetElement(id);
            material.Color = new Color(request.Red, request.Green, request.Blue);
            material.Transparency = request.TransparencyPercent;
            if (request.SurfacePattern != null)
            {
                material.SurfaceForegroundPatternId = PatternId(request.SurfacePattern, "surface_pattern");
            }

            if (request.CutPattern != null)
            {
                material.CutForegroundPatternId = PatternId(request.CutPattern, "cut_pattern");
            }

            return new Lv1L1CreatedMaterial { Id = RevitCompat.IdValue(id), Name = material.Name };
        }

        private ElementId PatternId(string name, string path)
        {
            FillPatternElement? pattern = FillPatternElement.GetFillPatternElementByName(_doc, FillPatternTarget.Drafting, name)
                ?? FillPatternElement.GetFillPatternElementByName(_doc, FillPatternTarget.Model, name);
            if (pattern == null)
            {
                List<FillPatternElement> all = new FilteredElementCollector(_doc).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>().ToList();
                pattern = all.FirstOrDefault(p => FillPatternNames.Same(p.Name, name));
                if (pattern != null)
                {
                    return pattern.Id;
                }

                List<string> names = all
                    .Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(ToolLimits.MaxListItems).ToList();
                throw new ToolException(path + ": " + ToolErrors.NotFound("fill pattern", name, names) + " Nothing was changed.");
            }

            return pattern.Id;
        }

        public Lv1L1CreatedType Lv1L1CreateType(Lv1L1TypeRequest request)
        {
            var created = new List<Lv1L1CreatedMaterial>();
            foreach (Lv1L1MaterialRequest material in request.NewMaterials)
            {
                created.Add(Lv1L1CreateMaterial(material));
            }

            ElementType source = _doc.GetElement(RevitCompat.ToId(request.BasedOnId)) as ElementType
                ?? throw new ToolException("Type " + RevitBackend.Id(request.BasedOnId) + " no longer exists. Call list_types. Nothing was changed.");
            if (!(source is HostObjAttributes) || (source is WallType wallType && wallType.Kind != WallKind.Basic))
            {
                throw new ToolException("\"" + source.FamilyName + ": " + source.Name + "\" has no layers to copy (only basic wall, floor, roof and ceiling types do). "
                    + "Choose another based_on. Nothing was changed.");
            }

            var layers = new List<CompoundStructureLayer>();
            foreach (Lv1L1LayerRequest layer in request.Layers)
            {
                ElementId materialId = layer.MaterialId.HasValue
                    ? RevitCompat.ToId(layer.MaterialId.Value)
                    : RevitCompat.ToId(created[layer.NewMaterialIndex ?? 0].Id);
                layers.Add(new CompoundStructureLayer(layer.Thickness, FunctionOf(layer.Function), materialId));
            }

            ElementType duplicate;
            try
            {
                duplicate = source.Duplicate(request.Name);
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException ex)
            {
                throw new ToolException("Revit did not accept the name \"" + request.Name + "\": " + ex.Message + " Choose another name. Nothing was changed.", ex);
            }

            var host = (HostObjAttributes)duplicate;
            try
            {
                CompoundStructure structure = CompoundStructure.CreateSimpleCompoundStructure(layers);

                // Mọi lớp mặc định nằm trong lõi (không có lớp vỏ): lớp trước lớp kết cấu đầu tiên là vỏ ngoài (trên), sau lớp kết cấu
                // cuối cùng là vỏ trong (dưới), để tường / sàn có ranh giới lõi đúng.
                int first = layers.FindIndex(l => l.Function == MaterialFunctionAssignment.Structure);
                int last = layers.FindLastIndex(l => l.Function == MaterialFunctionAssignment.Structure);
                if (first > 0)
                {
                    structure.SetNumberOfShellLayers(ShellLayerType.Exterior, first);
                }

                if (last >= 0 && last < layers.Count - 1)
                {
                    structure.SetNumberOfShellLayers(ShellLayerType.Interior, layers.Count - 1 - last);
                }

                if (host is FloorType || host is CeilingType)
                {
                    // S2 (dùng thử 24/12/2026, Revit 2024): cấu trúc dựng mới mang kiểu bọc đầu tường, sàn và trần từ chối ("wrong EndCap condition").
                    // Tài liệu EndCapCondition: "Floors and roofs must use NoEndCap". Lấy đúng giá trị của loại gốc. Tường và mái đang chạy: không đụng.
                    structure.EndCap = host.GetCompoundStructure()?.EndCap ?? EndCapCondition.NoEndCap;
                }

                host.SetCompoundStructure(structure);
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                throw new ToolException("Revit did not accept these layers: " + ex.Message + " Check the thicknesses and that at least one layer is the structure. Nothing was changed.", ex);
            }

            _doc.Regenerate();
            return new Lv1L1CreatedType
            {
                Id = RevitCompat.IdValue(host.Id),
                Name = host.Name,
                TotalThickness = host.GetCompoundStructure()?.GetWidth(),
                CreatedMaterials = created,
                Layers = RevitBackend.LayersOf(_doc, host),
            };
        }

        /// <summary>
        /// Việc sau cầu thang (đợt LV1, L1), chạy sau khi scope cầu thang commit (<see cref="RevitTransactions.AfterStairsScope"/>): lan can nếu
        /// Revit chưa tự dựng (<c>Railing.Create</c> trên cầu thang), khoét lỗ trên sàn tầng đỉnh (<c>NewOpening</c> theo hộp bao cầu thang),
        /// rồi nối thêm tầng (<c>MultistoryStairs.Create</c> + <c>ConnectLevels</c>). Lan can dựng trước khi nối tầng vì Revit dựng lan can
        /// cho mọi tầng của cầu thang nhiều tầng.
        /// </summary>
        private void QueueStairsFollowUp(ElementId stairsId, StairsRequest request, CreatedStairs result)
        {
            if (request.RailingTypeId.HasValue)
            {
                ElementId railingTypeId = RevitCompat.ToId(request.RailingTypeId.Value);
                RevitTransactions.AfterStairsScope(_doc, "add railings to the stairs", () =>
                {
                    var stairs = (Autodesk.Revit.DB.Architecture.Stairs)_doc.GetElement(stairsId);
                    if (stairs.GetAssociatedRailings().Count == 0)
                    {
                        result.RailingsAdded = Autodesk.Revit.DB.Architecture.Railing.Create(_doc, stairsId, railingTypeId, Autodesk.Revit.DB.Architecture.RailingPlacementPosition.Treads).Count;
                    }
                });
            }

            if (request.RemoveRailings)
            {
                // Trước khi nối tầng: cầu thang nhiều tầng chép lan can của cầu thang này lên các tầng nối thêm.
                RevitTransactions.AfterStairsScope(_doc, "remove the railings Revit added to the stairs", () => result.RailingsRemoved = RemoveOwnRailings(stairsId));
            }

            if (request.CutFloorLevelId.HasValue)
            {
                long levelId = request.CutFloorLevelId.Value;
                RevitTransactions.AfterStairsScope(_doc, "cut the floor above the stairs", () => result.FloorsCut = CutFloorsOver(stairsId, levelId), essential: true);
            }

            if (request.ThroughLevelIds.Count > 0)
            {
                var levelIds = new HashSet<ElementId>(request.ThroughLevelIds.Select(RevitCompat.ToId));
                RevitTransactions.AfterStairsScope(_doc, "continue the stairs to more levels", () =>
                {
                    var stairs = (Autodesk.Revit.DB.Architecture.Stairs)_doc.GetElement(stairsId);
                    if (!Autodesk.Revit.DB.Architecture.MultistoryStairs.IsAcceptableForMultistoryStairs(stairs))
                    {
                        throw new ToolException("these stairs cannot be made multistory (use a component-based stairs type)");
                    }

                    Autodesk.Revit.DB.Architecture.MultistoryStairs multistory = Autodesk.Revit.DB.Architecture.MultistoryStairs.Create(stairs);
                    multistory.ConnectLevels(levelIds);
                    result.ConnectedLevels = levelIds.Count;
                }, essential: true);
            }
        }

        /// <summary>
        /// Gỡ lan can Revit vừa tự dựng cho cầu thang do CHÍNH lệnh này tạo; trả số lan can đã gỡ. Ngoại lệ hẹp của luật "xoá luôn hỏi" (chủ dự án
        /// duyệt 24/12/2026): danh sách chỉ lấy từ cầu thang mới, không nhận id nào từ trợ lý hay khách.
        /// </summary>
        private int RemoveOwnRailings(ElementId newStairsId)
        {
            var stairs = (Autodesk.Revit.DB.Architecture.Stairs)_doc.GetElement(newStairsId);
            List<long> ownRailings = stairs.GetAssociatedRailings().Select(RevitCompat.IdValue).ToList();
            if (ownRailings.Count > 0)
            {
                Delete(ownRailings);
            }

            return ownRailings.Count;
        }

        /// <summary>Khoét lỗ chữ nhật theo hộp bao cầu thang trên mọi sàn của tầng <paramref name="levelId"/> nằm chồng lên cầu thang; trả số sàn đã khoét.</summary>
        private int CutFloorsOver(ElementId stairsId, long levelId)
        {
            BoundingBoxXYZ? box = _doc.GetElement(stairsId)?.get_BoundingBox(null);
            if (box == null)
            {
                return 0;
            }

            int cut = 0;
            ElementId level = RevitCompat.ToId(levelId);
            foreach (Floor floor in new FilteredElementCollector(_doc).OfClass(typeof(Floor)).Cast<Floor>().ToList())
            {
                BoundingBoxXYZ? floorBox = floor.get_BoundingBox(null);
                if (floor.LevelId != level || floorBox == null
                    || floorBox.Max.X < box.Min.X || floorBox.Min.X > box.Max.X || floorBox.Max.Y < box.Min.Y || floorBox.Min.Y > box.Max.Y)
                {
                    continue;
                }

                double z = floorBox.Max.Z;
                var profile = new CurveArray();
                var corners = new[] { new XYZ(box.Min.X, box.Min.Y, z), new XYZ(box.Max.X, box.Min.Y, z), new XYZ(box.Max.X, box.Max.Y, z), new XYZ(box.Min.X, box.Max.Y, z) };
                for (int i = 0; i < corners.Length; i++)
                {
                    profile.Append(Line.CreateBound(corners[i], corners[(i + 1) % corners.Length]));
                }

                _doc.Create.NewOpening(floor, profile, true);
                cut++;
            }

            return cut;
        }

        private static MaterialFunctionAssignment FunctionOf(Lv1L1LayerFunction function)
        {
            switch (function)
            {
                case Lv1L1LayerFunction.Structure: return MaterialFunctionAssignment.Structure;
                case Lv1L1LayerFunction.Substrate: return MaterialFunctionAssignment.Substrate;
                case Lv1L1LayerFunction.Insulation: return MaterialFunctionAssignment.Insulation;
                case Lv1L1LayerFunction.Finish1: return MaterialFunctionAssignment.Finish1;
                case Lv1L1LayerFunction.Finish2: return MaterialFunctionAssignment.Finish2;
                default: return MaterialFunctionAssignment.Membrane;
            }
        }
    }
}
