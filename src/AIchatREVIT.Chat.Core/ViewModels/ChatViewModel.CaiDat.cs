using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Settings;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Phần Cài đặt, dòng nhắc đăng nhập và lời chào của khung chat (đợt cải thiện UX, nhóm A và E). Tách file để không chồng lên
    /// các đợt trước: việc đăng nhập / đăng xuất vẫn ở <c>ChatViewModel.cs</c>, ở đây là phần hiện ra cho khách.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private readonly SettingsViewModel _settingsPanel;
        private readonly RelayCommand _openAccountSettingsCommand;
        private IAccountSetupService? _setupService;
        private GreetingViewModel? _greeting;
        private bool _loginInProgress;
        private string? _copyableCommand;

        /// <summary>Bảng Cài đặt (luôn có; phần Tài khoản chỉ hiện khi có dịch vụ tài khoản).</summary>
        public SettingsViewModel Settings => _settingsPanel;

        /// <summary>Thẻ lời chào ở file chưa có chat; null khi không gắn.</summary>
        public GreetingViewModel? Greeting => _greeting;

        /// <summary>Bộ chép chữ vào bộ nhớ tạm (WPF gắn khi dựng khung); null thì nút "Chép lệnh cài" không làm gì.</summary>
        public Action<string>? ClipboardWriter { get; set; }

        /// <summary>Gói tài khoản đã biết (<see cref="AccountPlan.Unknown"/> khi chưa biết hoặc chưa đăng nhập).</summary>
        public AccountPlan CurrentPlan => _accountStatus?.Plan ?? AccountPlan.Unknown;

        /// <summary>Đã đăng nhập nhưng gói không dùng được Claude Code (gói Free).</summary>
        public bool PlanNotUsable => _accountStatus?.PlanNotUsable ?? false;

        /// <summary>Lệnh để khách tự cài Claude Code khi cài ngầm không được; null khi không có.</summary>
        public string? CopyableCommand => _copyableCommand;

        /// <summary>Dịch vụ tài khoản có phần mở rộng (đăng nhập báo giai đoạn, danh sách model); null với bản cài đặt cũ.</summary>
        internal IAccountSetupService? SetupService => _setupService;

        internal CancellationToken AccountCancellationToken => _accountCancellation.Token;

        internal void PostToUi(Action action) => _dispatcher.Post(action);

        /// <summary>Mở bảng Cài đặt ở phần Tài khoản (nút trên dòng nhắc đăng nhập).</summary>
        public RelayCommand OpenAccountSettingsCommand => _openAccountSettingsCommand;

        /// <summary>
        /// Dòng nhắc ở đầu khung chat: chưa cài Claude Code, chưa đăng nhập, gói không dùng được, hoặc đang đăng nhập / chuẩn bị
        /// (khi đó là chữ tiến trình, không có nút).
        /// </summary>
        public bool ShowAccountNag => _account != null && !_disposed && !ShowStartCard && (_loginInProgress || NagState != NagKind.None); // đợt UX 2, đợt B (U9): thẻ "Bắt đầu" thay dòng nhắc này

        public string AccountNagText
        {
            get
            {
                if (_loginInProgress)
                {
                    return AccountText;
                }

                switch (NagState)
                {
                    case NagKind.NotInstalledCanInstall:
                        return ChatTexts.NagNotInstalled;
                    case NagKind.NotInstalledManual:
                        return AgentTexts.AccountNotInstalled + ". Mở Cài đặt để xem cách cài.";
                    case NagKind.LoggedOut:
                        return ChatTexts.NagLoggedOut;
                    case NagKind.PlanNotUsable:
                        return ChatTexts.NagPlanNotUsable;
                    default:
                        return string.Empty;
                }
            }
        }

        /// <summary>Có nút trên dòng nhắc (không có khi đang đăng nhập).</summary>
        public bool ShowAccountNagButton => !_loginInProgress && NagState != NagKind.None;

        /// <summary>"Đăng nhập" (chưa cài / chưa đăng nhập) hoặc "Mở Cài đặt" (gói không dùng được, cài tay).</summary>
        public string AccountNagButtonText
        {
            get
            {
                NagKind kind = NagState;
                return kind == NagKind.PlanNotUsable || kind == NagKind.NotInstalledManual ? ChatTexts.NagOpenSettings : ChatTexts.Login;
            }
        }

        public string AccountNagButtonToolTip => AccountNagButtonText == ChatTexts.Login ? ChatTexts.LoginToolTip : ChatTexts.NagOpenSettingsToolTip;

        private enum NagKind
        {
            None,
            NotInstalledCanInstall,
            NotInstalledManual,
            LoggedOut,
            PlanNotUsable,
        }

        private NagKind NagState
        {
            get
            {
                AccountStatus? status = _accountStatus;
                if (_account == null || status == null || IsAccountBusy)
                {
                    return NagKind.None;
                }

                if (status.State == AccountState.NotInstalled)
                {
                    return status.CanLogin ? NagKind.NotInstalledCanInstall : NagKind.NotInstalledManual;
                }

                if (status.State == AccountState.LoggedOut)
                {
                    return NagKind.LoggedOut;
                }

                return status.PlanNotUsable ? NagKind.PlanNotUsable : NagKind.None;
            }
        }

        /// <summary>Gắn nơi nhớ lựa chọn model / mức suy nghĩ và nơi áp vào lượt chạy sau; đọc lựa chọn đã lưu và áp ngay.</summary>
        public void AttachSettings(IChatPreferencesStore store, Action<ClaudeRunPreferences> apply) => _settingsPanel.AttachPreferences(store, apply);

        /// <summary>Đợt UX nhóm B: nối nguồn "Kiểm tra hệ thống" và "Xuất gói báo lỗi" (add-in) vào bảng Cài đặt.</summary>
        public void AttachDiagnostics(ISupportBundleHost host) => _settingsPanel.AttachDiagnostics(host);

        /// <summary>Dòng "Độ dài cuộc trò chuyện" ở Cài đặt &gt; Kiểm tra hệ thống.</summary>
        public void AttachContextUsage(System.Func<AIchatREVIT.Agent.ContextUsage?> source) => _settingsPanel.AttachContextUsage(source);

        /// <summary>Nối nguồn chữ của mục Cài đặt > Giới thiệu (liên hệ ghi sẵn ở AddinInfo, phiên bản đang cài).</summary>
        public void AttachIntro(Func<IReadOnlyList<string>> source) => _settingsPanel.AttachIntro(source);

        /// <summary>Gắn thẻ lời chào. Khung chat đóng thì thẻ thôi nghe dịch vụ thiết bị.</summary>
        public void AttachGreeting(GreetingViewModel greeting)
        {
            if (_greeting != null)
            {
                throw new InvalidOperationException("Khung chat đã có lời chào.");
            }

            _greeting = greeting ?? throw new ArgumentNullException(nameof(greeting));
            OnPropertyChanged(nameof(Greeting));
            RefreshGreetingContext();
        }

        /// <summary>Khoá của file dự án đang theo ("" khi chưa mở file nào hoặc chưa gắn lịch sử).</summary>
        private string CurrentDocumentKey => _history?.ActiveProject?.RuntimeKey ?? string.Empty;

        private bool HasConversation => Messages.Any(m => m.Role == ChatRole.User || m.Role == ChatRole.Assistant);

        /// <summary>File đang theo vừa đổi (hoặc vừa gắn thẻ): tính lại có chào hay không (file đã có chat thì không chào).</summary>
        private void RefreshGreetingContext() => _greeting?.SetContext(CurrentDocumentKey, HasConversation);

        private void OnHistoryPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatHistoryController.ActiveProject))
            {
                RefreshGreetingContext();
                SyncAttachmentDocument(); // feedback F2: đổi file dự án thì bỏ file đính kèm chưa gửi
            }
        }

        private void NotifyAccountChanged(bool listMayDiffer = false)
        {
            OnPropertyChanged(nameof(CurrentPlan));
            OnPropertyChanged(nameof(PlanNotUsable));
            OnPropertyChanged(nameof(CopyableCommand));
            OnPropertyChanged(nameof(ShowAccountNag));
            OnPropertyChanged(nameof(AccountNagText));
            OnPropertyChanged(nameof(ShowAccountNagButton));
            OnPropertyChanged(nameof(AccountNagButtonText));
            OnPropertyChanged(nameof(AccountNagButtonToolTip));
            ObserveAccountForStart(); // đợt UX 2, đợt B (U9)
            RaiseStartState();
            _settingsPanel.AccountChanged(listMayDiffer);
        }

        private void OpenAccountSettings() => _settingsPanel.Open(SettingsSection.Account);

        /// <summary>Đăng nhập báo giai đoạn (cài, chờ trình duyệt, cần dán mã) vào dòng tài khoản và khung chat.</summary>
        private sealed class PhaseProgress : IProgress<AccountPhase>
        {
            private readonly ChatViewModel _owner;

            public PhaseProgress(ChatViewModel owner)
            {
                _owner = owner;
            }

            public void Report(AccountPhase value)
            {
                _owner._dispatcher.Post(() => _owner.ApplyPhase(value));
            }
        }

        private void ApplyPhase(AccountPhase phase)
        {
            if (_disposed || !_loginInProgress)
            {
                return;
            }

            string text = AgentTexts.PhaseText(phase);
            if (text.Length > 0)
            {
                AccountText = text;
                NotifyAccountChanged();
            }

            if (phase == AccountPhase.NeedsCodePaste)
            {
                Messages.Add(NewMessage(ChatRole.System, ChatTexts.LoginPasteCodeNotice));
            }
        }

        /// <summary>Lượt báo lỗi do gói hoặc model: ghi nhớ gói Free và mở đúng phần Cài đặt.</summary>
        private void HandleFailureKind(ChatFailureKind kind)
        {
            if (kind == ChatFailureKind.PlanNotUsable)
            {
                _setupService?.NotePlanNotUsable();
                _settingsPanel.Open(SettingsSection.Account);
            }
            else if (kind == ChatFailureKind.ModelUnavailable)
            {
                _settingsPanel.Open(SettingsSection.Model);
            }
        }
    }
}
