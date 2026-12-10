using System;
using System.Linq;
using System.Text;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>
    /// Kiểm phong bì (giao-thuc.md mục 4): test chéo với phong bì mẫu do máy chủ Apps Script ký (server/apps-script/test/mau,
    /// khoá thử sinh lúc chạy tao-mau.js, khoá riêng không lưu), và phong bì ký bằng khoá thử sinh trong lúc chạy test này.
    /// </summary>
    public class DeviceEnvelopeTests
    {
        private const string SampleNonce = "mau-nonce-0123456789abcdef";

        [Fact]
        public void SampleFile_PublicKeyFingerprint_IsTheRejectedTestKey()
        {
            JsonValue sample = DeviceTestKit.Sample;
            Assert.True(DevicePublicKey.TryParse(sample["khoaCongKhaiThu"].ToJson(), out DevicePublicKey? key));
            Assert.Equal(sample["dauVanTayKhoaThu"].AsString, key!.Fingerprint);
            Assert.Equal(DeviceServerSettings.TestKeyFingerprint, key.Fingerprint);

            // Khoá thử của bộ mẫu không bao giờ dùng được làm khoá thật của add-in.
            var config = new DeviceServerConfig(DeviceTestKit.WebAppUrl, sample["khoaCongKhaiThu"].ToJson(), null);
            Assert.False(config.IsConnected);
            Assert.Equal(DeviceConfigProblem.TestKey, config.Problem);
        }

        [Fact]
        public void SampleFile_SignedEnvelopes_AreAcceptedByTheAddin()
        {
            JsonValue sample = DeviceTestKit.Sample;
            DevicePublicKey key = SampleKey(sample);
            string machine = sample["maMay"]["maMay"].AsString!;
            Assert.Equal(SampleNonce, sample["nonceDaGui"].AsString);

            int accepted = 0;
            foreach (JsonValue item in sample["phongBi"].Items)
            {
                string body = item["phongBi"].ToJson();
                string content = Encoding.UTF8.GetString(Convert.FromBase64String(item["phongBi"]["noiDung"].AsString!));
                JsonValue decoded = JsonParser.Parse(content);
                string? viec = decoded["loai"].AsString;
                EnvelopeCheck check = EnvelopeReader.ReadResponse(body, key, machine, SampleNonce, viec ?? "trangThai");
                if (decoded["maMay"].IsNull)
                {
                    // Lỗi có ký của yêu cầu hỏng: chữ ký đúng nhưng không mang mã máy này, add-in không đổi gì theo nó.
                    Assert.Equal(EnvelopeProblem.WrongMachine, check.Problem);
                    Assert.Equal("YEU_CAU_HONG", check.Reply!.ErrorCode);
                    continue;
                }

                Assert.True(check.Ok, item["moTa"].AsString + ": " + check.Problem);
                Assert.Equal(decoded["may"].IsNull, check.Reply!.Machine == null);
                accepted++;
            }

            Assert.Equal(5, accepted);
        }

        [Fact]
        public void SampleFile_ActiveEnvelope_ReadsEveryField()
        {
            JsonValue sample = DeviceTestKit.Sample;
            JsonValue active = sample["phongBi"].Items.Single(i => (i["moTa"].AsString ?? string.Empty).StartsWith("Active", StringComparison.Ordinal));
            EnvelopeCheck check = EnvelopeReader.ReadResponse(active["phongBi"].ToJson(), SampleKey(sample), DeviceTestKit.MachineCodeOfGuid, SampleNonce, "trangThai");
            Assert.True(check.Ok);
            MachineRecord machine = check.Reply!.Machine!;
            Assert.Equal(MachineState.Active, machine.State);
            Assert.Equal(new DateTime(2027, 1, 8, 3, 0, 0, DateTimeKind.Utc), machine.ExpiresAtUtc);
            Assert.Equal(30, machine.TermDays);
            Assert.Equal(new[] { 7, 3, 1 }, machine.WarnDays);
            Assert.Equal("0.2.0", machine.Update!.Version);
            Assert.Equal(UpdateKind.NewVersion, machine.Update.Kind);
            Assert.True(machine.Update.DownloadAllowed);
            Assert.Equal("fc01a44dbf659bce", machine.Message!.Id);
            Assert.Contains("\n", machine.Message.Text);
        }

        [Fact]
        public void SampleFile_ForgedEnvelopes_AreRejected()
        {
            JsonValue sample = DeviceTestKit.Sample;
            DevicePublicKey key = SampleKey(sample);
            Assert.Equal(3, sample["phongBiPhaiTuChoi"].Count);
            foreach (JsonValue item in sample["phongBiPhaiTuChoi"].Items)
            {
                EnvelopeCheck check = EnvelopeReader.ReadResponse(item["phongBi"].ToJson(), key, DeviceTestKit.MachineCodeOfGuid, SampleNonce, "trangThai");
                Assert.Equal(EnvelopeProblem.BadSignature, check.Problem);
                Assert.Null(check.Reply);
            }
        }

        [Fact]
        public void SampleFile_UnsignedError_ChangesNothing()
        {
            JsonValue sample = DeviceTestKit.Sample;
            EnvelopeCheck check = EnvelopeReader.ReadResponse(sample["loiKhongKy"]["traLoi"].ToJson(), SampleKey(sample), DeviceTestKit.MachineCodeOfGuid, SampleNonce, "trangThai");
            Assert.Equal(EnvelopeProblem.UnsignedError, check.Problem);
            Assert.Equal("CHUA_CAU_HINH", check.UnsignedErrorCode);
            Assert.Null(check.Reply);
        }

        [Fact]
        public void SampleFile_OfflineCode_IsAccepted_UntilItsValidity()
        {
            JsonValue sample = DeviceTestKit.Sample;
            string code = sample["maNgoaiTuyen"]["ma"].AsString!;
            DevicePublicKey key = SampleKey(sample);
            DateTime now = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);

            // Khách dán có xuống dòng, khoảng trắng: vẫn nhận.
            string pasted = "  " + code.Substring(0, 40) + "\r\n " + code.Substring(40) + "\n";
            EnvelopeCheck ok = EnvelopeReader.ReadOfflineCode(pasted, key, DeviceTestKit.MachineCodeOfGuid, now, null);
            Assert.True(ok.Ok, ok.Problem.ToString());
            Assert.Equal("ngoaiTuyen", ok.Reply!.Kind);
            Assert.Equal(new DateTime(2027, 1, 8, 3, 0, 0, DateTimeKind.Utc), ok.Reply.ValidUntilUtc);

            Assert.Equal(EnvelopeProblem.OfflineCodeExpired,
                EnvelopeReader.ReadOfflineCode(code, key, DeviceTestKit.MachineCodeOfGuid, new DateTime(2027, 1, 8, 3, 0, 0, DateTimeKind.Utc), null).Problem);
            Assert.Equal(EnvelopeProblem.WrongMachine, EnvelopeReader.ReadOfflineCode(code, key, "RVT-0000-0000-0000", now, null).Problem);
            Assert.Equal(EnvelopeProblem.OfflineCodeOld,
                EnvelopeReader.ReadOfflineCode(code, key, DeviceTestKit.MachineCodeOfGuid, now, new DateTime(2026, 12, 9, 3, 1, 0, DateTimeKind.Utc)).Problem);
            Assert.NotEqual(EnvelopeProblem.None, EnvelopeReader.ReadOfflineCode("AICR1.abc", key, DeviceTestKit.MachineCodeOfGuid, now, null).Problem);
        }

        [Fact]
        public void RuntimeKey_RoundTrip_AndEveryForgery_IsRejected()
        {
            using (var key = new TestKey())
            using (var other = new TestKey())
            {
                string content = Content(nonce: "n0123456789abcdef");
                string body = key.Envelope(content);
                Assert.True(EnvelopeReader.ReadResponse(body, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "trangThai").Ok);

                // Khoá khác ký.
                Assert.Equal(EnvelopeProblem.BadSignature,
                    EnvelopeReader.ReadResponse(other.Envelope(content), key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "trangThai").Problem);

                // Sửa một ký tự của nội dung, giữ chữ ký.
                JsonValue envelope = JsonParser.Parse(body);
                string noiDung = envelope["noiDung"].AsString!;
                char[] chars = noiDung.ToCharArray();
                chars[10] = chars[10] == 'A' ? 'B' : 'A';
                string tampered = JsonValue.NewObject().Add("v", 1).Add("noiDung", new string(chars)).Add("chuKy", envelope["chuKy"].AsString).ToJson();
                Assert.Equal(EnvelopeProblem.BadSignature,
                    EnvelopeReader.ReadResponse(tampered, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "trangThai").Problem);

                // Phát lại phong bì cũ cho lời gọi mới (nonce khác), loại việc khác, máy khác.
                Assert.Equal(EnvelopeProblem.Replayed,
                    EnvelopeReader.ReadResponse(body, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "khac0123456789abc", "trangThai").Problem);
                Assert.Equal(EnvelopeProblem.Replayed,
                    EnvelopeReader.ReadResponse(body, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "nhapKey").Problem);
                Assert.Equal(EnvelopeProblem.WrongMachine,
                    EnvelopeReader.ReadResponse(body, key.PublicKey, "RVT-0000-0000-0000", "n0123456789abcdef", "trangThai").Problem);
            }
        }

        [Theory]
        [InlineData("<!DOCTYPE html><html>Đăng nhập Google</html>", EnvelopeProblem.NotJson)]
        [InlineData("", EnvelopeProblem.NotJson)]
        [InlineData("[1,2]", EnvelopeProblem.NotJson)]
        [InlineData("{\"v\":2,\"noiDung\":\"e30=\",\"chuKy\":\"AAAA\"}", EnvelopeProblem.BadShape)]
        [InlineData("{\"v\":1,\"noiDung\":\"không phải base64\",\"chuKy\":\"AAAA\"}", EnvelopeProblem.BadShape)]
        [InlineData("{\"v\":1,\"noiDung\":\"e30=\"}", EnvelopeProblem.BadShape)]
        [InlineData("{\"v\":1,\"loi\":{\"maLoi\":\"CHUA_CAU_HINH\"}}", EnvelopeProblem.UnsignedError)]
        public void MalformedAnswers_AreRejected(string body, EnvelopeProblem expected)
        {
            using (var key = new TestKey())
            {
                Assert.Equal(expected, EnvelopeReader.ReadResponse(body, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "trangThai").Problem);
            }
        }

        [Fact]
        public void SignedButBrokenContent_IsRejected_AndUnknownFieldsAreIgnored()
        {
            using (var key = new TestKey())
            {
                // Chữ ký đúng nhưng nội dung không phải JSON / thiếu giờ máy chủ / hạn không đọc được: không dùng.
                foreach (string broken in new[] { "không phải json", "{\"v\":1,\"loai\":\"trangThai\",\"ketQua\":\"ok\",\"maMay\":\"RVT-78ED-5F4C-DB8A\",\"nonce\":\"n0123456789abcdef\"}",
                    Content(may: "{\"trangThai\":\"active\",\"hetHan\":\"mai\"}") })
                {
                    Assert.Equal(EnvelopeProblem.BadContent,
                        EnvelopeReader.ReadResponse(key.Envelope(broken), key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "trangThai").Problem);
                }

                // Trường lạ (mức 2 sau này) bị bỏ qua.
                string extra = "{\"truongMoi\":{\"a\":1}," + Content(may: FakeDeviceServer.Active()).Substring(1);
                EnvelopeCheck check = EnvelopeReader.ReadResponse(key.Envelope(extra), key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n0123456789abcdef", "trangThai");
                Assert.True(check.Ok, check.Problem.ToString());
                Assert.Equal(MachineState.Active, check.Reply!.Machine!.State);
            }
        }

        [Fact]
        public void SavedEnvelope_IsCheckedAgain_WithoutNonce()
        {
            using (var key = new TestKey())
            {
                string content = key.Content(Content(may: FakeDeviceServer.Active()));
                string signature = key.Sign(content);
                Assert.True(EnvelopeReader.ReadSaved(content, signature, key.PublicKey, DeviceTestKit.MachineCodeOfGuid).Ok);
                Assert.Equal(EnvelopeProblem.WrongMachine, EnvelopeReader.ReadSaved(content, signature, key.PublicKey, "RVT-1111-2222-3333").Problem);
                Assert.False(EnvelopeReader.ReadSaved(content, signature.Substring(4) + "AAAA", key.PublicKey, DeviceTestKit.MachineCodeOfGuid).Ok);

                // Phong bì không có trạng thái máy (vd KEY_SAI) không bao giờ là trạng thái đã lưu.
                string noMachine = key.Content(Content(may: "null"));
                Assert.False(EnvelopeReader.ReadSaved(noMachine, key.Sign(noMachine), key.PublicKey, DeviceTestKit.MachineCodeOfGuid).Ok);
            }
        }

        [Fact]
        public void OwnerMessage_IsCleaned_AndCapped()
        {
            string dirty = "Xin chào\u0007\u202Ecậu\r\n" + new string('x', 600);
            string clean = DeviceReply.CleanMessage(dirty);
            // So từng ký tự (Assert.DoesNotContain so theo văn hoá, bỏ qua ký tự điều khiển).
            Assert.True(clean.IndexOf('\u0007') < 0);
            Assert.True(clean.IndexOf('\u202E') < 0);
            Assert.StartsWith("Xin chàocậu\n", clean);
            Assert.True(clean.Length <= DeviceLimits.MessageMaxCodePoints);
        }

        internal static string Content(string nonce = "n0123456789abcdef", string may = "null", string loai = "trangThai", string maMay = DeviceTestKit.MachineCodeOfGuid, string luc = "2026-12-09T03:00:00Z") =>
            "{\"v\":1,\"loai\":\"" + loai + "\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + maMay + "\",\"nonce\":\"" + nonce + "\",\"lucMayChu\":\"" + luc + "\",\"may\":" + may + "}";

        private static DevicePublicKey SampleKey(JsonValue sample)
        {
            Assert.True(DevicePublicKey.TryParse(sample["khoaCongKhaiThu"].ToJson(), out DevicePublicKey? key));
            return key!;
        }
    }
}
