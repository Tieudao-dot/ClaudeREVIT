using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.History
{
    /// <summary>Phần của khung chat mà lịch sử cần (khung chat cài trong <c>ChatViewModel.LichSu.cs</c>). Gọi trên luồng giao diện.</summary>
    internal interface IHistoryChatSurface
    {
        ObservableCollection<ChatMessageViewModel> Messages { get; }

        bool IsRunning { get; }

        /// <summary>Giờ cho tin mới của khung chat (đợt UX 3, ý 11).</summary>
        DateTimeOffset MessageNow { get; }

        /// <summary>Khung chat đã đóng: <see cref="ShowConversation"/> không còn tác dụng.</summary>
        bool IsClosed { get; }

        /// <summary><see cref="IsRunning"/> vừa đổi.</summary>
        event EventHandler? RunningChanged;

        /// <summary>Lời chào đầu khung chat (không lưu vào lịch sử).</summary>
        string WelcomeText { get; }

        /// <summary>Thay các tin đang hiện: lời chào rồi đúng các tin này; dòng trạng thái về "Sẵn sàng".</summary>
        void ShowConversation(IReadOnlyList<ChatMessageViewModel> messages);

        /// <summary>Như bấm "Cuộc trò chuyện mới".</summary>
        void NewConversation();

        bool Confirm(string title, string message, string confirmText, string cancelText);

        /// <summary>Chạy sau việc đang chạy trên luồng giao diện (sau khi khung chat làm xong phần kết thúc lượt).</summary>
        void Post(Action action);
    }

    /// <summary>
    /// Lịch sử trò chuyện theo từng file dự án (đợt N7). Khung chat theo file của view đang mở: mỗi file một cuộc trò chuyện riêng
    /// (tin hiện trong khung chat và mã phiên Claude Code), lưu ra <see cref="ChatHistoryStore"/> khi file đã lưu và công tắc
    /// "Lưu lịch sử" bật. Là DataContext của thanh "Lịch sử" (<c>HistoryBar.xaml</c>). Mọi hàm gọi trên luồng giao diện.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Đổi file (sự kiện <c>ViewActivated</c> của Revit) khi Claude đang trả lời: chờ lượt xong rồi mới đổi.</item>
    /// <item>Mở lại một file có lịch sử: tin cũ hiện lại; lượt sau chạy <c>--resume &lt;mã phiên&gt;</c> nếu mã "nối lại được"
    /// còn giống (<see cref="IChatSessionMemory.ResumeCode"/>: bản add-in và quy tắc gửi Claude không đổi) và phiên chưa quá
    /// <see cref="HistoryLimits.HistoryKeepDays"/> ngày; không thì Claude bắt đầu phiên mới và khung chat báo một dòng.</item>
    /// <item>"Cuộc trò chuyện mới" cất cuộc đang mở vào danh sách của file.</item>
    /// <item>Chỉ ghi hay xoá file lịch sử mà cuộc trò chuyện đã đọc được (<see cref="EnsureRead"/>, gọi từ một chỗ là
    /// <see cref="Save"/>). Chưa đọc được (file bận, lối tắt) thì đọc lại khi đổi file, sau mỗi lượt, trước khi lưu, lúc đóng; đọc
    /// được thì gộp. Ngoại lệ: khách bấm nút xoá lịch sử, hoặc file quá hạn giữ.</item>
    /// <item>Lưu: câu của người dùng, câu trả lời, tin hệ thống (tin hệ thống đã che email, khoá, mã đăng nhập bằng
    /// <see cref="SensitiveText.Redact"/>). Không lưu lời chào, tin của chính phần lịch sử, câu trả lời đang hiện dở.</item>
    /// </list>
    /// </remarks>
    public sealed partial class ChatHistoryController : ObservableObject
    {
        private readonly ChatHistoryStore? _store;
        private readonly IChatHistorySettings _settings;
        private readonly IChatSessionMemory? _memory;
        private readonly Dictionary<string, Conversation> _conversations = new Dictionary<string, Conversation>(StringComparer.Ordinal);
        private readonly HashSet<ChatMessageViewModel> _transient = new HashSet<ChatMessageViewModel>();
        private readonly RelayCommand _toggleEnabledCommand;
        private readonly RelayCommand _clearProjectCommand;
        private readonly RelayCommand _clearAllCommand;
        private IHistoryChatSurface? _surface;
        private Conversation _active;
        private ProjectIdentity? _pendingActivation;
        private bool _applying;
        private bool _savePending;
        private bool _afterTurnPending;
        private bool _saveFailedShown;

        /// <summary>Cuộc trò chuyện của file đã đóng mà chưa lưu được: giữ trong bộ nhớ, lưu lại ở các dịp sau.</summary>
        private readonly List<Conversation> _unsaved = new List<Conversation>();

        /// <summary>
        /// Mã vừa đọc hụt: không đọc lại cho tới khi các việc đang xếp hàng trên luồng giao diện chạy xong (không khựng Revit hai
        /// lần liền trong một thao tác).
        /// </summary>
        private readonly HashSet<string> _failedReads = new HashSet<string>(StringComparer.Ordinal);
        private bool _leaving;

        public ChatHistoryController(ChatHistoryStore? store, IChatHistorySettings settings, IChatSessionMemory? memory)
        {
            _store = store;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _memory = memory;
            _active = new Conversation(ProjectIdentity.None);
            _conversations[string.Empty] = _active;
            _toggleEnabledCommand = new RelayCommand(ToggleEnabled, () => _surface != null && _store != null);
            _clearProjectCommand = new RelayCommand(ClearProject, () => _surface != null && !_surface.IsRunning && !_active.Identity.IsNone);
            _clearAllCommand = new RelayCommand(ClearAll, () => _surface != null && !_surface.IsRunning && _store != null);
        }

        /// <summary>Công tắc "Lưu lịch sử trò chuyện".</summary>
        public bool IsEnabled => _store != null && _settings.Enabled;

        /// <summary>File dự án khung chat đang theo (null: chưa mở file nào).</summary>
        public ProjectIdentity? ActiveProject => _active.Identity.IsNone ? null : _active.Identity;

        /// <summary>Đang theo một file mà lịch sử trên đĩa đang bận / bị chặn, chưa đọc được.</summary>
        private bool IsActiveBlocked =>
            IsEnabled && _active.Identity.IsSaved && string.Equals(_active.BlockedCode, _active.Identity.HistoryCode, StringComparison.Ordinal);

        /// <summary>Dòng tình trạng ở đầu menu "Lịch sử" (trống khi lịch sử của file chưa đọc được: lúc đó không có gì được lưu).</summary>
        public string StateText
        {
            get
            {
                if (!IsEnabled)
                {
                    return ChatTexts.HistoryStateOff;
                }

                ProjectIdentity identity = _active.Identity;
                if (identity.IsNone)
                {
                    return ChatTexts.HistoryStateNone;
                }

                if (IsActiveBlocked)
                {
                    return string.Empty;
                }

                return identity.IsSaved ? ChatTexts.HistoryStateOn(identity.DisplayName) : ChatTexts.HistoryStateUnsaved(identity.DisplayName);
            }
        }

        public string ToggleEnabledText => IsEnabled ? ChatTexts.HistoryTurnOff : ChatTexts.HistoryTurnOn;

        public string ToggleEnabledToolTip => IsEnabled ? ChatTexts.HistoryTurnOffToolTip : ChatTexts.HistoryTurnOnToolTip;

        public RelayCommand ToggleEnabledCommand => _toggleEnabledCommand;

        public RelayCommand ClearProjectCommand => _clearProjectCommand;

        public RelayCommand ClearAllCommand => _clearAllCommand;

        /// <summary>Số cuộc trò chuyện đang giữ trong bộ nhớ (kể cả "chưa mở file nào"; để test).</summary>
        internal int ConversationCount => _conversations.Count;

        internal void Attach(IHistoryChatSurface surface)
        {
            if (_surface != null)
            {
                throw new InvalidOperationException("Lịch sử đã gắn vào khung chat.");
            }

            _surface = surface ?? throw new ArgumentNullException(nameof(surface));
            surface.Messages.CollectionChanged += OnMessagesChanged;
            surface.RunningChanged += OnRunningChanged;
            TryPrune();
            RefreshState();

            if (_pendingActivation != null)
            {
                ProjectIdentity pending = _pendingActivation;
                _pendingActivation = null;
                ActivateDocument(pending);
            }
        }

        /// <summary>
        /// View của một file dự án vừa được mở / chọn: khung chat chuyển sang cuộc trò chuyện của file đó (đọc từ đĩa lần đầu).
        /// Đang có lượt chạy thì chờ lượt xong.
        /// </summary>
        public void ActivateDocument(ProjectIdentity identity)
        {
            if (identity == null)
            {
                throw new ArgumentNullException(nameof(identity));
            }

            IHistoryChatSurface? surface = _surface;
            if (surface == null)
            {
                _pendingActivation = identity;
                return;
            }

            // Cuộc trò chuyện đang hiện thuộc file đã đóng (lượt của nó còn chạy) thì tài liệu mới mở, dù Revit cho trùng mã
            // GetHashCode, là file khác: chờ lượt xong rồi đổi, không gán danh tính mới cho cuộc trò chuyện cũ (bước test N7).
            if (!_active.Closed && string.Equals(_active.Identity.RuntimeKey, identity.RuntimeKey, StringComparison.Ordinal))
            {
                _pendingActivation = null;
                if (!_active.Identity.SameHistoryAs(identity))
                {
                    DocumentIdentityChanged(identity);
                }

                return;
            }

            if (surface.IsRunning)
            {
                bool announce = _pendingActivation == null;
                _pendingActivation = identity;
                if (announce)
                {
                    AddNotice(ChatTexts.HistorySwitchDeferred);
                }

                return;
            }

            SwitchTo(identity);
        }

        /// <summary>
        /// Tài liệu vừa lưu / lưu thành tên khác (sự kiện <c>DocumentSaved</c>, <c>DocumentSavedAs</c>): danh tính có thể đã đổi (lưu
        /// lần đầu, Save As, lưu thành file trung tâm). Cuộc trò chuyện đi theo danh tính mới và được ghi ra đĩa từ đây.
        /// </summary>
        public void DocumentIdentityChanged(ProjectIdentity identity)
        {
            if (identity == null)
            {
                return;
            }

            // File đang chờ khung chat chuyển sang (đổi file khi Claude đang trả lời) vừa được lưu: lượt xong thì chuyển sang danh
            // tính mới, để file vừa lưu lần đầu được ghi lịch sử (bước test N7).
            if (_pendingActivation != null && string.Equals(_pendingActivation.RuntimeKey, identity.RuntimeKey, StringComparison.Ordinal))
            {
                _pendingActivation = identity;
            }

            if (!_conversations.TryGetValue(identity.RuntimeKey, out Conversation? conversation) || conversation.Closed)
            {
                return;
            }

            bool changed = !conversation.Identity.SameHistoryAs(identity) || conversation.Identity.DisplayName != identity.DisplayName;
            conversation.Identity = identity;
            if (ReferenceEquals(conversation, _active) && _surface != null && !_surface.IsRunning)
            {
                Capture(conversation);
            }

            if (changed)
            {
                Save(conversation);
                RefreshState();
            }
        }

        /// <summary>Tài liệu đã đóng xong (<c>DocumentClosed</c> báo thành công, nối ở <c>HistoryHost</c>): ghi lịch sử rồi xoá khỏi bộ nhớ.</summary>
        public void CloseDocument(string runtimeKey)
        {
            if (string.IsNullOrEmpty(runtimeKey) || !_conversations.TryGetValue(runtimeKey, out Conversation? conversation))
            {
                if (_pendingActivation != null && string.Equals(_pendingActivation.RuntimeKey, runtimeKey, StringComparison.Ordinal))
                {
                    _pendingActivation = null;
                }

                return;
            }

            if (_pendingActivation != null && string.Equals(_pendingActivation.RuntimeKey, runtimeKey, StringComparison.Ordinal))
            {
                _pendingActivation = null;
            }

            if (!ReferenceEquals(conversation, _active))
            {
                Release(conversation, Save(conversation));
                _conversations.Remove(runtimeKey);
                return;
            }

            if (_surface != null && _surface.IsRunning)
            {
                // Lượt của file này còn chạy: ghi và bỏ khi lượt xong.
                conversation.Closed = true;
                return;
            }

            Capture(conversation);
            Release(conversation, Save(conversation));
            _conversations.Remove(runtimeKey);
            SwitchTo(ProjectIdentity.None);
        }

        /// <summary>Revit sắp đóng: ghi cuộc trò chuyện đang hiện.</summary>
        public void Flush()
        {
            if (_surface == null)
            {
                return;
            }

            _failedReads.Clear(); // lúc đóng: thử lại lần cuối
            RetryUnsaved();
            Capture(_active);
            Save(_active);
        }

        private void SwitchTo(ProjectIdentity identity)
        {
            if (_surface == null)
            {
                return;
            }

            bool saved;
            _leaving = true;
            try
            {
                Capture(_active);
                saved = Save(_active);
            }
            finally
            {
                _leaving = false;
            }

            if (_active.Closed)
            {
                // File đã đóng khi lượt của nó còn chạy: ghi xong thì bỏ khỏi bộ nhớ (kể cả khi đổi file trước lúc AfterTurn chạy).
                Release(_active, saved);
                ForgetClosed(_active);
            }

            RetryUnsaved();
            var top = new List<string>();
            var bottom = new List<string>();
            bool cached = true;
            if (!_conversations.TryGetValue(identity.RuntimeKey, out Conversation? conversation))
            {
                conversation = Revive(identity);
                if (conversation == null)
                {
                    cached = false;
                    conversation = Open(identity, top, bottom);
                }

                _conversations[identity.RuntimeKey] = conversation;
            }
            else
            {
                conversation.Identity = identity;
            }

            if (!identity.IsNone && top.Count == 0 && identity.DisplayName.Length > 0)
            {
                top.Add(ChatTexts.HistoryNowFor(identity.DisplayName));
            }

            Show(conversation, top, bottom);
            if (cached)
            {
                Save(conversation); // đổi file: đọc lại file chưa đọc được, ghi phần chưa ghi được
            }
        }

        /// <summary>Mở cuộc trò chuyện của một file lần đầu trong phiên Revit này: đọc lịch sử trên đĩa nếu có.</summary>
        private Conversation Open(ProjectIdentity identity, List<string> top, List<string> bottom)
        {
            var conversation = new Conversation(identity) { OpenedCode = identity.IsSaved ? identity.HistoryCode : null };
            if (!identity.IsSaved || !IsEnabled || _store == null)
            {
                return conversation;
            }

            // Có lịch sử thì ghi lại ngay "lần mở gần nhất" (lịch sử không mở quá hạn mới bị xoá), bỏ mã phiên không nối lại được.
            if (EnsureRead(conversation, top, bottom) && (conversation.Messages.Count > 0 || conversation.Archived.Count > 0))
            {
                Save(conversation);
            }

            return conversation;
        }

        /// <summary>
        /// Chỗ duy nhất cho phép ghi: true khi cuộc trò chuyện đã gồm nội dung file lịch sử của danh tính hiện tại (đọc được, hoặc
        /// không có gì để mất). Chưa thì đọc và gộp. Chỉ <see cref="Open"/> và <see cref="Save"/> gọi. Câu báo cho khách vào
        /// <paramref name="top"/>; null (gọi từ <see cref="Save"/>): hiện ngay, hoặc để lần hiện sau.
        /// </summary>
        private bool EnsureRead(Conversation conversation, List<string>? top = null, List<string>? bottom = null)
        {
            ProjectIdentity identity = conversation.Identity;
            string code = identity.HistoryCode!;
            if (string.Equals(conversation.ReadCode, code, StringComparison.Ordinal))
            {
                return true;
            }

            bool opening = top != null;
            bool onScreen = !opening && ReferenceEquals(conversation, _active);
            if (onScreen)
            {
                Capture(conversation);
            }

            if (_failedReads.Contains(code))
            {
                return false;
            }

            // Danh tính đã đổi so với lúc mở (lưu lần đầu, Save As, lưu thành file trung tâm): file ở chỗ đó là của file bị đè, gộp
            // cuộc của nó vào danh sách dù mã tạo file khác.
            bool adopting = !string.Equals(conversation.OpenedCode, code, StringComparison.Ordinal);
            HistoryLoadResult result;
            try
            {
                result = _store!.Load(code, adopting ? null : identity.CreationGuid);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                result = new HistoryLoadResult(HistoryLoadStatus.Busy);
            }

            var notices = new List<string>();
            if (result.Status == HistoryLoadStatus.Busy || result.Status == HistoryLoadStatus.Linked)
            {
                _failedReads.Add(code);
                _surface?.Post(() => _failedReads.Remove(code));
                string blocked = result.Status == HistoryLoadStatus.Busy ? ChatTexts.HistoryBusy : ChatTexts.HistoryLinked;
                bool announced = string.Equals(conversation.BlockedCode, code, StringComparison.Ordinal);
                conversation.BlockedCode = code;
                conversation.BlockedText = blocked;
                if (opening)
                {
                    top!.Add(blocked);
                }
                else if (!announced)
                {
                    Tell(conversation, blocked);
                }

                RefreshState();
                return false;
            }

            conversation.BlockedCode = null;
            conversation.BlockedText = null;
            conversation.ReadCode = code;
            if (result.Status == HistoryLoadStatus.Unreadable)
            {
                RefreshState();
                if (opening)
                {
                    top!.Add(ChatTexts.HistoryDamaged);
                }
                else
                {
                    Tell(conversation, ChatTexts.HistoryDamaged);
                }

                return true;
            }

            ChatHistoryRecord? record = result.Record;
            if (result.Status != HistoryLoadStatus.Loaded || record == null)
            {
                RefreshState();
                // Không có file, quá hạn, hay file dự án khác chép đè lên chỗ cũ: bắt đầu lịch sử mới, không có gì để gộp.
                return true;
            }

            bool chatted = conversation.Archived.Count > 0 || conversation.Messages.Any(m => m.Role == HistoryRole.User);
            bool canShow = opening || !onScreen || (_surface != null && !_surface.IsClosed);
            if (!adopting && !chatted && canShow)
            {
                var after = new List<string>();
                Restore(conversation, record, top ?? notices, bottom ?? after);
                if (!opening)
                {
                    if (onScreen)
                    {
                        // Màn hình phải khớp cuộc trò chuyện ngay, nếu không lần đọc màn hình sau làm mất tin vừa khôi phục.
                        Show(conversation, _leaving ? new List<string>() : notices, _leaving ? new List<string>() : after);
                    }

                    if (!onScreen || _leaving)
                    {
                        conversation.Pending.AddRange(notices.Concat(after));
                    }
                }
            }
            else if (Merge(conversation, record))
            {
                Tell(conversation, ChatTexts.HistoryRecovered); // chỉ khi thật sự thêm được cuộc cũ vào danh sách
            }

            RefreshState();
            return true;
        }

        /// <summary>Cuộc trò chuyện chưa có câu nào của khách: lịch sử trên đĩa hiện lại như khi mở file.</summary>
        private void Restore(Conversation conversation, ChatHistoryRecord record, List<string> top, List<string> bottom)
        {
            conversation.Messages.Clear();
            conversation.Messages.AddRange(record.Messages);
            conversation.Archived.AddRange(record.Archived);
            conversation.CustomTitle = conversation.Messages.Count > 0 ? record.Title : null;
            DateTimeOffset now = _store!.Now;
            bool sameCode = _memory != null && record.SessionCode != null && string.Equals(record.SessionCode, _memory.ResumeCode, StringComparison.Ordinal);
            bool fresh = record.SessionAt.HasValue && now - record.SessionAt.Value <= HistoryLimits.KeepPeriod;
            if (record.SessionId != null && sameCode && fresh)
            {
                conversation.SessionId = record.SessionId;
                conversation.SessionAt = record.SessionAt;
            }
            else if (record.SessionId != null && _memory != null && conversation.Messages.Count > 0)
            {
                bottom.Add(sameCode ? ChatTexts.HistoryNotResumedOld : ChatTexts.HistoryNotResumedUpdated);
            }

            if (conversation.Messages.Count > 0)
            {
                top.Add(ChatTexts.HistoryRestored(conversation.Identity.DisplayName, conversation.Messages.Count));
            }
        }

        /// <summary>
        /// Giữ cuộc đang chat (và phiên Claude của nó), đưa các cuộc trên đĩa vào sau các cuộc đã cất trong phiên này (mới nhất đứng
        /// đầu; quá số cuộc thì bỏ cuộc cũ nhất như thường lệ). Cuộc đã có đủ trong bộ nhớ thì không thêm lần nữa. True nếu có thêm.
        /// </summary>
        private bool Merge(Conversation conversation, ChatHistoryRecord record)
        {
            var old = new List<ArchivedConversation>();
            if (record.Messages.Any(m => m.Role == HistoryRole.User))
            {
                var last = new ArchivedConversation(Guid.NewGuid().ToString("N"), record.Title ?? TitleOf(record.Messages), record.LastOpened)
                {
                    SessionId = record.SessionId,
                    SessionCode = record.SessionCode,
                    SessionAt = record.SessionAt,
                };
                last.Messages.AddRange(record.Messages);
                old.Add(last);
            }

            old.AddRange(record.Archived);
            var held = new List<IReadOnlyList<ChatHistoryMessage>> { conversation.Messages };
            held.AddRange(conversation.Archived.Select(a => (IReadOnlyList<ChatHistoryMessage>)a.Messages));
            bool added = false;
            foreach (ArchivedConversation candidate in old)
            {
                if (held.Any(h => StartsWith(h, candidate.Messages)) || conversation.Archived.Count >= HistoryLimits.MaxConversationsPerFile - 1)
                {
                    continue;
                }

                conversation.Archived.Add(candidate);
                added = true;
            }

            return added;
        }

        private static bool StartsWith(IReadOnlyList<ChatHistoryMessage> whole, IReadOnlyList<ChatHistoryMessage> start)
        {
            if (start.Count > whole.Count)
            {
                return false;
            }

            for (int i = 0; i < start.Count; i++)
            {
                if (start[i].Role != whole[i].Role || !string.Equals(start[i].Text, whole[i].Text, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Câu báo về một cuộc trò chuyện: hiện ngay nếu đang trên màn hình, không thì để lần hiện sau.</summary>
        private void Tell(Conversation conversation, string text)
        {
            if (ReferenceEquals(conversation, _active) && !_leaving)
            {
                AddNotice(text);
            }
            else
            {
                conversation.Pending.Add(text);
            }
        }

        private void Show(Conversation conversation, IEnumerable<string> top, IEnumerable<string> bottom)
        {
            IHistoryChatSurface surface = _surface!;
            _transient.Clear();
            var shown = new List<ChatMessageViewModel>();
            foreach (string notice in top)
            {
                shown.Add(Transient(notice));
            }

            foreach (ChatHistoryMessage message in conversation.Messages)
            {
                shown.Add(new ChatMessageViewModel(ToChatRole(message.Role), message.Text, message.IsError, message.Time));
            }

            var after = bottom.Concat(conversation.Pending).ToList();
            conversation.Pending.Clear();
            if (conversation.BlockedText != null && IsEnabled && !top.Contains(conversation.BlockedText) && !after.Contains(conversation.BlockedText)
                && string.Equals(conversation.BlockedCode, conversation.Identity.HistoryCode, StringComparison.Ordinal))
            {
                after.Add(conversation.BlockedText);
            }

            foreach (string notice in after)
            {
                shown.Add(Transient(notice));
            }

            _applying = true;
            try
            {
                surface.ShowConversation(shown);
            }
            finally
            {
                _applying = false;
            }

            _memory?.Restore(conversation.SessionId);
            _active = conversation;
            RefreshState();
        }

        /// <summary>Đọc các tin đang hiện và mã phiên Claude vào cuộc trò chuyện đang hiện.</summary>
        private void Capture(Conversation conversation)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || !ReferenceEquals(conversation, _active))
            {
                return;
            }

            string welcome = surface.WelcomeText;
            conversation.Messages.Clear();
            foreach (ChatMessageViewModel message in surface.Messages)
            {
                if (_transient.Contains(message) || message.IsStreaming || message.Text.Length == 0
                    || (message.Role == ChatRole.System && string.Equals(message.Text, welcome, StringComparison.Ordinal)))
                {
                    continue;
                }

                string text = message.Role == ChatRole.System ? SensitiveText.Redact(message.Text) : message.Text;
                conversation.Messages.Add(new ChatHistoryMessage(ToHistoryRole(message.Role), text, message.IsError, message.Time));
            }

            if (_memory != null)
            {
                string? session = _memory.CurrentSessionId;
                if (!string.Equals(session, conversation.SessionId, StringComparison.Ordinal))
                {
                    conversation.SessionId = session;
                    conversation.SessionAt = session == null ? (DateTimeOffset?)null : Now;
                }
            }
        }

        /// <summary>
        /// Chỗ duy nhất ghi cuộc trò chuyện ra đĩa (kể cả nhánh "cuộc trống thì xoá file" của kho). False: còn phần chưa ghi được
        /// (file chưa đọc được, hoặc ghi hụt); cuộc trò chuyện phải còn trong bộ nhớ.
        /// </summary>
        private bool Save(Conversation conversation)
        {
            ProjectIdentity identity = conversation.Identity;
            if (_store == null || !IsEnabled || !identity.IsSaved)
            {
                return true;
            }

            if (!EnsureRead(conversation))
            {
                return false;
            }

            var record = new ChatHistoryRecord
            {
                CreationGuid = identity.CreationGuid,
                LastOpened = _store.Now,
                SessionId = conversation.SessionId,
                SessionCode = conversation.SessionId == null ? null : _memory?.ResumeCode,
                SessionAt = conversation.SessionId == null ? null : conversation.SessionAt,
                Title = conversation.CustomTitle,
            };
            record.Messages.AddRange(conversation.Messages);
            record.Archived.AddRange(conversation.Archived);
            try
            {
                if (_store.Save(identity.HistoryCode!, record))
                {
                    _store.Prune();
                }

                _saveFailedShown = false;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (!_saveFailedShown && HasContent(conversation))
                {
                    _saveFailedShown = true;
                    AddNotice(ChatTexts.HistorySaveFailed);
                }

                return false;
            }
        }

        private static bool HasContent(Conversation conversation) =>
            conversation.Archived.Count > 0 || conversation.Messages.Any(m => m.Role == HistoryRole.User);

        /// <summary>Sắp bỏ một cuộc trò chuyện khỏi danh sách đang mở: chưa lưu được thì giữ lại.</summary>
        private void Release(Conversation conversation, bool saved)
        {
            if (!saved && HasContent(conversation) && !_unsaved.Contains(conversation))
            {
                _unsaved.Add(conversation);
            }
        }

        private void RetryUnsaved()
        {
            if (!IsEnabled)
            {
                return;
            }

            foreach (Conversation conversation in _unsaved.ToList())
            {
                // File đang mở lại bằng một cuộc trò chuyện khác thì chờ: không ghi đè lên cuộc đang dùng.
                bool inUse = _conversations.Values.Any(c => !c.Closed && string.Equals(c.Identity.HistoryCode, conversation.Identity.HistoryCode, StringComparison.Ordinal));
                if (!inUse && Save(conversation))
                {
                    _unsaved.Remove(conversation);
                }
            }
        }

        /// <summary>Mở lại đúng file có cuộc chưa lưu được: dùng tiếp cuộc đó.</summary>
        private Conversation? Revive(ProjectIdentity identity)
        {
            if (!identity.IsSaved)
            {
                return null;
            }

            // Cùng chỗ nhưng là file dự án khác (chép đè): cuộc của file cũ không được ghi đè lên lịch sử của file mới.
            _unsaved.RemoveAll(c => c.Identity.SameHistoryAs(identity)
                && !string.Equals(c.Identity.CreationGuid, identity.CreationGuid, StringComparison.OrdinalIgnoreCase));
            Conversation? kept = _unsaved.LastOrDefault(c => c.Identity.SameHistoryAs(identity));
            if (kept != null)
            {
                _unsaved.Remove(kept);
                kept.Identity = identity;
                kept.Closed = false;
            }

            return kept;
        }

        private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            IHistoryChatSurface? surface = _surface;
            if (_applying || surface == null || surface.IsRunning || _savePending)
            {
                return;
            }

            // Gom nhiều thay đổi liền nhau thành một lần ghi, sau khi khung chat làm xong việc đang làm.
            _savePending = true;
            surface.Post(() =>
            {
                _savePending = false;
                if (!surface.IsRunning)
                {
                    Capture(_active);
                    Save(_active);
                }
            });
        }

        private void OnRunningChanged(object? sender, EventArgs e)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null)
            {
                return;
            }

            RefreshCommands();
            if (surface.IsRunning || _afterTurnPending)
            {
                return;
            }

            // Lượt vừa xong: chờ khung chat thêm nốt tin cuối lượt (đã dừng, lỗi), rồi mới ghi và đổi file nếu đang chờ.
            _afterTurnPending = true;
            surface.Post(AfterTurn);
        }

        private void AfterTurn()
        {
            _afterTurnPending = false;
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning)
            {
                return;
            }

            RetryUnsaved();
            Capture(_active);
            if (_active.SessionId != null)
            {
                _active.SessionAt = Now;
            }

            bool saved = Save(_active);

            if (_active.Closed)
            {
                Release(_active, saved);
                ForgetClosed(_active);
                ProjectIdentity next = _pendingActivation ?? ProjectIdentity.None;
                _pendingActivation = null;
                SwitchTo(next);
                return;
            }

            if (_pendingActivation != null)
            {
                ProjectIdentity pending = _pendingActivation;
                _pendingActivation = null;
                ActivateDocument(pending);
            }
        }

        /// <summary>Bỏ cuộc trò chuyện của file đã đóng khỏi bộ nhớ (chỉ đúng bản đó, không đụng file khác cùng mã).</summary>
        private void ForgetClosed(Conversation conversation)
        {
            if (_conversations.TryGetValue(conversation.Identity.RuntimeKey, out Conversation? same) && ReferenceEquals(same, conversation))
            {
                _conversations.Remove(conversation.Identity.RuntimeKey);
            }
        }

        private void ToggleEnabled()
        {
            if (_store == null)
            {
                return;
            }

            bool target = !_settings.Enabled;
            bool saved = true;
            try
            {
                _settings.SetEnabled(target);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                saved = false;
            }

            // Lưu trước rồi mới báo: bật lại có thể phải đọc và hiện lại lịch sử cũ (thay các tin đang hiện).
            if (IsEnabled && _surface != null && !_surface.IsRunning)
            {
                Capture(_active);
                Save(_active);
            }

            AddNotice(target ? ChatTexts.HistoryTurnedOn : ChatTexts.HistoryTurnedOff);
            if (!saved)
            {
                AddNotice(ChatTexts.HistorySettingSaveFailed);
            }

            RefreshState();
        }

        private void ClearProject()
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning || _active.Identity.IsNone
                || !surface.Confirm(ChatTexts.HistoryClearProjectTitle, ChatTexts.HistoryClearProjectMessage, ChatTexts.HistoryDeleteButton, ChatTexts.CancelButton))
            {
                return;
            }

            Conversation conversation = _active;
            AllowOverwrite(conversation); // khách đã bấm xoá: được ghi đè / xoá dù chưa đọc được
            RunWithoutArchive(surface.NewConversation); // xoá hẳn: không cất cuộc đang mở vào danh sách
            conversation.Archived.Clear();
            conversation.Messages.Clear();
            conversation.CustomTitle = null;
            conversation.SessionId = null;
            conversation.SessionAt = null;
            string? code = conversation.Identity.HistoryCode;
            if (_store != null && code != null)
            {
                _unsaved.RemoveAll(c => string.Equals(c.Identity.HistoryCode, code, StringComparison.Ordinal));
                try
                {
                    _store.DeleteProject(code);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    AddNotice(ChatTexts.HistoryClearFailed);
                }
            }

            RefreshState();
        }

        private void ClearAll()
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning || _store == null
                || !surface.Confirm(ChatTexts.HistoryClearAllTitle, ChatTexts.HistoryClearAllMessage, ChatTexts.HistoryDeleteButton, ChatTexts.CancelButton))
            {
                return;
            }

            _unsaved.Clear();
            foreach (Conversation conversation in _conversations.Values)
            {
                AllowOverwrite(conversation);
                conversation.Messages.Clear();
                conversation.Archived.Clear();
                conversation.CustomTitle = null;
                conversation.SessionId = null;
                conversation.SessionAt = null;
            }

            RunWithoutArchive(surface.NewConversation);
            try
            {
                _store.DeleteAll();
                AddNotice(ChatTexts.HistoryAllCleared);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AddNotice(ChatTexts.HistoryClearFailed);
            }

            RefreshState();
        }

        private static void AllowOverwrite(Conversation conversation)
        {
            conversation.ReadCode = conversation.Identity.HistoryCode;
            conversation.BlockedCode = null;
            conversation.BlockedText = null;
            conversation.Pending.Clear();
        }

        private void TryPrune()
        {
            if (_store == null || !IsEnabled)
            {
                return;
            }

            try
            {
                _store.Prune();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Dọn lần sau.
            }
        }

        /// <summary>Thêm tin hệ thống của phần lịch sử (không lưu vào lịch sử).</summary>
        private void AddNotice(string text)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null)
            {
                return;
            }

            ChatMessageViewModel notice = Transient(text);
            _applying = true;
            try
            {
                surface.Messages.Add(notice);
            }
            finally
            {
                _applying = false;
            }
        }

        private ChatMessageViewModel Transient(string text)
        {
            var message = new ChatMessageViewModel(ChatRole.System, text, time: _surface?.MessageNow);
            _transient.Add(message);
            return message;
        }

        private DateTimeOffset Now => _store?.Now ?? DateTimeOffset.UtcNow;

        private void RefreshState()
        {
            OnPropertyChanged(nameof(IsEnabled));
            OnPropertyChanged(nameof(ActiveProject));
            OnPropertyChanged(nameof(StateText));
            OnPropertyChanged(nameof(ToggleEnabledText));
            OnPropertyChanged(nameof(ToggleEnabledToolTip));
            RefreshCommands();
            RefreshConversationList(); // nút Đổi tên tắt / mở theo lịch sử bật hay tắt
        }

        private void RefreshCommands()
        {
            RefreshConversationList(); // đợt UX 2, đợt C (U16): nút Mở lại / Xoá phụ thuộc lượt đang chạy
            _toggleEnabledCommand.RaiseCanExecuteChanged();
            _clearProjectCommand.RaiseCanExecuteChanged();
            _clearAllCommand.RaiseCanExecuteChanged();
        }

        private static ChatRole ToChatRole(HistoryRole role) =>
            role == HistoryRole.User ? ChatRole.User : role == HistoryRole.Assistant ? ChatRole.Assistant : ChatRole.System;

        private static HistoryRole ToHistoryRole(ChatRole role) =>
            role == ChatRole.User ? HistoryRole.User : role == ChatRole.Assistant ? HistoryRole.Assistant : HistoryRole.System;

        /// <summary>Cuộc trò chuyện của một file dự án trong phiên Revit này.</summary>
        private sealed class Conversation
        {
            public Conversation(ProjectIdentity identity)
            {
                Identity = identity;
            }

            public ProjectIdentity Identity { get; set; }

            /// <summary>Mã lịch sử lúc mở (null: file chưa lưu).</summary>
            public string? OpenedCode { get; set; }

            /// <summary>Mã lịch sử mà nội dung trên đĩa đã nằm trong cuộc trò chuyện này: chỉ file đó được ghi.</summary>
            public string? ReadCode { get; set; }

            /// <summary>Mã đang đọc chưa được và câu đã báo.</summary>
            public string? BlockedCode { get; set; }

            public string? BlockedText { get; set; }

            /// <summary>Câu báo chờ tới lần cuộc này hiện lên màn hình.</summary>
            public List<string> Pending { get; } = new List<string>();

            /// <summary>Các tin (của cuộc trò chuyện đang hiện: tính tới lần đọc gần nhất).</summary>
            public List<ChatHistoryMessage> Messages { get; } = new List<ChatHistoryMessage>();

            public string? SessionId { get; set; }

            public DateTimeOffset? SessionAt { get; set; }

            /// <summary>Tên khách tự đặt cho cuộc đang mở (null: tên tự đặt từ câu đầu).</summary>
            public string? CustomTitle { get; set; }

            /// <summary>Các cuộc đã cất của file này (đợt UX 2, đợt C, U16), mới nhất đứng đầu.</summary>
            public List<ArchivedConversation> Archived { get; } = new List<ArchivedConversation>();

            /// <summary>File đã đóng khi lượt của nó còn chạy: ghi và bỏ khi lượt xong.</summary>
            public bool Closed { get; set; }
        }
    }
}
