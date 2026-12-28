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

        /// <summary>Đang hoàn tác từng bước: ba nút xoá lịch sử tắt.</summary>
        bool IsUndoing { get; }

        /// <summary><see cref="IsUndoing"/> vừa đổi.</summary>
        event EventHandler? UndoingChanged;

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
    /// <item>Bất biến: (B1) không ghi / xoá / đổi tên file lịch sử khi chưa đọc được đúng nội dung hiện có; (B2) không cuộc nào bị
    /// bỏ, ngoài nút xoá của khách, hạn giữ, và giới hạn sẵn có khi khách thêm nội dung mới. Mọi lần ghi đi qua <see cref="Save"/> →
    /// <see cref="ChatHistoryStore.Commit"/> (đọc lại ngay trước khi ghi; khác thì gộp rồi mới ghi). Chưa đọc được (bận, lối tắt, bản
    /// mới hơn) thì đọc lại ở các dịp sau.</item>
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

        /// <summary>Đang đóng file hay đóng Revit: câu báo thêm vào lúc này khách không kịp thấy.</summary>
        private bool _closing;

        /// <summary>Mã tạo file của tài liệu cửa sổ này thấy gần nhất ở mỗi mã lịch sử: để biết cuộc kẹt có còn là của file đang ở đó.</summary>
        private readonly Dictionary<string, string?> _latestFiles = new Dictionary<string, string?>(StringComparer.Ordinal);

        public ChatHistoryController(ChatHistoryStore? store, IChatHistorySettings settings, IChatSessionMemory? memory)
        {
            _store = store;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _memory = memory;
            _active = new Conversation(ProjectIdentity.None);
            _conversations[string.Empty] = _active;
            _toggleEnabledCommand = new RelayCommand(ToggleEnabled, () => _surface != null && _store != null);
            _clearProjectCommand = new RelayCommand(ClearProject, () => _surface != null && !_surface.IsRunning && !IsUndoing && !_active.Identity.IsNone);
            _clearAllCommand = new RelayCommand(ClearAll, () => _surface != null && !_surface.IsRunning && !IsUndoing && !_cleaning && _store != null);
        }

        private HistoryJournal? _journal;

        /// <summary>Gắn nhật ký chẩn đoán (lỗi F5, S5): kết quả đọc và ghi, không tên file, đường dẫn hay chữ trò chuyện.</summary>
        public void AttachJournal(HistoryJournal journal)
        {
            _journal = journal;
            if (_store != null)
            {
                _store.CopyKept = (code, why, overwritten) =>
                    journal.Always(overwritten ? "kept-overwritten" : "kept", "key=" + code + " | why=" + why);
                // Một dòng cho mỗi file hỏng tới khi đóng file (mở / đổi view liên tục không ghi lặp).
                _store.CopySkipped = (code, why, stamp) =>
                    journal.Changed("keep-skipped|" + code + "|" + stamp, "keep-skipped", "key=" + code + " | why=" + why);
                _store.CopyStripped = (code, deleted, why) =>
                    journal.Always(deleted ? "kept-deleted" : "kept-stripped", "key=" + code + " | why=" + why);
            }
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

                if (IsActiveBlocked || (identity.IsSaved && _active.SaveFailed))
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
            surface.UndoingChanged += (sender, e) => RefreshCommands();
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

            NoteFile(identity);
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

            NoteFile(identity);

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

        /// <summary>
        /// Đọc lại cho thấy danh tính khác lần trước mà không phải do lưu (lỗi F5): đường dẫn hay mã tạo file đến muộn. Cuộc chưa có
        /// câu nào của khách thì mở lại như mở file (hiện lịch sử của nó); có rồi thì đi theo danh tính mới như khi lưu.
        /// </summary>
        internal void DocumentIdentityDiscovered(ProjectIdentity identity)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface != null && identity.IsSaved && _conversations.TryGetValue(identity.RuntimeKey, out Conversation? conversation)
                && !conversation.Closed
                && (!conversation.Identity.SameHistoryAs(identity)
                    || !string.Equals(conversation.Identity.CreationGuid, identity.CreationGuid, StringComparison.OrdinalIgnoreCase)))
            {
                bool active = ReferenceEquals(conversation, _active);
                if (active && !surface.IsRunning)
                {
                    Capture(conversation);
                }

                if (!HasContent(conversation) && !(active && surface.IsRunning))
                {
                    NoteFile(identity);
                    _conversations.Remove(identity.RuntimeKey);
                    if (active)
                    {
                        _active = new Conversation(ProjectIdentity.None); // không ghi cuộc trống theo danh tính cũ
                        SwitchTo(identity);
                    }

                    return;
                }
            }

            DocumentIdentityChanged(identity);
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
            _closing = true;
            try
            {
                Release(conversation, Save(conversation));
            }
            finally
            {
                _closing = false;
            }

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

            _closing = true;
            try
            {
                SaveEverything();
            }
            finally
            {
                _closing = false; // khách huỷ việc đóng Revit thì khung chat vẫn dùng tiếp
            }
        }

        private void SaveEverything()
        {
            _failedReads.Clear(); // lúc đóng: thử lại mọi thứ
            Capture(_active);
            Save(_active);
            foreach (Conversation conversation in _conversations.Values.Where(c => !ReferenceEquals(c, _active)).ToList())
            {
                Save(conversation); // dự án còn mở nhưng không đang xem
            }

            // Sau các cuộc đang mở: cuộc kẹt chỉ thêm vào file (gộp), không đè.
            foreach (Conversation conversation in _unsaved.ToList())
            {
                _failedReads.Clear();
                if (Save(conversation))
                {
                    _unsaved.Remove(conversation);
                }
            }
        }

        private void SwitchTo(ProjectIdentity identity)
        {
            if (_surface == null)
            {
                return;
            }

            _screenChanges++;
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

            // Cuộc kẹt của chính file này được dùng lại TRƯỚC khi thử ghi các cuộc kẹt (ghi trước thì nó bị cất vào lịch sử trên đĩa như
            // một cuộc đã đóng), chỉ khi file lịch sử chưa ai ghi từ lúc nó đọc hụt. Không chắc thì giữ thứ tự: ghi trước.
            if (!_conversations.ContainsKey(identity.RuntimeKey) && Revive(identity, onlyIfUntouched: true) is Conversation early)
            {
                _conversations[identity.RuntimeKey] = early;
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
            var conversation = new Conversation(identity);
            if (identity.IsSaved && !IsEnabled)
            {
                _journal?.Changed("read|" + identity.HistoryCode, "read", "doc=" + identity.RuntimeKey + " | key=" + identity.HistoryCode + " | result=Off");
            }

            if (!identity.IsSaved || !IsEnabled || _store == null)
            {
                return conversation;
            }

            // Có lịch sử thì ghi lại ngay "lần mở gần nhất" (lịch sử không mở quá hạn mới bị xoá), bỏ mã phiên không nối lại được.
            if (EnsureRead(conversation, top, bottom, out _, out _) && (conversation.Messages.Count > 0 || conversation.Archived.Count > 0))
            {
                Save(conversation);
            }

            return conversation;
        }

        /// <summary>
        /// Đọc file lịch sử của danh tính hiện tại và gộp vào cuộc trò chuyện (<see cref="Conversation.ReadCode"/>). Chỉ
        /// <see cref="Open"/> và <see cref="Save"/> gọi. False: chưa đọc được. <paramref name="fold"/> khác null: cuộc này đã đóng và
        /// file ở đó đã có nội dung khác, ghi bản gộp đó (cuộc trên đĩa giữ nguyên là cuộc đang mở).
        /// </summary>
        private bool EnsureRead(Conversation conversation, List<string>? top, List<string>? bottom, out ChatHistoryRecord? fold, out string foldStamp)
        {
            fold = null;
            foldStamp = ChatHistoryStore.NoFile;
            ProjectIdentity identity = conversation.Identity;
            string code = identity.HistoryCode!;
            if (string.Equals(conversation.ReadCode, code, StringComparison.Ordinal))
            {
                return true;
            }

            bool opening = top != null;
            bool retained = !opening && (conversation.Closed || _unsaved.Contains(conversation));
            bool onScreen = !opening && ReferenceEquals(conversation, _active);
            if (onScreen)
            {
                Capture(conversation);
            }

            if (_failedReads.Contains(code))
            {
                return false;
            }

            // File đã đọc / ghi rồi mà nay khác (cửa sổ Revit khác vừa ghi): gộp, không báo.
            bool concurrent = string.Equals(conversation.StampCode, code, StringComparison.Ordinal);
            // Đã từng đổi danh tính (lưu lần đầu, Save As, file trung tâm): file ở chỗ đến là của file bị đè, gộp dù mã tạo file khác.
            bool adopting = conversation.Moved;
            // Cuộc kẹt được dùng lại mà khách chưa gõ gì: như cuộc đã đóng, không tự thay lịch sử của mã tạo file khác.
            bool untyped = conversation.Reopened && !concurrent;
            HistoryLoadResult result;
            try
            {
                result = _store!.Load(code, adopting || concurrent || retained || untyped ? null : identity.CreationGuid);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _journal?.Failed("read", ex);
                result = new HistoryLoadResult(HistoryLoadStatus.Busy);
            }

            _journal?.Changed("read|" + code, "read", "doc=" + identity.RuntimeKey + " | key=" + code + " | result=" + result.Status
                + " | mine=" + HistoryJournal.ShortCode(identity.CreationGuid) + " | disk=" + HistoryJournal.ShortCode(result.CreationGuid));

            var notices = new List<string>();
            if (result.Status == HistoryLoadStatus.Busy || result.Status == HistoryLoadStatus.Linked || result.Status == HistoryLoadStatus.Newer)
            {
                _failedReads.Add(code);
                _surface?.Post(() => _failedReads.Remove(code));
                string blocked = result.Status == HistoryLoadStatus.Busy ? ChatTexts.HistoryBusy
                    : result.Status == HistoryLoadStatus.Linked ? ChatTexts.HistoryLinked : ChatTexts.HistoryNewer;
                bool announced = string.Equals(conversation.BlockedCode, code, StringComparison.Ordinal);
                if (!announced)
                {
                    conversation.BlockedFileTime = _store!.WrittenAt(code);
                }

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
            // Đang đổi danh tính (Save As, lưu lần đầu) thì xem file cũ: nó đã bị khách xoá ở cửa sổ khác thì không mang theo.
            if (concurrent ? WasDeletedElsewhere(conversation, code, result) : LastFileWasDeleted(conversation))
            {
                Forget(conversation);
            }

            // Báo sau khi đã gộp / hiện lại: báo trước thì việc hiện lại thay danh sách tin làm mất câu báo.
            string? damagedLater = null;
            if (result.Status == HistoryLoadStatus.Unreadable || result.PartlyDamaged)
            {
                string damaged = result.OlderCopyKept ? ChatTexts.HistoryDamagedOlderCopy : ChatTexts.HistoryDamaged;
                // Chỉ nhớ khi file hỏng còn nằm tại chỗ (đã đổi tên giữ lại thì không còn gì để báo lặp).
                string? key = result.Stamp == ChatHistoryStore.NoFile ? null : _store!.NoticeKey(code, result.Stamp);
                if (key == null || !_store!.DamagedNoticeShown(code, key))
                {
                    if (key != null)
                    {
                        conversation.DamagedNotice = (damaged, code, key);
                    }

                    if (opening)
                    {
                        top!.Add(damaged);
                    }
                    else
                    {
                        damagedLater = damaged;
                    }
                }
            }

            void TellDamaged()
            {
                if (damagedLater != null)
                {
                    Tell(conversation, damagedLater);
                }
            }

            ChatHistoryRecord? record = result.Status == HistoryLoadStatus.Loaded ? result.Record : null;
            conversation.Foreign = result.Status == HistoryLoadStatus.OtherFile;
            // Hàng rào duy nhất cho việc thay lịch sử của mã tạo file khác khi khách chưa gõ gì: ReplacesOtherFile.
            if (record != null && (retained || untyped) && !adopting && ReplacesOtherFile(conversation, record))
            {
                record = null; // như khi file không bận: lịch sử của file bị chép đè không hiện cho file mới, ghi bằng mã tạo file của nó
            }

            // Cuộc đã đóng gộp vào file đã đổi thì đứng sau cuộc trên đĩa; trừ khi nó chính là dự án vừa Save As lên chỗ này.
            bool otherGuid = record?.CreationGuid != null && identity.CreationGuid != null
                && !string.Equals(record.CreationGuid, identity.CreationGuid, StringComparison.OrdinalIgnoreCase);
            if (record != null && !adopting
                && ((retained && ((concurrent && !Holds(conversation, record)) || otherGuid)) || (untyped && otherGuid)))
            {
                fold = Fold(record, conversation);
                foldStamp = result.Stamp;
                TellDamaged();
                return true;
            }

            conversation.ReadCode = code;
            conversation.StampCode = code;
            conversation.Stamp = result.Stamp;
            conversation.FileId = record?.FileId;
            conversation.SeenAt = record?.LastOpened;
            if (record != null)
            {
                Remember(conversation, record.Messages, record.Archived);
            }

            if (record == null)
            {
                // Không có file, hỏng, quá hạn, hay file dự án khác chép đè lên chỗ cũ: bắt đầu lịch sử mới, không có gì để gộp.
                TellDamaged();
                RefreshState();
                return true;
            }

            bool chatted = conversation.Archived.Count > 0 || conversation.Messages.Any(m => m.Role == HistoryRole.User);
            bool canShow = opening || !onScreen || (_surface != null && !_surface.IsClosed);
            if (!adopting && !concurrent && !chatted && canShow)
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
            else
            {
                List<ChatHistoryMessage> current = conversation.Messages;
                if (Merge(current, conversation.Archived, record) && !concurrent)
                {
                    Tell(conversation, ChatTexts.HistoryRecovered); // chỉ khi thật sự thêm được cuộc cũ vào danh sách
                }
            }

            TellDamaged();
            RefreshState();
            return true;
        }

        private void NoteFile(ProjectIdentity identity)
        {
            if (identity.IsSaved)
            {
                _latestFiles[identity.HistoryCode!] = identity.CreationGuid;
            }
        }

        /// <summary>Giờ ghi của file lịch sử vẫn đúng như lúc cuộc này đọc hụt nó (không xem được giờ thì coi là không).</summary>
        private bool UntouchedSinceBlocked(Conversation conversation) =>
            conversation.BlockedFileTime.HasValue && conversation.BlockedFileTime == _store?.WrittenAt(conversation.Identity.HistoryCode!);

        /// <summary>
        /// Cuộc kẹt đúng là của file đang ở đường dẫn, còn file lịch sử ở đó là của file đã bị chép đè. Chỉ khi: cuộc này chưa từng đọc
        /// hay ghi được file lịch sử đó (đã đọc / ghi mà nay mã khác tức là file đến SAU nó), cửa sổ này không thấy file nào khác ở đó
        /// sau nó, và không ai ghi file lịch sử từ lúc nó đọc hụt (giờ ghi của file trên đĩa vẫn y nguyên, không tính theo đồng hồ).
        /// Không chắc thì false (giữ mã tạo file trên đĩa).
        /// </summary>
        private bool ReplacesOtherFile(Conversation conversation, ChatHistoryRecord record)
        {
            string? mine = conversation.Identity.CreationGuid;
            return mine != null && record.CreationGuid != null && !string.Equals(record.CreationGuid, mine, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(conversation.StampCode, conversation.Identity.HistoryCode, StringComparison.Ordinal)
                && UntouchedSinceBlocked(conversation)
                && HasContent(conversation)
                && _latestFiles.TryGetValue(conversation.Identity.HistoryCode!, out string? latest)
                && string.Equals(latest, mine, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Cuộc trò chuyện chưa có câu nào của khách: lịch sử trên đĩa hiện lại như khi mở file.</summary>
        private void Restore(Conversation conversation, ChatHistoryRecord record, List<string> top, List<string> bottom)
        {
            conversation.Messages.Clear();
            conversation.Messages.AddRange(record.Messages);
            conversation.Archived.AddRange(record.Archived);
            if (record.Messages.Any(m => m.Role == HistoryRole.User))
            {
                conversation.AwaitingFirstMessage = false; // cuộc cũ đọc được đã vào chỗ cuộc đang mở
            }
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
        /// Giữ cuộc đang mở <paramref name="current"/>, đưa các cuộc trong <paramref name="record"/> vào sau các cuộc đã cất (mới nhất
        /// đứng đầu). Không bỏ cuộc nào ở đây (giới hạn số cuộc chỉ áp lúc khách gửi tin đầu của cuộc mới). Cuộc đã có đủ thì không thêm lần nữa;
        /// cuộc đã cất là phần đầu của cuộc mới đọc thì thay bằng bản dài hơn. True nếu có thêm.
        /// </summary>
        private bool Merge(IReadOnlyList<ChatHistoryMessage> current, List<ArchivedConversation> archived, ChatHistoryRecord record)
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
            bool added = false;
            foreach (ArchivedConversation candidate in old)
            {
                if (Covers(current, candidate.Messages) || archived.Any(a => Covers(a.Messages, candidate.Messages)))
                {
                    continue;
                }

                int shorter = archived.FindIndex(a => StartsWith(candidate.Messages, a.Messages));
                if (shorter >= 0)
                {
                    archived[shorter] = candidate;
                }
                else
                {
                    var same = archived.Any(a => string.Equals(a.Id, candidate.Id, StringComparison.Ordinal));
                    archived.Add(same ? WithNewId(candidate) : candidate);
                }

                added = true;
            }

            return added;
        }

        /// <summary>Mọi thứ trên đĩa đã nằm trong cuộc trò chuyện này (bản đĩa là bản cũ hơn của nó).</summary>
        private static bool Holds(Conversation conversation, ChatHistoryRecord record)
        {
            bool Held(IReadOnlyList<ChatHistoryMessage> messages) =>
                Covers(conversation.Messages, messages) || conversation.Archived.Any(a => Covers(a.Messages, messages));

            return (!record.Messages.Any(m => m.Role == HistoryRole.User) || Held(record.Messages)) && record.Archived.All(a => Held(a.Messages));
        }

        private static ArchivedConversation WithNewId(ArchivedConversation source)
        {
            var copy = new ArchivedConversation(Guid.NewGuid().ToString("N"), source.Title, source.Updated)
            {
                SessionId = source.SessionId,
                SessionCode = source.SessionCode,
                SessionAt = source.SessionAt,
            };
            copy.Messages.AddRange(source.Messages);
            return copy;
        }

        /// <summary>Cuộc đã đóng gộp vào file đã đổi: cuộc trên đĩa giữ nguyên là cuộc đang mở, cuộc của mình vào danh sách.</summary>
        private ChatHistoryRecord Fold(ChatHistoryRecord disk, Conversation conversation)
        {
            ChatHistoryRecord folded = disk.Copy();
            var mine = new ChatHistoryRecord { LastOpened = Now, Title = conversation.CustomTitle, SessionId = conversation.SessionId, SessionAt = conversation.SessionAt };
            mine.SessionCode = conversation.SessionId == null ? null : _memory?.ResumeCode;
            mine.Messages.AddRange(conversation.Messages);
            mine.Archived.AddRange(conversation.Archived);
            Merge(folded.Messages, folded.Archived, mine);
            return folded;
        }

        /// <summary>
        /// <paramref name="candidate"/> là bản cũ của <paramref name="whole"/>: phần đầu của nó, hoặc (bản đã cắt còn đủ số tin tối
        /// đa) một đoạn liền của nó.
        /// </summary>
        private static bool Covers(IReadOnlyList<ChatHistoryMessage> whole, IReadOnlyList<ChatHistoryMessage> candidate)
        {
            if (StartsWith(whole, candidate))
            {
                return true;
            }

            if (candidate.Count < HistoryLimits.HistoryMaxMessages)
            {
                return false;
            }

            for (int offset = 1; offset + candidate.Count <= whole.Count; offset++)
            {
                if (StartsWith(whole, candidate, offset))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool StartsWith(IReadOnlyList<ChatHistoryMessage> whole, IReadOnlyList<ChatHistoryMessage> start, int offset = 0)
        {
            if (offset + start.Count > whole.Count)
            {
                return false;
            }

            for (int i = 0; i < start.Count; i++)
            {
                if (start[i].Role != whole[offset + i].Role || !string.Equals(start[i].Text, whole[offset + i].Text, StringComparison.Ordinal))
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
                NoteShown(conversation, new[] { text });
            }
            else
            {
                conversation.Pending.Add(text);
            }
        }

        /// <summary>Câu báo file hỏng đã lên khung chat đang mở: từ đây mới nhớ là đã báo.</summary>
        private void NoteShown(Conversation conversation, IEnumerable<string> texts)
        {
            if (conversation.DamagedNotice is (string text, string code, string key) && !_closing && _surface != null && !_surface.IsClosed
                && texts.Contains(text))
            {
                _store!.RememberDamagedNotice(code, key);
                conversation.DamagedNotice = null;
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
            NoteShown(conversation, shown.Select(m => m.Text));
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
        /// Chỗ duy nhất ghi cuộc trò chuyện ra đĩa. False: còn phần chưa ghi được (file chưa đọc được, hoặc ghi hụt); cuộc trò chuyện
        /// phải còn trong bộ nhớ.
        /// </summary>
        private bool Save(Conversation conversation)
        {
            ProjectIdentity identity = conversation.Identity;
            if (_store == null || !IsEnabled || !identity.IsSaved)
            {
                return true;
            }

            string code = identity.HistoryCode!;
            try
            {
                for (int round = 1; round <= HistoryLimits.WriteAttempts; round++)
                {
                    if (!EnsureRead(conversation, null, null, out ChatHistoryRecord? fold, out string foldStamp))
                    {
                        return false;
                    }

                    // File ở đó là lịch sử của file khác mà cuộc này chưa hiện cho khách: khách chưa gõ gì thì không xoá, không đè.
                    if (fold == null && conversation.Foreign && !HasContent(conversation))
                    {
                        NoteWrite(identity, "skipped-other-file");
                        SetSaveFailed(conversation, false);
                        return true;
                    }

                    ChatHistoryRecord next = fold ?? RecordOf(conversation);
                    NoteOnDisk(next); // ghi hụt giữa chừng vẫn có thể để lại nội dung trên đĩa
                    HistoryCommit commit = _store.Commit(
                        code, fold != null ? foldStamp : conversation.Stamp, next, conversation.Added);
                    if (commit.Changed)
                    {
                        conversation.ReadCode = null; // đọc lại, gộp rồi mới ghi
                        continue;
                    }

                    if (fold == null)
                    {
                        conversation.Stamp = commit.Stamp;
                        conversation.FileId = commit.FileId;
                        conversation.SeenAt = commit.FileId == null ? (DateTimeOffset?)null : _store.Now;
                        conversation.FreshSession = false;
                        conversation.Foreign = false;
                        if (commit.FileId != null)
                        {
                            Remember(conversation, conversation.Messages, conversation.Archived);
                        }
                    }

                    NoteWrite(identity, commit.FileId == null ? "empty" : commit.Created ? "created" : "written");
                    if (commit.Created)
                    {
                        _store.Prune();
                    }

                    _saveFailedShown = false;
                    SetSaveFailed(conversation, false);
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _journal?.Failed("write", ex); // báo khách ở bên dưới
            }

            NoteWrite(identity, "failed");

            SetSaveFailed(conversation, true);
            if (!_saveFailedShown && HasContent(conversation))
            {
                _saveFailedShown = true;
                AddNotice(ChatTexts.HistorySaveFailed);
            }

            return false;
        }

        private void NoteWrite(ProjectIdentity identity, string result) => _journal?.Changed("write|" + identity.HistoryCode, "write",
            "doc=" + identity.RuntimeKey + " | key=" + identity.HistoryCode + " | result=" + result + " | file=" + HistoryJournal.ShortCode(identity.CreationGuid));

        private void SetSaveFailed(Conversation conversation, bool failed)
        {
            if (conversation.SaveFailed != failed)
            {
                conversation.SaveFailed = failed;
                RefreshState();
            }
        }

        private ChatHistoryRecord RecordOf(Conversation conversation)
        {
            var record = new ChatHistoryRecord
            {
                CreationGuid = conversation.Identity.CreationGuid,
                LastOpened = _store!.Now,
                SessionId = conversation.SessionId,
                SessionCode = conversation.SessionId == null ? null : _memory?.ResumeCode,
                SessionAt = conversation.SessionId == null ? null : conversation.SessionAt,
                Title = conversation.CustomTitle,
                FileId = conversation.FileId,
            };
            record.Messages.AddRange(conversation.Messages);
            record.Archived.AddRange(conversation.Archived);
            return record;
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

            // Mỗi dịp chỉ thử lại một file còn bận (không cộng dồn thời gian khựng); file đó xuống cuối hàng.
            foreach (Conversation conversation in _unsaved.ToList())
            {
                // File đang mở lại bằng một cuộc trò chuyện khác thì chờ.
                bool inUse = _conversations.Values.Any(c => !c.Closed && string.Equals(c.Identity.HistoryCode, conversation.Identity.HistoryCode, StringComparison.Ordinal));
                if (inUse)
                {
                    continue;
                }

                bool saved = Save(conversation); // còn trong _unsaved lúc ghi: gộp kiểu "cuộc đã đóng"
                _unsaved.Remove(conversation);
                if (!saved)
                {
                    _unsaved.Add(conversation);
                    return;
                }
            }
        }

        /// <summary>Mở lại đúng file có cuộc chưa lưu được: dùng tiếp cuộc đó.</summary>
        private Conversation? Revive(ProjectIdentity identity, bool onlyIfUntouched = false)
        {
            if (!identity.IsSaved)
            {
                return null;
            }

            Conversation? kept = _unsaved.LastOrDefault(c => c.Identity.SameHistoryAs(identity)
                && string.Equals(c.Identity.CreationGuid, identity.CreationGuid, StringComparison.OrdinalIgnoreCase));
            if (kept != null && onlyIfUntouched && !UntouchedSinceBlocked(kept))
            {
                return null;
            }

            if (kept != null)
            {
                kept.Reopened = true;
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
            if (surface.IsRunning)
            {
                _active.Added = true; // khách thêm nội dung mới: từ đây giới hạn cỡ file được áp
                DropOldestForFirstMessage();
                _active.Reopened = false;
                DropSessionIfDeletedElsewhere();
            }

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

        /// <summary>
        /// Sau khi thẻ xoá được đồng ý: khung chat còn đang ở đúng cuộc trò chuyện và đúng file lịch sử mà thẻ đã hỏi không. Không thì
        /// báo và không xoá gì.
        /// </summary>
        private bool StillAskedAbout(Conversation conversation, string? code)
        {
            if (ReferenceEquals(conversation, _active) && string.Equals(conversation.Identity.HistoryCode, code, StringComparison.Ordinal))
            {
                return true;
            }

            AddNotice(ChatTexts.HistoryDeleteMoved);
            return false;
        }

        private static void AllowOverwrite(Conversation conversation)
        {
            conversation.ReadCode = conversation.Identity.HistoryCode;
            conversation.StampCode = conversation.ReadCode;
            conversation.Stamp = ChatHistoryStore.NoFile;
            conversation.Added = false;
            conversation.AwaitingFirstMessage = false;
            conversation.Reopened = false;
            conversation.FileId = null;
            conversation.SeenAt = null;
            conversation.FreshSession = false;
            conversation.Foreign = false;
            conversation.Saved.Clear();
            conversation.SavedReplies.Clear();
            conversation.SaveFailed = false;
            conversation.BlockedCode = null;
            conversation.BlockedText = null;
            conversation.Pending.Clear();
            conversation.DamagedNotice = null;
        }

        private void TryPrune()
        {
            if (_store == null)
            {
                return;
            }

            try
            {
                _store.Prune(leftoversOnly: !IsEnabled); // đang tắt lưu vẫn dọn bản giữ lại và file tạm quá hạn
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

        /// <summary>Tin của lịch sử giữa một lượt: đứng sau tin của khách, trước câu trả lời đang viết dở.</summary>
        private void AddNoticeBeforeAnswer(string text)
        {
            IHistoryChatSurface? surface = _surface;
            if (surface == null)
            {
                return;
            }

            ObservableCollection<ChatMessageViewModel> messages = surface.Messages;
            int at = messages.Count > 0 && messages[messages.Count - 1].IsStreaming ? messages.Count - 1 : messages.Count;
            ChatMessageViewModel notice = Transient(text);
            _applying = true;
            try
            {
                messages.Insert(at, notice);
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

            private ProjectIdentity _identity = ProjectIdentity.None;
            private bool _opened;

            public ProjectIdentity Identity
            {
                get => _identity;
                set
                {
                    if (_opened && !string.Equals(_identity.HistoryCode, value.HistoryCode, StringComparison.Ordinal))
                    {
                        Moved = true;
                    }

                    _identity = value;
                    _opened = true;
                }
            }

            /// <summary>Danh tính đã từng đổi từ lúc mở (lưu lần đầu, Save As, file trung tâm).</summary>
            public bool Moved { get; private set; }

            /// <summary>Cuộc kẹt được dùng lại khi mở lại file, và khách chưa gửi tin nào từ lúc đó.</summary>
            public bool Reopened { get; set; }

            /// <summary>Cuộc đang mở vừa tạo bằng "Cuộc mới" và khách chưa gửi tin nào (chỉ giữ trong bộ nhớ).</summary>
            public bool AwaitingFirstMessage { get; set; }

            /// <summary>Khách đã gửi ít nhất một tin trong phiên này.</summary>
            public bool Added { get; set; }

            /// <summary>Giờ ghi của file lịch sử lúc bắt đầu đọc hụt nó (null: không xem được).</summary>
            public DateTime? BlockedFileTime { get; set; }

            /// <summary>File lịch sử ở đó là của file khác (bị chép đè): nội dung của nó chưa hiện cho khách.</summary>
            public bool Foreign { get; set; }

            /// <summary>Mã và dấu vân tay của bản trên đĩa đã đọc / ghi lần cuối.</summary>
            public string? StampCode { get; set; }

            public string Stamp { get; set; } = ChatHistoryStore.NoFile;

            public bool SaveFailed { get; set; }

            /// <summary>Mã file lịch sử đã đọc / ghi lần cuối (<see cref="ChatHistoryRecord.FileId"/>).</summary>
            public string? FileId { get; set; }

            /// <summary>Lúc file đó được ghi lần cuối mà cuộc này biết; null: chưa có file.</summary>
            public DateTimeOffset? SeenAt { get; set; }

            /// <summary>Các tin từng nằm trên đĩa (dấu nhận của <c>Key</c>): file bị xoá ở nơi khác thì bỏ đúng các tin này.</summary>
            public HashSet<string> Saved { get; } = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>Nguyên văn các câu trả lời từng nằm trên đĩa (nhận ra file do bản add-in cũ ghi lại, đã mất giờ của tin).</summary>
            public HashSet<string> SavedReplies { get; } = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>Phiên trợ lý đang dùng được mở sau khi biết lịch sử đã bị xoá.</summary>
            public bool FreshSession { get; set; }

            /// <summary>Mã lịch sử mà nội dung trên đĩa đã nằm trong cuộc trò chuyện này: chỉ file đó được ghi.</summary>
            public string? ReadCode { get; set; }

            /// <summary>Mã đang đọc chưa được và câu đã báo.</summary>
            public string? BlockedCode { get; set; }

            public string? BlockedText { get; set; }

            /// <summary>Câu báo file hỏng chưa hiện được (chữ, mã lịch sử, khoá nhận file): hiện rồi mới nhớ.</summary>
            public (string Text, string Code, string Key)? DamagedNotice { get; set; }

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
