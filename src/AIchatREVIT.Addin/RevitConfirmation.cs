using System;
using Autodesk.Revit.UI;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Hộp xác nhận trước lệnh phá (xoá), trước lệnh thay đổi quá nhiều phần tử một lần (giai đoạn 4), và trước lệnh xuất lớn
    /// hay xuất IFC (đợt nâng cấp 2, M0: lời văn riêng nói rõ xuất không đổi mô hình, file đi đâu): dùng TaskDialog của
    /// chính Revit nên trông như hộp thoại có sẵn của Revit và theo giao diện sáng / tối của Revit. Mặc định là "Không" để lỡ
    /// tay Enter cũng không làm. Lời văn ở <see cref="SafetyTexts.Confirmation"/>. Gọi trên luồng chính.
    /// </summary>
    internal sealed class RevitConfirmation : IUserConfirmation
    {
        public const string Title = SafetyTexts.DialogTitle;

        public bool Confirm(WriteIntent intent)
        {
            ConfirmationText text = SafetyTexts.Confirmation(intent);
            using (var dialog = new TaskDialog(text.Title)
            {
                MainInstruction = text.Instruction,
                MainContent = text.Content,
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
                    // Không hiện được hộp thoại thì coi như không đồng ý: an toàn hơn là làm mà không hỏi.
                    return false;
                }
            }
        }
    }
}
