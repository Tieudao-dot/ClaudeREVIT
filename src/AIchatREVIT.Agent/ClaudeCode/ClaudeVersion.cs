using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Agent
{
    /// <summary>Phiên bản Claude Code dạng số chính.số phụ.số vá (vd 2.1.340).</summary>
    public readonly struct ClaudeVersion : IComparable<ClaudeVersion>, IEquatable<ClaudeVersion>
    {
        /// <summary>Đầu ra của <c>claude --version</c>, vd "2.1.340 (Claude Code)" (đối chiếu với bản 2.1.340, 09/12/2026).</summary>
        private static readonly Regex VersionOutput = new Regex(
            @"^\s*(?<major>\d{1,5})\.(?<minor>\d{1,5})\.(?<patch>\d{1,6})(?<suffix>[-+.][0-9A-Za-z.+-]*)?\s*\(Claude Code\)\s*$",
            RegexOptions.CultureInvariant);

        public ClaudeVersion(int major, int minor, int patch)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
        }

        public int Major { get; }

        public int Minor { get; }

        public int Patch { get; }

        /// <summary>
        /// Đọc đầu ra của <c>claude --version</c>. Chỉ nhận dòng đầu có dạng "x.y.z (Claude Code)"; chương trình khác
        /// trùng tên (vd ứng dụng Claude Desktop) hay đầu ra lạ thì trả false.
        /// </summary>
        public static bool TryParseVersionOutput(string? output, out ClaudeVersion version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(output))
            {
                return false;
            }

            string firstLine = output!.TrimStart('﻿', ' ', '\r', '\n', '\t');
            int newline = firstLine.IndexOfAny(new[] { '\r', '\n' });
            if (newline >= 0)
            {
                firstLine = firstLine.Substring(0, newline);
            }

            Match match = VersionOutput.Match(firstLine);
            if (!match.Success
                || !int.TryParse(match.Groups["major"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int major)
                || !int.TryParse(match.Groups["minor"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int minor)
                || !int.TryParse(match.Groups["patch"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int patch))
            {
                return false;
            }

            version = new ClaudeVersion(major, minor, patch);
            return true;
        }

        /// <summary>
        /// Đầu ra đúng dạng bản phát hành "x.y.z (Claude Code)", không hậu tố (bản thử, bản tự build). Lệnh xoá dữ liệu chỉ chạy
        /// khi chắc phiên bản; chat thì vẫn chạy với hậu tố như trước.
        /// </summary>
        internal static bool IsPlainRelease(string output)
        {
            string firstLine = output.TrimStart('\uFEFF', ' ', '\r', '\n', '\t').Split('\r', '\n')[0];
            Match match = VersionOutput.Match(firstLine);
            return match.Success && !match.Groups["suffix"].Success;
        }

        public int CompareTo(ClaudeVersion other)
        {
            int c = Major.CompareTo(other.Major);
            if (c != 0)
            {
                return c;
            }

            c = Minor.CompareTo(other.Minor);
            return c != 0 ? c : Patch.CompareTo(other.Patch);
        }

        public bool Equals(ClaudeVersion other) => CompareTo(other) == 0;

        public override bool Equals(object? obj) => obj is ClaudeVersion other && Equals(other);

        public override int GetHashCode() => (Major * 397 * 397) ^ (Minor * 397) ^ Patch;

        public override string ToString() =>
            Major.ToString(CultureInfo.InvariantCulture) + "." + Minor.ToString(CultureInfo.InvariantCulture) + "." + Patch.ToString(CultureInfo.InvariantCulture);

        public static bool operator <(ClaudeVersion a, ClaudeVersion b) => a.CompareTo(b) < 0;

        public static bool operator >(ClaudeVersion a, ClaudeVersion b) => a.CompareTo(b) > 0;

        public static bool operator <=(ClaudeVersion a, ClaudeVersion b) => a.CompareTo(b) <= 0;

        public static bool operator >=(ClaudeVersion a, ClaudeVersion b) => a.CompareTo(b) >= 0;

        public static bool operator ==(ClaudeVersion a, ClaudeVersion b) => a.Equals(b);

        public static bool operator !=(ClaudeVersion a, ClaudeVersion b) => !a.Equals(b);
    }

    /// <summary>Kết quả so phiên bản trên máy với bản tối thiểu và bản đã đối chiếu.</summary>
    public enum ClaudeVersionCheck
    {
        /// <summary>Cùng số chính và số phụ với bản đã đối chiếu (số vá khác vẫn coi là bình thường).</summary>
        Verified,

        /// <summary>Cũ hơn bản tối thiểu: không chạy, báo cập nhật.</summary>
        TooOld,

        /// <summary>Từ bản tối thiểu tới trước số phụ của bản đã đối chiếu: chạy được, không nhắc.</summary>
        OlderButSupported,

        /// <summary>Số chính hoặc số phụ mới hơn bản đã đối chiếu: vẫn chạy, nhắc một lần (rủi ro --bare thành mặc định).</summary>
        NewerThanVerified,
    }

    public static class ClaudeVersionPolicy
    {
        public static ClaudeVersionCheck Check(ClaudeVersion installed, ClaudeVersion minimum, ClaudeVersion verified)
        {
            if (installed < minimum)
            {
                return ClaudeVersionCheck.TooOld;
            }

            if (installed.Major == verified.Major && installed.Minor == verified.Minor)
            {
                return ClaudeVersionCheck.Verified;
            }

            return installed > verified ? ClaudeVersionCheck.NewerThanVerified : ClaudeVersionCheck.OlderButSupported;
        }
    }
}
