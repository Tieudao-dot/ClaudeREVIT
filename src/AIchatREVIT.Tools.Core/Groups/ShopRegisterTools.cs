using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc B1: <c>shop_sheet_list</c> (danh sách tờ kèm tiêu chí tự kiểm) và <c>shop_register</c> (sổ trình duyệt). Chỉ ghi dữ liệu dự án
    /// (không đổi mô hình), khách xem đủ thẻ rồi mới ghi (<see cref="ToolContext.SaveProjectData{T}"/>). Lịch sử không bao giờ bị xoá im lặng.
    /// </summary>
    internal static class ShopRegisterTools
    {
        public const string SheetList = "shop_sheet_list";
        public const string Register = "shop_register";

        public static readonly IToolGroup Group = new ToolGroup(
            "shop-b1-register",
            new ToolEntry(SheetList, "Danh sách tờ", CreateSheetList),
            new ToolEntry(Register, "Sổ trình duyệt", CreateRegister));

        private static StringSchema Text(int max = ToolLimits.MaxShopTextChars) => new StringSchema(null, 0, max);

        private static StringSchema Number() => new StringSchema(null, 1, ToolLimits.MaxNameLength);

        private static string Clean(string? text) => OneLineText.Flatten(text).Trim();

        internal static IShopBook Book(ToolContext context) => context.ShopBook ?? throw new ToolException(ShopErrors.NoProject);

        // ---------------------------------------------------------------- danh sách tờ

        private static ToolSpec CreateSheetList()
        {
            ObjectSchema row = new ObjectSchema()
                .Required("number", Number())
                .Optional("name", Text())
                .Optional("content", Text())
                .Optional("scale", new NumberSchema("1:N.", 1, ToolLimits.MaxShopScale, integer: true))
                .Optional("title_block", Text())
                .Optional("status", new StringSchema(null, allowed: ShopData.Statuses))
                .Optional("missing", new ArraySchema(null, Text(), 0, ToolLimits.MaxShopMissing))
                .Optional("needs", new ArraySchema(null, new StringSchema(null, allowed: ShopData.Needs), 0, ShopData.Needs.Length));
            ObjectSchema schema = new ObjectSchema()
                .Optional("sheets", new ArraySchema("Only given fields change.", row, 1, ToolLimits.MaxShopRowsPerCall))
                .Optional("remove", new ArraySchema(null, Number(), 1, ToolLimits.MaxShopRowsPerCall))
                .Optional("title_fields", new ArraySchema(null, Number(), 0, ToolLimits.MaxShopTitleFields))
                .Optional("tag_categories", new ArraySchema("As in tag_elements.", Number(), 0, ToolLimits.MaxShopTitleFields));

            return new ToolSpec(
                SheetList,
                "Save the shop sheet list and criteria from project rules (never invent). Read: check_shop_sheets view=list.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    if (!Args.Has(args, "sheets") && !Args.Has(args, "remove") && !Args.Has(args, "title_fields") && !Args.Has(args, "tag_categories"))
                    {
                        throw new ToolException("Invalid arguments: give sheets, remove, title_fields or tag_categories. Nothing was changed.");
                    }

                    return context => RunSheetList(context, args);
                })
            {
                LogArguments = args => JsonValue.NewObject().Add("sheets", args["sheets"].Count).Add("remove", args["remove"].Count),
            };
        }

        private static List<string> Strings(JsonValue args, string key) => args[key].Items.Select(v => Clean(v.AsString)).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        private static JsonValue RunSheetList(ToolContext context, JsonValue args)
        {
            IShopBook book = Book(context);
            ShopData now = book.Read();
            List<JsonValue> rows = args["sheets"].Items.ToList();
            var numbers = rows.Select(r => Clean(Args.Str(r, "number"))).ToList();
            if (numbers.Any(n => n.Length == 0) || numbers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != numbers.Count)
            {
                throw new ToolException("Invalid arguments: sheet numbers must be non-empty and listed once. Nothing was changed.");
            }

            List<string> remove = Strings(args, "remove");
            string? unknown = remove.FirstOrDefault(n => now.Row(n) == null);
            if (unknown != null)
            {
                throw new ToolException("remove: " + unknown + " is not in the sheet list. Nothing was changed.");
            }

            if (remove.Any(r => numbers.Contains(r, StringComparer.OrdinalIgnoreCase)))
            {
                throw new ToolException("Invalid arguments: a sheet is both changed and removed. Nothing was changed.");
            }

            string? nameless = rows.Where(r => now.Row(Clean(Args.Str(r, "number"))) == null && Clean(Args.Str(r, "name")).Length == 0)
                .Select(r => Clean(Args.Str(r, "number"))).FirstOrDefault();
            if (nameless != null)
            {
                throw new ToolException("sheets: " + nameless + " is new and needs a name. Nothing was changed.");
            }

            List<string>? tags = Args.Has(args, "tag_categories") ? Strings(args, "tag_categories") : null;
            if (tags != null)
            {
                // Nhận cả số nhiều (như tag_elements) và số ít; lưu tên loại.
                tags = tags.Select(t => context.Catalog.Taggable.FirstOrDefault(c => c.Name == t)?.Name
                    ?? context.Catalog.Parse(t, context.Catalog.Taggable, plural: true, path: "tag_categories").Name).Distinct().ToList();
            }

            List<string>? fields = Args.Has(args, "title_fields") ? Strings(args, "title_fields") : null;
            int added = numbers.Count(n => now.Row(n) == null);
            if (now.Sheets.Count + added - remove.Count > ToolLimits.MaxShopSheetRows)
            {
                throw new ToolException("The sheet list holds at most " + ShopErrors.Number(ToolLimits.MaxShopSheetRows) + " sheets. Nothing was changed.");
            }

            var lines = new List<string>();
            var summary = new List<string>();
            if (added > 0)
            {
                summary.Add("thêm " + ShopErrors.Number(added) + " tờ");
            }

            if (numbers.Count - added > 0)
            {
                summary.Add("sửa " + ShopErrors.Number(numbers.Count - added) + " tờ");
            }

            if (remove.Count > 0)
            {
                summary.Add("bỏ " + ShopErrors.Number(remove.Count) + " tờ");
            }

            foreach (JsonValue row in rows)
            {
                string number = Clean(Args.Str(row, "number"));
                lines.Add((now.Row(number) == null ? "Thêm " : "Sửa ") + Describe(Merge(now.Row(number), row)));
            }

            lines.AddRange(remove.Select(n => "Bỏ " + Describe(now.Row(n)!)));
            if (fields != null)
            {
                summary.Add("đổi ô khung tên bắt buộc");
                lines.Add("Ô khung tên bắt buộc: " + (fields.Count == 0 ? "(không có)" : string.Join(", ", fields)));
            }

            if (tags != null)
            {
                summary.Add("đổi loại phải có tag");
                lines.Add("Loại phải có tag: " + (tags.Count == 0 ? "(không có)" : string.Join(", ", tags)));
            }

            var intent = WriteIntent.ForProjectData(SheetList, "Danh sách tờ: " + string.Join("; ", summary) + ".", Card(now, lines));
            ShopData saved = context.SaveProjectData(intent, () => book.Update(data =>
            {
                foreach (JsonValue row in rows)
                {
                    string number = Clean(Args.Str(row, "number"));
                    ShopRow? old = data.Row(number);
                    ShopRow merged = Merge(old, row);
                    if (old == null)
                    {
                        data.Sheets.Add(merged);
                    }
                    else
                    {
                        data.Sheets[data.Sheets.IndexOf(old)] = merged;
                    }
                }

                data.Sheets.RemoveAll(r => remove.Contains(r.Number, StringComparer.OrdinalIgnoreCase));
                if (data.Sheets.Count > ToolLimits.MaxShopSheetRows)
                {
                    throw new ToolException("The sheet list is full. Nothing was changed.");
                }

                if (fields != null)
                {
                    data.TitleFields.Clear();
                    data.TitleFields.AddRange(fields);
                }

                if (tags != null)
                {
                    data.TagCategories.Clear();
                    data.TagCategories.AddRange(tags);
                }
            }));

            JsonValue body = JsonValue.NewObject()
                .Add("sheets_in_list", saved.Sheets.Count)
                .Add("added", added)
                .Add("changed", numbers.Count - added)
                .Add("removed", remove.Count);
            return Warn(body, saved);
        }

        /// <summary>Dòng đầu thẻ khi file sổ vừa phải lấy lại: khách biết trước khi bấm Đồng ý.</summary>
        private static IReadOnlyList<string> Card(ShopData now, List<string> lines) =>
            now.Warning == null ? lines : new[] { "CHÚ Ý: file sổ của dự án bị hỏng hoặc mất, đang dựa trên bản đọc được gần nhất (có thể thiếu lần ghi cuối)." }.Concat(lines).ToList();

        internal static JsonValue Warn(JsonValue body, ShopData data) => data.Warning == null ? body : body.Add("warning", data.Warning);

        /// <summary>Tờ sau khi đổi: chỉ trường được đưa mới đổi (không sửa <paramref name="old"/>).</summary>
        private static ShopRow Merge(ShopRow? old, JsonValue row)
        {
            var merged = new ShopRow { Number = old?.Number ?? Clean(Args.Str(row, "number")) };
            merged.Name = Args.Has(row, "name") ? Clean(Args.Str(row, "name")) : old?.Name ?? string.Empty;
            merged.Content = Args.Has(row, "content") ? Clean(Args.Str(row, "content")) : old?.Content ?? string.Empty;
            merged.Scale = Args.Has(row, "scale") ? Args.Int(row, "scale", 0) : old?.Scale ?? 0;
            merged.TitleBlock = Args.Has(row, "title_block") ? Clean(Args.Str(row, "title_block")) : old?.TitleBlock ?? string.Empty;
            merged.Status = Args.Str(row, "status") ?? old?.Status ?? ShopData.NotDrawn;
            merged.Missing.AddRange(Args.Has(row, "missing") ? Strings(row, "missing") : old?.Missing ?? new List<string>());
            merged.Needs.AddRange(Args.Has(row, "needs") ? Strings(row, "needs") : old?.Needs ?? new List<string>());
            return merged;
        }

        internal static string Describe(ShopRow row)
        {
            var parts = new List<string> { row.Number + " - " + row.Name };
            if (row.Content.Length > 0)
            {
                parts.Add(row.Content);
            }

            if (row.Scale > 0)
            {
                parts.Add("1:" + ShopErrors.Number(row.Scale));
            }

            if (row.TitleBlock.Length > 0)
            {
                parts.Add("khung " + row.TitleBlock);
            }

            parts.Add(ShopErrors.Text(row.Status));
            if (row.Missing.Count > 0)
            {
                parts.Add("thiếu: " + string.Join(", ", row.Missing));
            }

            if (row.Needs.Count > 0)
            {
                parts.Add("cần: " + string.Join(", ", row.Needs));
            }

            return string.Join(" · ", parts);
        }

        // ---------------------------------------------------------------- sổ trình duyệt

        private static ToolSpec CreateRegister()
        {
            ObjectSchema submit = new ObjectSchema()
                .Required("sheets", new ArraySchema(null, Number(), 1, ToolLimits.MaxRevisionSheets))
                .Optional("date", Number())
                .Optional("files", new ArraySchema(null, Text(), 1, ToolLimits.MaxShopFiles))
                .Optional("note", Text());
            ObjectSchema reply = new ObjectSchema()
                .Required("id", new NumberSchema(null, 1, ToolLimits.MaxShopSubmissions, integer: true))
                .Required("result", new StringSchema(null, allowed: ShopData.Results))
                .Optional("date", Number());
            ObjectSchema comment = new ObjectSchema()
                .Required("id", Number())
                .Optional("sheet", Text(ToolLimits.MaxNameLength))
                .Optional("page", new NumberSchema("PDF page.", 1, ToolLimits.MaxShopPage, integer: true))
                .Optional("text", Text(ToolLimits.MaxShopCommentChars))
                .Optional("fixed", new BooleanSchema(null))
                .Optional("note", Text());
            ObjectSchema comments = new ObjectSchema()
                .Required("id", new NumberSchema(null, 1, ToolLimits.MaxShopSubmissions, integer: true))
                .Required("items", new ArraySchema("id: GY-… from the PDF.", comment, 1, ToolLimits.MaxShopCommentsPerCall));
            ObjectSchema schema = new ObjectSchema()
                .Optional("submit", submit)
                .Optional("reply", reply)
                .Optional("comments", comments);

            return new ToolSpec(
                Register,
                "Record only what the user says (sent, reply, comments, fixed). Dates yyyy-mm-dd. Read: check_shop_sheets view=register.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    if (new[] { "submit", "reply", "comments" }.Count(k => Args.Has(args, k)) != 1)
                    {
                        throw new ToolException("Invalid arguments: give exactly one of submit, reply, comments. Nothing was changed.");
                    }

                    return context => RunRegister(context, args);
                })
            {
                LogArguments = args => Args.Has(args, "comments")
                    ? JsonValue.NewObject().Add("action", "comments").Add("id", args["comments"]["id"].AsInt64 ?? 0).Add("items", args["comments"]["items"].Count)
                    : Args.Has(args, "reply")
                        ? JsonValue.NewObject().Add("action", "reply").Add("id", args["reply"]["id"].AsInt64 ?? 0)
                            .Add("result", ShopData.Results.Contains(args["reply"]["result"].AsString) ? args["reply"]["result"].AsString! : "?")
                        : JsonValue.NewObject().Add("action", "submit").Add("sheets", args["submit"]["sheets"].Count),
            };
        }

        private static string Date(JsonValue item)
        {
            string? given = Args.Str(item, "date");
            if (given == null)
            {
                return DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            if (!DateTime.TryParseExact(given, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
            {
                throw new ToolException("date must be yyyy-mm-dd. Nothing was changed.");
            }

            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static JsonValue RunRegister(ToolContext context, JsonValue args)
        {
            IShopBook book = Book(context);
            ShopData now = book.Read();
            if (Args.Has(args, "submit"))
            {
                return Submit(context, book, now, args["submit"]);
            }

            JsonValue body = Args.Has(args, "reply") ? args["reply"] : args["comments"];
            int id = (int)body["id"].AsInt64!.Value;
            ShopSubmission submission = now.Submission(id)
                ?? throw new ToolException("id: there is no submission " + ShopErrors.Number(id) + ". Call check_shop_sheets view=register. Nothing was changed.");
            return Args.Has(args, "reply") ? Reply(context, book, now, submission, body) : Comments(context, book, now, submission, body);
        }

        private static JsonValue Submit(ToolContext context, IShopBook book, ShopData now, JsonValue args)
        {
            if (now.Submissions.Count >= ToolLimits.MaxShopSubmissions)
            {
                throw new ToolException("The submission register is full. Nothing was changed.");
            }

            List<string> wanted = Strings(args, "sheets");
            if (wanted.Count == 0)
            {
                throw new ToolException("sheets: give at least one sheet number. Nothing was changed.");
            }

            VsA8Revisions model = context.Backend.VsA8ReadRevisions();
            ShopSet.Match match = ShopSet.Compare(wanted, model.Sheets.Select(s => s.Number).ToList());
            if (match.Missing.Count > 0)
            {
                throw new ToolException("sheets: not in the model: " + ToolErrors.ListNames(match.Missing) + ". Nothing was changed.");
            }

            List<ShopSubmittedSheet> sheets = match.Found.Select(n =>
            {
                VsA8Sheet sheet = model.Sheets.First(s => s.Number == n);
                return new ShopSubmittedSheet(sheet.Number, sheet.CurrentNumber, sheet.RevisionIds.Count);
            }).ToList();
            string date = Date(args);
            string note = Clean(Args.Str(args, "note"));
            // Chỉ giữ tên file (bỏ đường dẫn), rồi nhìn trong thư mục xuất của dự án: không thấy thì ghi rõ, không coi là đã xuất.
            List<string> files = Strings(args, "files").Select(f => f.Substring(f.LastIndexOfAny(new[] { '\\', '/' }) + 1).Trim())
                .Where(f => f.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            string title = files.Count > 0 ? context.Backend.GetModelInfo().Title : string.Empty;
            List<string> notFound = files.Where(f => !context.Exports.HasExportedFile(title, f)).ToList();
            var lines = new List<string> { "Ngày trình: " + date };
            lines.AddRange(sheets.Select(s => "Tờ " + s.Number + (s.Revision.Length > 0 ? " · lần sửa " + s.Revision : " · chưa có lần sửa")));
            lines.AddRange(files.Select(f => "File: " + f + (notFound.Contains(f) ? " (chưa thấy file trong thư mục xuất)" : string.Empty)));
            if (note.Length > 0)
            {
                lines.Add("Ghi chú: " + note);
            }

            var intent = WriteIntent.ForProjectData(Register, "Sổ trình duyệt: ghi một lần trình " + ShopErrors.Number(sheets.Count) + " tờ ngày " + date + ".", Card(now, lines));
            int id = 0;
            ShopData saved = context.SaveProjectData(intent, () => book.Update(data =>
            {
                if (data.Submissions.Count >= ToolLimits.MaxShopSubmissions)
                {
                    throw new ToolException("The submission register is full. Nothing was changed.");
                }

                var submission = new ShopSubmission { Id = data.NextSubmissionId, Date = date, Note = note };
                submission.Sheets.AddRange(sheets);
                submission.Files.AddRange(files);
                submission.FilesNotFound.AddRange(notFound);
                data.Submissions.Add(submission);
                id = submission.Id;
            }));

            JsonValue list = JsonValue.NewArray();
            foreach (ShopSubmittedSheet sheet in sheets)
            {
                list.Append(JsonValue.NewObject().Add("number", sheet.Number).Add("rev", sheet.Revision));
            }

            JsonValue result = JsonValue.NewObject().Add("id", id).Add("date", date).Add("result", ShopData.Pending).Add("sheets", list);
            List<string> outside = sheets.Select(s => s.Number).Where(n => saved.Sheets.Count > 0 && saved.Row(n) == null).ToList();
            if (outside.Count > 0)
            {
                result.Add("not_in_sheet_list", JsonValue.ArrayOf(outside));
            }

            if (notFound.Count > 0)
            {
                result.Add("files_not_found", JsonValue.ArrayOf(notFound));
            }

            return Warn(result, saved);
        }

        private static JsonValue Reply(ToolContext context, IShopBook book, ShopData now, ShopSubmission submission, JsonValue args)
        {
            string result = Args.Str(args, "result")!;
            string date = Date(args);
            var lines = new List<string> { "Lần trình " + ShopErrors.Number(submission.Id) + " (ngày " + submission.Date + ")", "Trả lời ngày " + date + ": " + ShopErrors.Text(result) };
            if (submission.Replies.Count > 0)
            {
                lines.Add("Trả lời trước (vẫn giữ trong sổ): " + submission.ReplyDate + " " + ShopErrors.Text(submission.Result));
            }

            var intent = WriteIntent.ForProjectData(Register,
                "Sổ trình duyệt: ghi kết quả \"" + ShopErrors.Text(result) + "\" cho lần trình " + ShopErrors.Number(submission.Id) + ".", Card(now, lines));
            ShopData saved = context.SaveProjectData(intent, () => book.Update(data =>
                (data.Submission(submission.Id) ?? throw new ToolException("That submission no longer exists. Nothing was changed.")).Replies.Add(new ShopReply(date, result))));
            return Warn(JsonValue.NewObject().Add("id", submission.Id).Add("result", result).Add("date", date), saved);
        }

        private static JsonValue Comments(ToolContext context, IShopBook book, ShopData now, ShopSubmission submission, JsonValue args)
        {
            List<JsonValue> items = args["items"].Items.ToList();
            var ids = items.Select(i => Clean(Args.Str(i, "id"))).ToList();
            if (ids.Any(i => i.Length == 0) || ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Count)
            {
                throw new ToolException("Invalid arguments: comment ids must be non-empty and listed once. Nothing was changed.");
            }

            int added = ids.Count(i => submission.Comment(i) == null);
            if (submission.Comments.Count + added > ToolLimits.MaxShopComments)
            {
                throw new ToolException("A submission holds at most " + ShopErrors.Number(ToolLimits.MaxShopComments) + " comments. Nothing was changed.");
            }

            string? empty = items.Where(i => submission.Comment(Clean(Args.Str(i, "id"))) == null && Clean(Args.Str(i, "text")).Length == 0)
                .Select(i => Clean(Args.Str(i, "id"))).FirstOrDefault();
            if (empty != null)
            {
                throw new ToolException("items: " + empty + " is new and needs its text. Nothing was changed.");
            }

            var lines = new List<string>();
            var changed = new List<string>();
            foreach (JsonValue item in items)
            {
                string id = Clean(Args.Str(item, "id"));
                ShopComment? old = submission.Comment(id);
                ShopComment next = MergeComment(old, item, DateTime.Now);
                if (old != null && (old.Text != next.Text || old.Page != next.Page))
                {
                    changed.Add(id);
                    lines.Add("CHÚ Ý " + id + ": lời hoặc trang khác bản đã ghi (có thể mã đã đổi sang ghi chú khác): \"" + old.Text + "\""
                        + (old.Page > 0 ? " (trang " + ShopErrors.Number(old.Page) + ")" : string.Empty));
                }

                lines.Add((old == null ? "Thêm " : "Đổi ") + id + (next.Page > 0 ? " · trang " + ShopErrors.Number(next.Page) : string.Empty) + (next.Sheet.Length > 0 ? " · tờ " + next.Sheet : string.Empty) + " · "
                    + (next.Fixed ? "đã sửa" : "chưa sửa") + " · " + next.Text + (next.Note.Length > 0 ? " (" + next.Note + ")" : string.Empty));
            }

            var intent = WriteIntent.ForProjectData(Register,
                "Sổ trình duyệt: ghi " + ShopErrors.Number(items.Count) + " góp ý vào lần trình " + ShopErrors.Number(submission.Id) + ".", Card(now, lines));
            ShopData saved = context.SaveProjectData(intent, () => book.Update(data =>
            {
                ShopSubmission target = data.Submission(submission.Id) ?? throw new ToolException("That submission no longer exists. Nothing was changed.");
                foreach (JsonValue item in items)
                {
                    ShopComment? old = target.Comment(Clean(Args.Str(item, "id")));
                    ShopComment next = MergeComment(old, item, DateTime.Now);
                    if (old == null)
                    {
                        target.Comments.Add(next);
                    }
                    else
                    {
                        target.Comments[target.Comments.IndexOf(old)] = next;
                    }
                }

                if (target.Comments.Count > ToolLimits.MaxShopComments)
                {
                    throw new ToolException("The comment list is full. Nothing was changed.");
                }
            }));
            ShopSubmission after = saved.Submission(submission.Id)!;
            JsonValue result = JsonValue.NewObject().Add("id", submission.Id).Add("comments", after.Comments.Count).Add("open", after.Comments.Count(c => !c.Fixed));
            if (changed.Count > 0)
            {
                // Mã GY- của ghi chú giống hệt (không có tên riêng) đổi theo thứ tự: nói khách đối chiếu lại.
                result.Add("words_or_page_changed", JsonValue.ArrayOf(changed));
            }

            return Warn(result, saved);
        }

        /// <summary>Góp ý sau khi đổi: lời cũ và việc đổi trạng thái được ghi vào lịch sử, không mất.</summary>
        private static ShopComment MergeComment(ShopComment? old, JsonValue item, DateTime today)
        {
            string day = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var next = new ShopComment
            {
                Id = old?.Id ?? Clean(Args.Str(item, "id")),
                Sheet = Args.Has(item, "sheet") ? Clean(Args.Str(item, "sheet")) : old?.Sheet ?? string.Empty,
                Page = Args.Int(item, "page", old?.Page ?? 0),
                Text = Args.Has(item, "text") && Clean(Args.Str(item, "text")).Length > 0 ? Clean(Args.Str(item, "text")) : old?.Text ?? string.Empty,
                Fixed = Args.Bool(item, "fixed", old?.Fixed ?? false),
                Note = Args.Has(item, "note") ? Clean(Args.Str(item, "note")) : old?.Note ?? string.Empty,
            };
            if (old != null)
            {
                next.History.AddRange(old.History);
                if (old.Text != next.Text || old.Page != next.Page)
                {
                    next.History.Add(day + " lời cũ" + (old.Page > 0 ? " (trang " + ShopErrors.Number(old.Page) + ")" : string.Empty) + ": " + old.Text);
                }

                if (old.Fixed != next.Fixed)
                {
                    next.History.Add(day + (next.Fixed ? " đã sửa" : " mở lại"));
                }
            }
            else if (next.Fixed)
            {
                next.History.Add(day + " đã sửa");
            }

            return next;
        }
    }
}
