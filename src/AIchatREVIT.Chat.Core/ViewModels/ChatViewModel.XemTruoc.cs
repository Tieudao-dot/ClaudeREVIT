using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt N10: chế độ "Xem trước".
    /// <list type="bullet">
    /// <item>Nút bật / tắt "Xem trước" cạnh nút Gửi (<see cref="IsPreviewMode"/>, mặc định <see cref="PreviewLimits.PreviewEnabledByDefault"/>),
    /// chỉ hiện khi add-in đã gắn cổng xem trước (<see cref="AttachPreview"/>): không có cổng thì không bao giờ gửi lượt xem trước, vì
    /// lệnh ghi sẽ chạy thật.</item>
    /// <item>Đang bật: mọi lượt gửi đi với <c>ChatTurnRequest.Preview</c>; thẻ nhắc hiện trên ô nhập (<see cref="ShowPreviewReminder"/>).</item>
    /// <item>Lượt xem trước xong: thẻ "Sẽ làm" liệt kê các lệnh ghi đã bị chặn (tối đa <see cref="PreviewLimits.MaxPreviewLines"/>
    /// dòng) với "Làm thật" (tắt chế độ, gửi <see cref="ChatTexts.PreviewRunMessage"/>; mọi lệnh vẫn qua cổng an toàn như thường) và
    /// "Thôi" (đóng thẻ).</item>
    /// </list>
    /// Thẻ không phải tin nhắn: không vào lịch sử, không gửi Claude.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private IChatPreviewSession? _preview;
        private bool _isPreviewMode;
        private bool _hasPreviewCard;
        private bool _previewHasSteps;
        private IReadOnlyList<string> _previewLines = new string[0];
        private string _previewMoreText = string.Empty;
        private RelayCommand? _togglePreviewCommand;
        private RelayCommand? _runPreviewCommand;
        private RelayCommand? _dismissPreviewCommand;

        /// <summary>Đã gắn cổng xem trước (add-in, test): nút "Xem trước" hiện và dùng được.</summary>
        public bool HasPreview => _preview != null;

        /// <summary>
        /// Nút "Xem trước" đang bật. Không có cổng xem trước thì luôn tắt. Đang chạy một lượt thì không đổi được (bước test N10):
        /// chế độ đặt theo lượt lúc gửi, đổi giữa lượt không đổi gì lượt đang chạy, nên bật giữa một lượt thường sẽ hiện thẻ nhắc
        /// "mô hình không đổi" trong khi lượt đó vẫn đang vẽ thật.
        /// </summary>
        public bool IsPreviewMode
        {
            get => _isPreviewMode && HasPreview;
            set
            {
                if (IsRunning && value != _isPreviewMode)
                {
                    OnPropertyChanged(nameof(IsPreviewMode)); // nút bật / tắt trở lại đúng trạng thái của lượt đang chạy
                    return;
                }

                bool wanted = value && HasPreview && !_disposed;
                if (SetProperty(ref _isPreviewMode, wanted))
                {
                    OnPropertyChanged(nameof(ShowPreviewReminder));
                }
            }
        }

        /// <summary>Nút "Xem trước" bấm được: đã gắn cổng, khung chat chưa đóng, không có lượt nào đang chạy.</summary>
        public bool CanTogglePreview => HasPreview && !_disposed && !IsRunning;

        /// <summary>Thẻ nhắc "Đang bật Xem trước" (khách không quên tắt).</summary>
        public bool ShowPreviewReminder => IsPreviewMode;

        /// <summary>Thẻ "Sẽ làm" đang hiện.</summary>
        public bool HasPreviewCard
        {
            get => _hasPreviewCard;
            private set
            {
                if (SetProperty(ref _hasPreviewCard, value))
                {
                    RefreshPreviewCommands();
                }
            }
        }

        /// <summary>Thẻ "Sẽ làm" có ít nhất một bước (không thì chỉ có câu "không định thay đổi gì" và nút Thôi).</summary>
        public bool PreviewHasSteps
        {
            get => _previewHasSteps;
            private set
            {
                if (SetProperty(ref _previewHasSteps, value))
                {
                    OnPropertyChanged(nameof(PreviewHasNoSteps));
                    RefreshPreviewCommands();
                }
            }
        }

        public bool PreviewHasNoSteps => !PreviewHasSteps;

        /// <summary>Các dòng của thẻ (đã làm phẳng ở cổng, tối đa <see cref="PreviewLimits.MaxPreviewLines"/>).</summary>
        public IReadOnlyList<string> PreviewLines
        {
            get => _previewLines;
            private set => SetProperty(ref _previewLines, value);
        }

        /// <summary>"… và N bước nữa" khi có nhiều bước hơn số dòng hiện được; rỗng nếu không.</summary>
        public string PreviewMoreText
        {
            get => _previewMoreText;
            private set
            {
                if (SetProperty(ref _previewMoreText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasPreviewMore));
                }
            }
        }

        public bool HasPreviewMore => PreviewMoreText.Length > 0;

        public RelayCommand TogglePreviewCommand => _togglePreviewCommand!;

        /// <summary>"Làm thật": tắt xem trước, gửi <see cref="ChatTexts.PreviewRunMessage"/>.</summary>
        public RelayCommand RunPreviewCommand => _runPreviewCommand!;

        /// <summary>"Thôi": đóng thẻ "Sẽ làm".</summary>
        public RelayCommand DismissPreviewCommand => _dismissPreviewCommand!;

        public bool CanRunPreview => HasPreviewCard && PreviewHasSteps && !_disposed && !IsRunning && !IsInputLocked && !IsApprovalPending;

        /// <summary>Gắn cổng xem trước (add-in: <c>SafetyServices.Preview</c>, cùng đối tượng bọc bên trả lời).</summary>
        public void AttachPreview(IChatPreviewSession preview)
        {
            _preview = preview ?? throw new ArgumentNullException(nameof(preview));
            OnPropertyChanged(nameof(HasPreview));
            OnPropertyChanged(nameof(IsPreviewMode));
            OnPropertyChanged(nameof(ShowPreviewReminder));
            RefreshPreviewCommands();
        }

        private void InitXemTruoc()
        {
            _isPreviewMode = PreviewLimits.PreviewEnabledByDefault;
            _togglePreviewCommand = new RelayCommand(() => IsPreviewMode = !IsPreviewMode, () => CanTogglePreview);
            _runPreviewCommand = new RelayCommand(RunPreview, () => CanRunPreview);
            _dismissPreviewCommand = new RelayCommand(ClosePreviewCard, () => HasPreviewCard);
        }

        /// <summary>Lượt sắp gửi có chạy ở chế độ xem trước không.</summary>
        private bool PreviewThisTurn() => IsPreviewMode;

        /// <summary>
        /// Lượt vừa xong (luồng giao diện): lượt xem trước thì lấy kế hoạch và hiện thẻ (lượt lỗi thì bỏ kế hoạch).
        /// <paramref name="skillDraft"/>: lượt "Lưu cách vẽ vừa rồi" (nhờ Claude viết nháp skill, không phải yêu cầu vẽ). Lượt đó vẫn
        /// chạy ở chế độ xem trước nếu khách đang bật (chặt hơn: lệnh ghi lỡ gọi vẫn bị chặn), nhưng không có bước nào thì không hiện
        /// thẻ "Claude không định thay đổi gì…" (bước NT).
        /// </summary>
        private void OnPreviewTurnFinished(bool preview, bool success, bool skillDraft)
        {
            IChatPreviewSession? session = _preview;
            if (!preview || session == null)
            {
                return;
            }

            IReadOnlyList<string> lines;
            try
            {
                lines = session.TakePlanLines();
            }
            catch (Exception)
            {
                lines = new string[0];
            }

            if (!success || (skillDraft && !lines.Any(l => !string.IsNullOrWhiteSpace(l))))
            {
                return;
            }

            ShowPreviewCard(lines);
        }

        private void ShowPreviewCard(IReadOnlyList<string> lines)
        {
            List<string> all = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            PreviewLines = all.Count == 0 ? (IReadOnlyList<string>)new[] { ChatTexts.PreviewCardNothing } : all.Take(PreviewLimits.MaxPreviewLines).ToList();
            PreviewMoreText = all.Count > PreviewLimits.MaxPreviewLines ? ChatTexts.PreviewMore(all.Count - PreviewLimits.MaxPreviewLines) : string.Empty;
            PreviewHasSteps = all.Count > 0;
            HasPreviewCard = true;
        }

        private void ClosePreviewCard()
        {
            HasPreviewCard = false;
            PreviewHasSteps = false;
            PreviewLines = new string[0];
            PreviewMoreText = string.Empty;
        }

        private void RunPreview()
        {
            if (!CanRunPreview)
            {
                return;
            }

            // Tắt chế độ TRƯỚC khi gửi: lượt "Làm thật" chạy như lượt thường, mọi lệnh ghi vẫn qua cổng an toàn.
            IsPreviewMode = false;
            ClosePreviewCard();
            StartTurn(ChatTexts.PreviewRunMessage, ChatTexts.PreviewRunMessage, null, null, _lastTurnDocument?.FollowUp() ?? CaptureDocument());
        }

        private void RefreshPreviewCommands()
        {
            _togglePreviewCommand?.RaiseCanExecuteChanged();
            _runPreviewCommand?.RaiseCanExecuteChanged();
            _dismissPreviewCommand?.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(CanRunPreview));
            OnPropertyChanged(nameof(CanTogglePreview));
        }
    }
}
