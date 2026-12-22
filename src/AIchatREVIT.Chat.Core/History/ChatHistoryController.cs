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
    /// <item>"Cuộc trò chuyện mới" xoá lịch sử của file đó (khung chat không còn tin nào để lưu).</item>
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

        /// <summary>Dòng tình trạng ở đầu menu "Lịch sử".</summary>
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
                Save(conversation);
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
            Save(conversation);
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

            Capture(_active);
            Save(_active);
        }

        private void SwitchTo(ProjectIdentity identity)
        {
            if (_surface == null)
            {
                return;
            }

            Capture(_active);
            Save(_active);
            if (_active.Closed)
            {
                // File đã đóng khi lượt của nó còn chạy: ghi xong thì bỏ khỏi bộ nhớ (kể cả khi đổi file trước lúc AfterTurn chạy).
                ForgetClosed(_active);
            }

            var top = new List<string>();
            var bottom = new List<string>();
            if (!_conversations.TryGetValue(identity.RuntimeKey, out Conversation? conversation))
            {
                conversation = Open(identity, top, bottom);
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
        }

        /// <summary>Mở cuộc trò chuyện của một file lần đầu trong phiên Revit này: đọc lịch sử trên đĩa nếu có.</summary>
        private Conversation Open(ProjectIdentity identity, List<string> top, List<string> bottom)
        {
            var conversation = new Conversation(identity);
            if (!identity.IsSaved || !IsEnabled || _store == null)
            {
                return conversation;
            }

            HistoryLoadResult result;
            try
            {
                result = _store.Load(identity.HistoryCode!, identity.CreationGuid);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                result = new HistoryLoadResult(HistoryLoadStatus.Unreadable);
            }

            if (result.Status == HistoryLoadStatus.Unreadable)
            {
                top.Add(ChatTexts.HistoryUnreadable);
                return conversation;
            }

            ChatHistoryRecord? record = result.Record;
            if (result.Status != HistoryLoadStatus.Loaded || record == null)
            {
                return conversation;
            }

            conversation.Messages.AddRange(record.Messages);
            conversation.Archived.AddRange(record.Archived);
            conversation.CustomTitle = conversation.Messages.Count > 0 ? record.Title : null;
            DateTimeOffset now = _store.Now;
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
                top.Add(ChatTexts.HistoryRestored(identity.DisplayName, conversation.Messages.Count));
            }

            // Ghi lại ngay "lần mở gần nhất" (lịch sử không mở quá hạn mới bị xoá), bỏ mã phiên không nối lại được.
            Save(conversation);
            return conversation;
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

            foreach (string notice in bottom)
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

        private void Save(Conversation conversation)
        {
            ProjectIdentity identity = conversation.Identity;
            if (_store == null || !IsEnabled || !identity.IsSaved)
            {
                return;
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
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (!_saveFailedShown)
                {
                    _saveFailedShown = true;
                    AddNotice(ChatTexts.HistorySaveFailed);
                }
            }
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

            Capture(_active);
            if (_active.SessionId != null)
            {
                _active.SessionAt = Now;
            }

            Save(_active);

            if (_active.Closed)
            {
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

            AddNotice(target ? ChatTexts.HistoryTurnedOn : ChatTexts.HistoryTurnedOff);
            if (!saved)
            {
                AddNotice(ChatTexts.HistorySaveFailed);
            }

            if (IsEnabled && _surface != null && !_surface.IsRunning)
            {
                Capture(_active);
                Save(_active);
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
            RunWithoutArchive(surface.NewConversation); // xoá hẳn: không cất cuộc đang mở vào danh sách
            conversation.Archived.Clear();
            conversation.Messages.Clear();
            conversation.CustomTitle = null;
            conversation.SessionId = null;
            conversation.SessionAt = null;
            string? code = conversation.Identity.HistoryCode;
            if (_store != null && code != null)
            {
                try
                {
                    _store.Delete(code);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    AddNotice(ChatTexts.HistoryClearFailed);
                }
            }
        }

        private void ClearAll()
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null || surface.IsRunning || _store == null
                || !surface.Confirm(ChatTexts.HistoryClearAllTitle, ChatTexts.HistoryClearAllMessage, ChatTexts.HistoryDeleteButton, ChatTexts.CancelButton))
            {
                return;
            }

            foreach (Conversation conversation in _conversations.Values)
            {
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
