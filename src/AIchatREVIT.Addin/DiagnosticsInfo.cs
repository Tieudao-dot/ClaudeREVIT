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
        public static string Build(Autodesk.Revit.ApplicationServices.Application revitApp)
        {
            Assembly assembly = typeof(DiagnosticsInfo).Assembly;
            string builtFor = BuiltForRevitVersion(assembly);
            string running = revitApp.VersionNumber;

            var sb = new StringBuilder();
            sb.AppendLine("Phiên bản add-in: " + InformationalVersion(assembly));
            sb.AppendLine("Bản build cho Revit: " + builtFor);
            sb.AppendLine("Revit đang chạy: " + revitApp.VersionName + " (" + revitApp.SubVersionNumber + ", build " + revitApp.VersionBuild + ")");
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
