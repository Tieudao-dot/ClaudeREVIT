using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Ba lỗi dùng thử S2, S3, S4: Revit giả cư xử như Revit 2024 thật ở đúng các điểm đó.</summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Loại gốc không có cấu trúc lớp (<c>GetCompoundStructure()</c> trả null).</summary>
        public bool SourceTypesHaveNoStructure { get; set; }

        /// <summary>
        /// S2: cấu trúc dựng mới bằng <c>CreateSimpleCompoundStructure</c> mang <c>EndCap</c> kiểu tường; sàn, trần từ chối nếu không đổi.
        /// </summary>
        private void FbS2CheckLayerStructure(TypeKind kind)
        {
            LayerStructurePlan plan = LayerStructurePlan.For(kind, !SourceTypesHaveNoStructure);
            bool endCapOk = (plan.EditSourceStructure && !SourceTypesHaveNoStructure) || plan.NewStructureNeedsNoEndCap;
            if ((kind == TypeKind.Floor || kind == TypeKind.Ceiling) && !endCapOk)
            {
                throw new ToolException("Revit did not accept these layers: Input compound structure has wrong EndCap condition for this element type. "
                    + "Parameter name: srcStructure");
            }
        }

        /// <summary>
        /// S3: cửa giữ tầng riêng khi tường chủ đổi tầng, và Revit kiểm cửa còn cắt đúng tường. Cao độ thật của phần tử giả = cao độ tầng + Z.
        /// </summary>
        private IReadOnlyList<long> FbS3CopyToLevel(IReadOnlyList<long> ids, Vector3 step, long targetLevelId)
        {
            LevelInfo target = Level(targetLevelId);
            var roots = new HashSet<long>(ids);
            var sources = new List<LevelCopySource>();
            foreach (FakeElement e in _elements.Where(x => roots.Contains(x.Id)))
            {
                LevelInfo baseLevel = Level(e.LevelId ?? throw new ToolException("Revit giả: phần tử " + e.Id + " không có tầng."));
                sources.Add(new LevelCopySource
                {
                    Id = e.Id,
                    BaseLevelId = baseLevel.Id,
                    BaseElevation = baseLevel.ProjectElevation,
                    TopElevation = e.TopLevelId.HasValue ? Level(e.TopLevelId.Value).ProjectElevation : (double?)null,
                    HostId = e.HostId,
                });
            }

            var created = new List<long>();
            foreach (LevelCopyGroup group in LevelCopyPlan.Groups(sources, target.ProjectElevation))
            {
                var members = new HashSet<long>(group.Ids);
                List<FakeElement> originals = _elements.Where(e => members.Contains(e.Id)).ToList();
                originals.AddRange(_elements.Where(e => e.HostId.HasValue && members.Contains(e.HostId.Value) && !roots.Contains(e.Id)).ToList());
                var map = new Dictionary<long, long>();
                var pairs = new List<(FakeElement Original, FakeElement Copy)>();
                foreach (FakeElement original in originals)
                {
                    FakeElement copy = original.Clone();
                    copy.Id = _nextId++;
                    copy.Pinned = false;
                    map[original.Id] = copy.Id;
                    Shift(copy, new Vector3(step.X, step.Y, group.Rise));
                    _elements.Add(copy);
                    created.Add(copy.Id);
                    pairs.Add((original, copy));
                }

                foreach ((FakeElement original, FakeElement copy) in pairs)
                {
                    bool hosted = copy.HostId.HasValue && map.ContainsKey(copy.HostId.Value);
                    if (hosted)
                    {
                        copy.HostId = map[copy.HostId!.Value];
                    }

                    LevelInfo current = Level(copy.LevelId!.Value);
                    copy.Z = LevelCopyPlan.Offset(current.ProjectElevation, copy.Z, target.ProjectElevation);
                    copy.LevelId = target.Id;
                    if (!hosted && original.TopLevelId.HasValue)
                    {
                        double top = group.TopElevation!.Value + group.Rise;
                        copy.TopLevelId = Levels.FirstOrDefault(l => Math.Abs(l.ProjectElevation - top) < Mm(1))?.Id;
                    }
                }

                foreach ((FakeElement original, FakeElement copy) in pairs.Where(p => p.Original.HostId.HasValue && map.ContainsKey(p.Original.HostId.Value)))
                {
                    FakeElement host = Find(original.HostId!.Value)!;
                    double before = Physical(original) - Physical(host);
                    double after = Physical(copy) - Physical(Find(copy.HostId!.Value)!);
                    if (Math.Abs(before - after) > Mm(1))
                    {
                        throw new ToolException("Revit rejected the change (RolledBack). Revit said: Can't cut instance of " + copy.Name + " out of Wall.");
                    }
                }
            }

            return created;
        }

        public double Physical(FakeElement element) => Level(element.LevelId!.Value).ProjectElevation + element.Z;

        /// <summary>
        /// S4: sàn, trần, mái sinh phần tử phụ của phác thảo, mang category mô hình: mỗi cạnh một đường thuộc Sketch, và thêm một đường
        /// kiểu &lt;Sketch&gt; không nằm trong Sketch (SUY ĐOÁN về phần tử thứ 5 thấy trên máy thật). Suy từ danh sách phần tử nên hoàn
        /// tác tự đúng. <see cref="ExtraElementsPerSketch"/> giả một phần tử phụ mà bộ đếm không nhận ra.
        /// </summary>
        public int ExtraElementsPerSketch { get; set; }

        private IEnumerable<long> FbS4SketchElementIds()
        {
            foreach (FakeElement owner in _elements.Where(e => !e.IsType && (e.Category == "Floors" || e.Category == "Ceilings" || e.Category == "Roofs")))
            {
                int edges = Math.Max(owner.Boundary.Count, 3);
                for (int i = 0; i <= edges; i++)
                {
                    bool member = i < edges;
                    if (!PlanCount.IsSketchHelper(false, member, !member))
                    {
                        yield return (owner.Id * 1000) + i;
                    }
                }

                for (int i = 0; i < ExtraElementsPerSketch; i++)
                {
                    yield return (owner.Id * 1000) + 500 + i;
                }
            }
        }
    }
}
