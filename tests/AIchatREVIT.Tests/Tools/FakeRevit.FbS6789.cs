using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Lỗi dùng thử 26.12.6 (S6, S7, S8): phần giả cư xử như Revit 2024 thật ở đúng các điểm đó.
    /// <list type="bullet">
    /// <item>S6: phần tử (cột kết cấu) có HAI thông số có sẵn trùng tên; <c>LookupParameter</c> (ở đây là <c>Params[tên]</c>) trả một.</item>
    /// <item>S8: đố / tấm tường kính không xoá riêng được: <c>Document.Delete</c> ném lỗi (xem <see cref="FbUndeletableKey"/>).</item>
    /// </list>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>S6: tiền tố khoá "thông số có sẵn thứ hai cùng tên".</summary>
        public const string FbBuiltInTwinPrefix = "fb.twin.";

        /// <summary>S7: phần tử là thành phần lồng trong family khác (<c>FamilyInstance.SuperComponent</c>).</summary>
        public const string FbNestedKey = "fb.superComponent";

        /// <summary>S8: phần tử Revit không cho xoá riêng.</summary>
        public const string FbUndeletableKey = "fb.undeletable";

        public const string FbRevitCannotDelete = "Revit reported an error while running delete_elements: One or more of the elementIds cannot be deleted. Parameter name: elementIds";

        private static int FbSameName(FakeElement element, string key) =>
            element.Extra.ContainsKey(FbBuiltInTwinPrefix + key) ? SameNameParameters.UnclearCount(new[] { true, true }) : 1;

        private static string? FbOstOf(string category) =>
            category == "Curtain Panels" ? "OST_CurtainWallPanels"
            : category == "Curtain Wall Mullions" ? "OST_CurtainWallMullions"
            : category == "Balusters" ? "OST_StairsRailingBaluster"
            : null;

        /// <summary>S8 (suy đoán): lần kiểm trước cho xoá nhưng lúc xoá Revit vẫn từ chối.</summary>
        public bool DeletionCheckMisses { get; set; }

        public IReadOnlyList<UndeletableElement> FbCannotDelete(IReadOnlyList<long> ids)
        {
            Touch("FbCannotDelete");
            return ids.Distinct().Select(Find).Where(x => !DeletionCheckMisses).Where(e => e != null && e.Extra.ContainsKey(FbUndeletableKey))
                .Select(e => new UndeletableElement(e!.Id, e.Category) { HostId = e.HostId }).ToList();
        }
    }
}
