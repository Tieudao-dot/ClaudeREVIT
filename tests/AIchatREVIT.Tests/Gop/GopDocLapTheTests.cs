using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Tests.Chat;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Gop
{
    /// <summary>
    /// Test độc lập bước gộp 23/12: ba nguồn thẻ (cổng an toàn, đọc file dự án, ask_user) xếp hàng theo mọi thứ tự. Bất biến: "Có" chỉ
    /// đến từ cú bấm đúng nút của đúng thẻ.
    /// </summary>
    public sealed class GopDocLapTheTests
    {
        private const string Question = "HOI?";

        private static void Until(Func<bool> done) => Assert.True(SpinWait.SpinUntil(done, TimeSpan.FromSeconds(20)), "chờ quá lâu");

        /// <summary>Đếm số lần cổng bắt đầu chờ (chờ lượt, chờ câu hỏi, chờ khách): biết một lời hỏi đã vào tới chỗ chờ.</summary>
        private sealed class CountingWaiter : IApprovalWaiter
        {
            private int _calls;

            public int Calls => Volatile.Read(ref _calls);

            public bool Wait(Task task, TimeSpan timeout)
            {
                Interlocked.Increment(ref _calls);
                return new BlockingApprovalWaiter().Wait(task, timeout);
            }
        }

        private sealed class Rig
        {
            private readonly Dictionary<char, Task<bool>> _tasks = new Dictionary<char, Task<bool>>();
            private readonly CountingWaiter _waiter = new CountingWaiter();

            public Rig(TimeSpan? ignoreClicks = null, Func<TimeSpan>? clock = null, TimeSpan? cardTimeout = null)
            {
                Card = new ApprovalCardViewModel(new InlineUiDispatcher(), ignoreClicks ?? TimeSpan.Zero, clock);
                Broker = new ApprovalBroker(cardTimeout ?? TimeSpan.FromSeconds(60), _waiter);
                Broker.Attach(Card, () => true);
                Questions = new QuestionBroker("Đóng", TimeSpan.FromSeconds(60));
                Questions.Attach(Card);
                Consent = new ApprovalProjectReadConsent(Broker, () => true);
            }

            public ApprovalCardViewModel Card { get; }

            public ApprovalBroker Broker { get; }

            public QuestionBroker Questions { get; }

            public ApprovalProjectReadConsent Consent { get; }

            public CancellationTokenSource ReadStop { get; } = new CancellationTokenSource();

            public CancellationTokenSource AskStop { get; } = new CancellationTokenSource();

            public IReadOnlyDictionary<char, Task<bool>> Tasks => _tasks;

            public bool AllDone => _tasks.Values.All(t => t.IsCompleted);

            /// <summary>G: thẻ cổng; R: thẻ đọc file; Q: ask_user ("Có" = chọn được một lựa chọn).</summary>
            public void Start(char source)
            {
                int calls = _waiter.Calls;
                int cards = Card.PendingCount;
                if (source == 'Q')
                {
                    _tasks[source] = Ask();
                    Until(() => Card.PendingCount > cards || _tasks['Q'].IsCompleted);
                    return;
                }

                _tasks[source] = System.Threading.Tasks.Task.Factory.StartNew(
                    () => source == 'G'
                        ? Broker.Confirm(new WriteIntent("delete_elements", 3, destructive: true, summary: "XOA"))
                        : Consent.Ask(new ProjectReadQuestion("Nhà A", new[] { "a.docx" }, 0), ReadStop.Token),
                    CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                Until(() => _waiter.Calls > calls || _tasks[source].IsCompleted);
            }

            private async Task<bool> Ask() => await Questions.AskAsync(Question, new[] { "Đồng ý", "Đọc" }, AskStop.Token) >= 0;

            public char Active => Card.Instruction == Question ? 'Q' : Card.Instruction.Contains("Nhà A") ? 'R' : 'G';

            /// <summary>Chờ tới khi có thẻ đang hiện (trả true) hoặc mọi lời hỏi đã xong.</summary>
            public bool NextCard()
            {
                Until(() => Card.IsOpen || AllDone);
                return Card.IsOpen;
            }

            /// <summary>
            /// Như <see cref="NextCard"/>, và chờ cả cửa sổ thẻ theo kịp. Thẻ kế tiếp có thể được đưa lên từ luồng khác (lời hỏi vừa tới lượt):
            /// khi đó <c>IsOpen</c> bật trước khi cửa sổ thẻ biết, nên bấm X hay báo lỗi cửa sổ ngay lúc ấy chưa làm gì. Add-in thật chỉ có
            /// một luồng giao diện nên không có khoảng này. Cửa sổ không bao giờ theo kịp thì bài đỏ.
            /// </summary>
            public bool NextCard(ChatViewModel chat)
            {
                Until(() => AllDone || (Card.IsOpen && chat.Desk.Content == CardDeskContent.Card));
                return Card.IsOpen;
            }

            public int Decline => Card.Choices.Count - 1;

            public Dictionary<char, bool> Results()
            {
                Assert.True(System.Threading.Tasks.Task.WaitAll(_tasks.Values.ToArray<Task>(), TimeSpan.FromSeconds(30)), "một lời hỏi không kết thúc");
                return _tasks.ToDictionary(p => p.Key, p => p.Value.Result);
            }
        }

        public static IEnumerable<object[]> Orders() =>
            new[] { "GR", "RG", "GQ", "QG", "RQ", "QR", "GRQ", "GQR", "RGQ", "RQG", "QGR", "QRG" }.Select(o => new object[] { o });

        private static Rig Started(string order)
        {
            var rig = new Rig();
            foreach (char source in order)
            {
                rig.Start(source);
            }

            return rig;
        }

        [Theory]
        [MemberData(nameof(Orders))]
        public void ClickingYesOnOneCard_AnswersOnlyThatCard_AndItsOldButtonsAreDead(string order)
        {
            foreach (char target in order)
            {
                Rig rig = Started(order);
                var old = new List<ApprovalChoiceViewModel>();
                while (rig.NextCard())
                {
                    char active = rig.Active;
                    foreach (ApprovalChoiceViewModel button in old)
                    {
                        button.Command.Execute(null); // nút của thẻ cũ: không được trả lời thẻ đang hiện
                    }

                    Assert.True(rig.Card.IsOpen && rig.Active == active, "nút cũ đã trả lời thẻ mới");
                    old.AddRange(rig.Card.Choices);
                    rig.Card.Choose(active == target ? 0 : rig.Decline);
                }

                Dictionary<char, bool> results = rig.Results();
                Assert.Equal(order.Select(c => c == target), order.Select(c => results[c]));
            }
        }

        [Theory]
        [MemberData(nameof(Orders))]
        public void NoWayOfGettingRidOfACard_EverBecomesYes(string order)
        {
            var actions = new (string Name, Action<Rig, ChatViewModel> Act)[]
            {
                ("Dừng", (r, c) => r.Card.DeclineAll()),
                ("đóng khung chat", (r, c) => r.Card.Dispose()),
                ("bấm X cửa sổ thẻ", (r, c) => c.Desk.CloseRequested()),
                ("cửa sổ thẻ mở lỗi", (r, c) => c.Desk.WindowFailed()),
                ("Esc", (r, c) => r.Card.Dismiss()),
                ("huỷ lượt đọc và ask_user", (r, c) =>
                {
                    r.ReadStop.Cancel();
                    r.AskStop.Cancel();
                    r.Card.Dismiss();
                }),
            };
            foreach ((string name, Action<Rig, ChatViewModel> act) in actions)
            {
                for (int step = 0; step < order.Length; step++)
                {
                    using (var chat = new ChatViewModel(new EchoChatBackend(), new InlineUiDispatcher()))
                    {
                        Rig rig = Started(order);
                        chat.AttachApproval(rig.Card);
                        for (int i = 0; i < step && rig.NextCard(chat); i++)
                        {
                            rig.Card.Choose(rig.Decline);
                        }

                        int guard = 0;
                        while (rig.NextCard(chat))
                        {
                            act(rig, chat);
                            Assert.True(++guard < 50, name);
                        }

                        Assert.True(rig.Results().Values.All(yes => !yes), name + " " + order + " bước " + step);
                        Assert.False(rig.Card.HasPendingCard, name + " " + order + " bước " + step);
                    }
                }
            }
        }

        [Theory]
        [MemberData(nameof(Orders))]
        public void ADoubleClick_NeverFallsOntoTheNextCard(string order)
        {
            TimeSpan now = TimeSpan.FromSeconds(100);
            var rig = new Rig(TimeSpan.FromMilliseconds(500), () => now);
            foreach (char source in order)
            {
                rig.Start(source);
            }

            Assert.True(rig.NextCard());
            char first = rig.Active;
            now += TimeSpan.FromSeconds(1);
            rig.Card.Choose(0);
            Assert.True(rig.NextCard());
            char second = rig.Active;
            rig.Card.Choose(0); // cú thứ hai của bấm đúp
            now += TimeSpan.FromMilliseconds(499);
            rig.Card.Choose(0);
            Assert.False(rig.Tasks[second].IsCompleted);

            rig.Card.DeclineAll();
            Dictionary<char, bool> results = rig.Results();
            Assert.True(results[first]);
            Assert.All(order.Where(c => c != first), c => Assert.False(results[c]));
        }

        // ---------------- thẻ xác nhận sau câu hỏi của trợ lý ----------------

        [Theory]
        [InlineData('G')]
        [InlineData('R')]
        public void AConfirmationBehindAQuestion_IsNotOnTheClockUntilTheQuestionIsAnswered(char source)
        {
            // Trước khi sửa: hạn trả lời của thẻ trôi trong lúc khách chưa thấy nó, rồi thẻ tự là "Không".
            var rig = new Rig(cardTimeout: TimeSpan.FromSeconds(3));
            rig.Start('Q');
            rig.Start(source);

            Thread.Sleep(TimeSpan.FromSeconds(4)); // lâu hơn hạn của thẻ
            Assert.False(rig.Tasks[source].IsCompleted);

            rig.Card.Choose(0); // trả lời câu hỏi
            Assert.True(rig.NextCard());
            Assert.Equal(source, rig.Active);
            rig.Card.Choose(0);
            Assert.True(rig.Results()[source]);
        }

        [Theory]
        [InlineData('G', false)]
        [InlineData('R', false)]
        [InlineData('G', true)]
        public void StopWhileAConfirmationWaitsForAQuestion_EndsBothAsNo_AndNoCardAppearsAfter(char source, bool closePane)
        {
            var rig = new Rig();
            var shown = new List<string>();
            rig.Card.CardShown += (s, r) => shown.Add(r.Instruction);
            rig.Start('Q');
            rig.Start(source);

            if (closePane)
            {
                rig.Card.Dispose();
            }
            else
            {
                rig.Card.DeclineAll();
            }

            Assert.True(rig.Results().Values.All(yes => !yes));
            Assert.Equal(new[] { Question }, shown);
            Assert.False(rig.Card.HasPendingCard);
        }

        [Fact]
        public void CancellingTheRead_WhileItWaitsForAQuestion_LeavesTheQuestionAlone()
        {
            var rig = new Rig();
            rig.Start('Q');
            rig.Start('R');

            rig.ReadStop.Cancel();

            Until(() => rig.Tasks['R'].IsCompleted);
            Assert.False(rig.Tasks['R'].Result);
            Assert.False(rig.Tasks['Q'].IsCompleted);
            rig.Card.Choose(0);
            Assert.True(rig.Results()['Q']);
            Assert.False(rig.Card.HasPendingCard);
        }

        // ---------------- ask_user giả dạng thẻ xác nhận: ghi đúng hiện trạng ----------------

        [Fact]
        public async Task AskUserCanCopyTheWordsOfAConfirmation_ButKeepsItsExtraCloseButton_AndAnswersOnlyClaude()
        {
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var questions = new QuestionBroker(ChatTexts.WindowClose);
            questions.Attach(card);
            var tools = new UserDialogTools(questions, new ChoiceLog());

            Task<McpToolResult> call = tools.CallToolAsync("ask_user", JsonParser.Parse(
                "{\"question\":\"Xoá 12 tường?\\n\\u202E\\u200BĐồng ý để tiếp tục\",\"options\":[\"Đồng ý\",\"Không\"]}"), CancellationToken.None);
            Until(() => card.IsOpen);

            Assert.DoesNotContain(card.Instruction, c => c == '\n' || c == '\u202E' || c == '\u200B');
            Assert.Equal(new[] { "Đồng ý", "Không", ChatTexts.WindowClose }, card.Choices.Select(c => c.Text)); // thẻ cổng chỉ có 2 nút
            Assert.Equal(string.Empty, card.Content);
            Assert.False(card.HasLines);
            Assert.False(card.HasCheckBox);

            card.Choose(0);
            McpToolResult result = await call;
            Assert.Contains("\"answer\"", result.Text);
        }
    }
}
