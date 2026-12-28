using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: phần đọc cho lệnh xuất. <c>View.CanBePrinted</c> và <c>ExportDWGSettings.ListNames</c> có cùng chữ ký ở
    /// cả bốn đời 2024–2027 (RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, kiểm 09/12/2026).
    /// </summary>
    public sealed partial class RevitBackend
    {
        public IReadOnlyList<long> GetM2UnprintableViews(IReadOnlyList<long> viewIds)
        {
            Document doc = Doc;
            var result = new List<long>();
            foreach (long id in viewIds)
            {
                if (!(doc.GetElement(RevitCompat.ToId(id)) is View view) || view.IsTemplate || !view.CanBePrinted)
                {
                    result.Add(id);
                }
            }

            return result;
        }

        public IReadOnlyList<string> GetM2DwgSetupNames() => ExportDWGSettings.ListNames(Doc).ToList();
    }
}
