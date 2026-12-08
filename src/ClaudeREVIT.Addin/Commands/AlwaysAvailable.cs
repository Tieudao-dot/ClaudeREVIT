using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace ClaudeREVIT.Addin.Commands
{
    /// <summary>
    /// Nút bấm được cả khi chưa mở dự án nào (màn hình Home của Revit). Mặc định Revit chỉ cho bấm lệnh của add-in khi
    /// đã có tài liệu mở.
    /// </summary>
    public sealed class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories) => true;
    }
}
