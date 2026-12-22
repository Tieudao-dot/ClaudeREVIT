using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Security.Principal;
using Microsoft.Win32;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Danh sách thư mục đang đồng bộ đám mây của người dùng hiện tại, CHỈ ĐỌC registry (cắm vào
    /// <see cref="CloudFolders.SystemSyncRoots"/>). Hai nguồn:
    /// <list type="bullet">
    /// <item><c>HKLM\Software\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager\&lt;nhà cung cấp&gt;!&lt;SID&gt;!&lt;tài khoản&gt;\UserSyncRoots</c>,
    /// giá trị tên là SID: danh sách của Windows, theo tài liệu Microsoft "Integrate a Cloud Storage Provider";</item>
    /// <item><c>HKCU\Software\SyncEngines\Providers\OneDrive\*</c>, giá trị <c>MountPoint</c>: nơi OneDrive ghi thư viện SharePoint /
    /// Teams đã đồng bộ. Microsoft không ghi tài liệu khoá này (nguồn cộng đồng).</item>
    /// </list>
    /// Không đọc được thì trả phần đã đọc, không ném lỗi.
    /// </summary>
    public static class WindowsSyncRoots
    {
        private const string SyncRootManager = @"Software\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager";
        private const string SyncEngines = @"Software\SyncEngines\Providers\OneDrive";

        public static IEnumerable<string> Read()
        {
            var roots = new List<string>();

            // Hai nguồn đọc riêng: nguồn phụ (không có tài liệu) lỗi thì danh sách chính của Windows vẫn được đọc.
            Try(() =>
            {
                string? sid;
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    sid = identity.User?.Value;
                }

                if (sid != null)
                {
                    using (RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    using (RegistryKey? manager = machine.OpenSubKey(SyncRootManager, false))
                    {
                        Add(roots, manager, @"\UserSyncRoots", sid);
                    }
                }
            });
            Try(() =>
            {
                using (RegistryKey? engines = Registry.CurrentUser.OpenSubKey(SyncEngines, false))
                {
                    Add(roots, engines, string.Empty, "MountPoint");
                }
            });
            return roots;
        }

        private static void Try(Action source)
        {
            try
            {
                source();
            }
            catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException || ex is ArgumentException)
            {
                // Đọc được tới đâu dùng tới đó.
            }
        }

        /// <summary>Với mỗi khoá con của <paramref name="parent"/>, lấy giá trị chữ <paramref name="value"/>.</summary>
        private static void Add(List<string> roots, RegistryKey? parent, string below, string value)
        {
            if (parent == null)
            {
                return;
            }

            foreach (string name in parent.GetSubKeyNames())
            {
                try
                {
                    using (RegistryKey? key = parent.OpenSubKey(name + below, false))
                    {
                        if (key?.GetValue(value) is string path && path.Length > 0)
                        {
                            roots.Add(path);
                        }
                    }
                }
                catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException)
                {
                    // Một mục không đọc được: các mục khác vẫn tính.
                }
            }
        }
    }
}
