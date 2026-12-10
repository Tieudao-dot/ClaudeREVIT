using System;
using System.Threading.Tasks;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Đợt cải thiện UX (bước 1a): liên hệ của chủ plugin và bản mới nhất đi trong phong bì có chữ ký, lưu lại cho lúc mất mạng,
    /// so với bản đang cài thành ba kết quả. Mọi tên và số điện thoại trong file này là giá trị giả.
    /// </summary>
    public sealed class DeviceContactTests
    {
        private const string FakeContact = "\"lienHe\":{\"ten\":\"Tên Giả\",\"so\":\"0900000000\"},\"phienBanMoiNhat\":\"0.2.0\"";

        /// <summary>Thêm hai trường mới vào cuối đối tượng <c>may</c>.</summary>
        private static string WithExtras(string machine, string extras) => machine.Substring(0, machine.Length - 1) + "," + extras + "}";

        private static string Code(DeviceRig rig, string machine, DateTime serverTime) => rig.Key.OfflineCode(
            "{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
            + "\",\"nonce\":null,\"lucMayChu\":\"" + DeviceTestKit.Utc(serverTime) + "\",\"hieuLucDen\":\""
            + DeviceTestKit.Utc(serverTime.AddDays(10)) + "\",\"may\":" + machine + "}");

        [Fact]
        public async Task ContactAndLatestVersion_ComeFromTheSignedEnvelope_ForEveryState()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Pending(), FakeContact);
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                DeviceStatus pending = rig.Service.Status;
                Assert.Equal(DeviceStatusKind.Pending, pending.Kind);
                Assert.Equal("Tên Giả", pending.Contact!.Name);
                Assert.Equal("0900000000", pending.Contact.Phone);
                Assert.Equal(VersionState.NewerAvailable, pending.Version.State);
                Assert.Equal("0.1.0", pending.Version.Installed);
                Assert.Equal("0.2.0", pending.Version.Latest);

                rig.Server.Machine = WithExtras(FakeDeviceServer.Disabled(), FakeContact);
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Disabled, rig.Service.Status.Kind);
                Assert.Equal("Tên Giả", rig.Service.Status.Contact!.Name);
            }
        }

        [Fact]
        public async Task ExpiredStatus_ExposesTheReasonAndTheContact()
        {
            using (var rig = new DeviceRig())
            {
                DateTime expires = rig.Clock.Now.AddDays(1);
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(expires), FakeContact);
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                Assert.Null(rig.Service.Status.ExpiredAtUtc);

                rig.Clock.Advance(TimeSpan.FromDays(2));
                DeviceStatus status = rig.Service.Status;
                Assert.Equal(DeviceStatusKind.Expired, status.Kind);
                Assert.False(status.CanChat);
                Assert.Equal(expires, status.ExpiredAtUtc);
                Assert.Equal("0900000000", status.Contact!.Phone);
            }
        }

        [Fact]
        public async Task LastContact_IsKeptWhileOffline_AndWhenAnOldServerOrOldOfflineCodeLeavesTheFieldsOut()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), FakeContact);
                await rig.CheckAsync();

                // Mất mạng: vẫn hiện liên hệ lần trước.
                rig.Server.Fail = TransportOutcome.NoNetwork;
                await rig.CheckAsync();
                Assert.Equal("Tên Giả", rig.Service.Status.Contact!.Name);
                Assert.Equal("0.2.0", rig.Service.Status.Version.Latest);

                // Máy chủ cũ không gửi hai trường: giữ bản nhớ.
                rig.Server.Fail = null;
                rig.Server.Machine = FakeDeviceServer.Active();
                await rig.CheckAsync();
                Assert.Equal("Tên Giả", rig.Service.Status.Contact!.Name);

                // Mã ngoại tuyến cũ (không có trường): giữ bản nhớ.
                Assert.Equal(DeviceActionOutcome.Done,
                    rig.Service.ApplyOfflineCode(Code(rig, FakeDeviceServer.Active(), rig.Clock.Now.AddMinutes(30))).Outcome);
                Assert.Equal("0900000000", rig.Service.Status.Contact!.Phone);
            }
        }

        [Fact]
        public async Task ClearingTheFieldsOnTheSheet_ClearsThemOnTheMachine()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), FakeContact);
                await rig.CheckAsync();
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), "\"lienHe\":null,\"phienBanMoiNhat\":null");
                await rig.CheckAsync();
                Assert.Null(rig.Service.Status.Contact);
                Assert.Equal(VersionState.Unknown, rig.Service.Status.Version.State);
                Assert.Null(rig.Service.Status.Version.Latest);
            }
        }

        [Fact]
        public async Task SavedContact_SurvivesAReopenOfRevit_FromTheSameStore()
        {
            var store = new MemoryDeviceStateStore();
            using (var rig = new DeviceRig(store: store))
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), FakeContact);
                await rig.CheckAsync();
            }

            using (var again = new DeviceRig(store: store))
            {
                // Khoá thử khác nên phong bì cũ không qua kiểm; bản nhớ vẫn là chữ đã làm sạch và hiện được.
                again.Service.Load();
                Assert.Equal("Tên Giả", again.Service.Status.Contact!.Name);
                Assert.Equal("0.2.0", again.Service.Status.Version.Latest);
            }
        }

        [Fact]
        public void StateFile_ReadsContactBackThroughTheSameCleaning()
        {
            string json = JsonValue.NewObject().Add("v", 1)
                .Add("lienHeTen", "A\u202eB\nC" + new string('x', 200))
                .Add("lienHeSo", "09\u0007 00")
                .Add("banMoiNhatLanTruoc", "1.2")
                .ToJson();
            DeviceState state = DeviceState.FromJson(json);
            Assert.Equal(DeviceLimits.ContactNameMaxCodePoints, state.LastContactName!.Length);
            Assert.StartsWith("ABCxx", state.LastContactName);
            Assert.Equal("09 00", state.LastContactPhone);
            Assert.Null(state.LastLatestVersion);
        }

        [Theory]
        [InlineData("0.1.0", "0.2.0", VersionState.NewerAvailable)]
        [InlineData("0.2.0", "0.2.0", VersionState.Latest)]
        [InlineData("0.3.0", "0.2.0", VersionState.Latest)]
        [InlineData("0.2.0-thu1", "0.2.0", VersionState.NewerAvailable)]
        [InlineData("0.10.0", "0.9.0", VersionState.Latest)]
        [InlineData("0.1.0", null, VersionState.Unknown)]
        [InlineData("0.1.0", "0.2", VersionState.Unknown)]
        [InlineData("0.1.0", "0.2.0.1", VersionState.Unknown)]
        [InlineData("0.1.0", "v0.2.0", VersionState.Unknown)]
        [InlineData("0.1.0", "mới", VersionState.Unknown)]
        [InlineData("", "0.2.0", VersionState.Unknown)]
        [InlineData(null, "0.2.0", VersionState.Unknown)]
        public void VersionComparison_GivesThreeOutcomes(string? installed, string? latest, VersionState expected)
        {
            Assert.Equal(expected, VersionComparison.Compare(installed, latest).State);
        }

        [Fact]
        public void Contact_IsCleanedAndCapped_AndNullWhenBothEmpty()
        {
            Assert.Null(DeviceContactInfo.Create(null, null));
            Assert.Null(DeviceContactInfo.Create("  \n ", "\u202e"));
            DeviceContactInfo c = DeviceContactInfo.Create("Tên\u0000 Giả", " 0900\r\n000 ")!;
            Assert.Equal("Tên Giả", c.Name);
            Assert.Equal("0900000", c.Phone);
            Assert.Equal(DeviceLimits.ContactPhoneMaxCodePoints, DeviceContactInfo.Create(null, new string('9', 500))!.Phone.Length);

            // Biểu tượng cảm xúc đếm một điểm mã và không bị cắt đôi; nửa cặp lẻ bị bỏ.
            string emojis = string.Concat(System.Linq.Enumerable.Repeat("\U0001F600", 100));
            string cut = DeviceContactInfo.Create(emojis, null)!.Name;
            Assert.Equal(DeviceLimits.ContactNameMaxCodePoints * 2, cut.Length);
            Assert.Equal("ab", DeviceContactInfo.Create("a\uD83Db", null)!.Name);
        }

        [Fact]
        public void BadTypedFields_AreIgnored_NotFatal()
        {
            // lienHe sai kiểu: phong bì vẫn đọc được, không có liên hệ, và coi như máy chủ không báo (giữ bản nhớ).
            JsonValue root = JsonParser.Parse("{\"v\":1,\"loai\":\"trangThai\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"X\",\"nonce\":null,"
                + "\"lucMayChu\":\"2026-12-09T03:00:00Z\",\"may\":" + WithExtras(FakeDeviceServer.Pending(), "\"lienHe\":\"0900\",\"phienBanMoiNhat\":5") + "}");
            DeviceReply reply = DeviceReply.Parse(root)!;
            Assert.NotNull(reply.Machine);
            Assert.Null(reply.Machine!.Contact);
            Assert.False(reply.Machine.ContactReported);
            Assert.False(reply.Machine.LatestVersionReported);
        }
    }
}
