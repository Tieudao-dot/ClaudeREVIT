using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vẽ shop A8: phần thuần (không Revit) của bộ bản vẽ: so danh sách tờ, mẫu tên file, ánh xạ layer và chiều của mây sửa đổi.
    /// </summary>
    public static class ShopSet
    {
        /// <summary>So danh sách số tờ khách đưa với số tờ có trong dự án.</summary>
        public sealed class Match
        {
            /// <summary>Số tờ tìm thấy, theo đúng thứ tự danh sách (giá trị là số trong dự án).</summary>
            public List<string> Found { get; } = new List<string>();

            /// <summary>Số trong danh sách mà dự án không có.</summary>
            public List<string> Missing { get; } = new List<string>();

            /// <summary>Số lặp lại trong danh sách (chỉ lấy lần đầu).</summary>
            public List<string> Duplicates { get; } = new List<string>();

            /// <summary>Tờ của dự án không có trong danh sách (thứ tự của dự án).</summary>
            public List<string> NotListed { get; } = new List<string>();
        }

        public static Match Compare(IReadOnlyList<string> wanted, IReadOnlyList<string> existing)
        {
            var match = new Match();
            var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string number in existing)
            {
                string key = number.Trim();
                if (!known.ContainsKey(key))
                {
                    known.Add(key, number);
                }
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in wanted)
            {
                string number = raw.Trim();
                if (!seen.Add(number))
                {
                    match.Duplicates.Add(number);
                }
                else if (known.TryGetValue(number, out string? actual))
                {
                    match.Found.Add(actual);
                }
                else
                {
                    match.Missing.Add(number);
                }
            }

            match.NotListed.AddRange(existing.Where(n => !seen.Contains(n.Trim())));
            return match;
        }

        private static readonly string[] Tokens = { "number", "name", "rev", "order" };

        /// <summary>Kiểm mẫu tên file: chỉ {number}, {name}, {rev}, {order}. Trả câu lỗi (tiếng Anh) hoặc null.</summary>
        public static string? PatternProblem(string pattern)
        {
            for (int i = 0; i < pattern.Length; i++)
            {
                if (pattern[i] == '{')
                {
                    int end = pattern.IndexOf('}', i);
                    if (end < 0 || !Tokens.Contains(pattern.Substring(i + 1, end - i - 1)))
                    {
                        return "only {number}, {name}, {rev} and {order} can be used in braces.";
                    }

                    i = end;
                }
                else if (pattern[i] == '}')
                {
                    return "unmatched }.";
                }
            }

            return null;
        }

        /// <summary>
        /// Tên file (chưa làm sạch, chưa đuôi) theo mẫu. Phần rỗng (tờ chưa có lần sửa) kéo theo dấu ngăn cách quanh nó.
        /// <paramref name="order"/> đánh từ 1, đệm số 0 theo tổng số.
        /// </summary>
        public static string FileName(string pattern, string number, string name, string rev, int order, int total)
        {
            string digits = order.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(2, total.ToString(CultureInfo.InvariantCulture).Length), '0');
            var builder = new StringBuilder();
            string separator = string.Empty;
            int i = 0;
            while (i < pattern.Length)
            {
                if (pattern[i] == '{')
                {
                    int end = pattern.IndexOf('}', i);
                    string token = pattern.Substring(i + 1, end - i - 1);
                    string value = token == "number" ? number : token == "name" ? name : token == "rev" ? rev : digits;
                    if (value.Trim().Length > 0)
                    {
                        builder.Append(separator).Append(value.Trim());
                    }
                    else if (builder.Length == 0)
                    {
                        separator = string.Empty;
                    }

                    separator = string.Empty;
                    i = end + 1;
                    continue;
                }

                separator += pattern[i];
                i++;
            }

            // Chữ cố định ở cuối mẫu (vd đuôi "- shop") giữ lại; dấu ngăn cách thừa thì cắt.
            builder.Append(separator);
            string text = builder.ToString().Trim().Trim('-', '_').Trim();
            return text.Length == 0 ? number : text;
        }

        private const string ForbiddenInLayer = "<>/\\\":;?*|=`,";

        /// <summary>Tên layer DWG dùng được: không rỗng, không ký tự AutoCAD cấm, không quá 255.</summary>
        public static bool IsValidLayerName(string layer) =>
            layer.Trim().Length > 0 && layer.Length <= 255 && layer.All(c => !char.IsControl(c) && ForbiddenInLayer.IndexOf(c) < 0);

        /// <summary>
        /// Xếp các đỉnh theo chiều kim đồng hồ trong hệ (phải, lên) của view: Revit vẽ "bướu" mây ra ngoài khi vòng đi theo chiều đó.
        /// </summary>
        public static List<XY> Clockwise(IReadOnlyList<XY> points)
        {
            var result = points.ToList();
            if (SignedArea(result) > 0)
            {
                result.Reverse();
            }

            return result;
        }

        /// <summary>Diện tích có dấu: dương khi đi ngược chiều kim đồng hồ.</summary>
        public static double SignedArea(IReadOnlyList<XY> points)
        {
            double area = 0;
            for (int i = 0; i < points.Count; i++)
            {
                XY a = points[i];
                XY b = points[(i + 1) % points.Count];
                area += (a.X * b.Y) - (b.X * a.Y);
            }

            return area / 2;
        }
    }
}
