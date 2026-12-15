using System;
using System.Collections.Generic;
using AIchatREVIT.Device;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// MỘT CHỖ DUY NHẤT giữ thông tin giới thiệu add-in (chủ dự án dặn 15/12/2026): tên add-in, câu giới thiệu công dụng, liên hệ ghi sẵn
    /// (tên, Zalo / số điện thoại, trang web, email). Muốn đổi thông tin nào thì sửa ở đây rồi build lại; trường để trống thì
    /// dòng đó không hiện. Liên hệ lấy từ Sheet quản lý thiết bị (<see cref="DeviceContactInfo"/>) mà có điền thì ĐÈ lên liên hệ ghi sẵn.
    /// Chữ này chỉ để HIỆN cho khách (màn hình giới thiệu, Cài đặt > Giới thiệu); không bao giờ đưa vào lời gửi Claude.
    /// </summary>
    public static class AddinInfo
    {
        /// <summary>Tên add-in (đúng kiểu chữ này ở mọi chỗ khách thấy).</summary>
        public const string ProductName = "AIchatREVIT";

        /// <summary>Câu giới thiệu công dụng (chủ dự án chọn 15/12/2026).</summary>
        public const string Tagline = "Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói tự nhiên.";

        /// <summary>Tên người liên hệ ghi sẵn.</summary>
        public const string DefaultContactName = "Mr. Truong";

        /// <summary>Zalo / số điện thoại ghi sẵn.</summary>
        public const string DefaultContactPhone = "0344644415";

        /// <summary>Trang web ghi sẵn (trống: không hiện dòng).</summary>
        public const string DefaultContactWebsite = "";

        /// <summary>Email ghi sẵn (trống: không hiện dòng).</summary>
        public const string DefaultContactEmail = "";

        /// <summary>Liên hệ sẽ hiện: của Sheet nếu Sheet có điền (tên hoặc số), nếu không thì liên hệ ghi sẵn. Trang web và email luôn là của bản ghi sẵn.</summary>
        public static AddinContact ResolveContact(DeviceContactInfo? fromSheet) =>
            fromSheet != null
                ? new AddinContact(fromSheet.Name, fromSheet.Phone, DefaultContactWebsite, DefaultContactEmail)
                : new AddinContact(DefaultContactName, DefaultContactPhone, DefaultContactWebsite, DefaultContactEmail);

        /// <summary>
        /// Các dòng của màn hình giới thiệu: câu giới thiệu, rồi từng dòng liên hệ CÓ chữ, rồi số phiên bản đang cài (bỏ khi chưa biết).
        /// Chữ lấy từ <see cref="ChatTexts"/>.
        /// </summary>
        public static IReadOnlyList<string> IntroLines(DeviceContactInfo? fromSheet, string? installedVersion)
        {
            var lines = new List<string> { Tagline };
            AddinContact contact = ResolveContact(fromSheet);
            AddIfAny(lines, ChatTexts.IntroContactName, contact.Name);
            AddIfAny(lines, ChatTexts.IntroContactPhone, contact.Phone);
            AddIfAny(lines, ChatTexts.IntroContactWebsite, contact.Website);
            AddIfAny(lines, ChatTexts.IntroContactEmail, contact.Email);
            if (!string.IsNullOrWhiteSpace(installedVersion))
            {
                lines.Add(ChatTexts.IntroVersionLine(installedVersion!.Trim()));
            }

            return lines;
        }

        private static void AddIfAny(List<string> lines, string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add(label + value.Trim());
            }
        }
    }

    /// <summary>Liên hệ hiện cho khách; trường trống thì không hiện.</summary>
    public sealed class AddinContact
    {
        public AddinContact(string? name, string? phone, string? website, string? email)
        {
            Name = name ?? string.Empty;
            Phone = phone ?? string.Empty;
            Website = website ?? string.Empty;
            Email = email ?? string.Empty;
        }

        public string Name { get; }

        public string Phone { get; }

        public string Website { get; }

        public string Email { get; }
    }
}
