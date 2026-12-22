using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Skills;
using Xunit;
using static AIchatREVIT.Chat.ViewModels.GreetingViewModel;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Feedback F4 (22/12/2026): bớt thông báo lúc mới vào dùng. Dữ liệu trong file này đều là giả.</summary>
    public sealed class GonThongBaoTests
    {
        private static GreetingViewModel Greeting(IFirstRunStore store) =>
            new GreetingViewModel(() => new GreetingSource(null, "0.1.0", null), new InlineUiDispatcher(), store);

        [Fact]
        public void Greeting_IsRememberedOnlyOnceThePaneHasShownIt()
        {
            var store = new MemoryFirstRunStore();
            Assert.True(Greeting(store).IsVisible);
            Assert.True(Greeting(store).IsVisible); // chưa hiện lên màn hình: chưa tính
            Assert.Equal(0, store.Saves);

            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            GreetingViewModel first = Greeting(store);
            vm.AttachGreeting(first);
            vm.EnsureAccountChecked(); // khung chat hiện lên
            Assert.True(first.IsVisible); // vẫn còn trong phiên này tới khi đóng hay chat
            Assert.False(Greeting(store).IsVisible); // lần mở Revit sau
        }

        [Fact]
        public void Greeting_PaneShownBeforeTheFileHasNoChat_IsRememberedWhenTheCardAppears()
        {
            var store = new MemoryFirstRunStore();
            GreetingViewModel greeting = Greeting(store);
            greeting.SetContext("A", true);
            greeting.MarkShown();
            Assert.Equal(0, store.Saves); // file đã có chat: chưa hiện gì
            greeting.SetContext("B", false);
            Assert.True(greeting.IsVisible);
            Assert.False(Greeting(store).IsVisible);
        }

        [Fact]
        public void Greeting_StillWorksWhenTheMarkCannotBeSaved()
        {
            var store = new MemoryFirstRunStore { FailSaves = true };
            GreetingViewModel greeting = Greeting(store);
            greeting.MarkShown();
            Assert.True(greeting.IsVisible);
            greeting.CloseCommand.Execute(null);
            Assert.False(greeting.IsVisible);
        }

        [Fact]
        public void AdminCard_ShownOncePerSkillSet_AndShownAgainWhenTheContentChanges()
        {
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn.", "Bản 1."));
            SkillLibrary library = sandbox.Library(admin);
            var store = new MemoryFirstRunStore();

            using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), new SkillsPanelViewModelTests.FakeDialogs(), new SkillsPanelViewModelTests.RecordingOpener(), null))
            using (ChatViewModel vm = Chat(panel, store))
            {
                Assert.True(vm.ShowAdminSkillCard);
                Assert.Equal(SkillTexts.AdminCardLine(new[] { "quy-chuan" }), vm.AdminSkillCardText);
                Assert.Equal(0, store.Saves); // khung chat chưa hiện
                vm.EnsureAccountChecked();
                Assert.True(vm.ShowAdminSkillCard); // còn trong phiên này
                Assert.Equal(1, store.Saves);
            }

            using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), new SkillsPanelViewModelTests.FakeDialogs(), new SkillsPanelViewModelTests.RecordingOpener(), null))
            using (ChatViewModel vm = Chat(panel, store))
            {
                Assert.False(vm.ShowAdminSkillCard); // đã nhắc rồi
                Assert.True(panel.HasAdminCard); // vẫn chờ xem trong mục Skill vẽ
                Assert.False(library.Skills.Single().Enabled); // chưa xem thì chưa bật

                admin.Skills[0] = new SkillDocument("quy-chuan", "Quy chuẩn.", "Bản 2.");
                library.Reload();
                Assert.True(vm.ShowAdminSkillCard); // nội dung mới: nhắc lại
            }
        }

        [Fact]
        public void AdminCard_GoesAwayOnceTheSkillPanelWasOpened()
        {
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn.", "Bản 1."));
            using var panel = new SkillsPanelViewModel(sandbox.Library(admin), new InlineUiDispatcher(), new SkillsPanelViewModelTests.FakeDialogs(), new SkillsPanelViewModelTests.RecordingOpener(), null);
            using ChatViewModel vm = Chat(panel, new MemoryFirstRunStore());

            vm.IsSkillsPanelOpen = true;
            vm.IsSkillsPanelOpen = false;
            Assert.False(vm.ShowAdminSkillCard);
            Assert.True(panel.HasAdminCard);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AdminCard_ShownAgain_WhenTheSameSkillIsRemovedAndAssignedAgain(bool reviewedInsteadOfRemovedFirst)
        {
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            var skill = new SkillDocument("quy-chuan", "Quy chuẩn.", "Bản 1.");
            admin.Skills.Add(skill);
            SkillLibrary library = sandbox.Library(admin);
            var store = new MemoryFirstRunStore();

            using (var panel = Panel(library))
            using (ChatViewModel vm = Chat(panel, store))
            {
                vm.EnsureAccountChecked();
                if (reviewedInsteadOfRemovedFirst)
                {
                    library.MarkReviewed(library.Skills.Single().Id);
                    Assert.False(vm.ShowAdminSkillCard);
                    Assert.Empty(store.Load());
                }
            }

            // Lần mở sau: skill đã bị gỡ khỏi máy, rồi được gán lại đúng nội dung cũ.
            admin.Skills.Clear();
            library.ForgetAdmin(new[] { "quy-chuan" });
            library.Reload();
            using (var panel = Panel(library))
            using (ChatViewModel vm = Chat(panel, store))
            {
                vm.EnsureAccountChecked();
                Assert.Empty(store.Load());
                admin.Skills.Add(skill);
                library.Reload();
                Assert.True(vm.ShowAdminSkillCard);
                Assert.False(library.Skills.Single().Enabled);
            }
        }

        [Fact]
        public void AdminCard_ArrivingWhileThePaneIsHidden_IsNotCountedAsShown()
        {
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            SkillLibrary library = sandbox.Library(admin);
            var store = new MemoryFirstRunStore();
            using var panel = Panel(library);
            using ChatViewModel vm = Chat(panel, store);
            vm.EnsureAccountChecked();
            vm.NotePaneVisibility(false);

            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn.", "Bản 1."));
            library.Reload();
            Assert.Equal(0, store.Saves); // chưa ai thấy: lần mở Revit sau vẫn nhắc

            vm.NotePaneVisibility(true);
            Assert.True(vm.ShowAdminSkillCard);
            Assert.Single(store.Load());
        }

        [Fact]
        public void AdminCard_ArrivingWhileTheSkillPanelIsOpen_IsRememberedOnceTheCardShows()
        {
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            SkillLibrary library = sandbox.Library(admin);
            var store = new MemoryFirstRunStore();
            using var panel = Panel(library);
            using ChatViewModel vm = Chat(panel, store);
            vm.EnsureAccountChecked();
            vm.IsSkillsPanelOpen = true;
            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn.", "Bản 1."));
            library.Reload();
            Assert.Equal(0, store.Saves);

            vm.IsSkillsPanelOpen = false;
            Assert.True(vm.ShowAdminSkillCard);
            Assert.Single(store.Load());
        }

        [Fact]
        public void Greeting_AppearingWhileThePaneIsHidden_IsNotCountedAsShown()
        {
            var store = new MemoryFirstRunStore();
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            GreetingViewModel greeting = Greeting(store);
            greeting.SetContext("A", true);
            vm.AttachGreeting(greeting);
            greeting.SetContext("A", true);
            vm.EnsureAccountChecked();
            vm.NotePaneVisibility(false);
            greeting.SetContext("B", false);
            Assert.Equal(0, store.Saves);
            vm.NotePaneVisibility(true);
            Assert.Equal(1, store.Saves);
        }

        [Fact]
        public void ThePane_ReportsWhenItIsHidden()
        {
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Contains("ViewModel.NotePaneVisibility(", pane);
        }

        [Fact]
        public void TheAddin_NoLongerAttachesTheStartCard_AndRemembersGreetingAndAdminCard()
        {
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            string code = string.Join("\n", host.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            Assert.DoesNotContain("AttachGettingStarted", code);
            Assert.Contains("SeenMarks(\"greeting.json\")", code);
            Assert.Contains("SeenMarks(\"admin-skill-card.json\")", code);
        }

        private static SkillsPanelViewModel Panel(SkillLibrary library) =>
            new SkillsPanelViewModel(library, new InlineUiDispatcher(), new SkillsPanelViewModelTests.FakeDialogs(), new SkillsPanelViewModelTests.RecordingOpener(), null);

        private static ChatViewModel Chat(SkillsPanelViewModel panel, IFirstRunStore store)
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            vm.AttachSkills(panel);
            vm.AttachAdminCardMemory(store);
            return vm;
        }
    }
}
