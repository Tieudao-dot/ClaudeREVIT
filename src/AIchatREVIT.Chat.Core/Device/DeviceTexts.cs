using System;
using System.Collections.Generic;
using System.Globalization;
using AIchatREVIT.Device;

namespace AIchatREVIT.Chat.Device
{
    /// <summary>
    /// Chữ tiếng Việt của phần quản lý thiết bị (kích hoạt, thời hạn, thẻ ở đầu khung chat, bước trong màn hình lần chạy đầu).
    /// Sửa lời văn ở đây. Chữ hiện cho khách luôn là chữ của add-in; chữ duy nhất lấy từ máy chủ là nội dung tin nhắn của chủ
    /// plugin, hiện nguyên văn dạng chữ thường trong thẻ và không bao giờ được gửi tới Claude.
    /// </summary>
    public static class DeviceTexts
    {
        // ---- Màn hình lần chạy đầu: bước "dữ liệu gửi cho chủ plugin" (spec.md mục 12) ----
        public const string FirstRunStepId = "thiet-bi";

        /// <summary>Tăng số này mỗi khi đổi lời văn của bước, để người đã đồng ý bản cũ được hỏi lại.</summary>
        public const int FirstRunStepVersion = 2;

        public const string FirstRunTitle = "Dữ liệu add-in gửi cho chủ plugin";
        public const string FirstRunAccept = "Tôi đồng ý";
        public const string FirstRunAcceptToolTip = "Đồng ý để add-in gửi thông tin máy (không có nội dung chat) cho chủ plugin. Lựa chọn được nhớ cho tài khoản Windows này.";

        public static IReadOnlyList<string> FirstRunParagraphs(string machineName, string windowsUser) => new[]
        {
            "Bản AIchatREVIT này cần được chủ plugin kích hoạt cho từng máy. Để làm việc đó, add-in gửi một ít thông tin về máy "
                + "này lên Google Sheet riêng của chủ plugin (không phải Anthropic, không phải Autodesk).",
            "Thông tin được gửi: mã máy (chuỗi băm, không đọc ngược ra được), tên máy (" + Quote(machineName) + "), tên tài khoản "
                + "Windows ghi nguyên văn (" + Quote(windowsUser) + "), các đời Revit có add-in, phiên bản add-in và số phiên bản "
                + "Claude Code. Tên máy và tên tài khoản Windows thường có họ tên của bạn.",
            "Không gửi: nội dung chat, tài khoản / email / gói Claude, tên file hay đường dẫn dự án Revit, dữ liệu mô hình.",
            "Gửi lúc nào: khi mở Revit, mỗi giờ khi Revit đang mở, và khi bạn bấm các nút kích hoạt. Để làm gì: kích hoạt máy, "
                + "thời hạn sử dụng, báo có phiên bản mới. Ai xem: chỉ chủ plugin. Muốn xoá dữ liệu này, hãy nhắn chủ plugin kèm mã máy "
                + "(xem trong thẻ kích hoạt hoặc mục Giới thiệu trong Cài đặt).",
        };

        // ---- Thẻ ở đầu khung chat (spec.md mục 13.1) ----
        public const string CardsHeader = "Kích hoạt và thông báo";

        public const string PendingTitle = "Máy này chưa được kích hoạt";
        public const string PendingText = "Gửi yêu cầu kích hoạt cho chủ plugin rồi chờ duyệt.";
        public const string InvalidDataText = "Dữ liệu kích hoạt trên máy này không hợp lệ (có thể bị sửa hoặc chép từ máy khác) nên cần kích hoạt lại.";
        public const string DisabledTitle = "Máy này đang bị tạm khoá";
        public const string DisabledText = "Liên hệ chủ plugin. Bạn vẫn đăng xuất Claude được trong Cài đặt.";
        public const string ExpiredTitle = "Hết thời hạn sử dụng";
        public const string ClockBehindTitle = "Đồng hồ máy đang chậm hơn lần dùng trước";
        public const string ClockBehindText = "Chỉnh lại ngày giờ của Windows cho đúng rồi bấm Kiểm tra lại.";
        public const string StaleTitle = "Chưa kết nối được máy chủ quản lý";
        public const string NoMachineCodeTitle = "Không đọc được mã máy";
        public const string NoMachineCodeText = "Add-in không đọc được mã máy của Windows và không ghi được mã dự phòng vào thư mục của bạn. Khởi động lại Revit; nếu vẫn vậy, chụp màn hình gửi chủ plugin.";
        public const string NotConnectedTitle = "Bản này chưa nối máy chủ quản lý thiết bị";
        public const string NotConnectedText = "Khung chat dùng bình thường, không cần kích hoạt. Chủ plugin điền link máy chủ và khoá công khai vào bản build sau thì mới cần.";
        public const string ExpiringTitle = "Sắp hết thời hạn sử dụng";
        public const string MessageTitle = "Tin nhắn từ chủ plugin";
        public const string UpdateTitle = "Phiên bản mới";
        public const string UpdateRequiredTitle = "Cần cập nhật";
        /// <summary>Dòng ở thẻ "Phiên bản mới" khi không có nút Tải về: "Liên hệ {tên} qua Zalo / số điện thoại: {số} để được hỗ trợ." (liên hệ lấy từ <see cref="AddinInfo"/>; không có liên hệ thì rỗng, không tự đặt tên hay số).</summary>
        public static string UpdateNoDownload(DeviceContactInfo? contact)
        {
            string phrase = ChatTexts.ContactPhrase(contact);
            if (phrase.Length == 0)
            {
                return string.Empty;
            }

            return contact!.Name.Length == 0 ? "Liên hệ qua " + phrase + " để được hỗ trợ." : "Liên hệ " + phrase + " để được hỗ trợ.";
        }

