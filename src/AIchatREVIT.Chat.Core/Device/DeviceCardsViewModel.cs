using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Device;

namespace AIchatREVIT.Chat.Device
{
    /// <summary>Loại thẻ, theo mức nặng (thẻ nặng hơn xếp trên).</summary>
    public enum DeviceCardKind
    {
        Lock,
        UpdateRequired,
        Expiring,
        Message,
        Update,
        NotConnected,
    }

    /// <summary>Một nút trên thẻ.</summary>
    public sealed class DeviceCardAction
    {
        public DeviceCardAction(string text, string toolTip, RelayCommand command)
        {
            Text = text;
            ToolTip = toolTip;
            Command = command;
        }

        public string Text { get; }

        public string ToolTip { get; }

        public RelayCommand Command { get; }
    }

    /// <summary>Một thẻ ghim ở đầu khung chat (spec.md mục 13.1). Chữ hiện dạng chữ thường, không markdown, không link.</summary>
    public sealed class DeviceCardViewModel : ObservableObject
    {
        private string? _feedback;
        private string _keyText = string.Empty;
        private string _offlineText = string.Empty;
        private bool _showKeyInput;
        private bool _showOfflineInput;

        internal DeviceCardViewModel(DeviceCardKind kind, string title, string text, bool isWarning)
        {
            Kind = kind;
            Title = title;
            Text = text;
            IsWarning = isWarning;
        }

        public DeviceCardKind Kind { get; }

        public string Title { get; }

        /// <summary>Nội dung thẻ (với thẻ tin nhắn: nguyên văn tin của chủ plugin đã lọc ký tự điều khiển).</summary>
        public string Text { get; }

        public bool HasText => Text.Length > 0;

        /// <summary>Mức cảnh báo: chỉ khác màu viền (file theme).</summary>
        public bool IsWarning { get; }

        /// <summary>Dòng phụ (mã máy, lúc gửi yêu cầu…).</summary>
        public string? Detail { get; internal set; }

        public bool HasDetail => !string.IsNullOrEmpty(Detail);

        public IReadOnlyList<DeviceCardAction> Actions { get; internal set; } = new DeviceCardAction[0];

        /// <summary>Lời báo sau khi bấm nút.</summary>
        public string? Feedback
        {
            get => _feedback;
            internal set
            {
                if (SetProperty(ref _feedback, value))
                {
                    OnPropertyChanged(nameof(HasFeedback));
                }
            }
        }

        public bool HasFeedback => !string.IsNullOrEmpty(_feedback);

        public bool ShowKeyInput
        {
            get => _showKeyInput;
            internal set => SetProperty(ref _showKeyInput, value);
        }

        public string KeyText
        {
            get => _keyText;
            set => SetProperty(ref _keyText, value ?? string.Empty);
        }

        public RelayCommand? SubmitKeyCommand { get; internal set; }

        public bool ShowOfflineInput
        {
            get => _showOfflineInput;
            internal set => SetProperty(ref _showOfflineInput, value);
        }

        public string OfflineText
        {
            get => _offlineText;
            set => SetProperty(ref _offlineText, value ?? string.Empty);
        }

        public RelayCommand? SubmitOfflineCommand { get; internal set; }

        public string KeyLabel => DeviceTexts.KeyLabel;

        public string KeySubmitText => DeviceTexts.KeySubmit;

        public string OfflineLabel => DeviceTexts.OfflineLabel;

        public string OfflineSubmitText => DeviceTexts.OfflineSubmit;
    }

    /// <summary>
    /// Vùng thẻ quản lý thiết bị ở đầu khung chat và trạng thái "ô nhập bị khoá kèm lý do". Mọi thuộc tính đổi trên luồng giao
    /// diện; dịch vụ báo đổi từ luồng nền thì chuyển qua <see cref="IUiDispatcher"/>.
    /// </summary>
    public sealed class DeviceCardsViewModel : ObservableObject, IDisposable
    {
        private readonly DeviceService _service;
        private readonly IUiDispatcher _dispatcher;
        private readonly Action<string>? _openLink;
        private readonly HashSet<string> _laterVersions = new HashSet<string>(StringComparer.Ordinal);
        private bool _notConnectedDismissed;
        private bool _isInputLocked;
        private string? _inputLockText;
        private bool _disposed;
        private string? _lockFeedback;
        private bool _showKeyInput;
        private bool _showOfflineInput;
        private string _keyText = string.Empty;
        private string _offlineText = string.Empty;
        private string _lockSignature = string.Empty;

