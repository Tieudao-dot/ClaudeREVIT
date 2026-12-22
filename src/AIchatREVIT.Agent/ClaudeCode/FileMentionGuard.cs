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
    /// điện tử, <c>git@host</c>) mà phía sau không mở đầu như một đường dẫn (<c>/ \ ~ . " '</c>, ổ đĩa <c>C:</c>) và từ đó
    /// không có dấu <c>\</c>.
    /// </remarks>
    public static class FileMentionGuard
    {
        public static string Neutralize(string prompt)
        {
            if (string.IsNullOrEmpty(prompt) || prompt.IndexOf('@') < 0)
            {
                return prompt;
            }

            var result = new StringBuilder(prompt.Length + 16);
            for (int i = 0; i < prompt.Length; i++)
            {
                result.Append(prompt[i]);
                if (prompt[i] == '@' && NeedsSpace(prompt, i))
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
            if (first == '/' || first == '\\' || first == '~' || first == '.' || first == '"' || first == '\'')
            {
                return true;
            }

            if (next + 1 < text.Length && text[next + 1] == ':' && IsAsciiLetter(first))
            {
                return true;
            }

            for (int i = next; i < text.Length && !IsPlainSpace(text[i]); i++)
            {
                if (text[i] == '\\')
                {
                    return true;
                }
            }

            return false;
        }

        // Chỉ bốn khoảng trắng này: danh sách "khoảng trắng" của .NET và của Claude Code (JavaScript) không trùng nhau.
        private static bool IsPlainSpace(char c) => c == ' ' || c == '\t' || c == '\r' || c == '\n';

        private static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        private static bool IsAsciiWord(char c) => IsAsciiLetter(c) || (c >= '0' && c <= '9') || c == '_';
    }
}
