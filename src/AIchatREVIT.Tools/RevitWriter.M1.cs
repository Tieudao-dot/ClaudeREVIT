using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1 (sửa hàng loạt, tự đánh số): phần ghi Revit (lớp <see cref="RevitWriter"/> chia nhiều file, xem
    /// RevitWriter.cs). Đã ở trong Transaction do <see cref="RevitTransactions"/> mở; không mở Transaction, không gọi
    /// <c>UnitUtils</c>, không <c>#if</c>. Hàm Revit API dùng ở đây (<c>Element.IsValidType</c>, <c>Element.ChangeTypeId(Document,
    /// ICollection&lt;ElementId&gt;, ElementId)</c>, <c>SpatialElement.Number</c>, <c>Parameter.Set(string)</c>) có cùng chữ ký ở cả bốn
    /// đời (đối chiếu RevitAPI.xml 10/12/2026). Lỗi ném ra làm cả lệnh rollback.
    /// </summary>
    internal sealed partial class RevitWriter
    {
        public IReadOnlyList<M1Replacement> M1ChangeTypes(IReadOnlyList<long> ids, long typeId)
        {
            List<ElementId> elementIds = ids.Select(RevitCompat.ToId).ToList();
            ElementId type = RevitCompat.ToId(typeId);
            if (!Element.IsValidType(_doc, elementIds, type))
            {
                throw new ToolException("Revit says the type " + RevitBackend.Id(typeId) + " is not valid for all of these elements. "
                    + "The whole command was rolled back; nothing was changed.");
            }

            IDictionary<ElementId, ElementId> replaced;
            try
            {
                replaced = Element.ChangeTypeId(_doc, elementIds, type);
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
            {
                throw new ToolException("Revit cannot change the type of some of these elements (an element inside a group or a nested family). "
                    + "The whole command was rolled back; nothing was changed.");
            }

            return (replaced ?? new Dictionary<ElementId, ElementId>())
                .Where(p => p.Key != p.Value)
                .Select(p => new M1Replacement(RevitCompat.IdValue(p.Key), RevitCompat.IdValue(p.Value)))
                .ToList();
        }

        public string M1SetNumber(long elementId, string number)
        {
            Element element = RevitBackend.FindElement(_doc, elementId);
            if (element is SpatialElement spatial)
            {
                spatial.Number = number;
                return spatial.Number ?? string.Empty;
            }

            Parameter? mark = element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK);
            if (mark == null || mark.IsReadOnly || mark.StorageType != StorageType.String || !mark.Set(number))
            {
                throw new ToolException("Revit refused the new Mark \"" + number + "\" of element " + RevitBackend.Id(elementId)
                    + ". The whole command was rolled back; nothing was changed.");
            }

            return mark.AsString() ?? string.Empty;
        }
    }
}
