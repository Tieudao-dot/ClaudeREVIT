using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N3 (09/12/2026): đọc danh sách view (<c>list_views</c>) và tạo view (<c>create_views</c>: mặt bằng, mặt cắt,
    /// 3D). Đăng ký ở <see cref="ToolGroups"/> (<c>// nc3</c>). <c>list_views</c> là lệnh đọc view dùng chung cho các đợt sau (N4
    /// chọn view để đặt kích thước / tag, N6 chọn view theo tên để lấy ảnh): giữ tên trường kết quả ổn định
    /// (<c>docs/ban-giao/nc3.md</c>, mục "list_views cho đợt sau").
    /// </summary>
    internal static partial class ViewTools
    {
        public const string ListViews = "list_views";
        public const string CreateViews = "create_views";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc3-view",
            new ToolEntry(ListViews, "Xem danh sách view", CreateListViews),
            new ToolEntry(CreateViews, "Tạo view", CreateCreateViews));

        /// <summary>Tên <c>kind</c> Claude thấy → loại view. Thứ tự này cũng là thứ tự sắp của <c>list_views</c>.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, Nc3ViewKind>> KindNames = new[]
        {
            new KeyValuePair<string, Nc3ViewKind>("floor_plan", Nc3ViewKind.FloorPlan),
            new KeyValuePair<string, Nc3ViewKind>("ceiling_plan", Nc3ViewKind.CeilingPlan),
            new KeyValuePair<string, Nc3ViewKind>("structural_plan", Nc3ViewKind.StructuralPlan),
            new KeyValuePair<string, Nc3ViewKind>("area_plan", Nc3ViewKind.AreaPlan),
            new KeyValuePair<string, Nc3ViewKind>("elevation", Nc3ViewKind.Elevation),
            new KeyValuePair<string, Nc3ViewKind>("section", Nc3ViewKind.Section),
            new KeyValuePair<string, Nc3ViewKind>("detail", Nc3ViewKind.Detail),
            new KeyValuePair<string, Nc3ViewKind>("3d", Nc3ViewKind.ThreeD),
            new KeyValuePair<string, Nc3ViewKind>("drafting", Nc3ViewKind.Drafting),
            new KeyValuePair<string, Nc3ViewKind>("legend", Nc3ViewKind.Legend),
            new KeyValuePair<string, Nc3ViewKind>("sheet", Nc3ViewKind.Sheet),
            new KeyValuePair<string, Nc3ViewKind>("schedule", Nc3ViewKind.Schedule),
            new KeyValuePair<string, Nc3ViewKind>("other", Nc3ViewKind.Other),
        };

        /// <summary>Loại view <c>create_views</c> tạo được.</summary>
        private static readonly string[] CreatableKinds = { "floor_plan", "section", "3d", "ceiling_plan", "elevation", "callout" };

        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật).</summary>
        private const int ResultReserveChars = 2000;

        public static string KindName(Nc3ViewKind kind) => KindNames.First(k => k.Value == kind).Key;

        private static ToolSpec CreateListViews()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("kind", new StringSchema("Only views of this kind. Omit to list every kind.", allowed: KindNames.Select(k => k.Key).ToArray()))
                .Optional("name_contains", new StringSchema("Only views whose name (or sheet number) contains this text (case-insensitive).", 1, ToolLimits.MaxFilterLength))
                .Optional("limit", new NumberSchema("Maximum number of views to return.", 1, ToolLimits.MaxListViews, integer: true, defaultValue: ToolLimits.DefaultListViews))
                .Optional("offset", new NumberSchema("Skip this many views first (to read the next page).", 0, int.MaxValue / 2, integer: true, defaultValue: 0));

            return new ToolSpec(
                ListViews,
                "List the project's views, sheets and schedules (not view templates): id, name, kind, level of plan views, scale (100 means "
                + "1:100), the sheets a view is placed on, sheet number and number of placed views for sheets, and which view is open. Use "
                + "it to find view ids and names before creating sheets or working in a view. Read-only.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    string? kindName = Args.Str(args, "kind");
                    Nc3ViewKind? kind = kindName != null ? ParseKind(kindName) : (Nc3ViewKind?)null;
                    string? filter = Args.Str(args, "name_contains");
                    int limit = Args.Int(args, "limit", ToolLimits.DefaultListViews);
                    int offset = Args.Int(args, "offset", 0);
                    return context =>
                    {
                        List<Nc3ViewInfo> all = context.Backend.GetNc3Views()
                            .Where(v => kind == null || v.Kind == kind.Value)
                            .Where(v => filter == null || Contains(v.Name, filter) || Contains(v.SheetNumber, filter))
                            .OrderBy(v => Order(v.Kind))
                            .ThenBy(v => v.SheetNumber ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(v => v.Id)
                            .ToList();
                        JsonValue items = JsonValue.NewArray();
                        int length = 0;
                        foreach (Nc3ViewInfo view in all.Skip(offset).Take(limit))
                        {
                            JsonValue item = ViewJson(view);
                            length += item.ToJson().Length + 1;
                            if (length > ToolLimits.MaxResultChars - ResultReserveChars)
                            {
                                break;
                            }

                            items.Append(item);
                        }

                        int shownEnd = Math.Min(all.Count, offset) + items.Count;
                        JsonValue result = JsonValue.NewObject()
                            .Add("kind", kindName ?? "all")
                            .Add("total", all.Count)
                            .Add("offset", offset)
                            .Add("returned", items.Count)
                            .Add("views", items);
                        if (all.Count > shownEnd)
                        {
                            result.Add("note", Count(all.Count - shownEnd) + " more views are not listed. Call list_views again with offset=" + Count(shownEnd)
                                + " for the next page, or narrow the list with kind or name_contains.");
                        }
                        else if (all.Count == 0)
                        {
                            result.Add("note", kindName != null || filter != null ? "No views match these filters." : "The project has no views.");
                        }
                        else if (items.Count == 0)
                        {
                            // Bước test N3: offset đã qua hết danh sách thì nói rõ, không trả mảng rỗng không lời.
                            result.Add("note", "offset=" + Count(offset) + " is past the end: there are only " + Count(all.Count)
                                + " matching views. Call list_views with a smaller offset (0 for the first page).");
                        }

                        return result;
                    };
                });
        }

        private static ToolSpec CreateCreateViews()
        {
            ObjectSchema view = new ObjectSchema("One view to create.")
                .Required("kind", new StringSchema("Kind.", allowed: CreatableKinds))
                .Optional("name", Schema.Name("View name. Must not be used by another view of the same kind. Omit to let Revit name it."))
                .Optional("view_type", Schema.Name("View type (\"Family: Type\" from list_types kind floor_plan_view, section_view or view_3d). Omit for the project default."))
                .Optional("level", Schema.Name("Plans: level. 3d: crop to it."))
                .Optional("angle", new StringSchema("3d: camera angle (iso_ne, iso_se, iso_sw, iso_nw, top, front, back, left, right). Omit for Revit's default isometric.",
                    allowed: View3DAngles.Names.ToArray()))
                .Optional("start", Schema.Point("section: line start; elevation: marker; callout: corner."))
                .Optional("end", Schema.Point("section: line end; callout: corner."))
                .Optional("depth_mm", new NumberSchema("section: how far the section looks beyond the cut line, in mm.", 0, ToolLimits.MaxSectionDepthMm,
                    defaultValue: ToolDefaults.SectionDepthMm, exclusiveMinimum: true))
                .Optional("bottom_level", Schema.Name("section: bottom of the cut at this level. Omit to start below the lowest level."))
                .Optional("top_level", Schema.Name("section: top of the cut at this level. Omit (and omit height_mm) to end above the highest level."))
                .Optional("height_mm", Schema.PositiveLength("section: height of the cut above its bottom, in mm. Do not combine with top_level.", ToolLimits.MaxHeightMm))
                .Optional("facing", new StringSchema("elevation: view direction.", allowed: FacingNames))
                .Optional("view", Schema.Name("callout: parent view."))
                .Optional("scale", new NumberSchema("100 = 1:100.", 1, ToolLimits.MaxViewScale, integer: true))
                .Optional("template", Schema.Name("View template."));
            ObjectSchema schema = new ObjectSchema()
                .Required("views", new ArraySchema("Views to create.", view, 1, ToolLimits.MaxViews));

            return new ToolSpec(
                CreateViews,
                "Create views, one undo step. A section cuts from start to end and looks to the left of that line "
                + "(swap to look the other way); by default it spans " + Mm(ToolDefaults.SectionMarginMm) + " mm beyond the lowest and highest levels. "
                + "Tell the user the names (views are not opened). Returns ids and sizes in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<ViewItem> items = args["views"].Items.Select((item, i) => ParseItem(item, i)).ToList();
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (ViewItem item in items.Where(v => v.Name != null))
                    {
                        CheckNewName(item.Name!, item.Path + ".name", seen, item.Kind);
                    }

                    return context => Create(context, items);
                });
        }

        private static JsonValue Create(ToolContext context, List<ViewItem> items)
        {
            IReadOnlyList<Nc3ViewInfo> existing = context.Backend.GetNc3Views();
            var plans = new List<ViewPlanItem>();
            foreach (ViewItem item in items)
            {
                if (item.Name != null && existing.Any(v => v.Kind == item.Kind && string.Equals(v.Name, item.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ToolException(item.Path + ".name: a " + Words(item.Kind) + " named \"" + item.Name + "\" already exists. Choose another name "
                        + "(call list_views kind=" + KindName(item.Kind) + " to see the names in use). Nothing was changed.");
                }

                plans.Add(Resolve(context, item, existing));
            }

            var intent = new WriteIntent(CreateViews, plans.Count, false, "Tạo " + Count(plans.Count) + " view: " + Breakdown(items) + ".");
            WriteOutcome<List<Nc3CreatedView>> outcome = context.Write(intent, writer =>
            {
                var created = new List<Nc3CreatedView>();
                context.Progress.Begin(plans.Count);
                int viewIndex = 0;
                foreach (ViewPlanItem plan in plans)
                {
                    context.Progress.Checkpoint(viewIndex++);
                    switch (plan.Item.Kind)
                    {
                        case Nc3ViewKind.FloorPlan:
                            created.Add(writer.CreateNc3FloorPlan(plan.Type.Id, plan.Level!.Id, plan.Item.Name));
                            break;
                        case Nc3ViewKind.Section:
                            created.Add(writer.CreateNc3Section(plan.Section!));
                            break;
                        case Nc3ViewKind.CeilingPlan:
                        case Nc3ViewKind.Elevation:
                        case Nc3ViewKind.Detail:
                            created.Add(CreateOther(writer, plan));
                            break;
                        default:
                        {
                            Nc3CreatedView made = writer.CreateNc3View3D(plan.View3D!);
                            if (plan.Orientation != null)
                            {
                                // Đợt LV1 (luồng L3): góc nhìn đặt sẵn, cùng bước ghi (một Ctrl+Z).
                                writer.SetLv1L3View3D(new Lv1L3ViewSetup { ViewId = made.Id, Orientation = plan.Orientation });
                            }

                            created.Add(made);
                            break;
                        }
                    }

                    ApplySettings(writer, plan, created[created.Count - 1]);
                }

                return created;
            });

            JsonValue list = JsonValue.NewArray();
            for (int i = 0; i < outcome.Value.Count; i++)
            {
                list.Append(CreatedJson(context, outcome.Value[i], plans[i]));
            }

            return DrawTools.Result(CreateViews, outcome.Warnings, JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("views", list)
                .Add("note", "The new views are not opened in Revit. Tell the user their names; they are listed in the Project Browser."));
        }

        private static ViewPlanItem Resolve(ToolContext context, ViewItem item, IReadOnlyList<Nc3ViewInfo> existing)
        {
            VsA5Template? template = item.Template == null ? null : FindCreateTemplate(context, item);
            ViewPlanItem plan = ResolveKind(context, item, existing);
            if (template != null)
            {
                ShopViewTools.CheckTemplateFits(template, item.Kind, item.Name ?? KindName(item.Kind), item.Path + ".template");
            }

            plan.Template = template;
            return plan;
        }

        private static ViewPlanItem ResolveKind(ToolContext context, ViewItem item, IReadOnlyList<Nc3ViewInfo> existing)
        {
            switch (item.Kind)
            {
                case Nc3ViewKind.CeilingPlan:
                case Nc3ViewKind.Elevation:
                case Nc3ViewKind.Detail:
                    return ResolveOther(context, item, existing);

                case Nc3ViewKind.FloorPlan:
                {
                    TypeInfo type = context.FindType(TypeKind.FloorPlanView, item.ViewType, item.Path + ".view_type", "Use list_types kind=floor_plan_view.");
                    LevelInfo level = context.FindLevel(item.Level!, item.Path + ".level");
                    List<string> plansOfLevel = existing.Where(v => v.Kind == Nc3ViewKind.FloorPlan && v.LevelId == level.Id).Select(v => v.Name).ToList();
                    return new ViewPlanItem(item, type) { Level = level, ExistingPlans = plansOfLevel };
                }

                case Nc3ViewKind.Section:
                {
                    TypeInfo type = context.FindType(TypeKind.SectionView, item.ViewType, item.Path + ".view_type", "Use list_types kind=section_view.");
                    IReadOnlyList<LevelInfo> levels = context.Levels;
                    if (levels.Count == 0)
                    {
                        throw new ToolException(item.Path + ": the model has no levels, so the height of the section cannot be set. Create a level first. Nothing was changed.");
                    }

                    double margin = context.Units.Mm(ToolDefaults.SectionMarginMm);
                    LevelInfo bottomLevel = item.BottomLevel != null ? context.FindLevel(item.BottomLevel, item.Path + ".bottom_level") : levels.First();
                    var bottom = new Nc3Height(bottomLevel.Id, item.BottomLevel != null ? 0 : -margin);
                    Nc3Height top;
                    if (item.TopLevel != null)
                    {
                        top = new Nc3Height(context.FindLevel(item.TopLevel, item.Path + ".top_level").Id, 0);
                    }
                    else if (item.HeightMm.HasValue)
                    {
                        top = new Nc3Height(bottom.LevelId, bottom.Offset + context.Units.Mm(item.HeightMm.Value));
                    }
                    else
                    {
                        top = new Nc3Height(levels.Last().Id, margin);
                    }

                    double bottomZ = Elevation(context, bottom);
                    double topZ = Elevation(context, top);
                    if (topZ - bottomZ < context.Units.Mm(ToolLimits.MinSegmentMm))
                    {
                        throw new ToolException(item.Path + ": the top of the section (" + Text(context.Mm(topZ)) + " mm) must be above its bottom ("
                            + Text(context.Mm(bottomZ)) + " mm). Choose a higher top_level or a lower bottom_level. Nothing was changed.");
                    }

                    var request = new Nc3SectionRequest
                    {
                        ViewTypeId = type.Id,
                        Name = item.Name,
                        Start = DrawTools.ToInternal(context, item.Start!.Value),
                        End = DrawTools.ToInternal(context, item.End!.Value),
                        Depth = context.Units.Mm(item.DepthMm),
                        Bottom = bottom,
                        Top = top,
                    };
                    return new ViewPlanItem(item, type) { Section = request, BottomElevation = bottomZ, TopElevation = topZ };
                }

                default:
                {
                    TypeInfo type = context.FindType(TypeKind.View3D, item.ViewType, item.Path + ".view_type", "Use list_types kind=view_3d.");
                    var request = new Nc3View3DRequest { ViewTypeId = type.Id, Name = item.Name, BoxMargin = context.Units.Mm(ToolDefaults.SectionMarginMm) };
                    LevelInfo? level = null;
                    if (item.Level != null)
                    {
                        level = context.FindLevel(item.Level, item.Path + ".level");
                        LevelInfo? above = context.LevelAbove(level);
                        request.BoxBottom = new Nc3Height(level.Id, 0);
                        request.BoxTop = above != null ? new Nc3Height(above.Id, 0) : new Nc3Height(level.Id, context.Units.Mm(ToolDefaults.WallHeightMm));
                    }

                    View3DOrientation? orientation = item.Angle.HasValue
                        ? View3DAngles.FromAngle(item.Angle.Value, View3DTools.ModelBox(context, item.Path + ".angle"))
                        : null;
                    return new ViewPlanItem(item, type) { View3D = request, Level = level, Orientation = orientation };
                }
            }
        }

        private static JsonValue CreatedJson(ToolContext context, Nc3CreatedView created, ViewPlanItem plan)
        {
            JsonValue item = JsonValue.NewObject()
                .Add("id", created.Id)
                .Add("name", created.Name)
                .Add("kind", KindName(created.Kind))
                .Add("view_type", plan.TypeName ?? plan.Type.FullName);
            if (created.LevelName != null)
            {
                item.Add("level", created.LevelName);
            }

            if (created.Scale.HasValue)
            {
                item.Add("scale", created.Scale.Value);
            }

            if (plan.Section != null)
            {
                XY start = plan.Section.Start;
                XY end = plan.Section.End;
                double length = start.DistanceTo(end);
                item.Add("start", Args.PointJson(context, start))
                    .Add("end", Args.PointJson(context, end))
                    .Add("looking_toward", JsonValue.NewObject()
                        .Add("x", JsonValue.From(UnitConverterExtensions.Round(-(end.Y - start.Y) / length, 3)))
                        .Add("y", JsonValue.From(UnitConverterExtensions.Round((end.X - start.X) / length, 3))))
                    .Add("bottom_elevation_mm", context.MmJson(plan.BottomElevation))
                    .Add("top_elevation_mm", context.MmJson(plan.TopElevation));
                if (created.Width.HasValue)
                {
                    item.Add("width_mm", context.MmJson(created.Width.Value));
                }

                if (created.Height.HasValue)
                {
                    item.Add("height_mm", context.MmJson(created.Height.Value));
                }

                if (created.Depth.HasValue)
                {
                    item.Add("depth_mm", context.MmJson(created.Depth.Value));
                }
            }

            if (plan.View3D != null)
            {
                if (plan.Item.Angle.HasValue)
                {
                    item.Add("angle", View3DAngles.NameOf(plan.Item.Angle.Value));
                }

                item.Add("section_box", created.SectionBox);
                if (plan.Level != null)
                {
                    item.Add("section_box_level", plan.Level.Name);
                    if (!created.SectionBox)
                    {
                        item.Add("note", "The model has no walls, floors or other model elements yet, so no section box was set; the 3D view shows the whole model.");
                    }
                }
            }

            if (plan.ExistingPlans != null && plan.ExistingPlans.Count > 0)
            {
                item.Add("note", "Level " + plan.Level!.Name + " already had floor plan(s): " + string.Join(", ", plan.ExistingPlans.Select(n => "\"" + n + "\"")) + ".");
            }

            return item;
        }

        private static ViewItem ParseItem(JsonValue item, int index)
        {
            string path = Args.Path("views", index);
            string kindName = Args.Str(item, "kind")!;
            Nc3ViewKind kind = kindName == "callout" ? Nc3ViewKind.Detail : ParseKind(kindName);
            var parsed = new ViewItem(path, kind)
            {
                Name = Args.Str(item, "name"),
                ViewType = Args.Str(item, "view_type"),
                Level = Args.Str(item, "level"),
                BottomLevel = Args.Str(item, "bottom_level"),
                TopLevel = Args.Str(item, "top_level"),
                HeightMm = Args.OptNum(item, "height_mm"),
                DepthMm = Args.Num(item, "depth_mm", ToolDefaults.SectionDepthMm),
                Start = Args.Has(item, "start") ? Args.PointMm(item["start"]) : (XY?)null,
                End = Args.Has(item, "end") ? Args.PointMm(item["end"]) : (XY?)null,
                Angle = Args.Has(item, "angle") ? View3DAngles.Parse(Args.Str(item, "angle")!) : (View3DAngle?)null,
                Scale = Args.Has(item, "scale") ? Args.Int(item, "scale", 0) : (int?)null,
                Template = Args.Str(item, "template"),
                Facing = Args.Str(item, "facing"),
                Parent = Args.Str(item, "view"),
            };

            if (parsed.Scale.HasValue && parsed.Template != null)
            {
                throw new ToolException("Invalid arguments: " + path + ": give scale or template, not both (the template may lock the scale). Nothing was changed.");
            }

            string[] sectionOnly = { "start", "end", "depth_mm", "bottom_level", "top_level", "height_mm" };
            string[] heightOnly = { "depth_mm", "bottom_level", "top_level", "height_mm" };
            if (kind != Nc3ViewKind.Elevation)
            {
                NotAllowed(item, path, kindName, new[] { "facing" });
            }

            if (kind != Nc3ViewKind.Detail)
            {
                NotAllowed(item, path, kindName, new[] { "view" });
            }

            switch (kind)
            {
                case Nc3ViewKind.CeilingPlan:
                    NotAllowed(item, path, kindName, sectionOnly.Concat(new[] { "angle" }));
                    Require(parsed.Level != null, path, "level: is required for a ceiling_plan (exact level name from list_levels)");
                    break;
                case Nc3ViewKind.Elevation:
                    NotAllowed(item, path, kindName, heightOnly.Concat(new[] { "end", "level", "angle" }));
                    Require(parsed.Start.HasValue && parsed.Facing != null, path, "elevation needs start (marker point) and facing");
                    break;
                case Nc3ViewKind.Detail:
                    NotAllowed(item, path, kindName, heightOnly.Concat(new[] { "level", "angle" }));
                    Require(parsed.Parent != null && parsed.Start.HasValue && parsed.End.HasValue, path, "callout needs view (parent), start and end (opposite corners)");
                    break;

                case Nc3ViewKind.FloorPlan:
                    NotAllowed(item, path, kindName, sectionOnly.Concat(new[] { "angle" }));
                    if (parsed.Level == null)
                    {
                        throw new ToolException("Invalid arguments: " + path + ".level: is required for a floor_plan (exact level name from list_levels). Nothing was changed.");
                    }

                    break;
                case Nc3ViewKind.Section:
                    NotAllowed(item, path, kindName, new[] { "level", "angle" });
                    if (!parsed.Start.HasValue || !parsed.End.HasValue)
                    {
                        throw new ToolException("Invalid arguments: " + path + ": a section needs start and end (the cut line in mm). Nothing was changed.");
                    }

                    Args.NotBoth(item, "top_level", "height_mm");
                    if (parsed.Start.Value.DistanceTo(parsed.End.Value) < ToolLimits.MinSegmentMm)
                    {
                        throw new ToolException("Invalid arguments: " + path + ": the cut line is shorter than " + Text(ToolLimits.MinSegmentMm)
                            + " mm; start and end must be different points. Nothing was changed.");
                    }

                    break;
                default:
                    NotAllowed(item, path, kindName, sectionOnly);
                    break;
            }

            return parsed;
        }

        private static void NotAllowed(JsonValue item, string path, string kindName, IEnumerable<string> keys)
        {
            foreach (string key in keys)
            {
                if (Args.Has(item, key))
                {
                    throw new ToolException("Invalid arguments: " + path + "." + key + ": is not used for kind \"" + kindName + "\"; remove it. Nothing was changed.");
                }
            }
        }

        public static Nc3ViewKind ParseKind(string name)
        {
            foreach (KeyValuePair<string, Nc3ViewKind> pair in KindNames)
            {
                if (pair.Key == name)
                {
                    return pair.Value;
                }
            }

            throw new ToolException("Unknown view kind \"" + name + "\". Use one of: " + string.Join(", ", KindNames.Select(k => k.Key)) + ".");
        }

        /// <summary>Một view ra JSON (khoá ổn định: đợt N4, N6 đọc các khoá này).</summary>
        public static JsonValue ViewJson(Nc3ViewInfo view)
        {
            JsonValue item = JsonValue.NewObject()
                .Add("id", view.Id)
                .Add("name", view.Name)
                .Add("kind", KindName(view.Kind));
            if (view.Kind == Nc3ViewKind.Sheet)
            {
                item.Add("number", view.SheetNumber ?? string.Empty);
                if (view.PlacedViewCount.HasValue)
                {
                    item.Add("views_on_sheet", view.PlacedViewCount.Value);
                }
            }

            if (view.LevelName != null)
            {
                item.Add("level", view.LevelName);
            }

            if (view.Scale.HasValue)
            {
                item.Add("scale", view.Scale.Value);
            }

            if (view.OnSheets.Count > 0)
            {
                JsonValue sheets = JsonValue.NewArray();
                foreach (Nc3SheetRef sheet in view.OnSheets)
                {
                    sheets.Append(JsonValue.NewObject().Add("id", sheet.Id).Add("number", sheet.Number).Add("name", sheet.Name));
                }

                item.Add("on_sheets", sheets);
            }

            if (view.IsActive)
            {
                item.Add("active", true);
            }

            return item;
        }

        /// <summary>Tên mới hợp lệ với Revit và không trùng trong cùng lần gọi (cùng loại view).</summary>
        private static void CheckNewName(string name, string path, HashSet<string> seen, Nc3ViewKind kind)
        {
            string? problem = GridLabels.CheckName(name);
            if (problem != null)
            {
                throw new ToolException("Invalid arguments: " + path + " " + problem + ". Nothing was changed.");
            }

            if (!seen.Add(KindName(kind) + "\n" + name))
            {
                throw new ToolException("Invalid arguments: " + path + ": the " + Words(kind) + " name \"" + name + "\" is used twice in this call. Nothing was changed.");
            }
        }

        /// <summary>"2 mặt bằng, 1 mặt cắt, 1 view 3D" cho hộp xác nhận.</summary>
        private static string Breakdown(IEnumerable<ViewItem> items)
        {
            var parts = new List<string>();
            int plans = items.Count(i => i.Kind == Nc3ViewKind.FloorPlan);
            int sections = items.Count(i => i.Kind == Nc3ViewKind.Section);
            int views3D = items.Count(i => i.Kind == Nc3ViewKind.ThreeD);
            int ceilings = items.Count(i => i.Kind == Nc3ViewKind.CeilingPlan);
            int elevations = items.Count(i => i.Kind == Nc3ViewKind.Elevation);
            int callouts = items.Count(i => i.Kind == Nc3ViewKind.Detail);
            if (plans > 0)
            {
                parts.Add(Count(plans) + " mặt bằng");
            }

            if (sections > 0)
            {
                parts.Add(Count(sections) + " mặt cắt");
            }

            if (views3D > 0)
            {
                parts.Add(Count(views3D) + " view 3D");
            }

            if (ceilings > 0)
            {
                parts.Add(Count(ceilings) + " mặt bằng trần");
            }

            if (elevations > 0)
            {
                parts.Add(Count(elevations) + " mặt đứng");
            }

            if (callouts > 0)
            {
                parts.Add(Count(callouts) + " chi tiết phóng to");
            }

            return string.Join(", ", parts);
        }

        private static string Words(Nc3ViewKind kind)
        {
            switch (kind)
            {
                case Nc3ViewKind.FloorPlan: return "floor plan";
                case Nc3ViewKind.Section: return "section";
                case Nc3ViewKind.CeilingPlan: return "ceiling plan";
                case Nc3ViewKind.Elevation: return "elevation";
                case Nc3ViewKind.Detail: return "callout";
                case Nc3ViewKind.ThreeD: return "3D view";
                case Nc3ViewKind.Schedule: return "schedule";
                default: return "view";
            }
        }

        /// <summary>Cao độ (đơn vị nội bộ, cùng thước đo với list_levels) của một <see cref="Nc3Height"/>.</summary>
        private static double Elevation(ToolContext context, Nc3Height height) => context.Levels.First(l => l.Id == height.LevelId).ProjectElevation + height.Offset;

        private static int Order(Nc3ViewKind kind)
        {
            for (int i = 0; i < KindNames.Count; i++)
            {
                if (KindNames[i].Value == kind)
                {
                    return i;
                }
            }

            return KindNames.Count;
        }

        public static bool Contains(string? text, string filter) => text != null && text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        public static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

        private static string Text(double value) => ToolContext.Text(value);

        private static string Mm(double mm) => ToolContext.Text(mm);

        private sealed class ViewItem
        {
            public ViewItem(string path, Nc3ViewKind kind)
            {
                Path = path;
                Kind = kind;
            }

            public string Path { get; }

            public Nc3ViewKind Kind { get; }

            public string? Name { get; set; }

            public string? ViewType { get; set; }

            public string? Level { get; set; }

            public string? BottomLevel { get; set; }

            public string? TopLevel { get; set; }

            public double? HeightMm { get; set; }

            public double DepthMm { get; set; }

            public XY? Start { get; set; }

            public XY? End { get; set; }

            public View3DAngle? Angle { get; set; }

            public int? Scale { get; set; }

            public string? Template { get; set; }

            public string? Facing { get; set; }

            public string? Parent { get; set; }
        }

        private sealed class ViewPlanItem
        {
            public ViewPlanItem(ViewItem item, TypeInfo type)
            {
                Item = item;
                Type = type;
            }

            public ViewItem Item { get; }

            public TypeInfo Type { get; }

            public LevelInfo? Level { get; set; }

            public List<string>? ExistingPlans { get; set; }

            public Nc3SectionRequest? Section { get; set; }

            public Nc3View3DRequest? View3D { get; set; }

            public View3DOrientation? Orientation { get; set; }

            public double BottomElevation { get; set; }

            public double TopElevation { get; set; }

            public VsA5Template? Template { get; set; }

            /// <summary>Loại view tra theo nhóm A5 (không qua <c>list_types</c>).</summary>
            public string? TypeName { get; set; }

            public long? PlanViewId { get; set; }

            public XY Marker { get; set; }

            public Vec3 First { get; set; }

            public Vec3 Second { get; set; }
        }
    }
}
