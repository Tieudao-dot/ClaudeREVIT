using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N5 (09/12/2026): kiểm lỗi mô hình. Đăng ký ở <see cref="ToolGroups"/> (<c>// nc5</c>).
    /// <para>
    /// <c>check_model</c> (chỉ đọc; điểm Đ8 của kế hoạch: chỉ báo, không sửa): bốn loại kiểm, mỗi loại liệt kê tối đa
    /// <see cref="ToolLimits.MaxFindingsPerCheck"/> lỗi (tham số <c>limit</c>) và luôn báo tổng số lỗi kể cả phần bị cắt.
    /// Không mở Transaction, không đi qua cổng ghi (<see cref="ToolContext.Write{T}"/>); muốn sửa thì Claude dùng các lệnh ghi
    /// thường, vẫn hỏi như mọi lệnh ghi.
    /// </para>
    /// <list type="bullet">
    /// <item><c>wall_gaps</c>: đầu tường (đường định vị) không nối với phần tử nào mà cách một tường khác cùng tầng khoảng
    /// (<see cref="ToolLimits.PointToleranceMm"/>, <see cref="ToolLimits.WallGapMaxMm"/>] (tính cả biên trên). Khoảng cách tới thân
    /// tường kia: tới đường định vị trừ nửa bề dày khi điểm gần nhất nằm giữa tường, tới đầu tường khi điểm gần nhất là đầu tường.
    /// Hai đường định vị đã gặp nhau (cắt nhau, đầu tường này nằm trên tường kia: tường xuyên qua, thò quá góc) không tính là hở. Hai
    /// đầu hở nhìn nhau chỉ báo một lần. Đầu tường đi song song cạnh thân tường kia (tường ốp áp sát tường lõi) không phải khe (bước
    /// test N5). Kết quả có <c>close_at</c>: chỗ đặt lại đầu tường để khép khe. Câu mô tả ghi "may be intentional" (có thể cố ý: lối
    /// đi, cửa không cánh).</item>
    /// <item><c>duplicates</c>: cảnh báo "identical instances in the same place" của chính Revit, cộng kiểm riêng: cùng nhóm,
    /// cùng loại, cùng tầng, vị trí cách nhau dưới <see cref="ToolLimits.DuplicateToleranceMm"/> (điểm đặt; hoặc hai đầu và điểm
    /// giữa đường định vị, đầu nào cũng được), cùng cao độ đáy, không ở hai phương án thiết kế khác nhau (bước test N5). Các phần tử
    /// trùng nhau gom thành một lỗi.</item>
    /// <item><c>doors_without_wall</c>: cửa đi / cửa sổ không có phần tử chủ hoặc chủ không phải tường.</item>
    /// <item><c>rooms_not_enclosed</c>: phòng có vị trí mà diện tích 0 hoặc bị Revit cảnh báo "not in a properly enclosed region"
    /// (không kín), phòng diện tích 0 mà Revit cảnh báo "same enclosed region" (dư thừa, bước test N5), phòng không có vị trí (chưa
    /// đặt). Đọc phòng bằng <see cref="IRevitBackend.Nc5ListRooms"/>.</item>
    /// </list>
    /// <para>
    /// Mô hình lớn: lệnh chạy trên luồng chính của Revit (như mọi lệnh). Tham số <c>level</c> lọc ngay khi đọc; cách kiểm tường
    /// hở so từng cặp tường cùng tầng (có lọc nhanh bằng khung bao), kiểm trùng dùng lưới băm theo ô. Thời gian thật trên mô hình
    /// lớn chưa đo (cần đo trên Revit thật, bàn giao <c>docs/ban-giao/nc5.md</c>).
    /// </para>
    /// </summary>
    internal static class CheckTools
    {
        public const string CheckModel = "check_model";

        public const string WallGaps = "wall_gaps";
        public const string Duplicates = "duplicates";
        public const string DoorsWithoutWall = "doors_without_wall";
        public const string RoomsNotEnclosed = "rooms_not_enclosed";

        /// <summary>Trạng thái phòng trong kết quả (chữ Claude đọc). <see cref="StatusRedundant"/> thêm ở bước test N5.</summary>
        public const string StatusNotEnclosed = "not_enclosed";
        public const string StatusNotPlaced = "not_placed";
        public const string StatusRedundant = "redundant";

        /// <summary>Nguồn của một lỗi trùng.</summary>
        public const string SourceSamePlace = "same_place";
        public const string SourceRevitWarning = "revit_warning";
        public const string SourceBoth = "both";

        /// <summary>Các loại kiểm, theo thứ tự chạy và thứ tự trong kết quả.</summary>
        public static readonly IReadOnlyList<string> AllChecks = new[] { WallGaps, Duplicates, DoorsWithoutWall, RoomsNotEnclosed };

        /// <summary>Khoảng chữ dành cho phần đầu / cuối của kết quả (số kỹ thuật, như list_elements).</summary>
        private const int ResultReserveChars = 2000;

        /// <summary>
        /// Sai số so ngưỡng sau khi đổi đơn vị (mm; số kỹ thuật): khe đúng bằng <see cref="ToolLimits.WallGapMaxMm"/> vẫn báo, khe đúng bằng
        /// <see cref="ToolLimits.PointToleranceMm"/> vẫn coi là chạm, dù phép tính số thực lệch rất nhỏ.
        /// </summary>
        private const double ThresholdSlackMm = 1e-6;

        public static readonly IToolGroup Group = new ToolGroup(
            "nc5-check",
            new ToolEntry(CheckModel, "Kiểm lỗi mô hình", Create));

        private static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("checks", new ArraySchema("Checks to run. Default: all.", new StringSchema("Check name.", allowed: AllChecks), 1, AllChecks.Count))
                .Optional("level", Schema.Name("Only this level (exact name from list_levels). Use it on large models."))
                .Optional("limit", new NumberSchema("Max findings listed per check; totals always count all.", 1, ToolLimits.MaxFindingsPerCheck, integer: true,
                    defaultValue: ToolLimits.MaxFindingsPerCheck));

            return new ToolSpec(
                CheckModel,
                "Find common model errors. Read-only: reports, never fixes (fix with the normal tools, which ask the user as usual). "
                + "wall_gaps: a wall end joined to nothing but " + ToolContext.Text(ToolLimits.PointToleranceMm) + "-" + ToolContext.Text(ToolLimits.WallGapMaxMm)
                + " mm from another wall on its level (may be intentional); duplicates: same type at the same place, plus Revit's duplicate warnings; "
                + "doors_without_wall: door or window with no host or a non-wall host; rooms_not_enclosed: rooms with area 0 (open or redundant) or not placed. "
                + "Each finding: element ids, level, location in mm, description, fix.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    var asked = new HashSet<string>(Args.Has(args, "checks") ? args["checks"].Items.Select(i => i.AsString ?? string.Empty) : AllChecks, StringComparer.Ordinal);
                    List<string> checks = AllChecks.Where(asked.Contains).ToList();
                    string? levelName = Args.Str(args, "level");
                    int limit = Args.Int(args, "limit", ToolLimits.MaxFindingsPerCheck);
                    return context => Run(context, checks, levelName, limit);
                });
        }

        private static JsonValue Run(ToolContext context, List<string> checks, string? levelName, int limit)
        {
            LevelInfo? level = levelName != null ? context.FindLevel(levelName, "level") : null;
            var check = new Checker(context, level?.Id);
            int budget = (ToolLimits.MaxResultChars - ResultReserveChars) / checks.Count;

            JsonValue counted = JsonValue.NewObject();
            var sections = new List<KeyValuePair<string, JsonValue>>();
            int total = 0;
            foreach (string name in checks)
            {
                List<Finding> findings;
                switch (name)
                {
                    case WallGaps:
                        findings = check.WallGaps(out int walls);
                        counted.Add("walls", walls);
                        break;
                    case Duplicates:
                        findings = check.Duplicates(out int elements);
                        counted.Add("elements", elements);
                        break;
                    case DoorsWithoutWall:
                        findings = check.DoorsWithoutWall(out int openings);
                        counted.Add("doors_and_windows", openings);
                        break;
                    default:
                        findings = check.Rooms(out int rooms);
                        counted.Add("rooms", rooms);
                        break;
                }

                total += findings.Count;
                sections.Add(new KeyValuePair<string, JsonValue>(name, Section(findings, limit, budget)));
            }

            JsonValue result = JsonValue.NewObject()
                .Add("level", level != null ? level.Name : "all levels")
                .Add("checks", JsonValue.ArrayOf(checks))
                .Add("total_findings", total)
                .Add("checked", counted);
            foreach (KeyValuePair<string, JsonValue> section in sections)
            {
                result.Add(section.Key, section.Value);
            }

            return result
                .Add("units", ReadTools.UnitsNote)
                .Add("note", total == 0
                    ? "No problems found by these checks. Read-only: nothing was changed."
                    : "Read-only: nothing was changed. Tell the user what was found; fix only what the user wants fixed, with the normal tools.");
        }

        private static JsonValue Section(List<Finding> findings, int limit, int budget)
        {
            JsonValue items = JsonValue.NewArray();
            int length = 0;
            foreach (Finding finding in findings.OrderBy(f => f.LevelOrder).ThenBy(f => f.Order1).ThenBy(f => f.Order2).Take(limit))
            {
                length += finding.Json.ToJson().Length + 1;
                if (length > budget)
                {
                    break;
                }

                items.Append(finding.Json);
            }

            JsonValue section = JsonValue.NewObject()
                .Add("total", findings.Count)
                .Add("listed", items.Count)
                .Add("findings", items);
            if (findings.Count > items.Count)
            {
                section.Add("note", DrawTools.Count(findings.Count - items.Count) + " more not listed (limit or result size). Fix these first and run "
                    + "check_model again, or check one level at a time.");
            }

            return section;
        }

        /// <summary>Một lỗi: JSON gửi Claude và khoá sắp xếp (tầng theo cao độ, rồi id).</summary>
        private sealed class Finding
        {
            public Finding(int levelOrder, long order1, long order2, JsonValue json)
            {
                LevelOrder = levelOrder;
                Order1 = order1;
                Order2 = order2;
                Json = json;
            }

            public int LevelOrder { get; }

            public long Order1 { get; }

            public long Order2 { get; }

            public JsonValue Json { get; }
        }

        /// <summary>Các phép kiểm trên một lần đọc mô hình (đơn vị nội bộ; ngưỡng mm đổi qua <see cref="ToolContext.Units"/>).</summary>
        private sealed class Checker
        {
            private readonly ToolContext _context;
            private readonly long? _levelId;
            private readonly Dictionary<long, int> _levelOrder = new Dictionary<long, int>();
            private readonly Dictionary<long, string> _levelNames = new Dictionary<long, string>();
            private IReadOnlyList<Nc5Warning>? _warnings;

            public Checker(ToolContext context, long? levelId)
            {
                _context = context;
                _levelId = levelId;
                for (int i = 0; i < context.Levels.Count; i++)
                {
                    _levelOrder[context.Levels[i].Id] = i;
                    _levelNames[context.Levels[i].Id] = context.Levels[i].Name;
                }
            }

            private IReadOnlyList<Nc5Warning> Warnings => _warnings ?? (_warnings = _context.Backend.Nc5GetWarnings());

            // ---------------- Tường hở ----------------

            public List<Finding> WallGaps(out int checkedWalls)
            {
                List<Nc5Wall> walls = _context.Backend.Nc5ListWalls(_levelId).Where(w => w.Path.Count >= 2 && Matches(w.LevelId)).ToList();
                checkedWalls = walls.Count;
                double tolerance = _context.Units.Mm(ToolLimits.PointToleranceMm);
                double reach = _context.Units.Mm(ToolLimits.WallGapMaxMm) + tolerance;
                var gaps = new List<Gap>();
                foreach (IGrouping<long?, Nc5Wall> group in walls.GroupBy(w => w.LevelId))
                {
                    List<Nc5Wall> onLevel = group.ToList();
                    Dictionary<long, Box> boxes = onLevel.ToDictionary(w => w.Id, w => Box.Of(w.Path, (w.Width / 2) + reach));
                    foreach (Nc5Wall wall in onLevel)
                    {
                        for (int end = 0; end < 2; end++)
                        {
                            if (end == 0 ? wall.JoinedAtStart : wall.JoinedAtEnd)
                            {
                                continue;
                            }

                            XY point = end == 0 ? wall.Path[0] : wall.Path[wall.Path.Count - 1];
                            Gap? best = null;
                            foreach (Nc5Wall other in onLevel)
                            {
                                if (other.Id == wall.Id || !boxes[other.Id].Contains(point) || Meet(wall.Path, other.Path, tolerance))
                                {
                                    continue;
                                }

                                Nearest nearest = Nearest.On(other.Path, point, tolerance);
                                if (Alongside(wall, end, other.Path, nearest, tolerance, reach))
                                {
                                    continue;
                                }

                                double gap = nearest.AtEnd.HasValue ? nearest.Distance : Math.Max(0, nearest.Distance - (other.Width / 2));
                                if (best == null || gap < best.Distance)
                                {
                                    XY closeAt = CloseAt(wall, end, other.Path, nearest, reach + (other.Width / 2), tolerance);
                                    best = new Gap(wall, end, other, nearest.AtEnd, point, closeAt, gap);
                                }
                            }

                            if (best == null)
                            {
                                continue;
                            }

                            double gapMm = _context.Units.FromInternal(best.Distance, Quantity.Length);
                            if (gapMm > ToolLimits.PointToleranceMm + ThresholdSlackMm && gapMm <= ToolLimits.WallGapMaxMm + ThresholdSlackMm)
                            {
                                gaps.Add(best);
                            }
                        }
                    }
                }

                // Hai đầu hở nhìn nhau (mỗi đầu gần nhất là đầu kia) là một khe: báo một lần.
                return gaps
                    .Where(g => !IsTheTwinToDrop(g, gaps, tolerance))
                    .Select(g =>
                    {
                        double gapMm = UnitConverterExtensions.Round(_context.Units.FromInternal(g.Distance, Quantity.Length), 1);
                        string gapText = ToolContext.Text(gapMm);
                        JsonValue json = JsonValue.NewObject()
                            .Add("element_ids", Args.Ids(new[] { g.Wall.Id, g.Other.Id }))
                            .Add("level", LevelName(g.Wall.LevelId))
                            .Add("location", Args.PointJson(_context, g.Point))
                            .Add("close_at", Args.PointJson(_context, g.Target))
                            .Add("gap_mm", JsonValue.From(gapMm))
                            .Add("description", "An end of wall " + g.Wall.Id + " (at location) is joined to nothing and is " + gapText + " mm from wall "
                                + g.Other.Id + ". May be intentional (doorway, passage).")
                            .Add("fix", g.Wall.Path.Count > 2
                                ? "If not intended: wall " + g.Wall.Id + " is curved and create_walls draws only straight walls, so ask the user to drag this end "
                                    + "to close_at in Revit."
                                : "If not intended: recreate wall " + g.Wall.Id + " with this end at close_at (delete_elements, then create_walls; "
                                    + "doors and windows on it are deleted with it).");
                        return new Finding(LevelOrder(g.Wall.LevelId), g.Wall.Id, g.End, json);
                    })
                    .ToList();
            }

            /// <summary>
            /// Hai đầu hở nhìn nhau thì giữ một lỗi: lỗi mà dời riêng đầu đó tới <see cref="Gap.Target"/> là chạm tường kia (đầu tường ngắn
            /// hơn ở góc); cả hai đều được (hai tường thẳng hàng) thì giữ tường id nhỏ hơn.
            /// </summary>
            private static bool IsTheTwinToDrop(Gap g, List<Gap> gaps, double tolerance)
            {
                if (!g.OtherEnd.HasValue)
                {
                    return false;
                }

                Gap? twin = gaps.FirstOrDefault(h => h.Wall.Id == g.Other.Id && h.End == g.OtherEnd.Value && h.Other.Id == g.Wall.Id && h.OtherEnd == g.End);
                if (twin == null)
                {
                    return false;
                }

                bool mine = Nearest.On(g.Other.Path, g.Target, tolerance).Distance <= tolerance;
                bool theirs = Nearest.On(twin.Other.Path, twin.Target, tolerance).Distance <= tolerance;
                return mine != theirs ? !mine : g.Wall.Id > twin.Wall.Id;
            }

            /// <summary>
            /// Chỗ đặt lại đầu tường để khép khe: giao của đường tường (kéo dài theo hướng đầu đó) với đoạn gần nhất của tường kia, nếu không
            /// song song và giao điểm nằm phía trước đầu tường, trên đoạn đó (tường xiên: giữ đúng hướng tường), hoặc ở gần; không thì điểm
            /// gần nhất trên đường định vị tường kia. Tường cong: luôn lấy điểm gần nhất (kéo dài theo tiếp tuyến không còn là cung đó).
            /// </summary>
            private static XY CloseAt(Nc5Wall wall, int end, IReadOnlyList<XY> other, Nearest nearest, double maxDistance, double tolerance)
            {
                if (wall.Path.Count > 2)
                {
                    return nearest.Point;
                }

                XY p = end == 0 ? wall.Path[0] : wall.Path[wall.Path.Count - 1];
                XY q = end == 0 ? wall.Path[1] : wall.Path[wall.Path.Count - 2];
                XY a = other[nearest.Segment - 1], b = other[nearest.Segment];
                double dx = p.X - q.X, dy = p.Y - q.Y, ex = b.X - a.X, ey = b.Y - a.Y;
                double denominator = (dx * ey) - (dy * ex);
                if (Math.Abs(denominator) <= 1e-9 * Math.Sqrt(((dx * dx) + (dy * dy)) * ((ex * ex) + (ey * ey))))
                {
                    return nearest.Point;
                }

                double t = (((a.X - p.X) * ey) - ((a.Y - p.Y) * ex)) / denominator;
                var hit = new XY(p.X + (t * dx), p.Y + (t * dy));
                double otherLengthSquared = (ex * ex) + (ey * ey);
                double u = (((hit.X - a.X) * ex) + ((hit.Y - a.Y) * ey)) / otherLengthSquared;
                double slack = tolerance / Math.Sqrt(otherLengthSquared);
                bool aheadOnTheOtherWall = t >= 0 && u >= -slack && u <= 1 + slack;
                return aheadOnTheOtherWall || p.DistanceTo(hit) <= maxDistance ? hit : nearest.Point;
            }

            /// <summary>
            /// Đầu tường nằm cạnh thân tường kia mà hai tường song song (tường ốp, tường đôi áp sát): điểm gần nhất trên tường kia không ở
            /// phía trước đầu tường, nên kéo dài tường không khép được gì; đó không phải khe hở. "Song song" nghĩa là kéo dài đầu tường thêm
            /// <see cref="ToolLimits.WallGapMaxMm"/> chỉ đổi khoảng cách tới tường kia không quá <see cref="ToolLimits.PointToleranceMm"/>
            /// (sin góc ≤ 1 / 100 với số hiện tại, khoảng 0,57°; không thêm con số mới). Hai tường thẳng hàng đầu nhìn đầu, hay lệch tim
            /// mà tường kia ở phía trước, vẫn là khe.
            /// </summary>
            private static bool Alongside(Nc5Wall wall, int end, IReadOnlyList<XY> other, Nearest nearest, double tolerance, double reach)
            {
                XY p = end == 0 ? wall.Path[0] : wall.Path[wall.Path.Count - 1];
                XY q = end == 0 ? wall.Path[1] : wall.Path[wall.Path.Count - 2];
                XY a = other[nearest.Segment - 1], b = other[nearest.Segment];
                double dx = p.X - q.X, dy = p.Y - q.Y, ex = b.X - a.X, ey = b.Y - a.Y;
                double lengths = Math.Sqrt(((dx * dx) + (dy * dy)) * ((ex * ex) + (ey * ey)));
                if (lengths <= 0)
                {
                    return false;
                }

                double sine = Math.Abs((dx * ey) - (dy * ex)) / lengths;
                if (sine * (reach - tolerance) > tolerance)
                {
                    return false;
                }

                double along = (((nearest.Point.X - p.X) * dx) + ((nearest.Point.Y - p.Y) * dy)) / Math.Sqrt((dx * dx) + (dy * dy));
                return along <= tolerance;
            }

            /// <summary>
            /// Hai đường định vị đã gặp nhau (cắt nhau, hoặc đầu của đường này nằm trên đường kia): đầu tường gần tường kia là đầu thừa ra
            /// (tường xuyên qua, hay thò quá góc trong bề dày tường kia), không phải khe hở.
            /// </summary>
            private static bool Meet(IReadOnlyList<XY> a, IReadOnlyList<XY> b, double tolerance)
            {
                foreach (XY end in new[] { a[0], a[a.Count - 1] })
                {
                    if (Nearest.On(b, end, tolerance).Distance <= tolerance)
                    {
                        return true;
                    }
                }

                foreach (XY end in new[] { b[0], b[b.Count - 1] })
                {
                    if (Nearest.On(a, end, tolerance).Distance <= tolerance)
                    {
                        return true;
                    }
                }

                for (int i = 1; i < a.Count; i++)
                {
                    for (int j = 1; j < b.Count; j++)
                    {
                        if (SegmentsCross(a[i - 1], a[i], b[j - 1], b[j]))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            private static bool SegmentsCross(XY p1, XY p2, XY q1, XY q2)
            {
                double d1 = Cross(q1, q2, p1), d2 = Cross(q1, q2, p2), d3 = Cross(p1, p2, q1), d4 = Cross(p1, p2, q2);
                return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
            }

            private static double Cross(XY a, XY b, XY c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

            // ---------------- Phần tử trùng ----------------

            public List<Finding> Duplicates(out int checkedElements)
            {
                List<Nc5Placed> placed = _context.Backend.Nc5ListPlaced(_levelId).Where(p => !p.IsPartOfAnother && Matches(p.LevelId)).ToList();
                checkedElements = placed.Count;
                double tolerance = _context.Units.Mm(ToolLimits.DuplicateToleranceMm);
                var sets = new UnionFind();
                var samePlace = new HashSet<long>();

                foreach (IGrouping<string, Nc5Placed> group in placed.GroupBy(p => p.Category + "\n" + p.TypeKey + "\n" + p.LevelId, StringComparer.Ordinal))
                {
                    var cells = new Dictionary<(long, long), List<Nc5Placed>>();
                    foreach (Nc5Placed element in group)
                    {
                        var seen = new HashSet<long>();
                        foreach (XY anchor in Anchors(element))
                        {
                            (long cx, long cy) = Cell(anchor, tolerance);
                            for (long dx = -1; dx <= 1; dx++)
                            {
                                for (long dy = -1; dy <= 1; dy++)
                                {
                                    if (!cells.TryGetValue((cx + dx, cy + dy), out List<Nc5Placed>? near))
                                    {
                                        continue;
                                    }

                                    foreach (Nc5Placed other in near)
                                    {
                                        if (seen.Add(other.Id) && SamePlace(element, other, tolerance))
                                        {
                                            sets.Union(element.Id, other.Id);
                                            samePlace.Add(element.Id);
                                            samePlace.Add(other.Id);
                                        }
                                    }
                                }
                            }
                        }

                        foreach (XY anchor in Anchors(element))
                        {
                            (long, long) key = Cell(anchor, tolerance);
                            if (!cells.TryGetValue(key, out List<Nc5Placed>? list))
                            {
                                cells[key] = list = new List<Nc5Placed>();
                            }

                            if (!list.Contains(element))
                            {
                                list.Add(element);
                            }
                        }
                    }
                }

                // Cảnh báo "identical instances" của Revit: gom các phần tử Revit nêu vào cùng nhóm (có thể là loại phần tử lệnh không tự kiểm).
                Dictionary<long, Nc5Placed> byId = placed.ToDictionary(p => p.Id);
                var warned = new HashSet<long>();
                var warningText = new Dictionary<long, string>();
                List<Nc5Warning> duplicateWarnings = Warnings.Where(w => w.Kind == Nc5WarningKind.DuplicateInstances).ToList();
                List<long> missing = duplicateWarnings.SelectMany(w => w.ElementIds).Where(id => !byId.ContainsKey(id)).Distinct().ToList();
                var described = new Dictionary<long, ElementSummary>();
                if (missing.Count > 0)
                {
                    IReadOnlyList<ElementSummary?> summaries = _context.Backend.SummarizeElements(missing);
                    for (int i = 0; i < missing.Count; i++)
                    {
                        if (summaries[i] is ElementSummary summary)
                        {
                            described[missing[i]] = summary;
                        }
                    }
                }

                foreach (Nc5Warning warning in duplicateWarnings)
                {
                    List<long> ids = warning.ElementIds.Where(id => byId.ContainsKey(id) || described.ContainsKey(id)).Distinct().ToList();
                    if (ids.Count < 2 || (_levelId.HasValue && !ids.Any(id => LevelOf(id, byId, described) == _levelId)))
                    {
                        continue;
                    }

                    for (int i = 1; i < ids.Count; i++)
                    {
                        sets.Union(ids[0], ids[i]);
                    }

                    foreach (long id in ids)
                    {
                        warned.Add(id);
                        warningText[id] = warning.Text;
                    }
                }

                var findings = new List<Finding>();
                foreach (List<long> cluster in sets.Groups().Select(g => g.OrderBy(id => id).ToList()).Where(g => g.Count >= 2))
                {
                    long keep = cluster[0];
                    bool own = cluster.Any(samePlace.Contains);
                    bool revit = cluster.Any(warned.Contains);
                    string category;
                    string name;
                    long? levelId;
                    XY location;
                    if (byId.TryGetValue(keep, out Nc5Placed? first))
                    {
                        category = first.Category;
                        name = first.Name;
                        levelId = first.LevelId;
                        location = first.End.HasValue ? Middle(first.Start, first.End.Value) : first.Start;
                    }
                    else
                    {
                        ElementSummary summary = described[keep];
                        category = summary.Category;
                        name = summary.Name;
                        levelId = summary.LevelId;
                        location = summary.Point ?? (summary.Start.HasValue && summary.End.HasValue ? Middle(summary.Start.Value, summary.End.Value) : default(XY));
                    }

                    List<long> extra = cluster.Skip(1).ToList();
                    string description = own
                        ? DrawTools.Count(cluster.Count) + " " + category + " of the same type (" + name + ") at the same place (within "
                            + ToolContext.Text(ToolLimits.DuplicateToleranceMm) + " mm); schedules count them " + DrawTools.Count(cluster.Count) + " times."
                        : "Revit warning: " + warningText[cluster.First(warned.Contains)];
                    JsonValue json = JsonValue.NewObject()
                        .Add("element_ids", Args.Ids(cluster))
                        .Add("category", category)
                        .Add("name", name)
                        .Add("level", LevelName(levelId))
                        .Add("location", Args.PointJson(_context, location))
                        .Add("source", own && revit ? SourceBoth : own ? SourceSamePlace : SourceRevitWarning)
                        .Add("description", description)
                        .Add("fix", "delete_elements [" + string.Join(",", extra) + "] (keeps " + keep + ").");
                    findings.Add(new Finding(LevelOrder(levelId), keep, 0, json));
                }

                return findings;
            }

            private static IEnumerable<XY> Anchors(Nc5Placed element) =>
                element.End.HasValue ? new[] { element.Start, element.End.Value } : new[] { element.Start };

            private static (long, long) Cell(XY point, double size) => ((long)Math.Floor(point.X / size), (long)Math.Floor(point.Y / size));

            private static bool SamePlace(Nc5Placed a, Nc5Placed b, double tolerance)
            {
                if (a.Id == b.Id || a.End.HasValue != b.End.HasValue)
                {
                    return false;
                }

                // Hai phương án thiết kế khác nhau không cùng hiện; khác cao độ đáy (chồng lên nhau theo phương đứng) không phải trùng.
                if ((a.DesignOptionId.HasValue && b.DesignOptionId.HasValue && a.DesignOptionId.Value != b.DesignOptionId.Value)
                    || (a.Z.HasValue && b.Z.HasValue && Math.Abs(a.Z.Value - b.Z.Value) >= tolerance))
                {
                    return false;
                }

                if (!a.End.HasValue)
                {
                    return a.Start.DistanceTo(b.Start) < tolerance;
                }

                bool ends = (a.Start.DistanceTo(b.Start) < tolerance && a.End!.Value.DistanceTo(b.End!.Value) < tolerance)
                    || (a.Start.DistanceTo(b.End!.Value) < tolerance && a.End!.Value.DistanceTo(b.Start) < tolerance);
                return ends && (!a.Mid.HasValue || !b.Mid.HasValue || a.Mid.Value.DistanceTo(b.Mid.Value) < tolerance);
            }

            private static long? LevelOf(long id, Dictionary<long, Nc5Placed> byId, Dictionary<long, ElementSummary> described) =>
                byId.TryGetValue(id, out Nc5Placed? placed) ? placed.LevelId : described.TryGetValue(id, out ElementSummary? summary) ? summary.LevelId : null;

            // ---------------- Cửa không trên tường ----------------

            public List<Finding> DoorsWithoutWall(out int checkedOpenings)
            {
                List<Nc5DoorWindow> all = _context.Backend.Nc5ListDoorsAndWindows(_levelId).Where(d => Matches(d.LevelId)).ToList();
                checkedOpenings = all.Count;
                var findings = new List<Finding>();
                foreach (Nc5DoorWindow item in all.Where(d => !d.HostIsWall))
                {
                    string what = item.IsDoor ? "Door" : "Window";
                    string description = item.HostId.HasValue
                        ? what + " " + item.Id + " is hosted by " + (item.HostCategory ?? "an element") + " " + item.HostId.Value + ", not a wall."
                            + (item.IsDoor ? string.Empty : " May be intentional (skylight on a roof).")
                        : what + " " + item.Id + " has no host wall.";
                    JsonValue json = JsonValue.NewObject()
                        .Add("element_ids", Args.Ids(new[] { item.Id }))
                        .Add("category", item.IsDoor ? "Doors" : "Windows")
                        .Add("name", item.Name)
                        .Add("level", LevelName(item.LevelId));
                    if (item.Point.HasValue)
                    {
                        json.Add("location", Args.PointJson(_context, item.Point.Value));
                    }

                    json.Add("host", item.HostId.HasValue ? (item.HostCategory ?? "other") + " " + item.HostId.Value : "none")
                        .Add("description", description)
                        .Add("fix", "If not intended: delete_elements [" + item.Id + "], then place_door_window on a wall.");
                    findings.Add(new Finding(LevelOrder(item.LevelId), item.Id, 0, json));
                }

                return findings;
            }

            // ---------------- Phòng không kín / chưa đặt ----------------

            public List<Finding> Rooms(out int checkedRooms)
            {
                List<Nc5Room> rooms = _context.Backend.Nc5ListRooms(_levelId).Where(r => !_levelId.HasValue || r.LevelId == _levelId).ToList();
                checkedRooms = rooms.Count;
                var warned = new HashSet<long>(Warnings.Where(w => w.Kind == Nc5WarningKind.RoomNotEnclosed).SelectMany(w => w.ElementIds));
                var redundant = new HashSet<long>(Warnings.Where(w => w.Kind == Nc5WarningKind.RoomsInSameRegion).SelectMany(w => w.ElementIds));
                var findings = new List<Finding>();
                foreach (Nc5Room room in rooms)
                {
                    bool placed = room.Location.HasValue;
                    if (placed && room.Area > 0 && !warned.Contains(room.Id))
                    {
                        continue;
                    }

                    string label = "Room " + room.Id + " (\"" + room.Name + "\", number " + room.Number + ")";
                    JsonValue json = JsonValue.NewObject()
                        .Add("element_ids", Args.Ids(new[] { room.Id }))
                        .Add("name", room.Name)
                        .Add("number", room.Number)
                        .Add("level", LevelName(room.LevelId));
                    if (placed && room.Area <= 0 && !warned.Contains(room.Id) && redundant.Contains(room.Id))
                    {
                        // Phòng dư thừa (Revit: "Redundant Room"): vùng đã có phòng khác, tường không hở; đừng gợi ý đi tìm khe.
                        json.Add("location", Args.PointJson(_context, room.Location!.Value))
                            .Add("status", StatusRedundant)
                            .Add("description", label + " is redundant: another room is already in the same enclosed area (Revit warning), so this one "
                                + "gets no area.")
                            .Add("fix", "delete_elements [" + room.Id + "] if it is extra, or split the area with walls (create_walls) so each room has its own.");
                    }
                    else if (placed)
                    {
                        json.Add("location", Args.PointJson(_context, room.Location!.Value))
                            .Add("status", StatusNotEnclosed)
                            .Add("description", label + " is not in a properly enclosed area" + (room.Area > 0 ? " (Revit warning)" : " (area 0)")
                                + ": the walls around it have gaps or are not room-bounding.")
                            .Add("fix", "Close the gaps around it (run wall_gaps, then create_walls), or delete_elements [" + room.Id + "].");
                    }
                    else
                    {
                        json.Add("status", StatusNotPlaced)
                            .Add("description", label + " is not placed: it has no location in the model but still appears in schedules.")
                            .Add("fix", "delete_elements [" + room.Id + "], or place it in Revit with the Room tool.");
                    }

                    findings.Add(new Finding(LevelOrder(room.LevelId), room.Id, 0, json));
                }

                return findings;
            }

            // ---------------- Chung ----------------

            private bool Matches(long? levelId) => !_levelId.HasValue || levelId == _levelId;

            private int LevelOrder(long? levelId) => levelId.HasValue && _levelOrder.TryGetValue(levelId.Value, out int order) ? order : int.MaxValue;

            private JsonValue LevelName(long? levelId) =>
                JsonValue.From(levelId.HasValue && _levelNames.TryGetValue(levelId.Value, out string? name) ? name : null);

            private static XY Middle(XY a, XY b) => new XY((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        }

        /// <summary>Một khe: đầu <see cref="End"/> của <see cref="Wall"/> cách <see cref="Other"/> <see cref="Distance"/> (đơn vị nội bộ).</summary>
        private sealed class Gap
        {
            public Gap(Nc5Wall wall, int end, Nc5Wall other, int? otherEnd, XY point, XY target, double distance)
            {
                Wall = wall;
                End = end;
                Other = other;
                OtherEnd = otherEnd;
                Point = point;
                Target = target;
                Distance = distance;
            }

            public Nc5Wall Wall { get; }

            public int End { get; }

            public Nc5Wall Other { get; }

            /// <summary>Điểm gần nhất trên tường kia là đầu nào của nó (0, 1), hoặc null nếu nằm giữa tường.</summary>
            public int? OtherEnd { get; }

            public XY Point { get; }

            public XY Target { get; }

            public double Distance { get; }
        }

        /// <summary>Điểm gần nhất trên một đường gấp khúc.</summary>
        private struct Nearest
        {
            public XY Point;
            public double Distance;
            public int? AtEnd;

            /// <summary>Đoạn chứa điểm gần nhất: từ điểm Segment − 1 tới điểm Segment của đường.</summary>
            public int Segment;

            public static Nearest On(IReadOnlyList<XY> path, XY p, double tolerance)
            {
                var best = new Nearest { Distance = double.MaxValue };
                for (int i = 1; i < path.Count; i++)
                {
                    XY a = path[i - 1], b = path[i];
                    double dx = b.X - a.X, dy = b.Y - a.Y;
                    double lengthSquared = (dx * dx) + (dy * dy);
                    double t = lengthSquared > 0 ? Math.Max(0, Math.Min(1, (((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / lengthSquared)) : 0;
                    var q = new XY(a.X + (t * dx), a.Y + (t * dy));
                    double d = p.DistanceTo(q);
                    if (d < best.Distance)
                    {
                        best = new Nearest { Point = q, Distance = d, Segment = i };
                    }
                }

                // Điểm gần nhất trùng một đầu tường (trong sai số): đo tới đầu tường, không trừ nửa bề dày.
                if (best.Point.DistanceTo(path[0]) <= tolerance)
                {
                    best.AtEnd = 0;
                }
                else if (best.Point.DistanceTo(path[path.Count - 1]) <= tolerance)
                {
                    best.AtEnd = 1;
                }

                return best;
            }
        }

        /// <summary>Khung bao trên mặt bằng, nới rộng một khoảng (lọc nhanh các tường ở xa).</summary>
        private struct Box
        {
            private double _minX, _minY, _maxX, _maxY;

            public static Box Of(IReadOnlyList<XY> points, double margin) => new Box
            {
                _minX = points.Min(p => p.X) - margin,
                _minY = points.Min(p => p.Y) - margin,
                _maxX = points.Max(p => p.X) + margin,
                _maxY = points.Max(p => p.Y) + margin,
            };

            public bool Contains(XY p) => p.X >= _minX && p.X <= _maxX && p.Y >= _minY && p.Y <= _maxY;
        }

        /// <summary>Gom các phần tử trùng nhau thành nhóm.</summary>
        private sealed class UnionFind
        {
            private readonly Dictionary<long, long> _parent = new Dictionary<long, long>();

            public void Union(long a, long b)
            {
                long ra = Find(a), rb = Find(b);
                if (ra != rb)
                {
                    _parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
                }
            }

            public IEnumerable<IEnumerable<long>> Groups() => _parent.Keys.ToList().GroupBy(Find).Select(g => g.AsEnumerable());

            private long Find(long id)
            {
                if (!_parent.TryGetValue(id, out long parent))
                {
                    _parent[id] = id;
                    return id;
                }

                if (parent == id)
                {
                    return id;
                }

                long root = Find(parent);
                _parent[id] = root;
                return root;
            }
        }
    }
}
