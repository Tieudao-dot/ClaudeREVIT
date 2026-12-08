using System;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ClaudeREVIT.Chat.Views;

namespace ClaudeREVIT.Addin.Commands
{
    /// <summary>
    /// Nút "Giới thiệu": hiện thông tin chẩn đoán trong một cửa sổ WPF (từ project Chat), theo bộ màu của Revit.
    /// Cửa sổ WPF lỗi thì hiện cùng nội dung bằng hộp thoại của Revit, kèm lỗi.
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
                var window = new AboutWindow("ClaudeREVIT", details, AddinServices.Theme);
                new WindowInteropHelper(window).Owner = commandData.Application.MainWindowHandle;
                window.ShowDialog();
            }
            catch (Exception ex)
            {
                TaskDialog.Show(
                    "ClaudeREVIT",
                    details + "\n\nKhông mở được cửa sổ WPF: " + ex.GetType().Name + ": " + ex.Message);
            }

            return Result.Succeeded;
        }
    }
}
