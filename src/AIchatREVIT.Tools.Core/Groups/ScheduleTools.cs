using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N3 (09/12/2026): lập bảng thống kê (<c>create_schedule</c>). Đăng ký ở <see cref="ToolGroups"/> (<c>// nc3</c>).
    /// Tên cột là tên Revit hiển thị (theo ngôn ngữ của Revit trên máy khách); tên không có thì lỗi liệt kê tên thật để Claude
    /// gọi lại.
    /// </summary>
    internal static class ScheduleTools
    {
        public const string CreateSchedule = "create_schedule";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc3-schedule",
            new ToolEntry(CreateSchedule, "Lập bảng thống kê", CreateCreateSchedule));

        private static ToolSpec CreateCreateSchedule()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("category", Schema.Name("What the schedule lists, plural: walls, doors, windows, rooms, floors, columns (architectural), "
                    + "structural_columns, beams, furniture, pipes, ducts... (a wrong name lists all)."))
                .Required("fields", new ArraySchema("Columns, in order, by the parameter name Revit shows in Schedule Properties (for example Type, Width, "
                    + "Height, Count, Mark, Level). If a name is wrong the error lists the real names.", Schema.Name("Field name."), 1, ToolLimits.MaxScheduleFields))
                .Optional("name", Schema.Name("Schedule name. Must not be used by another schedule. Omit to let Revit name it."))
                .Optional("sort_by", Schema.Name("Sort (and group) by this field; must be one of fields."))
                .Optional("itemize", new BooleanSchema("One row per element. Set false with sort_by to get one row per distinct value, for example Type with "
                    + "Count for a quantity table.", true));

            return new ToolSpec(
                CreateSchedule,
                "Create a schedule (quantity table) of one category with the given fields as columns, in one undo step. It is not placed on a "
                + "sheet and not opened; tell the user its name (Project Browser > Schedules/Quantities). Returns its id, the columns added and "
                + "how many elements it lists.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string categoryName = Args.Str(args, "category")!;
                    List<string> fields = args["fields"].Items.Select(v => (v.AsString ?? string.Empty).Trim()).ToList();
                    List<string> repeated = fields.GroupBy(f => f, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                    if (repeated.Count > 0)
                    {
                        throw new ToolException("Invalid arguments: fields lists the same field more than once: " + string.Join(", ", repeated.Select(f => "\"" + f + "\""))
                            + ". Nothing was changed.");
                    }

                    string? name = Args.Str(args, "name");
                    if (name != null)
                    {
                        string? problem = GridLabels.CheckName(name);
                        if (problem != null)
                        {
                            throw new ToolException("Invalid arguments: name " + problem + ". Nothing was changed.");
                        }
                    }

                    string? sortBy = Args.Str(args, "sort_by");
                    if (sortBy != null && !fields.Any(f => string.Equals(f, sortBy, StringComparison.OrdinalIgnoreCase)))
                    {
                        throw new ToolException("Invalid arguments: sort_by \"" + sortBy + "\" must be one of fields (" + string.Join(", ", fields.Select(f => "\"" + f + "\""))
                            + "). Nothing was changed.");
                    }

                    bool itemize = Args.Bool(args, "itemize", true);
                    return context =>
                    {
                        ElementCategoryDef category = context.Catalog.Parse(categoryName, context.Catalog.Schedulable, plural: true);
                        if (name != null && context.Backend.GetNc3Views().Any(v => v.Kind == Nc3ViewKind.Schedule && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)))
                        {
                            throw new ToolException("name: a schedule named \"" + name + "\" already exists. Choose another name (call list_views kind=schedule "
                                + "to see the names in use). Nothing was changed.");
                        }

                        var request = new Nc3ScheduleRequest { Category = category, Name = name, Fields = fields, SortBy = sortBy, Itemize = itemize };
                        var intent = new WriteIntent(CreateSchedule, 1, false,
                            "Lập bảng thống kê " + category.ScheduleVietnamese + " gồm " + ViewTools.Count(fields.Count) + " cột: " + string.Join(", ", fields) + ".");
                        WriteOutcome<Nc3CreatedSchedule> outcome = context.Write(intent, writer => writer.CreateNc3Schedule(request));
                        Nc3CreatedSchedule created = outcome.Value;
                        JsonValue body = JsonValue.NewObject()
                            .Add("id", created.Id)
                            .Add("name", created.Name)
                            .Add("category", categoryName)
                            .Add("fields", JsonValue.ArrayOf(created.Fields))
                            .Add("itemize", itemize)
                            .Add("element_count", created.ElementCount);
                        if (created.SortBy != null)
                        {
                            body.Add("sort_by", created.SortBy);
                        }

                        if (itemize)
                        {
                            body.Add("rows", created.ElementCount);
                        }

                        body.Add("note", "The schedule is not opened or placed on a sheet. Tell the user its name; it is under Schedules/Quantities in the Project Browser.");
                        return DrawTools.Result(CreateSchedule, outcome.Warnings, body);
                    };
                });
        }
    }
}
