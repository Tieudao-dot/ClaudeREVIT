using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Device;
using AIchatREVIT.Tests.Device;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Mô hình hai nhánh (26/12/2026, docs/ban-giao/hai-nhanh.md): nhánh rvt/… ra bản chưa nối máy chủ; bản chính thức chỉ build từ
    /// main, link web app và khoá công khai đến từ GitHub Actions Secrets, nhúng vào DLL lúc build. Khoá dùng ở đây sinh lúc chạy,
    /// link là link giả.
    /// </summary>
    public sealed class HaiNhanhTests
    {
        private const string ResourceName = "AIchatREVIT.Device.server-config";

        private const string OfficialStep = "Build bản chính thức (chỉ main), bốn đời Revit, đóng gói bộ cài";

        // ---------------- Mã trong repo và cách add-in đọc ----------------

        [Fact]
        public void TheThreeSettingsInTheRepo_AreAlwaysEmpty_AndTheTestBuildIsNotConnected()
        {
            string code = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Device", "DeviceServerSettings.cs"));
            Assert.Contains("public const string WebAppUrl = \"\";", code);
            Assert.Contains("public const string PublicKeyJson = \"\"\" \"\"\";", code);
            Assert.Contains("public const string ReleaseRepository = \"\";", code);
            Assert.False(DeviceServerConfig.Default.IsConnected);
            Assert.Null(typeof(DeviceServerConfig).Assembly.GetManifestResourceInfo(ResourceName));
        }

        [Fact]
        public void TheResourceName_IsTheSameInTheCode_TheProject_AndTheBuildScript()
        {
            Assert.Equal(ResourceName, DeviceServerSettings.BuildResourceName);
            string project = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Device", "AIchatREVIT.Device.csproj"));
            Assert.Contains("LogicalName=\"" + ResourceName + "\"", project);
            Assert.Contains("'" + ResourceName + "'", File.ReadAllText(RepoLayout.PathOf("build.ps1")));
            // Dự án không đọc hai secret: MSBuild chỉ cầm đường dẫn file tạm, không cầm giá trị.
            Assert.DoesNotContain("$(AICHAT_WEBAPP_URL", project);
            Assert.DoesNotContain("$(AICHAT_PUBLIC_KEY", project);
        }

        [Fact]
        public void TheEmbeddedText_IsReadAsLinkThenKey_AndAWrongOneIsNotUsed()
        {
            using (var key = new TestKey())
            {
                DeviceServerConfig config = DeviceServerConfig.FromBuildText(DeviceTestKit.WebAppUrl + "\r\n" + key.PublicKeyJson + "\r\n");
                Assert.True(config.IsConnected, config.Problem.ToString());
                Assert.Equal(DeviceTestKit.WebAppUrl, config.WebApp!.AbsoluteUri);
                Assert.Equal(key.PublicKey.Fingerprint, config.PublicKey!.Fingerprint);

                Assert.Equal(DeviceConfigProblem.BadPublicKey, DeviceServerConfig.FromBuildText(DeviceTestKit.WebAppUrl).Problem);
                Assert.Equal(DeviceConfigProblem.BadWebAppUrl, DeviceServerConfig.FromBuildText(key.PublicKeyJson + "\n" + DeviceTestKit.WebAppUrl).Problem);
            }
        }

        /// <summary>
        /// Build thật project Device (bản sao trong thư mục tạm, cùng obj qua các lần) như build.ps1 làm: có file cấu hình thì DLL mang
        /// đúng giá trị; bỏ biến rồi build lại trên obj cũ thì DLL không còn giá trị; đổi file thì đổi theo. Sau đó chạy script kiểm
        /// DLL đã build (build/check-server-config.ps1).
        /// </summary>
        [Fact]
        public void BuiltAddin_CarriesExactlyTheValuesOfThatBuild_AndForgetsThemOnTheNextOne()
        {
            string root = Path.Combine(Path.GetTempPath(), "aichat-hai-nhanh-" + Guid.NewGuid().ToString("N"));
            try
            {
                CopySources(RepoLayout.PathOf("src", "AIchatREVIT.Device"), Path.Combine(root, "src", "AIchatREVIT.Device"));
                CopySources(RepoLayout.PathOf("src", "AIchatREVIT.Json"), Path.Combine(root, "src", "AIchatREVIT.Json"));
                File.Copy(RepoLayout.PathOf("Directory.Build.props"), Path.Combine(root, "Directory.Build.props"));
                File.Copy(RepoLayout.PathOf("global.json"), Path.Combine(root, "global.json"));
                string outDir = Path.Combine(root, "out", "Revit0000", "AIchatREVIT");

                using (var first = new TestKey())
                using (var second = new TestKey())
                {
                    string firstFile = Write(root, "mot.txt", DeviceTestKit.WebAppUrl, first.PublicKeyJson);
                    Build(root, outDir, null);
                    Assert.False(Default(outDir).Connected);

                    Build(root, outDir, firstFile);
                    Assert.Equal((true, DeviceTestKit.WebAppUrl, first.PublicKey.Fingerprint), Default(outDir));
                    string? shell = FindPowerShell();
                    if (shell != null)
                    {
                        (int exit, string output) = CheckDll(shell, root, outDir, firstFile);
                        Assert.True(exit == 0, output);
                        Assert.Contains(first.PublicKey.Fingerprint, output);
                        AssertNoValue(output, DeviceTestKit.WebAppUrl, first.PublicKeyJson);

                        // DLL mang giá trị khác với lần build này (obj cũ): dừng.
                        string other = Write(root, "khac.txt", DeviceTestKit.WebAppUrl, second.PublicKeyJson);
                        (exit, output) = CheckDll(shell, root, outDir, other);
                        Assert.NotEqual(0, exit);
                        Assert.Contains("does not carry the values of this build", output);
                        AssertNoValue(output, DeviceTestKit.WebAppUrl, second.PublicKeyJson);
                    }

                    // Cùng obj, file khác: DLL phải đổi theo (khoá thứ hai, link khác).
                    const string otherLink = "https://script.google.com/macros/s/AKfycbTHU_link_thu_hai_0123456789/exec";
                    Build(root, outDir, Write(root, "hai.txt", otherLink, second.PublicKeyJson));
                    Assert.Equal((true, otherLink, second.PublicKey.Fingerprint), Default(outDir));

                    // Cùng đường dẫn file, nội dung mới nhưng ngày sửa cũ hơn DLL: vẫn phải biên dịch lại (file dấu server-config.stamp).
                    string again = Write(root, "hai.txt", DeviceTestKit.WebAppUrl, first.PublicKeyJson);
                    File.SetLastWriteTimeUtc(again, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                    Build(root, outDir, again);
                    Assert.Equal((true, DeviceTestKit.WebAppUrl, first.PublicKey.Fingerprint), Default(outDir));

                    // out/ còn DLL nối máy chủ mà đóng gói lại không phải bản chính thức: build.ps1 dừng (DLL thật, không phải giả).
                    if (shell != null)
                    {
                        (int exit, string output) = PackageOnly(shell, root, outDir);
                        Assert.True(exit != 0, output);
                        Assert.Contains("carries embedded management-server settings", output);
                        AssertNoValue(output, DeviceTestKit.WebAppUrl, first.PublicKeyJson);
                    }

                    // Cùng obj, không còn biến: DLL không còn giá trị nào.
                    Build(root, outDir, null);
                    Assert.False(Default(outDir).Connected);
                    Assert.DoesNotContain(ResourceName, Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(Path.Combine(outDir, "AIchatREVIT.Device.dll"))), StringComparison.Ordinal);
                    if (shell != null)
                    {
                        (int exit, string output) = CheckDll(shell, root, outDir, null);
                        Assert.NotEqual(0, exit);
                        Assert.Contains("(Empty)", output);

                        // DLL chưa nối thì đóng gói lại bình thường (bước quét không bắt nhầm hằng tên tài nguyên trong mã).
                        (exit, output) = PackageOnly(shell, root, outDir);
                        Assert.True(exit == 0, output);
                    }
                }
            }
            finally
            {
                Delete(root);
            }
        }

        // ---------------- build.ps1 ----------------

        public static IEnumerable<object[]> Refusals()
        {
            // tham số; trên main; biến được đặt (link, key, file); câu phải thấy
            yield return new object[] { "-Official", true, "", "missing AICHAT_WEBAPP_URL and AICHAT_PUBLIC_KEY" };
            yield return new object[] { "-Official", true, "link", "missing AICHAT_PUBLIC_KEY" };
            yield return new object[] { "-Official", true, "key", "missing AICHAT_WEBAPP_URL" };
            yield return new object[] { "-Official", true, "link,key2lines", "must each be a single line" };
            yield return new object[] { "-Official", false, "link,key", "only for CI on the main branch" };
            yield return new object[] { "-Official -TrialInstaller", true, "link,key", "cannot be combined" };
            yield return new object[] { "-Official -TestOnly -TestFrameworks net48", true, "link,key", "cannot be combined" };
            yield return new object[] { "-Official -PackageOnly", true, "link", "builds nothing" };
            yield return new object[] { "-TrialInstaller", false, "link,key", "not the official build" };
            yield return new object[] { "", false, "link", "not the official build" };
            yield return new object[] { "-TestOnly -TestFrameworks net48", true, "key", "not the official build" };
            yield return new object[] { "-PackageOnly", true, "link,key", "not the official build" };
            yield return new object[] { "-TrialInstaller", false, "file", "AICHAT_SERVER_CONFIG_FILE is set" };
            yield return new object[] { "-Official", true, "link,key,file", "AICHAT_SERVER_CONFIG_FILE is set" };
            yield return new object[] { "-TrialInstaller", true, "", "only produces the official installer" };
        }

        [Theory]
        [MemberData(nameof(Refusals))]
        public void BuildScript_Stops_AndNeverPrintsAValue(string arguments, bool onMain, string set, string expected)
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return; // không có PowerShell (máy Mac); CI Windows và máy cloud Linux chạy phần này
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-hai-nhanh-ps-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                File.Copy(RepoLayout.PathOf("build.ps1"), Path.Combine(root, "build.ps1"));
                const string link = "https://script.google.com/macros/s/AKfycbTHU_khong_duoc_in_ra_123456/exec";
                const string key = "{\"Modulus\":\"KHOA_THU_KHONG_DUOC_IN_RA\",\"Exponent\":\"AQAB\"}";
                var environment = MainBranch(onMain);
                foreach (string name in set.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (name == "link") { environment["AICHAT_WEBAPP_URL"] = link; }
                    else if (name == "key") { environment["AICHAT_PUBLIC_KEY"] = key; }
                    else if (name == "key2lines") { environment["AICHAT_PUBLIC_KEY"] = key + "\nx"; }
                    else { environment["AICHAT_SERVER_CONFIG_FILE"] = Path.Combine(root, "build.ps1"); }
                }

                (int exit, string output) = RunWrapped(shell, root, "& (Join-Path $PSScriptRoot 'build.ps1') " + arguments, environment);
                Assert.True(exit != 0, output);
                Assert.Contains(expected, output);
                Assert.DoesNotContain("== 1.", output); // dừng trước mọi việc khác
                AssertNoValue(output, link, key);
            }
            finally
            {
                Delete(root);
            }
        }

        [Fact]
        public void BuildScript_Official_TakesTheValuesOutOfTheEnvironment_HandsThemOverInAFile_AndCleansUpAfterAFailure()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-hai-nhanh-ps-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "build"));
                File.Copy(RepoLayout.PathOf("build.ps1"), Path.Combine(root, "build.ps1"));
                File.Copy(RepoLayout.PathOf("build", "check-server-config.ps1"), Path.Combine(root, "build", "check-server-config.ps1"));
                Git(root, "init -q");
                const string link = "https://script.google.com/macros/s/AKfycbTHU_khong_duoc_in_ra_123456/exec";
                const string key = "{\"Modulus\":\"KHOA_THU_KHONG_DUOC_IN_RA\",\"Exponent\":\"AQAB\"}";
                var environment = MainBranch(true);
                environment["AICHAT_WEBAPP_URL"] = link;
                environment["AICHAT_PUBLIC_KEY"] = key;
                environment["RUNNER_TEMP"] = root;

                // "dotnet" giả: ghi lại môi trường nó thấy và nội dung file cấu hình, rồi dựng DLL giả (script kiểm sẽ từ chối).
                const string runner = "function global:dotnet {\n"
                    + "  $seen = \"url=[$env:AICHAT_WEBAPP_URL] key=[$env:AICHAT_PUBLIC_KEY] file=$([bool]$env:AICHAT_SERVER_CONFIG_FILE)\"\n"
                    + "  Set-Content -LiteralPath (Join-Path $PSScriptRoot 'seen.txt') -Value (@($seen, ($args -join ' ')) + @(Get-Content -LiteralPath $env:AICHAT_SERVER_CONFIG_FILE))\n"
                    + "  $dir = Join-Path $PSScriptRoot 'out/Revit2024/AIchatREVIT'\n"
                    + "  New-Item -ItemType Directory -Force -Path $dir | Out-Null\n"
                    + "  Set-Content -LiteralPath (Join-Path $PSScriptRoot 'out/Revit2024/AIchatREVIT.addin') -Value x\n"
                    + "  Set-Content -LiteralPath (Join-Path $dir 'AIchatREVIT.Addin.dll') -Value x\n"
                    + "  $global:LASTEXITCODE = 0\n}\n"
                    + "& (Join-Path $PSScriptRoot 'build.ps1') -Official -RevitVersions 2024 -SkipTests -SkipInstaller";
                (int exit, string output) = RunWrapped(shell, root, runner, environment);

                Assert.True(exit != 0, output);
                string[] seen = File.ReadAllLines(Path.Combine(root, "seen.txt"));
                Assert.Equal("url=[] key=[] file=True", seen[0]); // chương trình con không thấy hai giá trị
                AssertNoValue(seen[1], link, key); // không đi qua dòng lệnh
                Assert.Equal(new[] { link, key }, seen.Skip(2).ToArray());
                AssertNoValue(output, link, key);
                Assert.Empty(Directory.GetFiles(root, "aichat-server-*")); // file tạm đã xoá
                Assert.False(Directory.Exists(Path.Combine(root, "out")), "bản chính thức bị từ chối thì không để lại out/ cho CI tải lên");
            }
            finally
            {
                Delete(root);
            }
        }

        [Fact]
        public void BuildScript_Official_AsksTheCheckToCompareWithTheValuesOfThisBuild()
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-hai-nhanh-ps-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "build"));
                File.Copy(RepoLayout.PathOf("build.ps1"), Path.Combine(root, "build.ps1"));
                // Script kiểm giả: ghi lại nội dung file nó được đưa để so, rồi từ chối.
                File.WriteAllText(Path.Combine(root, "build", "check-server-config.ps1"),
                    "param([string]$AddinDirectory, [string]$ExpectedFile = '')\n"
                    + "$lines = if ($ExpectedFile) { Get-Content -LiteralPath $ExpectedFile } else { 'khong co ExpectedFile' }\n"
                    + "Set-Content -LiteralPath (Join-Path $PSScriptRoot '../expected.txt') -Value $lines\nexit 1\n");
                Git(root, "init -q");
                const string link = "https://script.google.com/macros/s/AKfycbTHU_khong_duoc_in_ra_123456/exec";
                const string key = "{\"Modulus\":\"KHOA_THU_KHONG_DUOC_IN_RA\",\"Exponent\":\"AQAB\"}";
                var environment = MainBranch(true);
                environment["AICHAT_WEBAPP_URL"] = link;
                environment["AICHAT_PUBLIC_KEY"] = key;
                environment["RUNNER_TEMP"] = root;
                const string runner = "function global:dotnet {\n"
                    + "  $dir = Join-Path $PSScriptRoot 'out/Revit2024/AIchatREVIT'\n"
                    + "  New-Item -ItemType Directory -Force -Path $dir | Out-Null\n"
                    + "  Set-Content -LiteralPath (Join-Path $PSScriptRoot 'out/Revit2024/AIchatREVIT.addin') -Value x\n"
                    + "  Set-Content -LiteralPath (Join-Path $dir 'AIchatREVIT.Addin.dll') -Value x\n"
                    + "  $global:LASTEXITCODE = 0\n}\n"
                    + "& (Join-Path $PSScriptRoot 'build.ps1') -Official -RevitVersions 2024 -SkipTests -SkipInstaller";
                (int exit, string output) = RunWrapped(shell, root, runner, environment);

                Assert.True(exit != 0, output);
                Assert.Equal(new[] { link, key }, File.ReadAllLines(Path.Combine(root, "expected.txt")));
                AssertNoValue(output, link, key);
            }
            finally
            {
                Delete(root);
            }
        }

        // ---------------- CI ----------------

        private static string Workflow() => File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml")).Replace("\r\n", "\n");

        [Fact]
        public void TheSecrets_AreGivenOnlyToTheOfficialBuildStep_OfTheMainBranch()
        {
            string workflow = Workflow();
            int start = workflow.IndexOf("- name: " + OfficialStep + "\n", StringComparison.Ordinal);
            Assert.True(start > 0, "thiếu bước build bản chính thức");
            string step = workflow.Substring(start, workflow.IndexOf("\n      #", start, StringComparison.Ordinal) - start);
            Assert.Contains("\n        if: steps.scope.outputs.full == 'true' && github.ref == 'refs/heads/main'\n", step);
            Assert.Contains("\n          AICHAT_WEBAPP_URL: ${{ secrets.AICHAT_WEBAPP_URL }}\n", step);
            Assert.Contains("\n          AICHAT_PUBLIC_KEY: ${{ secrets.AICHAT_PUBLIC_KEY }}\n", step);
            Assert.Contains("\n        run: ./build.ps1 -Configuration Release -RequireInstaller -Official -SkipTests", step);
            Assert.DoesNotContain("-TrialInstaller", step);
            Assert.DoesNotContain("continue-on-error", step);

            // Ngoài bước đó: không nhắc tới hai secret hay hai biến (trừ lời chú thích), không "toJSON(secrets)", không đặt env cấp job.
            string rest = Regex.Replace(workflow.Replace(step, string.Empty), @"(?m)^\s*#.*$", string.Empty);
            Assert.DoesNotContain("AICHAT_WEBAPP_URL", rest);
            Assert.DoesNotContain("AICHAT_PUBLIC_KEY", rest);
            Assert.DoesNotContain("toJSON(secrets", rest, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secrets: inherit", rest);
            Assert.DoesNotContain("pull_request", workflow);
            Assert.Single(Regex.Matches(workflow, @"-Official -SkipTests"));
        }

        /// <summary>Bản chính thức (main) và bản đủ của nhánh rvt/… (chưa nối máy chủ) không được trùng tên artifact.</summary>
        [Fact]
        public void OfficialArtifacts_OnMain_HaveTheirOwnNames()
        {
            string workflow = Workflow();
            Assert.Contains("          name: AIchatREVIT-${{ github.ref == 'refs/heads/main' && 'ChinhThuc' || 'Setup' }}-${{ github.sha }}\n", workflow);
            Assert.Contains("          name: AIchatREVIT-addin-${{ github.ref == 'refs/heads/main' && 'ChinhThuc-' || '' }}${{ github.sha }}\n", workflow);

            // Không còn bước nào lưu tên đầy đủ của nhánh rvt/… mà không xét nhánh.
            Assert.DoesNotMatch(@"(?m)^          name: AIchatREVIT-(Setup|addin)-\$\{\{ github\.sha \}\}$", workflow);
        }

        /// <summary>
        /// main không ra bản -thu: bước "Bỏ đuôi chưa qua test" của job publish (chạy thật đoạn lệnh trong ci.yml) phải xanh khi không có
        /// thư mục bản thử; và bước thử ký phải đóng gói lại bằng -Official, nếu không build.ps1 từ chối DLL đã nối và main đỏ.
        /// </summary>
        [Fact]
        public void TheMainRun_NeverExpectsTheTrialInstaller_AndRepacksAsOfficial()
        {
            string workflow = Workflow();
            Assert.Contains("$official = @{ Official = ($env:GITHUB_REF -ceq 'refs/heads/main') }\n", workflow);
            Assert.Contains("./build.ps1 -Configuration Release -PackageOnly -RequireInstaller @official ", workflow);

            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            const string name = "      - name: Bỏ đuôi chưa qua test\n";
            int start = workflow.IndexOf(name, StringComparison.Ordinal);
            Assert.True(start > 0);
            int body = workflow.IndexOf("        run: |\n", start, StringComparison.Ordinal) + "        run: |\n".Length;
            string block = workflow.Substring(body, workflow.IndexOf("\n      - name:", body, StringComparison.Ordinal) - body);

            foreach (bool onMain in new[] { true, false })
            {
                string root = Path.Combine(Path.GetTempPath(), "aichat-hai-nhanh-ps-" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(Path.Combine(root, "build"));
                    File.Copy(RepoLayout.PathOf("build", "mark-unverified.ps1"), Path.Combine(root, "build", "mark-unverified.ps1"));
                    foreach (string folder in new[] { "setup", "addin" })
                    {
                        Directory.CreateDirectory(Path.Combine(root, "out", "_ban-du", folder));
                        File.WriteAllText(Path.Combine(root, "out", "_ban-du", folder, "AIchatREVIT-Setup-1.2.3-chua-qua-test.exe"), "x");
                    }

                    (int exit, string output) = RunWrapped(shell, root, "Set-Location -LiteralPath $PSScriptRoot\n" + block, MainBranch(onMain));
                    // Nhánh rvt/… mà thiếu bản thử thì vẫn đỏ như trước.
                    Assert.True((exit == 0) == onMain, output);
                    if (onMain)
                    {
                        Assert.True(File.Exists(Path.Combine(root, "out", "_ban-du", "setup", "AIchatREVIT-Setup-1.2.3.exe")), output);
                    }
                }
                finally
                {
                    Delete(root);
                }
            }
        }

        [Theory]
        [InlineData("main", true)]
        [InlineData("Main", false)]
        [InlineData("main-thu", false)]
        [InlineData("rvt/main", false)]
        public void Scope_OnlyTheMainBranchIsAlwaysAFullRun(string branch, bool full)
        {
            string? shell = FindPowerShell();
            if (shell == null)
            {
                return;
            }

            string root = Path.Combine(Path.GetTempPath(), "aichat-hai-nhanh-ps-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                string output = Path.Combine(root, "out.txt");
                var environment = MainBranch(false);
                environment["CS_SCRIPT"] = RepoLayout.PathOf("build", "ci-scope.ps1");
                environment["CS_BRANCH"] = branch;
                environment["CS_OUT"] = output;
                // Lần đẩy đầu của nhánh và lần chỉ sửa tài liệu: main vẫn đủ.
                foreach (string files in new[] { "-Before ('0' * 40)", "-ChangedFile @('docs/x.md')" })
                {
                    File.Delete(output);
                    (int exit, string text) = RunWrapped(shell, root, "& $env:CS_SCRIPT -Branch $env:CS_BRANCH -OutputFile $env:CS_OUT -SummaryFile '' " + files, environment);
                    Assert.True(exit == 0, text);
                    Assert.Contains("full=" + (full ? "true" : "false"), File.ReadAllText(output));
                }
            }
            finally
            {
                Delete(root);
            }
        }

        // ---------------- Trợ giúp ----------------

        private static void AssertNoValue(string output, string link, string key)
        {
            Assert.DoesNotContain(link, output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(link.Substring(link.IndexOf("/s/", StringComparison.Ordinal) + 3, 16), output, StringComparison.Ordinal);
            Assert.DoesNotContain(key.Substring(12, 20), output, StringComparison.Ordinal);
        }

        private static Dictionary<string, string> MainBranch(bool onMain) => new Dictionary<string, string>
        {
            ["GITHUB_ACTIONS"] = "true",
            ["GITHUB_REF"] = onMain ? "refs/heads/main" : "refs/heads/rvt/x-test",
        };

        private static void CopySources(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(from.Length + 1);
                string top = relative.Split('/', '\\')[0];
                if (top == "bin" || top == "obj")
                {
                    continue;
                }

                string target = Path.Combine(to, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        }

        private static string Write(string root, string name, string link, string key)
        {
            string path = Path.Combine(root, name);
            File.WriteAllText(path, link + "\n" + key + "\n", new UTF8Encoding(false));
            return path;
        }

        private static void Build(string root, string outDir, string? configFile)
        {
            var environment = new Dictionary<string, string> { ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1" };
            if (configFile != null)
            {
                environment["AICHAT_SERVER_CONFIG_FILE"] = configFile;
            }

            string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet";
            (int exit, string output) = Run(dotnet, "build \"" + Path.Combine(root, "src", "AIchatREVIT.Device", "AIchatREVIT.Device.csproj") + "\" -c Release -nologo "
                + "-nodeReuse:false -p:UseSharedCompilation=false -o \"" + outDir + "\"", root, environment);
            Assert.True(exit == 0, output);
        }

        /// <summary><see cref="DeviceServerConfig.Default"/> của DLL vừa build, nạp riêng từ byte (không khoá file).</summary>
        private static (bool Connected, string? Link, string? Fingerprint) Default(string outDir)
        {
            Assembly device = Assembly.Load(File.ReadAllBytes(Path.Combine(outDir, "AIchatREVIT.Device.dll")));
            Type type = device.GetType("AIchatREVIT.Device.DeviceServerConfig", true)!;
            Assert.NotSame(typeof(DeviceServerConfig).Assembly, device);
            object config = type.GetProperty("Default")!.GetValue(null)!;
            object? Get(object target, string name) => target.GetType().GetProperty(name)!.GetValue(target);
            object? key = Get(config, "PublicKey");
            return ((bool)Get(config, "IsConnected")!, (Get(config, "WebApp") as Uri)?.AbsoluteUri, key == null ? null : (string?)Get(key, "Fingerprint"));
        }

        /// <summary>build.ps1 -PackageOnly (nhánh rvt/…) trên out/Revit2024 chứa DLL thiết bị vừa build.</summary>
        private static (int Exit, string Output) PackageOnly(string shell, string root, string outDir)
        {
            string repo = Path.Combine(root, "pack-" + Guid.NewGuid().ToString("N"));
            string addin = Path.Combine(repo, "out", "Revit2024", "AIchatREVIT");
            Directory.CreateDirectory(Path.Combine(addin, "skills", "mau"));
            File.Copy(RepoLayout.PathOf("build.ps1"), Path.Combine(repo, "build.ps1"));
            File.Copy(Path.Combine(outDir, "AIchatREVIT.Device.dll"), Path.Combine(addin, "AIchatREVIT.Device.dll"));
            File.WriteAllText(Path.Combine(addin, "AIchatREVIT.Addin.dll"), "x");
            File.WriteAllText(Path.Combine(addin, "skills", "mau", "SKILL.md"), "x");
            File.WriteAllText(Path.Combine(repo, "out", "Revit2024", "AIchatREVIT.addin"), "x");
            Git(repo, "init -q");
            return RunWrapped(shell, repo, "& (Join-Path $PSScriptRoot 'build.ps1') -PackageOnly -RevitVersions 2024 -SkipInstaller", MainBranch(false));
        }

        private static (int Exit, string Output) CheckDll(string shell, string root, string outDir, string? expectedFile)
        {
            var environment = new Dictionary<string, string> { ["CK_SCRIPT"] = RepoLayout.PathOf("build", "check-server-config.ps1"), ["CK_DIR"] = outDir };
            string command = "& $env:CK_SCRIPT -AddinDirectory $env:CK_DIR";
            if (expectedFile != null)
            {
                environment["CK_FILE"] = expectedFile;
                command += " -ExpectedFile $env:CK_FILE";
            }

            return RunWrapped(shell, root, command, environment);
        }

        /// <summary>Chạy một đoạn PowerShell; lỗi dừng được in gọn một dòng (không màu, không ngắt dòng của PowerShell).</summary>
        private static (int Exit, string Output) RunWrapped(string shell, string directory, string body, Dictionary<string, string> environment)
        {
            string script = Path.Combine(directory, "run-" + Guid.NewGuid().ToString("N") + ".ps1");
            File.WriteAllText(script, "$ErrorActionPreference = 'Stop'\ntry {\n" + body + "\n}\ncatch { [Console]::Out.WriteLine($_.Exception.Message); exit 1 }\n", new UTF8Encoding(true));
            return Run(shell, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\"", directory, environment);
        }

        private static (int Exit, string Output) Run(string program, string arguments, string directory, Dictionary<string, string> environment)
        {
            var start = new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = directory,
            };

            // Không lấy gì của môi trường đang chạy test (CI trên main có biến GitHub thật).
            foreach (string name in start.Environment.Keys.Where(k => k.StartsWith("AICHAT_", StringComparison.OrdinalIgnoreCase)
                || k.Equals("GITHUB_REF", StringComparison.OrdinalIgnoreCase) || k.Equals("GITHUB_ACTIONS", StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                start.Environment.Remove(name);
            }

            foreach (KeyValuePair<string, string> pair in environment)
            {
                start.Environment[pair.Key] = pair.Value;
            }

            using (Process process = Process.Start(start)!)
            {
                System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd() + error.Result;
                Assert.True(process.WaitForExit(240000), program + " chạy quá lâu");
                return (process.ExitCode, output);
            }
        }

        private static void Git(string directory, string arguments)
        {
            (int exit, string output) = Run("git", arguments, directory, new Dictionary<string, string>());
            Assert.True(exit == 0, output);
        }

        private static void Delete(string root)
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(root, true);
        }

        private static string? FindPowerShell()
        {
            string[] names = Path.DirectorySeparatorChar == '\\' ? new[] { "pwsh.exe", "powershell.exe" } : new[] { "pwsh" };
            foreach (string name in names)
            {
                foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
                {
                    if (dir.Length > 0 && File.Exists(Path.Combine(dir.Trim('"'), name)))
                    {
                        return Path.Combine(dir.Trim('"'), name);
                    }
                }
            }

            return null;
        }
    }
}
