using System;
using System.Collections.Generic;
using System.Globalization;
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
                .Optional("offset_mm", new NumberSchema("Distance in mm along the wall from the wall's start point (see from) to the centre of the opening. Give this or at_point.", 0, ToolLimits.MaxCoordinateMm))
                .Optional("from", new StringSchema("Where offset_mm is measured from: start (default), end (from the wall's end point, towards the start) or center (from the wall's midpoint, towards the end; offset_mm 0 = centred).", allowed: new[] { "start", "end", "center" }))
                .Optional("at_point", Schema.Point("Alternative to offset_mm: a point in mm near the wall; the opening goes at the closest spot on the wall."))
                .Optional("sill_height_mm", new NumberSchema("Sill height in mm above the wall's base level. Default: the type's own value.", -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm))
                .Optional("flip_hand", new BooleanSchema("Mirror the hinge side after placing (default false).", false))
                .Optional("flip_facing", new BooleanSchema("Turn the opening's front face to the other side of the wall after placing, so a door swings the other way (default false).", false))
                .Optional("swing_toward_room", Schema.Name("Doors: name (or number, or id) of a room; the door opens towards the side of the wall where that room lies. Applied before flip_facing."));
            ObjectSchema schema = new ObjectSchema()
                .Required("kind", new StringSchema("door or window.", allowed: new[] { "door", "window" }))
                .Required("type", Schema.Name("Door or window type, \"Family: Type\" or the type name (from list_types kind=door / kind=window)."))
                .Required("openings", new ArraySchema("Openings to place.", opening, 1, ToolLimits.MaxOpenings));

            return new ToolSpec(
                ToolNames.PlaceDoorWindow,
                "Place doors or windows into existing straight or curved walls, in one undo step. Each opening is positioned by the "
                + "host wall id and the distance in mm from the wall's start point to the opening centre (or from the end, or at a point), and a door "
                + "can be turned to open towards a room. To place by rooms (\"between the kitchen and the hall\") use place_openings_by_room. "
                + "Returns each opening's id, actual position, sill height in mm, and facing / hand (unit vectors on the plan).",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    TypeKind kind = Args.Str(args, "kind") == "door" ? TypeKind.Door : TypeKind.Window;
                    List<JsonValue> openings = args["openings"].Items.ToList();
                    for (int i = 0; i < openings.Count; i++)
                    {
                        Args.ExactlyOne(openings[i], "offset_mm", "at_point");
                        if (kind == TypeKind.Window && (Args.Has(openings[i], "swing_toward_room") || Args.Bool(openings[i], "flip_hand", false)))
                        {
                            throw new ToolException("Invalid arguments: " + Args.Path("openings", i) + ": swing_toward_room and flip_hand are for doors only. Nothing was changed.");
                        }
                    }

                    return context =>
                    {
                        TypeInfo type = context.FindType(kind, Args.Str(args, "type"), "type", "Call list_types with kind=" + Args.Str(args, "kind") + ".");
                        IReadOnlyList<Lv1L2RoomBoundary>? rooms = null;
                        var requests = new List<OpeningRequest>();
                        var offsetsEcho = new List<JsonValue>();
                        for (int i = 0; i < openings.Count; i++)
                        {
                            JsonValue o = openings[i];
                            string path = Args.Path("openings", i);
                            long wallId = o["wall_id"].AsInt64 ?? 0;
                            Nc1OpeningHost? host = null;
                            string from = Args.Str(o, "from") ?? "start";
                            bool needsLine = Args.Has(o, "at_point") || from != "start" || Args.Has(o, "swing_toward_room");
                            if (needsLine)
                            {
                                host = context.Backend.Nc1DescribeHost(wallId);
                                if (host == null || host.Kind != Nc1HostKind.Wall || !host.IsStraightWall)
                                {
                                    throw new ToolException(path + ": from end / center, at_point and swing_toward_room need a straight wall, and " + (host == null ? "no wall " : "element ") + wallId.ToString(CultureInfo.InvariantCulture)
                                        + (host == null ? " exists" : " is not a straight wall") + ". Use offset_mm from the start, or check the id with get_selection. Nothing was changed.");
                                }
                            }

                            double offset;
                            if (Args.Has(o, "at_point"))
                            {
                                XY point = DrawTools.ToInternal(context, Args.PointMm(o["at_point"]));
                                double length = host!.Start.DistanceTo(host.End);
                                double dx = (host.End.X - host.Start.X) / length;
                                double dy = (host.End.Y - host.Start.Y) / length;
                                offset = ((point.X - host.Start.X) * dx) + ((point.Y - host.Start.Y) * dy);
                                if (offset < 0 || offset > length)
                                {
                                    throw new ToolException(path + ".at_point is " + ToolContext.Text(context.Mm(offset < 0 ? -offset : offset - length)) + " mm beyond the "
                                        + (offset < 0 ? "start" : "end") + " of wall " + wallId.ToString(CultureInfo.InvariantCulture) + " (" + ToolContext.Text(context.Mm(length))
                                        + " mm long). Choose a point alongside the wall. Nothing was changed.");
                                }
                            }
                            else
                            {
                                offset = context.Units.Mm(Args.Num(o, "offset_mm"));
                                if (from != "start")
                                {
                                    double length = host!.Start.DistanceTo(host.End);
                                    offset = from == "end" ? length - offset : (length / 2) + offset;
                                    if (offset < 0 || offset > length)
                                    {
                                        throw new ToolException(path + ".offset_mm: measured from the " + from + " it lands outside wall " + wallId.ToString(CultureInfo.InvariantCulture) + " ("
                                            + ToolContext.Text(context.Mm(length)) + " mm long). Nothing was changed.");
                                    }
                                }
                            }

                            XY? swing = null;
                            if (Args.Has(o, "swing_toward_room"))
                            {
                                rooms = rooms ?? context.Backend.Lv1L2RoomBoundaries(null);
                                Lv1L2RoomBoundary room = Lv1L2Support.FindRoom(rooms, Args.Str(o, "swing_toward_room")!, path + ".swing_toward_room");
                                XY centre = Centroid(room.OuterPoints);
                                double length = host!.Start.DistanceTo(host.End);
                                double nx = -(host.End.Y - host.Start.Y) / length;
                                double ny = (host.End.X - host.Start.X) / length;
                                double side = ((centre.X - host.Start.X) * nx) + ((centre.Y - host.Start.Y) * ny);
                                if (Math.Abs(side) < context.Units.Mm(ToolLimits.PointToleranceMm))
                                {
                                    throw new ToolException(path + ".swing_toward_room: room \"" + room.Name + "\" lies on the wall line, so there is no side to open towards. Nothing was changed.");
                                }

                                swing = new XY(side > 0 ? nx : -nx, side > 0 ? ny : -ny);
                            }

                            offsetsEcho.Add(Args.Has(o, "offset_mm") && from == "start" ? o["offset_mm"] : JsonValue.From(UnitConverterExtensions.Round(context.Mm(offset), 1)));
                            requests.Add(new OpeningRequest
                            {
                                WallId = wallId,
                                OffsetAlongWall = offset,
                                SillHeight = Args.OptNum(o, "sill_height_mm").HasValue ? context.Units.Mm(Args.OptNum(o, "sill_height_mm")!.Value) : (double?)null,
                                TypeId = type.Id,
                                FlipHand = Args.Bool(o, "flip_hand", false),
                                FlipFacing = Args.Bool(o, "flip_facing", false),
                                SwingToward = swing,
                            });
                        }

                        var intent = new WriteIntent(ToolNames.PlaceDoorWindow, openings.Count, false,
                            "Đặt " + DrawTools.Count(openings.Count) + (kind == TypeKind.Door ? " cửa đi." : " cửa sổ."),
                            elementIds: openings.Select(o => o["wall_id"].AsInt64 ?? 0).Distinct().ToList());
                        WriteOutcome<List<CreatedInstance>> outcome = context.Write(intent, writer => context.Steps(requests, r => writer.PlaceOpening(r)));

                        JsonValue list = InstancesJson(context, outcome.Value);
                        for (int i = 0; i < openings.Count; i++)
                        {
                            list[i].Add("wall_id", openings[i]["wall_id"]).Add("offset_mm", offsetsEcho[i]);
                            AddOrientation(list[i], outcome.Value[i]);
                        }

                        return DrawTools.Result(ToolNames.PlaceDoorWindow, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("type", type.FullName)
                            .Add(kind == TypeKind.Door ? "doors" : "windows", list));
                    };
                });
        }

        /// <summary>Đợt LV1 (L2): hướng mặt trước và tay nắm của cửa vừa đặt (véc-tơ đơn vị trên mặt bằng), nếu Revit đọc được.</summary>
        internal static void AddOrientation(JsonValue entry, CreatedInstance made)
        {
            if (made.Facing.HasValue)
            {
                entry.Add("facing", UnitVector(made.Facing.Value));
            }

            if (made.Hand.HasValue)
            {
                entry.Add("hand", UnitVector(made.Hand.Value));
            }
        }

        private static JsonValue UnitVector(XY v) => JsonValue.NewObject()
            .Add("x", JsonValue.From(UnitConverterExtensions.Round(v.X, 3)))
            .Add("y", JsonValue.From(UnitConverterExtensions.Round(v.Y, 3)));

        private static XY Centroid(IReadOnlyList<XY> points)
        {
            double x = 0;
            double y = 0;
            foreach (XY p in points)
            {
                x += p.X;
                y += p.Y;
            }

            return points.Count == 0 ? new XY(0, 0) : new XY(x / points.Count, y / points.Count);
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
