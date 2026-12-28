using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.Undo
{
    /// <summary>Nút Hoàn tác trong khung chat thật (<see cref="ChatViewModel"/>): vòng đời lượt chat, thẻ xác nhận, tin chen vào, câu báo Claude, công tắc.</summary>
    public sealed class UndoChatViewModelTests
    {
        private sealed class RecordingBackend : IChatBackend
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

        private sealed class Rig
        {
            public Rig(bool feature = true, bool settingsFirst = true, IUiDispatcher? uiDispatcher = null)
            {
                Backend = new RecordingBackend();
                IUiDispatcher dispatcher = uiDispatcher ?? new InlineUiDispatcher();
                Vm = new ChatViewModel(Backend, dispatcher);
                Card = new ApprovalCardViewModel(dispatcher, TimeSpan.Zero);
                Vm.AttachApproval(Card);
                Store = new MemoryChatPreferencesStore(new ChatPreferences(null, ClaudeEffort.Default, false, feature));
                Revit = new FakeRevitUndo();
                Controller = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), Revit, dispatcher, null,
                    TimeSpan.FromMilliseconds(400));
                Revit.Controller = Controller;
                if (settingsFirst)
                {
                    Vm.AttachSettings(Store, _ => { });
                    Vm.AttachUndo(Controller);
                }
                else
                {
                    Vm.AttachUndo(Controller);
                    Vm.AttachSettings(Store, _ => { });
                }
            }

            public RecordingBackend Backend { get; }

            public ChatViewModel Vm { get; }

            public ApprovalCardViewModel Card { get; }

            public MemoryChatPreferencesStore Store { get; }

            public FakeRevitUndo Revit { get; }

            public UndoController Controller { get; }

            public async Task SendAsync(string text)
            {
                Vm.InputText = text;
                Vm.Send();
                await Vm.CurrentTurn;
            }

            /// <summary>Một lượt mà Claude ghi ba bước vào mô hình.</summary>
            public async Task WorkTurnAsync()
            {
                Backend.OnTurn = () =>
                {
                    Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1, 2);
                    Revit.Commit(FakeRevitUndo.AddIn("create_floor"), 3);
                    Revit.Commit(FakeRevitUndo.AddIn("create_doors"), 4);
                };
                await SendAsync("vẽ nhà");
                Backend.OnTurn = null;
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TheButtonAppearsAfterTheTurn_NotDuringIt_InEitherAttachOrder(bool settingsFirst)
        {
            var rig = new Rig(settingsFirst: settingsFirst);
            bool visibleDuring = true;
            rig.Backend.OnTurn = () =>
            {
                rig.Revit.Commit(FakeRevitUndo.AddIn("create_walls"), 1);
                visibleDuring = rig.Controller.IsVisible;
            };
            await rig.SendAsync("vẽ tường");
            Assert.False(visibleDuring);
            Assert.True(rig.Vm.HasUndo);
            Assert.True(rig.Controller.IsVisible);
            Assert.True(rig.Controller.CanUndo);
        }

        [Fact]
        public async Task UndoThenAgree_ChatCardIsInTheChatPane_AndTheNextTurnTellsClaudeOnce()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            rig.Controller.UndoCommand.Execute(null);

            Assert.True(rig.Vm.IsApprovalPending); // thẻ là thẻ của khung chat
            Assert.Same(rig.Card, rig.Vm.Approval);
            Assert.Equal(ChatTexts.UndoCardInstruction(3), rig.Card.Instruction);

            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
            Assert.Contains(rig.Vm.Messages, m => m.Role == ChatRole.System && m.Text == ChatTexts.UndoDoneMessage);

            await rig.SendAsync("vẽ lại cho nhỏ hơn");
            string sentToClaude = rig.Backend.Texts.Last();
            Assert.StartsWith(ChatTexts.UndoNoteForClaude, sentToClaude);
            Assert.EndsWith("vẽ lại cho nhỏ hơn", sentToClaude);
            // Khách chỉ thấy câu mình gõ.
            Assert.Equal("vẽ lại cho nhỏ hơn", rig.Vm.Messages.Last(m => m.Role == ChatRole.User).Text);

            await rig.SendAsync("tiếp");
            Assert.Equal("tiếp", rig.Backend.Texts.Last()); // chỉ một lần
        }

        [Fact]
        public async Task UndoThenCancel_ClaudeIsNotToldAnything_AndTheButtonIsBack()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            rig.Controller.UndoCommand.Execute(null);
            rig.Card.Choose(1);
            await rig.Controller.CurrentOperation;
            Assert.True(rig.Controller.CanUndo);
            Assert.Contains(rig.Vm.Messages, m => m.Text == ChatTexts.UndoRedoneMessage);

            await rig.SendAsync("tiếp");
            Assert.Equal("tiếp", rig.Backend.Texts.Last());
        }

        [Fact]
        public async Task ATypedMessage_WhileTheUndoCardIsOpen_IsNotSent_TheCardAsksToFinishFirst()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            int turns = rig.Backend.Texts.Count;
            rig.Controller.UndoCommand.Execute(null);

            rig.Vm.InputText = "vẽ thêm một cái cửa";
            rig.Vm.Send();
            Assert.Equal(turns, rig.Backend.Texts.Count); // KHÔNG gửi cho Claude
            Assert.Equal("vẽ thêm một cái cửa", rig.Vm.InputText); // ô nhập giữ nguyên
            Assert.True(rig.Card.ShowReminder); // thẻ nhắc hoàn thành xác nhận trước
            Assert.False(rig.Vm.CanSend);
            Assert.False(rig.Vm.SendCommand.CanExecute(null));
            Assert.False(rig.Vm.IsRunning);

            // Các lối khác bắt đầu một lượt (gợi ý, "Lưu cách vẽ") cũng bị chặn.
            Assert.False(rig.Vm.SendSkillDraftRequest("x", "y", _ => { }));
            Assert.Equal(turns, rig.Backend.Texts.Count);

            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
            rig.Vm.Send();
            await rig.Vm.CurrentTurn;
            Assert.Equal(turns + 1, rig.Backend.Texts.Count); // xong thẻ rồi mới gửi được
        }

        [Fact]
        public async Task WhileUndoing_SendAndNewConversationWait()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            rig.Revit.Hold = new TaskCompletionSource<bool>();
            int turns = rig.Backend.Texts.Count;
            int messages = rig.Vm.Messages.Count;

            rig.Controller.UndoCommand.Execute(null);
            Assert.True(rig.Controller.IsWorking);
            rig.Vm.InputText = "tin mới";
            Assert.False(rig.Vm.CanSend);
            rig.Vm.Send();
            Assert.Equal(turns, rig.Backend.Texts.Count);
            Assert.Equal("tin mới", rig.Vm.InputText);
            Assert.Equal(ChatTexts.UndoWorking, rig.Vm.PromptNotice);

            Assert.False(rig.Vm.NewConversationCommand.CanExecute(null));
            rig.Vm.NewConversation();
            Assert.Equal(messages, rig.Vm.Messages.Count); // không bị xoá giữa chừng

            rig.Revit.Hold.SetResult(true);
            await WaitUntil(() => rig.Card.IsOpen);
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;
            Assert.True(rig.Vm.NewConversationCommand.CanExecute(null));
        }

        [Fact]
        public async Task NewConversation_WhileTheCardIsOpen_IsCancelUndo_AndForgetsTheTurn()
        {
            // Như WPF: mọi cập nhật giao diện đi qua MỘT luồng giao diện (ở đây do test bơm), không chạy lẫn với việc xoá danh sách tin.
            var ui = new AIchatREVIT.Tests.Chat.History.QueuedUiDispatcher();
            var rig = new Rig(uiDispatcher: ui);
            await rig.WorkTurnAsync();
            ui.Pump();
            rig.Controller.UndoCommand.Execute(null);
            ui.Pump();
            Assert.Empty(rig.Revit.Elements);

            rig.Vm.NewConversation();
            ui.Pump();
            await rig.Controller.CurrentOperation;
            ui.Pump();
            Assert.Equal(new long[] { 1, 2, 3, 4 }, rig.Revit.Elements.OrderBy(i => i).ToArray()); // kết quả được trả lại
            Assert.False(rig.Controller.IsVisible); // cuộc trò chuyện mới: không còn "việc vừa rồi"
            Assert.Null(rig.Controller.TakeNoteForClaude());
        }

        [Fact]
        public async Task NewConversation_AfterAgree_DropsTheNoteForClaude()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            rig.Controller.UndoCommand.Execute(null);
            rig.Card.Choose(0);
            await rig.Controller.CurrentOperation;

            rig.Vm.NewConversation();
            Assert.False(rig.Controller.IsVisible);
            await rig.SendAsync("xin chào");
            Assert.Equal("xin chào", rig.Backend.Texts.Last());
        }

        [Fact]
        public async Task AnAnswerOnlyTurn_AfterAWorkTurn_HidesTheButton()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            Assert.True(rig.Controller.IsVisible);
            await rig.SendAsync("cái này là gì?"); // hỏi đáp: không ghi gì
            Assert.False(rig.Controller.IsVisible);
        }

        [Fact]
        public async Task DisposingTheChat_WithTheCardOpen_DoesNotRedo()
        {
            var rig = new Rig();
            await rig.WorkTurnAsync();
            rig.Controller.UndoCommand.Execute(null);
            rig.Vm.Dispose();
            await rig.Controller.CurrentOperation;
            Assert.Equal(0, rig.Revit.PostedRedos);
        }

        [Fact]
        public void TheSettingsSwitch_IsOffByDefault_AndDrivesTheController()
        {
            var rig = new Rig(feature: false);
            Assert.False(rig.Vm.Settings.AutoUndoEnabled);
            Assert.False(rig.Controller.FeatureEnabled);

            rig.Vm.Settings.AutoUndoEnabled = true;
            Assert.True(rig.Controller.FeatureEnabled);
            Assert.True(rig.Store.Current.AutoUndo);

            // Đổi lựa chọn khác không làm mất công tắc.
            rig.Vm.Settings.OnDemandToolsEnabled = true;
            Assert.True(rig.Store.Current.AutoUndo);
            rig.Vm.Settings.AutoUndoEnabled = false;
            Assert.False(rig.Controller.FeatureEnabled);
            Assert.True(rig.Store.Current.OnDemandTools);
        }

        [Fact]
        public async Task SwitchOff_TheButtonOnlyGuides_AndSendsNothingToRevit()
        {
            var rig = new Rig(feature: false);
            await rig.WorkTurnAsync();
            Assert.True(rig.Controller.IsVisible);
            rig.Controller.UndoCommand.Execute(null);
            Assert.Equal(ChatTexts.UndoGuide(3, 0), rig.Controller.ReasonText);
            Assert.Equal(0, rig.Revit.PostAttempts);
            Assert.False(rig.Card.IsOpen);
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