        /// <param name="openLink">Mở link tải trong trình duyệt; null thì thẻ phiên bản không có nút Tải về.</param>
        public DeviceCardsViewModel(DeviceService service, IUiDispatcher dispatcher, Action<string>? openLink = null)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _openLink = openLink;
            _service.Changed += OnServiceChanged;
            Refresh();
        }

        public ObservableCollection<DeviceCardViewModel> Cards { get; } = new ObservableCollection<DeviceCardViewModel>();

        public bool HasCards => Cards.Count > 0;

        /// <summary>Ô nhập bị khoá (máy chưa kích hoạt, bị khoá, hết hạn…). Đăng xuất Claude vẫn dùng được (Đ16).</summary>
        public bool IsInputLocked
        {
            get => _isInputLocked;
            private set => SetProperty(ref _isInputLocked, value);
        }

        public string? InputLockText
        {
            get => _inputLockText;
            private set => SetProperty(ref _inputLockText, value);
        }

        public DeviceService Service => _service;

        /// <summary>Trạng thái khoá đổi (khung chat cập nhật nút Gửi).</summary>
        public event EventHandler? LockChanged;

        /// <summary>Tính lại các thẻ theo trạng thái và đồng hồ lúc này.</summary>
        public void Refresh()
        {
            if (_disposed)
            {
                return;
            }

            DeviceStatus status = _service.Status;
            bool locked = !status.CanChat;
            var cards = new List<DeviceCardViewModel>();

            if (locked)
            {
                cards.Add(LockCard(status));
            }
            else if (status.Kind == DeviceStatusKind.NotConnected)
            {
                if (!_notConnectedDismissed)
                {
                    var card = new DeviceCardViewModel(DeviceCardKind.NotConnected, DeviceTexts.NotConnectedTitle, DeviceTexts.NotConnectedText, false);
                    card.Actions = new[] { Action(DeviceTexts.Understood, DeviceTexts.Understood, () => { _notConnectedDismissed = true; Refresh(); }) };
                    cards.Add(card);
                }
            }
            else
            {
                AddActiveCards(status, cards);
            }

            Cards.Clear();
            foreach (DeviceCardViewModel card in cards.OrderBy(c => c.Kind))
            {
                Cards.Add(card);
            }

            OnPropertyChanged(nameof(HasCards));
            string? lockText = locked ? DeviceTexts.InputLockedPrefix + DeviceTexts.ShortReason(status) : null;
            bool changed = IsInputLocked != locked;
            IsInputLocked = locked;
            InputLockText = lockText;
            if (changed)
            {
                LockChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _service.Changed -= OnServiceChanged;
        }

        private void OnServiceChanged(object? sender, EventArgs e) => _dispatcher.Post(Refresh);

        private DeviceCardViewModel LockCard(DeviceStatus status)
        {
            string title;
            string text;
            bool canActivate = false;
            bool canOffline = false;
            bool canCheck = true;
            switch (status.Kind)
            {
                case DeviceStatusKind.Disabled:
                    title = DeviceTexts.DisabledTitle;
                    text = DeviceTexts.DisabledText;
                    break;
                case DeviceStatusKind.Expired:
                    title = DeviceTexts.ExpiredTitle;
                    // Thẻ chặn rõ: chữ cố định của add-in, liên hệ ghi sẵn của add-in (AddinInfo), không đọc liên hệ của Sheet.
                    text = ChatTexts.ExpiredBlocked(AddinInfo.DefaultContactInfo());
                    canOffline = true;
                    break;
                case DeviceStatusKind.ClockBehind:
                    title = DeviceTexts.ClockBehindTitle;
                    text = DeviceTexts.ClockBehindText;
                    break;
                case DeviceStatusKind.Stale:
                    title = DeviceTexts.StaleTitle;
                    text = status.FromOfflineCode
                        ? DeviceTexts.OfflineExpiredText(status.OfflineValidUntilUtc)
                        : DeviceTexts.StaleText(status.ServerTimeUtc, _service.LastFailure);
                    canOffline = true;
                    break;
                case DeviceStatusKind.NoMachineCode:
                    title = DeviceTexts.NoMachineCodeTitle;
                    text = DeviceTexts.NoMachineCodeText;
                    canCheck = false;
                    break;
                case DeviceStatusKind.Loading:
                    title = DeviceTexts.PendingTitle;
                    text = DeviceTexts.Working;
                    canCheck = false;
                    break;
                default:
                    title = DeviceTexts.PendingTitle;
                    text = status.Kind == DeviceStatusKind.InvalidData ? DeviceTexts.InvalidDataText + " " + DeviceTexts.PendingText : DeviceTexts.PendingText;
                    canActivate = true;
                    canOffline = true;
                    break;
            }

            // Thẻ khoá dựng lại mỗi lần làm mới; giữ ô đang gõ và lời báo nếu vẫn là cùng loại khoá.
            string signature = status.Kind.ToString();
            if (signature != _lockSignature)
            {
                _lockSignature = signature;
                _lockFeedback = null;
                _showKeyInput = false;
                _showOfflineInput = false;
            }

            var card = new DeviceCardViewModel(DeviceCardKind.Lock, title, text, true);
            var details = new List<string> { DeviceTexts.MachineCodeLine(_service.MachineCode) };
            if (status.Kind == DeviceStatusKind.Expired && status.ExpiredAtUtc.HasValue)
            {
                details.Insert(0, ChatTexts.ExpiredSince(status.ExpiredAtUtc.Value));
            }

            if (canActivate && status.Machine?.RequestedAtUtc != null)
            {
                details.Add(DeviceTexts.RequestedAt(status.Machine.RequestedAtUtc.Value));
            }

            card.Detail = string.Join("\n", details);
            card.Feedback = _service.IsBusy ? DeviceTexts.Working : _lockFeedback;
            card.KeyText = _keyText;
            card.OfflineText = _offlineText;
            card.ShowKeyInput = canActivate && _showKeyInput;
            card.ShowOfflineInput = canOffline && _showOfflineInput;
            card.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(DeviceCardViewModel.KeyText))
                {
                    _keyText = card.KeyText;
                }
                else if (e.PropertyName == nameof(DeviceCardViewModel.OfflineText))
                {
                    _offlineText = card.OfflineText;
                }
            };

