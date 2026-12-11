using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Lệnh đặt: cột, cửa đi / cửa sổ, family khác.</summary>
    internal static class PlaceTools
    {
        public static ToolSpec PlaceColumns()
        {
            ObjectSchema point = new ObjectSchema("Column position.")
                .Required("x_mm", Schema.Coordinate("X coordinate in mm from the project's internal origin."))
                .Required("y_mm", Schema.Coordinate("Y coordinate in mm from the project's internal origin."))
                .Optional("rotation_deg", new NumberSchema("Rotation around the vertical axis in degrees, counter-clockwise.", -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg, defaultValue: 0));
            ObjectSchema schema = new ObjectSchema()
                .Optional("level", Schema.Name("Base level name (exact, from list_levels). Same as base_level; give one of them."))
                .Required("column_type", Schema.Name("Column type, \"Family: Type\" or the type name (from list_types kind=column)."))
                .Required("points", new ArraySchema("Column positions.", point, 1, ToolLimits.MaxColumns));
            ZParameters.AddTo(schema);

            return new ToolSpec(
                ToolNames.PlaceColumns,
                "Place vertical columns (architectural or structural, depending on the type) at points on a level, in one undo step. "
                + "Coordinates in mm from the project's internal origin. Height: height_mm, or top_level with optional top_offset_mm (base_offset_mm "
                + "lifts the base); if none is given the columns go up to the next level above, or " + ToolContext.Text(ToolDefaults.WallHeightMm)
                + " mm if there is none. Returns each column's id, actual position and height in mm, and base_z_mm / top_z_mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    ZParameters.Read(args);
                    string baseLevelName = DrawTools.BaseLevelName(args);
                    List<JsonValue> points = args["points"].Items.ToList();
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(baseLevelName, "level");
                        TypeInfo type = context.FindType(TypeKind.Column, Args.Str(args, "column_type"), "column_type", "Call list_types with kind=column.");
                        double baseOffset = context.Units.Mm(Args.Num(args, "base_offset_mm"));
                        DrawTools.VerticalExtent extent = DrawTools.ResolveExtent(context, args, level, baseOffset, "top_level");
                        LevelInfo topLevel = extent.TopLevel ?? level;
                        double topOffset = extent.TopLevel != null ? extent.TopOffset : baseOffset + extent.Height;
                        var intent = new WriteIntent(ToolNames.PlaceColumns, points.Count, false, "Đặt " + DrawTools.Count(points.Count) + " cột.");
                        WriteOutcome<List<CreatedInstance>> outcome = context.Write(intent, writer => context.Steps(points, p => writer.PlaceColumn(new ColumnRequest
                        {
                            Point = DrawTools.ToInternal(context, Args.PointMm(p)),
                            Rotation = context.Units.ToInternal(Args.Num(p, "rotation_deg"), Quantity.Angle),
                            TypeId = type.Id,
                            BaseLevelId = level.Id,
                            BaseOffset = baseOffset,
                            TopLevelId = topLevel.Id,
                            TopOffset = topOffset,
                        })));

                        JsonValue body = JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("column_type", type.FullName)
                            .Add("height_source", extent.Source);
                        DrawTools.AddZ(context, body, level, baseOffset, outcome.Value.Count > 0 && outcome.Value[0].Height.HasValue ? outcome.Value[0].Height!.Value : extent.Height, extent);
                        return DrawTools.Result(ToolNames.PlaceColumns, outcome.Warnings, body.Add("columns", InstancesJson(context, outcome.Value)));
                    };
                });
        }

        public static ToolSpec PlaceDoorWindow()
        {
            ObjectSchema opening = new ObjectSchema("One door or window.")
                .Required("wall_id", Schema.ElementId("Id of the host wall (from create_walls or get_selection)."))
                .Required("offset_mm", new NumberSchema("Distance in mm along the wall from the wall's start point to the centre of the opening.", 0, ToolLimits.MaxCoordinateMm))
                .Optional("sill_height_mm", new NumberSchema("Sill height in mm above the wall's base level. Default: the type's own value.", -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm));
            ObjectSchema schema = new ObjectSchema()
                .Required("kind", new StringSchema("door or window.", allowed: new[] { "door", "window" }))
                .Required("type", Schema.Name("Door or window type, \"Family: Type\" or the type name (from list_types kind=door / kind=window)."))
                .Required("openings", new ArraySchema("Openings to place.", opening, 1, ToolLimits.MaxOpenings));

            return new ToolSpec(
                ToolNames.PlaceDoorWindow,
                "Place doors or windows into existing straight or curved walls, in one undo step. Each opening is positioned by the "
                + "host wall id and the distance in mm from the wall's start point to the opening centre. Returns each opening's id, "
                + "actual position and sill height in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    TypeKind kind = Args.Str(args, "kind") == "door" ? TypeKind.Door : TypeKind.Window;
                    List<JsonValue> openings = args["openings"].Items.ToList();
                    return context =>
                    {
                        TypeInfo type = context.FindType(kind, Args.Str(args, "type"), "type", "Call list_types with kind=" + Args.Str(args, "kind") + ".");
                        var intent = new WriteIntent(ToolNames.PlaceDoorWindow, openings.Count, false,
                            "Đặt " + DrawTools.Count(openings.Count) + (kind == TypeKind.Door ? " cửa đi." : " cửa sổ."),
                            elementIds: openings.Select(o => o["wall_id"].AsInt64 ?? 0).Distinct().ToList());
                        WriteOutcome<List<CreatedInstance>> outcome = context.Write(intent, writer => context.Steps(openings, o => writer.PlaceOpening(new OpeningRequest
                        {
                            WallId = o["wall_id"].AsInt64 ?? 0,
                            OffsetAlongWall = context.Units.Mm(Args.Num(o, "offset_mm")),
                            SillHeight = Args.OptNum(o, "sill_height_mm").HasValue ? context.Units.Mm(Args.OptNum(o, "sill_height_mm")!.Value) : (double?)null,
                            TypeId = type.Id,
                        })));

                        JsonValue list = InstancesJson(context, outcome.Value);
                        for (int i = 0; i < openings.Count; i++)
                        {
                            list[i].Add("wall_id", openings[i]["wall_id"]).Add("offset_mm", openings[i]["offset_mm"]);
                        }

                        return DrawTools.Result(ToolNames.PlaceDoorWindow, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("type", type.FullName)
                            .Add(kind == TypeKind.Door ? "doors" : "windows", list));
                    };
                });
        }

        public static ToolSpec PlaceFamilyInstance()
        {
            ObjectSchema instance = new ObjectSchema("One instance.")
                .Required("x_mm", Schema.Coordinate("X coordinate in mm from the project's internal origin."))
                .Required("y_mm", Schema.Coordinate("Y coordinate in mm from the project's internal origin."))
                .Optional("offset_mm", Schema.Offset("Height offset from the level, in mm."))
                .Optional("rotation_deg", new NumberSchema("Rotation around the vertical axis in degrees, counter-clockwise.", -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg, defaultValue: 0));
            ObjectSchema schema = new ObjectSchema()
                .Required("family_type", Schema.Name("Family type, \"Family: Type\" or the type name (from list_types kind=family; must be placeable)."))
                .Required("level", Schema.Name("Level name (exact, from list_levels)."))
                .Required("instances", new ArraySchema("Instances to place.", instance, 1, ToolLimits.MaxInstances));

            return new ToolSpec(
                ToolNames.PlaceFamilyInstance,
                "Place instances of a level-based loadable family (furniture, equipment, generic models…) at points on a level, in one "
                + "undo step. Coordinates in mm from the project's internal origin. Doors and windows use place_door_window, columns use "
                + "place_columns. Hosted and work-plane-based families are not supported. Returns each instance's id and actual position in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<JsonValue> instances = args["instances"].Items.ToList();
                    return context =>
                    {
                        string name = Args.Str(args, "family_type")!;
                        RedirectSpecialKinds(context, name);
                        TypeInfo type = context.FindType(TypeKind.Family, name, "family_type", "Call list_types with kind=family.");
                        if (type.Placement != PlacementKind.OneLevel && type.Placement != PlacementKind.TwoLevels)
                        {
                            throw new ToolException("family_type: \"" + type.FullName + "\" is placed " + ReadTools.PlacementName(type.Placement)
                                + "; place_family_instance only places level-based families (placement one_level or two_levels). Nothing was changed.");
                        }

                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        var intent = new WriteIntent(ToolNames.PlaceFamilyInstance, instances.Count, false, "Đặt " + DrawTools.Count(instances.Count) + " family " + type.FullName + ".");
                        WriteOutcome<List<CreatedInstance>> outcome = context.Write(intent, writer => context.Steps(instances, i => writer.PlaceInstance(new InstanceRequest
                        {
                            Point = DrawTools.ToInternal(context, Args.PointMm(i)),
                            Rotation = context.Units.ToInternal(Args.Num(i, "rotation_deg"), Quantity.Angle),
                            TypeId = type.Id,
                            LevelId = level.Id,
                            Offset = context.Units.Mm(Args.Num(i, "offset_mm")),
                        })));

                        return DrawTools.Result(ToolNames.PlaceFamilyInstance, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("family_type", type.FullName)
                            .Add("instances", InstancesJson(context, outcome.Value)));
                    };
                });
        }

        private static void RedirectSpecialKinds(ToolContext context, string name)
        {
            foreach (KeyValuePair<TypeKind, string> pair in new[]
            {
                new KeyValuePair<TypeKind, string>(TypeKind.Door, "place_door_window (kind=door)"),
                new KeyValuePair<TypeKind, string>(TypeKind.Window, "place_door_window (kind=window)"),
                new KeyValuePair<TypeKind, string>(TypeKind.Column, "place_columns"),
            })
            {
                bool matches = context.Backend.GetTypes(pair.Key).Any(t =>
                    string.Equals(t.FullName, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.TypeName, name, StringComparison.OrdinalIgnoreCase));
                bool alsoFamily = context.Backend.GetTypes(TypeKind.Family).Any(t =>
                    string.Equals(t.FullName, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.TypeName, name, StringComparison.OrdinalIgnoreCase));
                if (matches && !alsoFamily)
                {
                    throw new ToolException("family_type: \"" + name + "\" is a " + ToolContext.KindName(pair.Key) + "; use " + pair.Value + " instead. Nothing was changed.");
                }
            }
        }

        private static JsonValue InstancesJson(ToolContext context, IReadOnlyList<CreatedInstance> created)
        {
            JsonValue list = JsonValue.NewArray();
            foreach (CreatedInstance instance in created)
            {
                JsonValue item = JsonValue.NewObject()
                    .Add("id", instance.Id)
                    .Add("location", Args.PointJson(context, instance.Location));
                if (instance.Height.HasValue)
                {
                    item.Add("height_mm", context.MmJson(instance.Height.Value));
                }

                if (instance.SillHeight.HasValue)
                {
                    item.Add("sill_height_mm", context.MmJson(instance.SillHeight.Value));
                }

                if (instance.HostName != null)
                {
                    item.Add("host", instance.HostName);
                }

                list.Append(item);
            }

            return list;
        }
    }
}
