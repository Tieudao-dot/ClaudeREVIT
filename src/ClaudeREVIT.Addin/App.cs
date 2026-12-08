using System;
using Autodesk.Revit.UI;

namespace ClaudeREVIT.Addin
{
    /// <summary>
    /// Điểm vào của add-in: Revit gọi OnStartup khi khởi động (khai báo trong ClaudeREVIT.addin).
    /// Giai đoạn 0 chỉ tạo tab và một nút trên ribbon để thử việc nạp add-in.
    /// </summary>
    public sealed class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                RibbonSetup.Create(application);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                // Không ném exception ra Revit; báo lỗi rõ để người dùng chụp gửi lại.
                TaskDialog.Show(
                    "ClaudeREVIT",
                    "ClaudeREVIT không tạo được nút trên ribbon.\n\n" + ex.GetType().Name + ": " + ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }
}
