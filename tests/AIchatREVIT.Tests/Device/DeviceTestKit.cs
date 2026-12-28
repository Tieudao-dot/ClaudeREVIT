using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Device;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Đồ nghề test quản lý thiết bị: khoá RSA THỬ sinh lúc chạy (không lưu, không commit), máy chủ giả ký phong bì đúng như
    /// Apps Script (giao-thuc.md mục 4), đồng hồ giả. Không gọi mạng.
    /// </summary>
    internal static class DeviceTestKit
    {
        public const string WebAppUrl = "https://script.google.com/macros/s/AKfycbTHU_khong_phai_that_0123456789/exec";
        public const string MachineGuid = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";
        public const string MachineCodeOfGuid = "RVT-78ED-5F4C-DB8A";

        public static string SampleFile => RepoLayout.PathOf("server", "apps-script", "test", "mau", "phong-bi-mau.json");

        public static JsonValue Sample => JsonParser.Parse(File.ReadAllText(SampleFile));

        public static string Utc(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        public static MachineInfo Machine(string? code = MachineCodeOfGuid, string user = "Nguyễn Văn A") =>
            new MachineInfo(code, "MAY-THU-01", user, "0.1.0", new[] { "2026", "2024" }, "2026");
    }

    /// <summary>Cặp khoá thử sinh lúc chạy test.</summary>
    internal sealed class TestKey : IDisposable
    {
        private readonly RSA _rsa;

        public TestKey()
        {
#if NETFRAMEWORK
            // .NET Framework: RSA.Create() là RSACryptoServiceProvider, đặt KeySize sau khi tạo vẫn sinh khoá 1024 bit.
            _rsa = new RSACryptoServiceProvider(2048);
#else
            _rsa = RSA.Create();
            _rsa.KeySize = 2048;
#endif
            RSAParameters p = _rsa.ExportParameters(false);
            if (_rsa.KeySize != 2048)
            {
                throw new InvalidOperationException("Khoá thử phải là RSA 2048 bit, được " + _rsa.KeySize);
            }

            PublicKeyJson = JsonValue.NewObject()
                .Add("Modulus", Convert.ToBase64String(p.Modulus!))
                .Add("Exponent", Convert.ToBase64String(p.Exponent!))
                .ToJson();
        }

        /// <summary>Đúng dạng chủ dự án dán vào DeviceServerSettings.PublicKeyJson.</summary>
        public string PublicKeyJson { get; }

        public DevicePublicKey PublicKey
        {
            get
            {
                DevicePublicKey.TryParse(PublicKeyJson, out DevicePublicKey? key);
                return key!;
            }
        }

        public DeviceServerConfig Config(string? repo = null) => new DeviceServerConfig(DeviceTestKit.WebAppUrl, PublicKeyJson, repo);

        /// <summary>Ký như Apps Script: chữ ký RSASSA-PKCS1-v1_5 SHA-256 trên byte ASCII của chuỗi base64 noiDung.</summary>
        public string Sign(string contentBase64) =>
            Convert.ToBase64String(_rsa.SignData(Encoding.ASCII.GetBytes(contentBase64), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

        public string Content(string contentJson) => Convert.ToBase64String(Encoding.UTF8.GetBytes(contentJson));

        public string Envelope(string contentJson)
        {
            string content = Content(contentJson);
            return JsonValue.NewObject().Add("v", 1).Add("noiDung", content).Add("chuKy", Sign(content)).ToJson();
        }

        public string OfflineCode(string contentJson)
        {
            string content = Content(contentJson);
            return EnvelopeReader.OfflinePrefix + "." + content + "." + Sign(content);
        }

        public void Dispose() => _rsa.Dispose();
    }

    internal sealed class FakeClock
    {
        public FakeClock(DateTime start)
        {
            Now = start;
        }

        public DateTime Now { get; set; }

        public void Advance(TimeSpan span) => Now += span;
    }

    /// <summary>
    /// Máy chủ giả: nhận thân POST, trả phong bì có chữ ký với đúng nonce, loại việc và mã máy của lời gọi. Trạng thái máy
    /// (<c>may</c>) đặt bằng <see cref="Machine"/>; key đúng là <see cref="ValidKey"/>.
    /// </summary>
    internal sealed class FakeDeviceServer : IDeviceTransport
    {
        private readonly TestKey _key;
        private readonly FakeClock _clock;
        private readonly object _gate = new object();
        private readonly List<string> _bodies = new List<string>();

        public FakeDeviceServer(TestKey key, FakeClock clock)
        {
            _key = key;
            _clock = clock;
            Machine = Pending();
        }

        /// <summary>Đối tượng <c>may</c> trả về (null: <c>"may":null</c>).</summary>
        public string? Machine { get; set; }

        public string ValidKey { get; set; } = "4LHR-7LTW-TLT5-SXQQ";

        /// <summary>Không trả lời được (mất mạng / máy chủ im lặng).</summary>
        public TransportOutcome? Fail { get; set; }

        /// <summary>Trả nguyên văn chữ này thay cho phong bì (HTML, lỗi không ký…).</summary>
        public string? RawAnswer { get; set; }

        /// <summary>Sửa nội dung trước khi ký (thử phát lại, máy khác…).</summary>
        public Func<JsonValue, JsonValue>? Tamper { get; set; }

        /// <summary>Ký bằng khoá khác (giả máy chủ); null: khoá đúng.</summary>
        public TestKey? SigningKey { get; set; }

        /// <summary>Trang Skill của máy chủ giả (phần D): tên → nội dung SKILL.md mà <c>goiSkill</c> gửi xuống.</summary>
        public Dictionary<string, string> SkillTexts { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Số skill tối đa mỗi trả lời <c>goiSkill</c> (phần còn lại vào <c>conLai</c>).</summary>
        public int SkillsPerAnswer { get; set; } = 20;

        /// <summary>Giữ lời gọi tới khi mở (thử không chặn luồng khởi động).</summary>
        public TaskCompletionSource<bool>? Hold { get; set; }

        /// <summary>Báo khi một yêu cầu đã tới máy chủ (trước khi chờ <see cref="Hold"/>), để test khỏi phải dò theo giờ.</summary>
        public TaskCompletionSource<bool>? Received { get; set; }

        public int Calls
        {
            get { lock (_gate) { return _bodies.Count; } }
        }

        public IReadOnlyList<string> Bodies
        {
            get { lock (_gate) { return _bodies.ToArray(); } }
        }

        public static string Pending(string? requestedAt = null) =>
            "{\"trangThai\":\"choDuyet\",\"daXinLuc\":" + Str(requestedAt) + ",\"kichHoatLuc\":null,\"hetHan\":null,\"thoiHanNgay\":null,"
            + "\"baoTruocNgay\":[],\"daHetHan\":false,\"duocDung\":false,\"capNhat\":null,\"tinNhan\":null,\"skill\":null}";

        public static string Active(DateTime? expires = null, string? message = null, string? update = null, int[]? warn = null, string? skill = null) =>
            "{\"trangThai\":\"active\",\"daXinLuc\":\"2026-12-09T03:00:00Z\",\"kichHoatLuc\":\"2026-12-09T03:00:00Z\",\"hetHan\":"
            + Str(expires.HasValue ? DeviceTestKit.Utc(expires.Value) : null) + ",\"thoiHanNgay\":" + (expires.HasValue ? "30" : "null")
            + ",\"baoTruocNgay\":[" + string.Join(",", warn ?? new[] { 7, 3, 1 }) + "],\"daHetHan\":false,\"duocDung\":true,\"capNhat\":"
            + (update ?? "null") + ",\"tinNhan\":" + (message == null ? "null" : "{\"ma\":\"fc01a44dbf659bce\",\"noiDung\":" + JsonWriter.Quote(message) + "}")
            + ",\"skill\":" + (skill ?? "null") + "}";

        public static string Disabled() =>
            "{\"trangThai\":\"disabled\",\"daXinLuc\":\"2026-12-09T03:00:00Z\",\"kichHoatLuc\":null,\"hetHan\":null,\"thoiHanNgay\":null,"
            + "\"baoTruocNgay\":[],\"daHetHan\":false,\"duocDung\":false,\"capNhat\":null,\"tinNhan\":null,\"skill\":null}";

        public async Task<TransportResult> PostAsync(Uri webApp, string jsonBody, TimeSpan timeout, CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                _bodies.Add(jsonBody);
            }

            Received?.TrySetResult(true);
            if (Hold != null)
            {
                await Hold.Task.ConfigureAwait(false);
            }

            if (Fail.HasValue)
            {
                return new TransportResult(Fail.Value);
            }

            if (RawAnswer != null)
            {
                return new TransportResult(TransportOutcome.Answered, RawAnswer);
            }

            JsonValue request = JsonParser.Parse(jsonBody);
            string viec = request["viec"].AsString!;
            string ok = "ok";
            string? error = null;
            string? may = Machine;
            bool email = false;
            if (viec == "nhapKey")
            {
                if (request["key"].AsString != ValidKey)
                {
                    ok = "loi";
                    error = "KEY_SAI";
                    may = null;
                }
                else if (Machine != null && Machine.Contains("\"disabled\""))
                {
                    ok = "loi";
                    error = "MAY_BI_KHOA";
                }
                else
                {
                    may = Active();
                    Machine = may;
                }
            }
            else if (viec == "xinKichHoat")
            {
                if (Machine == null || Machine.Contains("\"choDuyet\""))
                {
                    may = Pending(DeviceTestKit.Utc(_clock.Now));
                    Machine = may;
                }

                email = true;
            }

            string extra = string.Empty;
            if (viec == "goiSkill")
            {
                // Như máy chủ thật: không đổi trạng thái đã lưu của add-in (may null), gửi nội dung theo thứ tự xin.
                may = null;
                var names = new List<string>();
                foreach (JsonValue n in request["ten"].Items)
                {
                    if (n.AsString != null && SkillTexts.ContainsKey(n.AsString))
                    {
                        names.Add(n.AsString);
                    }
                }

                var items = new List<string>();
                for (int i = 0; i < names.Count && i < SkillsPerAnswer; i++)
                {
                    string text = SkillTexts[names[i]];
                    items.Add("{\"ten\":" + JsonWriter.Quote(names[i]) + ",\"sha256\":\"" + AdminSkillTestKit.Sha(text) + "\",\"noiDung\":" + JsonWriter.Quote(text) + "}");
                }

                var rest = new List<string>();
                for (int i = SkillsPerAnswer; i < names.Count; i++)
                {
                    rest.Add(JsonWriter.Quote(names[i]));
                }

                extra = ",\"goiSkill\":[" + string.Join(",", items) + "],\"conLai\":[" + string.Join(",", rest) + "]";
            }

            string content = "{\"v\":1,\"loai\":" + JsonWriter.Quote(viec) + ",\"ketQua\":\"" + ok + "\",\"maLoi\":" + Str(error)
                + ",\"maMay\":" + JsonWriter.Quote(request["maMay"].AsString ?? string.Empty) + ",\"nonce\":" + JsonWriter.Quote(request["nonce"].AsString ?? string.Empty)
                + ",\"lucMayChu\":\"" + DeviceTestKit.Utc(_clock.Now) + "\",\"may\":" + (may ?? "null")
                + (viec == "xinKichHoat" ? ",\"daGuiEmail\":" + (email ? "true" : "false") : string.Empty) + extra + "}";
            if (Tamper != null)
            {
                content = Tamper(JsonParser.Parse(content)).ToJson();
            }

            return new TransportResult(TransportOutcome.Answered, (SigningKey ?? _key).Envelope(content));
        }

        private static string Str(string? value) => value == null ? "null" : JsonWriter.Quote(value);
    }

    /// <summary>Dịch vụ thiết bị dựng sẵn cho test: máy chủ giả, đồng hồ giả, file trạng thái trong bộ nhớ, không có vòng hỏi thật.</summary>
    internal sealed class DeviceRig : IDisposable
    {
        public DeviceRig(DateTime? start = null, MachineInfo? machine = null, IDeviceStateStore? store = null, string? repo = null, IAdminSkillStore? adminSkills = null)
        {
            Key = new TestKey();
            Clock = new FakeClock(start ?? new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
            Server = new FakeDeviceServer(Key, Clock);
            Store = store ?? new MemoryDeviceStateStore();
            var options = new DeviceServiceOptions(Key.Config(repo), Store, Server, machine ?? DeviceTestKit.Machine())
            {
                ClockUtc = () => Clock.Now,
                Delay = (span, token) =>
                {
                    lock (Delays)
                    {
                        Delays.Add(span);
                    }

                    return Task.Delay(Timeout.Infinite, token);
                },
                ClaudeCodeVersion = token => Task.FromResult<string?>("2.1.340"),
                AdminSkillStore = adminSkills,
            };
            Service = new DeviceService(options);
        }

        public TestKey Key { get; }

        public FakeClock Clock { get; }

        public FakeDeviceServer Server { get; }

        public IDeviceStateStore Store { get; }

        public DeviceService Service { get; }

        public List<TimeSpan> Delays { get; } = new List<TimeSpan>();

        /// <summary>
        /// Hỏi máy chủ (bỏ qua giới hạn một phút bằng cách đẩy đồng hồ). Lần hỏi nền do CheckBeforeTurn mở còn chạy thì chờ
        /// nó xong rồi hỏi lại, để kết quả là của lần hỏi này.
        /// </summary>
        public async Task<DeviceActionResult> CheckAsync()
        {
            for (int i = 0; ; i++)
            {
                Clock.Advance(DeviceLimits.ManualCheckMinInterval + TimeSpan.FromSeconds(1));
                DeviceActionResult result = await Service.CheckNowAsync().ConfigureAwait(false);
                if (result.Outcome != DeviceActionOutcome.Busy || i >= 500)
                {
                    return result;
                }

                await Task.Delay(10).ConfigureAwait(false);
            }
        }

        public void Dispose()
        {
            Service.Dispose();
            Key.Dispose();
        }
    }
}
