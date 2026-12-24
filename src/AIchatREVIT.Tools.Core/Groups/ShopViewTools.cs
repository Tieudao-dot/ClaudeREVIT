using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A5: cài đặt view (tỷ lệ, mức chi tiết, kiểu hiển thị, mẫu, vùng cắt, tên), mẫu view (liệt kê, tạo từ view, áp, sửa
    /// mục chính; không xoá) và ẩn hiện / ghi đè nét trong view. Mọi lệnh ghi một bước Ctrl+Z qua <see cref="ToolContext.Write{T}"/>.
    /// </summary>
    internal static class ShopViewTools
    {
        public const string SetViewSettings = "set_view_settings";
        public const string ManageViewTemplates = "manage_view_templates";
        public const string SetViewVisibility = "set_view_visibility";

        private const string NoTemplate = "none";

        private static readonly string[] DetailNames = { "coarse", "medium", "fine" };
        private static readonly string[] Actions = { "list", "create", "apply", "update" };

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a5-view",
            new ToolEntry(SetViewSettings, "Cài đặt view", Settings),
            new ToolEntry(ManageViewTemplates, "Mẫu view", Templates),
            new ToolEntry(SetViewVisibility, "Ẩn hiện trong view", Visibility));

        private static readonly Nc3ViewKind[] Settable = ShopViews.Graphical.Concat(new[] { Nc3ViewKind.Sheet }).ToArray();

        // ------------------------------------------------------------------ set_view_settings

        private static ObjectSchema Appearance(ObjectSchema schema) => schema
            .Optional("scale", new NumberSchema("100 means 1:100.", 1, ToolLimits.MaxViewScale, integer: true))
            .Optional("detail_level", new StringSchema("Detail level.", allowed: DetailNames))
            .Optional("style", new StringSchema("Display style.", allowed: Lv1L3Categories.StyleNames.ToArray()));

        private static ToolSpec Settings()
        {
            ObjectSchema crop = new ObjectSchema("Crop region: element_ids, or min+max corners (" + ShopViews.PointHelp + ")")
                .Optional("element_ids", new ArraySchema("Crop around these elements.", Schema.ElementId("Id."), 1, ToolLimits.MaxVisibilityElements))
                .Optional("min", Schema.Point("Lower corner."))
                .Optional("max", Schema.Point("Upper corner."))
                .Optional("margin_mm", new NumberSchema("Extra room around the elements.", 0, ToolLimits.MaxCoordinateMm, defaultValue: ToolDefaults.CropMarginMm));
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema())
                .Optional("view_ids", new ArraySchema("Several views, instead of view.", Schema.ElementId("View id."), 1, ToolLimits.MaxViewSettings));
            Appearance(schema)
                .Optional("name", Schema.Name("New name (one view only)."))
                .Optional("template", Schema.Name("View template to apply, or \"none\" to remove it. Not with scale, detail_level, style or crop."))
                .Optional("crop", crop)
                .Optional("crop_on", new BooleanSchema("false: switch cropping off."))
                .Optional("crop_visible", new BooleanSchema("Show the crop frame."));

            return new ToolSpec(
                SetViewSettings,
                "Change view settings (one undo step): scale, detail level, display style, name, view template, crop region. A setting locked by the view's template is refused. "
                + "Returns the changed views.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => SettingsRun(context, args));
        }

        private static JsonValue SettingsRun(ToolContext context, JsonValue args)
        {
            Args.NotBoth(args, "view", "view_ids");
            Args.NotBoth(args, "view_id", "view_ids");
            Args.NotBoth(args, "view", "view_id");
            int? scale = Args.Has(args, "scale") ? Args.Int(args, "scale", 0) : (int?)null;
            VsA5Detail? detail = ParseDetail(args);
            Lv1L3Style? style = Args.Has(args, "style") ? Lv1L3Categories.ParseStyle(Args.Str(args, "style")!) : (Lv1L3Style?)null;
            string? name = Args.Str(args, "name");
            string? template = Args.Str(args, "template");
            bool crop = Args.Has(args, "crop") || Args.Has(args, "crop_on") || Args.Has(args, "crop_visible");
            if (scale == null && detail == null && style == null && name == null && template == null && !crop)
            {
                throw new ToolException("Invalid arguments: give at least one of scale, detail_level, style, name, template, crop, crop_on, crop_visible. Nothing was changed.");
            }

            if (template != null && (scale != null || detail != null || style != null || crop))
            {
                throw new ToolException("Invalid arguments: template cannot be combined with scale, detail_level, style or crop (the template may lock them). "
                    + "Call set_view_settings twice. Nothing was changed.");
            }

            IReadOnlyList<Nc3ViewInfo> all = context.Backend.GetNc3Views();
            List<Nc3ViewInfo> views = Args.Has(args, "view_ids")
                ? args["view_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().Select(id => ViewLookup.WithId(all, id)
                    ?? throw new ToolException("view_ids: no view has id " + id.ToString(CultureInfo.InvariantCulture) + ". Call list_views. Nothing was changed.")).ToList()
                : new List<Nc3ViewInfo> { ShopViews.Resolve(context, args, Settable) };
            foreach (Nc3ViewInfo view in views)
            {
                ShopViews.Check(view, "view_ids", Settable);
            }

            if (name != null)
            {
                if (views.Count != 1)
                {
                    throw new ToolException("Invalid arguments: name renames one view; give a single view. Nothing was changed.");
                }

                string? problem = GridLabels.CheckName(name);
                if (problem != null)
                {
                    throw new ToolException("Invalid arguments: name " + problem + ". Nothing was changed.");
                }

                // Tên tờ (sheet) được trùng nhau trong Revit; tên view cùng loại thì không.
                if (views[0].Kind != Nc3ViewKind.Sheet && all.Any(v => v.Id != views[0].Id && v.Kind == views[0].Kind && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ToolException("name: another " + ViewTools.KindName(views[0].Kind) + " view is already named \"" + name + "\". Choose another. Nothing was changed.");
                }
            }

            bool clear = string.Equals(template, NoTemplate, StringComparison.OrdinalIgnoreCase);
            VsA5Template? chosen = template != null && !clear ? FindTemplate(context, template) : null;
            var changes = new List<VsA5ViewChange>();
            foreach (Nc3ViewInfo view in views)
            {
                VsA5Frame frame = context.Backend.VsA5ViewFrame(view.Id);
                if (view.Kind == Nc3ViewKind.Sheet && (scale != null || detail != null || style != null || crop || template != null))
                {
                    throw new ToolException("View \"" + view.Name + "\" is a sheet; only its name can be changed here. Nothing was changed.");
                }

                if (chosen != null)
                {
                    CheckTemplateFits(chosen, view.Kind, view.Name);
                }

                if (scale != null)
                {
                    ShopViews.CheckUnlocked(frame, view.Name, VsA5Locked.Scale, "scale");
                }

                if (detail != null)
                {
                    ShopViews.CheckUnlocked(frame, view.Name, VsA5Locked.DetailLevel, "detail level");
                }

                if (style != null)
                {
                    ShopViews.CheckUnlocked(frame, view.Name, VsA5Locked.Style, "display style");
                }

                var change = new VsA5ViewChange
                {
                    ViewId = view.Id,
                    Name = name,
                    Scale = scale,
                    Detail = detail,
                    Style = style,
                    TemplateId = chosen?.Id,
                    ClearTemplate = clear,
                    CropOn = Args.Has(args, "crop_on") ? Args.Bool(args, "crop_on", true) : (bool?)null,
                    CropVisible = Args.Has(args, "crop_visible") ? Args.Bool(args, "crop_visible", true) : (bool?)null,
                };
                if (crop)
                {
                    if (view.Kind == Nc3ViewKind.ThreeD || view.Kind == Nc3ViewKind.Legend || view.Kind == Nc3ViewKind.Drafting)
                    {
                        throw new ToolException("View \"" + view.Name + "\" (" + ViewTools.KindName(view.Kind) + ") has no crop region here"
                            + (view.Kind == Nc3ViewKind.ThreeD ? "; use set_view_3d section_box" : string.Empty) + ". Nothing was changed.");
                    }

                    ShopViews.CheckUnlocked(frame, view.Name, VsA5Locked.Crop, "crop region");
                    if (Args.Has(args, "crop"))
                    {
                        ApplyCrop(context, args["crop"], frame, change);
                    }
                }

                changes.Add(change);
            }

            var intent = new WriteIntent(SetViewSettings, views.Count, false, "Đổi cài đặt " + DrawTools.Count(views.Count) + " view: "
                + string.Join(", ", views.Take(5).Select(v => "\"" + v.Name + "\"")) + (views.Count > 5 ? "…" : string.Empty) + ".",
                elementIds: views.Select(v => v.Id).ToList());
            WriteOutcome<int> outcome = context.Write(intent, writer => context.Steps(changes, change =>
            {
                writer.VsA5SetView(change);
                return 1;
            }).Count);

            JsonValue list = JsonValue.NewArray();
            foreach (Nc3ViewInfo view in views)
            {
                list.Append(ShopViews.ViewRef(view));
            }

            JsonValue body = JsonValue.NewObject().Add("changed", outcome.Value).Add("views", list);
            if (scale != null)
            {
                body.Add("scale", scale.Value);
            }

            if (detail != null)
            {
                body.Add("detail_level", DetailNames[(int)detail.Value]);
            }

            if (style != null)
            {
                body.Add("style", Lv1L3Categories.NameOf(style.Value));
            }

            if (template != null)
            {
                body.Add("template", clear ? NoTemplate : chosen!.Name);
            }

            if (name != null)
            {
                body.Add("name", name);
            }

            return DrawTools.Result(SetViewSettings, outcome.Warnings, body);
        }

        private static void ApplyCrop(ToolContext context, JsonValue crop, VsA5Frame frame, VsA5ViewChange change)
        {
            bool ids = Args.Has(crop, "element_ids");
            bool corners = Args.Has(crop, "min") || Args.Has(crop, "max");
            if (ids == corners || (corners && !(Args.Has(crop, "min") && Args.Has(crop, "max"))))
            {
                throw new ToolException("Invalid arguments: crop needs either element_ids, or both min and max. Nothing was changed.");
            }

            if (ids)
            {
                List<long> list = crop["element_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().ToList();
                IReadOnlyList<VsA5Extent?> extents = context.Backend.VsA5Extents(list);
                var points = new List<Vec3>();
                for (int i = 0; i < list.Count; i++)
                {
                    VsA5Extent extent = extents[i]
                        ?? throw new ToolException("crop.element_ids: element " + list[i].ToString(CultureInfo.InvariantCulture) + " does not exist or has no geometry. Nothing was changed.");
                    points.Add(extent.Min);
                    points.Add(extent.Max);
                }

                double margin = context.Units.Mm(Args.Num(crop, "margin_mm", ToolDefaults.CropMarginMm));
                bool flat = ShopViews.IsFlat(frame);
                double uMin = points.Min(p => flat ? p.X : p.Dot(frame.Right)) - margin;
                double uMax = points.Max(p => flat ? p.X : p.Dot(frame.Right)) + margin;
                double vMin = points.Min(p => flat ? p.Y : p.Z) - margin;
                double vMax = points.Max(p => flat ? p.Y : p.Z) + margin;
                change.CropFirst = FromUv(context, frame, uMin, vMin);
                change.CropSecond = FromUv(context, frame, uMax, vMax);
                return;
            }

            XY min = Args.PointMm(crop["min"]);
            XY max = Args.PointMm(crop["max"]);
            if (max.X - min.X < ToolLimits.MinSegmentMm || max.Y - min.Y < ToolLimits.MinSegmentMm)
            {
                throw new ToolException("Invalid arguments: crop.max must be above and to the right of crop.min. Nothing was changed.");
            }

            change.CropFirst = ShopViews.ToModel(context, frame, min);
            change.CropSecond = ShopViews.ToModel(context, frame, max);
        }

        private static Vec3 FromUv(ToolContext context, VsA5Frame frame, double u, double v)
        {
            if (ShopViews.IsFlat(frame))
            {
                return new Vec3(u, v, frame.PlanZ);
            }

            return (frame.Right * u) + (frame.Direction * frame.Origin.Dot(frame.Direction)) + new Vec3(0, 0, v);
        }

        private static VsA5Detail? ParseDetail(JsonValue args)
        {
            string? text = Args.Str(args, "detail_level");
            return text == null ? (VsA5Detail?)null : (VsA5Detail)Array.IndexOf(DetailNames, text);
        }

        private static VsA5Template FindTemplate(ToolContext context, string name)
        {
            IReadOnlyList<VsA5Template> templates = context.Backend.VsA5Templates();
            List<VsA5Template> named = templates.Where(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (named.Count == 1)
            {
                return named[0];
            }

            throw new ToolException("template: " + (named.Count > 1
                ? "several view templates are named \"" + name + "\""
                : ToolErrors.NotFound("view template", name, templates.Select(t => t.Name))) + " Call manage_view_templates action=list. Nothing was changed.");
        }

        /// <summary>Mẫu chỉ áp cho loại view cùng nhóm (mặt bằng; trần; cắt / đứng / chi tiết; 3D).</summary>
        internal static void CheckTemplateFits(VsA5Template template, Nc3ViewKind kind, string viewName, string path = "template")
        {
            if (Group3(template.Kind) != Group3(kind))
            {
                throw new ToolException(path + ": \"" + template.Name + "\" is a " + ViewTools.KindName(template.Kind) + " template and cannot be applied to \""
                    + viewName + "\" (" + ViewTools.KindName(kind) + "). Choose a matching template (manage_view_templates action=list). Nothing was changed.");
            }
        }

        private static int Group3(Nc3ViewKind kind)
        {
            switch (kind)
            {
                case Nc3ViewKind.FloorPlan:
                case Nc3ViewKind.StructuralPlan:
                case Nc3ViewKind.AreaPlan:
                    return 0;
                case Nc3ViewKind.CeilingPlan:
                    return 1;
                case Nc3ViewKind.Section:
                case Nc3ViewKind.Elevation:
                case Nc3ViewKind.Detail:
                    return 2;
                default:
                    return 3 + (int)kind;
            }
        }

        // ------------------------------------------------------------------ manage_view_templates

        private static ToolSpec Templates()
        {
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema()
                .Required("action", new StringSchema("list; create (from a view); apply (to views); update (main settings).", allowed: Actions))
                .Optional("template", Schema.Name("apply, update: template name."))
                .Optional("name", Schema.Name("create: name of the new template."))
                .Optional("view_ids", new ArraySchema("apply: views.", Schema.ElementId("View id."), 1, ToolLimits.MaxViewSettings)));
            Appearance(schema);

            return new ToolSpec(
                ManageViewTemplates,
                "List view templates, create one from a view, apply one to views, or change its scale, detail level or display style. Never deletes a template.",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => TemplatesRun(context, args));
        }

        private static JsonValue TemplatesRun(ToolContext context, JsonValue args)
        {
            string action = Args.Str(args, "action")!;
            if (action == "list")
            {
                IReadOnlyList<VsA5Template> templates = context.Backend.VsA5Templates();
                JsonValue list = JsonValue.NewArray();
                int length = 0;
                foreach (VsA5Template t in templates.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
                {
                    JsonValue item = JsonValue.NewObject().Add("id", t.Id).Add("name", t.Name).Add("kind", ViewTools.KindName(t.Kind));
                    length += item.ToJson().Length + 1;
                    if (length > ToolLimits.MaxResultChars / 2)
                    {
                        break;
                    }

                    list.Append(item);
                }

                return JsonValue.NewObject().Add("total", templates.Count).Add("templates", list);
            }

            WriteIntent intent;
            Func<IRevitWriter, long> work;
            Func<long, JsonValue> answer;
            if (action == "create")
            {
                Nc3ViewInfo source = ShopViews.Resolve(context, args, ShopViews.PlanOrVertical.Concat(new[] { Nc3ViewKind.ThreeD }).ToArray());
                string name = Args.Str(args, "name") ?? throw new ToolException("Invalid arguments: create needs name. Nothing was changed.");
                string? problem = GridLabels.CheckName(name);
                if (problem != null)
                {
                    throw new ToolException("Invalid arguments: name " + problem + ". Nothing was changed.");
                }

                if (context.Backend.VsA5Templates().Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ToolException("name: a view template named \"" + name + "\" already exists. Choose another. Nothing was changed.");
                }

                intent = new WriteIntent(ManageViewTemplates, 1, false, "Tạo mẫu view \"" + name + "\" từ view \"" + source.Name + "\".");
                work = writer => writer.VsA5CreateTemplate(source.Id, name);
                answer = id => JsonValue.NewObject().Add("id", id).Add("name", name).Add("from", ShopViews.ViewRef(source));
            }
            else
            {
                string wanted = Args.Str(args, "template") ?? throw new ToolException("Invalid arguments: " + action + " needs template. Nothing was changed.");
                VsA5Template template = FindTemplate(context, wanted);
                if (action == "apply")
                {
                    IReadOnlyList<Nc3ViewInfo> all = context.Backend.GetNc3Views();
                    List<Nc3ViewInfo> views = Args.Has(args, "view_ids")
                        ? args["view_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().Select(id => ViewLookup.WithId(all, id)
                            ?? throw new ToolException("view_ids: no view has id " + id.ToString(CultureInfo.InvariantCulture) + ". Call list_views. Nothing was changed.")).ToList()
                        : new List<Nc3ViewInfo> { ShopViews.Resolve(context, args, ShopViews.Graphical) };
                    foreach (Nc3ViewInfo view in views)
                    {
                        CheckTemplateFits(template, view.Kind, view.Name);
                    }

                    intent = new WriteIntent(ManageViewTemplates, views.Count, false,
                        "Áp mẫu view \"" + template.Name + "\" cho " + DrawTools.Count(views.Count) + " view.", elementIds: views.Select(v => v.Id).ToList());
                    work = writer => context.Steps(views, view =>
                    {
                        writer.VsA5SetView(new VsA5ViewChange { ViewId = view.Id, TemplateId = template.Id });
                        return 1;
                    }).Count;
                    answer = count =>
                    {
                        JsonValue list = JsonValue.NewArray();
                        foreach (Nc3ViewInfo view in views)
                        {
                            list.Append(ShopViews.ViewRef(view));
                        }

                        return JsonValue.NewObject().Add("applied", count).Add("template", template.Name).Add("views", list);
                    };
                }
                else
                {
                    int? scale = Args.Has(args, "scale") ? Args.Int(args, "scale", 0) : (int?)null;
                    VsA5Detail? detail = ParseDetail(args);
                    Lv1L3Style? style = Args.Has(args, "style") ? Lv1L3Categories.ParseStyle(Args.Str(args, "style")!) : (Lv1L3Style?)null;
                    if (scale == null && detail == null && style == null)
                    {
                        throw new ToolException("Invalid arguments: update needs scale, detail_level or style. Nothing was changed.");
                    }

                    var change = new VsA5ViewChange { ViewId = template.Id, Scale = scale, Detail = detail, Style = style };
                    intent = new WriteIntent(ManageViewTemplates, 1, false,
                        "Sửa mẫu view \"" + template.Name + "\" (mọi view dùng mẫu này đổi theo).", elementIds: new[] { template.Id });
                    work = writer =>
                    {
                        writer.VsA5SetView(change);
                        return 1;
                    };
                    answer = count => JsonValue.NewObject().Add("updated", template.Name).Add("note", "Views that use this template follow the change.");
                }
            }

            WriteOutcome<long> outcome = context.Write(intent, work);
            return DrawTools.Result(ManageViewTemplates, outcome.Warnings, answer(outcome.Value));
        }

        // ------------------------------------------------------------------ set_view_visibility

        private static IEnumerable<ElementCategoryDef> Hideable(ElementCatalog catalog) =>
            catalog.All.Where(c => c.RevitCategories.Count > 0 && c.Match != CategoryMatch.CurtainWall);

        private static ToolSpec Visibility()
        {
            ArraySchema Categories(string description) => new ArraySchema(description, Schema.Name("Category, singular (wall, door, grid, level...)."), 1, ElementCatalog.Default.All.Count);
            ArraySchema Ids(string description) => new ArraySchema(description, Schema.ElementId("Id."), 1, ToolLimits.MaxVisibilityElements);

            ObjectSchema overrides = new ObjectSchema("Line color / weight / halftone for categories and/or ids.")
                .Optional("categories", Categories("Categories."))
                .Optional("ids", Ids("Elements."))
                .Optional("color", new StringSchema("\"#RRGGBB\".", ToolLimits.ColorTextLength, ToolLimits.ColorTextLength))
                .Optional("line_weight", new NumberSchema("1-16.", 1, ToolLimits.MaxLineWeight, integer: true))
                .Optional("halftone", new BooleanSchema("Halftone."))
                .Optional("reset", new BooleanSchema("true: remove every override of them.", false));
            ObjectSchema schema = ShopViews.WithView(new ObjectSchema())
                .Optional("hide", Categories("Categories to hide."))
                .Optional("unhide", Categories("Categories to show again."))
                .Optional("hide_ids", Ids("Elements to hide."))
                .Optional("unhide_ids", Ids("Elements to show again."))
                .Optional("graphics", overrides);

            return new ToolSpec(
                SetViewVisibility,
                "Hide or show categories and elements, or change line color / weight / halftone, in one view (one undo step; reversible with unhide and graphics.reset).",
                schema,
                writes: true,
                destructive: false,
                prepare: args => context => VisibilityRun(context, args));
        }

        private static JsonValue VisibilityRun(ToolContext context, JsonValue args)
        {
            Args.NotBoth(args, "view", "view_id");
            Nc3ViewInfo view = ShopViews.Resolve(context, args, ShopViews.Graphical);
            List<string> Categories(JsonValue source, string key, string path) => !Args.Has(source, key)
                ? new List<string>()
                : source[key].Items.SelectMany(v => context.Catalog.Parse(v.AsString ?? string.Empty, Hideable(context.Catalog), path: path).RevitCategories)
                    .Distinct(StringComparer.Ordinal).ToList();
            List<long> Ids(JsonValue source, string key) => Args.Has(source, key) ? source[key].Items.Select(v => v.AsInt64!.Value).Distinct().ToList() : new List<long>();

            var change = new VsA5Visibility
            {
                ViewId = view.Id,
                HideCategories = Categories(args, "hide", "hide"),
                ShowCategories = Categories(args, "unhide", "unhide"),
                HideIds = Ids(args, "hide_ids"),
                ShowIds = Ids(args, "unhide_ids"),
            };
            if (Args.Has(args, "graphics"))
            {
                JsonValue raw = args["graphics"];
                var overrides = new VsA5Override
                {
                    Categories = Categories(raw, "categories", "graphics.categories"),
                    Ids = Ids(raw, "ids"),
                    Color = Color(Args.Str(raw, "color")),
                    LineWeight = Args.Has(raw, "line_weight") ? Args.Int(raw, "line_weight", 1) : (int?)null,
                    Halftone = Args.Has(raw, "halftone") ? Args.Bool(raw, "halftone", false) : (bool?)null,
                    Reset = Args.Bool(raw, "reset", false),
                };
                if (overrides.Categories.Count == 0 && overrides.Ids.Count == 0)
                {
                    throw new ToolException("Invalid arguments: graphics needs categories or ids. Nothing was changed.");
                }

                if (!overrides.Reset && overrides.Color == null && overrides.LineWeight == null && overrides.Halftone == null)
                {
                    throw new ToolException("Invalid arguments: graphics needs color, line_weight, halftone or reset. Nothing was changed.");
                }

                change.Override = overrides;
            }

            List<long> elements = change.HideIds.Concat(change.ShowIds).Concat(change.Override?.Ids ?? new long[0]).Distinct().ToList();
            int categories = change.HideCategories.Concat(change.ShowCategories).Concat(change.Override?.Categories ?? new string[0]).Distinct().Count();
            if (elements.Count == 0 && categories == 0)
            {
                throw new ToolException("Invalid arguments: give hide, unhide, hide_ids, unhide_ids or graphics. Nothing was changed.");
            }

            if (elements.Count > 0)
            {
                IReadOnlyList<ElementInfo?> described = context.Backend.DescribeElements(elements);
                for (int i = 0; i < elements.Count; i++)
                {
                    if (described[i] == null)
                    {
                        throw new ToolException("Element " + elements[i].ToString(CultureInfo.InvariantCulture) + " does not exist. Call list_elements. Nothing was changed.");
                    }
                }
            }

            if (categories > 0)
            {
                ShopViews.CheckUnlocked(context.Backend.VsA5ViewFrame(view.Id), view.Name, VsA5Locked.Visibility, "category visibility and graphics");
            }

            var intent = new WriteIntent(SetViewVisibility, elements.Count + categories, false,
                "Đổi hiển thị ở view \"" + view.Name + "\": " + DrawTools.Count(categories) + " loại, " + DrawTools.Count(elements.Count) + " phần tử.",
                elementIds: new[] { view.Id });
            WriteOutcome<VsA5VisibilityResult> outcome = context.Write(intent, writer => writer.VsA5SetVisibility(change));

            JsonValue body = JsonValue.NewObject()
                .Add("view", ShopViews.ViewRef(view))
                .Add("categories", categories)
                .Add("elements", elements.Count);
            if (outcome.Value.Refused.Count > 0)
            {
                body.Add("categories_revit_cannot_hide", JsonValue.ArrayOf(outcome.Value.Refused));
            }

            if (outcome.Value.RefusedIds.Count > 0)
            {
                body.Add("ids_revit_cannot_hide", Args.Ids(outcome.Value.RefusedIds));
            }

            return DrawTools.Result(SetViewVisibility, outcome.Warnings, body);
        }

        private static int? Color(string? text)
        {
            if (text == null)
            {
                return null;
            }

            if (text.Length == 7 && text[0] == '#' && int.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
            {
                return value;
            }

            throw new ToolException("Invalid arguments: graphics.color must be \"#RRGGBB\", for example \"#FF0000\". Nothing was changed.");
        }
    }
}
