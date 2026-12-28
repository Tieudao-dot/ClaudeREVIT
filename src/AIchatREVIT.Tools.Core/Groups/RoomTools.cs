using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N1 (09/12/2026): tạo phòng kèm diện tích và đọc phòng. Đăng ký ở <see cref="ToolGroups"/> (<c>// nc1</c>).
    /// <list type="bullet">
    /// <item><c>create_rooms</c> (ghi): đặt phòng tại các điểm trên một tầng. Vùng không kín (Revit tạo phòng diện tích 0) hay điểm
    /// đã có phòng thì từ chối cả lệnh, mô hình không đổi (điểm Đ7 của kế hoạch, theo đề xuất).</item>
    /// <item><c>list_rooms</c> (chỉ đọc): id, tên, số, tầng, diện tích m², chu vi mm, trạng thái. Lệnh <c>list_elements</c> của bước
    /// test tổng thể không có nhóm phòng, nên lệnh này cần riêng. Các đợt sau đọc phòng qua lệnh này (N4 gắn tag phòng theo id;
    /// N5 đọc phòng theo cách riêng của mình, bàn giao <c>docs/ban-giao/nc1.md</c>).</item>
    /// </list>
    /// </summary>
    internal static class RoomTools
    {
        public const string CreateRooms = "create_rooms";
        public const string ListRooms = "list_rooms";

        /// <summary>Trạng thái phòng trong kết quả <c>list_rooms</c> (chữ Claude đọc).</summary>
        public const string StatusEnclosed = "enclosed";
        public const string StatusNotEnclosed = "not_enclosed";
        public const string StatusNotPlaced = "not_placed";

        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật, như list_elements).</summary>
        private const int ResultReserveChars = 2000;

        public static readonly IToolGroup Group = new ToolGroup(
            "nc1-room",
            new ToolEntry(CreateRooms, "Tạo phòng", Create),
            new ToolEntry(ListRooms, "Liệt kê phòng", List));

        private static ToolSpec Create()
        {
            ObjectSchema room = new ObjectSchema("One room to place.")
                .Required("point", Schema.Point("A point inside the enclosed area (between room-bounding walls) where the room goes, in mm."))
                .Optional("name", Schema.Name("Room name, for example \"Bedroom\". Default: Revit's default name (\"Room\")."))
                .Optional("number", Schema.Name("Room number, for example \"101\". Default: Revit numbers the room automatically."));
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Level name (exact, from list_levels)."))
                .Optional("rooms", new ArraySchema("Rooms to place, one point each (each in a different enclosed area). Give this or auto.", room, 1, ToolLimits.MaxRooms))
                .Optional("auto", new BooleanSchema("true: a room in EVERY enclosed area of the level that has none (default names) instead of listing points.", false));

            return new ToolSpec(
                CreateRooms,
                "Place rooms on a level at points in mm (or auto=true: every enclosed area without a room), in one undo step. Each point must lie inside an area fully enclosed by "
                + "room-bounding walls; if any point is in an open area, or in an area that already has a room, the whole command is refused "
                + "and nothing changes (the error names the point). Returns each room's id, name, number, area in m2 and perimeter in mm as "
                + "computed by Revit.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "rooms", "auto");
                    if (Args.Has(args, "auto") && !Args.Bool(args, "auto", false))
                    {
                        throw new ToolException("Invalid arguments: auto is false; give rooms (points) instead, or auto=true. Nothing was changed.");
                    }

                    bool auto = Args.Has(args, "auto");
                    var requests = new List<RoomRequest>();
                    var numbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    List<JsonValue> items = auto ? new List<JsonValue>() : args["rooms"].Items.ToList();
                    for (int i = 0; i < items.Count; i++)
                    {
                        string path = Args.Path("rooms", i);
                        string? name = Args.Str(items[i], "name");
                        string? number = Args.Str(items[i], "number");
                        CheckText(name, path + ".name");
                        CheckText(number, path + ".number");
                        if (number != null && !numbers.Add(number))
                        {
                            throw new ToolException("Invalid arguments: " + path + ".number \"" + number + "\" is used twice in this call. Room numbers must be "
                                + "unique. Nothing was changed.");
                        }

                        XY point = Args.PointMm(items[i]["point"]);
                        for (int j = 0; j < requests.Count; j++)
                        {
                            if (requests[j].PointMm.DistanceTo(point) < ToolLimits.PointToleranceMm)
                            {
                                throw new ToolException("Invalid arguments: " + path + ".point is the same as " + Args.Path("rooms", j) + ".point; one point "
                                    + "places one room. Nothing was changed.");
                            }
                        }

                        requests.Add(new RoomRequest(point, name, number));
                    }

                    string levelName = Args.Str(args, "level")!;
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(levelName, "level");
                        WriteIntent intent;
                        if (auto)
                        {
                            // Đợt LV1 (L2): phòng cho mọi vùng kín chưa có phòng. Số phòng đếm trước (PlanTopology) và khai cho cổng như
                            // kế hoạch tạo mới; sau khi chạy ToolContext.Write đối chiếu số phần tử thật với số này.
                            int? open = context.Backend.Lv1L2CountOpenRoomCircuits(level.Id);
                            if (!open.HasValue)
                            {
                                throw new ToolException("auto: Revit could not count the enclosed areas of " + level.Name + ". Give rooms (one point inside each area) instead. Nothing was changed.");
                            }

                            if (open.Value == 0)
                            {
                                return JsonValue.NewObject()
                                    .Add("created", 0)
                                    .Add("level", level.Name)
                                    .Add("rooms", JsonValue.NewArray())
                                    .Add("note", "Every enclosed area on " + level.Name + " already has a room (or the walls enclose no area). Nothing was changed.");
                            }

                            intent = WriteIntent.ForCreationPlan(CreateRooms, CreationPlan.Of(("phòng", open.Value)), 0, false,
                                "Tạo phòng cho " + DrawTools.Count(open.Value) + " vùng kín trên tầng " + level.Name + ".");
                        }
                        else
                        {
                            IReadOnlyList<Nc1RoomInfo> existing = context.Backend.Nc1ListRooms();
                            for (int i = 0; i < requests.Count; i++)
                            {
                                RoomRequest request = requests[i];
                                string path = Args.Path("rooms", i);
                                if (request.Number != null && existing.FirstOrDefault(r => string.Equals(r.Number, request.Number, StringComparison.OrdinalIgnoreCase)) is Nc1RoomInfo same)
                                {
                                    throw new ToolException(path + ".number: room " + same.Id + " (\"" + same.Name + "\") already has number \"" + same.Number
                                        + "\". Choose another number or leave it out so Revit numbers the room. Nothing was changed.");
                                }

                                request.Point = DrawTools.ToInternal(context, request.PointMm);
                                if (context.Backend.Nc1RoomAt(level.Id, request.Point) is Nc1RoomInfo there)
                                {
                                    throw new ToolException(path + ".point " + PointText(request.PointMm) + " is inside room " + there.Id + " (\"" + there.Name + "\", number "
                                        + there.Number + ") on " + level.Name + ". One enclosed area holds one room; pick a point in another area, or call list_rooms. "
                                        + "Nothing was changed.");
                                }
                            }

                            intent = new WriteIntent(CreateRooms, requests.Count, false,
                                "Tạo " + DrawTools.Count(requests.Count) + " phòng trên tầng " + level.Name + ".");
                        }

                        int skipped = 0;
                        WriteOutcome<List<Nc1CreatedRoom>> outcome = context.Write(intent, writer =>
                        {
                            if (auto)
                            {
                                // Lỗi dùng thử S9: lớp Revit đã bỏ phòng diện tích 0 do chính lần này sinh ra.
                                AutoRooms result = writer.Lv1L2CreateRoomsAuto(level.Id);
                                List<Nc1CreatedRoom> made = result.Rooms.ToList();
                                skipped = result.Skipped;
                                Nc1CreatedRoom? openRoom = made.FirstOrDefault(r => r.Area <= 0);
                                if (openRoom != null || (made.Count == 0 && skipped > 0))
                                {
                                    throw new ToolException("Revit made no usable room: " + (openRoom != null ? "room " + openRoom.Id + " has area 0" : "every room it made had area 0")
                                        + " (not enclosed). The whole command was rolled back; nothing was changed. Close the gaps in the walls first (check_model).");
                                }

                                return made;
                            }

                            return context.Steps(requests, (r, i) =>
                            {
                                Nc1CreatedRoom created = writer.Nc1CreateRoom(level.Id, r.Point, r.Name, r.Number, i);

                                // Điểm Đ7 giữ ở cả lớp lệnh (không chỉ dựa vào lớp Revit): phòng diện tích 0 là vùng hở, rollback cả lệnh.
                                if (created.Area <= 0)
                                {
                                    throw new ToolException(Args.Path("rooms", i) + ".point " + PointText(r.PointMm) + " is not inside an area fully enclosed by "
                                        + "room-bounding walls (Revit made a room with area 0 there). The whole command was rolled back; nothing was changed. Close "
                                        + "the gaps between the walls around that area, or pick a point inside a closed area.");
                                }

                                return created;
                            });
                        });

                        JsonValue rooms = JsonValue.NewArray();
                        double totalArea = 0;
                        foreach (Nc1CreatedRoom created in outcome.Value)
                        {
                            double area = context.Units.FromInternal(created.Area, Quantity.Area);
                            totalArea += area;
                            rooms.Append(JsonValue.NewObject()
                                .Add("id", created.Id)
                                .Add("name", created.Name)
                                .Add("number", created.Number)
                                .Add("area_m2", JsonValue.From(UnitConverterExtensions.Round(area, 3)))
                                .Add("perimeter_mm", context.MmJson(created.Perimeter))
                                .Add("location", Args.PointJson(context, created.Location)));
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name);
                        if (auto)
                        {
                            body.Add("auto", true);
                        }

                        if (skipped > 0)
                        {
                            body.Add("skipped_not_enclosed", skipped)
                                .Add("skipped_note", DrawTools.Count(skipped) + " enclosed area(s) gave a room with area 0 and were left without a room. Tell the user; "
                                    + "check_model helps find gaps in the walls.");
                        }

                        return DrawTools.Result(CreateRooms, outcome.Warnings, body
                            .Add("total_area_m2", JsonValue.From(UnitConverterExtensions.Round(totalArea, 3)))
                            .Add("rooms", rooms)
                            .Add("note", "Areas and perimeters are as computed by Revit (room boundaries follow the project's room area settings)."));
                    };
                });
        }

        private static ToolSpec List()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("level", Schema.Name("Only rooms on this level (exact name from list_levels)."))
                .Optional("limit", new NumberSchema("Maximum number of rooms to return.", 1, ToolLimits.MaxListElements, integer: true, defaultValue: ToolLimits.DefaultListElements))
                .Optional("offset", new NumberSchema("Skip this many rooms first (to read the next page; the list is ordered by id).", 0, int.MaxValue / 2, integer: true, defaultValue: 0))
                .Optional("with_boundary", new BooleanSchema("Also give boundary polygon in mm (inner wall faces), surrounding wall ids and neighbouring room names (default false; much longer).", false));

            return new ToolSpec(
                ListRooms,
                "List the rooms in the model, ordered by id: id, name, number, level, area in m2, perimeter in mm, location point in mm, "
                + "and status: enclosed, not_enclosed (placed in an open area, area 0) or not_placed (in the project but without a location). "
                + "Use it to find room ids and areas. Read-only.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    string? levelName = Args.Str(args, "level");
                    int limit = Args.Int(args, "limit", ToolLimits.DefaultListElements);
                    int offset = Args.Int(args, "offset", 0);
                    bool withBoundary = Args.Bool(args, "with_boundary", false);
                    return context =>
                    {
                        LevelInfo? level = levelName != null ? context.FindLevel(levelName, "level") : null;
                        List<Nc1RoomInfo> all = context.Backend.Nc1ListRooms()
                            .Where(r => level == null || r.LevelId == level.Id)
                            .OrderBy(r => r.Id)
                            .ToList();
                        JsonValue items = JsonValue.NewArray();
                        int length = 0;
                        int[] counts = new int[3];
                        foreach (Nc1RoomInfo room in all)
                        {
                            counts[StatusIndex(room)]++;
                        }

                        IReadOnlyList<Lv1L2RoomBoundary> boundaries = withBoundary ? context.Backend.Lv1L2RoomBoundaries(level?.Id) : new Lv1L2RoomBoundary[0];
                        foreach (Nc1RoomInfo room in all.Skip(offset).Take(limit))
                        {
                            JsonValue item = RoomJson(context, room);
                            if (withBoundary)
                            {
                                AddBoundary(context, item, room, boundaries);
                            }

                            length += item.ToJson().Length + 1;
                            if (length > ToolLimits.MaxResultChars - ResultReserveChars)
                            {
                                break;
                            }

                            items.Append(item);
                        }

                        int shownEnd = Math.Min(all.Count, offset) + items.Count;
                        JsonValue result = JsonValue.NewObject()
                            .Add("total", all.Count)
                            .Add("enclosed", counts[0])
                            .Add("not_enclosed", counts[1])
                            .Add("not_placed", counts[2])
                            .Add("offset", offset)
                            .Add("returned", items.Count)
                            .Add("rooms", items)
                            .Add("units", "Areas in m2; lengths and coordinates in millimetres (mm) from the project's internal origin.");
                        if (all.Count > shownEnd)
                        {
                            result.Add("note", DrawTools.Count(all.Count - shownEnd) + " more rooms are not listed. Call list_rooms again with offset="
                                + DrawTools.Count(shownEnd) + " for the next page, or filter by level.");
                        }
                        else if (all.Count == 0)
                        {
                            result.Add("note", level != null ? "No rooms on " + level.Name + "." : "The model has no rooms.");
                        }

                        return result;
                    };
                });
        }

        private static JsonValue RoomJson(ToolContext context, Nc1RoomInfo room)
        {
            JsonValue item = JsonValue.NewObject()
                .Add("id", room.Id)
                .Add("name", room.Name)
                .Add("number", room.Number);
            if (room.LevelName != null)
            {
                item.Add("level", room.LevelName);
            }

            item.Add("status", Status(room))
                .Add("area_m2", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(room.Area, Quantity.Area), 3)))
                .Add("perimeter_mm", context.MmJson(room.Perimeter));
            if (room.Location.HasValue)
            {
                item.Add("location", Args.PointJson(context, room.Location.Value));
            }

            if (room.Phase != null)
            {
                item.Add("phase", room.Phase);
            }

            return item;
        }

        /// <summary>Đợt LV1 (L2): biên (mm, mép trong tường, bỏ đỉnh thẳng hàng), id tường bao quanh, tên các phòng kề (chung tường). Phòng không kín thì không có biên.</summary>
        private static void AddBoundary(ToolContext context, JsonValue item, Nc1RoomInfo room, IReadOnlyList<Lv1L2RoomBoundary> boundaries)
        {
            Lv1L2RoomBoundary? boundary = boundaries.FirstOrDefault(b => b.Id == room.Id);
            if (boundary == null)
            {
                item.Add("boundary_note", "no boundary: the room is not enclosed");
                return;
            }

            List<XY> points = RoomSideGeometry.SimplifyPolygon(boundary.OuterPoints.Select(p => new XY(context.Mm(p.X), context.Mm(p.Y))).ToList(), ToolLimits.MaxRoomBoundaryPoints, out bool truncated);
            JsonValue list = JsonValue.NewArray();
            foreach (XY p in points)
            {
                JsonValue pair = JsonValue.NewArray();
                pair.Append(JsonValue.From(p.X));
                pair.Append(JsonValue.From(p.Y));
                list.Append(pair);
            }

            item.Add("boundary_mm", list);
            if (truncated)
            {
                item.Add("boundary_truncated", true);
            }

            var walls = new HashSet<long>(boundary.Outer.Where(s => s.WallId.HasValue).Select(s => s.WallId!.Value));
            item.Add("wall_ids", Args.Ids(walls.OrderBy(w => w)));
            List<string> neighbours = boundaries
                .Where(b => b.Id != boundary.Id && b.LevelId == boundary.LevelId && b.Outer.Any(s => s.WallId.HasValue && walls.Contains(s.WallId.Value)))
                .Select(b => b.Name).Distinct().ToList();
            item.Add("neighbors", JsonValue.ArrayOf(neighbours));
        }

        /// <summary>Trạng thái phòng: chưa đặt (không có vị trí), không kín (có vị trí, diện tích 0), kín.</summary>
        public static string Status(Nc1RoomInfo room) => room.IsPlaced ? (room.Area > 0 ? StatusEnclosed : StatusNotEnclosed) : StatusNotPlaced;

        private static int StatusIndex(Nc1RoomInfo room) => room.IsPlaced ? (room.Area > 0 ? 0 : 1) : 2;

        private static void CheckText(string? text, string path)
        {
            if (text == null)
            {
                return;
            }

            if (text.Length == 0 || text.Any(char.IsControl))
            {
                throw new ToolException("Invalid arguments: " + path + " must be plain text without control characters. Nothing was changed.");
            }
        }

        private static string PointText(XY mm) => "(" + ToolContext.Text(mm.X) + ", " + ToolContext.Text(mm.Y) + ") mm";

        private sealed class RoomRequest
        {
            public RoomRequest(XY pointMm, string? name, string? number)
            {
                PointMm = pointMm;
                Name = name;
                Number = number;
            }

            public XY PointMm { get; }

            public string? Name { get; }

            public string? Number { get; }

            /// <summary>Đơn vị nội bộ (đổi trên luồng chính).</summary>
            public XY Point { get; set; }
        }
    }
}
