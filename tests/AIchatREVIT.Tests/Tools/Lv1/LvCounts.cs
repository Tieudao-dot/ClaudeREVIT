using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Số lệnh do các nhóm của đợt LV1 (nâng cấp lệnh vẽ, nhóm tên "lv<số>-…") thêm vào danh mục. Các test đếm lệnh của hai đợt nâng cấp trước
    /// (<c>MGopATests</c>, <c>MGopBTests</c>, <c>MtTests</c>, <c>NcTongTests</c>, <c>NcGop4Tests</c>, <c>Dot2Tests</c>…) cộng số này vào con số
    /// cố định của chúng, để mỗi luồng LV1 thêm lệnh mà không phải sửa lại từng con số.
    /// </summary>
    internal static class LvCounts
    {
        private static bool IsLv(IToolGroup group) =>
            group.Name.StartsWith("lv", StringComparison.Ordinal) && group.Name.Length > 2 && char.IsDigit(group.Name[2]);

        /// <summary>Tên lệnh Revit của các nhóm LV1, theo thứ tự đăng ký.</summary>
        public static System.Collections.Generic.IReadOnlyList<string> Names =>
            ToolGroups.All.Where(IsLv).SelectMany(g => g.Tools).Select(t => t.Name).ToList();

        /// <summary>Lệnh Revit của đợt LV1 (đọc + ghi).</summary>
        public static int Tools => ToolGroups.All.Where(IsLv).Sum(g => g.Tools.Count);

        /// <summary>Trong đó lệnh ghi / xuất.</summary>
        public static int Writes => ToolGroups.All.Where(IsLv).SelectMany(g => g.Tools).Count(t => t.Create().Writes);

        /// <summary>Trong đó lệnh chỉ đọc.</summary>
        public static int Reads => Tools - Writes;
    }
}
