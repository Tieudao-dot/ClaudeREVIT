using System.Linq;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Undo
{
    /// <summary>"Sổ bước" của nút Hoàn tác (đợt LV1-HT): dựng lại ngăn xếp hoàn tác của Revit từ chuỗi sự kiện, đánh dấu bước của lượt chat nào.</summary>
    public sealed class UndoLedgerTests
    {
        private const string Doc = "doc:1";

        private static UndoLedger NewLedger() => new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix);

        private static string Step(string tool) => ToolNames.TransactionName(tool);

        [Fact]
        public void NothingRecorded_HasNoSummaryAndNoPlan()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            Assert.Null(ledger.Summarize());
            Assert.Null(ledger.Plan(false));
            Assert.Null(ledger.Plan(true));
        }

        [Fact]
        public void OneTurnWithManyCommands_IsOnePlan_NewestStepFirst()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_walls") }, new long[] { 1, 2 });
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_floor") }, new long[] { 3 });
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_doors") }, new long[] { 4 });

            UndoSummary summary = ledger.Summarize()!;
            Assert.Equal(3, summary.AddInSteps);
            Assert.Equal(0, summary.ManualSteps);
            Assert.Equal(Doc, summary.DocumentKey);

            UndoPlan plan = ledger.Plan(false)!;
            Assert.Equal(new[] { Step("create_doors"), Step("create_floor"), Step("create_walls") }, plan.Steps.Select(s => s.Names[0]).ToArray());
            Assert.Equal(new long[] { 1, 2, 3, 4 }, plan.AddedIds.OrderBy(i => i).ToArray());
            Assert.True(plan.AddedComplete);
        }

        [Fact]
        public void OnlyTheLatestTurnCounts_AnEarlierTurnIsLeftAlone()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_walls") }, new long[] { 1 });
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_floor") }, new long[] { 2 });

            UndoPlan plan = ledger.Plan(false)!;
            Assert.Single(plan.Steps);
            Assert.Equal(Step("create_floor"), plan.Steps[0].Names[0]);
        }

        [Fact]
        public void ATurnThatWroteNothing_HasNothingToUndo_EvenIfAnEarlierTurnDid()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_walls") }, new long[] { 1 });
            ledger.MarkTurnStart(); // hỏi đáp hoặc Xem trước: không ghi gì
            Assert.Null(ledger.Summarize());
            Assert.Null(ledger.Plan(true));
        }

        [Fact]
        public void ManualEditsOnTop_AreNeverInThePlanUnlessAskedFor()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_walls") }, new long[] { 1 });
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { "Move" }, new long[0]);
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { "Delete" }, new long[0]);

            UndoSummary summary = ledger.Summarize()!;
            Assert.Equal(1, summary.AddInSteps);
            Assert.Equal(2, summary.ManualSteps);
            Assert.Null(ledger.Plan(false)); // không bao giờ lùi phần khách tự làm nếu khách không chọn

            UndoPlan all = ledger.Plan(true)!;
            Assert.Equal(3, all.Steps.Count);
            Assert.Equal(new[] { false, false, true }, all.Steps.Select(s => s.AddIn).ToArray());
            Assert.Equal(2, all.ManualSteps);
        }

        [Fact]
        public void ManualEditBelowTheTurn_IsNotAffected()
        {
            UndoLedger ledger = NewLedger();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { "Before" }, new long[0]);
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("create_walls") }, new long[] { 1 });
            UndoPlan plan = ledger.Plan(false)!;
            Assert.Single(plan.Steps);
            Assert.Equal(0, plan.ManualSteps);
        }

        [Fact]
        public void InnerTransactions_AreNotSeparateSteps_AGroupIsOneStep()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { ToolNames.InnerTransactionName("run_steps") }, new long[] { 1 });
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { ToolNames.InnerTransactionName("run_steps") }, new long[] { 2 });
            Assert.Null(ledger.Summarize()); // chưa có mục nào: chờ bước của cả nhóm
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("run_steps") }, new long[] { 3 });
            Assert.Equal(1, ledger.Summarize()!.AddInSteps);
        }

        [Fact]
        public void UndoneAndRedone_MoveEntriesBetweenTheStacks_AndACommitClearsRedo()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("a") }, new long[] { 1 });
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("b") }, new long[] { 2 });

            LedgerEvent undone = ledger.OnChange(Doc, ModelChangeKind.Undone, new[] { Step("b") }, null);
            Assert.True(undone.Consistent);
            Assert.True(undone.IsAddIn);
            Assert.Equal(Step("b"), undone.Entry!.Names[0]);
            Assert.Equal(1, ledger.Summarize()!.AddInSteps);

            LedgerEvent redone = ledger.OnChange(Doc, ModelChangeKind.Redone, new[] { Step("b") }, null);
            Assert.Same(undone.Entry, redone.Entry);
            Assert.Equal(2, ledger.Summarize()!.AddInSteps);

            ledger.OnChange(Doc, ModelChangeKind.Undone, new[] { Step("b") }, null);
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { "User" }, null); // Revit bỏ ngăn "làm lại"
            // Redo giờ không còn mục nào: một Redone lạ chỉ thành mục không rõ nguồn gốc, không phải mục "b" cũ.
            LedgerEvent stray = ledger.OnChange(Doc, ModelChangeKind.Redone, new[] { Step("b") }, null);
            Assert.NotSame(undone.Entry, stray.Entry);
        }

        [Fact]
        public void UndoneOfSomethingTheLedgerDidNotExpect_ResetsTheDocument_AndIsFlagged()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("a") }, new long[] { 1 });
            // Revit hoàn tác một việc của khách mà sổ không biết: sổ nghĩ mục trên cùng là của add-in.
            LedgerEvent ev = ledger.OnChange(Doc, ModelChangeKind.Undone, new[] { "User edit" }, null);
            Assert.False(ev.Consistent);
            Assert.False(ev.IsAddIn);
            Assert.Null(ledger.Summarize()); // không đoán: nút tắt
        }

        [Fact]
        public void UndoneWithAnEmptyStack_IsAnUnknownEntryBelowTheLedger_NotAnError()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            LedgerEvent ev = ledger.OnChange(Doc, ModelChangeKind.Undone, new[] { "Before the add-in listened" }, null);
            Assert.True(ev.Consistent);
            Assert.NotNull(ev.Entry);
        }

        [Fact]
        public void TwoDocuments_AreSeparateStacks_AndATurnThatTouchedBothHasNoPlan()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange("doc:1", ModelChangeKind.Committed, new[] { Step("a") }, new long[] { 1 });
            Assert.Equal("doc:1", ledger.Summarize()!.DocumentKey);
            ledger.OnChange("doc:2", ModelChangeKind.Committed, new[] { Step("b") }, new long[] { 2 });
            Assert.Null(ledger.Summarize());
        }

        [Fact]
        public void ResetDocument_ForgetsOnlyThatDocument()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange("doc:1", ModelChangeKind.Committed, new[] { Step("a") }, new long[] { 1 });
            ledger.ResetDocument("doc:2");
            Assert.NotNull(ledger.Summarize());
            ledger.ResetDocument("doc:1");
            Assert.Null(ledger.Summarize());
        }

        [Fact]
        public void ForgetTurn_LeavesNothingToUndo()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("a") }, new long[] { 1 });
            ledger.ForgetTurn();
            Assert.Null(ledger.Summarize());
        }

        [Fact]
        public void OtherEvents_AreIgnored()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            LedgerEvent ev = ledger.OnChange(Doc, ModelChangeKind.Other, new[] { Step("a") }, new long[] { 1 });
            Assert.Null(ev.Entry);
            Assert.Null(ledger.Summarize());
        }

        [Fact]
        public void AddedIdsAreCapped_AndThePlanSaysItIsIncomplete()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            long[] many = Enumerable.Range(1, UndoLedger.MaxAddedIdsPerEntry + 50).Select(i => (long)i).ToArray();
            ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("a") }, many);
            UndoPlan plan = ledger.Plan(false)!;
            Assert.False(plan.AddedComplete);
            Assert.Equal(UndoLedger.MaxAddedIdsPerEntry, plan.AddedIds.Count);
        }

        [Fact]
        public void EachDocumentKeepsAtMostTheLastEntries()
        {
            UndoLedger ledger = NewLedger();
            ledger.MarkTurnStart();
            for (int i = 0; i < UndoLedger.MaxEntriesPerDocument + 25; i++)
            {
                ledger.OnChange(Doc, ModelChangeKind.Committed, new[] { Step("a") }, null);
            }

            Assert.Equal(UndoLedger.MaxEntriesPerDocument, ledger.Summarize()!.AddInSteps);
        }
    }
}
