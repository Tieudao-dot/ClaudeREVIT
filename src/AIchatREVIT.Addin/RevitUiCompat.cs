using System;
using System.Globalization;
using AIchatREVIT.Chat.History;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Microsoft.Win32;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// CHỖ DUY NHẤT gọi các phần Revit API về giao diện có thể khác nhau giữa các đời (theme, sự kiện đổi theme).
    /// </summary>
    /// <remarks>
    /// Đã kiểm 09/12/2026 bằng cách đọc thư viện tham chiếu RevitAPIUI.dll trong gói Nice3point.Revit.Api.RevitAPIUI
    /// 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 và build được cả bốn đời:
    /// <list type="bullet">
    /// <item><c>UIThemeManager.CurrentTheme</c> (UITheme.Light / Dark), <c>UIThemeManager.FollowSystemColorTheme</c> và
    /// sự kiện <c>UIControlledApplication.ThemeChanged</c> có ở cả bốn đời.</item>
    /// <item><c>ThemeChangedEventArgs.ThemeChangedType</c> (đổi giao diện hay đổi màu vùng vẽ) chỉ có từ 2025: không dùng;
    /// mỗi lần có sự kiện thì đọc lại <c>CurrentTheme</c>, nên cùng một mã chạy cho cả bốn đời, không cần #if.</item>
    /// <item><c>UIThemeManager.DefaultTheme</c> chỉ có ở 2024: không dùng.</item>
    /// </list>
    /// Đời Revit sau đổi API thì sửa ở file này (dùng hằng số REVIT2024…REVIT2027 đặt trong build/Revit.props).
    /// <para>
    /// Danh tính file dự án cho lịch sử trò chuyện (đợt N7, <see cref="ReadDocumentFacts"/>): đã đối chiếu 09/12/2026 trong
    /// RevitAPI.xml của gói Nice3point.Revit.Api.RevitAPI 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 — <c>Document.IsModelInCloud</c>,
    /// <c>Document.GetCloudModelPath</c>, <c>ModelPath.GetModelGUID</c>, <c>Document.IsWorkshared</c>,
    /// <c>Document.GetWorksharingCentralModelPath</c>, <c>ModelPathUtils.ConvertModelPathToUserVisiblePath</c>,
    /// <c>Document.PathName</c>, <c>Document.Title</c>, <c>Document.CreationGUID</c>, <c>Document.GetHashCode</c> (giống nhau cho
    /// mọi bản thể của cùng một tài liệu đang mở trong phiên) có ở cả bốn đời, cùng chữ ký: một mã cho cả bốn đời, không #if.
    /// Mỗi trường đọc trong try riêng: đọc lỗi thì để trống, danh tính lùi về bước sau (file trung tâm → đường dẫn → chưa lưu).
    /// </para>
    /// </remarks>
    internal static class RevitUiCompat
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <summary>
        /// Cửa sổ chính của Revit. <c>UIControlledApplication.MainWindowHandle</c> có ở cả bốn đời (đối chiếu 25/12/2026 trong RevitAPIUI.xml của
        /// gói 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0); tài liệu đó ghi rõ nó thay cho <c>Process.MainWindowHandle</c>, "no longer a reliable
        /// method" từ Revit 2019.
        /// </summary>
        public static IntPtr ReadMainWindow(UIControlledApplication application) => application.MainWindowHandle;

        /// <summary>Tên giao diện Revit đang dùng ("Light" / "Dark"); null nếu đọc lỗi.</summary>
        public static string? ReadThemeName()
        {
            try
            {
                return UIThemeManager.CurrentTheme.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Revit có đang chọn "theo giao diện của Windows" không; đọc lỗi thì coi là không.</summary>
        public static bool ReadFollowsSystem()
        {
            try
            {
                return UIThemeManager.FollowSystemColorTheme;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Giá trị "chế độ ứng dụng" sáng / tối của Windows (registry của người dùng); null nếu không đọc được.</summary>
        public static object? ReadWindowsAppsUseLightTheme()
        {
            try
            {
                using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
                {
                    return key?.GetValue("AppsUseLightTheme");
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Đọc danh tính một file dự án (gọi trên luồng chính của Revit, trong sự kiện của Revit).</summary>
        public static DocumentFacts ReadDocumentFacts(Document document)
        {
            var facts = new DocumentFacts
            {
                RuntimeKey = DocumentKey(document),
                Title = Try(() => document.Title),
                PathName = Try(() => document.PathName),
                CreationGuid = Try(() => document.CreationGUID.ToString("D")),
                IsCloud = Try(() => document.IsModelInCloud),
                IsWorkshared = Try(() => document.IsWorkshared),
            };

            if (facts.IsCloud)
            {
                facts.CloudModelGuid = Try(() => document.GetCloudModelPath().GetModelGUID().ToString("D"));
            }

            if (facts.IsWorkshared)
            {
                facts.CentralPath = Try(() =>
                {
                    ModelPath central = document.GetWorksharingCentralModelPath();
                    return central == null ? null : ModelPathUtils.ConvertModelPathToUserVisiblePath(central);
                });
            }

            return facts;
        }

        /// <summary>Mã của tài liệu trong phiên Revit này (<c>Document.GetHashCode()</c>: giống nhau cho mọi bản thể của cùng tài liệu).</summary>
        public static string DocumentKey(Document document) => "doc:" + document.GetHashCode().ToString(CultureInfo.InvariantCulture);

        public static void SubscribeThemeChanged(UIControlledApplication application, EventHandler<ThemeChangedEventArgs> handler)
        {
            application.ThemeChanged += handler;
        }

        public static void UnsubscribeThemeChanged(UIControlledApplication application, EventHandler<ThemeChangedEventArgs> handler)
        {
            application.ThemeChanged -= handler;
        }

        private static T Try<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return default!;
            }
        }
    }
}
