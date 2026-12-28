using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N2: lợp mái theo đường bao (footprint roof). Đăng ký ở ToolGroups.cs (// nc2).
    /// <para>
    /// Độ dốc: khách nói bằng độ; Revit nhận "tỉ số dốc" (cao / dài: 0,5 = 26,57°, tài liệu <c>FootPrintRoof.SlopeAngle</c>).
    /// Đổi độ → góc nội bộ qua <see cref="IUnitConverter"/> (không tự nhân π/180), rồi tỉ số = tan(góc) — đây là phép toán hình
    /// học, không phải đổi đơn vị. Kết quả trả cả độ và tỉ số.
    /// </para>
    /// <para>
    /// Đua mái: theo tài liệu Revit API, <c>FootPrintRoof.Overhang</c> chỉ có tác dụng với mái dựng bằng "Pick Walls"; mái dựng
    /// từ đường nét thì không. Nên đua mái tính ở đây: đường bao mái = đường bao khách đưa, nới ra ngoài đều mỗi cạnh một
    /// khoảng <c>overhang_mm</c>. Mép ngoài của mái (diềm mái) nằm ở cao độ tầng + <c>base_offset_mm</c>.
    /// </para>
    /// </summary>
    internal static class RoofTools
    {
        public const string CreateRoof = "create_roof";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc2-roof",
            new ToolEntry(CreateRoof, "Vẽ mái", Roof));

        private static ToolSpec Roof()
        {
            NumberSchema slope = new NumberSchema("Slope in degrees (0 = this edge does not slope).", 0, ToolLimits.MaxRoofSlopeDeg);
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Level the roof sits on (exact, from list_levels)."))
                .Optional("roof_type", Schema.Name("Roof type, \"Family: Type\" or the type name (from list_types kind=roof). Default: the project's default roof type."))
                .Required("boundary", new ArraySchema("Corner points of the roof outline (usually the outer face of the walls), in order around the roof. Do not repeat the first point.",
                    Schema.Point("Corner point."), 3, ToolLimits.MaxFloorPoints))
                .Optional("slope_deg", new NumberSchema("One slope in degrees for every edge (a hip roof). Default: no slope, a flat roof. Do not combine with edge_slopes_deg.",
                    0, ToolLimits.MaxRoofSlopeDeg, defaultValue: ToolDefaults.RoofSlopeDeg))
                .Optional("edge_slopes_deg", new ArraySchema("Slope in degrees per edge; edge i runs from boundary[i] to the next point. 0 = the edge does not slope "
                    + "(gable ends). Same count as boundary points.", slope, 3, ToolLimits.MaxFloorPoints))
                .Optional("overhang_mm", new NumberSchema("Overhang in mm: the roof edge is pushed outwards from the boundary by this distance on every side. Default 0.",
                    0, ToolLimits.MaxRoofOverhangMm, defaultValue: ToolDefaults.RoofOverhangMm))
                .Optional("base_offset_mm", Schema.Offset("Height of the roof's outer edge (eaves) above the level, in mm."));

            return new ToolSpec(
                CreateRoof,
                "Create one footprint roof from a closed outline of straight edges on a level, in one undo step. Points in mm from the "
                + "project's internal origin; the outline must not cross itself. Slopes in degrees (max " + ToolContext.Text(ToolLimits.MaxRoofSlopeDeg)
                + "); without slope_deg or edge_slopes_deg the roof is flat. Returns the roof id and each edge's actual slope in degrees and as Revit's rise/run ratio.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.NotBoth(args, "slope_deg", "edge_slopes_deg");
                    List<XY> corners = Corners(args["boundary"].Items.Select(Args.PointMm).ToList());
                    List<double> slopesDeg = PlanSlopes(args, corners.Count);
                    double overhang = Args.Num(args, "overhang_mm", ToolDefaults.RoofOverhangMm);
                    List<XY> outline = Outline(corners, overhang);
                    bool flat = slopesDeg.All(s => s == 0);
                    string source = Args.Has(args, "edge_slopes_deg") ? "edge_slopes_deg"
                        : Args.Has(args, "slope_deg") ? "slope_deg " + ToolContext.Text(Args.Num(args, "slope_deg"))
                        : "no slope given: flat roof";
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        TypeInfo type = context.FindType(TypeKind.Roof, Args.Str(args, "roof_type"), "roof_type", "Call list_types with kind=roof.");
                        double baseOffset = context.Units.Mm(Args.Num(args, "base_offset_mm"));
                        List<double?> ratios = slopesDeg.Select(d => d > 0 ? Math.Tan(context.Units.ToInternal(d, Quantity.Angle)) : (double?)null).ToList();

                        // Revit nhận đường bao ngược chiều kim đồng hồ (như sàn); giữ thứ tự cạnh của khách khi trả kết quả.
                        int n = outline.Count;
                        bool ccw = PlanGeometry.SignedArea(outline) > 0;
                        List<XY> footprint = Enumerable.Range(0, n).Select(j => DrawTools.ToInternal(context, outline[ccw ? j : n - 1 - j])).ToList();
                        List<double?> requested = Enumerable.Range(0, n).Select(j => ratios[ccw ? j : RequestEdge(n, j)]).ToList();

                        var intent = new WriteIntent(CreateRoof, 1, false, flat ? "Vẽ 1 mái bằng." : "Vẽ 1 mái dốc.");
                        WriteOutcome<CreatedRoof> outcome = context.Write(intent, writer => writer.CreateFootPrintRoof(new RoofRequest
                        {
                            Footprint = footprint,
                            EdgeSlopes = requested,
                            TypeId = type.Id,
                            LevelId = level.Id,
                            BaseOffset = baseOffset,
                        }));

                        JsonValue edges = JsonValue.NewArray();
                        for (int i = 0; i < n; i++)
                        {
                            int j = ccw ? i : RequestEdge(n, i);
                            double? actual = j < outcome.Value.EdgeSlopes.Count ? outcome.Value.EdgeSlopes[j] : null;
                            JsonValue edge = JsonValue.NewObject()
                                .Add("start", DrawTools.PointMmJson(outline[i]))
                                .Add("end", DrawTools.PointMmJson(outline[(i + 1) % n]))
                                .Add("defines_slope", actual.HasValue);
                            if (actual.HasValue)
                            {
                                edge.Add("slope_deg", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(Math.Atan(actual.Value), Quantity.Angle), 2)))
                                    .Add("slope_ratio", JsonValue.From(UnitConverterExtensions.Round(actual.Value, 4)));
                            }

                            edges.Append(edge);
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("id", outcome.Value.Id)
                            .Add("level", level.Name)
                            .Add("roof_type", type.FullName)
                            .Add("flat", outcome.Value.EdgeSlopes.All(s => !s.HasValue))
                            .Add("slope_source", source)
                            .Add("overhang_mm", JsonValue.From(UnitConverterExtensions.Round(overhang, 1)))
                            .Add("base_offset_mm", context.MmJson(outcome.Value.BaseOffset ?? baseOffset))
                            .Add("outline_area_m2", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(Math.Abs(PlanGeometry.SignedArea(footprint)), Quantity.Area), 3)))
                            .Add("edges", edges);
                        if (outcome.Value.Thickness.HasValue)
                        {
                            body.Add("thickness_mm", context.MmJson(outcome.Value.Thickness.Value));
                        }

                        return DrawTools.Result(CreateRoof, outcome.Warnings, body);
                    };
                });
        }

        /// <summary>
        /// Cạnh thứ <paramref name="j"/> của đường bao đảo chiều (điểm j = điểm n−1−j của khách) là cạnh nào của khách. Cạnh j đi từ
        /// điểm n−1−j tới n−2−j của khách, tức cạnh (n−2−j) mod n đi ngược. Hàm này cũng là hàm ngược của chính nó.
        /// </summary>
        internal static int RequestEdge(int n, int j) => (((n - 2 - j) % n) + n) % n;

        /// <summary>Bỏ điểm cuối trùng điểm đầu (nếu có), rồi kiểm đường bao (điểm trùng, tự cắt, gần như không có diện tích).</summary>
        internal static List<XY> Corners(IReadOnlyList<XY> points)
        {
            var corners = new List<XY>(points);
            if (corners.Count > 3 && corners[0].DistanceTo(corners[corners.Count - 1]) < ToolLimits.PointToleranceMm)
            {
                corners.RemoveAt(corners.Count - 1);
            }

            Check(corners, "boundary", null);
            return corners;
        }

        private static List<double> PlanSlopes(JsonValue args, int corners)
        {
            if (Args.Has(args, "edge_slopes_deg"))
            {
                List<double> slopes = args["edge_slopes_deg"].Items.Select(v => v.AsDouble ?? 0).ToList();
                if (slopes.Count != corners)
                {
                    throw new ToolException("Invalid arguments: edge_slopes_deg has " + I(slopes.Count) + " values but the boundary has " + I(corners)
                        + " edges (one per corner, after dropping a repeated closing point). Give one slope per edge, 0 for an edge that does not slope. Nothing was changed.");
                }

                return slopes;
            }

            double all = Args.Num(args, "slope_deg", ToolDefaults.RoofSlopeDeg);
            return Enumerable.Repeat(all, corners).ToList();
        }

        /// <summary>
        /// Đường bao mái: mỗi cạnh dời ra ngoài (phía không chứa đa giác) đúng <paramref name="overhang"/> mm, góc mới là giao của
        /// hai cạnh kề đã dời. Giữ thứ tự điểm của khách. Đua quá lớn làm đường bao tự cắt thì báo lỗi.
        /// </summary>
        internal static List<XY> Outline(IReadOnlyList<XY> corners, double overhang)
        {
            int n = corners.Count;
            if (overhang <= 0)
            {
                return corners.ToList();
            }

            double side = PlanGeometry.SignedArea(corners) > 0 ? 1 : -1;
            var outline = new List<XY>(n);
            for (int k = 0; k < n; k++)
            {
                XY before = corners[(k + n - 1) % n];
                XY at = corners[k];
                XY after = corners[(k + 1) % n];
                (double ux, double uy) = Unit(before, at);
                (double vx, double vy) = Unit(at, after);

                // Pháp tuyến ra ngoài: bên phải cạnh nếu đa giác ngược chiều kim đồng hồ, bên trái nếu cùng chiều.
                double n1x = side * uy, n1y = -side * ux, n2x = side * vy, n2y = -side * vx;
                double cross = (ux * vy) - (uy * vx);
                if (Math.Abs(cross) < 1e-9)
                {
                    // Hai cạnh thẳng hàng: góc chỉ dời theo pháp tuyến.
                    outline.Add(new XY(at.X + (n2x * overhang), at.Y + (n2y * overhang)));
                    continue;
                }

                // Giao của đường (at + n1·d) + t·u và (at + n2·d) + s·v.
                double px = (n2x - n1x) * overhang, py = (n2y - n1y) * overhang;
                double t = ((px * vy) - (py * vx)) / cross;
                outline.Add(new XY(at.X + (n1x * overhang) + (t * ux), at.Y + (n1y * overhang) + (t * uy)));
            }

            Check(outline, "boundary", "overhang_mm " + ToolContext.Text(overhang) + " is too large for this outline (the roof edge would cross itself). Use a smaller overhang_mm.");
            return outline;
        }

        private static (double X, double Y) Unit(XY from, XY to)
        {
            double length = from.DistanceTo(to);
            return ((to.X - from.X) / length, (to.Y - from.Y) / length);
        }

        /// <summary>Kiểm đa giác bằng bộ kiểm biên sàn có sẵn, đổi lời "floor" thành "roof" để Claude không nhầm lệnh.</summary>
        private static void Check(List<XY> polygon, string path, string? instead)
        {
            try
            {
                PlanGeometry.NormalizeBoundary(polygon, path);
            }
            catch (ToolException ex)
            {
                if (instead != null)
                {
                    throw new ToolException("Invalid arguments: " + instead + " Nothing was changed.", ex);
                }

                throw new ToolException(ex.Message.Replace("a floor boundary", "a roof boundary").Replace("around the floor", "around the roof"), ex);
            }
        }

        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
