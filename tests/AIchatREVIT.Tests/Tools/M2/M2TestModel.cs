using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.M2
{
    /// <summary>Đợt nâng cấp 2, bước M2: dựng mô hình mẫu (sheet, view, bảng thống kê) và đọc kết quả lệnh xuất cho test.</summary>
    internal static class M2TestModel
    {
        /// <summary>Thêm sheet A101 … A1nn ("Mặt bằng tầng n") vào Revit giả; trả các sheet theo thứ tự.</summary>
        public static List<FakeElement> Sheets(FakeRevit revit, int count, string prefix = "A1")
        {
            var sheets = new List<FakeElement>();
            for (int i = 1; i <= count; i++)
            {
                sheets.Add(revit.Nc3AddSheet(prefix + i.ToString("00", CultureInfo.InvariantCulture), "Mặt bằng tầng " + i.ToString(CultureInfo.InvariantCulture)));
            }

            return sheets;
        }

        /// <summary>Đối số <c>export_sheets</c>: định dạng, danh sách số sheet, thêm các khoá khác (JSON, có dấu phẩy đầu nếu có).</summary>
        public static string SheetArgs(string format, IEnumerable<string> numbers, string extra = "") =>
            "{\"format\":\"" + format + "\",\"sheets\":[" + string.Join(",", numbers.Select(n => JsonValue.From(n).ToJson())) + "]" + extra + "}";

        public static List<string> FileNames(JsonValue result) => result["files"].Items.Select(f => f["name"].AsString!).ToList();

        /// <summary>Thư mục đầy đủ của lần xuất trong kết quả (đổi chữ "Documents" rút gọn thành thư mục Documents giả).</summary>
        public static string FullFolder(FakeRevit revit, JsonValue result)
        {
            string display = result["folder"].AsString!;
            const string Head = "Documents\\";
            string relative = display.Substring(Head.Length).Replace('\\', Path.DirectorySeparatorChar);
            return Path.Combine(revit.ExportBaseFolder, relative);
        }

        /// <summary>Thư mục dự án trong thư mục xuất (<c>…\AIchatREVIT\Xuat\Project1</c>).</summary>
        public static string ProjectFolder(FakeRevit revit) => Path.Combine(revit.ExportBaseFolder, "AIchatREVIT", "Xuat", "Project1");

        /// <summary>Mọi file trong thư mục gốc xuất của Revit giả (rỗng nếu chưa có).</summary>
        public static List<string> AllFiles(FakeRevit revit) => Directory.Exists(revit.ExportBaseFolder)
            ? Directory.GetFiles(revit.ExportBaseFolder, "*", SearchOption.AllDirectories).ToList()
            : new List<string>();

        public static bool HasControlCharacters(string text) => text.Any(c => char.IsControl(c));
    }
}
