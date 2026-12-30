using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Device;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Lượt đọc / ghi file trạng thái trả về MUỘN (luồng nền) không được đè bản mới hơn đã áp trong bộ nhớ: nếu đè, khung chat
    /// hiện "được dùng" trên máy đáng khoá. Thứ tự luồng được ép bằng chốt chặn, không dựa vào giờ.
    /// </summary>
    public sealed class DeviceStaleApplyTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

        [Fact]
        public async Task LateRead_DoesNotOverwriteTheNewerState()
        {
            using (var rig = new Rig())
            {
                await rig.ActivateAsync();
                rig.Clock.Advance(TimeSpan.FromDays(3));

                Task late = rig.StartHeld(rig.Store.AfterRead, rig.Service.Load);
                Assert.True(rig.Service.CheckBeforeTurn().CanChat); // ghi mốc giờ mới
                await rig.ReleaseAsync(late);

                rig.Clock.Advance(-TimeSpan.FromDays(2));
                Assert.Equal(DeviceStatusKind.ClockBehind, rig.Service.Status.Kind);
            }
        }

        [Fact]
        public async Task LateWrite_DoesNotOverwriteTheNewerState()
        {
            using (var rig = new Rig())
            {
                await rig.ActivateAsync();
                rig.Clock.Advance(TimeSpan.FromDays(3));

                Task late = rig.StartHeld(rig.Store.AfterUpdate, () => rig.Service.MarkMessageRead("x"));
                Assert.True(rig.Service.CheckBeforeTurn().CanChat);
                await rig.ReleaseAsync(late);

                rig.Clock.Advance(-TimeSpan.FromDays(2));
                Assert.Equal(DeviceStatusKind.ClockBehind, rig.Service.Status.Kind);
            }
        }

        [Fact]
        public async Task LateRead_BetweenReloadAndStatus_DoesNotLetTheTurnThrough()
        {
            using (var rig = new Rig())
            {
                await rig.ActivateAsync();

                Task late = rig.StartHeld(rig.Store.AfterRead, rig.Service.Load);

                // Phiên Revit khác ghi mốc giờ mới: máy này nay phải khoá (đồng hồ chậm hơn mốc).
                rig.Store.Inner.Update(s => s.MaxSeenUtc = rig.Clock.Now.AddDays(2));

                // CheckBeforeTurn gọi đồng hồ ngay sau Reload, trước Status: cho lượt đọc cũ về đúng lúc đó.
                bool released = false;
                rig.OnClock = () =>
                {
                    released = true;
                    rig.Store.Release.Set();
                    Assert.True(late.Wait(Wait), "Lượt đọc nền không xong.");
                };
                DeviceStatus status = rig.Service.CheckBeforeTurn();

                Assert.True(released);
                await late;
                Assert.Equal(DeviceStatusKind.ClockBehind, status.Kind);
            }
        }

        [Fact]
        public async Task AWriteThatLosesTheRace_IsStillApplied()
        {
            using (var rig = new Rig())
            {
                rig.Server.Machine = FakeDeviceServer.Active(message: "Chào");
                await rig.ActivateAsync(keepMachine: true);
                string id = rig.Service.Status.UnreadMessage!.Id;

                Task late = rig.StartHeld(rig.Store.BeforeUpdate, () => rig.Service.MarkMessageRead(id));
                rig.Service.Load(); // áp một bản đọc trong lúc lượt ghi còn dở
                await rig.ReleaseAsync(late);

                Assert.Null(rig.Service.Status.UnreadMessage);
            }
        }

        [Fact]
        public async Task LateRead_DoesNotDropAChangeKeptOnlyInMemory()
        {
            using (var rig = new Rig())
            {
                rig.Server.Machine = FakeDeviceServer.Active(message: "Chào");
                await rig.ActivateAsync(keepMachine: true);
                string id = rig.Service.Status.UnreadMessage!.Id;

                Task late = rig.StartHeld(rig.Store.AfterRead, rig.Service.Load);
                rig.Store.Broken = true; // đĩa không ghi được: thay đổi chỉ nằm trong bộ nhớ
                rig.Service.MarkMessageRead(id);
                await rig.ReleaseAsync(late);

                Assert.Null(rig.Service.Status.UnreadMessage);
            }
        }

        /// <summary>Lượt đọc MỚI bị một lượt đọc cũ áp chen trước thì phải đọc lại, không bỏ cuộc và để nguyên bản cũ.</summary>
        [Fact]
        public async Task ANewReadThatLosesTheRace_IsReadAgain()
        {
            using (var rig = new Rig())
            {
                await rig.ActivateAsync();

                Task late = rig.StartHeld(rig.Store.AfterRead, rig.Service.Load);
                rig.Store.Inner.Update(s => s.MaxSeenUtc = rig.Clock.Now.AddDays(2));

                // Lượt đọc của CheckBeforeTurn đã cầm bản mới nhưng chưa áp: cho lượt đọc cũ áp trước.
                rig.Store.OnRead = () =>
                {
                    rig.Store.Release.Set();
                    Assert.True(late.Wait(Wait), "Lượt đọc nền không xong.");
                };
                DeviceStatus status = rig.Service.CheckBeforeTurn();

                await late;
                Assert.Equal(DeviceStatusKind.ClockBehind, status.Kind);
            }
        }

        /// <summary>Kho trong bộ nhớ, giữ được MỘT lời gọi (lời gọi đầu tiên tới điểm đã đặt) tới khi mở.</summary>
        private sealed class GatedStore : IDeviceStateStore
        {
            public readonly object AfterRead = new object();
            public readonly object BeforeUpdate = new object();
            public readonly object AfterUpdate = new object();
            private object? _armed;

            public MemoryDeviceStateStore Inner { get; } = new MemoryDeviceStateStore();

            public ManualResetEventSlim Entered { get; } = new ManualResetEventSlim();

            public ManualResetEventSlim Release { get; } = new ManualResetEventSlim();

            public volatile bool Broken;

            /// <summary>Gọi một lần, sau khi lượt đọc kế tiếp đã lấy xong bản trạng thái.</summary>
            public Action? OnRead { get; set; }

            public void Arm(object point) => Volatile.Write(ref _armed, point);

            public DeviceState Read()
            {
                DeviceState state = Inner.Read();
                HoldAt(AfterRead);
                Action? hook = OnRead;
                OnRead = null;
                hook?.Invoke();
                return state;
            }

            public DeviceState Update(Action<DeviceState> change)
            {
                if (Broken)
                {
                    throw new IOException("Đĩa không ghi được (giả).");
                }

                HoldAt(BeforeUpdate);
                DeviceState state = Inner.Update(change);
                HoldAt(AfterUpdate);
                return state;
            }

            private void HoldAt(object point)
            {
                if (Interlocked.CompareExchange(ref _armed, null, point) != point)
                {
                    return;
                }

                Entered.Set();
                if (!Release.Wait(Wait))
                {
                    throw new TimeoutException("Chốt chặn không được mở.");
                }
            }
        }

        /// <summary>Dịch vụ không tự hỏi máy chủ, để không có lượt nền nào ngoài lượt test tự mở.</summary>
        private sealed class Rig : IDisposable
        {
            private readonly TestKey _key = new TestKey();

            public Rig()
            {
                Server = new FakeDeviceServer(_key, Clock);
                var options = new DeviceServiceOptions(_key.Config(), Store, Server, DeviceTestKit.Machine())
                {
                    ClockUtc = () =>
                    {
                        Action? hook = OnClock;
                        OnClock = null;
                        hook?.Invoke();
                        return Clock.Now;
                    },
                    MaySendAutomatically = () => false,
                };
                Service = new DeviceService(options);
            }

            public FakeClock Clock { get; } = new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc));

            public GatedStore Store { get; } = new GatedStore();

            public FakeDeviceServer Server { get; }

            public DeviceService Service { get; }

            public Action? OnClock { get; set; }

            public async Task ActivateAsync(bool keepMachine = false)
            {
                if (!keepMachine)
                {
                    Server.Machine = FakeDeviceServer.Active(Clock.Now.AddDays(30));
                }

                Assert.Equal(DeviceActionOutcome.Done, (await Service.CheckNowAsync()).Outcome);
                Assert.Equal(DeviceStatusKind.Active, Service.Status.Kind);
            }

            public Task StartHeld(object point, Action call)
            {
                Store.Arm(point);
                Task task = Task.Run(call);
                Assert.True(Store.Entered.Wait(Wait), "Lượt nền không tới được chốt chặn.");
                return task;
            }

            public async Task ReleaseAsync(Task held)
            {
                Store.Release.Set();
                Assert.Same(held, await Task.WhenAny(held, Task.Delay(Wait)));
                await held;
            }

            public void Dispose()
            {
                Store.Release.Set();
                Service.Dispose();
                _key.Dispose();
            }
        }
    }
}
