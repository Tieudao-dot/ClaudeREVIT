using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: đường phân phòng (Room Separation). Đăng ký ở ToolGroups.cs (// m4). Đường thuộc mặt bằng của tầng
    /// (không có mặt bằng thì lỗi, gợi ý <c>create_views</c> của N3); mỗi lệnh tạo một mặt phẳng vẽ mới ở tầng (khai cho cổng: số
    /// đường + 1). Phần ghi đọc phòng và vùng kín chưa có phòng trước / sau, để kết quả nói phòng nào đổi diện tích và chỗ nào thành
    /// vùng kín mới chưa có phòng (điểm dùng được cho <c>create_rooms</c>).
    /// </summary>
    internal static class RoomSeparationTools
    {
        public const string CreateRoomSeparationLines = "create_room_separation_lines";

        /// <summary>Lệnh của nhóm M4 (đăng ký trong <see cref="CurtainWallTools.Group"/>).</summary>
        public static readonly ToolEntry Entry = new ToolEntry(CreateRoomSeparationLines, "Vẽ đường phân phòng", Create);

        private static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Needs a floor plan."))
                .Required("lines", new ArraySchema("Lines.", CurtainWallTools.Pair(null), 1, ToolLimits.MaxRoomSeparationLines));

            return new ToolSpec(
                CreateRoomSeparationLines,
                "Room separation lines [[x, y], [x, y]] (mm) on the level's floor plan. Returns rooms whose area changed, new areas "
                + "without a room. One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    var starts = new List<XY>();
                    var ends = new List<XY>();
                    List<JsonValue> items = args["lines"].Items.ToList();
                    for (int i = 0; i < items.Count; i++)
                    {
                        (XY start, XY end) = CurtainWallTools.PairMm(items[i], Args.Path("lines", i));
                        if (start.DistanceTo(end) < ToolLimits.MinSegmentMm)
                        {
                            throw new ToolException("Invalid arguments: " + Args.Path("lines", i) + " is shorter than " + ToolContext.Text(ToolLimits.MinSegmentMm) + " mm. Nothing was changed.");
                        }

                        starts.Add(start);
                        ends.Add(end);
                    }

                    return context =>
                    {
                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        Nc3ViewInfo? plan = ExtrusionRoofTools.PlanOf(context, level);
                        if (plan == null)
                        {
                            throw new ToolException("level: \"" + level.Name + "\" has no floor plan view, and room separation lines belong to one. Create it first with "
                                + "create_views (floor plan of this level), then call again. Nothing was changed.");
                        }

                        var intent = new WriteIntent(CreateRoomSeparationLines, starts.Count + 1, false,
                            "Vẽ " + I(starts.Count) + " đường phân phòng trên " + level.Name + ".");
                        WriteOutcome<CreatedRoomSeparation> outcome = context.Write(intent, writer => writer.CreateRoomSeparationLines(new RoomSeparationRequest
                        {
                            LevelId = level.Id,
                            ViewId = plan.Id,
                            Starts = starts.Select(p => DrawTools.ToInternal(context, p)).ToList(),
                            Ends = ends.Select(p => DrawTools.ToInternal(context, p)).ToList(),
                        }));

                        CreatedRoomSeparation created = outcome.Value;
                        JsonValue lines = JsonValue.NewArray();
                        for (int i = 0; i < created.LineIds.Count && i < starts.Count; i++)
                        {
                            lines.Append(JsonValue.NewObject()
                                .Add("id", created.LineIds[i])
                                .Add("start", DrawTools.PointMmJson(starts[i]))
                                .Add("end", DrawTools.PointMmJson(ends[i]))
                                .Add("length_mm", JsonValue.From(UnitConverterExtensions.Round(starts[i].DistanceTo(ends[i]), 1))));
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("created", created.LineIds.Count)
                            .Add("level", level.Name)
                            .Add("view", plan.Name)
                            .Add("lines", lines)
                            .Add("rooms_changed", RoomsChanged(context, created))
                            .Add("new_areas_without_room", NewOpenAreas(context, created));
                        return DrawTools.Result(CreateRoomSeparationLines, outcome.Warnings, body);
                    };
                });
        }

        /// <summary>Phòng có diện tích trước / sau khác nhau (làm tròn 0,01 m²); sau = 0 là phòng không còn kín.</summary>
        private static JsonValue RoomsChanged(ToolContext context, CreatedRoomSeparation created)
        {
            JsonValue list = JsonValue.NewArray();
            foreach (M4RoomArea before in created.RoomsBefore)
            {
                M4RoomArea? after = created.RoomsAfter.FirstOrDefault(r => r.Id == before.Id);
                double a = M2(context, before.Area);
                double b = after == null ? 0 : M2(context, after.Area);
                if (a == b)
                {
                    continue;
                }

                JsonValue item = JsonValue.NewObject()
                    .Add("id", before.Id)
                    .Add("number", before.Number)
                    .Add("name", before.Name)
                    .Add("area_before_m2", JsonValue.From(a))
                    .Add("area_after_m2", JsonValue.From(b));
                if (b == 0)
                {
                    item.Add("note", "Not enclosed any more.");
                }

                list.Append(item);
            }

            return list;
        }

        /// <summary>Vùng kín chưa có phòng sau khi vẽ mà trước đó chưa có (so theo diện tích làm tròn 0,01 m², mỗi vùng cũ khớp một lần).</summary>
        private static JsonValue NewOpenAreas(ToolContext context, CreatedRoomSeparation created)
        {
            List<double> old = created.OpenBefore.Select(r => M2(context, r.Area)).ToList();
            JsonValue list = JsonValue.NewArray();
            foreach (M4Region region in created.OpenAfter)
            {
                double area = M2(context, region.Area);
                int match = old.IndexOf(area);
                if (match >= 0)
                {
                    old.RemoveAt(match);
                    continue;
                }

                list.Append(JsonValue.NewObject().Add("area_m2", JsonValue.From(area)).Add("point", Args.PointJson(context, region.Point)));
            }

            return list;
        }

        private static double M2(ToolContext context, double internalArea) =>
            Math.Round(context.Units.FromInternal(internalArea, Quantity.Area), 2, MidpointRounding.AwayFromZero);

        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
