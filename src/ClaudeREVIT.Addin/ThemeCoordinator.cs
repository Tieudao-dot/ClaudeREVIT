using System;
using System.Windows.Threading;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using ClaudeREVIT.Chat.Theming;
using Microsoft.Win32;

namespace ClaudeREVIT.Addin
{
    /// <summary>
    /// Giữ bộ màu sáng / tối của add-in khớp với Revit: đọc lúc Revit khởi động, đọc lại mỗi khi Revit báo đổi giao diện,
    /// và khi Windows đổi sáng / tối (cho trường hợp Revit chọn "theo Windows"). Gỡ mọi đăng ký trong <see cref="Dispose"/>.
    /// </summary>
    internal sealed class ThemeCoordinator : IDisposable
    {
        private readonly UIControlledApplication _application;
        private readonly Dispatcher _dispatcher;
        private string? _revitThemeName;
        private bool _followsSystem;
        private bool _subscribedRevit;
        private bool _subscribedWindows;

        public ThemeCoordinator(UIControlledApplication application)
        {
            _application = application ?? throw new ArgumentNullException(nameof(application));
            _dispatcher = Dispatcher.CurrentDispatcher;
            State = new ThemeState();

            ReadRevit();
            Apply();

            try
            {
                RevitUiCompat.SubscribeThemeChanged(_application, OnRevitThemeChanged);
                _subscribedRevit = true;
            }
            catch (Exception)
            {
                // Không nghe được sự kiện: bộ màu chỉ đọc lúc khởi động, khung chat vẫn chạy.
            }

            try
            {
                SystemEvents.UserPreferenceChanged += OnWindowsPreferenceChanged;
                _subscribedWindows = true;
            }
            catch (Exception)
            {
                // Như trên.
            }
        }

        public ThemeState State { get; }

        public void Dispose()
        {
            if (_subscribedRevit)
            {
                _subscribedRevit = false;
                try
                {
                    RevitUiCompat.UnsubscribeThemeChanged(_application, OnRevitThemeChanged);
                }
                catch (Exception)
                {
                    // Revit đang đóng: bỏ qua.
                }
            }

            if (_subscribedWindows)
            {
                _subscribedWindows = false;
                SystemEvents.UserPreferenceChanged -= OnWindowsPreferenceChanged;
            }
        }

        private void OnRevitThemeChanged(object? sender, ThemeChangedEventArgs e)
        {
            // Revit gọi trên luồng chính: đọc lại ngay.
            Guard(() =>
            {
                ReadRevit();
                Apply();
            });
        }

        private void OnWindowsPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color)
            {
                return;
            }

            // Sự kiện của Windows có thể tới từ luồng khác: chuyển về luồng chính của Revit. Không gọi Revit API ở đây,
            // chỉ đọc lại thiết lập Windows và dùng giá trị Revit đã đọc lần trước.
            _dispatcher.BeginInvoke(new Action(() => Guard(Apply)));
        }

        private void ReadRevit()
        {
            _revitThemeName = RevitUiCompat.ReadThemeName();
            _followsSystem = RevitUiCompat.ReadFollowsSystem();
        }

        private void Apply()
        {
            bool? windowsLight = ThemeSelector.FromWindowsAppsUseLightTheme(RevitUiCompat.ReadWindowsAppsUseLightTheme());
            State.Set(ThemeSelector.Resolve(_revitThemeName, _followsSystem, windowsLight));
        }

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
                // Không bao giờ ném exception ra Revit từ sự kiện; giữ bộ màu cũ.
            }
        }
    }
}
