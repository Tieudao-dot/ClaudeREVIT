using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Lệnh vẽ: tầng, lưới trục, tường, sàn. Mỗi lệnh nhận danh sách và tạo tất cả trong một Transaction.</summary>
    internal static partial class DrawTools
    {
        public static ToolSpec CreateLevel()
        {
            ObjectSchema level = new ObjectSchema()
                .Required("elevation_mm", new NumberSchema("Elevation of the new level in mm (relative to the project's elevation base, like the existing levels).",
                    -ToolLimits.MaxHeightMm, ToolLimits.MaxHeightMm))
                .Optional("name", Schema.Name("Level name. Must not already exist. Omit to let Revit name it."));
            ObjectSchema schema = new ObjectSchema()
                .Required("levels", new ArraySchema("Levels to create.", level, 1, ToolLimits.MaxLevels))
                .Optional("create_plan_views", new BooleanSchema("Also create a floor plan view for each new level.", ToolDefaults.CreatePlanViews));

            return new ToolSpec(
                ToolNames.CreateLevel,
                "Create one or more levels at given elevations (mm), optionally with floor plan views. All levels are created in one "
                + "undo step. Call list_levels first to avoid duplicate names. Returns the created levels with their actual elevation in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    JsonValue items = args["levels"];
                    bool createViews = Args.Bool(args, "create_plan_views", ToolDefaults.CreatePlanViews);
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < items.Count; i++)
                    {
                        string? name = Args.Str(items[i], "name");
                        if (name != null)
                        {
                            CheckNewName(name, Args.Path("levels", i) + ".name", names, "level");
                        }
                    }

                    return context =>
                    {
                        for (int i = 0; i < items.Count; i++)
                        {
                            string? name = Args.Str(items[i], "name");
                            if (name != null && context.Levels.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
                            {
                                throw new ToolException(Args.Path("levels", i) + ".name: a level named \"" + name + "\" already exists. Choose another name. Nothing was changed.");
                            }
                        }

                        // Mỗi tầng kèm một mặt bằng (nếu có loại mặt bằng) là HAI phần tử: ngưỡng hỏi lại đếm cả mặt bằng (bước test
                        // giai đoạn 4: trước đây 50 tầng + 50 mặt bằng chỉ đếm 50 nên không bao giờ hỏi).
                        int elementCount = createViews ? items.Count * 2 : items.Count;
                        var intent = new WriteIntent(ToolNames.CreateLevel, elementCount, false,
                            "Tạo " + Count(items.Count) + " tầng" + (createViews ? " (kèm mặt bằng của từng tầng)." : "."));
                        WriteOutcome<List<CreatedLevel>> outcome = context.Write(intent, writer =>
                        {
                            var created = new List<CreatedLevel>();
                            foreach (JsonValue item in items.Items)
                            {
                                double elevation = context.Units.Mm(Args.Num(item, "elevation_mm"));
                                created.Add(writer.CreateLevel(elevation, Args.Str(item, "name"), createViews));
                            }

                            return created;
                        });

                        JsonValue list = JsonValue.NewArray();
                        foreach (CreatedLevel created in outcome.Value)
                        {
                            list.Append(JsonValue.NewObject()
                                .Add("id", created.Id)
                                .Add("name", created.Name)
                                .Add("elevation_mm", context.MmJson(created.Elevation))
                                .Add("plan_view", created.PlanViewName));
                        }

                        return Result(ToolNames.CreateLevel, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("levels", list));
                    };
                });
        }

        public static ToolSpec CreateGrids()
        {
            ObjectSchema line = new ObjectSchema()
                .Required("start", Schema.Point("Start point of the grid line."))
                .Required("end", Schema.Point("End point of the grid line."))
                .Optional("name", Schema.Name("Grid name (bubble text). Must not already exist. Omit to let Revit number it."));
            NumberSchema spacing = new NumberSchema("Distance in mm to the next grid line.", ToolLimits.MinSegmentMm, ToolLimits.MaxCoordinateMm);
            ObjectSchema rectangular = new ObjectSchema("A rectangular grid system. Vertical lines (parallel to Y) are numbered 1, 2, 3… from left to right; "
                    + "horizontal lines (parallel to X) are lettered A, B, C… from bottom to top (I and O are skipped).")
                .Optional("origin", Schema.Point("Intersection of the first numbered and the first lettered line. Default (0, 0)."))
                .Required("x_spacings_mm", new ArraySchema("Spacings in mm between consecutive numbered (vertical) lines, left to right. "
                    + "N spacings make N+1 lines.", spacing, 1, ToolLimits.MaxGridLines - 2))
                .Required("y_spacings_mm", new ArraySchema("Spacings in mm between consecutive lettered (horizontal) lines, bottom to top. "
                    + "N spacings make N+1 lines.", spacing, 1, ToolLimits.MaxGridLines - 2))
                .Optional("first_number", new NumberSchema("Name of the first numbered line.", 0, ToolLimits.MaxGridFirstNumber, integer: true, defaultValue: ToolDefaults.FirstGridNumber))
                .Optional("first_letter", new StringSchema("Name of the first lettered line (A–Z without I and O, or AA, AB…).", 1, ToolLimits.MaxGridLetterLength, defaultValue: ToolDefaults.FirstGridLetter))
                .Optional("overhang_mm", new NumberSchema("How far each line extends beyond the outermost crossing lines, in mm.", 0, ToolLimits.MaxGridOverhangMm, defaultValue: ToolDefaults.GridOverhangMm));
            ObjectSchema schema = new ObjectSchema()
                .Optional("lines", new ArraySchema("Individual straight grid lines.", line, 1, ToolLimits.MaxGridLines))
                .Optional("rectangular", rectangular);

            return new ToolSpec(
                ToolNames.CreateGrids,
                "Create grid lines in one undo step: either a list of straight lines (\"lines\") or a rectangular grid system "
                + "(\"rectangular\": spacings in mm). Give exactly one of the two. Coordinates in mm from the project's internal origin. "
                + "Returns every grid with its name and actual length in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "lines", "rectangular");
                    List<PlannedGrid> planned = Args.Has(args, "lines") ? PlanLines(args["lines"]) : PlanRectangular(args["rectangular"]);
                    if (planned.Count > ToolLimits.MaxGridLines)
                    {
                        throw new ToolException("Invalid arguments: this would create " + planned.Count.ToString(CultureInfo.InvariantCulture) + " grid lines; at most "
                            + ToolLimits.MaxGridLines.ToString(CultureInfo.InvariantCulture) + " per call. Split the work into several calls. Nothing was changed.");
                    }

                    return context =>
                    {
                        var existing = new HashSet<string>(context.Backend.GetGridNames(), StringComparer.OrdinalIgnoreCase);
                        List<string> clashes = planned.Where(p => p.Name != null && existing.Contains(p.Name)).Select(p => p.Name!).ToList();
                        if (clashes.Count > 0)
                        {
                            throw new ToolException("Grid name(s) already used in the model: " + ToolErrors.ListNames(clashes) + ". Choose other names"
                                + (Args.Has(args, "rectangular") ? " (set first_number / first_letter)" : string.Empty) + ". Nothing was changed.");
                        }

                        var intent = new WriteIntent(ToolNames.CreateGrids, planned.Count, false, "Vẽ " + Count(planned.Count) + " trục.");
                        WriteOutcome<List<CreatedGrid>> outcome = context.Write(intent, writer => context.Steps(planned, p => writer.CreateGrid(ToInternal(context, p.Start), ToInternal(context, p.End), p.Name)));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            CreatedGrid grid = outcome.Value[i];
                            list.Append(JsonValue.NewObject()
                                .Add("id", grid.Id)
                                .Add("name", grid.Name)
                                .Add("start", PointMmJson(planned[i].Start))
                                .Add("end", PointMmJson(planned[i].End))
                                .Add("length_mm", context.MmJson(grid.Length)));
                        }

                        return Result(ToolNames.CreateGrids, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("grids", list));
                    };
                });
        }

        public static ToolSpec CreateWalls()
        {
            ObjectSchema segment = new ObjectSchema()
                .Required("start", Schema.Point("Start of the wall's location line."))
                .Required("end", Schema.Point("End of the wall's location line."))
                .Optional("arc_through", Schema.Point("Makes this wall curved: a third point ON the arc, between start and end or beyond them (not in line with them)."));
            ObjectSchema polyline = new ObjectSchema("Walls along a chain of points (one wall per edge).")
                .Required("points", new ArraySchema("Corner points in order.", Schema.Point("Corner point."), 2, ToolLimits.MaxWalls))
                .Optional("closed", new BooleanSchema("Also draw a wall from the last point back to the first (a closed outline).", false));
            ObjectSchema schema = new ObjectSchema()
                .Optional("level", Schema.Name("Base level name (exact, from list_levels). Same as base_level; give one of them."))
                .Optional("wall_type", Schema.Name("Wall type, \"Family: Type\" or the type name (from list_types kind=wall). Default: the project's default wall type."))
                .Optional("location_line", new StringSchema("Which line of the wall the points are: center (default), core_center, finish_exterior, finish_interior, core_exterior, core_interior. "
                    + "The exterior side is on the LEFT of start → end; a closed polyline with a face line is drawn clockwise (exterior outward). Use finish_exterior to draw a house by its outer faces.", allowed: LocationLineNames))
                .Optional("structural", new BooleanSchema("Create structural walls.", false))
                .Optional("segments", new ArraySchema("Separate straight walls (or curved, with arc_through).", segment, 1, ToolLimits.MaxWalls))
                .Optional("polyline", polyline);
            ZParameters.AddTo(schema);

            return new ToolSpec(
                ToolNames.CreateWalls,
                "Create walls on a level in one undo step. Give exactly one of \"segments\" (separate walls, straight or curved) or \"polyline\" "
                + "(walls along a chain of points; closed=true closes the outline). Coordinates in mm from the project's internal origin; "
                + "the points are the walls' location lines (see location_line). Height: height_mm (free height), or top_level with optional "
                + "top_offset_mm; if none is given the walls go up to the next level above, or " + ToolContext.Text(ToolDefaults.WallHeightMm)
                + " mm if there is none. A wall can span several storeys (top_level above the next level). Returns each wall's id, actual "
                + "length, height and thickness, and base_z_mm / top_z_mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "segments", "polyline");
                    ZParameters.Read(args);
                    string baseLevelName = BaseLevelName(args);
                    Lv1L1LocationLine? locationLine = ParseLocationLine(Args.Str(args, "location_line"));
                    // Mép tường chỉ có nghĩa khi biết phía ngoài: Revit tính phía ngoài ở bên TRÁI chiều vẽ (đầu → cuối), nên đường bao khép kín
                    // vẽ theo chiều kim đồng hồ thì phía ngoài quay ra ngoài nhà. Có chọn mép (không phải tim) thì đường bao kín được đảo sang
                    // chiều kim đồng hồ nếu khách liệt kê ngược chiều.
                    bool edgeLine = locationLine.HasValue && locationLine != Lv1L1LocationLine.Center && locationLine != Lv1L1LocationLine.CoreCenter;
                    bool reordered = false;
                    List<PlannedSegment> segments = Args.Has(args, "segments") ? PlanSegments(args["segments"]) : PlanPolyline(args["polyline"], edgeLine, out reordered);
                    if (segments.Count > ToolLimits.MaxWalls)
                    {
                        throw new ToolException("Invalid arguments: this would create " + segments.Count.ToString(CultureInfo.InvariantCulture) + " walls; at most "
                            + ToolLimits.MaxWalls.ToString(CultureInfo.InvariantCulture) + " per call. Nothing was changed.");
                    }

                    return context =>
                    {
                        LevelInfo level = context.FindLevel(baseLevelName, "level");
                        TypeInfo type = context.FindType(TypeKind.Wall, Args.Str(args, "wall_type"), "wall_type", "Call list_types with kind=wall.");
                        double baseOffset = context.Units.Mm(Args.Num(args, "base_offset_mm"));
                        VerticalExtent extent = ResolveExtent(context, args, level, baseOffset, "top_level");
                        var intent = new WriteIntent(ToolNames.CreateWalls, segments.Count, false, "Vẽ " + Count(segments.Count) + " tường.");
                        bool structural = Args.Bool(args, "structural", false);
                        WriteOutcome<List<CreatedWall>> outcome = context.Write(intent, writer => context.Steps(segments, s => writer.CreateWall(new WallRequest
                        {
                            Start = ToInternal(context, s.Start),
                            End = ToInternal(context, s.End),
                            TypeId = type.Id,
                            LevelId = level.Id,
                            TopLevelId = extent.TopLevel?.Id,
                            Height = extent.Height,
                            BaseOffset = baseOffset,
                            TopOffset = extent.TopOffset,
                            Structural = structural,
                            ArcThrough = s.ArcThrough.HasValue ? ToInternal(context, s.ArcThrough.Value) : (XY?)null,
                            LocationLine = locationLine,
                        })));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            CreatedWall wall = outcome.Value[i];
                            JsonValue item = JsonValue.NewObject()
                                .Add("id", wall.Id)
                                .Add("start", PointMmJson(segments[i].Start))
                                .Add("end", PointMmJson(segments[i].End))
                                .Add("length_mm", context.MmJson(wall.Length))
                                .Add("height_mm", context.MmJson(wall.Height));
                            if (segments[i].ArcThrough.HasValue)
                            {
                                item.Add("arc_through", PointMmJson(segments[i].ArcThrough!.Value));
                            }

                            if (wall.Thickness.HasValue)
                            {
                                item.Add("thickness_mm", context.MmJson(wall.Thickness.Value));
                            }

                            list.Append(item);
                        }

                        JsonValue body = JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("level", level.Name)
                            .Add("wall_type", type.FullName)
                            .Add("height_source", extent.Source)
                            .Add("base_offset_mm", context.MmJson(baseOffset));
                        AddZ(context, body, level, baseOffset, outcome.Value.Count > 0 ? outcome.Value[0].Height : extent.Height, extent);
                        if (locationLine.HasValue)
                        {
                            body.Add("location_line", Args.Str(args, "location_line"));
                        }

                        if (reordered)
                        {
                            body.Add("drawn_clockwise", true)
                                .Add("drawn_clockwise_note", "The closed outline was listed counter-clockwise; the walls were drawn clockwise (start and end swapped) so the exterior side faces outward.");
                        }

                        return Result(ToolNames.CreateWalls, outcome.Warnings, body.Add("walls", list));
                    };
                });
        }

        public static ToolSpec CreateFloor()
        {
            ObjectSchema slope = new ObjectSchema("Sloped floor: the slope arrow runs from the LOW point to the HIGH point; the floor rises by angle_deg along it.")
                .Required("from", Schema.Point("Low end of the slope arrow."))
                .Required("to", Schema.Point("High end of the slope arrow."))
                .Required("angle_deg", new NumberSchema("Slope angle in degrees (above 0, at most " + ToolContext.Text(ToolLimits.MaxFloorSlopeDeg) + ").", 0, ToolLimits.MaxFloorSlopeDeg, exclusiveMinimum: true));
            ObjectSchema schema = new ObjectSchema()
                .Optional("level", Schema.Name("Level name (exact, from list_levels). Same as base_level; give one of them."))
                .Optional("base_level", Schema.Name("Same as level."))
                .Optional("floor_type", Schema.Name("Floor type, \"Family: Type\" or the type name (from list_types kind=floor). Default: the project's default floor type."))
                .Required("boundary", new ArraySchema("Corner points of the floor outline, in order around the floor (either direction). Do not repeat the first point.",
                    Schema.Point("Corner point."), 3, ToolLimits.MaxFloorPoints))
                .Optional("holes", new ArraySchema("Holes cut in the floor (stairwell, shaft, void): each hole is a list of corner points that lies inside the outline.",
                    new ArraySchema("Corner points of one hole.", Schema.Point("Corner point."), 3, ToolLimits.MaxFloorPoints), 1, ToolLimits.MaxFloorHoles))
                .Optional("slope", slope)
                .Optional("offset_mm", Schema.Offset("Height of the floor's top face above the level, in mm: the finished-floor offset (negative sinks it, e.g. -50 for a wet area)."));

            return new ToolSpec(
                ToolNames.CreateFloor,
                "Create one floor from a closed outline of straight edges on a level, in one undo step, optionally with holes (stairwell) and a "
                + "slope. Points in mm from the project's internal origin. The outline and each hole must not cross themselves; holes must lie "
                + "inside the outline and not overlap. Returns the floor id, its area in m² as computed by Revit, and top_z_mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string baseLevelName = BaseLevelName(args);
                    List<XY> boundary = PlanGeometry.NormalizeBoundary(args["boundary"].Items.Select(Args.PointMm).ToList(), "boundary");
                    List<List<XY>> holes = PlanHoles(args, boundary);
                    FloorSlope? floorSlope = Args.Has(args, "slope") ? PlanSlope(args["slope"], boundary) : null;
                    return context =>
                    {
                        List<XY> outline = boundary.Select(p => ToInternal(context, p)).ToList();
                        double outlineArea = context.Units.FromInternal(Math.Abs(PlanGeometry.SignedArea(outline)), Quantity.Area);
                        double holesArea = holes.Sum(h => context.Units.FromInternal(Math.Abs(PlanGeometry.SignedArea(h.Select(p => ToInternal(context, p)).ToList())), Quantity.Area));
                        LevelInfo level = context.FindLevel(baseLevelName, "level");
                        TypeInfo type = context.FindType(TypeKind.Floor, Args.Str(args, "floor_type"), "floor_type", "Call list_types with kind=floor.");
                        double offset = context.Units.Mm(Args.Num(args, "offset_mm"));
                        var intent = new WriteIntent(ToolNames.CreateFloor, 1, false, "Vẽ 1 sàn" + (holes.Count > 0 ? " có " + Count(holes.Count) + " lỗ." : "."));
                        WriteOutcome<CreatedFloor> outcome = context.Write(intent, writer => writer.CreateFloor(new FloorRequest
                        {
                            Boundary = outline,
                            TypeId = type.Id,
                            LevelId = level.Id,
                            Offset = offset,
                            Holes = holes.Select(h => (IReadOnlyList<XY>)h.Select(p => ToInternal(context, p)).ToList()).ToList(),
                            SlopeStart = floorSlope != null ? ToInternal(context, floorSlope.From) : (XY?)null,
                            SlopeEnd = floorSlope != null ? ToInternal(context, floorSlope.To) : (XY?)null,
                            SlopeTan = floorSlope != null ? Math.Tan(context.Units.ToInternal(floorSlope.AngleDeg, Quantity.Angle)) : 0,
                        }));

                        JsonValue body = JsonValue.NewObject()
                            .Add("id", outcome.Value.Id)
                            .Add("level", level.Name)
                            .Add("floor_type", type.FullName)
                            .Add("offset_mm", context.MmJson(offset))
                            .Add("top_z_mm", context.MmJson(level.ProjectElevation + offset))
                            .Add("corners", boundary.Count)
                            .Add("outline_area_m2", JsonValue.From(UnitConverterExtensions.Round(outlineArea, 3)))
                            .Add("perimeter_mm", JsonValue.From(UnitConverterExtensions.Round(PlanGeometry.Perimeter(boundary), 1)));
                        if (holes.Count > 0)
                        {
                            body.Add("holes", holes.Count)
                                .Add("net_area_m2_expected", JsonValue.From(UnitConverterExtensions.Round(outlineArea - holesArea, 3)));
                        }

                        if (floorSlope != null)
                        {
                            body.Add("slope_deg", JsonValue.From(floorSlope.AngleDeg));
                            if (outcome.Value.Slope.HasValue)
                            {
                                body.Add("slope_applied_deg", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(Math.Atan(outcome.Value.Slope.Value), Quantity.Angle), 2)));
                            }
                        }

                        if (outcome.Value.Area.HasValue)
                        {
                            body.Add("area_m2", JsonValue.From(UnitConverterExtensions.Round(context.Units.FromInternal(outcome.Value.Area.Value, Quantity.Area), 3)));
                        }

                        if (outcome.Value.Thickness.HasValue)
                        {
                            body.Add("thickness_mm", context.MmJson(outcome.Value.Thickness.Value));
                        }

                        return Result(ToolNames.CreateFloor, outcome.Warnings, body);
                    };
                });
        }

        // ----- dùng chung -----

        /// <summary>Thêm cảnh báo và câu hoàn tác vào kết quả lệnh ghi.</summary>
        public static JsonValue Result(string toolName, IReadOnlyList<string> warnings, JsonValue body)
        {
            AddWarnings(body, warnings);
            body.Add("undo", "One Ctrl+Z in Revit undoes this whole command (transaction \"" + ToolNames.TransactionName(toolName) + "\").");
            return body;
        }

        /// <summary>
        /// Thêm cảnh báo Revit vào kết quả, có trần (bước khép K2). Bước gộp GA (đợt nâng cấp 2): lệnh xuất (M2) dùng chung hàm này
        /// (không có câu hoàn tác vì xuất không tạo bước Ctrl+Z), để mọi lệnh ghi / xuất cùng một luật cảnh báo.
        /// </summary>
        internal static JsonValue AddWarnings(JsonValue body, IReadOnlyList<string> warnings)
        {
            // Bước khép K2: cảnh báo Revit có trần (mỗi câu tối đa một phần bốn mươi, cả danh sách tối đa một phần tư
            // MaxResultChars), kèm tổng số và ghi chú khi bị cắt; trước đây hàng nghìn cảnh báo làm kết quả quá trần.
            warnings = warnings ?? Array.Empty<string>();
            int eachMax = ToolLimits.MaxResultChars / 40;
            int budget = ToolLimits.MaxResultChars / 4;
            JsonValue list = JsonValue.NewArray();
            int length = 0;
            foreach (string warning in warnings)
            {
                string text = warning ?? string.Empty;
                if (text.Length > eachMax)
                {
                    text = text.Substring(0, eachMax) + "… [shortened]";
                }

                JsonValue item = JsonValue.From(text);
                length += item.ToJson().Length + 1;
                if (length > budget)
                {
                    break;
                }

                list.Append(item);
            }

            body.Add("warnings", list);
            if (list.Count < warnings.Count)
            {
                body.Add("warnings_count", warnings.Count);
                body.Add("warnings_note", "Only the first " + Count(list.Count) + " of " + Count(warnings.Count)
                    + " Revit warnings are listed; the command itself completed. The full list is in Revit (Manage > Warnings).");
            }

            return body;
        }

        public static string Count(int count) => count.ToString(CultureInfo.InvariantCulture);

        public static XY ToInternal(ToolContext context, XY mm) => new XY(context.Units.Mm(mm.X), context.Units.Mm(mm.Y));

        public static JsonValue PointMmJson(XY mm) => JsonValue.NewObject()
            .Add("x_mm", JsonValue.From(UnitConverterExtensions.Round(mm.X, 1)))
            .Add("y_mm", JsonValue.From(UnitConverterExtensions.Round(mm.Y, 1)));

        public static void CheckNewName(string name, string path, HashSet<string> seen, string what)
        {
            string? problem = GridLabels.CheckName(name);
            if (problem != null)
            {
                throw new ToolException("Invalid arguments: " + path + " " + problem + ". Nothing was changed.");
            }

            if (!seen.Add(name))
            {
                throw new ToolException("Invalid arguments: " + path + ": the " + what + " name \"" + name + "\" is used twice in this call. Nothing was changed.");
            }
        }

        /// <summary>
        /// Chiều cao / tầng đỉnh của tường hoặc cột. Đợt LV1 (L1): có <c>top_offset_mm</c> thì đỉnh = cao độ tầng đỉnh + lệch (tầng đỉnh là
        /// <paramref name="topLevelKey"/> nếu có, không thì tầng ngay trên tầng chân).
        /// </summary>
        public static VerticalExtent ResolveExtent(ToolContext context, JsonValue args, LevelInfo level, double baseOffset, string topLevelKey)
        {
            double baseElevation = level.ProjectElevation + baseOffset;
            if (Args.Has(args, "height_mm"))
            {
                double height = context.Units.Mm(Args.Num(args, "height_mm"));
                return new VerticalExtent(null, height, "height_mm " + ToolContext.Text(Args.Num(args, "height_mm")));
            }

            string? topName = Args.Str(args, topLevelKey);
            double topOffset = context.Units.Mm(Args.Num(args, ZParameters.TopOffset));
            LevelInfo? top = topName != null ? context.FindLevel(topName, topLevelKey) : context.LevelAbove(level);
            if (top != null)
            {
                double topZ = top.ProjectElevation + topOffset;
                if (topZ <= baseElevation)
                {
                    throw new ToolException(topLevelKey + ": the top (level \"" + top.Name + "\" " + ToolContext.Text(context.Mm(top.ProjectElevation)) + " mm"
                        + (topOffset != 0 ? " + top_offset_mm " + ToolContext.Text(context.Mm(topOffset)) : string.Empty) + ") is not above the base ("
                        + ToolContext.Text(context.Mm(baseElevation)) + " mm). Choose a higher level, a larger top_offset_mm, or give height_mm. Nothing was changed.");
                }

                return new VerticalExtent(top, topZ - baseElevation, (topName != null ? "top_level " : "up to the next level ") + top.Name
                    + (topOffset != 0 ? " + top_offset_mm " + ToolContext.Text(context.Mm(topOffset)) : string.Empty), topOffset);
            }

            if (Args.Has(args, ZParameters.TopOffset))
            {
                throw new ToolException("Invalid arguments: top_offset_mm needs a level to measure from, and there is no level above \"" + level.Name
                    + "\". Give top_level, or use height_mm. Nothing was changed.");
            }

            return new VerticalExtent(null, context.Units.Mm(ToolDefaults.WallHeightMm), "default height " + ToolContext.Text(ToolDefaults.WallHeightMm)
                + " mm (no level above \"" + level.Name + "\")");
        }

        private static List<PlannedGrid> PlanLines(JsonValue lines)
        {
            var planned = new List<PlannedGrid>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Count; i++)
            {
                JsonValue line = lines[i];
                XY start = Args.PointMm(line["start"]);
                XY end = Args.PointMm(line["end"]);
                CheckLength(start, end, Args.Path("lines", i), "grid line");
                string? name = Args.Str(line, "name");
                if (name != null)
                {
                    CheckNewName(name, Args.Path("lines", i) + ".name", names, "grid");
                }

                planned.Add(new PlannedGrid(start, end, name));
            }

            return planned;
        }

        private static List<PlannedGrid> PlanRectangular(JsonValue spec)
        {
            XY origin = spec["origin"].HasValue ? Args.PointMm(spec["origin"]) : new XY(0, 0);
            List<double> xs = Positions(origin.X, spec["x_spacings_mm"]);
            List<double> ys = Positions(origin.Y, spec["y_spacings_mm"]);
            double overhang = Args.Num(spec, "overhang_mm", ToolDefaults.GridOverhangMm);
            int firstNumber = Args.Int(spec, "first_number", ToolDefaults.FirstGridNumber);
            string firstLetter = Args.Str(spec, "first_letter") ?? ToolDefaults.FirstGridLetter;
            IReadOnlyList<string> numbers = GridLabels.Numbers(firstNumber, xs.Count);
            IReadOnlyList<string> letters = GridLabels.Letters(firstLetter, ys.Count);
            var planned = new List<PlannedGrid>();
            for (int i = 0; i < xs.Count; i++)
            {
                planned.Add(new PlannedGrid(new XY(xs[i], ys[0] - overhang), new XY(xs[i], ys[ys.Count - 1] + overhang), numbers[i]));
            }

            for (int j = 0; j < ys.Count; j++)
            {
                planned.Add(new PlannedGrid(new XY(xs[0] - overhang, ys[j]), new XY(xs[xs.Count - 1] + overhang, ys[j]), letters[j]));
            }

            foreach (PlannedGrid grid in planned)
            {
                if (Math.Abs(grid.Start.X) > ToolLimits.MaxCoordinateMm || Math.Abs(grid.Start.Y) > ToolLimits.MaxCoordinateMm
                    || Math.Abs(grid.End.X) > ToolLimits.MaxCoordinateMm || Math.Abs(grid.End.Y) > ToolLimits.MaxCoordinateMm)
                {
                    throw new ToolException("Invalid arguments: the grid extends beyond ±" + ToolContext.Text(ToolLimits.MaxCoordinateMm) + " mm. Nothing was changed.");
                }
            }

            return planned;
        }

        private static List<double> Positions(double start, JsonValue spacings)
        {
            var positions = new List<double> { start };
            foreach (JsonValue spacing in spacings.Items)
            {
                positions.Add(positions[positions.Count - 1] + (spacing.AsDouble ?? 0));
            }

            return positions;
        }

        private static List<PlannedSegment> PlanSegments(JsonValue segments)
        {
            var planned = new List<PlannedSegment>();
            for (int i = 0; i < segments.Count; i++)
            {
                XY start = Args.PointMm(segments[i]["start"]);
                XY end = Args.PointMm(segments[i]["end"]);
                CheckLength(start, end, Args.Path("segments", i), "wall");
                XY? through = Args.Has(segments[i], "arc_through") ? Args.PointMm(segments[i]["arc_through"]) : (XY?)null;
                if (through.HasValue)
                {
                    CheckArc(start, end, through.Value, Args.Path("segments", i));
                }

                planned.Add(new PlannedSegment(start, end, through));
            }

            return planned;
        }

        private static List<PlannedSegment> PlanPolyline(JsonValue polyline, bool clockwiseWhenClosed, out bool reordered)
        {
            reordered = false;
            List<XY> points = polyline["points"].Items.Select(Args.PointMm).ToList();
            bool closed = Args.Bool(polyline, "closed", false);
            if (closed && points.Count > 2 && points[0].DistanceTo(points[points.Count - 1]) < ToolLimits.PointToleranceMm)
            {
                points.RemoveAt(points.Count - 1); // điểm cuối lặp điểm đầu: bỏ, "closed" đã khép hình
            }

            if (closed && points.Count < 3)
            {
                throw new ToolException("Invalid arguments: polyline.points: a closed outline needs at least 3 distinct points. Nothing was changed.");
            }

            if (closed && clockwiseWhenClosed && PlanGeometry.SignedArea(points) > 0)
            {
                points.Reverse();
                reordered = true;
            }

            var planned = new List<PlannedSegment>();
            int count = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                XY start = points[i];
                XY end = points[(i + 1) % points.Count];
                CheckLength(start, end, "polyline.points[" + i.ToString(CultureInfo.InvariantCulture) + "→" + ((i + 1) % points.Count).ToString(CultureInfo.InvariantCulture) + "]", "wall");
                planned.Add(new PlannedSegment(start, end));
            }

            return planned;
        }

        private static void CheckLength(XY start, XY end, string path, string what)
        {
            if (start.DistanceTo(end) < ToolLimits.MinSegmentMm)
            {
                throw new ToolException("Invalid arguments: " + path + ": the " + what + " is shorter than " + ToolContext.Text(ToolLimits.MinSegmentMm)
                    + " mm (start and end are almost the same point). Nothing was changed.");
            }
        }

        internal sealed class VerticalExtent
        {
            public VerticalExtent(LevelInfo? topLevel, double height, string source, double topOffset = 0)
            {
                TopLevel = topLevel;
                Height = height;
                Source = source;
                TopOffset = topOffset;
            }

            /// <summary>Đợt LV1 (L1): lệch đỉnh so với <see cref="TopLevel"/>, đơn vị nội bộ (0 nếu không có tầng đỉnh).</summary>
            public double TopOffset { get; }

            public LevelInfo? TopLevel { get; }

            /// <summary>Chiều cao, đơn vị nội bộ.</summary>
            public double Height { get; }

            public string Source { get; }
        }

        private sealed class PlannedGrid
        {
            public PlannedGrid(XY start, XY end, string? name)
            {
                Start = start;
                End = end;
                Name = name;
            }

            public XY Start { get; }

            public XY End { get; }

            public string? Name { get; }
        }

        private sealed class PlannedSegment
        {
            public PlannedSegment(XY start, XY end, XY? arcThrough = null)
            {
                Start = start;
                End = end;
                ArcThrough = arcThrough;
            }

            public XY Start { get; }

            public XY End { get; }

            /// <summary>Đợt LV1 (L1): điểm thứ ba trên cung của tường cong, hoặc null (tường thẳng).</summary>
            public XY? ArcThrough { get; }
        }
    }
}
