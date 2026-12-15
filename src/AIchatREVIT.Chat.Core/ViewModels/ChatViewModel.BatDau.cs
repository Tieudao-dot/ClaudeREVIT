using System;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Settings;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 2, đợt B (U9): thẻ "Bắt đầu" ba bước thay các dòng nhắc rải rác cho khách mới: ① đồng ý dữ liệu (đã xong, vì chưa đồng ý thì khung chat bị
    /// màn hình lần chạy đầu che), ② cài và đăng nhập Claude, ③ thử một câu chỉ đọc. Mỗi lúc chỉ MỘT nút lớn. Thẻ chỉ hiện cho máy từng được thấy
    /// là chưa cài / chưa đăng nhập Claude (trạng thái nhớ ở <see cref="IGettingStartedStore"/>), nên khách đã dùng được từ trước không thấy gì mới. Khi thẻ
    /// hiện, dòng nhắc đăng nhập cũ ở đầu khung chat ẩn đi (cùng một việc, một nút). Mọi nút làm đúng việc của nút có sẵn (Đăng nhập, Mở Cài đặt, Gửi);
    /// câu thử đi qua <see cref="Send"/> như tin thường nên thẻ xác nhận, cổng an toàn vẫn áp dụng (câu thử chỉ đọc).
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private IGettingStartedStore? _startStore;
        private GettingStartedState _startState = GettingStartedState.Unknown;
        private RelayCommand? _startActionCommand;
        private RelayCommand? _startTryCommand;
        private RelayCommand? _startDismissCommand;

        /// <summary>Gắn nơi nhớ trạng thái thẻ "Bắt đầu" (add-in thật). Không gắn thì không có thẻ.</summary>
        public void AttachGettingStarted(IGettingStartedStore store)
        {
            _startStore = store ?? throw new ArgumentNullException(nameof(store));
            try
            {
                _startState = store.Load();
            }
            catch (Exception)
            {
                _startState = GettingStartedState.Unknown;
            }

            ObserveAccountForStart();
            RaiseStartState();
        }

        /// <summary>Hiện thẻ "Bắt đầu".</summary>
        public bool ShowStartCard => !_disposed && _account != null && _startStore != null && _startState == GettingStartedState.Pending;

        public string StartTitle => ChatTexts.StartTitle;

        /// <summary>Bước ② xong: đã cài, đã đăng nhập, gói dùng được.</summary>
        public bool StartAccountDone => _accountStatus != null && _accountStatus.State == AccountState.LoggedIn && !_accountStatus.PlanNotUsable;

        public string StartConsentLine => StartMark(done: true, current: false) + ChatTexts.StartStepConsent;

        public string StartAccountLine => StartMark(StartAccountDone, !StartAccountDone) + ChatTexts.StartStepAccount;

        public string StartTryLine => StartMark(false, StartAccountDone) + ChatTexts.StartStepTry;

        public bool ShowStartPlanNote => ShowStartCard && !StartAccountDone;

        public string StartPlanNote => ChatTexts.StartPlanNote;

        /// <summary>Nút lớn của bước ② (chưa xong và không đang làm).</summary>
        public bool ShowStartAction => ShowStartCard && !StartAccountDone && !IsAccountBusy && !_loginInProgress && NagState != NagKind.None;

        public string StartActionText
        {
            get
            {
                switch (NagState)
                {
                    case NagKind.NotInstalledCanInstall:
                        return ChatTexts.StartInstallButton;
                    case NagKind.LoggedOut:
                        return ChatTexts.StartLoginButton;
                    default:
                        return ChatTexts.StartOpenSettingsButton;
                }
            }
        }

        /// <summary>Đang cài / đăng nhập: chữ tiến trình thay cho nút.</summary>
        public bool ShowStartBusy => ShowStartCard && !StartAccountDone && (IsAccountBusy || _loginInProgress);

        public string StartBusyText => _loginInProgress || IsAccountBusy ? (string.IsNullOrEmpty(AccountText) ? ChatTexts.StartBusy : AccountText) : string.Empty;

        /// <summary>Nút lớn của bước ③ (bước ② đã xong).</summary>
        public bool ShowStartTry => ShowStartCard && StartAccountDone;

        public RelayCommand StartActionCommand => _startActionCommand ?? (_startActionCommand = new RelayCommand(StartAction));

        public RelayCommand StartTryCommand => _startTryCommand ?? (_startTryCommand = new RelayCommand(StartTry, () => ShowStartTry && CanSendNow()));

        public RelayCommand StartDismissCommand => _startDismissCommand ?? (_startDismissCommand = new RelayCommand(DismissStart));

        private static string StartMark(bool done, bool current) => done ? "✓ " : current ? "▸ " : "○ ";

        private bool CanSendNow() => !_disposed && !IsRunning && !IsInputLocked && !IsApprovalPending && !IsUndoWorking;

        private void StartAction()
        {
            switch (NagState)
            {
                case NagKind.NotInstalledCanInstall:
                case NagKind.LoggedOut:
                    Login();
                    break;
                case NagKind.NotInstalledManual:
                case NagKind.PlanNotUsable:
                    OpenAccountSettings();
                    break;
            }
        }

        /// <summary>Bước ③: điền câu thử chỉ đọc vào ô nhập và gửi như tin thường (khách vẫn thấy câu trong cuộc trò chuyện).</summary>
        private void StartTry()
        {
            if (!ShowStartTry || !CanSendNow())
            {
                return;
            }

            string draft = InputText; // chữ khách đang gõ dở không được mất
            InputText = ChatTexts.StartTrySentence;
            Send();
            if (!string.IsNullOrWhiteSpace(draft) && string.Equals(InputText, ChatTexts.StartTrySentence, StringComparison.Ordinal))
            {
                InputText = draft; // câu thử chưa gửi đi được (bị chặn): trả lại chữ cũ
            }
            else if (!string.IsNullOrWhiteSpace(draft) && InputText.Length == 0)
            {
                InputText = draft; // câu thử đã gửi: khách tiếp tục với chữ đang gõ dở
            }
        }

        private void DismissStart() => SetStartState(GettingStartedState.Done);

        /// <summary>Gọi mỗi khi trạng thái tài khoản đổi: thấy máy cần thiết lập (chưa cài, chưa đăng nhập, gói không dùng được) thì bật thẻ.</summary>
        private void ObserveAccountForStart()
        {
            if (_startStore == null || _startState != GettingStartedState.Unknown)
            {
                return;
            }

            if (NagState != NagKind.None)
            {
                SetStartState(GettingStartedState.Pending);
            }
        }

        /// <summary>Lượt chat đầu tiên xong bình thường: bước ③ xong, thẻ biến mất.</summary>
        private void StartTurnSucceeded()
        {
            if (_startState == GettingStartedState.Pending && StartAccountDone)
            {
                SetStartState(GettingStartedState.Done);
            }
        }

        private void SetStartState(GettingStartedState state)
        {
            if (_startState == state)
            {
                return;
            }

            _startState = state;
            try
            {
                _startStore?.Save(state);
            }
            catch (Exception)
            {
                // Không ghi được: thẻ chỉ nhớ tới khi đóng Revit.
            }

            RaiseStartState();
            OnPropertyChanged(nameof(ShowAccountNag));
        }

        private void RaiseStartState()
        {
            OnPropertyChanged(nameof(ShowStartCard));
            OnPropertyChanged(nameof(StartAccountDone));
            OnPropertyChanged(nameof(StartAccountLine));
            OnPropertyChanged(nameof(StartTryLine));
            OnPropertyChanged(nameof(ShowStartPlanNote));
            OnPropertyChanged(nameof(ShowStartAction));
            OnPropertyChanged(nameof(StartActionText));
            OnPropertyChanged(nameof(ShowStartBusy));
            OnPropertyChanged(nameof(StartBusyText));
            OnPropertyChanged(nameof(ShowStartTry));
            _startTryCommand?.RaiseCanExecuteChanged();
        }
    }
}
