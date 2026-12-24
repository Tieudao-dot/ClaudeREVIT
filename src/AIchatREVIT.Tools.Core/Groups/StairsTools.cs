using System;
using System.Collections.Generic;
using System.Linq;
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
                .Optional("stairs_type", Schema.Name("Stairs type, \"Family: Type\" or the type name (from list_types kind=stairs). Default: the project's default stairs type."))
                .Optional("through_levels", new ArraySchema("More levels above top_level to continue the same stairs to (a multistory stair: base_level to top_level is repeated on each storey).",
                    Schema.Name("Level name."), 1, ToolLimits.MaxStairsThroughLevels))
                .Optional("railings", new BooleanSchema("Make sure the stairs have railings: if Revit made none, add them (default true). false = no railings: the ones Revit makes for these new stairs are removed.", ToolDefaults.StairsAutoRailing))
                .Optional("railing_type", Schema.Name("Railing type, \"Family: Type\" or the type name (from list_types kind=railing). Default: the project's default railing type."))
                .Optional("cut_floor_above", new BooleanSchema("Cut a hole in the floor at top_level where the stairs go through (default false). That changes the existing floor.", false));

            return new ToolSpec(
                CreateStairs,
                "Create ONE straight single-run stair from base_level up to top_level, as one undo step (call again for more stairs). Points in mm "
                + "from the project's internal origin. Give direction_deg (recommended) or end. Riser count and heights follow the stairs type. "
                + "through_levels continues the stairs up several storeys. Returns the stairs id, actual risers, riser height, tread depth, "
                + "run width and walking line in mm, and the railings found.",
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
                        if (topLevel.ProjectElevation <= baseLevel.ProjectElevation + context.Units.Mm(ToolLimits.PointToleranceMm))
                        {
                            throw new ToolException("top_level: level \"" + topLevel.Name + "\" (" + ToolContext.Text(context.Mm(topLevel.ProjectElevation)) + " mm) is not above base_level \""
                                + baseLevel.Name + "\" (" + ToolContext.Text(context.Mm(baseLevel.ProjectElevation)) + " mm). Stairs go up: swap the levels or choose a higher top_level. Nothing was changed.");
                        }

                        TypeInfo type = context.FindType(TypeKind.Stairs, Args.Str(args, "stairs_type"), "stairs_type", "Call list_types with kind=stairs.");
                        XY direction = default;
                        if (!end.HasValue)
                        {
                            double angle = context.Units.ToInternal(Args.Num(args, "direction_deg"), Quantity.Angle);
                            direction = new XY(Math.Cos(angle), Math.Sin(angle));
                        }

                        double? width = Args.OptNum(args, "width_mm");
                        List<LevelInfo> through = ThroughLevels(context, args, baseLevel, topLevel);
                        TypeInfo? railing = RailingType(context, args);
                        bool cut = Args.Bool(args, "cut_floor_above", false);
                        var details = new List<string>();
                        if (through.Count > 0)
                        {
                            details.Add("Nối tiếp lên " + DrawTools.Count(through.Count) + " tầng nữa: " + string.Join(", ", through.Select(l => l.Name)));
                        }

                        if (cut)
                        {
                            details.Add("Khoét lỗ trên sàn có sẵn của tầng " + topLevel.Name);
                        }

                        // Khoét sàn SỬA sàn có sẵn của tầng đỉnh (bước test LV1-L1, lỗi giao cho L2): các sàn đó tính là phần tử có sẵn bị sửa, nên cộng vào số
                        // khai cho cổng (hỏi lại khi quá ngưỡng 50 / cộng dồn trong lượt, như mọi lệnh sửa) và vào danh sách kiểm workshared. Chưa biết sàn nào
                        // chồng lên cầu thang trước khi chạy, nên đếm cận trên: mọi sàn của tầng đỉnh. Không nằm trong "kế hoạch tạo mới".
                        List<long> floorsToCut = cut
                            ? context.Backend.ListElements(context.Catalog["floor"]).Where(f => f.LevelId == topLevel.Id).Select(f => f.Id).Distinct().ToList()
                            : new List<long>();
                        // Mỗi tầng nối thêm thêm một cầu thang của tầng đó vào mô hình, nên cổng an toàn đếm 1 + số tầng nối thêm (cộng sàn có thể bị khoét).
                        var intent = new WriteIntent(CreateStairs, 1 + through.Count + floorsToCut.Count, false, "Vẽ 1 cầu thang từ " + baseLevel.Name + " lên " + (through.Count > 0 ? through[through.Count - 1].Name : topLevel.Name) + ".",
                            details, floorsToCut.Count > 0 ? floorsToCut : null, scope: WriteScope.StairsEdit);
                        WriteOutcome<CreatedStairs> outcome = context.Write(intent, writer => writer.CreateStraightStairs(new StairsRequest
                        {
                            BaseLevelId = baseLevel.Id,
                            TopLevelId = topLevel.Id,
                            TypeId = type.Id,
                            Start = DrawTools.ToInternal(context, start),
                            End = end.HasValue ? DrawTools.ToInternal(context, end.Value) : (XY?)null,
                            Direction = direction,
                            Width = width.HasValue ? context.Units.Mm(width.Value) : (double?)null,
                            ThroughLevelIds = through.Select(l => l.Id).ToList(),
                            RailingTypeId = railing?.Id,
                            CutFloorLevelId = cut ? topLevel.Id : (long?)null,
                            RemoveRailings = !Args.Bool(args, "railings", ToolDefaults.StairsAutoRailing),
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
                            bool wanted = Args.Bool(args, "railings", ToolDefaults.StairsAutoRailing);
                            if (!wanted && stairs.RailingsRemoved > 0)
                            {
                                body.Add("railings_removed", stairs.RailingsRemoved);
                            }

                            if (!wanted && railings.Value > 0)
                            {
                                body.Add("railings_note", "railings is false, but the railings Revit made for these stairs could not be removed, so they are still there. "
                                    + "Tell the user; remove them only if the user asks.");
                            }
                            else if (railings.Value == 0 && !(stairs.RailingsRemoved > 0))
                            {
                                body.Add("railings_note", wanted && railing == null
                                    ? "The project has no railing type loaded, so no railing was added. Load one (Insert > Load Family > Architecture > Railing) and use Architecture > Railing > Place on Stair/Ramp."
                                    : "No railings were created. If the user wants them: Architecture > Railing > Place on Stair/Ramp.");
                            }
                        }

                        if (stairs.RailingsAdded > 0)
                        {
                            body.Add("railings_added", stairs.RailingsAdded)
                                .Add("railings_added_note", "Revit made no railings, so " + DrawTools.Count(stairs.RailingsAdded) + " were added afterwards; Ctrl+Z may take two presses to undo the stairs and their railings.");
                        }

                        if (through.Count > 0)
                        {
                            body.Add("through_levels", JsonValue.ArrayOf(through.Select(l => l.Name).ToList()))
                                .Add("levels_connected", stairs.ConnectedLevels);
                        }

                        if (cut)
                        {
                            body.Add("floors_cut", stairs.FloorsCut);
                            if (stairs.FloorsCut == 0)
                            {
                                body.Add("floors_cut_note", "No floor at " + topLevel.Name + " lies over the stairs, so nothing was cut. Use create_openings if a hole is still needed.");
                            }
                        }

                        return DrawTools.Result(CreateStairs, outcome.Warnings, body);
                    };
                });
        }

        /// <summary>Các tầng nối thêm của cầu thang nhiều tầng: phải cao hơn tầng đỉnh, không trùng nhau; trả theo thứ tự từ thấp lên cao.</summary>
        private static List<LevelInfo> ThroughLevels(ToolContext context, JsonValue args, LevelInfo baseLevel, LevelInfo topLevel)
        {
            var levels = new List<LevelInfo>();
            if (!Args.Has(args, "through_levels"))
            {
                return levels;
            }

            JsonValue names = args["through_levels"];
            for (int i = 0; i < names.Count; i++)
            {
                LevelInfo level = context.FindLevel(names[i].AsString!, Args.Path("through_levels", i));
                if (level.ProjectElevation <= topLevel.ProjectElevation + context.Units.Mm(ToolLimits.PointToleranceMm))
                {
                    throw new ToolException(Args.Path("through_levels", i) + ": level \"" + level.Name + "\" (" + ToolContext.Text(context.Mm(level.ProjectElevation))
                        + " mm) must be above top_level \"" + topLevel.Name + "\" (" + ToolContext.Text(context.Mm(topLevel.ProjectElevation)) + " mm). Nothing was changed.");
                }

                if (levels.Any(l => l.Id == level.Id))
                {
                    throw new ToolException(Args.Path("through_levels", i) + ": level \"" + level.Name + "\" is listed twice. Nothing was changed.");
                }

                levels.Add(level);
            }

            return levels.OrderBy(l => l.ProjectElevation).ToList();
        }

        /// <summary>Loại lan can dùng khi tự dựng lan can: loại khách chọn, hoặc loại mặc định, hoặc loại đầu tiên; null nếu không cần hay dự án không có.</summary>
        private static TypeInfo? RailingType(ToolContext context, JsonValue args)
        {
            if (!Args.Bool(args, "railings", ToolDefaults.StairsAutoRailing))
            {
                return null;
            }

            if (Args.Str(args, "railing_type") != null)
            {
                return context.FindType(TypeKind.Railing, Args.Str(args, "railing_type"), "railing_type", "Call list_types with kind=railing.");
            }

            IReadOnlyList<TypeInfo> all = context.Backend.GetTypes(TypeKind.Railing);
            long? defaultId = context.Backend.GetDefaultTypeId(TypeKind.Railing);
            return all.FirstOrDefault(t => defaultId.HasValue && t.Id == defaultId.Value) ?? all.OrderBy(t => t.FullName, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        }
    }
}
