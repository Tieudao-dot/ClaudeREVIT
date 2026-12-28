using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Chặn tên cũ của dự án quay lại (bước đổi tên, 09/12/2026; điểm chốt "tên dự án AIchatREVIT" trong CLAUDE.md).
    /// Quét mọi file git theo dõi (và file mới chưa add, trừ file git bỏ qua): tên file, tên thư mục và nội dung.
    /// Tên cũ ở mọi kiểu viết hoa thường chỉ được còn ở đúng các chỗ trong <see cref="WholeFileAllowList"/> và
    /// <see cref="PhraseAllowList"/>. Tên mới phải viết đúng "AIchatREVIT" (riêng tên MCP server viết thường "aichatrevit").
    /// Thêm chỗ được nhắc tên cũ (vd bộ cài ở giai đoạn 6 dọn file của bản thử tên cũ): thêm một mục hẹp kèm lý do.
    /// </summary>
    public sealed class ProjectNameTests
    {
        // Ghép chuỗi để chính file này không chứa tên cũ liền một khối (git grep sạch).
        private const string OldName = "Claude" + "REVIT";
        private const string NewName = "AIchatREVIT";
        private const string NewNameLower = "aichatrevit";

        /// <summary>
        /// Tên cũ ở mọi kiểu viết hoa thường, kể cả có tới 3 ký tự ngăn ở giữa: dấu cách, xuống dòng, tab, gạch, gạch
        /// dài, chấm, gạch dưới.
        /// </summary>
        private static readonly Regex OldNamePattern = new Regex(
            "claude[-_.\\s\u2013\u2014]{0,3}revit", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Mọi cách viết của tên mới (để bắt viết sai hoa thường, vd chữ C hoa hay chữ I thường; mẫu ở test cuối).</summary>
        private static readonly Regex NewNamePattern = new Regex(
            "ai[-_. ]?chat[-_. ]?revit", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Tên repo trên GitHub và link remote: chủ dự án chưa đổi tên repo; được giữ ở mọi file.</summary>
        private const string RepoSlug = "Tieudao-dot/" + OldName;

        /// <summary>
        /// File được nhắc tên cũ ở bất kỳ đâu. Giữ danh sách hẹp; mỗi mục ghi lý do.
        /// </summary>
        private static readonly Dictionary<string, string> WholeFileAllowList = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CLAUDE.md"] = "lịch sử điểm chốt (tên cũ, ngày đổi tên) và tên repo; riêng khối Cấu trúc và mục Build và test được kiểm ở test dưới",
            ["docs/ke-hoach-trien-khai.md"] = "kế hoạch ghi việc đổi tên (mục 2.6), do luồng chính giữ",
            ["docs/ban-giao/chuoi-cloud.md"] = "bảng tiến độ của luồng điều phối, ghi lại trạng thái trước khi đổi tên",
            ["docs/ban-giao/gd0.md"] = "bàn giao giai đoạn 0 viết trước khi đổi tên; không sửa bàn giao đã viết",
            ["docs/ban-giao/gd0-test.md"] = "bàn giao bước test giai đoạn 0 viết trước khi đổi tên; không sửa bàn giao đã viết",
            ["docs/ban-giao/gd1.md"] = "bàn giao giai đoạn 1 viết trước khi đổi tên; không sửa bàn giao đã viết",
            ["docs/ban-giao/doi-ten.md"] = "bàn giao của chính bước đổi tên: phải nêu tên cũ để giải thích đã đổi gì",
        };

        /// <summary>
        /// Cụm chữ được phép ở đúng một file. Bỏ các cụm này đi rồi mới tìm tên cũ trong phần còn lại của file.
        /// </summary>
        private static readonly (string File, string Phrase, string Reason)[] PhraseAllowList =
        {
            ("docs/checklist-gd1.md", "`" + OldName + ".addin`", "bước 0: gỡ file .addin của bản thử tên cũ trước khi chép bản mới (hai file cùng AddInId thì Revit báo trùng)"),
            ("docs/checklist-gd1.md", "`" + OldName + "`", "bước 0: gỡ thư mục dll của bản thử tên cũ"),
            ("docs/checklist-gd2.md", "`" + OldName + ".addin`", "bước 0: gỡ file .addin của bản thử tên cũ trước khi chép bản mới (hai file cùng AddInId thì Revit báo trùng)"),
            ("docs/checklist-gd2.md", "`" + OldName + "`", "bước 0: gỡ thư mục dll của bản thử tên cũ"),
            ("installer/AIchatREVIT.iss", OldName + ".addin", "giai đoạn 6: bộ cài xoá file .addin của bản thử tên cũ nếu file đó có AddInId của add-in này (cạnh bản mới thì Revit báo trùng)"),
            ("tests/AIchatREVIT.InstallerTest/test-installer.ps1", OldName + ".addin", "giai đoạn 6: CI thử việc bộ cài xoá file .addin tên cũ của add-in này và giữ file .addin tên cũ của add-in khác"),
        };

        private static readonly string[] SkippedDirectories = { ".git", "bin", "obj", "out", ".vs", ".idea", "TestResults", "node_modules", ".nuget" };

        [Fact]
        public void PathNames_DoNotContainOldName_AndSpellNewNameCorrectly()
        {
            var problems = new List<string>();
            foreach (string path in RepoFiles())
            {
                if (OldNamePattern.IsMatch(path))
                {
                    problems.Add("tên cũ trong đường dẫn: " + path);
                }

                foreach (Match match in NewNamePattern.Matches(path))
                {
                    if (match.Value != NewName && match.Value != NewNameLower)
                    {
                        problems.Add("viết sai tên mới \"" + match.Value + "\" trong đường dẫn: " + path);
                    }
                }
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void FileContents_DoNotContainOldName_OutsideAllowList()
        {
            var problems = new List<string>();
            foreach (string path in RepoFiles())
            {
                if (WholeFileAllowList.ContainsKey(path))
                {
                    continue;
                }

                string? text = ReadText(path);
                if (text == null)
                {
                    // File nhị phân (ảnh, biểu tượng…): vẫn tìm tên cũ ở dạng chữ ASCII và UTF-16 bên trong.
                    AddBinaryOldNameProblems(path, problems);
                    continue;
                }

                text = text.Replace(RepoSlug, string.Empty);
                foreach ((string file, string phrase, string _) in PhraseAllowList)
                {
                    if (file == path)
                    {
                        text = text.Replace(phrase, string.Empty);
                    }
                }

                AddOldNameProblems(path, text, problems);
            }

            Assert.True(problems.Count == 0, "Tên cũ còn ngoài danh sách cho phép (đổi thành " + NewName + "):\n" + string.Join("\n", problems));
        }

        [Fact]
        public void FileContents_SpellNewNameCorrectly()
        {
            var problems = new List<string>();
            foreach (string path in RepoFiles())
            {
                string? text = ReadText(path);
                if (text == null)
                {
                    continue;
                }

                foreach (Match match in NewNamePattern.Matches(text))
                {
                    if (match.Value != NewName && match.Value != NewNameLower)
                    {
                        problems.Add(path + " dòng " + LineOf(text, match.Index) + ": \"" + match.Value + "\"");
                    }
                }
            }

            Assert.True(problems.Count == 0, "Tên mới phải viết đúng \"" + NewName + "\" (tên MCP server: \"" + NewNameLower + "\"):\n" + string.Join("\n", problems));
        }

        [Fact]
        public void ClaudeMd_StructureAndBuildSections_UseNewName()
        {
            // CLAUDE.md được nhắc tên cũ ở phần lịch sử, nhưng khối "Cấu trúc" và mục "Build và test" phải theo tên mới.
            string text = File.ReadAllText(RepoLayout.PathOf("CLAUDE.md"), Encoding.UTF8).Replace(RepoSlug, string.Empty);

            int structure = text.IndexOf("Cấu trúc (", StringComparison.Ordinal);
            Assert.True(structure >= 0, "CLAUDE.md không còn khối Cấu trúc");
            int blockStart = text.IndexOf("```", structure, StringComparison.Ordinal);
            int blockEnd = text.IndexOf("```", blockStart + 3, StringComparison.Ordinal);
            Assert.True(blockStart > 0 && blockEnd > blockStart, "CLAUDE.md: khối Cấu trúc phải nằm trong ```");
            string block = text.Substring(structure, blockEnd - structure);
            Assert.DoesNotMatch(OldNamePattern, block);
            Assert.Contains("src/" + NewName + ".Addin/", block);

            int build = text.IndexOf("\n## Build và test", StringComparison.Ordinal);
            Assert.True(build >= 0, "CLAUDE.md không còn mục Build và test");
            int next = text.IndexOf("\n## ", build + 1, StringComparison.Ordinal);
            string section = next > build ? text.Substring(build, next - build) : text.Substring(build);
            Assert.DoesNotMatch(OldNamePattern, section);
            Assert.Contains("src/" + NewName + ".Addin", section);
        }

        [Theory]
        [InlineData("checklist-gd1.md")]
        [InlineData("checklist-gd2.md")]
        public void ChecklistStillTellsToRemoveOldInstall(string checklist)
        {
            // Máy đã chép bản thử tên cũ: phải gỡ trước, nếu không Revit thấy hai file .addin cùng AddInId.
            string text = File.ReadAllText(RepoLayout.PathOf("docs", checklist), Encoding.UTF8);
            int step = text.IndexOf("## Bước 0. Gỡ bản tên cũ", StringComparison.Ordinal);
            Assert.True(step >= 0, checklist + " phải có bước gỡ bản tên cũ");
            Assert.True(step < text.IndexOf("## Bước 1.", StringComparison.Ordinal), "bước gỡ bản tên cũ phải đứng đầu");
            Assert.Contains("`" + OldName + ".addin`", text);
        }

        [Fact]
        public void AllowList_HasNoStaleEntries()
        {
            // Mục nào trong danh sách cho phép mà file không còn tồn tại thì xoá khỏi danh sách cho hẹp.
            foreach (string path in WholeFileAllowList.Keys.Concat(PhraseAllowList.Select(p => p.File)))
            {
                Assert.True(File.Exists(Path.Combine(RepoLayout.Root, path)), "Danh sách cho phép trỏ tới file không có: " + path);
            }

            foreach ((string file, string phrase, string reason) in PhraseAllowList)
            {
                Assert.False(string.IsNullOrWhiteSpace(reason));
                Assert.Contains(phrase, File.ReadAllText(Path.Combine(RepoLayout.Root, file), Encoding.UTF8));
            }

            Assert.All(WholeFileAllowList.Values, reason => Assert.False(string.IsNullOrWhiteSpace(reason)));
        }

        [Fact]
        public void Scanner_FindsOldName_InEveryCasing()
        {
            // Tự kiểm bộ quét: các kiểu viết tên cũ đều bị bắt; chữ "Claude" / "Claude Code" đứng riêng thì không.
            foreach (string sample in new[]
            {
                OldName, OldName.ToLowerInvariant(), "Claude" + "Revit", "CLAUDE" + "REVIT", "claude" + "-revit", "Claude" + " Revit",
                "Claude" + "  REVIT", "Claude" + "\nREVIT", "Claude" + " \u2013 Revit", "claude" + "_-revit",
            })
            {
                var problems = new List<string>();
                AddOldNameProblems("mau.cs", "namespace " + sample + ".Addin", problems);
                Assert.Single(problems);
            }

            var none = new List<string>();
            AddOldNameProblems("mau.cs", "Chạy Claude Code trong Revit; chưa nối Claude. Claude, Revit.", none);
            Assert.Empty(none);

            // File nhị phân chứa tên cũ dạng ASCII hoặc UTF-16 cũng bị bắt.
            byte[] ascii = new byte[] { 0, 1, 2 }.Concat(Encoding.ASCII.GetBytes("x" + OldName + "y")).Concat(new byte[] { 0 }).ToArray();
            Assert.True(BinaryContainsOldName(ascii));
            byte[] utf16 = new byte[] { 0, 7 }.Concat(Encoding.Unicode.GetBytes("ab" + OldName.ToUpperInvariant())).ToArray();
            Assert.True(BinaryContainsOldName(utf16));
            byte[] utf16Odd = new byte[] { 0 }.Concat(utf16).ToArray();
            Assert.True(BinaryContainsOldName(utf16Odd));
            Assert.False(BinaryContainsOldName(new byte[] { 0, 1, 2 }.Concat(Encoding.ASCII.GetBytes("Claude Code")).ToArray()));

            // Ghép chuỗi để chính file này không chứa cách viết sai liền một khối.
            foreach (string wrong in new[] { "AI" + "ChatRevit", "Ai" + "chatREVIT", "AI" + "chatRevit", "AI" + " chat REVIT" })
            {
                Match match = NewNamePattern.Match(wrong);
                Assert.True(match.Success && match.Value != NewName && match.Value != NewNameLower, wrong);
            }
        }

        private static void AddOldNameProblems(string path, string text, List<string> problems)
        {
            foreach (Match match in OldNamePattern.Matches(text))
            {
                problems.Add(path + " dòng " + LineOf(text, match.Index) + ": \"" + match.Value + "\"");
            }
        }

        private static void AddBinaryOldNameProblems(string relativePath, List<string> problems)
        {
            string full = Path.Combine(RepoLayout.Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(full) && BinaryContainsOldName(File.ReadAllBytes(full)))
            {
                problems.Add(relativePath + " (file nhị phân): có tên cũ bên trong");
            }
        }

        /// <summary>Tìm tên cũ trong byte: dạng một byte một ký tự (ASCII / Latin-1) và UTF-16 (lệch 0 hoặc 1 byte).</summary>
        private static bool BinaryContainsOldName(byte[] bytes)
        {
            var latin1 = new StringBuilder(bytes.Length);
            foreach (byte b in bytes)
            {
                latin1.Append((char)b);
            }

            if (OldNamePattern.IsMatch(latin1.ToString()))
            {
                return true;
            }

            for (int offset = 0; offset < 2 && offset < bytes.Length; offset++)
            {
                int count = (bytes.Length - offset) / 2 * 2;
                if (OldNamePattern.IsMatch(Encoding.Unicode.GetString(bytes, offset, count)))
                {
                    return true;
                }
            }

            return false;
        }

        private static int LineOf(string text, int index)
        {
            int line = 1;
            for (int i = 0; i < index; i++)
            {
                if (text[i] == '\n')
                {
                    line++;
                }
            }

            return line;
        }

        /// <summary>Đọc file dạng chữ UTF-8; file nhị phân (có byte 0) trả null.</summary>
        private static string? ReadText(string relativePath)
        {
            string full = Path.Combine(RepoLayout.Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
            {
                return null;
            }

            byte[] bytes = File.ReadAllBytes(full);
            if (Array.IndexOf(bytes, (byte)0) >= 0)
            {
                return null;
            }

            return new UTF8Encoding(false).GetString(bytes);
        }

        /// <summary>
        /// Đường dẫn tương đối (dấu "/") của mọi file git theo dõi và file mới chưa add (trừ file git bỏ qua).
        /// Không có git thì duyệt thư mục, bỏ các thư mục build.
        /// </summary>
        private static IReadOnlyList<string> RepoFiles()
        {
            List<string>? files = GitFiles();
            if (files == null)
            {
                files = new List<string>();
                Walk(new DirectoryInfo(RepoLayout.Root), files);
            }

            Assert.Contains(NewName + ".sln", files);
            return files;
        }

        private static List<string>? GitFiles()
        {
            try
            {
                var start = new ProcessStartInfo("git", "-c core.quotepath=off ls-files -z --cached --others --exclude-standard")
                {
                    WorkingDirectory = RepoLayout.Root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = new UTF8Encoding(false),
                };

                using (Process? process = Process.Start(start))
                {
                    if (process == null)
                    {
                        return null;
                    }

                    string output = process.StandardOutput.ReadToEnd();
                    process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                    {
                        return null;
                    }

                    return output.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)
                        .Where(p => File.Exists(Path.Combine(RepoLayout.Root, p.Replace('/', Path.DirectorySeparatorChar))))
                        .Distinct(StringComparer.Ordinal)
                        .ToList();
                }
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                return null;
            }
        }

        private static void Walk(DirectoryInfo directory, List<string> files)
        {
            foreach (FileInfo file in directory.GetFiles())
            {
                files.Add(file.FullName.Substring(RepoLayout.Root.Length).TrimStart('/', '\\').Replace('\\', '/'));
            }

            foreach (DirectoryInfo child in directory.GetDirectories())
            {
                if (!SkippedDirectories.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
                {
                    Walk(child, files);
                }
            }
        }
    }
}
