using System;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Mọi con số của phần quản lý thiết bị trong add-in, một chỗ dễ đổi. Số khách gặp lấy cột "Đề xuất" của mục 6 trong
    /// docs/quan-ly-thiet-bi/ke-hoach.md (chủ dự án duyệt "theo đề xuất" 09/12/2026); số trong ngoặc là số thứ tự ở bảng đó.
    /// Số kỹ thuật (khách không thấy) ghi ở cuối, không cần duyệt.
    /// </summary>
    public static class DeviceLimits
    {
        /// <summary>(4) Lần hỏi máy chủ đầu tiên sau khi mở Revit: trễ ngẫu nhiên trong khoảng này (không tranh tài nguyên lúc
        /// Revit khởi động, trải đều tải máy chủ khi cả văn phòng mở Revit cùng lúc).</summary>
        public static readonly TimeSpan FirstCheckDelayMin = TimeSpan.FromSeconds(5);

        /// <summary>(4) Cận trên của trễ lần hỏi đầu.</summary>
        public static readonly TimeSpan FirstCheckDelayMax = TimeSpan.FromSeconds(60);

        /// <summary>(5) Chu kỳ hỏi máy chủ khi Revit đang mở.</summary>
        public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(60);

        /// <summary>(6) Khách gửi tin mà lần hỏi trước đã quá ngần này thì hỏi thêm một lần (chạy nền, không chờ).</summary>
        public static readonly TimeSpan RecheckOnSendAfter = TimeSpan.FromMinutes(15);

        /// <summary>(7) Nút Kiểm tra lại / Gửi yêu cầu kích hoạt: tối đa một lần trong khoảng này.</summary>
        public static readonly TimeSpan ManualCheckMinInterval = TimeSpan.FromMinutes(1);

        /// <summary>(8) Dùng được tối đa ngần này kể từ giờ máy chủ (có chữ ký) của lần hỏi thành công cuối.</summary>
        public static readonly TimeSpan OfflineGrace = TimeSpan.FromDays(7);

        /// <summary>(9) Giờ máy nhỏ hơn mốc lớn nhất từng thấy quá ngần này thì coi là đồng hồ bị chỉnh lùi.</summary>
        public static readonly TimeSpan ClockRollbackTolerance = TimeSpan.FromMinutes(10);

        /// <summary>(10) Thời gian chờ máy chủ cho cả một lần hỏi (kể cả chuyển hướng).</summary>
        public static readonly TimeSpan ServerTimeout = TimeSpan.FromSeconds(15);

        /// <summary>(11) Bộ cài chờ tối đa ngần này giây khi báo "đã gỡ". Số này nằm trong installer/AIchatREVIT.iss
        /// (hằng UninstallReportSeconds); test kiểm hai chỗ bằng nhau.</summary>
        public const int UninstallReportTimeoutSeconds = 5;

        /// <summary>(16) Độ dài tối đa của tin nhắn từ chủ plugin (máy chủ đã cắt; add-in cắt lại cho chắc), tính theo điểm mã.</summary>
        public const int MessageMaxCodePoints = 500;

        /// <summary>(17) Số skill <c>Admin</c> tối đa mỗi máy (kể cả skill Ẩn). Khớp <c>CAU_HINH.skill.soSkillMoiMay</c> của máy chủ và
        /// <c>SkillLimits.MaxAdminSkills</c> của Skill vẽ.</summary>
        public const int MaxAdminSkills = 20;

        /// <summary>(18) Độ dài tối đa của một skill <c>Admin</c> (ký tự của cả <c>SKILL.md</c>). Khớp <c>CAU_HINH.skill.doDaiSkill</c>.</summary>
        public const int MaxAdminSkillChars = 40000;

        /// <summary>(19) Tổng cỡ các skill <c>Admin</c> của một máy (byte UTF-8). Khớp <c>CAU_HINH.skill.tongGoiSkillKB</c>.</summary>
        public const int MaxAdminSkillTotalBytes = 400 * 1024;

        /// <summary>Tên skill dài tối đa (khớp <c>SkillLimits.MaxNameLength</c> và <c>CAU_HINH.skill.doDaiTenSkill</c>).</summary>
        public const int AdminSkillNameMaxLength = 64;

        /// <summary>Độ dài tối đa (điểm mã) của tên liên hệ chủ plugin hiện ở lời chào và thẻ hết thời hạn. Khớp <c>CAU_HINH.lienHe.doDaiTen</c> của máy chủ. Chờ duyệt.</summary>
        public const int ContactNameMaxCodePoints = 60;

        /// <summary>Độ dài tối đa (điểm mã) của dòng Zalo / số điện thoại. Khớp <c>CAU_HINH.lienHe.doDaiSo</c> của máy chủ. Chờ duyệt.</summary>
        public const int ContactPhoneMaxCodePoints = 60;

        // ---- Số kỹ thuật (khách không thấy) ----

        /// <summary>Trả lời của máy chủ dài hơn ngần này ký tự thì bỏ (phong bì bản 1 khoảng 2 KB).</summary>
        public const int MaxResponseChars = 64 * 1024;

        /// <summary>
        /// Trả lời <c>goiSkill</c> (nội dung skill Admin, giao-thuc.md mục 2.4) dài hơn ngần này ký tự thì bỏ. Máy chủ chia gói để mỗi
        /// trả lời dưới mức này; bằng đúng giới hạn byte <see cref="DeviceTransport"/> đọc (<see cref="MaxResponseChars"/> × 4).
        /// </summary>
        public const int MaxSkillResponseChars = 256 * 1024;

        /// <summary>Byte UTF-8 tối đa của một skill trong danh sách (40.000 ký tự × 3 byte).</summary>
        public const int MaxAdminSkillBytes = MaxAdminSkillChars * 3;

        /// <summary>Số lời gọi <c>goiSkill</c> tối đa trong một lần đồng bộ (máy chủ gửi ít nhất một skill mỗi lời gọi).</summary>
        public const int MaxSkillFetchRounds = 20;

        /// <summary>File trạng thái dài hơn ngần này ký tự thì coi là hỏng.</summary>
        public const int MaxStateFileChars = 256 * 1024;

        /// <summary>Mã ngoại tuyến dán vào dài hơn ngần này ký tự thì từ chối (mã thật khoảng 900 ký tự).</summary>
        public const int MaxOfflineCodeChars = 16 * 1024;

        /// <summary>Số byte ngẫu nhiên của nonce (16 byte → 32 ký tự hex, trong khoảng 16–64 của giao thức).</summary>
        public const int NonceBytes = 16;

        /// <summary>Số lần đi theo chuyển hướng tối đa (giao thức mục 3).</summary>
        public const int MaxRedirects = 2;

        /// <summary>Chờ khoá file trạng thái (hai phiên Revit cùng ghi) tối đa ngần này.</summary>
        public static readonly TimeSpan StateLockWait = TimeSpan.FromSeconds(3);

        /// <summary>Số mã tin nhắn / mốc báo hạn đã hiện được nhớ (cũ nhất bị bỏ).</summary>
        public const int MaxRememberedIds = 50;

        /// <summary>Key khách gõ dài hơn ngần này ký tự thì báo sai dạng ngay, không gửi (máy chủ nhận tối đa 64).</summary>
        public const int MaxKeyInputChars = 64;

        /// <summary>Khách chưa đồng ý gửi dữ liệu ở màn hình lần chạy đầu: lịch hỏi xem lại sau ngần này (không gửi gì).</summary>
        public static readonly TimeSpan ConsentRecheckInterval = TimeSpan.FromMinutes(1);

        /// <summary>Lần hỏi theo lịch bỏ qua nếu một phiên Revit khác trên máy đã hỏi thành công trong khoảng này.</summary>
        public static readonly TimeSpan SharedCheckFreshness = TimeSpan.FromMinutes(30);
    }
}
