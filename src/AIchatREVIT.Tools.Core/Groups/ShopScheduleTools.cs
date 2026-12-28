using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A6: bảng khối lượng linh hoạt (<c>create_takeoff_schedule</c>): tiêu đề cột, đơn vị, số lẻ, tổng, nhóm, lọc theo tầng
    /// hay tham số, bảng bóc vật liệu. <c>create_schedule</c> của lõi giữ nguyên.
    /// </summary>
    internal static class ShopScheduleTools
    {
        public const string CreateTakeoffSchedule = "create_takeoff_schedule";

        private static readonly string[] UnitNames = { "mm", "m", "m2", "m3" };

        private static readonly string[] Ops = { "equals", "not_equals", "contains", "begins_with", "greater", "less" };

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a6-schedule",
            new ToolEntry(CreateTakeoffSchedule, "Lập bảng khối lượng", Create));

        private static ToolSpec Create()
        {
            ObjectSchema column = new ObjectSchema()
                .Required("field", Schema.Name("Name as Revit shows it (Mark, Type, Count, Area...)."))
                .Optional("heading", new StringSchema(null))
                .Optional("total", new BooleanSchema("Sum this numeric column.", false))
                .Optional("unit", new StringSchema(null, allowed: UnitNames))
                .Optional("decimals", new NumberSchema(null, 0, ToolLimits.MaxScheduleDecimals, integer: true));
            ObjectSchema filter = new ObjectSchema("One of text, length_mm, level.")
                .Required("field", new StringSchema(null))
                .Optional("op", new StringSchema(null, allowed: Ops, defaultValue: "equals"))
                .Optional("text", new StringSchema(null, 0, ToolLimits.MaxNameLength))
                .Optional("length_mm", new NumberSchema(null, -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm))
                .Optional("level", new StringSchema(null));
            ObjectSchema schema = new ObjectSchema()
                .Required("category", Schema.Name("Plural, as in create_schedule."))
                .Required("columns", new ArraySchema("In order.", column, 1, ToolLimits.MaxScheduleFields))
                .Optional("name", new StringSchema(null))
                .Optional("group_by", new ArraySchema("Column fields.", new StringSchema(null), 1, ToolLimits.MaxScheduleFilters))
                .Optional("subtotals", new BooleanSchema(null, false))
                .Optional("itemize", new BooleanSchema("false with group_by: one row per group.", true))
                .Optional("grand_total", new BooleanSchema(null, false))
                .Optional("filters", new ArraySchema(null, filter, 1, ToolLimits.MaxScheduleFilters))
                .Optional("material_takeoff", new BooleanSchema("Quantities per material.", false));

            return new ToolSpec(
                CreateTakeoffSchedule,
                "Quantity schedule with headings, units, totals, grouping, filters. Per mark: columns Mark, Count; group_by Mark; itemize false.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<JsonValue> columns = args["columns"].Items.ToList();
                    List<string> fields = columns.Select(c => Args.Str(c, "field")!).ToList();
                    List<string> repeated = fields.GroupBy(f => f, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                    if (repeated.Count > 0)
                    {
                        throw new ToolException("Invalid arguments: columns lists the same field twice: " + string.Join(", ", repeated) + ". Nothing was changed.");
                    }

                    List<string> groupBy = args["group_by"].Items.Select(v => (v.AsString ?? string.Empty).Trim()).ToList();
                    string? stray = groupBy.FirstOrDefault(g => !fields.Any(f => string.Equals(f, g, StringComparison.OrdinalIgnoreCase)));
                    if (stray != null)
                    {
                        throw new ToolException("Invalid arguments: group_by \"" + stray + "\" must be one of the column fields. Nothing was changed.");
                    }

                    foreach (JsonValue f in args["filters"].Items)
                    {
                        if (new[] { "text", "length_mm", "level" }.Count(k => f[k].HasValue) != 1)
                        {
                            throw new ToolException("Invalid arguments: each filter needs exactly one of text, length_mm or level. Nothing was changed.");
                        }
                    }

                    string? name = Args.Str(args, "name");
                    if (name != null && GridLabels.CheckName(name) is string problem)
                    {
                        throw new ToolException("Invalid arguments: name " + problem + ". Nothing was changed.");
                    }

                    return context => Run(context, args, columns, groupBy, name);
                });
        }

        private static JsonValue Run(ToolContext context, JsonValue args, List<JsonValue> columns, List<string> groupBy, string? name)
        {
            ElementCategoryDef category = context.Catalog.Parse(Args.Str(args, "category")!, context.Catalog.Schedulable, plural: true);
            if (name != null && context.Backend.GetNc3Views().Any(v => v.Kind == Nc3ViewKind.Schedule && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ToolException("name: a schedule named \"" + name + "\" already exists. Choose another name. Nothing was changed.");
            }

            var request = new VsA6ScheduleRequest
            {
                Category = category,
                Name = name,
                Material = Args.Bool(args, "material_takeoff", false),
                Columns = columns.Select(c => new VsA6Column
                {
                    Name = Args.Str(c, "field")!,
                    Heading = Args.Str(c, "heading"),
                    Total = Args.Bool(c, "total", false),
                    Unit = Args.Str(c, "unit"),
                    Decimals = c["decimals"].HasValue ? (int?)c["decimals"].AsInt64 : null,
                }).ToList(),
                GroupBy = groupBy,
                Subtotals = Args.Bool(args, "subtotals", false),
                Itemize = Args.Bool(args, "itemize", true),
                GrandTotal = Args.Bool(args, "grand_total", false),
                Filters = args["filters"].Items.Select(f => new VsA6Filter
                {
                    Field = Args.Str(f, "field")!,
                    Op = Args.Str(f, "op") ?? "equals",
                    Text = f["text"].AsString,
                    Length = f["length_mm"].HasValue ? context.Units.Mm(f["length_mm"].AsDouble!.Value) : (double?)null,
                    LevelId = f["level"].HasValue ? context.FindLevel(Args.Str(f, "level")!, "filters.level").Id : (long?)null,
                }).ToList(),
            };
            var intent = new WriteIntent(CreateTakeoffSchedule, 1, false,
                "Lập bảng " + (request.Material ? "bóc vật liệu " : "khối lượng ") + category.ScheduleVietnamese + " gồm " + ViewTools.Count(columns.Count) + " cột.");
            WriteOutcome<VsA6CreatedSchedule> outcome = context.Write(intent, writer => writer.VsA6CreateSchedule(request));
            VsA6CreatedSchedule created = outcome.Value;
            return DrawTools.Result(CreateTakeoffSchedule, outcome.Warnings, JsonValue.NewObject()
                .Add("id", created.Id)
                .Add("name", created.Name)
                .Add("fields", JsonValue.ArrayOf(created.Fields))
                .Add("element_count", created.ElementCount));
        }
    }
}
