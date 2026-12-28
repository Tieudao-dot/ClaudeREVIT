using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng L1 (11/12/2026): phần phụ của <c>create_walls</c> và <c>create_floor</c> nâng cấp Z (tường cong, đường định vị,
    /// lỗ và dốc của sàn, các trường Z trong kết quả). Phần Revit thật ở <c>Tools/RevitWriter.cs</c> và <c>RevitWriter.Lv1L1.cs</c>.
    /// </summary>
    internal static partial class DrawTools
    {
        /// <summary>Tên đường định vị Claude gửi, theo thứ tự của <see cref="Lv1L1LocationLine"/>.</summary>
        internal static readonly string[] LocationLineNames = { "center", "core_center", "finish_exterior", "finish_interior", "core_exterior", "core_interior" };

        internal static Lv1L1LocationLine? ParseLocationLine(string? name)
        {
            if (name == null)
            {
                return null;
            }

            int index = Array.IndexOf(LocationLineNames, name);
            if (index < 0)
            {
                throw new ToolException("Invalid arguments: location_line \"" + name + "\" is not one of " + string.Join(", ", LocationLineNames) + ". Nothing was changed.");
            }

            return (Lv1L1LocationLine)index;
        }

        /// <summary>
        /// Tầng chân: <c>level</c> (tên cũ) hoặc <c>base_level</c> (tên của bộ tham số Z dùng chung), cùng nghĩa; cho cả hai thì phải
        /// giống nhau; không cho cái nào thì lỗi rõ.
        /// </summary>
        internal static string BaseLevelName(JsonValue args)
        {
            string? level = Args.Str(args, "level");
            string? baseLevel = Args.Str(args, ZParameters.BaseLevel);
            if (level != null && baseLevel != null && !string.Equals(level, baseLevel, StringComparison.OrdinalIgnoreCase))
            {
                throw new ToolException("Invalid arguments: level \"" + level + "\" and base_level \"" + baseLevel + "\" are the same thing but differ. Give only one of them. Nothing was changed.");
            }

            string? name = level ?? baseLevel;
            if (name == null)
            {
                throw new ToolException("Invalid arguments: give \"level\" (or base_level): the name of the base level, from list_levels. Nothing was changed.");
            }

            return name;
        }

        /// <summary>Ba điểm trên cung không được gần thẳng hàng (Revit không dựng được cung gần như thẳng).</summary>
        internal static void CheckArc(XY start, XY end, XY through, string path)
        {
            double chord = start.DistanceTo(end);
            double cross = ((end.X - start.X) * (through.Y - start.Y)) - ((end.Y - start.Y) * (through.X - start.X));
            double sagitta = chord < double.Epsilon ? 0 : Math.Abs(cross) / chord;
            if (sagitta < ToolLimits.MinArcSagittaMm)
            {
                throw new ToolException("Invalid arguments: " + path + ".arc_through is only " + ToolContext.Text(sagitta) + " mm from the line start–end, so the arc would be "
                    + "almost straight. Move it at least " + ToolContext.Text(ToolLimits.MinArcSagittaMm) + " mm away from that line, or leave arc_through out for a straight wall. Nothing was changed.");
            }
        }

        /// <summary>Thêm cao độ chân / đỉnh vào kết quả: <c>base_z_mm</c>, <c>top_z_mm</c>, <c>base_level</c>, <c>top_level</c>, <c>top_offset_mm</c>.</summary>
        internal static void AddZ(ToolContext context, JsonValue body, LevelInfo baseLevel, double baseOffset, double height, VerticalExtent extent)
        {
            double baseZ = baseLevel.ProjectElevation + baseOffset;
            body.Add("base_level", baseLevel.Name)
                .Add("base_z_mm", context.MmJson(baseZ))
                .Add("top_z_mm", context.MmJson(baseZ + height));
            if (extent.TopLevel != null)
            {
                body.Add("top_level", extent.TopLevel.Name).Add("top_offset_mm", context.MmJson(extent.TopOffset));
            }
        }

        // ----- sàn: lỗ và dốc -----

        /// <summary>Mũi tên dốc của sàn (mm) và độ dốc.</summary>
        internal sealed class FloorSlope
        {
            public FloorSlope(XY from, XY to, double angleDeg)
            {
                From = from;
                To = to;
                AngleDeg = angleDeg;
            }

            public XY From { get; }

            public XY To { get; }

            public double AngleDeg { get; }
        }

        internal static FloorSlope PlanSlope(JsonValue slope, IReadOnlyList<XY> boundary)
        {
            XY from = Args.PointMm(slope["from"]);
            XY to = Args.PointMm(slope["to"]);
            if (from.DistanceTo(to) < ToolLimits.MinSegmentMm)
            {
                throw new ToolException("Invalid arguments: slope.from and slope.to are almost the same point; the slope arrow needs a direction. Nothing was changed.");
            }

            return new FloorSlope(from, to, Args.Num(slope, "angle_deg"));
        }

        /// <summary>
        /// Kiểm các lỗ của sàn trên luồng nền: mỗi lỗ là đa giác không tự cắt, nằm hẳn trong đường bao, không chạm đường bao, không
        /// chạm hay lồng nhau. Trả các lỗ đã chuẩn hoá (ngược chiều kim đồng hồ).
        /// </summary>
        internal static List<List<XY>> PlanHoles(JsonValue args, IReadOnlyList<XY> outline)
        {
            var holes = new List<List<XY>>();
            if (!Args.Has(args, "holes"))
            {
                return holes;
            }

            JsonValue list = args["holes"];
            for (int i = 0; i < list.Count; i++)
            {
                string path = Args.Path("holes", i);
                List<XY> hole = PlanGeometry.NormalizeBoundary(list[i].Items.Select(Args.PointMm).ToList(), path);
                double width = hole.Max(p => p.X) - hole.Min(p => p.X);
                double depth = hole.Max(p => p.Y) - hole.Min(p => p.Y);
                if (width < ToolLimits.MinOpeningSizeMm || depth < ToolLimits.MinOpeningSizeMm)
                {
                    throw new ToolException("Invalid arguments: " + path + " is only " + ToolContext.Text(width) + " × " + ToolContext.Text(depth) + " mm; a hole must be at least "
                        + ToolContext.Text(ToolLimits.MinOpeningSizeMm) + " mm in each direction (sizes are in millimetres). Nothing was changed.");
                }

                if (!hole.All(p => Lv1L1Geometry.StrictlyInside(outline, p)) || EdgesTouch(hole, outline))
                {
                    throw new ToolException("Invalid arguments: " + path + " is not completely inside the floor outline (or touches its edge). Keep every hole corner "
                        + "inside the boundary and away from its edges; for a notch at the edge, change the boundary instead. Nothing was changed.");
                }

                for (int j = 0; j < holes.Count; j++)
                {
                    if (EdgesTouch(hole, holes[j]) || hole.Any(p => Lv1L1Geometry.StrictlyInside(holes[j], p)) || holes[j].Any(p => Lv1L1Geometry.StrictlyInside(hole, p)))
                    {
                        throw new ToolException("Invalid arguments: " + path + " overlaps holes[" + j.ToString(CultureInfo.InvariantCulture) + "]. Holes must be separate. Nothing was changed.");
                    }
                }

                holes.Add(hole);
            }

            return holes;
        }

        private static bool EdgesTouch(IReadOnlyList<XY> a, IReadOnlyList<XY> b)
        {
            for (int i = 0; i < a.Count; i++)
            {
                XY p1 = a[i];
                XY p2 = a[(i + 1) % a.Count];
                for (int j = 0; j < b.Count; j++)
                {
                    if (PlanGeometry.SegmentsIntersect(p1, p2, b[j], b[(j + 1) % b.Count]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>Hình học mặt bằng phụ của luồng L1 (điểm trong đa giác, độ dài cung).</summary>
    public static class Lv1L1Geometry
    {
        /// <summary>Điểm nằm hẳn trong đa giác (không tính trên cạnh), theo luật chẵn lẻ.</summary>
        public static bool StrictlyInside(IReadOnlyList<XY> polygon, XY point)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                XY a = polygon[i];
                XY b = polygon[j];
                if (((a.Y > point.Y) != (b.Y > point.Y)) && (point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X))
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>
        /// Độ dài cung đi qua ba điểm (đầu, cuối, một điểm trên cung): đường tròn ngoại tiếp rồi cung từ đầu tới cuối chứa điểm đó.
        /// Ba điểm thẳng hàng thì trả khoảng cách đầu – cuối.
        /// </summary>
        public static double ArcLength(XY start, XY end, XY through)
        {
            double a = end.DistanceTo(through);
            double b = start.DistanceTo(through);
            double c = start.DistanceTo(end);
            double twiceArea = Math.Abs(((end.X - start.X) * (through.Y - start.Y)) - ((end.Y - start.Y) * (through.X - start.X)));
            if (twiceArea < 1e-9)
            {
                return c;
            }

            double radius = a * b * c / (2 * twiceArea);
            double half = Math.Min(1, c / (2 * radius));
            double minor = 2 * Math.Asin(half);

            // Điểm trên cung nhỏ khi góc nội tiếp tại điểm đó tù: tích vô hướng hai cạnh nối nó với hai đầu âm.
            double dot = ((start.X - through.X) * (end.X - through.X)) + ((start.Y - through.Y) * (end.Y - through.Y));
            double angle = dot < 0 ? minor : (2 * Math.PI) - minor;
            return radius * angle;
        }
    }
}
