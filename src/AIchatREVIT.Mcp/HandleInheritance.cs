using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Bỏ cờ "tiến trình con được kế thừa" của một handle Windows. Trên .NET Framework 4.8 socket tạo ra mặc định kế thừa
    /// được, nên tiến trình add-in chạy (claude, Notepad) giữ bản sao cổng nghe và cổng vẫn mở sau khi server tắt. .NET 8 và
    /// .NET 10 đã tạo socket không kế thừa; gọi thêm không đổi gì. netstandard2.0 không có API này nên phải gọi kernel32.
    /// Hệ khác Windows: không làm gì.
    /// </summary>
    internal static class HandleInheritance
    {
        private const uint HandleFlagInherit = 0x00000001;

        /// <summary>Trả null nếu xong (hoặc không phải Windows), ngược lại là lý do ngắn. Không ném lỗi.</summary>
        public static string? TryDisable(Func<IntPtr> handle)
        {
            try
            {
                if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    return null;
                }

                if (SetHandleInformation(handle(), HandleFlagInherit, 0))
                {
                    return null;
                }

                int error = Marshal.GetLastWin32Error();
                return "SetHandleInformation: lỗi Windows " + error.ToString(CultureInfo.InvariantCulture) + " (" + new Win32Exception(error).Message + ")";
            }
            catch (Exception ex)
            {
                return "SetHandleInformation: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);
    }
}
