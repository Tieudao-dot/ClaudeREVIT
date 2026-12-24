using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A6: đặt view và bảng thống kê lên tờ (tờ có sẵn hoặc mới), tự xếp không chồng trong vùng vẽ hoặc theo vị trí cho
    /// trước, và ghi ô khung tên (tham số có thật của tờ, khung tên, thông tin dự án). Toạ độ là mm trên giấy tính từ góc dưới trái
    /// khung tên. Không xoá, không dời những gì đã có trên tờ.
    /// </summary>
    internal static class ShopSheetTools
    {
        public const string PlaceOnSheet = "place_on_sheet";

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-a6-sheet",
            new ToolEntry(PlaceOnSheet, "Đặt lên tờ", Create));

        private static ToolSpec Create()
        {
            ObjectSchema item = new ObjectSchema()
                .Required("view_id", Schema.ElementId("View or schedule id."))
                .Optional("at", Schema.Point("Centre, mm from the title block's lower-left; omit: auto."));
            ObjectSchema info = new ObjectSchema()
                .Required("parameter", new StringSchema(null))
                .Required("value", new StringSchema(null, 0, ToolLimits.MaxSheetInfoChars));
            ObjectSchema schema = new ObjectSchema()
                .Required("number", Schema.Name("Existing sheet: added to."))
                .Optional("name", new StringSchema("New sheet only."))
                .Optional("title_block", new StringSchema("\"Family: Type\"."))
                .Optional("items", new ArraySchema(null, item, 1, ToolLimits.MaxSheetItems))
                .Optional("info", new ArraySchema("Title block fields; only values the user or rules give.", info, 1, ToolLimits.MaxSheetInfoItems))
                .Optional("margin_mm", new NumberSchema(null, 0, ToolLimits.MaxSheetMarginMm, defaultValue: ToolDefaults.SheetMarginMm))
                .Optional("reserve_right_mm", new NumberSchema("Title strip.", 0, ToolLimits.MaxSheetMarginMm, defaultValue: 0));

            return new ToolSpec(
                PlaceOnSheet,
                "Put views and schedules on a sheet and fill title block fields. Auto placement never overlaps; fails if it does not fit.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    if (!args["items"].HasValue && !args["info"].HasValue)
                    {
                        throw new ToolException("Invalid arguments: give items, info or both. Nothing was changed.");
                    }

                    string number = Args.Str(args, "number")!;
                    foreach (string? text in new[] { number, Args.Str(args, "name") })
                    {
                        if (text != null && GridLabels.CheckName(text) is string problem)
                        {
                            throw new ToolException("Invalid arguments: number / name " + problem + ". Nothing was changed.");
                        }
                    }

                    List<long> ids = args["items"].Items.Select(i => i["view_id"].AsInt64!.Value).ToList();
                    if (ids.Distinct().Count() != ids.Count)
                    {
                        throw new ToolException("Invalid arguments: items lists the same view twice. Nothing was changed.");
                    }

                    var info = new List<KeyValuePair<string, string>>();
                    foreach (JsonValue entry in args["info"].Items)
                    {
                        string value = entry["value"].AsString ?? string.Empty;
                        if (BulkText.HasControl(value))
                        {
                            throw new ToolException("Invalid arguments: info values must be one line without control or invisible characters. Nothing was changed.");
                        }

                        info.Add(new KeyValuePair<string, string>(Args.Str(entry, "parameter")!, value));
                    }

                    return context => Run(context, args, number, info);
                });
        }

        private static JsonValue Run(ToolContext context, JsonValue args, string number, List<KeyValuePair<string, string>> info)
        {
            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            Nc3ViewInfo? sheet = views.FirstOrDefault(v => v.Kind == Nc3ViewKind.Sheet && string.Equals(v.SheetNumber, number, StringComparison.OrdinalIgnoreCase));
            string? name = Args.Str(args, "name");
            long? titleBlock = null;
            if (sheet == null)
            {
                if (name == null)
                {
                    throw new ToolException("name: sheet " + number + " does not exist yet; give name to create it. Nothing was changed.");
                }

                IReadOnlyList<TypeInfo> blocks = context.Backend.GetTypes(TypeKind.TitleBlock);
                string? wanted = Args.Str(args, "title_block");
                if (wanted != null)
                {
                    titleBlock = context.FindType(TypeKind.TitleBlock, wanted, "title_block", "Use list_types kind=title_block.").Id;
                }
                else if (blocks.Count == 1)
                {
                    titleBlock = blocks[0].Id;
                }
                else if (blocks.Count > 1)
                {
                    throw new ToolException("title_block: the project has several title blocks; choose one: "
                        + ToolErrors.ListNames(blocks.Select(t => t.FullName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList()) + ". Nothing was changed.");
                }
            }
            else if (args["title_block"].HasValue || name != null)
            {
                throw new ToolException("Sheet " + number + " already exists (\"" + sheet.Name + "\"); name and title_block are only for a new sheet. Nothing was changed.");
            }

            var items = new List<VsA6PlaceItem>();
            foreach (JsonValue entry in args["items"].Items)
            {
                long id = entry["view_id"].AsInt64!.Value;
                Nc3ViewInfo view = ViewLookup.WithId(views, id)
                    ?? throw new ToolException("items: " + id.ToString(CultureInfo.InvariantCulture) + " is not a view or schedule. Call list_views. Nothing was changed.");
                string what = "view " + id.ToString(CultureInfo.InvariantCulture) + " (\"" + view.Name + "\")";
                if (view.Kind == Nc3ViewKind.Sheet)
                {
                    throw new ToolException("items: " + what + " is a sheet. Nothing was changed.");
                }

                bool isSchedule = view.Kind == Nc3ViewKind.Schedule;
                if (sheet != null && view.OnSheets.Any(s => s.Id == sheet.Id))
                {
                    throw new ToolException("items: " + what + " is already on sheet " + number + ". Nothing was changed.");
                }

                if (!isSchedule && view.Kind != Nc3ViewKind.Legend && view.OnSheets.Count > 0)
                {
                    throw new ToolException("items: " + what + " is already on sheet " + view.OnSheets[0].Number + "; a view can be on one sheet only. Nothing was changed.");
                }

                XY? at = null;
                if (entry["at"].HasValue)
                {
                    XY mm = Args.PointMm(entry["at"]);
                    at = new XY(context.Units.Mm(mm.X), context.Units.Mm(mm.Y));
                }

                items.Add(new VsA6PlaceItem { ViewId = id, IsSchedule = isSchedule, Center = at });
            }

            var request = new VsA6PlaceRequest
            {
                SheetId = sheet?.Id,
                Number = number,
                Name = name,
                TitleBlockTypeId = titleBlock,
                Items = items,
                Margin = context.Units.Mm(Args.Num(args, "margin_mm", ToolDefaults.SheetMarginMm)),
                ReserveRight = context.Units.Mm(Args.Num(args, "reserve_right_mm", 0)),
                Gap = context.Units.Mm(ToolDefaults.SheetViewGapMm),
                DefaultWidth = context.Units.Mm(ToolDefaults.SheetWidthMm),
                DefaultHeight = context.Units.Mm(ToolDefaults.SheetHeightMm),
                Info = info,
            };
            var summary = new List<string>();
            if (sheet == null)
            {
                summary.Add("tạo tờ");
            }

            if (items.Count > 0)
            {
                summary.Add("đặt " + ViewTools.Count(items.Count) + " view / bảng");
            }

            if (info.Count > 0)
            {
                summary.Add("ghi ô khung tên " + BulkText.ForQuestion(string.Join(", ", info.Select(i => i.Key))));
            }

            var intent = new WriteIntent(PlaceOnSheet, (sheet == null ? 1 : 0) + items.Count + info.Count, false,
                "Tờ " + BulkText.ForQuestion(number) + ": " + string.Join("; ", summary) + ".",
                elementIds: sheet == null ? new long[0] : new[] { sheet.Id });
            WriteOutcome<VsA6Placed> outcome = context.Write(intent, writer => writer.VsA6PlaceOnSheet(request));
            VsA6Placed placed = outcome.Value;

            JsonValue list = JsonValue.NewArray();
            foreach (VsA6PlacedItem p in placed.Items)
            {
                JsonValue entry = JsonValue.NewObject()
                    .Add("view_id", p.ViewId)
                    .Add("instance_id", p.Id)
                    .Add("center_mm", Args.PointJson(context, p.Center))
                    .Add("width_mm", context.MmJson(p.Size.X))
                    .Add("height_mm", context.MmJson(p.Size.Y));
                if (p.Overlaps)
                {
                    entry.Add("overlaps_or_outside", true);
                }

                list.Append(entry);
            }

            JsonValue written = JsonValue.NewArray();
            foreach (KeyValuePair<string, string> w in placed.Info)
            {
                written.Append(JsonValue.NewObject().Add("parameter", w.Key).Add("on", w.Value));
            }

            JsonValue body = JsonValue.NewObject()
                .Add("sheet_id", placed.SheetId)
                .Add("number", placed.Number)
                .Add("name", placed.Name)
                .Add("created", placed.Created)
                .Add("placed", list)
                .Add("info", written);
            if (placed.Info.Any(w => w.Value == "project_info"))
            {
                body.Add("note", "Values written on project_info show on every sheet.");
            }

            return DrawTools.Result(PlaceOnSheet, outcome.Warnings, body);
        }
    }
}
