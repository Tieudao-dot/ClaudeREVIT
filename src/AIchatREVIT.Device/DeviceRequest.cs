using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Thông tin máy gửi lên máy chủ quản lý (giao-thuc.md mục 2.1). Không có gì về tài khoản Claude (Đ6): chỉ số phiên bản
    /// Claude Code. Tên tài khoản Windows ghi nguyên văn (Đ7).
    /// </summary>
    public sealed class MachineInfo
    {
        public MachineInfo(string? machineCode, string? machineName, string? windowsUser, string? addinVersion, IEnumerable<string>? revitVersions, string? runningRevitVersion)
        {
            MachineCode = MachineCode_IsValid(machineCode) ? machineCode : null;
            MachineName = machineName ?? string.Empty;
            WindowsUser = windowsUser ?? string.Empty;
            AddinVersion = DeviceVersion.IsValid(addinVersion) ? addinVersion! : string.Empty;
            RevitVersions = (revitVersions ?? Enumerable.Empty<string>()).Where(IsRevitYear).Distinct(StringComparer.Ordinal)
                .OrderBy(v => v, StringComparer.Ordinal).Take(10).ToArray();
            RunningRevitVersion = IsRevitYear(runningRevitVersion) ? runningRevitVersion : null;
        }

        /// <summary>Mã máy <c>RVT-XXXX-XXXX-XXXX</c>; null khi không tính được.</summary>
        public string? MachineCode { get; }

        public string MachineName { get; }

        public string WindowsUser { get; }

        public string AddinVersion { get; }

        public IReadOnlyList<string> RevitVersions { get; }

        public string? RunningRevitVersion { get; }

        private static bool MachineCode_IsValid(string? code) => global::AIchatREVIT.Device.MachineCode.IsValid(code);

        private static bool IsRevitYear(string? value) => value != null && value.Length == 4 && value.All(c => c >= '0' && c <= '9');
    }

    /// <summary>Dựng thân JSON của lời gọi POST (giao-thuc.md mục 2.1).</summary>
    public static class DeviceRequest
    {
        public const string Status = "trangThai";
        public const string RequestActivation = "xinKichHoat";
        public const string EnterKey = "nhapKey";

        /// <summary>Bộ cài hỏi máy có cần key không và xin key (giao-thuc.md mục 2.5).</summary>
        public const string RequestInstall = "xinCaiDat";

        /// <summary>Bộ cài kiểm key cài đặt (giao-thuc.md mục 2.5).</summary>
        public const string EnterInstallKey = "keyCaiDat";

        /// <summary>Tải nội dung skill Admin (phần D, giao-thuc.md mục 2.4).</summary>
        public const string SkillPackage = "goiSkill";

        private static readonly Regex ClaudeVersion = new Regex(@"^\d{1,6}(\.\d{1,6}){0,3}(?=$|\s)", RegexOptions.CultureInvariant);

        /// <summary>Nonce mới mỗi lần gọi: <see cref="DeviceLimits.NonceBytes"/> byte ngẫu nhiên viết hex.</summary>
        public static string NewNonce()
        {
            var bytes = new byte[DeviceLimits.NonceBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
            {
                text.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>
        /// Thân gửi đi. <paramref name="nonce"/> và <paramref name="key"/> chỉ có trong bản gửi; bản ghi lại để khách xem
        /// (<see cref="ForDisplay"/>) bỏ hai trường này.
        /// </summary>
        public static JsonValue Build(string viec, MachineInfo machine, string? nonce, string? claudeCodeVersion, string? key = null)
        {
            JsonValue body = JsonValue.NewObject()
                .Add("v", 1)
                .Add("viec", viec)
                .Add("maMay", machine.MachineCode);
            if (nonce != null)
            {
                body.Add("nonce", nonce);
            }

            body.Add("tenMay", machine.MachineName)
                .Add("userWindows", machine.WindowsUser)
                .Add("phienBan", machine.AddinVersion)
                .Add("doiRevit", JsonValue.ArrayOf(machine.RevitVersions));
            if (machine.RunningRevitVersion != null)
            {
                body.Add("doiRevitDangChay", machine.RunningRevitVersion);
            }

            string? claude = CleanClaudeVersion(claudeCodeVersion);
            if (claude != null)
            {
                body.Add("banClaudeCode", claude);
            }

            if (key != null)
            {
                body.Add("key", key);
            }

            return body;
        }

        /// <summary>
        /// Thân <c>goiSkill</c>: chỉ mã máy, nonce và tên skill cần tải; không gửi tên máy, user hay phiên bản (máy chủ không ghi gì
        /// với việc này).
        /// </summary>
        public static JsonValue BuildSkillPackage(string machineCode, string nonce, IEnumerable<string> names) =>
            JsonValue.NewObject()
                .Add("v", 1)
                .Add("viec", SkillPackage)
                .Add("maMay", machineCode)
                .Add("nonce", nonce)
                .Add("ten", JsonValue.ArrayOf(names.Take(DeviceLimits.MaxAdminSkills)));

        /// <summary>Bản để khách xem "đã gửi gì": giống thân gửi đi nhưng không có nonce và key.</summary>
        public static string ForDisplay(string viec, MachineInfo machine, string? claudeCodeVersion) =>
            Build(viec, machine, null, claudeCodeVersion).ToJson();

        /// <summary>
        /// Chỉ lấy số phiên bản ở đầu (vd <c>2.1.340</c> trong "2.1.340 (Claude Code)"); phần chữ sau đó (tên, tài khoản,
        /// đường dẫn…) không bao giờ gửi.
        /// </summary>
        public static string? CleanClaudeVersion(string? version)
        {
            Match match = ClaudeVersion.Match((version ?? string.Empty).Trim());
            return match.Success ? match.Value : null;
        }
    }
}
