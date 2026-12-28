using System;
using System.Threading.Tasks;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Bản mới nhất đi trong phong bì có chữ ký, lưu lại cho lúc mất mạng, so với bản đang cài thành ba kết quả. Liên hệ không còn đi
    /// qua Sheet (15/12/2026, đã gỡ <c>may.lienHe</c>): các test ở cuối file kiểm hai chiều lệch phiên bản (máy chủ cũ còn gửi
    /// <c>lienHe</c>; máy chủ mới không gửi) và file trạng thái cũ còn khóa liên hệ. Mọi tên và số điện thoại trong file này là giá trị giả.
    /// </summary>
    public sealed class DeviceContactTests
    {
        private const string Latest = "\"phienBanMoiNhat\":\"0.2.0\"";

        /// <summary>Khối liên hệ mà máy chủ CŨ (26.12.1, 26.12.2) còn gửi; add-in mới phải bỏ qua.</summary>
        private const string OldServerContact = "\"lienHe\":{\"ten\":\"Tên Giả\",\"so\":\"0900000000\"}";

        /// <summary>Thêm các trường vào cuối đối tượng <c>may</c>.</summary>
        private static string WithExtras(string machine, string extras) => machine.Substring(0, machine.Length - 1) + "," + extras + "}";

        private static string Code(DeviceRig rig, string machine, DateTime serverTime) => rig.Key.OfflineCode(
            "{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
            + "\",\"nonce\":null,\"lucMayChu\":\"" + DeviceTestKit.Utc(serverTime) + "\",\"hieuLucDen\":\""
            + DeviceTestKit.Utc(serverTime.AddDays(10)) + "\",\"may\":" + machine + "}");

        [Fact]
        public async Task LatestVersion_ComesFromTheSignedEnvelope_ForEveryState()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Pending(), Latest);
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                DeviceStatus pending = rig.Service.Status;
                Assert.Equal(DeviceStatusKind.Pending, pending.Kind);
                Assert.Equal(VersionState.NewerAvailable, pending.Version.State);
                Assert.Equal("0.1.0", pending.Version.Installed);
                Assert.Equal("0.2.0", pending.Version.Latest);

                rig.Server.Machine = WithExtras(FakeDeviceServer.Disabled(), Latest);
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Disabled, rig.Service.Status.Kind);
                Assert.Equal("0.2.0", rig.Service.Status.Version.Latest);
            }
        }

        [Fact]
        public async Task ExpiredStatus_ExposesTheReason()
        {
            using (var rig = new DeviceRig())
            {
                DateTime expires = rig.Clock.Now.AddDays(1);
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(expires), Latest);
                await rig.CheckAsync();
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                Assert.Null(rig.Service.Status.ExpiredAtUtc);

                rig.Clock.Advance(TimeSpan.FromDays(2));
                DeviceStatus status = rig.Service.Status;
                Assert.Equal(DeviceStatusKind.Expired, status.Kind);
                Assert.False(status.CanChat);
                Assert.Equal(expires, status.ExpiredAtUtc);
            }
        }

        [Fact]
        public async Task LastLatestVersion_IsKeptWhileOffline_AndWhenAnOldServerOrOldOfflineCodeLeavesTheFieldOut()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), Latest);
                await rig.CheckAsync();

                // Mất mạng: vẫn hiện bản mới nhất lần trước.
                rig.Server.Fail = TransportOutcome.NoNetwork;
                await rig.CheckAsync();
                Assert.Equal("0.2.0", rig.Service.Status.Version.Latest);

                // Máy chủ không gửi trường: giữ bản nhớ.
                rig.Server.Fail = null;
                rig.Server.Machine = FakeDeviceServer.Active();
                await rig.CheckAsync();
                Assert.Equal("0.2.0", rig.Service.Status.Version.Latest);

                // Mã ngoại tuyến cũ (không có trường): giữ bản nhớ.
                Assert.Equal(DeviceActionOutcome.Done,
                    rig.Service.ApplyOfflineCode(Code(rig, FakeDeviceServer.Active(), rig.Clock.Now.AddMinutes(30))).Outcome);
                Assert.Equal("0.2.0", rig.Service.Status.Version.Latest);
            }
        }

        [Fact]
        public async Task ClearingTheLatestVersionOnTheSheet_ClearsItOnTheMachine()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), Latest);
                await rig.CheckAsync();
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), "\"phienBanMoiNhat\":null");
                await rig.CheckAsync();
                Assert.Equal(VersionState.Unknown, rig.Service.Status.Version.State);
                Assert.Null(rig.Service.Status.Version.Latest);
            }
        }

        [Fact]
        public async Task SavedLatestVersion_SurvivesAReopenOfRevit_FromTheSameStore()
        {
            var store = new MemoryDeviceStateStore();
            using (var rig = new DeviceRig(store: store))
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), Latest);
                await rig.CheckAsync();
            }

            using (var again = new DeviceRig(store: store))
            {
                // Khoá thử khác nên phong bì cũ không qua kiểm; bản nhớ vẫn hiện được.
                again.Service.Load();
                Assert.Equal("0.2.0", again.Service.Status.Version.Latest);
            }
        }

        [Fact]
        public void StateFile_ReadsLatestVersionBack_AndIgnoresTheOldContactKeys()
        {
            // File trạng thái của bản 26.12.1, 26.12.2 còn lienHeTen, lienHeSo: đọc được, bỏ qua hai khóa đó.
            string json = JsonValue.NewObject().Add("v", 1)
                .Add("lienHeTen", "Tên Giả")
                .Add("lienHeSo", "0900000000")
                .Add("banMoiNhatLanTruoc", "1.2")
                .ToJson();
            DeviceState state = DeviceState.FromJson(json);
            Assert.Null(state.LastLatestVersion);
            Assert.DoesNotContain("lienHe", state.ToJson());
            Assert.Equal("1.2.3", DeviceState.FromJson(JsonValue.NewObject().Add("v", 1).Add("banMoiNhatLanTruoc", "1.2.3")
                .Add("lienHeTen", "x").ToJson()).LastLatestVersion);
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
        public void BadTypedLatestVersion_IsIgnored_NotFatal()
        {
            // phienBanMoiNhat sai kiểu: phong bì vẫn đọc được và coi như máy chủ không báo (giữ bản nhớ).
            JsonValue root = JsonParser.Parse("{\"v\":1,\"loai\":\"trangThai\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"X\",\"nonce\":null,"
                + "\"lucMayChu\":\"2026-12-09T03:00:00Z\",\"may\":" + WithExtras(FakeDeviceServer.Pending(), "\"phienBanMoiNhat\":5") + "}");
            DeviceReply reply = DeviceReply.Parse(root)!;
            Assert.NotNull(reply.Machine);
            Assert.False(reply.Machine!.LatestVersionReported);
        }

        // ---- Lệch phiên bản máy chủ / add-in (gỡ liên hệ khỏi Sheet, 15/12/2026) ----

        [Theory]
        [InlineData("\"lienHe\":{\"ten\":\"Tên Giả\",\"so\":\"0900000000\"}")]
        [InlineData("\"lienHe\":{\"ten\":\"\",\"so\":\"0900000000\"}")]
        [InlineData("\"lienHe\":null")]
        [InlineData("\"lienHe\":\"0900\"")]
        [InlineData("\"lienHe\":5")]
        [InlineData("\"lienHe\":[1,2]")]
        [InlineData("\"lienHe\":{\"ten\":5,\"so\":{}}")]
        public async Task NewAddinWithOldServer_StillSendingLienHe_IgnoresItAndKeepsEverythingElse(string oldExtras)
        {
            DeviceStatus without;
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), Latest);
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                without = rig.Service.Status;
            }

            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), Latest + "," + oldExtras);
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                DeviceStatus with = rig.Service.Status;
                Assert.Equal(without.Kind, with.Kind);
                Assert.Equal(without.CanChat, with.CanChat);
                Assert.Equal("0.2.0", with.Version.Latest);
                Assert.Equal(without.Version.State, with.Version.State);
                Assert.Equal(without.UnreadMessage?.Id, with.UnreadMessage?.Id);
            }
        }

        [Fact]
        public async Task NewServerWithoutLienHe_KeepsAnActiveMachineActive()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = WithExtras(FakeDeviceServer.Active(), Latest);
                Assert.DoesNotContain("lienHe", rig.Server.Machine);
                Assert.Equal(DeviceActionOutcome.Done, (await rig.CheckAsync()).Outcome);
                Assert.Equal(DeviceStatusKind.Active, rig.Service.Status.Kind);
                Assert.True(rig.Service.Status.CanChat);
            }
        }
    }
}
