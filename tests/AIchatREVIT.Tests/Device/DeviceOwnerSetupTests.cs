using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Device;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Đường chủ dự án làm theo hướng dẫn (docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md): lệnh tạo khoá ở mục 4 in ra
    /// đúng dòng add-in nhận, và cách điền ở mục 8 vào DeviceServerSettings.cs cho ra cấu hình "đã nối". Khoá dùng ở đây là
    /// khoá THỬ sinh lúc chạy, xoá ngay sau test.
    /// </summary>
    public sealed class DeviceOwnerSetupTests
    {
        private static string Guide => File.ReadAllText(RepoLayout.PathOf("docs", "quan-ly-thiet-bi", "huong-dan-chu-du-an.md"));

        private static string SettingsFile => File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Device", "DeviceServerSettings.cs"));

        [Fact]
        public void FillingTheSettingsAsTheGuideSays_GivesAConnectedConfig()
        {
            using (var key = new TestKey())
            {
                const string link = "https://script.google.com/macros/s/AKfycbTHU_khong_phai_that_0123456789/exec";

                // Đúng hai thao tác mục 8: dán link vào giữa hai dấu nháy, dán dòng khoá vào giữa hai cụm ba dấu nháy.
                string source = SettingsFile;
                Assert.Contains("public const string WebAppUrl = \"\";", source);
                Assert.Contains("public const string PublicKeyJson = \"\"\" \"\"\";", source);
                string filled = source
                    .Replace("public const string WebAppUrl = \"\";", "public const string WebAppUrl = \"" + link + "\";")
                    .Replace("public const string PublicKeyJson = \"\"\" \"\"\";", "public const string PublicKeyJson = \"\"\"" + key.PublicKeyJson + "\"\"\";");

                // Đọc lại hai hằng như trình biên dịch: chuỗi thường không có dấu \, chuỗi ba dấu nháy giữ nguyên văn.
                string url = Regex.Match(filled, "(?m)^\\s*public const string WebAppUrl = \"([^\"\\\\]*)\";").Groups[1].Value;
                string json = Regex.Match(filled, "(?m)^\\s*public const string PublicKeyJson = \"\"\"(.*)\"\"\";").Groups[1].Value;
                var config = new DeviceServerConfig(url, json, null);
                Assert.True(config.IsConnected, config.Problem.ToString());
                Assert.Equal(key.PublicKey.Fingerprint, config.PublicKey!.Fingerprint);

                // Hướng dẫn nói đúng tên file, đúng tên hằng, và nhắc build lại.
                string guide = Guide;
                Assert.Contains("src/AIchatREVIT.Device/DeviceServerSettings.cs", guide);
                Assert.Contains("WebAppUrl", guide);
                Assert.Contains("PublicKeyJson", guide);
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task KeyCommandsOfTheGuide_PrintALineTheAddinAccepts_WithTheSameFingerprint()
        {
            // Chạy đúng hai khối lệnh mục 4.1 và 4.2 (cần bash, openssl, perl, base64, shasum: có sẵn trên Mac và máy cloud
            // Linux). Máy không có (Windows CI) thì bỏ qua phần này.
            string? bash = Find("bash");
            if (Path.DirectorySeparatorChar == '\\' || bash == null || Find("openssl") == null || Find("perl") == null || Find("shasum") == null || Find("base64") == null)
            {
                return;
            }

            string script = Block(Guide, "### 4.1.") + "\n" + Block(Guide, "### 4.2.");
            Assert.DoesNotContain("pbcopy", script);
            string home = Path.Combine(Path.GetTempPath(), "aichat-khoa-thu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(home);
            try
            {
                var start = new ProcessStartInfo(bash, "-e -s")
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                start.EnvironmentVariables["HOME"] = home;
                string output;
                using (Process process = Process.Start(start)!)
                {
                    process.StandardInput.Write(script.Replace("\r\n", "\n"));
                    process.StandardInput.Close();
                    System.Threading.Tasks.Task<string> error = process.StandardError.ReadToEndAsync();
                    output = process.StandardOutput.ReadToEnd();
                    Assert.True(process.WaitForExit(60000), "lệnh tạo khoá chạy quá lâu");
                    Assert.True(process.ExitCode == 0, "lệnh tạo khoá lỗi: " + await error);
                }

                string[] lines = output.Replace("\r", string.Empty).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                Assert.Equal("-----BEGIN PRIVATE KEY-----", lines[0]);
                string json = lines.Single(l => l.StartsWith("{\"Modulus\":", StringComparison.Ordinal));
                Assert.True(DevicePublicKey.TryParse(json, out DevicePublicKey? key), json);
                Assert.Equal(key!.Fingerprint, lines.Last());
                Assert.Matches("^[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}$", lines.Last());
            }
            finally
            {
                // Khoá thử không giữ lại.
                Directory.Delete(home, true);
            }
        }

        [Fact]
        public void Guide_CoversTheOwnerSteps()
        {
            string guide = Guide;
            foreach (string must in new[]
            {
                "mot-file/MayChu.js", "kiemTraMayChu", "Thuộc tính tập lệnh", "KHOA_RIENG_RSA", "BI_MAT_KEY", "KHOA_CONG_KHAI",
                "Quản lý triển khai", "Phiên bản mới", "Bất kỳ ai", "Thử nhanh từ khung chat", "Gửi yêu cầu kích hoạt", "Kiểm tra lại",
                "Nhập key", "Chỗ dễ sai", "Không bao giờ làm", "Giới thiệu",
            })
            {
                Assert.Contains(must, guide);
            }

            // Hướng dẫn không chứa link web app, khoá hay email thật.
            Assert.DoesNotMatch(@"script\.google\.com/macros/s/[A-Za-z0-9_-]{20,}", guide);
            Assert.DoesNotContain("-----BEGIN PRIVATE KEY-----\n", guide.Replace("\r\n", "\n"));
        }

        /// <summary>Khối ```bash đầu tiên sau tiêu đề.</summary>
        private static string Block(string markdown, string heading)
        {
            string text = markdown.Replace("\r\n", "\n");
            int at = text.IndexOf("\n" + heading, StringComparison.Ordinal);
            Assert.True(at >= 0, "không thấy " + heading);
            int open = text.IndexOf("```bash\n", at, StringComparison.Ordinal);
            int close = text.IndexOf("\n```", open + 8, StringComparison.Ordinal);
            return text.Substring(open + 8, close - open - 8);
        }

        private static string? Find(string name)
        {
            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
            {
                if (dir.Length > 0 && File.Exists(Path.Combine(dir, name)))
                {
                    return Path.Combine(dir, name);
                }
            }

            return null;
        }
    }
}
