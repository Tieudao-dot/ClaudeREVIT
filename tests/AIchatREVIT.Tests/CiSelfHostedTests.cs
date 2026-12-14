using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// CI trên máy riêng (14/12/2026, docs/huong-dan-may-ci-rieng.md): ci.yml chọn máy bằng biến repo CI_RUNNER (mặc định máy
    /// GitHub), các bước nguy hiểm cho máy chỉ chạy khi chủ máy cho phép rõ, và không bước nào bị bỏ hay tắt để CI xanh.
    /// </summary>
    public sealed class CiSelfHostedTests
    {
        private static string Workflow() => File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml")).Replace("\r\n", "\n");

        private static string Step(string workflow, string name)
        {
            int start = workflow.IndexOf("- name: " + name, StringComparison.Ordinal);
            Assert.True(start > 0, "ci.yml thiếu bước " + name);
            int next = workflow.IndexOf("\n      - name:", start + 5, StringComparison.Ordinal);
            return next > 0 ? workflow.Substring(start, next - start) : workflow.Substring(start);
        }

        [Fact]
        public void RunsOn_DefaultsToGitHubHostedWindows_AndFollowsTheRepoVariable()
        {
            string workflow = Workflow();
            Assert.Contains("runs-on: ${{ vars.CI_RUNNER || 'windows-latest' }}", workflow);
            Assert.DoesNotContain("pull_request", workflow);
        }

        [Theory]
        [InlineData("Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)")]
        [InlineData("Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)")]
        [InlineData("Thử cài bản cài thử (không quản lý thiết bị)")]
        public void StepsThatChangeTheMachine_RunOnSelfHostedOnlyWhenTheOwnerAllows(string name)
        {
            string step = Step(Workflow(), name);
            // Từ 14/12/2026 thêm điều kiện mức kiểm (steps.scope.outputs.installer, xem CiScopeTests); cổng của máy riêng giữ nguyên.
            Assert.Contains("if: success() && steps.scope.outputs.installer == 'true' && (runner.environment == 'github-hosted' || vars.CI_ALLOW_INSTALL_TESTS == 'true')", step);
            Assert.DoesNotContain("continue-on-error: true\n        shell: pwsh\n        run: ./tests/AIchatREVIT.InstallerTest", step);
        }

        [Fact]
        public void SkippedInstallerTest_IsReportedAsSkipped_NotAsPassed()
        {
            string step = Step(Workflow(), "Ghi chú - bước thử cài thật bị bỏ qua trên máy riêng");
            Assert.Contains("steps.scope.outputs.installer == 'true' && runner.environment == 'self-hosted' && vars.CI_ALLOW_INSTALL_TESTS != 'true'", step);
            Assert.Contains("SKIPPED", step);
            Assert.Contains("::warning", step);
        }

        [Fact]
        public void SelfHostedRunner_InstallsNothingForTheOwner_AndCleansTheWorkspace()
        {
            string workflow = Workflow();
            foreach (string name in new[] { "Cài .NET 8 và .NET 10", "Cài Node 22", "Bộ nhớ đệm gói NuGet" })
            {
                Assert.Contains("if: runner.environment == 'github-hosted'", Step(workflow, name)); // có thể kèm điều kiện mức kiểm
            }

            Assert.Contains("if: runner.environment == 'self-hosted'", Step(workflow, "Kiểm công cụ có sẵn trên máy riêng"));
            Assert.Contains("throw \"Inno Setup 6 not found", Step(workflow, "Kiểm Inno Setup 6"));
            string clean = Step(workflow, "Dọn thư mục làm việc (máy riêng)");
            Assert.Contains("if: always() && runner.environment == 'self-hosted'", clean);
            Assert.Contains("git clean -ffdx", clean);
        }

        [Theory]
        [InlineData("tests/AIchatREVIT.InstallerTest/test-installer.ps1")]
        [InlineData("tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1")]
        public void ScriptsThatChangeTheMachine_NeedAnExplicitDisposableMachineFlag_AndNoRealRevit(string path)
        {
            string script = File.ReadAllText(RepoLayout.PathOf(path.Split('/')));
            Assert.Contains("$env:GITHUB_ACTIONS -ne 'true'", script);
            Assert.Contains("$env:RUNNER_ENVIRONMENT -ne 'github-hosted'", script);
            Assert.Contains("$env:RUNNER_ENVIRONMENT -eq 'self-hosted' -and $env:AICHAT_CI_DISPOSABLE_MACHINE -eq 'yes'", script);
            Assert.Contains("a real Autodesk Revit is installed on this self-hosted machine", script);
            Assert.Contains("WindowsBuiltInRole]::Administrator", script);

            int guard = script.IndexOf("if ($null -ne $refusal)", StringComparison.Ordinal);
            Assert.True(guard > script.IndexOf("AICHAT_CI_DISPOSABLE_MACHINE", StringComparison.Ordinal));
        }

        [Fact]
        public void Guide_ExistsAndIsLinkedFromReadme()
        {
            Assert.True(File.Exists(RepoLayout.PathOf("docs", "huong-dan-may-ci-rieng.md")));
            Assert.Contains("docs/huong-dan-may-ci-rieng.md", File.ReadAllText(RepoLayout.PathOf("README.md")));
            string guide = File.ReadAllText(RepoLayout.PathOf("docs", "huong-dan-may-ci-rieng.md"));
            Assert.Contains("CI_RUNNER", guide);
            Assert.Contains("CI_ALLOW_INSTALL_TESTS", guide);
            Assert.Contains("AICHAT_CI_DISPOSABLE_MACHINE", guide);
        }
    }
}
