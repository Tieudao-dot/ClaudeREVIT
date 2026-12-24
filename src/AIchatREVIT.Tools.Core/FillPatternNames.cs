using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một mẫu tô của dự án, đủ để chọn theo tên.</summary>
    public sealed class FillPatternName
    {
        public FillPatternName(long id, string name, bool drafting, bool solidFill)
        {
            Id = id;
            Name = name;
            Drafting = drafting;
            SolidFill = solidFill;
        }

        public long Id { get; }

        public string Name { get; }

        /// <summary>Mẫu drafting (false = model).</summary>
        public bool Drafting { get; }

        /// <summary><c>FillPattern.IsSolidFill</c>.</summary>
        public bool SolidFill { get; }
    }

    /// <summary>
    /// Lỗi dùng thử S11: Revit đặt tên mẫu tô đặc là "&lt;Solid fill&gt;" (bản ngôn ngữ khác có thể đặt tên khác). Chọn theo thứ tự:
    /// khớp đúng tên; khớp khi bỏ cặp dấu &lt; &gt; (ý lấy từ nhánh <c>rvt/fb-dung-thu-12-loi</c> @ 67bb8c0); "solid" / "solid fill" thì
    /// lấy mẫu có cờ tô đặc. Ở mỗi bước, mẫu drafting đi trước mẫu model.
    /// </summary>
    public static class FillPatternNames
    {
        public static FillPatternName? Find(IEnumerable<FillPatternName> patterns, string wanted)
        {
            List<FillPatternName> all = patterns.OrderByDescending(p => p.Drafting).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
            string bare = Bare(wanted);
            bool solid = string.Equals(bare, "solid", StringComparison.OrdinalIgnoreCase) || string.Equals(bare, "solid fill", StringComparison.OrdinalIgnoreCase);
            return all.FirstOrDefault(p => string.Equals(p.Name, wanted, StringComparison.OrdinalIgnoreCase))
                ?? all.FirstOrDefault(p => string.Equals(Bare(p.Name), bare, StringComparison.OrdinalIgnoreCase))
                ?? (solid ? all.FirstOrDefault(p => p.SolidFill) : null);
        }

        private static string Bare(string name)
        {
            string text = name.Trim();
            return text.Length > 2 && text[0] == '<' && text[text.Length - 1] == '>' ? text.Substring(1, text.Length - 2).Trim() : text;
        }
    }
}
