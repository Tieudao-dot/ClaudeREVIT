using System;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ClaudeREVIT.Chat.Views;

namespace ClaudeREVIT.Addin.Commands
{
    /// <summary>
    /// Nút "Giới thiệu": hiện thông tin chẩn đoán trong một cửa sổ WPF (từ project Chat).
    /// Cửa sổ WPF lỗi thì hiện cùng nội dung bằng hộp thoại của Revit, kèm lỗi.
    /// </summary>
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class AboutCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            string details = DiagnosticsInfo.Build(uiApp.Application);

            try
            {
                var window = new AboutWindow("ClaudeREVIT", details);
                new WindowInteropHelper(window).Owner = uiApp.MainWindowHandle;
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
