using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N4: ghi kích thước (trục, tường) và gắn tag trên view mặt bằng. Đăng ký ở ToolGroups.cs (// nc4). View chọn
    /// theo hợp đồng <c>list_views</c> của N3 (<see cref="IRevitBackend.GetNc3Views"/>). Kích thước: lớp lệnh tính trước vị trí
    /// mọi tham chiếu và số đo mong đợi; Revit đo khác (tham chiếu sai) thì lỗi và rollback, không để lại kích thước sai.
    /// </summary>
    internal static partial class AnnotationTools
    {
        public const string CreateDimensions = "create_dimensions";
        public const string TagElements = "tag_elements";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc4-annotation",
            new ToolEntry(CreateDimensions, "Ghi kích thước", Dimensions),
            new ToolEntry(TagElements, "Gắn tag", Tags));

        private static readonly string[] MeasureNames = { "centers", "faces" };
        private static readonly string[] SideNames = { "end", "start" };

        // ------------------------------------------------------------------ create_dimensions

        private static ToolSpec Dimensions()
        {
            ObjectSchema item = new ObjectSchema("Give one of grids, wall_ids, levels, element_ids.")
                .Optional("grids", new ArraySchema("Names of parallel grids, dimensioned in one chain.", Schema.Name("Grid name."), 2, ToolLimits.MaxDimensionReferences))
                .Optional("wall_ids", new ArraySchema("Ids of parallel straight walls.", Schema.ElementId("Wall id."), 2, ToolLimits.MaxDimensionReferences))
                .Optional("measure", new StringSchema("Walls: centers (centerlines, default) or faces (both faces of each wall).", allowed: MeasureNames))
                .Optional("side", new StringSchema("Grids: which grid ends the line is near: end (default; end of the first grid) or start.", allowed: SideNames))
                .Optional("offset_mm", new NumberSchema("Grids: distance in mm from those grid ends to the line, measured inward.", -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm,
                    defaultValue: ToolDefaults.GridDimensionOffsetMm))
                .Optional("through", Schema.Point("Point the line passes through (overrides side and offset_mm). Walls default: middle of their common length."))
                .Optional("levels", new ArraySchema("Sections: vertical chain.", Schema.Name("Level."), 2, ToolLimits.MaxDimensionReferences))
                .Optional("element_ids", new ArraySchema("Sections: floor/beam faces.", Schema.ElementId("Id."), 1, ToolLimits.MaxDimensionReferences));
            ObjectSchema schema = ViewArguments(new ObjectSchema())
                .Optional("dimension_type", Schema.Name("Linear dimension type, \"Family: Type\" or type name (list_types kind=dimension). Default: project default."))
                .Required("dimensions", new ArraySchema("Dimension strings to create.", item, 1, ToolLimits.MaxDimensions));

            return new ToolSpec(
                CreateDimensions,
                "Dimension strings, one undo step: parallel grids or straight walls; in sections/elevations also levels and floor/beam faces (through = [along, z] mm, required). "
                + "Returns segment values in mm. Exact references only.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.NotBoth(args, "view", "view_id");
                    List<DimensionItem> items = ParseDimensionItems(args["dimensions"]);
                    return context => CreateDimensionsRun(context, args, items);
                });
        }

        private static JsonValue CreateDimensionsRun(ToolContext context, JsonValue args, List<DimensionItem> items)
        {
            Nc3ViewInfo view = ResolvePlanView(context, args, allowVertical: true);
            if (!IsPlan(view.Kind))
            {
                if (items.Any(i => i.Through == null))
                {
                    throw new ToolException("View \"" + view.Name + "\" is a " + ViewTools.KindName(view.Kind) + " view, not a plan. To dimension in it, give through "
                        + "([distance along the view, height z] mm) on every dimension (levels and floor / beam faces work there too), or the user adds them by hand (Annotate tab). "
                        + "Nothing was changed.");
                }

                return SectionDimensionsRun(context, args, items, view);
            }

            foreach (DimensionItem item in items)
            {
                if (item.Levels != null || item.ElementIds != null)
                {
                    throw new ToolException(item.Path + ": levels and element_ids work in section and elevation views only. Nothing was changed.");
                }
            }

            long? typeId = null;
            string? typeName = null;
            string? wantedType = Args.Str(args, "dimension_type");
            if (!string.IsNullOrEmpty(wantedType) || context.Backend.GetDefaultTypeId(TypeKind.Dimension).HasValue)
            {
                TypeInfo type = context.FindType(TypeKind.Dimension, wantedType, "dimension_type", "Call list_types with kind=dimension.");
                typeId = type.Id;
                typeName = type.FullName;
            }

            IReadOnlyList<Nc4Grid> grids = items.Any(i => i.Grids != null) ? context.Backend.Nc4ListGrids() : new Nc4Grid[0];
            List<long> wallIds = items.Where(i => i.WallIds != null).SelectMany(i => i.WallIds!).Distinct().ToList();
            Dictionary<long, Nc4Wall?> walls = new Dictionary<long, Nc4Wall?>();
            HashSet<long> visible = new HashSet<long>();
            if (wallIds.Count > 0)
            {
                IReadOnlyList<Nc4Wall?> described = context.Backend.Nc4DescribeWalls(wallIds);
                for (int i = 0; i < wallIds.Count; i++)
                {
                    walls[wallIds[i]] = described[i];
                }

                visible = new HashSet<long>(context.Backend.Nc4TaggablesInView(view.Id, context.Catalog["wall"].Tags).Select(t => t.Id));
            }

            double tolerance = context.Units.Mm(ToolLimits.PointToleranceMm);
            double maxSine = Math.Sin(context.Units.ToInternal(ToolLimits.DimensionParallelToleranceDeg, Quantity.Angle));
            List<DimensionPlan> plans = items.Select(item => item.Grids != null
                ? PlanGrids(context, item, grids, view, tolerance, maxSine)
                : PlanWalls(context, item, walls, visible, view, tolerance, maxSine)).ToList();
            foreach (DimensionPlan plan in plans)
            {
                plan.Request.TypeId = typeId;
            }

            var intent = new WriteIntent(CreateDimensions, plans.Count, false,
                "Ghi " + DrawTools.Count(plans.Count) + " đường kích thước ở view \"" + view.Name + "\".");
            WriteOutcome<List<Nc4CreatedDimension>> outcome = WriteDimensions(context, intent, plans, (writer, plan, i) =>
            {
                Nc4CreatedDimension created = writer.Nc4CreateDimension(plan.Request);
                Verify(context, plan, created, tolerance);
                return created;
            });

            JsonValue list = JsonValue.NewArray();
            int length = 0;
            int shown = 0;
            for (int i = 0; i < plans.Count; i++)
            {
                DimensionPlan plan = plans[i];
                Nc4CreatedDimension created = outcome.Value[i];
                JsonValue segments = JsonValue.NewArray();
                foreach (double value in created.Values)
                {
                    segments.Append(context.MmJson(value));
                }

                JsonValue entry = JsonValue.NewObject().Add("id", created.Id);
                if (plan.Item.Grids != null)
                {
                    entry.Add("grids", JsonValue.ArrayOf(plan.Labels));
                }
                else
                {
                    entry.Add("wall_ids", Args.Ids(plan.Request.References.Select(r => r.ElementId).Distinct()));
                    entry.Add("measure", plan.Item.Measure);
                }

                entry.Add("segments_mm", segments)
                    .Add("total_mm", context.MmJson(created.Values.Sum()))
                    .Add("revit_text", JsonValue.ArrayOf(created.Texts))
                    .Add("line", JsonValue.NewObject()
                        .Add("start", Args.PointJson(context, plan.Request.LineStart))
                        .Add("end", Args.PointJson(context, plan.Request.LineEnd)));

                // Bước test N4: 50 đường × 99 khoảng (đo mặt 50 tường) từng cho kết quả khoảng 100 000 ký tự, bị cắt giữa chừng thành
                // JSON hỏng. Liệt kê trong nửa trần như danh sách tag, kèm ghi chú.
                length += entry.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars / 2)
                {
                    break;
                }

                list.Append(entry);
                shown++;
            }

            JsonValue body = JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("view", ViewRef(view))
                .Add("dimension_type", typeName)
                .Add("dimensions", list);
            if (shown < outcome.Value.Count)
            {
                body.Add("note", "Only the first " + DrawTools.Count(shown) + " of " + DrawTools.Count(outcome.Value.Count) + " dimensions are listed; all were created.");
            }

            return DrawTools.Result(CreateDimensions, outcome.Warnings, body);
        }

        /// <summary>Chỗ ghi duy nhất của create_dimensions (mặt bằng và mặt cắt / mặt đứng).</summary>
        private static WriteOutcome<List<TOut>> WriteDimensions<TIn, TOut>(ToolContext context, WriteIntent intent, List<TIn> plans, Func<IRevitWriter, TIn, int, TOut> make) =>
            context.Write(intent, writer => context.Steps(plans, (plan, i) => make(writer, plan, i)));

        private static List<DimensionItem> ParseDimensionItems(JsonValue array)
        {
            var items = new List<DimensionItem>();
            for (int i = 0; i < array.Count; i++)
            {
                JsonValue raw = array[i];
                string path = Args.Path("dimensions", i);
                int kinds = new[] { "grids", "wall_ids", "levels", "element_ids" }.Count(k => Args.Has(raw, k));
                if (kinds != 1)
                {
                    throw new ToolException("Invalid arguments: " + path + " needs exactly one of \"grids\" or \"wall_ids\" (or levels / element_ids in sections). Nothing was changed.");
                }

                var item = new DimensionItem(path);
                if (Args.Has(raw, "grids"))
                {
                    NotFor(raw, path, "measure", "grids");
                    item.Grids = raw["grids"].Items.Select(v => v.AsString!.Trim()).ToList();
                    string? twice = item.Grids.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
                    if (twice != null)
                    {
                        throw new ToolException("Invalid arguments: " + path + ".grids lists grid \"" + twice + "\" twice. Nothing was changed.");
                    }

                    item.AtStart = string.Equals(Args.Str(raw, "side"), "start", StringComparison.Ordinal);
                    item.OffsetMm = Args.OptNum(raw, "offset_mm") ?? ToolDefaults.GridDimensionOffsetMm;
                }
                else if (Args.Has(raw, "levels") || Args.Has(raw, "element_ids"))
                {
                    string kind = Args.Has(raw, "levels") ? "levels" : "element_ids";
                    NotFor(raw, path, "side", kind);
                    NotFor(raw, path, "offset_mm", kind);
                    NotFor(raw, path, "measure", kind);
                    if (kind == "levels")
                    {
                        item.Levels = raw["levels"].Items.Select(v => v.AsString!.Trim()).ToList();
                    }
                    else
                    {
                        item.ElementIds = raw["element_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().ToList();
                    }
                }
                else
                {
                    NotFor(raw, path, "side", "wall_ids");
                    NotFor(raw, path, "offset_mm", "wall_ids");
                    item.WallIds = raw["wall_ids"].Items.Select(v => v.AsInt64!.Value).ToList();
                    if (item.WallIds.Distinct().Count() != item.WallIds.Count)
                    {
                        throw new ToolException("Invalid arguments: " + path + ".wall_ids lists the same wall twice. Nothing was changed.");
                    }

                    item.Measure = Args.Str(raw, "measure") ?? MeasureNames[0];
                }

                if (Args.Has(raw, "through"))
                {
                    item.Through = Args.PointMm(raw["through"]);
                }

                items.Add(item);
            }

            return items;
        }

        private static void NotFor(JsonValue raw, string path, string key, string mode)
        {
            if (Args.Has(raw, key))
            {
                throw new ToolException("Invalid arguments: " + path + "." + key + " does not apply to \"" + mode + "\" dimensions. Remove it. Nothing was changed.");
            }
        }

        private static DimensionPlan PlanGrids(ToolContext context, DimensionItem item, IReadOnlyList<Nc4Grid> all, Nc3ViewInfo view, double tolerance, double maxSine)
        {
            var chosen = new List<Nc4Grid>();
            foreach (string name in item.Grids!)
            {
                Nc4Grid? grid = all.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
                if (grid == null)
                {
                    throw new ToolException(item.Path + ".grids: " + ToolErrors.NotFound("grid", name, all.Select(g => g.Name)) + " Call list_elements with category=grid. Nothing was changed.");
                }

                if (!grid.IsStraight)
                {
                    throw new ToolException(item.Path + ".grids: grid \"" + grid.Name + "\" is curved; only straight grids can be dimensioned here. Nothing was changed.");
                }

                chosen.Add(grid);
            }

            XY direction = Unit(chosen[0].Start, chosen[0].End);
            foreach (Nc4Grid grid in chosen.Skip(1))
            {
                CheckParallel(context, item.Path, direction, Unit(grid.Start, grid.End), maxSine,
                    "grids \"" + chosen[0].Name + "\" and \"" + grid.Name + "\"", "Dimension only grids that run the same way (for example the lettered grids, then the numbered grids, in two dimension strings).");
            }

            XY normal = new XY(-direction.Y, direction.X);
            List<Nc4DimensionReference> references = chosen.Select(g => new Nc4DimensionReference(g.Id, Nc4ReferenceKind.Grid, Dot(g.Start, normal))).ToList();
            double along;
            if (item.Through.HasValue)
            {
                along = Dot(DrawTools.ToInternal(context, item.Through.Value), direction);
            }
            else
            {
                double offset = context.Units.Mm(item.OffsetMm);
                IEnumerable<double> ends = chosen.SelectMany(g => new[] { Dot(g.Start, direction), Dot(g.End, direction) });
                along = item.AtStart ? ends.Min() + offset : ends.Max() - offset;
            }

            DimensionPlan plan = Finish(context, item, view, direction, normal, along, references, tolerance, r => "grid \"" + chosen.First(g => g.Id == r.ElementId).Name + "\"");
            plan.Labels = plan.Request.References.Select(r => chosen.First(g => g.Id == r.ElementId).Name).ToList();
            return plan;
        }

        private static DimensionPlan PlanWalls(ToolContext context, DimensionItem item, Dictionary<long, Nc4Wall?> walls, HashSet<long> visible, Nc3ViewInfo view, double tolerance,
            double maxSine)
        {
            var chosen = new List<Nc4Wall>();
            foreach (long id in item.WallIds!)
            {
                Nc4Wall? wall = walls[id];
                if (wall == null)
                {
                    throw new ToolException(item.Path + ".wall_ids: element " + id + " is not a wall in this model. Call list_elements with category=wall. Nothing was changed.");
                }

                if (wall.Problem != null)
                {
                    throw new ToolException(item.Path + ".wall_ids: " + wall.Problem + " Nothing was changed.");
                }

                if (!wall.IsStraight)
                {
                    throw new ToolException(item.Path + ".wall_ids: wall " + id + " is curved; only straight walls can be dimensioned here. Nothing was changed.");
                }

                if (!visible.Contains(id))
                {
                    throw new ToolException(item.Path + ".wall_ids: wall " + id + " is not visible in view \"" + view.Name + "\" (other level, hidden or cropped). "
                        + "Use the plan view of the wall's level. Nothing was changed.");
                }

                chosen.Add(wall);
            }

            XY direction = Unit(chosen[0].Start, chosen[0].End);
            foreach (Nc4Wall wall in chosen.Skip(1))
            {
                CheckParallel(context, item.Path, direction, Unit(wall.Start, wall.End), maxSine, "walls " + chosen[0].Id + " and " + wall.Id,
                    "Dimension only walls that run the same way.");
            }

            XY normal = new XY(-direction.Y, direction.X);
            bool faces = string.Equals(item.Measure, "faces", StringComparison.Ordinal);
            var references = new List<Nc4DimensionReference>();
            foreach (Nc4Wall wall in chosen)
            {
                double center = Dot(wall.Start, normal);
                if (faces)
                {
                    references.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallFace, center - (wall.Width / 2)));
                    references.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallFace, center + (wall.Width / 2)));
                }
                else
                {
                    references.Add(new Nc4DimensionReference(wall.Id, Nc4ReferenceKind.WallCenter, center));
                }
            }

            double along;
            if (item.Through.HasValue)
            {
                along = Dot(DrawTools.ToInternal(context, item.Through.Value), direction);
            }
            else
            {
                List<(double Min, double Max)> spans = chosen.Select(w => (Math.Min(Dot(w.Start, direction), Dot(w.End, direction)), Math.Max(Dot(w.Start, direction), Dot(w.End, direction)))).ToList();
                double low = spans.Max(s => s.Min);
                double high = spans.Min(s => s.Max);
                along = low <= high ? (low + high) / 2 : spans.Average(s => (s.Min + s.Max) / 2);
            }

            return Finish(context, item, view, direction, normal, along, references, tolerance,
                r => (faces ? "a face of wall " : "wall ") + r.ElementId.ToString(CultureInfo.InvariantCulture));
        }

        private static DimensionPlan Finish(ToolContext context, DimensionItem item, Nc3ViewInfo view, XY direction, XY normal, double along,
            List<Nc4DimensionReference> references, double tolerance, Func<Nc4DimensionReference, string> describe)
        {
            List<Nc4DimensionReference> sorted = references.OrderBy(r => r.Position).ToList();
            for (int i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].Position - sorted[i - 1].Position < tolerance)
                {
                    throw new ToolException(item.Path + ": " + describe(sorted[i - 1]) + " and " + describe(sorted[i]) + " lie on the same line, so the dimension would "
                        + "have a zero segment. Leave one of them out. Nothing was changed.");
                }
            }

            double first = sorted[0].Position;
            double last = sorted[sorted.Count - 1].Position;
            var request = new Nc4DimensionRequest
            {
                ViewId = view.Id,
                LineStart = Point(direction, normal, along, first),
                LineEnd = Point(direction, normal, along, last),
                Normal = normal,
                References = sorted,
                Tolerance = tolerance,
            };
            var expected = new List<double>();
            for (int i = 1; i < sorted.Count; i++)
            {
                expected.Add(sorted[i].Position - sorted[i - 1].Position);
            }

            return new DimensionPlan(item, request, expected);
        }

        /// <summary>Revit phải đo đúng các khoảng đã tính từ hình học; khác là tham chiếu sai: lỗi, cả lệnh rollback.</summary>
        private static void Verify(ToolContext context, DimensionPlan plan, Nc4CreatedDimension created, double tolerance)
        {
            List<double> expected = plan.Expected.OrderBy(v => v).ToList();
            List<double> measured = created.Values.OrderBy(v => v).ToList();
            bool same = expected.Count == measured.Count && expected.Zip(measured, (a, b) => Math.Abs(a - b) <= tolerance).All(ok => ok);
            if (!same)
            {
                throw new ToolException(plan.Item.Path + ": Revit measured " + MmList(context, created.Values) + " mm but the geometry gives "
                    + MmList(context, plan.Expected) + " mm, so Revit picked other references (layered or joined walls). The whole command was rolled back; "
                    + "nothing was changed. Try the other measure, or ask the user to dimension these by hand.");
            }
        }

        private static string MmList(ToolContext context, IEnumerable<double> values) =>
            string.Join(", ", values.Select(v => ToolContext.Text(context.Mm(v))));

        private static void CheckParallel(ToolContext context, string path, XY direction, XY other, double maxSine, string what, string hint)
        {
            double sine = Math.Abs((direction.X * other.Y) - (direction.Y * other.X));
            if (sine > maxSine)
            {
                double degrees = context.Units.FromInternal(Math.Asin(Math.Min(1, sine)), Quantity.Angle);
                throw new ToolException(path + ": " + what + " are not parallel (" + ToolContext.Text(degrees) + "° apart). " + hint + " Nothing was changed.");
            }
        }

        private static XY Unit(XY start, XY end)
        {
            double length = start.DistanceTo(end);
            return length <= 0 ? new XY(1, 0) : new XY((end.X - start.X) / length, (end.Y - start.Y) / length);
        }

        private static double Dot(XY point, XY axis) => (point.X * axis.X) + (point.Y * axis.Y);

        private static XY Point(XY direction, XY normal, double along, double across) =>
            new XY((direction.X * along) + (normal.X * across), (direction.Y * along) + (normal.Y * across));

        // ------------------------------------------------------------------ tag_elements

        private static ToolSpec Tags()
        {
            ObjectSchema schema = ViewArguments(new ObjectSchema())
                .Optional("element_ids", new ArraySchema("Elements to tag.", Schema.ElementId("Element id."), 1, ToolLimits.MaxTags))
                .Optional("categories", new ArraySchema("Tag every element of these categories visible in the view.",
                    Schema.Name("Category, plural."), 1, ElementCatalog.Default.Taggable.Count()))
                .Optional("tag_type", Schema.Name("Tag type, \"Family: Type\" (list_types kind=tag); must fit every tagged category. Default: each category's default tag."))
                .Optional("only_untagged", new BooleanSchema("Leave out elements already tagged in this view (default true).", true))
                .Optional("leader", new BooleanSchema("Draw a leader line.", ToolDefaults.TagLeader))
                .Optional("avoid_overlap", new BooleanSchema("Spread tags that would overlap.", false));

            return new ToolSpec(
                TagElements,
                "Tag doors, windows, rooms, walls, columns, beams or other taggable categories (floors, ceilings, pipes, ducts, equipment...) in a plan, section or elevation view, in one undo step: give element_ids, or categories to tag everything of "
                + "that kind visible in the view. Each tag goes at the element's center. Returns each tag's id, element and the text Revit shows, and "
                + "the elements left out because they were already tagged. Positions in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.NotBoth(args, "view", "view_id");
                    Args.ExactlyOne(args, "element_ids", "categories");
                    List<long>? ids = Args.Has(args, "element_ids") ? args["element_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().ToList() : null;
                    List<string>? names = Args.Has(args, "categories") ? args["categories"].Items.Select(v => v.AsString ?? string.Empty).ToList() : null;
                    return context => TagRun(context, args, ids, names);
                });
        }

        private static JsonValue TagRun(ToolContext context, JsonValue args, List<long>? ids, List<string>? names)
        {
            Nc3ViewInfo view = ResolvePlanView(context, args, allowVertical: true);
            HashSet<string>? targets = names == null ? null : new HashSet<string>(names
                .SelectMany(n => context.Catalog.Parse(n, context.Catalog.Taggable, plural: true, path: "categories").Tags)
                .Select(t => t.ElementCategory), StringComparer.Ordinal);
            IReadOnlyList<Nc4Taggable> inView = context.Backend.Nc4TaggablesInView(view.Id, context.Catalog.TagTargets);
            List<Nc4Taggable> selected = ids != null ? PickById(context, ids, inView, view) : inView.Where(t => targets!.Contains(t.Target.ElementCategory)).ToList();
            // Vẽ shop A6: view đứng (mặt cắt, mặt đứng) đặt tag theo tâm phần tử trong mặt phẳng view; tag phòng chỉ có ở mặt bằng.
            VsA5Frame? frame = IsPlan(view.Kind) ? null : context.Backend.VsA5ViewFrame(view.Id);
            if (frame != null && ShopViews.IsFlat(frame))
            {
                frame = null;
            }

            int roomsSkipped = 0;
            if (frame != null)
            {
                roomsSkipped = selected.Count(t => t.Target.ElementCategory == "OST_Rooms" || t.Center == null);
                selected = selected.Where(t => t.Target.ElementCategory != "OST_Rooms" && t.Center != null).ToList();
            }

            bool onlyUntagged = Args.Bool(args, "only_untagged", true);
            List<Nc4Taggable> already = onlyUntagged ? selected.Where(t => t.IsTagged).ToList() : new List<Nc4Taggable>();
            selected = selected.Where(t => !already.Contains(t)).ToList();
            if (selected.Count > ToolLimits.MaxTags)
            {
                throw new ToolException("This would create " + DrawTools.Count(selected.Count) + " tags, more than " + DrawTools.Count(ToolLimits.MaxTags)
                    + " per call. Tag one category at a time, or pass element_ids in smaller groups. Nothing was changed.");
            }

            JsonValue body = JsonValue.NewObject().Add("view", ViewRef(view));
            var notes = new List<string>();
            if (roomsSkipped > 0)
            {
                notes.Add(DrawTools.Count(roomsSkipped) + " element(s) cannot be tagged in this view (rooms are tagged in plans).");
            }

            var picked = new HashSet<string>(selected.Select(t => t.Target.ElementCategory).Concat(targets ?? Enumerable.Empty<string>()), StringComparer.Ordinal);
            int untaggedLeft = inView.Count(t => picked.Contains(t.Target.ElementCategory) && !t.IsTagged && !selected.Contains(t)
                && (frame == null || t.Target.ElementCategory != "OST_Rooms"));
            if (untaggedLeft > 0)
            {
                body.Add("untagged_left", untaggedLeft);
            }

            if (selected.Count == 0)
            {
                notes.Add(already.Count > 0
                    ? "Every chosen element already has a tag in this view; nothing was created. Set only_untagged=false to tag them again."
                    : "No element of these categories is visible in this view; nothing was created.");
                body.Add("created", 0L);
                AddAlreadyTagged(body, already, notes);
                return body.Add("note", string.Join(" ", notes));
            }

            Dictionary<string, Nc4TagType> tagTypes = ChooseTagTypes(context, Args.Str(args, "tag_type"),
                selected.Select(t => t.Target).GroupBy(t => t.ElementCategory).Select(g => g.First()).ToList());
            bool leader = Args.Bool(args, "leader", ToolDefaults.TagLeader);
            List<XY> points = selected.Select(t => frame == null ? t.Point : new XY(t.Center!.Value.Dot(frame.Right), t.Center.Value.Z)).ToList();
            int moved = 0;
            int crowded = 0;
            if (Args.Bool(args, "avoid_overlap", false))
            {
                double scale = Math.Max(1, view.Scale ?? ToolDefaults.ElevationScale);
                IReadOnlyList<XY> spread = TagDeclutter.Arrange(points, context.Units.Mm(ToolDefaults.TagPaperWidthMm * scale),
                    context.Units.Mm(ToolDefaults.TagPaperHeightMm * scale));
                moved = spread.Where((p, i) => p.DistanceTo(points[i]) > 0).Count();
                points = spread.ToList();
                double width = context.Units.Mm(ToolDefaults.TagPaperWidthMm * scale);
                double height = context.Units.Mm(ToolDefaults.TagPaperHeightMm * scale);
                crowded = points.Where((p, i) => points.Where((q, j) => i != j && TagDeclutter.Overlap(p, q, width, height)).Any()).Count();
            }

            string breakdown = string.Join(", ", selected.GroupBy(t => t.Target.Vietnamese).Select(g => DrawTools.Count(g.Count()) + " " + g.Key));
            var intent = new WriteIntent(TagElements, selected.Count, false,
                "Gắn tag cho " + DrawTools.Count(selected.Count) + " phần tử ở view \"" + view.Name + "\": " + breakdown + ".");
            WriteOutcome<List<Nc4CreatedTag>> outcome = context.Write(intent, writer => context.Steps(selected, (t, i) => writer.Nc4CreateTag(new Nc4TagRequest
            {
                ViewId = view.Id,
                ElementId = t.Id,
                Target = t.Target,
                TypeId = tagTypes[t.Target.ElementCategory].Id,
                Leader = leader,
                Point = frame == null ? points[i] : t.Point,
                Head = frame == null ? (Vec3?)null : t.Center!.Value + (frame.Right * (points[i].X - t.Center.Value.Dot(frame.Right))) + new Vec3(0, 0, points[i].Y - t.Center.Value.Z),
            })));

            JsonValue list = JsonValue.NewArray();
            int length = 0;
            int shown = 0;
            for (int i = 0; i < selected.Count; i++)
            {
                Nc4CreatedTag tag = outcome.Value[i];
                JsonValue entry = JsonValue.NewObject()
                    .Add("id", tag.Id)
                    .Add("element_id", selected[i].Id)
                    .Add("category", selected[i].Target.Word)
                    .Add("text", tag.Text)
                    .Add("at", Args.PointJson(context, tag.Point));
                length += entry.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars / 2)
                {
                    break;
                }

                list.Append(entry);
                shown++;
            }

            body.Add("created", outcome.Value.Count)
                .Add("tag_types", JsonValue.ArrayOf(tagTypes.Values.Select(t => t.FullName).Distinct()))
                .Add("leader", leader)
                .Add("tags", list);
            if (shown < outcome.Value.Count)
            {
                notes.Add("Only the first " + DrawTools.Count(shown) + " of " + DrawTools.Count(outcome.Value.Count) + " tags are listed; all were created.");
            }

            if (moved > 0)
            {
                body.Add("moved_to_avoid_overlap", moved);
            }

            if (crowded > 0)
            {
                notes.Add(DrawTools.Count(crowded) + " tags still overlap (too crowded); the user moves them by hand.");
            }

            AddAlreadyTagged(body, already, notes);
            if (notes.Count > 0)
            {
                body.Add("note", string.Join(" ", notes));
            }

            return DrawTools.Result(TagElements, outcome.Warnings, body);
        }

        /// <summary>
        /// Id các phần tử bỏ qua vì đã có tag. Bước test N4: danh sách này từng không có trần (gắn theo nhóm trên mô hình lớn có thể
        /// trả hàng nghìn id), làm kết quả vượt <see cref="ToolLimits.MaxResultChars"/> và bị cắt giữa chừng thành JSON hỏng. Nay chỉ liệt
        /// kê trong một phần tư trần, kèm tổng số và ghi chú.
        /// </summary>
        private static void AddAlreadyTagged(JsonValue body, List<Nc4Taggable> already, List<string> notes)
        {
            JsonValue ids = JsonValue.NewArray();
            int length = 0;
            int listed = 0;
            foreach (Nc4Taggable item in already)
            {
                length += item.Id.ToString(CultureInfo.InvariantCulture).Length + 1;
                if (length > ToolLimits.MaxResultChars / 4)
                {
                    break;
                }

                ids.Append(JsonValue.From(item.Id));
                listed++;
            }

            body.Add("already_tagged", ids);
            if (listed < already.Count)
            {
                body.Add("already_tagged_count", already.Count);
                notes.Add("Only the first " + DrawTools.Count(listed) + " of " + DrawTools.Count(already.Count) + " already-tagged element ids are listed.");
            }
        }

        private static List<Nc4Taggable> PickById(ToolContext context, List<long> ids, IReadOnlyList<Nc4Taggable> inView, Nc3ViewInfo view)
        {
            var picked = new List<Nc4Taggable>();
            var problems = new List<string>();
            List<long> missing = new List<long>();
            foreach (long id in ids)
            {
                Nc4Taggable? found = inView.FirstOrDefault(t => t.Id == id);
                if (found != null)
                {
                    picked.Add(found);
                }
                else
                {
                    missing.Add(id);
                }
            }

            if (missing.Count == 0)
            {
                return picked;
            }

            IReadOnlyList<ElementInfo?> described = context.Backend.DescribeElements(missing);
            for (int i = 0; i < missing.Count && problems.Count < Schema.MaxErrors; i++)
            {
                ElementInfo? info = described[i];
                problems.Add(info == null
                    ? "element " + missing[i] + " does not exist"
                    : "element " + missing[i] + " (" + info.Category + ") is not a door, window, room, wall, column or beam visible in view \"" + view.Name
                        + "\", nor another taggable element there");
            }

            throw new ToolException("element_ids: " + string.Join("; ", problems) + ". Call list_elements (or list_rooms) to get ids of elements on this view's level. "
                + "Nothing was changed.");
        }

        private static Dictionary<string, Nc4TagType> ChooseTagTypes(ToolContext context, string? wanted, List<TagTarget> needed)
        {
            IReadOnlyList<Nc4TagType> types = context.Backend.Nc4TagTypes(context.Catalog.TagTargets);
            var chosen = new Dictionary<string, Nc4TagType>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(wanted))
            {
                TypeInfo info = context.FindType(TypeKind.Tag, wanted, "tag_type", "Call list_types with kind=tag.");
                Nc4TagType type = types.FirstOrDefault(t => t.Id == info.Id)
                    ?? throw new ToolException("tag_type: \"" + info.FullName + "\" does not tag doors, windows, rooms, walls, columns or beams (or another taggable category). "
                        + "Nothing was changed.");
                List<TagTarget> others = needed.Where(n => n.ElementCategory != type.Target.ElementCategory).ToList();
                if (others.Count > 0)
                {
                    throw new ToolException("tag_type: \"" + type.FullName + "\" tags " + type.Target.Words + " only, but " + string.Join(", ", others.Select(t => t.Words))
                        + " are also chosen. Omit tag_type to use each category's default tag, or tag one category per call. Nothing was changed.");
                }

                chosen[type.Target.ElementCategory] = type;
                return chosen;
            }

            var missing = new List<TagTarget>();
            foreach (TagTarget target in needed)
            {
                Nc4TagType? type = types.FirstOrDefault(t => t.Target.ElementCategory == target.ElementCategory && t.IsDefault)
                    ?? types.FirstOrDefault(t => t.Target.ElementCategory == target.ElementCategory);
                if (type == null)
                {
                    missing.Add(target);
                }
                else
                {
                    chosen[target.ElementCategory] = type;
                }
            }

            if (missing.Count > 0)
            {
                throw new ToolException("tag_type: the project has no tag loaded for " + string.Join(", ", missing.Select(t => t.Words)) + ". Ask the user to load one in Revit "
                    + "(Insert > Load Family > Annotations), then call again. Nothing was changed.");
            }

            return chosen;
        }

        // ------------------------------------------------------------------ chung

        private static ObjectSchema ViewArguments(ObjectSchema schema) => schema
            .Optional("view", Schema.Name("View name (list_views). Default: the active view."))
            .Optional("view_id", Schema.ElementId("Plan view id (from list_views), instead of view."));

        /// <summary>
        /// View mặt bằng theo <c>view_id</c>, <c>view</c> (tên) hoặc view đang mở; loại view khác thì lỗi kèm gợi ý. Phần tra dùng chung
        /// <see cref="ViewLookup"/> với <c>get_view_image</c> (bước khép K2); câu lỗi và luật trùng tên (ưu tiên mặt bằng sàn) là của lệnh này.
        /// </summary>
        private static Nc3ViewInfo ResolvePlanView(ToolContext context, JsonValue args, bool allowVertical = false)
        {
            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            Nc3ViewInfo? view;
            if (Args.Has(args, "view_id"))
            {
                long id = args["view_id"].AsInt64!.Value;
                view = ViewLookup.WithId(views, id)
                    ?? throw new ToolException("view_id: no view has id " + id + " (view templates are not views and cannot be annotated). Call list_views with "
                        + "kind=floor_plan. Nothing was changed.");
            }
            else if (Args.Has(args, "view"))
            {
                string name = Args.Str(args, "view")!;
                List<Nc3ViewInfo> named = ViewLookup.Named(views, name);
                if (named.Count == 0)
                {
                    throw new ToolException("view: " + ToolErrors.NotFound("view", name, views.Where(v => IsPlan(v.Kind)).Select(v => v.Name))
                        + " View templates are not views and cannot be annotated. Call list_views with kind=floor_plan. Nothing was changed.");
                }

                List<Nc3ViewInfo> plans = named.Where(v => v.Kind == Nc3ViewKind.FloorPlan).ToList();
                if (plans.Count != 1)
                {
                    plans = named.Where(v => IsPlan(v.Kind)).ToList();
                }

                if (named.Count > 1 && plans.Count != 1)
                {
                    throw new ToolException("view: several views are named \"" + name + "\": "
                        + string.Join(", ", named.Select(v => v.Id.ToString(CultureInfo.InvariantCulture) + " (" + ViewTools.KindName(v.Kind) + ")"))
                        + ". Give view_id instead. Nothing was changed.");
                }

                view = named.Count == 1 ? named[0] : plans[0];
            }
            else
            {
                view = ViewLookup.Active(views)
                    ?? throw new ToolException("No view is open in Revit. Give view or view_id (call list_views with kind=floor_plan). Nothing was changed.");
            }

            bool vertical = view.Kind == Nc3ViewKind.Section || view.Kind == Nc3ViewKind.Elevation || view.Kind == Nc3ViewKind.Detail;
            if (!IsPlan(view.Kind) && !(allowVertical && vertical))
            {
                string kind = ViewTools.KindName(view.Kind);
                string hint = view.Kind == Nc3ViewKind.ThreeD
                    ? "Give a plan view instead (list_views kind=floor_plan)."
                    : view.Kind == Nc3ViewKind.Section || view.Kind == Nc3ViewKind.Elevation || view.Kind == Nc3ViewKind.Detail
                        ? "This command works in plan views only; in sections and elevations the user can add them by hand (Annotate tab)."
                        : "Give a plan view (list_views kind=floor_plan).";
                throw new ToolException("View \"" + view.Name + "\" is a " + kind + " view, not a plan. " + hint + " Nothing was changed.");
            }

            return view;
        }

        private static bool IsPlan(Nc3ViewKind kind) =>
            kind == Nc3ViewKind.FloorPlan || kind == Nc3ViewKind.CeilingPlan || kind == Nc3ViewKind.StructuralPlan || kind == Nc3ViewKind.AreaPlan;

        private static JsonValue ViewRef(Nc3ViewInfo view) => JsonValue.NewObject()
            .Add("id", view.Id)
            .Add("name", view.Name)
            .Add("kind", ViewTools.KindName(view.Kind));

        private sealed class DimensionItem
        {
            public DimensionItem(string path)
            {
                Path = path;
            }

            public string Path { get; }

            public List<string>? Grids { get; set; }

            public List<long>? WallIds { get; set; }

            public string Measure { get; set; } = string.Empty;

            public bool AtStart { get; set; }

            public double OffsetMm { get; set; }

            public XY? Through { get; set; }

            public List<string>? Levels { get; set; }

            public List<long>? ElementIds { get; set; }
        }

        private sealed class DimensionPlan
        {
            public DimensionPlan(DimensionItem item, Nc4DimensionRequest request, List<double> expected)
            {
                Item = item;
                Request = request;
                Expected = expected;
            }

            public DimensionItem Item { get; }

            public Nc4DimensionRequest Request { get; }

            /// <summary>Các khoảng giữa hai tham chiếu liền nhau, tính từ hình học (đơn vị nội bộ).</summary>
            public List<double> Expected { get; }

            public List<string> Labels { get; set; } = new List<string>();
        }
    }
}
