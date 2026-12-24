using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Vẽ shop A5: phần giả của bản vẽ 2D. View là phần tử như N3; thêm <c>Extra</c> tiền tố <c>vsa5.</c> (chi tiết, mẫu, kiểu hiển thị,
    /// vùng cắt, ẩn hiện, hướng mặt đứng). Kích thước giả tính số đo từ hình học của chính tham chiếu (như Revit), nên tham chiếu
    /// lệch thì số đo lệch.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string VsA5TemplateCategory = "View Templates";
        public const string VsA5TextCategory = "Text Notes";
        public const string VsA5SpotCategory = "Spot Elevations";
        public const string VsA5LineCategory = "Detail Lines";
        public const string VsA5RegionCategory = "Filled Regions";
        public const string VsA5ComponentCategory = "Detail Items";

        /// <summary>Kiểu / loại có sẵn của dự án giả theo nhóm.</summary>
        public Dictionary<VsA5StyleKind, List<VsA5Named>> VsA5StyleList { get; } = new Dictionary<VsA5StyleKind, List<VsA5Named>>
        {
            [VsA5StyleKind.TextNote] = new List<VsA5Named> { new VsA5Named(8001, "2.5mm Arial") { IsDefault = true }, new VsA5Named(8002, "3.5mm Arial") },
            [VsA5StyleKind.FilledRegion] = new List<VsA5Named> { new VsA5Named(8101, "Solid Black") { IsDefault = true }, new VsA5Named(8102, "Concrete Hatch") },
            [VsA5StyleKind.LineStyle] = new List<VsA5Named> { new VsA5Named(8201, "Thin Lines"), new VsA5Named(8202, "Wide Lines") },
            [VsA5StyleKind.DetailComponent] = new List<VsA5Named> { new VsA5Named(8301, "Break Line: Standard") },
            [VsA5StyleKind.SpotElevation] = new List<VsA5Named> { new VsA5Named(8401, "Target (Project)") { IsDefault = true } },
            [VsA5StyleKind.ElevationView] = new List<VsA5Named> { new VsA5Named(8501, "Building Elevation") { IsDefault = true } },
            [VsA5StyleKind.DetailView] = new List<VsA5Named> { new VsA5Named(8601, "Detail View 1") { IsDefault = true } },
            [VsA5StyleKind.CeilingPlanView] = new List<VsA5Named> { new VsA5Named(8701, "Ceiling Plan") { IsDefault = true } },
        };

        // ---------------- Dựng mô hình ban đầu ----------------

        public FakeElement VsA5AddTemplate(string name, Nc3ViewKind kind)
        {
            FakeElement template = AddElement(VsA5TemplateCategory, name);
            template.InListElements = false;
            template.Extra["vsa5.kind"] = kind.ToString();
            return template;
        }

        /// <summary>Mẫu view khoá các phần của một view (như áp mẫu trong Revit).</summary>
        public void VsA5UseTemplate(FakeElement view, FakeElement template, VsA5Locked locked)
        {
            view.Extra["vsa5.template"] = template.Id;
            view.Extra["vsa5.locked"] = (int)locked;
        }

        public IReadOnlyList<FakeElement> VsA5Items(string category) => ElementsOf(category);

        // ---------------- IRevitBackend ----------------

        public VsA5Frame VsA5ViewFrame(long viewId)
        {
            Touch("VsA5ViewFrame");
            FakeElement view = Find(viewId) ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            var frame = new VsA5Frame { ViewId = viewId, Scale = view.Extra.TryGetValue("nc3.scale", out object? scale) ? (int)scale! : 1 };
            if (view.Category == Nc3ViewsCategory)
            {
                Nc3ViewKind kind = Nc3KindOf(view);
                if (view.LevelId.HasValue)
                {
                    frame.PlanZ = Level(view.LevelId.Value).ProjectElevation;
                }

                if (kind == Nc3ViewKind.Section || kind == Nc3ViewKind.Elevation)
                {
                    XY direction = VsA5Facing(view);
                    frame.Direction = new Vec3(direction.X, direction.Y, 0);
                    frame.Right = new Vec3(direction.Y, -direction.X, 0);
                    frame.Origin = new Vec3(view.Start.X, view.Start.Y, 0);
                }
            }

            if (view.Extra.TryGetValue("vsa5.template", out object? templateId))
            {
                frame.TemplateId = (long)templateId!;
                frame.TemplateName = Find((long)templateId!)?.Name;
                frame.Locked = (VsA5Locked)(view.Extra.TryGetValue("vsa5.locked", out object? locked) ? (int)locked! : 0);
            }

            return frame;
        }

        private static XY VsA5Facing(FakeElement view)
        {
            if (view.Extra.TryGetValue("vsa5.facing", out object? facing))
            {
                return (XY)facing!;
            }

            // Mặt cắt N3: nhìn sang trái của đường start → end.
            double length = view.Start.DistanceTo(view.End);
            return length <= 0 ? new XY(0, 1) : new XY(-(view.End.Y - view.Start.Y) / length, (view.End.X - view.Start.X) / length);
        }

        public IReadOnlyList<VsA5Template> VsA5Templates()
        {
            Touch("VsA5Templates");
            return ElementsOf(VsA5TemplateCategory)
                .Select(t => new VsA5Template(t.Id, t.Name, (Nc3ViewKind)Enum.Parse(typeof(Nc3ViewKind), (string)t.Extra["vsa5.kind"]!)))
                .ToList();
        }

        public IReadOnlyList<VsA5Named> VsA5Styles(VsA5StyleKind kind)
        {
            Touch("VsA5Styles");
            return VsA5StyleList[kind];
        }

        public VsA5PlanModel VsA5PlanElements(long viewId)
        {
            Touch("VsA5PlanElements");
            FakeElement view = Find(viewId) ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            var walls = new List<DimWall>();
            int skipped = 0;
            foreach (FakeElement wall in ElementsOf("Walls").Where(w => w.LevelId == view.LevelId && !w.Extra.ContainsKey("nc4.hidden")))
            {
                double? width = Nc4WidthOf(wall);
                if (width == null || wall.Extra.ContainsKey("nc4.noFaces") || wall.Extra.ContainsKey("nc4.curved"))
                {
                    skipped++;
                    continue;
                }

                walls.Add(new DimWall(wall.Id, wall.Start, wall.End, width.Value));
            }

            var ids = new HashSet<long>(walls.Select(w => w.Id));
            var openings = Elements.Where(e => !e.IsType && (e.Category == "Doors" || e.Category == "Windows") && e.HostId.HasValue && ids.Contains(e.HostId.Value))
                .Select(e => new DimOpening(e.Id, e.HostId!.Value, e.Start, VsA5OpeningWidth(e)))
                .ToList();
            var columns = Elements.Where(e => !e.IsType && (e.Category == "Columns" || e.Category == "Structural Columns") && e.LevelId == view.LevelId)
                .Select(e => new DimColumn(e.Id, e.Start, e.Extra.TryGetValue("vsa5.facing", out object? facing) ? (XY?)facing : null))
                .ToList();
            var grids = ElementsOf("Grids").Where(g => !g.Extra.ContainsKey("nc4.hidden")).Select(g => g.Id).ToList();
            return new VsA5PlanModel { Walls = walls, Openings = openings, Columns = columns, SkippedWalls = skipped, VisibleGridIds = grids };
        }

        private double VsA5OpeningWidth(FakeElement opening) =>
            Mm(opening.Extra.TryGetValue("vsa5.width", out object? width) ? Convert.ToDouble(width, CultureInfo.InvariantCulture) : 900);

        public IReadOnlyList<VsA5Extent?> VsA5Extents(IReadOnlyList<long> ids)
        {
            Touch("VsA5Extents");
            return ids.Select(id => Find(id) is FakeElement element && !element.IsType ? VsA5ExtentOf(element) : null).ToList();
        }

        private VsA5Extent? VsA5ExtentOf(FakeElement element)
        {
            if (element.Category == Nc3ViewsCategory || element.Category == "Grids")
            {
                return null;
            }

            double z = (element.LevelId.HasValue ? Level(element.LevelId.Value).ProjectElevation : 0) + element.Z;
            List<XY> points = element.Boundary.Count > 0 ? element.Boundary : new List<XY> { element.Start, element.End };
            double half = element.Category == "Walls" ? (Nc4WidthOf(element) ?? Mm(200)) / 2 : element.Boundary.Count > 0 ? 0 : Mm(200);
            double bottom = z;
            double top = z + Mm(3000);
            if (element.Category == "Floors")
            {
                top = z + element.Value;
                bottom = top - Mm(150);
            }

            return new VsA5Extent(new Vec3(points.Min(p => p.X) - half, points.Min(p => p.Y) - half, bottom),
                new Vec3(points.Max(p => p.X) + half, points.Max(p => p.Y) + half, top));
        }

        // ---------------- IRevitWriter ----------------

        public void VsA5SetView(VsA5ViewChange change)
        {
            WriteOp();
            FakeElement view = Find(change.ViewId) ?? throw new ToolException("View " + change.ViewId + " no longer exists. Call list_views.");
            if (change.ClearTemplate)
            {
                view.Extra.Remove("vsa5.template");
                view.Extra.Remove("vsa5.locked");
            }
            else if (change.TemplateId.HasValue)
            {
                view.Extra["vsa5.template"] = change.TemplateId.Value;
            }

            if (change.Scale.HasValue)
            {
                view.Extra["nc3.scale"] = change.Scale.Value;
            }

            if (change.Detail.HasValue)
            {
                view.Extra["vsa5.detail"] = change.Detail.Value.ToString();
            }

            if (change.Style.HasValue)
            {
                view.Extra["vsa5.style"] = change.Style.Value.ToString();
            }

            if (change.CropOn.HasValue)
            {
                view.Extra["vsa5.cropOn"] = change.CropOn.Value;
            }

            if (change.CropFirst.HasValue)
            {
                view.Extra["vsa5.crop.first"] = change.CropFirst.Value;
                view.Extra["vsa5.crop.second"] = change.CropSecond!.Value;
                view.Extra["vsa5.cropOn"] = change.CropOn ?? true;
            }

            if (change.CropVisible.HasValue)
            {
                view.Extra["vsa5.cropVisible"] = change.CropVisible.Value;
            }

            if (change.Name != null)
            {
                view.Name = change.Name;
            }
        }

        public long VsA5CreateTemplate(long viewId, string name)
        {
            WriteOp();
            FakeElement view = Find(viewId) ?? throw new ToolException("View " + viewId + " no longer exists. Call list_views.");
            FakeElement template = VsA5AddTemplate(name, Nc3KindOf(view));
            template.Extra["nc3.scale"] = view.Extra["nc3.scale"];
            return template.Id;
        }

        public VsA5VisibilityResult VsA5SetVisibility(VsA5Visibility change)
        {
            WriteOp();
            FakeElement view = Find(change.ViewId) ?? throw new ToolException("View " + change.ViewId + " no longer exists. Call list_views.");
            var hidden = new HashSet<string>(VsA5Set(view, "vsa5.hidden"), StringComparer.Ordinal);
            var refused = change.HideCategories.Where(c => c == "OST_Levels" && Nc3KindOf(view) == Nc3ViewKind.FloorPlan).ToList();
            hidden.UnionWith(change.HideCategories.Except(refused));
            hidden.ExceptWith(change.ShowCategories);
            view.Extra["vsa5.hidden"] = string.Join(",", hidden.OrderBy(h => h, StringComparer.Ordinal));
            var hiddenIds = new HashSet<string>(VsA5Set(view, "vsa5.hiddenIds"), StringComparer.Ordinal);
            hiddenIds.UnionWith(change.HideIds.Select(i => i.ToString(CultureInfo.InvariantCulture)));
            hiddenIds.ExceptWith(change.ShowIds.Select(i => i.ToString(CultureInfo.InvariantCulture)));
            view.Extra["vsa5.hiddenIds"] = string.Join(",", hiddenIds.OrderBy(h => h, StringComparer.Ordinal));

            if (change.Override != null)
            {
                VsA5Override o = change.Override;
                string value = o.Reset ? string.Empty : "color=" + o.Color + ";weight=" + o.LineWeight + ";halftone=" + o.Halftone;
                foreach (string key in o.Categories.Concat(o.Ids.Select(i => i.ToString(CultureInfo.InvariantCulture))))
                {
                    view.Extra["vsa5.override." + key] = value;
                }
            }

            return new VsA5VisibilityResult { Refused = refused };
        }

        private static IEnumerable<string> VsA5Set(FakeElement view, string key) =>
            view.Extra.TryGetValue(key, out object? value) ? ((string)value!).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];

        public long VsA5CreateTextNote(VsA5TextNote note)
        {
            WriteOp();
            FakeElement element = VsA5Add(VsA5TextCategory, note.ViewId, new XY(note.At.X, note.At.Y));
            element.Extra["vsa5.text"] = note.Text;
            element.Extra["vsa5.at"] = note.At;
            element.Extra["vsa5.type"] = note.TypeId;
            if (note.LeaderEnd.HasValue)
            {
                element.Extra["vsa5.leader"] = note.LeaderEnd.Value;
            }

            return element.Id;
        }

        private FakeElement VsA5Add(string category, long viewId, XY at)
        {
            FakeElement element = AddElement(category, category, null, at);
            element.InListElements = false;
            element.Extra["vsa5.view"] = viewId;
            return element;
        }

        public VsA5CreatedSpot VsA5CreateSpot(VsA5Spot spot)
        {
            WriteOp();
            FakeElement target = Find(spot.ElementId) ?? throw new ToolException("Element " + spot.ElementId + " no longer exists.");
            VsA5Extent extent = VsA5ExtentOf(target) ?? throw new ToolException("Element " + spot.ElementId + " has no flat horizontal face. Nothing was changed.");
            double z = spot.Bottom ? extent.Min.Z : extent.Max.Z;
            FakeElement element = VsA5Add(VsA5SpotCategory, spot.ViewId, new XY(spot.At.X, spot.At.Y));
            element.Extra["vsa5.element"] = spot.ElementId;
            element.Extra["vsa5.elevation"] = z;
            element.Extra["vsa5.at"] = spot.At;
            return new VsA5CreatedSpot { Id = element.Id, Elevation = z };
        }

        public long VsA5CreateDetailLine(long viewId, Vec3 start, Vec3 end, long? styleId)
        {
            WriteOp();
            FakeElement element = VsA5Add(VsA5LineCategory, viewId, new XY(start.X, start.Y));
            element.Extra["vsa5.from"] = start;
            element.Extra["vsa5.to"] = end;
            element.Extra["vsa5.style"] = styleId;
            return element.Id;
        }

        public long VsA5CreateRegion(long viewId, long typeId, IReadOnlyList<Vec3> boundary)
        {
            WriteOp();
            FakeElement element = VsA5Add(VsA5RegionCategory, viewId, new XY(boundary[0].X, boundary[0].Y));
            element.Extra["vsa5.points"] = boundary.Count;
            element.Extra["vsa5.type"] = typeId;
            return element.Id;
        }

        public long VsA5PlaceDetail(long viewId, long typeId, Vec3 point, double rotation)
        {
            WriteOp();
            FakeElement element = VsA5Add(VsA5ComponentCategory, viewId, new XY(point.X, point.Y));
            element.Extra["vsa5.type"] = typeId;
            element.Extra["vsa5.rotation"] = rotation;
            return element.Id;
        }

        public VsA5CreatedDimension VsA5CreateDimension(VsA5DimensionRequest request)
        {
            WriteOp();
            if (Find(request.ViewId) == null)
            {
                throw new ToolException("View " + request.ViewId + " no longer exists. Call list_views.");
            }

            var measured = new List<double>();
            foreach (Nc4DimensionReference reference in request.References)
            {
                measured.Add(VsA5Position(reference, request.Axis, request.Tolerance));
            }

            List<double> sorted = measured.OrderBy(v => v).ToList();
            List<double> values = Enumerable.Range(1, sorted.Count - 1).Select(i => sorted[i] - sorted[i - 1]).ToList();
            int shifted = request.ShortSegment > 0 ? values.Count(v => v < request.ShortSegment) : 0;
            FakeElement dimension = AddElement(Nc4DimensionsCategory, "Dimension");
            dimension.InListElements = false;
            dimension.Extra["nc4.view"] = request.ViewId;
            dimension.Extra["vsa5.kinds"] = string.Join(",", request.References.Select(r => r.Kind.ToString()));
            dimension.Extra["vsa5.line.start"] = request.LineStart;
            dimension.Extra["vsa5.line.end"] = request.LineEnd;
            dimension.Extra["vsa5.values"] = string.Join(",", values.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));
            return new VsA5CreatedDimension
            {
                Id = dimension.Id,
                Values = values,
                Texts = values.Select(v => Math.Round(v / FakeUnits.Length).ToString(CultureInfo.InvariantCulture)).ToList(),
                Shifted = shifted,
            };
        }

        private double VsA5Position(Nc4DimensionReference reference, Vec3 axis, double tolerance)
        {
            if (reference.Kind == Nc4ReferenceKind.Level)
            {
                return Level(reference.ElementId).ProjectElevation;
            }

            FakeElement element = Find(reference.ElementId) ?? throw new ToolException("Element " + reference.ElementId + " no longer exists.");
            double off = element.Extra.ContainsKey("nc4.measureOff") ? Mm(Nc4MeasureOffMm) : 0;
            double center = (element.Start.X * axis.X) + (element.Start.Y * axis.Y);
            double[] candidates;
            switch (reference.Kind)
            {
                case Nc4ReferenceKind.WallFace:
                {
                    double half = (Nc4WidthOf(element) ?? 0) / 2;
                    candidates = new[] { center - half, center + half };
                    break;
                }

                case Nc4ReferenceKind.OpeningSide:
                {
                    double half = VsA5OpeningWidth(element) / 2;
                    candidates = new[] { center - half, center + half };
                    break;
                }

                case Nc4ReferenceKind.HorizontalFace:
                {
                    VsA5Extent extent = VsA5ExtentOf(element) ?? throw new ToolException("Element " + element.Id + " has no flat horizontal face.");
                    candidates = new[] { extent.Min.Z, extent.Max.Z };
                    break;
                }

                default:
                    candidates = new[] { center };
                    break;
            }

            double[] near = candidates.Where(c => Math.Abs(c - reference.Position) <= tolerance).ToArray();
            if (near.Length == 0)
            {
                throw new ToolException("Revit gives no reference of element " + element.Id + " at the expected place. Ask the user to dimension it by hand.");
            }

            return near[0] + off;
        }

        public Nc3CreatedView VsA5CreateCeilingPlan(long viewTypeId, long levelId, string? name)
        {
            WriteOp();
            LevelInfo level = Level(levelId);
            string actual = name ?? Nc3FreeName(Nc3ViewKind.CeilingPlan, level.Name, " ({0})");
            FakeElement view = Nc3NewView(Nc3ViewKind.CeilingPlan, actual, level.Id);
            return new Nc3CreatedView { Id = view.Id, Name = actual, Kind = Nc3ViewKind.CeilingPlan, LevelName = level.Name, Scale = Nc3DefaultScale };
        }

        public Nc3CreatedView VsA5CreateElevation(long viewTypeId, long planViewId, XY at, XY facing, int scale, string? name)
        {
            WriteOp();
            string actual = name ?? Nc3FreeName(Nc3ViewKind.Elevation, "Elevation", " {0}", startAt: 1, alwaysNumber: true);
            FakeElement view = Nc3NewView(Nc3ViewKind.Elevation, actual, null);
            view.Start = at;
            view.End = at;
            view.Extra["vsa5.facing"] = facing;
            view.Extra["nc3.scale"] = scale;
            return new Nc3CreatedView { Id = view.Id, Name = actual, Kind = Nc3ViewKind.Elevation, Scale = scale };
        }

        public Nc3CreatedView VsA5CreateCallout(long parentViewId, long viewTypeId, Vec3 first, Vec3 second, string? name)
        {
            WriteOp();
            FakeElement parent = Find(parentViewId) ?? throw new ToolException("View " + parentViewId + " no longer exists. Call list_views.");
            string actual = name ?? Nc3FreeName(Nc3ViewKind.Detail, "Callout", " {0}", startAt: 1, alwaysNumber: true);
            FakeElement view = Nc3NewView(Nc3ViewKind.Detail, actual, parent.LevelId);
            view.Extra["vsa5.parent"] = parent.Id;
            view.Extra["vsa5.crop.first"] = first;
            view.Extra["vsa5.crop.second"] = second;
            return new Nc3CreatedView { Id = view.Id, Name = actual, Kind = Nc3ViewKind.Detail, Scale = Nc3DefaultScale };
        }
    }
}
