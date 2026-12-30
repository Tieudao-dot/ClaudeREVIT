using System;
using Microsoft.Win32;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Đọc <c>MachineGuid</c> của Windows. MỘT file dùng chung cho add-in và chương trình phụ của bộ cài (Compile Include), để mã máy
    /// lúc cài và lúc mở Revit trùng nhau.
    /// </summary>
    internal static class WindowsMachineGuid
    {
        /// <summary><c>HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid</c>, khung nhìn 64 bit (giao-thuc.md mục 6). Không cần admin.</summary>
        internal static string? Read()
        {
            try
            {
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey? key = root.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", false))
                {
                    return key?.GetValue("MachineGuid") as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
