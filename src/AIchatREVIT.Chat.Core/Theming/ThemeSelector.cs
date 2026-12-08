using System;

namespace AIchatREVIT.Chat.Theming
{
    /// <summary>
    /// Chọn bộ màu theo giao diện của Revit. Phần đọc Revit nằm ở add-in (RevitUiCompat); ở đây chỉ có luật chọn,
    /// để test được không cần Revit.
    /// </summary>
    public static class ThemeSelector
    {
        /// <summary>
        /// Chọn bộ màu.
        /// </summary>
        /// <param name="revitThemeName">Tên giá trị <c>UIThemeManager.CurrentTheme</c> của Revit ("Light" / "Dark");
        /// null khi không đọc được.</param>
        /// <param name="followsSystem"><c>UIThemeManager.FollowSystemColorTheme</c>: Revit đang chọn "theo Windows".</param>
        /// <param name="windowsAppsUseLightTheme">Thiết lập "chế độ ứng dụng" của Windows: true sáng, false tối, null
        /// không đọc được.</param>
        /// <remarks>
        /// Khi Revit theo Windows, tài liệu Autodesk không nói <c>CurrentTheme</c> trả về giao diện đang hiện hay giá trị
        /// lưu trước đó (chưa kiểm trên Revit thật), nên lấy theo Windows nếu đọc được. Không đọc được gì thì dùng bộ sáng
        /// (giao diện mặc định của Revit).
        /// </remarks>
        public static ThemeKind Resolve(string? revitThemeName, bool followsSystem, bool? windowsAppsUseLightTheme)
        {
            if (followsSystem && windowsAppsUseLightTheme.HasValue)
            {
                return windowsAppsUseLightTheme.Value ? ThemeKind.Light : ThemeKind.Dark;
            }

            return FromRevitThemeName(revitThemeName);
        }

        /// <summary>"Dark" (không phân biệt hoa thường) là tối; mọi giá trị khác, kể cả null, là sáng.</summary>
        public static ThemeKind FromRevitThemeName(string? revitThemeName)
        {
            return string.Equals(revitThemeName?.Trim(), "Dark", StringComparison.OrdinalIgnoreCase)
                ? ThemeKind.Dark
                : ThemeKind.Light;
        }

        /// <summary>
        /// Đọc giá trị registry <c>AppsUseLightTheme</c> của Windows (DWORD: 0 tối, khác 0 sáng). Không phải số thì null.
        /// </summary>
        public static bool? FromWindowsAppsUseLightTheme(object? registryValue)
        {
            switch (registryValue)
            {
                case int i:
                    return i != 0;
                case long l:
                    return l != 0;
                default:
                    return null;
            }
        }
    }
}
