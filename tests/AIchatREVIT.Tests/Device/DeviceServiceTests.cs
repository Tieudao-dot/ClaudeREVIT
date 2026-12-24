using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>Dịch vụ thiết bị: khởi động không chờ máy chủ, kích hoạt, key, khoá, hạn, mất mạng, đồng hồ, file trạng thái chung.</summary>
    public sealed class DeviceServiceTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

        private static TaskCompletionSource<bool> NewSignal() => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        [Fact]
        public async Task Start_ReturnsAtOnce_AndTheFirstCheckWaitsARandomDelay()
        {
            using (var rig = new DeviceRig())
            {
                var watch = Stopwatch.StartNew();
                rig.Service.Start();
                watch.Stop();

                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), "Start() phải trả về ngay, không chờ mạng.");
                Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);
                Assert.Equal(0, rig.Server.Calls);

                await Until(() => rig.Delays.Count > 0);
                TimeSpan first = rig.Delays[0];
                Assert.InRange(first, DeviceLimits.FirstCheckDelayMin, DeviceLimits.FirstCheckDelayMax);
                Assert.Equal(0, rig.Server.Calls);
            }
        }

        [Fact]
        public async Task Start_WhileTheServerHangs_DoesNotBlock_AndTheChatKeepsItsSavedState()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var server = new FakeDeviceServer(key, clock) { Hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously) };
                var options = new DeviceServiceOptions(key.Config(), new MemoryDeviceStateStore(), server, DeviceTestKit.Machine())
                {
                    ClockUtc = () => clock.Now,
                    Delay = (span, token) => span == DeviceLimits.PollInterval ? Task.Delay(Timeout.Infinite, token) : Task.CompletedTask,
                };
                using (var service = new DeviceService(options))
                {
                    var watch = Stopwatch.StartNew();
                    service.Start();
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));

                    // Máy chủ đang treo: dịch vụ báo bận, khung chat vẫn quyết ngay theo trạng thái đã lưu.
                    await Until(() => server.Calls == 1 && service.IsBusy);
                    watch.Restart();
                    DeviceStatus status = service.CheckBeforeTurn();
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));
                    Assert.Equal(DeviceStatusKind.Pending, status.Kind);
                    Assert.Equal(DeviceActionOutcome.Busy, (await service.EnterKeyAsync("4LHR-7LTW-TLT5-SXQQ")).Outcome);

                    server.Hold.SetResult(true);
                    await Until(() => !service.IsBusy);
                    Assert.Equal(DeviceStatusKind.Pending, service.Status.Kind);
                }
            }
        }

        [Fact]
        public async Task ActivationFlow_RequestThenWrongKeyThenRightKey()
        {
            using (var rig = new DeviceRig())
            {
                Assert.False(rig.Service.CheckBeforeTurn().CanChat);
                // Đọc số lời gọi TRƯỚC, rồi mới đọc IsBusy: lần hỏi nền bật IsBusy trước khi tới máy chủ. Đọc ngược lại thì "rảnh" có thể
                // là lúc lần hỏi nền chưa bắt đầu, còn "đã gọi" là lúc nó đang chạy, và nút bấm ngay sau đó nhận Busy (CI 22/12/2026).
                await Until(() => rig.Server.Calls == 1 && !rig.Service.IsBusy);

                DeviceActionResult request = await rig.Service.RequestActivationAsync();
                Assert.Equal(DeviceActionOutcome.Done, request.Outcome);
                Assert.True(request.EmailSent);
                Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);
                Assert.Equal(rig.Clock.Now, rig.Service.Status.Machine!.RequestedAtUtc);

                // Bấm lại ngay: không gửi (tối đa một lần mỗi phút).
                int calls = rig.Server.Calls;
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(calls, rig.Server.Calls);

                // Sai dạng: không gửi gì lên máy chủ.
                Assert.Equal(DeviceActionOutcome.KeyBadFormat, (await rig.Service.EnterKeyAsync("abc")).Outcome);
                Assert.Equal(DeviceActionOutcome.KeyBadFormat, (await rig.Service.EnterKeyAsync(new string('A', 200))).Outcome);
                Assert.Equal(calls, rig.Server.Calls);

                // Key sai: máy chủ trả lỗi có ký, may null; trạng thái đã lưu giữ nguyên.
                Assert.Equal(DeviceActionOutcome.KeyWrong, (await rig.Service.EnterKeyAsync("2222-3333-4444-5555")).Outcome);
                Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);

                Assert.Equal(DeviceActionOutcome.Done, (await rig.Service.EnterKeyAsync("4lhr 7ltw tlt5 sxqq")).Outcome);
                DeviceStatus status = rig.Service.CheckBeforeTurn();
                Assert.Equal(DeviceStatusKind.Active, status.Kind);
                Assert.True(status.CanChat);
                Assert.Equal(DeviceCheckFailure.None, rig.Service.LastFailure);
            }
        }

        [Fact]
        public async Task ActivationClickDuringABackgroundCheck_IsNotSent_AndDoesNotCountAgainstTheOneMinuteLimit()
        {
            using (var rig = new DeviceRig())
            {
                var release = NewSignal();
                var received = NewSignal();
                rig.Server.Hold = release;
                rig.Server.Received = received;

                // Bấm Gửi trong khung chat mở một lần hỏi nền; máy chủ giữ nó lại.
                rig.Service.CheckBeforeTurn();
                await Task.WhenAny(received.Task, Task.Delay(Wait));
                Assert.True(received.Task.IsCompleted && rig.Service.IsBusy);

                // Lần bấm trúng lúc bận phải trả lời ngay (không await trước khi kiểm: lỡ nó đi gửi thì test đỏ chứ không treo).
                Task<DeviceActionResult> colliding = rig.Service.RequestActivationAsync();
                Assert.True(colliding.IsCompleted);
                Assert.Equal(DeviceActionOutcome.Busy, (await colliding).Outcome);
                Assert.Equal(1, rig.Server.Calls);

                var idle = NewSignal();
                rig.Service.Changed += (s, e) =>
                {
                    if (!rig.Service.IsBusy)
                    {
                        idle.TrySetResult(true);
                    }
                };
                release.SetResult(true);
                await Task.WhenAny(idle.Task, Task.Delay(Wait));
                Assert.True(idle.Task.IsCompleted);

                // Đồng hồ giả chưa nhích: lần bấm trước không gửi gì nên lần này phải được gửi, rồi mới tính một phút.
                Assert.Equal(DeviceActionOutcome.Done, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
                Assert.Contains("xinKichHoat", rig.Server.Bodies.Last());
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
            }
        }

        [Fact]
        public async Task ActivationClickedAgainWhileItIsBeingSent_IsSentOnlyOnce()
        {
            using (var rig = new DeviceRig())
            {
                var release = NewSignal();
                rig.Server.Hold = release;

                Task<DeviceActionResult> first = rig.Service.RequestActivationAsync();
                Task<DeviceActionResult> second = rig.Service.RequestActivationAsync();
                Assert.True(second.IsCompleted);
                Assert.Equal(DeviceActionOutcome.Busy, (await second).Outcome);

                release.SetResult(true);
                Assert.Equal(DeviceActionOutcome.Done, (await first).Outcome);
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(1, rig.Server.Calls);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ActivationThatWasSentButFailed_StillCountsAgainstTheOneMinuteLimit(bool transportThrows)
        {
            using (var rig = new DeviceRig())
            {
                if (transportThrows)
                {
                    rig.Server.Tamper = _ => throw new InvalidOperationException();
                }
                else
                {
                    rig.Server.Fail = TransportOutcome.NoNetwork;
                }

                DeviceActionOutcome failed = transportThrows ? DeviceActionOutcome.BadData : DeviceActionOutcome.NoNetwork;
                Assert.Equal(failed, (await rig.Service.RequestActivationAsync()).Outcome);
                rig.Clock.Advance(DeviceLimits.ManualCheckMinInterval - TimeSpan.FromSeconds(1));
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(1, rig.Server.Calls);

                rig.Clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(failed, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
            }
        }

        [Fact]
        public async Task CheckAgainDuringABackgroundCheck_IsNotSent_AndDoesNotCountAgainstTheOneMinuteLimit()
        {
            using (var rig = new DeviceRig())
            {
                var release = NewSignal();
                var received = NewSignal();
                rig.Server.Hold = release;
                rig.Server.Received = received;

                rig.Service.CheckBeforeTurn();
                await Task.WhenAny(received.Task, Task.Delay(Wait));
                Assert.True(received.Task.IsCompleted && rig.Service.IsBusy);

                Task<DeviceActionResult> colliding = rig.Service.CheckNowAsync();
                Assert.True(colliding.IsCompleted);
                Assert.Equal(DeviceActionOutcome.Busy, (await colliding).Outcome);
                Assert.Equal(1, rig.Server.Calls);

                var idle = NewSignal();
                rig.Service.Changed += (s, e) =>
                {
                    if (!rig.Service.IsBusy)
                    {
                        idle.TrySetResult(true);
                    }
                };
                release.SetResult(true);
                await Task.WhenAny(idle.Task, Task.Delay(Wait));
                Assert.True(idle.Task.IsCompleted);

                // Đồng hồ giả chưa nhích: lần bấm trước không gửi gì nên lần này phải được gửi, rồi mới tính một phút.
                Assert.Equal(DeviceActionOutcome.Done, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
            }
        }

        [Fact]
        public async Task CheckAgainClickedAgainWhileItIsBeingSent_IsSentOnlyOnce()
        {
            using (var rig = new DeviceRig())
            {
                var release = NewSignal();
                rig.Server.Hold = release;

                Task<DeviceActionResult> first = rig.Service.CheckNowAsync();
                Task<DeviceActionResult> second = rig.Service.CheckNowAsync();
                Assert.True(second.IsCompleted);
                Assert.Equal(DeviceActionOutcome.Busy, (await second).Outcome);

                release.SetResult(true);
                Assert.Equal(DeviceActionOutcome.Done, (await first).Outcome);
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(1, rig.Server.Calls);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task CheckAgainThatWasSentButFailed_StillCountsAgainstTheOneMinuteLimit(bool transportThrows)
        {
            using (var rig = new DeviceRig())
            {
                if (transportThrows)
                {
                    rig.Server.Tamper = _ => throw new InvalidOperationException();
                }
                else
                {
                    rig.Server.Fail = TransportOutcome.NoNetwork;
                }

                DeviceActionOutcome failed = transportThrows ? DeviceActionOutcome.BadData : DeviceActionOutcome.NoNetwork;
                Assert.Equal(failed, (await rig.Service.CheckNowAsync()).Outcome);
                rig.Clock.Advance(DeviceLimits.ManualCheckMinInterval - TimeSpan.FromSeconds(1));
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(1, rig.Server.Calls);

                rig.Clock.Advance(TimeSpan.FromSeconds(1));
                Assert.Equal(failed, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
            }
        }

        [Fact]
        public async Task CheckAgainAndActivationRequest_HaveSeparateOneMinuteLimits()
        {
            using (var rig = new DeviceRig())
            {
                Assert.Equal(DeviceActionOutcome.Done, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(DeviceActionOutcome.Done, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(DeviceActionOutcome.TooSoon, (await rig.Service.RequestActivationAsync()).Outcome);
                Assert.Equal(2, rig.Server.Calls);
            }
        }

        [Fact]
        public async Task OwnerLocksOrSetsExpiry_TheAddinFollowsAfterTheNextCheck()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active();
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);

                rig.Server.Machine = FakeDeviceServer.Disabled();
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Disabled, rig.Service.Status.Kind);
                Assert.Equal(DeviceActionOutcome.MachineDisabled, (await rig.Service.EnterKeyAsync("4LHR-7LTW-TLT5-SXQQ")).Outcome);

                rig.Server.Machine = FakeDeviceServer.Active(rig.Clock.Now.AddDays(2));
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);

                // Hạn tới khi không có mạng: vẫn khoá đúng giờ (tính theo đồng hồ, không cần hỏi máy chủ).
                rig.Server.Fail = TransportOutcome.NoNetwork;
                rig.Clock.Advance(TimeSpan.FromDays(2));
                Assert.Equal(DeviceStatusKind.Expired, rig.Service.CheckBeforeTurn().Kind);
            }
        }

        [Fact]
        public async Task ExpiryWarning_ShowsOncePerMark()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active(rig.Clock.Now.AddDays(6).AddHours(1));
                await rig.CheckAsync();
                DeviceStatus status = rig.Service.Status;
                Assert.Equal(7, status.DaysLeft);
                Assert.Equal(7, status.ExpiryWarningDays);

                rig.Service.MarkWarningSeen(status.ExpiryWarningKey!);
                Assert.Null(rig.Service.Status.ExpiryWarningKey);

                rig.Clock.Advance(TimeSpan.FromDays(4));
                await rig.CheckAsync();
                Assert.Equal(3, rig.Service.Status.ExpiryWarningDays);
            }
        }

        [Fact]
        public async Task NoServerFor7Days_Locks_AndAnAnswerUnlocks()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active();
                await rig.CheckAsync();

                rig.Server.Fail = TransportOutcome.NoNetwork;
                rig.Clock.Advance(DeviceLimits.OfflineGrace - TimeSpan.FromMinutes(5));
                Assert.Equal(DeviceActionOutcome.NoNetwork, (await rig.Service.CheckNowAsync()).Outcome);
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                Assert.Equal(DeviceCheckFailure.NoNetwork, rig.Service.LastFailure);

                rig.Clock.Advance(TimeSpan.FromMinutes(10));
                Assert.Equal(DeviceStatusKind.Stale, rig.Service.Status.Kind);

                rig.Server.Fail = null;
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
            }
        }

        [Fact]
        public async Task ClockTurnedBack_Locks_UntilTheServerTimeIsSeenAgain()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active(rig.Clock.Now.AddDays(30));
                await rig.CheckAsync();

                // Không có mạng: chỉ đồng hồ máy và mốc lớn nhất từng thấy quyết định.
                rig.Server.Fail = TransportOutcome.NoNetwork;
                rig.Clock.Advance(TimeSpan.FromDays(3));
                Assert.True(rig.Service.CheckBeforeTurn().CanChat);

                // Lùi đồng hồ để kéo dài hạn dùng: quá dung sai thì khoá.
                rig.Clock.Advance(-TimeSpan.FromDays(2));
                Assert.Equal(DeviceStatusKind.ClockBehind, rig.Service.CheckBeforeTurn().Kind);

                // Lùi trong dung sai thì vẫn dùng.
                rig.Clock.Advance(TimeSpan.FromDays(2) - TimeSpan.FromMinutes(5));
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);

                // Đồng hồ máy chạy nhanh rồi chỉnh lại đúng: giờ máy chủ có chữ ký (ở máy chủ giả: giờ đúng lúc hỏi) đặt lại
                // mốc, không khoá oan.
                rig.Clock.Advance(TimeSpan.FromDays(5));
                rig.Service.CheckBeforeTurn();
                rig.Clock.Advance(-TimeSpan.FromDays(5));
                Assert.Equal(DeviceStatusKind.ClockBehind, rig.Service.Status.Kind);
                rig.Server.Fail = null;
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
            }
        }

        [Fact]
        public async Task ForgedOrReplayedAnswers_ChangeNothing()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Pending();
                await rig.CheckAsync();

                // Phát lại câu trả lời cũ (nonce khác), câu trả lời cho máy khác, cho việc khác: không dùng.
                foreach (Func<JsonValue, JsonValue> tamper in new Func<JsonValue, JsonValue>[]
                {
                    c => Replace(c, "nonce", "nonce-cu-0123456789"),
                    c => Replace(c, "maMay", "RVT-1111-2222-3333"),
                    c => Replace(c, "loai", "xinKichHoat"),
                })
                {
                    rig.Server.Machine = FakeDeviceServer.Active();
                    rig.Server.Tamper = tamper;
                    Assert.Equal(DeviceActionOutcome.BadData, (await rig.CheckAsync()).Outcome);
                    Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);
                    Assert.Equal(DeviceCheckFailure.BadData, rig.Service.LastFailure);
                }

                // Phong bì ký bằng khoá khác (giả máy chủ).
                rig.Server.Tamper = null;
                using (var other = new TestKey())
                {
                    rig.Server.SigningKey = other;
                    Assert.Equal(DeviceActionOutcome.BadData, (await rig.CheckAsync()).Outcome);
                    Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);
                    rig.Server.SigningKey = null;
                }

                // Trang HTML / lỗi không ký: báo "máy chủ chưa sẵn sàng", không đổi trạng thái.
                rig.Server.RawAnswer = "<!DOCTYPE html><html>Đăng nhập Google</html>";
                Assert.Equal(DeviceActionOutcome.ServerNotReady, (await rig.CheckAsync()).Outcome);
                rig.Server.RawAnswer = "{\"v\":1,\"loi\":{\"maLoi\":\"CHUA_CAU_HINH\"}}";
                Assert.Equal(DeviceActionOutcome.ServerNotReady, (await rig.CheckAsync()).Outcome);
                Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);
                Assert.Equal(DeviceCheckFailure.ServerNotReady, rig.Service.LastFailure);
            }
        }

        [Fact]
        public async Task SavedStateTamperedOnDisk_IsNotTrusted()
        {
            string folder = TempFolder();
            try
            {
                using (var key = new TestKey())
                {
                    var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                    var server = new FakeDeviceServer(key, clock) { Machine = FakeDeviceServer.Pending() };
                    var file = new DeviceStateFile(folder);
                    using (var service = NewService(key, clock, server, file))
                    {
                        await service.CheckNowAsync();
                        Assert.Equal(DeviceStatusKind.Pending, service.Status.Kind);
                    }

                    // Khách sửa file: đổi "choDuyet" thành "active" trong nội dung (giữ chữ ký cũ).
                    DeviceState state = file.Read();
                    string json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(state.EnvelopeContent!));
                    string forged = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json.Replace("\"choDuyet\"", "\"active\"").Replace("\"duocDung\":false", "\"duocDung\":true")));
                    file.Update(s => s.EnvelopeContent = forged);
                    using (var service = NewService(key, clock, server, new DeviceStateFile(folder)))
                    {
                        Assert.Equal(DeviceStatusKind.InvalidData, service.Status.Kind);
                        Assert.False(service.CheckBeforeTurn().CanChat);
                    }

                    // File hỏng hẳn: coi như chưa có trạng thái, không ném lỗi.
                    File.WriteAllText(Path.Combine(folder, DeviceStateFile.FolderName, DeviceStateFile.FileName), "{{{ hỏng");
                    using (var service = NewService(key, clock, server, new DeviceStateFile(folder)))
                    {
                        Assert.Equal(DeviceStatusKind.Pending, service.Status.Kind);
                    }
                }
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public async Task TwoRevitSessions_ShareOneStateFile()
        {
            string folder = TempFolder();
            try
            {
                using (var key = new TestKey())
                {
                    var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                    var server = new FakeDeviceServer(key, clock) { Machine = FakeDeviceServer.Pending() };
                    using (var first = NewService(key, clock, server, new DeviceStateFile(folder)))
                    using (var second = NewService(key, clock, server, new DeviceStateFile(folder)))
                    {
                        Assert.Equal(DeviceStatusKind.Pending, second.Status.Kind);
                        Assert.Equal(DeviceActionOutcome.Done, (await first.EnterKeyAsync("4LHR-7LTW-TLT5-SXQQ")).Outcome);

                        // Phiên thứ hai đọc lại file lúc bấm Gửi.
                        Assert.Equal(DeviceStatusKind.Active, second.CheckBeforeTurn().Kind);
                    }

                    // Hai phiên ghi cùng lúc: không mất dòng nào.
                    var a = new DeviceStateFile(folder);
                    var b = new DeviceStateFile(folder);
                    Task wa = Task.Run(() => { for (int i = 0; i < 20; i++) { a.Update(s => DeviceState.Remember(s.ShownMessages, "a" + i)); } });
                    Task wb = Task.Run(() => { for (int i = 0; i < 20; i++) { b.Update(s => DeviceState.Remember(s.ShownMessages, "b" + i)); } });
                    await Task.WhenAll(wa, wb);
                    List<string> shown = new DeviceStateFile(folder).Read().ShownMessages;
                    Assert.Equal(40, shown.Distinct().Count());
                }
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        // Lỗi thật đã gặp trên Windows 14/12/2026 (test trên lúc đạt lúc hỏng, "Expected: 40, Actual: 37", mất 18 giây): khoá file
        // không công bằng. Bên ghi liên tục mở lại khoá ngay khi vừa nhả, bên kia thử lại sau mỗi 20 ms nên đói tới hết hạn chờ
        // rồi bị bỏ lượt, mất dòng ghi. Ở đây dùng đúng hạn chờ thật của add-in (StateLockWait): bên ghi chậm ghi liên tục nhiều
        // lượt, mỗi lượt giữ khoá một lúc rồi nhả và lấy lại ngay, tổng thời gian giữ vượt hạn chờ, nên nếu khoá không xếp hàng
        // thì bên kia đói tới hết hạn và mất dòng, ở mọi máy, không phụ thuộc tốc độ ổ đĩa. Không đo thời gian: test chờ SỰ KIỆN
        // (bên chậm đã vào trong Update và đang giữ khoá) rồi mới cho bên kia ghi; mọi chờ trong Update đều có hạn (cổng, khoá file, đọc lại) nên test không treo được; chờ sự kiện báo bên chậm đã giữ khoá có hạn an toàn 30 giây.
        [Fact]
        public async Task SlowWriter_DoesNotStarveTheOtherSession_NoWriteIsLost()
        {
            string folder = TempFolder();
            try
            {
                TimeSpan wait = DeviceLimits.StateLockWait;
                TimeSpan hold = TimeSpan.FromMilliseconds(250);
                // Đủ lượt để tổng thời gian giữ khoá vượt hạn chờ của bên kia.
                int slowTurns = (int)(wait.TotalMilliseconds / hold.TotalMilliseconds) + 2;
                const int otherWrites = 3;
                var slow = new DeviceStateFile(folder, wait);
                var other = new DeviceStateFile(folder, wait);
                using (var slowInside = new System.Threading.ManualResetEventSlim(false))
                {
                    Task wa = Task.Run(() =>
                    {
                        for (int i = 0; i < slowTurns; i++)
                        {
                            slow.Update(s =>
                            {
                                slowInside.Set();
                                System.Threading.Thread.Sleep(hold);
                                DeviceState.Remember(s.ShownMessages, "a" + i);
                            });
                        }
                    });
                    // Chỉ cho bên kia ghi khi bên chậm đã vào trong Update và đang giữ khoá.
                    Assert.True(slowInside.Wait(TimeSpan.FromSeconds(30)), "Bên ghi chậm không vào được Update.");
                    Task wb = Task.Run(() =>
                    {
                        for (int i = 0; i < otherWrites; i++)
                        {
                            other.Update(s => DeviceState.Remember(s.ShownMessages, "b" + i));
                        }
                    });
                    await Task.WhenAll(wa, wb);
                }

                List<string> shown = new DeviceStateFile(folder).Read().ShownMessages;
                Assert.Equal(slowTurns + otherWrites, shown.Distinct().Count());
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        /// <summary>Đọc file thẳng, cho phép bên khác đang mở; thử lại ngắn nếu đang bị đổi tên, lỗi thật thì ném ra.</summary>
        private static string ReadFileDirect(string path)
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (true)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(fs))
                    {
                        return reader.ReadToEnd();
                    }
                }
                catch (IOException) when (DateTime.UtcNow < deadline)
                {
                    System.Threading.Thread.Sleep(10);
                }
            }
        }

        // Lỗi thật thứ hai: file đọc lỗi tạm thời (phần mềm quét virus, đang đổi tên) bị coi là "chưa có trạng thái" rồi ghi đè,
        // mất hết dòng đã nhớ. Ở đây một bên giữ file độc quyền một lúc: bên cập nhật phải chờ đọc được rồi mới ghi.
        [Fact]
        public async Task UnreadableFileForAMoment_IsNotTreatedAsEmpty()
        {
            string folder = TempFolder();
            try
            {
                var file = new DeviceStateFile(folder);
                file.Update(s => DeviceState.Remember(s.ShownMessages, "da-co"));
                Assert.True(File.Exists(file.Path));

                using (var blocker = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Task update = Task.Run(() => file.Update(s => DeviceState.Remember(s.ShownMessages, "moi")));
                    // Bên cập nhật không quan sát được từ ngoài lúc nó đang thử đọc lại, nên chờ theo điều kiện: giữ file ít nhất
                    // 120 ms VÀ chỉ nhả khi bên cập nhật vẫn chưa xong (tức đang bị chặn); vòng chờ này chỉ giới hạn 120 ms, chờ bên cập nhật xong sau đó nhờ hạn chờ bên trong Update nên không treo được.
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    while (sw.ElapsedMilliseconds < 120 && !update.IsCompleted)
                    {
                        await Task.Delay(10);
                    }

                    Assert.False(update.IsCompleted, "Bên cập nhật phải đang chờ file được nhả, không được ghi đè.");
                    blocker.Dispose();
                    await update;
                }

                // Đọc thẳng file (không qua Read() vốn nuốt lỗi, chỉ chờ 200 ms rồi trả rỗng) để lỗi thật hiện ra.
                string text = ReadFileDirect(file.Path);
                List<string> shown = DeviceState.FromJson(text).ShownMessages;
                Assert.Contains("da-co", shown);
                Assert.Contains("moi", shown);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        // Nhiều luồng cùng ghi: không mất dòng nào (chặt hơn test hai phiên: 4 luồng x 25 lần, mỗi dòng một mã riêng).
        [Fact]
        public async Task ManyWriters_NoWriteIsLost()
        {
            string folder = TempFolder();
            try
            {
                var tasks = new List<Task>();
                for (int t = 0; t < 4; t++)
                {
                    int id = t;
                    var file = new DeviceStateFile(folder);
                    tasks.Add(Task.Run(() => { for (int i = 0; i < 12; i++) { file.Update(s => DeviceState.Remember(s.ShownMessages, "t" + id + "-" + i)); } }));
                }

                await Task.WhenAll(tasks);
                Assert.Equal(48, new DeviceStateFile(folder).Read().ShownMessages.Distinct().Count());
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void OfflineCode_ActivatesOnlyThisMachine_UntilItsDate()
        {
            using (var rig = new DeviceRig())
            {
                DateTime until = rig.Clock.Now.AddDays(10);
                string Code(string maMay, DateTime luc, DateTime den) => rig.Key.OfflineCode(
                    "{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + maMay + "\",\"nonce\":null,\"lucMayChu\":\""
                    + DeviceTestKit.Utc(luc) + "\",\"hieuLucDen\":\"" + DeviceTestKit.Utc(den) + "\",\"may\":" + FakeDeviceServer.Active() + "}");

                Assert.Equal(DeviceActionOutcome.OfflineCodeInvalid, rig.Service.ApplyOfflineCode("AICR1.abc.def").Outcome);
                Assert.Equal(DeviceActionOutcome.OfflineCodeInvalid, rig.Service.ApplyOfflineCode(new string('A', DeviceLimits.MaxOfflineCodeChars + 1)).Outcome);
                Assert.Equal(DeviceActionOutcome.WrongMachine, rig.Service.ApplyOfflineCode(Code("RVT-1111-2222-3333", rig.Clock.Now, until)).Outcome);
                Assert.Equal(DeviceActionOutcome.OfflineCodeExpired, rig.Service.ApplyOfflineCode(Code(DeviceTestKit.MachineCodeOfGuid, rig.Clock.Now.AddDays(-20), rig.Clock.Now.AddDays(-1))).Outcome);
                Assert.Equal(DeviceStatusKind.Pending, rig.Service.Status.Kind);

                Assert.Equal(DeviceActionOutcome.Done, rig.Service.ApplyOfflineCode("  " + Code(DeviceTestKit.MachineCodeOfGuid, rig.Clock.Now, until) + "\r\n").Outcome);
                DeviceStatus status = rig.Service.Status;
                Assert.Equal(DeviceStatusKind.Active, status.Kind);
                Assert.True(status.FromOfflineCode);
                Assert.Equal(until, status.OfflineValidUntilUtc);

                // Mã cũ hơn trạng thái đang có không dùng lại được.
                Assert.Equal(DeviceActionOutcome.OfflineCodeOld, rig.Service.ApplyOfflineCode(Code(DeviceTestKit.MachineCodeOfGuid, rig.Clock.Now.AddHours(-1), until)).Outcome);

                rig.Clock.Advance(TimeSpan.FromDays(10));
                Assert.Equal(DeviceStatusKind.Stale, rig.Service.Status.Kind);
            }
        }

        [Fact]
        public async Task NotConnected_NeverCallsTheServer_AndNeverLocks()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var server = new FakeDeviceServer(key, clock);
                string folder = TempFolder();
                try
                {
                    var options = new DeviceServiceOptions(new DeviceServerConfig("", "", null), new MemoryDeviceStateStore(), server, DeviceTestKit.Machine())
                    {
                        ClockUtc = () => clock.Now,
                        UninstallReportFolder = folder,
                    };
                    using (var service = new DeviceService(options))
                    {
                        service.Start();
                        DeviceStatus status = service.CheckBeforeTurn();
                        Assert.Equal(DeviceStatusKind.NotConnected, status.Kind);
                        Assert.True(status.CanChat);
                        Assert.Equal(DeviceActionOutcome.NotConnected, (await service.CheckNowAsync()).Outcome);
                        Assert.Equal(DeviceActionOutcome.NotConnected, (await service.RequestActivationAsync()).Outcome);
                        Assert.Equal(DeviceActionOutcome.NotConnected, (await service.EnterKeyAsync("4LHR-7LTW-TLT5-SXQQ")).Outcome);
                        Assert.Equal(DeviceActionOutcome.NotConnected, service.ApplyOfflineCode("AICR1.a.b").Outcome);
                        await Task.Delay(100);
                        Assert.Equal(0, server.Calls);
                        Assert.Empty(Directory.GetFiles(folder));
                    }
                }
                finally
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Fact]
        public void HalfFilledSettings_AreTreatedAsNotConnected()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var server = new FakeDeviceServer(key, clock);
                foreach (DeviceServerConfig config in new[]
                {
                    new DeviceServerConfig(DeviceTestKit.WebAppUrl, "", null),
                    new DeviceServerConfig("", key.PublicKeyJson, null),
                })
                {
                    using (var service = new DeviceService(new DeviceServiceOptions(config, new MemoryDeviceStateStore(), server, DeviceTestKit.Machine())))
                    {
                        Assert.True(service.CheckBeforeTurn().CanChat);
                    }
                }

                Assert.Equal(0, server.Calls);
            }
        }

        [Fact]
        public async Task RequestBody_HoldsOnlyTheAgreedFields()
        {
            using (var rig = new DeviceRig())
            {
                await rig.Service.RequestActivationAsync();
                await rig.CheckAsync();
                Assert.Equal(DeviceActionOutcome.KeyWrong, (await rig.Service.EnterKeyAsync("2222-3333-4444-5555")).Outcome);

                var allowed = new HashSet<string>(new[]
                {
                    "v", "viec", "maMay", "nonce", "tenMay", "userWindows", "phienBan", "doiRevit", "doiRevitDangChay", "banClaudeCode", "key",
                });
                var nonces = new HashSet<string>();
                foreach (string body in rig.Server.Bodies)
                {
                    JsonValue json = JsonParser.Parse(body);
                    foreach (string name in json.Properties.Select(p => p.Key))
                    {
                        Assert.Contains(name, allowed);
                    }

                    Assert.Equal(DeviceTestKit.MachineCodeOfGuid, json["maMay"].AsString);
                    Assert.Equal("Nguyễn Văn A", json["userWindows"].AsString);
                    Assert.Equal("MAY-THU-01", json["tenMay"].AsString);
                    Assert.Equal("2.1.340", json["banClaudeCode"].AsString);
                    Assert.Matches("^[0-9a-f]{32}$", json["nonce"].AsString);
                    Assert.True(nonces.Add(json["nonce"].AsString!), "Mỗi lần hỏi một nonce mới.");
                    Assert.Equal(json["viec"].AsString == "nhapKey", json["key"].Kind == JsonKind.String);
                    Assert.DoesNotContain("@", body);
                }

                // Bản "đã gửi gì" hiện cho khách: không có nonce, không có key.
                string shown = rig.Service.LastSentJson!;
                Assert.Contains("Nguyễn Văn A", shown);
                Assert.DoesNotContain("2222", shown);
                Assert.DoesNotContain("nonce", shown);
            }
        }

        [Fact]
        public async Task ClaudeVersion_IsSentAsANumberOnly()
        {
            using (var key = new TestKey())
            {
                var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                var server = new FakeDeviceServer(key, clock);
                var options = new DeviceServiceOptions(key.Config(), new MemoryDeviceStateStore(), server, DeviceTestKit.Machine())
                {
                    ClockUtc = () => clock.Now,
                    ClaudeCodeVersion = t => Task.FromResult<string?>("2.1.340 (Claude Code)\nĐăng nhập: khach-thu (gói Max)"),
                };
                using (var service = new DeviceService(options))
                {
                    await service.CheckNowAsync();
                    JsonValue body = JsonParser.Parse(server.Bodies.Single());
                    Assert.Equal("2.1.340", body["banClaudeCode"].AsString);
                    Assert.DoesNotContain("khach-thu", server.Bodies.Single());
                }

                options.ClaudeCodeVersion = t => throw new InvalidOperationException("không có claude");
                using (var service = new DeviceService(options))
                {
                    clock.Advance(TimeSpan.FromMinutes(2));
                    Assert.Equal(DeviceActionOutcome.Done, (await service.CheckNowAsync()).Outcome);
                    Assert.False(JsonParser.Parse(server.Bodies.Last())["banClaudeCode"].HasValue);
                }
            }
        }

        [Fact]
        public void Start_WritesTheUninstallReportFile()
        {
            string folder = TempFolder();
            try
            {
                using (var key = new TestKey())
                {
                    var clock = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));
                    var options = new DeviceServiceOptions(key.Config(), new MemoryDeviceStateStore(), new FakeDeviceServer(key, clock), DeviceTestKit.Machine())
                    {
                        ClockUtc = () => clock.Now,
                        Delay = (span, token) => Task.Delay(Timeout.Infinite, token),
                        UninstallReportFolder = folder,
                    };
                    using (var service = new DeviceService(options))
                    {
                        service.Start();
                    }

                    string text = File.ReadAllText(Path.Combine(folder, UninstallReportFile.FileName));
                    Assert.Equal(UninstallReportFile.Compose(DeviceTestKit.MachineCodeOfGuid, new Uri(DeviceTestKit.WebAppUrl), "0.1.0"), text);
                }
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        internal static async Task Until(Func<bool> condition)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.Elapsed > Wait)
                {
                    throw new TimeoutException("Điều kiện không tới.");
                }

                await Task.Delay(10);
            }
        }

        private static DeviceService NewService(TestKey key, FakeClock clock, FakeDeviceServer server, IDeviceStateStore store) =>
            new DeviceService(new DeviceServiceOptions(key.Config(), store, server, DeviceTestKit.Machine())
            {
                ClockUtc = () => clock.Now,
                Delay = (span, token) => Task.Delay(Timeout.Infinite, token),
            });

        private static string TempFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aichat-thiet-bi-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static JsonValue Replace(JsonValue content, string name, string value)
        {
            JsonValue copy = JsonValue.NewObject();
            foreach (KeyValuePair<string, JsonValue> property in content.Properties)
            {
                copy.Add(property.Key, property.Key == name ? JsonValue.From(value) : property.Value);
            }

            return copy;
        }
    }
}
