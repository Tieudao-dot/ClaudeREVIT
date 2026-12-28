using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc A8 "xuất bộ bản vẽ": <c>export_shop_set</c> xuất đúng danh sách tờ theo thứ tự đưa vào (PDF gộp hoặc từng tờ, hoặc DWG từng tờ
    /// kèm bảng layer), báo tờ thiếu / thừa / lỗi. Lệnh của gói shop, giữ mọi chốt của lệnh xuất: không nhận đường dẫn, thư mục mới, không ghi
    /// đè, hỏi khi quá số tờ, trần số lệnh xuất mỗi lượt. Bảng layer chỉ đặt trên thiết lập xuất trong bộ nhớ: không sửa file Revit.
    /// </summary>
    internal static class ExportShopSetTools
    {
        public const string ExportShopSet = "export_shop_set";

        private static readonly string[] Versions = { "2007", "2010", "2013", "2018" };

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a8-export",
            new ToolEntry(ExportShopSet, "Xuất bộ bản vẽ", Create));

        private sealed class Item
        {
            public VsA8Sheet Sheet = null!;
            public string Status = "ok";
            public List<string> Files = new List<string>();
        }

        private static StringSchema Short(string? description = null) => new StringSchema(description, 1, ToolLimits.MaxNameLength);

        private static ToolSpec Create()
        {
            ObjectSchema layer = new ObjectSchema()
                .Required("category", Short("wall, floor, grid…"))
                .Required("layer", Short())
                .Optional("cut_layer", Short())
                .Optional("color", new NumberSchema("ACI.", 1, ToolLimits.MaxAciColor, integer: true));
            ObjectSchema schema = new ObjectSchema()
                .Required("format", new StringSchema(null, allowed: new[] { "pdf", "dwg" }))
                .Required("sheets", new ArraySchema("Sheet numbers, in order.", Short(), 1, ToolLimits.MaxExportSheetsPdf))
                .Optional("combine", new BooleanSchema("PDF: one file.", ToolDefaults.PdfCombine))
                .Optional("name", Short("Combined file."))
                .Optional("file_name", Short("Per sheet: {number} {name} {rev} {order}."))
                .Optional("dwg_setup", Short("Saved setup."))
                .Optional("dwg_version", new StringSchema(null, allowed: Versions))
                .Optional("merge_views", new BooleanSchema("false: views as xrefs.", ToolDefaults.DwgMergedViews))
                .Optional("layers", new ArraySchema("From project rules.", layer, 1, ToolLimits.MaxShopLayers));

            return new ToolSpec(
                ExportShopSet,
                "Export exactly the listed sheets, in order, to PDF or DWG in a new folder. Reports revision, file, missing and unlisted sheets. DWG max "
                + ToolLimits.MaxExportSheetsDwg.ToString(CultureInfo.InvariantCulture) + ".",
                schema,
                writes: true,
                destructive: false,
                prepare: Prepare);
        }

        private static Func<ToolContext, JsonValue> Prepare(JsonValue args)
        {
            bool pdf = Args.Str(args, "format") == "pdf";
            string format = pdf ? "PDF" : "DWG";
            if (pdf && (Args.Has(args, "dwg_setup") || Args.Has(args, "dwg_version") || Args.Has(args, "merge_views") || Args.Has(args, "layers")))
            {
                throw new ToolException("Invalid arguments: dwg_setup, dwg_version, merge_views and layers are only for format dwg. Nothing was exported.");
            }

            if (!pdf && Args.Has(args, "combine"))
            {
                throw new ToolException("Invalid arguments: combine is only for format pdf. Nothing was exported.");
            }

            bool combine = pdf && Args.Bool(args, "combine", ToolDefaults.PdfCombine);
            string? name = Args.Str(args, "name");
            if (name != null && !combine)
            {
                throw new ToolException("Invalid arguments: name is the combined PDF's name; use file_name for one file per sheet. Nothing was exported.");
            }

            string pattern = Args.Str(args, "file_name") ?? ToolDefaults.ShopFileName;
            if (combine && Args.Has(args, "file_name"))
            {
                throw new ToolException("Invalid arguments: file_name names one file per sheet; with a combined PDF use name. Nothing was exported.");
            }

            string? problem = ShopSet.PatternProblem(pattern);
            if (problem != null)
            {
                throw new ToolException("Invalid arguments: file_name: " + problem + " Nothing was exported.");
            }

            List<string> wanted = ExportSheetTools.Strings(args, "sheets");
            List<VsA8Layer> layers = pdf ? new List<VsA8Layer>() : Layers(args);
            return context => Run(context, args, pdf, format, combine, name, pattern, wanted, layers);
        }

        private static string PartlyDone(ExportFolder folder, List<Item> printable, int failedAt)
        {
            string written = string.Join(", ", printable.Take(failedAt).Where(i => i.Files.Count > 0)
                .Select(i => i.Sheet.Number + " (" + System.IO.Path.GetFileName(i.Files[0]) + ")"));
            return " The export stopped at sheet " + printable[failedAt].Sheet.Number + ". Already in " + folder.DisplayPath + ": " + written
                + ". Not exported: " + string.Join(", ", printable.Skip(failedAt).Select(i => i.Sheet.Number))
                + " (a partial file of sheet " + printable[failedAt].Sheet.Number + " may be there). Tell the user; export the rest again.";
        }

        /// <summary>Loại có category Revit cụ thể (không phải nhóm "family").</summary>
        private static bool IsMappable(ElementCategoryDef category) =>
            category.RevitCategories.Count > 0 && category.RevitCategories.All(c => c.StartsWith("OST_", StringComparison.Ordinal));

        private static List<VsA8Layer> Layers(JsonValue args)
        {
            var result = new List<VsA8Layer>();
            if (!Args.Has(args, "layers"))
            {
                return result;
            }

            int index = 0;
            foreach (JsonValue item in args["layers"].Items)
            {
                string path = Args.Path("layers", index++);
                string category = Args.Str(item, "category")!;
                ElementCategoryDef? found = ElementCatalog.Default.All.FirstOrDefault(c => IsMappable(c) && (string.Equals(c.Name, category, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(c.Plural, category, StringComparison.OrdinalIgnoreCase)));
                if (found == null)
                {
                    throw new ToolException(path + ": " + ToolErrors.NotFound("category", category, ElementCatalog.Default.All.Where(IsMappable).Select(c => c.Name))
                        + " Nothing was exported.");
                }

                VsA8Layer? clash = result.FirstOrDefault(l => l.RevitCategories.Intersect(found.RevitCategories).Any());
                if (clash != null)
                {
                    throw new ToolException(path + ": \"" + found.Name + "\" and \"" + clash.Category + "\" are the same Revit category; map it once. Nothing was exported.");
                }

                string layerName = Args.Str(item, "layer")!;
                string? cut = Args.Str(item, "cut_layer");
                if (!ShopSet.IsValidLayerName(layerName) || (cut != null && !ShopSet.IsValidLayerName(cut)))
                {
                    throw new ToolException(path + ": a DWG layer name cannot be empty or contain < > / \\ \" : ; ? * | = ` , . Nothing was exported.");
                }

                result.Add(new VsA8Layer(found.Name, found.RevitCategories, layerName, cut, Args.Has(item, "color") ? Args.Int(item, "color", 0) : (int?)null));
            }

            return result;
        }

        private static JsonValue Run(ToolContext context, JsonValue args, bool pdf, string format, bool combine, string? name, string pattern, List<string> wanted,
            List<VsA8Layer> layers)
        {
            VsA8Revisions data = context.Backend.VsA8ReadRevisions();
            ShopSet.Match match = ShopSet.Compare(wanted, data.Sheets.Select(s => s.Number).ToList());
            // Số trong danh sách là tờ giữ chỗ: dự án có nhưng không xuất được, không được báo là "không có".
            var holders = new HashSet<string>(data.Placeholders.Select(n => n.Trim()), StringComparer.OrdinalIgnoreCase);
            List<string> placeholders = match.Missing.Where(holders.Contains).ToList();
            match.Missing.RemoveAll(holders.Contains);
            List<Item> items = match.Found.Select(n => new Item { Sheet = data.Sheets.First(s => s.Number == n) }).ToList();
            if (items.Count == 0)
            {
                if (placeholders.Count > 0)
                {
                    throw new ToolException("No listed sheet can be exported. Placeholder sheets (listed in the project but with no real sheet): "
                        + ToolErrors.ListNames(placeholders) + "." + (match.Missing.Count > 0 ? " Not found: " + ToolErrors.ListNames(match.Missing) + "." : string.Empty)
                        + " Nothing was exported.");
                }

                throw new ToolException("None of the listed sheets exists (" + ToolErrors.ListNames(match.Missing) + "). Call list_views kind=sheet. Nothing was exported.");
            }

            var unprintable = new HashSet<long>(context.Backend.GetM2UnprintableViews(items.Select(i => i.Sheet.Id).ToList()));
            foreach (Item item in items.Where(i => unprintable.Contains(i.Sheet.Id)))
            {
                item.Status = "cannot_print";
            }

            List<Item> printable = items.Where(i => i.Status == "ok").ToList();
            if (printable.Count == 0)
            {
                throw new ToolException("Revit cannot print or export any of these sheets. Nothing was exported.");
            }

            int max = pdf ? ToolLimits.MaxExportSheetsPdf : ToolLimits.MaxExportSheetsDwg;
            if (printable.Count > max)
            {
                throw new ToolException("Too many sheets: " + printable.Count.ToString(CultureInfo.InvariantCulture) + ", but one " + format + " export takes at most "
                    + max.ToString(CultureInfo.InvariantCulture) + ". Export the set in several calls. Nothing was exported.");
            }

            string? setup = Args.Str(args, "dwg_setup");
            if (setup != null)
            {
                IReadOnlyList<string> setups = context.Backend.GetM2DwgSetupNames();
                setup = setups.FirstOrDefault(s => string.Equals(s.Trim(), setup, StringComparison.OrdinalIgnoreCase))
                    ?? throw new ToolException(M2Errors.DwgSetupNotFound(setup, setups));
            }

            var options = new VsA8DwgOptions
            {
                Setup = setup,
                Version = Args.Str(args, "dwg_version"),
                MergeViews = Args.Bool(args, "merge_views", ToolDefaults.DwgMergedViews),
                Layers = layers,
            };
            string project = context.Backend.GetModelInfo().Title;
            string extension = pdf ? ".pdf" : ".dwg";
            ExportFolder folder = context.Exports.Plan(project);
            M2Files.CheckFolderLength(folder, extension);
            List<string> details = printable.Select(i => i.Sheet.Number + " - " + i.Sheet.Name).ToList();
            if (layers.Count > 0)
            {
                details.Insert(0, "Layer: " + string.Join(", ", layers.Select(l => l.Category + " → " + l.Layer)));
            }

            WriteIntent intent = WriteIntent.ForExport(ExportShopSet, printable.Count, "bộ " + printable.Count.ToString(CultureInfo.InvariantCulture) + " tờ", format,
                folder.DisplayPath, WriteScope.Export, details);

            var clock = new Stopwatch();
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
                    string stem = M2Files.Stem(folder, name ?? project, extension);
                    ExportSheetTools.ExportOne(folder, stem, extension, files, failed, string.Join(", ", printable.Select(i => i.Sheet.Number)),
                        fileName => writer.ExportM2Pdf(printable.Select(i => i.Sheet.Id).ToList(), hold.RevitFolder, fileName), hold, incomplete);
                    foreach (Item item in printable)
                    {
                        item.Files.AddRange(files);
                        item.Status = files.Count == 0 ? "failed" : incomplete.Count > 0 ? "check" : "ok";
                    }

                    return true;
                }

                for (int i = 0; i < printable.Count; i++)
                {
                    Item item = printable[i];
                    int order = items.IndexOf(item) + 1;
                    int room = Math.Min(ToolLimits.MaxExportFileNameChars, M2Files.StemRoom(folder, extension));
                    string stem = M2Files.Stem(folder, ShopSet.FileName(pattern, item.Sheet.Number, item.Sheet.Name, item.Sheet.CurrentNumber, order, items.Count, room), extension);
                    int filesBefore = files.Count;
                    int incompleteBefore = incomplete.Count;
                    try
                    {
                        ExportSheetTools.ExportOne(folder, stem, extension, files, failed, item.Sheet.Number, fileName => pdf
                            ? writer.ExportM2Pdf(new[] { item.Sheet.Id }, hold.RevitFolder, fileName)
                            : writer.ExportVsA8Dwg(item.Sheet.Id, hold.RevitFolder, fileName, options), hold, incomplete);
                    }
                    catch (Exception ex) when (files.Count > 0)
                    {
                        // Lỗi giữa chừng: nói đúng tờ nào đã ra file và tờ nào chưa, thay vì chỉ một câu lỗi.
                        throw new ToolException(ex.Message + PartlyDone(folder, printable, i), ex);
                    }

                    // DWG không gộp view: Revit ghi thêm file xref "<tờ>-<view>"; file của tờ là tên ngắn nhất.
                    item.Files.AddRange(files.Skip(filesBefore).OrderBy(f => System.IO.Path.GetFileName(f).Length));
                    item.Status = files.Count == filesBefore ? "failed" : incomplete.Count > incompleteBefore ? "check" : "ok";
                }

                return true;
            });

            if (files.Count == 0)
            {
                throw new ToolException("Revit did not write any " + format + " file. The empty export folder is " + folder.DisplayPath
                    + ". Ask the user to export one sheet by hand to see Revit's message. " + ExportErrors.WhileHeld(string.Empty).Trim());
            }

            JsonValue sheets = JsonValue.NewArray();
            foreach (Item item in items)
            {
                JsonValue json = JsonValue.NewObject()
                    .Add("number", item.Sheet.Number)
                    .Add("name", item.Sheet.Name)
                    .Add("rev", item.Sheet.CurrentNumber)
                    .Add("status", item.Status);
                if (item.Files.Count > 0)
                {
                    json.Add("file", System.IO.Path.GetFileName(item.Files[0]));
                }

                sheets.Append(json);
            }

            JsonValue body = ExportSheetTools.ExportResult(folder, format, files, failed, outcome.Warnings, clock.Elapsed, incomplete)
                .Add("sheets", sheets)
                .Add("missing", JsonValue.ArrayOf(match.Missing))
                .Add("not_in_list", JsonValue.NewObject()
                    .Add("count", match.NotListed.Count)
                    .Add("numbers", JsonValue.ArrayOf(match.NotListed.Take(ToolLimits.MaxNotListedSheets))));
            if (placeholders.Count > 0)
            {
                body.Add("placeholder_sheets", JsonValue.ArrayOf(placeholders));
            }

            if (match.Duplicates.Count > 0)
            {
                body.Add("repeated", JsonValue.ArrayOf(match.Duplicates));
            }

            if (options.NotApplied.Count > 0)
            {
                body.Add("layers_not_applied", JsonValue.ArrayOf(options.NotApplied));
            }

            return body;
        }
    }
}
