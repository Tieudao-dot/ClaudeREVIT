using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Nội dung một file <c>SKILL.md</c>: tên, mô tả "dùng khi nào", phần hướng dẫn. Định dạng theo skill của Claude
    /// (tài liệu Claude Code "Extend Claude with skills", đọc 09/12/2026): phần đầu YAML giữa hai dòng <c>---</c> ở đầu file,
    /// rồi Markdown. Add-in chỉ dùng <c>name</c> và <c>description</c> (gộp cả <c>when_to_use</c>); trường khác bị bỏ khi
    /// lưu, vì chúng là tính năng của Claude Code (chạy lệnh, công cụ…) mà skill vẽ không có.
    /// </summary>
    public sealed class SkillDocument
    {
        public SkillDocument(string name, string description, string body)
        {
            Name = (name ?? string.Empty).Trim();
            Description = Clean(OneLine(description ?? string.Empty));
            Body = CleanBody(body ?? string.Empty);
        }

        public string Name { get; }

        public string Description { get; }

        /// <summary>Phần hướng dẫn (Markdown), xuống dòng <c>\n</c>, dấu tiếng Việt dạng NFC, không có khoảng trắng thừa cuối.</summary>
        public string Body { get; }

        public SkillDocument WithName(string name) => new SkillDocument(name, Description, Body);

        /// <summary>Lỗi của skill (tiếng Việt); rỗng là hợp lệ.</summary>
        public IReadOnlyList<string> Problems()
        {
            var problems = new List<string>();
            string? name = SkillNames.Check(Name);
            if (name != null)
            {
                problems.Add(name);
            }

            if (Description.Length == 0)
            {
                problems.Add(SkillErrors.DescriptionMissing);
            }
            else if (Description.Length > SkillLimits.MaxDescriptionChars)
            {
                problems.Add(SkillErrors.DescriptionTooLong);
            }

            if (Body.Length == 0)
            {
                problems.Add(SkillErrors.BodyMissing);
            }
            else if (Body.Length > SkillLimits.MaxBodyChars)
            {
                problems.Add(SkillErrors.BodyTooLong(Body.Length));
            }

            if (HasControlCharacters(Description) || HasControlCharacters(Body))
            {
                problems.Add(SkillErrors.ControlCharacters);
            }

            return problems;
        }

        /// <summary>Ném <see cref="SkillException"/> nếu skill không hợp lệ.</summary>
        public void EnsureValid()
        {
            IReadOnlyList<string> problems = Problems();
            if (problems.Count > 0)
            {
                throw new SkillException(string.Join("\n", problems));
            }
        }

        /// <summary>Nội dung file <c>SKILL.md</c> chuẩn của add-in.</summary>
        public string ToMarkdown()
        {
            var builder = new StringBuilder();
            builder.Append("---\n");
            builder.Append("name: ").Append(YamlScalar(Name)).Append('\n');
            builder.Append("description: ").Append(YamlScalar(Description)).Append('\n');
            builder.Append("---\n\n");
            builder.Append(Body);
            builder.Append('\n');
            return builder.ToString();
        }

        /// <summary>Mã phiên bản của nội dung (16 chữ số hex), để biết bản gốc đã đổi hay file Word đã lưu khác chưa.</summary>
        public string Version => ContentHash.Of(ToMarkdown());

        /// <summary>
        /// Đọc chữ của một <c>SKILL.md</c>. Không ném vì nội dung: phần đầu hỏng thì ghi vào <see cref="ParsedSkill.Problems"/>.
        /// </summary>
        public static ParsedSkill Parse(string text)
        {
            string normalized = NormalizeNewlines(text ?? string.Empty);
            if (normalized.Length > 0 && normalized[0] == '﻿')
            {
                normalized = normalized.Substring(1);
            }

            string[] lines = normalized.Split('\n');
            var warnings = new List<string>();
            var problems = new List<string>();
            if (lines.Length == 0 || lines[0].TrimEnd() != "---")
            {
                return new ParsedSkill(new SkillDocument(string.Empty, string.Empty, normalized), false, warnings, problems);
            }

            int close = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].TrimEnd() == "---")
                {
                    close = i;
                    break;
                }
            }

            if (close < 0)
            {
                problems.Add(SkillErrors.FrontmatterUnclosed);
                return new ParsedSkill(new SkillDocument(string.Empty, string.Empty, normalized), false, warnings, problems);
            }

            Dictionary<string, string> fields = ParseFrontmatter(lines, 1, close, problems, out List<string> ignored);
            if (ignored.Count > 0)
            {
                warnings.Add(SkillErrors.WarningFieldsDropped(ignored));
            }

            fields.TryGetValue("name", out string? name);
            fields.TryGetValue("description", out string? description);
            if (fields.TryGetValue("when_to_use", out string? whenToUse) && !string.IsNullOrWhiteSpace(whenToUse))
            {
                description = string.IsNullOrWhiteSpace(description) ? whenToUse : description!.TrimEnd() + " " + whenToUse!.Trim();
            }

            string body = string.Join("\n", lines.Skip(close + 1));
            return new ParsedSkill(new SkillDocument(name ?? string.Empty, description ?? string.Empty, body), true, warnings, problems);
        }

        private static Dictionary<string, string> ParseFrontmatter(string[] lines, int start, int end, List<string> problems, out List<string> ignored)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            ignored = new List<string>();
            int i = start;
            while (i < end)
            {
                string line = lines[i];
                if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#", StringComparison.Ordinal))
                {
                    i++;
                    continue;
                }

                if (char.IsWhiteSpace(line[0]))
                {
                    // Dòng thụt vào không thuộc trường nào đã biết (vd con của metadata:): bỏ qua.
                    i++;
                    continue;
                }

                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    problems.Add(SkillErrors.FrontmatterBadLine(i + 1));
                    i++;
                    continue;
                }

                string key = line.Substring(0, colon).Trim();
                string raw = line.Substring(colon + 1).Trim();
                i++;

                // Các dòng thụt vào ngay sau: khối nhiều dòng (| hoặc >), chữ trơn viết tiếp, hoặc map con.
                var continuation = new List<string>();
                while (i < end && (lines[i].Length == 0 || char.IsWhiteSpace(lines[i][0])))
                {
                    continuation.Add(lines[i]);
                    i++;
                }

                while (continuation.Count > 0 && continuation[continuation.Count - 1].Trim().Length == 0)
                {
                    continuation.RemoveAt(continuation.Count - 1);
                }

                string value;
                if (raw.StartsWith("|", StringComparison.Ordinal) || raw.StartsWith(">", StringComparison.Ordinal))
                {
                    bool literal = raw[0] == '|';
                    List<string> block = continuation.Select(l => l.Trim()).ToList();
                    value = literal ? string.Join("\n", block) : string.Join(" ", block.Where(l => l.Length > 0));
                }
                else if (raw.Length == 0)
                {
                    value = string.Join(" ", continuation.Select(l => l.Trim()).Where(l => l.Length > 0));
                }
                else
                {
                    value = Unquote(raw + (continuation.Count > 0 ? " " + string.Join(" ", continuation.Select(l => l.Trim())) : string.Empty));
                }

                if (key == "name" || key == "description" || key == "when_to_use")
                {
                    fields[key] = value;
                }
                else if (!ignored.Contains(key))
                {
                    ignored.Add(key);
                }
            }

            return fields;
        }

        private static string Unquote(string raw)
        {
            if (raw.Length >= 2 && raw[0] == '"' && raw[raw.Length - 1] == '"')
            {
                var builder = new StringBuilder();
                for (int i = 1; i < raw.Length - 1; i++)
                {
                    char c = raw[i];
                    if (c == '\\' && i + 1 < raw.Length - 1)
                    {
                        char next = raw[++i];
                        switch (next)
                        {
                            case 'n':
                                builder.Append('\n');
                                break;
                            case 't':
                                builder.Append('\t');
                                break;
                            case 'u' when i + 4 < raw.Length - 1
                                && int.TryParse(raw.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code):
                                builder.Append((char)code);
                                i += 4;
                                break;
                            default:
                                builder.Append(next);
                                break;
                        }
                    }
                    else
                    {
                        builder.Append(c);
                    }
                }

                return builder.ToString();
            }

            if (raw.Length >= 2 && raw[0] == '\'' && raw[raw.Length - 1] == '\'')
            {
                return raw.Substring(1, raw.Length - 2).Replace("''", "'");
            }

            // Chú thích cuối dòng ("giá trị # chú thích").
            int comment = raw.IndexOf(" #", StringComparison.Ordinal);
            return comment >= 0 ? raw.Substring(0, comment).TrimEnd() : raw;
        }

        /// <summary>Viết một giá trị YAML một dòng: để trơn khi an toàn, không thì đặt trong nháy kép.</summary>
        internal static string YamlScalar(string value)
        {
            bool plain = value.Length > 0
                && value.Trim() == value
                && "-?:,[]{}#&*!|>'\"%@`".IndexOf(value[0]) < 0
                && !value.Contains(": ")
                && !value.Contains(" #")
                && !value.EndsWith(":", StringComparison.Ordinal)
                && value.All(c => c != '"' && c != '\\' && !char.IsControl(c));
            if (plain)
            {
                return value;
            }

            var builder = new StringBuilder("\"");
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (char.IsControl(c))
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            return builder.Append('"').ToString();
        }

        internal static string NormalizeNewlines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

        /// <summary>Chuẩn hoá chữ: dấu tiếng Việt dạng dựng sẵn (NFC), bỏ khoảng trắng hai đầu.</summary>
        internal static string Clean(string text) => text.Normalize(NormalizationForm.FormC).Trim();

        private static string OneLine(string text) =>
            string.Join(" ", NormalizeNewlines(text).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));

        private static string CleanBody(string body)
        {
            string[] lines = NormalizeNewlines(body).Normalize(NormalizationForm.FormC).Split('\n');
            int first = 0;
            while (first < lines.Length && lines[first].Trim().Length == 0)
            {
                first++;
            }

            int last = lines.Length - 1;
            while (last >= first && lines[last].Trim().Length == 0)
            {
                last--;
            }

            return string.Join("\n", lines.Skip(first).Take(last - first + 1).Select(l => l.TrimEnd()));
        }

        private static bool HasControlCharacters(string text) =>
            text.Any(c => char.IsControl(c) && c != '\n' && c != '\t');
    }

    /// <summary>Kết quả đọc một <c>SKILL.md</c>.</summary>
    public sealed class ParsedSkill
    {
        public ParsedSkill(SkillDocument document, bool hadFrontmatter, IReadOnlyList<string> warnings, IReadOnlyList<string> problems)
        {
            Document = document;
            HadFrontmatter = hadFrontmatter;
            Warnings = warnings;
            Problems = problems;
        }

        public SkillDocument Document { get; }

        public bool HadFrontmatter { get; }

        /// <summary>Cảnh báo (vẫn dùng được).</summary>
        public IReadOnlyList<string> Warnings { get; }

        /// <summary>Lỗi định dạng phần đầu (chưa gồm lỗi tên / mô tả / nội dung: xem <see cref="SkillDocument.Problems"/>).</summary>
        public IReadOnlyList<string> Problems { get; }

        /// <summary>Mọi lỗi: định dạng và nội dung.</summary>
        public IReadOnlyList<string> AllProblems => Problems.Concat(Document.Problems()).ToList();
    }

    /// <summary>Mã băm FNV-1a 64 bit (không dùng SHA: máy .NET Framework bật FIPS từ chối SHA256Managed).</summary>
    internal static class ContentHash
    {
        public static string Of(string text) => Of(new UTF8Encoding(false).GetBytes(text));

        public static string Of(byte[] bytes)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in bytes)
            {
                hash = unchecked((hash ^ b) * 1099511628211UL);
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }
    }
}
