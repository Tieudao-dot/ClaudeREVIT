using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using AIchatREVIT.Skills.Docx;

namespace AIchatREVIT.Skills
{
    /// <summary>Bản xem trước khi thêm skill: nội dung để người dùng đọc, cảnh báo, lỗi. Chưa ghi gì.</summary>
    public sealed class ImportPreview
    {
        public ImportPreview(SkillDocument document, IReadOnlyList<string> warnings, IReadOnlyList<string> problems)
        {
            Document = document;
            Warnings = warnings;
            Problems = problems;
        }

        public SkillDocument Document { get; }

        public IReadOnlyList<string> Warnings { get; }

        /// <summary>Lỗi còn lại (vd mô tả trống). Người dùng sửa trong ô xem trước rồi mới lưu được.</summary>
        public IReadOnlyList<string> Problems { get; }
    }

    /// <summary>
    /// Đọc skill từ ngoài vào (chưa ghi): SKILL.md trong một thư mục, file .md, file nén .zip, file Word .docx. Skill vẽ chỉ là
    /// chữ: add-in chỉ lấy SKILL.md; file khác đi kèm (script, file chạy được, ảnh…) không bao giờ được chạy hay chép vào, chỉ
    /// được nêu tên trong cảnh báo. File nén KHÔNG giải ra đĩa: chỉ đọc SKILL.md vào bộ nhớ, có giới hạn; tên mục lạ thì từ
    /// chối cả file.
    /// </summary>
    public static class SkillImporter
    {
        private static readonly string[] ExecutableExtensions =
        {
            ".exe", ".dll", ".com", ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".msi", ".msp",
            ".scr", ".hta", ".cpl", ".lnk", ".py", ".pyw", ".sh", ".rb", ".pl", ".jar", ".cs", ".csx", ".dyn", ".reg", ".sys", ".ocx",
        };

        /// <summary>Đọc file người dùng chọn. <paramref name="nameTaken"/>: tên skill You đã có (để gợi ý tên khác).</summary>
        public static ImportPreview Preview(string path, Func<string, bool> nameTaken)
        {
            if (string.IsNullOrEmpty(path))
            {
                throw new SkillException(SkillErrors.UnsupportedFile);
            }

            // Kiểm cả đường dẫn chữ lẫn đường dẫn thật sau lối tắt (symlink / junction trỏ vào .claude).
            string? realPath = File.Exists(path) ? SkillFileStore.FinalPathOf(path) : null;
            if (SkillLocations.IsClaudeCodeDirectory(path) || (realPath != null && SkillLocations.IsClaudeCodeDirectory(realPath)))
            {
                // Không đọc thư mục skill riêng của Claude Code, kể cả khi người dùng chọn.
                throw new SkillException(SkillErrors.ReadFailed("add-in không đọc thư mục .claude của Claude Code. Hãy chép skill ra thư mục khác rồi thêm."));
            }

            string extension = Path.GetExtension(path).ToLowerInvariant();
            string fileName = Path.GetFileName(path);
            if (string.Equals(fileName, SkillLocations.SkillFileName, StringComparison.OrdinalIgnoreCase))
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
                var warnings = new List<string>();
                SiblingWarnings(folder, warnings);
                return FromMarkdown(SkillFileStore.ReadText(path, SkillLimits.MaxMarkdownFileBytes), Path.GetFileName(folder), warnings, nameTaken);
            }

            switch (extension)
            {
                case ".md":
                case ".markdown":
                case ".txt":
                    return FromMarkdown(SkillFileStore.ReadText(path, SkillLimits.MaxMarkdownFileBytes), Path.GetFileNameWithoutExtension(path), new List<string>(), nameTaken);
                case ".zip":
                    return FromArchive(SkillFileStore.ReadBytes(path, SkillLimits.MaxArchiveBytes), Path.GetFileNameWithoutExtension(path), nameTaken);
                case ".docx":
                    return FromDocx(SkillFileStore.ReadBytes(path, SkillLimits.MaxDocxBytes), Path.GetFileNameWithoutExtension(path), nameTaken);
                default:
                    throw new SkillException(SkillErrors.UnsupportedFile);
            }
        }

        public static ImportPreview FromDocx(byte[] content, string fallbackName, Func<string, bool> nameTaken)
        {
            DocxReadResult read = DocxReader.Read(content);
            return FromMarkdown(read.Markdown, fallbackName, read.Warnings.ToList(), nameTaken);
        }

