using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Lỗi dùng thử S8: phần đọc Revit mới. Bản thật ở <c>Tools/RevitBackend.FbS6789.cs</c>.</summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Những id (trong <paramref name="ids"/>) mà Revit không cho xoá (<c>DocumentValidation.CanDeleteElement</c> trả false). Id
        /// không có trong mô hình thì bỏ qua. Chỉ đọc.
        /// </summary>
        IReadOnlyList<UndeletableElement> FbCannotDelete(IReadOnlyList<long> ids);
    }

    /// <summary>Một phần tử không xoá riêng được.</summary>
    public sealed class UndeletableElement
    {
        public UndeletableElement(long id, string category)
        {
            Id = id;
            Category = category;
        }

        public long Id { get; }

        public string Category { get; }

        /// <summary>Phần tử chủ (tường kính của đố / tấm kính, family ngoài của thành phần lồng), hoặc null khi Revit không cho biết.</summary>
        public long? HostId { get; set; }
    }
}
