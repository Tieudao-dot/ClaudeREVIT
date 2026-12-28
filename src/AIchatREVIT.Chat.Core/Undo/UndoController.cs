using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Undo
{
    /// <summary>Giai đoạn của nút Hoàn tác.</summary>
    public enum UndoPhase
    {
        /// <summary>Không có gì đang làm.</summary>
        Idle,

        /// <summary>Đang tự bấm Undo (hoặc Redo) từng bước.</summary>
        Working,

        /// <summary>Đã lùi xong, thẻ "Đồng ý / Hủy hoàn tác" đang chờ khách.</summary>
        Confirm,

        /// <summary>Khách bấm Đồng ý: giữ trạng thái đã lùi, nút Hoàn tác tắt cho tới việc kế tiếp.</summary>
        Done,
    }

    /// <summary>
    /// Nút Hoàn tác của khung chat (đợt LV1-HT, chủ dự án chốt 11/12/2026): dùng Undo / Redo THẬT của Revit (qua <see cref="IUndoEnvironment"/>) kèm "sổ
    /// bước" (<see cref="UndoLedger"/>). Khách bấm Hoàn tác thì add-in lùi hết các bước của lượt chat vừa xong, rồi hiện thẻ ngay trong khung chat:
    /// <b>Đồng ý</b> (giữ trạng thái đã lùi, nút Hoàn tác tắt) hoặc <b>Hủy hoàn tác</b> (Redo: trả lại kết quả, nút Hoàn tác dùng lại được).
    /// <list type="bullet">
    /// <item>Hoàn tác KHÔNG phải lệnh của Claude: không qua <c>ToolContext.Write</c>, không lệnh MCP, không tham số nào cho Claude hay skill bấm hộ. Chỉ
    /// <see cref="UndoCommand"/> (nút do khách bấm) chạy được; mọi bước chạy trên luồng của Revit qua <see cref="IUndoEnvironment"/>.</item>
    /// <item>Hàng rào: mỗi bước phải đúng loại mục đã định (cùng mục trong sổ, cùng loại add-in / khách tự làm). Sai thì bước đó được đảo lại ngay
    /// (Redo cho Undo, Undo cho Redo) và dừng: không bao giờ để mất việc khách tự làm mà khách không chọn.</item>
    /// <item>Mặc định KHÔNG lùi phần khách tự sửa sau việc đó. Có phần như vậy thì nút tắt và có ô tích "Lùi cả phần tôi tự sửa sau đó"; tích thì lùi hết.</item>
    /// <item>Mỗi bước chờ tối đa <see cref="ToolLimits.UndoStepTimeout"/>, tối đa <see cref="ToolLimits.UndoMaxSteps"/> bước mỗi lần; quá thì dừng an toàn.</item>
    /// <item>Thẻ dùng lại hạ tầng thẻ (<see cref="ApprovalCardViewModel"/>): một thẻ một lúc, chống bấm đúp, khách gõ tin lúc thẻ mở thì được nhắc xác nhận
    /// trước và tin không gửi cho Claude. Đóng thẻ không chọn (Dừng, cuộc trò chuyện mới) là "Hủy hoàn tác"; thẻ không có hạn giờ (khách đang xem mô hình).</item>
    /// <item>Công tắc tắt (mặc định): nút chỉ hướng dẫn bấm Ctrl+Z bao nhiêu lần, không gửi gì cho Revit.</item>
    /// </list>
    /// Đường cho sự kiện của Revit vào: <see cref="OnDocumentChanged"/>, <see cref="OnDocumentClosed"/>, <see cref="OnDocumentReset"/>,
    /// <see cref="OnActiveDocumentChanged"/> (add-in: <c>UndoHost</c>).
    /// </summary>
    public sealed class UndoController : ObservableObject, IDisposable
    {
        private readonly UndoLedger _ledger;
        private readonly IUndoEnvironment _environment;
        private readonly IUiDispatcher _dispatcher;
        private readonly ICommandLog? _log;
        private readonly TimeSpan _stepTimeout;
        private readonly int _maxSteps;
        private readonly Func<DateTimeOffset> _now;
        private readonly object _sync = new object();
        private readonly RelayCommand _undoCommand;

        private ApprovalCardViewModel? _card;
        private UndoPhase _phase;
        private bool _featureEnabled;
        private bool _chatBusy;
        private bool _includeManual;
        private bool _guideShown;
        private bool _noteForClaude;
        private bool _disposed;
        private bool _abandoned;
        private bool _redoLost;
        private string? _confirmDocument;
        private string _progress = string.Empty;
        private long _doneTurnId;
        private StepWaiter? _waiter;
        private CancellationTokenSource? _cardCancellation;
        private ViewState _view = ViewState.Hidden;

        public UndoController(UndoLedger ledger, IUndoEnvironment environment, IUiDispatcher dispatcher, ICommandLog? log = null,
            TimeSpan? stepTimeout = null, int? maxSteps = null, Func<DateTimeOffset>? now = null)
        {
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _environment = environment ?? throw new ArgumentNullException(nameof(environment));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _log = log;
            _stepTimeout = stepTimeout ?? ToolLimits.UndoStepTimeout;
            if (_stepTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(stepTimeout));
            }

            _maxSteps = maxSteps ?? ToolLimits.UndoMaxSteps;
            if (_maxSteps < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSteps));
            }

            _now = now ?? (() => DateTimeOffset.Now);
            _undoCommand = new RelayCommand(RequestUndo, () => _view.Enabled);
        }

        /// <summary>Khung chat thêm một tin hệ thống (luồng giao diện): chữ, và có phải lỗi không.</summary>
        public event Action<string, bool>? Notice;

        /// <summary>Việc hoàn tác / trả lại đang chạy gần nhất (test chờ cho xong).</summary>
        public Task CurrentOperation { get; private set; } = Task.CompletedTask;

        public UndoLedger Ledger => _ledger;

        public UndoPhase Phase
        {
            get
            {
                lock (_sync)
                {
                    return _phase;
                }
            }
        }

        /// <summary>Đang tự bấm Undo / Redo: khung chat không nhận tin mới và không đổi cuộc trò chuyện lúc này.</summary>
        public bool IsWorking => Phase == UndoPhase.Working;

        public RelayCommand UndoCommand => _undoCommand;

        // ---- Trạng thái cho giao diện (tính lại bằng Recompute) ----
        public bool IsVisible => _view.Visible;

        public bool CanUndo => _view.Enabled;

        public string ButtonText => _view.ButtonText;

        public string ReasonText => _view.Reason;

        public bool HasReason => _view.Reason.Length > 0;

        public bool ShowIncludeManual => _view.ShowInclude;

        /// <summary>Ô tích "Lùi cả phần tôi tự sửa sau đó".</summary>
        public bool IncludeManual
        {
            get => _includeManual;
            set
            {
                if (SetProperty(ref _includeManual, value))
                {
                    Recompute();
                }
            }
        }

        public string IncludeManualText => ChatTexts.UndoIncludeManual;

        /// <summary>Công tắc (mặc định tắt): bật thì tự hoàn tác, tắt thì nút chỉ hướng dẫn Ctrl+Z.</summary>
        public bool FeatureEnabled
        {
            get => _featureEnabled;
            set
            {
                if (_featureEnabled != value)
                {
                    _featureEnabled = value;
                    _guideShown = false;
                    Recompute();
                }
            }
        }

        /// <summary>Gắn thẻ xác nhận của khung chat (không có thẻ thì không tự hoàn tác được: không có chỗ hỏi, nên chỉ hướng dẫn).</summary>
        public void AttachCard(ApprovalCardViewModel? card)
        {
            _card = card;
            Recompute();
        }

        // ---- Khung chat báo ----

        /// <summary>Khung chat đang chạy một lượt (nút ẩn).</summary>
        public void SetChatBusy(bool busy)
        {
            if (_chatBusy != busy)
            {
                _chatBusy = busy;
                Recompute();
            }
        }

        /// <summary>Một lượt chat mới bắt đầu (kể cả Xem trước).</summary>
        public void MarkTurnStart()
        {
            _ledger.MarkTurnStart();
            lock (_sync)
            {
                if (_phase == UndoPhase.Done)
                {
                    _phase = UndoPhase.Idle;
                }
            }

            _guideShown = false;
            _includeManual = false;
            OnPropertyChanged(nameof(IncludeManual));
            Recompute();
        }

        /// <summary>Cuộc trò chuyện mới: không còn "việc vừa rồi".</summary>
        public void ForgetTurn()
        {
            _ledger.ForgetTurn();
            lock (_sync)
            {
                if (_phase == UndoPhase.Done)
                {
                    _phase = UndoPhase.Idle;
                }

                _noteForClaude = false;
            }

            _guideShown = false;
            _includeManual = false;
            OnPropertyChanged(nameof(IncludeManual));
            Recompute();
        }

        /// <summary>
        /// Câu cố định báo cho Claude ở lượt kế tiếp sau khi khách bấm Đồng ý (hoặc việc hoàn tác dừng ở trạng thái đã lùi), một lần; null nếu không cần.
        /// </summary>
        public string? TakeNoteForClaude()
        {
            lock (_sync)
            {
                if (!_noteForClaude)
                {
                    return null;
                }

                _noteForClaude = false;
                return ChatTexts.UndoNoteForClaude;
            }
        }

        /// <summary>
        /// Trả lại câu báo Claude đã lấy ra (<see cref="TakeNoteForClaude"/>) nhưng lượt chưa thật sự được gửi (lớp quản lý thiết bị chặn lượt, Dừng
        /// trước khi gửi, lỗi): lượt kế tiếp vẫn báo. Gửi trùng một câu cố định là vô hại; để mất câu thì Claude dùng mã phần tử cũ.
        /// </summary>
        public void RestoreNoteForClaude()
        {
            lock (_sync)
            {
                _noteForClaude = true;
            }
        }

        // ---- Revit báo (luồng của Revit; đúng thứ tự sự kiện) ----

        /// <summary>Một Transaction vừa ghi / hoàn tác / làm lại ở tài liệu <paramref name="documentKey"/>.</summary>
        public void OnDocumentChanged(string documentKey, ModelChangeKind kind, IEnumerable<string>? names, IEnumerable<long>? added)
        {
            LedgerEvent ev = _ledger.OnChange(documentKey, kind, names, added);
            StepWaiter? waiter;
            lock (_sync)
            {
                waiter = _waiter;
            }

            if (waiter != null && string.Equals(waiter.DocumentKey, documentKey, StringComparison.Ordinal) && kind != ModelChangeKind.Other)
            {
                bool expected = (waiter.Kind == UndoStepKind.Undo && kind == ModelChangeKind.Undone)
                    || (waiter.Kind == UndoStepKind.Redo && kind == ModelChangeKind.Redone);
                if (expected)
                {
                    waiter.Completion.TrySetResult(ev);
                }
                else if (ev.Entry != null || kind != ModelChangeKind.Committed)
                {
                    waiter.Completion.TrySetResult(null); // thay đổi khác xen vào giữa lúc đang hoàn tác
                }
            }

            if (kind == ModelChangeKind.Committed && ev.Entry != null)
            {
                bool lose;
                lock (_sync)
                {
                    lose = _phase == UndoPhase.Confirm && string.Equals(_confirmDocument, documentKey, StringComparison.Ordinal);
                    if (lose)
                    {
                        _redoLost = true; // Revit bỏ ngăn "làm lại" khi có thay đổi mới
                    }
                }

                if (lose)
                {
                    CancelCard();
                }
            }

            Recompute();
        }

        /// <summary>Tài liệu đóng xong: quên ngăn xếp của nó; thẻ đang mở cho tài liệu đó thôi chờ (không trả lại được nữa).</summary>
        public void OnDocumentClosed(string documentKey)
        {
            _ledger.ResetDocument(documentKey);
            bool abandon;
            lock (_sync)
            {
                abandon = _phase == UndoPhase.Confirm && string.Equals(_confirmDocument, documentKey, StringComparison.Ordinal);
                if (abandon)
                {
                    _abandoned = true;
                }
            }

            if (abandon)
            {
                CancelCard();
            }

            Recompute();
        }

        /// <summary>Đồng bộ trung tâm hay tải lại bản mới nhất: Revit có thể bỏ ngăn xếp hoàn tác; sổ quên, thẻ đang mở không trả lại được nữa.</summary>
        public void OnDocumentReset(string documentKey)
        {
            _ledger.ResetDocument(documentKey);
            bool lose;
            lock (_sync)
            {
                lose = _phase == UndoPhase.Confirm && string.Equals(_confirmDocument, documentKey, StringComparison.Ordinal);
                if (lose)
                {
                    _redoLost = true;
                }
            }

            if (lose)
            {
                CancelCard();
            }

            Recompute();
        }

        /// <summary>Tài liệu đang xem đổi: nút tính lại (đang ở file khác thì tắt).</summary>
        public void OnActiveDocumentChanged() => Recompute();

        // ---- Nút bấm ----

        /// <summary>Khách bấm Hoàn tác (chỉ nút do khách bấm mới tới đây).</summary>
        public void RequestUndo()
        {
            if (_disposed)
            {
                return;
            }

            if (!_featureEnabled || _card == null)
            {
                _guideShown = true; // tắt: chỉ hướng dẫn Ctrl+Z
                Recompute();
                return;
            }

            Recompute();
            if (!_view.Enabled)
            {
                return;
            }

            UndoPlan? plan = _ledger.Plan(_includeManual);
            if (plan == null || plan.Steps.Count == 0 || plan.Steps.Count > _maxSteps)
            {
                return;
            }

            if (_card.HasPendingCard)
            {
                _card.Nudge(); // hoàn thành thẻ đang mở trước
                return;
            }

            lock (_sync)
            {
                if (_phase != UndoPhase.Idle)
                {
                    return;
                }

                _phase = UndoPhase.Working;
                _abandoned = false;
                _redoLost = false;
                _progress = ChatTexts.UndoProgress(0, plan.Steps.Count);
            }

            OnPropertyChanged(nameof(IsWorking));
            Recompute();
            CurrentOperation = RunUndoAsync(plan);
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            CancelCard();
            lock (_sync)
            {
                _waiter?.Completion.TrySetResult(null);
            }
        }

        // ---- Việc hoàn tác ----

        private async Task RunUndoAsync(UndoPlan plan)
        {
            DateTimeOffset started = _now();
            var undone = new List<UndoEntry>();
            StepResult failure = StepResult.Ok;
            try
            {
                for (int i = 0; i < plan.Steps.Count; i++)
                {
                    SetProgress(ChatTexts.UndoProgress(i, plan.Steps.Count));
                    failure = await RunStepAsync(UndoStepKind.Undo, plan.DocumentKey, plan.Steps[i]);
                    if (failure != StepResult.Ok)
                    {
                        break;
                    }

                    undone.Add(plan.Steps[i]);
                }
            }
            catch (Exception)
            {
                failure = StepResult.Failed;
            }

            int done = undone.Count;
            int total = plan.Steps.Count;
            Log("user_undo", failure == StepResult.Ok ? CommandOutcome.Success : failure == StepResult.Timeout ? CommandOutcome.Unknown : CommandOutcome.Error,
                done, "undo " + done + "/" + total + " steps" + (failure == StepResult.Ok ? string.Empty : " (" + failure + ")"), started);

            if (_disposed)
            {
                return;
            }

            if (done == 0)
            {
                Finish(UndoPhase.Idle);
                RaiseNotice(FailureMessage(failure, 0, total), true);
                return;
            }

            string warning = string.Empty;
            if (failure == StepResult.Ok && plan.AddedComplete && plan.AddedIds.Count > 0)
            {
                int? existing = await SafeCountAsync(plan.DocumentKey, plan.AddedIds);
                if (existing.HasValue && existing.Value > 0)
                {
                    warning = ChatTexts.UndoCardWarnStillThere;
                }
            }

            bool complete = failure == StepResult.Ok;
            if (!complete)
            {
                RaiseNotice(FailureMessage(failure, done, total), true);
            }

            string instruction = complete ? ChatTexts.UndoCardInstruction(done) : ChatTexts.UndoCardPartialInstruction(done, total);
            string content = (complete ? ChatTexts.UndoCardContent : ChatTexts.UndoCardPartialContent) + warning;
            await ConfirmThenAsync(plan, undone, instruction, content);
        }

        private async Task ConfirmThenAsync(UndoPlan plan, List<UndoEntry> undone, string instruction, string content)
        {
            Choice choice = await ConfirmAsync(plan.DocumentKey, instruction, content, canRevert: true);
            if (choice == Choice.Redo && _redoLost)
            {
                // Khách vừa sửa mô hình lúc thẻ mở: Revit đã bỏ kết quả cũ, không trả lại được. Hỏi lại bằng thẻ một nút.
                choice = await ConfirmAsync(plan.DocumentKey, ChatTexts.UndoLostRedoInstruction, ChatTexts.UndoLostRedoContent, canRevert: false);
            }

            if (_disposed)
            {
                return;
            }

            switch (choice)
            {
                case Choice.Keep:
                    lock (_sync)
                    {
                        _phase = UndoPhase.Done;
                        _doneTurnId = _ledger.CurrentTurnId;
                        _noteForClaude = true;
                    }

                    OnPropertyChanged(nameof(IsWorking));
                    RaiseNotice(ChatTexts.UndoDoneMessage, false);
                    Recompute();
                    break;

                case Choice.Abandoned:
                    lock (_sync)
                    {
                        _phase = UndoPhase.Idle;
                        _noteForClaude = true; // mô hình đang ở trạng thái đã lùi: Claude cần biết
                    }

                    OnPropertyChanged(nameof(IsWorking));
                    RaiseNotice(ChatTexts.UndoAbandonedMessage, true);
                    Recompute();
                    break;

                default:
                    await RunRedoAsync(plan, undone);
                    break;
            }
        }

        private async Task RunRedoAsync(UndoPlan plan, List<UndoEntry> undone)
        {
            DateTimeOffset started = _now();
            lock (_sync)
            {
                _phase = UndoPhase.Working;
                _progress = ChatTexts.RedoProgress(0, undone.Count);
            }

            OnPropertyChanged(nameof(IsWorking));
            Recompute();
            int done = 0;
            StepResult failure = StepResult.Ok;
            try
            {
                for (int i = undone.Count - 1; i >= 0; i--)
                {
                    SetProgress(ChatTexts.RedoProgress(done, undone.Count));
                    failure = await RunStepAsync(UndoStepKind.Redo, plan.DocumentKey, undone[i]);
                    if (failure != StepResult.Ok)
                    {
                        break;
                    }

                    done++;
                }
            }
            catch (Exception)
            {
                failure = StepResult.Failed;
            }

            Log("user_redo", failure == StepResult.Ok ? CommandOutcome.Success : failure == StepResult.Timeout ? CommandOutcome.Unknown : CommandOutcome.Error,
                done, "redo " + done + "/" + undone.Count + " steps" + (failure == StepResult.Ok ? string.Empty : " (" + failure + ")"), started);

            string warning = string.Empty;
            if (failure == StepResult.Ok && plan.AddedComplete && plan.AddedIds.Count > 0 && !_disposed)
            {
                int? existing = await SafeCountAsync(plan.DocumentKey, plan.AddedIds);
                if (existing.HasValue && existing.Value < plan.AddedIds.Count)
                {
                    warning = ChatTexts.RedoWarnMissing;
                }
            }

            if (_disposed)
            {
                return;
            }

            Finish(UndoPhase.Idle);
            if (failure == StepResult.Ok)
            {
                RaiseNotice(ChatTexts.UndoRedoneMessage + warning, false);
            }
            else
            {
                RaiseNotice(ChatTexts.RedoStoppedMessage(done, undone.Count, Reason(failure)), true);
            }
        }

        private enum Choice
        {
            Keep,
            Redo,
            Abandoned,
        }

        private async Task<Choice> ConfirmAsync(string documentKey, string instruction, string content, bool canRevert)
        {
            ApprovalCardViewModel? card = _card;
            lock (_sync)
            {
                _phase = UndoPhase.Confirm;
                _confirmDocument = documentKey;
                _progress = string.Empty;
                if (canRevert)
                {
                    _redoLost = false;
                }
            }

            OnPropertyChanged(nameof(IsWorking));
            Recompute();
            if (card == null || _disposed)
            {
                return Choice.Abandoned;
            }

            string[] choices = canRevert
                ? new[] { ChatTexts.UndoCardAgree, ChatTexts.UndoCardCancel }
                : new[] { ChatTexts.UndoCardAgree };
            var request = new ApprovalRequest(string.Empty, instruction, content, new string[0], choices, declineIndex: canRevert ? 1 : 0,
                hint: canRevert ? ChatTexts.UndoCardHint : null, inChatPane: true);
            using (var cancel = new CancellationTokenSource())
            {
                lock (_sync)
                {
                    _cardCancellation = cancel;
                }

                Task<ApprovalResponse>? answer;
                try
                {
                    answer = card.Present(request, cancel.Token);
                }
                catch (Exception)
                {
                    answer = null;
                }

                if (answer == null)
                {
                    return Choice.Abandoned;
                }

                ApprovalResponse response = await answer;
                lock (_sync)
                {
                    _cardCancellation = null;
                }

                if (_disposed || _abandoned)
                {
                    return Choice.Abandoned;
                }

                if (!canRevert)
                {
                    return Choice.Keep;
                }

                return response.Choice == 0 ? Choice.Keep : Choice.Redo; // đóng thẻ không chọn (Dừng, cuộc trò chuyện mới) = Hủy hoàn tác
            }
        }

        private void CancelCard()
        {
            CancellationTokenSource? cancel;
            lock (_sync)
            {
                cancel = _cardCancellation;
            }

            try
            {
                cancel?.Cancel();
            }
            catch (Exception)
            {
                // Thẻ lỗi không được làm hỏng luồng của Revit.
            }
        }

        // ---- Một bước ----

        private enum StepResult
        {
            Ok,
            Busy,
            WrongDocument,
            Failed,
            Timeout,
            Fence,
            FenceStuck,
            Interfered,
            Aborted,
        }

        private async Task<StepResult> RunStepAsync(UndoStepKind kind, string documentKey, UndoEntry expected)
        {
            if (_disposed)
            {
                return StepResult.Aborted;
            }

            string? active = _environment.ActiveDocumentKey;
            if (active != null && !string.Equals(active, documentKey, StringComparison.Ordinal))
            {
                return StepResult.WrongDocument;
            }

            StepOutcome outcome = await PostAndWaitAsync(kind, documentKey);
            if (outcome.Result != StepResult.Ok)
            {
                return outcome.Result;
            }

            LedgerEvent? ev = outcome.Event;
            if (ev == null)
            {
                return StepResult.Interfered;
            }

            // Undo: đúng mục đã định trong sổ. Redo: chỉ cần đúng loại (sổ có thể đã bị làm mới giữa chừng, nhưng ngăn "làm lại" của Revit vẫn đúng thứ tự).
            bool matches = kind == UndoStepKind.Undo
                ? ev.Consistent && ev.Entry != null && ev.Entry.Seq == expected.Seq && ev.IsAddIn == expected.AddIn
                : ev.IsAddIn == expected.AddIn;
            if (matches)
            {
                return StepResult.Ok;
            }

            // Hàng rào: Revit vừa lùi (hoặc làm lại) một bước KHÔNG phải bước đã định. Đảo lại ngay bằng bước ngược và dừng.
            UndoStepKind opposite = kind == UndoStepKind.Undo ? UndoStepKind.Redo : UndoStepKind.Undo;
            StepOutcome restored = await PostAndWaitAsync(opposite, documentKey);
            return restored.Result == StepResult.Ok && restored.Event != null && restored.Event.Consistent ? StepResult.Fence : StepResult.FenceStuck;
        }

        private sealed class StepOutcome
        {
            public StepOutcome(StepResult result, LedgerEvent? ev)
            {
                Result = result;
                Event = ev;
            }

            public StepResult Result { get; }

            public LedgerEvent? Event { get; }
        }

        /// <summary>Gửi một lệnh Undo / Redo và chờ Revit báo đã chạy (hoặc quá hạn). Không kiểm bước nào.</summary>
        private async Task<StepOutcome> PostAndWaitAsync(UndoStepKind kind, string documentKey)
        {
            var waiter = new StepWaiter(kind, documentKey);
            lock (_sync)
            {
                _waiter = waiter;
            }

            try
            {
                UndoPostResult posted;
                try
                {
                    posted = await _environment.PostAsync(kind, documentKey);
                }
                catch (Exception)
                {
                    posted = UndoPostResult.Failed;
                }

                switch (posted)
                {
                    case UndoPostResult.Posted:
                        break;
                    case UndoPostResult.Busy:
                        return new StepOutcome(StepResult.Busy, null);
                    case UndoPostResult.WrongDocument:
                        return new StepOutcome(StepResult.WrongDocument, null);
                    default:
                        return new StepOutcome(StepResult.Failed, null);
                }

                using (var delay = new CancellationTokenSource())
                {
                    Task finished = await Task.WhenAny(waiter.Completion.Task, Task.Delay(_stepTimeout, delay.Token));
                    delay.Cancel();
                    if (!ReferenceEquals(finished, waiter.Completion.Task))
                    {
                        return new StepOutcome(StepResult.Timeout, null);
                    }
                }

                return new StepOutcome(StepResult.Ok, waiter.Completion.Task.Result);
            }
            finally
            {
                lock (_sync)
                {
                    if (ReferenceEquals(_waiter, waiter))
                    {
                        _waiter = null;
                    }
                }
            }
        }

        private sealed class StepWaiter
        {
            public StepWaiter(UndoStepKind kind, string documentKey)
            {
                Kind = kind;
                DocumentKey = documentKey;
            }

            public UndoStepKind Kind { get; }

            public string DocumentKey { get; }

            /// <summary>Sự kiện của bước; null = có thay đổi khác xen vào (hoặc dừng).</summary>
            public TaskCompletionSource<LedgerEvent?> Completion { get; } =
                new TaskCompletionSource<LedgerEvent?>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        // ---- Chữ ----

        private static string Reason(StepResult failure)
        {
            switch (failure)
            {
                case StepResult.Timeout:
                    return ChatTexts.UndoReasonTimeout;
                case StepResult.Fence:
                    return ChatTexts.UndoReasonFence;
                case StepResult.FenceStuck:
                    return ChatTexts.UndoReasonFenceStuck;
                case StepResult.Interfered:
                    return ChatTexts.UndoReasonInterfered;
                case StepResult.WrongDocument:
                    return ChatTexts.UndoReasonWrongDocument;
                case StepResult.Busy:
                    return ChatTexts.UndoBusyMessage;
                default:
                    return ChatTexts.UndoReasonFailed;
            }
        }

        private static string FailureMessage(StepResult failure, int done, int total)
        {
            if (done == 0 && failure == StepResult.Busy)
            {
                return ChatTexts.UndoBusyMessage;
            }

            if (done == 0 && (failure == StepResult.Failed || failure == StepResult.Aborted))
            {
                return ChatTexts.UndoNotStartedMessage;
            }

            return ChatTexts.UndoStoppedMessage(done, total, Reason(failure));
        }

        // ---- Trạng thái ----

        private void SetProgress(string text)
        {
            lock (_sync)
            {
                _progress = text;
            }

            Recompute();
        }

        private void Finish(UndoPhase phase)
        {
            lock (_sync)
            {
                _phase = phase;
                _progress = string.Empty;
            }

            OnPropertyChanged(nameof(IsWorking));
            Recompute();
        }

        private async Task<int?> SafeCountAsync(string documentKey, IReadOnlyList<long> ids)
        {
            try
            {
                Task<int?> count = _environment.CountExistingAsync(documentKey, ids);
                using (var delay = new CancellationTokenSource())
                {
                    Task finished = await Task.WhenAny(count, Task.Delay(_stepTimeout, delay.Token));
                    delay.Cancel();
                    return ReferenceEquals(finished, count) ? count.Result : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void RaiseNotice(string text, bool isError)
        {
            Action<string, bool>? handler = Notice;
            if (handler != null)
            {
                _dispatcher.Post(() => handler(text, isError));
            }
        }

        private void Log(string tool, CommandOutcome outcome, int count, string message, DateTimeOffset started)
        {
            if (_log == null)
            {
                return;
            }

            try
            {
                // Chỉ tên thao tác, số bước, kết quả: không tham số, không tên phần tử, không nội dung mô hình.
                _log.Record(new CommandLogEntry(started, tool, "{}", outcome, count, message, _now() - started));
            }
            catch (Exception)
            {
                // Nhật ký lỗi không được làm hỏng việc hoàn tác.
            }
        }

        private void Recompute()
        {
            ViewState next = Compute();
            _dispatcher.Post(() =>
            {
                _view = next;
                OnPropertyChanged(nameof(IsVisible));
                OnPropertyChanged(nameof(CanUndo));
                OnPropertyChanged(nameof(ButtonText));
                OnPropertyChanged(nameof(ReasonText));
                OnPropertyChanged(nameof(HasReason));
                OnPropertyChanged(nameof(ShowIncludeManual));
                _undoCommand.RaiseCanExecuteChanged();
            });
        }

        private ViewState Compute()
        {
            if (_disposed)
            {
                return ViewState.Hidden;
            }

            UndoPhase phase;
            string progress;
            long doneTurn;
            lock (_sync)
            {
                phase = _phase;
                progress = _progress;
                doneTurn = _doneTurnId;
            }

            if (phase == UndoPhase.Working)
            {
                return new ViewState(true, false, ChatTexts.UndoButton, progress.Length > 0 ? progress : ChatTexts.UndoWorking, false);
            }

            if (phase == UndoPhase.Confirm)
            {
                return new ViewState(true, false, ChatTexts.UndoButton, string.Empty, false);
            }

            if (_chatBusy)
            {
                return ViewState.Hidden;
            }

            if (phase == UndoPhase.Done && doneTurn == _ledger.CurrentTurnId)
            {
                return new ViewState(true, false, ChatTexts.UndoButtonDone, string.Empty, false);
            }

            UndoSummary? summary = _ledger.Summarize();
            if (summary == null)
            {
                return ViewState.Hidden;
            }

            if (!_featureEnabled || _card == null)
            {
                string guide = _guideShown ? ChatTexts.UndoGuide(summary.AddInSteps, summary.ManualSteps) : string.Empty;
                return new ViewState(true, true, ChatTexts.UndoButton, guide, false);
            }

            bool hasManual = summary.ManualSteps > 0;
            string? active = _environment.ActiveDocumentKey;
            if (active != null && !string.Equals(active, summary.DocumentKey, StringComparison.Ordinal))
            {
                return new ViewState(true, false, ChatTexts.UndoButton, ChatTexts.UndoOtherDocument, hasManual);
            }

            if (hasManual && !_includeManual)
            {
                return new ViewState(true, false, ChatTexts.UndoButton, ChatTexts.UndoManualEdits(summary.ManualSteps), true);
            }

            int steps = hasManual ? summary.TotalSteps : summary.AddInSteps;
            if (steps > _maxSteps)
            {
                return new ViewState(true, false, ChatTexts.UndoButton, ChatTexts.UndoTooManySteps(steps, _maxSteps), hasManual);
            }

            return new ViewState(true, true, ChatTexts.UndoButton, string.Empty, hasManual);
        }

        private sealed class ViewState
        {
            public static readonly ViewState Hidden = new ViewState(false, false, ChatTexts.UndoButton, string.Empty, false);

            public ViewState(bool visible, bool enabled, string buttonText, string reason, bool showInclude)
            {
                Visible = visible;
                Enabled = enabled;
                ButtonText = buttonText;
                Reason = reason;
                ShowInclude = showInclude;
            }

            public bool Visible { get; }

            public bool Enabled { get; }

            public string ButtonText { get; }

            public string Reason { get; }

            public bool ShowInclude { get; }
        }
    }
}
