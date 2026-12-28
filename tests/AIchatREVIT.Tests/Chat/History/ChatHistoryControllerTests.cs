using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Lịch sử trò chuyện theo từng file dự án trong khung chat (đợt N7): đổi file, đóng / mở lại, nối lại phiên Claude, xoá, tắt,
    /// file chưa lưu, Save As, đổi file khi đang trả lời.
    /// </summary>
    public sealed class ChatHistoryControllerTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly ProjectIdentity _a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
        private readonly ProjectIdentity _b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public void Dispose() => _temp.Dispose();

        private HistoryChat Open(FakeSessionBackend? backend = null, Abstractions? with = null) =>
            new HistoryChat(_temp.Path, backend, with?.Dispatcher, () => _now, with?.Settings);

        [Fact]
        public async Task TwoFiles_KeepSeparateConversations_AndSeparateClaudeSessions()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ tường nhà A");
            revit.History.ActivateDocument(_b);
            Assert.DoesNotContain(revit.Shown, t => t.Contains("nhà A"));
            await revit.SayAsync("vẽ trục nhà B");
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("thêm cửa nhà A");

            Assert.Equal(new[] { "U:vẽ tường nhà A", "A:Đã nghe: vẽ tường nhà A", "U:thêm cửa nhà A", "A:Đã nghe: thêm cửa nhà A" }, revit.Saved(_a));
            Assert.Equal(new[] { "U:vẽ trục nhà B", "A:Đã nghe: vẽ trục nhà B" }, revit.Saved(_b));

            // Lượt 1 (A) mở phiên 1, lượt 2 (B) mở phiên 2, lượt 3 (A) nối lại phiên 1.
            Assert.Equal(new string?[] { null, null, "phien-1" }, revit.Backend.ResumedWith);
            Assert.Equal("phien-1", revit.Record(_a).SessionId);
            Assert.Equal("phien-2", revit.Record(_b).SessionId);
        }

        [Fact]
        public async Task CloseAndReopenRevit_ShowsHistory_AndResumesTheSameSession()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ 4 tường");
            first.History.Flush();

            var backend = new FakeSessionBackend();
            HistoryChat second = Open(backend);
            Assert.Null(backend.CurrentSessionId);
            second.History.ActivateDocument(Docs.File("doc:77", @"c:/du an/nha a.rvt"));

            Assert.Equal(ChatTexts.HistoryRestored("nha a.rvt", 2), second.Shown[0].Substring(2));
            Assert.Equal(new[] { "U:vẽ 4 tường", "A:Đã nghe: vẽ 4 tường" }, second.Shown.Skip(1));
            Assert.Equal("phien-1", backend.CurrentSessionId);

            await second.SayAsync("thêm cửa");
            Assert.Equal("phien-1", Assert.Single(backend.ResumedWith));

            // Tin của chính phần lịch sử (dòng "Lịch sử đã lưu…") không bị lưu lại.
            Assert.Equal(4, second.Saved(_a).Count);
        }

        [Fact]
        public async Task AddinUpdated_DoesNotResume_AndSaysSoInOneLine()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ 4 tường");

            var updated = new FakeSessionBackend("ma-noi-lai-2");
            HistoryChat second = Open(updated);
            second.History.ActivateDocument(_a);

            Assert.Null(updated.CurrentSessionId);
            Assert.Equal("S:" + ChatTexts.HistoryNotResumedUpdated, second.Shown.Last());
            Assert.Contains("U:vẽ 4 tường", second.Shown);
            await second.SayAsync("tiếp");
            Assert.Null(Assert.Single(updated.ResumedWith));
            Assert.Equal("phien-1", second.Record(_a).SessionId); // phiên mới của bản mới
            Assert.Equal("ma-noi-lai-2", second.Record(_a).SessionCode);
        }

        [Fact]
        public async Task OldSession_IsNotResumed()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("vẽ 4 tường");

            // Mở lại sau 20 ngày (lịch sử còn), nhưng phiên Claude dùng lần cuối 31 ngày trước.
            ChatHistoryRecord record = first.Record(_a);
            record.SessionAt = _now.AddDays(-(HistoryLimits.HistoryKeepDays + 1));
            first.Store.Save(_a.HistoryCode!, record);

            var backend = new FakeSessionBackend();
            HistoryChat second = Open(backend);
            second.History.ActivateDocument(_a);
            Assert.Null(backend.CurrentSessionId);
            Assert.Equal("S:" + ChatTexts.HistoryNotResumedOld, second.Shown.Last());
        }

        [Fact]
        public async Task NewConversation_ClearsTheScreen_AndKeepsTheOldOneInTheFilesList()
        {
            // Đợt UX 2, đợt C (U16): trước đây "Cuộc trò chuyện mới" xoá lịch sử của file; nay cất cuộc cũ vào danh sách các cuộc của file
            // (mở lại, xuất, xoá từng cuộc). Màn hình và phiên Claude vẫn về trống như cũ; muốn xoá hẳn thì "Xoá lịch sử của file này".
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("vẽ");
            Assert.True(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));

            revit.Chat.NewConversation();

            Assert.Empty(revit.Shown);
            Assert.True(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
            Assert.Empty(revit.Record(_a).Messages);
            Assert.Single(revit.Record(_a).Archived);
            Assert.Null(revit.Backend.CurrentSessionId);
        }

        [Fact]
        public async Task ClearProject_AsksFirst_ThenDeletesOnlyThatFile()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("a");
            revit.History.ActivateDocument(_b);
            await revit.SayAsync("b");

            revit.Prompts.Answer = false;
            revit.History.ClearProjectCommand.Execute(null);
            Assert.True(File.Exists(revit.Store.PathOf(_b.HistoryCode!)));

            revit.Prompts.Answer = true;
            revit.History.ClearProjectCommand.Execute(null);
            Assert.Equal(new[] { ChatTexts.HistoryClearProjectTitle, ChatTexts.HistoryClearProjectTitle }, revit.Prompts.Asked);
            Assert.False(File.Exists(revit.Store.PathOf(_b.HistoryCode!)));
            Assert.True(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
            Assert.Empty(revit.Shown);
        }

        [Fact]
        public async Task ClearAll_DeletesEveryFile_AndForgetsOtherOpenFiles()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("a");
            revit.History.ActivateDocument(_b);
            await revit.SayAsync("b");

            revit.History.ClearAllCommand.Execute(null);

            Assert.Empty(Directory.GetFiles(revit.Store.Directory, "*.json"));
            revit.History.ActivateDocument(_a);
            Assert.DoesNotContain(revit.Shown, t => t.StartsWith("U:", StringComparison.Ordinal));
            Assert.Null(revit.Backend.CurrentSessionId);
        }

        [Fact]
        public async Task TurnedOff_WritesNothing_ButStillKeepsFilesApartInThisSession()
        {
            var settings = new MemoryChatHistorySettings();
            HistoryChat revit = Open(with: new Abstractions { Settings = settings });
            revit.History.ToggleEnabledCommand.Execute(null);
            Assert.False(settings.Enabled);
            Assert.Equal(ChatTexts.HistoryTurnOn, revit.History.ToggleEnabledText);
            Assert.Equal(ChatTexts.HistoryStateOff, revit.History.StateText);

            revit.History.ActivateDocument(_a);
            await revit.SayAsync("a");
            revit.History.ActivateDocument(_b);
            revit.History.ActivateDocument(_a);
            Assert.Contains("U:a", revit.Shown);
            Assert.False(Directory.Exists(revit.Store.Directory) && Directory.GetFiles(revit.Store.Directory).Length > 0);

            revit.History.ToggleEnabledCommand.Execute(null);
            Assert.True(File.Exists(revit.Store.PathOf(_a.HistoryCode!)));
        }

        [Fact]
        public async Task Switch_IsPersisted_InTheSettingsFile()
        {
            HistoryChat revit = Open();
            revit.History.ToggleEnabledCommand.Execute(null);
            Assert.False(new ChatHistorySettingsFile(_temp.Path).Enabled);

            HistoryChat again = Open();
            again.History.ActivateDocument(_a);
            await again.SayAsync("a");
            Assert.False(File.Exists(again.Store.PathOf(_a.HistoryCode!)));
        }

        [Fact]
        public async Task UnsavedFile_IsKeptInMemory_ThenWrittenOnFirstSave()
        {
            HistoryChat revit = Open();
            ProjectIdentity unsaved = Docs.Unsaved("doc:5");
            revit.History.ActivateDocument(unsaved);
            Assert.Equal(ChatTexts.HistoryStateUnsaved("Project1"), revit.History.StateText);
            await revit.SayAsync("vẽ nhà mới");
            Assert.False(Directory.Exists(revit.Store.Directory) && Directory.GetFiles(revit.Store.Directory).Length > 0);

            ProjectIdentity saved = Docs.File("doc:5", @"C:\Moi\Nha moi.rvt", unsaved.CreationGuid);
            revit.History.DocumentIdentityChanged(saved);

            Assert.Equal(new[] { "U:vẽ nhà mới", "A:Đã nghe: vẽ nhà mới" }, revit.Saved(saved));
            Assert.Equal(ChatTexts.HistoryStateOn("Nha moi.rvt"), revit.History.StateText);

            // Đóng rồi mở lại file đã lưu: lịch sử còn.
            revit.History.CloseDocument("doc:5");
            HistoryChat again = Open();
            again.History.ActivateDocument(Docs.File("doc:9", @"C:\Moi\Nha moi.rvt", unsaved.CreationGuid));
            Assert.Contains("U:vẽ nhà mới", again.Shown);
        }

        [Fact]
        public async Task SaveAs_HistoryFollowsTheNewFile()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("trước khi Save As");

            ProjectIdentity copy = Docs.File("doc:1", @"C:\Du an\Nha A - ban 2.rvt");
            revit.History.ActivateDocument(copy); // cùng tài liệu, danh tính mới
            await revit.SayAsync("sau khi Save As");

            Assert.Equal(4, revit.Saved(copy).Count);
            Assert.Equal(2, revit.Saved(_a).Count); // file cũ giữ lịch sử tới lúc Save As
        }

        [Fact]
        public async Task SamePathButAnotherFile_StartsANewHistory()
        {
            HistoryChat first = Open();
            first.History.ActivateDocument(_a);
            await first.SayAsync("file cũ");

            HistoryChat second = Open();
            second.History.ActivateDocument(Docs.File("doc:3", @"C:\Du an\Nha A.rvt", "6f1c2a3b-0000-4000-8000-0000000000ee"));
            Assert.DoesNotContain(second.Shown, t => t.Contains("file cũ"));
            Assert.Null(second.Backend.CurrentSessionId);
        }

        [Fact]
        public async Task CorruptHistory_IsSkipped_WithOneLine()
        {
            HistoryChat first = Open();
            Directory.CreateDirectory(first.Store.Directory);
            File.WriteAllText(first.Store.PathOf(_a.HistoryCode!), "{hỏng");

            first.History.ActivateDocument(_a);
            Assert.Equal(new[] { "S:" + ChatTexts.HistoryDamaged }, first.Shown);
            Assert.Equal("{hỏng", File.ReadAllText(first.Store.DamagedPathOf(_a.HistoryCode!))); // file hỏng được giữ lại nguyên vẹn

            await first.SayAsync("mới");
            Assert.Equal(new[] { "U:mới", "A:Đã nghe: mới" }, first.Saved(_a));
        }

        [Fact]
        public async Task ClosingAFile_SavesIt_AndShowsNoProject()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            await revit.SayAsync("a");
            revit.History.CloseDocument(_a.RuntimeKey);

            Assert.Null(revit.History.ActiveProject);
            Assert.Empty(revit.Shown);
            Assert.Equal(ChatTexts.HistoryStateNone, revit.History.StateText);
            Assert.Equal(2, revit.Saved(_a).Count);
            Assert.Equal(1, revit.History.ConversationCount); // chỉ còn "chưa mở file nào"
        }

        [Fact]
        public void WelcomeStreamingAndOwnNotices_AreNotSaved_SystemTextIsRedacted()
        {
            HistoryChat revit = Open();
            revit.History.ActivateDocument(_a);
            revit.Chat.Messages.Add(new ChatMessageViewModel(ChatRole.System, "Lỗi đăng nhập của ai-do" + "@" + "vi-du.com, token=abc123" /* email ghép lúc chạy */, isError: true));

            ChatHistoryRecord record = revit.Record(_a);
            ChatHistoryMessage saved = Assert.Single(record.Messages);
            Assert.DoesNotContain("@", saved.Text);
            Assert.DoesNotContain("abc123", saved.Text);
            Assert.True(saved.IsError);
            Assert.NotEmpty(revit.Backend.ModeDescription); // Contains("") luôn đúng: không để test rỗng nghĩa
            Assert.DoesNotContain(record.Messages, m => m.Text.Contains(revit.Backend.ModeDescription));
        }

        [Fact]
        public async Task SwitchingWhileAnswering_WaitsForTheTurnToFinish()
        {
            var dispatcher = new QueuedUiDispatcher();
            var backend = new FakeSessionBackend { Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously) };
            HistoryChat revit = Open(backend, new Abstractions { Dispatcher = dispatcher });
            revit.History.ActivateDocument(_a);
            dispatcher.Pump();

            revit.Chat.InputText = "vẽ dài";
            revit.Chat.Send();
            revit.History.ActivateDocument(_b);
            Assert.Contains("S:" + ChatTexts.HistorySwitchDeferred, revit.Shown);
            Assert.Contains("U:vẽ dài", revit.Shown); // chưa đổi

            backend.Gate.SetResult(true);
            await revit.Chat.CurrentTurn;
            for (int i = 0; i < 5; i++)
            {
                dispatcher.Pump();
            }

            Assert.False(revit.Chat.IsRunning);
            Assert.DoesNotContain(revit.Shown, t => t.Contains("vẽ dài"));
            Assert.Equal(_b.RuntimeKey, revit.History.ActiveProject!.RuntimeKey);
            Assert.Equal(new[] { "U:vẽ dài", "A:Đã nghe: vẽ dài" }, revit.Saved(_a));
        }

        [Fact]
        public async Task StopThenSwitch_KeepsTheStopNoticeInTheRightFile()
        {
            var dispatcher = new QueuedUiDispatcher();
            var backend = new FakeSessionBackend { Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously) };
            HistoryChat revit = Open(backend, new Abstractions { Dispatcher = dispatcher });
            revit.History.ActivateDocument(_a);
            revit.Chat.InputText = "dừng giữa chừng";
            revit.Chat.Send();
            revit.History.ActivateDocument(_b);

            revit.Chat.Stop();
            dispatcher.Pump();
            backend.Gate.SetResult(true);
            await revit.Chat.CurrentTurn;
            dispatcher.Pump();

            Assert.Equal(_b.RuntimeKey, revit.History.ActiveProject!.RuntimeKey);
            Assert.Equal(new[] { "U:dừng giữa chừng", "S:" + ChatTexts.NoticeStoppedEmpty }, revit.Saved(_a));
        }

        [Fact]
        public async Task SaveFailure_IsReportedOnce_AndTheChatKeepsWorking()
        {
            // Dispatcher xếp hàng như WPF (BeginInvoke): việc ghi lịch sử chạy sau sự kiện CollectionChanged. Với dispatcher chạy
            // ngay, câu báo "không lưu được" sẽ thêm vào danh sách tin ngay trong sự kiện đó, mà từ đợt N8 danh sách có hai nơi
            // nghe (lịch sử và phần gợi ý) nên ObservableCollection ném "Cannot change ObservableCollection during a
            // CollectionChanged event" (bước gộp G3). Add-in thật luôn dùng WpfUiDispatcher (BeginInvoke).
            var dispatcher = new QueuedUiDispatcher();
            HistoryChat revit = Open(with: new Abstractions { Dispatcher = dispatcher });
            File.WriteAllText(Path.Combine(_temp.Path, ChatHistoryStore.FolderName), "không phải thư mục");
            revit.History.ActivateDocument(_a);
            dispatcher.Pump();
            foreach (string text in new[] { "1", "2" })
            {
                revit.Chat.InputText = text;
                revit.Chat.Send();
                dispatcher.Pump();
                await revit.Chat.CurrentTurn;
                for (int i = 0; i < 5; i++)
                {
                    dispatcher.Pump();
                }

                Assert.False(revit.Chat.IsRunning);
            }

            Assert.Single(revit.Shown, t => t == "S:" + ChatTexts.HistorySaveFailed);
            Assert.Contains("A:Đã nghe: 2", revit.Shown);
        }

        [Fact]
        public void ActivationBeforeAttach_IsAppliedOnAttach()
        {
            var backend = new FakeSessionBackend();
            var store = new ChatHistoryStore(_temp.Path, () => _now);
            var history = new ChatHistoryController(store, new MemoryChatHistorySettings(), backend);
            history.ActivateDocument(_a);
            var chat = new ChatViewModel(backend, new AIchatREVIT.Chat.Mvvm.InlineUiDispatcher());
            chat.AttachHistory(history);
            Assert.Equal(_a.RuntimeKey, history.ActiveProject!.RuntimeKey);
            Assert.Throws<InvalidOperationException>(() => chat.AttachHistory(history));
        }

        internal sealed class Abstractions
        {
            public AIchatREVIT.Chat.Mvvm.IUiDispatcher? Dispatcher { get; set; }

            public IChatHistorySettings? Settings { get; set; }
        }
    }
}
