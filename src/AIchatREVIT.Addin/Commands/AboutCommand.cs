using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AIchatREVIT.Addin.Commands
{
    /// <summary>
    /// Nút "Giới thiệu" trên ribbon: mở khung chat ở Cài đặt &gt; Kiểm tra hệ thống, nơi có thông tin phiên bản, đời Revit, thư mục add-in và nút
    /// Chép thông tin (chủ dự án dặn 11/12/2026: bỏ cửa sổ Giới thiệu, mọi thông báo nằm trong khung chat). Khung chat chưa mở được thì đi đường thông
    /// báo dự phòng <see cref="ChatNotice"/> với cùng nội dung (thẻ trong khung chat nếu hiện được, không thì hộp của Revit); không dựng lại cửa sổ.
    /// </summary>
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class AboutCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                if (ChatPaneHost.OpenDiagnostics(commandData.Application))
                {
                    return Result.Succeeded;
                }
            }
            catch (Exception)
            {
                // Rơi xuống đường thông báo dự phòng bên dưới.
            }

            string details;
            try
            {
                details = DiagnosticsInfo.Build(commandData.Application.Application);
            }
            catch (Exception ex)
            {
                details = "Không đọc được thông tin chẩn đoán: " + ex.GetType().Name + ": " + ex.Message;
            }

            ChatNotice.Show(commandData.Application, "AIchatREVIT", details);
            return Result.Succeeded;
        }
    }
}
