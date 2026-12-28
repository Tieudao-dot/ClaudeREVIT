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
        /// SHA-256 (hex thường) của nội dung <c>SKILL.md</c> chuẩn (UTF-8, không BOM). Dùng khớp skill Admin với gói có chữ ký
        /// (phần D): khác <see cref="Version"/> (FNV-1a, chỉ để nhận ra nội dung đổi), mã này không làm giả được.
        /// </summary>
        public string ContentSha256 => ContentHash.Sha256Hex(new UTF8Encoding(false).GetBytes(ToMarkdown()));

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

        public static string NormalizeNewlines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

        /// <summary>Chuẩn hoá chữ: dấu tiếng Việt dạng dựng sẵn (NFC), bỏ khoảng trắng hai đầu.</summary>
        internal static string Clean(string text) => ReplaceLoneSurrogates(text).Normalize(NormalizationForm.FormC).Trim();

        /// <summary>
        /// Nửa cặp UTF-16 đứng lẻ (vd từ chữ Claude gửi về có <c>\ud800</c>) thành U+FFFD: không thì chuẩn hoá NFC, ghi XML
        /// (.docx) và ghi UTF-8 đều lỗi hoặc âm thầm đổi chữ.
        /// </summary>
        internal static string ReplaceLoneSurrogates(string text)
        {
            StringBuilder? builder = null;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool lone = char.IsHighSurrogate(c) ? !(i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) : char.IsLowSurrogate(c);
                if (char.IsHighSurrogate(c) && !lone)
                {
                    builder?.Append(c).Append(text[i + 1]);
                    i++;
                    continue;
                }

                if (lone && builder == null)
                {
                    builder = new StringBuilder(text.Length).Append(text, 0, i);
                }

                builder?.Append(lone ? '�' : c);
            }

            return builder?.ToString() ?? text;
        }

        private static string OneLine(string text) =>
            string.Join(" ", NormalizeNewlines(text).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));

        private static string CleanBody(string body)
        {
            string[] lines = ReplaceLoneSurrogates(NormalizeNewlines(body)).Normalize(NormalizationForm.FormC).Split('\n');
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

        /// <summary>
        /// SHA-256 (FIPS 180-4) viết thẳng bằng C#, chữ hex thường 64 ký tự. Dùng để khớp nội dung skill Admin với gói có chữ ký
        /// (phần D): FNV-1a ở trên chỉ để nhận ra nội dung đổi, không chống được người cố tình làm nội dung khác cùng mã. Viết
        /// tay để không phụ thuộc lớp mã hoá của .NET Framework (máy bật FIPS có thể từ chối SHA256Managed); test đối chiếu
        /// với SHA256 của .NET.
        /// </summary>
        public static string Sha256Hex(byte[] data)
        {
            uint[] h =
            {
                0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19,
            };
            long bitLength = (long)data.Length * 8;
            int padded = ((data.Length + 9 + 63) / 64) * 64;
            var message = new byte[padded];
            Buffer.BlockCopy(data, 0, message, 0, data.Length);
            message[data.Length] = 0x80;
            for (int i = 0; i < 8; i++)
            {
                message[padded - 1 - i] = (byte)(bitLength >> (8 * i));
            }

            var w = new uint[64];
            for (int block = 0; block < padded; block += 64)
            {
                for (int t = 0; t < 16; t++)
                {
                    int o = block + (t * 4);
                    w[t] = ((uint)message[o] << 24) | ((uint)message[o + 1] << 16) | ((uint)message[o + 2] << 8) | message[o + 3];
                }

                for (int t = 16; t < 64; t++)
                {
                    uint s0 = Rotr(w[t - 15], 7) ^ Rotr(w[t - 15], 18) ^ (w[t - 15] >> 3);
                    uint s1 = Rotr(w[t - 2], 17) ^ Rotr(w[t - 2], 19) ^ (w[t - 2] >> 10);
                    w[t] = unchecked(w[t - 16] + s0 + w[t - 7] + s1);
                }

                uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], k = h[7];
                for (int t = 0; t < 64; t++)
                {
                    uint s1 = Rotr(e, 6) ^ Rotr(e, 11) ^ Rotr(e, 25);
                    uint ch = (e & f) ^ (~e & g);
                    uint temp1 = unchecked(k + s1 + ch + K[t] + w[t]);
                    uint s0 = Rotr(a, 2) ^ Rotr(a, 13) ^ Rotr(a, 22);
                    uint maj = (a & b) ^ (a & c) ^ (b & c);
                    uint temp2 = unchecked(s0 + maj);
                    k = g;
                    g = f;
                    f = e;
                    e = unchecked(d + temp1);
                    d = c;
                    c = b;
                    b = a;
                    a = unchecked(temp1 + temp2);
                }

                h[0] = unchecked(h[0] + a);
                h[1] = unchecked(h[1] + b);
                h[2] = unchecked(h[2] + c);
                h[3] = unchecked(h[3] + d);
                h[4] = unchecked(h[4] + e);
                h[5] = unchecked(h[5] + f);
                h[6] = unchecked(h[6] + g);
                h[7] = unchecked(h[7] + k);
            }

            var builder = new StringBuilder(64);
            foreach (uint word in h)
            {
                builder.Append(word.ToString("x8", CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private static uint Rotr(uint x, int n) => (x >> n) | (x << (32 - n));

        private static readonly uint[] K =
        {
            0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
            0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
            0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
            0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
            0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
            0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
            0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
            0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
        };
    }
}
