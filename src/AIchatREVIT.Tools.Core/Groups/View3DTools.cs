using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L3 "Nhìn 3D" (11/12/2026): <c>set_view_3d</c> tạo hoặc chỉnh một view 3D (góc trục đo, từ trên, phối cảnh theo
    /// mắt / đích, hộp cắt theo tầng hoặc theo phần tử, ẩn nhóm phần tử, kiểu hiển thị). Lệnh ghi (đổi view, không đổi mô hình kiến
    /// trúc): đi qua <see cref="ToolContext.Write{T}"/>, một bước Ctrl+Z. Nắng và bóng chưa làm (hành vi chưa xác minh trên Revit
    /// thật, <c>docs/ban-giao/lv1-l3.md</c>). Đăng ký ở <see cref="Lv1L3Tools"/>.
    /// </summary>
    internal static class View3DTools
    {
        public const string SetView3D = "set_view_3d";

        public static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("view", Schema.Name("Existing 3D view to change (name from list_views kind=3d)."))
                .Optional("view_id", Schema.ElementId("Existing 3D view to change (id from list_views)."))
                .Optional("create", new BooleanSchema("true: make a new 3D view instead (prefer this: it leaves the user's views alone).", false))
                .Optional("name", Schema.Name("create: name of the new view."))
                .Optional("view_type", Schema.Name("create: 3D view type (list_types kind=view_3d). Omit for the project default."))
                .Optional("preset", new StringSchema("Camera angle: iso_ne, iso_se, iso_sw, iso_nw (isometric from that corner), top, front (from the south), back, left, right. "
                    + "Aimed at the whole model.", allowed: View3DAngles.Names.ToArray()))
                .Optional("perspective", new ObjectSchema("Camera by eye and target (create:true makes a perspective view).")
                    .Required("eye", Point3("Eye [x, y, z] in mm."))
                    .Required("target", Point3("Target [x, y, z] in mm, a different point.")))
                .Optional("section_box", SectionBoxSchema())
                .Optional("section_box_off", new BooleanSchema("true: switch the section box off.", false))
                .Optional("hide", CategoriesSchema("Hide these element groups in this view (for example roofs and ceilings to look inside)."))
                .Optional("unhide", CategoriesSchema("Show these element groups again."))
                .Optional("style", new StringSchema("Display style: wireframe, hidden_line, shaded, shaded_edges, realistic.", allowed: Lv1L3Categories.StyleNames.ToArray()));

            return new ToolSpec(
                SetView3D,
                "Create (create:true) or change a 3D view: camera angle (preset) or eye/target (perspective), section box (by levels, by "
                + "elements or by two corners), hide groups such as roofs or ceilings, display style. Changes only the view, not the building; "
                + "one undo step. The view is not opened in Revit: tell the user its name, and use get_view_image with angles to look at it "
                + "yourself. Locked 3D views cannot be changed. Sun and shadows are not supported.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Plan plan = ParsePlan(args);
                    return context => Run(context, plan);
                });
        }

        // ---------------------------------------------------------------- tham số dùng chung (cũng dùng ở get_view_image, create_views)

        /// <summary>Điểm [x, y, z] mm.</summary>
        public static ArraySchema Point3(string description) =>
            new ArraySchema(description, Schema.Coordinate("Coordinate in mm."), 3, 3);

        public static ArraySchema CategoriesSchema(string description) =>
            new ArraySchema(description, new StringSchema(null, allowed: Lv1L3Categories.Names.ToArray()), 1, ToolLimits.MaxHiddenCategories);

        /// <summary>Hộp cắt: một trong ba cách (tầng, phần tử, hai góc).</summary>
        public static ObjectSchema SectionBoxSchema() => new ObjectSchema("Section box: give exactly one of levels, element_ids or min+max.")
            .Optional("levels", new ArraySchema("Level names: one level = that storey up to the next level; two = from the lower to the higher.",
                Schema.Name("Level name."), 1, ToolLimits.MaxSectionBoxLevels))
            .Optional("element_ids", new ArraySchema("Box around these elements.", Schema.ElementId("Element id."), 1, ToolLimits.MaxSectionBoxElements))
            .Optional("min", Point3("min+max: lower corner [x, y, z] in mm."))
            .Optional("max", Point3("min+max: upper corner [x, y, z] in mm."))
            .Optional("margin_mm", new NumberSchema("Extra room around the model (levels, plan only) or the elements, in mm.", 0, ToolLimits.MaxCoordinateMm));

        public static Vec3 ReadPoint3(ToolContext context, JsonValue point) =>
            new Vec3(context.Units.Mm(point[0].AsDouble ?? 0), context.Units.Mm(point[1].AsDouble ?? 0), context.Units.Mm(point[2].AsDouble ?? 0));

        public static JsonValue Point3Json(ToolContext context, Vec3 point) =>
            JsonValue.NewArray().Append(context.MmJson(point.X)).Append(context.MmJson(point.Y)).Append(context.MmJson(point.Z));

        public static List<Lv1L3Category> ReadCategories(JsonValue array) =>
            array.HasValue ? array.Items.Select(i => Lv1L3Categories.Parse(i.AsString ?? string.Empty)).Distinct().ToList() : new List<Lv1L3Category>();

        public static ViewBox3 ModelBox(ToolContext context, string path)
        {
            ViewBox3? box = context.Backend.GetLv1L3ModelBox();
            if (box == null)
            {
                throw new ToolException(path + ": the model has no walls, floors, roofs or other elements yet, so there is nothing to aim the view at. "
                    + "Draw something first, or give perspective {eye, target} / section_box min+max in mm. Nothing was changed.");
            }

            return box;
        }

        /// <summary>Hộp cắt theo tầng: phạm vi mặt bằng của cả mô hình (nở <paramref name="marginMm"/>), cao từ tầng thấp tới tầng cao.</summary>
        public static ViewBox3 LevelsBox(ToolContext context, IReadOnlyList<string> levelNames, double marginMm, string path)
        {
            List<LevelInfo> levels = levelNames.Select((n, i) => context.FindLevel(n, path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]"))
                .GroupBy(l => l.Id).Select(g => g.First()).OrderBy(l => l.ProjectElevation).ToList();
            double bottom = levels[0].ProjectElevation;
            double top;
            if (levels.Count > 1)
            {
                top = levels[levels.Count - 1].ProjectElevation;
            }
            else
            {
                LevelInfo? above = context.LevelAbove(levels[0]);
                top = above != null ? above.ProjectElevation : bottom + context.Units.Mm(ToolDefaults.WallHeightMm);
            }

            ViewBox3 model = ModelBox(context, path);
            double margin = context.Units.Mm(marginMm);
            return new ViewBox3(new Vec3(model.Min.X - margin, model.Min.Y - margin, bottom), new Vec3(model.Max.X + margin, model.Max.Y + margin, top));
        }

        /// <summary>Đọc <c>section_box</c> (đã qua kiểm schema) thành hộp cắt đơn vị nội bộ; đúng một cách, hộp không suy biến.</summary>
        public static ViewBox3 ReadSectionBox(ToolContext context, JsonValue box, string path)
        {
            bool levels = Args.Has(box, "levels");
            bool ids = Args.Has(box, "element_ids");
            bool corners = Args.Has(box, "min") || Args.Has(box, "max");
            if ((levels ? 1 : 0) + (ids ? 1 : 0) + (corners ? 1 : 0) != 1)
            {
                throw new ToolException("Invalid arguments: " + path + ": give exactly one of levels, element_ids or min+max. Nothing was changed.");
            }

            ViewBox3 result;
            if (levels)
            {
                result = LevelsBox(context, box["levels"].Items.Select(l => l.AsString ?? string.Empty).ToList(), Args.Num(box, "margin_mm", ToolDefaults.SectionMarginMm), path + ".levels");
            }
            else if (ids)
            {
                List<long> list = box["element_ids"].Items.Select(i => i.AsInt64 ?? 0).Distinct().ToList();
                result = context.Backend.GetLv1L3ElementsBox(list).Grown(context.Units.Mm(Args.Num(box, "margin_mm", ToolDefaults.SectionBoxElementMarginMm)));
            }
            else
            {
                if (!Args.Has(box, "min") || !Args.Has(box, "max"))
                {
                    throw new ToolException("Invalid arguments: " + path + ": min and max must be given together. Nothing was changed.");
                }

                Vec3 lower = ReadPoint3(context, box["min"]);
                Vec3 upper = ReadPoint3(context, box["max"]);
                if (lower.X > upper.X || lower.Y > upper.Y || lower.Z > upper.Z)
                {
                    // Hai góc đảo: từ chối thay vì tự xếp lại (bước gộp LV1: đoán ý Claude có thể ra hộp khác ý khách).
                    throw new ToolException("Invalid arguments: " + path + ": min must be the lower corner and max the upper corner (min x, y, z must not be greater than max x, y, z). "
                        + "Swap the corners or fix the values. Nothing was changed.");
                }

                result = new ViewBox3(lower, upper);
            }

            double smallest = context.Units.Mm(ToolLimits.MinSegmentMm);
            Vec3 size = result.Max - result.Min;
            if (size.X < smallest || size.Y < smallest || size.Z < smallest)
            {
                throw new ToolException(path + ": the section box is flat (smaller than " + ToolContext.Text(ToolLimits.MinSegmentMm)
                    + " mm in one direction). Choose different levels or corners. Nothing was changed.");
            }

            return result;
        }

        public static JsonValue BoxJson(ToolContext context, ViewBox3 box) =>
            JsonValue.NewObject().Add("min_mm", Point3Json(context, box.Min)).Add("max_mm", Point3Json(context, box.Max));

        // ---------------------------------------------------------------- set_view_3d

        private sealed class Plan
        {
            public string? ViewName;
            public long? ViewId;
            public bool Create;
            public string? NewName;
            public string? ViewType;
            public View3DAngle? Preset;
            public JsonValue Perspective = JsonValue.Missing;
            public JsonValue SectionBox = JsonValue.Missing;
            public bool SectionBoxOff;
            public List<Lv1L3Category> Hide = new List<Lv1L3Category>();
            public List<Lv1L3Category> Unhide = new List<Lv1L3Category>();
            public Lv1L3Style? Style;
        }

        private static Plan ParsePlan(JsonValue args)
        {
            var plan = new Plan
            {
                ViewName = Args.Str(args, "view"),
                ViewId = args["view_id"].AsInt64,
                Create = Args.Bool(args, "create", false),
                NewName = Args.Str(args, "name"),
                ViewType = Args.Str(args, "view_type"),
                Perspective = args["perspective"],
                SectionBox = args["section_box"],
                SectionBoxOff = Args.Bool(args, "section_box_off", false),
                Hide = ReadCategories(args["hide"]),
                Unhide = ReadCategories(args["unhide"]),
            };

            Args.NotBoth(args, "view", "view_id");
            if (Args.Has(args, "preset"))
            {
                plan.Preset = View3DAngles.Parse(Args.Str(args, "preset")!);
            }

            if (Args.Has(args, "style"))
            {
                plan.Style = Lv1L3Categories.ParseStyle(Args.Str(args, "style")!);
            }

            bool existing = plan.ViewName != null || plan.ViewId.HasValue;
            if (plan.Create && existing)
            {
                throw new ToolException("Invalid arguments: create:true makes a new view, so do not also give view or view_id. Nothing was changed.");
            }

            if (!plan.Create && !existing)
            {
                throw new ToolException("Invalid arguments: give view or view_id of an existing 3D view (list_views kind=3d), or create:true for a new one. Nothing was changed.");
            }

            if (!plan.Create && (plan.NewName != null || plan.ViewType != null))
            {
                throw new ToolException("Invalid arguments: name and view_type are only used with create:true. Nothing was changed.");
            }

            if (plan.Preset.HasValue && plan.Perspective.HasValue)
            {
                throw new ToolException("Invalid arguments: give preset or perspective, not both. Nothing was changed.");
            }

            if (plan.SectionBox.HasValue && plan.SectionBoxOff)
            {
                throw new ToolException("Invalid arguments: give section_box or section_box_off, not both. Nothing was changed.");
            }

            Lv1L3Category? both = plan.Hide.Cast<Lv1L3Category?>().FirstOrDefault(c => plan.Unhide.Contains(c!.Value));
            if (both.HasValue)
            {
                throw new ToolException("Invalid arguments: " + Lv1L3Categories.NameOf(both.Value) + " is in both hide and unhide. Nothing was changed.");
            }

            return plan;
        }

        private static JsonValue Run(ToolContext context, Plan plan)
        {
            Nc3ViewInfo? target = null;
            if (!plan.Create)
            {
                target = FindExisting(context, plan);
            }

            var setup = new Lv1L3ViewSetup
            {
                ViewId = target?.Id,
                NewName = plan.NewName,
                Perspective = plan.Create && plan.Perspective.HasValue,
                SectionBoxOff = plan.SectionBoxOff,
                Hide = plan.Hide,
                Unhide = plan.Unhide,
                Style = plan.Style,
            };

            if (plan.Create)
            {
                setup.NewViewTypeId = context.FindType(TypeKind.View3D, plan.ViewType, "view_type", "Use list_types kind=view_3d.").Id;
                if (plan.NewName != null)
                {
                    CheckNewName(context, plan.NewName);
                }
            }

            if (plan.Preset.HasValue)
            {
                setup.Orientation = View3DAngles.FromAngle(plan.Preset.Value, ModelBox(context, "preset"));
            }
            else if (plan.Perspective.HasValue)
            {
                Vec3 eye = ReadPoint3(context, plan.Perspective["eye"]);
                Vec3 look = ReadPoint3(context, plan.Perspective["target"]);
                if ((look - eye).Length < context.Units.Mm(ToolLimits.MinEyeTargetDistanceMm))
                {
                    throw new ToolException("perspective: eye and target are closer than " + ToolContext.Text(ToolLimits.MinEyeTargetDistanceMm)
                        + " mm, so the view direction is not clear. Move them apart. Nothing was changed.");
                }

                setup.Orientation = View3DAngles.FromEyeAndTarget(eye, look);
            }

            if (plan.SectionBox.HasValue)
            {
                setup.SectionBox = ReadSectionBox(context, plan.SectionBox, "section_box");
            }

            string what = plan.Create ? "Tạo view 3D mới" + (plan.NewName != null ? " “" + OneLineText.Flatten(plan.NewName) + "”" : string.Empty)
                : "Chỉnh view 3D “" + OneLineText.Flatten(target!.Name) + "”";
            var intent = new WriteIntent(SetView3D, 1, false, what + ".", null, target != null ? new[] { target.Id } : null);
            WriteOutcome<Lv1L3ViewResult> outcome = context.Write(intent, writer => writer.SetLv1L3View3D(setup));
            return DrawTools.Result(SetView3D, outcome.Warnings, ResultJson(context, plan, setup, outcome.Value));
        }

        private static Nc3ViewInfo FindExisting(ToolContext context, Plan plan)
        {
            List<Nc3ViewInfo> views = context.Backend.GetNc3Views().Where(v => v.Kind == Nc3ViewKind.ThreeD).ToList();
            if (plan.ViewId.HasValue)
            {
                Nc3ViewInfo? byId = views.FirstOrDefault(v => v.Id == plan.ViewId.Value);
                if (byId == null)
                {
                    throw new ToolException("view_id: no 3D view has the id " + plan.ViewId.Value.ToString(CultureInfo.InvariantCulture)
                        + ". Call list_views kind=3d to see them, or use create:true.");
                }

                return byId;
            }

            string wanted = plan.ViewName!.Trim();
            List<Nc3ViewInfo> matches = views.Where(v => string.Equals(v.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 1)
            {
                return matches[0];
            }

            if (matches.Count > 1)
            {
                throw new ToolException("view: more than one 3D view is named \"" + wanted + "\". Use view_id (list_views kind=3d).");
            }

            throw new ToolException("view: " + ToolErrors.NotFound("3D view", wanted, views.Select(v => v.Name)) + " Call list_views kind=3d, or use create:true.");
        }

        private static void CheckNewName(ToolContext context, string name)
        {
            string? problem = GridLabels.CheckName(name);
            if (problem != null)
            {
                throw new ToolException("Invalid arguments: name " + problem + ". Nothing was changed.");
            }

            if (context.Backend.GetNc3Views().Any(v => v.Kind == Nc3ViewKind.ThreeD && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ToolException("name: a 3D view named \"" + name + "\" already exists. Choose another name (list_views kind=3d shows the names in use). Nothing was changed.");
            }
        }

        private static JsonValue ResultJson(ToolContext context, Plan plan, Lv1L3ViewSetup setup, Lv1L3ViewResult result)
        {
            JsonValue body = JsonValue.NewObject()
                .Add("view_id", result.Id)
                .Add("name", result.Name)
                .Add("created", result.Created)
                .Add("projection", result.IsPerspective ? "perspective" : "isometric");
            if (plan.Preset.HasValue)
            {
                body.Add("preset", View3DAngles.NameOf(plan.Preset.Value));
            }

            Vec3? eye = result.Eye ?? setup.Orientation?.Eye;
            if (eye.HasValue)
            {
                body.Add("eye_mm", Point3Json(context, eye.Value));
            }

            if (result.SectionBoxActive && result.SectionBox != null)
            {
                body.Add("section_box", BoxJson(context, result.SectionBox));
            }
            else
            {
                body.Add("section_box", false);
            }

            body.Add("hidden", JsonValue.ArrayOf(result.Hidden.Select(Lv1L3Categories.NameOf)));
            if (result.Unhidden.Count > 0)
            {
                body.Add("unhidden", JsonValue.ArrayOf(result.Unhidden.Select(Lv1L3Categories.NameOf)));
            }

            if (result.Style.HasValue)
            {
                body.Add("style", Lv1L3Categories.NameOf(result.Style.Value));
            }

            var notes = new List<string>(result.Skipped);
            if (plan.Perspective.HasValue && !result.IsPerspective)
            {
                notes.Add("This view is isometric, so eye and target only set the viewing direction. Use create:true with perspective for a perspective view.");
            }

            if (notes.Count > 0)
            {
                body.Add("skipped", JsonValue.ArrayOf(notes));
            }

            body.Add("note", "The view is not opened in Revit. Tell the user its name; look at it with get_view_image angles or view.");
            return body;
        }
    }
}
