using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Device;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Màn hình giới thiệu (15/12/2026): thông tin ở một chỗ (<see cref="AddinInfo"/>), liên hệ từ Sheet đè liên hệ ghi sẵn, trường trống ẩn, chỉ để hiện.</summary>
    public sealed class AddinInfoTests
    {
        [Fact]
        public void DefaultIntro_HasTaglineContactAndVersion_AndNothingElse()
        {
            IReadOnlyList<string> lines = AddinInfo.IntroLines(null, "26.12.3");
            Assert.Equal(
                new[]
                {
                    "Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói tự nhiên.",
                    "Liên hệ: Mr. Truong",
                    "Zalo / số điện thoại: 0344644415",
                    "Phiên bản đang cài: 26.12.3",
                },
                lines);
            Assert.Equal("AIchatREVIT", AddinInfo.ProductName);
        }

        [Fact]
        public void EmptyFields_AreHidden_WebsiteAndEmailAreEmptyByDefault()
        {
            Assert.Equal(string.Empty, AddinInfo.DefaultContactWebsite);
            Assert.Equal(string.Empty, AddinInfo.DefaultContactEmail);
            IReadOnlyList<string> lines = AddinInfo.IntroLines(null, null);
            Assert.DoesNotContain(lines, l => l.StartsWith("Trang web", StringComparison.Ordinal) || l.StartsWith("Email", StringComparison.Ordinal));
            Assert.DoesNotContain(lines, l => l.StartsWith("Phiên bản", StringComparison.Ordinal)); // chưa biết bản: bỏ dòng
            Assert.Equal(3, lines.Count);
        }

        [Fact]
        public void ContactFromTheSheet_ReplacesTheBuiltInContact_AndAHalfContactHidesTheMissingLine()
        {
            IReadOnlyList<string> both = AddinInfo.IntroLines(DeviceContactInfo.Create("Tên Giả", "0900000000"), "1.0.0");
            Assert.Contains("Liên hệ: Tên Giả", both);
            Assert.Contains("Zalo / số điện thoại: 0900000000", both);
            Assert.DoesNotContain(both, l => l.Contains("Mr. Truong") || l.Contains("0344644415"));

            IReadOnlyList<string> nameOnly = AddinInfo.IntroLines(DeviceContactInfo.Create("Tên Giả", null), null);
            Assert.DoesNotContain(nameOnly, l => l.StartsWith("Zalo", StringComparison.Ordinal));
            Assert.DoesNotContain(nameOnly, l => l.Contains("0344644415"));
        }

        [Fact]
        public void IntroTexts_NeverSaySomethingAboutData_AndNeverReachClaude()
        {
            string all = string.Join("\n", AddinInfo.IntroLines(null, "26.12.3"));
            Assert.DoesNotContain("Anthropic", all);
            Assert.DoesNotContain("dữ liệu", all, StringComparison.OrdinalIgnoreCase);

            // Chỉ để hiện: không có đường nào từ chữ giới thiệu tới lời gửi Claude.
            foreach (string rel in new[] { "AddinInfo.cs", "ChatTexts.GioiThieu.cs" })
            {
                string text = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", rel));
                Assert.DoesNotContain("ChatTurnRequest", text);
                Assert.DoesNotContain("IChatBackend", text);
            }

            string settings = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "SettingsViewModel.KiemTra.cs"));
            Assert.DoesNotContain("ChatTurnRequest", settings);
            string firstRunVm = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Safety", "FirstRunViewModel.cs"));
            Assert.DoesNotContain("ChatTurnRequest", firstRunVm);
        }

        [Fact]
        public async System.Threading.Tasks.Task TextSentToTheBackend_NeverContainsTheIntro()
        {
            var backend = new RecordingBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachIntro(() => AddinInfo.IntroLines(null, "26.12.3"));
            vm.Settings.RefreshAbout();
            Assert.Contains("Liên hệ: Mr. Truong", vm.Settings.IntroLines);

            vm.InputText = "Vẽ 4 bức tường";
            vm.Send();
            await vm.CurrentTurn;
            Assert.Equal(new[] { "Vẽ 4 bức tường" }, backend.Requests);
        }

        [Fact]
        public void Settings_HasAnIntroSection_RefreshedFromTheSource_AndFallsBackWhenTheSourceFails()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            Assert.Equal("Giới thiệu", vm.Settings.IntroHeader);
            Assert.Contains(AddinInfo.Tagline, vm.Settings.IntroLines);

            string[] custom = { "dòng 1", "dòng 2" };
            vm.AttachIntro(() => custom);
            Assert.Equal(custom, vm.Settings.IntroLines);

            vm.AttachIntro(() => throw new InvalidOperationException("hỏng"));
            Assert.Contains(AddinInfo.Tagline, vm.Settings.IntroLines);
        }

        [Fact]
        public void Addin_TrialBuild_SendsWithoutAnyConsent_AndOnlyTheDeviceBuildKeepsTheGate()
        {
            string safety = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "SafetyServices.cs"));
            Assert.Contains("public static bool CanSend() => !DeviceHost.Service.Config.IsConnected || DeviceDataStepAccepted;", safety);
            Assert.DoesNotContain("PrivacyStep", safety);
            Assert.DoesNotContain("PrivacyParagraphs", safety);
            Assert.Contains("FirstRunTexts.IntroStepId", safety);
        }

        [Fact]
        public void Addin_IntroAndGreeting_DoNotReadTheSheetContact_AnyMore()
        {
            // 15/12/2026 (chủ dự án): "bỏ phần đó ở sheet đi. sau này chỉ xuất hiện ở màn hình giới thiệu". Màn hình giới thiệu, mục Cài đặt >
            // Giới thiệu và câu "Đã có bản mới" chỉ dùng liên hệ ghi sẵn. (Thẻ chặn hết hạn còn đọc liên hệ Sheet: chờ chủ dự án quyết.)
            string safety = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "SafetyServices.cs"));
            Assert.DoesNotContain("Status.Contact", safety);
            Assert.Contains("AddinInfo.IntroLines(null, IntroVersionText())", safety);
            string greeting = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "GreetingViewModel.cs"));
            Assert.DoesNotContain("status.Contact", greeting);
            Assert.Contains("AddinInfo.DefaultContactInfo()", greeting);
        }

        private sealed class RecordingBackend : IChatBackend
        {
            private readonly List<string> _requests = new List<string>();

            public string[] Requests
            {
                get
                {
                    lock (_requests)
                    {
                        return _requests.ToArray();
                    }
                }
            }

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public System.Threading.Tasks.Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, System.Threading.CancellationToken cancellationToken)
            {
                lock (_requests)
                {
                    _requests.Add(request.Text);
                }

                sink.AppendText("Đã vẽ.");
                return System.Threading.Tasks.Task.CompletedTask;
            }
        }
    }
}
