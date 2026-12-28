using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Bên trả lời thật: mỗi tin nhắn chạy một lần <c>claude -p</c> ẩn cửa sổ (dòng lệnh ở <see cref="ClaudeCommandLine"/>),
    /// ghi câu hỏi vào stdin, đọc luồng stream-json từ stdout và đẩy chữ, trạng thái, lỗi về khung chat.
    /// </summary>
    /// <remarks>
    /// Cuộc trò chuyện: mã phiên (<c>session_id</c>) đọc từ luồng JSON được nhớ trong bộ nhớ và gửi lại bằng
    /// <c>--resume</c> ở lượt sau; "Cuộc trò chuyện mới" xoá mã phiên. Lớp này không ghi mã phiên ra đĩa; lịch sử trò chuyện
    /// theo từng file dự án (đợt N7, <c>AIchatREVIT.Chat.History</c>) lưu mã phiên cùng <see cref="ResumeCode"/> và trả lại bằng
    /// <see cref="RestoreConversation"/> khi mở lại file đó. Mọi đọc / ghi mã phiên đi qua một khoá và một số thế hệ, để lượt
    /// vừa bị Dừng kết thúc muộn không ghi đè cuộc trò chuyện mới (hay cuộc trò chuyện của file dự án khác).
    /// </remarks>
    public sealed class ClaudeCodeBackend : IChatBackend
    {
        /// <summary>Dòng JSON dài nhất đọc được (số kỹ thuật); dòng dài hơn bị bỏ qua.</summary>
        public const int MaxLineBytes = 16 * 1024 * 1024;

        private readonly IClaudeInstallationProvider _installation;
        private readonly IProcessLauncher _launcher;
        private readonly ClaudeWorkspace _workspace;
        private readonly ClaudeCodeOptions _options;
        private readonly object _sessionGate = new object();
        private string? _sessionId;
        private long _generation;
        private int _onDemandNoticeShown;
        private string? _resumeCode;

        // Số đo độ dài cuộc trò chuyện, gắn với đúng phiên và thế hệ lúc đo (đọc / ghi trong _sessionGate).
        private ContextUsage? _context;
        private string? _contextSession;
        private string? _contextModel;
        private long _contextGeneration;

        // Tổng tiền của lượt liền trước đã xong sạch (đọc / ghi trong _sessionGate).
        private CostBaseline? _cost;
        private long _costGeneration;

        public ClaudeCodeBackend(IClaudeInstallationProvider installation, IProcessLauncher launcher, ClaudeWorkspace workspace, ClaudeCodeOptions options)
        {
            _installation = installation ?? throw new ArgumentNullException(nameof(installation));
            _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public string ModeDescription => AgentTexts.ModeDescription;

        /// <summary>
        /// Lượt sau thuộc một cuộc trò chuyện khác (cuộc trò chuyện mới, mở lại cuộc khác, mất phiên): nơi nhớ "trợ lý đã đọc gì" (quy tắc
        /// dự án) phải tính lại. Gọi trên luồng bất kỳ.
        /// </summary>
        public event EventHandler? ConversationChanged;

        /// <summary>Mã phiên đang nhớ (null: lượt sau mở cuộc trò chuyện mới).</summary>
        public string? CurrentSessionId
        {
            get
            {
                lock (_sessionGate)
                {
                    return _sessionId;
                }
            }
        }

        /// <summary>
        /// Độ dài đo gần nhất của cuộc trò chuyện ĐANG dùng; null: chưa đo (cuộc mới, vừa đổi file hay nối lại phiên cũ mà chưa
        /// có lượt nào, phiên đổi hay mất, vừa nén xong).
        /// </summary>
        public ContextUsage? LastContextUsage
        {
            get
            {
                lock (_sessionGate)
                {
                    return _context != null && _sessionId != null && _contextGeneration == _generation
                        && string.Equals(_contextSession, _sessionId, StringComparison.Ordinal) ? _context : null;
                }
            }
        }

        /// <summary>
        /// Cuối mỗi lượt có số đo, hoặc lượt thành công mà không đọc được số (tham số null): để ghi nhật ký chẩn đoán. Gọi trên
        /// luồng bất kỳ; lỗi của bên nhận bị bỏ qua.
        /// </summary>
        public event Action<ContextUsage?>? ContextMeasured;

        /// <summary>Trả về số vừa đo (để ghi nhật ký của lượt), kể cả khi cuộc trò chuyện đã đổi nên không giữ để hiện.</summary>
        private ContextUsage NoteContext(long generation, long tokens, string? model)
        {
            lock (_sessionGate)
            {
                long? window = _contextGeneration == generation && string.Equals(_contextModel, model, StringComparison.Ordinal) ? _context?.Window : null;
                var usage = new ContextUsage(tokens, window >= tokens ? window : null, DateTimeOffset.Now);
                if (_generation != generation)
                {
                    return usage;
                }

                _context = usage;
                _contextSession = _sessionId;
                _contextModel = model;
                _contextGeneration = generation;
                return usage;
            }
        }

        private void NoteWindow(long generation, IReadOnlyList<ModelWindow> windows)
        {
            lock (_sessionGate)
            {
                if (_context == null || _generation != generation || _contextGeneration != generation)
                {
                    return;
                }

                long? window = ModelWindow.For(windows, _contextModel);
                if (window >= _context.Tokens)
                {
                    _context = new ContextUsage(_context.Tokens, window, _context.MeasuredAt);
                }
            }
        }

        /// <summary>Vừa nén xong: số cũ không còn đúng cho tới lần gọi model kế tiếp.</summary>
        private void DropContext(long generation)
        {
            lock (_sessionGate)
            {
                if (_generation == generation)
                {
                    _context = null;
                }
            }
        }

        /// <summary>Lượt mới bắt đầu chạy: lấy tổng đã nhớ (cùng cuộc trò chuyện) và quên nó; chỉ lượt xong sạch mới nhớ lại.</summary>
        private CostBaseline? TakeCostBaseline(long generation)
        {
            lock (_sessionGate)
            {
                CostBaseline? taken = _costGeneration == generation ? _cost : null;
                _cost = null;
                return taken;
            }
        }

        private void RememberCost(long generation, CostBaseline baseline)
        {
            lock (_sessionGate)
            {
                if (_generation == generation)
                {
                    _cost = baseline;
                    _costGeneration = generation;
                }
            }
        }

        private void RaiseContextMeasured(ContextUsage? usage)
        {
            try
            {
                ContextMeasured?.Invoke(usage);
            }
            catch (Exception)
            {
                // Nhật ký chẩn đoán không bao giờ làm hỏng lượt.
            }
        }

        public void ResetConversation()
        {
            RestoreConversation(null);
        }

        /// <summary>
        /// Mã "nối lại được" (đợt N7): đổi khi bản add-in đổi, hay quy tắc gửi Claude (<c>--append-system-prompt-file</c>, tên
        /// MCP server) đổi. Claude Code giữ lời dặn hệ thống của lượt đầu suốt phiên, nên mã phiên lưu kèm mã này chỉ được nối lại
        /// (<c>--resume</c>) khi mã còn giống hệt; khác thì bắt đầu phiên Claude mới.
        /// </summary>
        public string ResumeCode => _resumeCode ?? (_resumeCode = ComputeResumeCode());

        /// <summary>
        /// Đặt mã phiên cho lượt sau (đợt N7: mở lại / đổi sang một file dự án có lịch sử); null như "Cuộc trò chuyện mới". Mã
        /// không qua <see cref="ClaudeSessionId.IsValid"/> (vd <c>--settings=…</c> từ file lịch sử bị sửa) cũng như null: lượt sau
        /// mở phiên Claude mới, không đưa mã đó vào <c>--resume</c> (bước khép K3). Tăng số thế hệ: lượt cũ kết thúc muộn không ghi
        /// đè mã phiên vừa đặt.
        /// </summary>
        public void RestoreConversation(string? sessionId)
        {
            lock (_sessionGate)
            {
                _sessionId = ClaudeSessionId.IsValid(sessionId) ? sessionId : null;
                _generation++;
            }

            ConversationChanged?.Invoke(this, EventArgs.Empty);
        }

        private string ComputeResumeCode()
        {
            System.Reflection.Assembly assembly = typeof(ClaudeCodeBackend).Assembly;
            var informational = (System.Reflection.AssemblyInformationalVersionAttribute?)Attribute.GetCustomAttribute(
                assembly, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            string text = "aichatrevit-resume\n" + assembly.GetName().Version + "\n" + (informational?.InformationalVersion ?? string.Empty)
                + "\n" + Path.GetFileName(_workspace.RulesFile) + "\n" + _options.McpServerName;
            return ClaudeWorkspace.ContentCode(new UTF8Encoding(false).GetBytes(text));
        }

        public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (request.Text.Length > _options.MaxPromptLength)
            {
                throw new ChatBackendException(AgentTexts.PromptTooLong(request.Text.Length, _options.MaxPromptLength));
            }

            sink.ReportStatus(AgentTexts.StatusStarting);
            ClaudeInstallation installation = await _installation.GetAsync(false, cancellationToken).ConfigureAwait(false);
            _workspace.Prepare();
            cancellationToken.ThrowIfCancellationRequested();

            string? resume;
            long generation;
            lock (_sessionGate)
            {
                resume = _sessionId;
                generation = _generation;
            }

            // Đợt UX: model và mức suy nghĩ khách chọn trong Cài đặt, đọc một lần cho cả lượt.
            ClaudeRunPreferences preferences = _options.RunPreferences;
            // Thử nghiệm "nạp lệnh theo nhu cầu": chỉ khi khách bật, có file cấu hình riêng và Claude Code đủ mới; không thì nạp hết như cũ.
            bool onDemand = preferences.OnDemandTools
                && !string.IsNullOrEmpty(_options.McpOnDemandConfigPath)
                && installation.Version.CompareTo(ClaudeCodeLimits.OnDemandToolsMinimumVersion) >= 0;
            if (preferences.OnDemandTools && !onDemand && Interlocked.Exchange(ref _onDemandNoticeShown, 1) == 0)
            {
                sink.ReportNotice(AgentTexts.NoticeOnDemandToolsUnavailable(ClaudeCodeLimits.OnDemandToolsMinimumVersion));
            }

            bool hasImage = false;
            foreach (TurnAttachment attachment in request.Attachments)
            {
                hasImage |= attachment.IsImage;
            }

            IReadOnlyList<string> arguments = ClaudeCommandLine.ForTurn(_workspace.RulesFile,
                onDemand ? _options.McpOnDemandConfigPath : _options.McpConfigPath, _options.McpServerName, resume, preferences, onDemand, hasImage);
            var spec = new ProcessStartSpec(installation.Program.FileName, installation.Program.With(arguments))
            {
                WorkingDirectory = _workspace.WorkDirectory,
                Environment = ClaudeCommandLine.ChildEnvironment(preferences),
                KillTreeOnClose = true,
            };

            IChildProcess process;
            try
            {
                process = _launcher.Start(spec);
            }
            catch (Exception ex)
            {
                throw new ChatBackendException(AgentTexts.CannotRun(SensitiveText.Shorten(SensitiveText.Redact(ex.Message))), ex);
            }

            _workspace.NoteTurnStarted();
            var run = new TurnRun(this, process, sink, generation, resume != null, installation.Version, preferences.Model != null, cancellationToken)
            {
                Images = hasImage ? request.Attachments : null,
                SessionBefore = resume,
                Resumed = resume,
                Forked = resume != null && hasImage,
                Baseline = TakeCostBaseline(generation),
            };
            await run.ExecuteAsync(AttachmentPrompt.Compose(request.Text, request.Attachments)).ConfigureAwait(false);
        }

        private void RememberSession(long generation, string sessionId)
        {
            lock (_sessionGate)
            {
                if (_generation == generation)
                {
                    _sessionId = sessionId;
                }
            }
        }

        private void ForgetSession(long generation)
        {
            lock (_sessionGate)
            {
                if (_generation != generation)
                {
                    return;
                }

                _sessionId = null;
            }

            ConversationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Feedback F2: lượt có ảnh hỏng ngay từ đầu thì trở về phiên trước lượt đó.</summary>
        private void RestoreSession(long generation, string? sessionId)
        {
            lock (_sessionGate)
            {
                if (_generation == generation)
                {
                    _sessionId = sessionId;
                }
            }
        }

        /// <summary>Một lượt đang chạy: đọc luồng JSON trên một luồng riêng, canh giờ trên luồng gọi.</summary>
        private sealed class TurnRun
        {
            private readonly ClaudeCodeBackend _owner;
            private readonly IChildProcess _process;
            private readonly IChatTurnSink _sink;
            private readonly long _generation;
            private readonly CancellationToken _cancellation;
            private readonly ClaudeCodeOptions _options;
            private readonly object _gate = new object();
            private readonly TurnFacts _facts;
            private readonly Stopwatch _sinceActivity = new Stopwatch();
            private readonly Stopwatch _sinceStart = new Stopwatch();
            private readonly Stopwatch _sinceResult = new Stopwatch();
            private readonly Stopwatch _sinceExit = new Stopwatch();
            private readonly HashSet<string> _messagesWithDeltas = new HashSet<string>(StringComparer.Ordinal);
            private readonly TextBatcher _batcher;
            private readonly CompactionReporter _compaction;
            private string? _currentMessageId;
            private string? _callModel;
            private long? _callInput;
            private ContextUsage? _usage; // số đo cuối của lượt này (dòng nhật ký); vừa nén xong hay đổi cuộc thì vẫn là số đã đo
            private string? _lastTextMessageId;
            private bool _anyText;
            private int _deltasSinceAssistant;
            private bool _answeringReported;
            private bool _retryNoticeShown;
            private bool _usageWarningShown;
            private bool _sawTool;
            private bool _sessionFrozen;

            public TurnRun(ClaudeCodeBackend owner, IChildProcess process, IChatTurnSink sink, long generation, bool usedResume, ClaudeVersion installedVersion, bool usedChosenModel, CancellationToken cancellation)
            {
                _owner = owner;
                _process = process;
                _sink = sink;
                _compaction = new CompactionReporter(sink);
                _generation = generation;
                _cancellation = cancellation;
                _options = owner._options;
                _facts = new TurnFacts
                {
                    UsedResume = usedResume,
                    UsedChosenModel = usedChosenModel,
                    InstalledVersion = installedVersion,
                    StartupTimeout = _options.StartupTimeout,
                };
                _batcher = new TextBatcher(text => _sink.AppendText(text), _options.TextFlushInterval);
            }

            /// <summary>Feedback F2: phần đính kèm của lượt có ảnh (null: lượt chỉ có chữ, gửi như trước).</summary>
            public IReadOnlyList<TurnAttachment>? Images { get; set; }

            public string? SessionBefore { get; set; }

            // Tiền của riêng lượt (TurnCost): mã đã --resume, có fork không, tổng lượt trước; phiên bản đọc từ sự kiện mở đầu.
            public string? Resumed { get; set; }

            public bool Forked { get; set; }

            public CostBaseline? Baseline { get; set; }

            private ClaudeVersion? _runningVersion;
            private bool _killed;

            public async Task ExecuteAsync(string prompt)
            {
                bool disposeNow = true;
                Task readerTask = Task.CompletedTask;
                try
                {
                    // Bấm Dừng: hàm này chạy trên luồng giao diện, chỉ ra lệnh tắt rồi trả về ngay.
                    using (_cancellation.Register(() =>
                    {
                        AbandonImageSession(); // ngay trên luồng bấm Dừng, trước khi lịch sử đọc mã phiên
                        Task.Run(() => _process.KillTree());
                    }))
                    {
                        _sinceStart.Start();
                        _sinceActivity.Start();
                        WritePromptInBackground(FileMentionGuard.Neutralize(prompt));
                        Task<string> stderrTask = ProcessCapture.ReadTailAsync(_process.StandardError, 8192);
                        readerTask = Task.Factory.StartNew(ReadLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                        _sink.ReportStatus(AgentTexts.StatusWaiting);

                        bool killed = await WatchAsync(readerTask).ConfigureAwait(false);
                        _killed = killed;
                        if (_cancellation.IsCancellationRequested)
                        {
                            disposeNow = false;
                            Abandon(readerTask);
                            throw new OperationCanceledException(_cancellation);
                        }

                        if (readerTask.IsCompleted)
                        {
                            await readerTask.ConfigureAwait(false);
                        }
                        else
                        {
                            // Đã tắt tiến trình (khởi động quá lâu, hoặc có kết quả mà không tự thoát) mà ống vẫn chưa đóng:
                            // không chờ nữa, dọn khi luồng đọc tự xong.
                            disposeNow = false;
                            DisposeWhenDone(readerTask);
                        }

                        // Đã hết stdout: chờ tiến trình thoát (thường ngay lập tức). Bước test tổng thể: đã tắt rồi (khởi động quá
                        // lâu, giữ ống sau khi thoát, có kết quả mà không thoát) thì WatchAsync đã chờ cả luồng đọc lẫn tiến trình
                        // trong AfterKillWait; không chờ thêm một khoảng ExitAfterResultGrace và một lần tắt nữa (trước đây khởi
                        // động quá lâu mà tiến trình không chịu thoát thì khách chờ thêm khoảng 20 giây sau hạn).
                        if (!killed && !await WaitAsync(_process.Exited, _options.ExitAfterResultGrace).ConfigureAwait(false))
                        {
                            _killed = true;
                            _process.KillTree();
                            await WaitAsync(_process.Exited, ClaudeCodeLimits.AfterKillWait).ConfigureAwait(false);
                        }

                        if (_cancellation.IsCancellationRequested)
                        {
                            _batcher.Discard();
                            throw new OperationCanceledException(_cancellation);
                        }

                        _facts.ExitCode = _process.Exited.IsCompleted ? _process.Exited.Result : (int?)null;
                        _facts.StandardErrorTail = await WaitAsync(stderrTask, TimeSpan.FromSeconds(2)).ConfigureAwait(false) ? stderrTask.Result : null;
                        Finish();
                    }
                }
                finally
                {
                    ContextUsage? usage;
                    bool succeeded;
                    lock (_gate)
                    {
                        usage = _usage;
                        succeeded = _facts.Result?.IsSuccess == true;
                    }

                    if (usage != null || succeeded)
                    {
                        _owner.RaiseContextMeasured(usage);
                    }

                    if (disposeNow)
                    {
                        _batcher.Discard();
                        _process.Dispose();
                    }
                }
            }

            /// <summary>Kết thúc lượt: đẩy nốt chữ, chọn câu lỗi nếu có.</summary>
            private void Finish()
            {
                ResultEvent? result;
                lock (_gate)
                {
                    result = _facts.Result;
                    if (result != null && result.IsSuccess && !_anyText && !string.IsNullOrEmpty(result.ResultText))
                    {
                        EmitTextLocked(result.ResultText!, null);
                    }
                }

                _batcher.Dispose();

                TurnFailure? failure;
                lock (_gate)
                {
                    failure = ClaudeErrorMapper.Map(_facts);
                }

                if (failure != null)
                {
                    if (failure.SessionLost)
                    {
                        _owner.ForgetSession(_generation);
                    }

                    string message = failure.Message;
                    bool nothingDone;
                    lock (_gate)
                    {
                        nothingDone = !_anyText && !_sawTool;
                    }

                    // Feedback F2: lượt có ảnh chưa làm được gì mà hỏng (mọi loại lỗi) thì không giữ phiên vừa nhận ảnh: khung chat trả
                    // file về để gửi lại, và bản chép phiên có thể chưa kịp ghi.
                    if (Images != null && !failure.SessionLost && nothingDone)
                    {
                        AbandonImageSession();
                        if (failure.Kind == ChatFailureKind.Other && MentionsImageInput())
                        {
                            message = AgentTexts.ImageRejected;
                        }
                    }

                    throw new ChatBackendException(message, failure.Kind);
                }

                TimeSpan duration = result?.DurationMs is long ms ? TimeSpan.FromMilliseconds(ms) : _sinceStart.Elapsed;
                _sink.ReportCompleted(AgentTexts.Completed(duration, OwnCost(result)));
            }

            /// <summary>Tiền của riêng lượt (null: không chắc, không hiện); lượt xong sạch thì nhớ tổng cho lượt sau.</summary>
            private double? OwnCost(ResultEvent? result)
            {
                if (result == null)
                {
                    return null;
                }

                double? own = TurnCost.Own(result.TotalCostUsd, Resumed, Forked, _runningVersion, result.SessionId, Baseline);
                if (result.IsSuccess && !_killed && !Forked && _facts.ExitCode == 0 && !_cancellation.IsCancellationRequested
                    && _runningVersion is ClaudeVersion version && result.SessionId is string session && TurnCost.IsAmount(result.TotalCostUsd))
                {
                    _owner.RememberCost(_generation, new CostBaseline(session, result.TotalCostUsd!.Value, version));
                }

                return own;
            }

            /// <summary>Feedback F2: lượt có ảnh chưa làm được gì (bị Dừng hay hỏng) thì trở về phiên trước lượt, và thôi nhớ mã phiên từ lượt này.</summary>
            private void AbandonImageSession()
            {
                lock (_gate)
                {
                    if (Images == null || _anyText || _sawTool)
                    {
                        return;
                    }

                    _sessionFrozen = true;
                    _owner.RestoreSession(_generation, SessionBefore);
                }
            }

            private bool MentionsImageInput()
            {
                var text = new StringBuilder();
                lock (_gate)
                {
                    text.Append(_facts.Result?.ResultText).Append('\n').Append(_facts.StandardErrorTail);
                    foreach (string error in _facts.Result?.Errors ?? Array.Empty<string>())
                    {
                        text.Append('\n').Append(error);
                    }
                }

                string all = text.ToString();
                return all.IndexOf("image", StringComparison.OrdinalIgnoreCase) >= 0 || all.IndexOf("input-format", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            /// <summary>Lượt bị Dừng: bỏ chữ đang gom; tiến trình đã được ra lệnh tắt; dọn khi luồng đọc xong (không chờ).</summary>
            private void Abandon(Task readerTask)
            {
                _batcher.Discard();
                _process.KillTree();
                DisposeWhenDone(readerTask);
            }

            private void DisposeWhenDone(Task readerTask)
            {
                readerTask.ContinueWith(
                    _ =>
                    {
                        try
                        {
                            _process.Dispose();
                        }
                        catch (Exception)
                        {
                            // Dọn dẹp sau khi huỷ: không còn ai chờ.
                        }
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            /// <summary>Canh giờ lượt. Trả về true nếu đã phải tắt tiến trình (và đã chờ nó, cùng luồng đọc, trong
            /// <see cref="ClaudeCodeLimits.AfterKillWait"/>).</summary>
            private async Task<bool> WatchAsync(Task readerTask)
            {
                bool silenceNoticeShown = false;
                bool killedAfterResult = false;
                while (!readerTask.IsCompleted)
                {
                    await Task.WhenAny(readerTask, Task.Delay(_options.WatchInterval)).ConfigureAwait(false);
                    if (_cancellation.IsCancellationRequested)
                    {
                        return false;
                    }

                    bool sawLine;
                    TimeSpan silent;
                    bool resultSeen;
                    lock (_gate)
                    {
                        sawLine = _facts.SawAnyLine;
                        silent = _sinceActivity.Elapsed;
                        resultSeen = _facts.Result != null;
                    }

                    if (!sawLine && _sinceStart.Elapsed >= _options.StartupTimeout)
                    {
                        lock (_gate)
                        {
                            _facts.StartupTimedOut = true;
                        }

                        await KillAndWaitAsync(readerTask).ConfigureAwait(false);
                        return true;
                    }

                    if (_process.Exited.IsCompleted)
                    {
                        // claude.exe đã thoát mà ống stdout vẫn chưa đóng: một tiến trình cháu còn giữ ống. Chờ thêm một khoảng
                        // cho phần đầu ra còn lại, rồi tắt cả cây và thôi chờ (không treo lượt mãi; lỗi 6 của bước test GĐ2).
                        if (!_sinceExit.IsRunning)
                        {
                            _sinceExit.Start();
                        }
                        else if (_sinceExit.Elapsed >= _options.ExitAfterResultGrace)
                        {
                            await KillAndWaitAsync(readerTask).ConfigureAwait(false);
                            return true;
                        }
                    }

                    if (resultSeen)
                    {
                        if (!killedAfterResult && _sinceResult.Elapsed >= _options.ExitAfterResultGrace)
                        {
                            killedAfterResult = true;
                            await KillAndWaitAsync(readerTask).ConfigureAwait(false);
                            return true;
                        }
                    }
                    else if (sawLine && !silenceNoticeShown && silent >= _options.SilenceNotice)
                    {
                        silenceNoticeShown = true;
                        _sink.ReportNotice(AgentTexts.NoticeStillWaiting(silent));
                    }
                }

                return false;
            }

            /// <summary>Tắt cả cây tiến trình rồi chờ luồng đọc xong và tiến trình thoát, chung một hạn.</summary>
            private async Task KillAndWaitAsync(Task readerTask)
            {
                _process.KillTree();
                var waited = Stopwatch.StartNew();
                await WaitAsync(readerTask, ClaudeCodeLimits.AfterKillWait).ConfigureAwait(false);
                TimeSpan left = ClaudeCodeLimits.AfterKillWait - waited.Elapsed;
                if (left > TimeSpan.Zero)
                {
                    await WaitAsync(_process.Exited, left).ConfigureAwait(false);
                }
            }

            private void WritePromptInBackground(string prompt)
            {
                Stream? input = _process.StandardInput;
                if (input == null)
                {
                    return;
                }

                Task.Run(() =>
                {
                    try
                    {
                        // Feedback F2: lượt có ảnh bọc chữ (đã tách @) và ảnh thành một dòng stream-json.
                        byte[] bytes = new UTF8Encoding(false).GetBytes(Images == null ? prompt : AttachmentPrompt.StreamJsonLine(prompt, Images));
                        input.Write(bytes, 0, bytes.Length);
                        input.Flush();
                    }
                    catch (Exception)
                    {
                        // claude thoát trước khi đọc hết (lỗi khởi động, bị Dừng): lỗi thật sẽ đọc từ luồng JSON / mã thoát.
                    }
                    finally
                    {
                        ProcessCapture.TryClose(input);
                    }
                });
            }

            private void ReadLoop()
            {
                Stream? output = _process.StandardOutput;
                if (output == null)
                {
                    return;
                }

                try
                {
                    var reader = new Utf8LineReader(output, MaxLineBytes);
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        lock (_gate)
                        {
                            _facts.SawAnyLine = true;
                            _sinceActivity.Restart();
                        }

                        ClaudeEvent? ev = ClaudeStreamParser.Parse(line);
                        if (ev != null)
                        {
                            Handle(ev);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException)
                {
                    // Ống bị đóng khi tiến trình bị tắt: kết thúc đọc.
                }
            }

            private void Handle(ClaudeEvent ev)
            {
                if (ev.SessionId != null)
                {
                    // Nhớ cả khi lượt bị Dừng: cuộc trò chuyện vẫn mở lại được (trừ khi đã bấm Cuộc trò chuyện mới).
                    lock (_gate)
                    {
                        if (!_sessionFrozen)
                        {
                            _owner.RememberSession(_generation, ev.SessionId);
                        }
                    }
                }

                if (_cancellation.IsCancellationRequested)
                {
                    return;
                }

                switch (ev)
                {
                    case InitEvent init:
                        lock (_gate)
                        {
                            _facts.SawInit = true;
                            _runningVersion = RunningVersion(init.ClaudeCodeVersion);
                        }

                        CheckMcp(init);
                        break;
                    case MessageStartEvent start:
                        lock (_gate)
                        {
                            _currentMessageId = start.MessageId;
                            _callModel = start.Model;
                            _callInput = start.InputTokens;
                        }

                        break;
                    case TextDeltaEvent delta:
                        ReportAnswering();
                        lock (_gate)
                        {
                            _deltasSinceAssistant++;
                            if (_currentMessageId != null)
                            {
                                _messagesWithDeltas.Add(_currentMessageId);
                            }

                            EmitTextLocked(delta.Text, _currentMessageId);
                        }

                        break;
                    case ToolUseEvent tool:
                        ReportTool(tool.ToolName);
                        ReportToolStep(tool.ToolUseId, tool.ToolName);
                        break;
                    case ToolResultEvent toolResult:
                        foreach (ToolResultItem item in toolResult.Results)
                        {
                            ReportToolStepFinished(item);
                        }

                        break;
                    case AssistantMessageEvent message:
                        HandleAssistant(message);
                        break;
                    case ApiRetryEvent retry:
                        HandleRetry(retry);
                        break;
                    case ActivityEvent activity when activity.CallOutputTokens is long output:
                        NoteCall(output, activity.CallInputTokens);
                        break;
                    case ActivityEvent activity when activity.Compaction is CompactionPhase phase:
                        if (phase == CompactionPhase.Completed)
                        {
                            _owner.DropContext(_generation);
                        }

                        _batcher.Flush();
                        if (_compaction.Report(phase))
                        {
                            lock (_gate)
                            {
                                _answeringReported = false;
                            }
                        }

                        break;
                    case RateLimitEvent rateLimit:
                        if (string.Equals(rateLimit.Status, "rejected", StringComparison.Ordinal))
                        {
                            lock (_gate)
                            {
                                _facts.RejectedRateLimit = rateLimit;
                            }
                        }
                        else if (string.Equals(rateLimit.Status, "allowed_warning", StringComparison.Ordinal))
                        {
                            ReportUsageWarning(rateLimit);
                        }

                        break;
                    case ResultEvent result:
                        lock (_gate)
                        {
                            _facts.Result = result;
                            _sinceResult.Restart();
                            long? window = ModelWindow.For(result.ModelWindows, _callModel);
                            if (_usage != null && window >= _usage.Tokens)
                            {
                                _usage = new ContextUsage(_usage.Tokens, window, _usage.MeasuredAt);
                            }
                        }

                        _owner.NoteWindow(_generation, result.ModelWindows);
                        break;
                }
            }

            /// <summary>Phiên bản trong sự kiện mở đầu (tiến trình đang chạy thật); chỉ nhận bản phát hành "x.y.z".</summary>
            private static ClaudeVersion? RunningVersion(string? text)
            {
                string output = text + " (Claude Code)";
                return text != null && ClaudeVersion.TryParseVersionOutput(output, out ClaudeVersion version) && ClaudeVersion.IsPlainRelease(output)
                    ? version
                    : (ClaudeVersion?)null;
            }

            /// <summary>Một lần gọi model vừa xong: ghi độ dài cuộc trò chuyện (đầu vào của lần gọi đó cộng phần trả ra).</summary>
            private void NoteCall(long output, long? deltaInput)
            {
                lock (_gate)
                {
                    long? input = _callInput ?? deltaInput;
                    _callInput = null;
                    if (input == null || _sessionFrozen)
                    {
                        return;
                    }

                    _usage = _owner.NoteContext(_generation, input.Value + output, _callModel);
                }
            }

            /// <summary>Đợt UX (nhóm C): Claude Code báo sắp hết hạn mức. Mỗi lượt báo một lần; bên nhận không cài giao diện thì bỏ qua.</summary>
            private void ReportUsageWarning(RateLimitEvent rateLimit)
            {
                if (!(_sink is IUsageWarningSink warningSink))
                {
                    return;
                }

                lock (_gate)
                {
                    if (_usageWarningShown)
                    {
                        return;
                    }

                    _usageWarningShown = true;
                }

                warningSink.ReportUsageWarning(new UsageWarning(rateLimit.UsedPercent, rateLimit.ResetsAt, AgentTexts.UsageWarning(rateLimit.UsedPercent, rateLimit.ResetsAt)));
            }

            private void HandleAssistant(AssistantMessageEvent message)
            {
                bool hadDeltas;
                lock (_gate)
                {
                    hadDeltas = _deltasSinceAssistant > 0 || (message.MessageId != null && _messagesWithDeltas.Contains(message.MessageId));
                    _deltasSinceAssistant = 0;
                    if (message.Error != null)
                    {
                        // Tin báo lỗi (vd chưa đăng nhập): không hiện chữ tiếng Anh, cuối lượt đổi thành câu tiếng Việt.
                        _facts.AssistantError = message.Error;
                        return;
                    }
                }

                if (!hadDeltas && message.Text.Length > 0)
                {
                    ReportAnswering();
                    lock (_gate)
                    {
                        EmitTextLocked(message.Text, message.MessageId);
                    }
                }

                if (!hadDeltas)
                {
                    foreach (string tool in message.ToolNames)
                    {
                        ReportTool(tool);
                    }
                }

                for (int i = 0; i < message.ToolNames.Count; i++)
                {
                    // Mỗi lệnh chỉ thành một bước một lần dù tới cả từ luồng từng phần lẫn tin hoàn chỉnh (khớp theo mã lời gọi).
                    ReportToolStep(i < message.ToolIds.Count ? message.ToolIds[i] : null, message.ToolNames[i]);
                }
            }

            private readonly HashSet<string> _stepIds = new HashSet<string>(StringComparer.Ordinal);
            private int _stepAnonymous;

            /// <summary>Đợt UX 2, đợt B (U11): lệnh của add-in là một bước trong danh sách "Việc đã làm".</summary>
            private void ReportToolStep(string? id, string toolName)
            {
                if (!(_sink is IToolStepSink stepSink))
                {
                    return;
                }

                string prefix = "mcp__" + _options.McpServerName + "__";
                if (!toolName.StartsWith(prefix, StringComparison.Ordinal) || toolName.Length == prefix.Length)
                {
                    return; // công cụ nội bộ của Claude Code (vd ToolSearch) không phải một việc của add-in
                }

                string shown = DisplayToolName(toolName, _options.McpServerName);
                if (IsHidden(shown))
                {
                    return; // trước khi nhớ id: kết quả của lệnh này cũng không được báo
                }

                string key;
                lock (_gate)
                {
                    key = string.IsNullOrEmpty(id) ? "#" + (++_stepAnonymous).ToString(System.Globalization.CultureInfo.InvariantCulture) : id!;
                    if (!_stepIds.Add(key))
                    {
                        return;
                    }
                }

                if (_options.ToolDisplayNames != null && _options.ToolDisplayNames.TryGetValue(shown, out string? vietnamese) && !string.IsNullOrEmpty(vietnamese))
                {
                    shown = vietnamese;
                }

                _batcher.Flush();
                stepSink.ReportToolStarted(key, shown);
            }

            private void ReportToolStepFinished(ToolResultItem item)
            {
                if (!(_sink is IToolStepSink stepSink))
                {
                    return;
                }

                lock (_gate)
                {
                    if (!_stepIds.Contains(item.ToolUseId))
                    {
                        return;
                    }
                }

                stepSink.ReportToolFinished(item.ToolUseId, item.IsError);
            }

            private void HandleRetry(ApiRetryEvent retry)
            {
                bool showNotice;
                lock (_gate)
                {
                    _facts.LastRetry = retry;
                    showNotice = !_retryNoticeShown;
                    _retryNoticeShown = true;
                    _answeringReported = false;
                }

                _batcher.Flush();
                _sink.ReportStatus(AgentTexts.StatusRetrying(retry.Attempt, retry.MaxRetries));
                if (showNotice)
                {
                    _sink.ReportNotice(AgentTexts.NoticeRetrying);
                }
            }

            private void CheckMcp(InitEvent init)
            {
                if (string.IsNullOrEmpty(_options.McpConfigPath))
                {
                    if (!string.IsNullOrEmpty(_options.McpUnavailableReason))
                    {
                        _sink.ReportNotice(AgentTexts.NoticeMcpStartFailed(_options.McpUnavailableReason!));
                    }

                    return;
                }

                if (!init.McpServers.TryGetValue(_options.McpServerName, out string? status))
                {
                    _sink.ReportNotice(AgentTexts.NoticeMcpMissing);
                }
                else if (!string.Equals(status, "connected", StringComparison.OrdinalIgnoreCase))
                {
                    _sink.ReportNotice(AgentTexts.NoticeMcpNotConnected(status));
                }
            }

            private void ReportAnswering()
            {
                lock (_gate)
                {
                    if (_answeringReported)
                    {
                        return;
                    }

                    _answeringReported = true;
                }

                _sink.ReportStatus(AgentTexts.StatusAnswering);
            }

            private void ReportTool(string toolName)
            {
                lock (_gate)
                {
                    _sawTool = true;
                    _answeringReported = false;
                }

                _batcher.Flush();
                string shown = DisplayToolName(toolName, _options.McpServerName);
                if (IsHidden(shown))
                {
                    return;
                }

                if (_options.ToolDisplayNames != null && _options.ToolDisplayNames.TryGetValue(shown, out string? vietnamese) && !string.IsNullOrEmpty(vietnamese))
                {
                    shown = vietnamese;
                }

                _sink.ReportStatus(AgentTexts.StatusUsingTool(shown));
            }

            private bool IsHidden(string name)
            {
                try
                {
                    return _options.ToolHidden?.Invoke(name) == true;
                }
                catch (Exception)
                {
                    return true;
                }
            }

            /// <summary>Thêm chữ vào câu trả lời; giữa hai tin khác nhau của Claude chèn một dòng trống.</summary>
            private void EmitTextLocked(string text, string? messageId)
            {
                if (_anyText && messageId != null && !string.Equals(messageId, _lastTextMessageId, StringComparison.Ordinal))
                {
                    text = "\n\n" + text;
                }

                _anyText = true;
                _lastTextMessageId = messageId ?? _lastTextMessageId;
                _batcher.Add(text);
            }

            private async Task<bool> WaitAsync(Task task, TimeSpan timeout)
            {
                if (task.IsCompleted)
                {
                    return true;
                }

                using (var stop = CancellationTokenSource.CreateLinkedTokenSource(_cancellation))
                {
                    Task delay = Task.Delay(timeout, stop.Token);
                    Task first = await Task.WhenAny(task, delay).ConfigureAwait(false);
                    stop.Cancel();
                    return first == task;
                }
            }
        }

        /// <summary>Tên lệnh hiện ở dòng trạng thái: bỏ tiền tố <c>mcp__aichatrevit__</c>.</summary>
        public static string DisplayToolName(string toolName, string mcpServerName)
        {
            string prefix = "mcp__" + mcpServerName + "__";
            return toolName.StartsWith(prefix, StringComparison.Ordinal) && toolName.Length > prefix.Length
                ? toolName.Substring(prefix.Length)
                : toolName;
        }
    }
}
