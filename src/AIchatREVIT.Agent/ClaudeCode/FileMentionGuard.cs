using System;
using System.Text;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Lớp chặn ở phía add-in cho <c>@đường-dẫn</c> (mọi bản Claude Code): trong lời gửi cho claude, chèn một dấu cách ngay sau
    /// mỗi <c>@</c> có thể mở đầu một lần nhắc file, để không còn dạng <c>@đường-dẫn</c>. Chỉ lời gửi đi bị đổi; chữ trên màn hình
    /// và trong lịch sử giữ nguyên. Tài liệu common-workflows (đọc 22/12/2026) định nghĩa lần nhắc là <c>@</c> viết liền với đường
    /// dẫn (tương đối, tuyệt đối, thư mục) và không mô tả đầy đủ ngữ pháp, nên chỗ nào không chắc thì tách.
    /// </summary>
    /// <remarks>
    /// Giữ nguyên <c>@</c> khi: đứng cuối hay đã có khoảng trắng phía sau; hoặc đứng liền sau chữ / số ASCII hay <c>_</c> (thư
    /// điện tử, <c>git@host</c>) mà phía sau không mở đầu như một đường dẫn (<c>/ \ ~ . " ' $ %</c>, ổ đĩa <c>C:</c>) và từ đó
    /// tới khoảng trắng không có <c>\</c>, <c>/..</c> hay <c>//</c>. Tài liệu không nói lần nhắc có phải đứng đầu từ không; phần
    /// giữ nguyên chỉ còn đường dẫn tương đối nằm trong thư mục làm việc trống.
    /// </remarks>
    public static class FileMentionGuard
    {
        // @ thường, @ toàn chiều rộng (U+FF20) và @ nhỏ (U+FE6B): tài liệu không nói Claude Code có coi hai dạng sau là @ không.
        private static readonly char[] AtSigns = { '@', '\uFF20', '\uFE6B' };

        public static string Neutralize(string prompt)
        {
            if (string.IsNullOrEmpty(prompt) || prompt.IndexOfAny(AtSigns) < 0)
            {
                return prompt;
            }

            var result = new StringBuilder(prompt.Length + 16);
            for (int i = 0; i < prompt.Length; i++)
            {
                result.Append(prompt[i]);
                if (Array.IndexOf(AtSigns, prompt[i]) >= 0 && NeedsSpace(prompt, i))
                {
                    result.Append(' ');
                }
            }

            return result.ToString();
        }

        private static bool NeedsSpace(string text, int at)
        {
            int next = at + 1;
            if (next >= text.Length || IsPlainSpace(text[next]))
            {
                return false;
            }

            if (at == 0 || !IsAsciiWord(text[at - 1]))
            {
                return true;
            }

            char first = text[next];
            if (first == '/' || first == '\\' || first == '~' || first == '.' || first == '"' || first == '\'' || first == '$' || first == '%')
            {
                return true;
            }

            if (next + 1 < text.Length && text[next + 1] == ':' && IsAsciiLetter(first))
            {
                return true;
            }

            for (int i = next; i < text.Length && !IsPlainSpace(text[i]); i++)
            {
                // Dấu \, "/.." (đi ngược ra khỏi thư mục làm việc trống) và "//" (địa chỉ kiểu file://): không phải thư điện tử.
                if (text[i] == '\\' || (text[i] == '/' && (Follows(text, i, "/") || Follows(text, i, ".."))))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Follows(string text, int at, string part) => string.CompareOrdinal(text, at + 1, part, 0, part.Length) == 0;

        // Chỉ bốn khoảng trắng này: danh sách "khoảng trắng" của .NET và của Claude Code (JavaScript) không trùng nhau.
        private static bool IsPlainSpace(char c) => c == ' ' || c == '\t' || c == '\r' || c == '\n';

        private static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        private static bool IsAsciiWord(char c) => IsAsciiLetter(c) || (c >= '0' && c <= '9') || c == '_';
    }
}
