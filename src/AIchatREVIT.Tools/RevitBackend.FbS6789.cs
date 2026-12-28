using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Lỗi dùng thử S6, S8 (phần đọc Revit). <c>DocumentValidation.CanDeleteElement</c> và <c>FamilyInstance.SuperComponent</c> /
    /// <c>Host</c> có ở cả bốn đời. Chưa thử trên Revit thật: nhất là việc <c>CanDeleteElement</c> có trả false cho đố / tấm tường
    /// kính hay không (mới theo tài liệu).
    /// </summary>
    public sealed partial class RevitBackend
    {
        /// <summary>
        /// CHỖ DUY NHẤT chọn thông số theo tên khi trên phần tử có nhiều thông số cùng tên: <c>set_parameter</c> (đọc, ghi) và lệnh
        /// hàng loạt (lọc, bảng giá trị, ghi) cùng gọi, nên không thể lệch nhau.
        /// </summary>
        internal static Parameter? ParameterNamed(Element element, string name) => element.LookupParameter(name);

        public IReadOnlyList<UndeletableElement> FbCannotDelete(IReadOnlyList<long> ids)
        {
            Document doc = Doc;
            var blocked = new List<UndeletableElement>();
            foreach (long id in ids.Distinct())
            {
                ElementId elementId = RevitCompat.ToId(id);
                Element? element = doc.GetElement(elementId);
                if (element == null || DocumentValidation.CanDeleteElement(doc, elementId))
                {
                    continue;
                }

                Element? host = element is FamilyInstance instance ? instance.SuperComponent ?? instance.Host : null;
                blocked.Add(new UndeletableElement(id, element.Category?.Name ?? "(no category)")
                {
                    HostId = host != null ? RevitCompat.IdValue(host.Id) : (long?)null,
                });
            }

            return blocked;
        }
    }
}
