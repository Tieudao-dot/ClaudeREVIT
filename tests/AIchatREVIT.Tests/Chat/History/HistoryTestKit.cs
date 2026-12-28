using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Bên trả lời giả cho test lịch sử (đợt N7), làm như Claude Code ở chỗ "nhớ": mỗi lượt dùng mã phiên đang nhớ (như
    /// <c>--resume</c>), chưa có thì mở phiên mới <c>phien-N</c>; trả lời "Đã nghe: &lt;câu&gt;". Ghi lại mã phiên từng lượt đã dùng.
    /// </summary>
    internal sealed class FakeSessionBackend : IChatBackend, IChatSessionMemory
    {
        private readonly object _gate = new object();
        private string? _session;
        private int _sessions;

        public FakeSessionBackend(string resumeCode = "ma-noi-lai-1")
        {
            ResumeCode = resumeCode;
        }

        public string ModeDescription { get; set; } = "Chế độ thử lịch sử";

        public string ResumeCode { get; set; }

        /// <summary>Mã phiên từng lượt đã chạy với (null: phiên mới).</summary>
        public List<string?> ResumedWith { get; } = new List<string?>();

        /// <summary>Đặt thì lượt chờ tới khi được thả (test đổi file khi đang trả lời).</summary>
        public TaskCompletionSource<bool>? Gate { get; set; }

        public string? CurrentSessionId
        {
            get
            {
                lock (_gate)
                {
                    return _session;
                }
            }
        }

        public void Restore(string? sessionId)
        {
            lock (_gate)
            {
                _session = sessionId;
            }
        }

        public void ResetConversation() => Restore(null);

        public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            string? resume;
            lock (_gate)
            {
                resume = _session;
                ResumedWith.Add(resume);
                if (_session == null)
                {
                    _sessions++;
                    _session = "phien-" + _sessions.ToString(CultureInfo.InvariantCulture);
                }
            }

            if (Gate != null)
            {
                await Gate.Task.ConfigureAwait(false);
            }

            sink.AppendText("Đã nghe: " + request.Text);
        }
    }

    /// <summary>Dispatcher xếp hàng như luồng giao diện thật: việc gửi vào chỉ chạy khi test gọi <see cref="Pump"/>.</summary>
    internal sealed class QueuedUiDispatcher : IUiDispatcher
    {
        private readonly Queue<Action> _queue = new Queue<Action>();

        public void Post(Action action)
        {
            lock (_queue)
            {
                _queue.Enqueue(action);
            }
        }

        public int Pump()
        {
            int ran = 0;
            while (true)
            {
                Action? next;
                lock (_queue)
                {
                    next = _queue.Count > 0 ? _queue.Dequeue() : null;
                }

                if (next == null)
                {
                    return ran;
                }

                next();
                ran++;
            }
        }
    }

    /// <summary>Hộp hỏi giả: trả lời theo <see cref="Answer"/>, ghi lại câu hỏi.</summary>
    internal sealed class HistoryPrompts : IChatPrompts
    {
        public bool Answer { get; set; } = true;

        public List<string> Asked { get; } = new List<string>();

        public bool Confirm(string title, string message, string confirmText, string cancelText)
        {
            Asked.Add(title);
            return Answer;
        }
    }

    /// <summary>Một khung chat có lịch sử trên một thư mục dữ liệu (đóng / mở lại Revit = dựng bộ mới trên cùng thư mục).</summary>
    internal sealed class HistoryChat
    {
        public HistoryChat(string dataDirectory, FakeSessionBackend? backend = null, IUiDispatcher? dispatcher = null, Func<DateTimeOffset>? clock = null,
            IChatHistorySettings? settings = null)
        {
            Backend = backend ?? new FakeSessionBackend();
            Prompts = new HistoryPrompts();
            Store = new ChatHistoryStore(dataDirectory, clock);
            Chat = new ChatViewModel(Backend, dispatcher ?? new InlineUiDispatcher(), null, Prompts);
            History = new ChatHistoryController(Store, settings ?? new ChatHistorySettingsFile(dataDirectory), Backend);
            Chat.AttachHistory(History);
        }

        public FakeSessionBackend Backend { get; }

        public HistoryPrompts Prompts { get; }

        public ChatHistoryStore Store { get; }

        public ChatViewModel Chat { get; }

        public ChatHistoryController History { get; }

        public async Task SayAsync(string text)
        {
            Chat.InputText = text;
            Assert.True(Chat.CanSend, "Không gửi được: " + Chat.StatusText);
            Chat.Send();
            Task turn = Chat.CurrentTurn;
            Assert.Same(turn, await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(20))));
            await turn;
            Assert.False(Chat.IsRunning);
        }

        /// <summary>Chữ các tin đang hiện, bỏ lời chào.</summary>
        public List<string> Shown => Chat.Messages.Skip(1).Select(m => m.Role.ToString().Substring(0, 1) + ":" + m.Text).ToList();

        public List<string> Saved(ProjectIdentity identity)
        {
            HistoryLoadResult result = Store.Load(identity.HistoryCode!, identity.CreationGuid);
            Assert.Equal(HistoryLoadStatus.Loaded, result.Status);
            return result.Record!.Messages.Select(m => m.Role.ToString().Substring(0, 1) + ":" + m.Text).ToList();
        }

        public ChatHistoryRecord Record(ProjectIdentity identity)
        {
            HistoryLoadResult result = Store.Load(identity.HistoryCode!, identity.CreationGuid);
            Assert.Equal(HistoryLoadStatus.Loaded, result.Status);
            return result.Record!;
        }
    }

    internal static class Docs
    {
        public static ProjectIdentity File(string runtimeKey, string path, string? creation = "6f1c2a3b-0000-4000-8000-00000000000a") =>
            ProjectIdentity.From(new DocumentFacts { RuntimeKey = runtimeKey, PathName = path, CreationGuid = creation, Title = "t" });

        public static ProjectIdentity Unsaved(string runtimeKey, string title = "Project1") =>
            ProjectIdentity.From(new DocumentFacts { RuntimeKey = runtimeKey, Title = title, CreationGuid = "6f1c2a3b-0000-4000-8000-0000000000ff" });
    }
}
