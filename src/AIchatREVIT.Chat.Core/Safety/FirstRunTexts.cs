using System.Globalization;
using AIchatREVIT.Chat.Device;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Chữ của màn hình lần chạy đầu. Từ 15/12/2026 (chủ dự án chốt) màn hình này là màn hình GIỚI THIỆU: bước "Bắt đầu" chỉ để đóng,
    /// không hỏi đồng ý dữ liệu và không chặn gửi tin. Lời văn bước "dữ liệu và an toàn" cũ (và số phiên bản lời văn của nó) đã bỏ.
    /// Chữ giới thiệu (tên, câu giới thiệu, liên hệ) nằm ở <see cref="AddinInfo"/>. Bản có quản lý thiết bị vẫn thêm bước "Dữ liệu
    /// add-in gửi cho chủ plugin" (<see cref="DeviceTexts"/>) vào danh sách, giữ hành vi cũ tới khi chủ dự án chốt cách làm.
    /// </summary>
    public static class FirstRunTexts
    {
        /// <summary>Mã bước giới thiệu (ghi trong file cài đặt <c>intro</c>; không đổi). Đổi lời văn giới thiệu thì KHÔNG cần tăng số: chỉ hiện một lần.</summary>
        public const string IntroStepId = "gioi-thieu";

        public const int IntroVersion = 1;

        public const string ScreenTitle = "Chào mừng bạn đến với AIchatREVIT";

        public const string IntroAccept = "Bắt đầu";

        public const string IntroAcceptToolTip = "Đóng màn hình giới thiệu và bắt đầu dùng khung chat. Xem lại trong Cài đặt, mục Giới thiệu.";

        public const string NotYetAcceptedFooter =
            "Chưa đồng ý thì chưa gửi được tin nhắn. Bạn có thể ẩn khung chat và quay lại lúc khác.";

        /// <summary>Báo trong khung chat nếu có ai gửi tin khi chưa đồng ý (chỉ bản có quản lý thiết bị; bình thường màn hình che ô nhập).</summary>
        public const string MustAcceptFirst =
            "Bạn cần đọc và bấm \"" + DeviceTexts.FirstRunAccept + "\" ở màn hình chào mừng trước khi gửi tin nhắn đầu tiên.";

        /// <summary>Không lưu được lựa chọn (ổ đĩa lỗi, không có quyền ghi): vẫn dùng được trong phiên này.</summary>
        public const string SaveFailed =
            "Không lưu được lựa chọn của bạn vào máy (thư mục cài đặt của AIchatREVIT không ghi được). Lần mở Revit sau sẽ hỏi lại.";

        /// <summary>Bước 1/2… khi có nhiều bước (vd thêm bước kích hoạt của phần quản lý thiết bị).</summary>
        public static string StepCounter(int index, int count) =>
            count <= 1 ? string.Empty : "Bước " + (index + 1).ToString(CultureInfo.InvariantCulture) + "/" + count.ToString(CultureInfo.InvariantCulture);
    }
}
