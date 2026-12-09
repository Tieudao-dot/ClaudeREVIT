using System;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N2: cầu thang một vế thẳng. Đăng ký ở ToolGroups.cs (// nc2).
    /// <para>
    /// Revit chỉ cho tạo cầu thang trong chế độ sửa cầu thang (<c>StairsEditScope</c>), mở được khi KHÔNG có Transaction nào đang
    /// mở, và chế độ đó gộp mọi thay đổi bên trong thành MỘT bước hoàn tác mang tên của nó. Nên lệnh khai
    /// <see cref="WriteScope.StairsEdit"/>: vẫn đi qua <see cref="ToolContext.Write{T}"/> (kiểm workshared, cổng an toàn hỏi trước),
    /// rồi <c>RevitTransactions.RunStairsScope</c> mở chế độ sửa cầu thang tên "AIchatREVIT: create_stairs" thay cho Transaction
    /// thường. Mỗi lần gọi đúng MỘT cầu thang: mỗi cầu thang cần một chế độ sửa riêng, và gộp nhiều chế độ thành một bước hoàn
    /// tác phải dùng TransactionGroup — chưa thử được trên Revit thật, nên không làm (quyết định tự chọn, bàn giao N2).
    /// </para>
    /// </summary>
    internal static class StairsTools
    {
        public const string CreateStairs = "create_stairs";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc2-stairs",
            new ToolEntry(CreateStairs, "Vẽ cầu thang", Stairs));

        private static ToolSpec Stairs()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("base_level", Schema.Name("Level the stairs start from (exact, from list_levels)."))
                .Required("top_level", Schema.Name("Level the stairs reach; must be higher than base_level."))
                .Required("start", Schema.Point("Start of the walking line (centre of the run, at the first riser)."))
                .Optional("direction_deg", new NumberSchema("Up direction in degrees, counter-clockwise from the +X axis (90 = +Y). Revit then sets the run length from the stairs type. Do not combine with end.",
                    -ToolLimits.MaxRotationDeg, ToolLimits.MaxRotationDeg))
                .Optional("end", Schema.Point("End of the walking line. Its length must match the risers the stairs type needs between the two levels. Do not combine with direction_deg."))
                .Optional("width_mm", new NumberSchema("Run width in mm. Default: the stairs type's width.", ToolLimits.MinStairsWidthMm, ToolLimits.MaxStairsWidthMm))
                .Optional("stairs_type", Schema.Name("Stairs type, \"Family: Type\" or the type name (from list_types kind=stairs). Default: the project's default stairs type."));

            return new ToolSpec(
                CreateStairs,
                "Create ONE straight single-run stair from base_level up to top_level, as one undo step (call again for more stairs). Points in mm "
                + "from the project's internal origin. Give direction_deg (recommended) or end. Riser count and heights follow the stairs type. "
                + "Returns the stairs id, actual risers, riser height, tread depth, run width and walking line in mm, and the railings found.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "direction_deg", "end");
                    XY start = Args.PointMm(args["start"]);
                    XY? end = Args.Has(args, "end") ? Args.PointMm(args["end"]) : (XY?)null;
                    if (end.HasValue && start.DistanceTo(end.Value) < ToolLimits.MinSegmentMm)
                    {
                        throw new ToolException("Invalid arguments: start and end are almost the same point. Give direction_deg instead, or an end point along the run. Nothing was changed.");
                    }

                    return context =>
                    {
                        LevelInfo baseLevel = context.FindLevel(Args.Str(args, "base_level")!, "base_level");
                        LevelInfo topLevel = context.FindLevel(Args.Str(args, "top_level")!, "top_level");
                        if (topLevel.Elevation <= baseLevel.Elevation + context.Units.Mm(ToolLimits.PointToleranceMm))
                        {
                            throw new ToolException("top_level: level \"" + topLevel.Name + "\" (" + ToolContext.Text(context.Mm(topLevel.Elevation)) + " mm) is not above base_level \""
                                + baseLevel.Name + "\" (" + ToolContext.Text(context.Mm(baseLevel.Elevation)) + " mm). Stairs go up: swap the levels or choose a higher top_level. Nothing was changed.");
                        }

                        TypeInfo type = context.FindType(TypeKind.Stairs, Args.Str(args, "stairs_type"), "stairs_type", "Call list_types with kind=stairs.");
                        XY direction = default;
                        if (!end.HasValue)
                        {
                            double angle = context.Units.ToInternal(Args.Num(args, "direction_deg"), Quantity.Angle);
                            direction = new XY(Math.Cos(angle), Math.Sin(angle));
                        }

                        double? width = Args.OptNum(args, "width_mm");
                        var intent = new WriteIntent(CreateStairs, 1, false, "Vẽ 1 cầu thang từ " + baseLevel.Name + " lên " + topLevel.Name + ".", scope: WriteScope.StairsEdit);
                        WriteOutcome<CreatedStairs> outcome = context.Write(intent, writer => writer.CreateStraightStairs(new StairsRequest
                        {
                            BaseLevelId = baseLevel.Id,
                            TopLevelId = topLevel.Id,
                            TypeId = type.Id,
                            Start = DrawTools.ToInternal(context, start),
                            End = end.HasValue ? DrawTools.ToInternal(context, end.Value) : (XY?)null,
                            Direction = direction,
                            Width = width.HasValue ? context.Units.Mm(width.Value) : (double?)null,
                        }));

                        // Đọc sau khi bước hoàn tác đã đóng: Revit dựng lan can khi kết thúc chế độ sửa cầu thang.
                        CreatedStairs stairs = outcome.Value;
                        int? railings = context.Backend.CountStairsRailings(stairs.Id);
                        JsonValue body = JsonValue.NewObject()
                            .Add("id", stairs.Id)
                            .Add("base_level", baseLevel.Name)
                            .Add("top_level", topLevel.Name)
                            .Add("stairs_type", type.FullName)
                            .Add("height_mm", context.MmJson(stairs.Height))
                            .Add("risers", stairs.Risers)
                            .Add("riser_height_mm", context.MmJson(stairs.RiserHeight))
                            .Add("tread_depth_mm", context.MmJson(stairs.TreadDepth))
                            .Add("start", Args.PointJson(context, stairs.Start))
                            .Add("end", Args.PointJson(context, stairs.End))
                            .Add("run_length_mm", context.MmJson(stairs.Start.DistanceTo(stairs.End)))
                            .Add("length_source", end.HasValue ? "end point given" : "from the stairs type (direction_deg " + ToolContext.Text(Args.Num(args, "direction_deg")) + ")");
                        if (stairs.Width.HasValue)
                        {
                            body.Add("width_mm", context.MmJson(stairs.Width.Value));
                        }

                        if (railings.HasValue)
                        {
                            body.Add("railings", railings.Value);
                            if (railings.Value == 0)
                            {
                                body.Add("railings_note", "Revit created no railings. If the user wants them: Architecture > Railing > Place on Stair/Ramp.");
                            }
                        }

                        return DrawTools.Result(CreateStairs, outcome.Warnings, body);
                    };
                });
        }
    }
}
