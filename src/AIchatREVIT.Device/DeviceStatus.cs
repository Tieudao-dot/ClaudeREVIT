using System;
using System.Linq;

namespace AIchatREVIT.Device
{
    /// <summary>Tình trạng thiết bị khung chat cần biết, theo mức nặng.</summary>
    public enum DeviceStatusKind
    {
        /// <summary>Bản add-in chưa nối máy chủ quản lý (chưa có link / khoá công khai thật): dùng bình thường, chỉ báo.</summary>
        NotConnected,

        /// <summary>Đang đọc trạng thái đã lưu (vài mili giây lúc mở khung chat lần đầu).</summary>
        Loading,

        /// <summary>Không đọc được mã máy của Windows và không tạo được mã dự phòng.</summary>
        NoMachineCode,

        /// <summary>Chưa được duyệt (kể cả chưa có trạng thái nào).</summary>
        Pending,

        /// <summary>File trạng thái không dùng được: chữ ký sai hoặc của máy khác (hiện như Chờ duyệt).</summary>
        InvalidData,

        /// <summary>Đồng hồ máy chậm hơn mốc lớn nhất từng thấy quá <see cref="DeviceLimits.ClockRollbackTolerance"/>.</summary>
        ClockBehind,

        Disabled,

        Expired,

        /// <summary>Quá <see cref="DeviceLimits.OfflineGrace"/> không hỏi được máy chủ (hoặc mã ngoại tuyến hết hiệu lực).</summary>
        Stale,

        /// <summary>Được dùng.</summary>
        Active,
    }

    /// <summary>Ảnh chụp tình trạng tại một thời điểm (tính lại theo đồng hồ mỗi lần hỏi: hạn có thể tới khi không có mạng).</summary>
    public sealed class DeviceStatus
    {
        internal DeviceStatus(DeviceStatusKind kind, DateTime nowUtc)
        {
            Kind = kind;
            NowUtc = nowUtc;
        }

        public DeviceStatusKind Kind { get; }

        public DateTime NowUtc { get; }

        /// <summary>Khung chat được chạy lượt mới.</summary>
        public bool CanChat => Kind == DeviceStatusKind.Active || Kind == DeviceStatusKind.NotConnected;

        /// <summary>Trạng thái máy đã kiểm chữ ký (null khi chưa có).</summary>
        public MachineRecord? Machine { get; internal set; }

        /// <summary>Giờ máy chủ của trạng thái đã lưu.</summary>
        public DateTime? ServerTimeUtc { get; internal set; }

        /// <summary>Trạng thái đến từ mã ngoại tuyến.</summary>
        public bool FromOfflineCode { get; internal set; }

        /// <summary>Hết hiệu lực của mã ngoại tuyến (chỉ khi <see cref="FromOfflineCode"/>).</summary>
        public DateTime? OfflineValidUntilUtc { get; internal set; }

        /// <summary>Số ngày còn lại (làm tròn lên) khi có hạn và còn hạn.</summary>
        public int? DaysLeft { get; internal set; }

        /// <summary>Mốc báo trước hạn cần hiện (chưa bấm Đã hiểu), khoá nhớ dạng "hết hạn|số ngày"; null nếu không có.</summary>
        public string? ExpiryWarningKey { get; internal set; }

        public int? ExpiryWarningDays { get; internal set; }

        /// <summary>Tin nhắn chưa đọc (chỉ khi máy được dùng).</summary>
        public OwnerMessage? UnreadMessage { get; internal set; }

        /// <summary>Thẻ phiên bản (chỉ khi máy được dùng).</summary>
        public UpdateNotice? Update { get; internal set; }

        /// <summary>
        /// Liên hệ của chủ plugin cho lời chào và thẻ hết thời hạn (máy chủ báo lần gần nhất, dùng lại khi mất mạng); null khi chưa
        /// biết. Có ở mọi tình trạng có dữ liệu (kể cả Chờ duyệt, Bị khóa, Hết hạn). Chỉ để hiện, không vào lời gửi Claude.
        /// </summary>
        public DeviceContactInfo? Contact { get; internal set; }

        /// <summary>Bản đang cài so với bản mới nhất máy chủ báo (lời chào). Luôn có (trạng thái <see cref="VersionState.Unknown"/> khi chưa biết).</summary>
        public VersionComparison Version { get; internal set; } = VersionComparison.Compare(null, null);

        /// <summary>Lúc hết hạn dùng (UTC) khi <see cref="Kind"/> là <see cref="DeviceStatusKind.Expired"/>; để thẻ hết thời hạn ghi ngày. Null ở tình trạng khác.</summary>
        public DateTime? ExpiredAtUtc { get; internal set; }
    }

