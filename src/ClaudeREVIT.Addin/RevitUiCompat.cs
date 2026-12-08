using System;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Microsoft.Win32;

namespace ClaudeREVIT.Addin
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
    /// </remarks>
    internal static class RevitUiCompat
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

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

        public static void SubscribeThemeChanged(UIControlledApplication application, EventHandler<ThemeChangedEventArgs> handler)
        {
            application.ThemeChanged += handler;
        }

        public static void UnsubscribeThemeChanged(UIControlledApplication application, EventHandler<ThemeChangedEventArgs> handler)
        {
            application.ThemeChanged -= handler;
        }
    }
}
