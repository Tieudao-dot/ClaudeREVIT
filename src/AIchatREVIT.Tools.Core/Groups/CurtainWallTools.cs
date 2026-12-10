using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M4: tường kính có lưới và đố. Đăng ký ở ToolGroups.cs (// m4). Tường dựng như <c>create_walls</c>
    /// (<c>Wall.Create</c>) nhưng chỉ nhận loại tường kính (<see cref="TypeKind.CurtainWall"/>). Lưới thêm vào TỪNG tường (Đ11 phương
    /// án a, không đổi loại): đường đứng cách đều từ đầu tường, đường ngang cách đều từ chân tường; ô cuối có thể nhỏ hơn. Đố đặt trên
    /// mọi đoạn của các đường lưới vừa thêm. Số phần tử khai cho cổng tính trước đúng: tường + đường lưới + đố (đố trên một đường đứng
    /// = số đường ngang + 1, ngược lại). Tấm kính Revit tự chia lại theo lưới không đếm (như <c>create_walls</c> không đếm tấm kính
    /// của tường kính): ghi trong "Quyết định tự chọn" của <c>docs/ban-giao/m4.md</c>.
    /// </summary>
    internal static class CurtainWallTools
    {
        public const string CreateCurtainWalls = "create_curtain_walls";

        /// <summary>Nhóm M4 (một dòng đăng ký): tường kính, mái đùn, đường phân phòng.</summary>
        public static readonly IToolGroup Group = new ToolGroup(
            "m4-curtain-roof-room",
            new ToolEntry(CreateCurtainWalls, "Vẽ tường kính", Create),
            ExtrusionRoofTools.Entry,
            RoomSeparationTools.Entry);

        /// <summary>
        /// Đoạn thẳng viết gọn [[x, y], [x, y]] (mm, gốc toạ độ nội bộ), dùng chung ba lệnh M4: ba lệnh mới phải vừa ngân sách
        /// <c>tools/list</c> 3 600 ký tự của bước, điểm dạng {x_mm, y_mm} tốn gần gấp đôi (ghi trong "Quyết định tự chọn" của bàn giao).
        /// </summary>
        internal static ArraySchema Pair(string? description) =>
            new ArraySchema(description, new ArraySchema(null, new NumberSchema(null), 2, 2), 2, 2);

        /// <summary>Đọc đoạn [[x, y], [x, y]] (mm), kiểm toạ độ trong ±<see cref="ToolLimits.MaxCoordinateMm"/> (schema gọn không ghi).</summary>
        internal static (XY Start, XY End) PairMm(JsonValue pair, string path) => (XyMm(pair[0], path + "[0]"), XyMm(pair[1], path + "[1]"));

        private static XY XyMm(JsonValue point, string path)
        {
            double x = point[0].AsDouble ?? double.NaN;
            double y = point[1].AsDouble ?? double.NaN;
            if (double.IsNaN(x) || double.IsNaN(y) || Math.Abs(x) > ToolLimits.MaxCoordinateMm || Math.Abs(y) > ToolLimits.MaxCoordinateMm)
            {
                throw new ToolException("Invalid arguments: " + path + ": write the point as [x, y] in mm, within ±" + ToolContext.Text(ToolLimits.MaxCoordinateMm)
                    + " mm. Nothing was changed.");
            }

            return new XY(x, y);
        }

        private static ToolSpec Create()
        {
            ObjectSchema grid = new ObjectSchema("Per wall.")
                .Optional("vertical_spacing_mm", new NumberSchema("From start."))
                .Optional("horizontal_spacing_mm", new NumberSchema("From base."))
                .Optional("mullion_type", Schema.Name("kind=mullion"));
            ObjectSchema schema = new ObjectSchema()
                .Required("level", Schema.Name("Base."))
                .Required("curtain_type", Schema.Name("kind=curtain_wall"))
                .Required("segments", new ArraySchema("Walls.", Pair(null), 1, ToolLimits.MaxCurtainWalls))
                .Optional("height_mm", new NumberSchema("Or top_level."))
                .Optional("top_level", Schema.Name("Or height_mm."))
                .Optional("base_offset_mm", new NumberSchema("mm"))
                .Optional("grid", grid);

            return new ToolSpec(
                CreateCurtainWalls,
                "Curtain walls on segments [[x, y], [x, y]] (mm). grid: equal spacing from wall start (vertical lines) and base (horizontal), "
                + "last cell smaller; mullions on new lines. One undo step.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.NotBoth(args, "height_mm", "top_level");
                    var segments = new List<(XY Start, XY End)>();
                    List<JsonValue> items = args["segments"].Items.ToList();
                    for (int i = 0; i < items.Count; i++)
                    {
                        (XY start, XY end) = PairMm(items[i], Args.Path("segments", i));
                        if (start.DistanceTo(end) < ToolLimits.MinSegmentMm)
                        {
                            throw new ToolException("Invalid arguments: " + Args.Path("segments", i) + ": the wall is shorter than " + ToolContext.Text(ToolLimits.MinSegmentMm)
                                + " mm. Nothing was changed.");
                        }

                        segments.Add((start, end));
                    }

                    double? height = Args.OptNum(args, "height_mm");
                    if (height.HasValue && (double.IsNaN(height.Value) || height.Value <= 0 || height.Value > ToolLimits.MaxHeightMm))
                    {
                        throw new ToolException("Invalid arguments: height_mm must be above 0 and at most " + ToolContext.Text(ToolLimits.MaxHeightMm) + " mm. Nothing was changed.");
                    }

                    double baseOffsetMm = Args.Num(args, "base_offset_mm");
                    if (double.IsNaN(baseOffsetMm) || Math.Abs(baseOffsetMm) > ToolLimits.MaxHeightMm)
                    {
                        throw new ToolException("Invalid arguments: base_offset_mm must be within ±" + ToolContext.Text(ToolLimits.MaxHeightMm) + " mm. Nothing was changed.");
                    }

                    JsonValue gridArgs = args["grid"];
                    double? vertical = gridArgs.HasValue ? Spacing(gridArgs, "vertical_spacing_mm") : null;
                    double? horizontal = gridArgs.HasValue ? Spacing(gridArgs, "horizontal_spacing_mm") : null;
                    string? mullionName = gridArgs.HasValue ? Args.Str(gridArgs, "mullion_type") : null;
                    if (gridArgs.HasValue && vertical == null && horizontal == null)
                    {
                        throw new ToolException("Invalid arguments: grid needs vertical_spacing_mm and/or horizontal_spacing_mm. Nothing was changed.");
                    }

                    return context =>
                    {
                        LevelInfo level = context.FindLevel(Args.Str(args, "level")!, "level");
                        TypeInfo type = CurtainType(context, Args.Str(args, "curtain_type")!);
                        string? autoGrid = gridArgs.HasValue ? context.Backend.M4CurtainAutoGrid(type.Id) : null;
                        if (autoGrid != null)
                        {
                            throw new ToolException("grid: curtain wall type \"" + type.FullName + "\" already divides itself (" + autoGrid + "); added lines would overlap. "
                                + "Leave out grid, or use a curtain_type without automatic grid. Nothing was changed.");
                        }

                        TypeInfo? mullion = mullionName != null ? context.FindType(TypeKind.Mullion, mullionName, "grid.mullion_type", "Call list_types with kind=mullion.") : null;
                        double baseOffset = context.Units.Mm(baseOffsetMm);
                        DrawTools.VerticalExtent extent = DrawTools.ResolveExtent(context, args, level, baseOffset, "top_level");
                        double heightMm = context.Mm(extent.Height);

                        var plans = new List<WallPlan>();
                        for (int i = 0; i < segments.Count; i++)
                        {
                            double lengthMm = segments[i].Start.DistanceTo(segments[i].End);
                            List<double> verticals = vertical.HasValue ? Positions(lengthMm, vertical.Value) : new List<double>();
                            List<double> horizontals = horizontal.HasValue ? Positions(heightMm, horizontal.Value) : new List<double>();
                            if (verticals.Count + horizontals.Count > ToolLimits.MaxCurtainGridLines)
                            {
                                throw new ToolException("grid: " + Args.Path("segments", i) + " would get " + I(verticals.Count + horizontals.Count) + " grid lines; at most "
                                    + I(ToolLimits.MaxCurtainGridLines) + " per wall. Use a larger spacing. Nothing was changed.");
                            }

                            int mullions = mullion == null ? 0 : (verticals.Count * (horizontals.Count + 1)) + (horizontals.Count * (verticals.Count + 1));
                            plans.Add(new WallPlan(segments[i].Start, segments[i].End, lengthMm, verticals, horizontals, mullions));
                        }

                        int lines = plans.Sum(p => p.Verticals.Count + p.Horizontals.Count);
                        int mullionCount = plans.Sum(p => p.Mullions);
                        int count = plans.Count + lines + mullionCount;
                        var intent = new WriteIntent(CreateCurtainWalls, count, false,
                            "Vẽ " + I(plans.Count) + " tường kính" + (lines > 0 ? ", " + I(lines) + " đường lưới" : string.Empty)
                            + (mullionCount > 0 ? ", " + I(mullionCount) + " đố" : string.Empty) + ".");
                        WriteOutcome<List<CreatedCurtainWall>> outcome = context.Write(intent, writer => plans.Select(p => writer.CreateCurtainWall(new CurtainWallRequest
                        {
                            Wall = new WallRequest
                            {
                                Start = DrawTools.ToInternal(context, p.Start),
                                End = DrawTools.ToInternal(context, p.End),
                                TypeId = type.Id,
                                LevelId = level.Id,
                                TopLevelId = extent.TopLevel?.Id,
                                Height = extent.Height,
                                BaseOffset = baseOffset,
                            },
                            VerticalLines = p.Verticals.Select(d => context.Units.Mm(d)).ToList(),
                            HorizontalLines = p.Horizontals.Select(d => context.Units.Mm(d)).ToList(),
                            MullionTypeId = mullion?.Id,
                            MaxMullions = p.Mullions,
                        })).ToList());

                        JsonValue walls = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            CreatedCurtainWall wall = outcome.Value[i];
                            WallPlan plan = plans[i];
                            double actualLength = context.Mm(wall.Length);
                            double actualHeight = context.Mm(wall.Height);
                            JsonValue item = JsonValue.NewObject()
                                .Add("id", wall.Id)
                                .Add("start", DrawTools.PointMmJson(plan.Start))
                                .Add("end", DrawTools.PointMmJson(plan.End))
                                .Add("length_mm", context.MmJson(wall.Length))
                                .Add("height_mm", context.MmJson(wall.Height))
                                .Add("vertical_lines", wall.VerticalLines)
                                .Add("horizontal_lines", wall.HorizontalLines)
                                .Add("cells", (wall.VerticalLines + 1) * (wall.HorizontalLines + 1))
                                .Add("mullions", wall.Mullions);
                            if (plan.Verticals.Count > 0)
                            {
                                item.Add("cell_width_mm", Mm(vertical!.Value)).Add("last_cell_width_mm", Mm(actualLength - plan.Verticals[plan.Verticals.Count - 1]));
                            }

                            if (plan.Horizontals.Count > 0)
                            {
                                item.Add("cell_height_mm", Mm(horizontal!.Value)).Add("top_cell_height_mm", Mm(actualHeight - plan.Horizontals[plan.Horizontals.Count - 1]));
                            }

                            walls.Append(item);
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("curtain_type", type.FullName)
                            .Add("height_source", extent.Source)
                            .Add("base_offset_mm", context.MmJson(baseOffset));
                        if (mullion != null)
                        {
                            body.Add("mullion_type", mullion.FullName);
                        }

                        if (!gridArgs.HasValue)
                        {
                            body.Add("grid_note", "No grid added; the curtain type's own grid (if any) applies.");
                        }

                        return DrawTools.Result(CreateCurtainWalls, outcome.Warnings, body.Add("walls", walls));
                    };
                });
        }

        /// <summary>
        /// Vị trí các đường lưới (mm) cách đều <paramref name="spacing"/> từ 0, bỏ đường cách đầu kia dưới <see cref="ToolLimits.MinSegmentMm"/>
        /// (ô cuối quá mỏng). Đường đứng: <paramref name="extent"/> là chiều dài tường; đường ngang: chiều cao tường.
        /// </summary>
        internal static List<double> Positions(double extent, double spacing)
        {
            var positions = new List<double>();
            for (int k = 1; (k * spacing) < extent - ToolLimits.MinSegmentMm; k++)
            {
                positions.Add(k * spacing);
                if (positions.Count > ToolLimits.MaxCurtainGridLines)
                {
                    break; // đủ để báo vượt trần; không dựng danh sách vô hạn
                }
            }

            return positions;
        }

        /// <summary>Loại tường kính; tên là loại tường thường thì gợi ý <c>create_walls</c>.</summary>
        private static TypeInfo CurtainType(ToolContext context, string name)
        {
            try
            {
                return context.FindType(TypeKind.CurtainWall, name, "curtain_type", "Call list_types with kind=curtain_wall.");
            }
            catch (ToolException)
            {
                HashSet<long> curtain = new HashSet<long>(context.Backend.GetTypes(TypeKind.CurtainWall).Select(t => t.Id));
                TypeInfo? basic = context.Backend.GetTypes(TypeKind.Wall).FirstOrDefault(t => !curtain.Contains(t.Id)
                    && (string.Equals(t.FullName, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.TypeName, name, StringComparison.OrdinalIgnoreCase)));
                if (basic != null)
                {
                    throw new ToolException("curtain_type: \"" + basic.FullName + "\" is not a curtain wall type. Use create_walls for it, or pick a type from "
                        + "list_types kind=curtain_wall. Nothing was changed.");
                }

                throw;
            }
        }

        private static double? Spacing(JsonValue grid, string key)
        {
            double? value = Args.OptNum(grid, key);
            if (value.HasValue && (double.IsNaN(value.Value) || value.Value < ToolLimits.MinCurtainSpacingMm || value.Value > ToolLimits.MaxCurtainSpacingMm))
            {
                throw new ToolException("Invalid arguments: grid." + key + " must be between " + ToolContext.Text(ToolLimits.MinCurtainSpacingMm) + " and "
                    + ToolContext.Text(ToolLimits.MaxCurtainSpacingMm) + " mm. Nothing was changed.");
            }

            return value;
        }

        private static JsonValue Mm(double mm) => JsonValue.From(UnitConverterExtensions.Round(mm, 1));

        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);

        private sealed class WallPlan
        {
            public WallPlan(XY start, XY end, double lengthMm, List<double> verticals, List<double> horizontals, int mullions)
            {
                Start = start;
                End = end;
                LengthMm = lengthMm;
                Verticals = verticals;
                Horizontals = horizontals;
                Mullions = mullions;
            }

            public XY Start { get; }

            public XY End { get; }

            public double LengthMm { get; }

            public List<double> Verticals { get; }

            public List<double> Horizontals { get; }

            public int Mullions { get; }
        }
    }
}
