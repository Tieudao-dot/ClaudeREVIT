using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt LV1, luồng L1: phần giả của vật liệu, loại, ngữ cảnh get_model_info và cao độ Z. Loại / vật liệu mới nằm trong <see cref="Types"/>
    /// (được chụp và khôi phục khi hoàn tác, rollback); mọi thao tác ghi gọi <see cref="WriteOp"/> đầu tiên.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Mẫu tô có sẵn trong dự án giả (create_material kiểm tên mẫu tô).</summary>
        public HashSet<string> Lv1L1FillPatterns { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "<Solid fill>", "Diagonal crosshatch" }; // như Revit thật: mẫu có sẵn mang ngoặc nhọn trong tên

        /// <summary>Tên dự án giả (bước test LV1-L1: thử tên rất dài, nhiều dòng, chứa lời "ra lệnh"); null = "Fake project".</summary>
        public string? Lv1L1ProjectName { get; set; }

        /// <summary>Số cảnh báo Revit giả báo trong get_model_info.</summary>
        public int Lv1L1WarningCount { get; set; }

        /// <summary>Vật liệu có sẵn như template kiến trúc.</summary>
        private void AddLv1L1Types()
        {
            AddType(TypeKind.Material, "Material", "Concrete, Cast-in-Place gray", "Materials").ColorHex = "#808080";
            AddType(TypeKind.Material, "Material", "Brick, Common", "Materials").ColorHex = "#B25E48";
            AddType(TypeKind.Material, "Material", "Glass", "Materials");
            AddType(TypeKind.Railing, "Railing", "Handrail - Rectangular", "Railings", isDefault: true);
            AddType(TypeKind.Railing, "Railing", "Guardrail - Pipe", "Railings");
            AddType(TypeKind.Ceiling, "Compound Ceiling", "600 x 600mm Grid", "Ceilings", isDefault: true);
            AddType(TypeKind.Ceiling, "Basic Ceiling", "Generic", "Ceilings");
        }

        public ModelContext Lv1L1GetModelContext()
        {
            Touch("Lv1L1GetModelContext");
            return new ModelContext
            {
                ActiveViewId = 777,
                ActiveViewScale = 100,
                SelectionCount = Selection.Count,
                ProjectName = Lv1L1ProjectName ?? "Fake project",
                ProjectNumber = "P-001",
                HasTitleBlockType = Types.Any(t => t.Kind == TypeKind.TitleBlock),
                WarningCount = Lv1L1WarningCount,
            };
        }

        public Lv1L1CreatedMaterial Lv1L1CreateMaterial(Lv1L1MaterialRequest request)
        {
            WriteOp();
            if (Types.Any(t => t.Kind == TypeKind.Material && string.Equals(t.TypeName, request.Name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("Vật liệu giả đã có tên " + request.Name);
            }

            foreach (string? pattern in new[] { request.SurfacePattern, request.CutPattern })
            {
                if (pattern != null && !Lv1L1FillPatterns.Any(p => FillPatternNames.Same(p, pattern)))
                {
                    throw new ToolException("fill pattern \"" + pattern + "\" not found. Nothing was changed.");
                }
            }

            TypeInfo material = AddType(TypeKind.Material, "Material", request.Name, "Materials");
            material.ColorHex = "#" + request.Red.ToString("X2", CultureInfo.InvariantCulture) + request.Green.ToString("X2", CultureInfo.InvariantCulture) + request.Blue.ToString("X2", CultureInfo.InvariantCulture);
            material.TransparencyPercent = request.TransparencyPercent;
            Lv1L1AsElement(material);
            return new Lv1L1CreatedMaterial { Id = material.Id, Name = material.TypeName };
        }

        public Lv1L1CreatedType Lv1L1CreateType(Lv1L1TypeRequest request)
        {
            WriteOp();
            var created = new List<Lv1L1CreatedMaterial>();
            foreach (Lv1L1MaterialRequest material in request.NewMaterials)
            {
                created.Add(Lv1L1CreateMaterial(material));
            }

            TypeInfo source = Type(request.BasedOnId, request.Kind);
            if (Types.Any(t => t.Kind == request.Kind && string.Equals(t.TypeName, request.Name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("Loại giả đã có tên " + request.Name);
            }

            var layers = new List<LayerInfo>();
            foreach (Lv1L1LayerRequest layer in request.Layers)
            {
                long materialId = layer.MaterialId ?? created[layer.NewMaterialIndex!.Value].Id;
                TypeInfo material = Types.First(t => t.Id == materialId && t.Kind == TypeKind.Material);
                layers.Add(new LayerInfo(material.TypeName, layer.Thickness, FunctionName(layer.Function)));
            }

            TypeInfo type = AddType(request.Kind, source.FamilyName, request.Name, source.Category);
            type.Layers = layers;
            type.Thickness = layers.Sum(l => l.Thickness);
            type.Placement = source.Placement;
            Lv1L1AsElement(type);
            return new Lv1L1CreatedType { Id = type.Id, Name = type.TypeName, TotalThickness = type.Thickness, CreatedMaterials = created, Layers = layers };
        }

        /// <summary>Loại và vật liệu mới cũng là phần tử của mô hình (như Revit thật): có trong danh sách phần tử, nên số phần tử khai cho cổng kiểm được.</summary>
        private void Lv1L1AsElement(TypeInfo type) =>
            Add(new FakeElement { Id = type.Id, Category = type.Category, Name = type.FullName, IsType = true, InListElements = false });

        private static string FunctionName(Lv1L1LayerFunction function) => function.ToString().ToLowerInvariant();

        /// <summary>Cao độ Z của phần tử giả: tường và cột (chân = cao độ tầng + lệch chân, đỉnh = chân + chiều cao); phần tử khác không có.</summary>
        private ZExtent? Lv1L1ZOf(FakeElement e)
        {
            if (!e.LevelId.HasValue || (e.Category != "Walls" && e.Category != "Columns" && e.Category != "Structural Columns"))
            {
                return null;
            }

            LevelInfo? level = Levels.FirstOrDefault(l => l.Id == e.LevelId.Value);
            if (level == null)
            {
                return null;
            }

            double baseOffset = e.Extra.TryGetValue("lv1l1.baseOffset", out object? b) && b is double bo ? bo : 0;
            double min = level.Elevation + baseOffset;
            var z = new ZExtent { MinZ = min, MaxZ = min + e.Value, BaseOffset = baseOffset };
            if (e.TopLevelId.HasValue && e.Extra.TryGetValue("lv1l1.topOffset", out object? t) && t is double to)
            {
                z.TopOffset = to;
            }

            return z;
        }

        /// <summary>
        /// Việc sau cầu thang như bản Revit thật (<c>RevitWriter.QueueStairsFollowUp</c>): lan can nếu chưa có và có loại lan can; khoét sàn
        /// tầng đỉnh nằm chồng lên cầu thang; nối thêm tầng (cầu thang nhiều tầng).
        /// </summary>
        private void Lv1L1StairsFollowUp(FakeElement stairs, StairsRequest request, CreatedStairs result)
        {
            if (request.RemoveRailings)
            {
                result.RailingsRemoved = _elements.RemoveAll(e => e.Category == "Railings" && e.HostId == stairs.Id);
            }

            if (request.RailingTypeId.HasValue && !ElementsOf("Railings").Any(e => e.HostId == stairs.Id))
            {
                TypeInfo railing = Type(request.RailingTypeId.Value, TypeKind.Railing);
                AddElement("Railings", railing.FullName, stairs.LevelId, hostId: stairs.Id).InListElements = false;
                result.RailingsAdded = 1;
            }

            if (request.CutFloorLevelId.HasValue)
            {
                double minX = Math.Min(stairs.Start.X, stairs.End.X) - (stairs.Value / 2);
                double maxX = Math.Max(stairs.Start.X, stairs.End.X) + (stairs.Value / 2);
                double minY = Math.Min(stairs.Start.Y, stairs.End.Y) - (stairs.Value / 2);
                double maxY = Math.Max(stairs.Start.Y, stairs.End.Y) + (stairs.Value / 2);
                foreach (FakeElement floor in ElementsOf("Floors").Where(f => f.LevelId == request.CutFloorLevelId.Value && f.Boundary.Count > 0))
                {
                    bool overlaps = floor.Boundary.Max(p => p.X) >= minX && floor.Boundary.Min(p => p.X) <= maxX && floor.Boundary.Max(p => p.Y) >= minY && floor.Boundary.Min(p => p.Y) <= maxY;
                    if (overlaps)
                    {
                        floor.Extra["lv1l1.stairsCuts"] = (floor.Extra.TryGetValue("lv1l1.stairsCuts", out object? n) && n is int count ? count : 0) + 1;
                        result.FloorsCut++;
                    }
                }
            }

            if (request.ThroughLevelIds.Count > 0)
            {
                foreach (long id in request.ThroughLevelIds)
                {
                    Level(id);
                    AddElement("Stairs", stairs.Name, id, stairs.Start, stairs.End, typeId: stairs.TypeId).InListElements = false; // cầu thang của tầng nối thêm
                }

                stairs.Extra["lv1l1.throughLevels"] = request.ThroughLevelIds.Count;
                result.ConnectedLevels = request.ThroughLevelIds.Count;
            }
        }
    }
}
