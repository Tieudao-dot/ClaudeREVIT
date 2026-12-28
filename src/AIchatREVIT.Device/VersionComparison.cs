using System;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Device
{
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
