using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N3: phần giả của view, sheet, bảng thống kê. View, sheet, bảng thống kê và khung view trên sheet (viewport)
    /// là phần tử trong kho chung (không hiện trong <c>list_elements</c>), thuộc tính riêng ở <see cref="FakeElement.Extra"/> với khoá
    /// tiền tố <c>nc3.</c>. Khung view: <see cref="FakeElement.HostId"/> là sheet, <see cref="FakeElement.TypeId"/> là view (xoá sheet
    /// hay view thì khung view mất theo, như Revit), <see cref="FakeElement.Start"/> là tâm trên giấy.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string Nc3ViewsCategory = "Views";
        public const string Nc3SheetsCategory = "Sheets";
        public const string Nc3SchedulesCategory = "Schedules";
        public const string Nc3ViewportsCategory = "Viewports";

        /// <summary>Tỉ lệ mặc định của view mới trong Revit giả (1:100).</summary>
        public const int Nc3DefaultScale = 100;

        // ---------------- Dựng mô hình ban đầu cho test (không qua Transaction) ----------------

        /// <summary>Thêm một view có sẵn (mặt bằng, mặt cắt, chú giải…).</summary>
        public FakeElement Nc3AddView(Nc3ViewKind kind, string name, long? levelId = null, int scale = Nc3DefaultScale)
        {
            if (kind == Nc3ViewKind.Sheet || kind == Nc3ViewKind.Schedule)
            {
                throw new ArgumentException("Dùng Nc3AddSheet / Nc3AddSchedule.", nameof(kind));
            }

            FakeElement view = AddElement(Nc3ViewsCategory, name, levelId);
            view.InListElements = false;
            view.Extra["nc3.kind"] = kind.ToString();
            view.Extra["nc3.scale"] = scale;
            return view;
        }

        public FakeElement Nc3AddSheet(string number, string name)
        {
            FakeElement sheet = AddElement(Nc3SheetsCategory, name);
            sheet.InListElements = false;
            sheet.Extra["nc3.number"] = number;
            return sheet;
        }

        public FakeElement Nc3AddSchedule(string name, Nc3ScheduleCategory category)
        {
            FakeElement schedule = AddElement(Nc3SchedulesCategory, name);
            schedule.InListElements = false;
            schedule.Extra["nc3.category"] = category.ToString();
            return schedule;
        }

        /// <summary>Đặt sẵn một view lên sheet (dựng mô hình ban đầu).</summary>
        public FakeElement Nc3PlaceOnSheet(FakeElement view, FakeElement sheet)
        {
            FakeElement viewport = AddElement(Nc3ViewportsCategory, view.Name, start: new XY(0, 0), hostId: sheet.Id, typeId: view.Id);
            viewport.InListElements = false;
            viewport.Extra["nc3.size"] = Nc3PaperSize(view);
            return viewport;
        }

        /// <summary>
        /// Các view có sẵn của template kiến trúc hệ mét: mặt bằng sàn và mặt bằng trần của hai tầng giả, bốn mặt đứng; view đang
        /// mở là mặt bằng "Level 1".
        /// </summary>
        public void Nc3SeedTemplateViews()
        {
            foreach (LevelInfo level in Levels.ToList())
            {
                FakeElement plan = Nc3AddView(Nc3ViewKind.FloorPlan, level.Name, level.Id);
                if (level.Id == Levels[0].Id)
                {
                    plan.Extra["nc3.active"] = true;
                }
            }

            foreach (LevelInfo level in Levels.ToList())
            {
                Nc3AddView(Nc3ViewKind.CeilingPlan, level.Name, level.Id);
            }

            foreach (string side in new[] { "East", "North", "South", "West" })
            {
                Nc3AddView(Nc3ViewKind.Elevation, side);
            }
        }

        /// <summary>Mọi view / sheet / bảng thống kê (theo thứ tự tạo).</summary>
        public IReadOnlyList<FakeElement> Nc3Views() =>
            Elements.Where(e => e.Category == Nc3ViewsCategory || e.Category == Nc3SheetsCategory || e.Category == Nc3SchedulesCategory).ToList();

        public IReadOnlyList<FakeElement> Nc3Viewports() => ElementsOf(Nc3ViewportsCategory);

        public static Nc3ViewKind Nc3KindOf(FakeElement element) =>
            element.Category == Nc3SheetsCategory ? Nc3ViewKind.Sheet
            : element.Category == Nc3SchedulesCategory ? Nc3ViewKind.Schedule
            : (Nc3ViewKind)Enum.Parse(typeof(Nc3ViewKind), (string)element.Extra["nc3.kind"]!);

        // ---------------- IRevitBackend ----------------

        public IReadOnlyList<Nc3ViewInfo> GetNc3Views()
        {
            Touch("GetNc3Views");
            List<FakeElement> viewports = Nc3Viewports().ToList();
            var result = new List<Nc3ViewInfo>();
            foreach (FakeElement element in Nc3Views())
            {
                Nc3ViewKind kind = Nc3KindOf(element);
                var info = new Nc3ViewInfo(element.Id, element.Name, kind)
                {
                    IsActive = element.Extra.TryGetValue("nc3.active", out object? active) && active is true,
                    OnSheets = viewports.Where(v => v.TypeId == element.Id && Find(v.HostId!.Value) != null)
                        .Select(v => Find(v.HostId!.Value)!)
                        .GroupBy(s => s.Id).Select(g => g.First())
                        .Select(s => new Nc3SheetRef(s.Id, (string)s.Extra["nc3.number"]!, s.Name))
                        .ToList(),
                };
                if (element.LevelId.HasValue)
                {
                    LevelInfo? level = Levels.FirstOrDefault(l => l.Id == element.LevelId.Value);
                    info.LevelId = level?.Id;
                    info.LevelName = level?.Name;
                }

                if (kind == Nc3ViewKind.Sheet)
                {
                    info.SheetNumber = (string)element.Extra["nc3.number"]!;
                    info.PlacedViewCount = viewports.Count(v => v.HostId == element.Id);
                }
                else if (kind != Nc3ViewKind.Schedule)
                {
                    info.Scale = (int)element.Extra["nc3.scale"]!;
                }

                result.Add(info);
            }

            return result;
        }

        // ---------------- IRevitWriter ----------------

        public Nc3CreatedView CreateNc3FloorPlan(long viewTypeId, long levelId, string? name)
        {
            WriteOp();
            Type(viewTypeId, TypeKind.FloorPlanView);
            LevelInfo level = Level(levelId);
            string actual = name ?? Nc3FreeName(Nc3ViewKind.FloorPlan, level.Name, " ({0})");
            FakeElement view = Nc3NewView(Nc3ViewKind.FloorPlan, actual, level.Id);
            return new Nc3CreatedView { Id = view.Id, Name = actual, Kind = Nc3ViewKind.FloorPlan, LevelName = level.Name, Scale = Nc3DefaultScale };
        }

        public Nc3CreatedView CreateNc3Section(Nc3SectionRequest request)
        {
            WriteOp();
            Type(request.ViewTypeId, TypeKind.SectionView);
            double bottom = Nc3Z(request.Bottom);
            double top = Nc3Z(request.Top);
            if (top <= bottom || request.Depth <= 0 || request.Start.DistanceTo(request.End) <= 0)
            {
                throw new InvalidOperationException("Hộp mặt cắt rỗng: lớp lệnh phải chặn trước");
            }

            string actual = request.Name ?? Nc3FreeName(Nc3ViewKind.Section, "Section", " {0}", startAt: 1, alwaysNumber: true);
            FakeElement view = Nc3NewView(Nc3ViewKind.Section, actual, null);
            view.Start = request.Start;
            view.End = request.End;
            view.Extra["nc3.depth"] = request.Depth;
            view.Extra["nc3.bottom"] = bottom;
            view.Extra["nc3.top"] = top;
            return new Nc3CreatedView
            {
                Id = view.Id,
                Name = actual,
                Kind = Nc3ViewKind.Section,
                Scale = Nc3DefaultScale,
                Width = request.Start.DistanceTo(request.End),
                Height = top - bottom,
                Depth = request.Depth,
            };
        }

        public Nc3CreatedView CreateNc3View3D(Nc3View3DRequest request)
        {
            WriteOp();
            Type(request.ViewTypeId, TypeKind.View3D);
            string actual = request.Name ?? Nc3FreeName(Nc3ViewKind.ThreeD, "3D View", " {0}", startAt: 1, alwaysNumber: true);
            FakeElement view = Nc3NewView(Nc3ViewKind.ThreeD, actual, null);
            bool box = false;
            if (request.BoxBottom.HasValue && request.BoxTop.HasValue)
            {
                List<FakeElement> model = Elements.Where(e => !e.IsType && e.InListElements && e.Category != "Grids" && e.Category != "Levels").ToList();
                if (model.Count > 0)
                {
                    double margin = request.BoxMargin;
                    var points = model.SelectMany(e => new[] { e.Start, e.End }.Concat(e.Boundary)).ToList();
                    view.Extra["nc3.box.min"] = new XY(points.Min(p => p.X) - margin, points.Min(p => p.Y) - margin);
                    view.Extra["nc3.box.max"] = new XY(points.Max(p => p.X) + margin, points.Max(p => p.Y) + margin);
                    view.Extra["nc3.box.bottom"] = Nc3Z(request.BoxBottom.Value);
                    view.Extra["nc3.box.top"] = Nc3Z(request.BoxTop.Value);
                    box = true;
                }
            }

            return new Nc3CreatedView { Id = view.Id, Name = actual, Kind = Nc3ViewKind.ThreeD, Scale = Nc3DefaultScale, SectionBox = box };
        }

        public Nc3CreatedSheet CreateNc3Sheet(Nc3SheetRequest request)
        {
            WriteOp();
            string? titleBlock = null;
            if (request.TitleBlockTypeId.HasValue)
            {
                TypeInfo type = Type(request.TitleBlockTypeId.Value, TypeKind.TitleBlock);
                titleBlock = type.FullName;
            }

            if (Nc3Views().Any(v => v.Category == Nc3SheetsCategory && string.Equals((string)v.Extra["nc3.number"]!, request.Number, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ToolException("Revit rejected sheet number \"" + request.Number + "\" (already used). Nothing was changed.");
            }

            FakeElement sheet = AddElement(Nc3SheetsCategory, request.Name);
            sheet.InListElements = false;
            sheet.Extra["nc3.number"] = request.Number;
            if (titleBlock != null)
            {
                sheet.Extra["nc3.titleblock"] = titleBlock;
            }

            var viewports = new List<FakeElement>();
            foreach (long viewId in request.ViewIds)
            {
                WriteOp();
                FakeElement? view = Find(viewId);
                if (view == null || view.Category != Nc3ViewsCategory || view.Extra.ContainsKey("nc3.empty")
                    || (Nc3KindOf(view) != Nc3ViewKind.Legend && Nc3Viewports().Any(v => v.TypeId == viewId)))
                {
                    throw new ToolException(Nc3Errors.ViewNotPlaceable(viewId, view?.Name ?? string.Empty, request.Number));
                }

                FakeElement viewport = AddElement(Nc3ViewportsCategory, view.Name, start: new XY(0, 0), hostId: sheet.Id, typeId: view.Id);
                viewport.InListElements = false;
                viewport.Extra["nc3.size"] = Nc3PaperSize(view);
                viewports.Add(viewport);
            }

            double margin = request.Margin;
            IReadOnlyList<XY> centers = Nc3SheetLayout.Arrange(new XY(margin, margin), new XY(request.DefaultWidth - margin, request.DefaultHeight - margin),
                viewports.Select(v => (XY)v.Extra["nc3.size"]!).ToList(), request.Gap, out bool fits);
            for (int i = 0; i < viewports.Count; i++)
            {
                viewports[i].Start = centers[i];
                viewports[i].End = centers[i];
            }

            return new Nc3CreatedSheet
            {
                Id = sheet.Id,
                Number = request.Number,
                Name = request.Name,
                TitleBlockName = titleBlock,
                AllFit = fits,
                Viewports = viewports.Select(v => new Nc3CreatedViewport
                {
                    Id = v.Id,
                    ViewId = v.TypeId!.Value,
                    ViewName = v.Name,
                    Center = v.Start,
                    Size = (XY)v.Extra["nc3.size"]!,
                }).ToList(),
            };
        }

        public Nc3CreatedSchedule CreateNc3Schedule(Nc3ScheduleRequest request)
        {
            WriteOp();
            IReadOnlyList<string> available = Nc3SchedulableFields(request.Category);
            var fields = new List<string>();
            foreach (string wanted in request.Fields)
            {
                string? match = available.FirstOrDefault(f => string.Equals(f, wanted, StringComparison.OrdinalIgnoreCase));
                if (match == null)
                {
                    throw new ToolException(Nc3Errors.FieldNotFound(wanted, request.Category, available));
                }

                if (!fields.Contains(match))
                {
                    fields.Add(match);
                }
            }

            string? sortBy = request.SortBy == null ? null : fields.FirstOrDefault(f => string.Equals(f, request.SortBy, StringComparison.OrdinalIgnoreCase));
            string baseName = Nc3ScheduleBaseName(request.Category);
            string actual = request.Name ?? Nc3FreeName(Nc3ViewKind.Schedule, baseName, " {0}", startAt: 2);
            FakeElement schedule = AddElement(Nc3SchedulesCategory, actual);
            schedule.InListElements = false;
            schedule.Extra["nc3.category"] = request.Category.ToString();
            schedule.Extra["nc3.fields"] = string.Join("|", fields);
            schedule.Extra["nc3.sort"] = sortBy;
            schedule.Extra["nc3.itemize"] = request.Itemize;
            string category = Nc3ElementCategory(request.Category);
            return new Nc3CreatedSchedule
            {
                Id = schedule.Id,
                Name = actual,
                Fields = fields,
                SortBy = sortBy,
                ElementCount = Elements.Count(e => !e.IsType && e.Category == category),
            };
        }

        // ---------------- Phụ trợ ----------------

        /// <summary>Cột Revit cho phép trong bảng thống kê của từng nhóm (rút gọn từ Revit thật, tiếng Anh).</summary>
        public static IReadOnlyList<string> Nc3SchedulableFields(Nc3ScheduleCategory category)
        {
            var common = new List<string> { "Family", "Type", "Family and Type", "Count", "Comments", "Mark", "Type Mark", "Description", "Phase Created" };
            switch (category)
            {
                case Nc3ScheduleCategory.Doors:
                case Nc3ScheduleCategory.Windows:
                    common.AddRange(new[] { "Width", "Height", "Level", "Head Height", "Sill Height", "Fire Rating", "Frame Material" });
                    break;
                case Nc3ScheduleCategory.Walls:
                    common.AddRange(new[] { "Length", "Area", "Volume", "Width", "Base Constraint", "Top Constraint", "Unconnected Height" });
                    break;
                case Nc3ScheduleCategory.Rooms:
                    return new[] { "Name", "Number", "Area", "Perimeter", "Level", "Department", "Occupancy", "Comments", "Count", "Volume", "Unbounded Height" };
                case Nc3ScheduleCategory.Floors:
                case Nc3ScheduleCategory.Ceilings:
                case Nc3ScheduleCategory.Roofs:
                    common.AddRange(new[] { "Area", "Perimeter", "Volume", "Level", "Default Thickness" });
                    break;
                default:
                    common.AddRange(new[] { "Level", "Length", "Volume" });
                    break;
            }

            return common;
        }

        private static string Nc3ElementCategory(Nc3ScheduleCategory category)
        {
            switch (category)
            {
                case Nc3ScheduleCategory.StructuralColumns: return "Structural Columns";
                case Nc3ScheduleCategory.Beams: return "Structural Framing";
                case Nc3ScheduleCategory.GenericModels: return "Generic Models";
                default: return category.ToString();
            }
        }

        private static string Nc3ScheduleBaseName(Nc3ScheduleCategory category)
        {
            switch (category)
            {
                case Nc3ScheduleCategory.Doors: return "Door Schedule";
                case Nc3ScheduleCategory.Windows: return "Window Schedule";
                case Nc3ScheduleCategory.Walls: return "Wall Schedule";
                case Nc3ScheduleCategory.Rooms: return "Room Schedule";
                default: return category + " Schedule";
            }
        }

        /// <summary>Kích thước khung view trên giấy: đặt sẵn ở <c>nc3.paper</c> (test tràn khổ), không thì theo loại view.</summary>
        private XY Nc3PaperSize(FakeElement view)
        {
            if (view.Extra.TryGetValue("nc3.paper", out object? paper) && paper is XY size)
            {
                return size;
            }

            switch (Nc3KindOf(view))
            {
                case Nc3ViewKind.Section:
                case Nc3ViewKind.Elevation:
                    return new XY(Mm(300), Mm(120));
                case Nc3ViewKind.ThreeD:
                    return new XY(Mm(200), Mm(200));
                case Nc3ViewKind.Legend:
                case Nc3ViewKind.Drafting:
                    return new XY(Mm(150), Mm(100));
                default:
                    return new XY(Mm(300), Mm(200));
            }
        }

        private FakeElement Nc3NewView(Nc3ViewKind kind, string name, long? levelId)
        {
            FakeElement view = AddElement(Nc3ViewsCategory, name, levelId);
            view.InListElements = false;
            view.Extra["nc3.kind"] = kind.ToString();
            view.Extra["nc3.scale"] = Nc3DefaultScale;
            return view;
        }

        /// <summary>Tên Revit tự đặt: <paramref name="baseName"/>, trùng thì thêm số theo <paramref name="format"/>.</summary>
        private string Nc3FreeName(Nc3ViewKind kind, string baseName, string format, int startAt = 1, bool alwaysNumber = false)
        {
            var used = new HashSet<string>(Nc3Views().Where(v => Nc3KindOf(v) == kind).Select(v => v.Name), StringComparer.OrdinalIgnoreCase);
            if (!alwaysNumber && !used.Contains(baseName))
            {
                return baseName;
            }

            for (int i = startAt; ; i++)
            {
                string candidate = baseName + string.Format(CultureInfo.InvariantCulture, format, i);
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        private double Nc3Z(Nc3Height height) => Level(height.LevelId).Elevation + height.Offset;
    }
}
