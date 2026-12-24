using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc B1: <c>check_shop_sheets</c>, CHỈ ĐỌC. <c>view=list</c> / <c>register</c> đọc danh sách tờ và sổ; <c>view=check</c> tự kiểm trước
    /// khi trình theo tiêu chí đã lưu (từ quy tắc dự án). Không bao giờ nói "đạt": luôn kèm mục phải kiểm bằng mắt và mục chưa kiểm.
    /// </summary>
    internal static class ShopCheckTools
    {
        public const string CheckShopSheets = "check_shop_sheets";

        public static readonly IToolGroup Group = new ToolGroup("shop-b1-check", new ToolEntry(CheckShopSheets, "Tự kiểm bản vẽ shop", Create));

        /// <summary>Những điều add-in không thể tự kiểm (chữ gửi trợ lý).</summary>
        private static readonly string[] Eyeball =
        {
            "overlapping text, dimensions and tags, line weights, readability when printed",
            "dimensions are complete and correct (only their presence is counted)",
            "elevation marks, level heads and notes say the right thing",
            "the drawing content matches the design and the project rules",
            "title block values are correct (only emptiness is checked)",
            "lines or symbols drawn directly on the sheet",
        };

        private static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema()
                .Optional("view", new StringSchema(null, allowed: new[] { "check", "list", "register" }, defaultValue: "check"))
                .Optional("sheets", new ArraySchema(null, new StringSchema(null, 1, ToolLimits.MaxNameLength), 1, ToolLimits.MaxShopSheetRows));

            return new ToolSpec(
                CheckShopSheets,
                "Check listed shop sheets, or view=list / register. Never say passed: report findings, not_checked, eyeball; run also_run.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    string view = Args.Str(args, "view") ?? "check";
                    var only = new HashSet<string>(args["sheets"].Items.Select(v => (v.AsString ?? string.Empty).Trim()), StringComparer.OrdinalIgnoreCase);
                    return context =>
                    {
                        ShopData data = ShopRegisterTools.Book(context).Read();
                        JsonValue body = view == "list" ? ListView(context, data, only) : view == "register" ? RegisterView(data, only) : Check(context, data, only);
                        return ShopRegisterTools.Warn(body, data);
                    };
                });
        }

        private static bool Wanted(HashSet<string> only, string number) => only.Count == 0 || only.Contains(number);

        private static JsonValue ListView(ToolContext context, ShopData data, HashSet<string> only)
        {
            var model = new HashSet<string>(context.Backend.GetNc3Views().Where(v => v.Kind == Nc3ViewKind.Sheet).Select(v => (v.SheetNumber ?? string.Empty).Trim()),
                StringComparer.OrdinalIgnoreCase);
            JsonValue rows = JsonValue.NewArray();
            var more = new List<string>();
            int size = 0;
            foreach (ShopRow row in data.Sheets.Where(r => Wanted(only, r.Number)))
            {
                JsonValue item = row.ToJson().Add("in_model", model.Contains(row.Number));
                size += item.ToJson().Length;
                if (size > ViewBudget)
                {
                    more.Add(row.Number);
                }
                else
                {
                    rows.Append(item);
                }
            }

            JsonValue body = JsonValue.NewObject().Add("sheets", rows)
                .Add("title_fields", JsonValue.ArrayOf(data.TitleFields))
                .Add("tag_categories", JsonValue.ArrayOf(data.TagCategories));
            if (more.Count > 0)
            {
                body.Add("more_sheets_ask_by_number", JsonValue.ArrayOf(more));
            }

            return body;
        }

        /// <summary>Phần chữ tối đa của danh sách dài trong một lần xem (số kỹ thuật): còn lại nêu số, không làm cả lệnh lỗi vì quá dài.</summary>
        private const int ViewBudget = ToolLimits.MaxResultChars / 2;

        private static string Short(string text) => text.Length <= ToolLimits.MaxShopTextChars ? text : text.Substring(0, ToolLimits.MaxShopTextChars) + "…";

        private static JsonValue RegisterView(ShopData data, HashSet<string> only)
        {
            List<ShopSubmission> all = data.Submissions.Where(s => only.Count == 0 || s.Sheets.Any(x => only.Contains(x.Number))).OrderByDescending(s => s.Id).ToList();
            JsonValue list = JsonValue.NewArray();
            int size = 0;
            foreach (ShopSubmission s in all.Take(ToolLimits.MaxShopListedSubmissions))
            {
                JsonValue sheets = JsonValue.NewArray();
                foreach (ShopSubmittedSheet sheet in s.Sheets)
                {
                    string entry = sheet.Number + (sheet.Revision.Length > 0 ? " rev " + sheet.Revision : string.Empty);
                    size += entry.Length + 3;
                    if (size > ViewBudget)
                    {
                        break;
                    }

                    sheets.Append(JsonValue.From(entry));
                }

                list.Append(JsonValue.NewObject().Add("id", s.Id).Add("date", s.Date).Add("result", s.Result).Add("reply_date", s.ReplyDate)
                    .Add("replies", s.Replies.Count).Add("files", s.Files.Count).Add("sheet_count", s.Sheets.Count).Add("sheets", sheets)
                    .Add("comments", s.Comments.Count).Add("open_comments", s.Comments.Count(c => !c.Fixed)));
            }

            var open = data.Submissions.SelectMany(s => s.Comments.Where(c => !c.Fixed && (only.Count == 0 || only.Contains(c.Sheet)))
                .Select(c => new { s.Id, Comment = c })).ToList();
            JsonValue comments = JsonValue.NewArray();
            size = 0;
            foreach (var item in open.Take(ToolLimits.MaxShopListedComments))
            {
                JsonValue comment = JsonValue.NewObject().Add("submission", item.Id).Add("id", item.Comment.Id).Add("sheet", item.Comment.Sheet).Add("page", item.Comment.Page)
                    .Add("text", item.Comment.Text);
                size += comment.ToJson().Length;
                if (size > ViewBudget)
                {
                    break;
                }

                comments.Append(comment);
            }

            return JsonValue.NewObject().Add("submissions_total", all.Count).Add("submissions", list).Add("open_comments_total", open.Count).Add("open_comments", comments);
        }

        private sealed class Findings
        {
            public readonly JsonValue Items = JsonValue.NewArray();
            public int Total;

            public void Add(string sheet, string problem, string? detail = null)
            {
                Total++;
                if (Items.Count >= ToolLimits.MaxShopFindings)
                {
                    return;
                }

                JsonValue item = JsonValue.NewObject().Add("sheet", sheet).Add("problem", problem);
                if (detail != null)
                {
                    item.Add("detail", Short(detail));
                }

                Items.Append(item);
            }
        }

        private static JsonValue Check(ToolContext context, ShopData data, HashSet<string> only)
        {
            if (data.Sheets.Count == 0)
            {
                throw new ToolException("The sheet list is empty. Propose it from the project rules and save it with shop_sheet_list first.");
            }

            IReadOnlyList<Nc3ViewInfo> views = context.Backend.GetNc3Views();
            Dictionary<string, Nc3ViewInfo> sheets = views.Where(v => v.Kind == Nc3ViewKind.Sheet)
                .GroupBy(v => (v.SheetNumber ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var found = new Findings();
            var notChecked = new List<string>();
            List<ShopRow> rows = data.Sheets.Where(r => Wanted(only, r.Number)).ToList();
            foreach (string asked in only.Where(n => data.Row(n) == null))
            {
                found.Add(asked, "not_in_sheet_list"); // hỏi đích danh tờ không có trong danh sách: chưa kiểm gì cho tờ đó
            }

            // Tờ giữ chỗ có số trong dự án nhưng chưa có tờ thật: chưa vẽ, không kiểm như tờ thường.
            var holders = new HashSet<string>(context.Backend.VsA8ReadRevisions().Placeholders.Select(n => n.Trim()), StringComparer.OrdinalIgnoreCase);
            if (only.Count > 0)
            {
                notChecked.Add("sheet numbering and sheets outside the list: only when checking all sheets");
            }

            ShopSet.Match match = ShopSet.Compare(rows.Select(r => r.Number).ToList(), sheets.Keys.ToList());
            foreach (string missing in match.Missing)
            {
                found.Add(missing, "not_in_model");
            }

            if (only.Count == 0)
            {
                foreach (string extra in match.NotListed)
                {
                    found.Add(extra, "not_in_sheet_list");
                }

                Numbers(found, data.Sheets.Select(r => r.Number).ToList(), sheets.Keys.ToList());
            }

            IReadOnlyList<ElementCategoryDef> kinds = context.Catalog.Taggable.Where(c => data.TagCategories.Contains(c.Name)).ToList();
            var targets = kinds.SelectMany(c => c.Tags).ToList();
            List<string> unknownKinds = data.TagCategories.Where(n => kinds.All(k => k.Name != n)).ToList();
            if (unknownKinds.Count > 0 && rows.Any(r => r.Needs.Contains("tags")))
            {
                notChecked.Add("tags of " + Short(string.Join(", ", unknownKinds)) + ": AIchatREVIT cannot tag or check these categories here");
            }
            var noCriteria = new List<string>();
            var frameUnknown = new List<string>();
            foreach (ShopRow row in rows)
            {
                if (!sheets.TryGetValue(row.Number, out Nc3ViewInfo? sheet))
                {
                    continue;
                }

                string number = row.Number;
                if (holders.Contains(number))
                {
                    found.Add(number, "placeholder_sheet");
                    continue;
                }

                if (!string.Equals(sheet.Name.Trim(), row.Name, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(number, "name_differs", "list \"" + row.Name + "\", model \"" + sheet.Name + "\"");
                }

                if (row.Missing.Count > 0)
                {
                    found.Add(number, "data_still_missing", string.Join(", ", row.Missing));
                }

                List<Nc3ViewInfo> placed = views.Where(v => v.Kind != Nc3ViewKind.Sheet && v.OnSheets.Any(s => s.Id == sheet.Id)).ToList();
                if (placed.Count == 0)
                {
                    found.Add(number, "empty_sheet");
                }

                VsB1SheetFacts facts = context.Backend.VsB1ReadSheet(sheet.Id, data.TitleFields);
                if (facts.TitleBlock == null)
                {
                    frameUnknown.Add(number);
                }
                else if (row.TitleBlock.Length > 0 && !string.Equals(facts.TitleBlock, row.TitleBlock, StringComparison.OrdinalIgnoreCase)
                    && !facts.TitleBlock.EndsWith(": " + row.TitleBlock, StringComparison.OrdinalIgnoreCase)
                    && !facts.TitleBlock.StartsWith(row.TitleBlock + ":", StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(number, "title_block_differs", "list " + row.TitleBlock + ", sheet " + facts.TitleBlock);
                }

                foreach (string field in data.TitleFields)
                {
                    facts.Fields.TryGetValue(field, out string? value);
                    if (value == null)
                    {
                        found.Add(number, "title_field_not_found", field);
                    }
                    else if (value.Trim().Length == 0)
                    {
                        found.Add(number, "title_field_empty", field);
                    }
                }

                foreach (long id in facts.OutsideFrame)
                {
                    found.Add(number, "view_outside_frame", ViewLookup.WithId(views, id)?.Name ?? id.ToString(CultureInfo.InvariantCulture));
                }

                List<Nc3ViewInfo> drawings = placed.Where(v => ShopViews.PlanOrVertical.Contains(v.Kind)).ToList();
                if (row.Scale > 0)
                {
                    foreach (Nc3ViewInfo view in drawings.Where(v => v.Scale.HasValue && v.Scale.Value != row.Scale))
                    {
                        found.Add(number, "scale_differs", view.Name + " is 1:" + ShopErrors.Number(view.Scale!.Value) + ", list 1:" + ShopErrors.Number(row.Scale));
                    }
                }

                if (row.Needs.Count == 0)
                {
                    noCriteria.Add(number);
                    continue;
                }

                IReadOnlyList<VsB1ViewMarks> marks = context.Backend.VsB1ViewMarks(drawings.Select(v => v.Id).ToList());
                for (int i = 0; i < drawings.Count; i++)
                {
                    if (row.Needs.Contains("dimensions") && marks[i].Dimensions == 0)
                    {
                        found.Add(number, "view_without_dimensions", drawings[i].Name);
                    }

                    if (row.Needs.Contains("levels") && marks[i].SpotElevations == 0)
                    {
                        found.Add(number, "view_without_spot_elevations", drawings[i].Name);
                    }

                    if (row.Needs.Contains("notes") && marks[i].TextNotes == 0)
                    {
                        found.Add(number, "view_without_notes", drawings[i].Name);
                    }

                    if (row.Needs.Contains("tags") && targets.Count > 0)
                    {
                        int untagged = context.Backend.Nc4TaggablesInView(drawings[i].Id, targets).Count(t => !t.IsTagged);
                        if (untagged > 0)
                        {
                            found.Add(number, "untagged_elements", ShopErrors.Number(untagged) + " in " + drawings[i].Name);
                        }
                    }
                }

                if (row.Needs.Contains("tags") && targets.Count == 0)
                {
                    notChecked.Add(number + ": tags (no tag_categories saved)");
                }

                if (drawings.Count < placed.Count)
                {
                    notChecked.Add(number + ": schedules, 3D, drafting and legend views on the sheet are not checked for dimensions, notes or tags");
                }
            }

            Revisions(context, data, only, found, notChecked);
            if (noCriteria.Count > 0)
            {
                notChecked.Add("dimensions, levels, notes and tags: no criteria (needs) saved for " + string.Join(", ", noCriteria.Take(ToolLimits.MaxNotListedSheets)));
            }

            if (frameUnknown.Count > 0)
            {
                notChecked.Add("views inside the frame: no title block on " + string.Join(", ", frameUnknown.Take(ToolLimits.MaxNotListedSheets)));
            }

            if (data.TitleFields.Count == 0)
            {
                notChecked.Add("empty title block fields: no title_fields saved");
            }

            return JsonValue.NewObject()
                .Add("checked_sheets", rows.Count(r => sheets.ContainsKey(r.Number) && !holders.Contains(r.Number)))
                .Add("result", found.Total > 0 ? "problems_found" : "nothing_found_in_what_was_checked")
                .Add("findings_total", found.Total)
                .Add("findings", found.Items)
                .Add("not_checked", JsonValue.ArrayOf(notChecked.Take(ToolLimits.MaxShopFindings)))
                .Add("eyeball", JsonValue.ArrayOf(Eyeball))
                .Add("also_run", JsonValue.ArrayOf(new[] { "check_model", "check_3d", "check_drawing_codes" }));
        }

        /// <summary>Góp ý còn mở, góp ý "đã sửa" mà tờ chưa thêm lần sửa, tờ đã đổi lần sửa mà sổ không có góp ý nào.</summary>
        private static void Revisions(ToolContext context, ShopData data, HashSet<string> only, Findings found, List<string> notChecked)
        {
            if (data.Submissions.Count == 0)
            {
                return;
            }

            Dictionary<string, VsA8Sheet> now = context.Backend.VsA8ReadRevisions().Sheets
                .GroupBy(s => s.Number.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            bool Changed(ShopSubmittedSheet then, VsA8Sheet sheet) => sheet.RevisionIds.Count > then.Revisions || sheet.CurrentNumber != then.Revision;

            foreach (ShopSubmission submission in data.Submissions)
            {
                foreach (ShopComment comment in submission.Comments.Where(c => only.Count == 0 || only.Contains(c.Sheet)))
                {
                    if (!comment.Fixed)
                    {
                        found.Add(comment.Sheet, "comment_open", comment.Id + " (submission " + ShopErrors.Number(submission.Id) + ")");
                        continue;
                    }

                    ShopSubmittedSheet? then = submission.Sheets.FirstOrDefault(s => string.Equals(s.Number, comment.Sheet, StringComparison.OrdinalIgnoreCase));
                    if (then == null || !now.TryGetValue(then.Number, out VsA8Sheet? sheet))
                    {
                        notChecked.Add("new revision for fixed comment " + Short(comment.Id) + ": its sheet is not known in submission " + ShopErrors.Number(submission.Id)
                            + " or not in the model");
                    }
                    else if (!Changed(then, sheet))
                    {
                        found.Add(comment.Sheet, "fixed_but_no_new_revision", comment.Id);
                    }
                }
            }

            foreach (var latest in data.Submissions.SelectMany(s => s.Sheets.Select(x => new { s, x }))
                .GroupBy(p => p.x.Number, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(p => p.s.Id).First()))
            {
                if (Wanted(only, latest.x.Number) && now.TryGetValue(latest.x.Number, out VsA8Sheet? sheet) && Changed(latest.x, sheet)
                    && !latest.s.Comments.Any(c => string.Equals(c.Sheet, latest.x.Number, StringComparison.OrdinalIgnoreCase)))
                {
                    found.Add(latest.x.Number, "revised_without_comment", "revision changed since submission " + ShopErrors.Number(latest.s.Id));
                }
            }
        }

        /// <summary>Số tờ gần giống nhau (khác dấu cách, gạch, số 0 đầu) và chỗ nhảy số trong cùng một loạt của danh sách.</summary>
        private static void Numbers(Findings found, IReadOnlyList<string> listed, IReadOnlyList<string> model)
        {
            foreach (IGrouping<string, string> group in listed.Concat(model).Distinct(StringComparer.OrdinalIgnoreCase).GroupBy(Key, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                found.Add(group.First(), "similar_sheet_numbers", string.Join(", ", group));
            }

            foreach (var series in listed.Select(Split).Where(p => p.Value >= 0).GroupBy(p => (p.Prefix, p.Digits)))
            {
                List<int> values = series.Select(p => p.Value).Distinct().OrderBy(v => v).ToList();
                var gaps = new List<string>();
                for (int i = 1; i < values.Count; i++)
                {
                    for (int missing = values[i - 1] + 1; missing < values[i] && values[i] - values[i - 1] <= 5; missing++)
                    {
                        gaps.Add(series.Key.Prefix + missing.ToString(CultureInfo.InvariantCulture).PadLeft(series.Key.Digits, '0'));
                    }
                }

                if (gaps.Count > 0)
                {
                    found.Add(gaps[0], "gap_in_sheet_numbers", string.Join(", ", gaps.Take(10)));
                }
            }
        }

        /// <summary>Khoá so "gần giống": bỏ dấu ngăn cách và số 0 đầu của mỗi nhóm số, nhưng giữ ranh giới giữa HAI nhóm số (1.1 khác 11).</summary>
        private static string Key(string number)
        {
            var key = new StringBuilder();
            bool lastDigit = false;
            for (int i = 0; i < number.Length; i++)
            {
                char c = number[i];
                if (c == ' ' || c == '-' || c == '_' || c == '.' || c == '/')
                {
                    continue;
                }

                if (!char.IsDigit(c))
                {
                    key.Append(char.ToUpperInvariant(c));
                    lastDigit = false;
                    continue;
                }

                int end = i;
                while (end + 1 < number.Length && char.IsDigit(number[end + 1]))
                {
                    end++;
                }

                string digits = number.Substring(i, end - i + 1).TrimStart('0');
                key.Append(lastDigit ? "|" : string.Empty).Append(digits.Length == 0 ? "0" : digits);
                lastDigit = true;
                i = end;
            }

            return key.ToString();
        }

        private static (string Prefix, int Digits, int Value) Split(string number)
        {
            int start = number.Length;
            while (start > 0 && number[start - 1] >= '0' && number[start - 1] <= '9')
            {
                start--;
            }

            string digits = number.Substring(start);
            return digits.Length == 0 || digits.Length > 6
                ? (number, 0, -1)
                : (number.Substring(0, start), digits.Length, int.Parse(digits, CultureInfo.InvariantCulture));
        }
    }
}
