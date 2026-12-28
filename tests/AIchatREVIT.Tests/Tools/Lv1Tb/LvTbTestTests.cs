using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Tb
{
    /// <summary>
    /// Bước test LV1-TB (thử phá): xác nhận phá dữ liệu qua thẻ của <see cref="CardPrompts"/> mặc định là "Không" ở mọi đường không bấm nút
    /// đồng ý (hết giờ, Dừng, khung đóng, bấm vội trong 0,5 giây), nút thẻ cũ không trả lời thẻ mới, chống bấm đúp ở cả đường cổng an toàn,
    /// vào lại, và chữ của thông báo không lọt vào lời gửi Claude.
    /// </summary>
    public sealed class LvTbTestTests
    {
        private sealed class ManualClock
        {
            private long _ticks = TimeSpan.FromSeconds(100).Ticks;

            public TimeSpan Now => TimeSpan.FromTicks(Interlocked.Read(ref _ticks));

            public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
        }

        /// <summary>Cách chờ giả: chạy "việc khách làm" ngay lúc chờ (như khung chat bơm tin nhắn), rồi báo đã xong hay chưa.</summary>
        private sealed class ScriptedWaiter : IApprovalWaiter
        {
            private readonly Action<Task> _customer;

            public ScriptedWaiter(Action<Task> customer)
            {
                _customer = customer;
            }

            public bool Wait(Task task, TimeSpan timeout)
            {
                _customer(task);
                return task.IsCompleted;
            }
        }

        private static (CardPrompts Prompts, ApprovalCardViewModel Card) Surface(Action<ApprovalCardViewModel, Task> customer, TimeSpan? quiet = null,
            Func<TimeSpan>? clock = null)
        {
            ApprovalCardViewModel? card = null;
            var prompts = new CardPrompts(new ScriptedWaiter(task => customer(card!, task)));
            card = new ApprovalCardViewModel(new InlineUiDispatcher(), quiet ?? TimeSpan.Zero, clock);
            prompts.Attach(card);
            return (prompts, card);
        }

        // ---------- xác nhận phá dữ liệu qua thẻ: mọi đường không-đồng-ý là "Không" ----------

        private sealed class CardSkillDialogs : ISkillDialogs
        {
            private readonly CardPrompts _prompts;

            public CardSkillDialogs(CardPrompts prompts)
            {
                _prompts = prompts;
            }

            public string? PickImportFile() => null;

            public string? ExportPath { get; set; }

            public string? PickExportPath(string suggestedFileName, SkillExportFormat format) => ExportPath;

            public SkillEditorResult? ShowEditor(SkillEditorRequest request) => null;

            public bool Confirm(string title, string message, string confirmText, string cancelText) => _prompts.Confirm(title, message, confirmText, cancelText);

            public void ShowMessage(string title, string message) => _prompts.Notify(title, message);
        }

        public static IEnumerable<object[]> NonConsentWays()
        {
            yield return new object[] { "khách bấm Không" };
            yield return new object[] { "Dừng" };
            yield return new object[] { "khung chat đóng" };
            yield return new object[] { "hết giờ (không ai bấm)" };
            yield return new object[] { "bấm Đồng ý quá vội (trong 0,5 giây)" };
        }

        private static (CardPrompts Prompts, ApprovalCardViewModel Card) SurfaceFor(string way)
        {
            switch (way)
            {
                case "khách bấm Không":
                    return Surface((card, _) => card.Choices.Single(c => c.IsDecline).Command.Execute(null));
                case "Dừng":
                    return Surface((card, _) => card.DeclineAll());
                case "khung chat đóng":
                    return Surface((card, _) => card.Dispose());
                case "hết giờ (không ai bấm)":
                    return Surface((_, __) => { });
                default:
                    // Cú bấm "Đồng ý" tới ngay khi thẻ hiện, trong khoảng bỏ qua mặc định (đồng hồ đứng yên): bị bỏ.
                    return Surface((card, _) => card.Choices[0].Command.Execute(null), SafetyLimits.ApprovalIgnoreClicksFor, () => TimeSpan.FromSeconds(5));
            }
        }

        [Theory]
        [MemberData(nameof(NonConsentWays))]
        public void SkillDelete_KeepsTheSkill_OnEveryWayThatIsNotAnExplicitYes(string way)
        {
            using (var sandbox = new SkillSandbox())
            {
                SkillLibrary library = sandbox.Library();
                library.CreateUserSkill(new SkillDocument("xoa-thu", "Thử xoá.", "Nội dung."), true);
                (CardPrompts prompts, ApprovalCardViewModel card) = SurfaceFor(way);
                using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), new CardSkillDialogs(prompts), new NoOpener(), null,
                    TimeSpan.FromMilliseconds(300)))
                {
                    panel.Items.Single().DeleteCommand.Execute(null);
                    Assert.Single(panel.Items);
                    Assert.NotNull(library.Find(panel.Items.Single().Id));
                    Assert.False(card.HasPendingCard, "thẻ phải biến mất sau khi Confirm trả về");
                }
            }
        }

        [Fact]
        public void SkillDelete_DeletesOnlyAfterTheCustomerPressesTheDeleteButtonOnTheCard()
        {
            using (var sandbox = new SkillSandbox())
            {
                SkillLibrary library = sandbox.Library();
                library.CreateUserSkill(new SkillDocument("xoa-thu", "Thử xoá.", "Nội dung."), true);
                var (prompts, card) = Surface((c, _) =>
                {
                    Assert.Equal(new[] { SkillTexts.DeleteConfirm, SkillTexts.Cancel }, c.Choices.Select(x => x.Text).ToArray());
                    Assert.True(c.Choices[1].IsDecline); // nút mặc định là Huỷ
                    c.Choices[0].Command.Execute(null);
                });
                using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), new CardSkillDialogs(prompts), new NoOpener(), null,
                    TimeSpan.FromMilliseconds(300)))
                {
                    panel.Items.Single().DeleteCommand.Execute(null);
                    Assert.Empty(panel.Items);
                    Assert.False(card.HasPendingCard);
                }
            }
        }

        private sealed class NoOpener : ISkillFileOpener
        {
            public bool CanOpen(string extension, out string reason)
            {
                reason = string.Empty;
                return false;
            }

            public void Open(string path)
            {
            }
        }

        [Theory]
        [MemberData(nameof(NonConsentWays))]
        public async Task Logout_StaysLoggedIn_OnEveryWayThatIsNotAnExplicitYes(string way)
        {
            (CardPrompts prompts, ApprovalCardViewModel _) = SurfaceFor(way);
            var account = new CountingAccount();
            var vm = new ChatViewModel(new IdleBackend(), new InlineUiDispatcher(), account, prompts);
            vm.EnsureAccountChecked();
            await vm.CurrentAccountTask;
            vm.LogoutCommand.Execute(null);
            await vm.CurrentAccountTask; // nếu việc đăng xuất đã bắt đầu (không hỏi) thì chờ nó chạy xong rồi mới đếm
            Assert.Equal(0, account.Logouts);
        }

        [Fact]
        public async Task Logout_RunsAfterAnExplicitYesOnTheCard()
        {
            (CardPrompts prompts, ApprovalCardViewModel _) = Surface((card, _) => card.Choices[0].Command.Execute(null));
            var account = new CountingAccount();
            var vm = new ChatViewModel(new IdleBackend(), new InlineUiDispatcher(), account, prompts);
            vm.EnsureAccountChecked();
            await vm.CurrentAccountTask;
            vm.LogoutCommand.Execute(null);
            await vm.CurrentAccountTask;
            Assert.Equal(1, account.Logouts);
        }

        private sealed class IdleBackend : IChatBackend
        {
            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                sink.ReportCompleted("xong");
                return Task.CompletedTask;
            }
        }

        private sealed class CountingAccount : IAccountService
        {
            private int _logouts;

            public int Logouts => Volatile.Read(ref _logouts);

            private static readonly AccountStatus In = new AccountStatus(AccountState.LoggedIn, "Đã đăng nhập");

            public Task<AccountStatus> GetStatusAsync(bool recheckInstallation, CancellationToken cancellationToken) => Task.FromResult(In);

            public Task<AccountActionResult> LoginAsync(CancellationToken cancellationToken) => Task.FromResult(new AccountActionResult(In, "ok", true));

            public Task<AccountActionResult> LogoutAsync(CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref _logouts);
                return Task.FromResult(new AccountActionResult(In, AgentTexts.LogoutDone, true));
            }
        }

        // ---------- xoá lịch sử toàn bộ: phải hỏi, "Không" thì còn nguyên (bước test LV1-TB: trước đó chưa test nào đòi hỏi) ----------

        [Fact]
        public async Task ClearAllHistory_AsksFirst_AndDeclineKeepsEveryFileAndMessage()
        {
            using (var temp = new TempDirectory())
            {
                ProjectIdentity a = Docs.File("doc:1", @"C:\Du an\Nha A.rvt");
                ProjectIdentity b = Docs.File("doc:2", @"C:\Du an\Nha B.rvt", "6f1c2a3b-0000-4000-8000-00000000000b");
                var revit = new HistoryChat(temp.Path);
                revit.History.ActivateDocument(a);
                await revit.SayAsync("a");
                revit.History.ActivateDocument(b);
                await revit.SayAsync("b");
                revit.History.Flush();

                revit.Prompts.Answer = false;
                revit.History.ClearAllCommand.Execute(null);
                Assert.Equal(new[] { ChatTexts.HistoryClearAllTitle }, revit.Prompts.Asked);
                Assert.Equal(2, System.IO.Directory.GetFiles(revit.Store.Directory, "*.json").Length);
                Assert.Contains(revit.Shown, t => t.Contains("b"));

                revit.Prompts.Answer = true;
                revit.History.ClearAllCommand.Execute(null);
                Assert.Equal(2, revit.Prompts.Asked.Count);
                Assert.Empty(System.IO.Directory.GetFiles(revit.Store.Directory, "*.json"));
            }
        }

        // ---------- khôi phục bản trước và ghi đè file xuất: phải hỏi, mọi đường không-đồng-ý giữ nguyên ----------

        [Theory]
        [MemberData(nameof(NonConsentWays))]
        public void RestorePreviousVersion_KeepsTheCurrentText_OnEveryWayThatIsNotAnExplicitYes(string way)
        {
            using (var sandbox = new SkillSandbox())
            {
                SkillLibrary library = sandbox.Library();
                SkillEntry made = library.CreateUserSkill(new SkillDocument("khoi-phuc", "Mô tả.", "Bản một."), true);
                library.Save(made.Id, new SkillDocument("khoi-phuc", "Mô tả.", "Bản hai."));
                (CardPrompts prompts, ApprovalCardViewModel _) = SurfaceFor(way);
                using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), new CardSkillDialogs(prompts), new NoOpener(), null,
                    TimeSpan.FromMilliseconds(300)))
                {
                    panel.Items.Single().RestoreCommand.Execute(null);
                    Assert.Equal("Bản hai.", library.Find(made.Id)!.Document.Body);
                }
            }
        }

        [Fact]
        public void RestorePreviousVersion_RestoresOnlyAfterTheCustomerPressesTheRestoreButton()
        {
            using (var sandbox = new SkillSandbox())
            {
                SkillLibrary library = sandbox.Library();
                SkillEntry made = library.CreateUserSkill(new SkillDocument("khoi-phuc", "Mô tả.", "Bản một."), true);
                library.Save(made.Id, new SkillDocument("khoi-phuc", "Mô tả.", "Bản hai."));
                (CardPrompts prompts, ApprovalCardViewModel _) = Surface((card, _) =>
                {
                    Assert.True(card.Choices[1].IsDecline);
                    card.Choices[0].Command.Execute(null);
                });
                using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), new CardSkillDialogs(prompts), new NoOpener(), null,
                    TimeSpan.FromMilliseconds(300)))
                {
                    panel.Items.Single().RestoreCommand.Execute(null);
                    Assert.Equal("Bản một.", library.Find(made.Id)!.Document.Body);
                }
            }
        }

        [Theory]
        [MemberData(nameof(NonConsentWays))]
        public void ExportOverwrite_KeepsTheExistingFile_OnEveryWayThatIsNotAnExplicitYes(string way)
        {
            using (var sandbox = new SkillSandbox())
            using (var temp = new TempDirectory())
            {
                SkillLibrary library = sandbox.Library();
                library.CreateUserSkill(new SkillDocument("xuat-thu", "Mô tả.", "Nội dung mới."), true);
                string existing = System.IO.Path.Combine(temp.Path, "xuat-thu", SkillLocations.SkillFileName);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(existing)!);
                System.IO.File.WriteAllText(existing, "BAN-CU");
                (CardPrompts prompts, ApprovalCardViewModel _) = SurfaceFor(way);
                var dialogs = new CardSkillDialogs(prompts) { ExportPath = System.IO.Path.Combine(temp.Path, "xuat-thu") };
                using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), dialogs, new NoOpener(), null, TimeSpan.FromMilliseconds(300)))
                {
                    panel.Items.Single().ExportFolderCommand.Execute(null);
                    Assert.Equal("BAN-CU", System.IO.File.ReadAllText(existing));
                }
            }
        }

        [Fact]
        public void ExportOverwrite_OverwritesOnlyAfterTheCustomerPressesTheOverwriteButton()
        {
            using (var sandbox = new SkillSandbox())
            using (var temp = new TempDirectory())
            {
                SkillLibrary library = sandbox.Library();
                library.CreateUserSkill(new SkillDocument("xuat-thu", "Mô tả.", "Nội dung mới."), true);
                string existing = System.IO.Path.Combine(temp.Path, "xuat-thu", SkillLocations.SkillFileName);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(existing)!);
                System.IO.File.WriteAllText(existing, "BAN-CU");
                (CardPrompts prompts, ApprovalCardViewModel _) = Surface((card, _) => card.Choices[0].Command.Execute(null));
                var dialogs = new CardSkillDialogs(prompts) { ExportPath = System.IO.Path.Combine(temp.Path, "xuat-thu") };
                using (var panel = new SkillsPanelViewModel(library, new InlineUiDispatcher(), dialogs, new NoOpener(), null, TimeSpan.FromMilliseconds(300)))
                {
                    panel.Items.Single().ExportFolderCommand.Execute(null);
                    Assert.Contains("Nội dung mới.", System.IO.File.ReadAllText(existing));
                }
            }
        }

        // ---------- nút của thẻ cũ không trả lời thẻ mới ----------

        [Fact]
        public async Task ALateClickOnAnExpiredConfirmCard_NeverAnswersTheNextConfirmCard()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var shortPrompts = new CardPrompts(timeout: TimeSpan.FromMilliseconds(200));
            var longPrompts = new CardPrompts(timeout: TimeSpan.FromSeconds(30));
            shortPrompts.Attach(card);
            longPrompts.Attach(card);

            Task<bool> first = Task.Run(() => shortPrompts.Confirm("Xoá skill", "Xoá A?", "Xoá", "Huỷ"));
            WaitFor(() => card.IsOpen);
            ApprovalChoiceViewModel oldYes = card.Choices[0];
            Assert.False(await first); // hết giờ → thẻ A gỡ
            WaitFor(() => !card.IsOpen);

            Task<bool> second = Task.Run(() => longPrompts.Confirm("Xoá skill", "Xoá B?", "Xoá", "Huỷ"));
            WaitFor(() => card.IsOpen && card.Content == "Xoá B?");
            oldYes.Command.Execute(null); // cú bấm muộn trên nút thẻ cũ
            Assert.False(second.IsCompleted);
            Assert.True(card.IsOpen);

            card.Choices[1].Command.Execute(null);
            Assert.False(await second);
        }

        [Fact]
        public async Task ClosingTheChatOrPressingStop_AnswersNoAtOnce_NotAfterTheLongTimeout()
        {
            foreach (bool dispose in new[] { true, false })
            {
                var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
                var prompts = new CardPrompts(timeout: TimeSpan.FromMinutes(10));
                prompts.Attach(card);
                Task<bool> asked = Task.Run(() => prompts.Confirm("Xoá skill", "Xoá?", "Xoá", "Huỷ"));
                WaitFor(() => card.IsOpen);
                if (dispose)
                {
                    card.Dispose(); // khung chat đóng
                }
                else
                {
                    card.DeclineAll(); // Dừng / cuộc trò chuyện mới
                }

                Assert.Same(asked, await Task.WhenAny(asked, Task.Delay(TimeSpan.FromSeconds(20))));
                Assert.False(await asked);
            }
        }

        // ---------- vào lại ----------

        [Fact]
        public void ConfirmCalledWhileTheWaiterIsPumping_IsNo_AndDoesNotDisturbTheOuterCard()
        {
            CardPrompts? prompts = null;
            bool inner = true;
            ApprovalCardViewModel? card = null;
            int depth = 0;
            prompts = new CardPrompts(new ScriptedWaiter(task =>
            {
                if (++depth > 1)
                {
                    return; // vào lại lần nữa: không đệ quy vô hạn (nếu mã sai, test báo lỗi thay vì sập)
                }

                // Trong lúc luồng giao diện bơm tin nhắn, khách bấm một nút khác dẫn tới hỏi xác nhận lần nữa.
                inner = prompts!.Confirm("Xoá lịch sử", "Xoá hết?", "Xoá", "Huỷ");
                Assert.True(card!.ShowReminder);
                Assert.Equal(1, card.PendingCount);
                card.Choices[0].Command.Execute(null);
            }));
            card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            prompts.Attach(card);

            Assert.True(prompts.Confirm("Xoá skill", "Xoá?", "Xoá", "Huỷ"));
            Assert.False(inner);
            Assert.False(card.HasPendingCard);
        }

        [Fact]
        public void NoticeShownWhileAConfirmCardIsWaiting_DoesNotReplaceIt_AndAppearsAfterIt()
        {
            ApprovalCardViewModel? card = null;
            CardPrompts? prompts = null;
            string? instructionWhenAnswering = null;
            prompts = new CardPrompts(new ScriptedWaiter(task =>
            {
                Assert.True(prompts!.Notify("Báo", "Tin báo."));
                Assert.True(prompts.Notify("Báo 2", "Tin báo hai."));
                instructionWhenAnswering = card!.Instruction;
                card.Choices[1].Command.Execute(null); // Huỷ
            }));
            card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            prompts.Attach(card);

            Assert.False(prompts.Confirm("Xoá skill", "Xoá?", "Xoá", "Huỷ"));
            Assert.Equal("Xoá skill", instructionWhenAnswering); // thẻ xác nhận vẫn là thẻ đang hiện
            Assert.Equal("Báo", card.Instruction); // rồi tới thông báo, không mất cái nào
            card.Choose(0);
            Assert.Equal("Báo 2", card.Instruction);
            card.Choose(0);
            Assert.False(card.IsOpen);
        }

        [Fact]
        public void ManyNoticesInARow_AreAllShownOneByOne_NoneLost()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var prompts = new CardPrompts();
            prompts.Attach(card);
            for (int i = 0; i < 40; i++)
            {
                Assert.True(prompts.Notify("Tin " + i, "n" + i));
            }

            for (int i = 0; i < 40; i++)
            {
                Assert.Equal("Tin " + i, card.Instruction);
                card.Choose(0);
            }

            Assert.False(card.IsOpen);
            Assert.False(prompts.HasOpenCard);
        }

        // ---------- chữ của thông báo không đi vào lời gửi Claude / tin nhắn ----------

        private sealed class CapturingBackend : IChatBackend
        {
            public List<string> Texts { get; } = new List<string>();

            public string ModeDescription => "Thử";

            public void ResetConversation()
            {
            }

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Texts.Add(request.Text);
                sink.ReportCompleted("xong");
                return Task.CompletedTask;
            }
        }

        [Fact]
        public void NoticeAndConfirmText_NeverReachTheClaudeRequestOrTheMessageList()
        {
            var backend = new CapturingBackend();
            var prompts = new CardPrompts();
            var chat = new ChatViewModel(backend, new InlineUiDispatcher(), null, prompts);
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            chat.AttachApproval(card);
            prompts.Attach(card);

            const string leak = "KHOA-BI-MAT-12345 C:\\Users\\nguyen.van.a\\secret.txt";
            Assert.True(prompts.Notify("Thư mục xuất", "Không mở được: " + leak));
            Assert.Contains(leak, card.Content);
            card.Choose(0);

            chat.InputText = "Vẽ một bức tường";
            chat.Send();
            chat.CurrentTurn.GetAwaiter().GetResult();
            Assert.Equal(new[] { "Vẽ một bức tường" }, backend.Texts);
            Assert.DoesNotContain(chat.Messages, m => m.Text.Contains("KHOA-BI-MAT"));
        }

        // ---------- chống bấm đúp qua cổng an toàn (hai thẻ liền nhau của một lệnh) ----------

        [Fact]
        public async Task DoubleClickOnTheFirstGateCard_DoesNotApproveTheSecondGateCard()
        {
            var clock = new ManualClock();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), clock: () => clock.Now);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(30));
            broker.Attach(card, () => true);

            Task<(ApprovalResponse First, ApprovalResponse Second)> command = Task.Run(() =>
            {
                ApprovalResponse a = broker.Ask(YesNo("Xoá 3 tường?"));
                ApprovalResponse b = broker.Ask(YesNo("Tạo 60 cột?"));
                return (a, b);
            });

            WaitFor(() => card.IsOpen && card.Instruction == "Xoá 3 tường?");
            clock.Advance(TimeSpan.FromSeconds(2));
            ApprovalChoiceViewModel yes = card.Choices[0];
            yes.Command.Execute(null); // cú bấm thứ nhất
            WaitFor(() => card.IsOpen && card.Instruction == "Tạo 60 cột?");
            card.Choices[0].Command.Execute(null); // cú bấm thứ hai của cú bấm đúp
            yes.Command.Execute(null); // và nút cũ cũng bị bấm lại
            Assert.True(card.IsOpen);
            Assert.False(command.IsCompleted);

            clock.Advance(TimeSpan.FromMilliseconds(500));
            card.Choices[1].Command.Execute(null); // khách đọc rồi bấm Không
            (ApprovalResponse first, ApprovalResponse second) = await command;
            Assert.Equal(0, first.Choice);
            Assert.Equal(1, second.Choice);
        }

        [Fact]
        public void EveryKindOfCardGetsTheQuietWindow_ImageConsent_Plan_ConfirmAndNotice()
        {
            var clock = new ManualClock();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), clock: () => clock.Now);
            // Thẻ ba nút có ô tích (ảnh view), thẻ có danh sách (kế hoạch), thẻ hai nút, thẻ một nút.
            var requests = new[]
            {
                new ApprovalRequest("t", "Cho xem ảnh?", "c", new string[0], new[] { "Lần này", "Tới khi đóng Revit", "Không" }, 2, "Tắt hẳn"),
                new ApprovalRequest("t", "Tạo?", "c", new[] { "24 tường", "3 sàn" }, new[] { "Đồng ý", "Không" }, 1),
                YesNo("Xoá?"),
                new ApprovalRequest(string.Empty, "Báo", "c", new string[0], new[] { "Đóng" }, 0),
            };
            var tasks = requests.Select(r => card.Present(r, CancellationToken.None)!).ToArray();
            for (int i = 0; i < requests.Length; i++)
            {
                card.Choose(0);
                card.Choices[0].Command.Execute(null);
                Assert.False(tasks[i].IsCompleted, "thẻ " + i + " nhận cú bấm trong 0,5 giây đầu");
                clock.Advance(SafetyLimits.ApprovalIgnoreClicksFor - TimeSpan.FromMilliseconds(1));
                card.Choose(0);
                Assert.False(tasks[i].IsCompleted, "thẻ " + i + " nhận cú bấm ở 499 ms");
                clock.Advance(TimeSpan.FromMilliseconds(1));
                card.Choose(0);
                Assert.True(tasks[i].IsCompleted, "thẻ " + i + " không nhận cú bấm sau 500 ms");
            }
        }

        [Fact]
        public void AClickIgnoredInTheQuietWindow_IsNotQueuedToRunLater()
        {
            var clock = new ManualClock();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), clock: () => clock.Now);
            Task<ApprovalResponse> t = card.Present(YesNo("Xoá?"), CancellationToken.None)!;
            card.Choose(0);
            card.Choices[0].Command.Execute(null);
            clock.Advance(TimeSpan.FromSeconds(10)); // nhiều thời gian trôi qua, không ai bấm thêm
            Assert.False(t.IsCompleted);
            Assert.True(card.IsOpen);
            card.DeclineAll();
        }

        [Fact]
        public void TheRealClock_IgnoresAnImmediateClick_UnlessTheMachineStalledForHalfASecond()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher());
            Stopwatch watch = Stopwatch.StartNew();
            Task<ApprovalResponse> t = card.Present(YesNo("x"), CancellationToken.None)!;
            card.Choose(0);
            if (watch.Elapsed < TimeSpan.FromMilliseconds(200)) // máy CI bị đứng hình thì không khẳng định gì
            {
                Assert.False(t.IsCompleted);
            }

            card.DeclineAll();
            Assert.True(t.IsCompleted);
        }

        private static ApprovalRequest YesNo(string text) => new ApprovalRequest("t", text, "c", new string[0], new[] { "Đồng ý", "Không" }, 1);

        private static void WaitFor(Func<bool> condition)
        {
            DateTime until = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < until, "timed out waiting");
                Thread.Sleep(5);
            }
        }
    }
}
