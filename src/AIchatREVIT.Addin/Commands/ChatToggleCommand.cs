using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AIchatREVIT.Addin.Commands
{
    /// <summary>
    /// Nút "Chat": bật / tắt khung chat. Mọi lỗi báo, không ném ra Revit. Hai trường hợp "khung chat chưa mở được" (chưa đăng ký được lúc khởi
    /// động; chưa mở dự án nên Revit không hiện bảng) vẫn dùng hộp thoại của Revit vì không có khung chat để hiện thẻ (đợt LV1-TB); lỗi lạ khác
    /// báo bằng thẻ trong khung chat nếu hiện được.
    /// </summary>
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
                        "AIchatREVIT",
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
                        "AIchatREVIT",
                        "Revit chỉ hiện các bảng (như Properties, Project Browser và khung chat) khi đã mở một dự án. "
                        + "Hãy mở hoặc tạo một dự án rồi bấm Chat lại.");
                }
            }
            catch (Exception ex)
            {
                // Lỗi lạ: thử báo bằng thẻ trong khung chat; khung chat không hiện được thì hộp thoại của Revit.
                ChatNotice.Show(
                    commandData.Application,
                    "Không mở / đóng được khung chat",
                    ex.GetType().Name + ": " + ex.Message + "\n\nHãy chụp màn hình này gửi người hỗ trợ.");
            }

            return Result.Succeeded;
        }
    }
}
