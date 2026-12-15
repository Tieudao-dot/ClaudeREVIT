using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Màn hình lần chạy đầu: cơ chế bước (nhớ theo người dùng Windows, đổi phiên bản thì hỏi lại, nhiều bước, file cũ); từ 15/12/2026 bước
    /// đầu là màn hình giới thiệu (không hỏi đồng ý dữ liệu, không chặn gửi). Bọc bên trả lời và thông báo an toàn trong khung chat.
    /// </summary>
    public sealed class FirstRunTests : IDisposable
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aichatrevit-gd4-firstrun-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch (Exception)
            {
                // Thư mục tạm riêng của test.
            }
        }

        // Từ 15/12/2026 màn hình lần chạy đầu không còn bước đồng ý dữ liệu; các test cơ chế bước dùng một bước thử chung.
        private const string StepId = "buoc-thu";

        private static FirstRunStep Privacy(int version = 1) => new FirstRunStep(
            StepId, version, "Bước thử", new[] { "một", "hai", "ba", "bốn", "năm" }, "Đồng ý thử");

        // ----- Trạng thái và nơi nhớ -----

        [Fact]
        public void NewUser_MustAccept_ThenItIsRemembered()
        {
            var store = new MemoryFirstRunStore();
            var state = new FirstRunState(new[] { Privacy() }, store);
            Assert.False(state.IsComplete);
            Assert.Equal(StepId, state.Current!.Id);

            state.Accept(state.Current);
            Assert.True(state.IsComplete);
            Assert.Equal(1, store.Saves);

            // Mở Revit lần sau: không hỏi lại.
            Assert.True(new FirstRunState(new[] { Privacy() }, store).IsComplete);
        }

        [Fact]
        public void NewerWording_AsksAgain()
        {
            var store = new MemoryFirstRunStore();
            var first = new FirstRunState(new[] { Privacy(1) }, store);
            first.Accept(first.Current!);
            Assert.False(new FirstRunState(new[] { Privacy(2) }, store).IsComplete);

            // Bước test giai đoạn 4 đổi luật: add-in cũ hơn đọc file của add-in mới hơn (hoặc file bị sửa tay thành số lớn) thì
            // HỎI LẠI, vì người dùng chưa đọc đúng lời văn đang hiện. Trước đây bản lớn hơn được tính là đã đồng ý.
            var newer = new FirstRunState(new[] { Privacy(2) }, store);
            newer.Accept(newer.Current!);
            Assert.False(new FirstRunState(new[] { Privacy(1) }, store).IsComplete);
        }

        [Theory]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":99}}}")]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":2147483647}}}")]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":0}}}")]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":1.5}}}")]
        [InlineData("{\"accepted\":{\"buoc-thu\":true}}")]
        [InlineData("{\"accepted\":{\"BUOC-THU\":{\"version\":1}}}")]
        [InlineData("{\"accepted\":{\"buoc-khac\":{\"version\":1}}}")]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":1}}")]
        public void HandEditedOrForeignSettingsFile_AsksAgain(string content)
        {
            // Bước test giai đoạn 4: file sửa tay (số phiên bản lạ, mã bước khác kiểu chữ, JSON thiếu ngoặc) không được coi là
            // đã đồng ý lời văn đang hiện.
            var store = new FirstRunFileStore(_dir);
            Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
            File.WriteAllText(store.Path, content);
            Assert.False(new FirstRunState(new[] { Privacy(1) }, store).IsComplete);
        }

        [Fact]
        public void ReadOnlySettingsFile_StillAsksWhenNotAccepted_AndReportsTheFailedSave()
        {
            // File cài đặt chỉ đọc (hoặc thư mục settings là một file): đồng ý vẫn dùng được trong phiên, báo không lưu được,
            // lần sau hỏi lại.
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, FirstRunFileStore.FolderName), "không phải thư mục");
            var store = new FirstRunFileStore(_dir);
            var state = new FirstRunState(new[] { Privacy() }, store);
            Assert.False(state.IsComplete);
            state.Accept(state.Current!);
            Assert.True(state.IsComplete);
            Assert.True(state.LastSaveFailed);
            Assert.False(new FirstRunState(new[] { Privacy() }, new FirstRunFileStore(_dir)).IsComplete);
        }

        [Fact]
        public void OldSettingsFile_WithTheRemovedPrivacyStep_IsReadWithoutErrorAndIgnored()
        {
            // Khách cũ đã đồng ý bước "du-lieu-va-an-toan" (đã bỏ 15/12/2026): file vẫn đọc được, mục đó không cản gì; bước giới thiệu mới hiện một lần.
            var store = new FirstRunFileStore(_dir);
            Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
            File.WriteAllText(store.Path, "{\"accepted\":{\"du-lieu-va-an-toan\":{\"version\":3,\"at\":\"2026-12-10T08:00:00+07:00\"},\"thiet-bi\":{\"version\":1}}}");
            IReadOnlyDictionary<string, int> loaded = store.Load();
            Assert.Equal(3, loaded["du-lieu-va-an-toan"]);

            var intro = new FirstRunStep(FirstRunTexts.IntroStepId, FirstRunTexts.IntroVersion, AddinInfo.ProductName, AddinInfo.IntroLines(null, "26.12.3"), FirstRunTexts.IntroAccept);
            var state = new FirstRunState(new[] { intro }, store);
            Assert.False(state.IsComplete); // máy cũ cũng thấy màn hình giới thiệu một lần
            state.Accept(intro);
            Assert.True(new FirstRunState(new[] { intro }, new FirstRunFileStore(_dir)).IsComplete);
            Assert.Equal(1, new FirstRunFileStore(_dir).Load()["thiet-bi"]); // bước thiết bị đã đồng ý không mất
        }

        [Fact]
        public void IntroScreen_ShowsTheProductInfo_AndSaysNothingAboutData()
        {
            var intro = new FirstRunStep(FirstRunTexts.IntroStepId, FirstRunTexts.IntroVersion, AddinInfo.ProductName, AddinInfo.IntroLines(null, "26.12.3"), FirstRunTexts.IntroAccept);
            var vm = new FirstRunViewModel(new FirstRunState(new[] { intro }, new MemoryFirstRunStore()));
            Assert.True(vm.IsVisible);
            Assert.Equal("AIchatREVIT", vm.Title);
            Assert.Equal("Bắt đầu", vm.AcceptText);
            Assert.Equal(string.Empty, vm.Footer); // không có câu "chưa đồng ý thì chưa gửi được"
            string all = string.Join("\n", new[] { FirstRunTexts.ScreenTitle, vm.Title, vm.AcceptText, vm.AcceptToolTip, vm.Footer }.Concat(vm.Paragraphs));
            Assert.Contains("Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói tự nhiên.", all);
            Assert.Contains("Mr. Truong", all);
            Assert.Contains("0344644415", all);
            Assert.Contains("Phiên bản đang cài: 26.12.3", all);
            foreach (string forbidden in new[] { "Anthropic", "dữ liệu", "đồng ý", "quyền riêng tư", "nhật ký" })
            {
                Assert.DoesNotContain(forbidden, all, StringComparison.OrdinalIgnoreCase);
            }

            vm.Accept();
            Assert.False(vm.IsVisible);
        }

        [Fact]
        public void IntroScreen_DoesNotBlockSending_EvenBeforeStartIsPressed()
        {
            // Bản thử (không nối máy chủ quản lý): chỉ có bước giới thiệu; bên trả lời luôn được gọi, màn hình giới thiệu không chặn gửi.
            var inner = new CountingBackend();
            var guarded = new GuardedChatBackend(inner, () => true);
            guarded.RunTurnAsync(new ChatTurnRequest("vẽ tường"), new RecordingSink(), CancellationToken.None).GetAwaiter().GetResult();
            Assert.Equal(1, inner.Turns);
        }

        [Fact]
        public void Steps_AreDoneInOrder_LaterStepsCanBeAdded()
        {
            // Phần quản lý thiết bị sẽ thêm bước kích hoạt vào cùng màn hình.
            var activation = new FirstRunStep("kich-hoat", 1, "Kích hoạt", new[] { "Nhập key." }, "Gửi");
            var store = new MemoryFirstRunStore();
            var state = new FirstRunState(new[] { Privacy(), activation }, store);

            state.Accept(activation); // không nhảy cóc
            Assert.Equal(StepId, state.Current!.Id);
            state.Accept(state.Current);
            Assert.Same(activation, state.Current);
            state.Accept(activation);
            Assert.True(state.IsComplete);

            // Người đã đồng ý bước đầu ở bản cũ chỉ phải làm bước mới.
            var later = new FirstRunState(new[] { Privacy(), new FirstRunStep("buoc-moi", 1, "Mới", new string[0], "OK") }, store);
            Assert.Equal("buoc-moi", later.Current!.Id);
        }

        [Fact]
        public void DuplicateStepIds_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => new FirstRunState(new[] { Privacy(), Privacy() }, new MemoryFirstRunStore()));
        }

        [Fact]
        public void FileStore_RoundTrips_InTheAddinSettingsFolder_WithoutTempFiles()
        {
            var store = new FirstRunFileStore(_dir);
            Assert.Equal(Path.Combine(_dir, "settings", "first-run.json"), store.Path);
            Assert.Empty(store.Load());

            var state = new FirstRunState(new[] { Privacy() }, store);
            state.Accept(state.Current!);
            state = new FirstRunState(new[] { Privacy() }, new FirstRunFileStore(_dir));
            Assert.True(state.IsComplete);

            string json = File.ReadAllText(store.Path);
            Assert.Contains("\"" + StepId + "\"", json);
            Assert.Contains("\"version\":1", json);
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(store.Path)!, "*.tmp"));

            // Lưu lần nữa (ghi đè) vẫn sạch.
            store.Save(new Dictionary<string, int> { [StepId] = 3 });
            Assert.Equal(3, store.Load()[StepId]);
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(store.Path)!));
        }

        [Theory]
        [InlineData("")]
        [InlineData("không phải JSON")]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":\"1\"}}}")]
        [InlineData("{\"accepted\":{\"buoc-thu\":{\"version\":-5}}}")]
        [InlineData("{\"accepted\":[1,2]}")]
        public void BrokenSettingsFile_MeansNotAccepted(string content)
        {
            var store = new FirstRunFileStore(_dir);
            Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
            File.WriteAllText(store.Path, content);
            Assert.False(new FirstRunState(new[] { Privacy() }, store).IsComplete);
        }

        [Fact]
        public void SaveFailure_StillLetsTheUserChatThisSession_AndSaysSo()
        {
            var store = new MemoryFirstRunStore { FailSaves = true };
            var state = new FirstRunState(new[] { Privacy() }, store);
            var vm = new FirstRunViewModel(state);
            vm.AcceptCommand.Execute(null);
            Assert.True(state.IsComplete);
            Assert.True(state.LastSaveFailed);
            Assert.Equal(FirstRunTexts.SaveFailed, vm.Notice);
            Assert.False(new FirstRunState(new[] { Privacy() }, store).IsComplete);
        }

        // ----- View model -----

        [Fact]
        public void ViewModel_ShowsTheCurrentStep_AndHidesWhenDone()
        {
            var state = new FirstRunState(new[] { Privacy() }, new MemoryFirstRunStore());
            var vm = new FirstRunViewModel(state);
            var changed = new List<string?>();
            vm.PropertyChanged += (s, e) => changed.Add(e.PropertyName);

            Assert.True(vm.IsVisible);
            Assert.Equal("Bước thử", vm.Title);
            Assert.Equal("Đồng ý thử", vm.AcceptText);
            Assert.Equal(string.Empty, vm.StepCounter);
            Assert.True(vm.Paragraphs.Count >= 5);
            Assert.True(vm.AcceptCommand.CanExecute(null));

            vm.AcceptCommand.Execute(null);
            Assert.False(vm.IsVisible);
            Assert.Contains(nameof(FirstRunViewModel.IsVisible), changed);
            Assert.False(vm.AcceptCommand.CanExecute(null));
            Assert.Null(vm.Notice);
        }

        [Fact]
        public void ViewModel_CountsSteps_WhenThereAreSeveral()
        {
            var state = new FirstRunState(new[] { Privacy(), new FirstRunStep("kich-hoat", 1, "Kích hoạt", new string[0], "Gửi") }, new MemoryFirstRunStore());
            var vm = new FirstRunViewModel(state);
            Assert.Equal("Bước 1/2", vm.StepCounter);
            vm.Accept();
            Assert.Equal("Bước 2/2", vm.StepCounter);
            Assert.Equal("Kích hoạt", vm.Title);
        }

        // ----- Không gửi gì khi chưa đồng ý -----

        [Fact]
        public async Task ChatBeforeAccepting_SendsNothing_AndExplains()
        {
            var state = new FirstRunState(new[] { Privacy() }, new MemoryFirstRunStore());
            var inner = new CountingBackend();
            var vm = new ChatViewModel(new GuardedChatBackend(inner, () => state.IsComplete), new InlineUiDispatcher());

            vm.InputText = "vẽ tường";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.Equal(0, inner.Turns);
            ChatMessageViewModel last = vm.Messages.Last();
            Assert.True(last.IsError);
            Assert.Contains(FirstRunTexts.MustAcceptFirst, last.Text);

            state.Accept(state.Current!);
            vm.InputText = "vẽ tường";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.Equal(1, inner.Turns);
        }

        [Fact]
        public async Task GuardThatThrows_CountsAsNotAccepted()
        {
            var inner = new CountingBackend();
            var guarded = new GuardedChatBackend(inner, () => throw new InvalidOperationException("hỏng"));
            await Assert.ThrowsAsync<ChatBackendException>(() => guarded.RunTurnAsync(new ChatTurnRequest("x"), new RecordingSink(), CancellationToken.None));
            Assert.Equal(0, inner.Turns);
        }

        // ----- Thông báo an toàn trong khung chat -----

        [Fact]
        public async Task Notices_DuringATurn_AreShownAtOnce_OthersWaitForTheNextTurn()
        {
            var hub = new ChatNoticeHub();
            var inner = new CountingBackend { During = () => hub.Post("Revit đang bận") };
            var guarded = new GuardedChatBackend(inner, () => true, hub);

            hub.Post("báo trước lượt");
            var sink = new RecordingSink();
            await guarded.RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);
            Assert.Equal(new[] { "báo trước lượt", "Revit đang bận" }, sink.Notices);

            // Sau lượt: không ai nghe, giữ lại cho lượt sau (và chỉ một lần).
            hub.Post("chạy xong muộn");
            inner.During = null;
            var next = new RecordingSink();
            await guarded.RunTurnAsync(new ChatTurnRequest("y"), next, CancellationToken.None);
            Assert.Equal(new[] { "chạy xong muộn" }, next.Notices);
            var third = new RecordingSink();
            await guarded.RunTurnAsync(new ChatTurnRequest("z"), third, CancellationToken.None);
            Assert.Empty(third.Notices);
        }

        [Fact]
        public async Task LastingCondition_IsShownAtEveryTurn_UntilCleared()
        {
            var hub = new ChatNoticeHub();
            var guarded = new GuardedChatBackend(new CountingBackend(), () => true, hub);
            hub.SetCondition("mcp", "Kết nối đã dừng");
            for (int i = 0; i < 2; i++)
            {
                var sink = new RecordingSink();
                await guarded.RunTurnAsync(new ChatTurnRequest("x"), sink, CancellationToken.None);
                Assert.Equal(new[] { "Kết nối đã dừng" }, sink.Notices);
            }

            hub.SetCondition("mcp", null);
            var cleared = new RecordingSink();
            await guarded.RunTurnAsync(new ChatTurnRequest("x"), cleared, CancellationToken.None);
            Assert.Empty(cleared.Notices);
        }

        [Fact]
        public void Hub_KeepsOnlyAFewPendingNotices()
        {
            var hub = new ChatNoticeHub();
            for (int i = 0; i < 20; i++)
            {
                hub.Post("tin " + i);
            }

            IReadOnlyList<string> pending = hub.TakeTurnStartNotices();
            Assert.Equal(ChatNoticeHub.MaxPending, pending.Count);
            Assert.Equal("tin 19", pending.Last());
            Assert.Empty(hub.TakeTurnStartNotices());
        }

        private static async Task WaitAsync(Task task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(Timeout));
            Assert.Same(task, finished);
            await task;
        }

        private sealed class CountingBackend : IChatBackend
        {
            private int _turns;

            public int Turns => Volatile.Read(ref _turns);

            public Action? During { get; set; }

            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref _turns);
                During?.Invoke();
                sink.AppendText("ok");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class RecordingSink : IChatTurnSink
        {
            public List<string> Notices { get; } = new List<string>();

            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text) => Notices.Add(text);

            public void ReportCompleted(string summary)
            {
            }
        }
    }
}
