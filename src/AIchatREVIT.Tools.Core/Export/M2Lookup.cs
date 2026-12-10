using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một sheet / view / bảng thống kê sẽ xuất: id, nhãn khách và Claude thấy (sheet: "số - tên").</summary>
    public sealed class M2Item
    {
        public M2Item(long id, string label, Nc3ViewKind kind)
        {
            Id = id;
            Label = label;
            Kind = kind;
        }

        public long Id { get; }

        public string Label { get; }

        public Nc3ViewKind Kind { get; }
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M2: tìm sheet, view, bảng thống kê theo chữ Claude gửi (số sheet, tên, hoặc id dạng chữ số) trong danh sách
    /// <see cref="IRevitBackend.GetNc3Views"/>. Không tìm thấy / trùng tên thì <see cref="ToolException"/> liệt kê tên có thật.
    /// </summary>
    public static class M2Lookup
    {
        public static string SheetLabel(Nc3ViewInfo sheet) => (sheet.SheetNumber ?? string.Empty) + " - " + sheet.Name;

        /// <summary>Sheet theo số (ưu tiên, không phân biệt hoa thường) hoặc tên.</summary>
        public static List<M2Item> Sheets(IReadOnlyList<Nc3ViewInfo> views, IEnumerable<string> wanted, string path)
        {
            List<Nc3ViewInfo> sheets = views.Where(v => v.Kind == Nc3ViewKind.Sheet).ToList();
            var result = new List<M2Item>();
            foreach (string raw in wanted)
            {
                string w = raw.Trim();
                List<Nc3ViewInfo> found = sheets.Where(s => string.Equals((s.SheetNumber ?? string.Empty).Trim(), w, StringComparison.OrdinalIgnoreCase)).ToList();
                if (found.Count == 0)
                {
                    found = sheets.Where(s => string.Equals(s.Name.Trim(), w, StringComparison.OrdinalIgnoreCase)).ToList();
                }

                if (found.Count == 0)
                {
                    throw new ToolException(path + ": " + ToolErrors.NotFound("sheet", w, sheets.Select(SheetLabel)) + " Give the sheet number. Nothing was exported.");
                }

                if (found.Count > 1)
                {
                    throw new ToolException(path + ": the sheet name \"" + w + "\" matches more than one sheet: " + ToolErrors.ListNames(found.Select(SheetLabel).ToList())
                        + ". Give the sheet number instead. Nothing was exported.");
                }

                result.Add(new M2Item(found[0].Id, SheetLabel(found[0]), Nc3ViewKind.Sheet));
            }

            return result;
        }

        /// <summary>View (không phải sheet) theo id (chữ số) hoặc tên; chỉ trong các loại <paramref name="kinds"/> (null: mọi loại trừ sheet).</summary>
        public static M2Item View(IReadOnlyList<Nc3ViewInfo> views, string wanted, string path, ICollection<Nc3ViewKind>? kinds, string what, string listHint)
        {
            List<Nc3ViewInfo> candidates = views.Where(v => v.Kind != Nc3ViewKind.Sheet && (kinds == null || kinds.Contains(v.Kind))).ToList();
            string w = wanted.Trim();
            List<Nc3ViewInfo> found = long.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out long id)
                ? candidates.Where(v => v.Id == id).ToList()
                : new List<Nc3ViewInfo>();
            if (found.Count == 0)
            {
                found = candidates.Where(v => string.Equals(v.Name.Trim(), w, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (found.Count == 0)
            {
                throw new ToolException(path + ": " + ToolErrors.NotFound(what, w, candidates.Select(v => v.Name)) + " " + listHint + " Nothing was exported.");
            }

            if (found.Count > 1)
            {
                throw new ToolException(path + ": the " + what + " name \"" + w + "\" matches more than one view: "
                    + ToolErrors.ListNames(found.Select(v => v.Id.ToString(CultureInfo.InvariantCulture) + " (" + v.Kind + " " + v.Name + ")").ToList())
                    + ". Give the view id instead. Nothing was exported.");
            }

            return new M2Item(found[0].Id, found[0].Name, found[0].Kind);
        }

        /// <summary>Bỏ mục trùng (cùng id), giữ thứ tự gặp đầu tiên.</summary>
        public static List<M2Item> Distinct(IEnumerable<M2Item> items)
        {
            var seen = new HashSet<long>();
            return items.Where(i => seen.Add(i.Id)).ToList();
        }

        /// <summary>"3 sheet", "2 view", "3 sheet và 2 view" (chữ trong hộp hỏi).</summary>
        public static string CountText(int sheets, int views, string sheetWord, string viewWord)
        {
            var parts = new List<string>();
            if (sheets > 0)
            {
                parts.Add(sheets.ToString(CultureInfo.InvariantCulture) + " " + sheetWord);
            }

            if (views > 0)
            {
                parts.Add(views.ToString(CultureInfo.InvariantCulture) + " " + viewWord);
            }

            return string.Join(" và ", parts);
        }
    }
}
