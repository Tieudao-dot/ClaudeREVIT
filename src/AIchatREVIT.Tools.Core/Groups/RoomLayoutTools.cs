using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L2: <c>create_room_layout</c> (ghi). Dựng tường (có gộp tường chung), tuỳ chọn sàn và phòng từ DANH SÁCH PHÒNG
    /// chữ nhật, trong MỘT Transaction (một Ctrl+Z). Hình học ở <see cref="RoomLayoutGeometry"/> (không Revit). Số phần tử khai cho cổng
    /// an toàn là kế hoạch tạo mới do MÃ dựng (<see cref="WriteIntent.ForCreationPlan"/>): khách đồng ý một thẻ danh sách ("24 tường,
    /// 3 sàn, 9 phòng"), sau khi chạy <see cref="ToolContext.Write{T}"/> đối chiếu số thật với kế hoạch.
    /// </summary>
    internal static class RoomLayoutTools
    {
        public const string CreateRoomLayout = "create_room_layout";

        private static readonly string[] BasisNames = { "clear", "axis" };

        public static ToolSpec Create()
        {
            ObjectSchema room = new ObjectSchema("One rectangular room.")
                .Required("name", Schema.Name("Room name, unique in this call (other commands find rooms by name), for example \"Living room\"."))
                .Required("x_mm", Schema.Coordinate("X of the room's lower-left corner, in mm (see size_basis)."))
                .Required("y_mm", Schema.Coordinate("Y of the room's lower-left corner, in mm."))
                .Required("w_mm", Schema.PositiveLength("Room width along X, in mm.", ToolLimits.MaxCoordinateMm))
                .Required("h_mm", Schema.PositiveLength("Room depth along Y, in mm.", ToolLimits.MaxCoordinateMm));
            ObjectSchema schema = new ObjectSchema()
                .Optional("level", Schema.Name("Base level name (exact, from list_levels). Same as base_level; give one of them."))
                .Required("rooms", new ArraySchema("Rooms to build, rectangles in mm.", room, 1, ToolLimits.MaxLayoutRooms))
                .Optional("size_basis", new StringSchema("How the rectangles are measured: clear (default) = the empty space INSIDE the walls (net size); neighbouring rooms must then be "
                    + "one interior wall thickness apart. axis = wall centre lines; neighbouring rooms touch edge to edge.", allowed: BasisNames))
                .Optional("exterior_type", Schema.Name("Wall type for outer walls, \"Family: Type\" or type name (list_types kind=wall). Default: the project's default wall type."))
                .Optional("interior_type", Schema.Name("Wall type for walls between rooms. Default: same as exterior_type."))
                .Optional("floors", new BooleanSchema("Also create one floor per room (default false).", false))
                .Optional("floor_type", Schema.Name("Floor type (list_types kind=floor). Default: the project's default floor type."))
                .Optional("create_rooms", new BooleanSchema("Also place a Revit room in each rectangle (default true). Needed by place_openings_by_room and create_ceiling.", true));
            ZParameters.AddTo(schema);

            return new ToolSpec(
                CreateRoomLayout,
                "Prefer this over create_walls when you have a list of rooms. Builds the walls of a floor plan from rectangular rooms in one undo step: "
                + "a wall shared by two rooms is drawn once, outer walls and inner walls use their own types, collinear outer walls are merged, and with "
                + "size_basis=clear every room gets exactly the asked net size. Optionally adds a floor and a Revit room per room. Up to "
                + ToolContext.Text(ToolLimits.MaxLayoutRooms) + " rooms. The user is shown the planned counts and asked once. Returns every wall "
                + "(id, ends, kind, rooms) and the rooms; use the room names with place_openings_by_room and create_ceiling.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    ZParameters.Read(args);
                    string baseLevelName = DrawTools.BaseLevelName(args);
                    LayoutBasis basis = Args.Str(args, "size_basis") == "axis" ? LayoutBasis.Axis : LayoutBasis.Clear;
                    var rooms = new List<LayoutRoom>();
                    List<JsonValue> items = args["rooms"].Items.ToList();
                    for (int i = 0; i < items.Count; i++)
                    {
                        string name = Args.Str(items[i], "name")!;
                        string? problem = GridLabels.CheckName(name);
                        if (problem != null)
                        {
                            throw new ToolException("Invalid arguments: " + Args.Path("rooms", i) + ".name " + problem + ". Nothing was changed.");
                        }

                        rooms.Add(new LayoutRoom(name, Args.Num(items[i], "x_mm"), Args.Num(items[i], "y_mm"), Args.Num(items[i], "w_mm"), Args.Num(items[i], "h_mm")));
                    }

                    bool floors = Args.Bool(args, "floors", false);
                    bool placeRooms = Args.Bool(args, "create_rooms", true);
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(baseLevelName, "level");
                        TypeInfo exterior = context.FindType(TypeKind.Wall, Args.Str(args, "exterior_type"), "exterior_type", "Call list_types with kind=wall.");
                        TypeInfo interior = Args.Str(args, "interior_type") != null
                            ? context.FindType(TypeKind.Wall, Args.Str(args, "interior_type"), "interior_type", "Call list_types with kind=wall.")
                            : exterior;
                        double te = ThicknessMm(context, exterior, "exterior_type");
                        double ti = ThicknessMm(context, interior, "interior_type");
                        TypeInfo? floorType = floors ? context.FindType(TypeKind.Floor, Args.Str(args, "floor_type"), "floor_type", "Call list_types with kind=floor.") : null;
                        double baseOffset = context.Units.Mm(Args.Num(args, "base_offset_mm"));
                        DrawTools.VerticalExtent extent = DrawTools.ResolveExtent(context, args, level, baseOffset, "top_level");

                        LayoutResult layout = RoomLayoutGeometry.Compute(rooms, basis, te, ti);
                        var plan = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>("tường", layout.Walls.Count) };
                        if (floors)
                        {
                            plan.Add(new KeyValuePair<string, int>("sàn", rooms.Count));
                        }

                        if (placeRooms)
                        {
                            plan.Add(new KeyValuePair<string, int>("phòng", rooms.Count));
                        }

                        CreationPlan creation = CreationPlan.Create(plan);
                        var details = new List<string>
                        {
                            DrawTools.Count(rooms.Count) + " phòng: " + string.Join(", ", rooms.Take(8).Select(r => r.Name)) + (rooms.Count > 8 ? "…" : string.Empty),
                            "Tường ngoài " + exterior.FullName + (interior != exterior ? ", tường trong " + interior.FullName : string.Empty),
                        };
                        WriteIntent intent = WriteIntent.ForCreationPlan(CreateRoomLayout, creation, 0, false,
                            "Dựng mặt bằng " + DrawTools.Count(rooms.Count) + " phòng trên tầng " + level.Name + ".", details);

                        WriteOutcome<Built> outcome = context.Write(intent, writer =>
                        {
                            var built = new Built();
                            built.Walls.AddRange(context.Steps(layout.Walls, w => writer.CreateWall(new WallRequest
                            {
                                Start = DrawTools.ToInternal(context, w.Start),
                                End = DrawTools.ToInternal(context, w.End),
                                TypeId = (w.Exterior ? exterior : interior).Id,
                                LevelId = level.Id,
                                TopLevelId = extent.TopLevel?.Id,
                                Height = extent.Height,
                                BaseOffset = baseOffset,
                                TopOffset = extent.TopOffset,
                            })));

                            if (floorType != null)
                            {
                                foreach (LayoutAxisRect r in layout.Rooms)
                                {
                                    built.Floors.Add(writer.CreateFloor(new FloorRequest
                                    {
                                        Boundary = r.Corners.Select(p => DrawTools.ToInternal(context, p)).ToList(),
                                        TypeId = floorType.Id,
                                        LevelId = level.Id,
                                    }));
                                }
                            }

                            if (placeRooms)
                            {
                                for (int i = 0; i < layout.Rooms.Count; i++)
                                {
                                    Nc1CreatedRoom created = writer.Nc1CreateRoom(level.Id, DrawTools.ToInternal(context, layout.Rooms[i].Center), layout.Rooms[i].Name, null, i);
                                    if (created.Area <= 0)
                                    {
                                        throw new ToolException("Room \"" + layout.Rooms[i].Name + "\" is not enclosed by walls (Revit made a room with area 0). The whole command was rolled back; nothing "
                                            + "was changed. Check the walls with check_model or change the layout.");
                                    }

                                    built.Rooms.Add(created);
                                }
                            }

                            return built;
                        });

                        Built result = outcome.Value;
                        JsonValue wallList = JsonValue.NewArray();
                        for (int i = 0; i < result.Walls.Count; i++)
                        {
                            LayoutWall wall = layout.Walls[i];
                            CreatedWall made = result.Walls[i];
                            JsonValue item = JsonValue.NewObject()
                                .Add("id", made.Id)
                                .Add("start", DrawTools.PointMmJson(wall.Start))
                                .Add("end", DrawTools.PointMmJson(wall.End))
                                .Add("length_mm", context.MmJson(made.Length))
                                .Add("kind", wall.Exterior ? "exterior" : "interior")
                                .Add("rooms", JsonValue.ArrayOf(wall.Rooms.Select(r => layout.Rooms[r].Name).ToList()));
                            wallList.Append(item);
                        }

                        JsonValue roomList = JsonValue.NewArray();
                        for (int i = 0; i < layout.Rooms.Count; i++)
                        {
                            LayoutAxisRect r = layout.Rooms[i];
                            JsonValue item = JsonValue.NewObject()
                                .Add("name", r.Name)
                                .Add("axis_min", DrawTools.PointMmJson(new XY(r.MinX, r.MinY)))
                                .Add("axis_max", DrawTools.PointMmJson(new XY(r.MaxX, r.MaxY)));
                            if (i < result.Rooms.Count)
                            {
                                item.Add("room_id", result.Rooms[i].Id)
                                    .Add("area_m2", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(result.Rooms[i].Area, Quantity.Area), 3)));
                            }

                            if (i < result.Floors.Count)
                            {
                                item.Add("floor_id", result.Floors[i].Id);
                            }

                            roomList.Append(item);
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("created", JsonValue.NewObject().Add("walls", result.Walls.Count).Add("floors", result.Floors.Count).Add("rooms", result.Rooms.Count))
                            .Add("level", level.Name)
                            .Add("size_basis", basis == LayoutBasis.Axis ? "axis" : "clear")
                            .Add("exterior_type", exterior.FullName)
                            .Add("interior_type", interior.FullName)
                            .Add("height_source", extent.Source);
                        DrawTools.AddZ(context, body, level, baseOffset, result.Walls.Count > 0 ? result.Walls[0].Height : extent.Height, extent);
                        if (layout.Warnings.Count > 0)
                        {
                            body.Add("layout_notes", JsonValue.ArrayOf(layout.Warnings.ToList()));
                        }

                        body.Add("rooms", roomList).Add("walls", wallList);
                        if (placeRooms)
                        {
                            body.Add("next", "Use the room names with place_openings_by_room (doors, windows between rooms) and create_ceiling.");
                        }

                        return DrawTools.Result(CreateRoomLayout, outcome.Warnings, body);
                    };
                });
        }

        private static double ThicknessMm(ToolContext context, TypeInfo type, string path)
        {
            if (!type.Thickness.HasValue || type.Thickness.Value <= 0)
            {
                throw new ToolException(path + ": wall type \"" + type.FullName + "\" has no readable thickness, so the layout cannot be sized. Choose another type (list_types kind=wall). Nothing was changed.");
            }

            return context.Mm(type.Thickness.Value);
        }

        private sealed class Built
        {
            public List<CreatedWall> Walls { get; } = new List<CreatedWall>();

            public List<CreatedFloor> Floors { get; } = new List<CreatedFloor>();

            public List<Nc1CreatedRoom> Rooms { get; } = new List<Nc1CreatedRoom>();
        }
    }
}
