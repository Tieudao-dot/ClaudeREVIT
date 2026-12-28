using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: xuất bảng thống kê ra MỘT file Excel <c>.xlsx</c> (<c>export_schedules</c>), mỗi bảng một trang. Thuộc
    /// nhóm <c>m2-export</c> (khai ở <see cref="ExportSheetTools.Group"/>). Ô đọc bằng Revit trên luồng chính, bên trong lệnh xuất (sau
    /// cổng an toàn); file ghi bằng <see cref="XlsxWriter"/> tự viết (Đ3), ô chữ không bao giờ thành công thức. Không dùng
    /// <c>ViewSchedule.Export</c> (ra file chữ <c>.txt</c>).
    /// </summary>
    internal static class ExportScheduleTools
    {
        public const string ExportSchedules = "export_schedules";

        internal static ToolSpec CreateExportSchedules()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("schedules", new ArraySchema("Schedule names or ids (list_views kind=schedule).", new StringSchema(null, 1, ToolLimits.MaxNameLength), 1, ToolLimits.MaxSchedulesPerWorkbook))
                .Optional("all_schedules", new BooleanSchema("Every schedule in the project."))
                .Optional("name", Schema.Name("File name, cleaned by the add-in."));

            return new ToolSpec(
                ExportSchedules,
                "Export schedules to one Excel .xlsx file (one sheet each, at most " + ExportSheetTools.Count(ToolLimits.MaxSchedulesPerWorkbook) + ", "
                + ExportSheetTools.Count(ToolLimits.MaxScheduleRows) + " rows each) in a new folder under Documents\\AIchatREVIT\\Xuat. Cells are the text Revit "
                + "shows; plain numbers stay numbers. The model is not changed.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    Args.ExactlyOne(args, "schedules", "all_schedules");
                    bool all = Args.Bool(args, "all_schedules", false);
                    if (!all && !args["schedules"].HasValue)
                    {
                        throw new ToolException("Invalid arguments: all_schedules must be true, or give schedules. Nothing was exported.");
                    }

                    List<string> wanted = ExportSheetTools.Strings(args, "schedules");
                    string? name = Args.Str(args, "name");
                    return context =>
                    {
                        IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
                        var kinds = new[] { Nc3ViewKind.Schedule };
                        List<M2Item> items = all
                            ? views.Where(v => v.Kind == Nc3ViewKind.Schedule).Select(v => new M2Item(v.Id, v.Name, v.Kind)).ToList()
                            : wanted.Select(w => M2Lookup.View(views, w, "schedules", kinds, "schedule", "Call list_views kind=schedule to see schedule names.")).ToList();
                        items = M2Lookup.Distinct(items);
                        if (items.Count == 0)
                        {
                            throw new ToolException("all_schedules: the project has no schedules. Create one first (create_schedule). Nothing was exported.");
                        }

                        if (items.Count > ToolLimits.MaxSchedulesPerWorkbook)
                        {
                            throw new ToolException("Too many schedules: " + ExportSheetTools.Count(items.Count) + ", but one Excel file takes at most "
                                + ExportSheetTools.Count(ToolLimits.MaxSchedulesPerWorkbook) + ". Export them in several calls by name. Nothing was exported.");
                        }

                        string project = context.Backend.GetModelInfo().Title;
                        ExportFolder folder = context.Exports.Plan(project);
                        M2Files.CheckFolderLength(folder, ".xlsx");
                        WriteIntent intent = WriteIntent.ForExport(ExportSchedules, items.Count, M2Lookup.CountText(items.Count, 0, "bảng thống kê", string.Empty),
                            "Excel", folder.DisplayPath, WriteScope.Export, details: items.Select(i => i.Label).ToList());

                        var clock = new Stopwatch(); // bước test M2: chỉ tính lúc Revit xuất, không tính lúc khách đọc hộp hỏi
                        var files = new List<string>();
                        var failed = new List<string>();
                        var tables = new List<M2ScheduleTable>();
                        var skipped = new List<KeyValuePair<string, string>>();
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            clock.Start();
                            folder.Create();
                            foreach (M2Item item in items)
                            {
                                M2ScheduleTable table = writer.ReadM2Schedule(item.Id, ToolLimits.MaxScheduleRows);
                                if (table.Problem != null)
                                {
                                    skipped.Add(new KeyValuePair<string, string>(item.Label, table.Problem));
                                }
                                else
                                {
                                    tables.Add(table);
                                }
                            }

                            if (tables.Count == 0)
                            {
                                return false;
                            }

                            IReadOnlyList<string> sheetNames = XlsxWriter.SheetNames(tables.Select(t => t.Name));
                            List<XlsxSheet> sheets = tables.Select((t, i) => new XlsxSheet(sheetNames[i], t.Rows, t.HeaderRows)).ToList();
                            string stem = M2Files.Stem(folder, name ?? (tables.Count == 1 ? tables[0].Name : project), ".xlsx");
                            using ExportHold hold = folder.Hold();
                            string path = folder.FilePath(stem, ".xlsx");
                            hold.CheckBeforeWrite();
                            HashSet<string> before = M2Files.Snapshot(folder);
                            writer.WriteM2Workbook(path, sheets);
                            List<string> added = M2Files.NewFiles(folder, before);
                            hold.CheckWritten(added);
                            if (added.Count == 0)
                            {
                                failed.Add(stem + ".xlsx");
                            }

                            files.AddRange(added);
                            return true;
                        });

                        if (files.Count == 0)
                        {
                            string why = skipped.Count > 0 ? " None of the schedules can be read as a table: " + string.Join("; ", skipped.Select(s => "\"" + s.Key + "\": " + s.Value)) : string.Empty;
                            throw new ToolException("No Excel file was written." + why + " The empty export folder is " + folder.DisplayPath + ".");
                        }

                        JsonValue sheetsJson = JsonValue.NewArray();
                        IReadOnlyList<string> written = XlsxWriter.SheetNames(tables.Select(t => t.Name));
                        for (int i = 0; i < tables.Count; i++)
                        {
                            JsonValue sheet = JsonValue.NewObject()
                                .Add("schedule", tables[i].Name)
                                .Add("sheet", written[i])
                                .Add("rows", (long)(tables[i].Rows.Count - tables[i].HeaderRows));
                            if (tables[i].Truncated)
                            {
                                sheet.Add("truncated", "Only the first " + ToolLimits.MaxScheduleRows.ToString(CultureInfo.InvariantCulture) + " of "
                                    + tables[i].BodyRows.ToString(CultureInfo.InvariantCulture) + " rows were written. Tell the user.");
                            }

                            sheetsJson.Append(sheet);
                        }

                        JsonValue skippedJson = JsonValue.NewArray();
                        foreach (KeyValuePair<string, string> s in skipped)
                        {
                            skippedJson.Append(JsonValue.NewObject().Add("item", s.Key).Add("reason", s.Value));
                        }

                        return ExportSheetTools.ExportResult(folder, "Excel", files, failed, outcome.Warnings, clock.Elapsed)
                            .Add("sheets", sheetsJson)
                            .Add("skipped", skippedJson);
                    };
                });
        }
    }
}
