using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Diagnostics;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>
    /// S5, phương án A: thẻ không hỏi được thì vẫn là "Không", nhưng nhật ký ghi lý do, trợ lý không được báo "khách từ chối" và được
    /// gợi ý thử lại đúng một lần.
    /// </summary>
    public sealed class S5CardNotAskedTests
    {
        private static WriteIntent Delete() => new WriteIntent(ToolNames.DeleteElements, 2, true, "Xoá 2 phần tử.");

        private static WriteIntent Many(int count) => new WriteIntent(ToolNames.CreateWalls, count, false, "Vẽ tường.");

        private sealed class Surface : IApprovalSurface
        {
            public Func<CancellationToken, Task<ApprovalResponse>?> Answer = c => Task.FromResult(new ApprovalResponse(0, false));
            public int Presented;

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
            {
                Presented++;
                return Answer(cancel);
            }
        }

        private sealed class Waiter : IApprovalWaiter
        {
            public Func<Task, bool> OnWait = task => task.IsCompleted;

            public bool Wait(Task task, TimeSpan timeout) => OnWait(task);
        }

        private static Task<ApprovalResponse> Silent() => new TaskCompletionSource<ApprovalResponse>().Task;

        private static (ApprovalBroker Broker, SafetyPolicyGate Gate, Surface Surface) Rig(TimeSpan? timeout = null, IApprovalWaiter? waiter = null)
        {
            var surface = new Surface();
            var broker = new ApprovalBroker(timeout ?? TimeSpan.FromSeconds(30), waiter);
            broker.Attach(surface, () => true);
            return (broker, new SafetyPolicyGate(broker), surface);
        }

        // ----- 1. Không đường nào thành đồng ý; lý do lạ là "Không" -----

        public static IEnumerable<object[]> EveryEnd() =>
            Enum.GetValues(typeof(CardEnd)).Cast<CardEnd>().Concat(new[] { (CardEnd)999 }).Select(e => new object[] { e });

        [Theory]
        [MemberData(nameof(EveryEnd))]
        public void AnAnswerWithoutAButton_NeverAllows_WhateverItsReason(CardEnd end)
        {
            var (_, gate, surface) = Rig();
            surface.Answer = c => Task.FromResult(ApprovalResponse.Ended(end));

            Assert.False(gate.Review(Delete()).Allowed);
        }

        [Theory]
        [InlineData(1)] // nút "Không"
        [InlineData(2)]
        [InlineData(99)]
        public void AWrongOrDecliningButton_NeverAllows_EvenIfTheSurfaceSaysYes(int choice)
        {
            var (_, gate, surface) = Rig();
            surface.Answer = c => Task.FromResult(new ApprovalResponse(choice, false, CardEnd.Yes));

            Assert.False(gate.Review(Delete()).Allowed);
        }

        [Fact]
        public void OnlyTheYesValueIsNotARefusal_AndUnknownIsNotAsked()
        {
            Assert.True(CardEnds.CouldNotAsk(CardEnd.Unknown));
            Assert.True(CardEnds.CouldNotAsk((CardEnd)999));
            Assert.False(CardEnds.CouldNotAsk(CardEnd.Yes));
        }

        // ----- từng đường "chưa hỏi được" -----

        [Theory]
        [InlineData("khong-co-noi-hien", CardEnd.NoSurface)]
        [InlineData("khung-chua-hien", CardEnd.PaneNotShown)]
        [InlineData("kiem-khung-loi", CardEnd.PaneCheckFailed)]
        [InlineData("present-loi", CardEnd.PresentFailed)]
        [InlineData("present-null", CardEnd.PresentFailed)]
        [InlineData("vong-cho-loi", CardEnd.WaiterFailed)]
        [InlineData("vong-cho-thoat-som", CardEnd.WaiterReturnedEarly)]
        [InlineData("nut-ngoai-tam", CardEnd.BadChoice)]
        public void EveryWayOfNotAsking_IsNo_NamedInTheLog_AndNotCalledARefusal(string how, CardEnd expected)
        {
            var surface = new Surface { Answer = c => Silent() };
            var waiter = new Waiter();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(30), waiter);
            broker.Attach(how == "khong-co-noi-hien" ? null : surface, () =>
                how == "kiem-khung-loi" ? throw new InvalidOperationException("x") : how != "khung-chua-hien");
            if (how == "present-loi")
            {
                surface.Answer = c => throw new InvalidOperationException("x");
            }
            else if (how == "present-null")
            {
                surface.Answer = c => null;
            }
            else if (how == "nut-ngoai-tam")
            {
                surface.Answer = c => Task.FromResult(new ApprovalResponse(7, false));
            }
            else if (how == "vong-cho-loi")
            {
                waiter.OnWait = t => throw new InvalidOperationException("x");
            }

            var gate = new SafetyPolicyGate(broker);
            SafetyDecision decision = null!;
            var cards = new CardLog();
            using (CardTrace.Into(cards))
            {
                decision = gate.Review(Delete());
            }

            Assert.False(decision.Allowed);
            Assert.False(decision.DeclinedByUser);
            Assert.True(decision.CardNotAsked);
            Assert.Equal(CardMissTexts.MayRetryOnce, decision.Reason);
            Assert.Equal(expected, cards.Ends.Single());
        }

        [Theory]
        [InlineData(CardEnd.NoRevitContext, CardEnd.NoRevitContext)]
        [InlineData(CardEnd.PaneCheckFailed, CardEnd.PaneCheckFailed)]
        [InlineData(CardEnd.PaneNotShown, CardEnd.PaneNotShown)]
        [InlineData(CardEnd.Yes, CardEnd.PaneNotShown)] // lý do lạ không đổi được gì
        [InlineData(CardEnd.ButtonNo, CardEnd.PaneNotShown)]
        public void WhyThePaneIsNotShown_IsNamed_AndIsStillNo(CardEnd told, CardEnd logged)
        {
            var (broker, gate, surface) = Rig();
            broker.Attach(surface, () => false, () => told);
            var cards = new CardLog();
            using (CardTrace.Into(cards))
            {
                Assert.True(gate.Review(Delete()).CardNotAsked);
            }

            Assert.Equal(logged, cards.Ends.Single());
            Assert.Equal(0, surface.Presented);
        }

        /// <summary>Lớp Revit không chạy được ở đây: giữ bằng cách đọc mã rằng ba lý do được đặt và được nối.</summary>
        [Fact]
        public void TheAddin_TellsWhyThePaneWasNotShown()
        {
            string host = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ApprovalHost.cs"));
            foreach (CardEnd why in new[] { CardEnd.NoRevitContext, CardEnd.PaneNotShown, CardEnd.PaneCheckFailed })
            {
                Assert.Contains("_lastProblem = CardEnd." + why, host);
            }

            Assert.Contains("ApprovalHost.EnsureChatPaneShown, ApprovalHost.WhyNotShown",
                File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "ChatPaneHost.cs")));
            Assert.Contains("_chat.Desk.WindowLost()", File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "CardWindows.cs")));
        }

        [Theory]
        [InlineData(false, CardEnd.WindowFailed, false)]
        [InlineData(true, CardEnd.WindowClosedExternally, true)] // không phân biệt chắc được với khách đóng: tính là từ chối
        public void TheCardWindowFailingOrBeingClosedFromOutside_IsNamedApart(bool closed, CardEnd expected, bool countsAsRefusal)
        {
            using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                chat.AttachApproval(card);
                chat.Desk.ContentChanged += (s, e) =>
                {
                    if (chat.Desk.Content == CardDeskContent.Card)
                    {
                        if (closed)
                        {
                            chat.Desk.WindowLost();
                        }
                        else
                        {
                            chat.Desk.WindowFailed();
                        }
                    }
                };
                var broker = new ApprovalBroker();
                broker.Attach(card, () => true);

                var gate = new SafetyPolicyGate(broker);
                var cards = new CardLog();
                SafetyDecision decision;
                using (CardTrace.Into(cards))
                {
                    decision = gate.Review(Delete());
                }

                Assert.False(decision.Allowed);
                Assert.Equal(countsAsRefusal, decision.DeclinedByUser);
                Assert.Equal(!countsAsRefusal, decision.CardNotAsked);
                Assert.Equal(countsAsRefusal ? ToolErrors.DeleteDeclined : CardMissTexts.MayRetryOnce, decision.Reason);
                Assert.Equal(expected, cards.Ends.Single());
            }
        }

        [Fact]
        public async Task TheChatSurfaceClosing_IsNotAsked_ButStopIsARefusal()
        {
            foreach (bool closing in new[] { true, false })
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                var broker = new ApprovalBroker();
                broker.Attach(card, () => true);
                var cards = new CardLog();
                Task<bool> asking = Task.Run(() =>
                {
                    using (CardTrace.Into(cards))
                    {
                        return broker.Confirm(Delete());
                    }
                });
                Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(30)));
                if (closing)
                {
                    card.Dispose();
                }
                else
                {
                    card.DeclineAll();
                }

                Assert.False(await asking);
                Assert.Equal(closing ? CardEnd.SurfaceClosed : CardEnd.StopOrNewChat, cards.Ends.Single());
            }
        }

        // ----- 3. Khách từ chối vẫn là từ chối, không gợi ý thử lại -----

        [Theory]
        [InlineData("khong", CardEnd.ButtonNo)]
        [InlineData("esc", CardEnd.EscapeOrClose)]
        [InlineData("dung", CardEnd.StopOrNewChat)]
        [InlineData("het-gio", CardEnd.Timeout)]
        public async Task UserRefusals_StayRefusals_WithoutARetryHint(string how, CardEnd expected)
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var broker = new ApprovalBroker(TimeSpan.FromMilliseconds(how == "het-gio" ? 200 : 60000));
            broker.Attach(card, () => true);
            var gate = new SafetyPolicyGate(broker);
            var cards = new CardLog();
            Task<SafetyDecision> asking = Task.Run(() =>
            {
                using (CardTrace.Into(cards))
                {
                    return gate.Review(Delete());
                }
            });
            if (how != "het-gio")
            {
                Assert.True(SpinWait.SpinUntil(() => card.IsOpen && card.Choices.Count > 0, TimeSpan.FromSeconds(30)));
                if (how == "khong")
                {
                    card.Choose(1);
                }
                else if (how == "esc")
                {
                    card.Dismiss();
                }
                else
                {
                    card.DeclineAll();
                }
            }

            SafetyDecision decision = await asking;

            Assert.True(decision.DeclinedByUser);
            Assert.False(decision.CardNotAsked);
            Assert.Equal(ToolErrors.DeleteDeclined, decision.Reason);
            Assert.DoesNotContain("once more", decision.Reason);
            Assert.Equal(expected, cards.Ends.Single());
        }

        // ----- 2. Thử lại đúng một lần, qua thẻ đầy đủ -----

        [Fact]
        public void TheSecondMissInARow_SaysDoNotRetry_AndTheRetryIsAskedAgain()
        {
            var (broker, gate, surface) = Rig(waiter: new Waiter());
            surface.Answer = c => Silent();

            Assert.Equal(CardMissTexts.MayRetryOnce, gate.Review(Delete()).Reason);
            Assert.Equal(CardMissTexts.DoNotRetry, gate.Review(Delete()).Reason);
            Assert.Equal(CardMissTexts.DoNotRetry, gate.Review(Delete()).Reason);
            Assert.Equal(3, surface.Presented);

            gate.BeginTurn(); // tin mới của khách
            Assert.Equal(CardMissTexts.MayRetryOnce, gate.Review(Delete()).Reason);
        }

        [Fact]
        public void TheRetry_GoesThroughAFullCard_AndRemembersNoAnswer()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var waiter = new Waiter();
            var broker = new ApprovalBroker(waiter: waiter);
            int paneCalls = 0;
            broker.Attach(card, () => paneCalls++ > 0);
            var gate = new SafetyPolicyGate(broker);
            int shown = 0;
            card.CardShown += (s, e) => shown++;
            waiter.OnWait = task =>
            {
                card.Choose(0);
                return task.IsCompleted;
            };

            Assert.False(gate.Review(Delete()).Allowed);
            Assert.True(gate.Review(Delete()).Allowed);
            Assert.True(gate.Review(Delete()).Allowed); // đồng ý lần trước không được nhớ: lại hỏi
            Assert.Equal(2, shown);
        }

        // ----- 4. Bộ đếm không lệch -----

        [Fact]
        public void AMiss_LeavesTheTurnCounterAndExportBudgetAsTheyWere()
        {
            var (broker, gate, surface) = Rig(waiter: new Waiter());
            Assert.True(gate.Review(Many(30)).Allowed);
            surface.Answer = c => Silent();

            Assert.True(gate.Review(Many(40)).CardNotAsked);
            Assert.Equal(30, gate.UnconfirmedInTurn);

            var export = WriteIntent.ForExport("export_pdf", ToolLimits.ConfirmAboveExportItems + 1, "sheet", "PDF", "C:\\x");
            Assert.True(gate.Review(export).CardNotAsked);
            Assert.Equal(0, gate.ExportsInTurn);
        }

        [Theory]
        [InlineData(10)] // phần sửa dưới ngưỡng: đã cộng rồi phải trừ
        [InlineData(45)] // phần sửa làm vượt cộng dồn: thẻ sửa đặt về 0 rồi phải cộng lại
        public void APlanCardMiss_UndoesWhatTheEditPartOfTheSameCommandCounted(int edited)
        {
            var surface = new Surface();
            var waiter = new Waiter();
            var broker = new ApprovalBroker(waiter: waiter);
            broker.Attach(surface, () => true);
            var gate = new SafetyPolicyGate(broker);
            Assert.True(gate.Review(Many(20)).Allowed);
            int editCards = edited > 30 ? 1 : 0;
            surface.Answer = c => surface.Presented <= editCards ? Task.FromResult(new ApprovalResponse(0, false)) : Silent();
            CreationPlan plan = CreationPlan.Create(new[] { new KeyValuePair<string, int>("tường", 60) });

            SafetyDecision decision = gate.Review(WriteIntent.ForCreationPlan("create_room_layout", plan, edited, false, "Dựng."));

            Assert.True(decision.CardNotAsked);
            Assert.Equal(20, gate.UnconfirmedInTurn);
        }

        [Fact]
        public void LoadFamily_AMiss_GivesTheLoadBackAndKeepsTheCounter()
        {
            using (var h = new ToolHarness())
            using (var lib = new M5Library())
            {
                lib.On(h.Revit);
                lib.Add("Furniture/M_Bench.rfa");
                h.Ok(LibraryFamilyTools.FindLibraryFamilies, "{\"name_contains\":\"M_\"}");
                h.Ok("create_grids", "{\"lines\":[" + string.Join(",", Enumerable.Range(0, SafetyLimits.ConfirmAboveTurnElementCount)
                    .Select(i => "{\"start\":[0," + (i * 1000) + "],\"end\":[9000," + (i * 1000) + "],\"name\":\"G" + i + "\"}")) + "]}");
                h.Confirmation.Answer = false;
                h.Confirmation.OnAsk = () => CardTrace.Record(CardEnd.PaneNotShown);

                string error = h.Fail(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":\"Furniture/M_Bench.rfa\"}");

                Assert.Equal(CardMissTexts.MayRetryOnce, error);
                Assert.Equal(0, h.Revit.FamilyLibrary.LoadsInTurn);
                Assert.Equal(CommandOutcome.CardNotAsked, h.Log.Last.Outcome);
                Assert.Equal(new[] { CardEnd.PaneNotShown }, h.Log.Last.Cards);
            }
        }

        // ----- run_steps, đổi file, ảnh view, đọc file dự án -----

        [Fact]
        public void RunSteps_KeepsTheNotAskedMeaning_AndChangesNothing()
        {
            using (var h = new ToolHarness())
            {
                h.Confirmation.Answer = false;
                h.Confirmation.OnAsk = () => CardTrace.Record(CardEnd.WaiterReturnedEarly);
                string lines = string.Join(",", Enumerable.Range(0, SafetyLimits.ConfirmAboveElementCount + 1)
                    .Select(i => "{\"start\":[0," + (i * 1000) + "],\"end\":[9000," + (i * 1000) + "]}"));
                string before = h.Revit.Fingerprint();

                string error = h.Fail("run_steps",
                    "{\"steps\":[{\"tool\":\"create_grids\",\"args\":{\"lines\":[" + lines + "]}},{\"tool\":\"create_level\",\"args\":{\"levels\":[{\"name\":\"T9\",\"elevation_mm\":27000}]}}]}");

                Assert.Contains("The user did not decline", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(CommandOutcome.CardNotAsked, h.Log.Last.Outcome);
            }
        }

        [Fact]
        public void ViewImage_AMissIsNotADecline_AndAsksAgainOnce()
        {
            string data = Path.Combine(Path.GetTempPath(), "s5-" + Guid.NewGuid().ToString("N"));
            var (broker, _, surface) = Rig(waiter: new Waiter());
            surface.Answer = c => Silent();
            var policy = new ViewImagePolicy(broker, data);
            var request = new ImageConsentRequest("Mặt bằng", 1024);

            Assert.Equal(ImageDecision.NotAsked, policy.Decide(request));
            Assert.Equal(ImageDecision.NotAskedAgain, policy.Decide(request));
            Assert.Equal(2, surface.Presented);
            Assert.False(policy.IsTurnedOff);
            Assert.Equal(0, policy.ImagesThisTurn);
            policy.NewChatTurn();
            Assert.Equal(ImageDecision.NotAsked, policy.Decide(request));

            surface.Answer = c => Task.FromResult(new ApprovalResponse(2, false));
            Assert.Equal(ImageDecision.Declined, policy.Decide(request)); // khách bấm Không: vẫn là từ chối
        }

        [Fact]
        public void FileSwitch_AMissIsNotRememberedAsARefusal()
        {
            var (broker, _, surface) = Rig(waiter: new Waiter());
            surface.Answer = c => Silent();
            var gate = new FileSwitchGate(broker);
            var revit = new FakeRevit();
            gate.StartChatTurn(new TurnDocument("file-khac", "A"));

            var first = Assert.Throws<SafetyRefusalException>(() => gate.Check(revit, gate.CurrentTurn, "create_grids"));
            var second = Assert.Throws<SafetyRefusalException>(() => gate.Check(revit, gate.CurrentTurn, "create_grids"));

            Assert.True(first.CardNotAsked && !first.DeclinedByUser);
            Assert.Equal(CardMissTexts.MayRetryOnce, first.Message);
            Assert.Equal(CardMissTexts.DoNotRetry, second.Message);
            Assert.Equal(2, surface.Presented);
        }

        [Fact]
        public async Task ProjectRead_AMissIsNotRememberedAsARefusal()
        {
            using (var box = new ProjectSandbox())
            {
                var broker = new ApprovalBroker();
                var surface = new Surface { Answer = c => Task.FromResult(new ApprovalResponse(0, false)) };
                broker.Attach(surface, () => true);
                bool shown = false;
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new ApprovalProjectReadConsent(broker, () => shown));
                ProjectInfo a = box.Store.Create("A", box.Folder);
                var file = ProjectSandbox.Identity("C:\\du-an\\a.rvt");
                box.Store.BindFile(a.Id, file);
                box.Write("a.txt", "nội dung");
                session.SetActiveFile(file);
                var log = new RecordingCommandLog();
                var provider = new ProjectToolProvider(new NoTools(), session, log);
                async Task<McpToolResult> Call(string tool, string arguments) =>
                    await provider.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None);
                session.StartReadingTurn(CancellationToken.None);
                string id = JsonParser.Parse((await Call("list_project_files", "{}")).Text)["list_id"].AsString!;
                string read = "{\"list_id\":\"" + id + "\",\"numbers\":[1]}";

                Assert.Equal(CardMissTexts.MayRetryOnce, (await Call("read_project_files", read)).Text);
                Assert.Equal(CardMissTexts.DoNotRetry, (await Call("read_project_files", read)).Text);
                Assert.Equal(CommandOutcome.CardNotAsked, log.Last.Outcome);
                Assert.Equal(new[] { CardEnd.PaneNotShown }, log.Last.Cards);
                shown = true;
                Assert.False((await Call("read_project_files", read)).IsError);
                Assert.Equal(1, surface.Presented);
            }
        }

        private sealed class NoTools : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new McpToolDefinition[0];

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation) =>
                Task.FromResult(McpToolResult.Error("no"));
        }

        // ----- nhật ký và gói báo lỗi -----

        [Fact]
        public void TheLogNamesTheReason_AndTheSupportBundleKeepsItWithoutTheArguments()
        {
            var entry = new CommandLogEntry(DateTimeOffset.Now, "delete_elements", "{\"ids\":[424242]}", CommandOutcome.CardNotAsked, 2,
                CardMissTexts.MayRetryOnce, TimeSpan.FromMilliseconds(55), new[] { CardEnd.PaneNotShown });

            string line = CommandLogFile.Format(entry, s => s);
            string reduced = SupportBundleLogFilter.Reduce(line);

            Assert.Contains("| Chưa hỏi được người dùng |", line);
            Assert.EndsWith("| 55 ms | thẻ: PaneNotShown", reduced);
            Assert.DoesNotContain("424242", reduced);
            Assert.DoesNotContain("tham số", reduced);
        }

        [Fact]
        public void TheSupportBundle_DropsACardColumnThatIsNotMadeOfFixedNames()
        {
            string line = "2026-12-24 10:00:00.000 +07:00 | pid 1 | x | Lỗi | - | 5 ms | thẻ: PaneNotShown, bí mật | -";

            Assert.EndsWith("| 5 ms", SupportBundleLogFilter.Reduce(line));
        }
    }
}
