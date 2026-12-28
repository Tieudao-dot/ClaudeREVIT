using System.Collections.Generic;
using System.IO;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Vị trí thật của một đường dẫn, cho phần dự án của khung chat. Mã nằm ở <see cref="DiskPaths"/> (Tools.Core, dùng chung với
    /// lệnh Revit); lớp này chỉ chuyển tiếp. Có thể treo khi ổ mạng rớt: chỉ gọi trên luồng có hạn chờ.
    /// </summary>
    internal static class RealPaths
    {
        public static string? Resolve(string fullPath) => DiskPaths.Resolve(fullPath);

        public static List<string> RootForms(string fullPath) => DiskPaths.RootForms(fullPath);

        public static string? OfHandle(FileStream stream) => DiskPaths.OfHandle(stream);

        internal static string? FromFinalPath(string final) => DiskPaths.FromFinalPath(final);
    }
}
