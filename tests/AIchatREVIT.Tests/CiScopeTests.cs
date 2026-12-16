using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Mức kiểm của CI (14/12/2026, docs/ban-giao/ci-cai-thien.md): bước "Chọn phạm vi chạy" (build/ci-scope.ps1) chia lần chạy
    /// thường (build + toàn bộ test) và lần chốt (thêm các bước nặng); lọc theo đường dẫn; huỷ lần chạy cũ; giữ bộ nhớ đệm NuGet.
    /// Không bước nào bị xoá, tắt hay đổi thành "cho qua": chỉ dời lịch chạy.
    /// </summary>
    public sealed class CiScopeTests
    {
        private static string Workflow() => File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml")).Replace("\r\n", "\n");

        private static string Step(string workflow, string name)
        {
            int start = workflow.IndexOf("- name: " + name, StringComparison.Ordinal);
            Assert.True(start > 0, "ci.yml thiếu bước " + name);
            int next = workflow.IndexOf("\n      - name:", start + 5, StringComparison.Ordinal);
            return next > 0 ? workflow.Substring(start, next - start) : workflow.Substring(start);
        }

        // Mọi bước của ci.yml trước đợt cải thiện này (ee2d4de): không được mất bước nào.
        private static readonly string[] AllStepsThatMustStay =
        {
            "Lấy mã", "Kiểm công cụ có sẵn trên máy riêng", "Cài .NET 8 và .NET 10", "Cài Node 22", "Test máy chủ quản lý thiết bị (Apps Script, Node)",
            "Bộ nhớ đệm gói NuGet", "Kiểm Inno Setup 6", "Chuẩn bị chứng thư ký số (chỉ khi có secret)", "Build bốn đời Revit, chạy test, đóng gói bộ cài",
            "Xoá chứng thư ký số tạm", "Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)",
            "Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)", "Thử cài bản cài thử (không quản lý thiết bị)",
            "Ghi chú - bước thử cài thật bị bỏ qua trên máy riêng", "Lưu file cài thử để tải về", "Lưu file cài để tải về", "Lưu bản build để tải về",
            "Thử tạo PDF của Skill vẽ (giai đoạn 5)", "Lưu kết quả thử PDF", "Chụp ảnh giao diện khung chat", "Lưu ảnh giao diện",
            "Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)", "Dọn thư mục làm việc (máy riêng)",
        };

        [Fact]
        public void NoStepIsRemoved_AndTheScopeStepComesRightAfterCheckout()
        {
            string workflow = Workflow();
            foreach (string name in AllStepsThatMustStay)
            {
                Assert.Contains("- name: " + name + "\n", workflow);
            }

            int checkout = workflow.IndexOf("- name: Lấy mã", StringComparison.Ordinal);
            int scope = workflow.IndexOf("- name: Chọn phạm vi chạy", StringComparison.Ordinal);
            int firstOther = workflow.IndexOf("- name: Kiểm công cụ có sẵn trên máy riêng", StringComparison.Ordinal);
            Assert.True(checkout < scope && scope < firstOther, "bước chọn phạm vi phải ngay sau bước lấy mã, trước mọi bước khác");
            string step = Step(workflow, "Chọn phạm vi chạy");
            Assert.Contains("id: scope", step);
            Assert.Contains("./build/ci-scope.ps1", step);
            Assert.DoesNotContain("continue-on-error", step);
        }

        [Theory]
        [InlineData("Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)", "installer")]
        [InlineData("Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)", "installer")]
        [InlineData("Thử cài bản cài thử (không quản lý thiết bị)", "installer")]
        [InlineData("Ghi chú - bước thử cài thật bị bỏ qua trên máy riêng", "installer")]
        [InlineData("Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)", "installer")]
        [InlineData("Thử tạo PDF của Skill vẽ (giai đoạn 5)", "pdf")]
        [InlineData("Lưu kết quả thử PDF", "pdf")]
        [InlineData("Chụp ảnh giao diện khung chat", "ui")]
        [InlineData("Lưu ảnh giao diện", "ui")]
        [InlineData("Build bốn đời Revit, chạy test, đóng gói bộ cài", "dotnet")]
        [InlineData("Lưu file cài để tải về", "dotnet")]
        [InlineData("Lưu bản build để tải về", "dotnet")]
        public void EachHeavyStep_RunsOnlyWhenItsAreaIsOn_AndStaysAnOrdinaryFailingStep(string name, string area)
        {
            string step = Step(Workflow(), name);
            Assert.Contains("steps.scope.outputs." + area + " == 'true'", step);
        }

        [Fact]
        public void BuildAndTests_NeverDependOnTheHeavyAreas()
        {
            // Lần đẩy thường vẫn build bốn đời, chạy toàn bộ test và đóng gói bộ cài: bước build chỉ phụ thuộc "dotnet".
            string build = Step(Workflow(), "Build bốn đời Revit, chạy test, đóng gói bộ cài");
            Assert.DoesNotContain("outputs.installer", build);
            Assert.DoesNotContain("outputs.ui", build);
            Assert.DoesNotContain("outputs.pdf", build);
            Assert.Contains("run: ./build.ps1 -Configuration Release -RequireInstaller -TrialInstaller", build);
            Assert.DoesNotContain("-SkipTests", build);

            // Test Node của máy chủ quản lý thiết bị chạy mọi lần (vài giây), kể cả khi chỉ sửa server/apps-script.
            string node = Step(Workflow(), "Test máy chủ quản lý thiết bị (Apps Script, Node)");
            Assert.DoesNotContain("if:", node);
        }

        [Fact]
        public void HeavyInstallerSteps_KeepTheirSelfHostedGate()
        {
            string workflow = Workflow();
            foreach (string name in new[]
            {
                "Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)",
                "Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)",
                "Thử cài bản cài thử (không quản lý thiết bị)",
            })
            {
                Assert.Contains("(runner.environment == 'github-hosted' || vars.CI_ALLOW_INSTALL_TESTS == 'true')", Step(workflow, name));
            }
        }

        [Fact]
        public void Triggers_KeepTheOwnersBranchesAndDocsFilter_AndOfferTheFullInput()
        {
            string workflow = Workflow();
            Assert.Contains("- 'rvt/**-test'", workflow);
            Assert.Contains("- 'rvt/lv1-gop*'", workflow);
            Assert.Contains("paths-ignore:\n      - 'docs/**'\n      - '**/*.md'", workflow);
            Assert.Matches(new Regex(@"workflow_dispatch:\n    inputs:\n      full:\n(        .*\n)*?        type: boolean\n        default: false"), workflow);
            Assert.Contains("CI_FULL: ${{ github.event.inputs.full }}", workflow);
        }

        [Fact]
        public void NewerPush_CancelsTheOlderRunOfTheSameBranch()
        {
            string workflow = Workflow();
            // 16/12/2026: nhánh ban-thu không bị huỷ giữa chừng (có thể đang đăng); mọi nhánh khác vẫn bị huỷ.
            Assert.Matches(new Regex(@"\nconcurrency:\n  group: ci-\$\{\{ github\.ref \}\}\n(  #[^\n]*\n)*  cancel-in-progress: \$\{\{ github\.ref != 'refs/heads/ban-thu' \}\}\n"), workflow);
        }

        [Fact]
        public void NuGetAndSdkCaches_AreNeverDeletedOnTheSelfHostedMachine()
        {
            string workflow = Workflow();
            string clean = Step(workflow, "Dọn thư mục làm việc (máy riêng)");
            Assert.Contains("git clean -ffdx", clean);
            Assert.DoesNotContain("-e ", clean);

            // Không chỗ nào của CI, build.ps1, script thử cài và script của dự án xoá kho gói NuGet hay cache SDK.
            var files = new List<string> { RepoLayout.PathOf(".github", "workflows", "ci.yml"), RepoLayout.PathOf("build.ps1"), RepoLayout.PathOf("build", "ci-scope.ps1") };
            files.AddRange(Directory.GetFiles(RepoLayout.PathOf("installer"), "*.ps1", SearchOption.AllDirectories));
            files.AddRange(Directory.GetFiles(RepoLayout.PathOf("tests", "AIchatREVIT.InstallerTest"), "*.ps1", SearchOption.AllDirectories));
            files.AddRange(Directory.GetFiles(RepoLayout.PathOf("tests", "AIchatREVIT.LoopbackProbe"), "*.ps1", SearchOption.AllDirectories));
            var forbidden = new[] { "nuget locals", "--clear", "clear-cache", "nuget-cache", ".nuget", "NUGET_PACKAGES", "dotnet clean", "dotnet nuget" };
            foreach (string file in files)
            {
                string text = File.ReadAllText(file);
                foreach (string word in forbidden)
                {
                    // Chỉ lời chú thích "~/.nuget/packages" trong ci.yml (bộ nhớ đệm của máy GitHub) được nhắc tên.
                    string scanned = Regex.Replace(text, @"(?m)^\s*#.*$", string.Empty);
                    scanned = scanned.Replace("path: ~/.nuget/packages", string.Empty);
                    Assert.False(scanned.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, Path.GetFileName(file) + " có \"" + word + "\": CI không được xoá bộ nhớ đệm NuGet / SDK");
                }
            }
        }

        // ---- build/ci-scope.ps1 chạy thật (cần PowerShell; máy không có thì bỏ qua, CI Windows và máy cloud Linux có) ----

        private static Dictionary<string, string>? Run(string branch, string? eventName = null, string[]? files = null, string full = "false", string before = "", string? summary = null, string? workDir = null)
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return null;
            }

            string output = Path.Combine(Path.GetTempPath(), "aichat-scope-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                string command = "& $env:CS_SCRIPT -EventName $env:CS_EVENT -Branch $env:CS_BRANCH -Full $env:CS_FULL -Before $env:CS_BEFORE -OutputFile $env:CS_OUT -SummaryFile $env:CS_SUMMARY"
                    + (files != null ? " -ChangedFile @($env:CS_FILES -split '\\|' | Where-Object { $_ })" : string.Empty);
                var info = new ProcessStartInfo(shell, "-NoProfile -NonInteractive -Command \"" + command.Replace("\"", "\\\"") + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = workDir ?? RepoLayout.Root,
                };
                info.EnvironmentVariables["CS_SCRIPT"] = RepoLayout.PathOf("build", "ci-scope.ps1");
                info.EnvironmentVariables["CS_EVENT"] = eventName ?? "push";
                info.EnvironmentVariables["CS_BRANCH"] = branch;
                info.EnvironmentVariables["CS_FULL"] = full;
                info.EnvironmentVariables["CS_BEFORE"] = before;
                info.EnvironmentVariables["CS_OUT"] = output;
                info.EnvironmentVariables["CS_SUMMARY"] = summary ?? string.Empty;
                info.EnvironmentVariables["CS_FILES"] = files == null ? string.Empty : string.Join("|", files);
                using (var process = Process.Start(info)!)
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    Assert.True(process.WaitForExit(60000), "ci-scope.ps1 chạy quá lâu");
                    Assert.True(process.ExitCode == 0, "ci-scope.ps1 lỗi:\n" + stdout + stderr);
                    Assert.Contains("== CI scope", stdout);
                }

                var result = new Dictionary<string, string>();
                foreach (string line in File.ReadAllLines(output))
                {
                    string[] parts = line.Trim('\uFEFF').Split('=');
                    if (parts.Length == 2)
                    {
                        result[parts[0]] = parts[1];
                    }
                }

                return result;
            }
            finally
            {
                if (File.Exists(output))
                {
                    File.Delete(output);
                }
            }
        }

        private static void AssertScope(Dictionary<string, string>? scope, bool dotnet, bool installer, bool ui, bool pdf)
        {
            if (scope == null)
            {
                return; // không có PowerShell
            }

            Assert.Equal(new[] { dotnet, installer, ui, pdf }, new[] { scope["dotnet"] == "true", scope["installer"] == "true", scope["ui"] == "true", scope["pdf"] == "true" });
        }

        [Fact]
        public void Scope_OrdinaryChange_BuildsAndTests_ButNoHeavyStep()
        {
            AssertScope(Run("rvt/x-test", files: new[] { "src/AIchatREVIT.Agent/Foo.cs", "tests/AIchatREVIT.Tests/FooTests.cs", "docs/ban-giao/x.md" }), true, false, false, false);
        }

        [Fact]
        public void Scope_BanThu_AlwaysRunsEveryCheck_WhateverChanged()
        {
            // Nhánh đăng bản thử (16/12/2026): luôn "lần chốt", kể cả khi file đổi chỉ là tài liệu, máy chủ hay không biết đổi gì.
            AssertScope(Run("ban-thu", files: new[] { "docs/x.md" }), true, true, true, true);
            AssertScope(Run("ban-thu", files: new[] { "server/apps-script/Code.js" }), true, true, true, true);
            AssertScope(Run("ban-thu", files: new[] { "src/AIchatREVIT.Agent/Foo.cs" }), true, true, true, true);
            AssertScope(Run("ban-thu"), true, true, true, true);
            AssertScope(Run("ban-thu", eventName: "workflow_dispatch"), true, true, true, true);
            // Chỉ đúng tên ban-thu: nhánh na ná vẫn theo mức thường.
            AssertScope(Run("ban-thu-nhap", files: new[] { "src/AIchatREVIT.Agent/Foo.cs" }), true, false, false, false);
            AssertScope(Run("Ban-Thu", files: new[] { "src/AIchatREVIT.Agent/Foo.cs" }), true, false, false, false);
        }

        [Fact]
        public void Scope_OnlyAppsScript_RunsNodeTestsOnly()
        {
            AssertScope(Run("rvt/x-test", files: new[] { "server/apps-script/Code.js", "server/apps-script/test/a.test.js" }), false, false, false, false);
            AssertScope(Run("rvt/x-test", files: new[] { "server/apps-script/Code.js", "docs/quan-ly-thiet-bi/x.md", "README.md" }), false, false, false, false);
        }

        [Fact]
        public void Scope_AppsScriptMixedWithDotnet_RunsEverythingOrdinary()
        {
            AssertScope(Run("rvt/x-test", files: new[] { "server/apps-script/Code.js", "src/AIchatREVIT.Device/DeviceService.cs" }), true, false, false, false);
        }

        [Theory]
        [InlineData("installer/AIchatREVIT.iss", true, false, false)]
        [InlineData("installer/sign.ps1", true, false, false)]
        [InlineData("tests/AIchatREVIT.InstallerTest/test-installer.ps1", true, false, false)]
        [InlineData("tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1", true, false, false)]
        [InlineData("src/AIchatREVIT.Chat/Views/ChatView.xaml", false, true, false)]
        [InlineData("src/AIchatREVIT.Chat.Core/Theming/RevitTheme.cs", false, true, false)]
        [InlineData("tests/AIchatREVIT.UiSnapshot/Program.cs", false, true, false)]
        [InlineData("tests/AIchatREVIT.PdfProbe/Program.cs", false, false, true)]
        [InlineData("src/AIchatREVIT.Skills/XpsPdfRenderer.cs", false, false, true)]
        [InlineData("src/AIchatREVIT.Skills/SkillPdfWriter.cs", false, false, true)]
        [InlineData("src/AIchatREVIT.Skills/SkillFileStore.cs", false, false, false)]
        public void Scope_HeavyStepsFollowTheArea(string file, bool installer, bool ui, bool pdf)
        {
            AssertScope(Run("rvt/x-test", files: new[] { file }), true, installer, ui, pdf);
        }

        [Theory]
        [InlineData(".github/workflows/ci.yml", true, true, true)]
        [InlineData("build/ci-scope.ps1", true, true, true)]
        [InlineData("build/Revit.props", true, true, true)]
        [InlineData("build.ps1", true, false, false)]
        [InlineData("Directory.Build.props", true, false, false)]
        public void Scope_ChangingTheWorkflowOrBuildScripts_TurnsTheRightHeavyStepsOn(string file, bool installer, bool ui, bool pdf)
        {
            AssertScope(Run("rvt/x-test", files: new[] { file }), true, installer, ui, pdf);
        }

        [Fact]
        public void Scope_FinalRuns_TurnEverythingOn()
        {
            AssertScope(Run("rvt/lv1-gop-1", files: new[] { "README.md" }), true, true, true, true);
            AssertScope(Run("rvt/doi-moi-gop-2", files: new[] { "src/AIchatREVIT.Agent/Foo.cs" }), true, true, true, true);
            AssertScope(Run("rvt/x-test", eventName: "workflow_dispatch", full: "true"), true, true, true, true);
            // Chạy tay không đánh dấu full: mức thường.
            AssertScope(Run("rvt/x-test", eventName: "workflow_dispatch", full: "false"), true, false, false, false);
            AssertScope(Run("rvt/x-test", eventName: "workflow_dispatch", full: string.Empty), true, false, false, false);
        }

        [Fact]
        public void Scope_WhenChangedFilesAreUnknown_EverythingRuns()
        {
            // Lần đẩy nhánh mới (before toàn số 0), before trống, danh sách rỗng: không đoán, chạy hết. (Trường hợp before không lấy
            // được từ máy chủ cần mạng, không thử ở đây; script trả "unknown" như các trường hợp này.)
            AssertScope(Run("rvt/x-test", before: new string('0', 40)), true, true, true, true);
            AssertScope(Run("rvt/x-test", before: string.Empty), true, true, true, true);
            AssertScope(Run("rvt/x-test", files: new string[0]), true, true, true, true);
        }

        [Fact]
        public void Scope_WritesTheSummaryAndSaysWhyAStepWasMoved()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string summary = Path.Combine(Path.GetTempPath(), "aichat-scope-sum-" + Guid.NewGuid().ToString("N") + ".md");
            try
            {
                Run("rvt/x-test", files: new[] { "src/AIchatREVIT.Agent/Foo.cs" }, summary: summary);
                string text = File.ReadAllText(summary);
                Assert.Contains("MOVED TO A FINAL RUN (not a pass)", text);
                Assert.Contains("full = true", text);
                Assert.Contains("rvt/*-gop*", text);
            }
            finally
            {
                if (File.Exists(summary))
                {
                    File.Delete(summary);
                }
            }
        }

        // Lỗi tìm thấy ở bước test (14/12/2026): git in tên file có chữ Việt dạng "\303\240..." trong ngoặc kép, mẫu đường dẫn
        // không khớp nên file installer/ có dấu không bật bước thử cài, còn file docs/ có dấu bị coi là cần build.
        // Thử với git thật trong một kho tạm.
        [Fact]
        public void Scope_ReadsFileNamesWithVietnameseLettersAndSpacesFromGit()
        {
            if (FindPowerShell() == null)
            {
                return;
            }

            string repo = Path.Combine(Path.GetTempPath(), "aichat-scope-git-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(repo, "installer"));
                Directory.CreateDirectory(Path.Combine(repo, "docs", "Tài liệu"));
                Directory.CreateDirectory(Path.Combine(repo, "src"));
                File.WriteAllText(Path.Combine(repo, "installer", "Hướng dẫn cài.txt"), "1");
                File.WriteAllText(Path.Combine(repo, "docs", "Tài liệu", "bản mô tả.md"), "1");
                File.WriteAllText(Path.Combine(repo, "src", "a.cs"), "1");
                Git(repo, "init", "-q");
                Git(repo, "add", "-A");
                Git(repo, "-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qm", "base");
                string before = Git(repo, "rev-parse", "HEAD").Trim();

                File.WriteAllText(Path.Combine(repo, "docs", "Tài liệu", "bản mô tả.md"), "2");
                Git(repo, "-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qam", "docs");
                AssertScope(Run("rvt/x-test", before: before, workDir: repo), false, false, false, false);

                File.WriteAllText(Path.Combine(repo, "installer", "Hướng dẫn cài.txt"), "2");
                Git(repo, "-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qam", "installer");
                AssertScope(Run("rvt/x-test", before: before, workDir: repo), true, true, false, false);
            }
            finally
            {
                if (Directory.Exists(repo))
                {
                    foreach (string file in Directory.GetFiles(repo, "*", SearchOption.AllDirectories))
                    {
                        File.SetAttributes(file, FileAttributes.Normal);
                    }

                    Directory.Delete(repo, true);
                }
            }
        }

        private static string Git(string workDir, params string[] args)
        {
            // net48 không có ArgumentList: các tham số ở đây không có nháy kép, bọc nháy kép là đủ.
            var info = new ProcessStartInfo("git", string.Join(" ", System.Linq.Enumerable.Select(args, a => "\"" + a + "\""))) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = workDir };
            using (var process = Process.Start(info)!)
            {
                string stdout = process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
                return stdout;
            }
        }

        private static string? FindPowerShell()
        {
            string[] names = Path.DirectorySeparatorChar == '\\' ? new[] { "pwsh.exe", "powershell.exe" } : new[] { "pwsh" };
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string name in names)
            {
                foreach (string dir in path.Split(Path.PathSeparator))
                {
                    if (dir.Length == 0)
                    {
                        continue;
                    }

                    string candidate = Path.Combine(dir.Trim('"'), name);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }
    }
}