    /// <summary>Tính tình trạng từ trạng thái đã kiểm chữ ký và đồng hồ máy (spec.md mục 3, 8, 9.2). Hàm thuần, test bằng đồng hồ giả.</summary>
    public static class DeviceEvaluator
    {
        /// <param name="saved">Trạng thái đã lưu, đã kiểm chữ ký và mã máy; null khi chưa có.</param>
        /// <param name="savedInvalid">File có phong bì nhưng không qua kiểm (chữ ký sai, máy khác).</param>
        /// <param name="installedVersion">Bản add-in đang cài (đã làm sạch, vd <c>0.1.0</c>); null = không so.</param>
        public static DeviceStatus Evaluate(DeviceReply? saved, bool savedInvalid, DateTime nowUtc, DeviceState state, string? installedVersion = null)
        {
            DeviceStatus status = EvaluateCore(saved, savedInvalid, nowUtc, state);
            AttachServerInfo(status, saved, savedInvalid, state, installedVersion);
            return status;
        }

        /// <summary>Gắn liên hệ và so phiên bản: lấy từ trạng thái đã kiểm chữ ký, thiếu thì từ bản nhớ lần trước (máy chủ cũ, mã ngoại tuyến cũ).</summary>
        private static void AttachServerInfo(DeviceStatus status, DeviceReply? saved, bool savedInvalid, DeviceState state, string? installedVersion)
        {
            MachineRecord? machine = saved != null && !savedInvalid ? saved.Machine : null;
            DeviceContactInfo? contact;
            string? latest;
            if (machine != null && machine.ContactReported)
            {
                contact = machine.Contact;
            }
            else
            {
                contact = DeviceContactInfo.Create(state.LastContactName, state.LastContactPhone);
            }

            if (machine != null && machine.LatestVersionReported)
            {
                latest = machine.LatestVersion;
            }
            else
            {
                latest = state.LastLatestVersion;
            }

            status.Contact = contact;
            status.Version = VersionComparison.Compare(installedVersion, latest);
            if (status.Kind == DeviceStatusKind.Expired && machine != null)
            {
                status.ExpiredAtUtc = machine.ExpiresAtUtc;
            }
        }

        private static DeviceStatus EvaluateCore(DeviceReply? saved, bool savedInvalid, DateTime nowUtc, DeviceState state)
        {
            if (saved == null)
            {
                return new DeviceStatus(savedInvalid ? DeviceStatusKind.InvalidData : DeviceStatusKind.Pending, nowUtc);
            }

            MachineRecord machine = saved.Machine!;
            bool offline = saved.Kind == "ngoaiTuyen";
            DeviceStatus Make(DeviceStatusKind kind) => new DeviceStatus(kind, nowUtc)
            {
                Machine = machine,
                ServerTimeUtc = saved.ServerTimeUtc,
                FromOfflineCode = offline,
                OfflineValidUntilUtc = offline ? saved.ValidUntilUtc : null,
            };

            DateTime maxSeen = state.MaxSeenUtc ?? saved.ServerTimeUtc;
            if (saved.ServerTimeUtc > maxSeen)
            {
                maxSeen = saved.ServerTimeUtc;
            }

            if (nowUtc < maxSeen - DeviceLimits.ClockRollbackTolerance)
            {
                return Make(DeviceStatusKind.ClockBehind);
            }

            if (machine.State == MachineState.Disabled)
            {
                return Make(DeviceStatusKind.Disabled);
            }

            if (machine.State == MachineState.Pending)
            {
                return Make(DeviceStatusKind.Pending);
            }

            if (machine.ExpiresAtUtc.HasValue && nowUtc >= machine.ExpiresAtUtc.Value)
            {
                return Make(DeviceStatusKind.Expired);
            }

            DateTime staleAt = offline ? saved.ValidUntilUtc!.Value : saved.ServerTimeUtc + DeviceLimits.OfflineGrace;
            if (nowUtc >= staleAt)
            {
                return Make(DeviceStatusKind.Stale);
            }

            DeviceStatus active = Make(DeviceStatusKind.Active);
            if (machine.ExpiresAtUtc.HasValue)
            {
                int daysLeft = (int)Math.Ceiling((machine.ExpiresAtUtc.Value - nowUtc).TotalDays);
                active.DaysLeft = daysLeft;

                // Mốc nhỏ nhất đã chạm (còn ≤ mốc): mỗi mốc hiện một lần.
                int[] reached = machine.WarnDays.Where(d => daysLeft <= d).ToArray();
                if (reached.Length > 0)
                {
                    int mark = reached.Min();
                    string key = DeviceState.Format(machine.ExpiresAtUtc) + "|" + mark;
                    if (!state.ShownWarnings.Contains(key))
                    {
                        active.ExpiryWarningKey = key;
                        active.ExpiryWarningDays = mark;
                    }
                }
            }

            if (machine.Message != null && !state.ShownMessages.Contains(machine.Message.Id))
            {
                active.UnreadMessage = machine.Message;
            }

            active.Update = machine.Update;
            return active;
        }
    }
}
