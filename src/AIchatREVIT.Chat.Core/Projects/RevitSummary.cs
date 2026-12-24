using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Dựng bản tóm tắt chữ của một file Revit mở ngầm cho trợ lý. Mọi chữ lấy từ file là dữ liệu không tin cậy: một dòng, có
    /// trần; chữ nghi sai do font cũ không đưa ra, chỉ đếm. Không phụ thuộc Revit.
    /// </summary>
    internal static class RevitSummary
    {
        public static DocumentContent Build(RevitReadOutcome outcome, ISuspectTextDetector suspect, CancellationToken token)
        {
            switch (outcome.Status)
            {
                case RevitReadStatus.NewerVersion:
                    return DocumentContent.Unreadable(ReadReason.NewerRevit, outcome.Info?.Year ?? 0);
                case RevitReadStatus.Damaged:
                    return DocumentContent.Unreadable(ReadReason.Damaged);
                case RevitReadStatus.OpenFailed:
                    return DocumentContent.Unreadable(ReadReason.RevitOpenFailed);
            }

            if (outcome.Facts == null)
            {
                return DocumentContent.Unreadable(ReadReason.RevitOpenFailed);
            }

            var writer = new Writer(outcome, suspect, token);
            return writer.Build();
        }

        /// <summary>Quy luật đặt tên: mỗi chữ số thành "#", đếm theo mẫu, nhiều nhất trước.</summary>
        internal static IReadOnlyList<(string Pattern, int Count)> Patterns(IEnumerable<string> names) =>
            names.Where(n => n.Length > 0)
                .Select(n => new string(n.Select(c => char.IsDigit(c) ? '#' : c).ToArray()))
                .GroupBy(n => n, StringComparer.Ordinal)
                .Select(g => (g.Key, g.Count()))
                .OrderByDescending(p => p.Item2)
                .ThenBy(p => p.Item1, StringComparer.Ordinal)
                .ToList();

        private const string LegacyFont = "(chữ font cũ)";

        private sealed class Writer
        {
            private readonly RevitReadOutcome _outcome;
            private readonly RevitModelFacts _facts;
            private readonly ISuspectTextDetector _suspect;
            private readonly CancellationToken _token;
            private readonly StringBuilder _text = new StringBuilder();
            private int _withheld;

            public Writer(RevitReadOutcome outcome, ISuspectTextDetector suspect, CancellationToken token)
            {
                _outcome = outcome;
                _facts = outcome.Facts!;
                _suspect = suspect;
                _token = token;
            }

            public DocumentContent Build()
            {
                RevitFileInfo info = _outcome.Info!;
                ReadNotes notes = ReadNotes.None;
                Line("# " + (_facts.IsFamily ? "Family Revit (.rfa)" : "Dự án Revit (.rvt)") + ", lưu bằng Revit "
                    + info.Year.ToString(CultureInfo.InvariantCulture) + (info.Workshared ? (info.Central ? ", file trung tâm" : ", file nhóm làm việc") : string.Empty)
                    + ". Đọc từ bản sao mở ngầm; không chép gì vào mô hình đang vẽ.");

                if (_outcome.OriginalOpenInRevit)
                {
                    notes |= ReadNotes.RevitFileOpen;
                    Line("Lưu ý: file này đang mở trong Revit; đây là bản đã lưu trên đĩa, chưa gồm thay đổi chưa lưu.");
                }

                if (info.Workshared)
                {
                    notes |= ReadNotes.RevitWorksetsClosed;
                    Line("Lưu ý: mở với workset đóng nên số lượng phần tử có thể thiếu; loại và family vẫn đủ. Kiểm lại số lượng khi mở bằng tay.");
                }

                if (_facts.IsFamily)
                {
                    Family();
                }
                else
                {
                    Project();
                }

                if (_outcome.Links.Count > 0)
                {
                    Section("File liên kết (không nạp)", _outcome.Links.Select(Name).ToList(), _outcome.Links.Count);
                }

                if (_outcome.LinksNotUnloaded)
                {
                    notes |= ReadNotes.RevitPartial;
                    Line("\n## Lưu ý: không đặt được file liên kết thành không nạp, Revit có thể đã nạp chúng.");
                }

                if (_outcome.DialogsDismissed > 0)
                {
                    notes |= ReadNotes.RevitPartial;
                    Line("\n## Lưu ý: Revit hiện " + Number(_outcome.DialogsDismissed) + " hộp thoại khi mở (thường do thiếu add-in khác hoặc file liên kết); mình đã đóng, có thể có phần không đọc được.");
                }

                if (_facts.FailedSections.Count > 0)
                {
                    notes |= ReadNotes.RevitPartial;
                    Line("\n## Phần không đọc được (cần add-in khác, hay dữ liệu lỗi): " + string.Join(", ", _facts.FailedSections) + ". Nói rõ với người dùng.");
                }

                if (_outcome.CloseFailed)
                {
                    notes |= ReadNotes.RevitCloseFailed;
                    Line("\n## Lưu ý: Revit không đóng được bản mở ngầm; bảo người dùng khởi động lại Revit khi tiện.");
                }

                if (_withheld > 0)
                {
                    notes |= ReadNotes.CadLegacyText;
                    Line("\n## Chữ font cũ (TCVN3, VNI): " + Number(_withheld) + " chỗ không đưa ra vì lấy ra sẽ sai. Không đoán chữ.");
                }

                DocumentContent content = DocumentContent.FromText(_text.ToString(), notes);
                content.WithheldTexts = _withheld;
                return content;
            }

            private void Project()
            {
                if (_facts.ProjectName.Length > 0 || _facts.ProjectNumber.Length > 0)
                {
                    Line("Tên dự án trong file: " + Name(_facts.ProjectName) + "; số dự án: " + Name(_facts.ProjectNumber));
                }

                Items("Mẫu view (tỷ lệ)", _facts.ViewTemplates, v => Name(v.Name) + " | " + Name(v.Kind) + Scale(v.Scale));
                Items("View (tỷ lệ)", _facts.Views, v => Name(v.Name) + " | " + Name(v.Kind) + Scale(v.Scale));
                Items("View theo loại", _facts.Views.GroupBy(v => v.Kind, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList(),
                    g => Name(g.Key) + ": " + Number(g.Count()) + " view; tỷ lệ hay dùng " + string.Join(", ", g.Where(v => v.Scale > 0)
                        .GroupBy(v => v.Scale).OrderByDescending(s => s.Count()).ThenBy(s => s.Key).Take(3).Select(s => "1:" + Number(s.Key))));
                Items("Kiểu chữ", _facts.TextStyles, s => Name(s.Name) + " | " + Name(s.Font) + " | cao " + Mm(s.SizeMm) + " mm");
                Items("Kiểu kích thước", _facts.DimensionStyles, s => Name(s.Name) + " | " + Name(s.Font) + " | cao chữ " + Mm(s.SizeMm) + " mm");
                Items("Khung tên", _facts.TitleBlocks, t => Name(t.Family) + ": " + Name(t.Type) + " | thông số: " + Columns(t.Parameters));
                Items("Danh sách tờ", _facts.Sheets, s => Name(s.Number) + " | " + Name(s.Name) + " | khung tên: " + Name(s.TitleBlock)
                    + (s.Revision.Length > 0 ? " | lần sửa: " + Name(s.Revision) : string.Empty));
                Naming();
                Items("Tầng (cao độ mm)", _facts.Levels.OrderBy(l => l.ElevationMm).ToList(), l => Name(l.Name) + " | " + Mm(l.ElevationMm));
                Section("Trục", _facts.Grids.Select(Name).ToList(), _facts.Grids.Count);
                Categories();
                Items("Bảng thống kê và cột", _facts.Schedules, s => Name(s.Name) + " | " + Name(s.Category) + " | cột: " + Columns(s.Columns));
            }

            private void Naming()
            {
                var lines = new List<string>();
                void Add(string what, IEnumerable<string> names)
                {
                    // Chữ font cũ đã được đếm ở mục liệt kê tương ứng: ở đây chỉ bỏ qua, không đếm lần nữa.
                    int before = _withheld;
                    List<string> readable = names.Select(Name).Where(n => n != LegacyFont).ToList();
                    _withheld = before;
                    List<string> top = Patterns(readable).Take(8).Select(p => "\"" + p.Pattern + "\" ×" + Number(p.Count)).ToList();
                    if (top.Count > 0)
                    {
                        lines.Add(what + ": " + string.Join(", ", top));
                    }
                }

                Add("Số tờ", _facts.Sheets.Select(s => s.Number));
                Add("Tên view", _facts.Views.Select(v => v.Name));
                Add("Tên tầng", _facts.Levels.Select(l => l.Name));
                Add("Tên trục", _facts.Grids);
                Section("Quy luật đặt tên, đánh số (# là một chữ số)", lines, lines.Count);
            }

            private void Categories()
            {
                List<CategoryFact> used = _facts.Categories.Where(c => c.Count > 0 || c.Types.Count > 0).ToList();
                Line("\n## Loại cấu kiện và family (" + Number(used.Count) + " nhóm)");
                foreach (CategoryFact category in used.Take(ToolLimits.MaxRevitSummaryItems))
                {
                    _token.ThrowIfCancellationRequested();
                    Line("- " + category.Vietnamese + " (" + category.Name + "): " + Number(category.Count) + " phần tử, " + Number(category.Types.Count) + " loại");
                    foreach (string type in category.Types.Take(ToolLimits.MaxRevitTypesPerCategory))
                    {
                        Line("  - " + Name(type));
                    }

                    More(category.Types.Count, ToolLimits.MaxRevitTypesPerCategory, "  ");
                }

                More(used.Count, ToolLimits.MaxRevitSummaryItems, string.Empty);
            }

            private void Family()
            {
                Line("Category của family: " + Name(_facts.FamilyCategory));
                Items("Thông số và công thức", _facts.FamilyParameters,
                    p => Name(p.Name) + " | " + (p.Instance ? "theo từng phần tử" : "theo loại") + " | " + Name(p.Storage)
                        + (p.Formula.Length > 0 ? " | công thức: " + Name(p.Formula) : string.Empty));
                Line("\n## Loại (" + Number(_facts.FamilyTypes.Count) + ")");
                foreach (FamilyTypeFact type in _facts.FamilyTypes.Take(ToolLimits.MaxRevitFamilyTypes))
                {
                    _token.ThrowIfCancellationRequested();
                    Line("- " + Name(type.Name) + ": " + Columns(type.Values));
                }

                More(_facts.FamilyTypes.Count, ToolLimits.MaxRevitFamilyTypes, string.Empty);
            }

            private void Items<T>(string title, IReadOnlyList<T> items, Func<T, string> line)
            {
                if (items.Count == 0)
                {
                    return;
                }

                Line("\n## " + title + " (" + Number(items.Count) + ")");
                foreach (T item in items.Take(ToolLimits.MaxRevitSummaryItems))
                {
                    _token.ThrowIfCancellationRequested();
                    Line("- " + line(item));
                }

                More(items.Count, ToolLimits.MaxRevitSummaryItems, string.Empty);
            }

            private void Section(string title, IReadOnlyList<string> lines, int total)
            {
                Items(title, lines, l => l);
            }

            private void More(int total, int shown, string indent)
            {
                if (total > shown)
                {
                    Line(indent + "(còn " + Number(total - shown) + " mục không liệt kê)");
                }
            }

            private string Columns(IReadOnlyList<string> names) =>
                names.Count == 0 ? "(không có)"
                    : string.Join("; ", names.Take(ToolLimits.MaxRevitColumns).Select(Name))
                        + (names.Count > ToolLimits.MaxRevitColumns ? " (còn " + Number(names.Count - ToolLimits.MaxRevitColumns) + ")" : string.Empty);

            private string Name(string? raw)
            {
                string text = ProjectIdeas.OneLine(raw);
                if (text.Length > ToolLimits.MaxRevitNameChars)
                {
                    int end = char.IsHighSurrogate(text[ToolLimits.MaxRevitNameChars - 1]) ? ToolLimits.MaxRevitNameChars - 1 : ToolLimits.MaxRevitNameChars;
                    text = text.Substring(0, end) + "…";
                }

                if (text.Length > 0 && _suspect.IsSuspect(text, _token))
                {
                    _withheld++;
                    return LegacyFont;
                }

                return text.Replace("|", "/");
            }

            private void Line(string line) => _text.Append(line).Append('\n');

            private static string Scale(int scale) => scale > 0 ? " | 1:" + Number(scale) : string.Empty;

            private static string Mm(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

            private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
