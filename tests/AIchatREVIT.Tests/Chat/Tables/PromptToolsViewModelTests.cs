using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Tables
{
    /// <summary>
    /// Phần đợt N8 của view model khung chat: gợi ý chỉ hiện khi khung chat trống và không gọi Claude; "Làm lại câu trước" điền
    /// đúng câu, không gửi, câu nhắc Ctrl+Z đúng số bước; đính kèm bảng có xem trước rồi mới chèn; dán bảng từ Excel.
    /// </summary>
    public sealed class PromptToolsViewModelTests
    {
        private const string Prefix = "AIchatREVIT: ";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public void Suggestions_ShowOnlyWhenChatIsEmpty_AndFillTheInputWithoutSending()
        {
            var backend = new CountingBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());

            Assert.True(vm.ShowPromptSuggestions);
            Assert.InRange(vm.PromptSuggestions.Count, 1, PromptLimits.MaxPromptSuggestions);
            Assert.Equal(ChatTexts.PromptSuggestionsFor(PromptModelSnapshot.Unknown).Take(PromptLimits.MaxPromptSuggestions), vm.PromptSuggestions.Select(s => s.Text));

            PromptSuggestion first = vm.PromptSuggestions[0];
            first.UseCommand.Execute(null);

            Assert.Equal(first.Text, vm.InputText);
            Assert.Equal(0, backend.Turns); // không gửi, không gọi Claude
            Assert.False(vm.IsRunning);
            Assert.False(vm.ShowPromptSuggestions); // ô nhập có chữ: ẩn gợi ý

            vm.InputText = string.Empty;
            Assert.True(vm.ShowPromptSuggestions);
        }

        [Fact]
        public async Task QuickStartSuggestions_HideAfterTheFirstMessage_AndComeBackWithNewConversation()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            vm.InputText = "xin chào";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.False(vm.ShowPromptSuggestions);

            vm.NewConversation();
            Assert.True(vm.ShowPromptSuggestions);
            Assert.False(vm.HasLastUserText);
        }

        [Fact]
        public void Suggestions_FollowTheModelState_WithTheProjectsLevelNames()
        {
            var tracker = new PromptModelTracker(Prefix);
            var vm = new ChatViewModel(new CountingBackend(), new InlineUiDispatcher());
            vm.AttachPromptTools(tracker, null);
            Assert.False(vm.HasTablePicker);

            tracker.SetSnapshot(new PromptModelSnapshot(PromptModelState.NoDocument, null, null));
            Assert.Empty(vm.PromptSuggestions);
            Assert.False(vm.ShowPromptSuggestions);

            tracker.SetSnapshot(new PromptModelSnapshot(PromptModelState.FamilyDocument, null, null));
            Assert.Empty(vm.PromptSuggestions);

            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Tầng 1", "Tầng 2" }));
            Assert.Contains(vm.PromptSuggestions, s => s.Text.Contains("lưới trục"));
            Assert.Contains(vm.PromptSuggestions, s => s.Text.Contains("Tầng 1"));
            Assert.DoesNotContain(vm.PromptSuggestions, s => s.Text.Contains(ChatTexts.DefaultLowestLevel));

            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(9, 0, new[] { "Tầng 1", "Tầng 2" }));
            Assert.Contains(vm.PromptSuggestions, s => s.Text.Contains("giao điểm lưới trục") && s.Text.Contains("Tầng 2"));

            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(9, 4, new[] { "Tầng 1" }));
            Assert.Contains(vm.PromptSuggestions, s => s.Text.Contains("sàn theo đường bao tường"));
            Assert.Contains(vm.PromptSuggestions, s => s.Text.Contains(ChatTexts.DefaultSecondLevel)); // chỉ có một tầng: tên mặc định
            Assert.True(vm.PromptSuggestions.Count <= PromptLimits.MaxPromptSuggestions);
        }

        [Fact]
        public void EverySuggestionList_RespectsTheLimit_AndNeverMentionsTheAddinInternals()
        {
            foreach (PromptModelState state in Enum.GetValues(typeof(PromptModelState)))
            {
                IReadOnlyList<string> texts = ChatTexts.PromptSuggestionsFor(new PromptModelSnapshot(state, "L1", "L2"));
                Assert.True(texts.Count <= PromptLimits.MaxPromptSuggestions, state + ": " + texts.Count);
                Assert.All(texts, t => Assert.DoesNotContain("{", t));
                Assert.All(texts, t => Assert.DoesNotContain("mcp", t, StringComparison.OrdinalIgnoreCase));
            }
        }

        [Fact]
        public async Task RedoLast_FillsTheLastQuestion_DoesNotSend_AndTellsHowManyCtrlZ()
        {
            var tracker = new PromptModelTracker(Prefix);
            var backend = new CountingBackend
            {
                // Lượt chạy: add-in ghi 3 Transaction (một lệnh đọc không tính), người dùng tự vẽ một bức tường (không tính).
                OnTurn = () =>
                {
                    tracker.OnTransactions(ModelChangeKind.Committed, new[] { Prefix + "create_grids" });
                    tracker.OnTransactions(ModelChangeKind.Committed, new[] { Prefix + "create_walls", Prefix + "place_columns" });
                    tracker.OnTransactions(ModelChangeKind.Committed, new[] { "Wall" });
                },
            };
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachPromptTools(tracker, null);

            Assert.False(vm.HasLastUserText);
            vm.InputText = "Vẽ lưới trục 5 x 4 rồi dựng tường";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.Equal(1, backend.Turns);

            Assert.True(vm.HasLastUserText);
            Assert.True(vm.RedoLastCommand.CanExecute(null));
            vm.RedoLastCommand.Execute(null);

            Assert.Equal("Vẽ lưới trục 5 x 4 rồi dựng tường", vm.InputText);
            Assert.Equal(1, backend.Turns); // không tự gửi
            Assert.False(vm.IsRunning);
            Assert.Equal(ChatTexts.RedoUndoHint(3), vm.PromptNotice);
            Assert.False(vm.IsPromptNoticeError);

            // Khách tự bấm Ctrl+Z một lần: còn 2 bước.
            tracker.OnTransactions(ModelChangeKind.Undone, new[] { Prefix + "place_columns" });
            vm.RedoLastCommand.Execute(null);
            Assert.Equal(ChatTexts.RedoUndoHint(2), vm.PromptNotice);

            // Gửi lại: câu nhắc hết nghĩa.
            backend.OnTurn = null;
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.False(vm.HasPromptNotice);
            Assert.Equal(2, backend.Turns);

            // Lượt không ghi gì: làm lại không có câu nhắc.
            vm.RedoLastCommand.Execute(null);
            Assert.False(vm.HasPromptNotice);
            Assert.Equal("Vẽ lưới trục 5 x 4 rồi dựng tường", vm.InputText);
        }

        [Fact]
        public async Task RedoLast_IsDisabledWhileRunning_AndWithoutAModelSourceHasNoHint()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var backend = new CountingBackend { Hold = gate.Task };
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());

            vm.InputText = "câu một";
            vm.Send();
            Assert.True(vm.IsRunning);
            Assert.True(vm.HasLastUserText);
            Assert.False(vm.RedoLastCommand.CanExecute(null));
            vm.RedoLastCommand.Execute(null);
            Assert.Equal(string.Empty, vm.InputText);

            gate.SetResult(true);
            await WaitAsync(vm.CurrentTurn);
            vm.RedoLastCommand.Execute(null);
            Assert.Equal("câu một", vm.InputText);
            Assert.False(vm.HasPromptNotice); // không có nguồn đếm bước: không đoán
        }

        [Fact]
        public void RedoLast_ForMessagesShownOutsideATurn_DoesNotGuessSteps()
        {
            // Tin của khách hiện lại ngoài một lượt (vd lịch sử trò chuyện của đợt khác): không biết lượt đó ghi gì.
            var tracker = new PromptModelTracker(Prefix);
            var vm = new ChatViewModel(new CountingBackend(), new InlineUiDispatcher());
            vm.AttachPromptTools(tracker, null);
            tracker.OnTransactions(ModelChangeKind.Committed, new[] { Prefix + "create_walls" });
            vm.Messages.Add(new ChatMessageViewModel(ChatRole.User, "câu cũ"));

            vm.RedoLastCommand.Execute(null);
            Assert.Equal("câu cũ", vm.InputText);
            Assert.False(vm.HasPromptNotice);
        }

        [Fact]
        public void Tracker_CountsOnlyAddinTransactions_AndRaisesChanged()
        {
            var tracker = new PromptModelTracker(Prefix);
            int changed = 0;
            tracker.Changed += (s, e) => changed++;

            tracker.OnTransactions(ModelChangeKind.Committed, new[] { "Walls", "aichatrevit: lowercase", Prefix + "x" });
            tracker.OnTransactions(ModelChangeKind.Redone, new[] { Prefix + "y" });
            tracker.OnTransactions(ModelChangeKind.Other, new[] { Prefix + "z" });
            tracker.OnTransactions(ModelChangeKind.Committed, null);
            Assert.Equal(2, tracker.AddinUndoSteps);
            Assert.Equal(2, changed);

            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 1, new string[0]));
            tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 2, new string[0])); // cùng loại, cùng tầng: không báo
            Assert.Equal(3, changed);
            Assert.Equal(PromptModelState.HasWalls, tracker.Snapshot.State);
        }

        [Fact]
        public async Task AttachTable_PreviewsFirst_ThenInsertsBelowTheTypedText()
        {
            using (var temp = new TempDirectory())
            {
                string path = Path.Combine(temp.Path, "toa-do-cot.csv");
                File.WriteAllText(path, "X (mm);Y (mm)\n0;0\n6000;0\n", new UTF8Encoding(true));
                var picker = new FakePicker { Path = path };
                var backend = new CountingBackend();
                var vm = new ChatViewModel(backend, new InlineUiDispatcher());
                vm.AttachPromptTools(null, picker);

                Assert.True(vm.HasTablePicker);
                vm.InputText = "Đặt cột ở Level 1 theo bảng:";
                vm.AttachTableCommand.Execute(null);
                await WaitAsync(vm.CurrentTableRead);

                Assert.True(vm.HasPendingTable);
                Assert.Equal(ChatTexts.TablePreviewTitle("toa-do-cot.csv", 2, 2), vm.PendingTableTitle);
                Assert.Contains("| 6000 | 0 |", vm.PendingTableText);
                Assert.Equal("Đặt cột ở Level 1 theo bảng:", vm.InputText); // chưa chèn khi chưa bấm

                vm.InsertTableCommand.Execute(null);
                Assert.False(vm.HasPendingTable);
                Assert.Equal("Đặt cột ở Level 1 theo bảng:\n\n" + new TableAttachment("toa-do-cot.csv", DelimitedTableReader.Parse("X (mm);Y (mm)\n0;0\n6000;0\n", null)).Markdown, vm.InputText);
                Assert.Equal(ChatTexts.TableInserted, vm.PromptNotice);
                Assert.Equal(0, backend.Turns); // không tự gửi
            }
        }

        [Fact]
        public async Task AttachTable_CancelDiscardAndErrors()
        {
            using (var temp = new TempDirectory())
            {
                var picker = new FakePicker();
                var vm = new ChatViewModel(new CountingBackend(), new InlineUiDispatcher());
                vm.AttachPromptTools(null, picker);

                // Khách bấm Huỷ ở hộp chọn file.
                vm.AttachTableCommand.Execute(null);
                Assert.False(vm.HasPendingTable);
                Assert.False(vm.HasPromptNotice);

                // Bỏ bảng đang xem trước.
                picker.Path = Path.Combine(temp.Path, "a.csv");
                File.WriteAllText(picker.Path, "a,b\n1,2\n");
                vm.AttachTableCommand.Execute(null);
                await WaitAsync(vm.CurrentTableRead);
                Assert.True(vm.HasPendingTable);
                Assert.False(vm.ShowPromptSuggestions); // đang xem trước bảng: ẩn gợi ý
                vm.DiscardTableCommand.Execute(null);
                Assert.False(vm.HasPendingTable);
                Assert.Equal(string.Empty, vm.InputText);

                // File lỗi: báo đỏ trên ô nhập, không có bảng chờ.
                picker.Path = Path.Combine(temp.Path, "cu.xls");
                File.WriteAllBytes(picker.Path, new byte[] { 1 });
                vm.AttachTableCommand.Execute(null);
                await WaitAsync(vm.CurrentTableRead);
                Assert.False(vm.HasPendingTable);
                Assert.True(vm.IsPromptNoticeError);
                Assert.Equal(ChatTexts.TableUnsupportedFormat(".xls"), vm.PromptNotice);
            }
        }

        [Fact]
        public void PastedExcelTable_BecomesMarkdown_WithANotice()
        {
            var vm = new ChatViewModel(new CountingBackend(), new InlineUiDispatcher());
            Assert.True(vm.TryConvertPastedTable("X\tY\r\n0\t0\r\n6000\t0\r\n", out string markdown));
            Assert.StartsWith(ChatTexts.TableIntro(string.Empty, 2, 2), markdown);
            Assert.Contains("| X | Y |", markdown);
            Assert.Equal(ChatTexts.TablePasted(2, 2), vm.PromptNotice);

            Assert.False(vm.TryConvertPastedTable("chữ thường", out markdown));
            Assert.Equal(string.Empty, markdown);
        }

        [Fact]
        public void AfterDispose_NothingIsOffered()
        {
            var vm = new ChatViewModel(new CountingBackend(), new InlineUiDispatcher());
            vm.AttachPromptTools(new PromptModelTracker(Prefix), new FakePicker());
            vm.Dispose();
            Assert.False(vm.ShowPromptSuggestions);
            Assert.False(vm.AttachTableCommand.CanExecute(null));
            Assert.False(vm.TryConvertPastedTable("a\tb\n1\t2", out _));
        }

        private static async Task WaitAsync(Task task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(Timeout)).ConfigureAwait(false);
            Assert.Same(task, finished);
            await task.ConfigureAwait(false);
        }

        private sealed class FakePicker : ITablePicker
        {
            public string? Path { get; set; }

            public string? PickTableFile() => Path;
        }

        /// <summary>Bên trả lời giả: đếm số lượt, có thể chạy việc giữa lượt và giữ lượt chờ.</summary>
        private sealed class CountingBackend : IChatBackend
        {
            private int _turns;

            public int Turns => _turns;

            public Action? OnTurn { get; set; }

            public Task? Hold { get; set; }

            public string ModeDescription => "Chế độ thử";

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref _turns);
                OnTurn?.Invoke();
                if (Hold != null)
                {
                    await Hold.ConfigureAwait(false);
                }

                sink.AppendText("xong");
            }

            public void ResetConversation()
            {
            }
        }
    }
}
