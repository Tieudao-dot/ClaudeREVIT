using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>Mã máy, key, số phiên bản, link tải, chỗ điền link máy chủ và khoá công khai (giao-thuc.md mục 4.2, 6, 7).</summary>
    public class DeviceFormatsTests
    {
        [Theory]
        [InlineData("3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
        [InlineData("{3F2504E0-4F89-11D3-9A0C-0305E82C3301}")]
        [InlineData("  3F2504E0-4f89-11d3-9A0C-0305E82C3301 \r\n")]
        public void MachineCode_IsStable_AcrossSpellingsOfTheSameGuid(string guid)
        {
            Assert.Equal(DeviceTestKit.MachineCodeOfGuid, MachineCode.FromMachineGuid(guid));
        }

        [Fact]
        public void MachineCode_MatchesTheServerSample_AndDiffersPerMachine()
        {
            JsonValue sample = DeviceTestKit.Sample["maMay"];
            Assert.Equal(sample["maMay"].AsString, MachineCode.FromMachineGuid(sample["machineGuid"].AsString));
            Assert.Equal(sample["chuoiBam"].AsString, MachineCode.HashPrefix + sample["machineGuid"].AsString);
            Assert.NotEqual(MachineCode.FromMachineGuid("3f2504e0-4f89-11d3-9a0c-0305e82c3302"), MachineCode.FromMachineGuid(DeviceTestKit.MachineGuid));
            Assert.Null(MachineCode.FromMachineGuid(null));
            Assert.Null(MachineCode.FromMachineGuid("  {} "));
            Assert.True(MachineCode.IsValid(DeviceTestKit.MachineCodeOfGuid));
            Assert.False(MachineCode.IsValid("RVT-78ed-5F4C-DB8A"));
        }

        [Fact]
        public void MachineIdentity_FallsBackToARandomIdKeptInTheUserFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aichat-thiet-bi-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.Equal(DeviceTestKit.MachineCodeOfGuid, MachineIdentity.Resolve(DeviceTestKit.MachineGuid, folder));
                Assert.False(Directory.Exists(folder));

                string? first = MachineIdentity.Resolve(null, folder);
                string? second = MachineIdentity.Resolve("", folder);
                Assert.True(MachineCode.IsValid(first));
                Assert.Equal(first, second);
                Assert.True(File.Exists(Path.Combine(folder, MachineIdentity.FallbackFileName)));
                Assert.Null(MachineIdentity.Resolve(null, null));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Theory]
        [InlineData("4LHR-7LTW-TLT5-SXQQ", "4LHR-7LTW-TLT5-SXQQ")]
        [InlineData("4lhr 7ltw tlt5 sxqq", "4LHR-7LTW-TLT5-SXQQ")]
        [InlineData(" 4lhr_7ltw.tlt5-sxqq\t", "4LHR-7LTW-TLT5-SXQQ")]
        [InlineData("4LHR7LTWTLT5SXQQ", "4LHR-7LTW-TLT5-SXQQ")]
        public void Key_IsNormalized(string typed, string expected)
        {
            Assert.True(DeviceKey.TryNormalize(typed, out string key));
            Assert.Equal(expected, key);
        }

        [Theory]
        [InlineData("")]
        [InlineData("4LHR-7LTW-TLT5-SXQ")]
        [InlineData("4LHR-7LTW-TLT5-SXQQQ")]
        [InlineData("0LHR-7LTW-TLT5-SXQQ")]
        [InlineData("ＡLHR-7LTW-TLT5-SXQQ")]
        public void Key_WrongShape_IsRejectedLocally(string typed)
        {
            Assert.False(DeviceKey.TryNormalize(typed, out _));
        }

        [Fact]
        public void DownloadLink_IsBuiltByTheAddin_FromVersionNumberOnly()
        {
            Assert.Equal("https://github.com/chu/aichatrevit-releases/releases/download/v0.2.0/AIchatREVIT-Setup-0.2.0.exe",
                DownloadLink.Build("chu/aichatrevit-releases", "0.2.0"));

            // Chưa có repo phát hành (Đ2): không có link, không có nút Tải về.
            Assert.Null(DownloadLink.Build(null, "0.2.0"));
            Assert.Null(DownloadLink.Build(string.Empty, "0.2.0"));

            // Số phiên bản lạ từ máy chủ không lọt vào link.
            foreach (string bad in new[] { "../../evil", "0.2.0/../../x", "https://evil.example/x.exe", "0.2.0?x=1", "0.2.0 " })
            {
                Assert.Null(DownloadLink.Build("chu/repo", bad));
            }
        }

        [Fact]
        public void Version_ComparesNumerically()
        {
            Assert.True(DeviceVersion.Compare("0.10.0", "0.9.9") > 0);
            Assert.True(DeviceVersion.Compare("0.2.0-thu", "0.2.0") < 0);
            Assert.Equal(0, DeviceVersion.Compare("0.2.0", "0.2.0"));
            Assert.Equal("0.0.1", DeviceVersion.Clean("0.0.1+abcdef0"));

            // Cách đánh số YY.M.N (15/12/2026): hợp lệ, so từng phần số, mới hơn bản 0.0.1 cũ.
            Assert.True(DeviceVersion.IsValid("26.12.3"));
            Assert.Equal("26.12.3", DeviceVersion.Clean("26.12.3+abcdef0"));
            Assert.True(DeviceVersion.Compare("26.12.3", "0.0.1") > 0);
            Assert.True(DeviceVersion.Compare("26.12.3", "26.12.10") < 0);
            Assert.True(DeviceVersion.Compare("26.12.3", "26.2.9") > 0);
            Assert.True(DeviceVersion.Compare("27.1.1", "26.12.99") > 0);
        }

        [Fact]
        public void Config_EmptyMeansNotConnected_AndHalfFilledIsNeverUsed()
        {
            var empty = new DeviceServerConfig("", "", "");
            Assert.False(empty.IsConnected);
            Assert.Equal(DeviceConfigProblem.Empty, empty.Problem);

            using (var key = new TestKey())
            {
                Assert.Equal(DeviceConfigProblem.BadWebAppUrl, new DeviceServerConfig("", key.PublicKeyJson, null).Problem);
                Assert.Equal(DeviceConfigProblem.BadWebAppUrl, new DeviceServerConfig("http://script.google.com/macros/s/AKfycbxxxxxxxxxx/exec", key.PublicKeyJson, null).Problem);
                Assert.Equal(DeviceConfigProblem.BadWebAppUrl, new DeviceServerConfig("https://evil.example/macros/s/AKfycbxxxxxxxxxx/exec", key.PublicKeyJson, null).Problem);
                Assert.Equal(DeviceConfigProblem.BadWebAppUrl, new DeviceServerConfig("https://docs.google.com/spreadsheets/d/abcdefghijkl/edit", key.PublicKeyJson, null).Problem);
                Assert.Equal(DeviceConfigProblem.BadPublicKey, new DeviceServerConfig(DeviceTestKit.WebAppUrl, "", null).Problem);
                Assert.Equal(DeviceConfigProblem.BadPublicKey, new DeviceServerConfig(DeviceTestKit.WebAppUrl, "-----BEGIN PUBLIC KEY-----", null).Problem);
                Assert.Equal(DeviceConfigProblem.BadPublicKey, new DeviceServerConfig(DeviceTestKit.WebAppUrl, "{\"Modulus\":\"AQAB\",\"Exponent\":\"AQAB\"}", null).Problem);
            }
        }

        [Fact]
        public void Config_FilledWithARuntimeKey_Connects_AndTheFingerprintIsShown()
        {
            using (var key = new TestKey())
            {
                // Đúng đường chủ dự án điền: link web app (dòng 1) và khoá công khai dạng JSON hàm xuatKhoaCongKhai in ra (dòng 2),
                // có thể kèm khoảng trắng / xuống dòng khi dán.
                var config = new DeviceServerConfig("  " + DeviceTestKit.WebAppUrl + "\n", "\n" + key.PublicKeyJson + "  ", "chu/aichatrevit-releases");
                Assert.True(config.IsConnected, config.Problem.ToString());
                Assert.Equal(DeviceConfigProblem.None, config.Problem);
                Assert.Equal(DeviceTestKit.WebAppUrl, config.WebApp!.AbsoluteUri);
                Assert.Matches("^[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}$", config.PublicKey!.Fingerprint);
                Assert.NotEqual(DeviceServerSettings.TestKeyFingerprint, config.PublicKey.Fingerprint);
                Assert.Equal("chu/aichatrevit-releases", config.ReleaseRepository);
            }
        }

        [Fact]
        public void SettingsInTheRepo_AreEmptyOrComplete_AndHoldNoSecret()
        {
            // Một chỗ điền duy nhất. Giá trị thật để trống trong repo; khi chủ dự án điền thì phải đủ cả hai (không có trạng thái
            // nửa vời), và không bao giờ là khoá thử của bộ mẫu.
            DeviceServerConfig config = DeviceServerConfig.Default;
            Assert.True(config.Problem == DeviceConfigProblem.Empty || config.IsConnected, "DeviceServerSettings điền sai: " + config.Problem);

            string file = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Device", "DeviceServerSettings.cs"));
            Assert.DoesNotContain("PRIVATE KEY", file.ToUpperInvariant(), StringComparison.Ordinal);
            Assert.DoesNotContain("-----BEGIN", file, StringComparison.Ordinal);
            Assert.DoesNotContain("docs.google.com", file);
            Assert.DoesNotContain("\"D\":", file);
            Assert.DoesNotContain("\"P\":", file);

            // Không chỗ nào khác trong src/ viết link web app hay khoá: chỉ một chỗ để đổi.
            string[] others = Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/"))
                .Where(f => Regex.IsMatch(File.ReadAllText(f), @"https://script\.google\.com/macros/s/[A-Za-z0-9_-]{10,}"))
                .Select(f => Path.GetFileName(f))
                .ToArray();
            Assert.Empty(others);
        }

        [Fact]
        public void PublicKey_RejectsWeakOrOddKeys()
        {
            Assert.False(DevicePublicKey.TryParse(null, out _));
            Assert.False(DevicePublicKey.TryParse("{}", out _));
            Assert.False(DevicePublicKey.TryParse("{\"Modulus\":\"" + Convert.ToBase64String(new byte[128]) + "\",\"Exponent\":\"AQAB\"}", out _));
            using (var key = new TestKey())
            {
                JsonValue json = JsonParser.Parse(key.PublicKeyJson);
                Assert.False(DevicePublicKey.TryParse("{\"Modulus\":\"" + json["Modulus"].AsString + "\",\"Exponent\":\"AAE=\"}", out _));
                Assert.False(DevicePublicKey.TryParse("{\"Modulus\":\"" + json["Modulus"].AsString + "\",\"Exponent\":\"Ag==\"}", out _));
                Assert.True(DevicePublicKey.TryParse(key.PublicKeyJson, out _));
            }
        }

        [Fact]
        public void Transport_FollowsOnlyGoogleRedirects()
        {
            var origin = new Uri(DeviceTestKit.WebAppUrl);
            Assert.NotNull(HttpDeviceTransport.NextHop(origin, new Uri("https://script.googleusercontent.com/macros/echo?user_content_key=abc")));
            Assert.NotNull(HttpDeviceTransport.NextHop(origin, new Uri("https://script.google.com/macros/s/x/exec")));
            Assert.Null(HttpDeviceTransport.NextHop(origin, new Uri("http://script.googleusercontent.com/macros/echo")));
            Assert.Null(HttpDeviceTransport.NextHop(origin, new Uri("https://evil.example/macros/echo")));
            Assert.Null(HttpDeviceTransport.NextHop(origin, new Uri("https://script.googleusercontent.com.evil.example/x")));
            Assert.Null(HttpDeviceTransport.NextHop(origin, new Uri("https://script.googleusercontent.com:8443/x")));
            Assert.Null(HttpDeviceTransport.NextHop(origin, null));
        }

        [Fact]
        public void UninstallReportFile_HoldsOnlyMachineCodeLinkAndVersion()
        {
            string text = UninstallReportFile.Compose(DeviceTestKit.MachineCodeOfGuid, new Uri(DeviceTestKit.WebAppUrl), "0.1.0");
            Assert.Equal("maMay=" + DeviceTestKit.MachineCodeOfGuid + "\r\nlink=" + DeviceTestKit.WebAppUrl + "\r\nphienBan=0.1.0\r\n", text);
            Assert.Equal(DeviceLimits.UninstallReportTimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Regex.Match(File.ReadAllText(RepoLayout.PathOf("installer", "AIchatREVIT.iss")), @"UninstallReportSeconds = (\d+);").Groups[1].Value);
        }
    }
}
