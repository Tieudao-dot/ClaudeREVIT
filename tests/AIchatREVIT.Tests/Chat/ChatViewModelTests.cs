using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>View model khung chat: gửi, lặp lại, Dừng, lỗi, cuộc trò chuyện mới, đóng (giai đoạn 1).</summary>
    public sealed class ChatViewModelTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public void Start_ShowsModeAsSystemMessage_AndIsReady()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());

            ChatMessageViewModel welcome = Assert.Single(vm.Messages);
            Assert.Equal(ChatRole.System, welcome.Role);
            Assert.Contains("chưa nối bên trả lời thật", welcome.Text);
            Assert.False(vm.IsRunning);
            Assert.Equal(ChatTexts.StatusReady, vm.StatusText);
            Assert.Equal(ChatTexts.Send, vm.PrimaryActionText);
            Assert.False(vm.CanSend);
        }

        [Theory]
        [InlineData("xin chào")]
        [InlineData("Vẽ lưới trục 5 x 4 bước 6 m")]
        [InlineData("dòng 1\ndòng 2\n\n- mục **đậm**")]
        public async Task Send_EchoesExactText(string text)
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            vm.InputText = text;
            Assert.True(vm.CanSend);

            vm.Send();
            Assert.Equal(string.Empty, vm.InputText);
            await WaitAsync(vm.CurrentTurn);

            ChatMessageViewModel[] messages = vm.Messages.Skip(1).ToArray();
            Assert.Equal(2, messages.Length);
            Assert.Equal(ChatRole.User, messages[0].Role);
            Assert.Equal(text, messages[0].Text);
            Assert.Equal(ChatRole.Assistant, messages[1].Role);
            Assert.Equal(text, messages[1].Text);
            Assert.False(messages[1].IsStreaming);
            Assert.False(vm.IsRunning);
            Assert.Equal(ChatTexts.StatusReady, vm.StatusText);
        }

        [Fact]
        public async Task Send_TrimsSurroundingWhitespace()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            vm.InputText = "  \n chào \n ";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);
            Assert.Equal("chào", vm.Messages[1].Text);
            Assert.Equal("chào", vm.Messages[2].Text);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\n\n")]
        public void Send_IgnoresEmptyInput(string text)
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            vm.InputText = text;
            Assert.False(vm.CanSend);
            Assert.False(vm.SendCommand.CanExecute(null));
            Assert.False(vm.PrimaryCommand.CanExecute(null));

            vm.Send();
            Assert.Single(vm.Messages);
            Assert.False(vm.IsRunning);
        }

        [Fact]
        public async Task WhileRunning_PrimaryButtonBecomesStop_AndSendIsBlocked()
        {
            var backend = new ControlledBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "một";
            vm.Send();
            await Within(backend.Started.Task);

            Assert.True(vm.IsRunning);
            Assert.Equal(ChatTexts.Stop, vm.PrimaryActionText);
            Assert.Equal(ChatTexts.StopToolTip, vm.PrimaryActionToolTip);
            Assert.True(vm.StopCommand.CanExecute(null));
            Assert.True(vm.PrimaryCommand.CanExecute(null));

            // Gõ tiếp trong lúc chờ được. Đợt UX 2, đợt B (U1): Enter (SendCommand) không gửi ngay (CanSend vẫn sai, không có lượt thứ hai chạy chồng) mà
            // xếp tin vào hàng chờ; tin tự gửi khi lượt này xong (xem Ux2BTests).
            vm.InputText = "hai";
            Assert.False(vm.CanSend);
            Assert.True(vm.SendCommand.CanExecute(null));
            vm.SendCommand.Execute(null);
            Assert.Equal(3, vm.Messages.Count);
            Assert.Equal(string.Empty, vm.InputText);
            Assert.True(vm.HasQueuedMessage);
            Assert.Equal(1, backend.Calls);

            backend.Finish();
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task Stop_BeforeAnyText_RemovesEmptyAnswer_AndIsReadyAgain()
        {
            var backend = new ControlledBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "câu hỏi";
            vm.Send();
            await Within(backend.Started.Task);

            vm.PrimaryCommand.Execute(null); // Nút đang là "Dừng".

            Assert.False(vm.IsRunning);
            Assert.Equal(ChatTexts.StatusStopped, vm.StatusText);
            Assert.DoesNotContain(vm.Messages, m => m.Role == ChatRole.Assistant);
            Assert.Equal(ChatTexts.NoticeStoppedEmpty, vm.Messages.Last().Text);
            Assert.True(await Within(backend.Cancelled.Task));
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task Stop_AfterSomeText_KeepsPartialAnswer_AndIgnoresLateText()
        {
            var backend = new ControlledBackend { IgnoreCancellation = true };
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "câu hỏi";
            vm.Send();
            await Within(backend.Started.Task);

            backend.Sink!.AppendText("phần đầu");
            vm.Stop();

            ChatMessageViewModel answer = vm.Messages.Single(m => m.Role == ChatRole.Assistant);
            Assert.Equal("phần đầu", answer.Text);
            Assert.False(answer.IsStreaming);
            Assert.Equal(ChatTexts.NoticeStopped, vm.Messages.Last().Text);

            // Bên trả lời không chịu dừng và vẫn gửi chữ: khung chat bỏ qua.
            backend.Sink.AppendText(" phần sau");
            backend.Sink.ReportStatus("không được hiện");
            backend.Sink.ReportNotice("không được hiện");
            backend.Finish();
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal("phần đầu", answer.Text);
            Assert.Equal(ChatTexts.StatusStopped, vm.StatusText);
            Assert.DoesNotContain(vm.Messages, m => m.Text == "không được hiện");
        }

        [Fact]
        public async Task Stop_WithDelayedEchoBackend_EndsQuickly()
        {
            var options = new EchoChatBackendOptions(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30));
            var vm = new ChatViewModel(new EchoChatBackend(options), new InlineUiDispatcher());
            vm.InputText = "chờ lâu";
            vm.Send();
            Assert.True(vm.IsRunning);

            vm.Stop();
            Assert.False(vm.IsRunning);

            // Lượt bị huỷ kết thúc ngay, không chờ hết 30 giây.
            Task finished = await Task.WhenAny(vm.CurrentTurn, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.Same(vm.CurrentTurn, finished);
        }

        [Fact]
        public async Task CanSendAgain_AfterStop()
        {
            var options = new EchoChatBackendOptions(TimeSpan.FromSeconds(30), TimeSpan.Zero, TimeSpan.Zero);
            var backend = new SwitchableBackend(new EchoChatBackend(options));
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "lần một";
            vm.Send();
            vm.Stop();
            await WaitAsync(vm.CurrentTurn);

            backend.Inner = new EchoChatBackend(EchoChatBackendOptions.Immediate);
            vm.InputText = "lần hai";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal("lần hai", vm.Messages.Last().Text);
            Assert.Equal(ChatRole.Assistant, vm.Messages.Last().Role);
            Assert.Equal(ChatTexts.StatusReady, vm.StatusText);
        }

        [Fact]
        public async Task BackendError_ShowsVietnameseMessage_AndRecovers()
        {
            var vm = new ChatViewModel(new ThrowingBackend(new ChatBackendException("Chưa cài Claude Code.")), new InlineUiDispatcher());
            vm.InputText = "xin chào";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            ChatMessageViewModel last = vm.Messages.Last();
            Assert.Equal(ChatRole.System, last.Role);
            Assert.True(last.IsError);
            Assert.Equal(ChatTexts.NoticeErrorPrefix + "Chưa cài Claude Code.", last.Text);
            Assert.DoesNotContain(vm.Messages, m => m.Role == ChatRole.Assistant);
            Assert.False(vm.IsRunning);
            Assert.Equal(ChatTexts.StatusError, vm.StatusText);
        }

        [Fact]
        public async Task UnexpectedError_IsReportedWithDetails()
        {
            var vm = new ChatViewModel(new ThrowingBackend(new InvalidOperationException("hỏng")), new InlineUiDispatcher());
            vm.InputText = "x";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            ChatMessageViewModel last = vm.Messages.Last();
            Assert.True(last.IsError);
            Assert.StartsWith(ChatTexts.NoticeUnexpectedError, last.Text);
            Assert.Contains("InvalidOperationException: hỏng", last.Text);
        }

        [Fact]
        public async Task UnexpectedError_Details_AreRedacted_AndShortened()
        {
            // Bước test giai đoạn 2: câu báo của lỗi không mong muốn có thể chứa chữ lấy từ bên ngoài; phải che như mọi chi
            // tiết lỗi khác.
            string secretMessage = "boom token=abc123 for an" + "@" + "example.com " + new string('z', 1000);
            var vm = new ChatViewModel(new ThrowingBackend(new InvalidOperationException(secretMessage)), new InlineUiDispatcher());
            vm.InputText = "x";
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            string text = vm.Messages.Last().Text;
            Assert.Contains("InvalidOperationException: boom token=[mã] for [email]", text);
            Assert.DoesNotContain("abc123", text);
            Assert.DoesNotContain("@", text);
            Assert.True(text.Length < ChatTexts.NoticeUnexpectedError.Length + 400);
        }

        [Fact]
        public async Task StatusAndNotices_FromBackend_AreShown()
        {
            var backend = new ControlledBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "x";
            vm.Send();
            await Within(backend.Started.Task);

            backend.Sink!.ReportStatus("Đang thử lại…");
            Assert.Equal("Đang thử lại…", vm.StatusText);

            // Tin hệ thống tới trước chữ trả lời thì đứng trước câu trả lời.
            backend.Sink.ReportNotice("Mạng chậm.");
            int notice = vm.Messages.ToList().FindIndex(m => m.Text == "Mạng chậm.");
            int answer = vm.Messages.ToList().FindIndex(m => m.Role == ChatRole.Assistant);
            Assert.True(notice >= 0 && notice < answer);

            backend.Finish();
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task NewConversation_ClearsMessages_StopsRunningTurn_AndResetsBackend()
        {
            var backend = new ControlledBackend();
            // Đợt UX 2, đợt B (chủ dự án chốt 15/12/2026): bấm "Cuộc trò chuyện mới" lúc đang chạy dở thì hỏi lại bằng thẻ; ở đây khách chọn đồng ý.
            var vm = new ChatViewModel(backend, new InlineUiDispatcher(), null, new ConfirmingPrompts(true));
            vm.InputText = "x";
            vm.Send();
            await Within(backend.Started.Task);

            vm.NewConversationCommand.Execute(null);

            Assert.False(vm.IsRunning);
            Assert.Equal(1, backend.ResetCount);
            ChatMessageViewModel welcome = Assert.Single(vm.Messages);
            Assert.Equal(ChatRole.System, welcome.Role);
            Assert.Equal(ChatTexts.StatusReady, vm.StatusText);
            Assert.True(await Within(backend.Cancelled.Task));
        }

        [Fact]
        public async Task Dispose_CancelsRunningTurn_AndDisablesCommands()
        {
            var backend = new ControlledBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "x";
            vm.Send();
            await Within(backend.Started.Task);

            vm.Dispose();
            vm.Dispose(); // Gọi hai lần vẫn an toàn.

            Assert.True(await Within(backend.Cancelled.Task));
            vm.InputText = "y";
            Assert.False(vm.CanSend);
            Assert.False(vm.SendCommand.CanExecute(null));
            Assert.False(vm.NewConversationCommand.CanExecute(null));
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task Dispose_EndsStreaming_AndTellsTheUi()
        {
            var backend = new ControlledBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "x";
            vm.Send();
            await Within(backend.Started.Task);
            ChatMessageViewModel answer = vm.Messages.Single(m => m.Role == ChatRole.Assistant);
            var changed = new System.Collections.Generic.List<string?>();
            vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            vm.Dispose();

            Assert.False(vm.IsRunning);
            Assert.False(answer.IsStreaming);
            Assert.Contains(nameof(ChatViewModel.IsRunning), changed);
            Assert.Contains(nameof(ChatViewModel.PrimaryActionText), changed);
            Assert.False(vm.PrimaryCommand.CanExecute(null));
            await WaitAsync(vm.CurrentTurn);
        }

        [Fact]
        public async Task SendRightAfterStop_WaitsForPreviousBackendTurn_NeverOverlaps()
        {
            // Bên trả lời chậm dừng (giai đoạn 2: claude.exe cần thời gian để tắt): lượt mới không được chạy chồng.
            var backend = new GatedBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "một";
            vm.Send();
            await Within(backend.Started[0].Task);
            vm.Stop();
            Assert.False(vm.IsRunning);

            vm.InputText = "hai";
            vm.Send();
            Assert.True(vm.IsRunning);
            Assert.Equal(ChatTexts.Stop, vm.PrimaryActionText);
            await Task.Delay(200);
            Assert.False(backend.Started[1].Task.IsCompleted, "lượt hai không được gọi bên trả lời khi lượt một chưa trả về");

            backend.Release[0].TrySetResult(true);
            await Within(backend.Started[1].Task);
            backend.Release[1].TrySetResult(true);
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal(1, backend.MaxConcurrentTurns);
            Assert.Equal(new[] { "một", "hai" }, backend.Requests);
            Assert.Equal("đáp 1", vm.Messages.Last().Text);
            Assert.False(vm.IsRunning);
            Assert.Equal(ChatTexts.StatusReady, vm.StatusText);
        }

        [Fact]
        public async Task StopWhileWaitingForPreviousTurn_SkipsBackendCall()
        {
            var backend = new GatedBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.InputText = "một";
            vm.Send();
            await Within(backend.Started[0].Task);
            vm.Stop();

            vm.InputText = "hai";
            vm.Send();
            Task waitingTurn = vm.CurrentTurn;
            vm.Stop(); // Dừng khi lượt hai còn đang chờ lượt một.
            await WaitAsync(waitingTurn); // Kết thúc ngay, không chờ lượt một.

            vm.InputText = "ba";
            vm.Send();
            backend.Release[0].TrySetResult(true);
            await Within(backend.Started[1].Task);
            backend.Release[1].TrySetResult(true);
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal(new[] { "một", "ba" }, backend.Requests);
            Assert.Equal(1, backend.MaxConcurrentTurns);
            Assert.Equal("đáp 1", vm.Messages.Last().Text);
        }

        [Fact]
        public async Task SinkCalledFromManyThreads_AllChangesHappenOnUiThread_NothingLost()
        {
            using (var ui = new SingleThreadUiDispatcher())
            {
                var backend = new ControlledBackend();
                ChatViewModel vm = ui.Invoke(() => new ChatViewModel(backend, ui));
                var wrongThread = 0;
                void Check()
                {
                    if (!ui.IsUiThread)
                    {
                        Interlocked.Increment(ref wrongThread);
                    }
                }

                ui.Invoke(() =>
                {
                    vm.PropertyChanged += (_, _) => Check();
                    vm.Messages.CollectionChanged += (_, _) => Check();
                    vm.InputText = "nhiều luồng";
                    vm.Send();
                    vm.Messages.Single(m => m.Role == ChatRole.Assistant).PropertyChanged += (_, _) => Check();
                    return 0;
                });
                await Within(backend.Started.Task);

                const int threads = 8;
                const int pieces = 200;
                using (var go = new ManualResetEventSlim(false))
                {
                    Task[] writers = Enumerable.Range(0, threads).Select(t => Task.Run(() =>
                    {
                        go.Wait();
                        for (int i = 0; i < pieces; i++)
                        {
                            backend.Sink!.AppendText("x");
                            if (i % 50 == 0)
                            {
                                backend.Sink.ReportStatus("đang viết " + t);
                                backend.Sink.ReportNotice("tin " + t + "." + i);
                            }
                        }
                    })).ToArray();
                    go.Set();
                    await WaitAsync(Task.WhenAll(writers));
                }

                backend.Finish();
                await WaitAsync(vm.CurrentTurn);
                ui.Invoke(() => 0); // Chờ mọi việc đã gửi về luồng giao diện chạy xong.

                ChatMessageViewModel answer = ui.Invoke(() => vm.Messages.Single(m => m.Role == ChatRole.Assistant));
                Assert.Equal(new string('x', threads * pieces), answer.Text);
                Assert.Equal(threads * (pieces / 50), ui.Invoke(() => vm.Messages.Count(m => m.Text.StartsWith("tin ", StringComparison.Ordinal))));
                Assert.False(ui.Invoke(() => vm.IsRunning));
                Assert.Equal(0, wrongThread);
            }
        }

        [Fact]
        public async Task ManyTurns_AllEchoInOrder()
        {
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            for (int i = 0; i < 20; i++)
            {
                vm.InputText = "câu " + i;
                vm.Send();
                await WaitAsync(vm.CurrentTurn);
            }

            Assert.Equal(1 + 40, vm.Messages.Count);
            for (int i = 0; i < 20; i++)
            {
                Assert.Equal("câu " + i, vm.Messages[1 + (2 * i)].Text);
                Assert.Equal("câu " + i, vm.Messages[2 + (2 * i)].Text);
            }
        }

        [Fact]
        public void PropertyChanged_IsRaisedForButtonText()
        {
            var backend = new ControlledBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            var changed = new System.Collections.Generic.List<string?>();
            vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
            int canExecuteChanged = 0;
            vm.PrimaryCommand.CanExecuteChanged += (_, _) => canExecuteChanged++;

            vm.InputText = "x";
            vm.Send();

            Assert.Contains(nameof(ChatViewModel.CanSend), changed);
            Assert.Contains(nameof(ChatViewModel.PrimaryActionText), changed);
            Assert.Contains(nameof(ChatViewModel.IsRunning), changed);
            Assert.Contains(nameof(ChatViewModel.StatusText), changed);
            Assert.True(canExecuteChanged > 0);
            vm.Dispose();
        }

        [Fact]
        public void SkillsPanel_Toggles_AndExplainsWhenSkillsAreUnavailable()
        {
            // Giai đoạn 5: mục Skill vẽ đã có thật. Lời báo chỉ hiện khi kho skill không mở được (chưa gắn mục Skill vẽ),
            // và không còn hứa "bản sau".
            var vm = new ChatViewModel(new EchoChatBackend(EchoChatBackendOptions.Immediate), new InlineUiDispatcher());
            Assert.False(vm.IsSkillsPanelOpen);
            vm.ToggleSkillsCommand.Execute(null);
            Assert.True(vm.IsSkillsPanelOpen);
            vm.ToggleSkillsCommand.Execute(null);
            Assert.False(vm.IsSkillsPanelOpen);
            Assert.Equal("Skill vẽ", vm.SkillsHeader);
            Assert.Null(vm.Skills);
            Assert.False(vm.HasSkills);
            Assert.True(vm.IsSkillsUnavailable);
            Assert.Contains("chưa dùng được", vm.SkillsPlaceholder);
            Assert.DoesNotContain("bản sau", vm.SkillsPlaceholder);
        }

        [Fact]
        public void MessageText_IsParsedAsMarkdown()
        {
            var message = new ChatMessageViewModel(ChatRole.Assistant, "- một\n- hai");
            Assert.Equal(2, message.Blocks.Count);
            Assert.Equal("Trợ lý", message.RoleLabel);
            Assert.Equal("Bạn", new ChatMessageViewModel(ChatRole.User, "x").RoleLabel);
            Assert.Equal("Hệ thống", new ChatMessageViewModel(ChatRole.System, "x").RoleLabel);
        }

        [Theory]
        [InlineData(true, false, false, false, ChatInputKeyAction.Submit)]
        [InlineData(true, true, false, false, ChatInputKeyAction.None)]
        [InlineData(true, false, true, false, ChatInputKeyAction.Submit)]
        [InlineData(true, false, false, true, ChatInputKeyAction.Submit)]
        [InlineData(false, false, false, false, ChatInputKeyAction.None)]
        [InlineData(false, true, false, false, ChatInputKeyAction.None)]
        public void InputKeys_EnterSends_ShiftEnterBreaksLine(bool enter, bool shift, bool control, bool alt, ChatInputKeyAction expected)
        {
            Assert.Equal(expected, ChatInputKeys.Decide(enter, shift, control, alt));
        }

        private static async Task<T> Within<T>(Task<T> task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(Timeout));
            Assert.Same(task, finished);
            return await task;
        }

        private static async Task WaitAsync(Task task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(Timeout));
            Assert.Same(task, finished);
            await task;
        }

        private sealed class ConfirmingPrompts : IChatPrompts
        {
            private readonly bool _answer;

            public ConfirmingPrompts(bool answer)
            {
                _answer = answer;
            }

            public bool Confirm(string title, string message, string confirmText, string cancelText) => _answer;

        }

        /// <summary>Bên trả lời do test điều khiển: chờ tới khi test gọi Finish hoặc bị huỷ.</summary>
        private sealed class ControlledBackend : IChatBackend
        {
            private readonly TaskCompletionSource<bool> _finish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _running;
            private int _maxConcurrentTurns;

            /// <summary>Số lượt chạy cùng lúc nhiều nhất từng thấy (khung chat phải giữ là 1).</summary>
            public int MaxConcurrentTurns => Volatile.Read(ref _maxConcurrentTurns);

            /// <summary>Số lần khung chat gọi RunTurnAsync.</summary>
            public int Calls { get; private set; }

            public TaskCompletionSource<bool> Started { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> Cancelled { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public IChatTurnSink? Sink { get; private set; }

            public bool IgnoreCancellation { get; set; }

            public int ResetCount { get; private set; }

            public string ModeDescription => "Thử";

            public void Finish() => _finish.TrySetResult(true);

            public void ResetConversation() => ResetCount++;

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                int running = Interlocked.Increment(ref _running);
                InterlockedMax(ref _maxConcurrentTurns, running);
                Calls++;
                Sink = sink;
                try
                {
                    using (cancellationToken.Register(() => Cancelled.TrySetResult(true)))
                    {
                        Started.TrySetResult(true);
                        if (IgnoreCancellation)
                        {
                            await _finish.Task.ConfigureAwait(false);
                            return;
                        }

                        var cancelledTask = Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
                        await Task.WhenAny(_finish.Task, cancelledTask).ConfigureAwait(false);
                    }
                }
                finally
                {
                    // Ghi nhận "đã bị huỷ" cả ở đây, không chỉ trong hàm đăng ký ở trên. Lý do (lỗi CI net48, xem
                    // docs/ban-giao/gd1-test.md): Cancel() chạy lần lượt các hàm đăng ký, hàm của Task.Delay (đăng ký
                    // sau, chạy trước) làm lượt này chạy tiếp trên luồng khác; lượt ra khỏi khối using và gỡ hàm đăng
                    // ký bên trên trước khi Cancel() tới lượt gọi nó. Trên .NET Framework điều này xảy ra gần như mọi
                    // lần, nên tín hiệu Cancelled không bao giờ bật dù lượt đã bị huỷ đúng.
                    if (cancellationToken.IsCancellationRequested)
                    {
                        Cancelled.TrySetResult(true);
                    }

                    Interlocked.Decrement(ref _running);
                }

                cancellationToken.ThrowIfCancellationRequested();
            }

            private static void InterlockedMax(ref int target, int value)
            {
                int current;
                while (value > (current = Volatile.Read(ref target)))
                {
                    Interlocked.CompareExchange(ref target, value, current);
                }
            }
        }

        /// <summary>Bên trả lời không chịu dừng: lượt thứ i chỉ trả về khi test gọi Release[i] (giả claude.exe tắt chậm).</summary>
        private sealed class GatedBackend : IChatBackend
        {
            private readonly object _gate = new object();
            private int _index = -1;
            private int _running;
            private int _maxConcurrentTurns;

            public TaskCompletionSource<bool>[] Started { get; } = NewSources(5);

            public TaskCompletionSource<bool>[] Release { get; } = NewSources(5);

            public System.Collections.Generic.List<string> Requests { get; } = new System.Collections.Generic.List<string>();

            public int MaxConcurrentTurns => Volatile.Read(ref _maxConcurrentTurns);

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                int index = Interlocked.Increment(ref _index);
                lock (_gate)
                {
                    _running++;
                    _maxConcurrentTurns = Math.Max(_maxConcurrentTurns, _running);
                    Requests.Add(request.Text);
                }

                try
                {
                    Started[index].TrySetResult(true);
                    await Release[index].Task.ConfigureAwait(false);
                    sink.AppendText("đáp " + index);
                }
                finally
                {
                    lock (_gate)
                    {
                        _running--;
                    }
                }
            }

            private static TaskCompletionSource<bool>[] NewSources(int count) =>
                Enumerable.Range(0, count)
                    .Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously))
                    .ToArray();
        }

        /// <summary>Luồng giao diện giả: một luồng riêng chạy lần lượt các việc được gửi tới, như Dispatcher của WPF.</summary>
        private sealed class SingleThreadUiDispatcher : IUiDispatcher, IDisposable
        {
            private readonly System.Collections.Concurrent.BlockingCollection<Action> _queue = new System.Collections.Concurrent.BlockingCollection<Action>();
            private readonly Thread _thread;

            public SingleThreadUiDispatcher()
            {
                _thread = new Thread(() =>
                {
                    foreach (Action action in _queue.GetConsumingEnumerable())
                    {
                        action();
                    }
                })
                {
                    IsBackground = true,
                    Name = "Luồng giao diện giả",
                };
                _thread.Start();
            }

            public bool IsUiThread => Thread.CurrentThread == _thread;

            public void Post(Action action) => _queue.Add(action);

            public T Invoke<T>(Func<T> func)
            {
                var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
                Post(() =>
                {
                    try
                    {
                        done.SetResult(func());
                    }
                    catch (Exception ex)
                    {
                        done.SetException(ex);
                    }
                });
                Assert.True(done.Task.Wait(Timeout), "luồng giao diện giả không trả lời");
                return done.Task.Result;
            }

            public void Dispose()
            {
                _queue.CompleteAdding();
                _thread.Join(Timeout);
                _queue.Dispose();
            }
        }

        private sealed class ThrowingBackend : IChatBackend
        {
            private readonly Exception _error;

            public ThrowingBackend(Exception error)
            {
                _error = error;
            }

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                throw _error;
            }
        }

        private sealed class SwitchableBackend : IChatBackend
        {
            public SwitchableBackend(IChatBackend inner)
            {
                Inner = inner;
            }

            public IChatBackend Inner { get; set; }

            public string ModeDescription => Inner.ModeDescription;

            public void ResetConversation() => Inner.ResetConversation();

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken) =>
                Inner.RunTurnAsync(request, sink, cancellationToken);
        }
    }
}
