using System;
using System.IO;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Chỗ lưu dữ liệu dự án của add-in: <c>%AppData%\AIchatREVIT\projects\</c>.</summary>
    public sealed class ProjectLocations
    {
        public ProjectLocations(string roamingDataDirectory)
        {
            if (string.IsNullOrEmpty(roamingDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(roamingDataDirectory));
            }

            Directory = Path.Combine(Path.GetFullPath(roamingDataDirectory), "projects");
        }

        public static ProjectLocations ForCurrentUser()
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return new ProjectLocations(Path.Combine(string.IsNullOrEmpty(roaming) ? Path.GetTempPath() : roaming, "AIchatREVIT"));
        }

        public string Directory { get; }

        public string IndexFile => Path.Combine(Directory, "projects.json");

        public string LockFile => Path.Combine(Directory, "projects.lock");

        /// <summary>Khoá việc đọc / ghi file quy tắc trong thư mục của một dự án, giữa các phiên Revit.</summary>
        public string FolderLockFile(string projectId) => Path.Combine(Directory, "folder-" + projectId + ".lock");

        public string RulesDirectory(string projectId) => Path.Combine(Directory, "rules", projectId);

        public string RuleFile(string projectId, string ruleId) => Path.Combine(RulesDirectory(projectId), ruleId + ".md");
    }
}
