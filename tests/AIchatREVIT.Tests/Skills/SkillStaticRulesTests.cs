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

        /// <summary>
        /// Mã Skill vẽ: cả project Skills, file mang chữ "Skill" và file nằm trong thư mục <c>Skills</c> ở các project khác (khung
        /// chat, add-in). Bước test giai đoạn 5 thêm điều kiện thư mục: trước đó <c>Chat/Skills/XpsPdfRenderer.cs</c> và
        /// <c>WindowsFileAssociations.cs</c> lọt khỏi mọi kiểm tĩnh của Skill vẽ.
        /// </summary>
        private static IEnumerable<(string Path, string Code)> SkillCode() =>
            Files("AIchatREVIT.Skills").Concat(
                Directory.GetDirectories(Src).Where(d => !d.EndsWith("AIchatREVIT.Skills", StringComparison.Ordinal))
                    .SelectMany(d => Files(Path.GetFileName(d), f => Path.GetFileName(f).IndexOf("Skill", StringComparison.Ordinal) >= 0
                        || f.IndexOf(Path.DirectorySeparatorChar + "Skills" + Path.DirectorySeparatorChar, StringComparison.Ordinal) >= 0)));

        [Fact]
        public void SkillCode_IncludesTheChatSkillsFolder()
        {
            List<string> files = SkillCode().Select(s => Rel(s.Path)).ToList();
            Assert.Contains("src/AIchatREVIT.Chat/Skills/XpsPdfRenderer.cs", files);
            Assert.Contains("src/AIchatREVIT.Chat/Skills/WindowsFileAssociations.cs", files);
        }

        [Fact]
        public void NoProcessAliases_NoNativeProcessCalls_AndProcessStartInfoOnlyInTheTwoLaunchers()
        {
            // Bí danh (using P = System.Diagnostics.Process; using static ...Process) làm kiểm "Process.Start" ở trên không thấy.
            var alias = new Regex(@"\busing\s+static\s+System\.Diagnostics\.Process\b|\busing\s+\w+\s*=\s*(global::)?System\.Diagnostics\.(Process|ProcessStartInfo)\b");
            Assert.All(AllSources(), s => Assert.False(alias.IsMatch(s.Code), Rel(s.Path) + ": " + alias.Match(s.Code).Value));

            var info = new Regex(@"\bProcessStartInfo\b");
            List<string> users = AllSources().Where(s => info.IsMatch(s.Code)).Select(s => Rel(s.Path)).OrderBy(p => p, StringComparer.Ordinal).ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Agent/Processes/SystemProcessLauncher.cs", "src/AIchatREVIT.Skills/ExternalEditing.cs" }, users);

            // Mở tiến trình qua Win32 thẳng (P/Invoke) là đường vòng qua mọi kiểm trên.
            var native = new Regex(@"\bShellExecute(Ex)?[AW]?\b|\bCreateProcess\w*\b|\bWinExec\b|\bInteraction\.Shell\b|\bLibraryImport\b");
            Assert.All(AllSources(), s => Assert.False(native.IsMatch(s.Code), Rel(s.Path) + ": " + native.Match(s.Code).Value));
        }

        [Fact]
        public void NativeCalls_OnlyKnownSystemDlls_AndSkillCodeLoadsThemFromSystem32Only()
        {
            var import = new Regex(@"\[DllImport\(\s*""(?<dll>[^""]+)""");
            var allowed = new HashSet<string>(StringComparer.Ordinal) { "kernel32.dll", "shlwapi.dll", "XpsPrint.dll" };
            // user32.dll: chỉ FlashWindowEx (nháy biểu tượng Revit khi có thẻ chờ, feedback F3; luồng chính duyệt). Chỉ một file, một hàm.
            allowed.Add("user32.dll");
            List<string> user32 = AllSources()
                .SelectMany(s => Regex.Matches(s.Code, @"\[DllImport\(\s*""user32\.dll""[^\]]*\][\s\S]*?\bextern\s+[\w\[\]]+\s+(?<name>\w+)\s*\(").Cast<Match>()
                    .Select(m => Rel(s.Path) + ":" + m.Groups["name"].Value))
                .ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Chat/AttentionSignal.cs:FlashWindowEx" }, user32);
            Assert.Single(AllSources().SelectMany(s => Regex.Matches(s.Code, @"""user32(\.dll)?""", RegexOptions.IgnoreCase).Cast<Match>()));
            // EntryPoint có thể trỏ cái tên FlashWindowEx sang một hàm khác của user32.
            Assert.DoesNotContain("EntryPoint", AllSources().Single(s => Rel(s.Path) == "src/AIchatREVIT.Chat/AttentionSignal.cs").Code);
            // MCP server: đúng một hàm của kernel32, SetHandleInformation, để bỏ cờ kế thừa của socket (net48 mặc định cho tiến
            // trình con kế thừa nên cổng vẫn mở sau khi đóng Revit; netstandard2.0 không có API .NET cho việc này).
            List<string> mcp = Files("AIchatREVIT.Mcp")
                .SelectMany(s => Regex.Matches(s.Code, @"\[DllImport\(\s*""(?<dll>[^""]+)""[\s\S]*?\bextern\s+[\w\[\]]+\s+(?<name>\w+)\s*\(").Cast<Match>()
                    .Select(m => Rel(s.Path) + ":" + m.Groups["dll"].Value + ":" + m.Groups["name"].Value))
                .ToList();
            Assert.Equal(new[] { "src/AIchatREVIT.Mcp/HandleInheritance.cs:kernel32.dll:SetHandleInformation" }, mcp);
            Assert.DoesNotContain("EntryPoint", Files("AIchatREVIT.Mcp").Single(s => Rel(s.Path) == "src/AIchatREVIT.Mcp/HandleInheritance.cs").Code);
            foreach ((string path, string code) in AllSources())
            {
                foreach (Match m in import.Matches(code))
                {
                    Assert.True(allowed.Contains(m.Groups["dll"].Value), Rel(path) + ": " + m.Groups["dll"].Value);
                }
            }

            // Thư viện nạp theo tên trơn thì Windows tìm cả thư mục hiện hành; mã Skill vẽ chỉ nạp từ System32.
            foreach ((string path, string code) in SkillCode())
            {
                int imports = import.Matches(code).Count;
                int pinned = Regex.Matches(code, @"\[DefaultDllImportSearchPaths\(DllImportSearchPath\.System32\)\]").Count;
                Assert.True(imports == pinned, Rel(path) + ": " + imports + " DllImport, " + pinned + " DefaultDllImportSearchPaths(System32)");
            }
        }

        [Fact]
        public void FileAssociations_AskForTheRealAppId()
        {
            // ASSOCSTR trong shlwapi.h: COMMAND = 1, EXECUTABLE = 2, PROGID = 20, APPID = 21. Giai đoạn 5 dùng 20 với tên AppId:
            // máy còn ProgID sót lại của Word đã gỡ vẫn bị coi là "mở được .docx".
            string code = SkillCode().Single(s => s.Path.EndsWith("WindowsFileAssociations.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("AssocstrCommand = 1;", code);
            Assert.Contains("AssocstrExecutable = 2;", code);
            Assert.Contains("AssocstrAppId = 21;", code);
            Assert.DoesNotContain("= 20;", code);
        }

        [Fact]
        public void Notepad_OnlyByFullSystemPath()
        {
            foreach ((string path, string code) in AllSources())
            {
                foreach (Match m in Regex.Matches(code, @"""notepad(\.exe)?""", RegexOptions.IgnoreCase))
                {
                    string before = code.Substring(Math.Max(0, m.Index - 40), Math.Min(40, m.Index));
                    Assert.True(Regex.IsMatch(before, @"Path\.Combine\(\s*\w+\s*,\s*$"), Rel(path) + ": " + before + m.Value);
                }
            }
        }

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
