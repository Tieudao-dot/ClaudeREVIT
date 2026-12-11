using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L2: <c>resolve_points</c> (chỉ đọc). Đổi cách gọi theo lưới và theo phòng ("A/1", "room:Kitchen:corner:SW",
    /// "between:Kitchen:Hall") thành toạ độ mm để Claude dùng cho các lệnh khác. Giao điểm lưới tính ở <see cref="RoomSideGeometry.GridIntersection"/>.
    /// </summary>
    internal static class ResolvePointsTools
    {
        public const string ResolvePoints = "resolve_points";

        private static readonly Regex GridShort = new Regex(@"^([^/∩:\s@]+)\s*[/∩]\s*([^/∩:\s@]+)$", RegexOptions.CultureInvariant);

        private static readonly string[] Corners = { "SW", "SE", "NW", "NE" };

        public static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("refs", new ArraySchema("References to turn into points, for example \"A/1\" (grid A crossing grid 1), \"grid:A∩2\", \"room:Kitchen:corner:SW\" "
                    + "(SW, SE, NW, NE corner of the room's bounding box, inside the walls), \"room:Kitchen\" or \"room:Kitchen:center\" (centre of its bounding box), "
                    + "\"between:Kitchen:Hall\" (middle of the wall the two rooms share, on the wall's centre line), \"wall:123:start\" / \"end\" / \"mid\". "
                    + "Any reference may end with @dx,dy: an offset in mm (for example \"A/1@500,-300\").", new StringSchema("One reference.", 1, ToolLimits.MaxNameLength), 1, ToolLimits.MaxResolveRefs))
                .Optional("level", Schema.Name("Level (exact name) the rooms are on, for room: and between: references. Default: all levels (an ambiguous room name is then reported)."));

            return new ToolSpec(
                ResolvePoints,
                "Turn grid and room references into coordinates in mm so they can be used by other tools: grid intersections (\"A/1\"), room corners and centres, "
                + "the middle of the wall shared by two rooms, wall ends, each with an optional offset. Read-only. Returns one entry per reference: x_mm and y_mm, "
                + "or an error text for that reference (the others are still resolved).",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    List<string> refs = args["refs"].Items.Select(v => v.AsString!.Trim()).ToList();
                    string? levelName = Args.Str(args, "level");
                    return context =>
                    {
                        LevelInfo? level = levelName != null ? context.FindLevel(levelName, "level") : null;
                        IReadOnlyList<Lv1L2RoomBoundary>? rooms = null;
                        Func<IReadOnlyList<Lv1L2RoomBoundary>> getRooms = () => rooms ?? (rooms = context.Backend.Lv1L2RoomBoundaries(level?.Id));
                        RoomSideGeometry.WallLine wallLine = Lv1L2Support.WallLines(context);
                        JsonValue points = JsonValue.NewArray();
                        int ok = 0;
                        foreach (string reference in refs)
                        {
                            JsonValue entry = JsonValue.NewObject().Add("ref", reference);
                            try
                            {
                                XY p = Resolve(context, reference, getRooms, wallLine);
                                entry.Add("x_mm", JsonValue.From(UnitConverterExtensions.Round(p.X, 1))).Add("y_mm", JsonValue.From(UnitConverterExtensions.Round(p.Y, 1)));
                                ok++;
                            }
                            catch (ToolException e)
                            {
                                entry.Add("error", e.Message);
                            }

                            points.Append(entry);
                        }

                        return JsonValue.NewObject()
                            .Add("resolved", ok)
                            .Add("failed", refs.Count - ok)
                            .Add("points", points)
                            .Add("units", "Coordinates in millimetres from the project's internal origin.");
                    };
                });
        }

        /// <summary>Một tham chiếu thành toạ độ mm.</summary>
        private static XY Resolve(ToolContext context, string reference, Func<IReadOnlyList<Lv1L2RoomBoundary>> getRooms, RoomSideGeometry.WallLine wallLine)
        {
            string body = reference;
            XY offset = new XY(0, 0);
            int at = body.LastIndexOf('@');
            if (at >= 0)
            {
                string[] parts = body.Substring(at + 1).Split(',');
                if (parts.Length != 2 || !double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double dx)
                    || !double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double dy)
                    || double.IsNaN(dx) || double.IsInfinity(dx) || double.IsNaN(dy) || double.IsInfinity(dy))
                {
                    throw new ToolException("the offset after @ must be two numbers in mm, like @500,-300.");
                }

                offset = new XY(dx, dy);
                body = body.Substring(0, at).Trim();
            }

            XY point;
            if (body.StartsWith("room:", StringComparison.OrdinalIgnoreCase))
            {
                point = RoomPoint(context, body, getRooms());
            }
            else if (body.StartsWith("between:", StringComparison.OrdinalIgnoreCase))
            {
                point = BetweenPoint(context, body, getRooms(), wallLine);
            }
            else if (body.StartsWith("wall:", StringComparison.OrdinalIgnoreCase))
            {
                point = WallPoint(context, body);
            }
            else
            {
                string grid = body.StartsWith("grid:", StringComparison.OrdinalIgnoreCase) ? body.Substring("grid:".Length).Trim() : body;
                point = GridPoint(context, grid);
            }

            return new XY(point.X + offset.X, point.Y + offset.Y);
        }

        private static XY GridPoint(ToolContext context, string text)
        {
            Match match = GridShort.Match(text);
            if (!match.Success)
            {
                throw new ToolException("\"" + text + "\" is not a reference I know. Use A/1 (two grid names), grid:A∩2, room:<name>[:center|:corner:SW], between:<room>:<room> or wall:<id>:start|end|mid.");
            }

            Nc1GridAxis a = Axis(context, match.Groups[1].Value);
            Nc1GridAxis b = Axis(context, match.Groups[2].Value);
            XY? cross = RoomSideGeometry.GridIntersection(a.Start, a.End, b.Start, b.End);
            if (cross == null)
            {
                throw new ToolException("grids \"" + a.Name + "\" and \"" + b.Name + "\" are parallel, so they never cross. Give one grid from each direction.");
            }

            return new XY(context.Mm(cross.Value.X), context.Mm(cross.Value.Y));
        }

        private static Nc1GridAxis Axis(ToolContext context, string name)
        {
            Nc1GridAxis? axis = context.Backend.Nc1FindGrid(name);
            if (axis == null)
            {
                throw new ToolException("there is no grid named \"" + name + "\" (grid names are case-insensitive; the project's grids: "
                    + ToolErrors.ListNames(context.Backend.GetGridNames().ToList()) + ").");
            }

            if (!axis.IsStraight)
            {
                throw new ToolException("grid \"" + axis.Name + "\" is curved; only straight grids can be crossed.");
            }

            return axis;
        }

        private static XY RoomPoint(ToolContext context, string body, IReadOnlyList<Lv1L2RoomBoundary> rooms)
        {
            string[] parts = body.Split(':');
            string name = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            if (name.Length == 0)
            {
                throw new ToolException("write room:<name>, for example room:Kitchen:corner:SW (a room name cannot contain a colon here; use its number or id).");
            }

            Lv1L2RoomBoundary room = Lv1L2Support.FindRoom(rooms, name, "room");
            (XY min, XY max) = RoomSideGeometry.Bounds(room.OuterPoints.Select(p => new XY(context.Mm(p.X), context.Mm(p.Y))));
            string where = parts.Length > 2 ? parts[2].Trim().ToLowerInvariant() : "center";
            if (where == "center" && parts.Length <= 3)
            {
                return new XY((min.X + max.X) / 2, (min.Y + max.Y) / 2);
            }

            string corner = parts.Length > 3 ? parts[3].Trim().ToUpperInvariant() : string.Empty;
            if (where != "corner" || !Corners.Contains(corner))
            {
                throw new ToolException("after room:" + room.Name + " use :center or :corner:SW / SE / NW / NE.");
            }

            return new XY(corner.EndsWith("W", StringComparison.Ordinal) ? min.X : max.X, corner.StartsWith("S", StringComparison.Ordinal) ? min.Y : max.Y);
        }

        private static XY BetweenPoint(ToolContext context, string body, IReadOnlyList<Lv1L2RoomBoundary> rooms, RoomSideGeometry.WallLine wallLine)
        {
            string[] parts = body.Split(':');
            if (parts.Length != 3 || parts[1].Trim().Length == 0 || parts[2].Trim().Length == 0)
            {
                throw new ToolException("write between:<room>:<room>, for example between:Kitchen:Hall.");
            }

            Lv1L2RoomBoundary a = Lv1L2Support.FindRoom(rooms, parts[1], "between");
            Lv1L2RoomBoundary b = Lv1L2Support.FindRoom(rooms, parts[2], "between");
            (RoomWallRun RunA, double From, double To)? shared = RoomSideGeometry.SharedSpan(RoomSideGeometry.Runs(a, wallLine), RoomSideGeometry.Runs(b, wallLine));
            if (shared == null)
            {
                throw new ToolException("rooms \"" + a.Name + "\" and \"" + b.Name + "\" do not share a wall.");
            }

            double mid = (shared.Value.From + shared.Value.To) / 2;
            RoomWallRun run = shared.Value.RunA;
            return new XY(context.Mm(run.WallStart.X + (run.Direction.X * mid)), context.Mm(run.WallStart.Y + (run.Direction.Y * mid)));
        }

        private static XY WallPoint(ToolContext context, string body)
        {
            string[] parts = body.Split(':');
            if (parts.Length != 3 || !long.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long id))
            {
                throw new ToolException("write wall:<id>:start, wall:<id>:end or wall:<id>:mid.");
            }

            Nc1OpeningHost? host = context.Backend.Nc1DescribeHost(id);
            if (host == null || host.Kind != Nc1HostKind.Wall || !host.IsStraightWall)
            {
                throw new ToolException("element " + id.ToString(CultureInfo.InvariantCulture) + " is not a straight wall (or does not exist).");
            }

            switch (parts[2].Trim().ToLowerInvariant())
            {
                case "start": return new XY(context.Mm(host.Start.X), context.Mm(host.Start.Y));
                case "end": return new XY(context.Mm(host.End.X), context.Mm(host.End.Y));
                case "mid": return new XY(context.Mm((host.Start.X + host.End.X) / 2), context.Mm((host.Start.Y + host.End.Y) / 2));
                default: throw new ToolException("after wall:" + id.ToString(CultureInfo.InvariantCulture) + " use :start, :end or :mid.");
            }
        }
    }
}
