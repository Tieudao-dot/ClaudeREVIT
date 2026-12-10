using System;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: cầu thang xoắn (một vế cung quanh tâm). Đăng ký ở ToolGroups.cs (// m3). Như <c>create_stairs</c>
    /// của N2: lệnh khai <see cref="WriteScope.StairsEdit"/>, đi qua <see cref="ToolContext.Write{T}"/> (cổng an toàn), rồi
    /// <c>RevitTransactions.RunStairsScope</c> mở chế độ sửa cầu thang tên "AIchatREVIT: create_spiral_stairs": cả cầu thang là MỘT
    /// bước Ctrl+Z. Mỗi lần gọi đúng MỘT cầu thang (kế hoạch ghi tối đa 5 thang một lần; không làm được trong một bước hoàn tác mà
    /// không có TransactionGroup — quyết định tự chọn, bàn giao M3). Mô tả gửi Claude viết gọn vì ngân sách <c>tools/list</c> của M3
    /// là 2 400 ký tự cho hai lệnh.
    /// </summary>
    internal static class StairsSpiralTools
    {
        public const string CreateSpiralStairs = "create_spiral_stairs";

        /// <summary>Đăng ký cùng nhóm "m3-stairs" của <see cref="StairsSketchTools.Group"/> (một dòng ở ToolGroups.cs).</summary>
        public static readonly ToolEntry Entry = new ToolEntry(CreateSpiralStairs, "Vẽ cầu thang xoắn", Spiral);

        private static ToolSpec Spiral()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("base_level", Schema.Name("Bottom."))
                .Required("top_level", Schema.Name("Top."))
                .Required("center", StairsSketchTools.Point("Centre."))
                .Required("radius_mm", new NumberSchema("Walking line.", ToolLimits.MinSpiralRadiusMm, ToolLimits.MaxSpiralRadiusMm))
                .Required("start_angle_deg", new NumberSchema("CCW from +X."))
                .Optional("clockwise", new BooleanSchema("Going up."))
                .Optional("width_mm", new NumberSchema("Default: type."))
                .Optional("stairs_type", Schema.Name("kind=stairs"));

            return new ToolSpec(
                CreateSpiralStairs,
                "ONE spiral stair (arc run, mm) up from base_level, one undo step. Risers and turn follow the stairs type.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    XY centerMm = StairsSketchTools.PointMm(args["center"], "center");
                    double radiusMm = Args.Num(args, "radius_mm");
                    double? widthMm = StairsSketchTools.WidthMm(args);
                    double startDeg = Args.Num(args, "start_angle_deg");
                    if (Math.Abs(startDeg) > ToolLimits.MaxRotationDeg)
                    {
                        throw new ToolException("Invalid arguments: start_angle_deg must be between -" + ToolContext.Text(ToolLimits.MaxRotationDeg) + " and "
                            + ToolContext.Text(ToolLimits.MaxRotationDeg) + ". Nothing was changed.");
                    }

                    if (widthMm.HasValue && radiusMm <= (widthMm.Value / 2) + ToolLimits.MinSegmentMm)
                    {
                        throw new ToolException("radius_mm " + ToolContext.Text(radiusMm) + " is too small for width_mm " + ToolContext.Text(widthMm.Value)
                            + " (the inner edge needs a radius above half the width). Use a larger radius or a narrower width. Nothing was changed.");
                    }

                    bool clockwise = Args.Bool(args, "clockwise", ToolDefaults.SpiralClockwise);
                    return context =>
                    {
                        (LevelInfo baseLevel, LevelInfo topLevel) = StairsSketchTools.Levels(context, args);
                        TypeInfo type = context.FindType(TypeKind.Stairs, Args.Str(args, "stairs_type"), "stairs_type", "Call list_types with kind=stairs.");
                        var request = new SpiralStairsRequest
                        {
                            BaseLevelId = baseLevel.Id,
                            TopLevelId = topLevel.Id,
                            TypeId = type.Id,
                            Center = DrawTools.ToInternal(context, centerMm),
                            Radius = context.Units.Mm(radiusMm),
                            StartAngle = context.Units.ToInternal(startDeg, Quantity.Angle),
                            MaxIncludedAngle = context.Units.ToInternal(ToolLimits.MaxSpiralAngleDeg, Quantity.Angle),
                            Clockwise = clockwise,
                            Width = widthMm.HasValue ? context.Units.Mm(widthMm.Value) : (double?)null,
                        };

                        var intent = new WriteIntent(CreateSpiralStairs, 1, false,
                            "Vẽ 1 cầu thang xoắn bán kính " + ToolContext.Text(radiusMm) + " mm từ " + baseLevel.Name + " lên " + topLevel.Name + ".", scope: WriteScope.StairsEdit);
                        WriteOutcome<CreatedSpiralStairs> outcome = context.Write(intent, writer => writer.CreateSpiralStairs(request));

                        CreatedSpiralStairs stairs = outcome.Value;
                        double endAngle = SpiralRunGeometry.EndAngle(stairs.StartAngle, stairs.IncludedAngle, stairs.Clockwise);
                        JsonValue body = JsonValue.NewObject()
                            .Add("id", stairs.Id)
                            .Add("base_level", baseLevel.Name)
                            .Add("top_level", topLevel.Name)
                            .Add("stairs_type", type.FullName)
                            .Add("height_mm", context.MmJson(stairs.Height))
                            .Add("risers", stairs.Risers)
                            .Add("riser_height_mm", context.MmJson(stairs.RiserHeight))
                            .Add("tread_depth_mm", context.MmJson(stairs.TreadDepth))
                            .Add("center", Args.PointJson(context, request.Center))
                            .Add("radius_mm", context.MmJson(stairs.Radius))
                            .Add("start_angle_deg", Deg(context, stairs.StartAngle))
                            .Add("included_angle_deg", Deg(context, stairs.IncludedAngle))
                            .Add("end_angle_deg", Deg(context, endAngle))
                            .Add("clockwise", stairs.Clockwise)
                            .Add("start", Args.PointJson(context, SpiralRunGeometry.PointAt(request.Center, stairs.Radius, stairs.StartAngle)))
                            .Add("end", Args.PointJson(context, SpiralRunGeometry.PointAt(request.Center, stairs.Radius, endAngle)));
                        if (stairs.Width.HasValue)
                        {
                            body.Add("width_mm", context.MmJson(stairs.Width.Value));
                        }

                        StairsSketchTools.AddRailings(context, body, stairs.Id);
                        return DrawTools.Result(CreateSpiralStairs, outcome.Warnings, body);
                    };
                });
        }

        private static JsonValue Deg(ToolContext context, double internalAngle) =>
            JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(internalAngle, Quantity.Angle), 1));
    }
}
