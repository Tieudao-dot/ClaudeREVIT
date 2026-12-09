using System;
using System.IO;

namespace AIchatREVIT.Skills
{
    /// <summary>
    /// Các thư mục của Skill vẽ. Tách hẳn khỏi thư mục skill riêng của Claude Code (<c>~/.claude/</c>): add-in không đọc,
    /// không ghi ở đó; mọi đường dẫn ở đây bị kiểm không nằm trong <c>.claude</c> (<see cref="EnsureSeparateFromClaudeCode"/>).
    /// <list type="bullet">
    /// <item><c>Default</c>: <c>&lt;thư mục add-in&gt;\skills\</c> (cạnh AIchatREVIT.Addin.dll của từng đời Revit), chỉ đọc;</item>
    /// <item><c>You</c>: <c>%AppData%\AIchatREVIT\skills\</c>;</item>
    /// <item><c>Admin</c>: <c>%AppData%\AIchatREVIT\skills-admin\</c>, chỉ add-in ghi (phần D quản lý thiết bị);</item>
    /// <item>cài đặt (bật / tắt cả ba nhãn, mở bằng mặc định, nguồn gốc bản sửa): <c>%AppData%\AIchatREVIT\skills-settings.json</c>;</item>
    /// <item>bản trước của skill You: <c>%AppData%\AIchatREVIT\skills-backup\</c>;</item>
    /// <item>file tạm (Word, PDF, bản sao .md): <c>%LocalAppData%\AIchatREVIT\skill-temp\&lt;phiên&gt;\</c>, dọn khi đóng Revit.</item>
    /// </list>
    /// </summary>
    public sealed class SkillLocations
    {
        public const string UserFolderName = "skills";
        public const string AdminFolderName = "skills-admin";
        public const string BackupFolderName = "skills-backup";
        public const string SettingsFileName = "skills-settings.json";
        public const string TempFolderName = "skill-temp";
        public const string DefaultFolderName = "skills";
        public const string SkillFileName = "SKILL.md";

        public SkillLocations(string? defaultDirectory, string roamingDataDirectory, string localDataDirectory)
        {
            if (string.IsNullOrEmpty(roamingDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(roamingDataDirectory));
            }

            if (string.IsNullOrEmpty(localDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu cục bộ của add-in.", nameof(localDataDirectory));
            }

            DefaultDirectory = string.IsNullOrEmpty(defaultDirectory) ? null : Path.GetFullPath(defaultDirectory);
            DataDirectory = Path.GetFullPath(roamingDataDirectory);
            UserDirectory = Path.Combine(DataDirectory, UserFolderName);
            AdminDirectory = Path.Combine(DataDirectory, AdminFolderName);
            BackupDirectory = Path.Combine(DataDirectory, BackupFolderName);
            SettingsFile = Path.Combine(DataDirectory, SettingsFileName);
            TempRoot = Path.Combine(Path.GetFullPath(localDataDirectory), TempFolderName);
            EnsureSeparateFromClaudeCode();
        }

        /// <summary>Thư mục thật trên máy: %AppData%\AIchatREVIT, %LocalAppData%\AIchatREVIT; skill mẫu cạnh file add-in.</summary>
        public static SkillLocations ForCurrentUser(string? addinDirectory)
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(roaming))
            {
                roaming = Path.GetTempPath();
            }

            if (string.IsNullOrEmpty(local))
            {
                local = Path.GetTempPath();
            }

            return new SkillLocations(
                string.IsNullOrEmpty(addinDirectory) ? null : Path.Combine(addinDirectory, DefaultFolderName),
                Path.Combine(roaming, "AIchatREVIT"),
                Path.Combine(local, "AIchatREVIT"));
        }

        /// <summary>Thư mục skill mẫu (<c>Default</c>); null nếu không biết thư mục add-in.</summary>
        public string? DefaultDirectory { get; }

        public string DataDirectory { get; }

        public string UserDirectory { get; }

        public string AdminDirectory { get; }

        public string BackupDirectory { get; }

        public string SettingsFile { get; }

        public string TempRoot { get; }

        public string? DirectoryOf(SkillLabel label)
        {
            switch (label)
            {
                case SkillLabel.Default:
                    return DefaultDirectory;
                case SkillLabel.You:
                    return UserDirectory;
                default:
                    return AdminDirectory;
            }
        }

        /// <summary>File <c>SKILL.md</c> của một skill You (tên đã kiểm hợp lệ).</summary>
        public string UserSkillFile(string name) => Path.Combine(UserDirectory, CheckedName(name), SkillFileName);

        public string BackupFile(string name) => Path.Combine(BackupDirectory, CheckedName(name), SkillFileName);

        /// <summary>Đường dẫn <paramref name="path"/> có nằm trong thư mục <paramref name="root"/> không (so đường dẫn đầy đủ).</summary>
        public static bool IsInside(string root, string path)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(path);
            return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Đường dẫn có đi qua thư mục <c>.claude</c> (thư mục riêng của Claude Code) không.</summary>
        public static bool IsClaudeCodeDirectory(string path)
        {
            string full = Path.GetFullPath(path).Replace('\\', '/');
            foreach (string part in full.Split('/'))
            {
                if (string.Equals(part, ".claude", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private void EnsureSeparateFromClaudeCode()
        {
            foreach (string? path in new[] { DefaultDirectory, DataDirectory, TempRoot })
            {
                if (path != null && IsClaudeCodeDirectory(path))
                {
                    throw new ArgumentException("Thư mục skill của add-in không được nằm trong thư mục .claude của Claude Code.");
                }
            }
        }

        private static string CheckedName(string name)
        {
            if (SkillNames.Check(name) != null)
            {
                throw new SkillException(SkillNames.Check(name)!);
            }

            return name;
        }
    }
}
