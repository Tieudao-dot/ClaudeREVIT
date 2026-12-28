using System;
using System.Collections.Generic;
using Autodesk.Revit.UI;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Điểm vào của add-in: Revit gọi OnStartup khi khởi động (khai báo trong AIchatREVIT.addin).
    /// Tạo bộ màu theo giao diện Revit, mở MCP server của add-in, đăng ký khung chat (dockable pane) và các nút trên ribbon.
    /// Mỗi phần có try/catch riêng: một phần hỏng không làm hỏng phần khác, không exception nào ném ra Revit.
    /// </summary>
    public sealed class App : IExternalApplication
    {
        private ThemeCoordinator? _theme;
        private RibbonSetup? _ribbon;

        public Result OnStartup(UIControlledApplication application)
        {
            var problems = new List<string>();
            AddinServices.RevitWindow = new AIchatREVIT.Chat.Safety.OwnerWindow(() => RevitUiCompat.ReadMainWindow(application)); // trước khi dựng khung chat
            application.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

            // Thư mục dự án: thư mục đang đồng bộ đám mây bị từ chối; danh sách đó nằm trong registry (chỉ đọc khi cần).
            AIchatREVIT.Chat.Projects.CloudFolders.SystemSyncRoots = AIchatREVIT.Chat.Projects.WindowsSyncRoots.Read;

            try
            {
                _theme = new ThemeCoordinator(application);
                AddinServices.Theme = _theme.State;
            }
            catch (Exception ex)
            {
                // Không đọc được giao diện Revit: dùng bộ màu sáng mặc định, mọi thứ khác vẫn chạy.
                problems.Add("Bộ màu sáng / tối: " + ex.GetType().Name + ": " + ex.Message);
            }

            // Đọc file .rvt, .rfa trong thư mục dự án (việc A4): tạo ExternalEvent trước khi dựng phiên dự án (McpHost).
            RevitFileHost.Register(application.ControlledApplication.VersionNumber);

            try
            {
                // MCP server cho Claude Code (giai đoạn 3). Lỗi thì không hiện hộp thoại: khung chat nhắc ở mỗi lượt, Claude vẫn
                // trả lời được nhưng chưa thao tác được mô hình.
                AddinServices.Mcp = McpHost.Start();
                AddinServices.Mcp.Watch(application);
            }
            catch (Exception ex)
            {
                AddinServices.McpStartError = ex.GetType().Name + ": " + ex.Message;
            }

            try
            {
                // Quản lý thiết bị: chỉ đọc registry và đường dẫn ở đây; hỏi máy chủ chạy ở luồng nền sau trễ ngẫu nhiên.
                DiagnosticsInfo.RememberRevit(application.ControlledApplication);
                DeviceHost.Start(application.ControlledApplication.VersionNumber);
            }
            catch (Exception ex)
            {
                problems.Add("Quản lý thiết bị: " + ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                AddinServices.ChatPane = ChatPaneHost.Register(application, AddinServices.Theme);
            }
            catch (Exception ex)
            {
                // Nút Chat sẽ báo lỗi này khi bấm; không hiện hộp thoại lúc khởi động.
                AddinServices.ChatPaneError = ex;
            }

            try
            {
                _ribbon = RibbonSetup.Create(application, AddinServices.Theme);
            }
            catch (Exception ex)
            {
                problems.Add("Nút trên ribbon: " + ex.GetType().Name + ": " + ex.Message);
            }

            if (problems.Count > 0)
            {
                TryShow("AIchatREVIT gặp lỗi khi khởi động:\n\n" + string.Join("\n", problems) + "\n\nHãy chụp hộp thoại này gửi người hỗ trợ.");
            }

            // Trả Succeeded kể cả khi một phần lỗi (đã báo ở trên): phần còn lại vẫn dùng được, và Revit vẫn gọi
            // OnShutdown để gỡ đăng ký sự kiện.
            return Result.Succeeded;
        }

        /// <summary>
        /// Revit đã dựng xong cửa sổ và đang gọi add-in: đọc sẵn cửa sổ chính để về sau không phải hỏi Revit ngoài lượt gọi của nó (lỗi S5).
        /// Chưa đọc được thì lần cần dùng đọc lại.
        /// </summary>
        private static void OnApplicationInitialized(object? sender, EventArgs e) => _ = AddinServices.RevitWindow.Handle;

        public Result OnShutdown(UIControlledApplication application)
        {
            TryRun(() => application.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized);
            // Gỡ mọi đăng ký sự kiện và huỷ câu trả lời đang chạy.
            TryRun(HistoryHost.Shutdown); // trước khi huỷ khung chat: còn đọc được màn hình để ghi lần cuối
            TryRun(() => _ribbon?.Dispose());
            TryRun(() => AddinServices.ChatPane?.Dispose());
            TryRun(() => AddinServices.Mcp?.Dispose());
            TryRun(RevitFileHost.Shutdown);
            TryRun(() => _theme?.Dispose());
            TryRun(SkillHost.Shutdown);
            TryRun(DeviceHost.Shutdown);
            _ribbon = null;
            _theme = null;
            AddinServices.ChatPane = null;
            AddinServices.Mcp = null;
            return Result.Succeeded;
        }

        private static void TryShow(string text)
        {
            try
            {
                TaskDialog.Show("AIchatREVIT", text);
            }
            catch (Exception)
            {
                // Không hiện được hộp thoại: bỏ qua.
            }
        }

        private static void TryRun(Action action)
        {
            try
            {
                action();
            }
            catch (Exception)
            {
                // Revit đang đóng: bỏ qua.
            }
        }
    }
}
