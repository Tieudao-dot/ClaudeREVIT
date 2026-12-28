namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Chữ của màn hình giới thiệu và mục Cài đặt > Giới thiệu (15/12/2026). Nội dung giới thiệu (tên, câu giới thiệu, liên hệ) ở
    /// <see cref="AddinInfo"/>; ở đây chỉ có nhãn. Lời văn mới chờ chủ dự án duyệt.
    /// </summary>
    public static partial class ChatTexts
    {
        public const string IntroHeader = "Giới thiệu";
        public const string IntroContactName = "Liên hệ: ";
        public const string IntroContactPhone = "Zalo / số điện thoại: ";
        public const string IntroContactWebsite = "Trang web: ";
        public const string IntroContactEmail = "Email: ";

        public static string IntroVersionLine(string installedVersion) => "Phiên bản đang cài: " + installedVersion;
    }
}
