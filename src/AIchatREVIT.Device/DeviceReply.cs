using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    public enum MachineState
    {
        /// <summary>Chờ duyệt (chưa có dòng, ô trống, gõ sai hay "Chờ duyệt"; trạng thái lạ cũng vào đây cho an toàn).</summary>
        Pending,

        Active,

        Disabled,
    }

    public enum UpdateKind
    {
        /// <summary><c>banMoi</c>: "Có phiên bản X".</summary>
        NewVersion,

        /// <summary><c>banChoMay</c>: "Có phiên bản X cho máy này".</summary>
        VersionForThisMachine,

        /// <summary><c>canCapNhat</c>: "Máy này cần cập nhật lên bản X".</summary>
        UpdateRequired,
    }

    /// <summary>Thẻ phiên bản (<c>may.capNhat</c>). Không có link: add-in tự ghép (<see cref="DownloadLink"/>).</summary>
    public sealed class UpdateNotice
    {
        public UpdateNotice(string version, UpdateKind kind, bool downloadAllowed)
        {
            Version = version;
            Kind = kind;
            DownloadAllowed = downloadAllowed;
        }

        public string Version { get; }

        public UpdateKind Kind { get; }

        public bool DownloadAllowed { get; }
    }

    /// <summary>Tin nhắn từ chủ plugin (<c>may.tinNhan</c>): CHỈ hiện cho khách, không bao giờ vào lời gửi Claude.</summary>
    public sealed class OwnerMessage
    {
        public OwnerMessage(string id, string text)
        {
            Id = id;
            Text = text;
        }

        /// <summary>16 hex chữ thường (máy chủ băm nội dung): hiện một lần cho mỗi mã.</summary>
        public string Id { get; }

        /// <summary>Chữ thường, đã bỏ ký tự điều khiển (trừ xuống dòng) và cắt ở <see cref="DeviceLimits.MessageMaxCodePoints"/>.</summary>
        public string Text { get; }
    }

    /// <summary>Trạng thái máy (<c>may</c>, giao-thuc.md mục 5.1).</summary>
    public sealed class MachineRecord
    {
        public MachineState State { get; internal set; }

        public DateTime? RequestedAtUtc { get; internal set; }

        public DateTime? ActivatedAtUtc { get; internal set; }

        /// <summary>Hết hạn sử dụng; null = vĩnh viễn.</summary>
        public DateTime? ExpiresAtUtc { get; internal set; }

        public int? TermDays { get; internal set; }

        /// <summary>Các mốc báo trước (số ngày còn lại), giảm dần.</summary>
        public IReadOnlyList<int> WarnDays { get; internal set; } = new int[0];

        public UpdateNotice? Update { get; internal set; }

        public OwnerMessage? Message { get; internal set; }

        /// <summary>
        /// Danh sách skill <c>Admin</c> gán cho máy (<c>may.skill</c>, giao-thuc.md mục 5.5). Null: không có thông tin (máy không Active)
        /// — không xoá gì, không nạp skill Admin nào. Rỗng: không có skill nào gán.
        /// </summary>
        public IReadOnlyList<AdminSkillInfo>? Skills { get; internal set; }

        /// <summary>Bản mới nhất (<c>may.phienBanMoiNhat</c>, đúng dạng x.y.z); null khi chưa biết.</summary>
        public string? LatestVersion { get; internal set; }

        /// <summary>Phong bì có trường <c>phienBanMoiNhat</c> (kể cả <c>null</c>).</summary>
        public bool LatestVersionReported { get; internal set; }

        /// <summary>
        /// <c>may.tinhNang.thuMucDuAn</c> đúng là <c>true</c> (giao-thuc.md mục 5.6). Thiếu trường (máy chủ cũ) hay sai kiểu: chưa được cấp.
        /// </summary>
        public bool ProjectFolderGranted { get; internal set; }
    }

    /// <summary>Nội dung một phong bì đã kiểm chữ ký (giao-thuc.md mục 5).</summary>
    public sealed class DeviceReply
    {
        public string? Kind { get; internal set; }

        public bool Ok { get; internal set; }

        public string? ErrorCode { get; internal set; }

        public string? MachineCode { get; internal set; }

        public string? Nonce { get; internal set; }

        public DateTime ServerTimeUtc { get; internal set; }

        public MachineRecord? Machine { get; internal set; }

        public bool EmailSent { get; internal set; }

        /// <summary>Chỉ trả lời <c>xinCaiDat</c>: <c>caiDat.canKey</c> (null khi không có).</summary>
        public bool? InstallNeedsKey { get; internal set; }

        /// <summary>Chỉ trả lời <c>xinCaiDat</c>: <c>caiDat.email</c> (<c>daGui</c>, <c>daGuiTruocDo</c>, <c>chuaGui</c> hoặc null).</summary>
        public string? InstallEmail { get; internal set; }

        /// <summary>Chỉ mã ngoại tuyến: dùng được tới lúc này.</summary>
        public DateTime? ValidUntilUtc { get; internal set; }

        /// <summary>Chỉ trả lời <c>goiSkill</c>: nội dung skill (chưa đối chiếu danh sách).</summary>
        public IReadOnlyList<AdminSkillContent> SkillPackage { get; internal set; } = new AdminSkillContent[0];

        /// <summary>Chỉ trả lời <c>goiSkill</c>: tên còn lại, xin tiếp bằng lời gọi mới.</summary>
        public IReadOnlyList<string> RemainingSkills { get; internal set; } = new string[0];

        private static readonly Regex MessageId = new Regex("^[0-9a-f]{16}\\z", RegexOptions.CultureInvariant);

        /// <summary>Đọc JSON nội dung. Sai kiểu ở trường bắt buộc thì trả null; trường lạ bỏ qua.</summary>
        internal static DeviceReply? Parse(JsonValue root)
        {
            if (root.Kind != JsonKind.Object || root["v"].AsInt64 != 1)
            {
                return null;
            }

            DateTime? serverTime = ParseTime(root["lucMayChu"]);
            string? result = root["ketQua"].AsString;
            if (serverTime == null || (result != "ok" && result != "loi"))
            {
                return null;
            }

            var reply = new DeviceReply
            {
                Kind = root["loai"].AsString,
                Ok = result == "ok",
                ErrorCode = root["maLoi"].AsString,
                MachineCode = root["maMay"].AsString,
                Nonce = root["nonce"].AsString,
                ServerTimeUtc = serverTime.Value,
                EmailSent = root["daGuiEmail"].AsBoolean ?? false,
                InstallNeedsKey = root["caiDat"]["canKey"].AsBoolean,
                InstallEmail = root["caiDat"]["email"].AsString,
                ValidUntilUtc = ParseTime(root["hieuLucDen"]),
                SkillPackage = AdminSkillFormat.ParsePackage(root["goiSkill"]),
                RemainingSkills = AdminSkillFormat.ParseNames(root["conLai"]),
            };

            JsonValue may = root["may"];
            if (may.Kind == JsonKind.Object)
            {
                reply.Machine = ParseMachine(may);
                if (reply.Machine == null)
                {
                    return null;
                }
            }
            else if (may.HasValue)
            {
                return null;
            }

            return reply;
        }

        /// <summary>Giờ UTC dạng <c>yyyy-MM-ddTHH:mm:ssZ</c> (giao-thuc.md mục 5.4); khác dạng thì null.</summary>
        internal static DateTime? ParseTime(JsonValue value)
        {
            string? text = value.AsString;
            if (text != null && DateTime.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime parsed))
            {
                return DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
            }

            return null;
        }

        private static MachineRecord? ParseMachine(JsonValue may)
        {
            var record = new MachineRecord();
            switch (may["trangThai"].AsString)
            {
                case "active":
                    record.State = MachineState.Active;
                    break;
                case "disabled":
                    record.State = MachineState.Disabled;
                    break;
                default:
                    record.State = MachineState.Pending;
                    break;
            }

            record.RequestedAtUtc = ParseTime(may["daXinLuc"]);
            record.ActivatedAtUtc = ParseTime(may["kichHoatLuc"]);
            record.ExpiresAtUtc = ParseTime(may["hetHan"]);
            if (may["hetHan"].HasValue && record.ExpiresAtUtc == null)
            {
                return null; // Có hạn mà không đọc được: không đoán là vĩnh viễn.
            }

            long? term = may["thoiHanNgay"].AsInt64;
            record.TermDays = term.HasValue && term.Value > 0 && term.Value <= 100000 ? (int)term.Value : (int?)null;
            record.WarnDays = may["baoTruocNgay"].Items
                .Select(i => i.AsInt64)
                .Where(d => d.HasValue && d.Value > 0 && d.Value <= 3650)
                .Select(d => (int)d!.Value)
                .Distinct()
                .OrderByDescending(d => d)
                .ToArray();

            JsonValue update = may["capNhat"];
            string? version = update["ban"].AsString;
            UpdateKind? kind = update["loai"].AsString switch
            {
                "banMoi" => UpdateKind.NewVersion,
                "banChoMay" => UpdateKind.VersionForThisMachine,
                "canCapNhat" => UpdateKind.UpdateRequired,
                _ => (UpdateKind?)null,
            };
            if (update.Kind == JsonKind.Object && kind.HasValue && DeviceVersion.IsValid(version))
            {
                record.Update = new UpdateNotice(version!, kind.Value, update["nutTaiVe"].AsBoolean ?? false);
            }

            JsonValue message = may["tinNhan"];
            string? messageId = message["ma"].AsString;
            string? messageText = message["noiDung"].AsString;
            if (message.Kind == JsonKind.Object && messageId != null && MessageId.IsMatch(messageId) && !string.IsNullOrWhiteSpace(messageText))
            {
                record.Message = new OwnerMessage(messageId, CleanMessage(messageText!));
            }

            record.Skills = AdminSkillFormat.ParseManifest(may["skill"]);
            record.ProjectFolderGranted = may["tinhNang"]["thuMucDuAn"].AsBoolean == true;

            // Khóa "lienHe" (máy chủ cũ còn gửi, đúng hay sai kiểu): bỏ qua; chữ ký đã tính trên cả phong bì nên không ảnh hưởng.

            JsonValue latest = may["phienBanMoiNhat"];
            record.LatestVersionReported = latest.Kind == JsonKind.String || latest.IsNull;
            string? latestText = latest.AsString;
            record.LatestVersion = VersionComparison.IsValidLatest(latestText) ? latestText : null;
            return record;
        }

        /// <summary>Bỏ ký tự điều khiển (trừ xuống dòng), cắt ở <see cref="DeviceLimits.MessageMaxCodePoints"/> điểm mã.</summary>
        internal static string CleanMessage(string text)
        {
            var sb = new StringBuilder(text.Length);
            int codePoints = 0;
            for (int i = 0; i < text.Length && codePoints < DeviceLimits.MessageMaxCodePoints; i++)
            {
                char c = text[i];
                if (c == '\r')
                {
                    continue;
                }

                if (char.IsControl(c) && c != '\n')
                {
                    continue;
                }

                // Ký tự định hướng (đảo chữ) cũng bỏ: tin nhắn hiện đúng thứ tự chữ chủ dự án gõ.
                if ((c >= '\u202A' && c <= '\u202E') || (c >= '\u2066' && c <= '\u2069') || c == '\u200E' || c == '\u200F' || c == '\u061C')
                {
                    continue;
                }

                sb.Append(c);
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    sb.Append(text[++i]);
                }

                codePoints++;
            }

            return sb.ToString().Trim();
        }
    }
}
