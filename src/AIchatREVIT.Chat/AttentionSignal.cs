using System;
using System.Media;
using System.Runtime.InteropServices;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Feedback F3: báo khách rằng có thẻ đang chờ, bằng tiếng của Windows và nháy biểu tượng Revit trên thanh taskbar. Chỉ nháy: không lấy
    /// tiêu điểm, không đưa cửa sổ nào ra trước, nên không cắt ngang lệnh Revit khách đang làm. <c>FlashWindowEx</c> là P/Invoke duy nhất
    /// thêm cho việc này (luồng chính duyệt).
    /// </summary>
    internal static class AttentionSignal
    {
        /// <summary>FLASHW_TRAY: chỉ nút trên thanh taskbar.</summary>
        private const uint FlashTray = 0x00000002;

        /// <summary>FLASHW_TIMERNOFG: nháy tới khi cửa sổ lên trước (Revit đang ở trước thì thôi ngay).</summary>
        private const uint FlashUntilForeground = 0x0000000C;

        [StructLayout(LayoutKind.Sequential)]
        private struct FlashInfo
        {
            public uint Size;
            public IntPtr Window;
            public uint Flags;
            public uint Count;
            public uint Timeout;
        }

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FlashWindowEx(ref FlashInfo info);

        public static void Raise(IntPtr window, bool sound)
        {
            try
            {
                if (sound)
                {
                    SystemSounds.Exclamation.Play();
                }

                if (window != IntPtr.Zero)
                {
                    var info = new FlashInfo
                    {
                        Size = (uint)Marshal.SizeOf(typeof(FlashInfo)),
                        Window = window,
                        Flags = FlashTray | FlashUntilForeground,
                    };
                    FlashWindowEx(ref info);
                }
            }
            catch (Exception)
            {
                // Báo không được thì thôi: thẻ vẫn chờ ở cửa sổ, hết giờ là "Không".
            }
        }
    }
}
