using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Mức kiểm của CI (23/12/2026, docs/ban-giao/ci-rut-ngan.md): bước "Chọn phạm vi chạy" (build/ci-scope.ps1) chia lần đẩy
    /// thường (Revit 2024, test net48 trừ HistoryRandomTests) và lần chạy đủ (bốn đời, ba nền, toàn bộ test, bộ cài, bước
    /// nặng); đổi .github/, build.ps1 hay build/ cũng chạy đủ; file installer/ đổi thì lần đẩy thường thêm thử cài; test chập chờn chạy lượt riêng; lượt chạy không bài nào là
    /// lỗi; huỷ lần chạy cũ; giữ bộ nhớ đệm NuGet. Không bước nào bị xoá, tắt hay đổi thành "cho qua": chỉ dời lịch chạy.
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

        private const string FullBuild = "Build bốn đời Revit, đóng gói bộ cài (test ở ba job riêng)";
        private const string FrameworkTest = "Chạy toàn bộ test của một nền .NET";
        private const string InstallerBuild = "Build bốn đời Revit cho bước thử cài (file installer đổi), test net48";
        private const string NormalBuild = "Build Revit 2024, chạy test net48 (lần đẩy thường)";

        // 26/12/2026 (hai nhánh): bản chính thức của main là một bước riêng; main không ra bản -thu.
        private const string OfficialBuild = "Build bản chính thức (chỉ main), bốn đời Revit, đóng gói bộ cài";

        private const string NotOnMain = "github.ref != 'refs/heads/main'";

        private const string MarkPartial = "Đánh dấu file cài của lần chạy chưa đủ";

        private const string MarkUnverified = "Đánh dấu file cài chưa qua test (lần chạy đủ)";
        private const string RestoreNames = "Trả tên gốc cho file cài trong out/ (lần chạy đủ, sau khi lưu)";

        // Mọi bước của ci.yml trước đợt cải thiện này (ee2d4de): không được mất bước nào.
        private static readonly string[] AllStepsThatMustStay =
        {
            "Lấy mã", "Kiểm công cụ có sẵn trên máy riêng", "Cài .NET 8 và .NET 10", "Cài Node 22", "Test máy chủ quản lý thiết bị (Apps Script, Node)",
            "Bộ nhớ đệm gói NuGet", "Kiểm Inno Setup 6", "Chuẩn bị chứng thư ký số (chỉ khi có secret)",
            "Xoá chứng thư ký số tạm", "Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)",
            "Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)", "Thử cài bản cài thử (không quản lý thiết bị)",
            "Ghi chú - bước thử cài thật bị bỏ qua trên máy riêng", "Lưu file cài thử để tải về", "Lưu file cài để tải về", "Lưu bản build để tải về",
            "Thử tạo PDF của Skill vẽ (giai đoạn 5)", "Lưu kết quả thử PDF", "Chụp ảnh giao diện khung chat", "Lưu ảnh giao diện",
            "Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)", "Dọn thư mục làm việc (máy riêng)",
            FullBuild, InstallerBuild, NormalBuild, MarkPartial, OfficialBuild,
            // Job "test" (24/12/2026): mỗi nền một máy.
            "Lấy mã (máy test)", "Kiểm công cụ có sẵn trên máy test riêng", "Cài .NET 8 và .NET 10 (máy test)", "Bộ nhớ đệm gói NuGet (máy test)",
            FrameworkTest, "Lưu kết quả test của nền (trx)", "Dọn thư mục làm việc (máy test riêng)",
            // Job "publish" (24/12/2026): tên đầy đủ chỉ sau khi mọi job test xanh.
            MarkUnverified, RestoreNames, "Lấy mã (đặt tên)", "Tải bản cài thử chưa đặt tên", "Tải file cài chưa đặt tên", "Tải bản build chưa đặt tên",
            "Bỏ đuôi chưa qua test", "Lưu file cài thử bản đủ", "Lưu file cài bản đủ", "Lưu bản build bản đủ", "Dọn thư mục làm việc (máy đặt tên riêng)",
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
        [InlineData("Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)", "full")]
        [InlineData("Chuẩn bị chứng thư ký số (chỉ khi có secret)", "full")]
        [InlineData("Kiểm Inno Setup 6", "installer")]
        [InlineData("Lưu file cài thử để tải về", "installer")]
        [InlineData("Thử tạo PDF của Skill vẽ (giai đoạn 5)", "pdf")]
        [InlineData("Lưu kết quả thử PDF", "pdf")]
        [InlineData("Chụp ảnh giao diện khung chat", "ui")]
        [InlineData("Lưu ảnh giao diện", "ui")]
        [InlineData(FullBuild, "full")]
        [InlineData(OfficialBuild, "full")]
        [InlineData("Lưu file cài để tải về", "installer")]
        [InlineData("Lưu bản build để tải về", "dotnet")]
        public void EachHeavyStep_RunsOnlyWhenItsAreaIsOn_AndStaysAnOrdinaryFailingStep(string name, string area)
        {
            string step = Step(Workflow(), name);
            Assert.Contains("steps.scope.outputs." + area + " == 'true'", step);
        }

        [Fact]
        public void BuildSteps_NormalIs2024Net48_FullRunIsEverything_InstallerChangeAddsTheInstallTest()
        {
            string workflow = Workflow();

            // Lần chạy đủ: không tham số thu hẹp đời Revit hay bộ cài nào; test không chạy ở máy này mà ở job "test" (mỗi nền một
            // máy, mọi bài: xem FullRun_RunsEachFrameworkOnItsOwnMachine).
            string full = Step(workflow, FullBuild);
            Assert.Contains("if: steps.scope.outputs.full == 'true' && " + NotOnMain + "\n", full);
            Assert.Contains("run: ./build.ps1 -Configuration Release -RequireInstaller -TrialInstaller -SkipTests\n", full);

            string normal = Step(workflow, NormalBuild);
            Assert.Contains("if: steps.scope.outputs.dotnet == 'true' && steps.scope.outputs.installer != 'true'\n", normal);
            Assert.Contains("run: ./build.ps1 -Configuration Release -RevitVersions 2024 -TestFrameworks net48 -ExcludeSlowTests -SkipInstaller\n", normal);

            // Đổi installer/ ở lần đẩy thường: thử cài cần đủ bốn đời và bộ cài; test vẫn net48.
            string installer = Step(workflow, InstallerBuild);
            Assert.Contains("if: steps.scope.outputs.full != 'true' && steps.scope.outputs.installer == 'true'\n", installer);
            Assert.Contains("run: ./build.ps1 -Configuration Release -RequireInstaller -TrialInstaller -TestFrameworks net48 -ExcludeSlowTests\n", installer);

            Assert.DoesNotContain("continue-on-error", full);
            foreach (string step in new[] { normal, installer })
            {
                Assert.DoesNotContain("-SkipTests", step);
                Assert.DoesNotContain("continue-on-error", step);
            }

            // main (26/12/2026): lần đủ riêng, bản chính thức, cũng không chạy test ở máy này (job "test" chạy).
            string official = Step(workflow, OfficialBuild);
            Assert.Contains("if: steps.scope.outputs.full == 'true' && github.ref == 'refs/heads/main'\n", official);
            Assert.Contains("run: ./build.ps1 -Configuration Release -RequireInstaller -Official -SkipTests\n", official);
            Assert.DoesNotContain("continue-on-error", official);

            // Bốn bước build và một bước test của job "test" là tất cả chỗ ci.yml gọi build.ps1 (lần còn lại là -PackageOnly của bước thử ký).
            Assert.Equal(6, Regex.Matches(workflow, @"\./build\.ps1 -Configuration").Count);

            // Mặc định của build.ps1 là bản đủ: bốn đời, không thu hẹp nền, không bỏ bài chậm.
            string build = BuildScript();
            Assert.Contains("[string[]]$RevitVersions = @('2024', '2025', '2026', '2027'),", build);
            Assert.Contains("[string[]]$TestFrameworks = @(),", build);
            Assert.Contains("[switch]$ExcludeSlowTests,", build);
            Assert.Contains("$expected = @('net48', 'net8.0', 'net10.0')", build);
            Assert.Contains("<TargetFrameworks Condition=\"$([MSBuild]::IsOSPlatform('Windows')) Or '$(AllTestFrameworks)' == 'true'\">net48;net8.0;net10.0</TargetFrameworks>",
                File.ReadAllText(RepoLayout.PathOf("tests", "AIchatREVIT.Tests", "AIchatREVIT.Tests.csproj")));

            // Test Node của máy chủ quản lý thiết bị chạy mọi lần (vài giây), kể cả khi chỉ sửa server/apps-script.
            string node = Step(workflow, "Test máy chủ quản lý thiết bị (Apps Script, Node)");
            Assert.DoesNotContain("if:", node);
        }

        private static string BuildScript() => File.ReadAllText(RepoLayout.PathOf("build.ps1")).Replace("\r\n", "\n");

        // ---- Ba máy test (24/12/2026): lần đủ mỗi nền một máy, cùng lúc; lần thường vẫn một job ----

        /// <summary>Tên job → nội dung job (bỏ dòng chú thích), theo thụt đầu dòng hai dấu cách dưới "jobs:".</summary>
        private static Dictionary<string, string> Jobs(string workflow)
        {
            string body = workflow.Substring(workflow.IndexOf("\njobs:\n", StringComparison.Ordinal) + "\njobs:\n".Length);
            body = Regex.Replace(body, @"(?m)^\s*#.*\n", string.Empty);
            return Regex.Split(body, @"(?m)^  (?=\S)").Where(b => b.Length > 0).ToDictionary(b => b.Substring(0, b.IndexOf(':')), b => b);
        }

        /// <summary>Phần đầu job (trước "steps:"), đã bỏ dòng trống.</summary>
        private static string Header(string job) => Regex.Replace(job.Substring(0, job.IndexOf("\n    steps:\n", StringComparison.Ordinal) + 1), @"(?m)^\s*\n", string.Empty);

        [Fact]
        public void FullRun_RunsEachFrameworkOnItsOwnMachine()
        {
            Dictionary<string, string> jobs = Jobs(Workflow());
            Assert.Equal(new[] { "build", "publish", "test" }, jobs.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

            // Đầu job "test" khoá từng chữ: chỉ lần đủ, matrix đúng ba nền (không include / exclude / max-parallel), một nền đỏ
            // không huỷ nền khác, không continue-on-error.
            const string env = "    env:\n      DOTNET_CLI_TELEMETRY_OPTOUT: '1'\n      DOTNET_NOLOGO: '1'\n      DOTNET_SKIP_FIRST_TIME_EXPERIENCE: '1'\n";
            Assert.Equal(
                "test:\n    name: Test ${{ matrix.framework }} (Windows)\n    needs: build\n"
                + "    if: ${{ !cancelled() && needs.build.outputs.full == 'true' }}\n    runs-on: ${{ vars.CI_RUNNER || 'windows-latest' }}\n"
                + "    timeout-minutes: 45\n    strategy:\n      fail-fast: false\n      matrix:\n        framework: ['net48', 'net8.0', 'net10.0']\n" + env,
                Header(jobs["test"]));
            Assert.Contains("    outputs:\n      full: ${{ steps.scope.outputs.full }}\n", Header(jobs["build"]));
            Assert.DoesNotContain("strategy:", jobs["build"]);

            // Ba nền của matrix đúng bằng ba nền của build.ps1 (dự án test được khoá ở BuildSteps_…).
            Assert.Contains("$expected = @('net48', 'net8.0', 'net10.0')", BuildScript());

            // Mỗi máy test chạy đúng một nền, một lần, không bộ lọc hay công tắc thu hẹp nào khác.
            string run = Step(Workflow(), FrameworkTest);
            Assert.Contains("        run: ./build.ps1 -Configuration Release -TestOnly -TestFrameworks ${{ matrix.framework }}\n", run);
            Assert.DoesNotContain("        if:", run);
            Assert.Single(Regex.Matches(jobs["test"], @"build\.ps1"));
            Assert.DoesNotContain("dotnet test", jobs["test"]);

            // Máy build ở lần đủ không chạy test nền nào: chỉ hai bước của lần thường còn chạy test, và không chạy khi đủ.
            Assert.DoesNotContain("dotnet test", jobs["build"]);
            Assert.DoesNotContain("-TestOnly", jobs["build"]);
            Assert.Contains("-SkipTests", Step(Workflow(), FullBuild));

            // Ba file .trx không đè nhau, và không trùng tên artifact của lần thường.
            Assert.Contains("          name: AIchatREVIT-trx-${{ github.sha }}-${{ matrix.framework }}-lan${{ github.run_attempt }}\n", jobs["test"]);
            Assert.DoesNotContain("matrix.", jobs["build"]);
        }

        [Theory]
        [InlineData("net48", "", "", true)]
        [InlineData("net8.0", "", "", true)]
        [InlineData("net10.0", "", "", true)]
        [InlineData("net8.0", "main", "", false)]
        [InlineData("net8.0", "flaky", "", false)]
        [InlineData("net10.0", "", "main", false)]
        [InlineData("net10.0", "", "flaky", false)]
        public void BuildScript_TestOnly_RunsBothPassesOfOneFramework_AndBuildsNothing(string framework, string failing, string empty, bool succeeds)
        {
            (int Exit, string Output, string[] Calls)? run = RunBuildWithFakeDotnet(TestOnlyRunner("-TestFrameworks " + framework), failing, empty);
            if (run == null)
            {
                return;
            }

            Assert.True((run.Value.Exit == 0) == succeeds, "mã thoát " + run.Value.Exit + "\n" + run.Value.Output);
            Assert.Equal(2, run.Value.Calls.Length);
            Assert.Contains("--filter Category!=Flaky ", run.Value.Calls[0]);
            Assert.Contains("--filter Category=Flaky ", run.Value.Calls[1]);
            Assert.All(run.Value.Calls, c => Assert.EndsWith("-f " + framework, c));
            Assert.DoesNotContain(">> dotnet build", run.Value.Output);
            Assert.Equal(succeeds, run.Value.Output.Contains("== Done."));
        }

        [Theory]
        [InlineData("")]
        [InlineData("-TestFrameworks net48,net8.0")]
        [InlineData("-TestFrameworks 'net48,net8.0'")]
        [InlineData("-TestFrameworks net48 -SkipTests")]
        [InlineData("-TestFrameworks net48 -PackageOnly")]
        public void BuildScript_TestOnly_RefusesAnythingButExactlyOneFramework(string arguments)
        {
            (int Exit, string Output, string[] Calls)? run = RunBuildWithFakeDotnet(TestOnlyRunner(arguments), string.Empty, string.Empty, expectCalls: false);
            if (run == null)
            {
                return;
            }

            Assert.NotEqual(0, run.Value.Exit);
            Assert.Contains("-TestOnly", run.Value.Output);
            Assert.Empty(run.Value.Calls);
        }

        [Fact]
        public void BuildScript_TestOnly_DoesNotCountResultsLeftByAnEarlierRun()
        {
            // Máy riêng chạy ba job nối tiếp trong cùng thư mục: .trx cũ không được làm một lượt rỗng trông như đã chạy.
            const string stale = "$old = Join-Path $PSScriptRoot 'out/_kiem-tra/test/main'\nNew-Item -ItemType Directory -Force -Path $old | Out-Null\n"
                + "Set-Content -LiteralPath (Join-Path $old 'old.trx') -Value '<TestRun><TestDefinitions><UnitTest storage=\"d:\\a\\release\\net48\\x.dll\" /></TestDefinitions><ResultSummary><Counters executed=\"9\" /></ResultSummary></TestRun>'\n";
            string runner = TestOnlyRunner("-TestFrameworks net48");
            int call = runner.IndexOf("& (Join-Path $PSScriptRoot 'build.ps1')", StringComparison.Ordinal);
            (int Exit, string Output, string[] Calls)? run = RunBuildWithFakeDotnet(runner.Insert(call, stale), string.Empty, "main");
            if (run == null)
            {
                return;
            }

            Assert.True(run.Value.Exit != 0, run.Value.Output);
        }

        private static string TestOnlyRunner(string arguments)
        {
            const string ordinary = "-RevitVersions 2024 -TestFrameworks net48 -ExcludeSlowTests -SkipInstaller";
            Assert.Contains(ordinary, FakeDotnetRunner);
            return FakeDotnetRunner.Replace(ordinary, "-TestOnly " + arguments);
        }

        // ---- Hai lượt test: bộ lọc bù nhau, nhóm chập chờn đúng ba bài, không bài nào bị tắt, lượt rỗng là lỗi ----

        [Fact]
        public void TestPasses_HaveComplementaryFilters_OnlyHistoryRandomIsLeftToTheFullRun_AndAnEmptyPassFails()
        {
            string build = BuildScript();
            Assert.Contains("$mainFilter = 'Category!=Flaky'\n", build);
            Assert.Contains("if ($ExcludeSlowTests) { $mainFilter += '&FullyQualifiedName!~AIchatREVIT.Tests.Chat.History.HistoryRandomTests.' }\n", build);
            Assert.Contains("@{ Name = 'flaky'; Filter = 'Category=Flaky' }", build);
            // Không chỗ nào khác sửa bộ lọc.
            Assert.Equal(2, Regex.Matches(build, @"\$mainFilter \+?=").Count);
            Assert.Single(Regex.Matches(build, "FullyQualifiedName"));
            Assert.Single(Regex.Matches(build, "'--filter'"));
            Assert.Equal("AIchatREVIT.Tests.Chat.History.HistoryRandomTests", typeof(AIchatREVIT.Tests.Chat.History.HistoryRandomTests).FullName);

            // Cả hai lượt giữ bộ phát hiện treo, ghi kết quả vào thư mục và tên file riêng.
            Assert.Contains("'--blame-hang-timeout', '5m'", build);
            Assert.Contains("$passResults = Join-Path $results $pass.Name", build);
            Assert.Contains("'--results-directory', $passResults", build);
            Assert.Contains("trx;LogFilePrefix=AIchatREVIT.Tests.$($pass.Name)", build);

            // Lượt đầu đỏ thì lượt sau vẫn chạy (lỗi gom lại, ném sau vòng lặp); mỗi lượt phải chạy ít nhất một bài.
            int loop = build.IndexOf("foreach ($pass in $passes) {", StringComparison.Ordinal);
            int check = build.IndexOf("& (Join-Path $root 'build/check-test-results.ps1') -ResultsDirectory $passResults -Framework $expected -Pass $pass.Name", StringComparison.Ordinal);
            int raise = build.IndexOf("throw \"Tests failed:", StringComparison.Ordinal);
            Assert.True(loop > 0 && check > loop && raise > check);
            Assert.DoesNotContain("throw", build.Substring(loop, raise - loop));
        }

        [Fact]
        public void FlakyGroup_IsExactlyTheThreeTestsTheOwnerApproved()
        {
            // Thêm bài vào nhóm này phải hỏi chủ dự án trước (CLAUDE.md, 23/12/2026).
            var found = new List<string>();
            Type[] types = typeof(CiScopeTests).Assembly.GetTypes();
            foreach (Type type in types)
            {
                if (HasFlakyTrait(type.GetCustomAttributesData()))
                {
                    found.Add(type.Name);
                }

                const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                found.AddRange(type.GetMethods(all).Where(m => HasFlakyTrait(m.GetCustomAttributesData())).Select(m => type.Name + "." + m.Name));
            }

            Assert.False(HasFlakyTrait(typeof(CiScopeTests).Assembly.GetCustomAttributesData()));
            Assert.Equal(new[]
            {
                "ClaudeCodeBackendTests.ToolSteps_AFailedResultIsMarkedFailed_AndNonAddinToolsAreNotSteps",
                "PreviewViewModelTests.RealGate_HostileIntents_CardStaysOneShortLinePerStep",
                "RealProcessTests.Stop_KillsWholeProcessTree",
            }, found.OrderBy(n => n, StringComparer.Ordinal).ToArray());
        }

        private static bool HasFlakyTrait(IEnumerable<CustomAttributeData> attributes) => attributes.Any(a =>
            a.AttributeType == typeof(TraitAttribute)
            && string.Equals(a.ConstructorArguments[0].Value as string, "Category", StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.ConstructorArguments[1].Value as string, "Flaky", StringComparison.OrdinalIgnoreCase));

        [Fact]
        public void NoTestIsSkippedOrTurnedOff()
        {
            var skip = new Regex(@"\bSkip\s*=");
            string[] files = Directory.GetFiles(RepoLayout.PathOf("tests"), "*.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.Empty(files.Where(f => skip.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName));
        }

        [Fact]
        public void ResultCheck_FailsAPassThatExecutedNoTestOnAnExpectedFramework()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-trx-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.NotEqual(0, CheckResults(shell, root, "net48")); // chưa có thư mục kết quả
                Directory.CreateDirectory(Path.Combine(root, "sub"));
                Assert.NotEqual(0, CheckResults(shell, root, "net48"));
                File.WriteAllText(Path.Combine(root, "a.trx"), Trx("net48", 0));
                Assert.NotEqual(0, CheckResults(shell, root, "net48"));
                File.WriteAllText(Path.Combine(root, "sub", "b.trx"), Trx("net10.0", 3));
                Assert.NotEqual(0, CheckResults(shell, root, "net48")); // nền khác chạy không tính cho net48
                Assert.Equal(0, CheckResults(shell, root, "net10.0"));
                File.WriteAllText(Path.Combine(root, "c.trx"), Trx("net48", 3));
                Assert.Equal(0, CheckResults(shell, root, "net48"));
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static string Trx(string framework, int executed) =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\">"
            + (executed > 0 ? "<TestDefinitions><UnitTest name=\"t\" storage=\"d:\\a\\bin\\release\\" + framework + "\\x.tests.dll\" /></TestDefinitions>" : string.Empty)
            + "<ResultSummary outcome=\"Completed\"><Counters total=\"" + executed + "\" executed=\"" + executed + "\" /></ResultSummary></TestRun>";

        private static int CheckResults(string shell, string directory, string framework)
        {
            var info = new ProcessStartInfo(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + RepoLayout.PathOf("build", "check-test-results.ps1")
                + "\" -ResultsDirectory \"" + directory + "\" -Framework " + framework + " -Pass p")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var process = Process.Start(info)!)
            {
                process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                Assert.True(process.WaitForExit(60000), "check-test-results.ps1 chạy quá lâu");
                return process.ExitCode;
            }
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
            Assert.Contains("- 'rvt/**-gop*'", workflow);
            Assert.Contains("- 'main'", workflow);
            Assert.Contains("paths-ignore:\n      - 'docs/**'\n      - '**/*.md'", workflow);
            Assert.Matches(new Regex(@"workflow_dispatch:\n    inputs:\n      full:\n(        .*\n)*?        type: boolean\n        default: false"), workflow);
            Assert.Contains("CI_FULL: ${{ github.event.inputs.full }}", workflow);
        }

        [Fact]
        public void NewerPush_CancelsTheOlderNormalRun_ButNeverAFullRunKnownFromBranchOrInput()
        {
            // Lần đủ (nhánh -gop, hoặc full) được thêm run_id vào nhóm nên không ai huỷ; luật nhánh phải khớp build/ci-scope.ps1.
            string workflow = Workflow();
            Assert.Contains("\nconcurrency:\n  group: ci-${{ github.ref }}${{ (github.ref == 'refs/heads/main' || (startsWith(github.ref_name, 'rvt/') && contains(github.ref_name, '-gop')) || inputs.full == true) && format('-full-{0}', github.run_id) || '' }}\n  cancel-in-progress: true\n", workflow);
            Assert.Single(Regex.Matches(workflow, "(?m)^ *concurrency:"));
            Assert.Contains("$isFinalBranch = ($Branch -like 'rvt/*-gop*')", File.ReadAllText(RepoLayout.PathOf("build", "ci-scope.ps1")));
        }

        // ---- File cài của lần chưa đủ không được trùng tên bản đủ ----

        private const string PartialSuffix = "-chi-2024-chua-du";

        private const string UnverifiedSuffix = "-chua-qua-test";

        private static readonly string[] Downloads = { "AIchatREVIT-SetupThu-", "AIchatREVIT-Setup-", "AIchatREVIT-addin-" };

        private static string[] UploadedPaths(string job) => WorkflowSteps(job).Values.Where(s => s.Contains("actions/upload-artifact"))
            .Select(s => Regex.Match(s, @"(?m)^          path: (.*)$").Groups[1].Value)
            .Where(p => !p.StartsWith("out/_kiem-tra/", StringComparison.Ordinal)).OrderBy(p => p, StringComparer.Ordinal).ToArray();

        [Fact]
        public void TheBuildJob_NeverUploadsUnderTheFullName()
        {
            Dictionary<string, string> jobs = Jobs(Workflow());
            const string expression = "${{ steps.scope.outputs.full != 'true' && '" + PartialSuffix + "' || '" + UnverifiedSuffix + "' }}";
            foreach (string artifact in Downloads)
            {
                Assert.Contains("          name: " + artifact + "${{ github.sha }}" + expression + "\n", jobs["build"]);
            }

            // Không còn chỗ tải file cài nào khác, ở job nào cũng vậy.
            Assert.Equal(new[] { "out/", "out/installer-thu/*.exe", "out/installer/*.exe" }, UploadedPaths(jobs["build"]));
            Assert.Empty(UploadedPaths(jobs["test"]));
            Assert.Equal(new[] { "out/_ban-du/addin/", "out/_ban-du/setup/*.exe", "out/_ban-du/thu/*.exe" }, UploadedPaths(jobs["publish"]));

            // Đổi tên file .exe: sau mọi bước thử cài, trước mọi bước tải lên; trả tên sau bước lưu cuối, trước bước thử ký.
            string build = jobs["build"];
            int upload = build.IndexOf("uses: actions/upload-artifact", StringComparison.Ordinal);
            foreach (string name in new[] { MarkPartial, MarkUnverified })
            {
                int mark = build.IndexOf("- name: " + name, StringComparison.Ordinal);
                Assert.True(mark > build.LastIndexOf("run: ./tests/AIchatREVIT.InstallerTest", StringComparison.Ordinal) && mark < upload, name);
            }

            Assert.Contains("run: ./build/mark-partial-installers.ps1 -OutRoot out\n", Step(Workflow(), MarkPartial));
            string unverified = Step(Workflow(), MarkUnverified);
            Assert.Contains("if: always() && steps.scope.outputs.full == 'true'\n", unverified);
            Assert.Contains("run: ./build/mark-unverified.ps1 -Path out\n", unverified);
            Assert.DoesNotContain("continue-on-error", unverified);
            string restore = Step(Workflow(), RestoreNames);
            Assert.Contains("run: ./build/mark-unverified.ps1 -Path out -Restore\n", restore);
            int back = build.IndexOf("- name: " + RestoreNames, StringComparison.Ordinal);
            Assert.True(back > build.IndexOf("name: AIchatREVIT-addin-", StringComparison.Ordinal));
            Assert.True(back < build.IndexOf("- name: Thử bước ký bằng chứng thư tự ký", StringComparison.Ordinal));
        }

        [Fact]
        public void FullNames_AppearOnlyAfterEveryOtherJobOfTheRunIsGreen()
        {
            string workflow = Workflow();
            Dictionary<string, string> jobs = Jobs(workflow);
            string publish = jobs["publish"];

            // "needs" phải gồm mọi job khác (thêm job test mới mà quên ở đây là đỏ).
            string needs = Regex.Match(publish, @"(?m)^    needs: \[(.*)\]$").Groups[1].Value;
            Assert.Equal(jobs.Keys.Where(k => k != "publish").OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                needs.Split(',').Select(n => n.Trim()).OrderBy(n => n, StringComparer.Ordinal).ToArray());

            // Đầu job khoá từng chữ: không always() / !cancelled() / failure(), không continue-on-error.
            Assert.Equal(
                "publish:\n    name: Đặt tên bản đủ (Windows)\n    needs: [build, test]\n    if: ${{ needs.build.outputs.full == 'true' }}\n"
                + "    runs-on: ${{ vars.CI_RUNNER || 'windows-latest' }}\n    timeout-minutes: 30\n",
                Header(publish));
            Assert.DoesNotContain("continue-on-error", publish);
            foreach (KeyValuePair<string, string> step in WorkflowSteps(publish))
            {
                // Bước nào cũng chạy theo mặc định (bước trước đỏ thì dừng); chỉ bước dọn máy riêng có điều kiện, và hai bước của
                // bản -thu bị bỏ trên main (main không ra bản -thu) với đúng một điều kiện, không có hàm trạng thái.
                if (step.Key == "Tải bản cài thử chưa đặt tên" || step.Key == "Lưu file cài thử bản đủ")
                {
                    Assert.Equal(NotOnMain, Regex.Match(step.Value, @"(?m)^        if: (.*)$").Groups[1].Value);
                    continue;
                }

                Assert.Equal(step.Key == "Dọn thư mục làm việc (máy đặt tên riêng)", step.Value.Contains("        if:"));
            }

            // Tên đầy đủ (không đuôi) chỉ có ở job này, mỗi tên đúng một lần, thiếu file là đỏ.
            foreach (string artifact in Downloads)
            {
                // main = bản chính thức mang tên khác (26/12/2026), để không lấy nhầm bản chưa nối của nhánh rvt/….
                string line = "          name: " + FullName(artifact) + "\n";
                Assert.Single(Regex.Matches(workflow, Regex.Escape(line)));
                Assert.Contains(line, publish);
                Assert.Contains("          name: " + artifact + "${{ github.sha }}" + UnverifiedSuffix + "\n", publish);
            }

            Assert.Equal(3, Regex.Matches(publish, "if-no-files-found: error\n").Count);
            string rename = Step(workflow, "Bỏ đuôi chưa qua test");
            foreach (string folder in new[] { "thu", "setup", "addin" })
            {
                Assert.Contains("./build/mark-unverified.ps1 -Path out/_ban-du/" + folder + " -Restore\n", rename);
            }
        }

        private static string FullName(string download) => download switch
        {
            "AIchatREVIT-Setup-" => "AIchatREVIT-${{ github.ref == 'refs/heads/main' && 'ChinhThuc' || 'Setup' }}-${{ github.sha }}",
            "AIchatREVIT-addin-" => "AIchatREVIT-addin-${{ github.ref == 'refs/heads/main' && 'ChinhThuc-' || '' }}${{ github.sha }}",
            _ => download + "${{ github.sha }}",
        };

        [Fact]
        public void UnverifiedFiles_AreRenamed_AndRestoredExactly()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-unverified-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "installer"));
                Directory.CreateDirectory(Path.Combine(root, "installer-thu"));
                Directory.CreateDirectory(Path.Combine(root, "Revit2024"));
                string[] original = { "Revit2024/AIchatREVIT.dll", "installer-thu/AIchatREVIT-Setup-1.2.3-thu.exe", "installer/AIchatREVIT-Setup-1.2.3.exe", "installer/latest.json" };
                foreach (string name in original)
                {
                    File.WriteAllText(Path.Combine(root, name), name);
                }

                string[] Files() => Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                    .Select(f => f.Substring(root.Length + 1).Replace('\\', '/')).OrderBy(n => n, StringComparer.Ordinal).ToArray();

                Assert.NotEqual(0, MarkUnverifiedRun(shell, root, restore: true)); // chưa có file nào mang đuôi
                for (int i = 0; i < 2; i++) // chạy lại không nối đuôi hai lần
                {
                    Assert.Equal(0, MarkUnverifiedRun(shell, root, restore: false));
                }

                Assert.Equal(new[]
                {
                    "Revit2024/AIchatREVIT.dll", "installer-thu/AIchatREVIT-Setup-1.2.3-thu-chua-qua-test.exe",
                    "installer/AIchatREVIT-Setup-1.2.3-chua-qua-test.exe", "installer/latest-chua-qua-test.json",
                }, Files());
                Assert.Equal(0, MarkUnverifiedRun(shell, root, restore: true));
                Assert.Equal(original, Files());
                Assert.All(original, name => Assert.Equal(name, File.ReadAllText(Path.Combine(root, name))));

                string missing = Path.Combine(root, "khong-co");
                Assert.Equal(0, MarkUnverifiedRun(shell, missing, restore: false)); // build đỏ sớm: không có gì để đánh dấu
                Assert.NotEqual(0, MarkUnverifiedRun(shell, missing, restore: true));
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static int MarkUnverifiedRun(string shell, string path, bool restore)
        {
            var info = new ProcessStartInfo(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + RepoLayout.PathOf("build", "mark-unverified.ps1")
                + "\" -Path \"" + path + "\"" + (restore ? " -Restore" : string.Empty))
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var process = Process.Start(info)!)
            {
                process.StandardOutput.ReadToEnd();
                process.StandardError.ReadToEnd();
                Assert.True(process.WaitForExit(60000), "mark-unverified.ps1 chạy quá lâu");
                return process.ExitCode;
            }
        }

        [Fact]
        public void TestResults_AreUploadedOnEveryRun_TrxFilesOnly()
        {
            string step = Step(Workflow(), "Lưu kết quả test (trx)");
            string perFramework = Step(Workflow(), "Lưu kết quả test của nền (trx)");
            Assert.Contains("if: always()\n", perFramework);
            Assert.Contains("          path: out/_kiem-tra/test/**/*.trx\n", perFramework);
            Assert.Contains("uses: actions/upload-artifact@v4\n", step);
            Assert.Contains("          name: AIchatREVIT-trx-${{ github.sha }}-lan${{ github.run_attempt }}\n", step);
            // Chỉ .trx, đúng thư mục build.ps1 ghi (--results-directory): không kéo theo file khác.
            Assert.Contains("          path: out/_kiem-tra/test/**/*.trx\n", step);
            string build = File.ReadAllText(RepoLayout.PathOf("build.ps1"));
            Assert.Contains("$results = Join-Path $out '_kiem-tra/test'", build);
        }

        [Fact]
        public void PartialInstallerFiles_AreRenamed_AndTheReleaseFileIsRemoved()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-partial-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "installer"));
                Directory.CreateDirectory(Path.Combine(root, "installer-thu"));
                foreach (string name in new[] { "installer/AIchatREVIT-Setup-1.2.3.exe", "installer/latest.json", "installer-thu/AIchatREVIT-Setup-1.2.3-thu.exe" })
                {
                    File.WriteAllText(Path.Combine(root, name), "x");
                }

                for (int i = 0; i < 2; i++) // chạy lại không nối hậu tố hai lần
                {
                    var info = new ProcessStartInfo(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + RepoLayout.PathOf("build", "mark-partial-installers.ps1") + "\" -OutRoot \"" + root + "\"")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                    };
                    using (var process = Process.Start(info)!)
                    {
                        process.StandardOutput.ReadToEnd();
                        string errors = process.StandardError.ReadToEnd();
                        Assert.True(process.WaitForExit(60000));
                        Assert.True(process.ExitCode == 0, errors);
                    }
                }

                Assert.Equal(
                    new[] { "AIchatREVIT-Setup-1.2.3-chi-2024-chua-du.exe", "AIchatREVIT-Setup-1.2.3-thu-chi-2024-chua-du.exe" },
                    Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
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

        // ---- Không nới lỏng lặng lẽ: điều kiện của từng bước và chỗ được phép bỏ qua lỗi bị khoá từng chữ ----

        private const string StandardUserGate = "(runner.environment == 'github-hosted' || vars.CI_ALLOW_INSTALL_TESTS == 'true')";

        [Fact]
        public void EveryStepCondition_IsExactlyTheExpectedOne()
        {
            var expected = new Dictionary<string, string>
            {
                ["Lấy mã"] = "",
                ["Chọn phạm vi chạy"] = "",
                ["Kiểm công cụ có sẵn trên máy riêng"] = "runner.environment == 'self-hosted'",
                ["Cài .NET 8 và .NET 10"] = "runner.environment == 'github-hosted' && steps.scope.outputs.dotnet == 'true'",
                ["Cài Node 22"] = "runner.environment == 'github-hosted'",
                ["Test máy chủ quản lý thiết bị (Apps Script, Node)"] = "",
                ["Bộ nhớ đệm gói NuGet"] = "runner.environment == 'github-hosted' && steps.scope.outputs.dotnet == 'true'",
                ["Kiểm Inno Setup 6"] = "steps.scope.outputs.installer == 'true'",
                ["Chuẩn bị chứng thư ký số (chỉ khi có secret)"] = "steps.scope.outputs.full == 'true'",
                [FullBuild] = "steps.scope.outputs.full == 'true' && " + NotOnMain,
                [OfficialBuild] = "steps.scope.outputs.full == 'true' && github.ref == 'refs/heads/main'",
                [InstallerBuild] = "steps.scope.outputs.full != 'true' && steps.scope.outputs.installer == 'true'",
                [NormalBuild] = "steps.scope.outputs.dotnet == 'true' && steps.scope.outputs.installer != 'true'",
                ["Xoá chứng thư ký số tạm"] = "always() && steps.scope.outputs.full == 'true'",
                ["Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)"] = "success() && steps.scope.outputs.installer == 'true' && " + StandardUserGate,
                ["Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)"] = "success() && steps.scope.outputs.installer == 'true' && " + StandardUserGate,
                ["Thử cài bản cài thử (không quản lý thiết bị)"] = "success() && steps.scope.outputs.installer == 'true' && " + StandardUserGate + " && " + NotOnMain,
                ["Ghi chú - bước thử cài thật bị bỏ qua trên máy riêng"] = "success() && steps.scope.outputs.installer == 'true' && runner.environment == 'self-hosted' && vars.CI_ALLOW_INSTALL_TESTS != 'true'",
                [MarkPartial] = "always() && steps.scope.outputs.full != 'true' && steps.scope.outputs.installer == 'true'",
                ["Lưu kết quả test (trx)"] = "always() && steps.scope.outputs.dotnet == 'true' && steps.scope.outputs.full != 'true'",
                ["Lưu file cài thử để tải về"] = "always() && steps.scope.outputs.installer == 'true' && " + NotOnMain,
                ["Lưu file cài để tải về"] = "always() && steps.scope.outputs.installer == 'true'",
                ["Lưu bản build để tải về"] = "always() && steps.scope.outputs.dotnet == 'true'",
                ["Thử tạo PDF của Skill vẽ (giai đoạn 5)"] = "success() && steps.scope.outputs.pdf == 'true'",
                ["Lưu kết quả thử PDF"] = "always() && steps.scope.outputs.pdf == 'true'",
                ["Chụp ảnh giao diện khung chat"] = "${{ !cancelled() && steps.scope.outputs.ui == 'true' }}",
                ["Lưu ảnh giao diện"] = "always() && steps.scope.outputs.ui == 'true'",
                ["Thử bước ký bằng chứng thư tự ký (sinh lúc chạy, không lưu)"] = "success() && steps.scope.outputs.full == 'true'",
                ["Dọn thư mục làm việc (máy riêng)"] = "always() && runner.environment == 'self-hosted'",
                ["Lấy mã (máy test)"] = "",
                ["Kiểm công cụ có sẵn trên máy test riêng"] = "runner.environment == 'self-hosted'",
                ["Cài .NET 8 và .NET 10 (máy test)"] = "runner.environment == 'github-hosted'",
                ["Bộ nhớ đệm gói NuGet (máy test)"] = "runner.environment == 'github-hosted'",
                [FrameworkTest] = "",
                ["Lưu kết quả test của nền (trx)"] = "always()",
                ["Dọn thư mục làm việc (máy test riêng)"] = "always() && runner.environment == 'self-hosted'",
                [MarkUnverified] = "always() && steps.scope.outputs.full == 'true'",
                [RestoreNames] = "success() && steps.scope.outputs.full == 'true'",
                ["Lấy mã (đặt tên)"] = "",
                ["Tải bản cài thử chưa đặt tên"] = NotOnMain,
                ["Tải file cài chưa đặt tên"] = "",
                ["Tải bản build chưa đặt tên"] = "",
                ["Bỏ đuôi chưa qua test"] = "",
                ["Lưu file cài thử bản đủ"] = NotOnMain,
                ["Lưu file cài bản đủ"] = "",
                ["Lưu bản build bản đủ"] = "",
                ["Dọn thư mục làm việc (máy đặt tên riêng)"] = "always() && runner.environment == 'self-hosted'",
            };

            string workflow = Workflow();
            var actual = WorkflowSteps(workflow).ToDictionary(s => s.Key, s => Regex.Match(s.Value, @"(?m)^        if: (.*)$").Groups[1].Value);
            Assert.Equal(expected.OrderBy(p => p.Key, StringComparer.Ordinal), actual.OrderBy(p => p.Key, StringComparer.Ordinal));
            // Không có bước không tên; điều kiện ở cấp job chỉ của "test" và "publish" (FullRun_RunsEachFrameworkOnItsOwnMachine,
            // FullNames_AppearOnlyAfterEveryOtherJobOfTheRunIsGreen).
            Assert.Equal(expected.Count, Jobs(workflow).Values.Sum(job => Regex.Matches(job.Substring(job.IndexOf("\n    steps:\n", StringComparison.Ordinal)), @"(?m)^      - ").Count));
            Assert.Equal(new[] { "publish", "test" }, Jobs(workflow).Where(j => Regex.IsMatch(j.Value, @"(?m)^    if:")).Select(j => j.Key).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            Assert.Equal(2, Regex.Matches(workflow, @"(?m)^    if:").Count);
            Assert.DoesNotMatch(@"(?m)^    if:", Jobs(workflow)["build"]);
        }

        [Fact]
        public void ContinueOnError_IsOnlyOnTheThreeInformationalSteps()
        {
            string workflow = Regex.Replace(Workflow(), @"(?m)^\s*#.*$", string.Empty);
            Assert.Equal(new[]
            {
                "Chụp ảnh giao diện khung chat",
                "Thử mở cổng 127.0.0.1 bằng tài khoản thường (câu hỏi kỹ thuật a)",
                "Thử tạo PDF của Skill vẽ (giai đoạn 5)",
            }, WorkflowSteps(workflow).Where(s => s.Value.Contains("continue-on-error")).Select(s => s.Key).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            // Ba chỗ đó là tất cả: không có ở cấp job hay chỗ nào khác.
            Assert.Equal(3, Regex.Matches(workflow, "continue-on-error").Count);
        }

        private static Dictionary<string, string> WorkflowSteps(string workflow) =>
            Regex.Split(workflow, @"(?m)^      - name: ").Skip(1).ToDictionary(
                block => block.Substring(0, block.IndexOf('\n')),
                block => block);

        // ---- Đoạn chạy test của build.ps1 chạy thật, với "dotnet" giả ----

        [Theory]
        [InlineData("", "", true)]
        [InlineData("main", "", false)]
        [InlineData("flaky", "", false)]
        [InlineData("", "main", false)]
        [InlineData("", "flaky", false)]
        public void BuildScript_FailsWhenAPassFailsOrRunsNothing_AndAlwaysRunsBothPasses(string failingPass, string emptyPass, bool succeeds)
        {
            (int Exit, string Output, string[] Calls)? run = RunBuildWithFakeDotnet(FakeDotnetRunner, failingPass, emptyPass);
            if (run == null)
            {
                return;
            }

            (int exit, string output, string[] calls) = run.Value;
            Assert.True((exit == 0) == succeeds, "mã thoát " + exit + "\n" + output);
            Assert.Equal(2, calls.Length);
            Assert.Contains("--filter Category!=Flaky&FullyQualifiedName!~AIchatREVIT.Tests.Chat.History.HistoryRandomTests. ", calls[0]);
            Assert.Contains("--filter Category=Flaky ", calls[1]);
            Assert.All(calls, c => Assert.EndsWith("-f net48", c));
            Assert.Equal(succeeds, output.Contains("== Done."));
        }

        /// <summary>Chạy build.ps1 thật trong một kho tạm với "dotnet" giả; null khi máy không có PowerShell.</summary>
        private static (int Exit, string Output, string[] Calls)? RunBuildWithFakeDotnet(string runner, string failing, string empty, bool expectCalls = true)
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return null;
            }

            string repo = Path.Combine(Path.GetTempPath(), "aichat-build-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(repo, "build"));
                File.Copy(RepoLayout.PathOf("build.ps1"), Path.Combine(repo, "build.ps1"));
                File.Copy(RepoLayout.PathOf("build", "check-test-results.ps1"), Path.Combine(repo, "build", "check-test-results.ps1"));
                File.WriteAllText(Path.Combine(repo, "run.ps1"), runner);
                Git(repo, "init", "-q");

                var info = new ProcessStartInfo(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + Path.Combine(repo, "run.ps1") + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = repo,
                };
                info.EnvironmentVariables["FAKE_FAIL"] = failing;
                info.EnvironmentVariables["FAKE_EMPTY"] = empty;
                string output;
                int exit;
                using (var process = Process.Start(info)!)
                {
                    System.Threading.Tasks.Task<string> errors = process.StandardError.ReadToEndAsync();
                    output = process.StandardOutput.ReadToEnd();
                    Assert.True(process.WaitForExit(120000), "build.ps1 chạy quá lâu");
                    output += errors.Result;
                    exit = process.ExitCode;
                }

                string log = Path.Combine(repo, "calls.txt");
                Assert.True(!expectCalls || File.Exists(log), "dotnet không được gọi\n" + output);
                string[] calls = !File.Exists(log) ? Array.Empty<string>() : File.ReadAllLines(log).Where(l => l.StartsWith("test ", StringComparison.Ordinal)).ToArray();
                return (exit, output, calls);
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

        /// <summary>Hàm "dotnet" đứng trước chương trình thật: dựng file add-in giả, ghi .trx, đặt mã thoát theo biến môi trường.</summary>
        private const string FakeDotnetRunner = @"
$ErrorActionPreference = 'Stop'
function global:dotnet {
    $line = $args -join ' '
    Add-Content -LiteralPath (Join-Path $PSScriptRoot 'calls.txt') -Value $line
    $global:LASTEXITCODE = 0
    if ($args[0] -eq 'build') {
        $version = [regex]::Match($line, 'RevitVersion=(\d+)').Groups[1].Value
        $dir = Join-Path $PSScriptRoot ""out/Revit$version""
        New-Item -ItemType Directory -Force -Path (Join-Path $dir 'AIchatREVIT/skills/x') | Out-Null
        foreach ($name in @('AIchatREVIT.addin', 'AIchatREVIT/AIchatREVIT.Addin.dll', 'AIchatREVIT/skills/x/SKILL.md')) {
            Set-Content -LiteralPath (Join-Path $dir $name) -Value 'x'
        }
        return
    }
    $results = $args[[array]::IndexOf($args, '--results-directory') + 1]
    $pass = Split-Path -Leaf $results
    New-Item -ItemType Directory -Force -Path $results | Out-Null
    $framework = $args[[array]::IndexOf($args, '-f') + 1]
    $names = @($pass, ""$pass $framework"")
    $count = 3
    $definitions = '<TestDefinitions><UnitTest name=""t"" storage=""d:\a\bin\release\' + $framework + '\x.tests.dll"" /></TestDefinitions>'
    if ($names -contains $env:FAKE_EMPTY) { $count = 0; $definitions = '' }
    Set-Content -LiteralPath (Join-Path $results ""$framework.trx"") -Value ""<TestRun>$definitions<ResultSummary><Counters executed=`""$count`"" /></ResultSummary></TestRun>""
    if ($names -contains $env:FAKE_FAIL) { $global:LASTEXITCODE = 1 }
}
& (Join-Path $PSScriptRoot 'build.ps1') -RevitVersions 2024 -TestFrameworks net48 -ExcludeSlowTests -SkipInstaller
";

        // ---- Từng nền một (23/12/2026): một lệnh gộp ba nền làm nghẽn máy CI ----

        [Fact]
        public void BuildScript_NeverTestsAllFrameworksInOneCall_AndRunsNet48First()
        {
            string build = BuildScript();
            // Mặc định và -TestFrameworks đi cùng một đường: mỗi nền một lệnh "dotnet test -f", không có lệnh nào thiếu -f.
            Assert.Contains("\n    $runs = @($expected)\n", build);
            Assert.Single(Regex.Matches(build, @"\$runs\s*="));
            Assert.DoesNotContain("@('')", build);
            Assert.Contains("foreach ($framework in $runs) {", build);
            Assert.Contains("\n            $testArguments += @('-f', $framework)\n", build);
            Assert.Single(Regex.Matches(build, @"Invoke-Dotnet \$testArguments"));
            // Thứ tự khi không truyền tham số: net48 trước (Windows).
            Assert.Contains("$expected = @('net48', 'net8.0', 'net10.0')", build);
            // Lần lượt thật: không chạy nền, không chạy song song.
            Assert.DoesNotMatch("(?i)Start-Job|Start-ThreadJob|Start-Process|-Parallel|-AsJob", build);
        }

        [Theory]
        [InlineData("", "", true)]
        [InlineData("main first", "", false)]
        [InlineData("main last", "", false)]
        [InlineData("flaky first", "", false)]
        [InlineData("", "main last", false)]
        public void BuildScript_FullRun_RunsEveryFrameworkInOrder_EvenAfterARedOne(string failing, string empty, bool succeeds)
        {
            // Đúng $expected của build.ps1: Windows ba nền, máy khác chỉ net10.0.
            string[] frameworks = Path.DirectorySeparatorChar == '\\' ? new[] { "net48", "net8.0", "net10.0" } : new[] { "net10.0" };
            string Named(string value) => value.Replace("first", frameworks[0]).Replace("last", frameworks[frameworks.Length - 1]);
            const string narrowed = " -TestFrameworks net48 -ExcludeSlowTests";
            Assert.Contains(narrowed, FakeDotnetRunner);

            (int Exit, string Output, string[] Calls)? run = RunBuildWithFakeDotnet(FakeDotnetRunner.Replace(narrowed, string.Empty), Named(failing), Named(empty));
            if (run == null)
            {
                return;
            }

            Assert.True((run.Value.Exit == 0) == succeeds, "mã thoát " + run.Value.Exit + "\n" + run.Value.Output);
            Assert.Equal(
                new[] { "Category!=Flaky", "Category=Flaky" }.SelectMany(filter => frameworks.Select(f => filter + " " + f)),
                run.Value.Calls.Select(c => Regex.Match(c, @"--filter (\S+) ").Groups[1].Value + " " + Regex.Match(c, @" -f (\S+)$").Groups[1].Value));
            Assert.Equal(succeeds, run.Value.Output.Contains("== Done."));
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

        private static void AssertScope(Dictionary<string, string>? scope, bool dotnet, bool installer, bool full)
        {
            if (scope == null)
            {
                return; // không có PowerShell
            }

            // ui và pdf chỉ chạy ở lần chạy đủ.
            Assert.Equal(new[] { dotnet, installer, full, full, full },
                new[] { scope["dotnet"] == "true", scope["installer"] == "true", scope["full"] == "true", scope["ui"] == "true", scope["pdf"] == "true" });
        }

        [Fact]
        public void Scope_OrdinaryChange_BuildsAndTests_ButNoHeavyStep()
        {
            AssertScope(Run("rvt/x-test", files: new[] { "src/AIchatREVIT.Agent/Foo.cs", "tests/AIchatREVIT.Tests/FooTests.cs", "docs/ban-giao/x.md" }), true, false, false);
        }

        [Fact]
        public void Scope_OnlyAppsScript_RunsNodeTestsOnly()
        {
            AssertScope(Run("rvt/x-test", files: new[] { "server/apps-script/Code.js", "server/apps-script/test/a.test.js" }), false, false, false);
            AssertScope(Run("rvt/x-test", files: new[] { "server/apps-script/Code.js", "docs/quan-ly-thiet-bi/x.md", "README.md" }), false, false, false);
        }

        [Fact]
        public void Scope_AppsScriptMixedWithDotnet_RunsEverythingOrdinary()
        {
            AssertScope(Run("rvt/x-test", files: new[] { "server/apps-script/Code.js", "src/AIchatREVIT.Device/DeviceService.cs" }), true, false, false);
        }

        [Theory]
        [InlineData("installer/AIchatREVIT.iss", true)]
        [InlineData("installer/sign.ps1", true)]
        [InlineData("tests/AIchatREVIT.InstallerTest/test-installer.ps1", false)]
        [InlineData("tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1", false)]
        [InlineData("src/AIchatREVIT.Chat/Views/ChatView.xaml", false)]
        [InlineData("tests/AIchatREVIT.UiSnapshot/Program.cs", false)]
        [InlineData("tests/AIchatREVIT.PdfProbe/Program.cs", false)]
        [InlineData("src/AIchatREVIT.Skills/XpsPdfRenderer.cs", false)]
        [InlineData("src/AIchatREVIT.Addin/build.ps1", false)]
        [InlineData("tests/build/x.cs", false)]
        [InlineData("Directory.Build.props", false)]
        [InlineData("src/AIchatREVIT.Addin/DefaultSkills/x/SKILL.txt", false)]
        public void Scope_OnlyTheInstallerFolderTurnsTheInstallTestOnInANormalRun(string file, bool installer)
        {
            AssertScope(Run("rvt/x-test", files: new[] { file }), true, installer, false);
        }

        [Theory]
        [InlineData(".github/workflows/ci.yml")]
        [InlineData("build.ps1")]
        [InlineData("build/ci-scope.ps1")]
        [InlineData("build/check-test-results.ps1")]
        [InlineData("build/Revit.props")]
        public void Scope_ChangingTheCiOrBuildMachinery_StartsAFullRun(string file)
        {
            AssertScope(Run("rvt/x-test", files: new[] { file }), true, true, true);
            // Lẫn với file khác, kể cả installer/, vẫn là chạy đủ.
            AssertScope(Run("rvt/x-test", files: new[] { "src/AIchatREVIT.Agent/Foo.cs", "installer/sign.ps1", file }), true, true, true);
        }

        [Fact]
        public void Scope_AFullRunFromCiFiles_WarnsThatANewerPushCancelsIt()
        {
            if (FindPowerShell() == null)
            {
                return;
            }

            string summary = Path.Combine(Path.GetTempPath(), "aichat-scope-warn-" + Guid.NewGuid().ToString("N") + ".md");
            try
            {
                Run("rvt/x-test", files: new[] { "build.ps1" }, summary: summary);
                Assert.Contains("a newer push to this branch CANCELS it", File.ReadAllText(summary));
                File.Delete(summary);
                Run("rvt/x-gop-test", files: new[] { "build.ps1" }, summary: summary);
                Assert.DoesNotContain("CANCELS", File.ReadAllText(summary));
            }
            finally
            {
                if (File.Exists(summary))
                {
                    File.Delete(summary);
                }
            }
        }

        [Fact]
        public void Scope_FullRuns_TurnEverythingOn()
        {
            AssertScope(Run("rvt/lv1-gop-1", files: new[] { "README.md" }), true, true, true);
            AssertScope(Run("rvt/doi-moi-gop-2", files: new[] { "src/AIchatREVIT.Agent/Foo.cs" }), true, true, true);
            AssertScope(Run("rvt/x-test", eventName: "workflow_dispatch", full: "true"), true, true, true);
            // Chạy tay không đánh dấu full: mức thường.
            AssertScope(Run("rvt/x-test", eventName: "workflow_dispatch", full: "false"), true, false, false);
            AssertScope(Run("rvt/x-test", eventName: "workflow_dispatch", full: string.Empty), true, false, false);
        }

        [Fact]
        public void Scope_WhenChangedFilesAreUnknown_TheRunIsNormal()
        {
            // Lần đẩy nhánh mới (before toàn số 0), before trống: mức thường (có cảnh báo trong log). Danh sách rỗng cũng vậy.
            AssertScope(Run("rvt/x-test", before: new string('0', 40)), true, false, false);
            AssertScope(Run("rvt/x-test", before: string.Empty), true, false, false);
            AssertScope(Run("rvt/x-test", files: new string[0]), true, false, false);
            Assert.Contains("an installer/ change was NOT detected", File.ReadAllText(RepoLayout.PathOf("build", "ci-scope.ps1")));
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
                Assert.Contains("MOVED TO A FULL RUN (not a pass)", text);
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
                AssertScope(Run("rvt/x-test", before: before, workDir: repo), false, false, false);

                File.WriteAllText(Path.Combine(repo, "installer", "Hướng dẫn cài.txt"), "2");
                Git(repo, "-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qam", "installer");
                AssertScope(Run("rvt/x-test", before: before, workDir: repo), true, true, false);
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
