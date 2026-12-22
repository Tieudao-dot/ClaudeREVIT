using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Hộp chọn thư mục của Windows (<c>IFileOpenDialog</c> với <c>FOS_PICKFOLDERS</c>), một cách cho cả ba nền và không cần Windows
    /// Forms. Khách huỷ hay hộp không mở được thì trả null.
    /// </summary>
    public sealed class WpfProjectFolderPicker : IProjectFolderPicker
    {
        private const uint PickFolders = 0x20;
        private const uint ForceFileSystem = 0x40;
        private const uint FileSystemPath = 0x80058000;

        public string? PickFolder()
        {
            IFileDialog? dialog = null;
            try
            {
                Type type = Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"), true)!;
                dialog = (IFileDialog)Activator.CreateInstance(type)!;
                dialog.GetOptions(out uint options);
                dialog.SetOptions(options | PickFolders | ForceFileSystem);
                IntPtr owner = IntPtr.Zero;
                using (Process process = Process.GetCurrentProcess())
                {
                    owner = process.MainWindowHandle;
                }

                if (dialog.Show(owner) != 0)
                {
                    return null;
                }

                dialog.GetResult(out IShellItem item);
                item.GetDisplayName(FileSystemPath, out string path);
                Marshal.FinalReleaseComObject(item);
                return path;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (dialog != null)
                {
                    Marshal.FinalReleaseComObject(dialog);
                }
            }
        }

        // Thứ tự hàm đúng theo vtable của IModalWindow + IFileDialog; hàm không dùng chỉ để giữ chỗ.
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig]
            int Show(IntPtr owner);

            void SetFileTypes(uint count, IntPtr types);

            void SetFileTypeIndex(uint index);

            void GetFileTypeIndex(out uint index);

            void Advise(IntPtr events, out uint cookie);

            void Unadvise(uint cookie);

            void SetOptions(uint options);

            void GetOptions(out uint options);

            void SetDefaultFolder(IShellItem folder);

            void SetFolder(IShellItem folder);

            void GetFolder(out IShellItem folder);

            void GetCurrentSelection(out IShellItem item);

            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);

            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);

            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid riid, out IntPtr result);

            void GetParent(out IShellItem parent);

            void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);

            void GetAttributes(uint mask, out uint attributes);

            void Compare(IShellItem other, uint hint, out int order);
        }
    }
}
