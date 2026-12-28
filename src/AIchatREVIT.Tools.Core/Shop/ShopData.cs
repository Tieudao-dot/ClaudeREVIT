using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc B1: dữ liệu shop của MỘT dự án (danh sách tờ, tiêu chí tự kiểm, sổ trình duyệt). Phần thuần: mô hình và đọc / ghi JSON;
    /// file do <c>ShopStore</c> (Chat.Core) giữ. Đổi hay thêm trường thì TĂNG <see cref="Version"/>: bản add-in cũ gặp bản mới hơn thì không đụng.
    /// </summary>
    public sealed class ShopData
    {
        public const int Version = 1;

        public const string NotDrawn = "not_drawn";
        public const string Drawing = "drawing";
        public const string Done = "done";

        public const string Pending = "pending";
        public const string Approved = "approved";
        public const string ApprovedWithComments = "approved_with_comments";
        public const string Returned = "returned";

        public static readonly string[] Statuses = { NotDrawn, Drawing, Done };

        public static readonly string[] Results = { Approved, ApprovedWithComments, Returned };

        /// <summary>Việc tự kiểm một tờ có thể đòi: kích thước, cao độ, ghi chú, tag.</summary>
        public static readonly string[] Needs = { "dimensions", "levels", "notes", "tags" };

        public List<ShopRow> Sheets { get; } = new List<ShopRow>();

        /// <summary>Tên ô khung tên mà quy tắc dự án bắt buộc điền.</summary>
        public List<string> TitleFields { get; } = new List<string>();

        /// <summary>Loại phần tử quy tắc dự án bắt buộc có tag (tên ở danh mục loại phần tử).</summary>
        public List<string> TagCategories { get; } = new List<string>();

        public List<ShopSubmission> Submissions { get; } = new List<ShopSubmission>();

        /// <summary>Không lưu: điều cần báo cho khách (vd vừa lấy lại bản trước vì file hỏng).</summary>
        public string? Warning { get; set; }

        public ShopRow? Row(string number) => Sheets.FirstOrDefault(r => string.Equals(r.Number, number.Trim(), StringComparison.OrdinalIgnoreCase));

        public ShopSubmission? Submission(long id) => Submissions.FirstOrDefault(s => s.Id == id);

        public int NextSubmissionId => Submissions.Count == 0 ? 1 : Submissions.Max(s => s.Id) + 1;

        // ---------------------------------------------------------------- JSON

        public string ToJson()
        {
            JsonValue sheets = JsonValue.NewArray();
            foreach (ShopRow row in Sheets)
            {
                sheets.Append(row.ToJson());
            }

            JsonValue submissions = JsonValue.NewArray();
            foreach (ShopSubmission submission in Submissions)
            {
                submissions.Append(submission.ToJson());
            }

            return JsonValue.NewObject()
                .Add("version", Version)
                .Add("sheets", sheets)
                .Add("title_fields", JsonValue.ArrayOf(TitleFields))
                .Add("tag_categories", JsonValue.ArrayOf(TagCategories))
                .Add("submissions", submissions)
                .ToJson();
        }

        /// <summary>Đọc chặt (một mục sai là cả file hỏng, để lần ghi sau không lặng lẽ làm mất). null = hỏng.</summary>
        public static ShopData? Parse(string text, int maxLength)
        {
            if (!JsonParser.TryParse(text, maxLength, out JsonValue root) || root["version"].AsInt64 != Version
                || root["sheets"].Kind != JsonKind.Array || root["submissions"].Kind != JsonKind.Array
                || !Strings(root["title_fields"], out List<string> fields) || !Strings(root["tag_categories"], out List<string> tags))
            {
                return null;
            }

            var data = new ShopData();
            data.TitleFields.AddRange(fields);
            data.TagCategories.AddRange(tags);
            foreach (JsonValue item in root["sheets"].Items)
            {
                ShopRow? row = ShopRow.Parse(item);
                if (row == null || data.Row(row.Number) != null)
                {
                    return null;
                }

                data.Sheets.Add(row);
            }

            foreach (JsonValue item in root["submissions"].Items)
            {
                ShopSubmission? submission = ShopSubmission.Parse(item);
                if (submission == null || data.Submission(submission.Id) != null)
                {
                    return null;
                }

                data.Submissions.Add(submission);
            }

            return data;
        }

        internal static bool Strings(JsonValue value, out List<string> list)
        {
            list = new List<string>();
            if (value.Kind != JsonKind.Array)
            {
                return false;
            }

            foreach (JsonValue item in value.Items)
            {
                if (item.AsString is string text)
                {
                    list.Add(text);
                }
                else
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Một tờ trong danh sách tờ.</summary>
    public sealed class ShopRow
    {
        public string Number { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Content { get; set; } = string.Empty;

        /// <summary>Mẫu số tỷ lệ (100 = 1:100); 0 = chưa đặt.</summary>
        public int Scale { get; set; }

        public string TitleBlock { get; set; } = string.Empty;

        public string Status { get; set; } = ShopData.NotDrawn;

        public List<string> Missing { get; } = new List<string>();

        public List<string> Needs { get; } = new List<string>();

        public JsonValue ToJson() => JsonValue.NewObject()
            .Add("number", Number)
            .Add("name", Name)
            .Add("content", Content)
            .Add("scale", Scale)
            .Add("title_block", TitleBlock)
            .Add("status", Status)
            .Add("missing", JsonValue.ArrayOf(Missing))
            .Add("needs", JsonValue.ArrayOf(Needs));

        internal static ShopRow? Parse(JsonValue item)
        {
            string? number = item["number"].AsString;
            string? status = item["status"].AsString;
            if (string.IsNullOrWhiteSpace(number) || item["name"].AsString == null || item["content"].AsString == null || item["title_block"].AsString == null
                || item["scale"].AsInt64 == null || status == null || !ShopData.Statuses.Contains(status)
                || !ShopData.Strings(item["missing"], out List<string> missing) || !ShopData.Strings(item["needs"], out List<string> needs))
            {
                return null;
            }

            var row = new ShopRow
            {
                Number = number!,
                Name = item["name"].AsString!,
                Content = item["content"].AsString!,
                TitleBlock = item["title_block"].AsString!,
                Scale = (int)item["scale"].AsInt64!.Value,
                Status = status,
            };
            row.Missing.AddRange(missing);
            row.Needs.AddRange(needs);
            return row;
        }
    }

    /// <summary>Một tờ đã trình: số tờ, số lần sửa hiện trên tờ lúc trình và số lần sửa tờ đang mang.</summary>
    public sealed class ShopSubmittedSheet
    {
        public ShopSubmittedSheet(string number, string revision, int revisions)
        {
            Number = number;
            Revision = revision;
            Revisions = revisions;
        }

        public string Number { get; }

        public string Revision { get; }

        public int Revisions { get; }
    }

    /// <summary>Một lần tư vấn trả lời. Trả lời mới không xoá trả lời cũ.</summary>
    public sealed class ShopReply
    {
        public ShopReply(string date, string result)
        {
            Date = date;
            Result = result;
        }

        public string Date { get; }

        public string Result { get; }
    }

    public sealed class ShopComment
    {
        public string Id { get; set; } = string.Empty;

        public string Sheet { get; set; } = string.Empty;

        /// <summary>Trang PDF của góp ý (0 = không rõ). Lưu cùng lời để đối chiếu, vì mã có thể đổi khi ghi chú giống hệt nhau bị xoá bớt.</summary>
        public int Page { get; set; }

        public string Text { get; set; } = string.Empty;

        public bool Fixed { get; set; }

        public string Note { get; set; } = string.Empty;

        /// <summary>Các lần đổi: "ngày: đã sửa / mở lại / lời cũ". Không xoá.</summary>
        public List<string> History { get; } = new List<string>();
    }

    /// <summary>Một lần trình trong sổ. Không bao giờ bị xoá.</summary>
    public sealed class ShopSubmission
    {
        public int Id { get; set; }

        public string Date { get; set; } = string.Empty;

        public string Note { get; set; } = string.Empty;

        public List<string> Files { get; } = new List<string>();

        /// <summary>File trong <see cref="Files"/> mà lúc ghi add-in không thấy trong thư mục xuất.</summary>
        public List<string> FilesNotFound { get; } = new List<string>();

        public List<ShopSubmittedSheet> Sheets { get; } = new List<ShopSubmittedSheet>();

        public List<ShopReply> Replies { get; } = new List<ShopReply>();

        public List<ShopComment> Comments { get; } = new List<ShopComment>();

        /// <summary>Kết quả mới nhất, <see cref="ShopData.Pending"/> khi chưa ai trả lời.</summary>
        public string Result => Replies.Count == 0 ? ShopData.Pending : Replies[Replies.Count - 1].Result;

        public string ReplyDate => Replies.Count == 0 ? string.Empty : Replies[Replies.Count - 1].Date;

        public ShopComment? Comment(string id) => Comments.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));

        public JsonValue ToJson()
        {
            JsonValue sheets = JsonValue.NewArray();
            foreach (ShopSubmittedSheet sheet in Sheets)
            {
                sheets.Append(JsonValue.NewObject().Add("number", sheet.Number).Add("rev", sheet.Revision).Add("revisions", sheet.Revisions));
            }

            JsonValue replies = JsonValue.NewArray();
            foreach (ShopReply reply in Replies)
            {
                replies.Append(JsonValue.NewObject().Add("date", reply.Date).Add("result", reply.Result));
            }

            JsonValue comments = JsonValue.NewArray();
            foreach (ShopComment comment in Comments)
            {
                comments.Append(JsonValue.NewObject().Add("id", comment.Id).Add("sheet", comment.Sheet).Add("page", comment.Page).Add("text", comment.Text).Add("fixed", comment.Fixed)
                    .Add("note", comment.Note).Add("history", JsonValue.ArrayOf(comment.History)));
            }

            return JsonValue.NewObject().Add("id", Id).Add("date", Date).Add("note", Note).Add("files", JsonValue.ArrayOf(Files))
                .Add("files_not_found", JsonValue.ArrayOf(FilesNotFound)).Add("sheets", sheets)
                .Add("replies", replies).Add("comments", comments);
        }

        internal static ShopSubmission? Parse(JsonValue item)
        {
            long? id = item["id"].AsInt64;
            string? date = item["date"].AsString;
            string? note = item["note"].AsString;
            if (id == null || id < 1 || id > int.MaxValue || date == null || note == null || !ShopData.Strings(item["files"], out List<string> files)
                || item["sheets"].Kind != JsonKind.Array || item["replies"].Kind != JsonKind.Array || item["comments"].Kind != JsonKind.Array)
            {
                return null;
            }

            var submission = new ShopSubmission { Id = (int)id.Value, Date = date, Note = note };
            submission.Files.AddRange(files);
            if (!item["files_not_found"].IsMissing)
            {
                if (!ShopData.Strings(item["files_not_found"], out List<string> notFound))
                {
                    return null;
                }

                submission.FilesNotFound.AddRange(notFound);
            }
            foreach (JsonValue sheet in item["sheets"].Items)
            {
                if (sheet["number"].AsString == null || sheet["rev"].AsString == null || sheet["revisions"].AsInt64 == null)
                {
                    return null;
                }

                submission.Sheets.Add(new ShopSubmittedSheet(sheet["number"].AsString!, sheet["rev"].AsString!, (int)sheet["revisions"].AsInt64!.Value));
            }

            foreach (JsonValue reply in item["replies"].Items)
            {
                string? result = reply["result"].AsString;
                if (reply["date"].AsString == null || result == null || !ShopData.Results.Contains(result))
                {
                    return null;
                }

                submission.Replies.Add(new ShopReply(reply["date"].AsString!, result));
            }

            foreach (JsonValue comment in item["comments"].Items)
            {
                if (string.IsNullOrEmpty(comment["id"].AsString) || comment["sheet"].AsString == null || comment["page"].AsInt64 == null || comment["text"].AsString == null
                    || comment["fixed"].AsBoolean == null || comment["note"].AsString == null || !ShopData.Strings(comment["history"], out List<string> history)
                    || submission.Comment(comment["id"].AsString!) != null)
                {
                    return null;
                }

                var parsed = new ShopComment
                {
                    Id = comment["id"].AsString!,
                    Sheet = comment["sheet"].AsString!,
                    Page = (int)comment["page"].AsInt64!.Value,
                    Text = comment["text"].AsString!,
                    Fixed = comment["fixed"].AsBoolean!.Value,
                    Note = comment["note"].AsString!,
                };
                parsed.History.AddRange(history);
                submission.Comments.Add(parsed);
            }

            return submission;
        }
    }

    /// <summary>
    /// Dữ liệu shop của dự án mà lệnh đang chạy thuộc về (gắn một lần lúc lệnh bắt đầu). Lỗi đọc / ghi ném <see cref="ToolException"/> tiếng Anh.
    /// </summary>
    public interface IShopBook
    {
        /// <summary>Định danh dự án mà sổ thuộc về (để biết dự án của file có đổi trong lúc thẻ xác nhận mở không).</summary>
        string Key { get; }

        /// <summary>Đọc. File hỏng thì trả bản đọc được gần nhất kèm <see cref="ShopData.Warning"/>, không ghi gì.</summary>
        ShopData Read();

        /// <summary>
        /// Lấy khoá, đọc lại từ đĩa, chạy <paramref name="change"/>, ghi nguyên tử. <paramref name="change"/> ném lỗi thì không ghi. Trả dữ liệu vừa
        /// ghi (kèm cảnh báo nếu vừa phải lấy lại bản trước).
        /// </summary>
        ShopData Update(Action<ShopData> change);
    }

    public static class ShopErrors
    {
        public const string NoProject = "This Revit file does not belong to a project, so there is nowhere to keep the sheet list or the submission register. "
            + "Ask the user to create or choose a project. Nothing was changed.";

        public const string ProjectChanged = "The project of this Revit file changed while the confirmation card was open. Nothing was saved. "
            + "Ask the user which project to use, then retry.";

        public static string Text(string status) => status == ShopData.Pending ? "đang chờ" : status == ShopData.Approved ? "duyệt"
            : status == ShopData.ApprovedWithComments ? "duyệt có góp ý" : status == ShopData.Returned ? "trả lại"
            : status == ShopData.Drawing ? "đang vẽ" : status == ShopData.Done ? "xong" : "chưa vẽ";

        public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
