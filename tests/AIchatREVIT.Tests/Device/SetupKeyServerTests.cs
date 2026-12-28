using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Device;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Thử chéo key lúc cài đặt: phía C# của bộ cài nói chuyện với đúng mã máy chủ Apps Script (chạy bằng Node trên bộ giả Google,
    /// khoá và chuỗi bí mật thử). Máy không có Node thì bỏ qua.
    /// </summary>
    public sealed class SetupKeyServerTests
    {
        /// <summary>Ví dụ của giao-thuc.md mục 7.1 (chuỗi bí mật THỬ của file mẫu).</summary>
        private const string DocumentKey = "CD-6NS5-CBKV-87AS-RET3";

        [Theory]
        [InlineData(DocumentKey)]
        [InlineData("cd 6ns5 cbkv 87as ret3")]
        [InlineData("  CD_6NS5.CBKV,87AS-RET3\r\n")]
        [InlineData("CD6NS5CBKV87ASRET3")]
        public void Normalize_TheDocumentExample(string typed)
        {
            Assert.True(InstallKey.TryNormalize(typed, out string key));
            Assert.Equal(DocumentKey, key);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("6NS5-CBKV-87AS-RET3")]
        [InlineData("CD-6NS5-CBKV-87AS-RET")]
        [InlineData("CD-6NS5-CBKV-87AS-RET33")]
        [InlineData("CD-6NS5-CBKV-87AS-RET0")]
        [InlineData("AB-6NS5-CBKV-87AS-RET3")]
        [InlineData("CD-6NS5-CBKV-87AS-RET3 cam on ban nhe, day la key cua minh nhe ban oi, xin cam on")]
        public void Normalize_RejectsOtherShapes(string? typed) => Assert.False(InstallKey.TryNormalize(typed, out _));

        [Fact]
        public async Task TheInstallerSide_TalksToTheRealServerCode()
        {
            using (NodeServer? server = NodeServer.Start())
            {
                if (server == null)
                {
                    return;
                }

                string data = Path.Combine(Path.GetTempPath(), "aichat-cai-cheo-" + Guid.NewGuid().ToString("N"));
                try
                {
                    var config = new DeviceServerConfig(DeviceTestKit.WebAppUrl, server.PublicKeyJson, null);
                    Assert.True(config.IsConnected, config.Problem.ToString());
                    var flow = new SetupKeyFlow(new SetupKeyOptions(config, server, DeviceTestKit.Machine(), data));

                    Assert.Equal(SetupKeyResult.NeedKeySent, await flow.RequestAsync(false));
                    Assert.Equal(SetupKeyResult.NeedKeySentBefore, await flow.RequestAsync(false));
                    Assert.Equal(SetupKeyResult.KeyWrong, await flow.SubmitAsync("CD-2222-3333-4444-5555"));
                    Assert.Equal(SetupKeyResult.KeyAccepted, await flow.SubmitAsync(ServerKey(DeviceTestKit.MachineCodeOfGuid)));
                    Assert.Equal(SetupKeyResult.NotNeeded, flow.CheckLocal());

                    // Máy khác hay người dùng khác (chưa có giấy trên máy): máy chủ đã ghi là máy này không cần key nữa.
                    var other = new SetupKeyFlow(new SetupKeyOptions(config, server, DeviceTestKit.Machine(), data + "-2"));
                    Assert.Equal(SetupKeyResult.NotNeeded, await other.RequestAsync(false));
                }
                finally
                {
                    foreach (string folder in new[] { data, data + "-2" })
                    {
                        if (Directory.Exists(folder))
                        {
                            Directory.Delete(folder, true);
                        }
                    }
                }
            }
        }

        /// <summary>Key cài tính độc lập như máy chủ: HMAC-SHA256 của "cai-dat|mã máy", 80 bit đầu, bảng chữ của key.</summary>
        private static string ServerKey(string machineCode)
        {
            const string secret = "chuoi-bi-mat-THU-khong-dung-that-0123456789";
            byte[] mac;
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
            {
                mac = hmac.ComputeHash(Encoding.UTF8.GetBytes("cai-dat|" + machineCode));
            }

            var bits = new StringBuilder();
            for (int i = 0; i < 10; i++)
            {
                bits.Append(Convert.ToString(mac[i], 2).PadLeft(8, '0'));
            }

            var letters = new StringBuilder("CD");
            for (int i = 0; i < 80; i += 5)
            {
                if (i % 20 == 0)
                {
                    letters.Append('-');
                }

                letters.Append(DeviceKey.Alphabet[Convert.ToInt32(bits.ToString(i, 5), 2)]);
            }

            return letters.ToString();
        }

        private sealed class NodeServer : IDeviceTransport, IDisposable
        {
            private readonly Process _process;

            private NodeServer(Process process, string publicKey)
            {
                _process = process;
                PublicKeyJson = publicKey;
            }

            public string PublicKeyJson { get; }

            public static NodeServer? Start()
            {
                var start = new ProcessStartInfo("node", "\"" + RepoLayout.PathOf("server", "apps-script", "test", "cau-noi-cai-dat.js") + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = new UTF8Encoding(false),
                };
                Process? process;
                try
                {
                    process = Process.Start(start);
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    return null; // Không có Node trên máy.
                }

                string? key = process!.StandardOutput.ReadLine();
                Assert.False(string.IsNullOrEmpty(key), "cầu nối máy chủ không chạy được");
                return new NodeServer(process, key!);
            }

            public async Task<TransportResult> PostAsync(Uri webApp, string jsonBody, TimeSpan timeout, CancellationToken cancellationToken)
            {
                // Thân yêu cầu chỉ ASCII được gửi qua ống (chữ có dấu viết \uXXXX), để không phụ thuộc bảng mã của console.
                var ascii = new StringBuilder(jsonBody.Length);
                foreach (char c in jsonBody)
                {
                    if (c < 128)
                    {
                        ascii.Append(c);
                    }
                    else
                    {
                        ascii.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    }
                }

                await _process.StandardInput.WriteLineAsync(ascii.ToString()).ConfigureAwait(false);
                await _process.StandardInput.FlushAsync().ConfigureAwait(false);
                string? answer = await _process.StandardOutput.ReadLineAsync().ConfigureAwait(false);
                return new TransportResult(TransportOutcome.Answered, answer);
            }

            public void Dispose()
            {
                _process.StandardInput.Close();
                if (!_process.WaitForExit(30000))
                {
                    _process.Kill();
                }

                _process.Dispose();
            }
        }
    }
}
