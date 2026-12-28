using System;
using System.Text;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Liên hệ dùng cho câu chữ (tên và Zalo / số điện thoại), lấy từ <see cref="AddinInfo"/>. Từ 15/12/2026 liên hệ không còn đi qua
    /// Sheet quản lý thiết bị (đã gỡ <c>may.lienHe</c>), nên lớp này chỉ còn làm sạch chữ cho chắc. CHỈ để hiện trên giao diện, không
    /// bao giờ vào lời gửi Claude. Bỏ ký tự điều khiển và ký tự đảo chiều chữ, một dòng, cắt theo số điểm mã tối đa. Không bao giờ cả hai cùng trống.
    /// </summary>
    public sealed class DeviceContactInfo
    {
        /// <summary>Độ dài tối đa (điểm mã) của tên liên hệ.</summary>
        public const int NameMaxCodePoints = 60;

        /// <summary>Độ dài tối đa (điểm mã) của dòng Zalo / số điện thoại.</summary>
        public const int PhoneMaxCodePoints = 60;

        private DeviceContactInfo(string name, string phone)
        {
            Name = name;
            Phone = phone;
        }

        /// <summary>Tên hiển thị; chuỗi rỗng khi chủ dự án không điền.</summary>
        public string Name { get; }

        /// <summary>Zalo / số điện thoại; chuỗi rỗng khi chủ dự án không điền.</summary>
        public string Phone { get; }

        /// <summary>Làm sạch rồi tạo; null khi cả hai đều trống (không có gì để hiện).</summary>
        public static DeviceContactInfo? Create(string? name, string? phone)
        {
            string cleanName = CleanLine(name, NameMaxCodePoints);
            string cleanPhone = CleanLine(phone, PhoneMaxCodePoints);
            return cleanName.Length == 0 && cleanPhone.Length == 0 ? null : new DeviceContactInfo(cleanName, cleanPhone);
        }

        /// <summary>Ký tự đảo chiều chữ, dấu phân dòng / đoạn, dấu thứ tự byte: bỏ (viết bằng số để tệp nguồn không chứa ký tự vô hình).</summary>
        private static bool IsDirectionOrSeparator(char c)
        {
            int n = c;
            return (n >= 0x202A && n <= 0x202E) || (n >= 0x2066 && n <= 0x2069) || n == 0x200E || n == 0x200F || n == 0x061C
                || n == 0x2028 || n == 0x2029 || n == 0xFEFF;
        }

        /// <summary>Một dòng chữ: mọi ký tự điều khiển (kể cả xuống dòng), ký tự đảo chiều và U+2028 / U+2029 bị bỏ; cắt ở số điểm mã tối đa.</summary>
        internal static string CleanLine(string? text, int maxCodePoints)
        {
            if (text == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(text.Length, maxCodePoints * 2));
            int codePoints = 0;
            for (int i = 0; i < text.Length && codePoints < maxCodePoints; i++)
            {
                char c = text[i];
                if (char.IsControl(c) || IsDirectionOrSeparator(c))
                {
                    continue;
                }

                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        sb.Append(c).Append(text[++i]);
                        codePoints++;
                    }

                    continue; // Nửa cặp lẻ: bỏ.
                }

                if (char.IsLowSurrogate(c))
                {
                    continue;
                }

                sb.Append(c);
                codePoints++;
            }

            return sb.ToString().Trim();
        }
    }
}
