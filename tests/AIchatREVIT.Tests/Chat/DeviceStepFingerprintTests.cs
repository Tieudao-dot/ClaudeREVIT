using System;
using System.Security.Cryptography;
using System.Text;
using AIchatREVIT.Chat.Device;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Dấu vân tay lời văn bước "dữ liệu gửi cho chủ plugin" (bản có quản lý thiết bị): đổi lời mà quên tăng
    /// <see cref="DeviceTexts.FirstRunStepVersion"/> thì test đỏ, để người đã đồng ý bản cũ được hỏi lại.
    /// Đổi lời có chủ ý: tăng số bản rồi cập nhật hai hằng bên dưới.
    /// </summary>
    public sealed class DeviceStepFingerprintTests
    {
        private const int ExpectedVersion = 2;
        private const string ExpectedFingerprint = "F1BC95DE8CB82314";

        [Fact]
        public void DeviceStepWording_ChangesOnlyWithANewVersionNumber()
        {
            string text = DeviceTexts.FirstRunTitle + "\n" + string.Join("\n", DeviceTexts.FirstRunParagraphs("MAY", "an"))
                + "\n" + DeviceTexts.FirstRunAccept;
            string fingerprint;
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                fingerprint = BitConverter.ToString(hash, 0, 8).Replace("-", string.Empty);
            }

            Assert.True(
                DeviceTexts.FirstRunStepVersion == ExpectedVersion && fingerprint == ExpectedFingerprint,
                "Lời bước dữ liệu thiết bị đã đổi (hoặc số bản đổi). Tăng DeviceTexts.FirstRunStepVersion rồi cập nhật ExpectedVersion = "
                + DeviceTexts.FirstRunStepVersion + ", ExpectedFingerprint = " + fingerprint + ".");
        }
    }
}
