using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Bước khép K2 (đợt nâng cấp 1): tra view chung cho các lệnh nhận <c>view</c> / <c>view_id</c> / view đang mở, trên danh sách
    /// view theo hợp đồng <c>list_views</c> của N3 (<see cref="IRevitBackend.GetNc3Views"/>). Trước đây N4
    /// (<c>AnnotationTools.ResolvePlanView</c>) và N6 (<c>ViewImageTools.FindView</c>) mỗi lệnh tự viết phần tra này. Chỉ gom
    /// phần tra; câu lỗi và luật chọn khi trùng tên vẫn của từng lệnh (kết quả gửi Claude không đổi).
    /// </summary>
    internal static class ViewLookup
    {
        /// <summary>View có id <paramref name="id"/>, hoặc null.</summary>
        public static Nc3ViewInfo? WithId(IReadOnlyList<Nc3ViewInfo> views, long id) => views.FirstOrDefault(v => v.Id == id);

        /// <summary>View đang mở trong Revit, hoặc null.</summary>
        public static Nc3ViewInfo? Active(IReadOnlyList<Nc3ViewInfo> views) => views.FirstOrDefault(v => v.IsActive);

        /// <summary>Mọi view trùng tên (không phân biệt hoa thường; tên đã bỏ dấu cách hai đầu ở lớp đọc tham số), theo thứ tự Revit trả.</summary>
        public static List<Nc3ViewInfo> Named(IReadOnlyList<Nc3ViewInfo> views, string name) =>
            views.Where(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
