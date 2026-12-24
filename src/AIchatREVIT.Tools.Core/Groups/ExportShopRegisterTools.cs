using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop, việc B1: <c>export_shop_register</c> ghi danh sách tờ, sổ trình duyệt, lịch sử trả lời và góp ý ra MỘT file Excel trong thư mục xuất.
    /// Cùng đường của mọi lệnh xuất (không nhận đường dẫn, thư mục mới, không ghi đè); mô hình không đổi.
    /// </summary>
    internal static class ExportShopRegisterTools
    {
        public const string ExportShopRegister = "export_shop_register";

        public static readonly IToolGroup Group = new ToolGroup("shop-b1-export", new ToolEntry(ExportShopRegister, "Xuất sổ trình duyệt", Create));

        private static ToolSpec Create()
        {
            ObjectSchema schema = new ObjectSchema().Optional("name", Schema.Name("File name."));
            return new ToolSpec(
                ExportShopRegister,
                "Export the sheet list and submission register to a new Excel file.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string? name = Args.Str(args, "name");
                    return context =>
                    {
                        ShopData data = ShopRegisterTools.Book(context).Read();
                        if (data.Sheets.Count == 0 && data.Submissions.Count == 0)
                        {
                            throw new ToolException("The sheet list and register are empty. Nothing was exported.");
                        }

                        List<XlsxSheet> sheets = Build(data);
                        string project = context.Backend.GetModelInfo().Title;
                        ExportFolder folder = context.Exports.Plan(project);
                        M2Files.CheckFolderLength(folder, ".xlsx");
                        WriteIntent intent = WriteIntent.ForExport(ExportShopRegister, 1, "sổ trình duyệt", "Excel", folder.DisplayPath, WriteScope.Export);
                        var clock = new Stopwatch();
                        var files = new List<string>();
                        var failed = new List<string>();
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            clock.Start();
                            folder.Create();
                            string stem = M2Files.Stem(folder, name ?? "So trinh duyet " + project, ".xlsx");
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
                            throw new ToolException("No Excel file was written. The empty export folder is " + folder.DisplayPath + ".");
                        }

                        JsonValue body = ExportSheetTools.ExportResult(folder, "Excel", files, failed, outcome.Warnings, clock.Elapsed)
                            .Add("sheet_rows", data.Sheets.Count)
                            .Add("submissions", data.Submissions.Count)
                            .Add("comments", data.Submissions.Sum(s => s.Comments.Count));
                        return ShopRegisterTools.Warn(body, data);
                    };
                });
        }

        private static List<XlsxSheet> Build(ShopData data)
        {
            var list = new List<IReadOnlyList<string>> { new[] { "Số tờ", "Tên tờ", "Nội dung", "Tỷ lệ", "Khung tên", "Trạng thái", "Số liệu còn thiếu" } };
            list.AddRange(data.Sheets.Select(r => (IReadOnlyList<string>)new[]
            {
                r.Number, r.Name, r.Content, r.Scale > 0 ? "1:" + ShopErrors.Number(r.Scale) : string.Empty, r.TitleBlock, ShopErrors.Text(r.Status), string.Join(", ", r.Missing),
            }));
            var submissions = new List<IReadOnlyList<string>> { new[] { "Lần", "Ngày trình", "Số tờ", "Lần sửa", "Kết quả", "Ngày trả lời", "File đã xuất", "Ghi chú" } };
            var replies = new List<IReadOnlyList<string>> { new[] { "Lần", "Ngày", "Kết quả" } };
            var comments = new List<IReadOnlyList<string>> { new[] { "Mã", "Lần", "Số tờ", "Trang PDF", "Góp ý", "Trạng thái", "Ghi chú", "Lịch sử" } };
            foreach (ShopSubmission s in data.Submissions.OrderBy(s => s.Id))
            {
                string id = ShopErrors.Number(s.Id);
                submissions.AddRange(s.Sheets.Select(x => (IReadOnlyList<string>)new[]
                {
                    id, s.Date, x.Number, x.Revision, ShopErrors.Text(s.Result), s.ReplyDate, string.Join("; ", s.Files.Select(f => s.FilesNotFound.Contains(f) ? f + " (chưa thấy file)" : f)), s.Note,
                }));
                replies.AddRange(s.Replies.Select(r => (IReadOnlyList<string>)new[] { id, r.Date, ShopErrors.Text(r.Result) }));
                comments.AddRange(s.Comments.Select(c => (IReadOnlyList<string>)new[]
                {
                    c.Id, id, c.Sheet, c.Page > 0 ? ShopErrors.Number(c.Page) : string.Empty, c.Text, c.Fixed ? "đã sửa" : "chưa sửa", c.Note, string.Join("; ", c.History),
                }));
            }

            IReadOnlyList<string> names = XlsxWriter.SheetNames(new[] { "Trình duyệt", "Góp ý", "Trả lời", "Danh sách tờ" });
            return new List<XlsxSheet>
            {
                new XlsxSheet(names[0], submissions, 1),
                new XlsxSheet(names[1], comments, 1),
                new XlsxSheet(names[2], replies, 1),
                new XlsxSheet(names[3], list, 1),
            };
        }
    }
}
