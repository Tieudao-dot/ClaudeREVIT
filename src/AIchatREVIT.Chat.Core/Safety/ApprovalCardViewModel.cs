using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>Một nút của thẻ xác nhận.</summary>
    public sealed class ApprovalChoiceViewModel
    {
        internal ApprovalChoiceViewModel(string text, bool isDecline, Action choose)
        {
            Text = text;
            IsDecline = isDecline;
            Command = new RelayCommand(choose);
        }

        public string Text { get; }

        /// <summary>Nút "Không" (nút mặc định).</summary>
        public bool IsDecline { get; }

        public RelayCommand Command { get; }
    }

    /// <summary>
    /// Đợt LV1 (chủ dự án dặn 11/12/2026: mọi thông báo của add-in nằm trong khung chat): thẻ xác nhận của cổng an toàn. Thay hộp
    /// TaskDialog của Revit: <see cref="ApprovalBroker"/> đưa yêu cầu vào <see cref="Present"/>, thẻ hiện trong khung chat, lệnh chờ tới khi
    /// khách bấm nút. Một thẻ mỗi lúc; thẻ khác xếp hàng. Câu trả lời CHỈ đến từ <see cref="Choose"/> (nút trên thẻ do khách bấm): không
    /// có đường nào từ lệnh MCP, skill hay tin nhắn. Khung chat đóng (<see cref="Dispose"/>), Dừng, hay hết giờ thì thẻ bị gỡ và là "Không".
    /// Thẻ không phải tin nhắn: không vào lịch sử, không gửi Claude. Thẻ mới hiện ra bỏ qua mọi cú bấm trong
    /// <see cref="SafetyLimits.ApprovalIgnoreClicksFor"/> đầu (chống bấm đúp). Đợt LV1-TB: cũng là nơi hiện THÔNG BÁO của add-in (thẻ một nút
    /// "Đóng") và xác nhận của skill / lịch sử / đăng xuất, cùng kiểu, cùng hàng đợi.
    /// </summary>
    public sealed class ApprovalCardViewModel : ObservableObject, IApprovalSurface, IApprovalDismissals, IApprovalQuestions, IApprovalClosure, IDisposable
    {
        private readonly IUiDispatcher _dispatcher;
        private readonly object _gate = new object();
        private readonly object _advanceSync = new object();
        private readonly List<Pending> _queue = new List<Pending>();
        private Pending? _active;
        private bool _disposed;
        private bool _isOpen;
        private bool _inChatPane;
        private bool _isQuestion;
        private string _title = string.Empty;
        private string _instruction = string.Empty;
        private string _content = string.Empty;
        private IReadOnlyList<string> _lines = new string[0];
        private IReadOnlyList<ApprovalChoiceViewModel> _choices = new ApprovalChoiceViewModel[0];
        private string? _checkBoxText;
        private string _hint = ChatTexts.ApprovalHint;
        private bool _isChecked;
        private bool _showReminder;
        private int _morePending;
        private readonly TimeSpan _ignoreClicksFor;
        private readonly Func<TimeSpan> _clock;
        private TimeSpan _shownAt;
        private IReadOnlyList<long> _showIds = new long[0];
        private string? _showDocumentKey;
        private string? _showFeedback;
        private readonly RelayCommand _showElementsCommand;

        /// <param name="dispatcher">Luồng giao diện.</param>
        /// <param name="ignoreClicksFor">Thẻ mới hiện ra bỏ qua mọi cú bấm trong khoảng này (chống bấm đúp); mặc định
        /// <see cref="SafetyLimits.ApprovalIgnoreClicksFor"/>. Chỉ test truyền giá trị khác.</param>
        /// <param name="clock">Đồng hồ đơn điệu (test truyền đồng hồ giả); mặc định đồng hồ của hệ điều hành.</param>
        public ApprovalCardViewModel(IUiDispatcher dispatcher, TimeSpan? ignoreClicksFor = null, Func<TimeSpan>? clock = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _ignoreClicksFor = ignoreClicksFor ?? SafetyLimits.ApprovalIgnoreClicksFor;
            if (_ignoreClicksFor < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(ignoreClicksFor));
            }

            _clock = clock ?? MonotonicNow;
            _showElementsCommand = new RelayCommand(ShowElements, () => CanShowElements);
        }

        /// <summary>
        /// Đợt UX 2 (U3): nơi chọn và phóng tới phần tử trong Revit cho nút "Cho tôi xem" (add-in cài; test cài bản giả). Không có thì thẻ không
        /// có nút. Nút không trả lời thẻ và không ghi mô hình: khách vẫn phải bấm Đồng ý / Không.
        /// </summary>
        public IElementViewer? ElementViewer
        {
            get => _viewer;
            set
            {
                _viewer = value;
                OnPropertyChanged(nameof(CanShowElements));
                _showElementsCommand.RaiseCanExecuteChanged();
            }
        }

        private IElementViewer? _viewer;

        /// <summary>Thẻ đang hiện có danh sách phần tử để xem và có nơi để xem.</summary>
        public bool CanShowElements => IsOpen && _showIds.Count > 0 && _viewer != null;

        public RelayCommand ShowElementsCommand => _showElementsCommand;

        public string ShowElementsText => ChatTexts.ShowElementsButton;

        public string ShowElementsToolTip => ChatTexts.ShowElementsToolTip;

        /// <summary>Kết quả lần bấm "Cho tôi xem" gần nhất của thẻ này ("Đã chọn 12 phần tử…"), rỗng nếu chưa bấm.</summary>
        public string? ShowFeedback
        {
            get => _showFeedback;
            private set
            {
                if (SetProperty(ref _showFeedback, value))
                {
                    OnPropertyChanged(nameof(HasShowFeedback));
                }
            }
        }

        public bool HasShowFeedback => !string.IsNullOrEmpty(_showFeedback);

        private void ShowElements()
        {
            IElementViewer? viewer = ElementViewer;
            IReadOnlyList<long> ids = _showIds;
            if (!CanShowElements || viewer == null)
            {
                return;
            }

            int total = ids.Count;
            IReadOnlyList<long> asked = total > ToolLimits.ShowElementsMax ? ids.Take(ToolLimits.ShowElementsMax).ToList() : ids;
            ElementViewResult result;
            try
            {
                result = string.Equals(viewer.DocumentKey, _showDocumentKey, StringComparison.Ordinal) ? viewer.Show(asked) : ElementViewResult.OtherFile();
            }
            catch (Exception)
            {
                result = ElementViewResult.Failure(); // chọn phần tử không bao giờ làm hỏng thẻ
            }

            ShowFeedback = ChatTexts.ShowElementsResult(result, total);
        }

        private string? ViewerDocumentKey()
        {
            try
            {
                return ElementViewer?.DocumentKey;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void RefreshShow(IReadOnlyList<long> ids, string? documentKey = null)
        {
            _showIds = ids;
            _showDocumentKey = documentKey;
            ShowFeedback = null;
            OnPropertyChanged(nameof(CanShowElements));
            _showElementsCommand.RaiseCanExecuteChanged();
        }

        private static TimeSpan MonotonicNow() => TimeSpan.FromSeconds(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

        /// <summary>Một thẻ vừa hiện ra (kể cả thẻ kế tiếp trong hàng), trên luồng giao diện; để cửa sổ thẻ báo tiếng và nháy.</summary>
        public event EventHandler<ApprovalRequest>? CardShown;

        /// <summary>Khách vừa thử làm việc khác lúc thẻ còn mở (mỗi lần một sự kiện).</summary>
        public event EventHandler? Nudged;

        /// <summary>
        /// Không hiện được cửa sổ thẻ: mọi thẻ của cửa sổ (đang hiện và đang chờ) là "Không". Thẻ của khung chat (hoàn tác) không dính
        /// cửa sổ nên còn nguyên, chờ khách bấm.
        /// </summary>
        internal void DeclineWindowCards(CardEnd end = CardEnd.WindowFailed) => Decline(p => !p.Request.InChatPane, end);

        /// <summary>Đang hiện một tin báo và không thẻ nào khác chờ.</summary>
        internal bool ShowingOnlyNotice
        {
            get
            {
                lock (_gate)
                {
                    return _active != null && _active.Request.IsNotice && !_queue.Any(p => !p.Done);
                }
            }
        }

        /// <summary>Có một thẻ đang hiện chờ khách (luồng giao diện).</summary>
        public bool IsOpen
        {
            get => _isOpen;
            private set => SetProperty(ref _isOpen, value);
        }

        /// <summary>Thẻ đang mở thuộc khung chat (thẻ hoàn tác, <see cref="ApprovalRequest.InChatPane"/>).</summary>
        public bool ShowsInPane => IsOpen && _inChatPane;

        /// <summary>Thẻ đang mở thuộc cửa sổ thẻ (mọi thẻ còn lại).</summary>
        public bool ShowsInWindow => IsOpen && !_inChatPane;

        /// <summary>
        /// Thẻ đang mở ở cửa sổ thẻ là câu hỏi của trợ lý: cửa sổ ghi nhãn <see cref="ChatTexts.QuestionCardLabel"/>. Chỉ theo
        /// <see cref="ApprovalRequest.IsQuestion"/> do mã add-in đặt, không theo chữ nào trên thẻ.
        /// </summary>
        public bool ShowsQuestionLabel => ShowsInWindow && _isQuestion;

        /// <summary>Tên khung thẻ cho trình đọc màn hình: câu hỏi của trợ lý không được gọi là "Thẻ xác nhận".</summary>
        public string CardName => ShowsQuestionLabel ? ChatTexts.QuestionCardLabel : ChatTexts.ApprovalCardName;

        /// <summary>Dòng "tin của bạn chưa được gửi", chỉ đúng chỗ thẻ đang ở.</summary>
        public string ReminderText => _inChatPane ? ChatTexts.ApprovalFinishFirstInPane : ChatTexts.ApprovalFinishFirst;

        private void NotifyPlace()
        {
            OnPropertyChanged(nameof(ShowsInPane));
            OnPropertyChanged(nameof(ShowsInWindow));
            OnPropertyChanged(nameof(ShowsQuestionLabel));
            OnPropertyChanged(nameof(CardName));
            OnPropertyChanged(nameof(ReminderText));
        }

        public string Title
        {
            get => _title;
            private set => SetProperty(ref _title, value);
        }

        /// <summary>Câu hỏi chính (chữ đậm).</summary>
        public string Instruction
        {
            get => _instruction;
            private set => SetProperty(ref _instruction, value);
        }

        /// <summary>Phần giải thích, kết thúc bằng câu hỏi.</summary>
        public string Content
        {
            get => _content;
            private set => SetProperty(ref _content, value);
        }

        /// <summary>Danh sách kế hoạch ("24 tường", "3 sàn"…), rỗng với thẻ thường.</summary>
        public IReadOnlyList<string> Lines
        {
            get => _lines;
            private set
            {
                if (SetProperty(ref _lines, value))
                {
                    OnPropertyChanged(nameof(HasLines));
                }
            }
        }

        public bool HasLines => _lines.Count > 0;

        public IReadOnlyList<ApprovalChoiceViewModel> Choices
        {
            get => _choices;
            private set => SetProperty(ref _choices, value);
        }

        /// <summary>Chữ ô tích kèm theo (vd "Tắt hẳn…"), hoặc null.</summary>
        public string? CheckBoxText
        {
            get => _checkBoxText;
            private set
            {
                if (SetProperty(ref _checkBoxText, value))
                {
                    OnPropertyChanged(nameof(HasCheckBox));
                }
            }
        }

        public bool HasCheckBox => _checkBoxText != null;

        /// <summary>Dòng nhắc dưới các nút (mặc định <see cref="ChatTexts.ApprovalHint"/>; thẻ hoàn tác có dòng riêng).</summary>
        public string Hint
        {
            get => _hint;
            private set => SetProperty(ref _hint, value);
        }

        public bool IsChecked
        {
            get => _isChecked;
            set => SetProperty(ref _isChecked, value);
        }

        /// <summary>Hiện dòng "tin của bạn chưa được gửi" (khách vừa thử gửi tin lúc thẻ còn mở).</summary>
        public bool ShowReminder
        {
            get => _showReminder;
            private set => SetProperty(ref _showReminder, value);
        }

        /// <summary>"Còn N thẻ nữa đang chờ" (rỗng nếu không có thẻ chờ).</summary>
        public string MorePendingText => _morePending == 0 ? string.Empty : ChatTexts.ApprovalMorePending(_morePending);

        public bool HasMorePending => _morePending > 0;

        /// <summary>Còn thẻ nào chưa xong (đang hiện hoặc đang chờ). Đọc được từ luồng bất kỳ.</summary>
        public bool HasPendingCard => PendingCount > 0;

        /// <summary>Số thẻ (đang hiện + đang chờ); để test đọc.</summary>
        public int PendingCount
        {
            get
            {
                lock (_gate)
                {
                    return _queue.Count(p => !p.Done) + (_active != null && !_active.Done ? 1 : 0);
                }
            }
        }

        /// <summary>Khách thử gửi tin lúc thẻ còn mở: nhắc hoàn thành thẻ trước (tin đó không được gửi).</summary>
        public void Nudge()
        {
            if (IsOpen)
            {
                ShowReminder = true;
                Nudged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <inheritdoc />
        public Task? PendingQuestions()
        {
            lock (_gate)
            {
                Task[] questions = _queue.Concat(_active == null ? Enumerable.Empty<Pending>() : new[] { _active })
                    .Where(p => p.Request.IsQuestion && !p.Done)
                    .Select(p => (Task)p.Completion.Task)
                    .ToArray();
                return questions.Length == 0 ? null : Task.WhenAll(questions);
            }
        }

        /// <inheritdoc />
        public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            // Id trên thẻ thuộc file đang xem lúc lệnh đưa thẻ ra (cổng vừa kiểm đúng file), không phải lúc khách bấm nút.
            var pending = new Pending(request) { ShowDocumentKey = request.ShowElementIds.Count > 0 ? ViewerDocumentKey() : null };
            lock (_gate)
            {
                if (_disposed)
                {
                    return null;
                }

                InsertByPriority(pending);
            }

            if (cancel.CanBeCanceled)
            {
                pending.Registration = cancel.Register(() => Resolve(pending, ApprovalResponse.Ended(CardEnd.Cancelled), afterResolve: true));
            }

            _dispatcher.Post(Advance);
            return pending.Completion.Task;
        }

        /// <summary>
        /// Thẻ hỏi đứng trước mọi thẻ báo tin trong hàng đợi (giữ thứ tự đến trước đi trước trong từng loại): thẻ báo tin không có hạn giờ nên
        /// không được để thẻ hỏi (có hạn giờ) nằm sau nó. Gọi trong <c>_gate</c>.
        /// </summary>
        private void InsertByPriority(Pending pending)
        {
            if (pending.Request.IsNotice)
            {
                _queue.Add(pending);
                return;
            }

            int at = _queue.FindIndex(p => p.Request.IsNotice && !p.Done);
            if (at < 0)
            {
                _queue.Add(pending);
            }
            else
            {
                _queue.Insert(at, pending);
            }
        }

        /// <summary>
        /// Phím Esc trên khung chat: chọn nút "Không" / "Đóng" của thẻ đang hiện (không tính ô tích). Không bao giờ là "Đồng ý". Không có thẻ thì
        /// không làm gì. Không bị chặn bởi khoảng bỏ qua cú bấm (bấm Esc là từ chối, luôn an toàn).
        /// </summary>
        public bool Dismiss()
        {
            Pending? active;
            lock (_gate)
            {
                active = _active;
            }

            if (active == null || active.Done)
            {
                return false;
            }

            Resolve(active, new ApprovalResponse(active.Request.DeclineIndex, false, CardEnd.EscapeOrClose), afterResolve: false);
            Advance();
            return true;
        }

        /// <summary>Khách bấm nút số <paramref name="index"/> của thẻ đang hiện (luồng giao diện).</summary>
        public void Choose(int index)
        {
            Pending? active;
            lock (_gate)
            {
                active = _active;
            }

            if (active == null || active.Done || index < 0 || index >= active.Request.Choices.Count)
            {
                return;
            }

            // Chống bấm đúp: thẻ vừa hiện ra chưa nhận cú bấm nào (cú bấm thứ hai của "Đồng ý" trước đó không được rơi vào thẻ này).
            if (_clock() - _shownAt < _ignoreClicksFor)
            {
                return;
            }

            Resolve(active, new ApprovalResponse(index, IsChecked && active.Request.CheckBoxText != null), afterResolve: false);
            Advance();
        }

        /// <summary>
        /// Nút trên thẻ <paramref name="pending"/> được bấm. Chỉ trả lời đúng thẻ đó: một cú bấm muộn trên nút của thẻ cũ (thẻ đã hết giờ hay đã
        /// bị gỡ, nay thẻ khác đang hiện) không được trả lời thay cho thẻ mới.
        /// </summary>
        private void ChooseFor(Pending pending, int index)
        {
            bool isActive;
            lock (_gate)
            {
                isActive = ReferenceEquals(_active, pending);
            }

            if (isActive)
            {
                Choose(index);
            }
        }

        private int _declinedAll;

        /// <summary>Số lần <see cref="DeclineAll"/> đã gọi (<see cref="ApprovalBroker"/> đọc cho câu hỏi còn xếp hàng).</summary>
        public int DeclinedAllCount => Volatile.Read(ref _declinedAll);

        /// <summary>Mọi thẻ (đang hiện và đang chờ) coi như "Không" và biến mất: nút Dừng, cuộc trò chuyện mới, khung chat đóng.</summary>
        public void DeclineAll()
        {
            // Chỉ "gạt mọi thẻ" mới đếm: câu hỏi còn xếp hàng (chưa lên thẻ) cũng thành "Không". DeclineWindowCards thì không đếm.
            Interlocked.Increment(ref _declinedAll);
            Decline(p => true, IsClosed ? CardEnd.SurfaceClosed : CardEnd.StopOrNewChat);
        }

        /// <inheritdoc />
        public bool IsClosed
        {
            get
            {
                lock (_gate)
                {
                    return _disposed;
                }
            }
        }

        private void Decline(Func<Pending, bool> which, CardEnd end)
        {
            List<Pending> all;
            lock (_gate)
            {
                all = _queue.ToList();
                if (_active != null)
                {
                    all.Add(_active);
                }
            }

            foreach (Pending p in all.Where(which))
            {
                Resolve(p, ApprovalResponse.Ended(end), afterResolve: false);
            }

            _dispatcher.Post(Advance);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            DeclineAll();
        }

        private bool Resolve(Pending pending, ApprovalResponse response, bool afterResolve)
        {
            lock (_gate)
            {
                if (pending.Done)
                {
                    return false;
                }

                pending.Done = true;
            }

            pending.Registration?.Dispose();
            pending.Completion.TrySetResult(response);
            if (afterResolve)
            {
                _dispatcher.Post(Advance);
            }

            return true;
        }

        /// <summary>Luồng giao diện: dọn thẻ đã xong, hiện thẻ kế tiếp nếu có.</summary>
        private void Advance()
        {
            // Một lượt dọn / hiện thẻ chạy trọn vẹn (khoá riêng, vào lại được trên cùng luồng): hai lượt chạy lẫn nhau từng làm lượt dọn
            // (Clear) xoá giao diện của thẻ vừa hiện (Show). Trên Revit thật mọi lượt đều ở luồng giao diện nên không xảy ra.
            lock (_advanceSync)
            {
                AdvanceCore();
            }
        }

        private void AdvanceCore()
        {
            Pending? next = null;
            int more = 0;
            lock (_gate)
            {
                if (_active != null && _active.Done)
                {
                    _active = null;
                }

                _queue.RemoveAll(p => p.Done);
                if (_active != null && _active.Request.IsNotice && _queue.Count > 0 && !_queue[0].Request.IsNotice)
                {
                    // Thẻ hỏi chen lên thẻ báo tin đang hiện: thẻ báo tin về đầu các thẻ báo tin trong hàng, hiện lại sau.
                    int firstNotice = _queue.FindIndex(p => p.Request.IsNotice);
                    _queue.Insert(firstNotice < 0 ? _queue.Count : firstNotice, _active);
                    _active = null;
                }

                if (_active == null && _queue.Count > 0)
                {
                    next = _queue[0];
                    _queue.RemoveAt(0);
                    _active = next;
                }

                more = _queue.Count;
            }

            if (next != null)
            {
                Show(next);
            }
            else if (_active == null)
            {
                Clear();
            }

            if (_morePending != more)
            {
                _morePending = more;
                OnPropertyChanged(nameof(MorePendingText));
                OnPropertyChanged(nameof(HasMorePending));
            }
        }

        private void Show(Pending pending)
        {
            ApprovalRequest r = pending.Request;
            _inChatPane = r.InChatPane; // trước IsOpen: ai nghe IsOpen phải thấy đúng chỗ của thẻ
            _isQuestion = r.IsQuestion;
            Title = r.Title;
            Instruction = r.Instruction;
            Content = r.Content;
            Lines = r.Lines.ToList();
            CheckBoxText = r.CheckBoxText;
            Hint = r.Hint ?? ChatTexts.ApprovalHint;
            IsChecked = false;
            ShowReminder = false;
            var choices = new List<ApprovalChoiceViewModel>();
            for (int i = 0; i < r.Choices.Count; i++)
            {
                int index = i;
                choices.Add(new ApprovalChoiceViewModel(r.Choices[i], i == r.DeclineIndex, () => ChooseFor(pending, index)));
            }

            Choices = choices;
            _shownAt = _clock();
            IsOpen = true;
            NotifyPlace(); // thẻ thay thẻ: IsOpen không đổi mà chỗ có thể đổi
            RefreshShow(r.ShowElementIds, pending.ShowDocumentKey);
            try
            {
                CardShown?.Invoke(this, r);
            }
            catch (Exception)
            {
                // Tiếng báo hay cửa sổ lỗi không được làm hỏng thẻ (cửa sổ tự từ chối thẻ khi không hiện được).
            }
        }

        private void Clear()
        {
            IsOpen = false;
            _inChatPane = false;
            _isQuestion = false;
            NotifyPlace();
            ShowReminder = false;
            IsChecked = false;
            Lines = new string[0];
            Choices = new ApprovalChoiceViewModel[0];
            CheckBoxText = null;
            Hint = ChatTexts.ApprovalHint;
            Title = string.Empty;
            Instruction = string.Empty;
            Content = string.Empty;
            RefreshShow(new long[0]);
        }

        private sealed class Pending
        {
            public Pending(ApprovalRequest request)
            {
                Request = request;
            }

            public ApprovalRequest Request { get; }

            /// <summary>File đang xem lúc thẻ được đưa ra, chỉ có với thẻ mang id phần tử.</summary>
            public string? ShowDocumentKey { get; set; }

            public TaskCompletionSource<ApprovalResponse> Completion { get; } =
                new TaskCompletionSource<ApprovalResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

            public bool Done { get; set; }

            public CancellationTokenRegistration? Registration { get; set; }
        }
    }
}