        public const string RequestActivation = "Gửi yêu cầu kích hoạt";
        public const string RequestActivationToolTip = "Gửi thông tin máy này cho chủ plugin để xin kích hoạt (xem dữ liệu gửi trong mục Giới thiệu trong Cài đặt).";
        // Nút "Nhập key" đã ẩn từ bản hỏi key ở bộ cài (key-cai-dat, điểm C1, 28/12/2026): máy mới chờ duyệt trên Sheet. Đường nhập
        // key trong add-in (DeviceService.EnterKeyAsync, máy chủ nhận nhapKey) giữ nguyên nhưng thẻ không còn nút mở ô nhập.
        public const string EnterKey = "Nhập key";
        public const string EnterKeyToolTip = "Nhập key dạng XXXX-XXXX-XXXX-XXXX do chủ plugin gửi.";
        public const string KeyLabel = "Key:";
        public const string KeySubmit = "Kích hoạt";
        public const string CheckAgain = "Kiểm tra lại";
        public const string CheckAgainToolTip = "Hỏi lại máy chủ quản lý (tối đa một lần mỗi phút).";
        public const string OfflineCode = "Dán mã ngoại tuyến";
        public const string OfflineCodeToolTip = "Máy không có mạng: dán mã kích hoạt ngoại tuyến (bắt đầu bằng AICR1.) chủ plugin gửi.";
        public const string OfflineLabel = "Mã ngoại tuyến:";
        public const string OfflineSubmit = "Dùng mã";
        public const string Understood = "Đã hiểu";
        public const string MarkRead = "Đã đọc";
        public const string Download = "Tải về";
        public const string DownloadToolTip = "Mở trang tải file cài trong trình duyệt. Add-in không tự tải hay tự chạy file cài.";
        public const string Later = "Để sau";
        public const string LaterToolTip = "Ẩn thẻ này tới lần mở Revit sau.";

        public const string Working = "Đang hỏi máy chủ quản lý…";

        // ---- Ô nhập bị khoá và lượt bị chặn ----
        public const string InputLockedPrefix = "Chưa chat được: ";

        public static string MachineCodeLine(string? code) => "Mã máy: " + (code ?? "?");

        public static string RequestedAt(DateTime utc) => "Đã gửi yêu cầu lúc " + Local(utc) + ", chờ chủ plugin duyệt.";

        public static string ExpiringText(int daysLeft, DateTime expiresUtc) =>
            "Còn " + daysLeft.ToString(CultureInfo.InvariantCulture) + " ngày sử dụng (hết hạn " + Local(expiresUtc) + ").";

        public static string StaleText(DateTime? sinceUtc, DeviceCheckFailure failure)
        {
            string since = sinceUtc.HasValue ? "từ " + Local(sinceUtc.Value) + ". " : string.Empty;
            string cause;
            switch (failure)
            {
                case DeviceCheckFailure.NoNetwork:
                    cause = "Máy không có mạng: kiểm tra kết nối Internet";
                    break;
                case DeviceCheckFailure.ServerNoAnswer:
                case DeviceCheckFailure.ServerNotReady:
                    cause = "Máy chủ quản lý không trả lời: báo chủ plugin";
                    break;
                default:
                    cause = "Kiểm tra mạng";
                    break;
            }

            return "Chưa hỏi được máy chủ quản lý " + since + cause + ", rồi bấm Kiểm tra lại.";
        }

        public static string OfflineExpiredText(DateTime? validUntilUtc) =>
            "Mã kích hoạt ngoại tuyến đã hết hiệu lực" + (validUntilUtc.HasValue ? " từ " + Local(validUntilUtc.Value) : string.Empty)
            + ". Bấm Kiểm tra lại khi có mạng, hoặc dán mã mới của chủ plugin.";

        public static string UpdateText(UpdateNotice update)
        {
            switch (update.Kind)
            {
                case UpdateKind.UpdateRequired:
                    return "Máy này cần cập nhật lên bản " + update.Version + ".";
                case UpdateKind.VersionForThisMachine:
                    return "Có phiên bản " + update.Version + " cho máy này.";
                default:
                    return "Có phiên bản " + update.Version + ".";
            }
        }

        /// <summary>Lý do một lượt chat bị chặn (hiện trong khung chat). Null: được chạy.</summary>
        /// <summary>Không đọc được trạng thái lúc bấm Gửi (lỗi lạ): không chạy lượt.</summary>
        public const string StateUnreadable = "không đọc được trạng thái kích hoạt.";

