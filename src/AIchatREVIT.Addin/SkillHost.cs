using System;
using System.IO;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Skills;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Skill vẽ trong một phiên Revit (giai đoạn 5): một kho skill dùng chung cho MCP server (lệnh <c>list_skills</c> /
    /// <c>read_skill</c>, chạy trên luồng nền của server, không qua hàng đợi Revit vì không đụng Revit API) và mục "Skill vẽ"
    /// trong khung chat. Thư mục: skill Default ở <c>skills\</c> cạnh file add-in (chỉ đọc), skill You ở
    /// <c>%AppData%\AIchatREVIT\skills\</c>, file tạm ở <c>%LocalAppData%\AIchatREVIT\skill-temp\</c>. Skill Admin (phần D) ở
    /// <c>%AppData%\AIchatREVIT\skills-admin\</c>: chỉ nạp skill khớp danh sách có chữ ký của máy này
    /// (<see cref="VerifiedAdminSkillFolder"/> + <see cref="DeviceHost.AdminSkills"/>); bản add-in chưa nối máy chủ quản lý thì
    /// không nạp skill Admin nào. Lỗi ở đây không được làm hỏng MCP server hay khung chat.
    /// </summary>
    internal static class SkillHost
    {
        private static readonly object Gate = new object();
        private static SkillLibrary? _library;
        private static SkillToolProvider? _provider;

        /// <summary>Lý do Skill vẽ không dùng được (nếu có).</summary>
        public static string? StartError { get; private set; }

        /// <summary>
        /// Gắn lệnh đọc skill vào bộ lệnh của MCP server. Kho skill lỗi thì trả bộ lệnh cũ (Claude vẫn vẽ được, chỉ không có skill).
        /// Lệnh skill ghi nhật ký lệnh của giai đoạn 4 như lệnh Revit (tên lệnh, tên skill, kết quả; không ghi nội dung skill), không
        /// đi qua cổng an toàn vì chỉ đọc chữ, không đụng mô hình (bước gộp giai đoạn 4, 5, 6).
        /// </summary>
        public static IMcpToolProvider WithSkills(IMcpToolProvider tools, ICommandLog? log)
        {
            SkillToolProvider? provider = EnsureStarted();
            return provider == null ? tools : new CompositeToolProvider(tools, new CommandLoggedTools(provider, log));
        }

        /// <summary>Mục "Skill vẽ" cho khung chat; null nếu kho skill lỗi.</summary>
        public static SkillsPanelViewModel? CreatePanel(IUiDispatcher dispatcher, ThemeState theme, Func<IntPtr> ownerHandle)
        {
            SkillToolProvider? provider = EnsureStarted();
            SkillLibrary? library = _library;
            if (provider == null || library == null)
            {
                return null;
            }

            var opener = new ShellFileLauncher(library.Store, new WindowsFileAssociations());
            var panel = new SkillsPanelViewModel(library, dispatcher, new WpfSkillDialogs(theme, ownerHandle), opener, new XpsPdfRenderer());
            provider.SkillUsed += (_, e) => panel.OnSkillUsed(e.Id);
            return panel;
        }

        /// <summary>Revit đóng: xoá thư mục tạm của phiên này (file đang mở trong Word thì lần sau dọn).</summary>
        public static void Shutdown()
        {
            SkillLibrary? library;
            lock (Gate)
            {
                library = _library;
            }

            library?.Store.CleanSessionTemp();
        }

        /// <summary>Quản lý thiết bị vừa tải / xoá skill Admin (luồng nền): kho quên skill đã xoá rồi nạp lại.</summary>
        private static void ReloadAdmin(SkillLibrary library, AdminSkillsChangedEventArgs e)
        {
            try
            {
                if (e.Removed.Count > 0)
                {
                    library.ForgetAdmin(e.Removed);
                }

                library.Reload();
            }
            catch (Exception)
            {
                // Không nạp lại được: lần mở mục Skill vẽ sau nạp lại.
            }
        }

        private static SkillToolProvider? EnsureStarted()
        {
            lock (Gate)
            {
                if (_provider != null || StartError != null)
                {
                    return _provider;
                }

                try
                {
                    string addinDirectory = Path.GetDirectoryName(typeof(SkillHost).Assembly.Location) ?? string.Empty;
                    SkillLocations locations = SkillLocations.ForCurrentUser(addinDirectory.Length == 0 ? null : addinDirectory);
                    var store = new SkillFileStore(locations);
                    store.CleanStaleTemp(DateTime.UtcNow);
                    AdminSkillBridge? admin = DeviceHost.AdminSkills;
                    IAdminSkillSource adminSource = admin == null ? NoAdminSkills.Instance : (IAdminSkillSource)new VerifiedAdminSkillFolder(locations.AdminDirectory, admin);
                    var library = new SkillLibrary(store, adminSource);
                    library.Reload();
                    if (admin != null)
                    {
                        admin.RememberCurrent();
                        admin.Changed += (sender, e) => ReloadAdmin(library, e);
                    }

                    _library = library;
                    _provider = new SkillToolProvider(library);
                }
                catch (Exception ex)
                {
                    StartError = ex.GetType().Name + ": " + ex.Message;
                }

                return _provider;
            }
        }
    }
}
