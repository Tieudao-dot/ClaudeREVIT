using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Tên mẫu tô của Revit. S11 (dùng thử 24/12/2026): mẫu có sẵn của Revit mang dấu ngoặc nhọn trong tên ("&lt;Solid fill&gt;"), người và trợ lý
    /// thường viết không có dấu đó.
    /// </summary>
    public static class FillPatternNames
    {
        /// <summary>Cùng một mẫu, không kể hoa thường và cặp ngoặc nhọn bao ngoài.</summary>
        public static bool Same(string? actual, string? wanted) =>
            actual != null && wanted != null && string.Equals(Bare(actual), Bare(wanted), StringComparison.OrdinalIgnoreCase);

        private static string Bare(string name)
        {
            string text = name.Trim();
            return text.Length > 2 && text[0] == '<' && text[text.Length - 1] == '>' ? text.Substring(1, text.Length - 2).Trim() : text;
        }
    }
}
