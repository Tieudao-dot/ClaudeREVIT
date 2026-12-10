using AIchatREVIT.Device;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của thẻ lời chào ở file chưa có lịch sử chat và của thẻ chặn khi hết thời hạn dùng (đợt cải thiện UX, nhóm E). Lời chào
    /// không dùng chữ "Claude" hay "Revit" (chủ dự án dặn 10/12/2026); tên sản phẩm AIchatREVIT giữ nguyên. Tên và số liên hệ lấy
    /// từ Sheet quản lý thiết bị (<see cref="DeviceContactInfo"/>, đã làm sạch), chỉ để hiện, không bao giờ vào lời gửi Claude;
    /// không có liên hệ thì bỏ câu liên hệ, không tự đặt tên hay số.
    /// </summary>
    public static partial class ChatTexts
    {
        public const string GreetingHello = "Xin chào! Cảm ơn bạn đã dùng AIchatREVIT.";
        public const string GreetingLatest = "Bạn đang dùng bản mới nhất.";
        public const string GreetingClose = "Đóng";
        public const string GreetingCloseToolTip = "Ẩn lời chào này. Lần mở file sau trong phiên này sẽ không hiện lại.";

        /// <summary>"Tên qua Zalo / số điện thoại: số", bỏ phần thiếu; rỗng khi không có liên hệ.</summary>
        public static string ContactPhrase(DeviceContactInfo? contact)
        {
            if (contact == null)
            {
                return string.Empty;
            }

            string how = contact.Phone.Length > 0 ? "Zalo / số điện thoại: " + contact.Phone : string.Empty;
            if (contact.Name.Length == 0)
            {
                return how;
            }

            return how.Length == 0 ? contact.Name : contact.Name + " qua " + how;
        }

        /// <summary>"Cần hỗ trợ, liên hệ …."; null khi không có liên hệ.</summary>
        public static string? GreetingSupportLine(DeviceContactInfo? contact)
        {
            string phrase = ContactPhrase(contact);
            if (phrase.Length == 0)
            {
                return null;
            }

            return contact!.Name.Length == 0 ? "Cần hỗ trợ, liên hệ qua " + phrase + "." : "Cần hỗ trợ, liên hệ " + phrase + ".";
        }

        /// <summary>"Phiên bản đang cài: x · Phiên bản mới nhất: y"; chưa biết bản mới nhất thì chỉ có bản đang cài; null khi không đọc được bản đang cài.</summary>
        public static string? GreetingVersionLine(string installed, string? latest)
        {
            if (string.IsNullOrEmpty(installed))
            {
                return null;
            }

            return string.IsNullOrEmpty(latest)
                ? "Phiên bản đang cài: " + installed
                : "Phiên bản đang cài: " + installed + " · Phiên bản mới nhất: " + latest;
        }

        /// <summary>"Đã có bản mới a.b.c. Liên hệ … để nhận bản cài." (bỏ câu liên hệ khi chưa có liên hệ).</summary>
        public static string GreetingNewerLine(string latest, DeviceContactInfo? contact)
        {
            string phrase = ContactPhrase(contact);
            string head = "Đã có bản mới " + latest + ".";
            if (phrase.Length == 0)
            {
                return head;
            }

            return contact!.Name.Length == 0 ? head + " Liên hệ qua " + phrase + " để nhận bản cài." : head + " Liên hệ " + phrase + " để nhận bản cài.";
        }

        /// <summary>Thẻ chặn khi máy hết thời hạn dùng; bỏ câu cuối khi chưa có liên hệ.</summary>
        public static string ExpiredBlocked(DeviceContactInfo? contact)
        {
            const string head = "Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp.";
            string phrase = ContactPhrase(contact);
            if (phrase.Length == 0)
            {
                return head;
            }

            return contact!.Name.Length == 0
                ? head + " Vui lòng liên hệ qua " + phrase + " để gia hạn."
                : head + " Vui lòng liên hệ " + phrase + " để gia hạn.";
        }

        public static string ExpiredSince(System.DateTime expiredUtc) =>
            "Hết hạn từ " + AIchatREVIT.Chat.Device.DeviceTexts.Local(expiredUtc) + ".";
    }
}
