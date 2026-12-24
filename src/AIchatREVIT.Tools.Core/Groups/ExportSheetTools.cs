using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2 (09/12/2026): in sheet / view ra PDF hoặc DWG (<c>export_sheets</c>). Nhóm <c>m2-export</c> (đăng ký ở
    /// <see cref="ToolGroups"/>, dưới <c>// m2</c>) gồm ba lệnh xuất: lệnh này, <see cref="ExportIfcTools"/>, <see cref="ExportScheduleTools"/>.
    /// Đường lệnh xuất của M0 (<c>docs/nang-cap-2/cho-cam-m.md</c>, mục 2): chọn thư mục bằng <c>context.Exports.Plan</c>, ý định
    /// <see cref="WriteIntent.ForExport"/> (0 phần tử, không bước Ctrl+Z), tạo thư mục và đặt tên file bên trong <c>context.Write</c>.
    /// Không bao giờ nhận đường dẫn từ Claude: tham số <c>name</c> chỉ là tên gợi ý, add-in làm sạch.
    /// </summary>
    internal static class ExportSheetTools
    {
        public const string ExportSheets = "export_sheets";

        public static readonly IToolGroup Group = new ToolGroup(
            "m2-export",
            new ToolEntry(ExportSheets, "Xuất sheet ra PDF / DWG", CreateExportSheets),
            new ToolEntry(ExportIfcTools.ExportIfc, "Xuất IFC", ExportIfcTools.CreateExportIfc),
            new ToolEntry(ExportScheduleTools.ExportSchedules, "Xuất bảng thống kê ra Excel", ExportScheduleTools.CreateExportSchedules));

        private static ToolSpec CreateExportSheets()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("format", new StringSchema("pdf or dwg.", allowed: new[] { "pdf", "dwg" }))
                .Optional("sheets", new ArraySchema("Sheet numbers (or names).", new StringSchema(null, 1, ToolLimits.MaxNameLength), 1, ToolLimits.MaxExportSheetsPdf))
                .Optional("all_sheets", new BooleanSchema("Every sheet in the project."))
                .Optional("views", new ArraySchema("View names or ids (list_views).", new StringSchema(null, 1, ToolLimits.MaxNameLength), 1, ToolLimits.MaxExportSheetsPdf))
                .Optional("combine", new BooleanSchema("PDF: one file for all (default) or one per item.", ToolDefaults.PdfCombine))
                .Optional("name", Schema.Name("File name, cleaned by the add-in; prefix when one file per item."))
                .Optional("dwg_setup", Schema.Name("Saved DWG export setup name; omit for default."));

            return new ToolSpec(
                ExportSheets,
                "Export sheets and/or views to PDF or DWG (one DWG per item) in a new folder under Documents\\AIchatREVIT\\Xuat; never overwrites; "
                + "the model is not changed. At most " + Count(ToolLimits.MaxExportSheetsPdf) + " items for PDF, " + Count(ToolLimits.MaxExportSheetsDwg)
                + " for DWG; above " + Count(ToolLimits.ConfirmAboveExportItems) + " the user is asked. Unprintable views are skipped. Returns folder and files.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    bool pdf = Args.Str(args, "format") == "pdf";
                    Args.NotBoth(args, "sheets", "all_sheets");
                    bool allSheets = Args.Bool(args, "all_sheets", false);
                    List<string> sheetNames = Strings(args, "sheets");
                    List<string> viewNames = Strings(args, "views");
                    if (!allSheets && sheetNames.Count == 0 && viewNames.Count == 0)
                    {
                        throw new ToolException("Invalid arguments: give sheets, all_sheets: true or views. Call list_views kind=sheet to see sheet numbers. Nothing was exported.");
                    }

                    if (!pdf && Args.Has(args, "combine"))
                    {
                        throw new ToolException("Invalid arguments: combine is only for format pdf (DWG is always one file per sheet). Nothing was exported.");
                    }

                    if (pdf && Args.Has(args, "dwg_setup"))
                    {
                        throw new ToolException("Invalid arguments: dwg_setup is only for format dwg. Nothing was exported.");
                    }

                    bool combine = pdf && Args.Bool(args, "combine", ToolDefaults.PdfCombine);
                    string? name = Args.Str(args, "name");
                    string? setup = Args.Str(args, "dwg_setup");
                    string format = pdf ? "PDF" : "DWG";
                    string extension = pdf ? ".pdf" : ".dwg";
                    int max = pdf ? ToolLimits.MaxExportSheetsPdf : ToolLimits.MaxExportSheetsDwg;
                    return context =>
                    {
                        IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
                        List<M2Item> items = allSheets
                            ? views.Where(v => v.Kind == Nc3ViewKind.Sheet).Select(v => new M2Item(v.Id, M2Lookup.SheetLabel(v), Nc3ViewKind.Sheet)).ToList()
                            : M2Lookup.Sheets(views, sheetNames, "sheets");
                        if (allSheets && items.Count == 0)
                        {
                            throw new ToolException("all_sheets: the project has no sheets. Create sheets first (create_sheets) or export views. Nothing was exported.");
                        }

                        items.AddRange(viewNames.Select(v => M2Lookup.View(views, v, "views", null, "view", "Call list_views to see view names.")));
                        items = M2Lookup.Distinct(items);
                        if (items.Count > max)
                        {
                            throw new ToolException("Too many items: " + Count(items.Count) + " sheets and views, but one " + format + " export takes at most " + Count(max)
                                + ". Export them in several calls (by sheet number; list_views kind=sheet). Nothing was exported.");
                        }

                        var unprintable = new HashSet<long>(context.Backend.GetM2UnprintableViews(items.Select(i => i.Id).ToList()));
                        List<M2Item> skipped = items.Where(i => unprintable.Contains(i.Id)).ToList();
                        items = items.Where(i => !unprintable.Contains(i.Id)).ToList();
                        if (items.Count == 0)
                        {
                            throw new ToolException("Revit cannot print or export any of the given views (" + string.Join(", ", skipped.Select(s => "\"" + s.Label + "\""))
                                + "). Choose sheets or plan / section / 3D views. Nothing was exported.");
                        }

                        string? setupName = null;
                        if (setup != null)
                        {
                            IReadOnlyList<string> setups = context.Backend.GetM2DwgSetupNames();
                            setupName = setups.FirstOrDefault(s => string.Equals(s.Trim(), setup, StringComparison.OrdinalIgnoreCase))
                                ?? throw new ToolException(M2Errors.DwgSetupNotFound(setup, setups));
                        }

                        string project = context.Backend.GetModelInfo().Title;
                        ExportFolder folder = context.Exports.Plan(project);
                        M2Files.CheckFolderLength(folder, extension);
                        int sheetCount = items.Count(i => i.Kind == Nc3ViewKind.Sheet);
                        string what = M2Lookup.CountText(sheetCount, items.Count - sheetCount, "sheet", "view");
                        WriteIntent intent = WriteIntent.ForExport(ExportSheets, items.Count, what, format, folder.DisplayPath, WriteScope.Export,
                            details: items.Select(i => i.Label).ToList());

                        var clock = new Stopwatch(); // bước test M2: chỉ tính lúc Revit xuất, không tính lúc khách đọc hộp hỏi
                        var files = new List<string>();
                        var failed = new List<string>();
                        var incomplete = new List<string>();
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            clock.Start();
                            folder.Create();
                            using ExportHold hold = folder.Hold();
                            if (combine)
                            {
                                string stem = M2Files.Stem(folder, name ?? (items.Count == 1 ? items[0].Label : project), extension);
                                ExportOne(folder, stem, extension, files, failed, string.Join(", ", items.Select(i => i.Label)),
                                    fileName => writer.ExportM2Pdf(items.Select(i => i.Id).ToList(), hold.RevitFolder, fileName), hold, incomplete);
                                return true;
                            }

                            foreach (M2Item item in items)
                            {
                                string stem = M2Files.Stem(folder, name == null ? item.Label : name + " - " + item.Label, extension);
                                ExportOne(folder, stem, extension, files, failed, item.Label, fileName => pdf
                                    ? writer.ExportM2Pdf(new[] { item.Id }, hold.RevitFolder, fileName)
                                    : writer.ExportM2Dwg(item.Id, hold.RevitFolder, fileName, setupName), hold, incomplete);
                            }

                            return true;
                        });

                        if (files.Count == 0)
                        {
                            throw new ToolException("Revit did not write any " + format + " file (" + string.Join(", ", failed.Select(f => "\"" + f + "\"")) + "). The empty export folder is "
                                + folder.DisplayPath + ". Ask the user to export one sheet by hand to see Revit's message. " + ExportErrors.WhileHeld(string.Empty).Trim());
                        }

                        JsonValue skippedJson = JsonValue.NewArray();
                        foreach (M2Item item in skipped)
                        {
                            skippedJson.Append(JsonValue.NewObject().Add("item", item.Label).Add("reason", "Revit cannot print this view."));
                        }

                        return ExportResult(folder, format, files, failed, outcome.Warnings, clock.Elapsed, incomplete).Add("skipped", skippedJson);
                    };
                });
        }

        /// <summary>
        /// Một lần Revit ghi: đặt tên file ngay trước khi ghi (<see cref="ExportFolder.FilePath"/>, kiểm lối tắt trên mọi chặng), chụp
        /// danh sách file trước, gọi Revit, rồi lấy file mới (phải nằm trong thư mục của lần xuất). Revit không ghi gì thì ghi vào
        /// <paramref name="failed"/>.
        /// </summary>
        internal static void ExportOne(ExportFolder folder, string stem, string extension, List<string> files, List<string> failed, string label, Func<string, bool> export,
            ExportHold hold, List<string>? incomplete = null)
        {
            string path = folder.FilePath(stem, extension);
            hold.CheckBeforeWrite();
            HashSet<string> before = M2Files.Snapshot(folder);
            bool complete;
            try
            {
                complete = export(Path.GetFileNameWithoutExtension(path));
            }
            catch (ToolException ex)
            {
                throw new ToolException(ExportErrors.WhileHeld(ex.Message), ex);
            }

            List<string> added = M2Files.NewFiles(folder, before);
            hold.CheckWritten(added);
            if (added.Count == 0)
            {
                failed.Add(label);
            }
            else if (!complete)
            {
                // Bước test M2: Revit trả false (có view xuất lỗi) nhưng vẫn ghi file (StopOnError = false): file có thể thiếu trang.
                // Trước đây lặng lẽ coi là đạt; nay báo Claude để khách kiểm file đó.
                incomplete?.Add(label);
            }

            files.AddRange(added);
        }

        /// <summary>Kết quả chung của lệnh xuất: thư mục rút gọn, file (tên, KB), mục lỗi, cảnh báo, thời gian.</summary>
        internal static JsonValue ExportResult(ExportFolder folder, string format, IReadOnlyList<string> files, IReadOnlyList<string> failed,
            IReadOnlyList<string> warnings, TimeSpan elapsed, IReadOnlyList<string>? incomplete = null)
        {
            JsonValue list = JsonValue.NewArray();
            foreach (string file in files)
            {
                list.Append(M2Files.FileJson(folder, file));
            }

            // Bước gộp GA: cảnh báo Revit theo cùng trần của lệnh ghi (DrawTools.AddWarnings, bước khép K2 của đợt 1).
            JsonValue body = JsonValue.NewObject()
                .Add("folder", folder.DisplayPath)
                .Add("format", format)
                .Add("files", list)
                .Add("failed", JsonValue.ArrayOf(failed));
            if (incomplete != null && incomplete.Count > 0)
            {
                body.Add("incomplete", JsonValue.ArrayOf(incomplete))
                    .Add("incomplete_note", "Revit reported an error for part of these items but still wrote a file; some pages or views may be missing. Tell the user to check them.");
            }

            body.Add("seconds", JsonValue.From(M2Files.Seconds(elapsed)));
            return DrawTools.AddWarnings(body, warnings)
                .Add("note", "Tell the user the folder (ribbon AIchatREVIT > Thu muc xuat opens it). The model was not changed; there is no undo step.");
        }

        internal static List<string> Strings(JsonValue args, string key) =>
            args[key].HasValue ? args[key].Items.Select(v => (v.AsString ?? string.Empty).Trim()).ToList() : new List<string>();

        internal static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
