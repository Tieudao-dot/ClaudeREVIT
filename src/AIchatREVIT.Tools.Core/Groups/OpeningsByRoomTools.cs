using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Tra phòng và tường dùng chung cho các lệnh theo phòng của luồng L2 (<c>place_openings_by_room</c>, <c>create_ceiling</c>, <c>resolve_points</c>, <c>place_door_window</c>).</summary>
    internal static class Lv1L2Support
    {
        /// <summary>
        /// Tìm phòng theo tên (không phân biệt hoa thường), rồi theo số phòng, rồi theo id. Trùng tên thì báo lỗi kèm số và id để chọn.
        /// </summary>
        public static Lv1L2RoomBoundary FindRoom(IReadOnlyList<Lv1L2RoomBoundary> rooms, string text, string path)
        {
            string wanted = text.Trim();
            List<Lv1L2RoomBoundary> byName = rooms.Where(r => string.Equals(r.Name, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byName.Count == 1)
            {
                return byName[0];
            }

            if (byName.Count > 1)
            {
                throw new ToolException(path + ": " + byName.Count.ToString(CultureInfo.InvariantCulture) + " rooms are called \"" + wanted + "\": "
                    + string.Join(", ", byName.Select(r => "number \"" + r.Number + "\" (id " + r.Id.ToString(CultureInfo.InvariantCulture) + ")"))
                    + ". Use the room number or id instead, or rename one with set_parameter. Nothing was changed.");
            }

            List<Lv1L2RoomBoundary> byNumber = rooms.Where(r => string.Equals(r.Number, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byNumber.Count == 1)
            {
                return byNumber[0];
            }

            if (long.TryParse(wanted, NumberStyles.None, CultureInfo.InvariantCulture, out long id) && rooms.FirstOrDefault(r => r.Id == id) is Lv1L2RoomBoundary byId)
            {
                return byId;
            }

            throw new ToolException(path + ": no enclosed, placed room \"" + wanted + "\" on this level. "
                + (rooms.Count == 0
                    ? "The level has no enclosed rooms: create them with create_rooms (or create_room_layout) first."
                    : "Rooms here: " + ToolErrors.ListNames(rooms.Select(r => r.Name).Distinct().ToList()) + ".") + " Nothing was changed.");
        }

        /// <summary>Đường định vị tường thẳng theo id (nhớ kết quả trong một lần gọi lệnh).</summary>
        public static RoomSideGeometry.WallLine WallLines(ToolContext context)
        {
            var cache = new Dictionary<long, (XY, XY)?>();
            return id =>
            {
                if (!cache.TryGetValue(id, out (XY, XY)? line))
                {
                    Nc1OpeningHost? host = context.Backend.Nc1DescribeHost(id);
                    line = host != null && host.Kind == Nc1HostKind.Wall && host.IsStraightWall ? (host.Start, host.End) : ((XY, XY)?)null;
                    cache[id] = line;
                }

                return line;
            };
        }

        public static string CompassName(PlanCompass compass)
        {
            switch (compass)
            {
                case PlanCompass.North: return "N";
                case PlanCompass.East: return "E";
                case PlanCompass.South: return "S";
                default: return "W";
            }
        }

        public static PlanCompass? ParseCompass(string text)
        {
            switch (text.Trim().ToUpperInvariant())
            {
                case "N": return PlanCompass.North;
                case "E": return PlanCompass.East;
                case "S": return PlanCompass.South;
                case "W": return PlanCompass.West;
                default: return null;
            }
        }
    }

    /// <summary>
    /// Đợt LV1, luồng L2: <c>place_openings_by_room</c> (ghi). Đặt cửa đi / cửa sổ theo quan hệ giữa các phòng ("giữa A và B", "tường
    /// ngoài của A", "phía bắc của A"), ở giữa hoặc cách góc, kèm chiều mở. Đọc biên phòng và tường bao từ Revit (<see cref="IRevitBackend.Lv1L2RoomBoundaries"/>),
    /// tính chỗ đặt bằng <see cref="RoomSideGeometry"/>, rồi đặt từng cửa như <c>place_door_window</c>.
    /// </summary>
    internal static class OpeningsByRoomTools
    {
        public const string PlaceOpeningsByRoom = "place_openings_by_room";

        private static readonly Regex AtPattern = new Regex(@"^(center|(left|right):\s*(-?[0-9]+(\.[0-9]+)?))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static ToolSpec Create()
        {
            ObjectSchema item = new ObjectSchema("One door or window.")
                .Required("kind", new StringSchema("door or window.", allowed: new[] { "door", "window" }))
                .Required("type", Schema.Name("Door or window type, \"Family: Type\" or the type name (list_types kind=door / window)."))
                .Required("room", Schema.Name("Room name (or number, or id) the opening belongs to."))
                .Required("wall", new StringSchema("Which wall of the room: between:<other room> (the wall the two rooms share), exterior (the longest wall that touches no other room), "
                    + "exterior:N / E / S / W (the longest such wall facing that compass side; N is +Y), side:N / E / S / W (the longest wall of the room facing that side, shared or not).", 1, ToolLimits.MaxNameLength))
                .Optional("at", new StringSchema("Where along that wall: center (default), left:<mm> or right:<mm> = distance in mm from the left / right end of that wall span to the opening's centre, "
                    + "seen from inside the room.", 1, ToolLimits.MaxNameLength))
                .Optional("swing_into", new StringSchema("Doors only: a room name the door opens into (room or the other room of between:), or inside / outside (relative to room). Default: Revit's default.", 1, ToolLimits.MaxNameLength))
                .Optional("sill_height_mm", new NumberSchema("Sill height in mm above the level. Default: the type's own value.", -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm))
                .Optional("flip_hand", new BooleanSchema("Mirror the door's hinge side after placing (default false).", false));
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Level name (exact, from list_levels) the rooms are on."))
                .Required("items", new ArraySchema("Openings to place.", item, 1, ToolLimits.MaxRoomOpenings));

            return new ToolSpec(
                PlaceOpeningsByRoom,
                "Prefer this over place_door_window when the user describes doors and windows by rooms (\"a door between the kitchen and the living room\", "
                + "\"a window on the north wall of the bedroom\"). The rooms must already exist as enclosed Revit rooms (create_room_layout or create_rooms). "
                + "Finds the wall, places each opening centred or at a distance from a corner, and can choose which room a door opens into, all in one undo "
                + "step. Returns each opening's id, wall id, offset along the wall, position and facing.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    var plans = new List<ItemPlan>();
                    List<JsonValue> items = args["items"].Items.ToList();
                    for (int i = 0; i < items.Count; i++)
                    {
                        plans.Add(ReadItem(items[i], Args.Path("items", i)));
                    }

                    return context =>
                    {
                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        IReadOnlyList<Lv1L2RoomBoundary> rooms = context.Backend.Lv1L2RoomBoundaries(level.Id);
                        RoomSideGeometry.WallLine wallLine = Lv1L2Support.WallLines(context);
                        var runs = new Dictionary<long, List<RoomWallRun>>();
                        List<RoomWallRun> RunsOf(Lv1L2RoomBoundary room)
                        {
                            if (!runs.TryGetValue(room.Id, out List<RoomWallRun>? list))
                            {
                                list = RoomSideGeometry.Runs(room, wallLine);
                                runs[room.Id] = list;
                            }

                            return list;
                        }

                        double clearance = context.Units.Mm(ToolLimits.OpeningEdgeClearanceMm);
                        Func<double, string> text = v => ToolContext.Text(context.Mm(v));
                        var resolved = new List<Resolved>();
                        var types = new Dictionary<string, TypeInfo>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < plans.Count; i++)
                        {
                            ItemPlan plan = plans[i];
                            string path = Args.Path("items", i);
                            TypeKind kind = plan.Kind == "door" ? TypeKind.Door : TypeKind.Window;
                            string typeKey = plan.Kind + "|" + plan.Type;
                            if (!types.TryGetValue(typeKey, out TypeInfo? type))
                            {
                                type = context.FindType(kind, plan.Type, path + ".type", "Call list_types with kind=" + plan.Kind + ".");
                                types[typeKey] = type;
                            }

                            Lv1L2RoomBoundary room = Lv1L2Support.FindRoom(rooms, plan.Room, path + ".room");
                            List<RoomWallRun> roomRuns = RunsOf(room);
                            Lv1L2RoomBoundary? other = null;
                            RoomWallRun run;
                            double from;
                            double to;
                            try
                            {
                                (run, from, to, other) = PickWall(context, plan, path, room, roomRuns, rooms, RunsOf);
                            }
                            catch (ToolException e) when (!e.Message.EndsWith("Nothing was changed.", StringComparison.Ordinal))
                            {
                                throw new ToolException(path + ".wall: " + e.Message + " Nothing was changed.");
                            }

                            OpeningSite site;
                            try
                            {
                                site = RoomSideGeometry.Site(run, from, to, plan.FromLeft, plan.FromRight, clearance, text);
                            }
                            catch (ToolException e)
                            {
                                throw new ToolException(path + ".at: " + e.Message + " Nothing was changed.");
                            }

                            XY? swing = null;
                            if (plan.SwingInto != null)
                            {
                                swing = Swing(plan, path, room, other, run);
                            }

                            resolved.Add(new Resolved(plan, type, room, other, site, swing));
                        }

                        var intent = new WriteIntent(PlaceOpeningsByRoom, resolved.Count, false,
                            "Đặt " + DrawTools.Count(resolved.Count) + " cửa theo phòng trên tầng " + level.Name + ".",
                            elementIds: resolved.Select(r => r.Site.WallId).Distinct().ToList());
                        WriteOutcome<List<CreatedInstance>> outcome = context.Write(intent, writer => context.Steps(resolved, r => writer.PlaceOpening(new OpeningRequest
                        {
                            WallId = r.Site.WallId,
                            OffsetAlongWall = r.Site.OffsetAlongWall,
                            SillHeight = r.Plan.SillMm.HasValue ? context.Units.Mm(r.Plan.SillMm.Value) : (double?)null,
                            TypeId = r.Type.Id,
                            FlipHand = r.Plan.FlipHand,
                            SwingToward = r.Swing,
                        })));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < resolved.Count; i++)
                        {
                            Resolved r = resolved[i];
                            CreatedInstance made = outcome.Value[i];
                            JsonValue entry = JsonValue.NewObject()
                                .Add("id", made.Id)
                                .Add("kind", r.Plan.Kind)
                                .Add("type", r.Type.FullName)
                                .Add("room", r.Room.Name);
                            if (r.Other != null)
                            {
                                entry.Add("between", JsonValue.ArrayOf(new List<string> { r.Room.Name, r.Other.Name }));
                            }

                            entry.Add("wall_id", r.Site.WallId)
                                .Add("offset_mm", context.MmJson(r.Site.OffsetAlongWall))
                                .Add("location", Args.PointJson(context, made.Location));
                            if (made.SillHeight.HasValue)
                            {
                                entry.Add("sill_height_mm", context.MmJson(made.SillHeight.Value));
                            }

                            PlaceTools.AddOrientation(entry, made);
                            list.Append(entry);
                        }

                        return DrawTools.Result(PlaceOpeningsByRoom, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("openings", list));
                    };
                });
        }

        private static ItemPlan ReadItem(JsonValue item, string path)
        {
            var plan = new ItemPlan
            {
                Kind = Args.Str(item, "kind")!,
                Type = Args.Str(item, "type")!,
                Room = Args.Str(item, "room")!,
                Wall = Args.Str(item, "wall")!,
                SwingInto = Args.Str(item, "swing_into"),
                SillMm = Args.OptNum(item, "sill_height_mm"),
                FlipHand = Args.Bool(item, "flip_hand", false),
            };
            if (plan.Kind != "door" && (plan.SwingInto != null || plan.FlipHand))
            {
                throw new ToolException("Invalid arguments: " + path + ": swing_into and flip_hand are for doors only. Nothing was changed.");
            }

            string at = Args.Str(item, "at") ?? "center";
            Match match = AtPattern.Match(at);
            if (!match.Success)
            {
                throw new ToolException("Invalid arguments: " + path + ".at \"" + at + "\" is not center, left:<mm> or right:<mm> (for example left:600). Nothing was changed.");
            }

            if (match.Groups[2].Success)
            {
                double distance = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                if (distance < 0)
                {
                    throw new ToolException("Invalid arguments: " + path + ".at distance must not be negative. Nothing was changed.");
                }

                if (string.Equals(match.Groups[2].Value, "left", StringComparison.OrdinalIgnoreCase))
                {
                    plan.FromLeft = distance;
                }
                else
                {
                    plan.FromRight = distance;
                }
            }

            string wall = plan.Wall;
            if (!(wall.StartsWith("between:", StringComparison.OrdinalIgnoreCase) || string.Equals(wall, "exterior", StringComparison.OrdinalIgnoreCase)
                || wall.StartsWith("exterior:", StringComparison.OrdinalIgnoreCase) || wall.StartsWith("side:", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ToolException("Invalid arguments: " + path + ".wall \"" + wall + "\" is not between:<room>, exterior, exterior:<N|E|S|W> or side:<N|E|S|W>. Nothing was changed.");
            }

            if (wall.IndexOf(':') >= 0 && !wall.StartsWith("between:", StringComparison.OrdinalIgnoreCase) && Lv1L2Support.ParseCompass(wall.Substring(wall.IndexOf(':') + 1)) == null)
            {
                throw new ToolException("Invalid arguments: " + path + ".wall \"" + wall + "\": the side must be N, E, S or W. Nothing was changed.");
            }

            return plan;
        }

        private static (RoomWallRun Run, double From, double To, Lv1L2RoomBoundary? Other) PickWall(ToolContext context, ItemPlan plan, string path, Lv1L2RoomBoundary room,
            List<RoomWallRun> roomRuns, IReadOnlyList<Lv1L2RoomBoundary> rooms, Func<Lv1L2RoomBoundary, List<RoomWallRun>> runsOf)
        {
            if (roomRuns.Count == 0)
            {
                throw new ToolException("room \"" + room.Name + "\" has no straight wall boundary Revit could report (its boundary is made of curved walls or room separation lines).");
            }

            string wall = plan.Wall;
            if (wall.StartsWith("between:", StringComparison.OrdinalIgnoreCase))
            {
                Lv1L2RoomBoundary other = Lv1L2Support.FindRoom(rooms, wall.Substring("between:".Length), path + ".wall");
                if (other.Id == room.Id)
                {
                    throw new ToolException("a room cannot be between itself and itself.");
                }

                (RoomWallRun RunA, double From, double To)? shared = RoomSideGeometry.SharedSpan(roomRuns, runsOf(other));
                if (shared == null)
                {
                    List<string> neighbours = rooms.Where(r => r.Id != room.Id && RoomSideGeometry.SharedSpan(roomRuns, runsOf(r)) != null).Select(r => r.Name).ToList();
                    throw new ToolException("rooms \"" + room.Name + "\" and \"" + other.Name + "\" do not share a wall. "
                        + (neighbours.Count > 0 ? "Rooms next to \"" + room.Name + "\": " + ToolErrors.ListNames(neighbours) + "." : "\"" + room.Name + "\" shares a wall with no other room."));
                }

                return (shared.Value.RunA, shared.Value.From, shared.Value.To, other);
            }

            PlanCompass? side = wall.IndexOf(':') >= 0 ? Lv1L2Support.ParseCompass(wall.Substring(wall.IndexOf(':') + 1)) : null;
            if (wall.StartsWith("side:", StringComparison.OrdinalIgnoreCase))
            {
                RoomWallRun? longest = roomRuns.Where(r => r.Facing == side!.Value).OrderByDescending(r => r.Length).FirstOrDefault();
                if (longest == null)
                {
                    throw new ToolException("room \"" + room.Name + "\" has no wall facing " + Lv1L2Support.CompassName(side!.Value) + ". Sides with a wall: "
                        + string.Join(", ", roomRuns.Select(r => Lv1L2Support.CompassName(r.Facing)).Distinct()) + ".");
                }

                return (longest, longest.From, longest.To, null);
            }

            List<RoomWallRun> exterior = RoomSideGeometry.ExteriorRuns(roomRuns, rooms.Where(r => r.Id != room.Id).Select(runsOf), side);
            if (exterior.Count == 0)
            {
                throw new ToolException("room \"" + room.Name + "\" has no exterior wall" + (side.HasValue ? " facing " + Lv1L2Support.CompassName(side.Value) : string.Empty)
                    + " (every wall it has is shared with another room).");
            }

            return (exterior[0], exterior[0].From, exterior[0].To, null);
        }

        private static XY Swing(ItemPlan plan, string path, Lv1L2RoomBoundary room, Lv1L2RoomBoundary? other, RoomWallRun run)
        {
            string target = plan.SwingInto!.Trim();
            if (string.Equals(target, "outside", StringComparison.OrdinalIgnoreCase))
            {
                return RoomSideGeometry.SwingDirection(run, true);
            }

            if (string.Equals(target, "inside", StringComparison.OrdinalIgnoreCase) || string.Equals(target, room.Name, StringComparison.OrdinalIgnoreCase))
            {
                return RoomSideGeometry.SwingDirection(run, false);
            }

            if (other != null && string.Equals(target, other.Name, StringComparison.OrdinalIgnoreCase))
            {
                return RoomSideGeometry.SwingDirection(run, true);
            }

            throw new ToolException(path + ".swing_into: \"" + target + "\" is not \"" + room.Name + "\"" + (other != null ? ", \"" + other.Name + "\"" : string.Empty)
                + ", inside or outside. Nothing was changed.");
        }

        private sealed class ItemPlan
        {
            public string Kind = string.Empty;
            public string Type = string.Empty;
            public string Room = string.Empty;
            public string Wall = string.Empty;
            public string? SwingInto;
            public double? SillMm;
            public bool FlipHand;
            public double? FromLeft;
            public double? FromRight;
        }

        private sealed class Resolved
        {
            public Resolved(ItemPlan plan, TypeInfo type, Lv1L2RoomBoundary room, Lv1L2RoomBoundary? other, OpeningSite site, XY? swing)
            {
                Plan = plan;
                Type = type;
                Room = room;
                Other = other;
                Site = site;
                Swing = swing;
            }

            public ItemPlan Plan { get; }

            public TypeInfo Type { get; }

            public Lv1L2RoomBoundary Room { get; }

            public Lv1L2RoomBoundary? Other { get; }

            public OpeningSite Site { get; }

            public XY? Swing { get; }
        }
    }
}
