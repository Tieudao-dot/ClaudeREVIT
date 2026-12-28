using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A6: đánh mã theo quy tắc (<c>number_by_rule</c>: mọi loại đánh số được, gom phần tử giống nhau dùng chung mã, theo
    /// tầng / lưới trục, không ghi đè mã đang có nếu không được bảo) và đối chiếu mã giữa bản vẽ (tag) với bảng thống kê
    /// (<c>check_drawing_codes</c>, chỉ đọc). Luật gom và sinh mã ở <see cref="CodeRules"/>.
    /// </summary>
    internal static class ShopNumberingTools
    {
        public const string NumberByRule = "number_by_rule";
        public const string CheckDrawingCodes = "check_drawing_codes";

        private const string MatchType = "type";
        private const string MatchLength = "length";
        private const string MatchHeight = "height";
        private const string MatchArea = "area";
        private const string MatchPerimeter = "perimeter";
        private const string MatchVolume = "volume";
        private const string MatchShape = "shape";

        private static readonly string[] MatchKinds = { MatchType, MatchLength, MatchHeight, MatchArea, MatchPerimeter, MatchVolume, MatchShape };

        private const string Keep = "keep";
        private const string Replace = "replace";

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a6-numbering",
            new ToolEntry(NumberByRule, "Đánh số theo quy tắc", CreateNumberByRule),
            new ToolEntry(CheckDrawingCodes, "Đối chiếu mã bản vẽ và bảng", CreateCheck));

        // ------------------------------------------------------------------ number_by_rule

        private static ToolSpec CreateNumberByRule()
        {
            ObjectSchema levelCode = new ObjectSchema()
                .Required("level", new StringSchema(null))
                .Required("code", new StringSchema(null, 0, ToolLimits.MaxNumberChars));
            ObjectSchema schema = new ObjectSchema()
                .Optional("category", Schema.Name("wall, column, beam, pipe... or give element_ids."))
                .Optional("element_ids", new ArraySchema(null, Schema.ElementId("Id."), 1, ToolLimits.MaxRenumberElements))
                .Optional("level", Schema.Name("Only this level."))
                .Optional("parameter", Schema.Name("Code parameter (default Mark)."))
                .Optional("prefix", new StringSchema("May use {level}, {grid}.", 0, ToolLimits.MaxNumberChars))
                .Optional("suffix", new StringSchema(null, 0, ToolLimits.MaxNumberChars))
                .Optional("level_codes", new ArraySchema("Short names for {level}.", levelCode, 1, ToolLimits.MaxScheduleFields))
                .Optional("start", new NumberSchema(null, 0, ToolLimits.MaxNumberingStart, integer: true, defaultValue: ToolDefaults.NumberingStart))
                .Optional("digits", new NumberSchema("Pad with 0.", 1, ToolLimits.MaxNumberingDigits, integer: true, defaultValue: ToolDefaults.NumberingDigits))
                .Optional("order", new StringSchema("rows: top to bottom.", allowed: Numbering.Orders, defaultValue: ToolDefaults.NumberingOrder))
                .Optional("per_level", new BooleanSchema("Restart on each level (needs {level}).", false))
                .Optional("same_code_by", new ArraySchema("Equal in all = same code (default all; [] = none). shape: geometry, openings, materials; never mirrored.",
                    new StringSchema(null, allowed: MatchKinds), 0, MatchKinds.Length))
                .Optional("same_code_parameters", new ArraySchema("Also equal.", Schema.Name("Name."), 1, ToolLimits.MaxScheduleFilters))
                .Optional("tolerance_mm", new NumberSchema("Length tolerance.", 0, ToolLimits.MaxSameCodeToleranceMm, defaultValue: ToolDefaults.SameCodeToleranceMm))
                .Optional("existing", new StringSchema("replace recodes all (ask the user first).",
                    allowed: new[] { Keep, Replace }, defaultValue: Keep));

            return new ToolSpec(
                NumberByRule,
                "Give shop marks (walls, beams, floors...): identical elements share a code, numbers in use are skipped. Returns codes and quantities.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "category", "element_ids");
                    Args.NotBoth(args, "element_ids", "level");
                    var rule = new Rule(args);
                    return context => Run(context, args, rule);
                });
        }

        private sealed class Rule
        {
            public Rule(JsonValue args)
            {
                Parameter = Args.Str(args, "parameter") ?? "Mark";
                Format = new CodeFormat
                {
                    Prefix = Affix(args, "prefix"),
                    Suffix = Affix(args, "suffix"),
                    Start = Args.Int(args, "start", ToolDefaults.NumberingStart),
                    Digits = Args.Int(args, "digits", ToolDefaults.NumberingDigits),
                    PerLevel = Args.Bool(args, "per_level", false),
                };
                foreach (JsonValue entry in args["level_codes"].Items)
                {
                    LevelCodes[Args.Str(entry, "level")!] = Affix(entry, "code");
                }

                Match = args["same_code_by"].HasValue
                    ? args["same_code_by"].Items.Select(v => v.AsString!).Distinct().ToList()
                    : MatchKinds.ToList();
                MatchParameters = args["same_code_parameters"].Items.Select(v => (v.AsString ?? string.Empty).Trim()).ToList();
                Order = Args.Str(args, "order") ?? ToolDefaults.NumberingOrder;
                ReplaceExisting = Args.Str(args, "existing") == Replace;
                ToleranceMm = Args.Num(args, "tolerance_mm", ToolDefaults.SameCodeToleranceMm);
                if (!GroupsElements && MatchParameters.Count > 0)
                {
                    throw new ToolException("Invalid arguments: same_code_parameters needs a non-empty same_code_by. Nothing was changed.");
                }

                if (Format.PerLevel && !Format.Uses(CodeFormat.LevelToken))
                {
                    throw new ToolException("Invalid arguments: per_level restarts the numbers on every level, so prefix or suffix must contain {level} "
                        + "or codes repeat. Nothing was changed.");
                }

                if (GroupsElements && Format.Uses(CodeFormat.GridToken))
                {
                    throw new ToolException("Invalid arguments: {grid} is different for every element; pass same_code_by [] to use it. Nothing was changed.");
                }
            }

            public string Parameter { get; }

            public CodeFormat Format { get; }

            public Dictionary<string, string> LevelCodes { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public List<string> Match { get; }

            public List<string> MatchParameters { get; }

            public string Order { get; }

            public bool ReplaceExisting { get; }

            public double ToleranceMm { get; }

            public bool GroupsElements => Match.Count > 0;

            public bool IsMark => string.Equals(Parameter, "Mark", StringComparison.OrdinalIgnoreCase);

            private static string Affix(JsonValue args, string key)
            {
                string text = args[key].AsString ?? string.Empty;
                if (BulkText.HasControl(text))
                {
                    throw new ToolException("Invalid arguments: " + key + " must not contain line breaks, control characters or invisible formatting characters. Nothing was changed.");
                }

                return text;
            }
        }

        private static JsonValue Run(ToolContext context, JsonValue args, Rule rule)
        {
            var names = new List<string>(rule.MatchParameters);
            if (!rule.IsMark)
            {
                names.Add(rule.Parameter);
            }

            ElementCategoryDef category;
            List<M1Element> selected;
            if (args["element_ids"].HasValue)
            {
                selected = ElementFilter.ByIds(context, args["element_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList(), names, forNumbering: true);
                List<ElementCategoryDef> kinds = selected.Select(e => e.Kind!).Distinct().ToList();
                if (kinds.Count > 1)
                {
                    throw new ToolException("Invalid arguments: element_ids mixes " + string.Join(", ", kinds.Select(k => k.Plural))
                        + ". Code one category per call. Nothing was changed.");
                }

                category = kinds[0];
            }
            else
            {
                category = context.Catalog.Parse(Args.Str(args, "category")!, context.Catalog.Renumberable);
                selected = ElementFilter.InCategory(context, category, names);
                string? level = Args.Str(args, "level");
                if (level != null)
                {
                    long id = context.FindLevel(level, "level").Id;
                    selected = selected.Where(e => e.LevelId == id).ToList();
                }
            }

            if (category.NumberParameter == "Number")
            {
                throw new ToolException("Invalid arguments: rooms are numbered with renumber_elements (room Number). Nothing was changed.");
            }

            if (selected.Count == 0)
            {
                throw new ToolException("No " + category.Plural + " found to code. Nothing was changed.");
            }

            if (selected.Count > ToolLimits.MaxRenumberElements)
            {
                throw new ToolException("That is " + BulkText.Count(selected.Count) + " " + category.Plural + ", more than " + BulkText.Count(ToolLimits.MaxRenumberElements)
                    + " per call. Do one level at a time. Nothing was changed.");
            }

            ElementFilter.RefuseGrouped(selected);
            var chosen = new HashSet<long>(selected.Select(e => e.Id));
            List<M1Element> all = selected.Concat(ElementFilter.InCategory(context, category, names).Where(e => !chosen.Contains(e.Id))).ToList();

            // Thông số ghi mã: phải là chữ, của phần tử, sửa được.
            if (!rule.IsMark)
            {
                foreach (M1Element element in selected)
                {
                    if (!element.Parameters.TryGetValue(rule.Parameter, out M1Parameter? p) || p.Source != M1ParameterSource.Instance || p.Kind != ParameterKind.Text || p.IsReadOnly)
                    {
                        throw new ToolException("parameter " + BulkText.Quote(rule.Parameter) + " is not a writable text instance parameter of element " + Id(element.Id)
                            + ". Nothing was changed.");
                    }
                }
            }

            foreach (string name in rule.MatchParameters)
            {
                ElementFilter.CheckParameterExists(context, selected, name, "same_code_parameters");
            }

            List<M1Element> ordered = rule.Order == Numbering.AsListed
                ? selected.ToList()
                : Numbering.Order(selected.Where(e => e.Point != null).ToList(), rule.Order, context.Units.Mm(ToolLimits.RowToleranceMm));
            ordered.AddRange(selected.Where(e => !ordered.Contains(e)).ToList());
            var position = new Dictionary<long, int>();
            for (int i = 0; i < ordered.Count; i++)
            {
                position[ordered[i].Id] = i;
            }

            IReadOnlyList<VsA6Measure> measures = rule.GroupsElements ? context.Backend.VsA6Measures(all.Select(e => e.Id).ToList()) : new VsA6Measure[0];
            List<string> numeric = rule.Match.Where(m => m != MatchType && m != MatchShape).ToList();
            List<double> tolerances = numeric.Select(m => m == MatchArea ? context.Units.ToInternal(ToolDefaults.SameCodeAreaM2, Quantity.Area)
                : m == MatchVolume ? context.Units.ToInternal(ToolDefaults.SameCodeVolumeM3, Quantity.Volume)
                : context.Units.Mm(rule.ToleranceMm)).ToList();
            IReadOnlyList<Nc4Grid> grids = rule.Format.Uses(CodeFormat.GridToken) ? context.Backend.Nc4ListGrids() : new Nc4Grid[0];

            // Chỉ đọc hình của phần tử đem gom (được chọn, hoặc đang có mã để dùng lại).
            var shapes = new Dictionary<long, PieceShape>();
            if (rule.GroupsElements)
            {
                List<long> pool = all.Where(e => position.ContainsKey(e.Id) || (!rule.ReplaceExisting && CurrentCode(rule, e) != null)).Select(e => e.Id).ToList();
                IReadOnlyList<PieceShape> read = context.Backend.VsA6Shapes(pool);
                for (int i = 0; i < pool.Count; i++)
                {
                    shapes[pool[i]] = read[i];
                }
            }

            double shapeTolerance = context.Units.Mm(Math.Max(rule.ToleranceMm, ToolDefaults.SameCodeShapeFloorMm));
            var items = new List<CodeItem>(all.Count);
            var byId = new Dictionary<long, M1Element>();
            var measureOf = new Dictionary<long, VsA6Measure>();
            for (int i = 0; i < all.Count; i++)
            {
                M1Element e = all[i];
                byId[e.Id] = e;
                string level = e.LevelName ?? string.Empty;
                if (rule.LevelCodes.TryGetValue(level, out string? shortName))
                {
                    level = shortName;
                }

                var key = new List<string>();
                if (rule.GroupsElements)
                {
                    measureOf[e.Id] = measures[i];
                    if (rule.Match.Contains(MatchType))
                    {
                        key.Add(e.TypeId.HasValue ? Id(e.TypeId.Value) : e.Name);
                    }

                    foreach (string name in rule.MatchParameters)
                    {
                        key.Add(e.Parameters.TryGetValue(name, out M1Parameter? p) ? (p.HasValue ? p.Display ?? string.Empty : string.Empty) : "-");
                    }

                    if (rule.Format.Uses(CodeFormat.LevelToken))
                    {
                        key.Add(e.LevelId.HasValue ? Id(e.LevelId.Value) : string.Empty);
                    }
                }

                bool chosenOne = position.ContainsKey(e.Id);
                if (chosenOne && e.LevelName == null && rule.Format.Uses(CodeFormat.LevelToken))
                {
                    throw new ToolException("Element " + Id(e.Id) + " has no level, so {level} cannot be filled. Remove {level} or leave it out. Nothing was changed.");
                }

                if (chosenOne && level.Length == 0 && rule.Format.Uses(CodeFormat.LevelToken))
                {
                    throw new ToolException("level_codes gives an empty code for the level of element " + Id(e.Id) + ". Nothing was changed.");
                }

                string grid = grids.Count == 0 || e.Point == null ? string.Empty : GridName(grids, e.Point.Value);
                if (chosenOne && grid.Length == 0 && rule.Format.Uses(CodeFormat.GridToken))
                {
                    throw new ToolException("{grid} cannot be filled for element " + Id(e.Id) + " (no grids in the model, or the element has no position). "
                        + "Remove {grid}. Nothing was changed.");
                }

                items.Add(new CodeItem
                {
                    Id = e.Id,
                    Order = chosenOne ? position[e.Id] : int.MaxValue,
                    Selected = chosenOne,
                    Existing = CurrentCode(rule, e),
                    Shape = rule.Match.Contains(MatchShape) && shapes.TryGetValue(e.Id, out PieceShape? shape) ? shape : null,
                    ShapeTolerance = shapeTolerance,
                    Key = string.Join("\u001f", key),
                    Values = rule.GroupsElements ? numeric.Select(m => Value(measures[i], m)).ToArray() : new double?[0],
                    Level = level,
                    Grid = grid,
                });
            }

            CodePlan plan = CodeRules.Plan(items, rule.GroupsElements ? tolerances : new List<double>(), rule.GroupsElements, rule.ReplaceExisting, rule.Format);
            string? tooLong = plan.Changes.Select(c => c.Value).FirstOrDefault(c => c.Length > ToolLimits.MaxNumberChars);
            if (tooLong != null)
            {
                throw new ToolException("The new code " + BulkText.Quote(tooLong) + " is longer than " + BulkText.Count(ToolLimits.MaxNumberChars)
                    + " characters. Use a shorter prefix, suffix or level code. Nothing was changed.");
            }

            WriteOutcome<List<string>>? outcome = null;
            if (plan.Changes.Count > 0)
            {
                int overwritten = plan.Changes.Count(c => c.Key.Existing != null);
                string range = BulkText.ForQuestion(plan.Changes[0].Value)
                    + (plan.Changes.Count > 1 ? " … " + BulkText.ForQuestion(plan.Changes[plan.Changes.Count - 1].Value) : string.Empty);
                var intent = new WriteIntent(NumberByRule, plan.Changes.Count, false,
                    "Đánh mã " + BulkText.Count(plan.Changes.Count) + " " + category.Vietnamese + " vào thông số " + BulkText.ForQuestion(rule.Parameter) + ": " + range + "."
                    + (overwritten > 0 ? " Ghi đè " + BulkText.Count(overwritten) + " mã đang có." : string.Empty),
                    null,
                    plan.Changes.Select(c => c.Key.Id).ToList());
                if (overwritten > 0)
                {
                    // Ghi đè mã đang có: luôn hỏi, kể cả dưới ngưỡng số phần tử (bảng, tag đã in theo mã cũ sẽ lệch).
                    intent = intent.RequiringConfirmation(
                        BulkText.Count(overwritten) + " mã đang có sẽ bị thay bằng mã mới; bản vẽ hay bảng đã in theo mã cũ sẽ không còn khớp. "
                        + "Làm xong vẫn hoàn tác được bằng Ctrl+Z.",
                        "AIchatREVIT muốn ghi đè " + BulkText.Count(overwritten) + " mã đang có.",
                        "Bạn có đồng ý ghi đè không?");
                }

                outcome = context.Write(intent, writer => context.Steps(plan.Changes, c => rule.IsMark
                    ? writer.M1SetNumber(c.Key.Id, c.Value)
                    : writer.SetParameter(c.Key.Id, byId[c.Key.Id].Parameters[rule.Parameter].Name, ParameterSetting.ForText(ParameterKind.Text, c.Value))));
            }

            JsonValue groups = JsonValue.NewArray();
            int length = 0;
            int listed = 0;
            foreach (CodeGroup group in plan.Groups.Take(ToolLimits.MaxListedCodes))
            {
                M1Element first = byId[group.Items[0].Id];
                JsonValue entry = JsonValue.NewObject();
                if (group.Code != null)
                {
                    entry.Add("code", group.Code);
                }
                else
                {
                    entry.Add("conflicting_codes", JsonValue.ArrayOf(group.ExistingCodes));
                }

                entry.Add("count", group.Items.Count).Add("type", first.TypeName ?? first.Name);
                if (first.LevelName != null)
                {
                    entry.Add("level", first.LevelName);
                }

                if (measureOf.TryGetValue(first.Id, out VsA6Measure? measure) && measure.Length.HasValue)
                {
                    entry.Add("length_mm", context.MmJson(measure.Length.Value));
                }

                entry.Add("ids", Args.Ids(group.Items.Take(ToolLimits.MaxListedIdsPerCode).Select(i => i.Id)));
                length += entry.ToJson().Length + 1;
                if (length > ToolLimits.MaxResultChars / 2)
                {
                    break;
                }

                groups.Append(entry);
                listed++;
            }

            JsonValue body = JsonValue.NewObject()
                .Add("changed", plan.Changes.Count)
                .Add("elements", selected.Count)
                .Add("codes", plan.Groups.Where(g => g.Code != null).Select(g => g.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count())
                .Add("parameter", rule.Parameter)
                .Add("groups", groups);
            var notes = new List<string>();
            if (listed < plan.Groups.Count)
            {
                notes.Add("Only the first " + BulkText.Count(listed) + " of " + BulkText.Count(plan.Groups.Count) + " groups are listed.");
            }

            if (plan.DuplicateCodes.Count > 0)
            {
                body.Add("duplicate_codes", JsonValue.ArrayOf(plan.DuplicateCodes.Take(ToolLimits.MaxListedCodes)));
                notes.Add("duplicate_codes are on elements that differ. Tell the user; do not change them unless asked.");
            }

            int conflicting = plan.Groups.Count(g => g.Code == null);
            if (conflicting > 0)
            {
                notes.Add(BulkText.Count(conflicting) + " group(s) of identical elements carry different codes; their blanks were left blank. Ask the user which code is right.");
            }

            if (rule.GroupsElements)
            {
                // Không đọc được hình: mỗi cái một mã. Không so hình theo yêu cầu: nêu những cái chung mã mà khác hình.
                List<long> unread = plan.Groups.SelectMany(g => g.Items).Where(i => i.Selected && !shapes[i.Id].Known).Select(i => i.Id).ToList();
                if (rule.Match.Contains(MatchShape) && unread.Count > 0)
                {
                    AddIds(body, "shape_unreadable", unread);
                    notes.Add("The shape of shape_unreadable elements could not be read, so each got its own code. Tell the user to compare them.");
                }

                if (!rule.Match.Contains(MatchShape))
                {
                    // Nêu cả nhóm: người dùng cần biết cái nào đang chung mã với cái nào.
                    List<long> differ = plan.Groups.Where(g => g.Items.Skip(1).Any(i => !shapes[g.Items[0].Id].Matches(shapes[i.Id], shapeTolerance)))
                        .SelectMany(g => g.Items.Select(i => i.Id)).ToList();
                    if (differ.Count > 0)
                    {
                        AddIds(body, "same_code_different_shape", differ);
                        notes.Add("WARNING: among same_code_different_shape, elements share a code but differ in shape, openings or material. Tell the user.");
                    }
                }
            }

            if (plan.SkippedNumbers > 0)
            {
                notes.Add(BulkText.Count(plan.SkippedNumbers) + " number(s) already used by other elements were skipped.");
            }

            if (notes.Count > 0)
            {
                body.Add("note", string.Join(" ", notes));
            }

            return outcome == null ? body.Add("warnings", JsonValue.NewArray()) : DrawTools.Result(NumberByRule, outcome.Warnings, body);
        }

        private static string? CurrentCode(Rule rule, M1Element e) =>
            Text(rule.IsMark ? e.Number : e.Parameters.TryGetValue(rule.Parameter, out M1Parameter? current) && current.HasValue ? current.Text : null);

        private static double? Value(VsA6Measure m, string kind) =>
            kind == MatchLength ? m.Length : kind == MatchHeight ? m.Height : kind == MatchArea ? m.Area : kind == MatchPerimeter ? m.Perimeter : m.Volume;

        private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value!.Trim();

        /// <summary>Trục gần nhất theo mỗi phương: trục đứng (gần song song trục Y) rồi trục ngang, vd "A-2".</summary>
        private static string GridName(IReadOnlyList<Nc4Grid> grids, XY point)
        {
            var parts = new List<string>();
            foreach (bool vertical in new[] { true, false })
            {
                Nc4Grid? nearest = grids
                    .Where(g => (Math.Abs(g.End.Y - g.Start.Y) > Math.Abs(g.End.X - g.Start.X)) == vertical)
                    .OrderBy(g => Distance(g, point)).ThenBy(g => g.Name, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (nearest != null)
                {
                    parts.Add(nearest.Name);
                }
            }

            return string.Join("-", parts);
        }

        private static double Distance(Nc4Grid grid, XY p)
        {
            double dx = grid.End.X - grid.Start.X;
            double dy = grid.End.Y - grid.Start.Y;
            double length = Math.Sqrt((dx * dx) + (dy * dy));
            return length <= 0 ? p.DistanceTo(grid.Start) : Math.Abs((dx * (p.Y - grid.Start.Y)) - (dy * (p.X - grid.Start.X))) / length;
        }

        private static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ check_drawing_codes

        private static ToolSpec CreateCheck()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("schedule_id", Schema.ElementId("Schedule id (list_views kind=schedule)."))
                .Required("view_ids", new ArraySchema("Views with tags; a sheet id means all its views.", Schema.ElementId("Id."), 1, ToolLimits.MaxCheckViews))
                .Optional("parameter", Schema.Name("Code parameter (default Mark)."));

            return new ToolSpec(
                CheckDrawingCodes,
                "Read only: compare codes tagged in views with a schedule (quantity per code, mismatches, missing tags or codes).",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    long scheduleId = args["schedule_id"].AsInt64!.Value;
                    List<long> ids = args["view_ids"].Items.Select(v => v.AsInt64!.Value).Distinct().ToList();
                    string parameter = Args.Str(args, "parameter") ?? "Mark";
                    return context => RunCheck(context, scheduleId, ids, parameter);
                });
        }

        private static JsonValue RunCheck(ToolContext context, long scheduleId, List<long> ids, string parameter)
        {
            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            Nc3ViewInfo? schedule = ViewLookup.WithId(views, scheduleId);
            IReadOnlyList<long>? listed = schedule?.Kind == Nc3ViewKind.Schedule ? context.Backend.VsA6ScheduleElements(scheduleId) : null;
            if (schedule == null || listed == null)
            {
                throw new ToolException("schedule_id: " + Id(scheduleId) + " is not a schedule. Call list_views kind=schedule.");
            }

            var drawing = new List<long>();
            foreach (long id in ids)
            {
                Nc3ViewInfo view = ViewLookup.WithId(views, id)
                    ?? throw new ToolException("view_ids: " + Id(id) + " is not a view. Call list_views.");
                if (view.Kind == Nc3ViewKind.Sheet)
                {
                    drawing.AddRange(views.Where(v => v.Kind != Nc3ViewKind.Schedule && v.OnSheets.Any(s => s.Id == view.Id)).Select(v => v.Id));
                }
                else
                {
                    drawing.Add(view.Id);
                }
            }

            drawing = drawing.Distinct().ToList();
            var tags = new List<VsA6Tag>();
            foreach (long id in drawing)
            {
                tags.AddRange(context.Backend.VsA6TagsInView(id));
            }

            string[] names = string.Equals(parameter, "Mark", StringComparison.OrdinalIgnoreCase) ? new string[0] : new[] { parameter };
            List<long> tagged = tags.Select(t => t.ElementId).Distinct().ToList();
            List<long> wanted = listed.Concat(tagged).Distinct().ToList();
            IReadOnlyList<M1Element?> described = context.Backend.M1DescribeElements(wanted, names);
            var codes = new Dictionary<long, string?>();
            var categories = new HashSet<string>(StringComparer.Ordinal);
            var inSchedule = new HashSet<long>(listed);
            for (int i = 0; i < wanted.Count; i++)
            {
                M1Element? e = described[i];
                codes[wanted[i]] = e == null ? null
                    : Text(names.Length == 0 ? e.Number : e.Parameters.TryGetValue(parameter, out M1Parameter? p) && p.HasValue ? p.Display : null);
                if (e != null && inSchedule.Contains(wanted[i]))
                {
                    categories.Add(e.Category);
                }
            }

            // Tag của nhóm khác (vd tag cửa khi đối chiếu bảng tường) không liên quan tới bảng này.
            var others = new HashSet<long>(wanted.Where((id, i) => !inSchedule.Contains(id) && (described[i] == null || !categories.Contains(described[i]!.Category))));
            List<long> taggedHere = tagged.Where(id => !others.Contains(id)).ToList();

            var table = listed.Where(id => codes[id] != null).GroupBy(id => codes[id]!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            var onDrawing = taggedHere.Where(id => codes[id] != null).GroupBy(id => codes[id]!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            List<string> all = table.Keys.Union(onDrawing.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();

            JsonValue rows = JsonValue.NewArray();
            foreach (string code in all.Take(ToolLimits.MaxListedCodes))
            {
                rows.Append(JsonValue.NewObject()
                    .Add("code", code)
                    .Add("in_schedule", table.TryGetValue(code, out int a) ? a : 0)
                    .Add("tagged", onDrawing.TryGetValue(code, out int b) ? b : 0));
            }

            var drawingOnly = onDrawing.Keys.Where(c => !table.ContainsKey(c)).OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
            var tableOnly = table.Keys.Where(c => !onDrawing.ContainsKey(c)).OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
            List<long> taggedOutside = taggedHere.Where(id => !inSchedule.Contains(id)).ToList();
            List<long> noTag = listed.Where(id => !tagged.Contains(id)).ToList();
            List<long> noCode = listed.Concat(taggedHere).Distinct().Where(id => codes[id] == null).ToList();
            List<long> otherText = tags.Where(t => !others.Contains(t.ElementId) && codes[t.ElementId] != null && t.Text != null
                && !Shows(t.Text, codes[t.ElementId]!)).Select(t => t.Id).ToList();

            JsonValue body = JsonValue.NewObject()
                .Add("schedule", schedule.Name)
                .Add("views", drawing.Count)
                .Add("elements_in_schedule", listed.Count)
                .Add("elements_tagged", taggedHere.Count)
                .Add("codes", rows)
                .Add("on_drawing_not_in_schedule", JsonValue.ArrayOf(drawingOnly.Take(ToolLimits.MaxListedCodes)))
                .Add("in_schedule_not_on_drawing", JsonValue.ArrayOf(tableOnly.Take(ToolLimits.MaxListedCodes)));
            AddIds(body, "tagged_not_in_schedule", taggedOutside);
            AddIds(body, "scheduled_without_tag", noTag);
            AddIds(body, "without_code", noCode);
            AddIds(body, "tags_showing_other_text", otherText);
            bool links = context.Backend.VsA6ScheduleIncludesLinks(scheduleId);
            body.Add("matches", !links && listed.Count > 0
                && drawingOnly.Count == 0 && tableOnly.Count == 0 && taggedOutside.Count == 0 && noTag.Count == 0 && noCode.Count == 0);
            var notes = new List<string>();
            if (listed.Count == 0)
            {
                notes.Add("The schedule lists no element, so nothing could be compared.");
            }

            if (links)
            {
                notes.Add("The schedule also counts elements of linked files, which are not checked here; its quantities can be higher.");
            }

            if (all.Count > ToolLimits.MaxListedCodes)
            {
                notes.Add("Only the first " + BulkText.Count(ToolLimits.MaxListedCodes) + " codes are listed.");
            }

            if (notes.Count > 0)
            {
                body.Add("note", string.Join(" ", notes));
            }

            return body;
        }

        /// <summary>Chữ trên tag là đúng mã, hoặc mã đứng riêng một từ / một dòng (tag phòng hiện cả tên và số).</summary>
        private static bool Shows(string text, string code) => string.Equals(text.Trim(), code, StringComparison.OrdinalIgnoreCase)
            || text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains(code, StringComparer.OrdinalIgnoreCase);

        private static void AddIds(JsonValue body, string key, List<long> ids)
        {
            body.Add(key, Args.Ids(ids.Take(ToolLimits.MaxListedIdsPerCode)));
            if (ids.Count > ToolLimits.MaxListedIdsPerCode)
            {
                body.Add(key + "_count", ids.Count);
            }
        }
    }
}
