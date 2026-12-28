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
    /// <c>SetNumberOfShellLayers</c>, <c>HostObjAttributes.SetCompoundStructure</c>, <c>FillPatternElement.GetFillPattern</c>)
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
            // Lỗi dùng thử S11: tên mẫu tô đặc của Revit có dấu < > ("<Solid fill>"), nên không dùng GetFillPatternElementByName.
            List<FillPatternName> patterns = new FilteredElementCollector(_doc).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>()
                .Select(p =>
                {
                    FillPattern fill = p.GetFillPattern();
                    return new FillPatternName(RevitCompat.IdValue(p.Id), p.Name, fill.Target == FillPatternTarget.Drafting, fill.IsSolidFill);
                })
                .ToList();
            FillPatternName? pattern = FillPatternNames.Find(patterns, name);
            if (pattern == null)
            {
                List<string> names = patterns.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(ToolLimits.MaxListItems).ToList();
                throw new ToolException(path + ": " + ToolErrors.NotFound("fill pattern", name, names) + " Nothing was changed.");
            }

            return RevitCompat.ToId(pattern.Id);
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
                // Lỗi dùng thử S2: cấu trúc dựng mới mang EndCap kiểu tường, sàn và trần từ chối. Với hai loại đó sửa cấu trúc của chính loại
                // vừa nhân bản: SetLayers thay toàn bộ lớp (bỏ luôn lớp tôn sóng, lớp dày thay đổi, chỉ số lớp kết cấu, mọi lớp về lõi).
                CompoundStructure? existing = host.GetCompoundStructure();
                LayerStructurePlan plan = LayerStructurePlan.For(request.Kind, existing != null);
                CompoundStructure structure;
                if (plan.EditSourceStructure)
                {
                    structure = existing!;
                    structure.SetLayers(layers);
                }
                else
                {
                    structure = CompoundStructure.CreateSimpleCompoundStructure(layers);
                    if (plan.NewStructureNeedsNoEndCap)
                    {
                        structure.EndCap = EndCapCondition.NoEndCap;
                    }
                }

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
        private void QueueStairsFollowUp(ElementId stairsId, StairsRequest request, CreatedStairs result, HashSet<long>? railingsBefore)
        {
            // Lỗi dùng thử S10: gỡ lan can Revit tự dựng, TRƯỚC khi nối tầng (cầu thang nhiều tầng sẽ không chép chúng lên). Chỉ khi việc này
            // chung được một bước Ctrl+Z với cầu thang; không thì để nguyên lan can và lệnh báo lại. Gỡ hỏng thì chỉ việc gỡ bị huỷ, cầu thang giữ.
            if (railingsBefore != null && RevitTransactions.StairsStepsShareOneUndoStep(_doc))
            {
                RevitTransactions.AfterStairsScope(_doc, "remove the railings Revit made for the stairs", () => result.RailingsRemoved = RemoveOwnRailings(stairsId, railingsBefore));
            }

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

        private HashSet<long> AllRailingIds() => new HashSet<long>(new FilteredElementCollector(_doc)
            .OfClass(typeof(Autodesk.Revit.DB.Architecture.Railing)).ToElementIds().Select(RevitCompat.IdValue));

        /// <summary>
        /// Lỗi dùng thử S10: ngoại lệ DUY NHẤT không qua thẻ hỏi, chỉ lan can gắn với cầu thang lệnh vừa tạo và chưa có trước lệnh
        /// (<see cref="StairsRailingCleanup"/>). Revit kéo theo cả cầu thang hay một lan can có sẵn thì ném lỗi để Transaction huỷ việc gỡ.
        /// </summary>
        private int RemoveOwnRailings(ElementId stairsId, HashSet<long> before)
        {
            _doc.Regenerate();
            var stairs = (Autodesk.Revit.DB.Architecture.Stairs)_doc.GetElement(stairsId);
            IReadOnlyList<long> own = StairsRailingCleanup.Plan(stairs.GetAssociatedRailings().Select(RevitCompat.IdValue), before);
            if (own.Count == 0)
            {
                return 0;
            }

            try
            {
                Delete(own);
            }
            catch (ToolException ex)
            {
                // Câu của Delete nói "cả lệnh đã hoàn tác"; ở đây chỉ việc gỡ bị huỷ, cầu thang vẫn được tạo.
                throw new ToolException("Revit refused to delete them.", ex);
            }

            if (_doc.GetElement(stairsId) == null || before.Any(id => _doc.GetElement(RevitCompat.ToId(id)) == null))
            {
                throw new ToolException("removing them would also have removed the stairs or a railing that existed before.");
            }

            return own.Count;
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
