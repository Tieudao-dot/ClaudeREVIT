using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Undo
{
    /// <summary>Bộ điều khiển nút Hoàn tác (đợt LV1-HT) trên Revit giả có ngăn xếp Undo / Redo giả.</summary>
    public sealed class UndoControllerTests
    {
        private sealed class Rig
        {
            public Rig(bool feature = true, TimeSpan? timeout = null, int? maxSteps = null)
            {
                Ledger = new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix);
                Revit = new FakeRevitUndo();
                Log = new ListLog();
                Controller = new UndoController(Ledger, Revit, new InlineUiDispatcher(), Log, timeout ?? TimeSpan.FromMilliseconds(400), maxSteps);
                Revit.Controller = Controller;
                Card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                Controller.AttachCard(Card);
                Controller.FeatureEnabled = feature;
                Controller.Notice += (text, isError) => Notices.Add((text, isError));
            }

            public UndoLedger Ledger { get; }

            public FakeRevitUndo Revit { get; }

            public ListLog Log { get; }

            public UndoController Controller { get; }

            public ApprovalCardViewModel Card { get; }

            public List<(string Text, bool IsError)> Notices { get; } = new List<(string, bool)>();

            /// <summary>Một lượt chat: bắt đầu, vài lệnh ghi, kết thúc.</summary>
            public void Turn(Action commits)
            {
                Controller.MarkTurnStart();
                Controller.SetChatBusy(true);
                commits();
                Controller.SetChatBusy(false);
            }

            public void ThreeStepTurn() => Turn(() =>
            {
                Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1, 2, 3, 4);
                Revit.Commit(FakeRevitUndo.AddIn("create_floor"), 5);
                Revit.Commit(FakeRevitUndo.AddIn("create_doors"), 6);
            });

            public void Click() => Controller.UndoCommand.Execute(null);

            public async Task AnswerAsync(int choice)
            {
                Assert.True(Card.IsOpen);
                Card.Choose(choice);
                await Controller.CurrentOperation;
            }
        }

        // ---------- đường chính ----------

        [Fact]
        public async Task OneClick_UndoesTheWholeTurn_AndAgreeKeepsItAndDisablesTheButton()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            Assert.True(rig.Controller.IsVisible);
            Assert.True(rig.Controller.CanUndo);
            Assert.Equal(ChatTexts.UndoButton, rig.Controller.ButtonText);

            rig.Click();
            Assert.Equal(3, rig.Revit.PostedUndos);
            Assert.Empty(rig.Revit.Elements);
            Assert.Equal(0, rig.Revit.UndoDepth);
            Assert.Equal(UndoPhase.Confirm, rig.Controller.Phase);

            // Thẻ nằm trong khung chat: hai nút, "Hủy hoàn tác" là nút mặc định khi đóng thẻ.
            Assert.True(rig.Card.IsOpen);
            Assert.Equal(ChatTexts.UndoCardInstruction(3), rig.Card.Instruction);
            Assert.Equal(new[] { ChatTexts.UndoCardAgree, ChatTexts.UndoCardCancel }, rig.Card.Choices.Select(c => c.Text).ToArray());
            Assert.True(rig.Card.Choices[1].IsDecline);
            Assert.Equal(ChatTexts.UndoCardHint, rig.Card.Hint);
            Assert.False(rig.Controller.CanUndo); // lúc thẻ mở nút không bấm được

            await rig.AnswerAsync(0);
            Assert.Equal(UndoPhase.Done, rig.Controller.Phase);
            Assert.False(rig.Controller.CanUndo);
            Assert.Equal(ChatTexts.UndoButtonDone, rig.Controller.ButtonText);
            Assert.Empty(rig.Revit.Elements); // giữ trạng thái đã lùi
            Assert.Equal(0, rig.Revit.PostedRedos);
            Assert.Contains(rig.Notices, n => n.Text == ChatTexts.UndoDoneMessage && !n.IsError);
            Assert.Equal(ChatTexts.UndoNoteForClaude, rig.Controller.TakeNoteForClaude());
            Assert.Null(rig.Controller.TakeNoteForClaude()); // chỉ một lần
        }

        [Fact]
        public async Task CancelUndo_RedoesEverything_SameElements_AndTheButtonWorksAgain()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Click();
            Assert.Empty(rig.Revit.Elements);

            await rig.AnswerAsync(1); // Hủy hoàn tác
            Assert.Equal(3, rig.Revit.PostedRedos);
            Assert.Equal(new long[] { 1, 2, 3, 4, 5, 6 }, rig.Revit.Elements.OrderBy(i => i).ToArray()); // đúng mã phần tử cũ
            Assert.Equal(3, rig.Revit.UndoDepth);
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
            Assert.True(rig.Controller.CanUndo); // dùng lại được
            Assert.Equal(ChatTexts.UndoButton, rig.Controller.ButtonText);
            Assert.Contains(rig.Notices, n => n.Text == ChatTexts.UndoRedoneMessage);
            Assert.Null(rig.Controller.TakeNoteForClaude()); // hủy hoàn tác: Claude không cần biết gì

            // Bấm lại vẫn hoàn tác được.
            rig.Click();
            Assert.Empty(rig.Revit.Elements);
            await rig.AnswerAsync(0);
            Assert.Equal(UndoPhase.Done, rig.Controller.Phase);
        }

        [Fact]
        public async Task AGroupedCommand_RunSteps_IsOneUndoStep_AndInnerTransactionsDoNotCount()
        {
            var rig = new Rig();
            rig.Turn(() =>
            {
                rig.Revit.RaiseInnerCommit("run_steps");
                rig.Revit.RaiseInnerCommit("run_steps");
                rig.Revit.RaiseInnerCommit("run_steps");
                rig.Revit.Commit(FakeRevitUndo.AddIn("run_steps"), 1, 2, 3); // Revit gộp cả nhóm thành MỘT mục
            });

            rig.Click();
            Assert.Equal(1, rig.Revit.PostedUndos);
            Assert.Empty(rig.Revit.Elements);
            await rig.AnswerAsync(0);
        }

        // ---------- hàng rào ----------

        [Fact]
        public void Fence_AStepThatIsNotTheAddIns_IsPutBackAtOnce_AndNothingIsLost()
        {
            var rig = new Rig();
            rig.Turn(() => rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1));
            rig.Revit.CommitSilently("Move (khách sửa tay)", 99); // sổ không biết bước này: trên ngăn xếp thật nó nằm trên cùng

            rig.Click();

            Assert.Equal(1, rig.Revit.PostedUndos);
            Assert.Equal(1, rig.Revit.PostedRedos); // đã đảo lại ngay
            Assert.Equal(new[] { FakeRevitUndo.AddIn("create_walls"), "Move (khách sửa tay)" }, rig.Revit.UndoNames.ToArray());
            Assert.Contains(99L, rig.Revit.Elements);
            Assert.Contains(1L, rig.Revit.Elements);
            Assert.False(rig.Card.IsOpen); // chưa hoàn tác được bước nào: không có gì để hỏi
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains(ChatTexts.UndoReasonFence));
        }

        [Fact]
        public async Task Fence_InTheMiddle_StopsAfterTheStepsAlreadyDone_AndOffersTheTwoChoices()
        {
            var rig = new Rig();
            rig.Turn(() =>
            {
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
                rig.Revit.CommitSilently("Move (khách sửa tay)", 99); // lọt giữa hai bước của add-in mà sổ không biết
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_floor"), 2);
            });

            rig.Click();
            Assert.Equal(2, rig.Revit.PostedUndos);
            Assert.Equal(1, rig.Revit.PostedRedos); // bước của khách được trả lại
            Assert.Equal(new[] { FakeRevitUndo.AddIn("create_walls"), "Move (khách sửa tay)" }, rig.Revit.UndoNames.ToArray());
            Assert.Contains(99L, rig.Revit.Elements); // việc của khách còn nguyên
            Assert.DoesNotContain(2L, rig.Revit.Elements); // bước đầu đã lùi
            Assert.True(rig.Card.IsOpen);
            Assert.Equal(ChatTexts.UndoCardPartialInstruction(1, 2), rig.Card.Instruction);

            // Hủy hoàn tác trả lại bước đã lùi.
            await rig.AnswerAsync(1);
            Assert.Contains(2L, rig.Revit.Elements);
            Assert.Contains(99L, rig.Revit.Elements);
            Assert.Equal(3, rig.Revit.UndoDepth);
        }

        [Fact]
        public void Fence_CannotRestoreTheStrayStep_SaysSoClearly()
        {
            var rig = new Rig();
            rig.Turn(() => rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1));
            rig.Revit.CommitSilently("Move (khách sửa tay)", 99);
            rig.Revit.ReportOnlyFirst = 1; // Undo chạy, nhưng Redo đảo lại thì Revit không báo (bận)

            rig.Click();
            rig.Controller.CurrentOperation.Wait(TimeSpan.FromSeconds(10));
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains(ChatTexts.UndoReasonFenceStuck));
        }

        // ---------- khách đã tự sửa Revit sau việc đó ----------

        [Fact]
        public void ManualEditsAfterwards_DisableTheButton_WithAReason_AndAnUntickedClickDoesNothing()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.UserCommit("Move", 77);

            Assert.True(rig.Controller.IsVisible);
            Assert.False(rig.Controller.CanUndo);
            Assert.True(rig.Controller.ShowIncludeManual);
            Assert.Equal(ChatTexts.UndoManualEdits(1), rig.Controller.ReasonText);
            Assert.False(rig.Controller.IncludeManual); // mặc định: không bao giờ lùi phần khách tự làm

            rig.Click();
            Assert.Equal(0, rig.Revit.PostAttempts);
            Assert.Equal(4, rig.Revit.UndoDepth);
        }

        [Fact]
        public async Task Ticked_UndoesTheCustomersOwnEditsToo_AndCancelPutsEverythingBack()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.UserCommit("Move", 77);
            rig.Controller.IncludeManual = true;
            Assert.True(rig.Controller.CanUndo);

            rig.Click();
            Assert.Equal(4, rig.Revit.PostedUndos); // Move + ba bước của Claude
            Assert.Empty(rig.Revit.Elements);
            await rig.AnswerAsync(1);
            Assert.Equal(4, rig.Revit.PostedRedos);
            Assert.Equal(new long[] { 1, 2, 3, 4, 5, 6, 77 }, rig.Revit.Elements.OrderBy(i => i).ToArray());
            Assert.Equal(4, rig.Revit.UndoDepth);
        }

        [Fact]
        public void TheTickResetsWithTheNextTurn()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.UserCommit("Move", 77);
            rig.Controller.IncludeManual = true;
            rig.Controller.MarkTurnStart();
            Assert.False(rig.Controller.IncludeManual);
        }

        // ---------- khi nào nút tắt / ẩn ----------

        [Fact]
        public void HiddenWhileAChatTurnIsRunning_AndWhenTheTurnWroteNothing()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            Assert.True(rig.Controller.IsVisible);

            rig.Controller.SetChatBusy(true);
            Assert.False(rig.Controller.IsVisible);
            rig.Controller.SetChatBusy(false);
            Assert.True(rig.Controller.IsVisible);

            rig.Controller.MarkTurnStart(); // lượt hỏi đáp / Xem trước: không ghi gì
            Assert.False(rig.Controller.IsVisible);
            Assert.False(rig.Controller.CanUndo);
        }

        [Fact]
        public void OtherDocumentActive_DisablesTheButton_AndNothingIsSent()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.ActiveDocumentKey = "doc:2";
            rig.Controller.OnActiveDocumentChanged();
            Assert.False(rig.Controller.CanUndo);
            Assert.Equal(ChatTexts.UndoOtherDocument, rig.Controller.ReasonText);
            rig.Click();
            Assert.Equal(0, rig.Revit.PostAttempts);

            rig.Revit.ActiveDocumentKey = "doc:1";
            rig.Controller.OnActiveDocumentChanged();
            Assert.True(rig.Controller.CanUndo);
        }

        [Fact]
        public void ClosedOrSynchronisedDocument_LeavesNothingToUndo()
        {
            var closed = new Rig();
            closed.ThreeStepTurn();
            closed.Controller.OnDocumentClosed("doc:1");
            Assert.False(closed.Controller.IsVisible);

            var synced = new Rig();
            synced.ThreeStepTurn();
            synced.Controller.OnDocumentReset("doc:1");
            Assert.False(synced.Controller.IsVisible);
        }

        [Fact]
        public void MoreStepsThanTheLimit_DisablesTheButton_WithTheCtrlZGuidance()
        {
            var rig = new Rig(maxSteps: 3);
            rig.Turn(() =>
            {
                for (int i = 1; i <= 4; i++)
                {
                    rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), i);
                }
            });

            Assert.False(rig.Controller.CanUndo);
            Assert.Equal(ChatTexts.UndoTooManySteps(4, 3), rig.Controller.ReasonText);
            rig.Click();
            Assert.Equal(0, rig.Revit.PostAttempts);
        }

        [Fact]
        public void TheDefaultLimits_AreThePinnedProposals()
        {
            Assert.Equal(TimeSpan.FromSeconds(20), ToolLimits.UndoStepTimeout);
            Assert.Equal(60, ToolLimits.UndoMaxSteps);
        }

        [Fact]
        public void FeatureOff_ButtonOnlyShowsTheCtrlZGuidance_AndNeverTouchesRevit()
        {
            var rig = new Rig(feature: false);
            rig.ThreeStepTurn();
            Assert.True(rig.Controller.IsVisible);
            Assert.True(rig.Controller.CanUndo);
            Assert.False(rig.Controller.HasReason);

            rig.Click();
            Assert.Equal(ChatTexts.UndoGuide(3, 0), rig.Controller.ReasonText);
            Assert.Equal(0, rig.Revit.PostAttempts);
            Assert.False(rig.Card.IsOpen);
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);

            // Có phần khách tự sửa thì hướng dẫn nói rõ số lần.
            rig.Revit.UserCommit("Move", 77);
            rig.Click();
            Assert.Equal(ChatTexts.UndoGuide(3, 1), rig.Controller.ReasonText);
            Assert.Contains("4 lần", rig.Controller.ReasonText);

            // Bật công tắc thì nút tự làm (và đòi tick vì đã có phần khách sửa).
            rig.Controller.FeatureEnabled = true;
            Assert.False(rig.Controller.CanUndo);
        }

        [Fact]
        public void NoApprovalCard_MeansNoAutoUndo_OnlyGuidance()
        {
            var rig = new Rig();
            rig.Controller.AttachCard(null);
            rig.ThreeStepTurn();
            rig.Click();
            Assert.Equal(0, rig.Revit.PostAttempts); // không có chỗ hỏi Đồng ý / Hủy thì không tự bấm Undo
            Assert.Equal(ChatTexts.UndoGuide(3, 0), rig.Controller.ReasonText);
        }

        // ---------- Revit bận / lỗi / quá hạn ----------

        [Fact]
        public void RevitBusyAtTheFirstStep_SaysSo_AndChangesNothing()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.PostOverride = UndoPostResult.Busy;
            rig.Click();
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
            Assert.False(rig.Card.IsOpen);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text == ChatTexts.UndoBusyMessage);
            Assert.Equal(3, rig.Revit.UndoDepth);
            Assert.True(rig.Controller.CanUndo); // thử lại được
        }

        [Fact]
        public void PostCommandThrows_IsHandled_NoExceptionEscapes()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.ThrowOnPost = true;
            rig.Click();
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text == ChatTexts.UndoNotStartedMessage);
            Assert.Equal(3, rig.Revit.UndoDepth);
        }

        [Fact]
        public void RevitAcceptsButNeverReports_TimesOutAndStopsSafely()
        {
            var rig = new Rig(timeout: TimeSpan.FromMilliseconds(150));
            rig.ThreeStepTurn();
            rig.Revit.NeverReport = true;
            rig.Click();
            rig.Controller.CurrentOperation.Wait(TimeSpan.FromSeconds(10));
            Assert.Equal(1, rig.Revit.PostAttempts); // dừng ở bước đầu, không gửi dồn
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains(ChatTexts.UndoReasonTimeout));
            Assert.Equal(CommandOutcome.Unknown, rig.Log.Entries.Single().Outcome);
        }

        [Fact]
        public async Task TimeoutInTheMiddle_KeepsWhatWasDone_AndOffersTheTwoChoices()
        {
            var rig = new Rig(timeout: TimeSpan.FromMilliseconds(150));
            rig.ThreeStepTurn();
            rig.Revit.ReportOnlyFirst = 1;
            rig.Click();
            await WaitUntil(() => rig.Card.IsOpen);
            Assert.Equal(ChatTexts.UndoCardPartialInstruction(1, 3), rig.Card.Instruction);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains(ChatTexts.UndoReasonTimeout));
            rig.Revit.ReportOnlyFirst = null;
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
            Assert.Equal(UndoPhase.Done, rig.Controller.Phase);
        }

        [Fact]
        public void AnotherChangeSlipsIn_WhileWaiting_StopsWithoutGoingOn()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.NeverReport = true;
            rig.Revit.OnNoReport = () => rig.Revit.UserCommit("User edit", 55); // sự kiện "ghi" thay vì "hoàn tác"
            rig.Click();
            rig.Controller.CurrentOperation.Wait(TimeSpan.FromSeconds(10));
            Assert.Equal(1, rig.Revit.PostAttempts);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains(ChatTexts.UndoReasonInterfered));
        }

        [Fact]
        public void TheActiveDocumentChangesBetweenSteps_StopsRightThere()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            int events = 0;
            // Sau bước đầu, khách chuyển sang file khác: các bước sau không được gửi vào file kia.
            rig.Revit.AfterEvent = () =>
            {
                if (++events == 1)
                {
                    rig.Revit.ActiveDocumentKey = "doc:2";
                }
            };
            rig.Click();
            Assert.Equal(1, rig.Revit.PostedUndos);
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains(ChatTexts.UndoReasonWrongDocument));
            Assert.Equal(2, rig.Revit.UndoDepth);
        }

        // ---------- thẻ xác nhận ----------

        [Fact]
        public async Task ClosingTheCardWithoutChoosing_StopOrNewConversation_IsCancelUndo()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Click();
            Assert.Empty(rig.Revit.Elements);

            rig.Card.DeclineAll(); // Dừng, cuộc trò chuyện mới, khung chat đóng thẻ
            await rig.Controller.CurrentOperation;
            Assert.Equal(new long[] { 1, 2, 3, 4, 5, 6 }, rig.Revit.Elements.OrderBy(i => i).ToArray());
            Assert.Null(rig.Controller.TakeNoteForClaude());
        }

        [Fact]
        public async Task TheCustomerEditsWhileTheCardIsOpen_RedoIsGone_SoOnlyAgreeRemains()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Click();
            Assert.Equal(2, rig.Card.Choices.Count);

            rig.Revit.UserCommit("Vẽ tay", 50); // Revit bỏ ngăn "làm lại"
            await WaitUntil(() => rig.Card.IsOpen && rig.Card.Choices.Count == 1);
            Assert.Equal(ChatTexts.UndoLostRedoInstruction, rig.Card.Instruction);
            Assert.Equal(ChatTexts.UndoCardAgree, rig.Card.Choices[0].Text);

            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
            Assert.Equal(0, rig.Revit.PostedRedos); // không Redo vì không còn gì để trả lại
            Assert.Contains(50L, rig.Revit.Elements); // việc của khách còn nguyên
            Assert.Equal(UndoPhase.Done, rig.Controller.Phase);
            Assert.Equal(ChatTexts.UndoNoteForClaude, rig.Controller.TakeNoteForClaude());
        }

        [Fact]
        public async Task TheDocumentIsClosedWhileTheCardIsOpen_NothingIsRedone_ClaudeIsToldTheModelWasUndone()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Click();
            rig.Controller.OnDocumentClosed("doc:1");
            await rig.Controller.CurrentOperation;
            Assert.Equal(0, rig.Revit.PostedRedos);
            Assert.False(rig.Card.IsOpen);
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
            Assert.Contains(rig.Notices, n => n.Text == ChatTexts.UndoAbandonedMessage);
            Assert.Equal(ChatTexts.UndoNoteForClaude, rig.Controller.TakeNoteForClaude());
        }

        [Fact]
        public async Task DisposingWhileTheCardIsOpen_DoesNotRedoAnything()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Click();
            rig.Controller.Dispose();
            await rig.Controller.CurrentOperation;
            Assert.Equal(0, rig.Revit.PostedRedos);
            Assert.Empty(rig.Revit.Elements);
        }

        [Fact]
        public async Task RedoStopsPartWay_ReportsHowManyWereBroughtBack()
        {
            var rig = new Rig(timeout: TimeSpan.FromMilliseconds(150));
            rig.ThreeStepTurn();
            rig.Click();
            int posted = rig.Revit.PostedUndos + rig.Revit.PostedRedos;
            rig.Revit.ReportOnlyFirst = posted + 1; // Redo thứ hai không được Revit báo
            rig.Card.Choose(1);
            await rig.Controller.CurrentOperation;
            Assert.Contains(rig.Notices, n => n.IsError && n.Text.Contains("Chỉ trả lại được 1/3 bước"));
            Assert.Equal(UndoPhase.Idle, rig.Controller.Phase);
        }

        // ---------- kiểm chéo, nhật ký ----------

        [Fact]
        public async Task CrossCheck_ElementsThatSurviveAnUndo_AreReportedOnTheCard()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Revit.Sticky.Add(5);
            rig.Click();
            Assert.Contains(ChatTexts.UndoCardWarnStillThere, rig.Card.Content);
            await rig.AnswerAsync(0);

            var clean = new Rig();
            clean.ThreeStepTurn();
            clean.Click();
            Assert.DoesNotContain(ChatTexts.UndoCardWarnStillThere, clean.Card.Content);
            await clean.AnswerAsync(0);

            var unreadable = new Rig();
            unreadable.ThreeStepTurn();
            unreadable.Revit.CountFails = true;
            unreadable.Click();
            Assert.DoesNotContain(ChatTexts.UndoCardWarnStillThere, unreadable.Card.Content); // không đọc được thì bỏ kiểm chéo, không báo bừa
            await unreadable.AnswerAsync(0);
        }

        [Fact]
        public async Task TheCommandLog_GetsOneLinePerAction_WithNoArgumentsAndNoNames()
        {
            var rig = new Rig();
            rig.ThreeStepTurn();
            rig.Click();
            await rig.AnswerAsync(1);

            Assert.Equal(new[] { "user_undo", "user_redo" }, rig.Log.Entries.Select(e => e.Tool).ToArray());
            Assert.All(rig.Log.Entries, e =>
            {
                Assert.Equal("{}", e.Arguments);
                Assert.Equal(CommandOutcome.Success, e.Outcome);
                Assert.Equal(3, e.ElementCount);
                Assert.DoesNotContain("create_", e.Message);
            });
        }

        [Fact]
        public async Task ALogThatThrows_DoesNotBreakTheUndo()
        {
            var rig = new Rig();
            var controller = new UndoController(rig.Ledger, rig.Revit, new InlineUiDispatcher(), new ThrowingLog(), TimeSpan.FromMilliseconds(400));
            rig.Revit.Controller = controller;
            controller.AttachCard(rig.Card);
            controller.FeatureEnabled = true;
            controller.MarkTurnStart();
            rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
            controller.UndoCommand.Execute(null);
            Assert.Empty(rig.Revit.Elements);
            rig.Card.Choose(0);
            await controller.CurrentOperation;
            Assert.Equal(UndoPhase.Done, controller.Phase);
        }

        private sealed class ThrowingLog : ICommandLog
        {
            public void Record(CommandLogEntry entry) => throw new InvalidOperationException("đĩa đầy");
        }

        private static async Task WaitUntil(Func<bool> condition)
        {
            DateTime until = DateTime.UtcNow + TimeSpan.FromSeconds(10);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < until, "hết giờ chờ");
                await Task.Delay(5);
            }
        }
    }
}
