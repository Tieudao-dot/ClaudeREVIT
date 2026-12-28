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

        /// <summary>S3, CHƯA xác minh (theo chú thích mã ở nhánh song song; selftest chỉ ghi chép bằng dz_mm chạy được): chép theo Z thì Revit tự gắn tường, cửa vào tầng mới.</summary>
        public bool RevitRelevelsOnCopy { get; set; }

        /// <summary>S3 (suy đoán): family không có thông số độ lệch nào ghi được.</summary>
        public bool NoWritableOffset { get; set; }

        /// <summary>S3 (suy đoán): Revit đổi được tầng nhưng không giữ độ lệch mới, phần tử nhảy cao độ.</summary>
        public bool IgnoresNewOffset { get; set; }

        /// <summary>N1, thấy trên Revit 2024 thật 25/12/2026: chép tường thì cửa được chép kèm nhưng id của cửa không nằm trong danh sách trả về.</summary>
        public bool CopyLeavesOutHostedIds { get; set; }

        private IReadOnlyList<long> AsRevitReturnsCopies(IReadOnlyList<long> created) =>
            CopyLeavesOutHostedIds ? created.Where(id => !(Find(id)!.HostId is long host) || !created.Contains(host)).ToList() : created;

        /// <summary>Đọc phần tử có id từ số này trở lên thì ném lỗi: giả lỗi đọc Revit sau khi đã ghi xong.</summary>
        public long FailDescribeFrom { get; set; } = long.MaxValue;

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
                if (e.Category == M4RoomSeparationCategory)
                {
                    // Như lớp Revit (element is CurveElement): đường khách chọn không gắn lại tầng được.
                    throw new ToolException(LevelCopyPlan.CannotPut(e.Name));
                }

                LevelInfo baseLevel = Level(e.LevelId ?? throw new ToolException("Revit giả: phần tử " + e.Id + " không có tầng."));
                sources.Add(new LevelCopySource
                {
                    Id = e.Id,
                    BaseLevelId = baseLevel.Id,
                    BaseElevation = baseLevel.ProjectElevation,
                    TopElevation = e.TopLevelId.HasValue ? Level(e.TopLevelId.Value).ProjectElevation : (double?)null,
                    TopOffset = TopOffsetOf(e),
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

                    if (RevitRelevelsOnCopy)
                    {
                        double z = Physical(copy);
                        if (Math.Abs(Level(copy.LevelId!.Value).ProjectElevation + group.Rise - target.ProjectElevation) < Mm(1))
                        {
                            copy.LevelId = target.Id;
                            copy.Z = z - target.ProjectElevation; // cùng chỗ, độ lệch tính theo tầng mới
                        }
                    }

                    LevelInfo current = Level(copy.LevelId!.Value);
                    double bottom = current.ProjectElevation + copy.Z;
                    bool onTarget = current.Id == target.Id;
                    if (NoWritableOffset && !LevelCopyPlan.AlreadyAttached(onTarget, original.TopLevelId.HasValue))
                    {
                        throw new ToolException("Revit giả: phần tử cannot be put on another level (không có độ lệch ghi được).");
                    }

                    copy.Z = IgnoresNewOffset ? copy.Z : LevelCopyPlan.Offset(current.ProjectElevation, copy.Z, target.ProjectElevation);
                    copy.LevelId = target.Id;
                    if (!hosted && original.TopLevelId.HasValue)
                    {
                        double offset = group.TopOffset;
                        double sameOffset = group.TopElevation!.Value + group.Rise;
                        int? index = LevelCopyPlan.TopLevelFor(Levels.Select(l => l.ProjectElevation).ToList(), target.ProjectElevation, sameOffset, sameOffset + offset, Mm(1));
                        // Như lớp Revit: cột không có tầng phía trên thì đỉnh gắn tầng đích; tường thì chiều cao cố định.
                        bool column = copy.Category == "Columns" || copy.Category == "Structural Columns";
                        LevelInfo? newTop = column && LevelCopyPlan.ColumnTopStaysOnBase(sameOffset, target.ProjectElevation, Mm(1)) ? target
                            : index.HasValue ? Levels[index.Value] : column ? target : null;
                        copy.TopLevelId = newTop?.Id;
                        if (newTop != null)
                        {
                            copy.Extra["lv1l1.topOffset"] = sameOffset + offset - newTop.ProjectElevation;
                        }
                    }

                    if (LevelCopyPlan.Moved(bottom, bottom, Physical(copy), Physical(copy), Mm(1)))
                    {
                        throw new ToolException(LevelCopyPlan.HeightNotKept(copy.Name, target.Name));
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

        private static double TopOffsetOf(FakeElement element) => element.Extra.TryGetValue("lv1l1.topOffset", out object? o) && o is double d ? d : 0;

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
                    if (!PlanCount.IsSketchHelper(false, true, member, !member))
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
