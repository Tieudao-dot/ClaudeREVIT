using System.Collections.Generic;
using System.Text;

namespace AIchatREVIT.Agent.Processes
{
    /// <summary>
    /// Ghép danh sách tham số thành một dòng lệnh theo quy tắc tách tham số của Windows (CommandLineToArgvW / C runtime).
    /// Cần vì netstandard2.0 và .NET Framework 4.8 không có <c>ProcessStartInfo.ArgumentList</c>.
    /// </summary>
    public static class WindowsCommandLine
    {
        public static string Join(IEnumerable<string> arguments)
        {
            var sb = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }

                AppendQuoted(sb, argument ?? string.Empty);
            }

            return sb.ToString();
        }

        public static string Quote(string argument)
        {
            var sb = new StringBuilder();
            AppendQuoted(sb, argument ?? string.Empty);
            return sb.ToString();
        }

        private static void AppendQuoted(StringBuilder sb, string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0)
            {
                sb.Append(argument);
                return;
            }

            sb.Append('"');
            int backslashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }

                if (c == '"')
                {
                    // n dấu \ đứng trước " thành 2n + 1 dấu \ rồi tới \".
                    sb.Append('\\', (backslashes * 2) + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                }

                backslashes = 0;
            }

            // Dấu \ ở cuối đứng trước dấu nháy đóng: nhân đôi.
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
        }

        /// <summary>
        /// Tách dòng lệnh thành tham số theo đúng quy tắc trên (dùng cho test kiểm hai chiều). Bỏ qua tên chương trình:
        /// chuỗi đưa vào chỉ gồm phần tham số.
        /// </summary>
        public static IReadOnlyList<string> Split(string commandLine)
        {
            var result = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;
            bool hasToken = false;
            int i = 0;
            while (i < commandLine.Length)
            {
                char c = commandLine[i];
                if (c == '\\')
                {
                    int count = 0;
                    while (i < commandLine.Length && commandLine[i] == '\\')
                    {
                        count++;
                        i++;
                    }

                    if (i < commandLine.Length && commandLine[i] == '"')
                    {
                        current.Append('\\', count / 2);
                        if (count % 2 == 1)
                        {
                            current.Append('"');
                            i++;
                        }
                    }
                    else
                    {
                        current.Append('\\', count);
                    }

                    hasToken = true;
                    continue;
                }

                if (c == '"')
                {
                    if (inQuotes && i + 1 < commandLine.Length && commandLine[i + 1] == '"')
                    {
                        // "" trong ngoặc: một dấu nháy (quy tắc của C runtime sau 2008).
                        current.Append('"');
                        i += 2;
                        continue;
                    }

                    inQuotes = !inQuotes;
                    hasToken = true;
                    i++;
                    continue;
                }

                if (!inQuotes && (c == ' ' || c == '\t' || c == '\n' || c == '\v'))
                {
                    if (hasToken)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                        hasToken = false;
                    }

                    i++;
                    continue;
                }

                current.Append(c);
                hasToken = true;
                i++;
            }

            if (hasToken)
            {
                result.Add(current.ToString());
            }

            return result;
        }
    }
}
