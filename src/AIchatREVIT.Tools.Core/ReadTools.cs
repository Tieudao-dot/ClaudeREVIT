using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>4 lệnh đọc: không mở Transaction, không đổi mô hình.</summary>
    internal static class ReadTools
    {
        public const string UnitsNote = "All lengths are millimetres (mm); coordinates are measured from the project's internal origin.";

        public static ToolSpec GetModelInfo() => new ToolSpec(
            ToolNames.GetModelInfo,
            "Summary of the open Revit project: document title, Revit version, active view (id, scale), levels with elevations (mm), "
            + "counts of elements, the project's default types (wall, floor, roof, stairs, ceiling, railing), the number of selected "
            + "elements and the project information. Call this first in a conversation. Read-only.",
            new ObjectSchema(),
            writes: false,
            destructive: false,
            prepare: args => context =>
            {
                ModelInfo info = context.Backend.GetModelInfo();
                JsonValue counts = JsonValue.NewObject();
                foreach (KeyValuePair<string, int> pair in info.Counts)
                {
                    counts.Add(pair.Key, pair.Value);
                }

                ModelContext more = context.Backend.Lv1L1GetModelContext();
                JsonValue view = JsonValue.NewObject()
                    .Add("name", info.ActiveViewName)
                    .Add("type", info.ActiveViewType)
                    .Add("level", info.ActiveViewLevel);
                if (more.ActiveViewId.HasValue)
                {
                    view.Add("id", more.ActiveViewId.Value);
                }

                if (more.ActiveViewScale.HasValue)
                {
                    view.Add("scale", more.ActiveViewScale.Value);
                }

                JsonValue result = JsonValue.NewObject()
                    .Add("document", info.Title)
                    .Add("revit_version", info.RevitVersion)
                    .Add("workshared", info.IsWorkshared)
                    .Add("read_only", info.IsReadOnly)
                    .Add("active_view", view)
                    .Add("levels", LevelsJson(context))
                    .Add("counts", counts)
                    .Add("default_types", DefaultTypesJson(context))
                    .Add("selection_count", more.SelectionCount);
                JsonValue project = JsonValue.NewObject();
                AddIfText(project, "name", more.ProjectName);
                AddIfText(project, "number", more.ProjectNumber);
                AddIfText(project, "address", more.ProjectAddress);
                AddIfText(project, "client", more.ProjectClient);
                AddIfText(project, "status", more.ProjectStatus);
                if (project.Count > 0)
                {
                    result.Add("project_info", project);
                }

                result.Add("has_title_block_type", more.HasTitleBlockType);
                if (more.WarningCount.HasValue)
                {
                    result.Add("warning_count", more.WarningCount.Value);
                }

                return result.Add("units", UnitsNote);
            });

        /// <summary>Loại mặc định của dự án theo từng nhóm (chỉ nhóm có loại mặc định), để Claude không phải hỏi lại.</summary>
        private static JsonValue DefaultTypesJson(ToolContext context)
        {
            JsonValue result = JsonValue.NewObject();
            foreach (TypeKind kind in new[] { TypeKind.Wall, TypeKind.Floor, TypeKind.Roof, TypeKind.Stairs, TypeKind.Ceiling, TypeKind.Railing })
            {
                long? id = context.Backend.GetDefaultTypeId(kind);
                TypeInfo? type = id.HasValue ? context.Backend.GetTypes(kind).FirstOrDefault(t => t.Id == id.Value) : null;
                if (type != null)
                {
                    result.Add(KindNames.First(k => k.Value == kind).Key, type.FullName);
                }
            }

            return result;
        }

        private static void AddIfText(JsonValue target, string key, string? text)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                target.Add(key, OneLineText.Flatten(text!));
            }
        }

        public static ToolSpec ListLevels() => new ToolSpec(
            ToolNames.ListLevels,
            "List all levels, lowest first, with id, name, elevation in mm and the height to the next level in mm. Use the exact "
            + "level names in other tools. Read-only.",
            new ObjectSchema(),
            writes: false,
            destructive: false,
            prepare: args => context => JsonValue.NewObject()
                .Add("count", context.Levels.Count)
                .Add("levels", LevelsJson(context))
                .Add("units", UnitsNote));

        public static ToolSpec ListTypes()
        {
            string[] kinds = KindNames.Select(k => k.Key).ToArray();
            ObjectSchema schema = new ObjectSchema()
                .Required("kind", new StringSchema(
                    "What to list: wall, floor, column (architectural and structural), door, window, or family (other loadable families for place_family_instance)."
                    + " Also: beam (structural framing types), roof, stairs, title_block, floor_plan_view, section_view and view_3d (view types),"
                    + " dimension (linear dimension styles), tag (door, window, room, wall, column and beam tags)."
                    + " Also: curtain_wall (curtain wall types only; wall lists them too), mullion (curtain wall mullion types)."
                    + " Also: ceiling, railing (stairs railings) and material (for create_type layers). Wall, floor, roof and ceiling types list their layers."
                    + " Family types placed hosted or work_plane: use place_hosted_families.",
                    allowed: kinds))
                .Optional("name_contains", new StringSchema("Only types whose \"Family: Type\" name contains this text (case-insensitive).", 1, ToolLimits.MaxFilterLength))
                .Optional("limit", new NumberSchema("Maximum number of types to return.", 1, ToolLimits.MaxListItems, integer: true, defaultValue: ToolLimits.DefaultListItems));

            return new ToolSpec(
                ToolNames.ListTypes,
                "List the types loaded in the project for one kind of element, with id and the exact \"Family: Type\" name the drawing "
                + "tools accept. Wall and floor types include thickness in mm; family types include how they are placed. Read-only.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    TypeKind kind = ParseKind(Args.Str(args, "kind")!);
                    string? filter = Args.Str(args, "name_contains");
                    int limit = Args.Int(args, "limit", ToolLimits.DefaultListItems);
                    return context =>
                    {
                        List<TypeInfo> all = context.Backend.GetTypes(kind)
                            .Where(t => filter == null || t.FullName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                            .OrderBy(t => t.FullName, StringComparer.OrdinalIgnoreCase)
                            .ToList();
                        JsonValue items = JsonValue.NewArray();
                        foreach (TypeInfo type in all.Take(limit))
                        {
                            JsonValue item = JsonValue.NewObject()
                                .Add("id", type.Id)
                                .Add("name", kind == TypeKind.Material ? type.TypeName : type.FullName)
                                .Add("category", type.Category);
                            if (type.Thickness.HasValue)
                            {
                                item.Add("thickness_mm", context.MmJson(type.Thickness.Value));
                            }

                            if (type.Layers.Count > 0)
                            {
                                JsonValue layers = JsonValue.NewArray();
                                foreach (LayerInfo layer in type.Layers)
                                {
                                    layers.Append(JsonValue.NewObject()
                                        .Add("material", layer.Material)
                                        .Add("thickness_mm", context.MmJson(layer.Thickness))
                                        .Add("function", layer.Function));
                                }

                                item.Add("layers", layers);
                            }

                            if (type.ColorHex != null)
                            {
                                item.Add("color", type.ColorHex);
                            }

                            if (type.TransparencyPercent.HasValue)
                            {
                                item.Add("transparency_percent", type.TransparencyPercent.Value);
                            }

                            if (kind == TypeKind.Column)
                            {
                                item.Add("structural", type.IsStructural);
                            }

                            if (kind == TypeKind.Family)
                            {
                                item.Add("placement", PlacementName(type.Placement))
                                    .Add("placeable", type.Placement == PlacementKind.OneLevel || type.Placement == PlacementKind.TwoLevels);
                            }

                            items.Append(item);
                        }

                        JsonValue result = JsonValue.NewObject()
                            .Add("kind", Args.Str(args, "kind"))
                            .Add("total", all.Count)
                            .Add("returned", Math.Min(all.Count, limit))
                            .Add("types", items);
                        if (all.Count > limit)
                        {
                            result.Add("note", "More types exist; narrow with name_contains or raise limit.");
                        }

                        return result;
                    };
                });
        }

        public static ToolSpec GetSelection() => new ToolSpec(
            ToolNames.GetSelection,
            "List the elements the user has currently selected in Revit (id, category, name, level). Use this when the user says "
            + "\"this\", \"these\" or \"the selected …\". Read-only.",
            new ObjectSchema()
                .Optional("limit", new NumberSchema("Maximum number of elements to return.", 1, ToolLimits.MaxListItems, integer: true, defaultValue: ToolLimits.DefaultListItems)),
            writes: false,
            destructive: false,
            prepare: args =>
            {
                int limit = Args.Int(args, "limit", ToolLimits.DefaultListItems);
                return context =>
                {
                    IReadOnlyList<ElementInfo> elements = context.Backend.GetSelection(limit, out int total);
                    JsonValue items = JsonValue.NewArray();
                    foreach (ElementInfo element in elements.Take(limit))
                    {
                        items.Append(ElementJson(element));
                    }

                    JsonValue result = JsonValue.NewObject()
                        .Add("total", total)
                        .Add("returned", items.Count)
                        .Add("elements", items);
                    if (total == 0)
                    {
                        result.Add("note", "Nothing is selected in Revit.");
                    }

                    return result;
                };
            });

        public static JsonValue ElementJson(ElementInfo element) => JsonValue.NewObject()
            .Add("id", element.Id)
            .Add("category", element.Category)
            .Add("name", element.Name)
            .Add("level", element.LevelName);

        public static JsonValue LevelsJson(ToolContext context)
        {
            JsonValue levels = JsonValue.NewArray();
            IReadOnlyList<LevelInfo> sorted = context.Levels;
            for (int i = 0; i < sorted.Count; i++)
            {
                LevelInfo level = sorted[i];
                JsonValue item = JsonValue.NewObject()
                    .Add("id", level.Id)
                    .Add("name", level.Name)
                    .Add("elevation_mm", context.MmJson(level.Elevation));
                if (Math.Abs(level.ProjectElevation - level.Elevation) > context.Units.Mm(ToolLimits.PointToleranceMm))
                {
                    // Gốc cao độ của dự án lệch gốc nội bộ: số Z của các lệnh khác (z_min_mm, base_z_mm…) tính từ số này.
                    item.Add("project_elevation_mm", context.MmJson(level.ProjectElevation));
                }

                if (i + 1 < sorted.Count)
                {
                    item.Add("height_to_next_mm", context.MmJson(sorted[i + 1].ProjectElevation - level.ProjectElevation));
                }

                levels.Append(item);
            }

            return levels;
        }

        /// <summary>
        /// Giá trị <c>kind</c> của <c>list_types</c>, đúng thứ tự trong schema. Sáu giá trị đầu có từ giai đoạn 3; đợt nâng cấp N0
        /// thêm các giá trị sau (mục 3.5 của <c>docs/nang-cap/ke-hoach.md</c>) để các đợt N2, N3, N4 không phải sửa file này. Đợt
        /// nâng cấp 2 (M0) thêm <c>curtain_wall</c>, <c>mullion</c> ở cuối (mục 3.5 của <c>docs/nang-cap-2/ke-hoach.md</c>, cho M4).
        /// </summary>
        public static readonly IReadOnlyList<KeyValuePair<string, TypeKind>> KindNames = new[]
        {
            new KeyValuePair<string, TypeKind>("wall", TypeKind.Wall),
            new KeyValuePair<string, TypeKind>("floor", TypeKind.Floor),
            new KeyValuePair<string, TypeKind>("column", TypeKind.Column),
            new KeyValuePair<string, TypeKind>("door", TypeKind.Door),
            new KeyValuePair<string, TypeKind>("window", TypeKind.Window),
            new KeyValuePair<string, TypeKind>("family", TypeKind.Family),
            new KeyValuePair<string, TypeKind>("beam", TypeKind.Beam),
            new KeyValuePair<string, TypeKind>("roof", TypeKind.Roof),
            new KeyValuePair<string, TypeKind>("stairs", TypeKind.Stairs),
            new KeyValuePair<string, TypeKind>("title_block", TypeKind.TitleBlock),
            new KeyValuePair<string, TypeKind>("floor_plan_view", TypeKind.FloorPlanView),
            new KeyValuePair<string, TypeKind>("section_view", TypeKind.SectionView),
            new KeyValuePair<string, TypeKind>("view_3d", TypeKind.View3D),
            new KeyValuePair<string, TypeKind>("dimension", TypeKind.Dimension),
            new KeyValuePair<string, TypeKind>("tag", TypeKind.Tag),
            new KeyValuePair<string, TypeKind>("curtain_wall", TypeKind.CurtainWall),
            new KeyValuePair<string, TypeKind>("mullion", TypeKind.Mullion),
            new KeyValuePair<string, TypeKind>("ceiling", TypeKind.Ceiling),
            new KeyValuePair<string, TypeKind>("railing", TypeKind.Railing),
            new KeyValuePair<string, TypeKind>("material", TypeKind.Material),
        };

        public static TypeKind ParseKind(string kind)
        {
            foreach (KeyValuePair<string, TypeKind> pair in KindNames)
            {
                if (string.Equals(pair.Key, kind, StringComparison.Ordinal))
                {
                    return pair.Value;
                }
            }

            throw new ToolException("Unknown kind \"" + kind + "\".");
        }

        public static string PlacementName(PlacementKind placement)
        {
            switch (placement)
            {
                case PlacementKind.OneLevel: return "one_level";
                case PlacementKind.TwoLevels: return "two_levels";
                case PlacementKind.Hosted: return "hosted";
                case PlacementKind.WorkPlane: return "work_plane";
                case PlacementKind.ViewBased: return "view_based";
                default: return "other";
            }
        }
    }
}