        public static ImportPreview FromArchive(byte[] content, string fallbackName, Func<string, bool> nameTaken)
        {
            if (content.Length > SkillLimits.MaxArchiveBytes)
            {
                throw new SkillException(SkillErrors.ArchiveTooLarge);
            }

            try
            {
                using (var stream = new MemoryStream(content, false))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    if (zip.Entries.Count > SkillLimits.MaxArchiveEntries)
                    {
                        throw new SkillException(SkillErrors.ArchiveTooManyEntries);
                    }

                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (!ZipPaths.IsSafeEntryName(entry.FullName))
                        {
                            throw new SkillException(SkillErrors.ArchiveBadPath(entry.FullName));
                        }
                    }

                    List<ZipArchiveEntry> skills = zip.Entries
                        .Where(e => string.Equals(e.Name, SkillLocations.SkillFileName, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (skills.Count == 0)
                    {
                        throw new SkillException(SkillErrors.ArchiveNoSkill);
                    }

                    if (skills.Count > 1)
                    {
                        throw new SkillException(SkillErrors.ArchiveManySkills);
                    }

                    ZipArchiveEntry skill = skills[0];
                    var budget = new ReadBudget(SkillLimits.MaxArchiveUncompressedBytes);
                    byte[] bytes;
                    try
                    {
                        bytes = budget.ReadAll(skill);
                    }
                    catch (SkillException)
                    {
                        throw new SkillException(SkillErrors.ArchiveTooBigUnpacked);
                    }

                    if (bytes.Length > SkillLimits.MaxMarkdownFileBytes)
                    {
                        throw new SkillException(SkillErrors.FileTooLarge);
                    }

                    var warnings = new List<string>();
                    List<string> others = zip.Entries
                        .Where(e => e != skill && e.Name.Length > 0)
                        .Select(e => e.FullName.Replace('\\', '/'))
                        .ToList();
                    AddFileWarnings(others, warnings);

                    string folder = skill.FullName.Replace('\\', '/');
                    folder = folder.Contains("/") ? folder.Substring(0, folder.LastIndexOf('/')) : string.Empty;
                    string hint = folder.Length > 0 ? folder.Substring(folder.LastIndexOf('/') + 1) : fallbackName;
                    return FromMarkdown(SkillFileStore.Utf8Decode(bytes), hint, warnings, nameTaken);
                }
            }
            catch (SkillException)
            {
                throw;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is NotSupportedException || ex is ArgumentException)
            {
                throw new SkillException(SkillErrors.ArchiveDamaged, ex);
            }
        }

        /// <summary>
        /// Chữ Markdown (từ file, từ Word, hay nháp do Claude viết) → bản xem trước. Không có phần đầu thì lấy tên từ
        /// <paramref name="nameHint"/>, mô tả từ đoạn văn đầu. Tên không hợp lệ hay đã có thì gợi ý tên khác (có báo).
        /// </summary>
        public static ImportPreview FromMarkdown(string markdown, string nameHint, List<string> warnings, Func<string, bool> nameTaken)
        {
            ParsedSkill parsed = SkillDocument.Parse(markdown ?? string.Empty);
            warnings.AddRange(parsed.Warnings);
            SkillDocument document = parsed.Document;
            if (!parsed.HadFrontmatter)
            {
                warnings.Add(SkillErrors.WarningNoFrontmatter);
                string body = document.Body;
                string description = FirstParagraph(body);
                document = new SkillDocument(SkillNames.Suggest(nameHint), description, body);
            }

            string name = document.Name;
            string wanted = SkillNames.Check(name) == null ? name : SkillNames.Suggest(name.Length > 0 ? name : nameHint);
            string free = SkillNames.Unused(wanted, nameTaken);
            if (!string.Equals(free, name, StringComparison.Ordinal))
            {
                if (name.Length > 0)
                {
                    warnings.Add(SkillErrors.WarningNameChanged(name, free));
                }

                document = document.WithName(free);
            }

            List<string> problems = parsed.Problems.Concat(document.Problems()).Distinct().ToList();
            return new ImportPreview(document, warnings.Distinct().ToList(), problems);
        }

        private static string FirstParagraph(string body)
        {
            foreach (string block in body.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string text = block.Trim().TrimStart('#', ' ', '-', '*').Trim();
                if (text.Length > 0)
                {
                    text = text.Replace('\n', ' ');
                    return text.Length > 200 ? text.Substring(0, 200) : text;
                }
            }

            return string.Empty;
        }

        private static void SiblingWarnings(string folder, List<string> warnings)
        {
            var others = new List<string>();
            try
            {
                foreach (string file in Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Take(SkillLimits.MaxArchiveEntries))
                {
                    if (!string.Equals(Path.GetFileName(file), SkillLocations.SkillFileName, StringComparison.OrdinalIgnoreCase) && File.Exists(file))
                    {
                        others.Add(file.Substring(folder.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/'));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không liệt kê được file đi kèm: vẫn chỉ lấy SKILL.md.
            }

            AddFileWarnings(others, warnings);
        }

        private static void AddFileWarnings(List<string> files, List<string> warnings)
        {
            List<string> executables = files.Where(IsExecutable).ToList();
            List<string> rest = files.Except(executables).ToList();
            if (executables.Count > 0)
            {
                warnings.Add(SkillErrors.WarningExecutablesSkipped(executables));
            }

            if (rest.Count > 0)
            {
                warnings.Add(SkillErrors.WarningOtherFilesSkipped(rest));
            }
        }

        internal static bool IsExecutable(string file) =>
            ExecutableExtensions.Contains(Path.GetExtension(file).ToLowerInvariant());
    }
}