            var actions = new List<DeviceCardAction>();
            bool idle = !_service.IsBusy;
            if (canActivate)
            {
                actions.Add(Action(DeviceTexts.RequestActivation, DeviceTexts.RequestActivationToolTip,
                    () => Run(card, _service.RequestActivationAsync(), true), () => idle));
                actions.Add(Action(DeviceTexts.EnterKey, DeviceTexts.EnterKeyToolTip, () =>
                {
                    _showKeyInput = !_showKeyInput;
                    card.ShowKeyInput = _showKeyInput;
                }));
            }

            if (canCheck)
            {
                actions.Add(Action(DeviceTexts.CheckAgain, DeviceTexts.CheckAgainToolTip, () => Run(card, _service.CheckNowAsync(), false), () => idle));
            }

            if (canOffline)
            {
                actions.Add(Action(DeviceTexts.OfflineCode, DeviceTexts.OfflineCodeToolTip, () =>
                {
                    _showOfflineInput = !_showOfflineInput;
                    card.ShowOfflineInput = _showOfflineInput;
                }));
            }

            card.Actions = actions;
            card.SubmitKeyCommand = new RelayCommand(() =>
            {
                string typed = card.KeyText;
                Run(card, _service.EnterKeyAsync(typed), false, clearKey: true);
            }, () => idle);
            card.SubmitOfflineCommand = new RelayCommand(() =>
            {
                DeviceActionResult result = _service.ApplyOfflineCode(card.OfflineText);
                if (result.Outcome == DeviceActionOutcome.Done)
                {
                    _offlineText = string.Empty;
                    _showOfflineInput = false;
                }

                _lockFeedback = DeviceTexts.ActionResult(result);
                Refresh();
            });
            return card;
        }

        private void AddActiveCards(DeviceStatus status, List<DeviceCardViewModel> cards)
        {
            _lockSignature = string.Empty;
            if (status.ExpiryWarningKey != null && status.DaysLeft.HasValue && status.Machine?.ExpiresAtUtc != null)
            {
                string key = status.ExpiryWarningKey;
                var card = new DeviceCardViewModel(DeviceCardKind.Expiring, DeviceTexts.ExpiringTitle,
                    DeviceTexts.ExpiringText(status.DaysLeft.Value, status.Machine.ExpiresAtUtc.Value), true);
                card.Actions = new[] { Action(DeviceTexts.Understood, DeviceTexts.Understood, () => _service.MarkWarningSeen(key)) };
                cards.Add(card);
            }

            if (status.UnreadMessage != null)
            {
                string id = status.UnreadMessage.Id;
                var card = new DeviceCardViewModel(DeviceCardKind.Message, DeviceTexts.MessageTitle, status.UnreadMessage.Text, false);
                card.Actions = new[] { Action(DeviceTexts.MarkRead, DeviceTexts.MarkRead, () => _service.MarkMessageRead(id)) };
                cards.Add(card);
            }

            UpdateNotice? update = status.Update;
            if (update != null && IsAlreadyRunning(update, _service.Machine.AddinVersion))
            {
                update = null;
            }

            if (update != null && (update.Kind == UpdateKind.UpdateRequired || !_laterVersions.Contains(update.Version)))
            {
                bool required = update.Kind == UpdateKind.UpdateRequired;
                var card = new DeviceCardViewModel(required ? DeviceCardKind.UpdateRequired : DeviceCardKind.Update,
                    required ? DeviceTexts.UpdateRequiredTitle : DeviceTexts.UpdateTitle, DeviceTexts.UpdateText(update), required);
                var actions = new List<DeviceCardAction>();

                // Link do add-in tự ghép từ số phiên bản; máy chủ chỉ gửi số (spec.md mục 4.3).
                string? link = update.DownloadAllowed ? DownloadLink.Build(_service.Config.ReleaseRepository, update.Version) : null;
                if (link != null && _openLink != null)
                {
                    actions.Add(Action(DeviceTexts.Download, DeviceTexts.DownloadToolTip, () => _openLink(link)));
                }
                else
                {
                    string noDownload = DeviceTexts.UpdateNoDownload(AddinInfo.DefaultContactInfo());
                    if (noDownload.Length > 0)
                    {
                        card.Detail = noDownload;
                    }
                }

                if (!required)
                {
                    string version = update.Version;
                    actions.Add(Action(DeviceTexts.Later, DeviceTexts.LaterToolTip, () =>
                    {
                        _laterVersions.Add(version);
                        Refresh();
                    }));
                }

                card.Actions = actions;
                cards.Add(card);
            }
        }

        private void Run(DeviceCardViewModel card, Task<DeviceActionResult> work, bool requestActivation, bool clearKey = false)
        {
            card.Feedback = DeviceTexts.Working;
            work.ContinueWith(t =>
            {
                DeviceActionResult result = t.Status == TaskStatus.RanToCompletion ? t.Result : new DeviceActionResult(DeviceActionOutcome.BadData);
                _dispatcher.Post(() =>
                {
                    if (clearKey && !KeepsTypedKey(result.Outcome))
                    {
                        _keyText = string.Empty;
                    }

                    // Busy: không nhớ câu "đang hỏi". Refresh tự hiện câu đó khi còn đang hỏi và bỏ khi lần hỏi kia xong; nhớ lại
                    // thì câu nằm mãi trên thẻ, khách tưởng yêu cầu của mình đã gửi.
                    _lockFeedback = result.Outcome == DeviceActionOutcome.Busy ? null : DeviceTexts.ActionResult(result, requestActivation);
                    Refresh();
                });
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Giữ key trong ô (chỉ trong bộ nhớ) khi nó sai để khách sửa, hay khi máy chủ chưa xét được nó (đang bận, không có mạng,
        /// máy chủ không trả lời, quá giới hạn, chưa dựng xong) để khách khỏi gõ lại. Không tự gửi lại: khách phải bấm.
        /// </summary>
        private static bool KeepsTypedKey(DeviceActionOutcome outcome) =>
            outcome == DeviceActionOutcome.KeyBadFormat || outcome == DeviceActionOutcome.KeyWrong || outcome == DeviceActionOutcome.Busy
            || outcome == DeviceActionOutcome.NoNetwork || outcome == DeviceActionOutcome.ServerNoAnswer
            || outcome == DeviceActionOutcome.TryLater || outcome == DeviceActionOutcome.ServerNotReady;

        /// <summary>
        /// Máy chủ đã lọc theo bản máy gửi lên (spec.md mục 4.3); add-in lọc thêm: "Có bản X" khi đang chạy X hay mới hơn, và
        /// "bản X cho máy này" khi đang chạy đúng X, thì không hiện. "Cần cập nhật" luôn hiện (máy chủ biết bản tối thiểu).
        /// </summary>
        internal static bool IsAlreadyRunning(UpdateNotice update, string running)
        {
            if (!DeviceVersion.IsValid(running))
            {
                return false;
            }

            int compare = DeviceVersion.Compare(update.Version, running);
            switch (update.Kind)
            {
                case UpdateKind.NewVersion:
                    return compare <= 0;
                case UpdateKind.VersionForThisMachine:
                    return compare == 0;
                default:
                    return false;
            }
        }

        private static DeviceCardAction Action(string text, string toolTip, Action execute, Func<bool>? canExecute = null) =>
            new DeviceCardAction(text, toolTip, new RelayCommand(execute, canExecute));
    }

    /// <summary>
    /// Bọc bên trả lời: lượt mới chỉ chạy khi máy được dùng (quyết lúc bấm Gửi theo trạng thái đã lưu và đồng hồ, không chờ
    /// mạng). Lượt đang chạy không bị cắt khi máy bị khoá giữa chừng (Đ10): chỉ lượt sau bị chặn. Lời báo là chữ của add-in.
    /// </summary>
    public sealed class DeviceGuardedChatBackend : IChatBackend
    {
        private readonly IChatBackend _inner;
        private readonly Func<string?> _blockReason;

        /// <param name="blockReason">Lý do chặn lượt mới (null: được chạy). Gọi đúng một lần mỗi lượt, trước khi gửi gì tới Claude.</param>
        public DeviceGuardedChatBackend(IChatBackend inner, Func<string?> blockReason)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _blockReason = blockReason ?? throw new ArgumentNullException(nameof(blockReason));
        }

        public string ModeDescription => _inner.ModeDescription;

        public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, System.Threading.CancellationToken cancellationToken)
        {
            string? reason;
            try
            {
                reason = _blockReason();
            }
            catch (Exception)
            {
                // Không chắc trạng thái thì không chạy (chặt hơn chứ không lỏng hơn).
                reason = DeviceTexts.InputLockedPrefix + DeviceTexts.StateUnreadable;
            }

            if (reason != null)
            {
                throw new ChatBackendException(reason);
            }

            return _inner.RunTurnAsync(request, sink, cancellationToken);
        }

        public void ResetConversation() => _inner.ResetConversation();

        /// <summary>Hàm chặn dùng trong add-in: hỏi dịch vụ thiết bị lúc lượt bắt đầu.</summary>
        public static Func<string?> For(DeviceService service) => () => DeviceTexts.TurnBlocked(service.CheckBeforeTurn());
    }
}
