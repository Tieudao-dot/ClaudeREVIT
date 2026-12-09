using System;
using System.Linq;
using Autodesk.Revit.UI;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Hộp xác nhận trước lệnh phá (xoá): dùng TaskDialog của chính Revit nên trông như hộp thoại có sẵn của Revit và theo
    /// giao diện sáng / tối của Revit. Mặc định là "Không" để lỡ tay Enter cũng không xoá. Gọi trên luồng chính.
    /// </summary>
    internal sealed class RevitConfirmation : IUserConfirmation
    {
        public const string Title = "AIchatREVIT";

        public bool Confirm(WriteIntent intent)
        {
            string details = intent.Details.Count == 0 ? string.Empty : string.Join("\n", intent.Details.Select(d => "• " + d)) + "\n\n";
            using (var dialog = new TaskDialog(Title)
            {
                MainInstruction = intent.Summary,
                MainContent = details
                    + "Các phần tử phụ thuộc (vd cửa nằm trên tường bị xoá) cũng bị xoá theo. Xoá xong vẫn hoàn tác được bằng Ctrl+Z.\n\n"
                    + "Bạn có đồng ý xoá không?",
                CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
                DefaultButton = TaskDialogResult.No,
                TitleAutoPrefix = false,
            })
            {
                try
                {
                    return dialog.Show() == TaskDialogResult.Yes;
                }
                catch (Exception)
                {
                    // Không hiện được hộp thoại thì coi như không đồng ý: an toàn hơn là xoá mà không hỏi.
                    return false;
                }
            }
        }
    }
}
