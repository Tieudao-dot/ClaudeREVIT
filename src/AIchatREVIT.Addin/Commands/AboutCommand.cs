using System;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using AIchatREVIT.Chat.Views;

namespace AIchatREVIT.Addin.Commands
{
    /// <summary>
    /// Nút "Giới thiệu": hiện thông tin chẩn đoán trong một cửa sổ WPF (từ project Chat), theo bộ màu của Revit.
    /// Cửa sổ WPF lỗi thì hiện cùng nội dung bằng thẻ trong khung chat, kèm lỗi (đợt LV1-TB). Cửa sổ này giữ lại vì là bảng chẩn đoán nhiều dòng,
    /// bôi đen được, có nút Chép (không đóng khi chép): không hợp với thẻ chặn khung chat (lý do ở <c>docs/ban-giao/lv1-tb.md</c>).
    /// </summary>
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class AboutCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            string details;
            try
            {
                details = DiagnosticsInfo.Build(commandData.Application.Application);
            }
            catch (Exception ex)
            {
                details = "Không đọc được thông tin chẩn đoán: " + ex.GetType().Name + ": " + ex.Message;
            }

            try
            {
                var window = new AboutWindow("AIchatREVIT", details, AddinServices.Theme);
                new WindowInteropHelper(window).Owner = commandData.Application.MainWindowHandle;
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                // Cửa sổ lỗi: báo bằng thẻ trong khung chat (hộp của Revit chỉ khi khung chat chưa mở được).
                ChatNotice.Show(
                    commandData.Application,
                    "AIchatREVIT",
                    details + "\n\nKhông mở được cửa sổ Giới thiệu: " + ex.GetType().Name + ": " + ex.Message);
            }

            return Result.Succeeded;
        }
    }
}
