using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc6
{
    /// <summary>
    /// Đợt nâng cấp N6: chỗ nối trong add-in (không chạy được ngoài Revit nên kiểm bằng đọc mã), lưới an toàn bỏ dữ liệu ảnh khỏi
    /// nhật ký lệnh, và lệnh ảnh không có tham số nào lách được hộp hỏi.
    /// </summary>
    public sealed class Nc6WiringAndLogTests
    {
        private static string Source(params string[] parts) => File.ReadAllText(RepoLayout.PathOf(parts));

        [Fact]
        public void McpHost_PassesTheSessionImagePolicy_AndTheChatCountsTurns()
        {
            string host = Source("src", "AIchatREVIT.Addin", "McpHost.cs");
            Assert.Contains("images: RevitImageConsent.Session", host);

            string services = Source("src", "AIchatREVIT.Addin", "SafetyServices.cs");
            Assert.Contains("RevitImageConsent.CountImageTurns(new GuardedChatBackend(backend, () => firstRun.IsComplete, Notices, () => { gate.BeginTurn(); FamilyLibrarySession.Shared.NewChatMessage(); }))", Regex.Replace(services, @"\s+", " ")); // lượt mới (GB thêm đếm lại số lần nạp family)

            string consent = Source("src", "AIchatREVIT.Addin", "RevitImageConsent.cs");
            Assert.Contains("new ViewImagePolicy(SafetyServices.Approvals, SafetyServices.DataDirectory)", consent); // đợt LV1: thẻ trong khung chat
            Assert.Contains("_images.NewChatTurn();", consent);
        }

        [Fact]
        public void ChatCard_DefaultIsNo_ClosingOrFailingIsNo_TheCheckBoxTurnsOff()
        {
            // Đợt LV1: câu hỏi xem ảnh view là thẻ trong khung chat (ApprovalBroker), không còn TaskDialog. Mã của thẻ phải giữ: ba nút theo
            // thứ tự cũ, "Không" là mặc định (chỉ số 2), ô "Tắt hẳn" là công tắc, mọi chuyện bất thường là Không.
            string consent = Source("src", "AIchatREVIT.Addin", "RevitImageConsent.cs");
            Assert.DoesNotContain("TaskDialog", consent);
            string broker = Source("src", "AIchatREVIT.Tools.Core", "ApprovalBroker.cs");
            Assert.Contains("new[] { ImageConsentTexts.AllowThisTime, ImageConsentTexts.AllowUntilRevitCloses, ImageConsentTexts.Decline },", broker);
            Assert.Contains("declineIndex: 2,", broker);
            Assert.Contains("checkBoxText: ImageConsentTexts.TurnOffCheckBox", broker);
            Assert.Matches(new Regex(@"if \(answer\.Checked\)\s*\{\s*return ImageConsentAnswer\.TurnOff;"), broker);
            Assert.Matches(new Regex(@"default:\s*return ImageConsentAnswer\.No;"), broker);
            Assert.Matches(new Regex(@"if \(answer\.Choice < 0\)\s*\{\s*return ImageConsentAnswer\.No;"), broker);

            // Chỉ hai lời cho phép là lựa chọn chủ động; không có nút "luôn cho phép" ghi xuống đĩa.
            Assert.Equal(2, Regex.Matches(broker, @"return ImageConsentAnswer\.(ThisTime|UntilRevitCloses);").Count);
        }

        [Fact]
        public void ViewImageTool_HasNoParameterThatSkipsTheQuestion()
        {
            ToolSpec spec = ToolCatalog.CreateAll().Single(t => t.Name == ViewImageTools.GetViewImage);
            string[] names = spec.ToDefinition().ToJson()["inputSchema"]["properties"].Properties.Select(p => p.Key).ToArray();
            Assert.DoesNotContain(names, n => Regex.IsMatch(n, "confirm|consent|allow|force|skip|ask|permission", RegexOptions.IgnoreCase));

            // Lõi chỉ đổi luật ảnh qua hộp hỏi, công tắc và lượt chat: mã lệnh không tự gọi TurnBackOn hay đặt lời cho phép.
            string code = Source("src", "AIchatREVIT.Tools.Core", "Groups", "ViewImageTools.cs");
            Assert.DoesNotContain("TurnBackOn", code);
            Assert.DoesNotContain("NewChatTurn", code);
            Assert.DoesNotContain("BeginTurn", code);
            Assert.Contains("policy.Decide(", code);
            Assert.Matches(new Regex(@"finally\s*\{\s*DeleteFolder\(folder\);"), code);
        }

        [Theory]
        [InlineData("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==")]
        [InlineData("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk")]
        [InlineData("/9j/4AAQSkZJRgABAQEASABIAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUV")]
        [InlineData("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==AAAA")]
        [InlineData("iVBORw0KGgoAAAANSUhEUgAAA\\/AAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kg")]
        public void WithoutImageData_RemovesBase64Pictures(string image)
        {
            string text = "{\"note\":\"trước " + image + " sau\"}";
            string clean = CommandLogFile.WithoutImageData(text);
            Assert.DoesNotContain(image.Substring(0, 12), clean);
            Assert.Contains("[dữ liệu ảnh đã bỏ, ", clean);
            Assert.StartsWith("{\"note\":\"trước ", clean);
            Assert.EndsWith(" sau\"}", clean);
        }

        [Theory]
        [InlineData("{\"walls\":[{\"id\":100001,\"length_mm\":6000}]}")]
        [InlineData("iVBORw0KGgo ngắn")]
        [InlineData("ảnh PNG 1024×768, 3 KB")]
        [InlineData("")]
        public void WithoutImageData_KeepsOrdinaryText(string text)
        {
            Assert.Equal(text, CommandLogFile.WithoutImageData(text));
        }
    }
}
