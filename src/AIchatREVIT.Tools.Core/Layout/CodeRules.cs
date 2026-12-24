using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một phần tử cần gán mã (thuần, không Revit). <see cref="Order"/> là thứ tự trên bản vẽ (0, 1, 2…).</summary>
    public sealed class CodeItem
    {
        public long Id { get; set; }

        public int Order { get; set; }

        /// <summary>Mã đang có (đã cắt khoảng trắng), null nếu trống.</summary>
        public string? Existing { get; set; }

        /// <summary>Có được đánh mã trong lần này không (phần tử ngoài tập chỉ để so và giữ số đã dùng).</summary>
        public bool Selected { get; set; }

        /// <summary>Đặc điểm phải trùng khít (loại, thông số, tầng…).</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>Số đo phải trùng trong dung sai; cùng thứ tự với <c>tolerances</c>; null = phần tử không có số đo đó.</summary>
        public double?[] Values { get; set; } = new double?[0];

        /// <summary>Dấu hình để so hình thật; null = lần này không so hình.</summary>
        public PieceShape? Shape { get; set; }

        /// <summary>Dung sai vị trí khi so dấu hình (đơn vị nội bộ).</summary>
        public double ShapeTolerance { get; set; }

        public string Level { get; set; } = string.Empty;

        public string Grid { get; set; } = string.Empty;
    }

    /// <summary>Quy tắc sinh mã.</summary>
    public sealed class CodeFormat
    {
        public const string LevelToken = "{level}";
        public const string GridToken = "{grid}";

        public string Prefix { get; set; } = string.Empty;

        public string Suffix { get; set; } = string.Empty;

        public int Start { get; set; } = 1;

        public int Step { get; set; } = 1;

        public int Digits { get; set; } = 1;

        /// <summary>Mỗi tầng đếm lại từ <see cref="Start"/>.</summary>
        public bool PerLevel { get; set; }

        public bool Uses(string token) => Prefix.Contains(token) || Suffix.Contains(token);

        public string Code(int number, string level, string grid) =>
            Fill(Prefix, level, grid) + number.ToString(CultureInfo.InvariantCulture).PadLeft(Digits, '0') + Fill(Suffix, level, grid);

        private static string Fill(string text, string level, string grid) => text.Replace(LevelToken, level).Replace(GridToken, grid);
    }

    public sealed class CodeGroup
    {
        public List<CodeItem> Items { get; } = new List<CodeItem>();

        /// <summary>Mã của nhóm; null nếu nhóm đang mang nhiều mã khác nhau (không tự chọn).</summary>
        public string? Code { get; set; }

        /// <summary>Các mã khác nhau đang có trong nhóm (hơn một = xung đột).</summary>
        public List<string> ExistingCodes { get; } = new List<string>();
    }

    public sealed class CodePlan
    {
        /// <summary>Nhóm có ít nhất một phần tử được chọn, theo thứ tự trên bản vẽ.</summary>
        public List<CodeGroup> Groups { get; } = new List<CodeGroup>();

        /// <summary>Phần tử được chọn cần ghi mã mới.</summary>
        public List<KeyValuePair<CodeItem, string>> Changes { get; } = new List<KeyValuePair<CodeItem, string>>();

        /// <summary>Mã nằm ở hơn một nhóm khác nhau (sau khi ghi).</summary>
        public List<string> DuplicateCodes { get; } = new List<string>();

        /// <summary>Số đã bỏ qua vì phần tử khác đang dùng.</summary>
        public int SkippedNumbers { get; set; }
    }

    /// <summary>
    /// Vẽ shop A6: gom phần tử giống nhau và sinh mã. Hàm thuần. Luật:
    /// <list type="bullet">
    /// <item>Cùng nhóm = cùng <see cref="CodeItem.Key"/> và mọi số đo lệch không quá dung sai so với phần tử đầu nhóm. Kết quả không
    /// phụ thuộc thứ tự đưa vào (xếp theo đặc điểm trước khi gom).</item>
    /// <item><c>keep</c> (mặc định): phần tử đã có mã giữ nguyên; phần tử trống trong nhóm đã có đúng một mã thì dùng lại mã đó; nhóm
    /// đang mang hai mã trở lên thì không đoán, để trống. Mã mới không trùng mã đang có.</item>
    /// <item>thay mã: mọi phần tử được chọn nhận mã mới; mã mới không trùng mã của phần tử ngoài tập.</item>
    /// </list>
    /// </summary>
    public static class CodeRules
    {
        public static List<CodeGroup> Cluster(IReadOnlyList<CodeItem> items, IReadOnlyList<double> tolerances, bool group)
        {
            var groups = new List<CodeGroup>();
            var byKey = new Dictionary<string, List<CodeGroup>>(StringComparer.Ordinal);
            IEnumerable<CodeItem> sorted = items.OrderBy(i => i.Key, StringComparer.Ordinal);
            for (int v = 0; v < tolerances.Count; v++)
            {
                int index = v;
                sorted = ((IOrderedEnumerable<CodeItem>)sorted).ThenBy(i => i.Values[index] ?? double.NegativeInfinity);
            }

            foreach (CodeItem item in ((IOrderedEnumerable<CodeItem>)sorted).ThenBy(i => i.Id))
            {
                if (!byKey.TryGetValue(item.Key, out List<CodeGroup>? candidates))
                {
                    byKey[item.Key] = candidates = new List<CodeGroup>();
                }

                CodeGroup? match = group ? candidates.FirstOrDefault(c => Same(c.Items[0], item, tolerances)) : null;
                if (match == null)
                {
                    match = new CodeGroup();
                    candidates.Add(match);
                    groups.Add(match);
                }

                match.Items.Add(item);
            }

            foreach (CodeGroup g in groups)
            {
                g.Items.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Id.CompareTo(b.Id));
            }

            return groups.OrderBy(g => g.Items.Where(i => i.Selected).Select(i => i.Order).DefaultIfEmpty(int.MaxValue).Min()).ThenBy(g => g.Items[0].Id).ToList();
        }

        public static bool Same(CodeItem a, CodeItem b, IReadOnlyList<double> tolerances)
        {
            if (!string.Equals(a.Key, b.Key, StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = 0; i < tolerances.Count; i++)
            {
                double? x = a.Values[i];
                double? y = b.Values[i];
                if (x.HasValue != y.HasValue || (x.HasValue && Math.Abs(x.Value - y!.Value) > tolerances[i]))
                {
                    return false;
                }
            }

            return a.Shape == null || b.Shape == null || a.Shape.Matches(b.Shape, a.ShapeTolerance);
        }

        public static CodePlan Plan(IReadOnlyList<CodeItem> items, IReadOnlyList<double> tolerances, bool group, bool replace, CodeFormat format)
        {
            var plan = new CodePlan();
            var used = new HashSet<string>(items.Where(i => i.Existing != null && (!replace || !i.Selected)).Select(i => i.Existing!), StringComparer.OrdinalIgnoreCase);

            // Thay mã: chỉ gom trong tập được chọn (phần tử ngoài tập giữ mã cũ, chỉ giữ chỗ số đã dùng).
            List<CodeItem> pool = items.Where(i => i.Selected || (!replace && i.Existing != null)).ToList();
            var counters = new Dictionary<string, int>(StringComparer.Ordinal);
            List<CodeGroup> clusters = Cluster(pool, tolerances, group);
            foreach (CodeGroup g in clusters)
            {
                if (!g.Items.Any(i => i.Selected))
                {
                    continue;
                }

                plan.Groups.Add(g);
                if (!replace)
                {
                    g.ExistingCodes.AddRange(g.Items.Where(i => i.Existing != null).Select(i => i.Existing!).Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(c => c, StringComparer.OrdinalIgnoreCase));
                    if (g.ExistingCodes.Count > 1)
                    {
                        continue;
                    }

                    g.Code = g.ExistingCodes.FirstOrDefault();
                }

                CodeItem first = g.Items.First(i => i.Selected);
                if (g.Code == null)
                {
                    string counter = format.PerLevel ? first.Level : string.Empty;
                    int number = counters.TryGetValue(counter, out int next) ? next : format.Start;
                    string code = format.Code(number, first.Level, first.Grid);
                    while (used.Contains(code))
                    {
                        number += format.Step;
                        plan.SkippedNumbers++;
                        code = format.Code(number, first.Level, first.Grid);
                    }

                    counters[counter] = number + format.Step;
                    used.Add(code);
                    g.Code = code;
                }

                foreach (CodeItem item in g.Items.Where(i => i.Selected && (replace || i.Existing == null)))
                {
                    if (!string.Equals(item.Existing, g.Code, StringComparison.Ordinal))
                    {
                        plan.Changes.Add(new KeyValuePair<CodeItem, string>(item, g.Code));
                    }
                }
            }

            plan.Changes.Sort((a, b) => a.Key.Order != b.Key.Order ? a.Key.Order.CompareTo(b.Key.Order) : a.Key.Id.CompareTo(b.Key.Id));
            if (group)
            {
                // Cả nhóm không được chọn (vd tầng khác) mang cùng mã mà khác nhau cũng phải báo.
                var codes = clusters.SelectMany(g => g.Code != null ? new[] { new { Code = (string?)g.Code, Chosen = true } }
                    : g.Items.Where(i => i.Existing != null && (!replace || !i.Selected))
                        .Select(i => i.Existing!).Distinct(StringComparer.OrdinalIgnoreCase)
                        .Select(c => new { Code = (string?)c, Chosen = g.Items.Any(i => i.Selected) }));
                if (replace)
                {
                    codes = codes.Concat(items.Where(i => !i.Selected && i.Existing != null).Select(i => new { Code = i.Existing, Chosen = false }));
                }

                plan.DuplicateCodes.AddRange(codes.GroupBy(c => c.Code!, StringComparer.OrdinalIgnoreCase)
                    .Where(c => !replace && c.Count() > 1 && c.Any(x => x.Chosen)).Select(c => c.Key));
            }
            else
            {
                plan.DuplicateCodes.AddRange(items.Where(i => i.Existing != null && (!replace || !i.Selected)).GroupBy(i => i.Existing!, StringComparer.OrdinalIgnoreCase)
                    .Where(c => c.Count() > 1 && c.Any(i => i.Selected)).Select(c => c.Key));
            }

            return plan;
        }
    }
}
