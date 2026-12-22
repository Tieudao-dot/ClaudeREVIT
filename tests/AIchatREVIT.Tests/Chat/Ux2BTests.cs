using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Selection;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Đợt UX 2, đợt B (15/12/2026): U1 hàng chờ tin nhắn, U2 nhãn "Đang chọn", U4 thẻ "Đã tạo", U9 thẻ "Bắt đầu", U10 câu mẫu có chỗ trống và "Câu của tôi",
    /// U11 "Việc đã làm"; cộng ba điểm chủ dự án chốt thêm (bỏ dòng "Đang dùng skill vẽ", "Cuộc trò chuyện mới" hỏi lại khi đang chạy, Esc chỉ đóng bảng).
    /// Test view model và luật, không WPF, không Revit, không Claude Code thật.
    /// </summary>
    public sealed class Ux2BTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan CallLimit = TimeSpan.FromSeconds(30);

        private static async Task Done(Task task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(Wait)));
            await task;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Bên trả lời: mỗi lượt chờ tới khi test thả; ghi lại lời gửi.</summary>
        private sealed class TurnBackend : IChatBackend
        {
            private readonly object _gate = new object();
            private readonly SemaphoreSlim _arrived = new SemaphoreSlim(0);
            private readonly List<TaskCompletionSource<bool>> _gates = new List<TaskCompletionSource<bool>>();

            public List<string> Requests { get; } = new List<string>();

            public IChatTurnSink? Sink { get; private set; }

            /// <summary>Lượt thứ i ném lỗi (ChatBackendException) khi được thả.</summary>
            public HashSet<int> FailTurns { get; } = new HashSet<int>();

            public string ModeDescription => "test";

            public int Calls
            {
                get
                {
                    lock (_gate)
                    {
                        return Requests.Count;
                    }
                }
            }

            public void ResetConversation()
            {
            }

            /// <summary>Chờ tới khi bên trả lời đã nhận ít nhất <paramref name="turns"/> lượt (lượt chạy trên luồng nền). Chờ bất đồng bộ theo tín hiệu: chặn luồng ở đây thì
            /// lượt vừa Task.Run vào hàng đợi riêng của luồng này có thể không được chạy khi thread pool bận.</summary>
            public async Task WaitCalls(int turns)
            {
                var waited = System.Diagnostics.Stopwatch.StartNew();
                while (Calls < turns)
                {
                    TimeSpan left = CallLimit - waited.Elapsed;
                    if (left <= TimeSpan.Zero || !await _arrived.WaitAsync(left))
                    {
                        break;
                    }
                }

                Assert.True(Calls >= turns, "Bên trả lời chưa nhận đủ lượt.");
            }

            public void Release(int turn)
            {
                lock (_gate)
                {
                    while (_gates.Count <= turn)
                    {
                        _gates.Add(new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
                    }

                    _gates[turn].TrySetResult(true);
                }
            }

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                TaskCompletionSource<bool> gate;
                int index;
                lock (_gate)
                {
                    index = Requests.Count;
                    Requests.Add(request.Text);
                    Sink = sink;
                    while (_gates.Count <= index)
                    {
                        _gates.Add(new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
                    }

                    gate = _gates[index];
                }

                _arrived.Release();
                await Task.WhenAny(gate.Task, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (FailTurns.Contains(index))
                {
                    throw new ChatBackendException("Lỗi thử.");
                }

                sink.AppendText("ok");
            }
        }

        private sealed class Prompts : IChatPrompts
        {
            public bool Answer { get; set; }

            public int Asked { get; private set; }

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Asked++;
                return Answer;
            }
        }

        private static ChatViewModel NewChat(IChatBackend backend, IChatPrompts? prompts = null, IAccountService? account = null) =>
            new ChatViewModel(backend, new InlineUiDispatcher(), account, prompts);

        private static async Task<ChatViewModel> StartRunning(TurnBackend backend, IChatPrompts? prompts = null)
        {
            ChatViewModel chat = NewChat(backend, prompts);
            chat.InputText = "việc dài";
            chat.Send();
            Assert.True(chat.IsRunning);
            await backend.WaitCalls(1);
            return chat;
        }

        // ================================================================ U1: hàng chờ tin nhắn

        [Fact]
        public async Task Queue_WhileRunning_HoldsOneMessage_AndSendsItWhenTheTurnEnds()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                chat.InputText = "nhớ làm cả cửa sổ";
                Assert.True(chat.CanQueue);
                Assert.True(chat.SendCommand.CanExecute(null));
                chat.SendCommand.Execute(null);

                Assert.True(chat.HasQueuedMessage);
                Assert.Equal(ChatTexts.QueuedChip("nhớ làm cả cửa sổ"), chat.QueuedChipText);
                Assert.Equal(string.Empty, chat.InputText);
                Assert.Equal(1, backend.Calls); // chưa gửi: lượt đầu còn chạy

                // Chỉ một tin chờ: tin thứ hai không được nhận, chữ vẫn ở ô nhập.
                chat.InputText = "tin thứ hai";
                Assert.False(chat.CanQueue);
                chat.Send();
                Assert.Equal("tin thứ hai", chat.InputText);
                Assert.Equal(ChatTexts.QueueAlreadyFull, chat.PromptNotice);
                Assert.Equal(1, Ux2BLimits.QueueMaxMessages);

                Task first = chat.CurrentTurn; // lấy trước khi thả: thả xong là tin chờ có thể đã mở lượt mới
                backend.Release(0);
                await Done(first);
                await backend.WaitCalls(2);
                Assert.Equal(2, backend.Calls);
                Assert.Equal("nhớ làm cả cửa sổ", backend.Requests[1]);
                Assert.False(chat.HasQueuedMessage);
                Assert.Contains(chat.Messages, m => m.Role == ChatRole.User && m.Text == "nhớ làm cả cửa sổ");
                backend.Release(1);
                await Done(chat.CurrentTurn);
            }
        }

        [Fact]
        public void Queue_NeedsText_AndTheButtonShowsOnlyWhileRunning()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = NewChat(backend))
            {
                Assert.False(chat.ShowQueueButton);
                chat.InputText = "x";
                chat.Send();
                Assert.True(chat.ShowQueueButton);
                Assert.False(chat.CanQueue); // ô nhập trống
                chat.Send(); // không có gì để xếp
                Assert.False(chat.HasQueuedMessage);
                backend.Release(0);
            }
        }

        [Fact]
        public async Task Queue_Stop_DropsTheQueuedMessage_AndGivesTheTextBack()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                chat.InputText = "gửi sau";
                chat.Send();
                Assert.True(chat.HasQueuedMessage);

                chat.Stop();

                Assert.False(chat.HasQueuedMessage);
                Assert.Equal("gửi sau", chat.InputText);
                Assert.Equal(ChatTexts.QueueDroppedAfterStop, chat.PromptNotice);
                await Task.Delay(30);
                Assert.Equal(1, backend.Calls); // Dừng không bao giờ làm tin chờ tự gửi
            }
        }

        [Fact]
        public async Task Queue_AnErrorTurn_DoesNotSendTheQueuedMessage()
        {
            var backend = new TurnBackend();
            backend.FailTurns.Add(0);
            using (ChatViewModel chat = await StartRunning(backend))
            {
                chat.InputText = "gửi sau";
                chat.Send();
                backend.Release(0);
                await Done(chat.CurrentTurn);

                Assert.Equal(1, backend.Calls);
                Assert.False(chat.HasQueuedMessage);
                Assert.Equal("gửi sau", chat.InputText);
                Assert.Equal(ChatTexts.QueueDroppedAfterError, chat.PromptNotice);
            }
        }

        [Fact]
        public async Task Queue_NewConversation_AndRemove_ClearIt()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend, new Prompts { Answer = true }))
            {
                chat.InputText = "một";
                chat.Send();
                Assert.True(chat.CancelQueuedCommand.CanExecute(null));
                chat.CancelQueuedCommand.Execute(null);
                Assert.False(chat.HasQueuedMessage);
                Assert.Equal("một", chat.InputText); // nút Bỏ trả chữ về ô nhập

                chat.Send();
                Assert.True(chat.HasQueuedMessage);
                chat.NewConversation();
                Assert.False(chat.HasQueuedMessage);
            }
        }

        [Fact]
        public async Task Queue_ExpiresAfterTenMinutes_AndGivesTheTextBack()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                DateTimeOffset now = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
                chat.QueueClock = () => now;
                chat.InputText = "gửi sau";
                chat.Send();
                Assert.Equal(TimeSpan.FromMinutes(10), Ux2BLimits.QueueExpiry);

                now = now.AddMinutes(9).AddSeconds(59);
                chat.ExpireQueuedIfDue();
                Assert.True(chat.HasQueuedMessage);

                now = now.AddSeconds(1);
                chat.ExpireQueuedIfDue();
                Assert.False(chat.HasQueuedMessage);
                Assert.Equal("gửi sau", chat.InputText);
                Assert.Equal(ChatTexts.QueueExpired, chat.PromptNotice);
            }
        }

        [Fact]
        public async Task Queue_WhenTheMachineGetsLocked_ReturnsTheTextInsteadOfSending()
        {
            var backend = new TurnBackend();
            var prompts = new Prompts();
            using (ChatViewModel chat = await StartRunning(backend, prompts))
            {
                chat.InputText = "gửi sau";
                chat.Send();
                // Còn thẻ xác nhận / đang hoàn tác thì tin chờ không gửi: mô phỏng bằng cách khoá ô nhập qua thiết bị không có; dùng Dispose-free đường thẻ.
                chat.AttachApproval(new AIchatREVIT.Chat.Safety.ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero));
                Task<ApprovalResponse>? answer = chat.Approval!.Present(
                    new ApprovalRequest(string.Empty, "Xoá?", "c", new string[0], new[] { "Đồng ý", "Không" }, declineIndex: 1), CancellationToken.None);
                Assert.NotNull(answer);
                backend.Release(0);
                await Done(chat.CurrentTurn);

                Assert.Equal(1, backend.Calls);
                Assert.Equal("gửi sau", chat.InputText);
                Assert.Equal(ChatTexts.QueueNotSent, chat.PromptNotice);
                chat.Approval.Choose(1);
            }
        }

        [Fact]
        public async Task HelpCommand_WorksEvenWhileClaudeIsRunning_AndIsNeverQueued()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                chat.InputText = "/giup";
                chat.Send();
                Assert.True(chat.Help.IsOpen);
                Assert.False(chat.HasQueuedMessage);
                Assert.Equal(1, backend.Calls);
            }
        }

        // ================================================================ ba điểm chủ dự án chốt thêm

        [Fact]
        public async Task NewConversationButton_WhileRunning_AsksFirst_AndOnlyDoesItOnYes()
        {
            var prompts = new Prompts { Answer = false };
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend, prompts))
            {
                int messages = chat.Messages.Count;
                chat.NewConversationCommand.Execute(null);
                Assert.Equal(1, prompts.Asked);
                Assert.True(chat.IsRunning);
                Assert.Equal(messages, chat.Messages.Count);

                prompts.Answer = true;
                chat.NewConversationCommand.Execute(null);
                Assert.Equal(2, prompts.Asked);
                Assert.False(chat.IsRunning);
            }
        }

        [Fact]
        public void NewConversationButton_WhenIdle_DoesNotAsk()
        {
            var prompts = new Prompts { Answer = false };
            using (ChatViewModel chat = NewChat(new TurnBackend(), prompts))
            {
                chat.NewConversationCommand.Execute(null);
                Assert.Equal(0, prompts.Asked);
            }
        }

        [Fact]
        public async Task NewConversationButton_WhileRunningWithNoPromptHost_DoesNothing()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend, prompts: null))
            {
                chat.NewConversationCommand.Execute(null);
                Assert.True(chat.IsRunning);
            }
        }

        [Fact]
        public async Task Escape_WithSettingsOrHelpOpen_OnlyClosesThePanel_AndNeverStopsTheTurn()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                chat.Settings.IsOpen = true;
                Assert.True(chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, inputFocused: true, suggestionOpen: false));
                Assert.False(chat.Settings.IsOpen);
                Assert.True(chat.IsRunning);

                chat.Help.IsOpen = true;
                Assert.True(chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, true, false));
                Assert.False(chat.Help.IsOpen);
                Assert.True(chat.IsRunning);

                // Hết bảng mở: Esc lại là Dừng như đợt A.
                Assert.True(chat.HandleShortcut(ChatShortcutKey.Escape, false, false, false, true, false));
                Assert.False(chat.IsRunning);
            }
        }

        [Fact]
        public void ShortcutRule_NeverStopsWhileAPanelIsOpen()
        {
            Assert.Equal(ChatShortcutAction.StopTurn, ChatShortcuts.Decide(ChatShortcutKey.Escape, false, false, false, true, true, true, false, false, false));
            Assert.Equal(ChatShortcutAction.None, ChatShortcuts.Decide(ChatShortcutKey.Escape, false, false, false, true, true, true, false, false, true));
        }

        [Fact]
        public void TheOldUsingSkillNotice_IsGone()
        {
            string source = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "ViewModels", "ChatViewModel.cs"));
            Assert.DoesNotContain("UsingSkill", source);
            Assert.DoesNotContain("Đang dùng skill vẽ", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "SkillTexts.cs")));
        }

        // ================================================================ U2: nhãn "Đang chọn"

        private static SelectionSnapshot Walls(int count, bool withIds = true) =>
            new SelectionSnapshot(count, new[] { new KeyValuePair<string, int>("tường", count) }, withIds ? Enumerable.Range(1, count).Select(i => (long)i * 10).ToList() : new List<long>());

        [Fact]
        public async Task SelectionChip_DefaultsToNotSending_AndOnlyTheClickedMessageCarriesIt()
        {
            var backend = new TurnBackend();
            var selection = new SelectionTracker();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.AttachSelection(selection);
                Assert.False(chat.ShowSelectionChip);

                selection.Set(Walls(3));
                Assert.True(chat.ShowSelectionChip);
                Assert.False(chat.UseSelectionForNextMessage);
                Assert.Equal(ChatTexts.SelectionChipOff("3 phần tử: 3 tường"), chat.SelectionChipText);

                // Mặc định: tin đi không có bối cảnh.
                chat.InputText = "làm cao hơn";
                chat.Send();
                await backend.WaitCalls(1);
                Assert.Equal("làm cao hơn", backend.Requests[0]);
                backend.Release(0);
                await Done(chat.CurrentTurn);

                // Bấm nhãn: chỉ tin kế tiếp kèm phần chọn; khung chat vẫn hiện đúng câu khách gõ.
                chat.ToggleSelectionCommand.Execute(null);
                Assert.True(chat.UseSelectionForNextMessage);
                chat.InputText = "làm cao hơn";
                chat.Send();
                await backend.WaitCalls(2);
                Assert.Contains("10, 20, 30", backend.Requests[1]);
                Assert.EndsWith("làm cao hơn", backend.Requests[1]);
                Assert.Equal("làm cao hơn", chat.Messages.Last(m => m.Role == ChatRole.User).Text);
                Assert.False(chat.UseSelectionForNextMessage); // gửi xong là về mặc định
                backend.Release(1);
                await Done(chat.CurrentTurn);

                chat.InputText = "lần nữa";
                chat.Send();
                await backend.WaitCalls(3);
                Assert.Equal("lần nữa", backend.Requests[2]);
                backend.Release(2);
                await Done(chat.CurrentTurn);
            }
        }

        [Fact]
        public async Task SelectionChip_MoreThanTheIdLimit_SendsOnlyTheCount()
        {
            Assert.Equal(200, Ux2BLimits.SelectionMaxIds);
            var backend = new TurnBackend();
            var selection = new SelectionTracker();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.AttachSelection(selection);
                selection.Set(Walls(500, withIds: false)); // add-in không đưa mã khi quá giới hạn
                chat.ToggleSelectionCommand.Execute(null);
                chat.InputText = "xoá";
                chat.Send();
                await backend.WaitCalls(1);
                string sent = backend.Requests[0];
                Assert.Contains("500 phần tử", sent);
                Assert.DoesNotContain("Mã các phần tử", sent);
                backend.Release(0);
            }
        }

        [Fact]
        public void SelectionChip_ClearingTheSelection_HidesItAndResetsTheToggle()
        {
            var selection = new SelectionTracker();
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachSelection(selection);
                selection.Set(Walls(2));
                chat.ToggleSelectionCommand.Execute(null);
                Assert.True(chat.UseSelectionForNextMessage);
                selection.Set(SelectionSnapshot.Empty);
                Assert.False(chat.ShowSelectionChip);
                selection.Set(Walls(1));
                Assert.False(chat.UseSelectionForNextMessage);
            }
        }

        [Fact]
        public async Task SelectionChip_QueuedMessage_KeepsTheSelectionTakenWhenQueued()
        {
            var backend = new TurnBackend();
            var selection = new SelectionTracker();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                chat.AttachSelection(selection);
                selection.Set(Walls(1));
                chat.ToggleSelectionCommand.Execute(null);
                chat.InputText = "cao thêm";
                chat.Send(); // xếp hàng: phần chọn tính lúc này
                selection.Set(Walls(2)); // đổi chọn sau đó không làm đổi bối cảnh tin chờ
                backend.Release(0);
                await backend.WaitCalls(2);
                Assert.Contains("Mã các phần tử đang chọn: 10.", backend.Requests[1]);
                Assert.DoesNotContain("20", backend.Requests[1]);
                backend.Release(1);
            }
        }

        [Fact]
        public void SelectionSuggestions_FollowTheSelection()
        {
            var selection = new SelectionTracker();
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachSelection(selection);
                Assert.DoesNotContain(chat.PromptSuggestions, p => p.Text == ChatTexts.SuggestSelectionWallHeight);
                selection.Set(Walls(2));
                Assert.Equal(ChatTexts.SuggestSelectionWallHeight, chat.PromptSuggestions[0].Text);
                selection.Set(new SelectionSnapshot(1, new[] { new KeyValuePair<string, int>("cột", 1) }, new long[] { 5 }));
                Assert.Equal(ChatTexts.SuggestSelectionWhat, chat.PromptSuggestions[0].Text);
                Assert.DoesNotContain(chat.PromptSuggestions, p => p.Text == ChatTexts.SuggestSelectionWallHeight);
                selection.Set(SelectionSnapshot.Empty);
                Assert.DoesNotContain(chat.PromptSuggestions, p => p.Text == ChatTexts.SuggestSelectionWhat);
            }
        }

        [Fact]
        public void CategoryNames_UseVietnameseWords_AndFallBackToTheRevitName()
        {
            Assert.Equal("tường", CategoryNames.Vietnamese("OST_Walls", "Walls"));
            Assert.Equal("cửa đi", CategoryNames.Vietnamese("OST_Doors", "Doors"));
            Assert.Equal("kitchen", CategoryNames.Vietnamese(null, "Kitchen"));
            Assert.Equal("phần tử khác", CategoryNames.Vietnamese(null, null));
            IReadOnlyList<KeyValuePair<string, int>> grouped = CategoryNames.Group(new[]
            {
                new KeyValuePair<string, int>("sàn", 1), new KeyValuePair<string, int>("tường", 1), new KeyValuePair<string, int>("tường", 1),
            });
            Assert.Equal("tường", grouped[0].Key);
            Assert.Equal(2, grouped[0].Value);
        }

        // ================================================================ U4: thẻ "Đã tạo"

        private sealed class FakeCreatedHost : ICreatedElementsHost
        {
            public CreatedSummary? Summary { get; set; }

            public List<(IReadOnlyList<long> Ids, bool Zoom)> Shown { get; } = new List<(IReadOnlyList<long>, bool)>();

            public Func<ElementViewResult>? Answer { get; set; }

            public string? DescribedDocument { get; private set; }

            public Task<CreatedSummary?> DescribeAsync(string documentKey, IReadOnlyList<long> ids)
            {
                DescribedDocument = documentKey;
                return Task.FromResult(Summary);
            }

            public Task<ElementViewResult> ShowAsync(string documentKey, IReadOnlyList<long> ids, bool zoom)
            {
                Shown.Add((ids, zoom));
                return Task.FromResult(Answer?.Invoke() ?? ElementViewResult.Success(ids.Count, ids.Count, 0));
            }
        }

        private sealed class FakeUndoEnvironment : IUndoEnvironment
        {
            public string? ActiveDocumentKey => "doc:1";

            public Task<UndoPostResult> PostAsync(UndoStepKind kind, string expectedDocumentKey) => Task.FromResult(UndoPostResult.Posted);

            public Task<int?> CountExistingAsync(string documentKey, IReadOnlyList<long> ids) => Task.FromResult<int?>(ids.Count);
        }

        private static (ChatViewModel Chat, UndoController Undo) ChatWithUndo(TurnBackend backend)
        {
            ChatViewModel chat = NewChat(backend);
            var undo = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), new FakeUndoEnvironment(), new InlineUiDispatcher());
            chat.AttachUndo(undo);
            return (chat, undo);
        }

        [Fact]
        public async Task CreatedCard_ShowsWhatTheTurnCreated_AndTheButtonsOnlySelectOrZoom()
        {
            var backend = new TurnBackend();
            var host = new FakeCreatedHost
            {
                Summary = new CreatedSummary(new[] { new KeyValuePair<string, int>("tường", 2), new KeyValuePair<string, int>("sàn", 1) }, new long[] { 11, 12, 13 }),
            };
            (ChatViewModel chat, UndoController undo) = ChatWithUndo(backend);
            using (chat)
            {
                chat.AttachCreatedElements(host);
                chat.InputText = "dựng nhà";
                chat.Send();
                undo.OnDocumentChanged("doc:1", ModelChangeKind.Committed, new[] { ToolNames.TransactionPrefix + "create_walls" }, new long[] { 11, 12, 13 });
                backend.Release(0);
                await Done(chat.CurrentTurn);
                await Done(chat.CurrentCreatedTask);

                Assert.Equal("doc:1", host.DescribedDocument);
                Assert.True(chat.Created!.IsOpen);
                Assert.Equal(ChatTexts.CreatedTitle("2 tường, 1 sàn"), chat.Created.Title);

                chat.Created.SelectCommand.Execute(null);
                await Done(chat.Created.CurrentShow);
                chat.Created.ZoomCommand.Execute(null);
                await Done(chat.Created.CurrentShow);
                Assert.Equal(2, host.Shown.Count);
                Assert.False(host.Shown[0].Zoom);
                Assert.True(host.Shown[1].Zoom);
                Assert.Equal(new long[] { 11, 12, 13 }, host.Shown[0].Ids.ToArray());

                // Khách gửi tin mới thì thẻ của lượt trước hết nghĩa.
                chat.InputText = "tiếp";
                chat.Send();
                Assert.False(chat.Created.IsOpen);
                backend.Release(1);
                await Done(chat.CurrentTurn);
            }
        }

        [Fact]
        public async Task CreatedCard_NothingCreated_OrRevitCannotRead_ShowsNoCard()
        {
            var backend = new TurnBackend();
            var host = new FakeCreatedHost { Summary = null };
            (ChatViewModel chat, UndoController undo) = ChatWithUndo(backend);
            using (chat)
            {
                chat.AttachCreatedElements(host);
                chat.InputText = "chỉ hỏi";
                chat.Send();
                backend.Release(0);
                await Done(chat.CurrentTurn);
                await Done(chat.CurrentCreatedTask);
                Assert.False(chat.Created!.IsOpen); // lượt không ghi gì

                chat.InputText = "dựng";
                chat.Send();
                undo.OnDocumentChanged("doc:1", ModelChangeKind.Committed, new[] { ToolNames.TransactionPrefix + "create_walls" }, new long[] { 1 });
                backend.Release(1);
                await Done(chat.CurrentTurn);
                await Done(chat.CurrentCreatedTask);
                Assert.False(chat.Created.IsOpen); // Revit không đọc được (null): không có thẻ
            }
        }

        [Fact]
        public async Task CreatedCard_FailedOrPartialSelection_IsExplained_AndNeverBreaksTheCard()
        {
            var host = new FakeCreatedHost();
            var card = new CreatedCardViewModel(host, new InlineUiDispatcher());
            card.Present("doc:1", new CreatedSummary(new[] { new KeyValuePair<string, int>("tường", 3) }, new long[] { 1, 2, 3 }));
            host.Answer = () => ElementViewResult.Failure();
            card.SelectCommand.Execute(null);
            await Done(card.CurrentShow);
            Assert.Equal(ChatTexts.CreatedFailed, card.Feedback);

            host.Answer = () => ElementViewResult.Success(2, 3, 1);
            card.ZoomCommand.Execute(null);
            await Done(card.CurrentShow);
            Assert.Equal(ChatTexts.CreatedMissing(2, 3), card.Feedback);
            Assert.True(card.IsOpen);

            card.CloseCommand.Execute(null);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public async Task CreatedCard_SelectionIsCappedLikeTheOtherShowButton()
        {
            var host = new FakeCreatedHost();
            var card = new CreatedCardViewModel(host, new InlineUiDispatcher());
            long[] ids = Enumerable.Range(1, ToolLimits.ShowElementsMax + 50).Select(i => (long)i).ToArray();
            card.Present("doc:1", new CreatedSummary(new[] { new KeyValuePair<string, int>("tường", ids.Length) }, ids));
            card.SelectCommand.Execute(null);
            await Done(card.CurrentShow);
            Assert.Equal(ToolLimits.ShowElementsMax, host.Shown.Single().Ids.Count);
        }

        [Fact]
        public void CreatedCard_TitleShortensLongKindLists()
        {
            var kinds = Enumerable.Range(1, 8).Select(i => new KeyValuePair<string, int>("loại" + i, i)).ToList();
            string text = ChatTexts.SelectionDescriptionKinds(kinds, Ux2BLimits.CreatedMaxCategories);
            Assert.EndsWith(", …", text);
            Assert.DoesNotContain("loại7", text);
        }

        // ================================================================ U9: thẻ "Bắt đầu"

        private sealed class FakeAccount : IAccountService
        {
            public AccountStatus Status { get; set; } = new AccountStatus(AccountState.LoggedOut, "Chưa đăng nhập");

            public AccountStatus? AfterLogin { get; set; }

            public int Logins { get; private set; }

            public Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken) => Task.FromResult(Status);

            public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken)
            {
                Logins++;
                if (AfterLogin != null)
                {
                    Status = AfterLogin;
                }

                return Task.FromResult(new AccountActionResult(Status, "xong", true));
            }

            public Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken) => Task.FromResult(new AccountActionResult(Status, "xong", true));
        }

        private static readonly AccountStatus Ready = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập");

        [Fact]
        public async Task StartCard_AppearsForAMachineThatNeedsSetup_AndWalksThroughTheThreeSteps()
        {
            var account = new FakeAccount { AfterLogin = Ready };
            var backend = new TurnBackend();
            var store = new MemoryGettingStartedStore();
            using (ChatViewModel chat = NewChat(backend, null, account))
            {
                chat.AttachGettingStarted(store);
                Assert.False(chat.ShowStartCard);
                chat.EnsureAccountChecked();
                await Done(chat.CurrentAccountTask);

                Assert.True(chat.ShowStartCard);
                Assert.Equal(GettingStartedState.Pending, store.Current);
                Assert.False(chat.ShowAccountNag); // một chỗ nhắc, một nút
                Assert.StartsWith("▸ ", chat.StartAccountLine);
                Assert.StartsWith("○ ", chat.StartTryLine);
                Assert.DoesNotContain("Đồng ý dữ liệu", chat.StartAccountLine + chat.StartTryLine);
                Assert.True(chat.ShowStartAction);
                Assert.Equal(ChatTexts.StartLoginButton, chat.StartActionText);
                Assert.True(chat.ShowStartPlanNote);
                Assert.False(chat.ShowStartTry);

                chat.StartActionCommand.Execute(null);
                await Done(chat.CurrentAccountTask);
                Assert.Equal(1, account.Logins);
                Assert.True(chat.StartAccountDone);
                Assert.StartsWith("✓ ", chat.StartAccountLine);
                Assert.True(chat.ShowStartTry);
                Assert.False(chat.ShowStartAction);

                // Bước ③ gửi câu chỉ đọc như tin thường.
                chat.StartTryCommand.Execute(null);
                await backend.WaitCalls(1);
                Assert.Equal(ChatTexts.StartTrySentence, backend.Requests.Single());
                Assert.True(chat.ShowStartCard); // lượt chưa xong
                backend.Release(0);
                await Done(chat.CurrentTurn);
                Assert.False(chat.ShowStartCard);
                Assert.Equal(GettingStartedState.Done, store.Current);
            }
        }

        [Fact]
        public async Task StartCard_NeverShowsForAMachineThatAlreadyWorks_OrAfterItIsDone()
        {
            var store = new MemoryGettingStartedStore();
            using (ChatViewModel chat = NewChat(new TurnBackend(), null, new FakeAccount { Status = Ready }))
            {
                chat.AttachGettingStarted(store);
                chat.EnsureAccountChecked();
                await Done(chat.CurrentAccountTask);
                Assert.False(chat.ShowStartCard);
                Assert.Equal(GettingStartedState.Unknown, store.Current);
                Assert.True(chat.ShowAccountNag == false);
            }

            var doneStore = new MemoryGettingStartedStore(GettingStartedState.Done);
            using (ChatViewModel chat = NewChat(new TurnBackend(), null, new FakeAccount()))
            {
                chat.AttachGettingStarted(doneStore);
                chat.EnsureAccountChecked();
                await Done(chat.CurrentAccountTask);
                Assert.False(chat.ShowStartCard);
                Assert.True(chat.ShowAccountNag); // đã xong thì dòng nhắc cũ vẫn là chỗ nhắc
            }
        }

        [Fact]
        public async Task StartCard_PendingIsRemembered_DismissIsFinal_AndASaveFailureIsHarmless()
        {
            var store = new MemoryGettingStartedStore(GettingStartedState.Pending) { FailOnSave = true };
            using (ChatViewModel chat = NewChat(new TurnBackend(), null, new FakeAccount { Status = Ready }))
            {
                chat.AttachGettingStarted(store);
                chat.EnsureAccountChecked();
                await Done(chat.CurrentAccountTask);
                Assert.True(chat.ShowStartCard);
                Assert.True(chat.ShowStartTry); // đã đăng nhập từ lần trước: chỉ còn bước ③

                chat.StartDismissCommand.Execute(null); // không ghi được cũng không ném lỗi
                Assert.False(chat.ShowStartCard);
            }
        }

        [Fact]
        public void StartCard_NeedsAnAccountService_AndNeverSpeaksToClaude()
        {
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachGettingStarted(new MemoryGettingStartedStore(GettingStartedState.Pending));
                Assert.False(chat.ShowStartCard);
            }
        }

        [Fact]
        public void GettingStartedFile_RoundTrips_AndIgnoresGarbage()
        {
            string dir = NewTemp();
            try
            {
                var file = new GettingStartedFile(dir);
                Assert.Equal(GettingStartedState.Unknown, file.Load());
                file.Save(GettingStartedState.Pending);
                Assert.Equal(GettingStartedState.Pending, new GettingStartedFile(dir).Load());
                file.Save(GettingStartedState.Done);
                Assert.Equal(GettingStartedState.Done, file.Load());
                File.WriteAllText(file.Path, "không phải json");
                Assert.Equal(GettingStartedState.Unknown, file.Load());
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        // ================================================================ U10: mẫu câu và "Câu của tôi"

        [Fact]
        public void Templates_FillTheNumbersAndTheLevelIntoOneSentence_WithoutSendingIt()
        {
            var backend = new TurnBackend();
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Tầng 1", "Tầng 2", "Mái" }));
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.AttachPromptTools(tracker, null);
                Assert.True(chat.HasPromptTemplates);
                PromptTemplateItem walls = chat.PromptTemplates[0];
                walls.OpenCommand.Execute(null);
                PromptTemplateForm form = chat.TemplateForm!;
                Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Mái" }, form.Fields.Single(f => f.IsLevel).Options.ToArray());
                Assert.Equal("Tầng 1", form.Fields.Single(f => f.IsLevel).Value); // mặc định: tầng thấp nhất

                form.Fields[0].Value = "15";
                form.Fields[1].Value = "7,5";
                form.Fields[2].Value = "3.3";
                form.FillCommand.Execute(null);

                Assert.Equal("Vẽ tường bao hình chữ nhật 15 × 7,5 m ở Tầng 1, cao 3,3 m.", chat.InputText);
                Assert.Null(chat.TemplateForm);
                Assert.Equal(0, backend.Calls); // chỉ điền, chưa gửi
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("0")]
        [InlineData("-3")]
        [InlineData("1e9")]
        [InlineData("20000")]
        [InlineData("NaN")]
        public void Templates_RejectNumbersThatAreNotPositiveMeters(string bad)
        {
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.PromptTemplates[0].OpenCommand.Execute(null);
                PromptTemplateForm form = chat.TemplateForm!;
                form.Fields[0].Value = bad;
                form.FillCommand.Execute(null);
                Assert.True(form.HasError);
                Assert.Equal(ChatTexts.TemplateInvalid, form.Error);
                Assert.Equal(string.Empty, chat.InputText);
                Assert.NotNull(chat.TemplateForm); // hộp vẫn mở để sửa
            }
        }

        [Fact]
        public void Templates_TheNewLevelSentenceSuggestsTheHighestLevel_AndAnEmptyLevelIsRejected()
        {
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "A", "B" }));
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachPromptTools(tracker, null);
                chat.PromptTemplates[2].OpenCommand.Execute(null);
                PromptTemplateForm form = chat.TemplateForm!;
                Assert.Equal("B", form.Fields.Single(f => f.IsLevel).Value);
                form.Fields.Single(f => f.IsLevel).Value = "  ";
                form.FillCommand.Execute(null);
                Assert.True(form.HasError);
                form.Fields.Single(f => f.IsLevel).Value = "B";
                form.FillCommand.Execute(null);
                Assert.Equal("Tạo thêm một tầng cao hơn B 3,2 m.", chat.InputText);
            }
        }

        [Fact]
        public void Templates_AreHiddenWhenThereIsNoDocument_AndOnceTheChatHasStarted()
        {
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            tracker.SetSnapshot(new PromptModelSnapshot(PromptModelState.NoDocument, null, null));
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachPromptTools(tracker, null);
                Assert.False(chat.HasPromptTemplates);
                tracker.SetSnapshot(PromptModelSnapshot.Unknown);
                Assert.True(chat.ShowPromptTemplates);
                chat.InputText = "xin chào";
                chat.Send();
                Assert.False(chat.ShowPromptTemplates);
            }
        }

        [Fact]
        public void SavedPrompts_StarSavesTheSentence_WithLimitsAndNoDuplicates()
        {
            Assert.Equal(20, Ux2BLimits.SavedPromptsMax);
            Assert.Equal(500, Ux2BLimits.SavedPromptMaxChars);
            var store = new MemorySavedPromptsStore();
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachSavedPrompts(store);
                chat.SavePrompt("vẽ tường 3 m");
                Assert.Equal(new[] { "vẽ tường 3 m" }, store.Load().ToArray());
                Assert.Equal(ChatTexts.SavedPromptSaved, chat.PromptNotice);
                Assert.True(chat.HasSavedPrompts);

                chat.SavePrompt("  vẽ tường 3 m  ");
                Assert.Equal(ChatTexts.SavedPromptDuplicate, chat.PromptNotice);
                Assert.Single(store.Load());

                chat.SavePrompt(new string('x', 501));
                Assert.Equal(ChatTexts.SavedPromptTooLong, chat.PromptNotice);
                Assert.Single(store.Load());
                chat.SavePrompt(new string('y', 500));
                Assert.Equal(2, store.Load().Count);

                for (int i = 0; i < 30; i++)
                {
                    chat.SavePrompt("câu " + i);
                }

                Assert.Equal(20, store.Load().Count);
                Assert.Equal(ChatTexts.SavedPromptFull, chat.PromptNotice);
                Assert.Equal(20, chat.SavedPrompts.Count);
            }
        }

        [Fact]
        public void SavedPrompts_UseFillsTheInputWithoutSending_AndRemoveForgetsIt()
        {
            var backend = new TurnBackend();
            var store = new MemorySavedPromptsStore();
            store.Save(new[] { "một", "hai" });
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.AttachSavedPrompts(store);
                Assert.Equal(new[] { "một", "hai" }, chat.SavedPrompts.Select(s => s.Text).ToArray());
                Assert.True(chat.ShowSavedPrompts);
                chat.SavedPrompts[1].UseCommand.Execute(null);
                Assert.Equal("hai", chat.InputText);
                Assert.Equal(0, backend.Calls);
                chat.InputText = string.Empty;

                chat.SavedPrompts[0].RemoveCommand.Execute(null);
                Assert.Equal(new[] { "hai" }, store.Load().ToArray());
            }
        }

        [Fact]
        public void SavedPrompts_ASaveFailureIsReported_NotThrown()
        {
            var store = new MemorySavedPromptsStore { FailOnSave = true };
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachSavedPrompts(store);
                chat.SavePrompt("câu");
                Assert.Equal(ChatTexts.SavedPromptSaveFailed, chat.PromptNotice);
                Assert.True(chat.HasSavedPrompts); // vẫn dùng được trong phiên
            }
        }

        [Fact]
        public void SavedPromptsFile_RoundTrips_AndTrimsWhatIsTooManyOrTooLong()
        {
            string dir = NewTemp();
            try
            {
                var file = new SavedPromptsFile(dir);
                Assert.Empty(file.Load());
                file.Save(new[] { "một", "hai \"có dấu nháy\" và tiếng Việt: đường" });
                Assert.Equal(new[] { "một", "hai \"có dấu nháy\" và tiếng Việt: đường" }, new SavedPromptsFile(dir).Load().ToArray());

                // File viết tay có 25 câu, một câu quá dài, một câu trùng: chỉ nhận câu hợp lệ, tối đa 20.
                var many = new List<string> { new string('z', 600), "một", "một" };
                many.AddRange(Enumerable.Range(0, 25).Select(i => "câu " + i));
                file.Save(many);
                IReadOnlyList<string> loaded = file.Load();
                Assert.Equal(20, loaded.Count);
                Assert.DoesNotContain(loaded, p => p.Length > 500);
                Assert.Equal(loaded.Count, loaded.Distinct().Count());

                File.WriteAllText(file.Path, "{hỏng");
                Assert.Empty(file.Load());
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void PromptModelSnapshot_KeepsTheLevelNames_ForTheTemplates()
        {
            PromptModelSnapshot snapshot = PromptModelSnapshot.FromCounts(1, 1, Enumerable.Range(1, 30).Select(i => "T" + i).ToList());
            Assert.Equal(PromptModelSnapshot.MaxLevelNames, snapshot.LevelNames.Count);
            Assert.Equal("T1", snapshot.LowestLevel);
            Assert.Equal("T2", snapshot.SecondLevel);
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            int changes = 0;
            tracker.Changed += (s, e) => changes++;
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(1, 1, new[] { "A", "B" }));
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(1, 1, new[] { "A", "B", "C" })); // chỉ khác ở tầng thứ ba
            Assert.Equal(2, changes);
        }

        // ================================================================ U11: việc đã làm

        [Fact]
        public async Task Steps_ListEachCommandWithItsOutcome_AndFoldAfterTheTurn()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                var steps = (IToolStepSink)backend.Sink!;
                steps.ReportToolStarted("a", "Đọc tầng");
                steps.ReportToolStarted("b", "Vẽ 4 tường");
                steps.ReportToolFinished("a", false);
                ChatMessageViewModel answer = chat.Messages.Last(m => m.Role == ChatRole.Assistant);

                Assert.True(answer.HasSteps);
                Assert.True(answer.IsStepsOpen); // đang chạy thì mở
                Assert.Equal(ChatTexts.StepsHeaderRunning(2), answer.StepsHeader);
                Assert.Equal(ChatStepState.Done, answer.Steps[0].State);
                Assert.Equal(ChatStepState.Running, answer.Steps[1].State);
                Assert.Equal("✓ Đọc tầng", answer.Steps[0].Text);

                steps.ReportToolFinished("b", true);
                Assert.Equal(ChatStepState.Failed, answer.Steps[1].State);
                Assert.True(answer.Steps[1].IsFailed);
                steps.ReportToolStarted("c", "Vẽ sàn"); // lệnh cuối chưa có kết quả khi lượt xong: coi là xong

                backend.Release(0);
                await Done(chat.CurrentTurn);
                Assert.False(answer.IsStepsOpen); // xong thì gập
                Assert.Equal(ChatTexts.StepsHeaderDone(3), answer.StepsHeader);
                Assert.Equal(ChatStepState.Done, answer.Steps[2].State);
                answer.ToggleStepsCommand.Execute(null);
                Assert.True(answer.IsStepsOpen);
            }
        }

        [Fact]
        public async Task Steps_ThatAreStopped_AreMarkedStopped_AndDuplicatesAreIgnored()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                var steps = (IToolStepSink)backend.Sink!;
                steps.ReportToolStarted("a", "Vẽ tường");
                steps.ReportToolStarted("a", "Vẽ tường"); // cùng mã lời gọi: một bước
                ChatMessageViewModel answer = chat.Messages.Last(m => m.Role == ChatRole.Assistant);
                Assert.Equal(1, answer.StepCount);

                chat.Stop();
                Assert.Equal(ChatStepState.Stopped, answer.Steps[0].State);
                steps.ReportToolFinished("a", false); // tới muộn sau khi dừng: bỏ qua
                Assert.Equal(ChatStepState.Stopped, answer.Steps[0].State);
            }
        }

        [Fact]
        public async Task Steps_MoreThanFiftyAreFoldedIntoAndNMoreSteps()
        {
            Assert.Equal(50, Ux2BLimits.StepListMax);
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                var steps = (IToolStepSink)backend.Sink!;
                for (int i = 0; i < 55; i++)
                {
                    steps.ReportToolStarted("s" + i, "Bước " + i);
                }

                ChatMessageViewModel answer = chat.Messages.Last(m => m.Role == ChatRole.Assistant);
                Assert.Equal(50, answer.Steps.Count);
                Assert.Equal(55, answer.StepCount);
                Assert.True(answer.HasMoreSteps);
                Assert.Equal(ChatTexts.StepsMore(5), answer.MoreStepsText);
                steps.ReportToolFinished("s54", false); // bước ngoài danh sách hiện vẫn được ghi nhận
                backend.Release(0);
            }
        }

        [Fact]
        public async Task Steps_ATurnThatOnlyRanCommands_KeepsItsAnswerRow()
        {
            var backend = new TurnBackend();
            using (ChatViewModel chat = await StartRunning(backend))
            {
                ((IToolStepSink)backend.Sink!).ReportToolStarted("a", "Đọc tầng");
                backend.Release(0);
                await Done(chat.CurrentTurn);
                Assert.Contains(chat.Messages, m => m.Role == ChatRole.Assistant && m.HasSteps);
            }
        }

        [Fact]
        public void Parser_ReadsToolIds_AndToolResults()
        {
            string use = "{\"type\":\"stream_event\",\"session_id\":\"s\",\"parent_tool_use_id\":null,\"event\":{\"type\":\"content_block_start\",\"index\":1,"
                + "\"content_block\":{\"type\":\"tool_use\",\"id\":\"toolu_7\",\"name\":\"mcp__aichatrevit__create_walls\",\"input\":{}}}}";
            ToolUseEvent started = Assert.IsType<ToolUseEvent>(ClaudeStreamParser.Parse(use));
            Assert.Equal("toolu_7", started.ToolUseId);

            string assistant = "{\"type\":\"assistant\",\"session_id\":\"s\",\"parent_tool_use_id\":null,\"message\":{\"id\":\"m1\",\"role\":\"assistant\","
                + "\"content\":[{\"type\":\"text\",\"text\":\"ok\"},{\"type\":\"tool_use\",\"id\":\"toolu_7\",\"name\":\"mcp__aichatrevit__create_walls\",\"input\":{}},"
                + "{\"type\":\"tool_use\",\"name\":\"mcp__aichatrevit__list_levels\",\"input\":{}}]}}";
            AssistantMessageEvent message = Assert.IsType<AssistantMessageEvent>(ClaudeStreamParser.Parse(assistant));
            Assert.Equal(new[] { "mcp__aichatrevit__create_walls", "mcp__aichatrevit__list_levels" }, message.ToolNames.ToArray());
            Assert.Equal(new[] { "toolu_7", string.Empty }, message.ToolIds.ToArray());

            string result = "{\"type\":\"user\",\"session_id\":\"s\",\"parent_tool_use_id\":null,\"message\":{\"role\":\"user\",\"content\":["
                + "{\"type\":\"tool_result\",\"tool_use_id\":\"toolu_7\",\"is_error\":true,\"content\":\"lỗi\"},"
                + "{\"type\":\"tool_result\",\"tool_use_id\":\"toolu_8\",\"content\":\"ok\"},{\"type\":\"tool_result\",\"content\":\"không mã\"}]}}";
            ToolResultEvent results = Assert.IsType<ToolResultEvent>(ClaudeStreamParser.Parse(result));
            Assert.Equal(2, results.Results.Count);
            Assert.True(results.Results[0].IsError);
            Assert.False(results.Results[1].IsError);

            // Tin của tác tử con không phải kết quả lệnh của add-in.
            Assert.IsType<ActivityEvent>(ClaudeStreamParser.Parse(result.Replace("\"parent_tool_use_id\":null", "\"parent_tool_use_id\":\"toolu_1\"")));
        }

        // ================================================================ giao diện nối đúng

        [Fact]
        public void ThePane_BindsEveryNewPiece_AndTheAddinWiresTheirHosts()
        {
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            foreach (string binding in new[]
            {
                "CancelQueuedCommand", "QueueCommand", "ToggleSelectionCommand", "Created.SelectCommand", "Created.ZoomCommand", "Undo.UndoCommand",
                "StartActionCommand", "StartTryCommand", "StartDismissCommand", "ToggleStepsCommand", "OnSaveClick",
            })
            {
                Assert.Contains(binding, pane);
            }

            string prompt = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "PromptBar.xaml"));
            Assert.Contains("PromptTemplates", prompt);
            Assert.Contains("SavedPrompts", prompt);
            Assert.Contains("TemplateForm", prompt);

            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs"));
            foreach (string call in new[] { "AttachGettingStarted", "AttachSavedPrompts", "CreatedElementsHost.Attach", "SelectionHost.Attach", "SelectionHost.Register", "CreatedElementsHost.Register" })
            {
                Assert.Contains(call, host);
            }
        }

        private static string NewTemp()
        {
            string dir = Path.Combine(Path.GetTempPath(), "aichat-ux2b-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        // ================================================================ đợt C (chủ dự án chốt 15/12/2026 về đợt B)

        [Fact]
        public async Task CreatedCard_StillShowsAfterStop_ForTheCommandsThatFinishedBeforeStopping()
        {
            var backend = new TurnBackend();
            var host = new FakeCreatedHost { Summary = new CreatedSummary(new[] { new KeyValuePair<string, int>("tường", 2) }, new long[] { 11, 12 }) };
            (ChatViewModel chat, UndoController undo) = ChatWithUndo(backend);
            using (chat)
            {
                chat.AttachCreatedElements(host);
                chat.InputText = "dựng nhà";
                chat.Send();
                await backend.WaitCalls(1);
                // Một lệnh đã xong (hai tường), lệnh kế bị rollback nên Revit không báo "Committed" cho nó: chỉ hai tường được tính.
                undo.OnDocumentChanged("doc:1", ModelChangeKind.Committed, new[] { ToolNames.TransactionPrefix + "create_walls" }, new long[] { 11, 12 });
                chat.Stop();
                await Done(chat.CurrentCreatedTask);

                Assert.True(chat.Created!.IsOpen);
                Assert.Equal(ChatTexts.CreatedTitle("2 tường"), chat.Created.Title);
                backend.Release(0);
            }
        }

        [Fact]
        public async Task CreatedCard_AfterStop_ShowsNothingWhenNoCommandFinished()
        {
            var backend = new TurnBackend();
            var host = new FakeCreatedHost { Summary = new CreatedSummary(new[] { new KeyValuePair<string, int>("tường", 1) }, new long[] { 1 }) };
            (ChatViewModel chat, UndoController _) = ChatWithUndo(backend);
            using (chat)
            {
                chat.AttachCreatedElements(host);
                chat.InputText = "dựng";
                chat.Send();
                await backend.WaitCalls(1);
                chat.Stop();
                await Done(chat.CurrentCreatedTask);
                Assert.False(chat.Created!.IsOpen);
                backend.Release(0);
            }
        }

        [Fact]
        public async Task PromptLibraryButton_OpensTemplatesAndSavedPromptsInTheMiddleOfAConversation()
        {
            var backend = new TurnBackend();
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Tầng 1", "Mái" }));
            var store = new MemorySavedPromptsStore();
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.AttachPromptTools(tracker, null);
                chat.AttachSavedPrompts(store);
                chat.SavePrompt("Đổi chiều cao tường thành 3 m.");

                // Cuộc trò chuyện đã bắt đầu: khối mẫu câu ẩn như đợt B.
                chat.InputText = "xin chào";
                chat.Send();
                backend.Release(0);
                await Done(chat.CurrentTurn);
                chat.InputText = string.Empty;
                Assert.False(chat.ShowPromptTemplates);
                Assert.False(chat.ShowSavedPrompts);

                // Nút "Mẫu câu" mở lại được, kể cả khi ô nhập đang có chữ.
                chat.IsPromptLibraryOpen = true;
                Assert.True(chat.ShowPromptTemplates);
                Assert.True(chat.ShowSavedPrompts);
                chat.InputText = "đang gõ dở";
                Assert.True(chat.ShowPromptTemplates);

                // Dùng một câu thì khối tự đóng; câu được điền, chưa gửi.
                chat.SavedPrompts[0].UseCommand.Execute(null);
                Assert.False(chat.IsPromptLibraryOpen);
                Assert.False(chat.ShowSavedPrompts);
                Assert.Equal(1, backend.Calls);
            }
        }

        [Fact]
        public void PromptLibraryButton_FillingATemplateClosesIt_SendingClosesIt_AndAnEmptyLibraryExplainsItself()
        {
            var backend = new TurnBackend();
            var tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Tầng 1" }));
            using (ChatViewModel chat = NewChat(backend))
            {
                chat.AttachPromptTools(tracker, null);
                chat.IsPromptLibraryOpen = true;
                chat.PromptTemplates[0].OpenCommand.Execute(null);
                PromptTemplateForm form = chat.TemplateForm!;
                form.Fields[0].Value = "10";
                form.Fields[1].Value = "6";
                form.Fields[2].Value = "3";
                form.FillCommand.Execute(null);
                Assert.False(chat.IsPromptLibraryOpen);
                Assert.Equal(0, backend.Calls);

                chat.IsPromptLibraryOpen = true;
                chat.Send();
                Assert.False(chat.IsPromptLibraryOpen);
                backend.Release(0);
            }

            var empty = new PromptModelTracker(ToolNames.TransactionPrefix);
            empty.SetSnapshot(new PromptModelSnapshot(PromptModelState.NoDocument, null, null));
            using (ChatViewModel chat = NewChat(new TurnBackend()))
            {
                chat.AttachPromptTools(empty, null);
                chat.IsPromptLibraryOpen = true;
                Assert.False(chat.HasPromptTemplates);
                Assert.True(chat.ShowPromptLibraryEmpty);
            }
        }

        [Fact]
        public void PromptLibraryButton_IsInTheToolbar_AndTheTextsAreInTheTextsFile()
        {
            string xaml = File.ReadAllText(FindFile("src/AIchatREVIT.Chat/Views/ChatPane.xaml"));
            Assert.Contains("IsPromptLibraryOpen", xaml);
            Assert.Contains("ChatTexts.PromptLibraryButton", xaml);
            Assert.DoesNotContain("Mẫu câu", xaml); // chữ nằm ở ChatTexts, không viết cứng trong XAML
        }

        private static string FindFile(string relative)
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, relative)))
            {
                dir = Path.GetDirectoryName(dir);
            }

            Assert.NotNull(dir);
            return Path.Combine(dir!, relative);
        }
    }
}
