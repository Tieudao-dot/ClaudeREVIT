using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1At
{
    /// <summary>
    /// Bước test LV1-AT: thử phá cổng an toàn trong khung chat. Chỗ bước viết mã chưa thử: nút của thẻ cũ bấm muộn, lệnh chạy chen vào lúc
    /// đang chờ thẻ (vào lại trên luồng chính), Xem trước vẫn chặn trước thẻ, thẻ xoá rồi thẻ kế hoạch tách riêng.
    /// </summary>
    public sealed class LvAtTestTests
    {
        private static ApprovalRequest Card(string text) =>
            new ApprovalRequest("AIchatREVIT", text, "Nội dung", new string[0], new[] { "Đồng ý", "Không" }, declineIndex: 1);

        // ---------- nút của thẻ cũ không trả lời thay thẻ mới ----------

        [Fact]
        public void ALateClickOnAnOldCardsButton_NeverAnswersTheNewCard()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            using (var cancelA = new CancellationTokenSource())
            {
                Task<ApprovalResponse> a = card.Present(Card("A?"), cancelA.Token)!;
                Task<ApprovalResponse> b = card.Present(Card("B?"), CancellationToken.None)!;
                Assert.Equal("A?", card.Instruction);
                ApprovalChoiceViewModel staleYes = card.Choices[0]; // nút "Đồng ý" của thẻ A, khách sắp bấm thì thẻ A hết giờ
                cancelA.Cancel();
                Assert.Equal(-1, a.Result.Choice);
                Assert.Equal("B?", card.Instruction);

                staleYes.Command.Execute(null); // cú bấm muộn trên nút của thẻ A
                Assert.False(b.IsCompleted, "cú bấm muộn trên nút thẻ cũ đã trả lời thẻ mới");
                Assert.True(card.IsOpen);

                card.Choices[1].Command.Execute(null); // khách bấm đúng nút của thẻ B
                Assert.Equal(1, b.Result.Choice);
            }
        }

        [Fact]
        public void ALateClickAfterTheCardWasDeclinedByStop_DoesNothing()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            Task<ApprovalResponse> a = card.Present(Card("A?"), CancellationToken.None)!;
            ApprovalChoiceViewModel yes = card.Choices[0];
            card.DeclineAll();
            Assert.Equal(-1, a.Result.Choice);
            Task<ApprovalResponse> b = card.Present(Card("B?"), CancellationToken.None)!;
            yes.Command.Execute(null);
            Assert.False(b.IsCompleted);
        }

        // ---------- vào lại trên cùng luồng ----------

        private sealed class NestedWaiter : IApprovalWaiter
        {
            private readonly Func<bool> _nested;
            private readonly TaskCompletionSource<ApprovalResponse> _answer;

            public NestedWaiter(Func<bool> nested, TaskCompletionSource<ApprovalResponse> answer)
            {
                _nested = nested;
                _answer = answer;
            }

            public bool NestedResult { get; private set; } = true;

            public TimeSpan NestedElapsed { get; private set; }

            public bool Wait(Task task, TimeSpan timeout)
            {
                // Như DispatcherFrameWaiter: lúc bơm tin nhắn có một lệnh khác chạy chen vào trên CÙNG luồng và cũng hỏi khách.
                var watch = Stopwatch.StartNew();
                NestedResult = _nested();
                NestedElapsed = watch.Elapsed;
                _answer.TrySetResult(new ApprovalResponse(0, false));
                return task.Wait(timeout);
            }
        }

        [Fact]
        public void AQuestionAskedFromInsideTheWait_OnTheSameThread_IsNoAtOnce_NotAfterTheTimeout()
        {
            var answer = new TaskCompletionSource<ApprovalResponse>();
            var surface = new ScriptedSurface { OnPresent = (r, c) => answer.Task };
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(20));
            var waiter = new NestedWaiter(() => broker.Confirm(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá thử.")), answer);
            broker.UseWaiter(waiter);
            broker.Attach(surface, () => true);

            Assert.True(broker.Confirm(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá thử.")));
            Assert.False(waiter.NestedResult);
            Assert.True(waiter.NestedElapsed < TimeSpan.FromSeconds(10), "câu hỏi chen vào chờ tới hết giờ thay vì bị từ chối ngay: " + waiter.NestedElapsed);
            Assert.Equal(1, surface.PresentCalls);

            // Sau đó broker vẫn hỏi bình thường.
            broker.UseWaiter(new BlockingApprovalWaiter());
            broker.Attach(ScriptedSurface.Answering(0), () => true);
            Assert.True(broker.Confirm(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá thử.")));
        }

        [Fact]
        public void TheQuestionAfterATimeoutOrALostCard_StillAsks_TheReentryFlagIsAlwaysCleared()
        {
            var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(200));
            broker.Attach(ScriptedSurface.Silent(), () => true);
            Assert.False(broker.Confirm(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá thử.")));
            broker.Attach(new ScriptedSurface { OnPresent = (r, c) => throw new InvalidOperationException("lỗi") }, () => true);
            Assert.False(broker.Confirm(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá thử.")));
            var yes = ScriptedSurface.Answering(0);
            broker.Attach(yes, () => true);
            Assert.True(broker.Confirm(new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá thử.")));
            Assert.Equal(1, yes.PresentCalls);
        }

        [Fact]
        public async Task TheMainThreadQueue_DoesNotRunAnotherCommandInsideACommandThatIsWaitingOnACard()
        {
            var signal = new NoSignal();
            var dispatcher = new MainThreadDispatcher<object>(signal, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            var order = new List<string>();
            int nestedRan = -1;
            Task<int> first = dispatcher.InvokeAsync(ctx =>
            {
                order.Add("a-start");
                nestedRan = dispatcher.Drain(ctx); // Revit gọi lại ExternalEvent khi lệnh a đang bơm tin nhắn chờ thẻ
                order.Add("a-end");
                return 1;
            }, CancellationToken.None);
            Task<int> second = dispatcher.InvokeAsync(ctx =>
            {
                order.Add("b");
                return 2;
            }, CancellationToken.None);

            Assert.Equal(2, dispatcher.Drain(new object()));
            Assert.Equal(1, await first);
            Assert.Equal(2, await second);
            Assert.Equal(0, nestedRan);
            Assert.Equal(new[] { "a-start", "a-end", "b" }, order);
        }

        private sealed class NoSignal : IMainThreadSignal
        {
            public void Raise()
            {
            }
        }

        // ---------- Xem trước vẫn chặn, không hiện thẻ ----------

        [Fact]
        public void PreviewMode_BlocksTheCreationPlanAndTheDeleteBeforeAnyCardIsShown()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, () => true);
            var gate = new PreviewGate(new SafetyPolicyGate(broker));
            gate.StartChatTurn(preview: true);

            WriteIntent plan = WriteIntent.ForCreationPlan("lv1_probe", CreationPlan.Of(("tường", 80)), 0, false, "Dựng 80 tường.");
            SafetyDecision p = gate.Review(plan);
            Assert.False(p.Allowed);
            SafetyDecision d = gate.Review(new WriteIntent(ToolNames.DeleteElements, 2, true, "Xoá 2."));
            Assert.False(d.Allowed);
            Assert.Equal(0, surface.PresentCalls);

            gate.StartChatTurn(preview: false);
            Assert.True(gate.Review(plan).Allowed); // ra khỏi xem trước thì hỏi bằng thẻ như thường
            Assert.Equal(1, surface.PresentCalls);
        }

        // ---------- thẻ xoá, thẻ kế hoạch: hai thẻ riêng, một "Đồng ý" không duyệt cả hai ----------

        private const string Probe = "lv1_probe_mixed";

        private static ToolSpec MixedTool() =>
            new ToolSpec(Probe, "test", new ObjectSchema(), true, false, args => context =>
            {
                WriteOutcome<int> outcome = context.Write(
                    WriteIntent.ForCreationPlan(Probe, CreationPlan.Of(("tường", 60)), 2, true, "Xoá 2 và dựng 60 tường."),
                    w =>
                    {
                        var revit = (FakeRevit)w;
                        for (int i = 0; i < 60; i++)
                        {
                            revit.AddWall(new XY(3000000 + (i * 1000), 0), new XY(3000500 + (i * 1000), 0));
                        }

                        return 60;
                    });
                return JsonValue.NewObject().Add("created", JsonValue.From(outcome.Value));
            });

        private static Task<List<string>> Customer(ApprovalCardViewModel card, params int[] choices) => Task.Run(() =>
        {
            var seen = new List<string>();
            foreach (int choice in choices)
            {
                string previous = seen.Count == 0 ? string.Empty : seen[seen.Count - 1];
                Assert.True(SpinWait.SpinUntil(() => card.IsOpen && card.Instruction != previous, TimeSpan.FromSeconds(30)), "thẻ không hiện");
                seen.Add(card.Instruction);
                card.Choose(choice);
            }

            return seen;
        });

        [Fact]
        public async Task EditsAndAPlanInOneCommand_AreTwoSeparateCards_AgreeingTheFirstDoesNotApproveThePlan()
        {
            using (var rig = new NghiemThuRig(chatCards: true, extraTools: new[] { MixedTool() }))
            {
                int before = rig.OnMain(r => r.Elements.Count);
                Task<List<string>> customer = Customer(rig.Card!, 0, 1); // Đồng ý thẻ xoá, Không ở thẻ kế hoạch
                Turn turn = await rig.SayAsync("Làm thử", NghiemThuRig.Call(Probe, "{}"), "@say Xong.");
                List<string> seen = await customer;
                Assert.Equal(2, seen.Count);
                Assert.Contains("Xoá 2", seen[0]);
                Assert.Contains("60", seen[1]);
                Assert.True(turn.Tool(Probe).IsError);
                Assert.Contains("declined", turn.Tool(Probe).Text, StringComparison.Ordinal);
                Assert.Contains("plan", turn.Tool(Probe).Text);
                Assert.Equal(before, rig.OnMain(r => r.Elements.Count));
            }
        }

        [Fact]
        public async Task EditsAndAPlan_DecliningTheFirstCard_NeverShowsTheSecond()
        {
            using (var rig = new NghiemThuRig(chatCards: true, extraTools: new[] { MixedTool() }))
            {
                int before = rig.OnMain(r => r.Elements.Count);
                int opened = 0;
                rig.Card!.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(ApprovalCardViewModel.IsOpen) && rig.Card.IsOpen)
                    {
                        Interlocked.Increment(ref opened);
                    }
                };

                Task<List<string>> customer = Customer(rig.Card!, 1);
                Turn turn = await rig.SayAsync("Làm thử", NghiemThuRig.Call(Probe, "{}"), "@say Xong.");
                await customer;
                Assert.True(turn.Tool(Probe).IsError);
                Assert.Equal(1, opened);
                Assert.Equal(before, rig.OnMain(r => r.Elements.Count));
            }
        }

        [Fact]
        public async Task EditsAndAPlan_AgreeingBothCards_RunsOnceAsOneTransaction()
        {
            using (var rig = new NghiemThuRig(chatCards: true, extraTools: new[] { MixedTool() }))
            {
                int before = rig.OnMain(r => r.Elements.Count);
                Task<List<string>> customer = Customer(rig.Card!, 0, 0);
                Turn turn = await rig.SayAsync("Làm thử", NghiemThuRig.Call(Probe, "{}"), "@say Xong.");
                await customer;
                Assert.False(turn.Tool(Probe).IsError, turn.Tool(Probe).Text);
                Assert.Equal(before + 60, rig.OnMain(r => r.Elements.Count));
                Assert.Equal(ToolNames.TransactionName(Probe), Assert.Single(turn.Committed));
            }
        }


        // ---------- con số khách gặp, đúng như bảng chờ duyệt trong bàn giao ----------

        [Fact]
        public void CustomerNumbers_AreExactlyTheOnesInTheHandoffTable()
        {
            Assert.Equal(300, SafetyLimits.MaxPlanElements);
            Assert.Equal(TimeSpan.FromSeconds(210), SafetyLimits.ApprovalAnswerTimeout);
            Assert.Equal(TimeSpan.FromMilliseconds(500), SafetyLimits.ApprovalIgnoreClicksFor); // đợt LV1-TB, bảng ở lv1-tb.md
            Assert.Equal(0, SafetyLimits.PlanOvershootAllowed);
            Assert.Equal(50, SafetyLimits.ConfirmAboveElementCount);
            Assert.Equal(50, SafetyLimits.ConfirmAboveTurnElementCount);
            Assert.Equal(20, SafetyLimits.MaxPlanItems);
            Assert.Equal(40, SafetyLimits.MaxPlanLabelChars);
            string handoff = System.IO.File.ReadAllText(RepoLayout.PathOf("docs", "ban-giao", "lv1-at.md"));
            Assert.Contains("300 phần tử", handoff);
            Assert.Contains("210 giây", handoff);
        }

        [Fact]
        public void ThePlanCeilingIsExact_300IsAskedAndAllowed_301IsRefusedWithoutAsking()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, () => true);
            var gate = new SafetyPolicyGate(broker);
            Assert.True(gate.Review(WriteIntent.ForCreationPlan("lv1_probe", CreationPlan.Of(("tường", SafetyLimits.MaxPlanElements)), 0, false, "x")).Allowed);
            Assert.Equal(1, surface.PresentCalls);
            SafetyDecision over = gate.Review(WriteIntent.ForCreationPlan("lv1_probe", CreationPlan.Of(("tường", SafetyLimits.MaxPlanElements + 1)), 0, false, "x"));
            Assert.False(over.Allowed);
            Assert.False(over.DeclinedByUser);
            Assert.Equal(1, surface.PresentCalls);
        }

        // ---------- không còn đường nào hiện hộp của Revit cho việc xác nhận ----------

        [Fact]
        public void NoRevitDialogIsLeftOnAnyConfirmationPath_OnlyTheKnownNonConfirmationOnesRemain()
        {
            string[] allowed =
            {
                // Đợt LV1-TB: chỉ còn chỗ "khung chat chưa mở được" (khởi động lỗi, chưa đăng ký được khung, chưa mở dự án) và hàm dự phòng
                // ChatNotice.Show của các nút ribbon; xem LvTbStaticTests.
                "src/AIchatREVIT.Addin/App.cs",
                "src/AIchatREVIT.Addin/ChatNotice.cs",
                "src/AIchatREVIT.Addin/Commands/ChatToggleCommand.cs",
            };
            var users = StaticSources.Of(StaticSources.AllProjects)
                .Where(s => System.Text.RegularExpressions.Regex.IsMatch(s.Code, @"\bTaskDialog\b\s*(\.Show|\()|new\s+TaskDialog|\bMessageBox\s*\.Show|\bTaskDialog\s+\w+\s*=")
                    && !s.Code.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .Select(s => s.Rel).OrderBy(r => r, StringComparer.Ordinal).ToArray();
            Assert.Equal(allowed, users);

            // Cổng, thẻ, MCP, hàng đợi lệnh và ảnh view không được gọi cửa sổ nào của Windows / Revit.
            foreach ((string rel, string code) in StaticSources.Of(StaticSources.AllProjects).Where(s =>
                s.Rel.StartsWith("src/AIchatREVIT.Tools.Core/", StringComparison.Ordinal) || s.Rel.StartsWith("src/AIchatREVIT.Chat.Core/Safety/", StringComparison.Ordinal)
                || s.Rel == "src/AIchatREVIT.Addin/ApprovalHost.cs" || s.Rel == "src/AIchatREVIT.Addin/SafetyServices.cs" || s.Rel == "src/AIchatREVIT.Addin/McpHost.cs"
                || s.Rel == "src/AIchatREVIT.Addin/RevitImageConsent.cs"))
            {
                Assert.DoesNotContain(".ShowDialog(", code);
                Assert.DoesNotContain("MessageBox", code);
            }
        }

        // ---------- hai lượt, hai lệnh: đồng ý một kế hoạch không dùng lại ----------

        [Fact]
        public void AnApprovedPlan_IsNotReusedForTheNextCommandOrTheNextTurn()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5));
            broker.Attach(surface, () => true);
            var gate = new SafetyPolicyGate(broker);
            WriteIntent plan = WriteIntent.ForCreationPlan("lv1_probe", CreationPlan.Of(("tường", 80)), 0, false, "Dựng 80 tường.");
            Assert.True(gate.Review(plan).Allowed);
            Assert.True(gate.Review(plan).Allowed);
            Assert.Equal(2, surface.PresentCalls); // lệnh thứ hai cùng kế hoạch vẫn có thẻ riêng
            gate.BeginTurn();
            Assert.True(gate.Review(plan).Allowed);
            Assert.Equal(3, surface.PresentCalls);

            // Lệnh thường quá ngưỡng ngay sau kế hoạch đã duyệt vẫn bị hỏi (kế hoạch không nới ngưỡng của lệnh khác).
            Assert.True(gate.Review(new WriteIntent(ToolNames.CreateWalls, 60, false, "Vẽ 60 tường.")).Allowed);
            Assert.Equal(4, surface.PresentCalls);
        }
    }
}
