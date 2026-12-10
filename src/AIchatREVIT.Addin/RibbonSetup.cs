using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using AIchatREVIT.Addin.Commands;
using AIchatREVIT.Chat.Icons;
using AIchatREVIT.Chat.Theming;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Tab "AIchatREVIT" trên ribbon: nút lớn "Chat" ở đầu nhóm, nút "Giới thiệu" trong phần mở rộng của nhóm (mũi tên
    /// nhỏ dưới tên nhóm), theo hướng dẫn ribbon của Autodesk. Biểu tượng có bản sáng / tối, đổi theo giao diện Revit.
    /// </summary>
    internal sealed class RibbonSetup : IDisposable
    {
        internal const string TabName = "AIchatREVIT";
        internal const string PanelName = "AIchatREVIT";

        private readonly List<(PushButton Button, Func<int, ThemeKind, BitmapSource> Icon)> _buttons =
            new List<(PushButton, Func<int, ThemeKind, BitmapSource>)>();

        private IDisposable? _themeSubscription;

        private RibbonSetup()
        {
        }

        public static RibbonSetup Create(UIControlledApplication application, ThemeState theme)
        {
            var ribbon = new RibbonSetup();
            ribbon.Build(application, theme);
            return ribbon;
        }

        public void Dispose()
        {
            _themeSubscription?.Dispose();
            _themeSubscription = null;
            _buttons.Clear();
        }

        private void Build(UIControlledApplication application, ThemeState theme)
        {
            try
            {
                application.CreateRibbonTab(TabName);
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                // Tab đã có (vd add-in khác cùng tên tab): dùng lại.
            }

            RibbonPanel panel = application.CreateRibbonPanel(TabName, PanelName);
            string assemblyPath = Assembly.GetExecutingAssembly().Location;
            string availability = typeof(AlwaysAvailable).FullName!;

            var chatData = new PushButtonData("AIchatREVIT.Chat", "Chat", assemblyPath, typeof(ChatToggleCommand).FullName)
            {
                ToolTip = "Mở hoặc đóng khung chat AIchatREVIT.",
                LongDescription = "Khung chat nằm cạnh các bảng của Revit; kéo tiêu đề khung để neo, thả nổi hoặc gộp tab. "
                    + "Mỗi tin nhắn, AIchatREVIT chạy Claude Code đã cài trên máy này để trả lời; bạn tự đăng nhập bằng tài khoản Claude của mình.",
                AvailabilityClassName = availability,
            };
            AddButton(panel.AddItem(chatData), RibbonIcons.Chat, theme.Current);
            AddButton(panel.AddItem(new PushButtonData("AIchatREVIT.ExportFolder", "Thư mục xuất", assemblyPath, typeof(OpenExportFolderCommand).FullName) { ToolTip = "Mở thư mục Documents\\AIchatREVIT\\Xuat, nơi AIchatREVIT để file PDF, DWG, IFC, Excel đã xuất.", AvailabilityClassName = availability }), RibbonIcons.ExportFolder, theme.Current); // M2

            panel.AddSlideOut();

            var aboutData = new PushButtonData("AIchatREVIT.About", "Giới thiệu", assemblyPath, typeof(AboutCommand).FullName)
            {
                ToolTip = "Hiện phiên bản add-in, đời Revit và nền .NET đang chạy.",
                AvailabilityClassName = availability,
            };
            AddButton(panel.AddItem(aboutData), RibbonIcons.About, theme.Current);

            _themeSubscription = theme.Subscribe(UpdateIcons);
        }

        private void AddButton(RibbonItem item, Func<int, ThemeKind, BitmapSource> icon, ThemeKind kind)
        {
            if (item is PushButton button)
            {
                _buttons.Add((button, icon));
                SetIcons(button, icon, kind);
            }
        }

        private void UpdateIcons(ThemeKind kind)
        {
            foreach (var (button, icon) in _buttons)
            {
                SetIcons(button, icon, kind);
            }
        }

        /// <summary>Lỗi vẽ biểu tượng thì bỏ qua: nút vẫn hiện chữ, không chặn việc nạp add-in.</summary>
        private static void SetIcons(PushButton button, Func<int, ThemeKind, BitmapSource> icon, ThemeKind kind)
        {
            try
            {
                button.LargeImage = icon(RibbonIcons.LargeSize, kind);
                button.Image = icon(RibbonIcons.SmallSize, kind);
            }
            catch (Exception)
            {
                // Bỏ qua.
            }
        }
    }
}
