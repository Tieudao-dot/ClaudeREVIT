using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N3 (09/12/2026): tạo sheet và đặt view lên sheet (<c>create_sheets</c>). Đăng ký ở <see cref="ToolGroups"/>
    /// (<c>// nc3</c>). View xếp thành hàng không chồng nhau trong khung tên (<see cref="Nc3SheetLayout"/>); vị trí viewport đọc /
    /// đặt qua <c>RevitCompat</c> (Revit 2027 bỏ <c>Viewport.ViewportPositioning</c>, xem <c>RevitCompat.Nc3.cs</c>).
    /// </summary>
    internal static class SheetTools
    {
        public const string CreateSheets = "create_sheets";

        public static readonly IToolGroup Group = new ToolGroup(
            "nc3-sheet",
            new ToolEntry(CreateSheets, "Tạo sheet", CreateCreateSheets));

        private static ToolSpec CreateCreateSheets()
        {
            ObjectSchema sheet = new ObjectSchema("One sheet to create.")
                .Required("number", Schema.Name("Sheet number, for example A101. Must not already exist."))
                .Required("name", Schema.Name("Sheet name, for example Level 1 Plan."))
                .Optional("title_block", Schema.Name("Title block (\"Family: Type\" from list_types kind title_block). Omit when the project has exactly one."))
                .Optional("view_ids", new ArraySchema("Ids of views to place on the sheet (from list_views or create_views). Each view can be on one sheet "
                    + "only (legends excepted); schedules and sheets cannot be placed with this tool.", Schema.ElementId("View id."), 1, ToolLimits.MaxViewsPerSheet));
            ObjectSchema schema = new ObjectSchema()
                .Required("sheets", new ArraySchema("Sheets to create.", sheet, 1, ToolLimits.MaxSheets));

            return new ToolSpec(
                CreateSheets,
                "Create sheets with a title block and place existing views on them, all in one undo step. The views are arranged in rows inside "
                + "the title block without overlapping; their size on paper comes from each view's scale. A view already on another sheet, a "
                + "view template, a schedule or an empty view cannot be placed. Returns the sheets and each viewport's centre and size on paper "
                + "in mm.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<SheetItem> items = args["sheets"].Items.Select((item, i) => ParseItem(item, i)).ToList();
                    var numbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (SheetItem item in items)
                    {
                        CheckText(item.Number, item.Path + ".number");
                        CheckText(item.Name, item.Path + ".name");
                        if (!numbers.Add(item.Number))
                        {
                            throw new ToolException("Invalid arguments: " + item.Path + ".number: the sheet number \"" + item.Number + "\" is used twice in this call. Nothing was changed.");
                        }

                        // Một view hai lần trên cùng một sheet: không cho, kể cả chú giải. Hai sheet khác nhau thì kiểm lúc chạy (bước
                        // test N3): chú giải đặt được lên nhiều sheet, view khác thì không, nên phải biết loại view.
                        List<long> twice = item.ViewIds.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                        if (twice.Count > 0)
                        {
                            throw new ToolException("Invalid arguments: " + item.Path + ".view_ids: view " + twice[0] + " is listed twice on the same sheet. Nothing was changed.");
                        }
                    }

                    return context => Create(context, items);
                });
        }

        private static JsonValue Create(ToolContext context, List<SheetItem> items)
        {
            List<Nc3ViewInfo> views = context.Backend.GetNc3Views().ToList();
            Dictionary<long, Nc3ViewInfo> byId = views.GroupBy(v => v.Id).ToDictionary(g => g.Key, g => g.First());
            IReadOnlyList<TypeInfo> titleBlocks = context.Backend.GetTypes(TypeKind.TitleBlock);
            var requests = new List<Nc3SheetRequest>();
            var titleNames = new List<string?>();
            var placed = new Dictionary<long, string>();
            foreach (SheetItem item in items)
            {
                Nc3ViewInfo? taken = views.FirstOrDefault(v => v.Kind == Nc3ViewKind.Sheet && string.Equals(v.SheetNumber, item.Number, StringComparison.OrdinalIgnoreCase));
                if (taken != null)
                {
                    throw new ToolException(item.Path + ".number: sheet " + item.Number + " already exists (\"" + taken.Name + "\"). Choose another number "
                        + "(call list_views kind=sheet to see the numbers in use). Nothing was changed.");
                }

                TypeInfo? titleBlock = ResolveTitleBlock(context, item, titleBlocks);
                foreach (long id in item.ViewIds)
                {
                    CheckPlaceable(item, id, byId);
                    if (placed.TryGetValue(id, out string? first) && byId[id].Kind != Nc3ViewKind.Legend)
                    {
                        throw new ToolException("Invalid arguments: view " + id + " is listed twice (" + first + " and " + item.Path
                            + "); a view can be placed on one sheet only (legends excepted). Nothing was changed.");
                    }

                    placed[id] = item.Path;
                }

                titleNames.Add(titleBlock?.FullName);
                requests.Add(new Nc3SheetRequest
                {
                    Number = item.Number,
                    Name = item.Name,
                    TitleBlockTypeId = titleBlock?.Id,
                    ViewIds = item.ViewIds,
                    Margin = context.Units.Mm(ToolDefaults.SheetMarginMm),
                    Gap = context.Units.Mm(ToolDefaults.SheetViewGapMm),
                    DefaultWidth = context.Units.Mm(ToolDefaults.SheetWidthMm),
                    DefaultHeight = context.Units.Mm(ToolDefaults.SheetHeightMm),
                });
            }

            int viewports = items.Sum(i => i.ViewIds.Count);
            List<long> viewIds = items.SelectMany(i => i.ViewIds).Distinct().ToList();
            var intent = new WriteIntent(CreateSheets, items.Count + viewports, false,
                "Tạo " + ViewTools.Count(items.Count) + " sheet" + (viewports > 0 ? ", đặt " + ViewTools.Count(viewports) + " view lên sheet." : "."),
                details: null, elementIds: viewIds);
            WriteOutcome<List<Nc3CreatedSheet>> outcome = context.Write(intent, writer => context.Steps(requests, r => writer.CreateNc3Sheet(r)));

            JsonValue list = JsonValue.NewArray();
            bool allFit = true;
            for (int i = 0; i < outcome.Value.Count; i++)
            {
                Nc3CreatedSheet created = outcome.Value[i];
                allFit &= created.AllFit;
                JsonValue placedJson = JsonValue.NewArray();
                foreach (Nc3CreatedViewport viewport in created.Viewports)
                {
                    placedJson.Append(JsonValue.NewObject()
                        .Add("viewport_id", viewport.Id)
                        .Add("view_id", viewport.ViewId)
                        .Add("view_name", viewport.ViewName)
                        .Add("center_on_sheet", Args.PointJson(context, viewport.Center))
                        .Add("width_mm", context.MmJson(viewport.Size.X))
                        .Add("height_mm", context.MmJson(viewport.Size.Y)));
                }

                JsonValue item = JsonValue.NewObject()
                    .Add("id", created.Id)
                    .Add("number", created.Number)
                    .Add("name", created.Name)
                    .Add("title_block", created.TitleBlockName ?? titleNames[i])
                    .Add("viewports", placedJson)
                    .Add("views_fit", created.AllFit);
                list.Append(item);
            }

            JsonValue body = JsonValue.NewObject()
                .Add("created", outcome.Value.Count)
                .Add("viewports", viewports)
                .Add("sheets", list);
            if (!allFit)
            {
                body.Add("note", "Some views do not fit inside the title block at their current scale and stick out of the sheet. Tell the user; they can "
                    + "change the view scale, or put fewer views on each sheet.");
            }

            return DrawTools.Result(CreateSheets, outcome.Warnings, body);
        }

        private static TypeInfo? ResolveTitleBlock(ToolContext context, SheetItem item, IReadOnlyList<TypeInfo> titleBlocks)
        {
            if (item.TitleBlock != null)
            {
                return context.FindType(TypeKind.TitleBlock, item.TitleBlock, item.Path + ".title_block", "Use list_types kind=title_block.");
            }

            if (titleBlocks.Count == 0)
            {
                return null; // dự án không có khung tên: sheet trống khung, kết quả ghi rõ
            }

            if (titleBlocks.Count == 1)
            {
                return titleBlocks[0];
            }

            throw new ToolException(item.Path + ".title_block: the project has several title blocks; choose one: "
                + ToolErrors.ListNames(titleBlocks.Select(t => t.FullName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList()) + ". Nothing was changed.");
        }

        private static void CheckPlaceable(SheetItem item, long id, Dictionary<long, Nc3ViewInfo> byId)
        {
            if (!byId.TryGetValue(id, out Nc3ViewInfo? view))
            {
                throw new ToolException(item.Path + ".view_ids: " + id + " is not a view in this project (templates are not placeable). Find view ids with "
                    + "list_views. Nothing was changed.");
            }

            string what = "view " + id + " (\"" + view.Name + "\")";
            if (view.Kind == Nc3ViewKind.Sheet)
            {
                throw new ToolException(item.Path + ".view_ids: " + what + " is a sheet; a sheet cannot be placed on another sheet. Nothing was changed.");
            }

            if (view.Kind == Nc3ViewKind.Schedule)
            {
                throw new ToolException(item.Path + ".view_ids: " + what + " is a schedule. This tool cannot place schedules; ask the user to drag the "
                    + "schedule from the Project Browser onto the sheet. Nothing was changed.");
            }

            if (view.Kind != Nc3ViewKind.Legend && view.OnSheets.Count > 0)
            {
                Nc3SheetRef sheet = view.OnSheets[0];
                throw new ToolException(item.Path + ".view_ids: " + what + " is already on sheet " + sheet.Number + " (\"" + sheet.Name + "\"). A view "
                    + "can be on one sheet only: duplicate the view in Revit (right-click > Duplicate View) or leave it out. Nothing was changed.");
            }
        }

        private static SheetItem ParseItem(JsonValue item, int index) => new SheetItem(
            Args.Path("sheets", index),
            Args.Str(item, "number")!,
            Args.Str(item, "name")!,
            Args.Str(item, "title_block"),
            item["view_ids"].Items.Select(v => v.AsInt64 ?? 0).ToList());

        private static void CheckText(string text, string path)
        {
            string? problem = GridLabels.CheckName(text);
            if (problem != null)
            {
                throw new ToolException("Invalid arguments: " + path + " " + problem + ". Nothing was changed.");
            }
        }

        private sealed class SheetItem
        {
            public SheetItem(string path, string number, string name, string? titleBlock, List<long> viewIds)
            {
                Path = path;
                Number = number;
                Name = name;
                TitleBlock = titleBlock;
                ViewIds = viewIds;
            }

            public string Path { get; }

            public string Number { get; }

            public string Name { get; }

            public string? TitleBlock { get; }

            public List<long> ViewIds { get; }
        }
    }
}
