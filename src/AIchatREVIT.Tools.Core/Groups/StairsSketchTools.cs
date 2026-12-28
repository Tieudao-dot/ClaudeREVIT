using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M3: cầu thang theo nét (Đ13 phương án a). Đăng ký ở ToolGroups.cs (// m3). Claude đưa đường đi giữa vế
    /// của từng vế (đoạn thẳng, cung khai bằng điểm giữa <c>arc_through</c>); add-in kiểm và sắp hình học
    /// (<see cref="SketchedRunGeometry.Layout"/>: cắt bớt ở chiếu nghỉ góc, chiếu nghỉ dự phòng), phần ghi Revit dựng biên, đường bậc,
    /// chia số bậc theo chiều dài và đặt chiếu nghỉ giữa các vế. Cả cầu thang là MỘT bước Ctrl+Z
    /// (<see cref="WriteScope.StairsEdit"/>, như <c>create_stairs</c> của N2). Cũng chứa hàm phụ dùng chung với
    /// <see cref="StairsSpiralTools"/> (điểm gọn, tầng, lan can).
    /// </summary>
    internal static class StairsSketchTools
    {
        public const string CreateSketchedStairs = "create_sketched_stairs";

        /// <summary>Nhóm M3: cầu thang xoắn rồi cầu thang theo nét.</summary>
        public static readonly IToolGroup Group = new ToolGroup(
            "m3-stairs",
            StairsSpiralTools.Entry,
            new ToolEntry(CreateSketchedStairs, "Vẽ cầu thang theo nét", Sketched));

        /// <summary>Điểm {x_mm, y_mm} viết gọn (ngân sách <c>tools/list</c>); giới hạn toạ độ kiểm ở <see cref="PointMm"/>.</summary>
        internal static ObjectSchema Point(string? description) => new ObjectSchema(description)
            .Required("x_mm", new NumberSchema("mm"))
            .Required("y_mm", new NumberSchema("mm"));

        /// <summary>Đọc điểm mm, kiểm toạ độ trong ±<see cref="ToolLimits.MaxCoordinateMm"/> (schema gọn không ghi giới hạn).</summary>
        internal static XY PointMm(JsonValue point, string path)
        {
            XY p = Args.PointMm(point);
            if (double.IsNaN(p.X) || double.IsNaN(p.Y) || Math.Abs(p.X) > ToolLimits.MaxCoordinateMm || Math.Abs(p.Y) > ToolLimits.MaxCoordinateMm)
            {
                throw new ToolException("Invalid arguments: " + path + ": coordinates must be within ±" + ToolContext.Text(ToolLimits.MaxCoordinateMm) + " mm. Nothing was changed.");
            }

            return p;
        }

        /// <summary>Bề rộng vế (mm) nếu có, kiểm trong [<see cref="ToolLimits.MinStairsWidthMm"/>, <see cref="ToolLimits.MaxStairsWidthMm"/>] (schema gọn không ghi).</summary>
        internal static double? WidthMm(JsonValue args)
        {
            double? width = Args.OptNum(args, "width_mm");
            if (width.HasValue && (double.IsNaN(width.Value) || width.Value < ToolLimits.MinStairsWidthMm || width.Value > ToolLimits.MaxStairsWidthMm))
            {
                throw new ToolException("Invalid arguments: width_mm must be between " + ToolContext.Text(ToolLimits.MinStairsWidthMm) + " and "
                    + ToolContext.Text(ToolLimits.MaxStairsWidthMm) + " mm. Nothing was changed.");
            }

            return width;
        }

        /// <summary>Tầng dưới, tầng trên (tầng trên phải cao hơn), như <c>create_stairs</c> của N2.</summary>
        internal static (LevelInfo Base, LevelInfo Top) Levels(ToolContext context, JsonValue args)
        {
            LevelInfo baseLevel = context.FindLevel(Args.Str(args, "base_level")!, "base_level");
            LevelInfo topLevel = context.FindLevel(Args.Str(args, "top_level")!, "top_level");
            if (topLevel.ProjectElevation <= baseLevel.ProjectElevation + context.Units.Mm(ToolLimits.PointToleranceMm))
            {
                throw new ToolException("top_level: level \"" + topLevel.Name + "\" (" + ToolContext.Text(context.Mm(topLevel.ProjectElevation)) + " mm) is not above base_level \""
                    + baseLevel.Name + "\" (" + ToolContext.Text(context.Mm(baseLevel.ProjectElevation)) + " mm). Stairs go up: swap the levels or choose a higher top_level. Nothing was changed.");
            }

            return (baseLevel, topLevel);
        }

        /// <summary>Số lan can Revit tự dựng, đọc SAU khi bước hoàn tác đã đóng (như N2); 0 thì nhắc cách thêm.</summary>
        internal static void AddRailings(ToolContext context, JsonValue body, long stairsId)
        {
            int? railings = context.Backend.CountStairsRailings(stairsId);
            if (railings.HasValue)
            {
                body.Add("railings", railings.Value);
                if (railings.Value == 0)
                {
                    body.Add("railings_note", "Revit created no railings. If the user wants them: Architecture > Railing > Place on Stair/Ramp.");
                }
            }
        }

        private static ToolSpec Sketched()
        {
            ObjectSchema point = Point(null)
                .Optional("arc_through", new BooleanSchema("Arc mid-point."));
            ObjectSchema schema = new ObjectSchema()
                .Required("base_level", Schema.Name("Bottom."))
                .Required("top_level", Schema.Name("Top."))
                .Required("width_mm", new NumberSchema("mm"))
                .Required("runs", new ArraySchema("Runs, bottom up.", new ArraySchema(null, point, 2, ToolLimits.MaxStairsPathPoints), 1, ToolLimits.MaxSketchedRuns))
                .Optional("stairs_type", Schema.Name("kind=stairs"));

            return new ToolSpec(
                CreateSketchedStairs,
                "ONE stair on smooth walking lines (mm), one undo step. Split at corners: next run from previous end = L landing, beside = U.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    double widthMm = WidthMm(args)!.Value;
                    var runs = new List<IReadOnlyList<PathPoint>>();
                    List<JsonValue> runItems = args["runs"].Items.ToList();
                    for (int i = 0; i < runItems.Count; i++)
                    {
                        List<JsonValue> pointItems = runItems[i].Items.ToList();
                        runs.Add(pointItems.Select((p, j) => new PathPoint(PointMm(p, "runs[" + i + "][" + j + "]"), Args.Bool(p, "arc_through", false))).ToList());
                    }

                    return context =>
                    {
                        (LevelInfo baseLevel, LevelInfo topLevel) = Levels(context, args);
                        TypeInfo type = context.FindType(TypeKind.Stairs, Args.Str(args, "stairs_type"), "stairs_type", "Call list_types with kind=stairs.");

                        // Hình học thuần toán, kiểm trước cổng an toàn (không chạm Revit): sai thì từ chối, mô hình không đổi.
                        SketchedLayout layoutMm = SketchedRunGeometry.Layout(runs, widthMm, context.Units);
                        var request = new SketchedStairsRequest
                        {
                            BaseLevelId = baseLevel.Id,
                            TopLevelId = topLevel.Id,
                            TypeId = type.Id,
                            Width = context.Units.Mm(widthMm),
                            Layout = layoutMm.Map(p => DrawTools.ToInternal(context, p)),
                        };

                        var intent = new WriteIntent(CreateSketchedStairs, 1, false,
                            "Vẽ 1 cầu thang " + runs.Count + " vế rộng " + ToolContext.Text(widthMm) + " mm từ " + baseLevel.Name + " lên " + topLevel.Name + ".", scope: WriteScope.StairsEdit);
                        WriteOutcome<CreatedSketchedStairs> outcome = context.Write(intent, writer => writer.CreateSketchedStairs(request));

                        CreatedSketchedStairs stairs = outcome.Value;
                        JsonValue runsJson = JsonValue.NewArray();
                        for (int i = 0; i < stairs.Runs.Count; i++)
                        {
                            CreatedSketchedRun run = stairs.Runs[i];
                            IReadOnlyList<PlanCurve> path = request.Layout.Runs[i];
                            runsJson.Append(JsonValue.NewObject()
                                .Add("id", run.Id)
                                .Add("risers", run.Risers)
                                .Add("tread_depth_mm", context.MmJson(run.TreadDepth))
                                .Add("length_mm", context.MmJson(run.Length))
                                .Add("base_offset_mm", context.MmJson(run.BaseElevation))
                                .Add("start", Args.PointJson(context, path[0].Start))
                                .Add("end", Args.PointJson(context, path[path.Count - 1].End)));
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("id", stairs.Id)
                            .Add("base_level", baseLevel.Name)
                            .Add("top_level", topLevel.Name)
                            .Add("stairs_type", type.FullName)
                            .Add("height_mm", context.MmJson(stairs.Height))
                            .Add("risers", stairs.Risers)
                            .Add("riser_height_mm", context.MmJson(stairs.RiserHeight))
                            .Add("width_mm", context.MmJson(request.Width))
                            .Add("runs", runsJson)
                            .Add("landings", JsonValue.ArrayOf(stairs.Landings));
                        if (request.Layout.CornerJoints.Any(c => c))
                        {
                            body.Add("corner_note", "Where a run starts at the previous run's end, both runs were shortened by half the width to make room for the corner landing.");
                        }

                        List<int> shallow = Enumerable.Range(0, stairs.Runs.Count)
                            .Where(i => stairs.Runs[i].TreadDepth < stairs.TypeTreadDepth - context.Units.Mm(ToolLimits.PointToleranceMm)).ToList();
                        if (shallow.Count > 0)
                        {
                            body.Add("tread_note", "Treads of run " + string.Join(", ", shallow.Select(i => i + 1)) + " are shorter than the type's "
                                + ToolContext.Text(context.Mm(stairs.TypeTreadDepth)) + " mm: the walking lines are short for " + stairs.Risers
                                + " risers. Tell the user; lengthen the runs if they want standard treads.");
                        }

                        AddRailings(context, body, stairs.Id);
                        return DrawTools.Result(CreateSketchedStairs, outcome.Warnings, body);
                    };
                });
        }
    }
}
