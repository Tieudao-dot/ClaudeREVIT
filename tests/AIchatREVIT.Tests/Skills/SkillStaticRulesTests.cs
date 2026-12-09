using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>
    /// Kiểm tĩnh mã Skill vẽ: chỉ một lớp ghi đĩa, chỉ một chỗ mở file bằng ứng dụng ngoài, không đụng thư mục .claude của
    /// Claude Code, không chạy gì đi kèm skill, không thư viện ngoài.
    /// </summary>
    public class SkillStaticRulesTests
    {
        private static readonly string Src = RepoLayout.PathOf("src");

        private static IEnumerable<(string Path, string Code)> Files(string project, Func<string, bool>? filter = null) =>
            Directory.EnumerateFiles(Path.Combine(Src, project), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .Where(f => filter == null || filter(f))
                .Select(f => (f, StripComments(File.ReadAllText(f))));

        private static IEnumerable<(string Path, string Code)> AllSources() =>
            Directory.GetDirectories(Src).SelectMany(d => Files(Path.GetFileName(d)));

        /// <summary>Mã Skill vẽ: cả project Skills và file mang chữ "Skill" ở các project khác (khung chat, add-in).</summary>
        private static IEnumerable<(string Path, string Code)> SkillCode() =>
            Files("AIchatREVIT.Skills").Concat(
                Directory.GetDirectories(Src).Where(d => !d.EndsWith("AIchatREVIT.Skills", StringComparison.Ordinal))
                    .SelectMany(d => Files(Path.GetFileName(d), f => Path.GetFileName(f).IndexOf("Skill", StringComparison.Ordinal) >= 0)));

        [Fact]
        public void OnlySkillFileStore_WritesToDisk()
        {
            var writes = new Regex(@"\bFile\.(Write\w*|Create\w*|Move|Copy|Replace|Delete|Append\w*|Open\b|SetAttributes)|\bDirectory\.(CreateDirectory|Delete|Move)|new\s+FileStream\s*\(|new\s+StreamWriter\s*\(|\.MoveTo\s*\(|\.CopyTo\s*\(\s*[^)]*,|ExtractToDirectory|ExtractToFile");
            List<string> writers = SkillCode().Where(s => writes.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Skills/SkillFileStore.cs" }, writers);
        }

        [Fact]
        public void ProcessStart_OnlyInTheTwoLaunchers_AndShellExecuteOnlyInShellFileLauncher()
        {
            var start = new Regex(@"\bProcess\.Start\s*\(");
            List<string> starters = AllSources().Where(s => start.IsMatch(s.Code)).Select(s => Rel(s.Path)).OrderBy(p => p, StringComparer.Ordinal).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Skills/ExternalEditing.cs" }, starters);

            // Tiến trình claude.exe chạy qua SystemProcessLauncher (new Process, UseShellExecute = false), không nơi nào khác.
            var newProcess = new Regex(@"new\s+Process\s*[({]");
            List<string> creators = AllSources().Where(s => newProcess.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Agent/Processes/SystemProcessLauncher.cs" }, creators);

            var shell = new Regex(@"UseShellExecute\s*=\s*true");
            List<string> shells = AllSources().Where(s => shell.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Skills/ExternalEditing.cs" }, shells);

            string launcher = Files("AIchatREVIT.Skills").Single(s => s.Path.EndsWith("ExternalEditing.cs", StringComparison.Ordinal)).Code;
            Assert.Single(start.Matches(launcher));
            int open = launcher.IndexOf("public void Open(string path)", StringComparison.Ordinal);
            int call = start.Match(launcher).Index;
            int check = launcher.IndexOf("IsAllowed(path)", open, StringComparison.Ordinal);
            Assert.True(open >= 0 && check > open && check < call, "ShellFileLauncher.Open phải kiểm IsAllowed trước Process.Start");
            Assert.Contains("\".md\", \".docx\", \".pdf\"", launcher);
        }

        [Fact]
        public void ClaudeCodeFolder_IsNeverUsed()
        {
            // Chỉ SkillLocations được nhắc tên ".claude" (để từ chối). Không ai lấy thư mục người dùng để ghép ~/.claude.
            var claude = new Regex(@"""[^""\n]*\.claude[^""\n]*""", RegexOptions.IgnoreCase);
            List<string> users = SkillCode().Where(s => claude.IsMatch(s.Code)).Select(s => Rel(s.Path)).ToList();
            Assert.All(users, u => Assert.True(u == "src/AIchatREVIT.Skills/SkillLocations.cs" || u == "src/AIchatREVIT.Skills/SkillImporter.cs", u));
            Assert.All(SkillCode(), s => Assert.DoesNotContain("SpecialFolder.UserProfile", s.Code));
            Assert.All(SkillCode(), s => Assert.DoesNotContain("\"HOME\"", s.Code));
        }

        [Fact]
        public void SkillCode_RunsNothing_AndHasNoArbitraryCodeTool()
        {
            var forbidden = new Regex(@"\bAssembly\.(Load|LoadFrom|LoadFile)\b|\bActivator\.CreateInstance\b|CSharpCodeProvider|\bScriptEngine\b|PowerShell\.Create|\bMethodInfo\.Invoke\b|\bAppDomain\.CreateDomain\b|\bProcessStartInfo\b");
            foreach ((string path, string code) in SkillCode())
            {
                if (path.EndsWith("ExternalEditing.cs", StringComparison.Ordinal))
                {
                    continue; // ShellFileLauncher: kiểm riêng ở trên
                }

                Assert.False(forbidden.IsMatch(code), Rel(path) + ": " + forbidden.Match(code).Value);
            }
        }

        [Fact]
        public void SkillsProject_HasNoPackageReferences_AndNoRevitOrWpf()
        {
            string csproj = Regex.Replace(File.ReadAllText(Path.Combine(Src, "AIchatREVIT.Skills", "AIchatREVIT.Skills.csproj")), "<!--.*?-->", string.Empty, RegexOptions.Singleline);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Contains("<TargetFramework>netstandard2.0</TargetFramework>", csproj);
            Assert.DoesNotContain("UseWPF", csproj);
            Assert.DoesNotContain("Revit", csproj.Replace("AIchatREVIT", string.Empty));
            foreach ((string path, string code) in Files("AIchatREVIT.Skills"))
            {
                Assert.DoesNotContain("Autodesk.", code);
                Assert.DoesNotContain("System.Windows", code);
            }
        }

        [Fact]
        public void XmlReading_InDocx_ProhibitsDtd()
        {
            string reader = Files("AIchatREVIT.Skills").Single(s => s.Path.EndsWith("DocxReader.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("DtdProcessing.Prohibit", reader);
            Assert.Contains("XmlResolver = null", reader);
            Assert.DoesNotMatch(new Regex(@"XDocument\.(Load\((?!reader\b)|Parse\()"), reader); // chỉ nạp qua XmlReader đã khoá
            Assert.DoesNotContain("XmlDocument", reader);
        }

        private static string Rel(string path) => path.Substring(RepoLayout.Root.Length + 1).Replace('\\', '/');

        private static string StripComments(string code)
        {
            code = Regex.Replace(code, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return Regex.Replace(code, @"(?<!:)//.*$", string.Empty, RegexOptions.Multiline);
        }
    }
}
