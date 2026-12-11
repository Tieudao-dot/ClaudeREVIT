using System;
using System.Collections.Generic;
using System.Globalization;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Chữ của màn hình lần chạy đầu (giai đoạn 4). Lời văn là đề xuất, chờ chủ dự án duyệt (mục "Lời văn chờ duyệt" của
    /// docs/ban-giao/gd4.md). ĐỔI LỜI VĂN CỦA MỘT BƯỚC (kể cả con số trong đó) THÌ TĂNG SỐ PHIÊN BẢN CỦA BƯỚC ĐÓ, để mọi người
    /// dùng được hỏi lại.
    /// </summary>
    public static class FirstRunTexts
    {
        /// <summary>Mã bước "dữ liệu và an toàn" (ghi trong file cài đặt; không đổi).</summary>
        public const string PrivacyStepId = "du-lieu-va-an-toan";

        /// <summary>
        /// Phiên bản lời văn của bước "dữ liệu và an toàn". Đổi lời văn thì tăng số này. Bản 2 (đợt nâng cấp N7, 09/12/2026): thêm
        /// hai câu "lịch sử trò chuyện lưu trên máy" và "ảnh chụp view gửi tới Anthropic khi bạn cho phép" (đợt N6), tăng một lần
        /// cho cả hai câu để khách chỉ phải đồng ý lại một lần. Bản 3 (đợt lệnh vẽ LV1, 11/12/2026): câu cuối đổi "Revit hiện hộp hỏi lại" thành
        /// "khung chat hiện thẻ hỏi lại" (thẻ xác nhận nay nằm trong khung chat); mọi ý khác giữ nguyên.
        /// </summary>
        public const int PrivacyVersion = 3;

        public const string ScreenTitle = "Chào mừng bạn đến với AIchatREVIT";

        public const string PrivacyTitle = "Trước khi bắt đầu, xin đọc mấy điều sau";

        public const string PrivacyAccept = "Tôi đã hiểu và đồng ý";

        public const string PrivacyAcceptToolTip = "Đồng ý để bắt đầu dùng khung chat. Lựa chọn được nhớ cho tài khoản Windows này.";

        public const string NotYetAcceptedFooter =
            "Chưa đồng ý thì chưa gửi được tin nhắn. Bạn có thể ẩn khung chat và quay lại lúc khác.";

        /// <summary>Báo trong khung chat nếu có ai gửi tin khi chưa đồng ý (bình thường màn hình lần chạy đầu che ô nhập).</summary>
        public const string MustAcceptFirst =
            "Bạn cần đọc và bấm \"" + PrivacyAccept + "\" ở màn hình chào mừng trước khi gửi tin nhắn đầu tiên.";

        /// <summary>Không lưu được lựa chọn (ổ đĩa lỗi, không có quyền ghi): vẫn dùng được trong phiên này.</summary>
        public const string SaveFailed =
            "Không lưu được lựa chọn của bạn vào máy (thư mục cài đặt của AIchatREVIT không ghi được). Lần mở Revit sau sẽ hỏi lại.";

        /// <summary>Bước 1/2… khi có nhiều bước (vd thêm bước kích hoạt của phần quản lý thiết bị).</summary>
        public static string StepCounter(int index, int count) =>
            count <= 1 ? string.Empty : "Bước " + (index + 1).ToString(CultureInfo.InvariantCulture) + "/" + count.ToString(CultureInfo.InvariantCulture);

        /// <summary>Các đoạn của bước "dữ liệu và an toàn".</summary>
        /// <param name="logDirectory">Thư mục nhật ký lệnh trên máy này (hiện nguyên văn cho người dùng).</param>
        /// <param name="confirmAbove">Ngưỡng số phần tử phải hỏi lại (SafetyLimits.ConfirmAboveElementCount).</param>
        public static IReadOnlyList<string> PrivacyParagraphs(string logDirectory, int confirmAbove)
        {
            if (string.IsNullOrEmpty(logDirectory))
            {
                throw new ArgumentException("Cần thư mục nhật ký.", nameof(logDirectory));
            }

            return new[]
            {
                "AIchatREVIT dùng Claude Code đã cài và đăng nhập trên máy này để trả lời bạn và thao tác mô hình Revit theo lời bạn gõ.",
                "Nội dung bạn gõ trong khung chat, và thông tin mô hình mà Claude đọc được qua các lệnh của AIchatREVIT (tên tầng, loại "
                + "tường, phần tử đang chọn, kích thước…), được gửi tới Anthropic (công ty làm ra Claude) qua Claude Code để xử lý. Đừng "
                + "gõ mật khẩu hay thông tin bí mật vào khung chat.",
                "AIchatREVIT không giữ tài khoản, mật khẩu hay mã đăng nhập Claude của bạn: đăng nhập và đăng xuất đều do chính Claude Code làm.",
                "Mỗi lệnh Claude chạy trong Revit được ghi vào nhật ký trên máy này, trong thư mục:\n" + logDirectory + "\nNhật ký ghi thời "
                + "điểm, tên lệnh, tham số và kết quả; không ghi nội dung chat hay thông tin đăng nhập.",
                "Cuộc trò chuyện của từng file dự án được lưu trên máy này, trong thư mục dữ liệu của AIchatREVIT (cạnh thư mục nhật ký ở "
                + "trên), để lần sau mở lại file vẫn thấy và Claude nhớ tiếp. Lịch sử này không gửi đi đâu và không mã hoá; bạn tắt hoặc "
                + "xoá được trong menu \"" + ChatTexts.HistoryMenu + "\" của khung chat.",
                "Khi Claude cần xem ảnh chụp view đang mở để tự kiểm bản vẽ, AIchatREVIT hỏi bạn trước. Chỉ khi bạn cho phép thì ảnh đó "
                + "mới được gửi tới Anthropic qua Claude Code.",
                "Mỗi lần Claude thay đổi mô hình là đúng một bước hoàn tác: bấm Ctrl+Z là mô hình quay lại như trước lệnh đó.",
                "Trước khi xoá, và trước khi một lệnh thay đổi nhiều hơn " + confirmAbove.ToString(CultureInfo.InvariantCulture)
                + " phần tử cùng lúc, khung chat hiện thẻ hỏi lại. Bạn chọn Không thì mô hình không đổi.",
            };
        }
    }
}
