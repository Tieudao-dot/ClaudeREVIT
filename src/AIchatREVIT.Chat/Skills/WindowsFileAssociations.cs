using System;
using System.Runtime.InteropServices;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.Skills
{
    /// <summary>
    /// Hỏi Windows (shlwapi <c>AssocQueryString</c>) xem một đuôi file có ứng dụng mở mặc định không, để làm mờ lựa chọn "Word"
    /// khi máy không có ứng dụng mở .docx. Chỉ đọc, không đổi gì. Không hỏi được thì coi như có (không chặn oan).
    /// </summary>
    public sealed class WindowsFileAssociations : IDefaultAppProbe
    {
        private const uint AssocfInitIgnoreUnknown = 0x00000400;
        private const int AssocstrCommand = 1;
        private const int AssocstrExecutable = 2;
        // Thứ tự trong enum ASSOCSTR (shlwapi.h): ... SUPPORTED_URI_PROTOCOLS = 19, PROGID = 20, APPID = 21. Số 20 là PROGID:
        // đuôi file có ProgID mà không có ứng dụng nào mở (vd .docx còn khoá đăng ký sau khi gỡ Office) sẽ bị coi nhầm là mở được.
        private const int AssocstrAppId = 21;
        private const int SFalse = 1;
        private const int SOk = 0;

        public bool HasDefaultApp(string extension)
        {
            if (string.IsNullOrEmpty(extension))
            {
                return false;
            }

            try
            {
                return Has(extension, AssocstrExecutable) || Has(extension, AssocstrCommand) || Has(extension, AssocstrAppId);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is COMException)
            {
                return true;
            }
        }

        private static bool Has(string extension, int what)
        {
            uint size = 0;
            int hr = NativeMethods.AssocQueryString(AssocfInitIgnoreUnknown, what, extension, null, null, ref size);
            return (hr == SFalse || hr == SOk) && size > 1;
        }

        private static class NativeMethods
        {
            [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern int AssocQueryString(uint flags, int str, string assoc, string? extra, [Out] char[]? output, ref uint outputLength);
        }
    }
}
