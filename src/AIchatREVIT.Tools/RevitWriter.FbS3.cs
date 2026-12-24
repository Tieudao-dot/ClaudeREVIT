using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Lỗi dùng thử S3: <c>copy_elements to_level</c>. Chép thẳng tới đúng độ cao (<see cref="LevelCopyPlan"/>), sau đó đổi tầng và tính lại
    /// độ lệch từ vị trí của chính bản chép, nên không phụ thuộc Revit có tự đổi độ lệch hay tầng lúc chép. Chưa chạy trên Revit thật.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        private static readonly BuiltInParameter[] OffsetParameters =
        {
            BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM,
            BuiltInParameter.INSTANCE_FREE_HOST_OFFSET_PARAM,
            BuiltInParameter.INSTANCE_ELEVATION_PARAM,
        };

        private IReadOnlyList<long> CopyToLevel(IReadOnlyList<long> ids, Vector3 step, Level target)
        {
            var sources = new List<LevelCopySource>();
            foreach (long id in ids)
            {
                sources.Add(SourceOf(RevitBackend.FindElement(_doc, id)));
            }

            var all = new List<long>();
            foreach (LevelCopyGroup group in LevelCopyPlan.Groups(sources, BaseZ(target)))
            {
                IReadOnlyList<long> created = RevitCompat.Copy(_doc, group.Ids, new XYZ(step.X, step.Y, group.Rise));
                _doc.Regenerate();
                var createdSet = new HashSet<long>(created);
                // Cửa, cửa sổ, family gắn chủ: vị trí đọc TRƯỚC khi chủ đổi tầng (Revit có thể tự đổi tầng theo chủ).
                var hosted = new List<(Element Element, BuiltInParameter OffsetId, double Z)>();
                var others = new List<Element>();
                // Khung bao ngay sau khi chép (đã đúng chỗ): đối chiếu lại sau khi gắn tầng.
                var placed = new List<(Element Element, double Bottom, double Top)>();
                foreach (long id in created)
                {
                    Element copy = _doc.GetElement(RevitCompat.ToId(id));
                    if (copy == null || IsDependent(copy, createdSet))
                    {
                        continue;
                    }

                    if (copy.get_BoundingBox(null) is BoundingBoxXYZ box)
                    {
                        placed.Add((copy, box.Min.Z, box.Max.Z));
                    }

                    if (copy is FamilyInstance instance && instance.Host != null && createdSet.Contains(RevitCompat.IdValue(instance.Host.Id)))
                    {
                        (Element Element, BuiltInParameter OffsetId, double Z)? entry = HostedState(instance);
                        if (entry.HasValue)
                        {
                            hosted.Add(entry.Value);
                        }
                    }
                    else
                    {
                        others.Add(copy);
                    }
                }

                foreach (Element copy in others)
                {
                    PutOnLevel(copy, target, group);
                }

                foreach ((Element element, BuiltInParameter offsetId, double z) in hosted)
                {
                    PutHostedOnLevel(element, offsetId, z, target);
                }

                _doc.Regenerate();

                // Gắn tầng không được làm phần tử nhảy cao độ: lệch thì huỷ cả lệnh, không để bản sao nằm sai chỗ mà không báo (ý của
                // nhánh rvt/fb-dung-thu-12-loi; ở đây đối chiếu cả đáy lẫn đỉnh).
                foreach ((Element element, double bottom, double top) in placed)
                {
                    if (element.get_BoundingBox(null) is BoundingBoxXYZ box
                        && LevelCopyPlan.Moved(bottom, top, box.Min.Z, box.Max.Z, Units.Mm(ToolLimits.PointToleranceMm)))
                    {
                        throw new ToolException(LevelCopyPlan.HeightNotKept(What(element), target.Name));
                    }
                }

                all.AddRange(created);
            }

            return all;
        }

        private LevelCopySource SourceOf(Element element)
        {
            if (element is CurveElement)
            {
                // Đường khách chọn (đường phân phòng, đường mô hình) có thể mang tầng, nhưng add-in không gắn lại được; từ chối như trước
                // đợt sửa S3 thay vì chép đi mà bản sao vẫn thuộc tầng cũ (đường phác Revit chép kèm sàn thì bỏ qua ở IsDependent).
                throw CannotPut(element);
            }

            if (!(_doc.GetElement(element.LevelId) is Level baseLevel))
            {
                throw new ToolException(What(element) + " has no base level and cannot be copied to another level; copy it with dz_mm instead. Nothing was changed.");
            }

            var source = new LevelCopySource
            {
                Id = RevitCompat.IdValue(element.Id),
                BaseLevelId = RevitCompat.IdValue(baseLevel.Id),
                BaseElevation = BaseZ(baseLevel),
            };
            if (element is FamilyInstance instance && instance.Host != null)
            {
                source.HostId = RevitCompat.IdValue(instance.Host.Id);
            }

            if (RevitCompat.TopLevelId(element) is ElementId topId && _doc.GetElement(topId) is Level top)
            {
                source.TopElevation = BaseZ(top);
                BuiltInParameter offset = element is Wall ? BuiltInParameter.WALL_TOP_OFFSET : BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM;
                source.TopOffset = element.get_Parameter(offset)?.AsDouble() ?? 0;
            }

            return source;
        }

        /// <summary>Phần phụ Revit chép kèm (phác thảo, lỗ mở, family lồng): đi theo phần tử chính, không đổi tầng riêng.</summary>
        private static bool IsDependent(Element copy, HashSet<long> createdSet) =>
            copy is Sketch || copy is SketchPlane || copy is CurveElement
            || (copy is Opening opening && opening.Host != null && createdSet.Contains(RevitCompat.IdValue(opening.Host.Id)))
            || (copy is FamilyInstance nested && nested.SuperComponent != null && createdSet.Contains(RevitCompat.IdValue(nested.SuperComponent.Id)));

        private (Element Element, BuiltInParameter OffsetId, double Z)? HostedState(FamilyInstance instance)
        {
            if (!(_doc.GetElement(instance.LevelId) is Level level))
            {
                return null; // không có tầng: đứng đúng chỗ nhờ chép thẳng, đi theo phần tử chủ
            }

            foreach (BuiltInParameter id in OffsetParameters)
            {
                Parameter? offset = Writable(instance, id);
                if (offset != null)
                {
                    return (instance, id, BaseZ(level) + offset.AsDouble());
                }
            }

            return null;
        }

        private void PutHostedOnLevel(Element element, BuiltInParameter offsetId, double z, Level target)
        {
            if (Writable(element, BuiltInParameter.FAMILY_LEVEL_PARAM) != null && element.LevelId != target.Id)
            {
                SetId(element, BuiltInParameter.FAMILY_LEVEL_PARAM, target.Id, "Level");
            }

            // Tầng nào (đổi được, không đổi được, hay Revit tự đổi theo chủ) thì độ lệch cũng tính lại để phần tử đứng nguyên chỗ.
            if (_doc.GetElement(element.LevelId) is Level current && Writable(element, offsetId) != null)
            {
                SetDouble(element, offsetId, LevelCopyPlan.Offset(0, z, BaseZ(current)), "Offset");
            }
        }

        /// <summary>Đổi tầng chân của phần tử (bản sao, đã đứng đúng độ cao) sang <paramref name="target"/>, giữ vị trí và chiều cao.</summary>
        private void PutOnLevel(Element element, Level target, LevelCopyGroup group)
        {
            if (!(_doc.GetElement(element.LevelId) is Level baseLevel))
            {
                throw new ToolException(What(element) + " has no base level and cannot be copied to another level; copy it with dz_mm instead. Nothing was changed.");
            }

            if (group.Rise == 0 && baseLevel.Id == target.Id)
            {
                return;
            }

            if (element is Wall wall)
            {
                PutWallOnLevel(wall, baseLevel, target, group);
            }
            else if (Writable(element, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM) != null && Writable(element, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM) != null)
            {
                PutColumnOnLevel(element, baseLevel, target, group);
            }
            else if (LevelCopyPlan.AlreadyAttached(baseLevel.Id == target.Id, keepsATop: false))
            {
                return; // Revit đã tự gắn lúc chép
            }
            else if (Writable(element, BuiltInParameter.FAMILY_LEVEL_PARAM) != null)
            {
                PutWithOffset(element, baseLevel, target, BuiltInParameter.FAMILY_LEVEL_PARAM, OffsetParameters);
            }
            else if (Writable(element, BuiltInParameter.LEVEL_PARAM) != null)
            {
                PutWithOffset(element, baseLevel, target, BuiltInParameter.LEVEL_PARAM,
                    new[] { BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM, BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM });
            }
            else
            {
                throw CannotPut(element);
            }
        }

        private static ToolException CannotPut(Element element) => new ToolException(LevelCopyPlan.CannotPut(What(element)));

        private void PutWithOffset(Element element, Level baseLevel, Level target, BuiltInParameter levelId, IEnumerable<BuiltInParameter> offsets)
        {
            foreach (BuiltInParameter id in offsets)
            {
                Parameter? offset = Writable(element, id);
                if (offset == null)
                {
                    continue;
                }

                double value = LevelCopyPlan.Offset(BaseZ(baseLevel), offset.AsDouble(), BaseZ(target));
                SetId(element, levelId, target.Id, "Level");
                SetDouble(element, id, value, "Offset");
                return;
            }

            // Không có độ lệch ghi được: đổi tầng sẽ đẩy phần tử lên thêm một lần nữa.
            throw CannotPut(element);
        }

        private void PutWallOnLevel(Wall wall, Level baseLevel, Level target, LevelCopyGroup group)
        {
            double baseOffset = wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET)?.AsDouble() ?? 0;
            Level? newTop = null;
            if (group.TopElevation.HasValue)
            {
                // Tạm bỏ tầng đỉnh (chiều cao cố định) để lúc đổi tầng chân chiều cao không âm / bằng 0 giữa chừng.
                double top = group.TopElevation.Value + group.Rise;
                newTop = TopLevelOfCopy(target, top, top + group.TopOffset);
                SetId(wall, BuiltInParameter.WALL_HEIGHT_TYPE, ElementId.InvalidElementId, "Top Constraint");
                SetDouble(wall, BuiltInParameter.WALL_USER_HEIGHT_PARAM, top + group.TopOffset - (BaseZ(baseLevel) + baseOffset), "Unconnected Height");
            }

            double newBaseOffset = LevelCopyPlan.Offset(BaseZ(baseLevel), baseOffset, BaseZ(target));
            SetId(wall, BuiltInParameter.WALL_BASE_CONSTRAINT, target.Id, "Base Constraint");
            SetDouble(wall, BuiltInParameter.WALL_BASE_OFFSET, newBaseOffset, "Base Offset");
            if (newTop != null)
            {
                SetId(wall, BuiltInParameter.WALL_HEIGHT_TYPE, newTop.Id, "Top Constraint");
                SetDouble(wall, BuiltInParameter.WALL_TOP_OFFSET, group.TopElevation!.Value + group.Rise + group.TopOffset - BaseZ(newTop), "Top Offset");
            }
        }

        private Level? TopLevelOfCopy(Level target, double sameOffsetElevation, double top)
        {
            List<Level> levels = new FilteredElementCollector(_doc).OfClass(typeof(Level)).Cast<Level>().ToList();
            int? index = LevelCopyPlan.TopLevelFor(levels.Select(BaseZ).ToList(), BaseZ(target), sameOffsetElevation, top, Units.Mm(ToolLimits.PointToleranceMm));
            return index.HasValue ? levels[index.Value] : null;
        }

        private void PutColumnOnLevel(Element column, Level baseLevel, Level target, LevelCopyGroup group)
        {
            if (!group.TopElevation.HasValue)
            {
                throw new ToolException(What(column) + " has no base or top level and cannot be copied to another level; copy it with dz_mm instead. Nothing was changed.");
            }

            double baseOffset = column.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM)?.AsDouble() ?? 0;
            double newBaseOffset = LevelCopyPlan.Offset(BaseZ(baseLevel), baseOffset, BaseZ(target));
            double top = group.TopElevation.Value + group.Rise;
            // Không có tầng nào phía trên tầng đích: đỉnh gắn tầng đích, độ lệch giữ đúng cao độ đỉnh.
            Level newTop = LevelCopyPlan.ColumnTopStaysOnBase(top, BaseZ(target), Units.Mm(ToolLimits.PointToleranceMm))
                ? target
                : TopLevelOfCopy(target, top, top + group.TopOffset) ?? target;
            double newTopOffset = top + group.TopOffset - BaseZ(newTop);

            Level? current = _doc.GetElement(column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM).AsElementId()) as Level;
            bool levelFirst = current == null || LevelCopyPlan.SetTopLevelBeforeOffset(BaseZ(current), BaseZ(newTop));

            // Thứ tự để chiều cao không lúc nào âm giữa chừng: đi lên thì nâng đỉnh trước, đi xuống thì hạ chân trước; tầng đỉnh và độ
            // lệch đỉnh đặt theo thứ tự không làm đỉnh tụt tạm thời.
            if (group.Rise > 0)
            {
                SetColumnTop(column, newTop, newTopOffset, levelFirst);
                SetDouble(column, BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM, newBaseOffset, "Base Offset");
                SetId(column, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM, target.Id, "Base Level");
            }
            else
            {
                SetId(column, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM, target.Id, "Base Level");
                SetDouble(column, BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM, newBaseOffset, "Base Offset");
                SetColumnTop(column, newTop, newTopOffset, levelFirst);
            }
        }

        private void SetColumnTop(Element column, Level top, double offset, bool levelFirst)
        {
            if (levelFirst)
            {
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, top.Id, "Top Level");
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, offset, "Top Offset");
            }
            else
            {
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, offset, "Top Offset");
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, top.Id, "Top Level");
            }
        }
    }
}
