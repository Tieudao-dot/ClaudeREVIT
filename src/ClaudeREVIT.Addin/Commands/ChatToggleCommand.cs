using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace ClaudeREVIT.Addin.Commands
{
    /// <summary>Nút "Chat": bật / tắt khung chat. Mọi lỗi báo bằng hộp thoại, không ném ra Revit.</summary>
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class ChatToggleCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                if (AddinServices.ChatPane == null)
                {
                    Exception? error = AddinServices.ChatPaneError;
                    TaskDialog.Show(
                        "ClaudeREVIT",
                        "Khung chat chưa đăng ký được lúc Revit khởi động, nên chưa mở được."
                        + (error != null ? "\n\n" + error.GetType().Name + ": " + error.Message : string.Empty)
                        + "\n\nHãy chụp hộp thoại này gửi người hỗ trợ.");
                    return Result.Succeeded;
                }

                UIApplication uiApplication = commandData.Application;
                bool shown = ChatPaneHost.Toggle(uiApplication);
                if (!shown && uiApplication.ActiveUIDocument == null)
                {
                    TaskDialog.Show(
                        "ClaudeREVIT",
                        "Revit chỉ hiện các bảng (như Properties, Project Browser và khung chat) khi đã mở một dự án. "
                        + "Hãy mở hoặc tạo một dự án rồi bấm Chat lại.");
                }
            }
            catch (Exception ex)
            {
                TaskDialog.Show(
                    "ClaudeREVIT",
                    "Không mở / đóng được khung chat.\n\n" + ex.GetType().Name + ": " + ex.Message
                    + "\n\nHãy chụp hộp thoại này gửi người hỗ trợ.");
            }

            return Result.Succeeded;
        }
    }
}
