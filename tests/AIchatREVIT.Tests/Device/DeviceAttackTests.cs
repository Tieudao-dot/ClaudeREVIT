using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Bước test quản lý thiết bị (bước 17): thử phá các chỗ bước 16 chưa thử — đường mạng thật (HttpDeviceTransport với máy chủ
    /// giả ở tầng HTTP: thân rất dài, nhỏ giọt mãi, chuyển hướng lạ), máy chủ trả rác qua cả dịch vụ, tự hỏi máy chủ trước khi
    /// khách đồng ý, file trạng thái hồi lại sau lỗi ghi, hai phiên Revit ghi dồn dập, mã ngoại tuyến và phong bì trực tuyến đổi
    /// vai cho nhau, thứ tự các cổng của khung chat. Không gọi mạng thật.
    /// </summary>
    public sealed class DeviceAttackTests
    {
        private static readonly Uri WebApp = new Uri(DeviceTestKit.WebAppUrl);

        // ---------- Đường mạng (HttpDeviceTransport) ----------

        [Fact]
        public async Task Transport_HugeAnswerWithoutLength_IsDropped_WithoutReadingItAll()
        {
            var endless = new EndlessStream();
            var handler = new FakeHandler(_ => Ok(new StreamContent(endless)));
            using (var transport = new HttpDeviceTransport(handler))
            {
                TransportResult result = await transport.PostAsync(WebApp, "{}", TimeSpan.FromSeconds(10), CancellationToken.None);
                Assert.Equal(TransportOutcome.ServerNoAnswer, result.Outcome);
                Assert.Null(result.Body);
                Assert.True(endless.BytesRead <= (DeviceLimits.MaxResponseChars * 4L) + 65536,
                    "Đọc " + endless.BytesRead + " byte: phải dừng ngay khi quá giới hạn, không đọc hết.");
            }
        }

        [Fact]
        public async Task Transport_AnswerWithAHugeLength_IsDropped_BeforeReading()
        {
            var endless = new EndlessStream();
            var handler = new FakeHandler(_ =>
            {
                var content = new StreamContent(endless);
                content.Headers.ContentLength = 1L << 40;
                return Ok(content);
            });
            using (var transport = new HttpDeviceTransport(handler))
            {
                TransportResult result = await transport.PostAsync(WebApp, "{}", TimeSpan.FromSeconds(10), CancellationToken.None);
                Assert.Equal(TransportOutcome.ServerNoAnswer, result.Outcome);
                Assert.Equal(0, endless.BytesRead);
            }
        }

        [Fact]
        public async Task Transport_AnswerThatTricklesForever_StopsAtTheTimeout_EvenIfTheStreamIgnoresCancellation()
        {
            var stuck = new StuckStream();
            var handler = new FakeHandler(_ => Ok(new StreamContent(stuck)));
            using (var transport = new HttpDeviceTransport(handler))
            {
                Task<TransportResult> call = transport.PostAsync(WebApp, "{}", TimeSpan.FromMilliseconds(300), CancellationToken.None);
                Task finished = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(20)));
                Assert.Same(call, finished);
                Assert.Equal(TransportOutcome.ServerNoAnswer, (await call).Outcome);
                Assert.True(stuck.Disposed, "Hết giờ phải đóng luồng đang đọc.");
            }
        }

        [Fact]
        public async Task Transport_FollowsGoogleRedirect_WithAGetWithoutBody_AndReadsTheAnswer()
        {
            var handler = new FakeHandler(request =>
            {
                if (request.Method == HttpMethod.Post)
                {
                    return Redirect(HttpStatusCode.Found, "https://script.googleusercontent.com/macros/echo?user_content_key=abc");
                }

                return Ok(new StringContent("{\"v\":1}", Encoding.UTF8, "application/json"));
            });
            using (var transport = new HttpDeviceTransport(handler))
            {
                TransportResult result = await transport.PostAsync(WebApp, "{\"maMay\":\"RVT-78ED-5F4C-DB8A\",\"tenMay\":\"MAY\"}", TimeSpan.FromSeconds(10), CancellationToken.None);
                Assert.Equal(TransportOutcome.Answered, result.Outcome);
                Assert.Equal("{\"v\":1}", result.Body);
                Assert.Equal(2, handler.Requests.Count);
                Assert.Equal("POST", handler.Requests[0].Method);
                Assert.Contains("tenMay", handler.Requests[0].Body);
                Assert.Equal("GET", handler.Requests[1].Method);
                Assert.Null(handler.Requests[1].Body); // không gửi lại dữ liệu máy
                Assert.Equal("script.googleusercontent.com", handler.Requests[1].Uri.Host);
            }
        }

        [Theory]
        [InlineData("https://evil.example/macros/echo")]
        [InlineData("http://script.googleusercontent.com/macros/echo")]
        [InlineData("https://script.googleusercontent.com.evil.example/x")]
        [InlineData("//evil.example/x")]
        public async Task Transport_RedirectOutsideGoogle_IsNotFollowed(string location)
        {
            var handler = new FakeHandler(_ => Redirect(HttpStatusCode.Found, location));
            using (var transport = new HttpDeviceTransport(handler))
            {
                TransportResult result = await transport.PostAsync(WebApp, "{}", TimeSpan.FromSeconds(10), CancellationToken.None);
                Assert.Equal(TransportOutcome.ServerNoAnswer, result.Outcome);
                Assert.Single(handler.Requests);
            }
        }

        [Fact]
        public async Task Transport_RedirectLoop_StopsAfterTheLimit()
        {
            var handler = new FakeHandler(_ => Redirect(HttpStatusCode.Found, "https://script.googleusercontent.com/macros/echo?k=1"));
            using (var transport = new HttpDeviceTransport(handler))
            {
                TransportResult result = await transport.PostAsync(WebApp, "{}", TimeSpan.FromSeconds(10), CancellationToken.None);
                Assert.Equal(TransportOutcome.ServerNoAnswer, result.Outcome);
                Assert.Equal(1 + DeviceLimits.MaxRedirects, handler.Requests.Count);
            }
        }

        [Fact]
        public async Task Transport_ServerErrorAndNoConnection_AreToldApart()
        {
            using (var transport = new HttpDeviceTransport(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))))
            {
                Assert.Equal(TransportOutcome.ServerNoAnswer, (await transport.PostAsync(WebApp, "{}", TimeSpan.FromSeconds(10), CancellationToken.None)).Outcome);
            }

            using (var transport = new HttpDeviceTransport(new FakeHandler(_ => throw new HttpRequestException("không phân giải được tên"))))
            {
                Assert.Equal(TransportOutcome.NoNetwork, (await transport.PostAsync(WebApp, "{}", TimeSpan.FromSeconds(10), CancellationToken.None)).Outcome);
            }
        }

        // ---------- Máy chủ trả rác qua cả dịch vụ ----------

        [Theory]
        [InlineData("huge")]
        [InlineData("deep")]
        [InlineData("array")]
        [InlineData("nul")]
        [InlineData("signedGarbage")]
        public async Task ServerGarbage_KeepsTheSavedState(string kind)
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active();
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                DeviceState before = rig.Store.Read();

                switch (kind)
                {
                    case "huge":
                        rig.Server.RawAnswer = "{\"v\":1,\"noiDung\":\"" + new string('A', 2_000_000) + "\",\"chuKy\":\"x\"}";
                        break;
                    case "deep":
                        rig.Server.RawAnswer = new string('[', 100_000);
                        break;
                    case "array":
                        rig.Server.RawAnswer = "[{\"v\":1,\"noiDung\":\"eyJ2IjoxfQ==\",\"chuKy\":\"\"}]";
                        break;
                    case "nul":
                        rig.Server.RawAnswer = "{\"v\":1,\"noiDung\":\"eyJ2Ijox\u0000fQ==\",\"chuKy\":\"AAAA\"}";
                        break;
                    default:
                        // Chữ ký đúng (máy chủ thật bị lỗi) nhưng nội dung không phải trạng thái máy.
                        rig.Server.RawAnswer = rig.Key.Envelope("{\"v\":1,\"may\":\"active\"}");
                        break;
                }

                DeviceActionResult result = await rig.CheckAsync();
                Assert.Contains(result.Outcome, new[] { DeviceActionOutcome.ServerNotReady, DeviceActionOutcome.BadData });
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                Assert.Equal(before.EnvelopeContent, rig.Store.Read().EnvelopeContent);
            }
        }

        // ---------- Mã ngoại tuyến và phong bì trực tuyến không đổi vai được ----------

        [Fact]
        public void OnlineEnvelope_PackedAsAnOfflineCode_IsRejected()
        {
            using (var key = new TestKey())
            {
                DevicePublicKey publicKey = key.PublicKey;
                string online = "{\"v\":1,\"loai\":\"trangThai\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
                    + "\",\"nonce\":\"0123456789abcdef0123\",\"lucMayChu\":\"2026-12-09T03:00:00Z\",\"hieuLucDen\":\"2027-01-01T00:00:00Z\",\"may\":" + FakeDeviceServer.Active() + "}";
                EnvelopeCheck check = EnvelopeReader.ReadOfflineCode(key.OfflineCode(online), publicKey, DeviceTestKit.MachineCodeOfGuid,
                    new DateTime(2026, 12, 9, 4, 0, 0, DateTimeKind.Utc), null);
                Assert.Equal(EnvelopeProblem.NotOfflineCode, check.Problem);

                // Và ngược lại: nội dung mã ngoại tuyến (nonce null) không dùng làm trả lời trực tuyến được.
                string offline = "{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
                    + "\",\"nonce\":null,\"lucMayChu\":\"2026-12-09T03:00:00Z\",\"hieuLucDen\":\"2027-01-01T00:00:00Z\",\"may\":" + FakeDeviceServer.Active() + "}";
                EnvelopeCheck asOnline = EnvelopeReader.ReadResponse(key.Envelope(offline), publicKey, DeviceTestKit.MachineCodeOfGuid, "0123456789abcdef0123", "trangThai");
                Assert.Equal(EnvelopeProblem.Replayed, asOnline.Problem);
            }
        }

        [Fact]
        public void OfflineCode_ForgedWithTheSampleTestKey_IsRejected_ByARealKeyBuild()
        {
            using (var real = new TestKey())
            using (var other = new TestKey())
            {
                string offline = "{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
                    + "\",\"nonce\":null,\"lucMayChu\":\"2026-12-09T03:00:00Z\",\"hieuLucDen\":\"2027-01-01T00:00:00Z\",\"may\":" + FakeDeviceServer.Active() + "}";
                EnvelopeCheck check = EnvelopeReader.ReadOfflineCode(other.OfflineCode(offline), real.PublicKey, DeviceTestKit.MachineCodeOfGuid,
                    new DateTime(2026, 12, 9, 4, 0, 0, DateTimeKind.Utc), null);
                Assert.Equal(EnvelopeProblem.BadSignature, check.Problem);
            }
        }

        // ---------- Không tự gửi dữ liệu trước khi khách đồng ý ----------

        [Fact]
        public async Task NoAutomaticCheck_BeforeTheCustomerAgrees_ThenWithinAMinute()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var server = new FakeDeviceServer(key, clock) { Machine = FakeDeviceServer.Active() };
                int consentWaits = 0;
                bool agreed = false;
                var options = new DeviceServiceOptions(key.Config(), new MemoryDeviceStateStore(), server, DeviceTestKit.Machine())
                {
                    ClockUtc = () => clock.Now,
                    MaySendAutomatically = () => Volatile.Read(ref agreed),
                    Delay = (span, token) =>
                    {
                        if (span == DeviceLimits.ConsentRecheckInterval)
                        {
                            Interlocked.Increment(ref consentWaits);
                            return Task.Delay(10, token);
                        }

                        return span == DeviceLimits.PollInterval ? Task.Delay(Timeout.Infinite, token) : Task.CompletedTask;
                    },
                };
                using (var service = new DeviceService(options))
                {
                    service.Start();
                    await Until(() => Volatile.Read(ref consentWaits) >= 3);
                    service.CheckBeforeTurn();
                    await Task.Delay(100);
                    Assert.Equal(0, server.Calls);

                    Volatile.Write(ref agreed, true);
                    await Until(() => server.Calls >= 1);
                    await Until(() => service.Status.Kind == DeviceStatusKind.Active);
                }
            }
        }

        [Fact]
        public async Task ConsentCheckThatThrows_CountsAsNotAgreed()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var server = new FakeDeviceServer(key, clock);
                int waits = 0;
                var options = new DeviceServiceOptions(key.Config(), new MemoryDeviceStateStore(), server, DeviceTestKit.Machine())
                {
                    ClockUtc = () => clock.Now,
                    MaySendAutomatically = () => throw new IOException("không đọc được first-run.json"),
                    Delay = (span, token) =>
                    {
                        Interlocked.Increment(ref waits);
                        return span == DeviceLimits.PollInterval ? Task.Delay(Timeout.Infinite, token) : Task.Delay(5, token);
                    },
                };
                using (var service = new DeviceService(options))
                {
                    service.Start();
                    await Until(() => Volatile.Read(ref waits) >= 5);
                    service.CheckBeforeTurn();
                    await Task.Delay(100);
                    Assert.Equal(0, server.Calls);

                    // Nút khách tự bấm vẫn gửi (thao tác rõ ràng của khách).
                    Assert.Equal(DeviceActionOutcome.Done, (await service.RequestActivationAsync()).Outcome);
                    Assert.Equal(1, server.Calls);
                }
            }
        }

        [Fact]
        public async Task FirstRunState_IsAcceptedById_IsThreadSafe_AndFollowsTheVersion()
        {
            var steps = new[] { new FirstRunStep("a", 1, "A", new[] { "x" }, "OK"), new FirstRunStep(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion, "B", new[] { "y" }, "OK") };
            var state = new FirstRunState(steps, new MemoryFirstRunStore());
            Assert.False(state.IsAccepted(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion));

            using (var stop = new CancellationTokenSource())
            {
                Task reader = Task.Run(() =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        state.IsAccepted(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion);
                    }
                });
                state.Accept(steps[0]);
                state.Accept(steps[1]);
                stop.Cancel();
                await reader;
            }

            Assert.True(state.IsAccepted(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion));
            Assert.False(state.IsAccepted(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion + 1));
        }

        [Fact]
        public void Addin_StartsAutomaticChecks_OnlyAfterTheDeviceDataStep()
        {
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DeviceHost.cs"));
            string safety = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "SafetyServices.cs"));
            Assert.Contains("MaySendAutomatically = () => SafetyServices.DeviceDataStepAccepted", host);
            Assert.Contains("FirstRun.IsAccepted(DeviceTexts.FirstRunStepId, DeviceTexts.FirstRunStepVersion)", safety);
        }

        // ---------- Thứ tự các cổng của khung chat ----------

        [Fact]
        public void Addin_ChatBackend_GoesThroughFirstRun_ThenTurnStart_ThenDevice_ThenClaude()
        {
            string safety = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "SafetyServices.cs"));
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            string device = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DeviceHost.cs"));

            int guard = safety.IndexOf("public static IChatBackend Guard(IChatBackend backend)", StringComparison.Ordinal);
            Assert.True(guard > 0);
            string body = System.Text.RegularExpressions.Regex.Replace(safety.Substring(guard, safety.IndexOf("\n        }", guard, StringComparison.Ordinal) - guard), @"\s+", " ");
            int deviceWrap = body.IndexOf("backend = DeviceHost.Guard(backend);", StringComparison.Ordinal);
            int outerWrap = body.IndexOf("new GuardedChatBackend(backend, () => firstRun.IsComplete, Notices, () => { gate.BeginTurn(); FamilyLibrarySession.Shared.NewChatMessage(); })", StringComparison.Ordinal);
            Assert.True(deviceWrap > 0 && outerWrap > deviceWrap, "Cổng thiết bị phải nằm bên trong cổng lần chạy đầu / BeginTurn.");

            Assert.Contains("SafetyServices.Guard(claude.Backend)", pane);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(pane, @"new ChatViewModel\(").Cast<System.Text.RegularExpressions.Match>());
            Assert.Contains("service.Config.IsConnected ? new DeviceGuardedChatBackend(backend, DeviceGuardedChatBackend.For(service)) : backend", device);
        }

        [Fact]
        public async Task GatesComposed_AsTheAddinDoes_NeverReachClaudeOrTheDevice_BeforeConsent()
        {
            var events = new List<string>();
            var claude = new RecordingBackend(events);
            string? deviceBlock = null;
            var device = new DeviceGuardedChatBackend(claude, () =>
            {
                events.Add("device");
                return deviceBlock;
            });
            bool accepted = false;
            var chat = new GuardedChatBackend(device, () => accepted, null, () => events.Add("beginTurn"));

            // Chưa đồng ý: không kiểm thiết bị (kiểm thiết bị có thể hỏi máy chủ), không gọi Claude.
            await Assert.ThrowsAsync<ChatBackendException>(() => chat.RunTurnAsync(new ChatTurnRequest("a"), new NullSink(), CancellationToken.None));
            Assert.Empty(events);

            // Đồng ý nhưng máy bị khoá: lượt mở rồi bị chặn trước Claude.
            accepted = true;
            deviceBlock = DeviceTexts.InputLockedPrefix + "máy bị khoá.";
            ChatBackendException blocked = await Assert.ThrowsAsync<ChatBackendException>(() => chat.RunTurnAsync(new ChatTurnRequest("b"), new NullSink(), CancellationToken.None));
            Assert.Equal(deviceBlock, blocked.Message);
            Assert.Equal(new[] { "beginTurn", "device" }, events);

            // Mở khoá: đủ ba bước theo đúng thứ tự.
            events.Clear();
            deviceBlock = null;
            await chat.RunTurnAsync(new ChatTurnRequest("c"), new NullSink(), CancellationToken.None);
            Assert.Equal(new[] { "beginTurn", "device", "claude" }, events);
        }

        // ---------- File trạng thái ----------

        [Fact]
        public async Task StateFileFailure_IsTemporary_AndChangesByAnotherSessionAreSeenAgain()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var shared = new MemoryDeviceStateStore();
                var flaky = new FlakyStore(shared);
                var server = new FakeDeviceServer(key, clock) { Machine = FakeDeviceServer.Active() };
                using (DeviceService first = NewService(key, clock, server, flaky))
                using (DeviceService second = NewService(key, clock, server, shared))
                {
                    flaky.FailNext = true;
                    Assert.Equal(DeviceActionOutcome.Done, (await first.CheckNowAsync()).Outcome);
                    Assert.Equal(DeviceStatusKind.Active, first.Status.Kind); // ghi lỗi: vẫn dùng bản trong bộ nhớ

                    clock.Advance(TimeSpan.FromMinutes(2));
                    Assert.Equal(DeviceActionOutcome.Done, (await first.CheckNowAsync()).Outcome); // ghi lại được

                    // Phiên Revit thứ hai nhận "Disabled" và ghi vào file chung: phiên thứ nhất phải thấy ở lượt sau.
                    server.Machine = FakeDeviceServer.Disabled();
                    clock.Advance(TimeSpan.FromMinutes(2));
                    Assert.Equal(DeviceActionOutcome.Done, (await second.CheckNowAsync()).Outcome);
                    Assert.Equal(DeviceStatusKind.Disabled, second.Status.Kind);
                    Assert.Equal(DeviceStatusKind.Disabled, first.CheckBeforeTurn().Kind);
                }
            }
        }

        [Fact]
        public async Task TwoSessions_WritingAtTheSameTime_LoseNoUpdate()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aichat-qltb-" + Guid.NewGuid().ToString("N"));
            try
            {
                var a = new DeviceStateFile(folder);
                var b = new DeviceStateFile(folder);
                const int each = 60;
                using (var start = new Barrier(2))
                {
                    Task Run(DeviceStateFile file) => Task.Run(() =>
                    {
                        start.SignalAndWait();
                        for (int i = 0; i < each; i++)
                        {
                            file.Update(s => s.LastSentJson = (int.Parse(s.LastSentJson ?? "0", System.Globalization.CultureInfo.InvariantCulture) + 1)
                                .ToString(System.Globalization.CultureInfo.InvariantCulture));
                        }
                    });

                    await Task.WhenAll(Run(a), Run(b));
                }

                Assert.Equal((2 * each).ToString(System.Globalization.CultureInfo.InvariantCulture), a.Read().LastSentJson);
                Assert.Empty(Directory.GetFiles(folder, "*.tmp", SearchOption.AllDirectories));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        // ---------- Đồ nghề ----------

        private static DeviceService NewService(TestKey key, FakeClock clock, IDeviceTransport server, IDeviceStateStore store) =>
            new DeviceService(new DeviceServiceOptions(key.Config(), store, server, DeviceTestKit.Machine())
            {
                ClockUtc = () => clock.Now,
                Delay = (span, token) => Task.Delay(Timeout.Infinite, token),
                MaySendAutomatically = () => false, // chỉ nút bấm trong test này
            });

        private static async Task Until(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                {
                    throw new TimeoutException("Điều kiện không thành sau 15 giây.");
                }

                await Task.Delay(10);
            }
        }

        private static HttpResponseMessage Ok(HttpContent content) => new HttpResponseMessage(HttpStatusCode.OK) { Content = content };

        private static HttpResponseMessage Redirect(HttpStatusCode code, string location)
        {
            var response = new HttpResponseMessage(code);
            response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
            return response;
        }

        private sealed class SeenRequest
        {
            public SeenRequest(string method, Uri uri, string? body)
            {
                Method = method;
                Uri = uri;
                Body = body;
            }

            public string Method { get; }

            public Uri Uri { get; }

            public string? Body { get; }
        }

        private sealed class FakeHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _answer;

            public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer)
            {
                _answer = answer;
            }

            public List<SeenRequest> Requests { get; } = new List<SeenRequest>();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                string? body = request.Content == null ? null : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                lock (Requests)
                {
                    Requests.Add(new SeenRequest(request.Method.Method, request.RequestUri!, body));
                }

                HttpResponseMessage response = _answer(request);
                response.RequestMessage = request;
                return response;
            }
        }

        /// <summary>Thân trả lời không bao giờ hết (không báo độ dài).</summary>
        private sealed class EndlessStream : Stream
        {
            private long _read;

            public long BytesRead => Interlocked.Read(ref _read);

            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => throw new NotSupportedException();

            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    buffer[offset + i] = (byte)'A';
                }

                Interlocked.Add(ref _read, count);
                return count;
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        /// <summary>Thân trả lời treo mãi và không nghe lệnh huỷ (như luồng mạng của .NET Framework); chỉ dừng khi bị đóng.</summary>
        private sealed class StuckStream : Stream
        {
            private readonly TaskCompletionSource<int> _closed = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            public bool Disposed { get; private set; }

            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => throw new NotSupportedException();

            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                await _closed.Task.ConfigureAwait(false);
                throw new ObjectDisposedException(nameof(StuckStream));
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                Disposed = true;
                _closed.TrySetResult(0);
                base.Dispose(disposing);
            }
        }

        private sealed class FlakyStore : IDeviceStateStore
        {
            private readonly IDeviceStateStore _inner;

            public FlakyStore(IDeviceStateStore inner)
            {
                _inner = inner;
            }

            public bool FailNext { get; set; }

            public DeviceState Read() => _inner.Read();

            public DeviceState Update(Action<DeviceState> change)
            {
                if (FailNext)
                {
                    FailNext = false;
                    throw new IOException("đĩa đang bị khoá");
                }

                return _inner.Update(change);
            }
        }

        private sealed class RecordingBackend : IChatBackend
        {
            private readonly List<string> _events;

            public RecordingBackend(List<string> events)
            {
                _events = events;
            }

            public string ModeDescription => "test";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                _events.Add("claude");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class NullSink : IChatTurnSink
        {
            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text)
            {
            }

            public void ReportCompleted(string summary)
            {
            }
        }
    }
}
