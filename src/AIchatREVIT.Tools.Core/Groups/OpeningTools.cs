using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N1 (09/12/2026): lỗ mở (shaft xuyên tầng, lỗ sàn / mái / trần, lỗ chữ nhật trên tường thẳng). Đăng ký ở
    /// <see cref="ToolGroups"/> (<c>// nc1</c>). Khác <c>place_door_window</c> (đặt family cửa đi / cửa sổ; mô tả cũ nhắc nhầm tên <c>place_openings</c>, sửa ở đợt LV1 luồng L1): lệnh này cắt lỗ trống
    /// bằng <c>Document.Create.NewOpening</c>. Mọi lỗ của một lần gọi là một Transaction; lỗi ở lỗ nào thì rollback cả lệnh.
    /// </summary>
    internal static class OpeningTools
    {
        public const string CreateOpenings = "create_openings";

        private const string KindShaft = "shaft";
        private const string KindFloor = "floor";
        private const string KindWall = "wall";

        /// <summary>Khoá dùng được cho từng kiểu lỗ (ngoài <c>kind</c>): Key = khoá bắt buộc, Value = khoá tuỳ chọn.</summary>
        private static readonly Dictionary<string, KeyValuePair<string[], string[]>> Keys = new Dictionary<string, KeyValuePair<string[], string[]>>(StringComparer.Ordinal)
        {
            [KindShaft] = new KeyValuePair<string[], string[]>(new[] { "base_level", "top_level", "boundary" }, new string[0]),
            [KindFloor] = new KeyValuePair<string[], string[]>(new[] { "host_id", "boundary" }, new string[0]),
            [KindWall] = new KeyValuePair<string[], string[]>(new[] { "wall_id", "offset_mm", "width_mm", "height_mm" }, new[] { "sill_mm" }),
        };

        public static readonly IToolGroup Group = new ToolGroup(
            "nc1-opening",
            new ToolEntry(CreateOpenings, "Tạo lỗ mở", Create));

        private static ToolSpec Create()
        {
            ObjectSchema opening = new ObjectSchema("One opening. Keys by kind: shaft = base_level, top_level, boundary; floor = host_id, boundary; "
                    + "wall = wall_id, offset_mm, width_mm, height_mm, optional sill_mm.")
                .Required("kind", new StringSchema("shaft: vertical shaft cutting floors, ceilings and roofs between two levels. floor: hole in one "
                    + "floor, roof or ceiling. wall: rectangular hole in one straight wall.", allowed: new[] { KindShaft, KindFloor, KindWall }))
                .Optional("base_level", Schema.Name("Shaft: bottom level (exact name from list_levels)."))
                .Optional("top_level", Schema.Name("Shaft: top level, above base_level."))
                .Optional("host_id", Schema.ElementId("Floor kind: id of the floor, roof or ceiling to cut."))
                .Optional("boundary", new ArraySchema("Shaft and floor kinds: corner points of the hole outline in plan, in order, in mm. Do not repeat "
                    + "the first point.", Schema.Point("Corner point."), 3, ToolLimits.MaxFloorPoints))
                .Optional("wall_id", Schema.ElementId("Wall kind: id of the straight wall to cut."))
                .Optional("offset_mm", new NumberSchema("Wall kind: distance along the wall from its start point to the center of the hole, in mm.",
                    0, ToolLimits.MaxCoordinateMm))
                .Optional("width_mm", Schema.PositiveLength("Wall kind: hole width along the wall, in mm.", ToolLimits.MaxCoordinateMm))
                .Optional("height_mm", Schema.PositiveLength("Wall kind: hole height, in mm.", ToolLimits.MaxHeightMm))
                .Optional("sill_mm", new NumberSchema("Wall kind: height of the bottom of the hole above the wall base, in mm.", 0, ToolLimits.MaxHeightMm, defaultValue: 0));
            ObjectSchema schema = new ObjectSchema()
                .Required("openings", new ArraySchema("Openings to cut.", opening, 1, ToolLimits.MaxCutOpenings));

            return new ToolSpec(
                CreateOpenings,
                "Cut empty openings (no door or window family) in one undo step: vertical shafts between two levels (for example a lift "
                + "shaft through several floors), holes in a floor, roof or ceiling, and rectangular holes in straight walls. Sizes and "
                + "points in mm. For doors and windows (families) use place_door_window instead. Returns each opening's id and its real size (outline area "
                + "in m2, or width and height in mm).",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<JsonValue> items = args["openings"].Items.ToList();
                    var parsed = new List<Parsed>();
                    for (int i = 0; i < items.Count; i++)
                    {
                        parsed.Add(Parse(items[i], Args.Path("openings", i)));
                    }

                    return context =>
                    {
                        var hosts = new List<long>();
                        var requests = new List<Nc1OpeningRequest>();
                        var details = new List<string>();
                        foreach (Parsed item in parsed)
                        {
                            requests.Add(Resolve(context, item, hosts, details));
                        }

                        List<long> hostIds = hosts.Distinct().ToList();
                        var intent = new WriteIntent(CreateOpenings, requests.Count, false,
                            "Tạo " + DrawTools.Count(requests.Count) + " lỗ mở" + (hostIds.Count > 0 ? ", cắt " + DrawTools.Count(hostIds.Count) + " phần tử có sẵn." : "."),
                            details.GroupBy(d => d, StringComparer.Ordinal).Select(g => g.Key + ": " + DrawTools.Count(g.Count())).ToList(),
                            hostIds);
                        WriteOutcome<List<Nc1CreatedOpening>> outcome = context.Write(intent, writer => context.Steps(requests, r => writer.Nc1CreateOpening(r)));

                        JsonValue list = JsonValue.NewArray();
                        for (int i = 0; i < outcome.Value.Count; i++)
                        {
                            list.Append(OpeningJson(context, parsed[i], requests[i], outcome.Value[i]));
                        }

                        return DrawTools.Result(CreateOpenings, outcome.Warnings, JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("openings", list));
                    };
                });
        }

        /// <summary>Kiểm một lỗ mở trên luồng nền (chưa chạm Revit): đúng khoá theo kiểu, đường bao hợp lệ, kích thước đủ lớn.</summary>
        private static Parsed Parse(JsonValue item, string path)
        {
            string kind = Args.Str(item, "kind")!;
            KeyValuePair<string[], string[]> keys = Keys[kind];
            foreach (string required in keys.Key)
            {
                if (!Args.Has(item, required))
                {
                    throw new ToolException("Invalid arguments: " + path + ": kind=" + kind + " needs \"" + required + "\" (keys for " + kind + ": "
                        + string.Join(", ", keys.Key.Concat(keys.Value)) + "). Nothing was changed.");
                }
            }

            foreach (KeyValuePair<string, JsonValue> property in item.Properties)
            {
                if (property.Key != "kind" && !keys.Key.Contains(property.Key) && !keys.Value.Contains(property.Key))
                {
                    throw new ToolException("Invalid arguments: " + path + "." + property.Key + " is not used by kind=" + kind + " (keys for " + kind + ": "
                        + string.Join(", ", keys.Key.Concat(keys.Value)) + "). Nothing was changed.");
                }
            }

            var parsed = new Parsed(kind, path);
            if (kind == KindWall)
            {
                parsed.HostId = item["wall_id"].AsInt64 ?? 0;
                parsed.OffsetMm = Args.Num(item, "offset_mm");
                parsed.WidthMm = Args.Num(item, "width_mm");
                parsed.HeightMm = Args.Num(item, "height_mm");
                parsed.SillMm = Args.Num(item, "sill_mm");
                if (parsed.WidthMm < ToolLimits.MinOpeningSizeMm || parsed.HeightMm < ToolLimits.MinOpeningSizeMm)
                {
                    throw new ToolException("Invalid arguments: " + path + ": the hole is " + ToolContext.Text(parsed.WidthMm) + " × " + ToolContext.Text(parsed.HeightMm)
                        + " mm; width_mm and height_mm must be at least " + ToolContext.Text(ToolLimits.MinOpeningSizeMm) + " mm (sizes are in millimetres). Nothing was changed.");
                }

                return parsed;
            }

            parsed.BoundaryMm = PlanGeometry.NormalizeBoundary(item["boundary"].Items.Select(Args.PointMm).ToList(), path + ".boundary");
            double width = parsed.BoundaryMm.Max(p => p.X) - parsed.BoundaryMm.Min(p => p.X);
            double depth = parsed.BoundaryMm.Max(p => p.Y) - parsed.BoundaryMm.Min(p => p.Y);
            if (width < ToolLimits.MinOpeningSizeMm || depth < ToolLimits.MinOpeningSizeMm)
            {
                throw new ToolException("Invalid arguments: " + path + ".boundary is only " + ToolContext.Text(width) + " × " + ToolContext.Text(depth)
                    + " mm; an opening must be at least " + ToolContext.Text(ToolLimits.MinOpeningSizeMm) + " mm in each direction (sizes are in millimetres). "
                    + "Nothing was changed.");
            }

            if (kind == KindShaft)
            {
                parsed.BaseLevel = Args.Str(item, "base_level");
                parsed.TopLevel = Args.Str(item, "top_level");
            }
            else
            {
                parsed.HostId = item["host_id"].AsInt64 ?? 0;
            }

            return parsed;
        }

        /// <summary>Đọc Revit (luồng chính): tầng, phần tử chủ, kích thước tường; đổi sang đơn vị nội bộ.</summary>
        private static Nc1OpeningRequest Resolve(ToolContext context, Parsed item, List<long> hosts, List<string> details)
        {
            var request = new Nc1OpeningRequest { Boundary = item.BoundaryMm.Select(p => DrawTools.ToInternal(context, p)).ToList() };
            switch (item.Kind)
            {
                case KindShaft:
                {
                    LevelInfo bottom = context.FindLevel(item.BaseLevel!, item.Path + ".base_level");
                    LevelInfo top = context.FindLevel(item.TopLevel!, item.Path + ".top_level");
                    if (top.ProjectElevation <= bottom.ProjectElevation + context.Units.Mm(ToolLimits.PointToleranceMm))
                    {
                        throw new ToolException(item.Path + ": top_level \"" + top.Name + "\" (" + ToolContext.Text(context.Mm(top.ProjectElevation)) + " mm) must be above base_level \""
                            + bottom.Name + "\" (" + ToolContext.Text(context.Mm(bottom.ProjectElevation)) + " mm). Call list_levels. Nothing was changed.");
                    }

                    request.Kind = Nc1OpeningKind.Shaft;
                    request.BaseLevelId = bottom.Id;
                    request.TopLevelId = top.Id;
                    item.LevelText = bottom.Name + " → " + top.Name;
                    details.Add("Shaft");
                    return request;
                }

                case KindFloor:
                {
                    Nc1OpeningHost host = Host(context, item.HostId, item.Path + ".host_id");
                    if (host.Kind != Nc1HostKind.Floor && host.Kind != Nc1HostKind.Roof && host.Kind != Nc1HostKind.Ceiling)
                    {
                        throw new ToolException(item.Path + ".host_id: element " + host.Id + " is a " + host.Category + " (" + host.Name + "), not a floor, roof or "
                            + "ceiling." + (host.Kind == Nc1HostKind.Wall ? " Use kind=wall for a hole in a wall." : string.Empty) + " Nothing was changed.");
                    }

                    request.Kind = Nc1OpeningKind.Floor;
                    request.HostId = host.Id;
                    hosts.Add(host.Id);
                    details.Add("Lỗ trên " + host.Category);
                    return request;
                }

                default:
                {
                    Nc1OpeningHost wall = Host(context, item.HostId, item.Path + ".wall_id");
                    if (wall.Kind != Nc1HostKind.Wall)
                    {
                        throw new ToolException(item.Path + ".wall_id: element " + wall.Id + " is a " + wall.Category + " (" + wall.Name + "), not a wall."
                            + (wall.Kind == Nc1HostKind.Other ? string.Empty : " Use kind=floor with host_id for a floor, roof or ceiling.") + " Nothing was changed.");
                    }

                    if (!wall.IsStraightWall || wall.IsStacked)
                    {
                        throw new ToolException(item.Path + ".wall_id: wall " + wall.Id + " is " + (wall.IsStacked ? "a stacked wall" : "curved")
                            + "; AIchatREVIT cuts rectangular holes only in straight basic walls. Ask the user to cut this one by hand in Revit. Nothing was changed.");
                    }

                    double lengthMm = context.Mm(wall.Start.DistanceTo(wall.End));
                    double heightMm = context.Mm(wall.Height);
                    double from = item.OffsetMm - (item.WidthMm / 2);
                    double to = item.OffsetMm + (item.WidthMm / 2);
                    if (from < -ToolLimits.PointToleranceMm || to > lengthMm + ToolLimits.PointToleranceMm)
                    {
                        throw new ToolException(item.Path + ": the hole runs from " + ToolContext.Text(from) + " to " + ToolContext.Text(to) + " mm along wall " + wall.Id
                            + ", which is " + ToolContext.Text(lengthMm) + " mm long. offset_mm is measured from the wall start to the hole center; keep the whole "
                            + "hole between 0 and " + ToolContext.Text(lengthMm) + " mm. Nothing was changed.");
                    }

                    if (item.SillMm + item.HeightMm > heightMm + ToolLimits.PointToleranceMm)
                    {
                        throw new ToolException(item.Path + ": sill_mm + height_mm = " + ToolContext.Text(item.SillMm + item.HeightMm) + " mm, but wall " + wall.Id + " is only "
                            + ToolContext.Text(heightMm) + " mm high. Lower the hole or make it shorter. Nothing was changed.");
                    }

                    request.Kind = Nc1OpeningKind.Wall;
                    request.HostId = wall.Id;
                    request.OffsetAlongWall = context.Units.Mm(item.OffsetMm);
                    request.Width = context.Units.Mm(item.WidthMm);
                    request.Sill = context.Units.Mm(item.SillMm);
                    request.Height = context.Units.Mm(item.HeightMm);
                    hosts.Add(wall.Id);
                    details.Add("Lỗ trên tường");
                    return request;
                }
            }
        }

        private static Nc1OpeningHost Host(ToolContext context, long id, string path)
        {
            Nc1OpeningHost? host = context.Backend.Nc1DescribeHost(id);
            if (host == null)
            {
                throw new ToolException(path + ": element " + id + " does not exist in the model. Find the id with list_elements. Nothing was changed.");
            }

            return host;
        }

        private static JsonValue OpeningJson(ToolContext context, Parsed item, Nc1OpeningRequest request, Nc1CreatedOpening created)
        {
            JsonValue json = JsonValue.NewObject()
                .Add("id", created.Id)
                .Add("kind", item.Kind);
            if (item.Kind == KindWall)
            {
                return json
                    .Add("wall_id", request.HostId)
                    .Add("offset_mm", JsonValue.From(UnitConverterExtensions.Round(item.OffsetMm, 1)))
                    .Add("sill_mm", JsonValue.From(UnitConverterExtensions.Round(item.SillMm, 1)))
                    .Add("width_mm", created.Width.HasValue ? context.MmJson(created.Width.Value) : JsonValue.From(UnitConverterExtensions.Round(item.WidthMm, 1)))
                    .Add("height_mm", created.Height.HasValue ? context.MmJson(created.Height.Value) : JsonValue.From(UnitConverterExtensions.Round(item.HeightMm, 1)));
            }

            if (item.Kind == KindShaft)
            {
                json.Add("levels", item.LevelText ?? string.Empty);
            }
            else
            {
                json.Add("host_id", request.HostId);
            }

            double area = context.Units.FromInternal(Math.Abs(PlanGeometry.SignedArea(request.Boundary)), Quantity.Area);
            return json
                .Add("corners", item.BoundaryMm.Count)
                .Add("outline_area_m2", JsonValue.From(UnitConverterExtensions.Round(area, 3)))
                .Add("perimeter_mm", JsonValue.From(UnitConverterExtensions.Round(PlanGeometry.Perimeter(item.BoundaryMm), 1)));
        }

        private sealed class Parsed
        {
            public Parsed(string kind, string path)
            {
                Kind = kind;
                Path = path;
            }

            public string Kind { get; }

            public string Path { get; }

            public IReadOnlyList<XY> BoundaryMm { get; set; } = new XY[0];

            public string? BaseLevel { get; set; }

            public string? TopLevel { get; set; }

            public long HostId { get; set; }

            public double OffsetMm { get; set; }

            public double WidthMm { get; set; }

            public double HeightMm { get; set; }

            public double SillMm { get; set; }

            /// <summary>Shaft: "Level 1 → Level 3" cho kết quả (đặt trên luồng chính).</summary>
            public string? LevelText { get; set; }
        }
    }
}
