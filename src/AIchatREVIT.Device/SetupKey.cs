using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Kết quả một bước "key lúc cài đặt". Chương trình phụ của bộ cài ghi đúng tên mã (<see cref="SetupKeyCommand.Code"/>) ra file;
    /// chữ khách thấy nằm ở bộ cài (installer/Vietnamese.isl), không ở đây.
    /// </summary>
    public enum SetupKeyResult
    {
        /// <summary>Không phải hỏi key: máy đã được duyệt hay đã từng nhập key đúng.</summary>
        NotNeeded,

        /// <summary>Phải nhập key (chưa hỏi máy chủ, hoặc không có thông tin email).</summary>
        NeedKey,

        NeedKeySent,

        NeedKeySentBefore,

        NeedKeyNotSent,

        /// <summary>Key hay mã ngoại tuyến đúng: cho cài.</summary>
        KeyAccepted,

        KeyBadFormat,

        KeyWrong,

        /// <summary>Nhập key sai quá nhiều lần.</summary>
        TooMany,

        /// <summary>Máy chủ đang bận hay đã nhận quá nhiều yêu cầu.</summary>
        Busy,

        NoNetwork,

        ServerNotReady,

        BadData,

        MachineDisabled,

        NoMachineCode,

        /// <summary>DLL không mang link máy chủ: với bộ cài có bước key đây là lỗi đóng gói, không cho cài.</summary>
        NotConnected,

        OfflineCodeInvalid,

        OfflineCodeExpired,

        OfflineCodeOld,

        WrongMachine,
    }

    public sealed class SetupKeyOptions
    {
        public SetupKeyOptions(DeviceServerConfig config, IDeviceTransport transport, MachineInfo machine, string dataDirectory)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Transport = transport ?? throw new ArgumentNullException(nameof(transport));
            Machine = machine ?? throw new ArgumentNullException(nameof(machine));
            if (string.IsNullOrEmpty(dataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(dataDirectory));
            }

            DataDirectory = dataDirectory;
        }

        public DeviceServerConfig Config { get; }

        public IDeviceTransport Transport { get; }

        public MachineInfo Machine { get; }

        /// <summary><c>%LocalAppData%\AIchatREVIT</c> (cùng thư mục add-in dùng).</summary>
        public string DataDirectory { get; }

        public Func<DateTime>? ClockUtc { get; set; }
    }

    /// <summary>
    /// Mọi quyết định của bước "key lúc cài đặt" (docs/key-cai-dat/ke-hoach.md). Chỉ tin phong bì đúng chữ ký, đúng máy, đúng nonce và
    /// loại việc. Phong bì của hai việc <c>xinCaiDat</c>, <c>keyCaiDat</c> (<c>may</c> = null) KHÔNG bao giờ ghi vào file trạng thái
    /// của add-in.
    /// </summary>
    public sealed class SetupKeyFlow
    {
        /// <summary>Phong bì ký của lần nhập key đúng, để cài lại không phải hỏi.</summary>
        public const string CertificateFileName = "chung-nhan-cai.json";

        /// <summary>Đánh dấu máy chủ đã gửi email key cho mã máy này (mở lại bộ cài thì không tự gửi nữa).</summary>
        public const string SentMarkerFileName = "da-xin-key.txt";

        private readonly SetupKeyOptions _options;
        private readonly DeviceStateFile _state;

        public SetupKeyFlow(SetupKeyOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _state = new DeviceStateFile(options.DataDirectory);
        }

        /// <summary>Mã máy để khách đọc cho chủ plugin; null khi không tính được.</summary>
        public string? MachineCodeForDisplay => _options.Machine.MachineCode;

        private string? MachineCode => _options.Machine.MachineCode;

        private string CertificatePath => Path.Combine(_state.Folder, CertificateFileName);

        private string SentMarkerPath => Path.Combine(_state.Folder, SentMarkerFileName);

        /// <summary>Không gọi mạng: <c>NotNeeded</c> khi máy còn giấy tờ có chữ ký, không thì <c>NeedKey</c>.</summary>
        public SetupKeyResult CheckLocal()
        {
            SetupKeyResult? unusable = Unusable();
            if (unusable.HasValue)
            {
                return unusable.Value;
            }

            DeviceState state = _state.Read();
            if (state.EnvelopeContent != null)
            {
                EnvelopeCheck saved = EnvelopeReader.ReadSaved(state.EnvelopeContent, state.EnvelopeSignature, _options.Config.PublicKey!, MachineCode!);
                if (saved.Ok)
                {
                    // Lần cuối máy chủ nói máy này bị khoá: giấy cũ không còn dùng được, phải hỏi máy chủ.
                    if (saved.Reply!.Machine!.State == MachineState.Disabled)
                    {
                        return SetupKeyResult.NeedKey;
                    }

                    if (saved.Reply.Machine.State == MachineState.Active)
                    {
                        return SetupKeyResult.NotNeeded;
                    }
                }
            }

            return HasCertificate() ? SetupKeyResult.NotNeeded : SetupKeyResult.NeedKey;
        }

        /// <summary>
        /// Hỏi máy chủ máy này có cần key không, và xin key. Email tự gửi một lần; đã gửi rồi thì chỉ hỏi
        /// (<c>guiEmail: false</c>), trừ khi khách bấm "Gửi lại yêu cầu" (<paramref name="resend"/>).
        /// </summary>
        public async Task<SetupKeyResult> RequestAsync(bool resend, CancellationToken cancellationToken = default)
        {
            SetupKeyResult local = CheckLocal();
            if (local != SetupKeyResult.NeedKey)
            {
                return local;
            }

            bool sendEmail = resend || !WasSent();
            string nonce = DeviceRequest.NewNonce();
            JsonValue body = DeviceRequest.Build(DeviceRequest.RequestInstall, _options.Machine, nonce, null).Add("guiEmail", sendEmail);
            (DeviceReply? reply, SetupKeyResult failure, EnvelopeCheck? _) = await SendAsync(body, nonce, DeviceRequest.RequestInstall, cancellationToken).ConfigureAwait(false);
            if (reply == null)
            {
                return failure;
            }

            if (!reply.Ok)
            {
                // Ở việc này "quá giới hạn" là giới hạn máy mới của cả máy chủ, không phải khách thử key nhiều lần.
                return reply.ErrorCode == "QUA_GIOI_HAN" ? SetupKeyResult.Busy : MapError(reply.ErrorCode);
            }

            if (!reply.InstallNeedsKey.HasValue)
            {
                return SetupKeyResult.BadData;
            }

            if (!reply.InstallNeedsKey.Value)
            {
                return SetupKeyResult.NotNeeded;
            }

            switch (reply.InstallEmail)
            {
                case "daGui":
                    MarkSent();
                    return SetupKeyResult.NeedKeySent;
                case "daGuiTruocDo":
                    MarkSent();
                    return SetupKeyResult.NeedKeySentBefore;
                case "chuaGui":
                    return SetupKeyResult.NeedKeyNotSent;
                default:
                    // Không xin email lần này (đã gửi từ trước, theo file đánh dấu) mà Nhật ký máy chủ không còn dòng đó: vẫn là
                    // "đã gửi trước đó", để trang key còn hướng dẫn và số liên hệ.
                    return !sendEmail && reply.InstallEmail == null ? SetupKeyResult.NeedKeySentBefore : SetupKeyResult.NeedKey;
            }
        }

        /// <summary>Chữ khách dán vào ô key: key cài đặt (máy chủ kiểm) hoặc mã ngoại tuyến <c>AICR1.…</c> (kiểm ngay trên máy).</summary>
        public async Task<SetupKeyResult> SubmitAsync(string? typed, CancellationToken cancellationToken = default)
        {
            SetupKeyResult? unusable = Unusable();
            if (unusable.HasValue)
            {
                return unusable.Value;
            }

            if (typed == null || typed.Length > DeviceLimits.MaxOfflineCodeChars)
            {
                return SetupKeyResult.KeyBadFormat;
            }

            if (typed.TrimStart().StartsWith(EnvelopeReader.OfflinePrefix + ".", StringComparison.Ordinal))
            {
                return ApplyOfflineCode(typed);
            }

            if (!InstallKey.TryNormalize(typed, out string key))
            {
                return SetupKeyResult.KeyBadFormat;
            }

            string nonce = DeviceRequest.NewNonce();
            JsonValue body = DeviceRequest.Build(DeviceRequest.EnterInstallKey, _options.Machine, nonce, null, key);
            (DeviceReply? reply, SetupKeyResult failure, EnvelopeCheck? check) = await SendAsync(body, nonce, DeviceRequest.EnterInstallKey, cancellationToken).ConfigureAwait(false);
            if (reply == null)
            {
                return failure;
            }

            if (!reply.Ok)
            {
                return MapError(reply.ErrorCode);
            }

            SaveCertificate(check!.Content!, check.Signature!);
            return SetupKeyResult.KeyAccepted;
        }

        private SetupKeyResult? Unusable()
        {
            if (!_options.Config.IsConnected)
            {
                return SetupKeyResult.NotConnected;
            }

            return MachineCode == null ? SetupKeyResult.NoMachineCode : (SetupKeyResult?)null;
        }

        private async Task<(DeviceReply?, SetupKeyResult, EnvelopeCheck?)> SendAsync(JsonValue body, string nonce, string viec, CancellationToken cancellationToken)
        {
            TransportResult answer = await _options.Transport.PostAsync(_options.Config.WebApp!, body.ToJson(), DeviceLimits.ServerTimeout, cancellationToken).ConfigureAwait(false);
            if (answer.Outcome != TransportOutcome.Answered)
            {
                return (null, SetupKeyResult.NoNetwork, null);
            }

            EnvelopeCheck check = EnvelopeReader.ReadResponse(answer.Body, _options.Config.PublicKey!, MachineCode!, nonce, viec);
            if (check.Ok)
            {
                return (check.Reply, default, check);
            }

            if (check.Problem == EnvelopeProblem.NotJson || check.Problem == EnvelopeProblem.UnsignedError)
            {
                return (null, SetupKeyResult.ServerNotReady, null);
            }

            // Máy chủ bản cũ (1.1.0) không biết hai việc này: trả VIEC_LA có chữ ký, không kèm mã máy và nonce.
            bool oldServer = check.Problem == EnvelopeProblem.WrongMachine && check.Reply!.MachineCode == null && check.Reply.Nonce == null
                && check.Reply.ErrorCode == "VIEC_LA";
            return (null, oldServer ? SetupKeyResult.ServerNotReady : SetupKeyResult.BadData, null);
        }

        private static SetupKeyResult MapError(string? code)
        {
            switch (code)
            {
                case "KEY_SAI_DINH_DANG":
                    return SetupKeyResult.KeyBadFormat;
                case "KEY_SAI":
                    return SetupKeyResult.KeyWrong;
                case "MAY_BI_KHOA":
                    return SetupKeyResult.MachineDisabled;
                case "QUA_GIOI_HAN":
                    return SetupKeyResult.TooMany;
                case "BAN":
                    return SetupKeyResult.Busy;
                case "CHUA_DUNG_SHEET":
                case "CHUA_CAU_HINH":
                case "LOI_MAY_CHU":
                case "VIEC_LA":
                    return SetupKeyResult.ServerNotReady;
                default:
                    return SetupKeyResult.BadData;
            }
        }

        /// <summary>Cùng đường kiểm và lưu của add-in (<see cref="DeviceService.ApplyOfflineCode"/>), để khách không phải dán lại.</summary>
        private SetupKeyResult ApplyOfflineCode(string text)
        {
            DateTime now = _options.ClockUtc?.Invoke() ?? DateTime.UtcNow;
            EnvelopeCheck check = EnvelopeReader.ReadOfflineCode(text, _options.Config.PublicKey!, MachineCode!, now, null);
            if (check.Ok && check.Reply!.Machine!.State != MachineState.Active)
            {
                return check.Reply.Machine.State == MachineState.Disabled ? SetupKeyResult.MachineDisabled : SetupKeyResult.OfflineCodeInvalid;
            }

            var service = new DeviceServiceOptions(_options.Config, _state, _options.Transport, _options.Machine) { ClockUtc = _options.ClockUtc };
            using (var device = new DeviceService(service))
            {
                switch (device.ApplyOfflineCode(text).Outcome)
                {
                    case DeviceActionOutcome.Done:
                        return SetupKeyResult.KeyAccepted;
                    case DeviceActionOutcome.WrongMachine:
                        return SetupKeyResult.WrongMachine;
                    case DeviceActionOutcome.OfflineCodeExpired:
                        return SetupKeyResult.OfflineCodeExpired;
                    case DeviceActionOutcome.OfflineCodeOld:
                        return SetupKeyResult.OfflineCodeOld;
                    default:
                        return SetupKeyResult.OfflineCodeInvalid;
                }
            }
        }

        private bool HasCertificate()
        {
            try
            {
                var file = new FileInfo(CertificatePath);
                if (!file.Exists || file.Length > DeviceLimits.MaxStateFileChars
                    || !JsonParser.TryParse(File.ReadAllText(file.FullName, Encoding.UTF8), DeviceLimits.MaxStateFileChars, out JsonValue root))
                {
                    return false;
                }

                EnvelopeCheck check = EnvelopeReader.Verify(root["noiDung"].AsString, root["chuKy"].AsString, _options.Config.PublicKey!);
                DeviceReply? reply = check.Ok ? check.Reply : null;
                return reply != null && reply.Ok && reply.Kind == DeviceRequest.EnterInstallKey
                    && string.Equals(reply.MachineCode, MachineCode, StringComparison.Ordinal);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private void SaveCertificate(string content, string signature)
        {
            string json = JsonValue.NewObject().Add("v", 1).Add("noiDung", content).Add("chuKy", signature).ToJson();
            TryWrite(CertificatePath, json);
        }

        private bool WasSent()
        {
            try
            {
                return File.Exists(SentMarkerPath) && File.ReadAllText(SentMarkerPath, Encoding.ASCII).Trim() == MachineCode;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private void MarkSent() => TryWrite(SentMarkerPath, MachineCode!);

        private void TryWrite(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(_state.Folder);
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không ghi được: lần cài sau hỏi lại, lần này vẫn theo trả lời của máy chủ.
            }
        }
    }

    /// <summary>
    /// Giao diện dòng lệnh của chương trình phụ: <c>&lt;việc&gt; &lt;file kết quả&gt; &lt;phiên bản&gt; &lt;đời Revit&gt; [file key]</c>.
    /// Key và mã ngoại tuyến chỉ đi qua file, không qua dòng lệnh. File kết quả: dòng 1 tên mã kết quả, dòng 2 mã máy (có thể trống).
    /// </summary>
    public static class SetupKeyCommand
    {
        public const string ActionLocal = "local";
        public const string ActionCheck = "check";
        public const string ActionResend = "resend";
        public const string ActionKey = "key";

        private static readonly Dictionary<SetupKeyResult, string> Codes = new Dictionary<SetupKeyResult, string>
        {
            [SetupKeyResult.NotNeeded] = "NOT_NEEDED",
            [SetupKeyResult.NeedKey] = "NEED_KEY",
            [SetupKeyResult.NeedKeySent] = "NEED_KEY_SENT",
            [SetupKeyResult.NeedKeySentBefore] = "NEED_KEY_SENT_BEFORE",
            [SetupKeyResult.NeedKeyNotSent] = "NEED_KEY_NOT_SENT",
            [SetupKeyResult.KeyAccepted] = "KEY_OK",
            [SetupKeyResult.KeyBadFormat] = "KEY_FORMAT",
            [SetupKeyResult.KeyWrong] = "KEY_WRONG",
            [SetupKeyResult.TooMany] = "TOO_MANY",
            [SetupKeyResult.Busy] = "BUSY",
            [SetupKeyResult.NoNetwork] = "NO_NETWORK",
            [SetupKeyResult.ServerNotReady] = "NOT_READY",
            [SetupKeyResult.BadData] = "BAD_DATA",
            [SetupKeyResult.MachineDisabled] = "DISABLED",
            [SetupKeyResult.NoMachineCode] = "NO_MACHINE_CODE",
            [SetupKeyResult.NotConnected] = "NOT_CONNECTED",
            [SetupKeyResult.OfflineCodeInvalid] = "OFFLINE_INVALID",
            [SetupKeyResult.OfflineCodeExpired] = "OFFLINE_EXPIRED",
            [SetupKeyResult.OfflineCodeOld] = "OFFLINE_OLD",
            [SetupKeyResult.WrongMachine] = "WRONG_MACHINE",
        };

        public static string Code(SetupKeyResult result) => Codes[result];

        /// <summary>Chạy một việc và ghi file kết quả. Tham số sai thì trả false, không ghi gì (bộ cài coi là hỏng, không cài).</summary>
        /// <param name="createFlow">Dựng từ phiên bản bộ cài và các đời Revit sắp cài.</param>
        public static async Task<bool> RunAsync(string[] args, Func<string, IReadOnlyList<string>, SetupKeyFlow> createFlow)
        {
            if (args == null || args.Length < 4 || args.Length > 5 || (args[0] == ActionKey) != (args.Length == 5))
            {
                return false;
            }

            string action = args[0];
            if (action != ActionLocal && action != ActionCheck && action != ActionResend && action != ActionKey)
            {
                return false;
            }

            SetupKeyFlow flow = createFlow(args[2], args[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            SetupKeyResult result;
            if (action == ActionLocal)
            {
                result = flow.CheckLocal();
            }
            else if (action == ActionKey)
            {
                var file = new FileInfo(args[4]);
                string? typed = file.Exists && file.Length <= DeviceLimits.MaxOfflineCodeChars * 4L ? File.ReadAllText(file.FullName, Encoding.UTF8) : null;
                result = await flow.SubmitAsync(typed).ConfigureAwait(false);
            }
            else
            {
                result = await flow.RequestAsync(action == ActionResend).ConfigureAwait(false);
            }

            File.WriteAllText(args[1], Code(result) + "\r\n" + (flow.MachineCodeForDisplay ?? string.Empty) + "\r\n", Encoding.ASCII);
            return true;
        }
    }
}
