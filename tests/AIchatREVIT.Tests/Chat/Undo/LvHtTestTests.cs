using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Undo
{
    /// <summary>Bước test LV1-HT: thử phá nút Hoàn tác (lùi lan sang phần khách, hai lượt, hai tài liệu, bấm đúp, số rời, ci.yml).</summary>
    public sealed class LvHtTestTests
    {
        private sealed class Rig
        {
            public Rig(bool feature = true)
            {
                Ledger = new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix);
                Revit = new FakeRevitUndo();
                Controller = new UndoController(Ledger, Revit, new InlineUiDispatcher(), null, TimeSpan.FromMilliseconds(400));
                Revit.Controller = Controller;
                Card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                Controller.AttachCard(Card);
                Controller.FeatureEnabled = feature;
            }

            public UndoLedger Ledger { get; }

            public FakeRevitUndo Revit { get; }

            public UndoController Controller { get; }

            public ApprovalCardViewModel Card { get; }

            public void Turn(Action commits)
            {
                Controller.MarkTurnStart();
                Controller.SetChatBusy(true);
                commits();
                Controller.SetChatBusy(false);
            }

            public void Click() => Controller.UndoCommand.Execute(null);
        }

        private sealed class Recorder : IChatBackend
        {
            public List<string> Texts { get; } = new List<string>();

            public Action? OnTurn { get; set; }

            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Texts.Add(request.Text);
                OnTurn?.Invoke();
                sink.AppendText("ok");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        [Fact]
        public async Task TheNoteForClaude_IsExactlyTheFixedSentencePlusTheTypedText_Once_AndNothingTypedWhileTheCardIsOpenIsSent()
        {
            var backend = new Recorder();
            var dispatcher = new InlineUiDispatcher();
            var vm = new ChatViewModel(backend, dispatcher);
            var card = new ApprovalCardViewModel(dispatcher, TimeSpan.Zero);
            vm.AttachApproval(card);
            var revit = new FakeRevitUndo();
            var controller = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), revit, dispatcher, null, TimeSpan.FromMilliseconds(400));
            revit.Controller = controller;
            vm.AttachUndo(controller);
            vm.AttachSettings(new MemoryChatPreferencesStore(new ChatPreferences(null, ClaudeEffort.Default, false, true)), _ => { });
            backend.OnTurn = () => revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
            vm.InputText = "vẽ tường bí mật Nguyễn Văn A";
            vm.Send();
            await vm.CurrentTurn;
            backend.OnTurn = null;

            controller.UndoCommand.Execute(null);
            Assert.True(card.IsOpen);
            int before = backend.Texts.Count;
            vm.InputText = "tin gõ lúc thẻ mở";
            vm.Send();
            Assert.Equal(before, backend.Texts.Count); // không gửi Claude
            Assert.Equal("tin gõ lúc thẻ mở", vm.InputText); // ô nhập giữ nguyên

            card.Choose(0);
            await controller.CurrentOperation;
            vm.InputText = "câu mới";
            vm.Send();
            await vm.CurrentTurn;
            Assert.Equal(ChatTexts.UndoNoteForClaude + "\n\n" + "câu mới", backend.Texts.Last());
            Assert.DoesNotContain("Nguyễn", backend.Texts.Last());
            Assert.DoesNotContain("tin gõ lúc thẻ mở", string.Join("|", backend.Texts));
        }

        [Fact]
        public void TheTickIsOffFromTheStart_AndAfterEveryTurn_AndOnANewController()
        {
            var rig = new Rig();
            Assert.False(rig.Controller.IncludeManual); // chưa có lượt nào: vẫn không tích
            rig.Turn(() => rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1));
            rig.Revit.UserCommit("Move", 90);
            rig.Controller.IncludeManual = true;
            rig.Controller.MarkTurnStart();
            Assert.False(rig.Controller.IncludeManual);
            rig.Controller.IncludeManual = true;
            rig.Controller.ForgetTurn();
            Assert.False(rig.Controller.IncludeManual);
        }

        [Fact]
        public async Task OnlyTheLastTurnIsUndone_AnEarlierTurnIsNeverTouched()
        {
            var rig = new Rig();
            rig.Turn(() => { rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1); rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 2); });
            rig.Turn(() => rig.Revit.Commit(FakeRevitUndo.AddIn("create_floor"), 3));
            rig.Click();
            Assert.Equal(1, rig.Revit.PostedUndos);
            Assert.Equal(new long[] { 1, 2 }, rig.Revit.Elements.OrderBy(i => i).ToArray());
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
        }

        [Fact]
        public async Task ACustomerEditBelowTheTurn_IsNeverUndone()
        {
            var rig = new Rig();
            rig.Revit.UserCommit("Move", 90);
            rig.Turn(() => { rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1); rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 2); });
            rig.Click();
            Assert.Equal(2, rig.Revit.PostedUndos);
            Assert.Equal(new[] { "Move" }, rig.Revit.UndoNames.ToArray());
            Assert.Contains(90L, rig.Revit.Elements);
            rig.Card.Choose(1); // Hủy hoàn tác
            await rig.Controller.CurrentOperation;
            Assert.Equal(2, rig.Revit.PostedRedos);
        }

        [Fact]
        public async Task ACustomerEditBetweenTwoSteps_UntickedPostsNothing_TickedUndoesAll()
        {
            var rig = new Rig();
            rig.Turn(() =>
            {
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
                rig.Revit.UserCommit("Move", 90);
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_floor"), 2);
            });
            Assert.False(rig.Controller.IncludeManual); // mặc định không tích
            Assert.False(rig.Controller.CanUndo);
            rig.Click();
            Assert.Equal(0, rig.Revit.PostAttempts);

            rig.Controller.IncludeManual = true;
            Assert.True(rig.Controller.CanUndo);
            rig.Click();
            Assert.Equal(3, rig.Revit.PostedUndos);
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
        }

        [Fact]
        public void TwoDocumentsInOneTurn_HaveNoPlan_AndNothingIsPosted()
        {
            var rig = new Rig();
            rig.Turn(() =>
            {
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
                rig.Revit.DocumentKey = "doc:2";
                rig.Revit.ActiveDocumentKey = "doc:2";
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 2);
            });
            Assert.False(rig.Controller.CanUndo);
            rig.Click();
            Assert.Equal(0, rig.Revit.PostAttempts);
        }

        [Fact]
        public async Task ADoubleClick_WhileTheViewIsStale_StillRunsOneUndoOnly()
        {
            // Giao diện thật cập nhật nút trễ (Post): cú bấm thứ hai tới khi nút còn "bấm được". Máy trạng thái phải chặn một mình.
            var queue = new AIchatREVIT.Tests.Chat.History.QueuedUiDispatcher();
            var ledger = new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix);
            var revit = new FakeRevitUndo();
            var controller = new UndoController(ledger, revit, queue, null, TimeSpan.FromMilliseconds(400));
            revit.Controller = controller;
            var card = new ApprovalCardViewModel(queue, TimeSpan.Zero);
            controller.AttachCard(card);
            controller.FeatureEnabled = true;
            controller.MarkTurnStart();
            revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
            revit.Commit(FakeRevitUndo.AddIn("create_walls"), 2);
            queue.Pump();
            Assert.True(controller.CanUndo);

            revit.Hold = new TaskCompletionSource<bool>(); // Revit chưa trả lời bước đầu: đang ở giai đoạn "đang hoàn tác"
            controller.RequestUndo();
            controller.RequestUndo(); // nút chưa kịp tắt (chưa Pump)
            controller.RequestUndo();
            Assert.Equal(UndoPhase.Working, controller.Phase);
            revit.Hold.SetResult(true);
            Assert.Equal(UndoPhase.Confirm, controller.Phase); // chạy hết hai bước rồi hỏi
            queue.Pump();
            Assert.Equal(2, revit.PostedUndos);
            Assert.Equal(2, revit.PostAttempts);
            card.Choose(0);
            await controller.CurrentOperation;
            queue.Pump();
            Assert.Equal(2, revit.PostedUndos);
        }

        [Fact]
        public async Task ADoubleClick_RunsOneUndoOnly()
        {
            var rig = new Rig();
            rig.Turn(() => { rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1); rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 2); });
            rig.Click();
            rig.Click();
            rig.Click();
            Assert.Equal(2, rig.Revit.PostedUndos);
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
            Assert.Equal(2, rig.Revit.PostedUndos);
            Assert.Equal(0, rig.Revit.PostedRedos);
        }

        [Fact]
        public async Task TheCustomersOwnCtrlZ_ThenTheButton_UndoesOnlyWhatIsLeft_NotBeyondTheTurn()
        {
            var rig = new Rig();
            rig.Revit.UserCommit("Move", 90);
            rig.Turn(() =>
            {
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 2);
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 3);
            });
            rig.Revit.UserUndo();
            rig.Click();
            Assert.Equal(2, rig.Revit.PostedUndos);
            Assert.Equal(new[] { "Move" }, rig.Revit.UndoNames.ToArray());
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
        }

        [Fact]
        public void ExactlyTheLimit_IsAllowed_OneMoreIsNot()
        {
            var ok = new Rig();
            ok.Turn(() => { for (int i = 1; i <= ToolLimits.UndoMaxSteps; i++) { ok.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), i); } });
            Assert.True(ok.Controller.CanUndo);

            var over = new Rig();
            over.Turn(() => { for (int i = 1; i <= ToolLimits.UndoMaxSteps + 1; i++) { over.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), i); } });
            Assert.False(over.Controller.CanUndo);
            over.Click();
            Assert.Equal(0, over.Revit.PostAttempts);
        }

        [Fact]
        public void CorruptSettingsFiles_MeanOff()
        {
            string dir = Path.Combine(Path.GetTempPath(), "aichat-lvht-" + Guid.NewGuid().ToString("N"));
            try
            {
                var file = new ChatPreferencesFile(dir);
                Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
                foreach (string text in new[] { string.Empty, "{", "[1,2]", "null", "{\"autoUndo\":1}", "{\"autoUndo\":\"true\"}", "\u0000\u0000", "{\"autoUndo\":false}" })
                {
                    File.WriteAllText(file.Path, text);
                    Assert.False(file.Load().AutoUndo);
                }
            }
            finally
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
        }

        [Fact]
        public void TheUndoCode_HasNoPrivateTimeOrStepNumbers()
        {
            foreach (string file in new[] { "UndoController.cs", "UndoLedger.cs", "IUndoEnvironment.cs" })
            {
                string code = string.Join("\n", File.ReadAllLines(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Undo", file))
                    .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && !l.TrimStart().StartsWith("///", StringComparison.Ordinal)));
                Assert.DoesNotMatch(@"FromSeconds\(|FromMilliseconds\(|FromMinutes\(|Task\.Delay\(\s*\d", code);
                Assert.DoesNotMatch(@"\b(20|60)000\b|\b>\s*(20|60)\b|\b(20|60)\s*\)", code);
            }

            string limits = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolLimits.Lv1Ht.cs"));
            Assert.Contains("UndoStepTimeout = TimeSpan.FromSeconds(20)", limits);
            Assert.Contains("UndoMaxSteps = 60", limits);
        }

        [Fact]
        public void TheWorkflowGlobs_MatchTheTestAndMergeBranchesOnly()
        {
            string yml = File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml"));
            Match m = Regex.Match(yml, @"push:\s*\r?\n\s*branches:\s*\r?\n((?:\s*(?:#[^\r\n]*|-\s*'[^']*')\s*\r?\n)+)");
            Assert.True(m.Success);
            var patterns = Regex.Matches(m.Groups[1].Value, @"-\s*'([^']*)'").Cast<Match>().Select(x => x.Groups[1].Value).ToArray();
            // 23/12/2026 (rút ngắn CI): mọi nhánh gộp có "-gop" cũng chạy, vì đó là nơi chạy lần đủ.
            // 26/12/2026 (hai nhánh): thêm main, nơi build bản chính thức. Ngoài bốn mẫu này không nhánh nào tự chạy.
            Assert.Equal(new[] { "rvt/**-test", "rvt/lv1-gop*", "rvt/**-gop*", "main" }, patterns);

            bool Matches(string branch) => patterns.Any(p =>
                Regex.IsMatch(branch, "^" + Regex.Escape(p).Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*") + "$"));

            Assert.True(Matches("rvt/lv1-ht-hoan-tac-test"));
            Assert.True(Matches("rvt/lv1-rs-test"));
            Assert.True(Matches("rvt/lv1-gop-1"));
            Assert.True(Matches("rvt/tmda-gop-23-12"));
            Assert.False(Matches("rvt/gop"));
            Assert.True(Matches("rvt/x/y-test"));
            Assert.False(Matches("rvt/lv1-ht-hoan-tac"));
            Assert.False(Matches("rvt/lv1-ht-hoan-tac-test2"));
            Assert.True(Matches("main"));
            Assert.False(Matches("Main"));
            Assert.False(Matches("main2"));
            Assert.False(Matches("x/main"));
            Assert.False(Matches("rvt/main"));
            Assert.False(Matches("ban-thu"));
            Assert.False(Matches("rvt/test"));

            // Không bỏ bước nào so với nền: vẫn build.ps1, artifact, không release / tag.
            Assert.Contains("./build.ps1", yml);
            Assert.Contains("workflow_dispatch:", yml);
            Assert.Contains("paths-ignore:", yml);
        }
    }
}
