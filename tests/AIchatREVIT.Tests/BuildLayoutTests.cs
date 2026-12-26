using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Kiểm cấu hình build, file .addin, script và CI theo các quy tắc trong CLAUDE.md
    /// (mục "Cấu trúc", "Quy tắc kỹ thuật", "Bí mật và dữ liệu"). Thêm ở bước test giai đoạn 0.
    /// </summary>
    public sealed class BuildLayoutTests
    {
        /// <summary>AddInId cố định: đổi thì Revit coi là add-in khác (quyết định tự chọn 8 của giai đoạn 0).</summary>
        private const string FixedAddInId = "A0F15A4B-7FD3-47E8-B558-3B3B2B8569ED";

        private static readonly string[] TextExtensions =
        {
            ".cs", ".csproj", ".props", ".targets", ".sln", ".md", ".yml", ".yaml", ".ps1", ".json", ".xaml", ".addin",
            ".gitignore", ".gitattributes", ".txt", ".cmd",
        };

        private static readonly string[] SkippedDirectories = { ".git", "bin", "obj", "out", ".vs", ".idea", "TestResults", "node_modules", ".nuget" };

        [Theory]
        [InlineData("AIchatREVIT.Agent")]
        [InlineData("AIchatREVIT.Mcp")]
        [InlineData("AIchatREVIT.Json")]
        [InlineData("AIchatREVIT.Device")]
        public void SharedProject_IsNetStandard_WithoutRevitOrWpf(string project)
        {
            XDocument csproj = LoadProject(project);
            Assert.Equal("netstandard2.0", Property(csproj, "TargetFramework"));
            Assert.Null(Property(csproj, "TargetFrameworks"));
            Assert.NotEqual("true", Property(csproj, "UseWPF"));
            Assert.NotEqual("true", Property(csproj, "UseWindowsForms"));
            Assert.Empty(csproj.Descendants("PackageReference"));
            Assert.Empty(csproj.Descendants("Reference"));

            // Chỉ được dùng bộ đọc JSON tự viết (giai đoạn 2), không thư viện ngoài, không tham chiếu chéo Agent ↔ Mcp.
            Assert.All(ProjectReferences(project), reference => Assert.Equal("AIchatREVIT.Json", reference));
        }

        [Fact]
        public void JsonProject_IsShared_AndMcpDoesNotReferenceAgent()
        {
            Assert.Empty(ProjectReferences("AIchatREVIT.Json"));
            Assert.Equal(new[] { "AIchatREVIT.Json" }, ProjectReferences("AIchatREVIT.Agent"));
            Assert.DoesNotContain("AIchatREVIT.Agent", ProjectReferences("AIchatREVIT.Mcp"));

            string solution = File.ReadAllText(RepoLayout.PathOf("AIchatREVIT.sln"));
            Assert.Contains(@"src\AIchatREVIT.Json\AIchatREVIT.Json.csproj", solution);
            Assert.Contains(@"tests\AIchatREVIT.FakeClaude\AIchatREVIT.FakeClaude.csproj", solution);
        }

        [Fact]
        public void ToolsProject_ReferencesRevitApiOnly()
        {
            XDocument csproj = LoadProject("AIchatREVIT.Tools");
            Assert.NotEqual("true", Property(csproj, "UseRevitApiUI"));
            Assert.NotEqual("true", Property(csproj, "UseWPF"));
            Assert.NotEqual("true", Property(csproj, "UseWindowsForms"));

            // Giai đoạn 3: lớp Revit API mỏng chỉ dựa vào lõi lệnh (không Revit), không dính khung chat hay Claude Code.
            Assert.Equal(new[] { "AIchatREVIT.Tools.Core" }, ProjectReferences("AIchatREVIT.Tools"));
        }

        [Fact]
        public void ToolsCoreProject_IsNetStandard_WithoutRevit()
        {
            // Lõi 13 lệnh: netstandard2.0, không Revit, không WPF, không thư viện ngoài; chỉ dựa vào Json và Mcp, không Agent.
            XDocument csproj = LoadProject("AIchatREVIT.Tools.Core");
            Assert.Equal("netstandard2.0", Property(csproj, "TargetFramework"));
            Assert.Null(Property(csproj, "TargetFrameworks"));
            Assert.NotEqual("true", Property(csproj, "UseWPF"));
            Assert.NotEqual("true", Property(csproj, "UseRevitApiUI"));
            Assert.Empty(csproj.Descendants("PackageReference"));
            Assert.Empty(csproj.Descendants("Reference"));
            Assert.Equal(new[] { "AIchatREVIT.Json", "AIchatREVIT.Mcp" }, ProjectReferences("AIchatREVIT.Tools.Core").OrderBy(r => r, StringComparer.Ordinal));

            string directoryProps = File.ReadAllText(RepoLayout.PathOf("Directory.Build.props"));
            Assert.DoesNotContain("AIchatREVIT.Tools.Core", directoryProps);
            string solution = File.ReadAllText(RepoLayout.PathOf("AIchatREVIT.sln"));
            Assert.Contains(@"src\AIchatREVIT.Tools.Core\AIchatREVIT.Tools.Core.csproj", solution);
            Assert.Contains("AIchatREVIT.Tools.Core", ProjectReferences("AIchatREVIT.Addin"));
        }

        [Fact]
        public void SkillsProject_IsNetStandard_WithoutRevitOrWpf_AndInSolution()
        {
            // Giai đoạn 5: kho Skill vẽ chỉ dựa vào Json và Mcp (lệnh MCP đọc skill), không Agent, không khung chat, không Revit.
            XDocument csproj = LoadProject("AIchatREVIT.Skills");
            Assert.Equal("netstandard2.0", Property(csproj, "TargetFramework"));
            Assert.Null(Property(csproj, "TargetFrameworks"));
            Assert.NotEqual("true", Property(csproj, "UseWPF"));
            Assert.Empty(csproj.Descendants("PackageReference"));
            Assert.Empty(csproj.Descendants("Reference"));
            Assert.Equal(new[] { "AIchatREVIT.Json", "AIchatREVIT.Mcp" }, ProjectReferences("AIchatREVIT.Skills").OrderBy(r => r, StringComparer.Ordinal));
            Assert.Contains(@"src\AIchatREVIT.Skills\AIchatREVIT.Skills.csproj", File.ReadAllText(RepoLayout.PathOf("AIchatREVIT.sln")));
            Assert.DoesNotContain("AIchatREVIT.Skills", File.ReadAllText(RepoLayout.PathOf("Directory.Build.props")));
        }

        [Fact]
        public void ChatProject_TargetsThreeFrameworks_WithoutRevit()
        {
            XDocument csproj = LoadProject("AIchatREVIT.Chat");
            Assert.Equal("net48;net8.0-windows;net10.0-windows", Property(csproj, "TargetFrameworks"));
            Assert.Equal("true", Property(csproj, "UseWPF"));
            Assert.DoesNotContain(csproj.Descendants("PackageReference"), r => ((string?)r.Attribute("Include") ?? string.Empty).Contains("Revit"));

            // Directory.Build.props chỉ nạp build/Revit.props cho Addin và Tools.
            string props = File.ReadAllText(RepoLayout.PathOf("Directory.Build.props"));
            Assert.Contains("'$(MSBuildProjectName)' == 'AIchatREVIT.Addin' Or '$(MSBuildProjectName)' == 'AIchatREVIT.Tools'", props);
        }

        [Fact]
        public void ChatProjects_AreLayeredWithoutRevit()
        {
            // Giai đoạn 1: Chat (WPF) → Chat.Core (netstandard2.0) → Agent. Không tầng nào của khung chat dính Revit;
            // chỉ Addin nối khung chat với Revit.
            Assert.Equal(new[] { "AIchatREVIT.Chat.Core" }, ProjectReferences("AIchatREVIT.Chat"));
            // Giai đoạn 5: Chat.Core dùng thêm kho Skill vẽ; quản lý thiết bị mức 1: thêm Device (cũng netstandard2.0, không WPF / Revit).
            // Đợt LV1 (cổng an toàn trong khung chat): thêm Tools.Core cho thẻ xác nhận (IApprovalSurface; netstandard2.0, không WPF / Revit).
            Assert.Equal(new[] { "AIchatREVIT.Agent", "AIchatREVIT.Device", "AIchatREVIT.Skills", "AIchatREVIT.Tools.Core" }, ProjectReferences("AIchatREVIT.Chat.Core").OrderBy(r => r, StringComparer.Ordinal));
            Assert.Contains("AIchatREVIT.Chat", ProjectReferences("AIchatREVIT.Addin"));
            Assert.Contains("AIchatREVIT.Chat.Core", ProjectReferences("AIchatREVIT.Addin"));

            string directoryProps = File.ReadAllText(RepoLayout.PathOf("Directory.Build.props"));
            Assert.DoesNotContain("AIchatREVIT.Chat", directoryProps);

            string solution = File.ReadAllText(RepoLayout.PathOf("AIchatREVIT.sln"));
            Assert.Contains(@"src\AIchatREVIT.Chat.Core\AIchatREVIT.Chat.Core.csproj", solution);
        }

        [Fact]
        public void BuildScript_CopiesCurrentChecklist()
        {
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            Match match = Regex.Match(build, @"docs/(checklist-gd\d+\.md)");
            Assert.True(match.Success, "build.ps1 phải chép checklist thử tay vào out/");
            Assert.True(File.Exists(RepoLayout.PathOf("docs", match.Groups[1].Value)), "Không có " + match.Groups[1].Value);
            // Checklist mới nhất (số giai đoạn lớn nhất trong docs/), để giai đoạn nào thêm checklist cũng không phải sửa test.
            string newest = Directory.GetFiles(RepoLayout.PathOf("docs"), "checklist-gd*.md")
                .Select(Path.GetFileName)
                .OrderBy(name => int.Parse(Regex.Match(name!, @"\d+").Value, System.Globalization.CultureInfo.InvariantCulture))
                .Last()!;
            Assert.Equal(newest, match.Groups[1].Value);
        }

        [Theory]
        [InlineData("docs/checklist-gd1.md", "HUONG-DAN-THU-GD1.md")]
        [InlineData("docs/checklist-gd2.md", "HUONG-DAN-THU-GD2.md")]
        [InlineData("docs/checklist-gd3.md", "HUONG-DAN-THU-GD3.md")]
        [InlineData("docs/checklist-gd4.md", "HUONG-DAN-THU-GD4.md")]
        [InlineData("docs/checklist-gd5.md", "HUONG-DAN-THU-GD5.md")]
        [InlineData("docs/checklist-gd6.md", "HUONG-DAN-THU-GD6.md")]
        [InlineData("docs/checklist-nc0.md", "HUONG-DAN-THU-NC0.md")]
        [InlineData("docs/checklist-nc1.md", "HUONG-DAN-THU-NC1.md")]
        [InlineData("docs/checklist-nc2.md", "HUONG-DAN-THU-NC2.md")]
        [InlineData("docs/checklist-nc3.md", "HUONG-DAN-THU-NC3.md")]
        [InlineData("docs/checklist-nc4.md", "HUONG-DAN-THU-NC4.md")]
        [InlineData("docs/checklist-nc5.md", "HUONG-DAN-THU-NC5.md")]
        [InlineData("docs/checklist-nc6.md", "HUONG-DAN-THU-NC6.md")]
        [InlineData("docs/checklist-nc7.md", "HUONG-DAN-THU-NC7.md")]
        [InlineData("docs/checklist-nc8.md", "HUONG-DAN-THU-NC8.md")]
        [InlineData("docs/checklist-nc9.md", "HUONG-DAN-THU-NC9.md")]
        [InlineData("docs/checklist-nc10.md", "HUONG-DAN-THU-NC10.md")]
        [InlineData("docs/checklist-m0.md", "HUONG-DAN-THU-M0.md")]
        [InlineData("docs/checklist-m1.md", "HUONG-DAN-THU-M1.md")]
        [InlineData("docs/checklist-m2.md", "HUONG-DAN-THU-M2.md")]
        [InlineData("docs/checklist-m3.md", "HUONG-DAN-THU-M3.md")]
        [InlineData("docs/checklist-m4.md", "HUONG-DAN-THU-M4.md")]
        [InlineData("docs/checklist-m5.md", "HUONG-DAN-THU-M5.md")]
        [InlineData("docs/checklist-qltb.md", "HUONG-DAN-THU-QLTB.md")]
        [InlineData("docs/checklist-cai-dat.md", "HUONG-DAN-THU-CAI-DAT.md")]
        [InlineData("docs/viet-skill-ve.md", "VIET-SKILL-VE.md")]
        [InlineData("docs/checklist-fb-dinh-kem.md", "HUONG-DAN-THU-DINH-KEM.md")]
        [InlineData("docs/checklist-fb-tu-nen-nac-1.md", "HUONG-DAN-THU-DO-DO-DAI.md")]
        [InlineData("docs/checklist-gop-khe-trao.md", "HUONG-DAN-THU-KHE-TRAO.md")]
        [InlineData("docs/checklist-cong-mcp.md", "HUONG-DAN-THU-CONG.md")]
        [InlineData("docs/checklist-ve-shop-a2.md", "HUONG-DAN-THU-VE-SHOP-A2.md")]
        [InlineData("docs/ve-shop/skill/ve-shop/SKILL.md", "SKILL-VE-SHOP.md")]
        public void BuildScript_AlsoCopiesEarlierChecklistsAndTheSkillGuide(string source, string target)
        {
            // Bước gộp giai đoạn 4, 5, 6: HUONG-DAN-THU.md là checklist mới nhất; checklist giai đoạn 4, 5 và hướng dẫn viết
            // skill vẫn phải có trong out/ để chủ dự án thử tay sau khi gộp (không phải tìm trong repo).
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            Assert.Contains(source, build);
            Assert.Contains("'" + target + "'", build);
            Assert.True(File.Exists(RepoLayout.PathOf(source.Split('/'))), "Không có " + source);
        }

        [Fact]
        public void ChatPaneGuid_IsUnchanged()
        {
            // Mã của dockable pane cố định từ giai đoạn 1 (bước đổi tên giữ nguyên): đổi thì Revit coi là bảng khác,
            // quên vị trí neo / thả nổi / gộp tab người dùng đã chỉnh. Thêm ở bước test giai đoạn 1.
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            Assert.Contains("PaneGuid = new Guid(\"6B0E6A8E-3C1F-4F55-9A43-2D6C3A1B7E21\")", host);
            Assert.Single(Regex.Matches(host, @"new Guid\(").Cast<Match>());
        }

        [Fact]
        public void AddinManifest_AssemblyPath_MatchesPackageLayout()
        {
            XDocument manifest = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "AIchatREVIT.addin"));
            XElement addIn = Assert.Single(manifest.Root!.Elements("AddIn"));
            Assert.Equal(FixedAddInId, (string?)addIn.Element("AddInId"));

            XDocument csproj = LoadProject("AIchatREVIT.Addin");
            string assemblyName = Property(csproj, "AssemblyName") ?? "AIchatREVIT.Addin";
            Assert.Equal(@"AIchatREVIT\" + assemblyName + ".dll", (string?)addIn.Element("Assembly"));

            // Bước xếp bản add-in chép dll vào thư mục con "AIchatREVIT\" và file .addin ra cạnh nó.
            string csprojText = File.ReadAllText(ProjectPath("AIchatREVIT.Addin"));
            Assert.Contains("$(_AddinPackageDir)AIchatREVIT\\%(RecursiveDir)", csprojText);
            Assert.Contains("<Copy SourceFiles=\"AIchatREVIT.addin\" DestinationFolder=\"$(_AddinPackageDir)\" />", csprojText);
        }

        [Fact]
        public void PowerShellScripts_AreAsciiOnly()
        {
            // Windows PowerShell 5.1 đọc file không có BOM theo bảng mã ANSI: chữ có dấu sẽ hỏng.
            foreach (string script in PowerShellScripts())
            {
                byte[] bytes = File.ReadAllBytes(script);
                int index = Array.FindIndex(bytes, b => b > 0x7F);
                Assert.True(index < 0, script + " có ký tự ngoài ASCII ở byte " + index);
            }
        }

        [Fact]
        public void CiWorkflow_CallsExistingScripts_AndHasNoReleaseMode()
        {
            string workflow = File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml"));

            foreach (Match match in Regex.Matches(workflow, @"run:\s*\./(\S+\.ps1)"))
            {
                string script = match.Groups[1].Value;
                Assert.True(File.Exists(RepoLayout.PathOf(script.Split('/'))), "ci.yml gọi script không có: " + script);
            }

            Assert.Contains("./build.ps1", workflow);
            // Chủ dự án chốt 11/12/2026: CI tự chạy chỉ ở nhánh test và nhánh gộp của đợt; vẫn bấm chạy tay được, vẫn bỏ qua docs.
            Assert.Contains("'rvt/**-test'", workflow);
            Assert.Contains("'rvt/lv1-gop*'", workflow);
            Assert.DoesNotContain("'rvt/**'", workflow);
            Assert.Contains("workflow_dispatch:", workflow);
            Assert.Contains("paths-ignore:", workflow);
            Assert.Contains("path: out/", workflow);
            Assert.DoesNotContain("release:", workflow);
            Assert.DoesNotContain("tags:", workflow);
            // Secret CI được đọc: chứng thư ký số tuỳ chọn (đợt nâng cấp N9) và, từ 26/12/2026, link web app với khoá công khai cho bản
            // chính thức của main; chỉ qua biến môi trường của bước. Chi tiết ở InstallerTests.Ci_SignsOnlyWithTheRepoSecret_… và
            // HaiNhanhTests.TheSecrets_AreGivenOnlyToTheOfficialBuildStep_OfTheMainBranch.
            foreach (Match secret in Regex.Matches(workflow, @"secrets\.\w+"))
            {
                Assert.Contains(secret.Value, new[] { "secrets.AICHAT_SIGN_PFX_BASE64", "secrets.AICHAT_SIGN_PFX_PASSWORD", "secrets.AICHAT_WEBAPP_URL", "secrets.AICHAT_PUBLIC_KEY" });
            }
        }

        [Fact]
        public void StandardUserProbe_OnlyRunsWhenAskedOnGitHubHostedRunner()
        {
            string script = File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.LoopbackProbe", "run-as-standard-user.ps1"));

            // Chặn chạy nhầm trên máy của người dùng: chỉ trên máy CI của GitHub, chỉ khi có cờ rõ ràng, chỉ khi có quyền admin.
            Assert.Contains("[switch]$CreateTemporaryUser", script);
            Assert.Contains("$env:GITHUB_ACTIONS -ne 'true'", script);
            Assert.Contains("$env:RUNNER_ENVIRONMENT -ne 'github-hosted'", script);
            Assert.Contains("WindowsBuiltInRole]::Administrator", script);

            // Kiểm chặn đứng trước mọi việc tạo tài khoản, thư mục hay build.
            int guard = script.IndexOf("if ($null -ne $refusal)", StringComparison.Ordinal);
            Assert.True(guard > 0, "thiếu đoạn chặn");
            foreach (string action in new[] { "& dotnet build", "'/add'", "New-Item -ItemType Directory -Path $work" })
            {
                int position = script.IndexOf(action, StringComparison.Ordinal);
                Assert.True(position > guard, action + " phải nằm sau đoạn chặn");
            }

            // Chỉ xoá tài khoản do chính lần chạy này tạo; mật khẩu được che trong log GitHub.
            Assert.Contains("if ($userCreated)", script);
            Assert.Contains("::add-mask::$password", script);
            Assert.DoesNotContain("Write-Log \"$password", script);

            string workflow = File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml"));
            Assert.Contains("run-as-standard-user.ps1", workflow);
            Assert.Contains("-CreateTemporaryUser", workflow);

            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            Assert.DoesNotContain("run-as-standard-user", build);
        }

        [Fact]
        public void TextFiles_HaveNoPersonalEmailAddress()
        {
            var allowed = new[] { "noreply@anthropic.com", "git@github.com" };
            var email = new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}", RegexOptions.CultureInvariant);
            var found = new List<string>();

            foreach (string file in TextFiles(new DirectoryInfo(RepoLayout.Root)))
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                foreach (Match match in email.Matches(text))
                {
                    string value = match.Value;
                    bool ok = allowed.Contains(value, StringComparer.OrdinalIgnoreCase)
                        || value.EndsWith("@users.noreply.github.com", StringComparison.OrdinalIgnoreCase);
                    if (!ok)
                    {
                        // Không in địa chỉ ra log: chỉ ghi tên file.
                        found.Add(file.Substring(RepoLayout.Root.Length));
                    }
                }
            }

            Assert.True(found.Count == 0, "Có địa chỉ email trong: " + string.Join(", ", found.Distinct()));
        }

        private static IEnumerable<string> PowerShellScripts()
        {
            yield return RepoLayout.PathOf("build.ps1");
            yield return RepoLayout.PathOf("tests", "AIchatREVIT.LoopbackProbe", "run-as-standard-user.ps1");
        }

        private static IEnumerable<string> TextFiles(DirectoryInfo directory)
        {
            foreach (FileInfo file in directory.GetFiles())
            {
                if (TextExtensions.Contains(file.Extension, StringComparer.OrdinalIgnoreCase)
                    || TextExtensions.Contains(file.Name, StringComparer.OrdinalIgnoreCase))
                {
                    yield return file.FullName;
                }
            }

            foreach (DirectoryInfo child in directory.GetDirectories())
            {
                if (!SkippedDirectories.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
                {
                    foreach (string file in TextFiles(child))
                    {
                        yield return file;
                    }
                }
            }
        }

        private static string[] ProjectReferences(string project)
        {
            return LoadProject(project)
                .Descendants("ProjectReference")
                .Select(r => Path.GetFileNameWithoutExtension(((string?)r.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();
        }

        private static string ProjectPath(string project) => RepoLayout.PathOf("src", project, project + ".csproj");

        private static XDocument LoadProject(string project) => XDocument.Load(ProjectPath(project));

        private static string? Property(XDocument csproj, string name)
        {
            return csproj.Descendants("PropertyGroup").Elements(name).Select(e => e.Value.Trim()).FirstOrDefault();
        }
    }
}