        public static string? TurnBlocked(DeviceStatus status)
        {
            if (status == null || status.CanChat)
            {
                return null;
            }

            return InputLockedPrefix + ShortReason(status) + " Xem thẻ ở đầu khung chat.";
        }

        /// <summary>Lý do ngắn hiện ở chỗ ô nhập bị khoá.</summary>
        public static string ShortReason(DeviceStatus status)
        {
            switch (status.Kind)
            {
                case DeviceStatusKind.Loading:
                    return "đang đọc trạng thái kích hoạt.";
                case DeviceStatusKind.NoMachineCode:
                    return "không đọc được mã máy.";
                case DeviceStatusKind.Disabled:
                    return "máy này đang bị tạm khoá.";
                case DeviceStatusKind.Expired:
                    return "hết thời hạn sử dụng.";
                case DeviceStatusKind.ClockBehind:
                    return "đồng hồ máy đang chậm.";
                case DeviceStatusKind.Stale:
                    return status.FromOfflineCode ? "mã kích hoạt ngoại tuyến đã hết hiệu lực." : "lâu rồi chưa hỏi được máy chủ quản lý.";
                case DeviceStatusKind.InvalidData:
                case DeviceStatusKind.Pending:
                default:
                    return "máy này chưa được kích hoạt.";
            }
        }

        /// <summary>Lời báo sau khi khách bấm một nút (chữ của add-in theo kết quả, không lấy chữ của máy chủ).</summary>
        public static string? ActionResult(DeviceActionResult result, bool requestActivation = false)
        {
            switch (result.Outcome)
            {
                case DeviceActionOutcome.Done:
                    if (requestActivation)
                    {
                        return result.EmailSent ? "Đã gửi yêu cầu; chủ plugin đã nhận email báo." : "Đã gửi yêu cầu, chờ chủ plugin duyệt.";
                    }

                    return null;
                case DeviceActionOutcome.TooSoon:
                    return "Vừa hỏi xong, đợi một phút rồi bấm lại.";
                case DeviceActionOutcome.Busy:
                    return Working;
                case DeviceActionOutcome.NoNetwork:
                    return "Không có mạng: kiểm tra kết nối Internet rồi thử lại.";
                case DeviceActionOutcome.ServerNoAnswer:
                    return "Máy chủ quản lý không trả lời. Thử lại sau; nếu vẫn vậy, báo chủ plugin.";
                case DeviceActionOutcome.ServerNotReady:
                    return "Máy chủ quản lý chưa sẵn sàng. Báo chủ plugin.";
                case DeviceActionOutcome.BadData:
                    return "Trả lời của máy chủ quản lý không hợp lệ nên add-in bỏ qua. Báo chủ plugin.";
                case DeviceActionOutcome.KeyBadFormat:
                    return "Key không đúng dạng XXXX-XXXX-XXXX-XXXX.";
                case DeviceActionOutcome.KeyWrong:
                    return "Key không đúng.";
                case DeviceActionOutcome.MachineDisabled:
                    return "Key đúng nhưng máy này đang bị tạm khoá. Liên hệ chủ plugin.";
                case DeviceActionOutcome.TryLater:
                    return "Máy chủ quản lý đang bận hoặc đã nhận quá nhiều yêu cầu. Thử lại sau ít phút.";
                case DeviceActionOutcome.OfflineCodeInvalid:
                    return "Mã ngoại tuyến không hợp lệ. Dán đủ cả mã (bắt đầu bằng AICR1.).";
                case DeviceActionOutcome.OfflineCodeExpired:
                    return "Mã ngoại tuyến đã hết hiệu lực. Xin chủ plugin mã mới.";
                case DeviceActionOutcome.OfflineCodeOld:
                    return "Mã ngoại tuyến này cũ hơn trạng thái máy đang có nên không dùng.";
                case DeviceActionOutcome.WrongMachine:
                    return "Mã này là của máy khác.";
                case DeviceActionOutcome.NotConnected:
                    return NotConnectedTitle + ".";
                case DeviceActionOutcome.NoMachineCode:
                    return NoMachineCodeTitle + ".";
                default:
                    return null;
            }
        }

        // ---- Cửa sổ Giới thiệu ----
        public const string AboutHeader = "Quản lý thiết bị";

        public const string AboutProjectFolder = "Thư mục dự án: đã cấp";

        public static string AboutStatus(DeviceStatus status)
        {
            switch (status.Kind)
            {
                case DeviceStatusKind.NotConnected:
                    return "chưa nối máy chủ quản lý (không cần kích hoạt)";
                case DeviceStatusKind.Active:
                    return status.Machine?.ExpiresAtUtc.HasValue == true
                        ? "đã kích hoạt, hết hạn " + Local(status.Machine.ExpiresAtUtc!.Value)
                        : "đã kích hoạt, không thời hạn";
                default:
                    return ShortReason(status).TrimEnd('.');
            }
        }

        /// <summary>Giờ địa phương của máy, dạng dd/MM/yyyy HH:mm.</summary>
        public static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        private static string Quote(string text) => string.IsNullOrEmpty(text) ? "không đọc được" : "“" + text + "”";
    }
}
