using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Controls;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Selection;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.UiSnapshot
{
    /// <summary>
    /// Đợt UX 3 (ý 7): cảnh cho các thẻ của đợt UX 2 và các ý mới của đợt UX 3; cảnh chính vẽ thêm ở bề rộng hẹp nhất của khung
    /// chat (240 px). Đồng hồ và giờ trên tin cố định (<see cref="Clock"/>). Dữ liệu mẫu, không dữ liệu thật.
    /// </summary>
    internal static partial class Program
    {
        /// <summary>Giờ cố định của mọi cảnh: 14:32 ngày 22/12/2026 theo giờ máy.</summary>
        private static readonly DateTimeOffset Clock = new DateTimeOffset(new DateTime(2026, 12, 22, 14, 32, 0, DateTimeKind.Local));

        private const double NarrowWidth = RevitTheme.PaneMinWidth;

        /// <summary>Chiều cao khung ở cảnh cần danh sách tin cuộn được.</summary>
        private const double ScrollPaneHeight = 620;

        private static IEnumerable<Scene> Ux3Scenes()
        {
            // ---- thẻ của đợt UX 2 ----
            yield return PaneScene("22-the-bat-dau", "Thẻ Bắt đầu (chưa đăng nhập)", PaneWidth, false, false, chat =>
            {
                chat.ViewModel.AttachGettingStarted(new MemoryGettingStartedStore());
                chat.ViewModel.EnsureAccountChecked();
                chat.WaitAccount();
                Require(Renderer.PumpUntil(() => chat.ViewModel.ShowStartCard, StepTimeout), "start card not shown");
            });
            yield return PaneScene("23-tin-cho", "Tin đang chờ gửi khi đang chạy, đồng hồ 0:42", PaneWidth, true, false, chat =>
            {
                StartRunning(chat, SampleText.AskWalls, ScriptedBackend.RunningTurn);
                chat.ViewModel.InputText = SampleText.AskLevel;
                chat.ViewModel.QueueCommand.Execute(null);
                Require(chat.ViewModel.HasQueuedMessage && chat.ViewModel.ElapsedText == ChatTexts.Elapsed(TimeSpan.FromSeconds(42)), "queued chip or clock not shown");
            });
            foreach (double width in new[] { PaneWidth, NarrowWidth })
            {
                yield return CreatedScene(Id("24-da-tao", width), width);
            }

            yield return PaneScene("25-nhan-chon", "Nhãn Đang chọn 3 tường", PaneWidth, true, false, chat =>
            {
                chat.WaitAccount();
                SelectWalls(chat);
                Require(chat.ViewModel.ShowSelectionChip, "selection chip not shown");
            });
            yield return PaneScene("26-tro-giup", "Bảng Trợ giúp giữa cuộc trò chuyện", PaneWidth, true, false, chat =>
            {
                chat.WaitAccount();
                Answer(chat, SampleText.AskGrid, SampleText.AnswerGrid);
                chat.ViewModel.Help.IsOpen = true;
            });
            yield return PaneScene("27-cuoc-tro-chuyen", "Các cuộc trò chuyện của file này", PaneWidth, true, true, chat =>
            {
                chat.WaitAccount();
                Answer(chat, SampleText.AskGrid, SampleText.AnswerGrid);
                chat.ViewModel.NewConversation();
                Answer(chat, SampleText.AskWalls, "Đã vẽ 4 tường.");
                chat.ViewModel.History!.Conversations.IsOpen = true;
                Require(chat.ViewModel.History!.Conversations.Rows.Count == 2, "conversations not listed");
            });
            yield return PaneScene("28-mau-cau", "Mẫu câu giữa cuộc trò chuyện: câu có chỗ trống, hộp điền, Câu của tôi", PaneWidth, true, true, chat =>
            {
                chat.ViewModel.AttachSavedPrompts(new MemorySavedPrompts());
                chat.WaitAccount();
                Answer(chat, SampleText.AskGrid, SampleText.AnswerGrid);
                chat.ViewModel.IsPromptLibraryOpen = true;
                chat.ViewModel.PromptTemplates[0].OpenCommand.Execute(null);
                Require(chat.ViewModel.HasTemplateForm, "template form not shown");
            });
            yield return PaneScene("29-viec-da-lam", "Việc đã làm (mở), một bước lỗi", PaneWidth, true, false, chat =>
            {
                chat.WaitAccount();
                chat.Backend.Enqueue((sink, token) =>
                {
                    Steps(sink);
                    sink.AppendText("Đã vẽ tường, chưa tạo được sàn.");
                    sink.ReportCompleted(AgentTexts.Completed(TimeSpan.FromSeconds(8.4), null));
                    return Task.CompletedTask;
                });
                chat.SendAndWait(SampleText.AskWalls);
                ChatMessageViewModel answer = chat.ViewModel.Messages.Last(m => m.IsAssistant);
                answer.IsStepsOpen = true;
                Require(answer.HasSteps, "steps not shown");
            });
            yield return PaneScene("30-tiep-tuc", "Hết hạn mức: thẻ Tiếp tục việc dở", PaneWidth, true, false, chat =>
            {
                chat.WaitAccount();
                chat.Backend.Enqueue((sink, token) => throw new ChatBackendException(AgentTexts.UsageLimit(Clock.AddHours(3)), ChatFailureKind.UsageLimit));
                chat.SendAndWait(SampleText.AskWalls);
                Require(chat.ViewModel.HasContinueCard, "continue card not shown");
            });

            // ---- ý mới của đợt UX 3 ----
            foreach (double width in new[] { PaneWidth, NarrowWidth })
            {
                yield return PaneScene(Id("31-bang", width), "Bảng thật trong câu trả lời, nút Chép mờ, Chép mã", width, true, false, chat =>
                {
                    chat.WaitAccount();
                    Answer(chat, "Liệt kê các tầng kèm cao độ", "Các tầng của dự án:\n\n| Tầng | Cao độ (mm) | Ghi chú |\n| --- | --- | --- |\n| Level 1 | 0 | tầng trệt |\n"
                        + "| Level 2 | 3600 | |\n| Mái | 7200 | |\n\n```\nlist_levels\n```");
                });
                yield return PaneScene(Id("32-bang-bi-cat", width), "Bảng quá 30 hàng, 8 cột: cắt bớt, dòng nhắc Chép", width, true, false, chat =>
                {
                    chat.WaitAccount();
                    Answer(chat, "Liệt kê tường", LargeTable(35, 10));
                });
                yield return ScrolledScene(Id("33-co-tin-moi", width), width);
                yield return PaneScene(Id("34-bat-dau-nhanh", width), "Cuộc trò chuyện trống: khối Bắt đầu nhanh, thanh nút một dòng", width, true, true, chat =>
                {
                    chat.ViewModel.AttachSavedPrompts(new MemorySavedPrompts());
                    chat.WaitAccount();
                    Require(chat.ViewModel.ShowQuickStart, "quick start not shown");
                });
                yield return PaneScene(Id("35-goi-y-mot-dong", width), "Đã chat: một dòng gợi ý và +N", width, true, true, chat =>
                {
                    chat.WaitAccount();
                    Answer(chat, SampleText.AskGrid, "Đã vẽ lưới trục.");
                    Require(chat.ViewModel.ShowSuggestionLine, "suggestion line not shown");
                });
                yield return PaneScene(Id("36-gio-tren-tin", width), "Giờ trên từng tin: hôm qua kèm ngày, hôm nay chỉ giờ", width, true, false, chat =>
                {
                    chat.WaitAccount();
                    chat.ViewModel.MessageClock = () => Clock.AddDays(-1);
                    Answer(chat, SampleText.AskGrid, "Đã vẽ lưới trục.");
                    chat.ViewModel.MessageClock = () => Clock;
                    Answer(chat, SampleText.AskLevel, "Đã thêm Tầng 2.");
                    Require(chat.ViewModel.Messages.First(m => m.IsUser).TimeText.Contains("/"), "date of yesterday not shown");
                });
                yield return FoldScene(Id("37-tin-dai-gap", width), width, false);
                yield return FoldScene(Id("38-tin-dai-mo", width), width, true);
                yield return PaneScene(Id("39-nhieu-the", width), "Nhiều thẻ mở cùng lúc: Bắt đầu, Trợ giúp, Việc đã làm, tin chờ, nhãn chọn", width, false, false, chat =>
                {
                    chat.ViewModel.AttachGettingStarted(new MemoryGettingStartedStore());
                    chat.ViewModel.EnsureAccountChecked();
                    chat.WaitAccount();
                    SelectWalls(chat);
                    StartRunning(chat, SampleText.AskWalls, async (sink, token) =>
                    {
                        Steps(sink);
                        await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    });
                    chat.ViewModel.InputText = SampleText.AskLevel;
                    chat.ViewModel.QueueCommand.Execute(null);
                    chat.ViewModel.Help.IsOpen = true;
                    Require(chat.ViewModel.ShowStartCard && chat.ViewModel.HasQueuedMessage, "cards not shown");
                });
            }

            yield return MoreMenuScene("40-them-menu");
            yield return LevelListScene("41-o-chon-tang-xo");
            yield return PaneScene("42-tro-giup-khung-thap", "Trợ giúp trong khung thấp: một thanh cuộn của vùng thẻ, thấy từ đầu", PaneWidth, true, false, chat =>
            {
                chat.Page.Height = ScrollPaneHeight;
                chat.WaitAccount();
                Answer(chat, SampleText.AskGrid, SampleText.AnswerGrid);
                chat.ViewModel.Help.IsOpen = true;
            });
        }

        /// <summary>Danh sách xổ của ô chọn tầng là Popup: mở ra rồi vẽ riêng nội dung của nó.</summary>
        private static Scene LevelListScene(string id) =>
            new Scene(id, "Danh sách xổ của ô chọn tầng", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true))
                {
                    FrameworkElement? list = null;
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.ViewModel.IsPromptLibraryOpen = true;
                        chat.ViewModel.PromptTemplates[0].OpenCommand.Execute(null);
                        Require(Renderer.PumpUntil(() => FindAll<ComboBox>(chat.Page).Any(c => c.IsVisible), StepTimeout), "level box not shown");
                        ComboBox box = FindAll<ComboBox>(chat.Page).First(c => c.IsVisible);
                        box.IsDropDownOpen = true;
                        Renderer.Settle();
                        list = (FrameworkElement)((Popup)box.Template.FindName("PART_Popup", box)).Child;
                        Require(Renderer.PumpUntil(() => box.IsDropDownOpen && list.ActualHeight > 0, StepTimeout), "level list not shown");
                    }, () => list!);
                }
            });

        private static string Id(string id, double width) => width < PaneWidth ? id + "-240" : id;

        /// <summary>Một cảnh khung chat: <paramref name="prepare"/> đưa khung chat tới trạng thái cần chụp.</summary>
        private static Scene PaneScene(string id, string caption, double width, bool loggedIn, bool withRound3, Action<ChatSetup> prepare) =>
            new Scene(id, caption + (width < PaneWidth ? " (240 px)" : string.Empty), (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn, withSkills: false, withRound3: withRound3))
                {
                    return Renderer.RenderPage(chat.Page, width, PaneMinHeight, PaneMaxHeight, scale, file, () => prepare(chat));
                }
            });

        private static void Answer(ChatSetup chat, string ask, string answer)
        {
            chat.Backend.Enqueue((sink, token) =>
            {
                sink.AppendText(answer);
                sink.ReportCompleted(AgentTexts.Completed(TimeSpan.FromSeconds(8.4), null));
                return Task.CompletedTask;
            });
            chat.SendAndWait(ask);
        }

        /// <summary>Gửi một tin vào lượt không tự xong, đồng hồ đứng ở 0:42.</summary>
        private static void StartRunning(ChatSetup chat, string ask, Func<IChatTurnSink, CancellationToken, Task> turn)
        {
            chat.Backend.Enqueue(turn);
            chat.ViewModel.InputText = ask;
            chat.ViewModel.Send();
            Require(Renderer.PumpUntil(() => chat.ViewModel.IsRunning, StepTimeout), "turn did not start");
            chat.ViewModel.ElapsedClock = () => Clock.AddSeconds(42);
            chat.ViewModel.RefreshElapsed();
        }

        private static void Steps(IChatTurnSink sink)
        {
            var steps = (IToolStepSink)sink;
            steps.ReportToolStarted("1", SampleText.ToolName(ToolNames.CreateWalls));
            steps.ReportToolFinished("1", false);
            steps.ReportToolStarted("2", SampleText.ToolName(ToolNames.CreateFloor));
            steps.ReportToolFinished("2", true);
            steps.ReportToolStarted("3", SampleText.ToolName(ToolNames.PlaceDoorWindow));
        }

        private static void SelectWalls(ChatSetup chat)
        {
            var selection = new SelectionTracker();
            chat.ViewModel.AttachSelection(selection);
            selection.Set(new SelectionSnapshot(3, new[] { new KeyValuePair<string, int>(CategoryNames.Wall, 3) }, new long[] { 1, 2, 3 }));
            Renderer.Settle();
        }

        private static string LargeTable(int rows, int columns)
        {
            string Row(Func<int, string> cell) => "| " + string.Join(" | ", Enumerable.Range(1, columns).Select(cell)) + " |\n";
            return Row(c => "Cột " + c) + Row(c => "---") + string.Concat(Enumerable.Range(1, rows).Select(r => Row(c => r + "." + c)));
        }

        private static Scene CreatedScene(string id, double width) =>
            PaneScene(id, "Thẻ Đã tạo dưới câu trả lời", width, true, false, chat =>
            {
                var dispatcher = new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher);
                chat.ViewModel.AttachApproval(new ApprovalCardViewModel(dispatcher));
                var undo = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), new SampleUndoEnvironment(), dispatcher);
                chat.ViewModel.AttachUndo(undo);
                undo.FeatureEnabled = true;
                chat.ViewModel.AttachCreatedElements(new SampleCreatedElements());
                chat.WaitAccount();
                var gate = new TaskCompletionSource<bool>();
                chat.Backend.Enqueue(async (sink, token) =>
                {
                    sink.AppendText("Đã dựng xong tầng trệt.");
                    await gate.Task.ConfigureAwait(false);
                });
                chat.ViewModel.InputText = SampleText.AskWalls;
                chat.ViewModel.Send();
                Require(Renderer.PumpUntil(() => chat.ViewModel.IsRunning, StepTimeout), "turn did not start");
                undo.OnDocumentChanged("doc:1", ModelChangeKind.Committed, new[] { ToolNames.TransactionName(ToolNames.CreateWalls) }, new long[] { 1, 2, 3 });
                gate.SetResult(true);
                Require(Renderer.PumpUntil(() => !chat.ViewModel.IsRunning && chat.ViewModel.Created!.IsOpen, StepTimeout), "created card not shown");
            });

        private static Scene ScrolledScene(string id, double width) =>
            PaneScene(id, "Đã cuộn lên đọc mà có chữ mới: nút Có tin mới", width, true, false, chat =>
            {
                chat.Page.Height = ScrollPaneHeight; // khung thấp để danh sách tin cuộn được
                chat.WaitAccount();
                Answer(chat, SampleText.AskGrid, SampleText.AnswerGrid);
                Answer(chat, SampleText.AskWalls, SampleText.AnswerGrid);
                IChatTurnSink? running = null;
                StartRunning(chat, SampleText.AskLevel, async (sink, token) =>
                {
                    running = sink;
                    sink.AppendText(SampleText.AnswerLevelPartial);
                    await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                });
                Require(Renderer.PumpUntil(() => running != null, StepTimeout), "turn has no sink");
                var scroller = (ScrollViewer)chat.Page.FindName("MessageScroller");
                scroller.ScrollToTop();
                Renderer.Settle();
                running!.AppendText(" và mặt bằng trần.");
                var button = (Button)chat.Page.FindName("NewMessagesButton");
                Require(Renderer.PumpUntil(() => button.Visibility == Visibility.Visible, StepTimeout), "new messages button not shown");
            });

        private static Scene FoldScene(string id, double width, bool expanded) =>
            PaneScene(id, expanded ? "Tin dài của khách đã bấm Xem thêm" : "Tin dài của khách gập ở 12 dòng, có Xem thêm", width, true, false, chat =>
            {
                chat.WaitAccount();
                string text = "Đặt cột theo danh sách sau, hỏi lại nếu trùng trục:\n"
                    + string.Join("\n", Enumerable.Range(1, 20).Select(i => "C" + i + ": x = " + (i * 600) + " mm, y = 0"));
                Answer(chat, text, "Đã đọc 20 vị trí cột.");
                ChatMessageViewModel message = chat.ViewModel.Messages.First(m => m.IsUser);
                Require(Renderer.PumpUntil(() => FindAll<FoldingBody>(chat.Page).Count(f => f.IsOverflowing) == 1, StepTimeout), "long message not folded");
                message.IsExpanded = expanded;
            });

        /// <summary>Bảng của nút "Thêm ▾" là Popup (cửa sổ riêng): vẽ nội dung của nó trong một cửa sổ.</summary>
        private static Scene MoreMenuScene(string id) =>
            new Scene(id, "Bảng của nút Thêm ▾: Skill vẽ, Lịch sử, Mẫu câu", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true))
                {
                    var popup = (Popup)chat.Page.FindName("MorePopup");
                    UIElement content = popup.Child;
                    popup.Child = null;
                    var window = new Window
                    {
                        Content = content,
                        DataContext = chat.ViewModel,
                        SizeToContent = SizeToContent.WidthAndHeight,
                        WindowStyle = WindowStyle.None,
                        ResizeMode = ResizeMode.NoResize,
                    };
                    window.SetResourceReference(Control.ForegroundProperty, "CR.Text");
                    window.SetResourceReference(Control.BackgroundProperty, "CR.PanelBackground");
                    window.SetResourceReference(Control.FontFamilyProperty, "CR.UiFont");
                    window.SetResourceReference(Control.FontSizeProperty, "CR.BodyFontSize");
                    using (ThemeResources.Attach(window, new ThemeState(theme)))
                    {
                        return Renderer.RenderWindow(window, scale, file);
                    }
                }
            });

        private static IEnumerable<T> FindAll<T>(DependencyObject root)
            where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is T found)
                {
                    yield return found;
                }

                foreach (T inner in FindAll<T>(child))
                {
                    yield return inner;
                }
            }
        }

        private sealed class MemoryGettingStartedStore : IGettingStartedStore
        {
            private GettingStartedState _state = GettingStartedState.Unknown;

            public GettingStartedState Load() => _state;

            public void Save(GettingStartedState state) => _state = state;
        }

        private sealed class MemorySavedPrompts : ISavedPromptsStore
        {
            private IReadOnlyList<string> _prompts = new[] { "Vẽ tường bao 220 mm theo lưới trục ở Level 1", "Thống kê cửa theo tầng" };

            public IReadOnlyList<string> Load() => _prompts;

            public void Save(IReadOnlyList<string> prompts) => _prompts = prompts.ToList();
        }

        private sealed class SampleCreatedElements : ICreatedElementsHost
        {
            public Task<CreatedSummary?> DescribeAsync(string documentKey, IReadOnlyList<long> ids) =>
                Task.FromResult<CreatedSummary?>(new CreatedSummary(
                    new[]
                    {
                        new KeyValuePair<string, int>(CategoryNames.Wall, 12),
                        new KeyValuePair<string, int>("cửa đi", 3),
                        new KeyValuePair<string, int>("sàn", 1),
                    },
                    ids));

            public Task<ElementViewResult> ShowAsync(string documentKey, IReadOnlyList<long> ids, bool zoom) => Task.FromResult(ElementViewResult.Failure());
        }
    }
}
