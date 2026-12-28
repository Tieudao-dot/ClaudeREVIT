using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: mái đùn (extrusion roof). Đăng ký ở ToolGroups.cs (// m4). Biên dạng vẽ trong mặt phẳng đứng qua một
    /// đường trên mặt bằng (<c>plane</c>), đùn vuông góc mặt phẳng từ <c>extrude_from_mm</c> tới <c>extrude_to_mm</c>, dương về BÊN TRÁI
    /// hướng start → end nhìn từ trên. Revit cần một mặt phẳng tham chiếu: lệnh tạo và giữ nó, đặt tên "AIchatREVIT roof &lt;số&gt;"
    /// (Đ12 phương án a). Hai phần tử (mặt phẳng + mái), một bước Ctrl+Z. Hình học kiểm ở <see cref="ProfileGeometry"/>.
    /// </summary>
    internal static class ExtrusionRoofTools
    {
        public const string CreateExtrusionRoof = "create_extrusion_roof";

        /// <summary>Đầu tên mặt phẳng tham chiếu của mái đùn (Đ12): khách nhận ra trên mặt bằng.</summary>
        public const string PlaneNamePrefix = "AIchatREVIT roof ";

        /// <summary>Lệnh của nhóm M4 (đăng ký trong <see cref="CurtainWallTools.Group"/>).</summary>
        public static readonly ToolEntry Entry = new ToolEntry(CreateExtrusionRoof, "Vẽ mái đùn", Create);

        private static ToolSpec Create()
        {
            ObjectSchema point = new ObjectSchema()
                .Required("u_mm", new NumberSchema("Along plane."))
                .Required("z_mm", new NumberSchema("Above level."))
                .Optional("arc_through", new BooleanSchema("Arc mid-point."));
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Level."))
                .Optional("roof_type", Schema.Name("kind=roof"))
                .Required("plane", CurtainWallTools.Pair("Plan line."))
                .Required("shape", new ArraySchema("Open profile.", point, 2, ToolLimits.MaxRoofProfilePoints))
                .Required("extrude_from_mm", new NumberSchema("mm"))
                .Required("extrude_to_mm", new NumberSchema("mm"));

            return new ToolSpec(
                CreateExtrusionRoof,
                "Extrusion roof: open profile in the vertical plane over plane [[x, y], [x, y]] (mm), extruded from/to, positive = left "
                + "of start->end. Keeps reference plane \"" + PlaneNamePrefix.Trim() + " N\". One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    (XY start, XY end) = CurtainWallTools.PairMm(args["plane"], "plane");
                    if (start.DistanceTo(end) < ToolLimits.MinSegmentMm)
                    {
                        throw new ToolException("Invalid arguments: plane: start and end are closer than " + ToolContext.Text(ToolLimits.MinSegmentMm) + " mm. Nothing was changed.");
                    }

                    List<PathPoint> points = args["shape"].Items
                        .Select(p => new PathPoint(new XY(p["u_mm"].AsDouble ?? 0, p["z_mm"].AsDouble ?? 0), Args.Bool(p, "arc_through", false)))
                        .ToList();
                    List<PlanCurve> profile = ProfileGeometry.Build(points);
                    double from = Args.Num(args, "extrude_from_mm");
                    double to = Args.Num(args, "extrude_to_mm");
                    foreach ((string key, double value) in new[] { ("extrude_from_mm", from), ("extrude_to_mm", to) })
                    {
                        if (double.IsNaN(value) || Math.Abs(value) > ToolLimits.MaxExtrusionMm)
                        {
                            throw new ToolException("Invalid arguments: " + key + " must be within ±" + ToolContext.Text(ToolLimits.MaxExtrusionMm) + " mm. Nothing was changed.");
                        }
                    }

                    double length = Math.Abs(to - from);
                    if (length < ToolLimits.MinSegmentMm || length > ToolLimits.MaxExtrusionMm)
                    {
                        throw new ToolException("Invalid arguments: the extrusion length |extrude_to_mm - extrude_from_mm| is " + ToolContext.Text(length) + " mm; it must be between "
                            + ToolContext.Text(ToolLimits.MinSegmentMm) + " and " + ToolContext.Text(ToolLimits.MaxExtrusionMm) + " mm. Nothing was changed.");
                    }

                    return context =>
                    {
                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        TypeInfo type = context.FindType(TypeKind.Roof, Args.Str(args, "roof_type"), "roof_type", "Call list_types with kind=roof.");
                        long? viewId = PlanOf(context, level)?.Id;
                        var request = new ExtrusionRoofRequest
                        {
                            LevelId = level.Id,
                            TypeId = type.Id,
                            ViewId = viewId,
                            PlaneStart = DrawTools.ToInternal(context, start),
                            PlaneEnd = DrawTools.ToInternal(context, end),
                            Profile = profile.Select(c => c.Map(p => DrawTools.ToInternal(context, p))).ToList(),
                            ExtrudeFrom = context.Units.Mm(Math.Min(from, to)),
                            ExtrudeTo = context.Units.Mm(Math.Max(from, to)),
                            PlaneNamePrefix = PlaneNamePrefix,
                        };

                        var intent = new WriteIntent(CreateExtrusionRoof, 2, false,
                            "Vẽ 1 mái đùn dài " + ToolContext.Text(length) + " mm (kèm 1 mặt phẳng tham chiếu, đừng xoá).");
                        WriteOutcome<CreatedExtrusionRoof> outcome = context.Write(intent, writer => writer.CreateExtrusionRoof(request));

                        CreatedExtrusionRoof roof = outcome.Value;
                        JsonValue body = JsonValue.NewObject()
                            .Add("id", roof.Id)
                            .Add("reference_plane_id", roof.PlaneId)
                            .Add("reference_plane", roof.PlaneName)
                            .Add("level", level.Name)
                            .Add("roof_type", type.FullName)
                            .Add("extrusion_length_mm", Mm(length))
                            .Add("extrude_from_mm", Mm(Math.Min(from, to)))
                            .Add("extrude_to_mm", Mm(Math.Max(from, to)))
                            .Add("top_z_mm", Mm(ProfileGeometry.TopZ(profile)))
                            .Add("profile_width_mm", Mm(ProfileGeometry.Chain(profile).Max(p => p.X) - ProfileGeometry.Chain(profile).Min(p => p.X)))
                            .Add("plane_note", "Deleting the reference plane can break the roof.");
                        if (roof.Thickness.HasValue)
                        {
                            body.Add("thickness_mm", context.MmJson(roof.Thickness.Value));
                        }

                        return DrawTools.Result(CreateExtrusionRoof, outcome.Warnings, body);
                    };
                });
        }

        /// <summary>Mặt bằng của tầng (ưu tiên view đang mở, rồi theo tên), hoặc null. Dùng chung với <see cref="RoomSeparationTools"/>.</summary>
        internal static Nc3ViewInfo? PlanOf(ToolContext context, LevelInfo level)
        {
            List<Nc3ViewInfo> plans = context.Backend.GetNc3Views()
                .Where(v => v.Kind == Nc3ViewKind.FloorPlan && v.LevelId == level.Id)
                .OrderByDescending(v => v.IsActive)
                .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return plans.FirstOrDefault();
        }

        private static JsonValue Mm(double mm) => JsonValue.From(UnitConverterExtensions.Round(mm, 1));
    }
}
