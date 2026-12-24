using System;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt vẽ shop, việc A1: CHỖ DUY NHẤT đổi tên category của danh mục (<c>OST_…</c>, dạng chữ để danh mục không phụ thuộc Revit)
    /// sang <see cref="BuiltInCategory"/> và ngược lại. Tên nào đời Revit đang chạy không có thì coi như không có phần tử nào.
    /// </summary>
    internal static partial class RevitCompat
    {
        public static BuiltInCategory? BuiltIn(string ost) =>
            Enum.TryParse(ost, out BuiltInCategory value) && Enum.IsDefined(typeof(BuiltInCategory), value) ? value : (BuiltInCategory?)null;

        /// <summary>Tên <c>BuiltInCategory</c> của category, hoặc null với category do người dùng tạo.</summary>
        public static string? OstName(Category? category)
        {
            if (category == null)
            {
                return null;
            }

            // BuiltInCategory là enum 64 bit ở cả bốn đời (đối chiếu RevitAPI.dll): kiểm và đổi bằng long, không ép int.
            long value = category.Id.Value;
            return value < 0 && Enum.IsDefined(typeof(BuiltInCategory), value) ? ((BuiltInCategory)value).ToString() : null;
        }

        public static BuiltInCategory RequireBuiltIn(string ost) =>
            BuiltIn(ost) ?? throw new ToolException("This version of Revit has no category " + ost + ". Nothing was changed.");
    }
}
