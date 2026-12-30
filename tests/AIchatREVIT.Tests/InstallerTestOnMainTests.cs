using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Thử cài trên main (docs/ban-giao/ban-26-12-11.md): file chính thức có bước key và chương trình phụ ĐÃ NỐI máy chủ thật của
    /// chủ dự án, nên máy build không bao giờ được gọi máy chủ đó (không xin key, không email, không dòng Sheet), mà bài thử cài vẫn
    /// phải chạy đủ trên đúng gói file. Canh tĩnh ci.yml và test-installer.ps1 (chạy thật chỉ được trên máy Windows của CI).
    /// </summary>
    public sealed class InstallerTestOnMainTests
    {
        private static string Read(params string[] parts) => File.ReadAllText(RepoLayout.PathOf(parts)).Replace("\r\n", "\n");

        private static string Script => Read("tests", "AIchatREVIT.InstallerTest", "test-installer.ps1");

        private static string Code => Regex.Replace(Regex.Replace(Script, @"(?s)<#.*?#>", string.Empty), @"(?m)^\s*#.*$", string.Empty);

        private static int Count(string text, string needle) => Regex.Matches(text, Regex.Escape(needle)).Count;

        private static string Between(string text, string from, string to)
        {
            int start = text.IndexOf(from, StringComparison.Ordinal);
            Assert.True(start >= 0, "Không thấy: " + from);
            int end = text.IndexOf(to, start + from.Length, StringComparison.Ordinal);
            Assert.True(end > start, "Không thấy: " + to);
            return text.Substring(start, end - start);
        }

        [Fact]
        public void Ci_PassesTheOfficialSwitch_ExactlyWhenItBuildsTheOfficialInstaller()
        {
            string ci = Read(".github", "workflows", "ci.yml");
            const string onMain = "github.ref == 'refs/heads/main'";

            // Bước build -Official và tham số của bài thử cài dùng cùng một điều kiện main.
            string build = Between(ci, "- name: Build bản chính thức (chỉ main)", "- name: ");
            Assert.Contains("if: steps.scope.outputs.full == 'true' && " + onMain + "\n", build);
            Assert.Contains(" -Official ", build);

            string test = Between(ci, "- name: Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)", "- name: ");
            Assert.Contains("-Setup 'out/installer/AIchatREVIT-Setup-*.exe' -OutDir out/_kiem-tra/installer -RunOnGitHubRunner -StandardUser -OfficialBuild:$${{ " + onMain + " }}\n", test);
            Assert.Equal(1, Count(ci, "-OfficialBuild"));

            // Không chỗ nào khác của CI chạy file trong out/installer hay chương trình phụ của bước key.
            Assert.Equal(1, Count(ci, "-Setup 'out/installer/"));
            Assert.DoesNotContain("SetupKey.exe", ci);
            Assert.DoesNotContain("setup-key", ci);
        }

        [Fact]
        public void TheScript_NeverGuesses_AndRefusesTheTrialInstallerWithTheOfficialSwitch()
        {
            Assert.Contains("[switch]$OfficialBuild", Code);
            Assert.DoesNotContain("GITHUB_REF", Code);
            Assert.DoesNotContain("refs/heads", Code);
            Assert.DoesNotMatch(@"\$OfficialBuild\s*=", Code);
            Assert.Contains("if ($OfficialBuild -and $NoDevice) { throw", Code);
        }

        [Fact]
        public void TheOfficialFile_IsRunOnlyForTheSilentInstallWithoutAKey()
        {
            string code = Code;

            // Kịch bản 1-9 và 8 chạy trên bản biên dịch lại KHÔNG có bước key, cùng PackageRoot, cùng số bản.
            string plain = Between(code, "$plainOut = Join-Path $work 'setup-plain'", "Write-Log '== 0. Runner is clean'");
            Assert.Contains("\"/DAppVersion=$appVersion\"", plain);
            Assert.Contains("\"/DOutRoot=$PackageRoot\"", plain);
            Assert.DoesNotContain("NeedKey", plain);
            Assert.DoesNotContain("NoDevice", plain);
            Assert.Contains("throw", plain); // không biên dịch được thì dừng, không quay về file chính thức
            Assert.Contains("$officialSetupPath = $setupPath\n        $setupPath = Join-Path $plainOut", plain);

            // File chính thức chỉ được dùng một lần: đổi vào ở 0b, chạy đúng một việc rồi đổi ra.
            Assert.Equal(2, Count(code, "$officialSetupPath"));
            Assert.Contains("$setupPath = $officialSetupPath\n        try { Test-SilentFirstInstallWithoutKey '[0b]' }\n        finally { $setupPath = $plainSetup }", code);
            Assert.True(code.IndexOf("'[0b]'", StringComparison.Ordinal) < code.IndexOf("Invoke-Setup @() '[1]'", StringComparison.Ordinal));

            string check = Between(code, "function Test-SilentFirstInstallWithoutKey", "function Test-LogNotAdmin");
            Assert.Contains("Invoke-Setup @('/REVIT=2024') $label", check);
            Assert.DoesNotContain("KEYCAI=", check);
            Assert.Contains("$code -eq 7", check);
            Assert.Contains("Test-NothingWritten $label", check);

            // Mã 7 vì thiếu key phải khác mã 7 vì chương trình phụ hỏng: hai dòng nhật ký, và chỉ hỏi tại chỗ.
            Assert.Contains("'Install key check: local = NEED_KEY'", check);
            Assert.Contains("'Silent first install without /KEYCAI'", check);
            Assert.Contains("(([regex]::Matches($text, 'Install key check: ')).Count -eq 1)", check);
            string iss = Read("installer", "AIchatREVIT.iss");
            Assert.Contains("Log('Silent first install without /KEYCAI", Between(iss, "function SilentKeyGate", "RunKeyHelper('key', Value)"));
            Assert.Contains("Log('Install key check: ' + Action + ' = ' + Result);", iss);

            // Cùng bài đó chạy với chương trình phụ giả ở mọi lần chạy đủ (10a), nên lời nhật ký được kiểm thật trước khi lên main.
            Assert.Contains("Test-SilentFirstInstallWithoutKey '[10a]'", code);
        }

        [Fact]
        public void TheRealHelper_IsOnlyAskedTheLocalQuestion_AndOnMainItIsThePackedOne()
        {
            string code = Code;
            string part = Between(code, "Write-Log '== 11.", "finally {");
            Assert.Contains("$realHelper = Join-Path $PackageRoot 'setup-key/AIchatREVIT.SetupKey.exe'\n            $expectedAnswer = 'NEED_KEY'", part);
            Assert.Contains("$expectedAnswer = 'NOT_CONNECTED'", part);
            Assert.Contains("-eq $expectedAnswer", part);
            Assert.Single(Regex.Matches(code, @"-FilePath \$realHelper"));
            Assert.Contains("Start-Process -FilePath $realHelper -ArgumentList @('local', ", part);

            // Đúng thư mục build.ps1 đóng gói (KeyHelperDir), không phải bin/ (DLL ở bin không mang cấu hình máy chủ).
            Assert.Contains("$keyDir = Join-Path $out 'setup-key'", Read("build.ps1"));

            foreach (string word in new[] { "xinCaiDat", "keyCaiDat", "'check'", "'resend'", "script.google.com/macros", "Invoke-WebRequest", "Invoke-RestMethod" })
            {
                Assert.DoesNotContain(word, code);
            }
        }

        /// <summary>Lớp chặn thứ hai: tên máy chủ Apps Script trỏ về chính máy trong lúc bài thử chạy.</summary>
        [Fact]
        public void TheScript_BlocksTheServerNames_BeforeItRunsAnything_AndRemovesOnlyItsOwnLines()
        {
            string code = Code;
            Assert.Contains("$blockedHosts = @('script.google.com', 'script.googleusercontent.com')", code);
            int block = code.IndexOf("[System.IO.File]::AppendAllText($hostsPath, $hostsBlock, $latin1)", StringComparison.Ordinal);
            Assert.True(block > code.IndexOf("if ($null -ne $refusal)", StringComparison.Ordinal), "chặn sau đoạn từ chối máy lạ");
            // Phần thân (từ kịch bản 0) và mọi lần gọi ISCC, chạy bộ cài, chạy chương trình phụ đều nằm sau lớp chặn.
            int body = code.IndexOf("Write-Log '== 0. Runner is clean'", StringComparison.Ordinal);
            Assert.True(body > block);
            Assert.True(code.IndexOf("& $isccPath", StringComparison.Ordinal) > block);
            Assert.True(code.IndexOf("& dotnet", StringComparison.Ordinal) > block);

            Assert.Contains("throw \"hosts file: $name still resolves outside this machine", code);

            // finally ngoài cùng (sau kịch bản 8, trước kết quả) gỡ đúng đoạn đã thêm.
            int restore = code.IndexOf("$hostsText.Replace($hostsBlock, '')", StringComparison.Ordinal);
            Assert.True(restore > code.IndexOf("if ($StandardUser) {", StringComparison.Ordinal));
            Assert.True(restore < code.IndexOf("if ($failures.Count -gt 0)", StringComparison.Ordinal));
            Assert.Equal(1, Count(code, "WriteAllText($hostsPath"));
        }
    }
}
