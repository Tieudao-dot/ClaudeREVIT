using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Vẽ shop A6: phần giả (cài phần <see cref="IRevitBackend"/> / <see cref="IRevitWriter"/> khai ở <c>Backend.VsA6.cs</c>). Số đo giả:
    /// dài = khoảng cách hai đầu; cao = "Unconnected Height" hoặc <c>vsa6.height</c>; diện tích, chu vi, thể tích ở
    /// <c>vsa6.area</c> / <c>vsa6.perimeter</c> / <c>vsa6.volume</c> (đơn vị nội bộ). Bảng đặt trên tờ là phần tử cùng nhóm với
    /// viewport (để <c>list_views</c> thấy nó nằm trên tờ), cỡ giấy ở <c>vsa6.size</c>.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string VsA6ProjectInfoCategory = "Project Information";

        private bool VsA6IsVertical(FakeElement view)
        {
            if (view.Category != Nc3ViewsCategory)
            {
                return false;
            }

            Nc3ViewKind kind = Nc3KindOf(view);
            return kind == Nc3ViewKind.Section || kind == Nc3ViewKind.Elevation || kind == Nc3ViewKind.Detail;
        }

        public IReadOnlyList<VsA6Measure> VsA6Measures(IReadOnlyList<long> ids)
        {
            Touch("VsA6Measures");
            return ids.Select(id =>
            {
                FakeElement e = Find(id)!;
                double length = e.Start.DistanceTo(e.End);
                return new VsA6Measure
                {
                    Length = length > 0 ? length : (double?)null,
                    Height = VsA6Extra(e, "vsa6.height")
                        ?? (e.Params.TryGetValue("Unconnected Height", out FakeParam? h) && h.Value is double height ? height : (double?)null),
                    Area = VsA6Extra(e, "vsa6.area"),
                    Perimeter = VsA6Extra(e, "vsa6.perimeter"),
                    Volume = VsA6Extra(e, "vsa6.volume"),
                };
            }).ToList();
        }

        private static double? VsA6Extra(FakeElement e, string key) => e.Extra.TryGetValue(key, out object? value) && value is double number ? number : (double?)null;

        public IReadOnlyList<long>? VsA6ScheduleElements(long scheduleId)
        {
            Touch("VsA6ScheduleElements");
            FakeElement? schedule = Find(scheduleId);
            if (schedule == null || schedule.Category != Nc3SchedulesCategory)
            {
                return null;
            }

            ElementCategoryDef category = ElementCatalog.Default.All.First(c => c.Plural == (string)schedule.Extra["nc3.category"]!);
            string filters = schedule.Extra.TryGetValue("vsa6.filters", out object? f) ? (string)f! : string.Empty;
            IEnumerable<FakeElement> elements = Elements.Where(e => !e.IsType && Vs1OstOf(e) == category.ScheduleCategory);
            foreach (string[] part in filters.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=')))
            {
                elements = part[0] == "level"
                    ? elements.Where(e => e.LevelId.ToString() == part[1])
                    : elements.Where(e => e.Params.TryGetValue(part[0], out FakeParam? p) && p.Display() == part[1]);
            }

            return elements.Select(e => e.Id).ToList();
        }

        public IReadOnlyList<VsA6Tag> VsA6TagsInView(long viewId)
        {
            Touch("VsA6TagsInView");
            return Nc4Tags().Where(t => Equals(t.Extra["nc4.view"], viewId)).Select(t =>
            {
                FakeElement? element = Find((long)t.Extra["nc4.tagged"]!);
                string? text = t.Extra.TryGetValue("vsa6.text", out object? own) ? (string?)own
                    : element != null && element.Params.TryGetValue("Mark", out FakeParam? mark) ? mark.Display() : null;
                return new VsA6Tag { Id = t.Id, ElementId = (long)t.Extra["nc4.tagged"]!, Text = text };
            }).ToList();
        }

        /// <summary>
        /// Hình giả: tường là khối hộp theo đường định vị (dày 200 mm, mặt ngoài bên trái chiều vẽ); <c>vsa6.outline</c> (XY[]) là lăng trụ
        /// theo biên; còn lại là khối theo đầu / cuối. Phần tử gắn trên nó (HostId) thành dấu cửa. <c>vsa6.materials</c>,
        /// <c>vsa6.noshape</c>, <c>vsa6.z</c> (cao độ cửa), <c>vsa6.flipped</c> (mặt ngoài bên phải).
        /// </summary>
        public IReadOnlyList<PieceShape> VsA6Shapes(IReadOnlyList<long> ids)
        {
            Touch("VsA6Shapes");
            return ids.Select(id => VsA6ShapeOf(Find(id)!)).ToList();
        }

        public bool VsA6ScheduleIncludesLinks(long scheduleId) => Find(scheduleId)!.Extra.ContainsKey("vsa6.links");

        private PieceShape VsA6ShapeOf(FakeElement e)
        {
            var edges = new List<PieceEdge>();
            if (e.Extra.ContainsKey("vsa6.noshape"))
            {
                return new PieceShape(edges);
            }

            double height = VsA6Extra(e, "vsa6.height")
                ?? (e.Params.TryGetValue("Unconnected Height", out FakeParam? h) && h.Value is double own ? own : Mm(3000));
            XY[] outline;
            XY? front = null;
            if (e.Extra.TryGetValue("vsa6.outline", out object? given))
            {
                outline = (XY[])given!;
                height = Mm(200);
            }
            else
            {
                double dx = e.End.X - e.Start.X;
                double dy = e.End.Y - e.Start.Y;
                double length = Math.Sqrt((dx * dx) + (dy * dy));
                double nx = length > 0 ? -dy / length : 0;
                double ny = length > 0 ? dx / length : 1;
                if (e.Extra.ContainsKey("vsa6.flipped"))
                {
                    nx = -nx;
                    ny = -ny;
                }

                XY end = length > 0 ? e.End : new XY(e.Start.X + Mm(300), e.Start.Y);
                double half = Mm(100);
                outline = new[]
                {
                    new XY(e.Start.X + (nx * half), e.Start.Y + (ny * half)), new XY(end.X + (nx * half), end.Y + (ny * half)),
                    new XY(end.X - (nx * half), end.Y - (ny * half)), new XY(e.Start.X - (nx * half), e.Start.Y - (ny * half)),
                };
                front = Vs1OstOf(e) == "OST_Walls" ? new XY(nx, ny) : (XY?)null;
            }

            for (int i = 0; i < outline.Length; i++)
            {
                XY a = outline[i];
                XY b = outline[(i + 1) % outline.Length];
                foreach ((Vec3 from, Vec3 to) in new[]
                {
                    (new Vec3(a.X, a.Y, 0), new Vec3(b.X, b.Y, 0)), (new Vec3(a.X, a.Y, height), new Vec3(b.X, b.Y, height)),
                    (new Vec3(a.X, a.Y, 0), new Vec3(a.X, a.Y, height)),
                })
                {
                    edges.Add(new PieceEdge(from, (from + to) * 0.5, to, true));
                }
            }

            List<PieceMark> marks = Elements.Where(c => !c.IsType && c.HostId == e.Id && c.Category != Nc3ViewportsCategory)
                .Select(c => new PieceMark(c.TypeId.ToString() ?? string.Empty, new Vec3(c.Start.X, c.Start.Y, VsA6Extra(c, "vsa6.z") ?? c.Value))).ToList();
            return new PieceShape(edges, marks, e.Extra.TryGetValue("vsa6.materials", out object? m) ? (string)m! : string.Empty, front);
        }

        public VsA6CreatedSchedule VsA6CreateSchedule(VsA6ScheduleRequest request)
        {
            WriteOp();
            IReadOnlyList<string> available = Nc3SchedulableFields(request.Category).Concat(new[] { "Material: Name", "Material: Volume" }).ToList();
            foreach (string field in request.Columns.Select(c => c.Name).Concat(request.Filters.Select(f => f.Field)))
            {
                if (!available.Any(a => string.Equals(a, field, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ToolException(Nc3Errors.FieldNotFound(field, request.Category, available));
                }
            }

            string name = request.Name ?? Nc3FreeName(Nc3ViewKind.Schedule, request.Category.Plural + " Takeoff", " {0}", startAt: 2);
            FakeElement schedule = AddElement(Nc3SchedulesCategory, name);
            schedule.InListElements = false;
            schedule.Extra["nc3.category"] = request.Category.Plural;
            schedule.Extra["nc3.fields"] = string.Join("|", request.Columns.Select(c => c.Name));
            schedule.Extra["vsa6.columns"] = string.Join("|", request.Columns.Select(c => c.Name + ":" + c.Heading + ":" + c.Total + ":" + c.Unit + ":" + c.Decimals));
            schedule.Extra["vsa6.group"] = string.Join("|", request.GroupBy) + " " + request.Subtotals + " " + request.Itemize + " " + request.GrandTotal + " " + request.Material;
            schedule.Extra["vsa6.filters"] = string.Join(";", request.Filters.Select(f => f.LevelId.HasValue ? "level=" + f.LevelId : f.Field + "=" + f.Text));
            return new VsA6CreatedSchedule
            {
                Id = schedule.Id,
                Name = name,
                Fields = request.Columns.Select(c => c.Name).ToList(),
                ElementCount = VsA6ScheduleElements(schedule.Id)!.Count,
            };
        }

        public VsA6Placed VsA6PlaceOnSheet(VsA6PlaceRequest request)
        {
            WriteOp();
            FakeElement sheet;
            if (request.SheetId.HasValue)
            {
                sheet = Find(request.SheetId.Value)!;
            }
            else
            {
                sheet = Nc3AddSheet(request.Number, request.Name!);
                if (request.TitleBlockTypeId.HasValue)
                {
                    sheet.Extra["nc3.titleblock"] = TypeOf(request.TitleBlockTypeId.Value, TypeKind.TitleBlock).FullName;
                }
            }

            double width = request.DefaultWidth;
            double height = request.DefaultHeight;
            var area = new SheetRect(request.Margin, request.Margin, width - request.Margin - request.ReserveRight, height - request.Margin);
            List<SheetRect> occupied = Nc3Viewports().Where(v => v.HostId == sheet.Id).Select(v => SheetRect.Around(v.Start, (XY)v.Extra["nc3.size"]!)).ToList();
            var placed = new List<VsA6PlacedItem>();
            var made = new List<FakeElement>();
            foreach (VsA6PlaceItem item in request.Items)
            {
                WriteOp();
                FakeElement view = Find(item.ViewId)!;
                if (view.Extra.ContainsKey("nc3.empty"))
                {
                    throw new ToolException(Nc3Errors.ViewNotPlaceable(item.ViewId, view.Name, request.Number));
                }

                FakeElement instance = AddElement(Nc3ViewportsCategory, view.Name, hostId: sheet.Id, typeId: view.Id);
                instance.InListElements = false;
                instance.Extra["nc3.size"] = item.IsSchedule
                    ? (view.Extra.TryGetValue("vsa6.size", out object? size) ? (XY)size! : new XY(Mm(150), Mm(60)))
                    : Nc3PaperSize(view);
                made.Add(instance);
            }

            var centers = new XY?[made.Count];
            var overlaps = new bool[made.Count];
            for (int i = 0; i < made.Count; i++)
            {
                if (request.Items[i].Center is XY given)
                {
                    centers[i] = given;
                    SheetRect rect = SheetRect.Around(given, (XY)made[i].Extra["nc3.size"]!);
                    overlaps[i] = !rect.Inside(new SheetRect(0, 0, width, height)) || occupied.Any(o => o.Overlaps(rect, 0));
                    occupied.Add(rect);
                }
            }

            for (int i = 0; i < made.Count; i++)
            {
                var size = (XY)made[i].Extra["nc3.size"]!;
                if (centers[i] == null)
                {
                    centers[i] = SheetPacking.Find(area, occupied, size, request.Gap)
                        ?? throw new ToolException("View " + request.Items[i].ViewId + " does not fit in the free drawing area of sheet " + request.Number + ". Nothing was changed.");
                    occupied.Add(SheetRect.Around(centers[i]!.Value, size));
                }

                made[i].Start = centers[i]!.Value;
                made[i].End = centers[i]!.Value;
                placed.Add(new VsA6PlacedItem { Id = made[i].Id, ViewId = request.Items[i].ViewId, Center = centers[i]!.Value, Size = size, Overlaps = overlaps[i] });
            }

            var written = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> entry in request.Info)
            {
                FakeElement? project = ElementsOf(VsA6ProjectInfoCategory).FirstOrDefault();
                if (sheet.Params.TryGetValue(entry.Key, out FakeParam? own) && !own.ReadOnly)
                {
                    own.Value = entry.Value;
                    written.Add(new KeyValuePair<string, string>(entry.Key, "sheet"));
                }
                else if (project != null && project.Params.TryGetValue(entry.Key, out FakeParam? shared) && !shared.ReadOnly)
                {
                    shared.Value = entry.Value;
                    written.Add(new KeyValuePair<string, string>(entry.Key, "project_info"));
                }
                else
                {
                    throw new ToolException("info: no writable parameter \"" + entry.Key + "\". Nothing was changed.");
                }
            }

            return new VsA6Placed
            {
                SheetId = sheet.Id,
                Number = (string)sheet.Extra["nc3.number"]!,
                Name = sheet.Name,
                Created = !request.SheetId.HasValue,
                Items = placed,
                Info = written,
            };
        }
    }
}
