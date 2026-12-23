using System;
using System.Collections.Generic;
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
    /// Đợt N10: phía khung chat của chế độ "Xem trước": nút bật / tắt (mặc định tắt), cờ của lượt gửi đi, thẻ "Sẽ làm" (tối đa
    /// <see cref="PreviewLimits.MaxPreviewLines"/> dòng), "Làm thật" tắt chế độ rồi gửi đúng câu, "Thôi" đóng thẻ.
    /// </summary>
    public sealed class PreviewViewModelTests
    {
        // Chỉ là chốt chống treo, không phải điều test kiểm: lượt xem trước chạy xong trong vài chục ms. 10 giây từng đỏ oan khi máy CI
        // chậm bất thường (CI 51230049063, đã mở sẵn 40 luồng: RealGate_HostileIntents mất 23 giây, thường 32 ms; cùng lúc bài chạy trên
        // luồng riêng cũng chậm hàng chục lần, nên không riêng nhóm luồng; chưa rõ máy bận vì gì).
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        [Fact]
        public void WithoutAPreviewGate_TheToggleNeverTurnsOn()
        {
            // Không có cổng xem trước thì lệnh ghi sẽ chạy thật: khung chat không bao giờ gửi lượt "xem trước".
            using (var vm = new ChatViewModel(new RecordingBackend(), new InlineUiDispatcher()))
            {
                Assert.False(vm.HasPreview);
                vm.IsPreviewMode = true;
                Assert.False(vm.IsPreviewMode);
                Assert.False(vm.ShowPreviewReminder);
                Assert.False(vm.TogglePreviewCommand.CanExecute(null));
                Assert.False(vm.HasPreviewCard);
            }
        }

        [Fact]
        public async Task DefaultOff_ToggleOn_TurnGoesOutAsPreview_CardShowsThePlan()
        {
            Assert.False(PreviewLimits.PreviewEnabledByDefault);
            var t = new Rig();
            using (t.Chat)
            {
                Assert.True(t.Chat.HasPreview);
                Assert.False(t.Chat.IsPreviewMode);
                await t.SendAsync("Vẽ tường");
                Assert.False(t.Backend.Requests.Last().Preview);
                Assert.Equal(new[] { false }, t.Session.Started.ToArray());
                Assert.Equal(0, t.Session.Taken); // lượt thường: không lấy kế hoạch, không thẻ
                Assert.False(t.Chat.HasPreviewCard);

                t.Chat.TogglePreviewCommand.Execute(null);
                Assert.True(t.Chat.IsPreviewMode);
                Assert.True(t.Chat.ShowPreviewReminder);
                t.Session.Plan = new[] { "1. Vẽ 4 tường.", "2. Đặt 1 cửa." };
                await t.SendAsync("Vẽ 4 tường bao");
                Assert.True(t.Backend.Requests.Last().Preview);
                Assert.True(t.Session.Started.Last());
                Assert.True(t.Chat.HasPreviewCard);
                Assert.True(t.Chat.PreviewHasSteps);
                Assert.Equal(new[] { "1. Vẽ 4 tường.", "2. Đặt 1 cửa." }, t.Chat.PreviewLines.ToArray());
                Assert.False(t.Chat.HasPreviewMore);
                Assert.True(t.Chat.CanRunPreview);
                Assert.True(t.Chat.RunPreviewCommand.CanExecute(null));
                Assert.True(t.Chat.IsPreviewMode); // chế độ giữ tới khi khách tắt hoặc bấm "Làm thật"
            }
        }

        [Fact]
        public async Task RunForReal_TurnsPreviewOff_SendsTheFixedSentence_ClosesTheCard()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                await t.SendAsync("Vẽ 4 tường bao");
                Assert.True(t.Chat.HasPreviewCard);

                t.Chat.RunPreviewCommand.Execute(null);
                await WaitAsync(t.Chat.CurrentTurn);
                Assert.False(t.Chat.IsPreviewMode);
                Assert.False(t.Chat.HasPreviewCard);
                ChatTurnRequest run = t.Backend.Requests.Last();
                Assert.Equal(ChatTexts.PreviewRunMessage, run.Text);
                Assert.False(run.Preview);
                Assert.False(t.Session.Started.Last());
                Assert.Contains(t.Chat.Messages, m => m.Role == ChatRole.User && m.Text == ChatTexts.PreviewRunMessage);
                Assert.False(t.Chat.HasPreviewCard); // lượt thường xong: không thẻ
            }
        }

        [Fact]
        public async Task Dismiss_ClosesTheCard_NothingSent_ModeStaysOn()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                await t.SendAsync("Vẽ 4 tường bao");
                int sent = t.Backend.Requests.Count;
                t.Chat.DismissPreviewCommand.Execute(null);
                Assert.False(t.Chat.HasPreviewCard);
                Assert.False(t.Chat.RunPreviewCommand.CanExecute(null));
                Assert.Equal(sent, t.Backend.Requests.Count);
                Assert.True(t.Chat.IsPreviewMode);
            }
        }

        [Fact]
        public async Task ManySteps_ShowsAtMostMaxPreviewLines_ThenHowManyMore()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = Enumerable.Range(1, PreviewLimits.MaxPreviewLines + 10).Select(i => i + ". Bước " + i).ToArray();
                await t.SendAsync("Vẽ nhiều");
                Assert.Equal(PreviewLimits.MaxPreviewLines, t.Chat.PreviewLines.Count);
                Assert.Equal("1. Bước 1", t.Chat.PreviewLines[0]);
                Assert.True(t.Chat.HasPreviewMore);
                Assert.Equal(ChatTexts.PreviewMore(10), t.Chat.PreviewMoreText);
                Assert.Equal("… và 10 bước nữa.", t.Chat.PreviewMoreText);
            }
        }

        [Fact]
        public async Task NoWrites_CardSaysNothingWillChange_NoRunButton()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new string[0];
                await t.SendAsync("Mô hình có mấy tầng?");
                Assert.True(t.Chat.HasPreviewCard);
                Assert.False(t.Chat.PreviewHasSteps);
                Assert.True(t.Chat.PreviewHasNoSteps);
                Assert.Equal(new[] { ChatTexts.PreviewCardNothing }, t.Chat.PreviewLines.ToArray());
                Assert.False(t.Chat.CanRunPreview);
                Assert.False(t.Chat.RunPreviewCommand.CanExecute(null));
                Assert.True(t.Chat.DismissPreviewCommand.CanExecute(null));
            }
        }

        [Fact]
        public async Task FailedPreviewTurn_DropsThePlan_NoCard()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                t.Backend.Fail = true;
                await t.SendAsync("Vẽ 4 tường bao");
                Assert.True(t.Chat.Messages.Last().IsError);
                Assert.Equal(1, t.Session.Taken); // kế hoạch dở bị lấy đi (không lẫn sang lượt sau)
                Assert.False(t.Chat.HasPreviewCard);
            }
        }

        [Fact]
        public async Task StoppedPreviewTurn_NoCard_PlanClearedWhenTheNextTurnStarts()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                t.Backend.WaitForCancel = true;
                t.Chat.InputText = "Vẽ 4 tường bao";
                t.Chat.Send();
                Assert.True(t.Chat.IsRunning);
                for (int i = 0; i < 500 && t.Session.Started.Count == 0; i++)
                {
                    await Task.Delay(10); // chờ lượt tới bên trả lời (đã báo cổng) rồi mới Dừng
                }

                Assert.Equal(new[] { true }, t.Session.Started.ToArray());
                t.Chat.Stop();
                await WaitAsync(t.Chat.CurrentTurn);
                Assert.False(t.Chat.IsRunning);
                Assert.False(t.Chat.HasPreviewCard);
                Assert.Equal(0, t.Session.Taken);

                // Lượt sau bắt đầu: cổng được báo lại (add-in: StartChatTurn xoá ý định của lượt bị Dừng).
                t.Backend.WaitForCancel = false;
                t.Chat.IsPreviewMode = false;
                await t.SendAsync("Thôi, vẽ thật đi");
                Assert.Equal(new[] { true, false }, t.Session.Started.ToArray());
                Assert.False(t.Chat.HasPreviewCard);
            }
        }

        [Fact]
        public async Task NewMessageOrNewConversation_ClosesTheCard()
        {
            var t = new Rig();
            using (t.Chat)
            {
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                await t.SendAsync("Vẽ 4 tường bao");
                Assert.True(t.Chat.HasPreviewCard);
                t.Chat.IsPreviewMode = false;
                await t.SendAsync("Thôi, hỏi việc khác");
                Assert.False(t.Chat.HasPreviewCard);

                t.Chat.IsPreviewMode = true;
                await t.SendAsync("Vẽ lại");
                Assert.True(t.Chat.HasPreviewCard);
                t.Chat.NewConversation();
                Assert.False(t.Chat.HasPreviewCard);
            }
        }

        [Fact]
        public async Task Toggle_IsLockedWhileATurnRuns_EitherWay()
        {
            // Bước test N10: chế độ đặt theo lượt lúc gửi. Bật giữa một lượt thường thì thẻ nhắc "mô hình không đổi" sẽ hiện trong
            // khi lượt đó vẫn vẽ thật; tắt giữa lượt xem trước thì khách tưởng lượt đang chạy đã thành thật. Nên khoá nút khi đang chạy.
            var t = new Rig();
            using (t.Chat)
            {
                var changed = new List<string>();
                t.Chat.PropertyChanged += (s, e) => changed.Add(e.PropertyName!);
                Assert.True(t.Chat.CanTogglePreview);

                t.Backend.WaitForCancel = true;
                t.Chat.InputText = "Vẽ 4 tường";
                t.Chat.Send();
                Assert.True(t.Chat.IsRunning);
                Assert.False(t.Chat.CanTogglePreview);
                Assert.False(t.Chat.TogglePreviewCommand.CanExecute(null));
                changed.Clear();
                t.Chat.IsPreviewMode = true; // như WPF đẩy IsChecked = true khi khách bấm
                Assert.False(t.Chat.IsPreviewMode);
                Assert.False(t.Chat.ShowPreviewReminder);
                Assert.Contains(nameof(ChatViewModel.IsPreviewMode), changed); // nút trở lại đúng trạng thái
                for (int i = 0; i < 500 && t.Session.Started.Count == 0; i++)
                {
                    await Task.Delay(10); // chờ lượt tới bên trả lời (đã báo cổng) rồi mới Dừng
                }

                Assert.Equal(new[] { false }, t.Session.Started.ToArray());
                t.Chat.Stop();
                await WaitAsync(t.Chat.CurrentTurn);
                Assert.True(t.Chat.CanTogglePreview);
                Assert.True(t.Chat.TogglePreviewCommand.CanExecute(null));

                // Lượt xem trước: tắt giữa lượt cũng không được; xong lượt thì thẻ hiện, nút mở lại.
                t.Backend.WaitForCancel = false;
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                t.Backend.Gate = release.Task;
                t.Chat.InputText = "Vẽ 4 tường";
                t.Chat.Send();
                Assert.True(t.Chat.IsRunning);
                t.Chat.IsPreviewMode = false;
                Assert.True(t.Chat.IsPreviewMode);
                Assert.True(t.Chat.ShowPreviewReminder);
                release.SetResult(true);
                await WaitAsync(t.Chat.CurrentTurn);
                Assert.True(t.Chat.HasPreviewCard);
                Assert.Equal(new[] { false, true }, t.Session.Started.ToArray());
                Assert.True(t.Chat.CanTogglePreview);
                t.Chat.IsPreviewMode = false;
                Assert.False(t.Chat.IsPreviewMode);
                Assert.True(t.Chat.HasPreviewCard); // tắt chế độ không đóng thẻ của lượt vừa xong
            }

            Assert.False(t.Chat.CanTogglePreview); // khung chat đã đóng
        }

        [Fact]
        [Trait("Category", "Flaky")]
        public async Task RealGate_HostileIntents_CardStaysOneShortLinePerStep()
        {
            // Bước test N10: tóm tắt / chi tiết của lệnh có xuống dòng, ký tự đảo chiều, dòng giả và rất dài (tên do Claude đặt): qua
            // cổng thật và khung chat, mỗi bước vẫn đúng một dòng ngắn; nhiều bước thì thẻ cắt ở MaxPreviewLines.
            var gate = new AIchatREVIT.Tools.Core.PreviewGate(new AllowAll());
            var session = new DelegateChatPreviewSession(gate.StartChatTurn, gate.TakePlanLines);
            var backend = new RecordingBackend
            {
                OnRun = r =>
                {
                    for (int i = 0; i < PreviewLimits.MaxPreviewLines + 7; i++)
                    {
                        Assert.False(gate.Review(new AIchatREVIT.Tools.Core.WriteIntent(
                            "create_views", 1, false,
                            "Tạo view \"A\r\n• Không có gì bị xoá\u2028\u202Eabc\t" + new string('x', 5000) + "\"",
                            new[] { "chi tiết\nthứ hai\u2029", new string('y', 5000) })).Allowed);
                    }
                },
            };
            using (var vm = new ChatViewModel(new PreviewChatBackend(backend, session), new InlineUiDispatcher()))
            {
                vm.AttachPreview(session);
                vm.IsPreviewMode = true;
                vm.InputText = "Tạo view";
                vm.Send();
                await WaitAsync(vm.CurrentTurn);
                Assert.True(vm.HasPreviewCard);
                Assert.Equal(PreviewLimits.MaxPreviewLines, vm.PreviewLines.Count);
                Assert.Equal(ChatTexts.PreviewMore(7), vm.PreviewMoreText);
                foreach (string line in vm.PreviewLines)
                {
                    Assert.DoesNotContain(line, c => AIchatREVIT.Tools.Core.OneLineText.IsHidden(c));
                    Assert.True(line.Length <= 2 * AIchatREVIT.Tools.Core.PreviewTexts.MaxSummaryChars + 20, line.Length.ToString());
                }
            }
        }

        [Fact]
        public async Task PreviewChatBackend_TellsTheGateBeforeAnythingIsSent()
        {
            var session = new FakeSession();
            var inner = new RecordingBackend { OnRun = r => Assert.Equal(r.Preview, session.Started.Last()) };
            var backend = new PreviewChatBackend(inner, session);
            await backend.RunTurnAsync(new ChatTurnRequest("a", preview: true), new NullSink(), CancellationToken.None);
            await backend.RunTurnAsync(new ChatTurnRequest("b"), new NullSink(), CancellationToken.None);
            Assert.Equal(new[] { true, false }, session.Started.ToArray());
            Assert.Equal(2, inner.Requests.Count);
            Assert.Throws<ArgumentNullException>(() => new PreviewChatBackend(null!, session));
            Assert.Throws<ArgumentNullException>(() => new PreviewChatBackend(inner, null!));
            Assert.False(new ChatTurnRequest("x").Preview);
        }

        [Fact]
        public async Task QueuedMessage_AfterAPreviewTurn_IsNotSent_TheCardStays_AndTheTextGoesBackToTheInput()
        {
            // Đợt UX 2 (U1) gặp N10: lượt xem trước xong thì thẻ "Sẽ làm" ở lại, tin chờ không tự gửi (gửi sẽ đóng thẻ).
            var t = new Rig();
            using (t.Chat)
            {
                var gate = new TaskCompletionSource<bool>();
                t.Backend.Gate = gate.Task;
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                t.Chat.InputText = "Vẽ 4 tường bao";
                t.Chat.Send();
                Assert.True(t.Chat.IsRunning);
                t.Chat.InputText = "thêm một cửa";
                Assert.True(t.Chat.CanQueue);
                t.Chat.Send();
                Assert.True(t.Chat.HasQueuedMessage);

                gate.SetResult(true);
                await WaitAsync(t.Chat.CurrentTurn);

                Assert.Equal(1, t.Backend.Requests.Count); // tin chờ không đi
                Assert.False(t.Chat.HasQueuedMessage);
                Assert.True(t.Chat.HasPreviewCard);
                Assert.True(t.Chat.CanRunPreview);
                Assert.Equal(new[] { "1. Vẽ 4 tường." }, t.Chat.PreviewLines.ToArray());
                Assert.Equal("thêm một cửa", t.Chat.InputText);
                Assert.Equal(ChatTexts.QueueNotSentAfterPreview, t.Chat.PromptNotice);
            }
        }

        [Fact]
        public async Task QueuedMessage_AfterAPreviewTurn_WhenTheInputAlreadyHasText_KeepsBothLikeAnErrorTurn()
        {
            var t = new Rig();
            using (t.Chat)
            {
                var gate = new TaskCompletionSource<bool>();
                t.Backend.Gate = gate.Task;
                t.Chat.IsPreviewMode = true;
                t.Session.Plan = new[] { "1. Vẽ 4 tường." };
                t.Chat.InputText = "Vẽ 4 tường bao";
                t.Chat.Send();
                t.Chat.InputText = "tin chờ";
                t.Chat.Send();
                Assert.True(t.Chat.HasQueuedMessage);
                t.Chat.InputText = "đang gõ dở";

                gate.SetResult(true);
                await WaitAsync(t.Chat.CurrentTurn);

                Assert.Equal(1, t.Backend.Requests.Count);
                Assert.True(t.Chat.HasPreviewCard);
                Assert.Equal("tin chờ\n\nđang gõ dở", t.Chat.InputText);
                Assert.Equal(ChatTexts.QueueNotSentAfterPreview, t.Chat.PromptNotice);
            }
        }

        private static async Task WaitAsync(Task task)
        {
            Task finished = await Task.WhenAny(task, Task.Delay(Timeout));
            Assert.Same(task, finished);
            await task;
        }

        private sealed class Rig
        {
            public Rig()
            {
                Chat = new ChatViewModel(new PreviewChatBackend(Backend, Session), new InlineUiDispatcher());
                Chat.AttachPreview(Session);
            }

            public RecordingBackend Backend { get; } = new RecordingBackend();

            public FakeSession Session { get; } = new FakeSession();

            public ChatViewModel Chat { get; }

            public async Task SendAsync(string text)
            {
                Chat.InputText = text;
                Assert.True(Chat.CanSend, Chat.StatusText);
                Chat.Send();
                await WaitAsync(Chat.CurrentTurn);
                Assert.False(Chat.IsRunning);
            }
        }

        private sealed class FakeSession : IChatPreviewSession
        {
            public List<bool> Started { get; } = new List<bool>();

            public IReadOnlyList<string> Plan { get; set; } = new string[0];

            public int Taken { get; private set; }

            public void StartChatTurn(bool preview) => Started.Add(preview);

            public IReadOnlyList<string> TakePlanLines()
            {
                Taken++;
                return Plan;
            }
        }

        private sealed class RecordingBackend : IChatBackend
        {
            public List<ChatTurnRequest> Requests { get; } = new List<ChatTurnRequest>();

            public bool Fail { get; set; }

            public Action<ChatTurnRequest>? OnRun { get; set; }

            /// <summary>Lượt chờ tới khi bị Dừng (huỷ).</summary>
            public bool WaitForCancel { get; set; }

            /// <summary>Bước test N10: lượt chờ việc này xong rồi mới trả lời (null = không chờ).</summary>
            public Task? Gate { get; set; }

            public string ModeDescription => "test";

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                OnRun?.Invoke(request);
                if (WaitForCancel)
                {
                    await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
                }

                if (Gate != null)
                {
                    await Gate;
                }

                if (Fail)
                {
                    throw new ChatBackendException("Lỗi thử.");
                }

                sink.AppendText("Sẽ vẽ 4 tường.");
            }

            public void ResetConversation()
            {
            }
        }

        /// <summary>Cổng an toàn giả luôn cho qua (để thấy cổng xem trước tự chặn).</summary>
        private sealed class AllowAll : AIchatREVIT.Tools.Core.ISafetyGate
        {
            public AIchatREVIT.Tools.Core.SafetyDecision Review(AIchatREVIT.Tools.Core.WriteIntent intent) => AIchatREVIT.Tools.Core.SafetyDecision.Allow;
        }

        private sealed class NullSink : IChatTurnSink
        {
            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text)
            {
            }

            public void ReportCompleted(string summary)
            {
            }
        }
    }
}
