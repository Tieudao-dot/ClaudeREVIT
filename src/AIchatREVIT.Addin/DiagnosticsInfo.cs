using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace AIchatREVIT.Addin
{
    /// <summary>Gom thông tin để người dùng chụp gửi lại khi thử add-in trên Revit thật.</summary>
    internal static class DiagnosticsInfo
    {
        private static readonly object Sync = new object();
        private static string? _versionNumber;
        private static string? _versionName;
        private static string? _subVersion;
        private static string? _versionBuild;

        /// <summary>Nhớ đời và bản Revit đang chạy (gọi ở <c>OnStartup</c>) để bảng Kiểm tra hệ thống trong khung chat đọc lại không cần đối tượng Revit.</summary>
        public static void RememberRevit(Autodesk.Revit.ApplicationServices.ControlledApplication app)
        {
            lock (Sync)
            {
                _versionNumber = app.VersionNumber;
                _versionName = app.VersionName;
                _subVersion = app.SubVersionNumber;
                _versionBuild = app.VersionBuild;
            }
        }

        /// <summary>Thông tin chẩn đoán từ Revit đã nhớ lúc khởi động (nguồn của bảng Kiểm tra hệ thống, thay cửa sổ Giới thiệu cũ).</summary>
        public static string BuildRemembered()
        {
            lock (Sync)
            {
                return Build(_versionNumber ?? "?", _versionName ?? "?", _subVersion ?? "?", _versionBuild ?? "?");
            }
        }

        public static string Build(Autodesk.Revit.ApplicationServices.Application revitApp) =>
            Build(revitApp.VersionNumber, revitApp.VersionName, revitApp.SubVersionNumber, revitApp.VersionBuild);

        private static string Build(string running, string versionName, string subVersion, string versionBuild)
        {
            Assembly assembly = typeof(DiagnosticsInfo).Assembly;
            string builtFor = BuiltForRevitVersion(assembly);

            var sb = new StringBuilder();
            sb.AppendLine("Phiên bản add-in: " + InformationalVersion(assembly));
            sb.AppendLine("Bản build cho Revit: " + builtFor);
            sb.AppendLine("Revit đang chạy: " + versionName + " (" + subVersion + ", build " + versionBuild + ")");
            sb.AppendLine(".NET: " + RuntimeInformation.FrameworkDescription);
            sb.AppendLine("Hệ điều hành: " + RuntimeInformation.OSDescription);
            sb.AppendLine("Thư mục add-in: " + Path.GetDirectoryName(assembly.Location));
            try
            {
                sb.AppendLine();
                sb.AppendLine(DeviceHost.Describe());
            }
            catch (Exception ex)
            {
                sb.AppendLine("Quản lý thiết bị: " + ex.GetType().Name);
            }

            if (!string.Equals(builtFor, running, StringComparison.Ordinal))
            {
                sb.AppendLine();
                sb.AppendLine("CẢNH BÁO: bản này build cho Revit " + builtFor + " nhưng đang chạy trong Revit " + running
                    + ". Hãy chép đúng thư mục Revit" + running + " của bản build.");
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>Đời Revit ghi lúc build (AssemblyMetadata "AIchatREVIT.RevitVersion", đặt trong build/Revit.targets).</summary>
        internal static string BuiltForRevitVersion(Assembly assembly)
        {
            AssemblyMetadataAttribute? attribute = assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "AIchatREVIT.RevitVersion");
            return attribute?.Value ?? "?";
        }

        private static string InformationalVersion(Assembly assembly)
        {
            var attribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attribute?.InformationalVersion ?? assembly.GetName().Version?.ToString() ?? "?";
        }
    }
}
