using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Lỗi dùng thử S10 (chủ dự án chốt 24/12/2026): <c>create_stairs railings:false</c> gỡ lan can Revit vừa tự dựng cho CHÍNH cầu
    /// thang đó, không thẻ hỏi. Phần quyết định thuần: ngoại lệ chỉ gồm lan can vừa gắn với cầu thang mới VÀ chưa có trước lệnh.
    /// </summary>
    public static class StairsRailingCleanup
    {
        /// <param name="associatedWithNewStairs">Lan can Revit báo là gắn với cầu thang vừa tạo (<c>GetAssociatedRailings</c>).</param>
        /// <param name="existedBefore">Mọi lan can của mô hình chụp TRƯỚC khi lệnh tạo cầu thang: không bao giờ bị gỡ.</param>
        public static IReadOnlyList<long> Plan(IEnumerable<long> associatedWithNewStairs, ICollection<long> existedBefore) =>
            associatedWithNewStairs.Where(id => !existedBefore.Contains(id)).Distinct().ToList();
    }
}
