using System;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Liên hệ của chủ plugin (<c>may.lienHe</c>, giao-thuc.md mục 5.1): tên và Zalo / số điện thoại do chủ dự án gõ trên Sheet.
    /// CHỈ để hiện trên giao diện (thẻ chào, thẻ hết thời hạn), không bao giờ vào lời gửi Claude. Đã bỏ ký tự điều khiển và
    /// ký tự đảo chiều chữ, một dòng, cắt theo <see cref="DeviceLimits"/>. Không bao giờ cả hai cùng trống.
    /// </summary>
    public sealed class DeviceContactInfo
    {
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
            string cleanName = CleanLine(name, DeviceLimits.ContactNameMaxCodePoints);
            string cleanPhone = CleanLine(phone, DeviceLimits.ContactPhoneMaxCodePoints);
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

    /// <summary>So bản đang cài với bản mới nhất máy chủ báo.</summary>
    public enum VersionState
    {
        /// <summary>Không biết bản mới nhất (máy chủ chưa báo, chưa nối, hay số lạ) hoặc không đọc được bản đang cài.</summary>
        Unknown,

        /// <summary>Bản đang cài bằng hoặc mới hơn bản mới nhất.</summary>
        Latest,

        /// <summary>Có bản mới hơn bản đang cài.</summary>
        NewerAvailable,
    }

    /// <summary>Kết quả so phiên bản cho lời chào ("Phiên bản đang cài … · Phiên bản mới nhất …").</summary>
    public sealed class VersionComparison
    {
        private static readonly Regex StrictVersion = new Regex(@"^[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z", RegexOptions.CultureInvariant);

        private VersionComparison(string installed, string? latest, VersionState state)
        {
            Installed = installed;
            Latest = latest;
            State = state;
        }

        /// <summary>Bản đang cài (rỗng nếu không đọc được).</summary>
        public string Installed { get; }

        /// <summary>Bản mới nhất đã kiểm dạng <c>x.y.z</c>; null khi chưa biết.</summary>
        public string? Latest { get; }

        public VersionState State { get; }

        /// <summary>Máy chủ chỉ được báo đúng dạng <c>x.y.z</c> (ba số, bỏ chữ <c>v</c> đầu do máy chủ làm); dạng khác coi là chưa biết.</summary>
        public static bool IsValidLatest(string? latest) => latest != null && StrictVersion.IsMatch(latest);

        public static VersionComparison Compare(string? installed, string? latest)
        {
            string current = DeviceVersion.IsValid(installed) ? installed! : string.Empty;
            string? known = IsValidLatest(latest) ? latest : null;
            if (known == null || current.Length == 0)
            {
                return new VersionComparison(current, known, VersionState.Unknown);
            }

            return new VersionComparison(current, known, DeviceVersion.Compare(known, current) > 0 ? VersionState.NewerAvailable : VersionState.Latest);
        }
    }
}
