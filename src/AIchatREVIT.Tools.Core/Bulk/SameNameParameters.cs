using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Lỗi dùng thử S6: nhiều thông số mang cùng một tên trên một phần tử. Lệnh luôn đọc / ghi đúng thông số mà
    /// <c>Element.LookupParameter(tên)</c> trả (một chỗ chọn ở lớp Revit, chung cho <c>set_parameter</c> và lệnh hàng loạt). Phần này
    /// chỉ quyết có được coi lựa chọn đó là rõ hay không.
    /// </summary>
    public static class SameNameParameters
    {
        /// <summary>
        /// Trả 1 nếu chọn được: chỉ có một, hoặc mọi thông số cùng tên đều là thông số có sẵn của Revit (vd cột kết cấu có hai
        /// "Base Offset"). Có thông số dùng chung / thông số dự án / thông số family trong số đó thì trả số thông số: không đoán.
        /// </summary>
        /// <param name="builtIn">Mỗi thông số cùng tên: có phải thông số có sẵn của Revit không.</param>
        public static int UnclearCount(IReadOnlyList<bool> builtIn) =>
            builtIn.Count > 1 && builtIn.Any(b => !b) ? builtIn.Count : 1;

        /// <summary>Phần nêu nguyên nhân trong câu lỗi.</summary>
        public const string Cause = "at least one of them is a shared, project or family parameter, not built into Revit";
    }
}
