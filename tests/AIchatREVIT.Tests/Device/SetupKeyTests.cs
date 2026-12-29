using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Quyết định của bước "key lúc cài đặt" (docs/key-cai-dat/ke-hoach.md, bảng 1.3 và mục 3), trên máy chủ giả ký bằng khoá
    /// thử sinh lúc chạy. Không gọi mạng.
    /// </summary>
    public sealed class SetupKeyTests
    {
        private const string Good = "CD-AAAA-BBBB-CCCC-DDDD";

        // ---------------- Máy mới ----------------

        [Fact]
        public async Task NewMachine_AsksForTheKey_SendsTheEmailOnce_AndResendSendsAgain()
        {
            using (var rig = new Rig())
            {
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
                Assert.Empty(rig.Server.Bodies);

                Assert.Equal(SetupKeyResult.NeedKeySent, await rig.Flow().RequestAsync(false));
                rig.Server.Email = "daGuiTruocDo";
                Assert.Equal(SetupKeyResult.NeedKeySentBefore, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.NeedKeySentBefore, await rig.Flow().RequestAsync(true));

                Assert.Equal(new bool?[] { true, false, true }, rig.Server.Bodies.Select(b => JsonParser.Parse(b)["guiEmail"].AsBoolean).ToArray());
                JsonValue body = JsonParser.Parse(rig.Server.Bodies[0]);
                Assert.Equal("xinCaiDat", body["viec"].AsString);
                Assert.Equal(DeviceTestKit.MachineCodeOfGuid, body["maMay"].AsString);
                Assert.Equal("26.12.10", body["phienBan"].AsString);
                Assert.Equal(new[] { "2024", "2026" }, body["doiRevit"].Items.Select(i => i.AsString).ToArray());
                Assert.True(body["banClaudeCode"].IsMissing);
                Assert.True(body["doiRevitDangChay"].IsMissing);
                Assert.True(body["key"].IsMissing);
            }
        }

        /// <summary>
        /// Đã gửi từ trước (file đánh dấu) mà Nhật ký máy chủ không còn: máy chủ trả email null cho lời hỏi không xin email. Vẫn là
        /// "đã gửi trước đó", để trang key còn hướng dẫn và số liên hệ.
        /// </summary>
        [Fact]
        public async Task SentBefore_ButTheServerLogForgot_IsStillSentBefore()
        {
            using (var rig = new Rig())
            {
                await rig.Flow().RequestAsync(false);
                rig.Server.Email = null;
                Assert.Equal(SetupKeyResult.NeedKeySentBefore, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.NeedKey, await rig.Flow().RequestAsync(true)); // Xin email mà không có trạng thái: không đoán.
            }
        }

        [Fact]
        public async Task EmailThatCouldNotBeSent_IsTriedAgainNextTime()
        {
            using (var rig = new Rig())
            {
                rig.Server.Email = "chuaGui";
                Assert.Equal(SetupKeyResult.NeedKeyNotSent, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.NeedKeyNotSent, await rig.Flow().RequestAsync(false));
                Assert.All(rig.Server.Bodies, b => Assert.True(JsonParser.Parse(b)["guiEmail"].AsBoolean));
            }
        }

        [Fact]
        public async Task RightKey_IsAccepted_AndReinstallingDoesNotAskAgain_ButTheAddinStateIsNotTouched()
        {
            using (var rig = new Rig())
            {
                await rig.Flow().RequestAsync(false);
                Assert.Equal(SetupKeyResult.KeyAccepted, await rig.Flow().SubmitAsync(" cd aaaa bbbb cccc dddd "));
                Assert.Equal(Good, JsonParser.Parse(rig.Server.Bodies.Last())["key"].AsString);
                Assert.True(File.Exists(rig.PathOf(SetupKeyFlow.CertificateFileName)));

                // Phong bì của bộ cài không bao giờ thành trạng thái của add-in.
                Assert.False(File.Exists(rig.PathOf(DeviceStateFile.FileName)));

                rig.Server.Fail = TransportOutcome.NoNetwork; // Gỡ rồi cài lại, không mạng: vẫn không hỏi.
                int calls = rig.Server.Bodies.Count;
                Assert.Equal(SetupKeyResult.NotNeeded, rig.Flow().CheckLocal());
                Assert.Equal(SetupKeyResult.NotNeeded, await rig.Flow().RequestAsync(false));
                Assert.Equal(calls, rig.Server.Bodies.Count);
            }
        }

        [Theory]
        [InlineData("KEY_SAI", SetupKeyResult.KeyWrong)]
        [InlineData("KEY_SAI_DINH_DANG", SetupKeyResult.KeyBadFormat)]
        [InlineData("QUA_GIOI_HAN", SetupKeyResult.TooMany)]
        [InlineData("BAN", SetupKeyResult.Busy)]
        [InlineData("MAY_BI_KHOA", SetupKeyResult.MachineDisabled)]
        [InlineData("CHUA_CAU_HINH", SetupKeyResult.ServerNotReady)]
        [InlineData("CHUA_DUNG_SHEET", SetupKeyResult.ServerNotReady)]
        [InlineData("LOI_MAY_CHU", SetupKeyResult.ServerNotReady)]
        [InlineData("YEU_CAU_HONG", SetupKeyResult.BadData)]
        public async Task KeyErrors_DoNotLetTheInstallThrough(string code, SetupKeyResult expected)
        {
            using (var rig = new Rig())
            {
                rig.Server.Error = code;
                Assert.Equal(expected, await rig.Flow().SubmitAsync(Good));
                Assert.False(File.Exists(rig.PathOf(SetupKeyFlow.CertificateFileName)));
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
            }
        }

        [Theory]
        [InlineData("QUA_GIOI_HAN", SetupKeyResult.Busy)] // giới hạn máy mới của cả máy chủ, không phải "thử quá nhiều"
        [InlineData("BAN", SetupKeyResult.Busy)]
        [InlineData("MAY_BI_KHOA", SetupKeyResult.MachineDisabled)]
        [InlineData("CHUA_DUNG_SHEET", SetupKeyResult.ServerNotReady)]
        public async Task RequestErrors_AreMapped(string code, SetupKeyResult expected)
        {
            using (var rig = new Rig())
            {
                rig.Server.Error = code;
                Assert.Equal(expected, await rig.Flow().RequestAsync(false));
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("4LHR-7LTW-TLT5-SXQQ")] // key kích hoạt, không phải key cài
        public async Task BadShape_IsNotSent(string? typed)
        {
            using (var rig = new Rig())
            {
                Assert.Equal(SetupKeyResult.KeyBadFormat, await rig.Flow().SubmitAsync(typed));
                Assert.Empty(rig.Server.Bodies);
            }
        }

        // ---------------- Những lần không hỏi key ----------------

        [Fact]
        public async Task ServerSaysNoKeyNeeded_InstallsStraightAway()
        {
            // Máy đã Active (kể cả từ 26.12.10, người dùng Windows khác, hay chủ dự án đổi Active trước khi khách nhập key).
            using (var rig = new Rig())
            {
                rig.Server.CanKey = false;
                Assert.Equal(SetupKeyResult.NotNeeded, await rig.Flow().RequestAsync(false));
            }
        }

        [Fact]
        public void SignedActiveStateOfTheAddin_MeansNoKey_WithoutTheNetwork()
        {
            using (var rig = new Rig())
            {
                rig.SaveAddinState(FakeDeviceServer.Active());
                Assert.Equal(SetupKeyResult.NotNeeded, rig.Flow().CheckLocal());
                Assert.Empty(rig.Server.Bodies);
            }
        }

        [Fact]
        public void PendingStateOfTheAddin_OrAStateOfAnotherMachineOrKey_StillAsks()
        {
            using (var rig = new Rig())
            {
                rig.SaveAddinState(FakeDeviceServer.Pending());
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
                rig.SaveAddinState(FakeDeviceServer.Active(), machineCode: "RVT-0000-0000-0000");
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
                using (var forger = new TestKey())
                {
                    rig.SaveAddinState(FakeDeviceServer.Active(), signer: forger);
                    Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
                }
            }
        }

        [Fact]
        public async Task DisabledStateOnDisk_OverridesTheCertificate_AndTheServerDecides()
        {
            using (var rig = new Rig())
            {
                Assert.Equal(SetupKeyResult.KeyAccepted, await rig.Flow().SubmitAsync(Good));
                rig.SaveAddinState(FakeDeviceServer.Disabled());
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());

                rig.Server.Error = "MAY_BI_KHOA";
                Assert.Equal(SetupKeyResult.MachineDisabled, await rig.Flow().RequestAsync(false));

                rig.Server.Error = null;
                rig.Server.CanKey = false; // chủ dự án bật lại
                Assert.Equal(SetupKeyResult.NotNeeded, await rig.Flow().RequestAsync(false));
            }
        }

        [Theory]
        [InlineData("other-signer")]
        [InlineData("other-machine")]
        [InlineData("status-envelope")]
        [InlineData("error-envelope")]
        [InlineData("garbage")]
        public void ForgedCertificate_IsIgnored(string how)
        {
            using (var rig = new Rig())
            using (var forger = new TestKey())
            {
                string machine = how == "other-machine" ? "RVT-0000-0000-0000" : DeviceTestKit.MachineCodeOfGuid;
                string kind = how == "status-envelope" ? "trangThai" : "keyCaiDat";
                string result = how == "error-envelope" ? "loi" : "ok";
                string content = "{\"v\":1,\"loai\":\"" + kind + "\",\"ketQua\":\"" + result + "\",\"maMay\":\"" + machine
                    + "\",\"nonce\":\"n0123456789abcdef\",\"lucMayChu\":\"2026-12-28T03:00:00Z\",\"may\":null}";
                string envelope = how == "garbage" ? "khong phai JSON" : (how == "other-signer" ? forger : rig.Key).Envelope(content);
                Directory.CreateDirectory(Path.GetDirectoryName(rig.PathOf(SetupKeyFlow.CertificateFileName))!);
                File.WriteAllText(rig.PathOf(SetupKeyFlow.CertificateFileName), envelope);
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
            }
        }

        // ---------------- Mạng và phong bì ----------------

        [Theory]
        [InlineData(TransportOutcome.NoNetwork)]
        [InlineData(TransportOutcome.ServerNoAnswer)]
        public async Task NoAnswer_DoesNotInstall(TransportOutcome outcome)
        {
            using (var rig = new Rig())
            {
                rig.Server.Fail = outcome;
                Assert.Equal(SetupKeyResult.NoNetwork, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.NoNetwork, await rig.Flow().SubmitAsync(Good));
            }
        }

        [Theory]
        [InlineData("<html>Sign in</html>")]
        [InlineData("{\"v\":1,\"loi\":{\"maLoi\":\"CHUA_CAU_HINH\",\"lucMayChu\":\"2026-12-28T03:00:00Z\"}}")]
        public async Task UnsignedAnswers_MeanTheServerIsNotReady(string raw)
        {
            using (var rig = new Rig())
            {
                rig.Server.Raw = raw;
                Assert.Equal(SetupKeyResult.ServerNotReady, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.ServerNotReady, await rig.Flow().SubmitAsync(Good));
            }
        }

        [Fact]
        public async Task OldServer_AnsweringViecLa_MeansNotReady()
        {
            using (var rig = new Rig())
            {
                rig.Server.Raw = rig.Key.Envelope("{\"v\":1,\"loai\":\"xinCaiDat\",\"ketQua\":\"loi\",\"maLoi\":\"VIEC_LA\",\"maMay\":null,\"nonce\":null,"
                    + "\"lucMayChu\":\"2026-12-28T03:00:00Z\",\"may\":null}");
                Assert.Equal(SetupKeyResult.ServerNotReady, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.ServerNotReady, await rig.Flow().SubmitAsync(Good));
            }
        }

        [Theory]
        [InlineData("maMay", "RVT-0000-0000-0000")]
        [InlineData("nonce", "n-cu-0123456789abcdef")]
        [InlineData("loai", "trangThai")]
        public async Task WrongMachine_Replay_OrWrongKind_IsNotTrusted(string field, string value)
        {
            using (var rig = new Rig())
            {
                rig.Server.Override = (field, value);
                rig.Server.CanKey = false;
                Assert.Equal(SetupKeyResult.BadData, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.BadData, await rig.Flow().SubmitAsync(Good));
                Assert.False(File.Exists(rig.PathOf(SetupKeyFlow.CertificateFileName)));
            }
        }

        [Fact]
        public async Task WrongSignature_IsNotTrusted_AndAnOkWithoutCaiDatIsNotAPass()
        {
            using (var rig = new Rig())
            using (var forger = new TestKey())
            {
                rig.Server.Signer = forger;
                rig.Server.CanKey = false;
                Assert.Equal(SetupKeyResult.BadData, await rig.Flow().RequestAsync(false));
                Assert.Equal(SetupKeyResult.BadData, await rig.Flow().SubmitAsync(Good));

                rig.Server.Signer = null;
                rig.Server.OmitInstall = true;
                Assert.Equal(SetupKeyResult.BadData, await rig.Flow().RequestAsync(false));
            }
        }

        [Fact]
        public async Task NotConnected_OrNoMachineCode_NeverPasses()
        {
            using (var rig = new Rig())
            {
                var notConnected = new SetupKeyFlow(new SetupKeyOptions(new DeviceServerConfig("", "", null), rig.Server, DeviceTestKit.Machine(), rig.Data));
                Assert.Equal(SetupKeyResult.NotConnected, notConnected.CheckLocal());
                Assert.Equal(SetupKeyResult.NotConnected, await notConnected.RequestAsync(false));
                Assert.Equal(SetupKeyResult.NotConnected, await notConnected.SubmitAsync(Good));

                var noCode = new SetupKeyFlow(new SetupKeyOptions(rig.Key.Config(), rig.Server, DeviceTestKit.Machine(code: null), rig.Data));
                Assert.Equal(SetupKeyResult.NoMachineCode, noCode.CheckLocal());
                Assert.Equal(SetupKeyResult.NoMachineCode, await noCode.SubmitAsync(Good));
                Assert.Empty(rig.Server.Bodies);
            }
        }

        // ---------------- Mã ngoại tuyến ----------------

        [Fact]
        public async Task OfflineCode_Pasted_WithLineBreaks_InstallsWithoutNetwork_AndTheAddinDoesNotAskAgain()
        {
            using (var rig = new Rig())
            {
                rig.Server.Fail = TransportOutcome.NoNetwork;
                string code = rig.Offline(FakeDeviceServer.Active());
                Assert.True(code.Length > 400);
                string pasted = "  " + string.Join("\r\n", Enumerable.Range(0, (code.Length + 63) / 64).Select(i => code.Substring(i * 64, Math.Min(64, code.Length - (i * 64))))) + "\r\n";

                Assert.Equal(SetupKeyResult.KeyAccepted, await rig.Flow().SubmitAsync(pasted));
                Assert.Empty(rig.Server.Bodies);

                using (var addin = new DeviceService(new DeviceServiceOptions(rig.Key.Config(), new DeviceStateFile(rig.Data), rig.Server, DeviceTestKit.Machine())
                {
                    ClockUtc = () => rig.Clock.Now,
                }))
                {
                    Assert.Equal(DeviceStatusKind.Active, addin.Status.Kind);
                }

                Assert.Equal(SetupKeyResult.NotNeeded, rig.Flow().CheckLocal());
            }
        }

        [Theory]
        [InlineData("expired", SetupKeyResult.OfflineCodeExpired)]
        [InlineData("machine", SetupKeyResult.WrongMachine)]
        [InlineData("signer", SetupKeyResult.OfflineCodeInvalid)]
        [InlineData("pending", SetupKeyResult.OfflineCodeInvalid)]
        [InlineData("disabled", SetupKeyResult.MachineDisabled)]
        [InlineData("cut", SetupKeyResult.OfflineCodeInvalid)]
        public async Task BadOfflineCode_DoesNotInstall(string how, SetupKeyResult expected)
        {
            using (var rig = new Rig())
            using (var forger = new TestKey())
            {
                string may = how == "pending" ? FakeDeviceServer.Pending() : how == "disabled" ? FakeDeviceServer.Disabled() : FakeDeviceServer.Active();
                string code = rig.Offline(may, machineCode: how == "machine" ? "RVT-0000-0000-0000" : DeviceTestKit.MachineCodeOfGuid,
                    signer: how == "signer" ? forger : null, validFor: how == "expired" ? TimeSpan.FromDays(-1) : TimeSpan.FromDays(30));
                if (how == "cut")
                {
                    code = code.Substring(0, code.Length - 40);
                }

                Assert.Equal(expected, await rig.Flow().SubmitAsync(code));
                Assert.False(File.Exists(rig.PathOf(DeviceStateFile.FileName)));
                Assert.Equal(SetupKeyResult.NeedKey, rig.Flow().CheckLocal());
            }
        }

        [Fact]
        public async Task OfflineCodeOlderThanWhatTheMachineKnows_IsRefused()
        {
            using (var rig = new Rig())
            {
                string old = rig.Offline(FakeDeviceServer.Active());
                rig.Clock.Advance(TimeSpan.FromHours(1));
                rig.SaveAddinState(FakeDeviceServer.Pending());
                Assert.Equal(SetupKeyResult.OfflineCodeOld, await rig.Flow().SubmitAsync(old));
            }
        }

        // ---------------- Chương trình phụ: tham số và file kết quả ----------------

        [Fact]
        public async Task Command_WritesOnlyTheCodeAndTheMachineCode_AndReadsTheKeyFromAFile()
        {
            using (var rig = new Rig())
            {
                Directory.CreateDirectory(rig.Data);
                string result = Path.Combine(rig.Data, "kq.txt");
                string key = Path.Combine(rig.Data, "key.txt");
                File.WriteAllText(key, Good, System.Text.Encoding.UTF8); // có BOM, như SaveStringsToUTF8File
                string? version = null;
                string[]? revits = null;
                SetupKeyFlow Create(string v, IReadOnlyList<string> r)
                {
                    version = v;
                    revits = r.ToArray();
                    return rig.Flow();
                }

                Assert.True(await SetupKeyCommand.RunAsync(new[] { "check", result, "26.12.10", "2024,2026" }, Create));
                Assert.Equal(new[] { "NEED_KEY_SENT", DeviceTestKit.MachineCodeOfGuid }, File.ReadAllLines(result));
                Assert.Equal("26.12.10", version);
                Assert.Equal(new[] { "2024", "2026" }, revits);

                Assert.True(await SetupKeyCommand.RunAsync(new[] { "key", result, "26.12.10", "2024", key }, Create));
                Assert.Equal("KEY_OK", File.ReadAllLines(result)[0]);
                Assert.True(await SetupKeyCommand.RunAsync(new[] { "local", result, "26.12.10", "2024" }, Create));
                Assert.Equal("NOT_NEEDED", File.ReadAllLines(result)[0]);
            }
        }

        [Theory]
        [InlineData()]
        [InlineData("check", "kq")]
        [InlineData("xoa", "kq", "1", "2024")]
        [InlineData("key", "kq", "1", "2024")] // thiếu file key
        [InlineData("check", "kq", "1", "2024", "key")] // thừa
        public async Task Command_WithWrongArguments_DoesNothing(params string[] args)
        {
            Assert.False(await SetupKeyCommand.RunAsync(args, (v, r) => throw new InvalidOperationException("không được dựng")));
        }

        [Fact]
        public void EveryResultHasItsOwnCode()
        {
            string[] codes = Enum.GetValues(typeof(SetupKeyResult)).Cast<SetupKeyResult>().Select(SetupKeyCommand.Code).ToArray();
            Assert.Equal(codes.Length, codes.Distinct().Count());
        }

        [Fact]
        public void TheHelperUsesTheSameDataFolder_AsTheAddin()
        {
            string program = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.SetupKey", "Program.cs"));
            Assert.Contains("Path.Combine(localAppData, \"AIchatREVIT\")", program);
            Assert.EndsWith("AIchatREVIT", ClaudeWorkspace.ForCurrentUser().DataDirectory);
        }

        /// <summary>Máy build trên main chỉ hỏi chương trình phụ đã nối câu 'local' (test-installer.ps1): câu đó không gọi máy chủ.</summary>
        [Fact]
        public async Task TheLocalQuestion_NeverCallsTheServer()
        {
            using (var rig = new Rig())
            {
                Directory.CreateDirectory(rig.Data);
                string result = Path.Combine(rig.Data, "kq.txt");
                Assert.True(await SetupKeyCommand.RunAsync(new[] { "local", result, "26.12.11", "2024" }, (v, r) => rig.Flow()));
                Assert.Equal("NEED_KEY", File.ReadAllLines(result)[0]);
                Assert.Empty(rig.Server.Bodies);
            }
        }

        // ---------------- Đồ nghề ----------------

        private sealed class Rig : IDisposable
        {
            public Rig()
            {
                Server = new InstallServer(Key, Clock);
                Data = Path.Combine(Path.GetTempPath(), "aichat-cai-" + Guid.NewGuid().ToString("N"));
            }

            public TestKey Key { get; } = new TestKey();

            public FakeClock Clock { get; } = new FakeClock(new DateTime(2026, 12, 28, 3, 0, 0, DateTimeKind.Utc));

            public InstallServer Server { get; }

            public string Data { get; }

            public string PathOf(string file) => Path.Combine(Data, DeviceStateFile.FolderName, file);

            /// <summary>Mỗi lần một đối tượng mới, như mỗi lần bộ cài chạy chương trình phụ.</summary>
            public SetupKeyFlow Flow() => new SetupKeyFlow(new SetupKeyOptions(Key.Config(), Server,
                new MachineInfo(DeviceTestKit.MachineCodeOfGuid, "MAY-CAI-01", "nguoicai", "26.12.10", new[] { "2026", "2024" }, null), Data)
            {
                ClockUtc = () => Clock.Now,
            });

            public void SaveAddinState(string may, string machineCode = DeviceTestKit.MachineCodeOfGuid, TestKey? signer = null)
            {
                TestKey key = signer ?? Key;
                string content = key.Content("{\"v\":1,\"loai\":\"trangThai\",\"ketQua\":\"ok\",\"maMay\":\"" + machineCode + "\",\"nonce\":\"n\",\"lucMayChu\":\""
                    + DeviceTestKit.Utc(Clock.Now) + "\",\"may\":" + may + "}");
                new DeviceStateFile(Data).Update(s =>
                {
                    s.EnvelopeContent = content;
                    s.EnvelopeSignature = key.Sign(content);
                });
            }

            public string Offline(string may, string machineCode = DeviceTestKit.MachineCodeOfGuid, TestKey? signer = null, TimeSpan? validFor = null) =>
                (signer ?? Key).OfflineCode("{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maMay\":\"" + machineCode + "\",\"nonce\":null,\"lucMayChu\":\""
                    + DeviceTestKit.Utc(Clock.Now) + "\",\"hieuLucDen\":\"" + DeviceTestKit.Utc(Clock.Now + (validFor ?? TimeSpan.FromDays(30))) + "\",\"may\":" + may + "}");

            public void Dispose()
            {
                Key.Dispose();
                if (Directory.Exists(Data))
                {
                    Directory.Delete(Data, true);
                }
            }
        }

        private sealed class InstallServer : IDeviceTransport
        {
            private readonly TestKey _key;
            private readonly FakeClock _clock;

            public InstallServer(TestKey key, FakeClock clock)
            {
                _key = key;
                _clock = clock;
            }

            public List<string> Bodies { get; } = new List<string>();

            public bool CanKey { get; set; } = true;

            public string? Email { get; set; } = "daGui";

            public string? Error { get; set; }

            public string? Raw { get; set; }

            public bool OmitInstall { get; set; }

            public TestKey? Signer { get; set; }

            public TransportOutcome? Fail { get; set; }

            public (string Field, string Value)? Override { get; set; }

            public Task<TransportResult> PostAsync(Uri webApp, string jsonBody, TimeSpan timeout, CancellationToken cancellationToken)
            {
                Assert.Equal(DeviceLimits.ServerTimeout, timeout);
                Bodies.Add(jsonBody);
                if (Fail.HasValue)
                {
                    return Task.FromResult(new TransportResult(Fail.Value));
                }

                if (Raw != null)
                {
                    return Task.FromResult(new TransportResult(TransportOutcome.Answered, Raw));
                }

                JsonValue request = JsonParser.Parse(jsonBody);
                string Field(string name, string value) => Override.HasValue && Override.Value.Field == name ? Override.Value.Value : value;
                string viec = request["viec"].AsString!;
                string content = "{\"v\":1,\"loai\":\"" + Field("loai", viec) + "\",\"ketQua\":\"" + (Error == null ? "ok" : "loi") + "\",\"maLoi\":"
                    + (Error == null ? "null" : "\"" + Error + "\"") + ",\"maMay\":\"" + Field("maMay", request["maMay"].AsString!) + "\",\"nonce\":\""
                    + Field("nonce", request["nonce"].AsString!) + "\",\"lucMayChu\":\"" + DeviceTestKit.Utc(_clock.Now) + "\",\"may\":null"
                    + (viec == "xinCaiDat" && Error == null && !OmitInstall
                        ? ",\"caiDat\":{\"canKey\":" + (CanKey ? "true" : "false") + ",\"email\":" + (CanKey && Email != null ? "\"" + Email + "\"" : "null") + "}"
                        : string.Empty)
                    + "}";
                if (viec == "keyCaiDat" && Error == null && request["key"].AsString != Good)
                {
                    content = content.Replace("\"ketQua\":\"ok\",\"maLoi\":null", "\"ketQua\":\"loi\",\"maLoi\":\"KEY_SAI\"");
                }

                return Task.FromResult(new TransportResult(TransportOutcome.Answered, (Signer ?? _key).Envelope(content)));
            }
        }
    }
}
