using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Diagnostics
{
    /// <summary>Con số của gói báo lỗi (đợt cải thiện UX, nhóm B). Số đề xuất, chờ chủ dự án duyệt.</summary>
    public static class SupportBundleLimits
    {
        /// <summary>Chỉ lấy phần cuối nhật ký lệnh, tối đa chừng này byte (đề xuất 256 KB): đủ vài trăm lệnh gần nhất, gói gửi mail được.</summary>
        public const int LogTailBytes = 256 * 1024;

        /// <summary>Tên file gói: <c>AIchatREVIT-bao-loi-yyyyMMdd-HHmmss.zip</c>.</summary>
        public const string FilePrefix = "AIchatREVIT-bao-loi-";

        public const string FileExtension = ".zip";
    }

    /// <summary>Số phiên bản và cấu hình máy ghi vào gói (không có tên người dùng, tên máy hay đường dẫn).</summary>
    public sealed class SupportBundleInfo
    {
        public string AddinVersion { get; set; } = "?";

        public string ClaudeCodeVersion { get; set; } = "?";

        public string RevitRunning { get; set; } = "?";

        public string RevitBuiltFor { get; set; } = "?";

        public string Framework { get; set; } = "?";

        public string OperatingSystem { get; set; } = "?";
    }

    /// <summary>Nơi gói đọc nhật ký lệnh (add-in nối <c>logs\commands.log</c>; test dùng bản giả).</summary>
    public interface ISupportBundleLogSource
    {
        /// <summary>Phần cuối của nhật ký lệnh, tối đa <paramref name="maxBytes"/> byte, bắt đầu ở đầu một dòng; null nếu chưa có nhật ký.</summary>
        string? ReadLogTail(int maxBytes);
    }

    /// <summary>Lỗi S12: nơi gói đọc file chẩn đoán lỗi bất ngờ (<c>logs\errors.log</c>); bên đọc nhật ký lệnh có thể cài thêm.</summary>
    public interface ISupportBundleErrorSource
    {
        /// <summary>Phần cuối của file chẩn đoán, tối đa <paramref name="maxBytes"/> byte, bắt đầu ở đầu một dòng; null nếu chưa có.</summary>
        string? ReadErrorTail(int maxBytes);
    }

    /// <summary>Thông tin riêng cần che khỏi gói: thư mục người dùng, tên tài khoản Windows, tên máy.</summary>
    public sealed class SupportBundlePrivacy
    {
        public SupportBundlePrivacy(string? userProfile, string? userName, string? machineName)
        {
            UserProfile = userProfile;
            UserName = userName;
            MachineName = machineName;
        }

        public string? UserProfile { get; }

        public string? UserName { get; }

        public string? MachineName { get; }

        public static SupportBundlePrivacy ForCurrentUser()
        {
            string? profile = null;
            string? user = null;
            string? machine = null;
            try
            {
                profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
            catch (Exception)
            {
            }

            try
            {
                user = Environment.UserName;
            }
            catch (Exception)
            {
            }

            try
            {
                machine = Environment.MachineName;
            }
            catch (Exception)
            {
            }

            return new SupportBundlePrivacy(profile, user, machine);
        }
    }

    /// <summary>
    /// Che thông tin riêng khỏi chữ đưa vào gói báo lỗi: email, mã đăng nhập (qua <see cref="SensitiveText"/>), thư mục người dùng
    /// (thành <c>%USERPROFILE%</c>), tên tài khoản Windows và tên máy, tên file dự án / tài liệu, đường dẫn tuyệt đối còn sót. Che quá tay
    /// còn hơn lọt: gói này gửi ra ngoài máy.
    /// </summary>
    public static class SupportBundleSanitizer
    {
        public const string UserProfileToken = "%USERPROFILE%";
        public const string HiddenFileName = "[tên file]";
        public const string HiddenPath = "[đường dẫn]";
        public const string HiddenUser = "[người dùng]";
        public const string HiddenMachine = "[tên máy]";

        /// <summary>Phần đường dẫn dưới thư mục người dùng được giữ nguyên (chỗ add-in và Revit để file, người hỗ trợ cần biết).</summary>
        private static readonly string[] KeptUnderProfile =
        {
            "AppData\\Local\\AIchatREVIT",
            "AppData\\Roaming\\Autodesk\\Revit\\Addins",
            "AppData\\Roaming\\AIchatREVIT",
        };

        private static readonly Regex DocumentFile = new Regex(
            @"[^\\/""'|<>:*?\r\n]{1,150}\.(?:rvt|rfa|rte|rft|ifc|dwg|dxf|dgn|nwc|nwd|skp|pdf|docx?|xlsx?|csv|pptx?|png|jpe?g|zip)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex DrivePath = new Regex(
            @"(?<![A-Za-z0-9])[A-Za-z]:[\\/][^\r\n""'|<>*?]*",
            RegexOptions.CultureInvariant);

        private static readonly Regex UncPath = new Regex(
            @"\\\\[A-Za-z0-9_.\-]+\\[^\r\n""'|<>*?]*",
            RegexOptions.CultureInvariant);

        private static readonly Regex UserInPath = new Regex(
            @"(?i)((?:\\{1,2}|/)(?:Users|Documents and Settings|home)(?:\\{1,2}|/))(?!%)[^\\/""'|<>:*?\r\n]+",
            RegexOptions.CultureInvariant);

        public static string Clean(string? text, SupportBundlePrivacy privacy)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = text!;
            result = ReplaceProfile(result, privacy.UserProfile);
            result = SensitiveText.Redact(result);
            result = DocumentFile.Replace(result, HiddenFileName);
            result = UserInPath.Replace(result, m => m.Groups[1].Value + HiddenUser);
            result = HideProfileSubfolders(result);
            result = UncPath.Replace(result, HiddenPath);
            result = DrivePath.Replace(result, HiddenPath);
            result = ReplaceWord(result, privacy.UserName, HiddenUser);
            result = ReplaceWord(result, privacy.MachineName, HiddenMachine);
            return result;
        }

        /// <summary>
        /// Cho file chẩn đoán lỗi (đã lọc đúng dạng bởi <see cref="SupportBundleErrorFilter"/>, toàn tên trong mã): chỉ che tên tài khoản và
        /// tên máy. Luật che tên file và chuỗi dài của <see cref="Clean"/> sẽ nuốt mất tên kiểu, tên hàm (vd <c>Autodesk.Revit.DB.IFC</c>).
        /// </summary>
        public static string CleanCodeNames(string text, SupportBundlePrivacy privacy) =>
            ReplaceWord(ReplaceWord(text, privacy.UserName, HiddenUser), privacy.MachineName, HiddenMachine);

        private static string ReplaceProfile(string text, string? profile)
        {
            if (string.IsNullOrWhiteSpace(profile))
            {
                return text;
            }

            string trimmed = profile!.TrimEnd('\\', '/');
            if (trimmed.Length < 4)
            {
                return text;
            }

            string result = text.Replace(trimmed, UserProfileToken);
            result = Replace(result, trimmed.Replace("\\", "\\\\"), UserProfileToken);
            result = Replace(result, trimmed.Replace('\\', '/'), UserProfileToken);
            return Replace(result, trimmed, UserProfileToken);
        }

        private static string Replace(string text, string oldValue, string newValue) =>
            oldValue.Length == 0 ? text : Regex.Replace(text, Regex.Escape(oldValue), newValue.Replace("$", "$$"), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// Dưới <c>%USERPROFILE%</c> chỉ giữ các thư mục của add-in và của Revit (<see cref="KeptUnderProfile"/>); mọi thư mục khác (Tài
        /// liệu, Desktop, tên dự án, tên khách hàng…) thành <c>%USERPROFILE%\[…]</c>, che tới hết đường dẫn (tới dấu nháy, dấu gạch đứng,
        /// ngoặc nhọn, hết dòng hay chỗ có %USERPROFILE% kế tiếp): đường dẫn có dấu cách nên không biết chỗ kết thúc, che quá còn hơn lọt.
        /// </summary>
        private static string HideProfileSubfolders(string text)
        {
            var sb = new StringBuilder(text.Length);
            int position = 0;
            while (true)
            {
                int marker = text.IndexOf(UserProfileToken, position, StringComparison.OrdinalIgnoreCase);
                if (marker < 0)
                {
                    sb.Append(text, position, text.Length - position);
                    break;
                }

                int afterMarker = marker + UserProfileToken.Length;
                sb.Append(text, position, afterMarker - position);
                if (afterMarker >= text.Length || (text[afterMarker] != '\\' && text[afterMarker] != '/'))
                {
                    position = afterMarker;
                    continue;
                }

                string? kept = KeptUnderProfile.FirstOrDefault(k =>
                    string.Compare(text, afterMarker + 1, k, 0, k.Length, StringComparison.OrdinalIgnoreCase) == 0
                    || string.Compare(text, afterMarker + 1, k.Replace('\\', '/'), 0, k.Length, StringComparison.OrdinalIgnoreCase) == 0);
                if (kept != null)
                {
                    sb.Append(text, afterMarker, 1 + kept.Length);
                    position = afterMarker + 1 + kept.Length;
                    continue;
                }

                int end = afterMarker + 1;
                while (end < text.Length && "\"'|<>:*?\r\n".IndexOf(text[end]) < 0
                    && string.Compare(text, end, UserProfileToken, 0, UserProfileToken.Length, StringComparison.OrdinalIgnoreCase) != 0)
                {
                    end++;
                }

                sb.Append("\\[…]");
                position = end;
            }

            return sb.ToString();
        }

        private static string ReplaceWord(string text, string? word, string replacement)
        {
            if (string.IsNullOrWhiteSpace(word) || word!.Length < 3)
            {
                return text;
            }

            return Regex.Replace(text, @"(?<![A-Za-z0-9])" + Regex.Escape(word) + @"(?![A-Za-z0-9])", replacement, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    /// <summary>
    /// Rút gọn nhật ký lệnh trước khi vào gói (bước test UX): nhật ký có cột "tham số" và "chi tiết" chứa chữ Claude đã dùng và chữ Revit báo
    /// (tên tầng, loại tường, tên view, giá trị thông số, có thể là tên dự án hay khách hàng). Bộ che đường dẫn / email không bắt được những
    /// chữ đó, nên gói chỉ giữ sáu cột đầu: thời điểm, tiến trình, tên lệnh, kết quả, số phần tử, thời gian chạy. Dòng không đúng dạng
    /// thì bỏ (không đoán).
    /// </summary>
    public static class SupportBundleLogFilter
    {
        private const int KeptColumns = 6;

        private static readonly Regex Timestamp = new Regex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}:[0-9]{2}", RegexOptions.CultureInvariant);

        private static readonly HashSet<string> CardNames = new HashSet<string>(Enum.GetNames(typeof(CardEnd)), StringComparer.Ordinal);

        private static bool IsCardColumn(string column) =>
            column.StartsWith(CommandLogFile.CardColumnPrefix, StringComparison.Ordinal)
            && column.Substring(CommandLogFile.CardColumnPrefix.Length).Split(new[] { ", " }, StringSplitOptions.None).All(CardNames.Contains);

        public static string Reduce(string? tail)
        {
            if (string.IsNullOrEmpty(tail))
            {
                return string.Empty;
            }

            var lines = new List<string>();
            foreach (string raw in tail!.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                string[] parts = line.Split(new[] { " | " }, StringSplitOptions.None);
                if (parts.Length < KeptColumns + 1 || !Timestamp.IsMatch(parts[0]))
                {
                    continue;
                }

                // Cột "thẻ: …" (lý do thẻ hỏi kết thúc) chỉ được giữ khi mọi chữ trong đó là tên giá trị cố định.
                int kept = parts.Length > KeptColumns + 1 && IsCardColumn(parts[KeptColumns]) ? KeptColumns + 1 : KeptColumns;
                lines.Add(string.Join(" | ", parts.Take(kept)));
            }

            return string.Join("\r\n", lines);
        }
    }

    /// <summary>
    /// Lỗi S12: chỉ cho vào gói những dòng đúng dạng <c>ErrorLogFile</c> ghi. Dòng khác (file bị sửa tay, ghi dở) bỏ: các dạng này không
    /// có chỗ cho đường dẫn, email hay câu chữ tự do (không có <c>\ / @ :</c> và dấu nháy trong dòng khung).
    /// </summary>
    public static class SupportBundleErrorFilter
    {
        private static readonly Regex Line = new Regex(
            @"\A(?:"
            + @"[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}:[0-9]{2}\.[0-9]{3} [+-][0-9]{2}:[0-9]{2} \| pid [0-9]+ \| (?:[a-z0-9_]{1,64}|\?) \| add-in [0-9A-Za-z.+\-?]{1,64} \| Revit [0-9A-Za-z.+\-?]{1,64}"
            + @"|  error [0-9]+(?: \(inner of [0-9]+\))? \| [\w.`+?]+ \| HResult 0x[0-9A-F]{8}(?: \| param (?:[A-Za-z_][A-Za-z0-9_.]{0,63}|\?))?"
            + @"|    at [\w.`<>|+,\[\]&*$=\- ?()]+"
            + @"|    \.\.\. [0-9]+ frames omitted"
            + @")\z",
            RegexOptions.CultureInvariant);

        public static string Reduce(string? tail) =>
            string.IsNullOrEmpty(tail)
                ? string.Empty
                : string.Join("\r\n", tail!.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => Line.IsMatch(l)));
    }

    /// <summary>Dựng file .zip của gói báo lỗi. Add-in KHÔNG tự gửi gói đi đâu.</summary>
    public static class SupportBundleBuilder
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(true);

        /// <summary>Tên file gợi ý cho giờ đã cho.</summary>
        public static string SuggestedFileName(DateTime localNow) =>
            SupportBundleLimits.FilePrefix + localNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + SupportBundleLimits.FileExtension;

        /// <summary>Ghi gói vào <paramref name="output"/> (luồng cho phép ghi và tìm vị trí, vd FileStream).</summary>
        public static void Write(Stream output, SystemCheckReport? report, ISupportBundleLogSource? logs, SupportBundleInfo info, SupportBundlePrivacy privacy)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (info == null)
            {
                throw new ArgumentNullException(nameof(info));
            }

            if (privacy == null)
            {
                throw new ArgumentNullException(nameof(privacy));
            }

            string check = report == null ? ChatTexts.CheckNotRunYet : report.ToText();
            string? tail = null;
            try
            {
                tail = logs?.ReadLogTail(SupportBundleLimits.LogTailBytes);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được nhật ký: gói vẫn có phần còn lại.
            }

            string log = string.IsNullOrEmpty(tail)
                ? ChatTexts.BundleLogMissing
                : ChatTexts.BundleLogHeader + "\r\n" + SupportBundleSanitizer.Clean(SupportBundleLogFilter.Reduce(tail!), privacy);

            string errors = string.Empty;
            try
            {
                errors = SupportBundleErrorFilter.Reduce((logs as ISupportBundleErrorSource)?.ReadErrorTail(SupportBundleLimits.LogTailBytes));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được file chẩn đoán: gói vẫn có phần còn lại.
            }

            string versions = VersionsText(info);
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                AddText(zip, ChatTexts.BundleReadmeFileName, ChatTexts.BundleReadme);
                AddText(zip, ChatTexts.BundleCheckFileName, SupportBundleSanitizer.Clean(check, privacy));
                AddText(zip, ChatTexts.BundleVersionsFileName, SupportBundleSanitizer.Clean(versions, privacy));
                AddText(zip, ChatTexts.BundleLogFileName, log);
                if (errors.Length > 0)
                {
                    AddText(zip, ChatTexts.BundleErrorFileName, SupportBundleSanitizer.CleanCodeNames(errors, privacy));
                }
            }
        }

        /// <summary>Số phiên bản và nền chạy; chỉ những thứ người hỗ trợ cần, không có tên người dùng hay tên máy.</summary>
        internal static string VersionsText(SupportBundleInfo info)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Phiên bản add-in AIchatREVIT: " + info.AddinVersion);
            sb.AppendLine("Claude Code: " + info.ClaudeCodeVersion);
            sb.AppendLine("Revit đang chạy: " + info.RevitRunning);
            sb.AppendLine("Bản add-in build cho Revit: " + info.RevitBuiltFor);
            sb.AppendLine("Nền .NET: " + info.Framework);
            sb.AppendLine("Hệ điều hành: " + info.OperatingSystem);
            return sb.ToString().TrimEnd();
        }

        private static void AddText(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream stream = entry.Open())
            {
                byte[] bytes = Utf8.GetBytes(text);
                byte[] preamble = Utf8.GetPreamble();
                stream.Write(preamble, 0, preamble.Length);
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>
        /// Ghi gói ra file qua file tạm rồi đổi tên (hỏng giữa chừng không để lại file zip dở). Trả đường dẫn file đã ghi. Ném lỗi IO
        /// cho nơi gọi báo khách.
        /// </summary>
        public static string WriteFile(string path, SystemCheckReport? report, ISupportBundleLogSource? logs, SupportBundleInfo info, SupportBundlePrivacy privacy)
        {
            string temp = path + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                {
                    Write(stream, report, logs, info, privacy);
                }

                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temp, path);
                return path;
            }
            catch
            {
                try
                {
                    File.Delete(temp);
                }
                catch (Exception)
                {
                    // Không xoá được file tạm: bỏ qua.
                }

                throw;
            }
        }

        /// <summary>Đọc phần cuối của một file nhật ký (an toàn khi file đang được ghi: mở cho phép chia sẻ).</summary>
        public static string? ReadTail(string path, int maxBytes)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long length = stream.Length;
                int take = (int)Math.Min(length, maxBytes);
                stream.Seek(length - take, SeekOrigin.Begin);
                byte[] buffer = new byte[take];
                int read = 0;
                while (read < take)
                {
                    int n = stream.Read(buffer, read, take - read);
                    if (n <= 0)
                    {
                        break;
                    }

                    read += n;
                }

                string text = Encoding.UTF8.GetString(buffer, 0, read);
                if (length > take)
                {
                    int newline = text.IndexOf('\n');
                    text = newline >= 0 && newline + 1 < text.Length ? text.Substring(newline + 1) : text;
                }

                return text;
            }
        }
    }
}
