using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N3: tạo mặt bằng, mặt cắt, view 3D, sheet (kèm đặt view) và bảng thống kê. Số đo vào là đơn vị nội bộ; cao độ
    /// tính từ <c>Level.ProjectElevation</c> như các lệnh vẽ khác. Vị trí view trên sheet đi qua <see cref="RevitCompat"/>.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        /// <summary>Nhóm phần tử mô hình dùng để tính phạm vi mặt bằng của hộp cắt view 3D.</summary>
        private static readonly ICollection<BuiltInCategory> Nc3ModelCategories = new[]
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

        public Nc3CreatedView CreateNc3FloorPlan(long viewTypeId, long levelId, string? name)
        {
            Level level = GetLevel(levelId);
            ViewPlan plan = ViewPlan.Create(_doc, RevitCompat.ToId(viewTypeId), level.Id);
            Nc3Rename(plan, name);
            return new Nc3CreatedView
            {
                Id = RevitCompat.IdValue(plan.Id),
                Name = plan.Name,
                Kind = Nc3ViewKind.FloorPlan,
                LevelName = level.Name,
                Scale = plan.Scale,
            };
        }

        public Nc3CreatedView CreateNc3Section(Nc3SectionRequest request)
        {
            double bottom = Nc3Z(request.Bottom);
            double top = Nc3Z(request.Top);
            var start = new XYZ(request.Start.X, request.Start.Y, 0);
            var end = new XYZ(request.End.X, request.End.Y, 0);
            double length = (end - start).GetLength();
            XYZ direction = (end - start).Normalize();

            // Người xem đứng bên phải đường start → end, nhìn sang trái: View.ViewDirection ("hướng về người xem") phải cùng chiều
            // với direction × Z. Tài liệu CreateSection không nói rõ hộp nhìn theo +Z hay -Z của hộp, nên dựng theo cách thường
            // dùng (nhìn theo -Z) rồi đọc lại hướng Revit đã dựng; ngược thì bỏ view vừa tạo (cùng bước ghi, khách không thấy) và
            // dựng lại với hộp lật. Vẫn ngược thì báo lỗi, cả lệnh rollback.
            XYZ towardViewer = direction.CrossProduct(XYZ.BasisZ);
            ViewSection section = Nc3NewSection(request, start, end, direction, length, bottom, top, flipped: false);
            if (section.ViewDirection.DotProduct(towardViewer) < 0)
            {
                Delete(new[] { RevitCompat.IdValue(section.Id) });
                section = Nc3NewSection(request, start, end, direction, length, bottom, top, flipped: true);
                if (section.ViewDirection.DotProduct(towardViewer) < 0)
                {
                    throw new ToolException("Revit created the section looking the wrong way. Nothing was changed. Ask the user to draw this section by "
                        + "hand (View > Section) and report the problem.");
                }
            }

            Nc3Rename(section, request.Name);
            _doc.Regenerate();

            BoundingBoxXYZ crop = section.CropBox;
            Parameter? far = section.get_Parameter(BuiltInParameter.VIEWER_BOUND_OFFSET_FAR);
            return new Nc3CreatedView
            {
                Id = RevitCompat.IdValue(section.Id),
                Name = section.Name,
                Kind = Nc3ViewKind.Section,
                Scale = section.Scale,
                Width = crop != null ? crop.Max.X - crop.Min.X : length,
                Height = crop != null ? crop.Max.Y - crop.Min.Y : top - bottom,
                Depth = far != null && far.HasValue ? far.AsDouble() : request.Depth,
            };
        }

        /// <summary>
        /// Một mặt cắt có vùng nhìn là khối nằm bên trái đường start → end, sâu <c>Depth</c>, cao từ <paramref name="bottom"/> tới
        /// <paramref name="top"/>. Hộp: Y hướng lên; <paramref name="flipped"/> = false: X dọc đường cắt, Z = X × Y chỉ sang phải,
        /// khối ở Z từ -Depth tới 0; true: X ngược đường cắt, Z chỉ sang trái, khối ở Z từ 0 tới Depth (cùng khối, hướng hộp lật).
        /// </summary>
        private ViewSection Nc3NewSection(Nc3SectionRequest request, XYZ start, XYZ end, XYZ direction, double length, double bottom, double top, bool flipped)
        {
            XYZ basisX = flipped ? direction.Negate() : direction;
            Transform frame = Transform.Identity;
            frame.Origin = (start + end) * 0.5;
            frame.BasisX = basisX;
            frame.BasisY = XYZ.BasisZ;
            frame.BasisZ = basisX.CrossProduct(XYZ.BasisZ);
            var box = new BoundingBoxXYZ
            {
                Transform = frame,
                Min = new XYZ(-length / 2, bottom, flipped ? 0 : -request.Depth),
                Max = new XYZ(length / 2, top, flipped ? request.Depth : 0),
            };

            ViewSection section = ViewSection.CreateSection(_doc, RevitCompat.ToId(request.ViewTypeId), box);
            _doc.Regenerate();
            return section;
        }

        public Nc3CreatedView CreateNc3View3D(Nc3View3DRequest request)
        {
            View3D view = View3D.CreateIsometric(_doc, RevitCompat.ToId(request.ViewTypeId));
            Nc3Rename(view, request.Name);

            bool sectionBox = false;
            if (request.BoxBottom.HasValue && request.BoxTop.HasValue)
            {
                BoundingBoxXYZ? model = Nc3ModelExtents();
                if (model != null)
                {
                    double margin = request.BoxMargin;
                    var box = new BoundingBoxXYZ
                    {
                        Min = new XYZ(model.Min.X - margin, model.Min.Y - margin, Nc3Z(request.BoxBottom.Value)),
                        Max = new XYZ(model.Max.X + margin, model.Max.Y + margin, Nc3Z(request.BoxTop.Value)),
                    };
                    view.SetSectionBox(box);
                    view.IsSectionBoxActive = true;
                    sectionBox = true;
                }
            }

            return new Nc3CreatedView
            {
                Id = RevitCompat.IdValue(view.Id),
                Name = view.Name,
                Kind = Nc3ViewKind.ThreeD,
                Scale = view.Scale,
                SectionBox = sectionBox,
            };
        }

        public Nc3CreatedSheet CreateNc3Sheet(Nc3SheetRequest request)
        {
            ElementId titleBlock = request.TitleBlockTypeId.HasValue ? RevitCompat.ToId(request.TitleBlockTypeId.Value) : ElementId.InvalidElementId;
            ViewSheet sheet = ViewSheet.Create(_doc, titleBlock);
            try
            {
                sheet.SheetNumber = request.Number;
                sheet.Name = request.Name;
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException ex)
            {
                throw new ToolException("Revit rejected sheet number \"" + request.Number + "\" or name \"" + request.Name + "\" (" + ex.Message
                    + "). Use list_views kind=sheet to see the numbers already used, then pick another. Nothing was changed.", ex);
            }

            _doc.Regenerate();

            var viewports = new List<Viewport>();
            foreach (long viewId in request.ViewIds)
            {
                ElementId id = RevitCompat.ToId(viewId);
                View? view = _doc.GetElement(id) as View;
                if (view == null || !Viewport.CanAddViewToSheet(_doc, sheet.Id, id))
                {
                    throw new ToolException(Nc3Errors.ViewNotPlaceable(viewId, view?.Name ?? string.Empty, request.Number));
                }

                viewports.Add(Viewport.Create(_doc, sheet.Id, id, XYZ.Zero));
            }

            _doc.Regenerate();
            Nc3PlacementArea(sheet, request, out XY min, out XY max);
            IReadOnlyList<XY> centers = Nc3SheetLayout.Arrange(min, max, viewports.Select(RevitCompat.ViewportSize).ToList(), request.Gap, out bool fits);
            for (int i = 0; i < viewports.Count; i++)
            {
                RevitCompat.SetViewportCenter(viewports[i], centers[i]);
            }

            _doc.Regenerate();
            return new Nc3CreatedSheet
            {
                Id = RevitCompat.IdValue(sheet.Id),
                Number = sheet.SheetNumber,
                Name = sheet.Name,
                AllFit = fits,
                Viewports = viewports.Select(v => new Nc3CreatedViewport
                {
                    Id = RevitCompat.IdValue(v.Id),
                    ViewId = RevitCompat.IdValue(v.ViewId),
                    ViewName = (_doc.GetElement(v.ViewId) as View)?.Name ?? string.Empty,
                    Center = RevitCompat.ViewportCenter(v),
                    Size = RevitCompat.ViewportSize(v),
                }).ToList(),
            };
        }

        public Nc3CreatedSchedule CreateNc3Schedule(Nc3ScheduleRequest request)
        {
            var category = new ElementId(Nc3CategoryOf(request.Category));
            if (!ViewSchedule.IsValidCategoryForSchedule(category))
            {
                throw new ToolException("This Revit project cannot schedule " + request.Category + ". Pick another category. Nothing was changed.");
            }

            ViewSchedule schedule = ViewSchedule.CreateSchedule(_doc, category);
            Nc3Rename(schedule, request.Name);

            ScheduleDefinition definition = schedule.Definition;
            List<KeyValuePair<string, SchedulableField>> available = definition.GetSchedulableFields()
                .Select(f => new KeyValuePair<string, SchedulableField>(f.GetName(_doc), f))
                .ToList();
            var added = new List<ScheduleField>();
            var addedNames = new List<string>();
            foreach (string wanted in request.Fields)
            {
                KeyValuePair<string, SchedulableField> match = available.FirstOrDefault(p => string.Equals(p.Key, wanted, StringComparison.OrdinalIgnoreCase));
                if (match.Value == null)
                {
                    throw new ToolException(Nc3Errors.FieldNotFound(wanted, request.Category, available.Select(p => p.Key)));
                }

                if (addedNames.Contains(match.Key, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                added.Add(definition.AddField(match.Value));
                addedNames.Add(match.Key);
            }

            string? sortBy = null;
            if (request.SortBy != null)
            {
                int index = addedNames.FindIndex(n => string.Equals(n, request.SortBy, StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                {
                    definition.AddSortGroupField(new ScheduleSortGroupField(added[index].FieldId));
                    sortBy = addedNames[index];
                }
            }

            definition.IsItemized = request.Itemize;
            _doc.Regenerate();

            int count;
            try
            {
                count = new FilteredElementCollector(_doc, schedule.Id).GetElementCount();
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                count = 0;
            }

            return new Nc3CreatedSchedule
            {
                Id = RevitCompat.IdValue(schedule.Id),
                Name = schedule.Name,
                Fields = addedNames,
                SortBy = sortBy,
                ElementCount = count,
            };
        }

        /// <summary>Đặt tên view; Revit từ chối (trùng tên, ký tự cấm) thì báo lỗi có gợi ý, không để lỗi lạ.</summary>
        private static void Nc3Rename(View view, string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            try
            {
                view.Name = name!;
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException ex)
            {
                throw new ToolException("Revit rejected the view name \"" + name + "\" (" + ex.Message + "). Use list_views to see the names "
                    + "already used, then pick another name or leave name out. Nothing was changed.", ex);
            }
        }

        private double Nc3Z(Nc3Height height) => BaseZ(GetLevel(height.LevelId)) + height.Offset;

        /// <summary>Hộp bao các phần tử mô hình (tường, sàn, cột…), hoặc null khi mô hình chưa có gì.</summary>
        private BoundingBoxXYZ? Nc3ModelExtents()
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            bool any = false;
            foreach (Element element in new FilteredElementCollector(_doc).WherePasses(new ElementMulticategoryFilter(Nc3ModelCategories))
                .WhereElementIsNotElementType())
            {
                BoundingBoxXYZ? box = element.get_BoundingBox(null);
                if (box == null)
                {
                    continue;
                }

                minX = Math.Min(minX, Math.Min(box.Min.X, box.Max.X));
                minY = Math.Min(minY, Math.Min(box.Min.Y, box.Max.Y));
                maxX = Math.Max(maxX, Math.Max(box.Min.X, box.Max.X));
                maxY = Math.Max(maxY, Math.Max(box.Min.Y, box.Max.Y));
                any = true;
            }

            return any ? new BoundingBoxXYZ { Min = new XYZ(minX, minY, 0), Max = new XYZ(maxX, maxY, 0) } : null;
        }

        /// <summary>
        /// Vùng xếp view trên sheet: trong khung tên trừ lề; không có khung tên (hoặc khung tên quá nhỏ) thì dùng khổ giấy mặc định.
        /// </summary>
        private void Nc3PlacementArea(ViewSheet sheet, Nc3SheetRequest request, out XY min, out XY max)
        {
            double margin = request.Margin;
            Element? titleBlock = new FilteredElementCollector(_doc, sheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsNotElementType().FirstElement();
            BoundingBoxXYZ? box = titleBlock?.get_BoundingBox(sheet);
            if (box != null && box.Max.X - box.Min.X > 2 * margin && box.Max.Y - box.Min.Y > 2 * margin)
            {
                min = new XY(box.Min.X + margin, box.Min.Y + margin);
                max = new XY(box.Max.X - margin, box.Max.Y - margin);
                return;
            }

            min = new XY(margin, margin);
            max = new XY(request.DefaultWidth - margin, request.DefaultHeight - margin);
        }

        private static BuiltInCategory Nc3CategoryOf(Nc3ScheduleCategory category)
        {
            switch (category)
            {
                case Nc3ScheduleCategory.Walls:
                    return BuiltInCategory.OST_Walls;
                case Nc3ScheduleCategory.Doors:
                    return BuiltInCategory.OST_Doors;
                case Nc3ScheduleCategory.Windows:
                    return BuiltInCategory.OST_Windows;
                case Nc3ScheduleCategory.Rooms:
                    return BuiltInCategory.OST_Rooms;
                case Nc3ScheduleCategory.Floors:
                    return BuiltInCategory.OST_Floors;
                case Nc3ScheduleCategory.Ceilings:
                    return BuiltInCategory.OST_Ceilings;
                case Nc3ScheduleCategory.Roofs:
                    return BuiltInCategory.OST_Roofs;
                case Nc3ScheduleCategory.Columns:
                    return BuiltInCategory.OST_Columns;
                case Nc3ScheduleCategory.StructuralColumns:
                    return BuiltInCategory.OST_StructuralColumns;
                case Nc3ScheduleCategory.Beams:
                    return BuiltInCategory.OST_StructuralFraming;
                case Nc3ScheduleCategory.Stairs:
                    return BuiltInCategory.OST_Stairs;
                case Nc3ScheduleCategory.Furniture:
                    return BuiltInCategory.OST_Furniture;
                case Nc3ScheduleCategory.GenericModels:
                    return BuiltInCategory.OST_GenericModel;
                default:
                    throw new ArgumentOutOfRangeException(nameof(category));
            }
        }
    }
}
