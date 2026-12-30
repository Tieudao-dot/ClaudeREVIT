using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    /// <summary>Kết quả một thao tác của khách (nút trên thẻ) hoặc một lần hỏi máy chủ.</summary>
    public enum DeviceActionOutcome
    {
        Done,

        /// <summary>Bản add-in chưa nối máy chủ quản lý.</summary>
        NotConnected,

        NoMachineCode,

        /// <summary>Bấm lại quá nhanh (dưới <see cref="DeviceLimits.ManualCheckMinInterval"/>).</summary>
        TooSoon,

        /// <summary>Đang có một lời gọi khác chạy.</summary>
        Busy,

        NoNetwork,

        ServerNoAnswer,

        /// <summary>Máy chủ chưa dựng xong (lỗi không ký, trang HTML, <c>CHUA_DUNG_SHEET</c>, <c>CHUA_CAU_HINH</c>, <c>LOI_MAY_CHU</c>).</summary>
        ServerNotReady,

        /// <summary>Trả lời sai chữ ký, của máy khác, phát lại, hay lỗi lập trình (<c>YEU_CAU_HONG</c>…).</summary>
        BadData,

        KeyBadFormat,

        KeyWrong,

        MachineDisabled,

        /// <summary><c>QUA_GIOI_HAN</c>, <c>BAN</c>: thử lại sau.</summary>
        TryLater,

        OfflineCodeInvalid,

        OfflineCodeExpired,

        OfflineCodeOld,

        WrongMachine,

        Cancelled,
    }

    public sealed class DeviceActionResult
    {
        public DeviceActionResult(DeviceActionOutcome outcome, bool emailSent = false)
        {
            Outcome = outcome;
            EmailSent = emailSent;
        }

        public DeviceActionOutcome Outcome { get; }

        /// <summary>Máy chủ đã gửi email cho chủ dự án (chỉ với "Gửi yêu cầu kích hoạt").</summary>
        public bool EmailSent { get; }
    }

    /// <summary>Lần hỏi máy chủ gần nhất hỏng vì đâu (thẻ phân biệt "không có mạng" và "máy chủ không trả lời").</summary>
    public enum DeviceCheckFailure
    {
        None,
        NoNetwork,
        ServerNoAnswer,
        ServerNotReady,
        BadData,
    }

    public sealed class DeviceServiceOptions
    {
        public DeviceServiceOptions(DeviceServerConfig config, IDeviceStateStore store, IDeviceTransport transport, MachineInfo machine)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Store = store ?? throw new ArgumentNullException(nameof(store));
            Transport = transport ?? throw new ArgumentNullException(nameof(transport));
            Machine = machine ?? throw new ArgumentNullException(nameof(machine));
        }

        public DeviceServerConfig Config { get; }

        public IDeviceStateStore Store { get; }

        public IDeviceTransport Transport { get; }

        public MachineInfo Machine { get; }

        /// <summary>Số phiên bản Claude Code (chỉ số, Đ6). Null thì không gửi.</summary>
        public Func<CancellationToken, Task<string?>>? ClaudeCodeVersion { get; set; }

        /// <summary>Đồng hồ (giờ UTC); test thay bằng đồng hồ giả.</summary>
        public Func<DateTime>? ClockUtc { get; set; }

        /// <summary>Chờ (test thay để chạy vòng hỏi định kỳ không phải chờ thật).</summary>
        public Func<TimeSpan, CancellationToken, Task>? Delay { get; set; }

        public Random? Random { get; set; }

        /// <summary>
        /// Khách đã đồng ý bước "Dữ liệu add-in gửi cho chủ plugin" của màn hình lần chạy đầu chưa. Chưa thì add-in KHÔNG tự hỏi
        /// máy chủ (lịch hỏi định kỳ, hỏi lại khi bấm Gửi): bước đó nói "đồng ý để add-in gửi", nên không gửi trước khi đồng ý.
        /// Nút khách tự bấm trên thẻ vẫn gửi. Null: coi như đã đồng ý (test). Hàm ném lỗi: coi như chưa.
        /// </summary>
        public Func<bool>? MaySendAutomatically { get; set; }

        /// <summary>Thư mục ghi <see cref="UninstallReportFile"/> (null: không ghi).</summary>
        public string? UninstallReportFolder { get; set; }

        /// <summary>
        /// Nơi lưu skill <c>Admin</c> (phần D). Null: không đồng bộ skill Admin. Sau mỗi lần hỏi trạng thái thành công, dịch vụ xoá
        /// skill không còn trong danh sách có chữ ký và tải skill thiếu / đã đổi (giao-thuc.md mục 2.4, 5.5).
        /// </summary>
        public IAdminSkillStore? AdminSkillStore { get; set; }
    }

    /// <summary>
    /// Phần quản lý thiết bị trong add-in: đọc trạng thái đã lưu (kiểm chữ ký), hỏi máy chủ ở luồng nền theo chu kỳ, xử lý
    /// các nút của khách, và trả lời "lượt chat mới có được chạy không" ngay lập tức, không chờ mạng (spec.md mục 9.1).
    /// Không lớp nào ở đây chạm Revit API hay giao diện; sự kiện <see cref="Changed"/> có thể đến từ luồng nền.
    /// </summary>
    public sealed class DeviceService : IDisposable
    {
        private readonly object _gate = new object();
        private readonly DeviceServiceOptions _options;
        private readonly Func<DateTime> _clock;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private readonly Random _random;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();

        private DeviceState _state = new DeviceState();
        private DeviceReply? _saved;
        private bool _savedInvalid;
        private string? _verifiedContent;
        private string? _verifiedSignature;
        private bool _loaded;
        private bool _storeBroken;
        private long _applied; // số bản đã áp vào bộ nhớ (đọc, ghi trong _gate)
        private int _busy;
        private readonly ManualLimit _checkLimit = new ManualLimit();
        private readonly ManualLimit _activationLimit = new ManualLimit();
        private DeviceCheckFailure _lastFailure;
        private DateTime? _lastFailureUtc;
        private string? _lastProblem;
        private Task? _loop;
        private bool _disposed;

        public DeviceService(DeviceServiceOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _clock = options.ClockUtc ?? (() => DateTime.UtcNow);
            _delay = options.Delay ?? ((span, token) => Task.Delay(span, token));
            _random = options.Random ?? new Random();
        }

        /// <summary>Trạng thái hoặc lần hỏi đổi (có thể gọi từ luồng nền).</summary>
        public event EventHandler? Changed;

        public DeviceServerConfig Config => _options.Config;

        public MachineInfo Machine => _options.Machine;

        public string? MachineCode => _options.Machine.MachineCode;

        /// <summary>Có hỏi máy chủ không: bản add-in đã điền link và khoá công khai thật, và có mã máy.</summary>
        public bool IsActive => Config.IsConnected && MachineCode != null;

        public DeviceCheckFailure LastFailure
        {
            get { lock (_gate) { return _lastFailure; } }
        }

        public DateTime? LastFailureUtc
        {
            get { lock (_gate) { return _lastFailureUtc; } }
        }

        /// <summary>Trục trặc kỹ thuật gần nhất (mã lỗi, loại lỗi phong bì) cho cửa sổ Giới thiệu; không phải chữ của máy chủ.</summary>
        public string? LastProblem
        {
            get { lock (_gate) { return _lastProblem; } }
        }

        public DateTime? LastCheckUtc
        {
            get { lock (_gate) { return _state.LastCheckUtc; } }
        }

        /// <summary>Dữ liệu đã gửi lần gần nhất (không có nonce, key) để khách xem.</summary>
        public string? LastSentJson
        {
            get { lock (_gate) { return _state.LastSentJson; } }
        }

        public DateTime? LastSentUtc
        {
            get { lock (_gate) { return _state.LastSentUtc; } }
        }

        public bool IsBusy => Volatile.Read(ref _busy) != 0;

        /// <summary>
        /// Danh sách skill <c>Admin</c> của phong bì đã lưu, đã kiểm lại chữ ký và mã máy (giao-thuc.md mục 5.5). Null: chưa nối máy
        /// chủ, chưa có phong bì, phong bì hỏng hay máy không Active — không nạp skill Admin nào. Không gọi mạng.
        /// </summary>
        public IReadOnlyList<AdminSkillInfo>? AdminSkills
        {
            get
            {
                if (!IsActive)
                {
                    return null;
                }

                Reload();
                lock (_gate)
                {
                    return _savedInvalid ? null : _saved?.Machine?.Skills;
                }
            }
        }

        /// <summary>Tình trạng lúc này, tính lại theo đồng hồ (hạn tới cả khi không có mạng). Không gọi mạng.</summary>
        public DeviceStatus Status
        {
            get
            {
                DateTime now = _clock();
                if (!Config.IsConnected)
                {
                    return new DeviceStatus(DeviceStatusKind.NotConnected, now);
                }

                if (MachineCode == null)
                {
                    return new DeviceStatus(DeviceStatusKind.NoMachineCode, now);
                }

                if (!Volatile.Read(ref _loaded))
                {
                    Reload();
                }

                lock (_gate)
                {
                    return DeviceEvaluator.Evaluate(_saved, _savedInvalid, now, _state, _options.Machine.AddinVersion);
                }
            }
        }

        /// <summary>Đọc file trạng thái và kiểm chữ ký (vài KB, một phép kiểm RSA). Gọi lúc mở khung chat, không gọi mạng.</summary>
        public void Load()
        {
            if (IsActive)
            {
                Reload();
            }
        }

        /// <summary>Bắt đầu hỏi máy chủ ở luồng nền: lần đầu sau trễ ngẫu nhiên, rồi mỗi <see cref="DeviceLimits.PollInterval"/>.</summary>
        public void Start()
        {
            if (!IsActive || _loop != null)
            {
                return;
            }

            Load();
            if (_options.UninstallReportFolder != null)
            {
                UninstallReportFile.Write(_options.UninstallReportFolder, MachineCode!, Config.WebApp!, Machine.AddinVersion);
            }

            CancellationToken token = _stop.Token;
            _loop = Task.Run(() => RunLoopAsync(token));
        }

        /// <summary>
        /// Gọi lúc khách bấm Gửi, trước khi chạy lượt: quyết theo trạng thái đã lưu và đồng hồ, không chờ mạng. Ghi mốc giờ
        /// lớn nhất từng thấy; lần hỏi trước đã quá <see cref="DeviceLimits.RecheckOnSendAfter"/> thì hỏi lại ở luồng nền
        /// (kết quả áp cho lượt sau, Đ10).
        /// </summary>
        public DeviceStatus CheckBeforeTurn()
        {
            if (!IsActive)
            {
                return Status;
            }

            Reload();
            DateTime now = _clock();
            DeviceStatus status = Status;
            DateTime? maxSeen;
            DateTime? lastCheck;
            lock (_gate)
            {
                maxSeen = _state.MaxSeenUtc;
                lastCheck = _state.LastCheckUtc;
            }

            if (status.Kind != DeviceStatusKind.ClockBehind && (!maxSeen.HasValue || now > maxSeen.Value + TimeSpan.FromMinutes(1)))
            {
                SafeUpdate(s =>
                {
                    if (!s.MaxSeenUtc.HasValue || now > s.MaxSeenUtc.Value)
                    {
                        s.MaxSeenUtc = Truncate(now);
                    }
                });
            }

            if ((!lastCheck.HasValue || now - lastCheck.Value >= DeviceLimits.RecheckOnSendAfter || now < lastCheck.Value) && MaySendNow())
            {
                _ = Task.Run(() => CheckCoreAsync(DeviceRequest.Status, null, _stop.Token));
            }

            return status;
        }

        /// <summary>
        /// Nút "Kiểm tra lại": tối đa một lần gửi mỗi <see cref="DeviceLimits.ManualCheckMinInterval"/>, tính như
        /// <see cref="RequestActivationAsync"/>.
        /// </summary>
        public Task<DeviceActionResult> CheckNowAsync(CancellationToken cancellationToken = default) =>
            CheckCoreAsync(DeviceRequest.Status, null, cancellationToken, new ManualClick(_checkLimit, _clock()));

        /// <summary>
        /// Nút "Gửi yêu cầu kích hoạt": tối đa một lần gửi mỗi <see cref="DeviceLimits.ManualCheckMinInterval"/>. Giờ bấm chỉ được
        /// ghi khi yêu cầu thật sự gửi đi (gửi hỏng vẫn tính): lần bấm trúng lúc đang hỏi máy chủ (<see cref="DeviceActionOutcome.Busy"/>)
        /// không gửi gì nên không chặn lần bấm sau.
        /// </summary>
        public Task<DeviceActionResult> RequestActivationAsync(CancellationToken cancellationToken = default) =>
            CheckCoreAsync(DeviceRequest.RequestActivation, null, cancellationToken, new ManualClick(_activationLimit, _clock()));

        /// <summary>Nhập key: kiểm dạng ngay trên máy (sai dạng thì không gửi), rồi hỏi máy chủ.</summary>
        public Task<DeviceActionResult> EnterKeyAsync(string? typed, CancellationToken cancellationToken = default)
        {
            if (!IsActive)
            {
                return Task.FromResult(new DeviceActionResult(Config.IsConnected ? DeviceActionOutcome.NoMachineCode : DeviceActionOutcome.NotConnected));
            }

            if (typed == null || typed.Length > DeviceLimits.MaxKeyInputChars || !DeviceKey.TryNormalize(typed, out string key))
            {
                return Task.FromResult(new DeviceActionResult(DeviceActionOutcome.KeyBadFormat));
            }

            return CheckCoreAsync(DeviceRequest.EnterKey, key, cancellationToken);
        }

        /// <summary>Dán mã kích hoạt ngoại tuyến (giao-thuc.md mục 8). Không gọi mạng.</summary>
        public DeviceActionResult ApplyOfflineCode(string? text)
        {
            if (!IsActive)
            {
                return new DeviceActionResult(Config.IsConnected ? DeviceActionOutcome.NoMachineCode : DeviceActionOutcome.NotConnected);
            }

            if (text == null || text.Length > DeviceLimits.MaxOfflineCodeChars)
            {
                return new DeviceActionResult(DeviceActionOutcome.OfflineCodeInvalid);
            }

            Reload();
            DateTime now = _clock();
            DateTime? savedTime;
            lock (_gate)
            {
                savedTime = _saved?.ServerTimeUtc;
            }

            EnvelopeCheck check = EnvelopeReader.ReadOfflineCode(text, Config.PublicKey!, MachineCode!, now, savedTime);
            switch (check.Problem)
            {
                case EnvelopeProblem.None:
                    break;
                case EnvelopeProblem.WrongMachine:
                    return new DeviceActionResult(DeviceActionOutcome.WrongMachine);
                case EnvelopeProblem.OfflineCodeExpired:
                    return new DeviceActionResult(DeviceActionOutcome.OfflineCodeExpired);
                case EnvelopeProblem.OfflineCodeOld:
                    return new DeviceActionResult(DeviceActionOutcome.OfflineCodeOld);
                default:
                    return new DeviceActionResult(DeviceActionOutcome.OfflineCodeInvalid);
            }

            DeviceReply reply = check.Reply!;
            SafeUpdate(s =>
            {
                s.EnvelopeContent = check.Content;
                s.EnvelopeSignature = check.Signature;
                s.RememberServerInfo(reply.Machine!);
                if (!s.MaxSeenUtc.HasValue || reply.ServerTimeUtc > s.MaxSeenUtc.Value)
                {
                    s.MaxSeenUtc = reply.ServerTimeUtc;
                }
            });
            if (_options.AdminSkillStore != null)
            {
                var sync = new AdminSkillSync(_options, _options.AdminSkillStore);
                sync.ApplyOffline(reply.Machine!.Skills);
                if (sync.Problem != null)
                {
                    RememberProblem(sync.Problem);
                }
            }

            OnChanged();
            return new DeviceActionResult(DeviceActionOutcome.Done);
        }

        /// <summary>Khách bấm "Đã đọc" trên thẻ tin nhắn.</summary>
        public void MarkMessageRead(string id)
        {
            if (!string.IsNullOrEmpty(id) && IsActive)
            {
                SafeUpdate(s => DeviceState.Remember(s.ShownMessages, id));
                OnChanged();
            }
        }

        /// <summary>Khách bấm "Đã hiểu" trên thẻ sắp hết hạn (mỗi mốc một lần).</summary>
        public void MarkWarningSeen(string key)
        {
            if (!string.IsNullOrEmpty(key) && IsActive)
            {
                SafeUpdate(s => DeviceState.Remember(s.ShownWarnings, key));
                OnChanged();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _stop.Cancel();
            _stop.Dispose();
        }

        /// <summary>Đọc lại file (phiên Revit khác có thể vừa ghi); kiểm lại chữ ký khi phong bì đổi.</summary>
        internal void Reload()
        {
            if (!IsActive)
            {
                return;
            }

            while (true)
            {
                // Lấy số TRƯỚC khi xét _storeBroken: lượt ghi hỏng đặt cờ rồi mới áp bản trong bộ nhớ, nên không lọt khe giữa hai bước.
                long before = AppliedCount();
                if (Volatile.Read(ref _storeBroken) && Volatile.Read(ref _loaded))
                {
                    return;
                }

                if (TryApplyState(_options.Store.Read(), before))
                {
                    return;
                }
            }
        }

        private long AppliedCount()
        {
            lock (_gate)
            {
                return _applied;
            }
        }

        /// <summary>
        /// Áp một bản trạng thái vào bộ nhớ, CHỈ khi chưa có bản nào khác được áp kể từ <paramref name="before"/> (lấy trước lúc
        /// đọc / ghi). Đã có thì bản này có thể cũ hơn bản đang giữ: không áp, trả false để chỗ gọi đọc lại. Đọc / ghi đĩa và kiểm
        /// RSA đều nằm ngoài <see cref="_gate"/> nên luồng giao diện không phải chờ luồng nền.
        /// </summary>
        private bool TryApplyState(DeviceState state, long before)
        {
            lock (_gate)
            {
                if (_applied != before)
                {
                    return false;
                }

                if (_loaded && state.EnvelopeContent == _verifiedContent && state.EnvelopeSignature == _verifiedSignature)
                {
                    _state = state;
                    _applied++;
                    return true;
                }
            }

            DeviceReply? saved = null;
            bool invalid = false;
            if (state.EnvelopeContent != null || state.EnvelopeSignature != null)
            {
                EnvelopeCheck check = EnvelopeReader.ReadSaved(state.EnvelopeContent, state.EnvelopeSignature, Config.PublicKey!, MachineCode!);
                saved = check.Ok ? check.Reply : null;
                invalid = !check.Ok;
            }

            lock (_gate)
            {
                if (_applied != before)
                {
                    return false;
                }

                _applied++;
                _state = state;
                _saved = saved;
                _savedInvalid = invalid;
                _verifiedContent = state.EnvelopeContent;
                _verifiedSignature = state.EnvelopeSignature;
                Volatile.Write(ref _loaded, true);
                return true;
            }
        }

        private async Task RunLoopAsync(CancellationToken token)
        {
            try
            {
                double span = (DeviceLimits.FirstCheckDelayMax - DeviceLimits.FirstCheckDelayMin).TotalMilliseconds;
                double pick;
                lock (_random)
                {
                    pick = _random.NextDouble();
                }

                await _delay(DeviceLimits.FirstCheckDelayMin + TimeSpan.FromMilliseconds(span * pick), token).ConfigureAwait(false);
                while (!token.IsCancellationRequested)
                {
                    if (!MaySendNow())
                    {
                        // Khách chưa đồng ý gửi dữ liệu (màn hình lần chạy đầu): chưa hỏi; đồng ý xong thì hỏi trong vòng một phút.
                        await _delay(DeviceLimits.ConsentRecheckInterval, token).ConfigureAwait(false);
                        continue;
                    }

                    Reload();
                    if (!CheckedRecentlyByAnotherSession())
                    {
                        await CheckCoreAsync(DeviceRequest.Status, null, token).ConfigureAwait(false);
                    }

                    await _delay(DeviceLimits.PollInterval, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Revit đóng.
            }
            catch (Exception ex)
            {
                // Không bao giờ ném lỗi ra Revit.
                RememberProblem(ex.GetType().Name);
            }
        }

        private bool MaySendNow()
        {
            Func<bool>? consent = _options.MaySendAutomatically;
            if (consent == null)
            {
                return true;
            }

            try
            {
                return consent();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Máy đang được dùng và một phiên Revit khác vừa hỏi: khỏi hỏi lại (đỡ lượt chạy của máy chủ).</summary>
        private bool CheckedRecentlyByAnotherSession()
        {
            DateTime now = _clock();
            DateTime? last = LastCheckUtc;
            return Status.Kind == DeviceStatusKind.Active && last.HasValue && now >= last.Value && now - last.Value < DeviceLimits.SharedCheckFreshness;
        }

        private static bool IsTooSoon(DateTime? last, DateTime now) =>
            last.HasValue && now >= last.Value && now - last.Value < DeviceLimits.ManualCheckMinInterval;

        /// <summary><paramref name="click"/>: lần khách bấm nút có giới hạn một phút (null: hỏi nền, nhập key).</summary>
        private async Task<DeviceActionResult> CheckCoreAsync(string viec, string? key, CancellationToken cancellationToken, ManualClick? click = null)
        {
            if (!Config.IsConnected)
            {
                return new DeviceActionResult(DeviceActionOutcome.NotConnected);
            }

            if (MachineCode == null)
            {
                return new DeviceActionResult(DeviceActionOutcome.NoMachineCode);
            }

            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            {
                return new DeviceActionResult(DeviceActionOutcome.Busy);
            }

            // Xét sau khi đã giữ _busy (và ghi trước khi nhả): hai lần bấm không thể cùng lọt qua.
            if (click != null)
            {
                bool tooSoon;
                lock (_gate)
                {
                    tooSoon = IsTooSoon(click.Limit.LastSentUtc, click.AtUtc);
                }

                if (tooSoon)
                {
                    Volatile.Write(ref _busy, 0);
                    return new DeviceActionResult(DeviceActionOutcome.TooSoon);
                }
            }

            OnChanged();
            try
            {
                return await CheckOnceAsync(viec, key, cancellationToken, click).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return new DeviceActionResult(DeviceActionOutcome.Cancelled);
            }
            catch (Exception ex)
            {
                RememberProblem(ex.GetType().Name);
                return new DeviceActionResult(DeviceActionOutcome.BadData);
            }
            finally
            {
                Volatile.Write(ref _busy, 0);
                OnChanged();
            }
        }

        private async Task<DeviceActionResult> CheckOnceAsync(string viec, string? key, CancellationToken cancellationToken, ManualClick? click)
        {
            string? claude = null;
            if (_options.ClaudeCodeVersion != null)
            {
                try
                {
                    claude = await _options.ClaudeCodeVersion(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    claude = null;
                }
            }

            string nonce = DeviceRequest.NewNonce();
            JsonValue body = DeviceRequest.Build(viec, Machine, nonce, claude, key);
            string shown = DeviceRequest.ForDisplay(viec, Machine, claude);
            DateTime sentAt = _clock();
            if (click != null)
            {
                lock (_gate)
                {
                    click.Limit.LastSentUtc = click.AtUtc;
                }
            }

            TransportResult answer = await _options.Transport.PostAsync(Config.WebApp!, body.ToJson(), DeviceLimits.ServerTimeout, cancellationToken).ConfigureAwait(false);
            DateTime now = _clock();

            if (answer.Outcome != TransportOutcome.Answered)
            {
                DeviceCheckFailure failure = answer.Outcome == TransportOutcome.NoNetwork ? DeviceCheckFailure.NoNetwork : DeviceCheckFailure.ServerNoAnswer;
                Fail(failure, now, answer.Outcome.ToString(), shown, sentAt);
                return new DeviceActionResult(failure == DeviceCheckFailure.NoNetwork ? DeviceActionOutcome.NoNetwork : DeviceActionOutcome.ServerNoAnswer);
            }

            EnvelopeCheck check = EnvelopeReader.ReadResponse(answer.Body, Config.PublicKey!, MachineCode!, nonce, viec);
            if (!check.Ok)
            {
                bool notReady = check.Problem == EnvelopeProblem.NotJson || check.Problem == EnvelopeProblem.UnsignedError;
                string detail = check.Problem + (check.UnsignedErrorCode != null ? " " + SafeCode(check.UnsignedErrorCode) : string.Empty);
                Fail(notReady ? DeviceCheckFailure.ServerNotReady : DeviceCheckFailure.BadData, now, detail, shown, sentAt);
                return new DeviceActionResult(notReady ? DeviceActionOutcome.ServerNotReady : DeviceActionOutcome.BadData);
            }

            DeviceReply reply = check.Reply!;
            DeviceActionOutcome outcome = reply.Ok ? DeviceActionOutcome.Done : MapError(reply.ErrorCode);
            bool contact = reply.Ok || reply.Machine != null;

            SafeUpdate(s =>
            {
                s.LastSentJson = shown;
                s.LastSentUtc = Truncate(sentAt);
                if (reply.Machine != null)
                {
                    s.EnvelopeContent = check.Content;
                    s.EnvelopeSignature = check.Signature;
                    s.RememberServerInfo(reply.Machine);
                }

                // Giờ máy chủ có chữ ký là chuẩn: đặt lại mốc lớn nhất từng thấy (spec.md mục 9.2).
                s.MaxSeenUtc = reply.ServerTimeUtc;
                if (contact)
                {
                    s.LastCheckUtc = Truncate(now);
                }
            });

            lock (_gate)
            {
                if (outcome == DeviceActionOutcome.ServerNotReady || outcome == DeviceActionOutcome.BadData)
                {
                    _lastFailure = outcome == DeviceActionOutcome.ServerNotReady ? DeviceCheckFailure.ServerNotReady : DeviceCheckFailure.BadData;
                    _lastFailureUtc = now;
                    _lastProblem = SafeCode(reply.ErrorCode);
                }
                else
                {
                    _lastFailure = DeviceCheckFailure.None;
                    _lastFailureUtc = null;
                    if (!reply.Ok)
                    {
                        _lastProblem = SafeCode(reply.ErrorCode);
                    }
                }
            }

            if (reply.Machine != null && _options.AdminSkillStore != null)
            {
                // Skill Admin: đồng bộ theo danh sách vừa lưu. Lỗi ở đây không đổi kết quả lần hỏi trạng thái.
                var sync = new AdminSkillSync(_options, _options.AdminSkillStore);
                await sync.RunAsync(reply.Machine.Skills, cancellationToken).ConfigureAwait(false);
                if (sync.Problem != null)
                {
                    RememberProblem(sync.Problem);
                }
            }

            return new DeviceActionResult(outcome, reply.Ok && reply.EmailSent);
        }

        private static DeviceActionOutcome MapError(string? code)
        {
            switch (code)
            {
                case "KEY_SAI_DINH_DANG":
                    return DeviceActionOutcome.KeyBadFormat;
                case "KEY_SAI":
                    return DeviceActionOutcome.KeyWrong;
                case "MAY_BI_KHOA":
                    return DeviceActionOutcome.MachineDisabled;
                case "QUA_GIOI_HAN":
                case "BAN":
                    return DeviceActionOutcome.TryLater;
                case "CHUA_DUNG_SHEET":
                case "CHUA_CAU_HINH":
                case "LOI_MAY_CHU":
                    return DeviceActionOutcome.ServerNotReady;
                default:
                    return DeviceActionOutcome.BadData;
            }
        }

        /// <summary>Mã lỗi chỉ giữ chữ hoa và gạch dưới (để hiện trong cửa sổ Giới thiệu, không lấy chữ tự do từ máy chủ).</summary>
        private static string SafeCode(string? code)
        {
            if (code == null)
            {
                return string.Empty;
            }

            var text = new System.Text.StringBuilder();
            foreach (char c in code)
            {
                if (((c >= 'A' && c <= 'Z') || c == '_') && text.Length < 32)
                {
                    text.Append(c);
                }
            }

            return text.ToString();
        }

        private void Fail(DeviceCheckFailure failure, DateTime now, string detail, string shown, DateTime sentAt)
        {
            SafeUpdate(s =>
            {
                s.LastSentJson = shown;
                s.LastSentUtc = Truncate(sentAt);
            });
            lock (_gate)
            {
                _lastFailure = failure;
                _lastFailureUtc = now;
                _lastProblem = detail;
            }
        }

        private void RememberProblem(string detail)
        {
            lock (_gate)
            {
                _lastProblem = detail;
            }
        }

        /// <summary>
        /// Ghi file trong khoá. Thư mục không ghi được thì chỉ đổi bản trong bộ nhớ cho tới khi đóng Revit (không khoá oan vì
        /// lỗi đĩa: phong bì vẫn phải qua kiểm chữ ký như thường).
        /// </summary>
        private void SafeUpdate(Action<DeviceState> change)
        {
            long before = AppliedCount();
            DeviceState updated;
            try
            {
                updated = _options.Store.Update(change);
                Volatile.Write(ref _storeBroken, false); // Ghi lại được: đọc lại file như thường (phiên Revit khác có thể ghi).
            }
            catch (Exception ex)
            {
                RememberProblem(ex.GetType().Name);
                Volatile.Write(ref _storeBroken, true);
                do
                {
                    lock (_gate)
                    {
                        updated = _state.Clone();
                        before = _applied;
                    }

                    change(updated);
                }
                while (!TryApplyState(updated, before)); // bản trong bộ nhớ vừa đổi: làm lại trên bản mới

                return;
            }

            if (!TryApplyState(updated, before))
            {
                Reload(); // có bản khác áp xen giữa: đọc lại file (đã gồm lần ghi này) thay vì đè bằng bản có thể cũ
            }
        }

        private static DateTime Truncate(DateTime utc) => new DateTime(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);

        /// <summary>Giới hạn một phút của một nút: giờ bấm của lần gần nhất đã thật sự gửi (đọc, ghi trong <see cref="_gate"/>).</summary>
        private sealed class ManualLimit
        {
            public DateTime? LastSentUtc;
        }

        private sealed class ManualClick
        {
            public ManualClick(ManualLimit limit, DateTime atUtc)
            {
                Limit = limit;
                AtUtc = atUtc;
            }

            public ManualLimit Limit { get; }

            public DateTime AtUtc { get; }
        }

        private void OnChanged()
        {
            try
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                RememberProblem(ex.GetType().Name);
            }
        }
    }
}
