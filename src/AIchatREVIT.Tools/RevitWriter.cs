using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Thao tác ghi bằng Revit API. Chỉ dùng bên trong <see cref="RevitTransactions.Run{T}"/> (Transaction đã mở), trên
    /// luồng chính. Số đo vào là đơn vị nội bộ (lớp lệnh đã đổi qua <see cref="RevitUnitConverter"/>). Lỗi có lời giải
    /// thích thì ném <see cref="ToolException"/>; Transaction rollback toàn bộ.
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). File này giữ thao tác ghi có từ trước; đợt nâng cấp N&lt;N&gt; cài
    /// thao tác ghi mới ở <c>RevitWriter.Nc&lt;N&gt;.cs</c>. Quy tắc cho mọi file: toạ độ hình học dùng
    /// <c>Level.ProjectElevation</c> (không dùng <c>Level.Elevation</c>), không mở Transaction, không gọi <c>UnitUtils</c>, chỉ
    /// <see cref="RevitBackend.RunWrite{T}"/> tạo lớp này.
    /// </para>
    /// </summary>
    internal sealed partial class RevitWriter : IRevitWriter
    {
        private readonly Document _doc;

        public RevitWriter(Document document)
        {
            _doc = document;
        }

        private static IUnitConverter Units => RevitUnitConverter.Instance;

        public CreatedLevel CreateLevel(double elevation, string? name, bool createPlanView)
        {
            Level level = Level.Create(_doc, elevation);

            // list_levels báo Level.Elevation (theo "Elevation Base" của loại tầng); đặt lại đúng thước đo đó để tầng mới khớp số
            // Claude đã đọc, kể cả khi Project Base Point / Survey Point không nằm ở cao độ gốc nội bộ.
            if (level.Elevation != elevation)
            {
                level.Elevation = elevation;
            }
            if (!string.IsNullOrEmpty(name))
            {
                level.Name = name!;
            }

            string? planName = null;
            if (createPlanView)
            {
                ViewFamilyType? planType = new FilteredElementCollector(_doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                    .FirstOrDefault(t => t.ViewFamily == ViewFamily.FloorPlan);
                if (planType != null)
                {
                    planName = ViewPlan.Create(_doc, planType.Id, level.Id).Name;
                }
            }

            return new CreatedLevel { Id = RevitCompat.IdValue(level.Id), Name = level.Name, Elevation = level.Elevation, PlanViewName = planName };
        }

        public CreatedGrid CreateGrid(XY start, XY end, string? name)
        {
            Line line = Line.CreateBound(new XYZ(start.X, start.Y, 0), new XYZ(end.X, end.Y, 0));
            Grid grid = Grid.Create(_doc, line);
            if (!string.IsNullOrEmpty(name))
            {
                grid.Name = name!;
            }

            return new CreatedGrid { Id = RevitCompat.IdValue(grid.Id), Name = grid.Name, Length = line.Length };
        }

        public CreatedWall CreateWall(WallRequest request)
        {
            Level level = GetLevel(request.LevelId);
            double z = BaseZ(level);
            var start = new XYZ(request.Start.X, request.Start.Y, z);
            var end = new XYZ(request.End.X, request.End.Y, z);
            Curve curve = request.ArcThrough.HasValue
                ? Arc.Create(start, end, new XYZ(request.ArcThrough.Value.X, request.ArcThrough.Value.Y, z))
                : (Curve)Line.CreateBound(start, end);
            Wall wall = Wall.Create(_doc, curve, RevitCompat.ToId(request.TypeId), level.Id, request.Height, request.BaseOffset, false, request.Structural);
            if (request.TopLevelId.HasValue)
            {
                SetId(wall, BuiltInParameter.WALL_HEIGHT_TYPE, RevitCompat.ToId(request.TopLevelId.Value), "Top Constraint");
                SetDouble(wall, BuiltInParameter.WALL_TOP_OFFSET, request.TopOffset, "Top Offset");
            }

            if (request.LocationLine.HasValue)
            {
                // Giá trị số của Lv1L1LocationLine trùng WallLocationLine (WALL_KEY_REF_PARAM): 0 tim, 1 tim lõi, 2 / 3 mép hoàn thiện
                // ngoài / trong, 4 / 5 mép lõi ngoài / trong. Đổi tham số này giữ nguyên đường vẽ, dời thân tường sang một bên.
                Parameter? keyRef = Writable(wall, BuiltInParameter.WALL_KEY_REF_PARAM);
                if (keyRef == null || !keyRef.Set((int)request.LocationLine.Value))
                {
                    throw new ToolException("Revit did not accept the wall's location line. The whole command was rolled back; nothing was changed.");
                }
            }

            _doc.Regenerate();
            double length = (wall.Location as LocationCurve)?.Curve?.Length ?? curve.Length;
            return new CreatedWall
            {
                Id = RevitCompat.IdValue(wall.Id),
                Length = length,
                Height = HeightOf(wall) ?? request.Height,
                Thickness = wall.Width,
            };
        }

        public CreatedFloor CreateFloor(FloorRequest request)
        {
            Level level = GetLevel(request.LevelId);
            double z = BaseZ(level);
            var loops = new List<CurveLoop> { LoopOf(request.Boundary, z) };
            foreach (IReadOnlyList<XY> hole in request.Holes)
            {
                loops.Add(LoopOf(hole, z));
            }

            ElementId typeId = RevitCompat.ToId(request.TypeId);
            Floor floor;
            if (request.SlopeStart.HasValue && request.SlopeEnd.HasValue)
            {
                var arrow = Line.CreateBound(new XYZ(request.SlopeStart.Value.X, request.SlopeStart.Value.Y, z), new XYZ(request.SlopeEnd.Value.X, request.SlopeEnd.Value.Y, z));
                floor = Floor.Create(_doc, loops, typeId, level.Id, false, arrow, request.SlopeTan);
            }
            else
            {
                floor = Floor.Create(_doc, loops, typeId, level.Id);
            }

            if (request.Offset != 0)
            {
                SetDouble(floor, BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM, request.Offset, "Height Offset From Level");
            }

            _doc.Regenerate();
            Parameter? area = floor.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED);
            return new CreatedFloor
            {
                Id = RevitCompat.IdValue(floor.Id),
                Area = area != null && area.HasValue ? area.AsDouble() : (double?)null,
                Thickness = (_doc.GetElement(floor.GetTypeId()) as FloorType)?.GetCompoundStructure()?.GetWidth(),
                Slope = request.SlopeStart.HasValue ? request.SlopeTan : (double?)null,
            };
        }

        private static CurveLoop LoopOf(IReadOnlyList<XY> points, double z)
        {
            var loop = new CurveLoop();
            for (int i = 0; i < points.Count; i++)
            {
                XY a = points[i];
                XY b = points[(i + 1) % points.Count];
                loop.Append(Line.CreateBound(new XYZ(a.X, a.Y, z), new XYZ(b.X, b.Y, z)));
            }

            return loop;
        }

        public CreatedInstance PlaceColumn(ColumnRequest request)
        {
            FamilySymbol symbol = GetSymbol(request.TypeId);
            Level baseLevel = GetLevel(request.BaseLevelId);
            Level topLevel = GetLevel(request.TopLevelId);
            StructuralType structural = RevitCompat.IsCategory(symbol.Category, BuiltInCategory.OST_StructuralColumns) ? StructuralType.Column : StructuralType.NonStructural;
            var point = new XYZ(request.Point.X, request.Point.Y, BaseZ(baseLevel));
            FamilyInstance column = _doc.Create.NewFamilyInstance(point, symbol, baseLevel, structural);

            // Thứ tự đặt tham số để chiều cao không lúc nào âm / bằng 0 giữa chừng (Revit báo lỗi).
            if (request.TopLevelId == request.BaseLevelId)
            {
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, request.TopOffset, "Top Offset");
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, topLevel.Id, "Top Level");
            }
            else
            {
                SetId(column, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, topLevel.Id, "Top Level");
                SetDouble(column, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM, request.TopOffset, "Top Offset");
            }

            SetDouble(column, BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM, request.BaseOffset, "Base Offset");
            Rotate(column, point, request.Rotation);
            _doc.Regenerate();

            double? height = null;
            Parameter? top = column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
            Parameter? topOffset = column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM);
            Parameter? baseOffset = column.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM);
            if (top != null && topOffset != null && baseOffset != null && _doc.GetElement(top.AsElementId()) is Level actualTop)
            {
                height = BaseZ(actualTop) + topOffset.AsDouble() - (BaseZ(baseLevel) + baseOffset.AsDouble());
            }

            return new CreatedInstance { Id = RevitCompat.IdValue(column.Id), Location = LocationOf(column, request.Point), Height = height };
        }

        public CreatedInstance PlaceOpening(OpeningRequest request)
        {
            Element element = RevitBackend.FindElement(_doc, request.WallId);
            if (!(element is Wall wall))
            {
                throw new ToolException("Element " + RevitBackend.Id(request.WallId) + " is a " + (element.Category?.Name ?? "element")
                    + ", not a wall. Doors and windows need a host wall id. Nothing was changed.");
            }

            Curve? curve = (wall.Location as LocationCurve)?.Curve;
            if (curve == null)
            {
                throw new ToolException("Wall " + RevitBackend.Id(request.WallId) + " has no location line (for example a wall made from a face). Nothing was changed.");
            }

            double length = curve.Length;
            if (request.OffsetAlongWall > length)
            {
                throw new ToolException("offset_mm " + Mm(request.OffsetAlongWall) + " is beyond the end of wall " + RevitBackend.Id(request.WallId)
                    + ", which is " + Mm(length) + " mm long. Nothing was changed.");
            }

            FamilySymbol symbol = GetSymbol(request.TypeId);
            Level level = GetLevel(RevitCompat.IdValue(wall.LevelId));
            XYZ point = curve.Evaluate(request.OffsetAlongWall / length, true);
            FamilyInstance opening = _doc.Create.NewFamilyInstance(point, symbol, wall, level, StructuralType.NonStructural);
            if (request.SillHeight.HasValue)
            {
                SetDouble(opening, BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM, request.SillHeight.Value, "Sill Height");
            }

            _doc.Regenerate();
            Lv1L2OrientOpening(opening, request, out XY? facing, out XY? hand);
            Parameter? sill = opening.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);
            return new CreatedInstance
            {
                Id = RevitCompat.IdValue(opening.Id),
                Location = LocationOf(opening, new XY(point.X, point.Y)),
                SillHeight = sill != null && sill.HasValue ? sill.AsDouble() : (double?)null,
                HostName = "wall " + RevitBackend.Id(request.WallId),
                Facing = facing,
                Hand = hand,
            };
        }

        public CreatedInstance PlaceInstance(InstanceRequest request)
        {
            FamilySymbol symbol = GetSymbol(request.TypeId);
            Level level = GetLevel(request.LevelId);
            var point = new XYZ(request.Point.X, request.Point.Y, BaseZ(level));
            FamilyInstance instance = _doc.Create.NewFamilyInstance(point, symbol, level, StructuralType.NonStructural);
            if (request.Offset != 0)
            {
                Parameter? offset = Writable(instance, BuiltInParameter.INSTANCE_FREE_HOST_OFFSET_PARAM) ?? Writable(instance, BuiltInParameter.INSTANCE_ELEVATION_PARAM);
                if (offset == null || !offset.Set(request.Offset))
                {
                    throw new ToolException("Family type \"" + symbol.FamilyName + ": " + symbol.Name + "\" has no editable offset from its level. "
                        + "Place it without offset_mm. Nothing was changed.");
                }
            }

            Rotate(instance, point, request.Rotation);
            _doc.Regenerate();
            return new CreatedInstance { Id = RevitCompat.IdValue(instance.Id), Location = LocationOf(instance, request.Point) };
        }

        public string SetParameter(long elementId, string parameterName, ParameterSetting value)
        {
            Element element = RevitBackend.FindElement(_doc, elementId);
            if (element is ElementType)
            {
                throw new ToolException("Element " + RevitBackend.Id(elementId) + " is a type; set_parameter only changes instance parameters. Nothing was changed.");
            }

            Parameter? parameter = element.LookupParameter(parameterName);
            if (parameter == null || parameter.IsReadOnly)
            {
                throw new ToolException("Parameter \"" + parameterName + "\" of element " + RevitBackend.Id(elementId) + " cannot be changed. Nothing was changed.");
            }

            bool ok;
            switch (value.Kind)
            {
                case ParameterKind.Length:
                case ParameterKind.Angle:
                case ParameterKind.Area:
                case ParameterKind.Volume:
                case ParameterKind.Number:
                    ok = parameter.Set(value.Number ?? 0);
                    break;
                case ParameterKind.OtherDouble:
                    ok = parameter.SetValueString(value.Text ?? string.Empty);
                    break;
                case ParameterKind.YesNo:
                case ParameterKind.Integer:
                    long number = value.Integer ?? 0;
                    if (number < int.MinValue || number > int.MaxValue)
                    {
                        throw new ToolException("The value for \"" + parameterName + "\" is out of range. Nothing was changed.");
                    }

                    ok = parameter.Set((int)number);
                    break;
                case ParameterKind.ElementId:
                    ok = parameter.Set(RevitCompat.ToId(value.Integer ?? 0));
                    break;
                case ParameterKind.Text:
                    ok = parameter.Set(value.Text ?? string.Empty);
                    break;
                default:
                    ok = false;
                    break;
            }

            if (!ok)
            {
                throw new ToolException("Revit refused the new value for \"" + parameterName + "\" of element " + RevitBackend.Id(elementId)
                    + " (it may be outside the allowed range). The whole command was rolled back; nothing was changed.");
            }

            return RevitBackend.DisplayValue(parameter) ?? string.Empty;
        }

        public int Delete(IReadOnlyList<long> ids)
        {
            try
            {
                ICollection<ElementId> deleted = _doc.Delete(ids.Select(RevitCompat.ToId).ToList());
                return deleted?.Count ?? 0;
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException ex)
            {
                throw new ToolException(ToolErrors.DeleteRefusedByRevit, ex);
            }
        }

        public void Move(IReadOnlyList<long> ids, Vector3 offset)
        {
            foreach (long id in ids)
            {
                Element element = RevitBackend.FindElement(_doc, id);
                if (element.Pinned)
                {
                    throw new ToolException("Element " + RevitBackend.Id(id) + " is pinned in Revit and cannot be moved. Nothing was changed.");
                }
            }

            RevitCompat.Move(_doc, ids, new XYZ(offset.X, offset.Y, offset.Z));
            _doc.Regenerate();
        }

        public IReadOnlyList<IReadOnlyList<long>> Copy(IReadOnlyList<long> ids, Vector3 step, int copies, long? targetLevelId)
        {
            foreach (long id in ids)
            {
                RevitBackend.FindElement(_doc, id);
            }

            var result = new List<IReadOnlyList<long>>();
            if (!targetLevelId.HasValue)
            {
                for (int k = 1; k <= copies; k++)
                {
                    result.Add(RevitCompat.Copy(_doc, ids, new XYZ(step.X * k, step.Y * k, step.Z * k)));
                }

                _doc.Regenerate();
                return result;
            }

            // Lên tầng khác: chép THẲNG lên đúng cao độ (dịch Z bằng chênh cao hai tầng), rồi mới gắn vào tầng đích. S3 (dùng thử 24/12/2026,
            // Revit 2024): chép tại chỗ rồi đổi tầng của tường thì cửa trên tường ở lại cao độ cũ ("Can't cut instance out of Wall") và cả
            // lệnh bị huỷ; chép theo Z thì Revit tự đưa cửa đi cùng và tự gắn tường, cửa vào tầng mới.
            Level target = GetLevel(targetLevelId.Value);
            var given = new HashSet<long>(ids);
            var created = new List<long>();
            foreach (IGrouping<double, long> group in ids.GroupBy(id => BaseZ(LevelToLeave(id, given))).ToList())
            {
                created.AddRange(RevitCompat.Copy(_doc, group.ToList(), new XYZ(step.X, step.Y, BaseZ(target) - group.Key)));
            }

            _doc.Regenerate();
            var createdSet = new HashSet<long>(created);
            var heights = new List<KeyValuePair<Element, double>>();
            foreach (long id in created)
            {
                Element copy = _doc.GetElement(RevitCompat.ToId(id));
                if (copy == null || copy is Sketch || copy is SketchPlane || copy is CurveElement)
                {
                    continue; // phác thảo Revit chép kèm sàn, trần: đi theo phần tử chính
                }

                if (copy.get_BoundingBox(null) is BoundingBoxXYZ box)
                {
                    heights.Add(new KeyValuePair<Element, double>(copy, box.Min.Z));
                }

                if (!FollowsAnotherCopy(copy, createdSet))
                {
                    AttachToLevel(copy, target);
                }
            }

            _doc.Regenerate();

            // Gắn tầng không được làm phần tử nhảy cao độ: lệch thì huỷ cả lệnh, không để bản sao nằm sai chỗ mà không báo.
            foreach (KeyValuePair<Element, double> item in heights)
            {
                if (item.Key.get_BoundingBox(null) is BoundingBoxXYZ box && System.Math.Abs(box.Min.Z - item.Value) > Units.Mm(ToolLimits.PointToleranceMm))
                {
                    throw new ToolException(What(item.Key) + " did not keep its height when it was put on " + target.Name + "; copy it with dz_mm instead. "
                        + "The whole command was rolled back; nothing was changed.");
                }
            }

            result.Add(created);
            return result;
        }

        /// <summary>Bản sao đi theo một bản sao khác (cửa trên tường, lỗ mở, family lồng trong family): không đổi tầng riêng.</summary>
        private static bool FollowsAnotherCopy(Element copy, HashSet<long> created)
        {
            Element? owner = copy is FamilyInstance instance ? instance.SuperComponent ?? instance.Host : copy is Opening opening ? opening.Host : null;
            return owner != null && created.Contains(RevitCompat.IdValue(owner.Id));
        }

        /// <summary>Tầng chân của phần tử được chép; phần tử gắn trên một phần tử cũng được chép (cửa trên tường) đi theo phần tử chủ.</summary>
        private Level LevelToLeave(long id, HashSet<long> given)
        {
            Element element = RevitBackend.FindElement(_doc, id);
            if (element is FamilyInstance hosted && hosted.Host != null && given.Contains(RevitCompat.IdValue(hosted.Host.Id)))
            {
                element = hosted.Host;
            }

            if (element is CurveElement)
            {
                // Đường nét khách chọn (đường phân phòng, đường mô hình): add-in không gắn lại tầng được, báo rõ thay vì để nó mang tầng cũ.
                throw new ToolException(What(element) + " cannot be put on another level by AIchatREVIT; copy it with dz_mm instead. Nothing was changed.");
            }

            return _doc.GetElement(element.LevelId) as Level
                ?? throw new ToolException(What(element) + " has no base level and cannot be copied to another level; copy it with dz_mm instead. Nothing was changed.");
        }

        /// <summary>
        /// Gắn bản sao (đã nằm đúng cao độ) vào <paramref name="target"/> mà KHÔNG dời nó: đổi tầng chân và bù độ lệch. Revit thường đã tự gắn
        /// lúc chép (tường, cửa trên Revit 2024), khi đó chỉ xét lại tầng đỉnh.
        /// </summary>
        private void AttachToLevel(Element copy, Level target)
        {
            if (!(_doc.GetElement(copy.LevelId) is Level current))
            {
                return; // phần tử phụ đi kèm, không có tầng chân: đã đúng cao độ
            }

            bool column = Writable(copy, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM) != null && Writable(copy, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM) != null;
            if (current.Id != target.Id)
            {
                double rise = BaseZ(target) - BaseZ(current);
                if (copy is Wall)
                {
                    SwapLevel(copy, target, rise, BuiltInParameter.WALL_BASE_CONSTRAINT, BuiltInParameter.WALL_BASE_OFFSET);
                }
                else if (column)
                {
                    SwapLevel(copy, target, rise, BuiltInParameter.FAMILY_BASE_LEVEL_PARAM, BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM);
                }
                else if (Writable(copy, BuiltInParameter.FAMILY_LEVEL_PARAM) != null)
                {
                    SwapLevel(copy, target, rise, BuiltInParameter.FAMILY_LEVEL_PARAM, BuiltInParameter.INSTANCE_FREE_HOST_OFFSET_PARAM, BuiltInParameter.INSTANCE_ELEVATION_PARAM);
                }
                else if (Writable(copy, BuiltInParameter.LEVEL_PARAM) != null)
                {
                    SwapLevel(copy, target, rise, BuiltInParameter.LEVEL_PARAM, BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM, BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM);
                }
                else
                {
                    throw new ToolException(What(copy) + " cannot be put on another level by AIchatREVIT; copy it with dz_mm instead. "
                        + "The whole command was rolled back; nothing was changed.");
                }
            }

            if (copy is Wall)
            {
                KeepTopOnALevelAbove(copy, target, BuiltInParameter.WALL_HEIGHT_TYPE, BuiltInParameter.WALL_TOP_OFFSET);
            }
            else if (column)
            {
                KeepTopOnALevelAbove(copy, target, BuiltInParameter.FAMILY_TOP_LEVEL_PARAM, BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM);
            }
        }

        /// <summary>Đổi tầng rồi bù độ lệch để phần tử đứng yên. Thứ tự giữ chiều cao tường / cột không lúc nào âm giữa chừng.</summary>
        private void SwapLevel(Element element, Level target, double rise, BuiltInParameter levelParameter, params BuiltInParameter[] offsetParameters)
        {
            BuiltInParameter? offset = offsetParameters.Where(p => Writable(element, p)?.StorageType == StorageType.Double).Select(p => (BuiltInParameter?)p).FirstOrDefault();
            if (offset == null)
            {
                throw new ToolException(What(element) + " has no offset from its level that can be changed; copy it with dz_mm instead. "
                    + "The whole command was rolled back; nothing was changed.");
            }

            double newOffset = element.get_Parameter(offset.Value).AsDouble() - rise;
            if (rise > 0)
            {
                SetDouble(element, offset.Value, newOffset, "Offset");
                SetId(element, levelParameter, target.Id, "Level");
            }
            else
            {
                SetId(element, levelParameter, target.Id, "Level");
                SetDouble(element, offset.Value, newOffset, "Offset");
            }
        }

        /// <summary>
        /// Đỉnh tường / cột ràng vào tầng phía trên tầng đích gần đỉnh nhất, giữ nguyên cao độ đỉnh (<see cref="LevelCopy.TopLevelFor"/>). Đỉnh không
        /// ràng tầng, hay không có tầng nào phía trên, thì để nguyên (hình đã đúng).
        /// </summary>
        private void KeepTopOnALevelAbove(Element element, Level target, BuiltInParameter topLevelParameter, BuiltInParameter topOffsetParameter)
        {
            if (Writable(element, topLevelParameter) == null || Writable(element, topOffsetParameter) == null
                || !(_doc.GetElement(element.get_Parameter(topLevelParameter).AsElementId()) is Level top))
            {
                return;
            }

            double topZ = BaseZ(top) + element.get_Parameter(topOffsetParameter).AsDouble();
            List<Level> levels = new FilteredElementCollector(_doc).OfClass(typeof(Level)).Cast<Level>().ToList();
            int? above = LevelCopy.TopLevelFor(levels.Select(BaseZ).ToList(), BaseZ(target), BaseZ(top), topZ, Units.Mm(ToolLimits.PointToleranceMm));
            if (!above.HasValue)
            {
                return;
            }

            Level newTop = levels[above.Value];
            double offset = topZ - BaseZ(newTop);
            if (LevelCopy.SetTopLevelBeforeOffset(BaseZ(top), BaseZ(newTop)))
            {
                SetId(element, topLevelParameter, newTop.Id, "Top Level");
                SetDouble(element, topOffsetParameter, offset, "Top Offset");
            }
            else
            {
                SetDouble(element, topOffsetParameter, offset, "Top Offset");
                SetId(element, topLevelParameter, newTop.Id, "Top Level");
            }
        }

        private static string What(Element element) =>
            (element.Category?.Name ?? "Element") + " " + RevitBackend.Id(RevitCompat.IdValue(element.Id));

        /// <summary>
        /// Cao độ của tầng trong hệ toạ độ hình học của Revit (gốc nội bộ). <c>Level.Elevation</c> đo theo "Elevation Base" của
        /// loại tầng (có thể là Survey Point), nên không dùng làm toạ độ Z của đường tường, biên sàn hay điểm đặt family.
        /// </summary>
        private static double BaseZ(Level level) => level.ProjectElevation;

        private Level GetLevel(long id) => _doc.GetElement(RevitCompat.ToId(id)) as Level
            ?? throw new ToolException("Level " + RevitBackend.Id(id) + " no longer exists. Call list_levels. Nothing was changed.");

        private FamilySymbol GetSymbol(long id)
        {
            FamilySymbol symbol = _doc.GetElement(RevitCompat.ToId(id)) as FamilySymbol
                ?? throw new ToolException("Family type " + RevitBackend.Id(id) + " no longer exists. Call list_types. Nothing was changed.");
            if (!symbol.IsActive)
            {
                symbol.Activate();
                _doc.Regenerate();
            }

            return symbol;
        }

        private static Parameter? Writable(Element element, BuiltInParameter id)
        {
            Parameter? parameter = element.get_Parameter(id);
            return parameter != null && !parameter.IsReadOnly ? parameter : null;
        }

        private static void SetDouble(Element element, BuiltInParameter id, double value, string label)
        {
            Parameter? parameter = Writable(element, id);
            if (parameter == null || !parameter.Set(value))
            {
                throw new ToolException("Revit did not accept \"" + label + "\" for the new " + (element.Category?.Name ?? "element")
                    + ". The whole command was rolled back; nothing was changed.");
            }
        }

        private static void SetId(Element element, BuiltInParameter id, ElementId value, string label)
        {
            Parameter? parameter = Writable(element, id);
            if (parameter == null || !parameter.Set(value))
            {
                throw new ToolException("Revit did not accept \"" + label + "\" for the new " + (element.Category?.Name ?? "element")
                    + ". The whole command was rolled back; nothing was changed.");
            }
        }

        private void Rotate(Element element, XYZ point, double angle)
        {
            if (angle != 0)
            {
                ElementTransformUtils.RotateElement(_doc, element.Id, Line.CreateBound(point, point + XYZ.BasisZ), angle);
            }
        }

        private static double? HeightOf(Element element)
        {
            BoundingBoxXYZ? box = element.get_BoundingBox(null);
            return box == null ? (double?)null : box.Max.Z - box.Min.Z;
        }

        private static XY LocationOf(Element element, XY fallback) =>
            element.Location is LocationPoint location ? new XY(location.Point.X, location.Point.Y) : fallback;

        private static string Mm(double internalValue) => ToolContext.Text(Units.ToMm(internalValue));
    }
}
