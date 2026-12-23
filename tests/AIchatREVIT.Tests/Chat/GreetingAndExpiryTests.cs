using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Device;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tests.Device;
using Xunit;
using static AIchatREVIT.Chat.ViewModels.GreetingViewModel;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Đợt cải thiện UX (bước 2, nhóm E): thẻ lời chào ở file chưa có chat và thẻ chặn khi hết thời hạn dùng. Tên, số điện thoại,
    /// phiên bản trong file này đều là giá trị giả.
    /// </summary>
    public sealed class GreetingAndExpiryTests
    {
        private static readonly DeviceContactInfo Contact = DeviceContactInfo.Create("Tên Giả", "0900000000")!;

        /// <summary>Chữ "Claude" hay "Revit" ngoài tên sản phẩm AIchatREVIT (tên sản phẩm giữ nguyên).</summary>
        private static readonly Regex ForbiddenWord = new Regex("claude|revit", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static void AssertNoForbiddenWord(string text) =>
            Assert.DoesNotMatch(ForbiddenWord, text.Replace("AIchatREVIT", string.Empty));

        private static GreetingSource Source(string installed = "0.1.0", string? latest = "0.2.0", DeviceContactInfo? contact = null, bool noContact = false) =>
            new GreetingSource(noContact ? null : contact ?? Contact, installed, latest);

        // ---- Chữ của lời chào ----

        [Fact]
        public void OlderVersion_GreetsWithContactAndHowToGetTheNewBuild()
        {
            Assert.Equal(
                new[]
                {
                    "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT.",
                    "Phiên bản đang cài: 0.1.0 · Phiên bản mới nhất: 0.2.0",
                    "Đã có bản mới 0.2.0. Liên hệ Tên Giả qua Zalo / số điện thoại: 0900000000 để được hỗ trợ.",
                },
                Compose(Source()));
        }

        [Fact]
        public void LatestVersion_SaysSo()
        {
            IReadOnlyList<string> lines = Compose(Source(installed: "0.2.0", latest: "0.2.0"));
            Assert.Equal("Phiên bản đang cài: 0.2.0 · Phiên bản mới nhất: 0.2.0", lines[1]);
            Assert.Equal("Bạn đang dùng bản mới nhất.", lines.Last());
            Assert.Equal(3, lines.Count);

            // Cài bản mới hơn bản đã công bố (bản thử): coi là mới nhất, không nói "đã có bản mới".
            Assert.Equal("Bạn đang dùng bản mới nhất.", Compose(Source(installed: "0.3.0", latest: "0.2.0")).Last());
        }

        [Fact]
        public void UnknownLatestVersion_ShowsOnlyTheInstalledOne_AndNoVersionVerdict()
        {
            Assert.Equal(
                new[] { "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT.", "Phiên bản đang cài: 0.1.0" },
                Compose(Source(latest: null)));
            Assert.Equal("Phiên bản đang cài: 0.1.0", Compose(Source(latest: "dang-sua")).Last());
        }

        [Fact]
        public void WithoutContact_TheContactSentenceOfTheNewVersionLineIsLeftOut_NothingIsInvented()
        {
            IReadOnlyList<string> lines = Compose(Source(noContact: true));
            Assert.Equal(
                new[] { "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT.", "Phiên bản đang cài: 0.1.0 · Phiên bản mới nhất: 0.2.0", "Đã có bản mới 0.2.0." },
                lines);
            Assert.DoesNotContain(lines, l => l.IndexOf("liên hệ", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.Equal(new[] { "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT." }, Compose(Source(installed: string.Empty, latest: null, noContact: true)));
        }

        [Fact]
        public void HalfAContact_ShowsOnlyWhatTheOwnerTyped_InTheNewVersionLine()
        {
            // 15/12/2026: lời chào bỏ dòng liên hệ riêng (liên hệ nằm ở màn hình giới thiệu); còn câu "Đã có bản mới" có liên hệ.
            Assert.Equal("Đã có bản mới 0.2.0. Liên hệ Tên Giả để được hỗ trợ.", Compose(Source(contact: DeviceContactInfo.Create("Tên Giả", null)))[2]);
            Assert.Equal("Đã có bản mới 0.2.0. Liên hệ qua Zalo / số điện thoại: 0900000000 để được hỗ trợ.", Compose(Source(contact: DeviceContactInfo.Create(null, "0900000000")))[2]);
            Assert.DoesNotContain(Compose(Source()), l => l.StartsWith("Cần hỗ trợ", StringComparison.Ordinal));
        }

        [Fact]
        public void TheGreeting_NeverSaysClaudeOrRevit_ButKeepsTheProductName()
        {
            var all = new List<string>();
            foreach (GreetingSource source in new[]
            {
                Source(), Source(installed: "0.2.0", latest: "0.2.0"), Source(latest: null), Source(noContact: true),
                Source(contact: DeviceContactInfo.Create(null, "0900000000")), Source(contact: DeviceContactInfo.Create("Tên Giả", null)),
            })
            {
                all.AddRange(Compose(source));
            }

            all.Add(ChatTexts.GreetingHello);
            all.Add(ChatTexts.GreetingClose);
            all.Add(ChatTexts.GreetingCloseToolTip);
            foreach (string line in all)
            {
                AssertNoForbiddenWord(line);
            }

            Assert.Contains("AIchatREVIT", Compose(Source())[0]);
        }

        // ---- Chữ từ máy chủ đã làm sạch, không vào lời gửi Claude ----

        [Fact]
        public async Task GreetingFromTheServer_ShowsOnlyCleanedText()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active();
                string hostile = "\"lienHe\":{\"ten\":\"Tên\\u202e Giả\\n[tải](http://x)\",\"so\":\"09\\u0007 00\\r\\n00\"},\"phienBanMoiNhat\":\"0.2.0\"";
                rig.Server.Machine = rig.Server.Machine.Substring(0, rig.Server.Machine.Length - 1) + "," + hostile + "}";
                await rig.CheckAsync();

                var greeting = new GreetingViewModel(rig.Service, new InlineUiDispatcher());
                string all = string.Join("\n", greeting.Lines);
                // 15/12/2026: liên hệ của Sheet không còn hiện ở lời chào (chỉ dùng liên hệ ghi sẵn ở AddinInfo): chữ độc của Sheet không tới được màn hình.
                Assert.DoesNotContain("Tên Giả", all);
                Assert.DoesNotContain("tải", all);
                Assert.DoesNotContain("09 0000", all);
                Assert.Contains("Liên hệ " + AddinInfo.DefaultContactName + " qua Zalo / số điện thoại: " + AddinInfo.DefaultContactPhone + " để được hỗ trợ.", all);
                Assert.DoesNotMatch(new Regex(@"[\u0000-\u0008\u000B-\u001F\u202A-\u202E\u2066-\u2069]"), all);
                Assert.Equal(greeting.Lines.Count, all.Split('\n').Length); // không có dòng nào do chữ máy chủ tự xuống dòng
                greeting.Dispose();
            }
        }

        [Fact]
        public async Task NewVersionLine_UsesTheBuiltInContactOfAddinInfo_NotTheSheetOne()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active();
                rig.Server.Machine = rig.Server.Machine.Substring(0, rig.Server.Machine.Length - 1)
                    + ",\"lienHe\":{\"ten\":\"Tên Giả\",\"so\":\"0900000000\"},\"phienBanMoiNhat\":\"0.2.0\"}";
                await rig.CheckAsync();
                var greeting = new GreetingViewModel(rig.Service, new InlineUiDispatcher());
                Assert.Equal("Đã có bản mới 0.2.0. Liên hệ " + AddinInfo.DefaultContactName + " qua Zalo / số điện thoại: " + AddinInfo.DefaultContactPhone + " để được hỗ trợ.", greeting.Lines[2]);
                Assert.DoesNotContain("Tên Giả", string.Join("\n", greeting.Lines));
                greeting.Dispose();
                Assert.Equal(AddinInfo.DefaultContactName, AddinInfo.DefaultContactInfo()!.Name);
                Assert.Equal(AddinInfo.DefaultContactPhone, AddinInfo.DefaultContactInfo()!.Phone);
            }
        }

        [Fact]
        public async Task GreetingFollowsTheDeviceService_AndStaysWithoutAServer()
        {
            using (var rig = new DeviceRig())
            {
                var greeting = new GreetingViewModel(rig.Service, new InlineUiDispatcher());
                Assert.Equal(new[] { ChatTexts.GreetingHello, "Phiên bản đang cài: 0.1.0" }, greeting.Lines);

                rig.Server.Machine = FakeDeviceServer.Active();
                rig.Server.Machine = rig.Server.Machine.Substring(0, rig.Server.Machine.Length - 1)
                    + ",\"lienHe\":{\"ten\":\"Tên Giả\",\"so\":\"0900000000\"},\"phienBanMoiNhat\":\"0.2.0\"}";
                await rig.CheckAsync();
                Assert.Equal(3, greeting.Lines.Count);
                Assert.Contains("0.2.0", greeting.Lines[1]);

                // Mất mạng: vẫn nhớ liên hệ lần trước.
                rig.Server.Fail = TransportOutcome.NoNetwork;
                await rig.CheckAsync();
                Assert.Equal(3, greeting.Lines.Count);
                greeting.Dispose();
            }
        }

        [Fact]
        public async Task TheGreetingIsOutsideTheChat_SoItNeverReachesClaudeOrTheHistory()
        {
            // Không có đường nào từ chữ lời chào tới lời gửi Claude.
            string text = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "GreetingViewModel.cs"));
            Assert.DoesNotContain("new ChatTurnRequest", text);
            Assert.DoesNotContain("Messages", text);
            Assert.DoesNotContain("IChatBackend", text);

            var backend = new RecordingBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachGreeting(new GreetingViewModel(() => Source(), new InlineUiDispatcher()));
            Assert.DoesNotContain(vm.Messages, m => m.Text.Contains("Xin chào"));
            vm.InputText = "Vẽ 4 bức tường";
            vm.Send();
            await vm.CurrentTurn;
            Assert.Equal(new[] { "Vẽ 4 bức tường" }, backend.Requests);
        }

        // ---- Khi nào hiện ----

        [Fact]
        public async Task ShownInAFileWithoutChat_HiddenOnceTheUserChats_AndStaysHiddenAfterANewConversation()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            var greeting = new GreetingViewModel(() => Source(), new InlineUiDispatcher());
            vm.AttachGreeting(greeting);
            Assert.True(greeting.IsVisible);
            Assert.Same(greeting, vm.Greeting);

            vm.InputText = "chào";
            vm.Send();
            Assert.False(greeting.IsVisible);
            // InlineUiDispatcher kết thúc lượt ngay trên luồng pool: phải chờ xong, nếu không nó đua với NewConversation trên luồng
            // test (NullReferenceException trong EndTurn). Add-in thật xếp cả hai lên một luồng giao diện.
            await vm.CurrentTurn;
            vm.NewConversation();
            Assert.False(greeting.IsVisible);
        }

        [Fact]
        public void CloseHidesItForEveryFile_AndForGood()
        {
            // Feedback F4 (22/12/2026): lời chào chỉ lần đầu trên máy, nên đóng ở một file là đóng hẳn.
            var greeting = new GreetingViewModel(() => Source(), new InlineUiDispatcher());
            greeting.SetContext("A", false);
            Assert.True(greeting.IsVisible);
            greeting.CloseCommand.Execute(null);
            Assert.False(greeting.IsVisible);
            greeting.SetContext("B", false);
            Assert.False(greeting.IsVisible);
            greeting.SetContext("A", false);
            Assert.False(greeting.IsVisible);
        }

        [Fact]
        public async Task FirstTimeOnly_AfterTheUserChats_NoOtherFileAndNoLaterSessionGreets()
        {
            using (var temp = new TempDirectoryForGreeting())
            {
                ProjectIdentity a = Docs.File("A", @"C:\du-an\a.rvt", "6f1c2a3b-0000-4000-8000-00000000000a");
                ProjectIdentity b = Docs.File("B", @"C:\du-an\b.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");

                var seen = new MemoryFirstRunStore(); // feedback F4: máy nhớ đã chào
                var first = new HistoryChat(temp.Path);
                var greeting = new GreetingViewModel(() => Source(), new InlineUiDispatcher(), seen);
                first.Chat.AttachGreeting(greeting);
                first.History.ActivateDocument(a);
                Assert.True(greeting.IsVisible); // file mới, chưa có chat

                await first.SayAsync("xin chào");
                Assert.False(greeting.IsVisible);

                first.History.ActivateDocument(b);
                Assert.False(greeting.IsVisible); // đã dùng rồi: file khác cũng không chào
                Assert.False(greeting.IsVisible);

                first.History.ActivateDocument(a);
                Assert.False(greeting.IsVisible);
                first.History.Flush();

                // Mở lại Revit: không chào ở file nào nữa.
                var second = new HistoryChat(temp.Path);
                var again = new GreetingViewModel(() => Source(), new InlineUiDispatcher(), seen);
                second.Chat.AttachGreeting(again);
                second.History.ActivateDocument(a);
                Assert.False(again.IsVisible);
                Assert.Contains(second.Chat.Messages, m => m.Role == ChatRole.User && m.Text == "xin chào");
                second.History.ActivateDocument(b);
                Assert.False(again.IsVisible);
            }
        }

        // ---- Thẻ hết thời hạn ----

        [Fact]
        public void ExpiredText_IsTheExactSentence_AndDropsTheContactSentenceWhenThereIsNoContact()
        {
            Assert.Equal(
                "Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp. Vui lòng liên hệ Tên Giả qua Zalo / số điện thoại: 0900000000 để gia hạn.",
                ChatTexts.ExpiredBlocked(Contact));
            Assert.Equal("Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp.", ChatTexts.ExpiredBlocked(null));
            Assert.Equal(
                "Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp. Vui lòng liên hệ qua Zalo / số điện thoại: 0900000000 để gia hạn.",
                ChatTexts.ExpiredBlocked(DeviceContactInfo.Create(null, "0900000000")));
            AssertNoForbiddenWord(ChatTexts.ExpiredBlocked(Contact));
            AssertNoForbiddenWord(ChatTexts.ExpiredBlocked(null));
        }

        [Fact]
        public async Task ExpiredMachine_ShowsTheBlockingCard_LocksTheInput_ButSettingsAndLogoutStayUsable()
        {
            using (var rig = new DeviceRig())
            {
                DateTime expires = rig.Clock.Now.AddDays(1);
                rig.Server.Machine = FakeDeviceServer.Active(expires);
                rig.Server.Machine = rig.Server.Machine.Substring(0, rig.Server.Machine.Length - 1)
                    + ",\"lienHe\":{\"ten\":\"Tên Giả\",\"so\":\"0900000000\"},\"phienBanMoiNhat\":\"0.2.0\"}";
                await rig.CheckAsync();

                var account = new LoggedInAccount();
                var backend = new RecordingBackend();
                var vm = new ChatViewModel(new DeviceGuardedChatBackend(backend, DeviceGuardedChatBackend.For(rig.Service)), new InlineUiDispatcher(), account);
                var cards = new DeviceCardsViewModel(rig.Service, new InlineUiDispatcher());
                vm.AttachDevice(cards);
                vm.EnsureAccountChecked();
                await vm.CurrentAccountTask;
                Assert.False(vm.IsInputLocked);

                rig.Clock.Advance(TimeSpan.FromDays(2));
                cards.Refresh();

                DeviceCardViewModel card = Assert.Single(cards.Cards);
                Assert.Equal(DeviceCardKind.Lock, card.Kind);
                Assert.True(card.IsWarning);
                Assert.Equal(DeviceTexts.ExpiredTitle, card.Title);
                // Liên hệ của Sheet ("Tên Giả") bị bỏ qua: thẻ dùng liên hệ ghi sẵn của add-in.
                Assert.Equal(ChatTexts.ExpiredBlocked(AddinInfo.DefaultContactInfo()), card.Text);
                Assert.DoesNotContain("Tên Giả", card.Text);
                Assert.DoesNotContain("0900000000", card.Text);
                Assert.Contains("Hết hạn từ", card.Detail);
                Assert.True(vm.IsInputLocked);
                vm.InputText = "Vẽ thêm";
                Assert.False(vm.CanSend);
                Assert.False(vm.SendCommand.CanExecute(null));
                Assert.Empty(backend.Requests);

                // Đăng xuất và Cài đặt vẫn dùng được.
                Assert.True(vm.LogoutCommand.CanExecute(null));
                Assert.True(vm.Settings.LogoutCommand.CanExecute(null));
                vm.Settings.Open();
                Assert.True(vm.Settings.IsOpen);

                // Gia hạn trên Sheet: máy dùng được lại, thẻ chặn biến mất.
                rig.Server.Machine = FakeDeviceServer.Active(rig.Clock.Now.AddDays(30));
                await rig.CheckAsync();
                cards.Refresh();
                Assert.Empty(cards.Cards);
                Assert.False(vm.IsInputLocked);
            }
        }

        [Fact]
        public async Task ExpiredMachineWithoutASheetContact_UsesTheBuiltInContact()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active(rig.Clock.Now.AddDays(1));
                await rig.CheckAsync();
                rig.Clock.Advance(TimeSpan.FromDays(2));
                var cards = new DeviceCardsViewModel(rig.Service, new InlineUiDispatcher());
                string text = Assert.Single(cards.Cards).Text;
                Assert.Equal(ChatTexts.ExpiredBlocked(AddinInfo.DefaultContactInfo()), text);
                Assert.Contains(AddinInfo.DefaultContactName, text);
            }
        }

        [Fact]
        public async Task ExpiredCard_AcceptsAnOfflineCodeAndRechecks()
        {
            using (var rig = new DeviceRig())
            {
                rig.Server.Machine = FakeDeviceServer.Active(rig.Clock.Now.AddDays(1));
                await rig.CheckAsync();
                rig.Clock.Advance(TimeSpan.FromDays(2));
                var cards = new DeviceCardsViewModel(rig.Service, new InlineUiDispatcher());
                DeviceCardViewModel card = Assert.Single(cards.Cards);
                Assert.Contains(card.Actions, a => a.Text == DeviceTexts.CheckAgain);
                Assert.Contains(card.Actions, a => a.Text == DeviceTexts.OfflineCode);
            }
        }

        [Fact]
        public void TheOtherLockMessages_AreUnchanged_ExceptThatLogoutNowLivesInSettings()
        {
            Assert.Equal("Liên hệ chủ plugin. Bạn vẫn đăng xuất Claude được trong Cài đặt.", DeviceTexts.DisabledText);
            Assert.Equal("hết thời hạn sử dụng.", DeviceTexts.ShortReason(new DeviceStatus(DeviceStatusKind.Expired, DateTime.UtcNow)));
            Assert.Equal("máy này chưa được kích hoạt.", DeviceTexts.ShortReason(new DeviceStatus(DeviceStatusKind.Pending, DateTime.UtcNow)));
        }

        // ---- Bản giả ----

        private sealed class TempDirectoryForGreeting : IDisposable
        {
            public TempDirectoryForGreeting()
            {
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aichatrevit-greet-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path);
            }

            public string Path { get; }

            public void Dispose()
            {
                try
                {
                    Directory.Delete(Path, true);
                }
                catch (Exception)
                {
                    // Bỏ qua.
                }
            }
        }

        private sealed class LoggedInAccount : IAccountService
        {
            public Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken) =>
                Task.FromResult(new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập", plan: AccountPlan.Pro));

            public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

            public Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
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

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                lock (_requests)
                {
                    _requests.Add(request.Text);
                }

                sink.AppendText("Đã vẽ.");
                return Task.CompletedTask;
            }
        }
    }
}
