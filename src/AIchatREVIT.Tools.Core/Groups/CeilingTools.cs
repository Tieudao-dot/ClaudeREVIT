using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L2: <c>create_ceiling</c> (ghi). Một trần cho mỗi phòng (theo mép trong tường của phòng) hoặc một trần theo đường
    /// bao khách khai. Cao độ trần mặc định = cao tầng − <see cref="ToolLimits.CeilingBelowStoreyMm"/>, không thấp hơn
    /// <see cref="ToolLimits.MinDefaultCeilingHeightMm"/>. Dùng loại trần <see cref="TypeKind.Ceiling"/> của luồng L1.
    /// </summary>
    internal static class CeilingTools
    {
        public const string CreateCeiling = "create_ceiling";

        public static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Level name (exact, from list_levels): the ceiling hangs below the level above, and its height is measured from this level."))
                .Optional("ceiling_type", Schema.Name("Ceiling type, \"Family: Type\" or the type name (from list_types kind=ceiling). Default: the project's default ceiling type."))
                .Optional("rooms", new ArraySchema("One ceiling per room: room names (or numbers, ids) of enclosed rooms on this level (create_room_layout / create_rooms).",
                    Schema.Name("Room name."), 1, ToolLimits.MaxCeilings))
                .Optional("boundary", new ArraySchema("Alternative to rooms: corner points in mm of one ceiling outline, in order around it. Do not repeat the first point.",
                    Schema.Point("Corner point."), 3, ToolLimits.MaxFloorPoints))
                .Optional("height_mm", Schema.PositiveLength("Height of the ceiling's underside above the level, in mm (at least " + ToolContext.Text(ToolLimits.MinCeilingHeightMm)
                    + "). Default: storey height minus " + ToolContext.Text(ToolLimits.CeilingBelowStoreyMm) + " mm, never below " + ToolContext.Text(ToolLimits.MinDefaultCeilingHeightMm) + " mm.", ToolLimits.MaxHeightMm));

            return new ToolSpec(
                CreateCeiling,
                "Create ceilings in one undo step: one per room (give rooms) or one from an outline (give boundary). The height above the level defaults to "
                + "the storey height minus " + ToolContext.Text(ToolLimits.CeilingBelowStoreyMm) + " mm (not below " + ToolContext.Text(ToolLimits.MinDefaultCeilingHeightMm)
                + " mm). Room ceilings follow the room's inner boundary. Needs a ceiling type in the project (list_types kind=ceiling; create_type can make one). "
                + "Returns each ceiling's id, area in m2 and actual height.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "rooms", "boundary");
                    List<XY>? outline = Args.Has(args, "boundary") ? PlanGeometry.NormalizeBoundary(args["boundary"].Items.Select(Args.PointMm).ToList(), "boundary") : null;
                    List<string>? roomNames = Args.Has(args, "rooms") ? args["rooms"].Items.Select(v => v.AsString!.Trim()).ToList() : null;
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        TypeInfo type = context.FindType(TypeKind.Ceiling, Args.Str(args, "ceiling_type"), "ceiling_type", "Call list_types with kind=ceiling.");
                        double height = Height(context, args, level);

                        var targets = new List<(string Label, List<XY> Boundary)>();
                        if (outline != null)
                        {
                            targets.Add(("outline", outline.Select(p => DrawTools.ToInternal(context, p)).ToList()));
                        }
                        else
                        {
                            IReadOnlyList<Lv1L2RoomBoundary> rooms = context.Backend.Lv1L2RoomBoundaries(level.Id);
                            var seen = new HashSet<long>();
                            for (int i = 0; i < roomNames!.Count; i++)
                            {
                                Lv1L2RoomBoundary room = Lv1L2Support.FindRoom(rooms, roomNames[i], Args.Path("rooms", i));
                                if (!seen.Add(room.Id))
                                {
                                    throw new ToolException("Invalid arguments: " + Args.Path("rooms", i) + ": room \"" + room.Name + "\" is listed twice. Nothing was changed.");
                                }

                                List<XY> points = PlanGeometry.NormalizeBoundary(room.OuterPoints.Select(p => new XY(context.Mm(p.X), context.Mm(p.Y))).ToList(), Args.Path("rooms", i));
                                targets.Add((room.Name, points.Select(p => DrawTools.ToInternal(context, p)).ToList()));
                            }
                        }

                        var intent = new WriteIntent(CreateCeiling, targets.Count, false,
                            "Làm " + DrawTools.Count(targets.Count) + " trần trên tầng " + level.Name + ".");
                        WriteOutcome<List<Lv1L2CreatedCeiling>> outcome = context.Write(intent, writer => context.Steps(targets, t => writer.Lv1L2CreateCeiling(new Lv1L2CeilingRequest
                        {
                            LevelId = level.Id,
                            TypeId = type.Id,
                            Boundary = t.Boundary,
                            HeightAboveLevel = height,
                        })));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < targets.Count; i++)
                        {
                            Lv1L2CreatedCeiling made = outcome.Value[i];
                            double actual = made.HeightAboveLevel ?? height;
                            JsonValue item = JsonValue.NewObject().Add("id", made.Id).Add("for", targets[i].Label)
                                .Add("height_mm", context.MmJson(actual))
                                .Add("z_mm", context.MmJson(level.ProjectElevation + actual));
                            if (made.Area.HasValue)
                            {
                                item.Add("area_m2", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(made.Area.Value, Quantity.Area), 3)));
                            }

                            list.Append(item);
                        }

                        return DrawTools.Result(CreateCeiling, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("ceiling_type", type.FullName)
                            .Add("ceilings", list));
                    };
                });
        }

        /// <summary>Cao trần so với tầng (đơn vị nội bộ): khách khai thì dùng (kiểm giới hạn), không thì tầng cao − 500, không dưới 2 600 mm.</summary>
        internal static double Height(ToolContext context, JsonValue args, LevelInfo level)
        {
            LevelInfo? above = context.LevelAbove(level);
            double storeyMm = above != null ? context.Mm(above.Elevation - level.Elevation) : ToolDefaults.WallHeightMm;
            double? asked = Args.OptNum(args, "height_mm");
            if (asked.HasValue)
            {
                if (asked.Value < ToolLimits.MinCeilingHeightMm)
                {
                    throw new ToolException("height_mm " + ToolContext.Text(asked.Value) + " is below " + ToolContext.Text(ToolLimits.MinCeilingHeightMm) + " mm; a ceiling that low is almost certainly a unit mistake. Nothing was changed.");
                }

                if (above != null && asked.Value >= storeyMm)
                {
                    throw new ToolException("height_mm " + ToolContext.Text(asked.Value) + " reaches the level above (" + above.Name + ", " + ToolContext.Text(storeyMm)
                        + " mm higher than " + level.Name + "). Choose a lower ceiling. Nothing was changed.");
                }

                return context.Units.Mm(asked.Value);
            }

            double height = Math.Max(ToolLimits.MinDefaultCeilingHeightMm, storeyMm - ToolLimits.CeilingBelowStoreyMm);
            if (above != null && height >= storeyMm)
            {
                throw new ToolException("the storey of " + level.Name + " is only " + ToolContext.Text(storeyMm) + " mm high, too low for the default ceiling height ("
                    + ToolContext.Text(height) + " mm). Give height_mm. Nothing was changed.");
            }

            return context.Units.Mm(height);
        }
    }
}
