using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Chat.Progress;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// View model của khung chat: danh sách tin nhắn, ô nhập, nút Gửi / Dừng, dòng trạng thái, chỗ dành cho mục
    /// "Skill vẽ". Không dính WPF hay Revit. Bên trả lời là <see cref="IChatBackend"/> (add-in: Claude Code; test: trả lời giả).
    /// </summary>
    /// <remarks>
    /// Mọi thuộc tính và danh sách tin nhắn chỉ đổi trên luồng giao diện (qua <see cref="IUiDispatcher"/>).
    /// Dòng tài khoản (giai đoạn 2): có khi truyền <see cref="IAccountService"/>; kiểm lần đầu khi khung chat hiện lên
    /// (<see cref="EnsureAccountChecked"/>), không kiểm lúc Revit khởi động. Đăng nhập / đăng xuất bị khoá khi đang trả lời.
    /// Bấm Dừng thì giao diện trở lại sẵn sàng ngay, không chờ bên trả lời; chữ tới muộn của lượt đã dừng bị bỏ qua.
    /// Lời gọi <see cref="IChatBackend.RunTurnAsync"/> không bao giờ chồng nhau: gửi câu mới ngay sau khi Dừng thì lượt
    /// mới chờ lượt cũ trả về hẳn rồi mới gọi bên trả lời (giai đoạn 2: không chạy hai claude.exe cùng một phiên).
    /// </remarks>
    public sealed partial class ChatViewModel : ObservableObject, IDisposable, ISkillChatHost
    {
        private readonly IChatBackend _backend;
        private readonly IUiDispatcher _dispatcher;
        private readonly RelayCommand _sendCommand;
        private readonly RelayCommand _stopCommand;
        private readonly RelayCommand _primaryCommand;
        private readonly RelayCommand _newConversationCommand;
        private readonly RelayCommand _toggleSkillsCommand;
        private readonly RelayCommand _openAdminSkillsCommand;
        private readonly IAccountService? _account;
        private readonly IChatPrompts? _prompts;
        private readonly RelayCommand _loginCommand;
        private readonly RelayCommand _logoutCommand;
        private readonly RelayCommand _refreshAccountCommand;
        private readonly CancellationTokenSource _accountCancellation = new CancellationTokenSource();

        private TurnSink? _turn;
        private CancellationTokenSource? _cancellation;
        private Task _backendIdle = Task.CompletedTask;
        private string _inputText = string.Empty;
        private bool _isRunning;
        private string _statusText = ChatTexts.StatusReady;
        private bool _isSkillsPanelOpen;
        private bool _disposed;
        private AccountStatus? _accountStatus;
        private string _accountText = string.Empty;
        private string? _accountDetail;
        private bool _isAccountBusy;
        private bool _accountChecked;
        private SkillsPanelViewModel? _skills;
        private DeviceCardsViewModel? _device;
        private readonly HashSet<string> _skillsUsedThisTurn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public ChatViewModel(IChatBackend backend, IUiDispatcher dispatcher, IAccountService? account = null, IChatPrompts? prompts = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _account = account;
            _setupService = account as IAccountSetupService;
            _prompts = prompts;
            _accountText = account == null ? string.Empty : AgentTexts.AccountChecking;
            _settingsPanel = new SettingsViewModel(this); // đợt cải thiện UX: bảng Cài đặt (ChatViewModel.CaiDat.cs)
            Messages.CollectionChanged += OnMessagesChangedTime; // đợt UX 3 (ý 11): trước AddWelcome (ChatViewModel.GioTin.cs)
            InitGoiY(); // đợt N8: gợi ý câu lệnh, "Làm lại câu trước", đính kèm bảng (ChatViewModel.GoiY.cs)
            InitXemTruoc(); // đợt N10: nút "Xem trước", thẻ "Sẽ làm" (ChatViewModel.XemTruoc.cs)

            _sendCommand = new RelayCommand(Send, () => CanSend || CanQueue);
            _stopCommand = new RelayCommand(Stop, () => IsRunning);
            _primaryCommand = new RelayCommand(() =>
            {
                if (IsRunning)
                {
                    Stop();
                }
                else
                {
                    Send();
                }
            }, () => IsRunning || CanSend);
            _newConversationCommand = new RelayCommand(NewConversationAsked, () => !_disposed && !IsUndoWorking);
            _toggleSkillsCommand = new RelayCommand(() => IsSkillsPanelOpen = !IsSkillsPanelOpen);
            _openAdminSkillsCommand = new RelayCommand(OpenAdminSkills);
            _loginCommand = new RelayCommand(Login, () => CanLogin);
            _logoutCommand = new RelayCommand(Logout, () => CanLogout);
            _refreshAccountCommand = new RelayCommand(() => RefreshAccount(true, true), () => CanRefreshAccount);
            _openAccountSettingsCommand = new RelayCommand(OpenAccountSettings);

            AddWelcome();
        }

        public ObservableCollection<ChatMessageViewModel> Messages { get; } = new ObservableCollection<ChatMessageViewModel>();

        /// <summary>Chữ trong ô nhập.</summary>
        public string InputText
        {
            get => _inputText;
            set
            {
                if (SetProperty(ref _inputText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(CanSend));
                    OnPropertyChanged(nameof(CanQueue));
                    OnPropertyChanged(nameof(AttachmentNote)); // feedback F2: nhắc gõ lời nhắn
                    RefreshCommands();
                    _queueCommand?.RaiseCanExecuteChanged();
                    _skills?.UpdateSuggestions(_inputText);
                }
            }
        }

        /// <summary>Đang chờ / đang hiện câu trả lời.</summary>
        public bool IsRunning
        {
            get => _isRunning;
            private set
            {
                if (SetProperty(ref _isRunning, value))
                {
                    OnPropertyChanged(nameof(CanSend));
                    OnPropertyChanged(nameof(PrimaryActionText));
                    OnPropertyChanged(nameof(PrimaryActionToolTip));
                    _undo?.SetChatBusy(value); // đợt LV1-HT: nút Hoàn tác ẩn khi đang chạy lượt
                    RaiseQueueState(); // đợt UX 2, đợt B (U1)
                    RefreshCommands();
                    RefreshAccountCommands();
                }
            }
        }

        public bool CanSend => !_disposed && !IsRunning && !IsInputLocked && !IsApprovalPending && !IsUndoWorking && !IsReadingAttachments && !string.IsNullOrWhiteSpace(InputText);

        /// <summary>Vùng thẻ quản lý thiết bị (kích hoạt, thời hạn, thông báo); null khi không gắn.</summary>
        public DeviceCardsViewModel? Device => _device;

        public bool HasDevice => _device != null;

        /// <summary>Ô nhập bị khoá vì máy chưa được dùng (quản lý thiết bị). Đăng nhập / Đăng xuất Claude không bị khoá (Đ16).</summary>
        public bool IsInputLocked => _device?.IsInputLocked ?? false;

        public string? InputLockText => _device?.InputLockText;

        /// <summary>Gắn vùng thẻ quản lý thiết bị. Khung chat đóng thì vùng này thôi nghe dịch vụ.</summary>
        public void AttachDevice(DeviceCardsViewModel device)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            device.LockChanged += (s, e) => OnInputLockChanged();
            device.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(DeviceCardsViewModel.InputLockText))
                {
                    OnPropertyChanged(nameof(InputLockText));
                }
            };
            OnPropertyChanged(nameof(Device));
            OnPropertyChanged(nameof(HasDevice));
            OnInputLockChanged();
        }

        private void OnInputLockChanged()
        {
            OnPropertyChanged(nameof(IsInputLocked));
            OnPropertyChanged(nameof(InputLockText));
            OnPropertyChanged(nameof(CanSend));
            _attachFilesCommand?.RaiseCanExecuteChanged(); // feedback F2
            RefreshCommands();
        }

        /// <summary>Chữ trên nút chính: "Gửi", hoặc "Dừng" khi đang chạy.</summary>
        public string PrimaryActionText => IsRunning ? ChatTexts.Stop : ChatTexts.Send;

        public string PrimaryActionToolTip => IsRunning ? ChatTexts.StopToolTip : ChatTexts.SendToolTip;

        /// <summary>Dòng trạng thái dưới cùng.</summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetProperty(ref _statusText, value ?? string.Empty);
        }

        /// <summary>Đợt UX nhóm D: "Đang làm 12/40" khi lệnh hàng loạt đủ lớn đang chạy; null khi không có.</summary>
        public string? ToolProgressText
        {
            get => _toolProgressText;
            private set
            {
                if (SetProperty(ref _toolProgressText, value))
                {
                    OnPropertyChanged(nameof(HasToolProgress));
                }
            }
        }

        public bool HasToolProgress => _toolProgressText != null;

        /// <summary>
        /// Đợt UX nhóm D: nối nguồn tiến độ lệnh (add-in). Mỗi lần tiến độ đổi, khung chat chỉ cập nhật một lần trên luồng giao diện
        /// (gộp các lần đổi dồn dập). Bấm Dừng báo huỷ lệnh đang chạy qua <see cref="IToolProgressFeed.RequestCancel"/>.
        /// </summary>
        public void AttachToolProgress(IToolProgressFeed feed)
        {
            if (feed == null)
            {
                throw new ArgumentNullException(nameof(feed));
            }

            _toolProgress = feed;
            feed.Changed += snapshot =>
            {
                lock (_toolProgressGate)
                {
                    _latestToolProgress = snapshot;
                    if (_toolProgressPosted)
                    {
                        return;
                    }

                    _toolProgressPosted = true;
                }

                _dispatcher.Post(ApplyToolProgress);
            };
        }

        private void ApplyToolProgress()
        {
            ToolProgressSnapshot? snapshot;
            lock (_toolProgressGate)
            {
                snapshot = _latestToolProgress;
                _toolProgressPosted = false;
            }

            if (_disposed)
            {
                return;
            }

            ToolProgressText = snapshot == null || !IsRunning
                ? null
                : snapshot.CountsSteps ? ChatTexts.ToolProgressSteps(snapshot.Done, snapshot.Total, snapshot.Label) : ChatTexts.ToolProgress(snapshot.Done, snapshot.Total);
        }

        private IToolProgressFeed? _toolProgress;
        private readonly object _toolProgressGate = new object();
        private ToolProgressSnapshot? _latestToolProgress;
        private bool _toolProgressPosted;
        private string? _toolProgressText;

        /// <summary>Mô tả chế độ đang dùng (vd "Chế độ thử: …").</summary>
        public string? ModeText => string.IsNullOrWhiteSpace(_backend.ModeDescription) ? null : _backend.ModeDescription;

        /// <summary>Mục "Skill vẽ" đang mở (giai đoạn 1 chỉ có lời giới thiệu, giai đoạn 5 làm tính năng).</summary>
        public bool IsSkillsPanelOpen
        {
            get => _isSkillsPanelOpen;
            set
            {
                if (SetProperty(ref _isSkillsPanelOpen, value))
                {
                    if (value)
                    {
                        DismissAdminCard(); // feedback F4: khách đã vào mục Skill vẽ thì thẻ gọn thôi hiện cho các skill đang chờ
                    }

                    OnPropertyChanged(nameof(ShowAdminSkillCard));
                    if (!value)
                    {
                        SyncAdminCard(); // skill tới lúc mục đang mở: đóng mục thì thẻ hiện, và được ghi nhớ
                    }

                    if (value)
                    {
                        CloseOtherPanels(ChatPanel.Skills); // đợt UX 3 (ý 3)
                    }
                }
            }
        }

        /// <summary>Nút "Xem" trên thẻ: mở mục Skill vẽ và hộp xem skill Admin đầu tiên chờ xem.</summary>
        public RelayCommand OpenAdminSkillsCommand => _openAdminSkillsCommand;

        public string SkillsHeader => ChatTexts.SkillsHeader;

        /// <summary>Lời báo khi kho Skill vẽ không mở được (không có mục <see cref="Skills"/>); hiện thay cho danh sách.</summary>
        public string SkillsPlaceholder => ChatTexts.SkillsPlaceholder;

        /// <summary>Có mục "Skill vẽ" (kho skill mở được).</summary>
        public bool HasSkills => _skills != null;

        /// <summary>Kho Skill vẽ không mở được: mục "Skill vẽ" hiện <see cref="SkillsPlaceholder"/>.</summary>
        public bool IsSkillsUnavailable => _skills == null;

        /// <summary>Enter trong ô nhập: gửi nếu được (không bao giờ dừng, để Enter không vô tình dừng câu trả lời).</summary>
        public RelayCommand SendCommand => _sendCommand;

        public RelayCommand StopCommand => _stopCommand;

        /// <summary>Nút chính: Gửi khi rảnh, Dừng khi đang chạy.</summary>
        public RelayCommand PrimaryCommand => _primaryCommand;

        public RelayCommand NewConversationCommand => _newConversationCommand;

        public RelayCommand ToggleSkillsCommand => _toggleSkillsCommand;

        /// <summary>Lượt đang chạy (để test chờ cho xong).</summary>
        internal Task CurrentTurn { get; private set; } = Task.CompletedTask;

        /// <summary>Có dòng tài khoản (khi chạy với Claude Code thật).</summary>
        public bool HasAccount => _account != null;

        /// <summary>Dòng tài khoản (vd "Đã đăng nhập bằng tài khoản Claude · Claude Code 2.1.340").</summary>
        public string AccountText
        {
            get => _accountText;
            private set
            {
                if (SetProperty(ref _accountText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(AccountToolTip));
                    NotifyAccountChanged();
                }
            }
        }

        /// <summary>Giải thích thêm cho dòng tài khoản (chú thích khi rê chuột); null nếu không có.</summary>
        public string? AccountDetail
        {
            get => _accountDetail;
            private set
            {
                if (SetProperty(ref _accountDetail, value))
                {
                    OnPropertyChanged(nameof(AccountToolTip));
                    NotifyAccountChanged();
                }
            }
        }

        /// <summary>Chú thích của dòng tài khoản: giải thích thêm nếu có, không thì chính dòng đó (dòng dài bị cắt bớt).</summary>
        public string AccountToolTip => string.IsNullOrEmpty(AccountDetail) ? AccountText : AccountText + "\n" + AccountDetail;

        /// <summary>Đang kiểm / đăng nhập / đăng xuất.</summary>
        public bool IsAccountBusy
        {
            get => _isAccountBusy;
            private set
            {
                if (SetProperty(ref _isAccountBusy, value))
                {
                    RefreshAccountCommands();
                }
            }
        }

        public bool CanLogin => _account != null && !_disposed && !IsAccountBusy && !IsRunning && (_accountStatus?.CanLogin ?? false);

        public bool CanLogout => _account != null && !_disposed && !IsAccountBusy && !IsRunning && (_accountStatus?.CanLogout ?? false);

        public bool CanRefreshAccount => _account != null && !_disposed && !IsAccountBusy;

        public RelayCommand LoginCommand => _loginCommand;

        public RelayCommand LogoutCommand => _logoutCommand;

        public RelayCommand RefreshAccountCommand => _refreshAccountCommand;

        /// <summary>Việc tài khoản đang chạy (để test chờ cho xong).</summary>
        internal Task CurrentAccountTask { get; private set; } = Task.CompletedTask;

        /// <summary>Khung chat hiện lên lần đầu: kiểm Claude Code và tài khoản một lần.</summary>
        public void EnsureAccountChecked()
        {
            NotePaneShown(); // feedback F4: lời chào và thẻ skill Admin chỉ hiện một lần
            if (_account == null || _accountChecked || _disposed)
            {
                return;
            }

            _accountChecked = true;
            RefreshAccount(false, true);
        }

        /// <summary>
        /// Kiểm lại trạng thái tài khoản. <paramref name="recheckInstallation"/>: tìm lại claude (nút Kiểm lại, sau khi
        /// cài). <paramref name="announceProblems"/>: chưa cài / lỗi thì thêm tin hệ thống có hướng dẫn.
        /// </summary>
        public void RefreshAccount(bool recheckInstallation, bool announceProblems)
        {
            IAccountService? account = _account;
            if (account == null)
            {
                return;
            }

            _accountChecked = true;
            RunAccountWork(AgentTexts.AccountChecking, async token =>
            {
                AccountStatus status = await account.GetStatusAsync(recheckInstallation, token).ConfigureAwait(false);
                // Feedback F4: chưa cài Claude Code mà chỉ mới mở khung chat thì dòng nhắc gọn (nút Đăng nhập / Mở Cài đặt) là đủ;
                // bấm "Kiểm lại" vẫn có tin hướng dẫn. Lỗi Claude Code khác vẫn báo ngay.
                string? message = announceProblems && status.Detail != null
                    && ((status.State == AccountState.NotInstalled && recheckInstallation) || status.State == AccountState.ClaudeCodeProblem)
                    ? status.Detail
                    : null;
                return new AccountActionResult(status, message ?? string.Empty, message == null);
            });
        }

        public void Login()
        {
            IAccountService? account = _account;
            if (account == null || !CanLogin)
            {
                return;
            }

            IAccountSetupService? setup = _setupService;
            if (setup == null)
            {
                // Bản dịch vụ cũ: đăng nhập bằng cửa sổ lệnh, báo như trước.
                Messages.Add(NewMessage(ChatRole.System, AgentTexts.LoginStarted));
                RunAccountWork(AgentTexts.AccountLoginWaiting, token => account.LoginAsync(token));
                return;
            }

            // Đăng nhập ẩn (đợt cải thiện UX): Claude Code tự mở trình duyệt; chưa cài thì cài ngầm trước. Tiến trình hiện ở dòng nhắc.
            _loginInProgress = true;
            var progress = new PhaseProgress(this);
            RunAccountWork(AgentTexts.AccountLoginWaiting, token => setup.LoginAsync(progress, token));
        }

        public void Logout()
        {
            IAccountService? account = _account;
            if (account == null || !CanLogout)
            {
                return;
            }

            // Không có nơi hỏi (chưa gắn IChatPrompts) thì không đăng xuất: việc không hỏi được là việc không làm (bước gộp LV1).
            if (_prompts == null
                || !_prompts.Confirm(ChatTexts.LogoutConfirmTitle, ChatTexts.LogoutConfirmMessage, ChatTexts.LogoutConfirmButton, ChatTexts.CancelButton))
            {
                return;
            }

            RunAccountWork(AgentTexts.AccountLoggingOut, token => account.LogoutAsync(token));
        }

        public void Send()
        {
            if (!_disposed && !string.IsNullOrWhiteSpace(InputText) && BlockedByApproval())
            {
                return; // đợt LV1: còn thẻ xác nhận đang mở, tin chưa gửi (ô nhập giữ nguyên)
            }

            if (!_disposed && !string.IsNullOrWhiteSpace(InputText) && BlockedByUndo())
            {
                return; // đợt LV1-HT: đang hoàn tác, tin chưa gửi (ô nhập giữ nguyên)
            }

            if (TryOpenHelpFromInput())
            {
                return; // đợt UX 2 (U6): "/giup" hay "?" mở bảng Trợ giúp, không gửi gì cho Claude
            }

            if (IsRunning)
            {
                QueueFromInput(); // đợt UX 2, đợt B (U1): Claude đang làm thì xếp tin vào hàng chờ (tối đa một tin)
                return;
            }

            if (!CanSend)
            {
                return;
            }

            string text = InputText.Trim();
            InputText = string.Empty;

            // "/mã-skill …": khung chat hiện đúng câu đã gõ, Claude nhận thêm lời dặn đọc skill đó (giai đoạn 5).
            // Đợt UX 2, đợt B (U2): khách bấm nhãn "Đang chọn" thì tin này kèm câu bối cảnh phần chọn.
            // Feedback F2: file đính kèm đi theo đúng tin này.
            StartTurn(text, WithContext(TakeSelectionContext(), _skills?.PrepareMessage(text) ?? text), null, TakeAttachments(), CaptureDocument());
        }

        /// <summary>Mục "Skill vẽ" (giai đoạn 5); null nếu không có.</summary>
        public SkillsPanelViewModel? Skills => _skills;

        /// <summary>Gắn mục "Skill vẽ". Khung chat đóng thì mục này đóng theo.</summary>
        public void AttachSkills(SkillsPanelViewModel skills)
        {
            _skills = skills ?? throw new ArgumentNullException(nameof(skills));
            skills.Attach(this);
            skills.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(SkillsPanelViewModel.AdminCardText) || e.PropertyName == nameof(SkillsPanelViewModel.HasAdminCard))
                {
                    SyncAdminCard();
                    OnPropertyChanged(nameof(ShowAdminSkillCard));
                    OnPropertyChanged(nameof(AdminSkillCardText));
                }
            };
            OnPropertyChanged(nameof(ShowAdminSkillCard));
            OnPropertyChanged(nameof(AdminSkillCardText));
            OnPropertyChanged(nameof(Skills));
            OnPropertyChanged(nameof(HasSkills));
            OnPropertyChanged(nameof(IsSkillsUnavailable));
        }

        private void OpenAdminSkills()
        {
            if (_skills == null)
            {
                return;
            }

            IsSkillsPanelOpen = true;
            if (_skills.AdminViewCommand.CanExecute(null))
            {
                _skills.AdminViewCommand.Execute(null);
            }
        }

        /// <summary>Nút "Lưu cách vẽ vừa rồi": gửi lời nhờ Claude viết nháp skill. False nếu đang bận.</summary>
        public bool SendSkillDraftRequest(string shownText, string prompt, Action<string> onAnswer)
        {
            if (_disposed || IsRunning || IsInputLocked || BlockedByApproval() || BlockedByUndo())
            {
                return false;
            }

            StartTurn(shownText, prompt, onAnswer, null, CaptureDocument());
            return true;
        }

        /// <summary>Claude vừa đọc một skill: ghi dòng "Đã dùng skill: Tên (Nhãn)" dưới câu trả lời, một lần mỗi skill mỗi lượt (đợt B: bỏ dòng cũ "Đang dùng skill vẽ").</summary>
        public void ReportSkillUsed(string skillId)
        {
            TurnSink? turn = _turn;
            if (turn == null || !_skillsUsedThisTurn.Add(skillId))
            {
                return;
            }

            AddUsedSkillFooter(turn.Answer, skillId);
        }

        /// <summary>Đợt UX 2 (U15): dòng "Đã dùng skill: Tên (Nhãn)" dưới câu trả lời; bấm tên thì mở skill để xem.</summary>
        private void AddUsedSkillFooter(ChatMessageViewModel answer, string skillId)
        {
            SkillsPanelViewModel? skills = _skills;
            string text = skills?.DescribeSkill(skillId) ?? skillId;
            answer.AddUsedSkill(new UsedSkillViewModel(text, ChatTexts.UsedSkillToolTip, () => skills?.ShowSkill(skillId)));
        }

        private void StartTurn(string text, string sent, Action<string>? onAnswer, System.Collections.Generic.IReadOnlyList<TurnAttachment>? attachments = null,
            TurnDocument? document = null)
        {
            // Chế độ "Tự động": tin xếp hàng và lượt tự làm tiếp đặt hai giá trị này ngay trước khi gọi.
            bool? auto = _sendingAuto;
            int followUps = _sendingFollowUps;
            _sendingAuto = null;
            _sendingFollowUps = 0;

            if (BlockedByApproval() || BlockedByUndo())
            {
                return; // đợt LV1: không có lượt nào bắt đầu khi thẻ xác nhận còn mở (hay đang hoàn tác), dù đường nào dẫn tới đây
            }

            sent = UndoMarkTurnStart(sent, out bool undoNoteTaken); // đợt LV1-HT: sổ bước ghi nhận lượt mới; sau khi khách Đồng ý hoàn tác, thêm câu cố định báo Claude

            HideContinueCard(); // đợt UX 2, đợt C (U12): có lượt mới thì hết "Tiếp tục việc dở"
            ClosePromptLibrary(); // đợt UX 2, đợt C (U10): gửi tin thì khối "Mẫu câu" đóng
            _skillsUsedThisTurn.Clear();
            Desk.TurnStarted(continues: followUps > 0); // feedback F3: sổ điều tự chọn của lượt
            _greeting?.ChatStarted(CurrentDocumentKey); // thôi chào ở file này
            attachments = attachments ?? Array.Empty<TurnAttachment>();
            // Lượt add-in tự gửi hiện là dòng của add-in, không phải lời khách.
            var userMessage = NewMessage(followUps > 0 ? ChatRole.System : ChatRole.User, WithAttachmentNames(text, attachments));
            userMessage.TypedText = text;
            Messages.Add(userMessage);
            var answer = NewMessage(ChatRole.Assistant, string.Empty);
            answer.IsStreaming = true;
            Messages.Add(answer);

            var cancellation = new CancellationTokenSource();
            var turn = new TurnSink(this, answer) { OnAnswer = onAnswer, Auto = onAnswer == null && HasAutoMode && (auto ?? IsAutoMode), FollowUps = followUps,
                Preview = followUps == 0 && PreviewThisTurn(), UndoNoteTaken = undoNoteTaken, Attachments = attachments, DocumentKey = CurrentDocumentKey, Document = document };
            _lastTurnDocument = document;
            ClosePreviewCard(); // đợt N10: thẻ "Sẽ làm" của lượt trước hết nghĩa khi khách gửi câu mới
            CloseCreatedCard(); // đợt UX 2, đợt B (U4): thẻ "Đã tạo" của lượt trước hết nghĩa
            _cancellation = cancellation;
            _turn = turn;
            StartElapsed(); // đợt UX 3 (ý 5): đồng hồ chạy từ đầu lượt (ChatViewModel.DongHo.cs)
            StatusText = ChatTexts.StatusRunning;
            IsRunning = true;

            Task previousBackend = _backendIdle;
            CurrentTurn = RunTurnAsync(turn, sent, previousBackend, cancellation.Token);

            // Lượt sau chờ cả lượt này lẫn mọi lượt trước (lượt này có thể bị Dừng khi còn đang chờ lượt trước).
            // Lượt trước đã xong thì không giữ lại, để chuỗi chờ không dài ra theo số lượt.
            _backendIdle = previousBackend.IsCompleted ? CurrentTurn : Task.WhenAll(previousBackend, CurrentTurn);
        }

        public void Stop()
        {
            TurnSink? turn = _turn;
            if (turn == null)
            {
                return;
            }

            // Đang trong lệnh hàng loạt: báo lệnh dừng ở điểm an toàn kế tiếp và hoàn tác nguyên lệnh (đợt UX nhóm D).
            bool cancelledTool = false;
            try
            {
                cancelledTool = _toolProgress?.RequestCancel() ?? false;
            }
            catch (Exception)
            {
                // Nguồn tiến độ hỏng không được làm Dừng hỏng.
            }

            CancelBackend();
            EndTurn(turn);
            ToolProgressText = null;
            ReturnQueuedToInput(ChatTexts.QueueDroppedAfterStop); // đợt UX 2, đợt B (U1): Dừng thì huỷ tin chờ
            DeclineApprovals(); // đợt LV1: bấm Dừng thì thẻ đang hỏi là "Không"

            if (turn.Answer.Text.Length == 0 && !turn.Answer.HasSteps)
            {
                RestoreAttachments(turn.Attachments, turn.DocumentKey); // feedback F2: dừng khi chưa có gì trả về thì giữ file để gửi lại
            }

            if (turn.Answer.Text.Length == 0)
            {
                Messages.Remove(turn.Answer);
                Messages.Add(NewMessage(ChatRole.System, cancelledTool ? ChatTexts.NoticeStoppedToolCancelled : ChatTexts.NoticeStoppedEmpty));
            }
            else
            {
                Messages.Add(NewMessage(ChatRole.System, cancelledTool ? ChatTexts.NoticeStoppedToolCancelled : ChatTexts.NoticeStopped));
            }

            if (turn.Auto)
            {
                ReportAuto(completed: false);
            }

            StatusText = ChatTexts.StatusStopped;
            ShowCreatedCardAfterTurn(); // đợt UX 2, đợt C (U4, chủ dự án chốt 15/12/2026): Dừng vẫn hiện thẻ "Đã tạo" cho các lệnh đã xong trước khi dừng
        }

        public void NewConversation()
        {
            if (_disposed || IsUndoWorking)
            {
                return; // đang hoàn tác từng bước: chờ xong (đổi cuộc trò chuyện giữa chừng làm mất thẻ xác nhận)
            }

            if (_turn != null)
            {
                CancelBackend();
                EndTurn(_turn, report: false); // cuộc này sắp bị xoá khỏi màn hình: không mở báo cáo cho nó
            }

            DeclineApprovals(); // đợt LV1
            ClearQueue(); // đợt UX 2, đợt B (U1): cuộc trò chuyện mới thì không còn tin chờ
            ClearAttachments(); // feedback F2
            DropAutoRecords(); // cuộc sắp xoá khỏi màn hình: không báo cáo
            HideContinueCard(); // đợt UX 2, đợt C (U12)
            _history?.BeforeNewConversation(); // đợt UX 2, đợt C (U16): cất cuộc đang mở vào danh sách trước khi xoá khỏi màn hình
            Messages.Clear();
            CloseCreatedCard(); // đợt UX 2, đợt B (U4)
            ClosePreviewCard(); // đợt N10
            _backend.ResetConversation();
            AddWelcome();
            StatusText = ChatTexts.StatusReady;
        }

        /// <summary>Revit đóng: huỷ lượt đang chạy, không nhận thêm gì.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ClearQueue();
            ClearAttachments(); // feedback F2
            if (_selection != null)
            {
                _selection.Changed -= OnSelectionChanged;
            }

            _undo?.Dispose(); // đợt LV1-HT: trước thẻ, để thẻ bị đóng không kéo theo Redo khi Revit đang đóng
            _approval?.Dispose(); // đợt LV1: khung chat đóng thì mọi thẻ coi như "Không"
            try
            {
                _accountCancellation.Cancel();
            }
            catch (AggregateException)
            {
                // Lỗi trong hàm đăng ký huỷ: bỏ qua.
            }

            TurnSink? turn = _turn;
            if (turn != null)
            {
                CancelBackend();
                EndTurn(turn);
            }

            OnPropertyChanged(nameof(CanSend));
            RefreshCommands();
            RefreshAccountCommands();
            _skills?.Dispose();
            _device?.Dispose();
            _greeting?.Dispose();
            ProjectPanel?.Dispose();
        }

        private async Task RunTurnAsync(TurnSink turn, string text, Task previousBackend, CancellationToken cancellationToken)
        {
            Exception? error = null;
            bool backendCalled = false;
            try
            {
                if (!previousBackend.IsCompleted)
                {
                    // Lượt trước đã bị Dừng nhưng bên trả lời chưa trả về: chờ, để hai lượt không chạy chồng nhau.
                    // Bấm Dừng lượt này trong lúc chờ thì thôi, không gọi bên trả lời nữa.
                    var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    using (cancellationToken.Register(() => stopped.TrySetResult(true)))
                    {
                        await Task.WhenAny(previousBackend, stopped.Task).ConfigureAwait(false);
                    }

                    if (cancellationToken.IsCancellationRequested)
                    {
                        RestoreUndoNote(turn); // chưa gọi bên trả lời: chưa gửi gì cho Claude
                        return;
                    }
                }

                // Chạy ngoài luồng giao diện: bên trả lời (giai đoạn 2: chạy claude.exe) không được làm đơ Revit.
                await Task.Run(() =>
                    {
                        backendCalled = true;
                        return _backend.RunTurnAsync(new ChatTurnRequest(text, turn.Preview) { Attachments = turn.Attachments, Document = turn.Document, Auto = turn.Auto, ContinuesTurn = turn.FollowUps > 0 }, turn, cancellationToken);
                    }, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Người dùng bấm Dừng: Stop() đã cập nhật giao diện. Dừng trước khi bên trả lời kịp được gọi (Task.Run bỏ việc chưa chạy): chưa gửi gì
                // cho Claude, trả câu báo hoàn tác lại (bước test gộp LV1).
                if (!backendCalled)
                {
                    RestoreUndoNote(turn);
                }

                return;
            }
            catch (Exception ex)
            {
                error = ex;
                RestoreUndoNote(turn); // lượt lỗi hay bị chặn (vd lớp quản lý thiết bị): câu báo hoàn tác chưa tới Claude, để lượt sau
            }

            _dispatcher.Post(() => FinishTurn(turn, error));
        }

        private void FinishTurn(TurnSink turn, Exception? error)
        {
            if (!ReferenceEquals(turn, _turn))
            {
                return; // Lượt đã bị dừng hoặc khung chat đã đóng.
            }

            EndTurn(turn, error == null);
            if (turn.Answer.Text.Length == 0 && !turn.Answer.HasSteps)
            {
                Messages.Remove(turn.Answer);
            }

            OnPreviewTurnFinished(turn.Preview, error == null, turn.OnAnswer != null); // đợt N10: lượt xem trước xong thì hiện thẻ "Sẽ làm"
            ShowCreatedCardAfterTurn(); // đợt UX 2, đợt B (U4)
            if (error == null)
            {
                StatusText = turn.CompletedSummary != null ? ChatTexts.StatusReadyWith(turn.CompletedSummary) : ChatTexts.StatusReady;
                if (turn.OnAnswer != null && turn.Answer.Text.Length > 0)
                {
                    turn.OnAnswer(turn.Answer.Text);
                }

                StartTurnSucceeded(); // đợt UX 2, đợt B (U9): lượt đầu xong thì thẻ "Bắt đầu" hết việc
                if (turn.Auto)
                {
                    if (TryAutoFollowUp(turn))
                    {
                        return; // báo cáo gộp cả lượt nối, đưa ra khi lượt nối xong
                    }

                    ReportAuto(completed: true);
                }

                SendQueuedAfterTurn(turn.Preview); // đợt UX 2, đợt B (U1)
                return;
            }

            ReturnQueuedToInput(ChatTexts.QueueDroppedAfterError);
            if (turn.Answer.Text.Length == 0 && !turn.Answer.HasSteps)
            {
                RestoreAttachments(turn.Attachments, turn.DocumentKey); // feedback F2: chưa có gì trả về thì giữ file để gửi lại
            }


            string message = error is ChatBackendException
                ? ChatTexts.NoticeErrorPrefix + error.Message
                : ChatTexts.NoticeUnexpectedError + DescribeUnexpected(error);
            Messages.Add(NewMessage(ChatRole.System, message, isError: true));
            StatusText = ChatTexts.StatusError;

            if (turn.Auto)
            {
                ReportAuto(completed: false);
            }

            // Lỗi do gói hoặc model: ghi nhớ gói Free và mở đúng phần Cài đặt (đợt cải thiện UX).
            if (error is ChatBackendException failure)
            {
                HandleFailureKind(failure.Kind);
                OfferContinue(failure.Kind); // đợt UX 2, đợt C (U12)
            }

            // Lỗi có thể do đăng nhập hết hạn hay Claude Code vừa bị gỡ: cập nhật dòng tài khoản (không thêm tin).
            if (error is ChatBackendException && CanRefreshAccount)
            {
                RefreshAccount(false, false);
            }
        }

        private void RunAccountWork(string busyText, Func<CancellationToken, Task<AccountActionResult>> work)
        {
            if (_account == null || _disposed || IsAccountBusy)
            {
                return;
            }

            _copyableCommand = null;
            IsAccountBusy = true;
            AccountText = busyText;
            AccountDetail = null;
            CancellationToken token = _accountCancellation.Token;
            CurrentAccountTask = Task.Run(async () =>
            {
                AccountActionResult? result = null;
                Exception? error = null;
                try
                {
                    result = await work(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                _dispatcher.Post(() => ApplyAccountResult(result, error));
            });
        }

        private void ApplyAccountResult(AccountActionResult? result, Exception? error)
        {
            if (_disposed)
            {
                return;
            }

            _loginInProgress = false;
            if (result != null)
            {
                _accountStatus = result.Status;
                _copyableCommand = result.CopyableCommand;
                AccountText = result.Status.Text;
                AccountDetail = result.Status.Detail;
                if (!string.IsNullOrEmpty(result.Message))
                {
                    Messages.Add(NewMessage(ChatRole.System, result.Message, isError: !result.Succeeded));
                }
            }
            else
            {
                _accountStatus = null;
                AccountText = AgentTexts.AccountUnknown;
                AccountDetail = null;
                string message = error is ChatBackendException
                    ? ChatTexts.NoticeErrorPrefix + error.Message
                    : ChatTexts.NoticeUnexpectedError + (error == null ? string.Empty : DescribeUnexpected(error));
                Messages.Add(NewMessage(ChatRole.System, message, isError: true));
            }

            IsAccountBusy = false;
            RefreshAccountCommands();
            NotifyAccountChanged(listMayDiffer: true);
        }

        /// <summary>
        /// Lỗi không mong muốn: tên loại lỗi và câu báo, đã che thông tin nhạy cảm và cắt ngắn (câu báo có thể chứa chữ lấy
        /// từ bên ngoài, vd đầu ra của Claude Code).
        /// </summary>
        private static string DescribeUnexpected(Exception error) =>
            error.GetType().Name + ": " + SensitiveText.Shorten(SensitiveText.Redact(error.Message));

        private void RefreshAccountCommands()
        {
            OnPropertyChanged(nameof(CanLogin));
            OnPropertyChanged(nameof(CanLogout));
            OnPropertyChanged(nameof(CanRefreshAccount));
            _loginCommand.RaiseCanExecuteChanged();
            _logoutCommand.RaiseCanExecuteChanged();
            _refreshAccountCommand.RaiseCanExecuteChanged();
            NotifyAccountChanged();
        }

        private void EndTurn(TurnSink turn, bool completedNormally = false, bool report = true)
        {
            turn.Answer.IsStreaming = false;
            turn.Answer.FinishSteps(completedNormally); // đợt UX 2, đợt B (U11)
            _turn = null;
            _cancellation = null;
            IsRunning = false;
            ToolProgressText = null;
            ClearElapsed(); // đợt UX 3 (ý 5)
            Desk.TurnEnded(showWindow: report && !_disposed); // feedback F3: hết lượt (kể cả Dừng, lỗi) thì hiện báo cáo điều tự chọn

            // Lượt vừa xong: tính lại thẻ thiết bị (hạn có thể vừa tới, lần hỏi nền có thể vừa đổi trạng thái; Đ10).
            _device?.Refresh();
        }

        private void CancelBackend()
        {
            CancellationTokenSource? cancellation = _cancellation;
            _cancellation = null;
            try
            {
                cancellation?.Cancel();
            }
            catch (AggregateException)
            {
                // Lỗi trong hàm đăng ký huỷ của bên trả lời: bỏ qua, giao diện vẫn dừng.
            }
        }

        /// <summary>Tin đầu cuộc trò chuyện: mô tả chế độ kèm dấu chấm; mô tả rỗng (bên trả lời thật) thì không có tin đầu.</summary>
        internal static string WelcomeLine(IChatBackend backend)
        {
            string mode = backend.ModeDescription;
            return string.IsNullOrWhiteSpace(mode) ? string.Empty : mode + ".";
        }

        private void AddWelcome()
        {
            string welcome = WelcomeLine(_backend);
            if (welcome.Length > 0)
            {
                Messages.Add(NewMessage(ChatRole.System, welcome));
            }
        }

        private void RefreshCommands()
        {
            _sendCommand.RaiseCanExecuteChanged();
            _stopCommand.RaiseCanExecuteChanged();
            _primaryCommand.RaiseCanExecuteChanged();
            _newConversationCommand.RaiseCanExecuteChanged();
            _continueCommand?.RaiseCanExecuteChanged(); // đợt UX 2, đợt C (U12)
            RefreshPreviewCommands(); // đợt N10
            RefreshAutoMode();
        }

        /// <summary>Nhận kết quả của một lượt từ bên trả lời (luồng bất kỳ) và chuyển về luồng giao diện.</summary>
        private sealed class TurnSink : IChatTurnSink, IUsageWarningSink, IToolStepSink
        {
            private readonly ChatViewModel _owner;

            public TurnSink(ChatViewModel owner, ChatMessageViewModel answer)
            {
                _owner = owner;
                Answer = answer;
            }

            public ChatMessageViewModel Answer { get; }

            /// <summary>Lượt này đã lấy câu báo hoàn tác (đợt LV1-HT) và chưa chắc đã gửi được; bước gộp LV1 trả lại khi lượt không gửi.</summary>
            public bool UndoNoteTaken { get; set; }

            /// <summary>Feedback F2: file đi theo tin của lượt này, và file dự án lúc gửi (để trả lại khi lượt không gửi được).</summary>
            public System.Collections.Generic.IReadOnlyList<TurnAttachment> Attachments { get; set; } = Array.Empty<TurnAttachment>();

            public string DocumentKey { get; set; } = string.Empty;

            /// <summary>File lúc bấm gửi tin của lượt này (thẻ "ghi vào file này?"); null = không biết.</summary>
            public TurnDocument? Document { get; set; }

            /// <summary>Lượt nhờ viết nháp skill: nhận câu trả lời đầy đủ khi xong (luồng giao diện).</summary>
            public Action<string>? OnAnswer { get; set; }

            /// <summary>Lượt "Tự động" (đặt khi gửi).</summary>
            public bool Auto { get; set; }

            /// <summary>Lượt thứ mấy add-in tự gửi cho cùng tin của khách (0 = tin của khách).</summary>
            public int FollowUps { get; set; }

            /// <summary>Đợt N10: lượt chạy với chế độ "Xem trước" (đặt khi gửi, không đổi trong lượt).</summary>
            public bool Preview { get; set; }

            /// <summary>Tóm tắt khi lượt xong (chỉ đọc / ghi trên luồng giao diện).</summary>
            public string? CompletedSummary { get; private set; }

            public void AppendText(string delta)
            {
                Post(() => Answer.Append(delta));
            }

            public void ReportStatus(string status)
            {
                Post(() => _owner.StatusText = status);
            }

            public void ReportNotice(string text)
            {
                Post(() =>
                {
                    int index = _owner.Messages.IndexOf(Answer);
                    var notice = _owner.NewMessage(ChatRole.System, text);
                    if (index >= 0 && Answer.Text.Length == 0)
                    {
                        _owner.Messages.Insert(index, notice);
                    }
                    else
                    {
                        _owner.Messages.Add(notice);
                    }
                });
            }

            public void ReportCompleted(string summary)
            {
                Post(() => CompletedSummary = summary);
            }

            /// <summary>Đợt UX nhóm C: Claude Code báo sắp hết hạn mức: một dòng thông báo hệ thống (bên trả lời báo nhiều nhất một lần mỗi lượt).</summary>
            public void ReportUsageWarning(UsageWarning warning)
            {
                if (warning == null)
                {
                    return;
                }

                Post(() =>
                {
                    if (_usageWarningShown)
                    {
                        return;
                    }

                    _usageWarningShown = true;
                    ReportNotice(ChatTexts.UsageWarning(warning.UsedPercent, warning.ResetsAt));
                });
            }

            private bool _usageWarningShown;

            /// <summary>Đợt UX 2, đợt B (U11): Claude bắt đầu / xong một lệnh của add-in.</summary>
            public void ReportToolStarted(string id, string displayName)
            {
                Post(() => Answer.StartStep(id, displayName));
            }

            public void ReportToolFinished(string id, bool failed)
            {
                Post(() => Answer.FinishStep(id, failed));
            }

            private void Post(Action action)
            {
                _owner._dispatcher.Post(() =>
                {
                    // Chữ tới muộn của lượt đã dừng, hoặc sau khi khung chat đóng: bỏ qua.
                    if (ReferenceEquals(_owner._turn, this))
                    {
                        action();
                    }
                });
            }
        }
    }
}
