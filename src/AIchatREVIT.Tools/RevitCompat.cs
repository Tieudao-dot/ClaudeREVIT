using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// CHỖ DUY NHẤT gom khác biệt Revit API giữa các đời (2024–2027) mà các lệnh dùng.
    /// <list type="bullet">
    /// <item><c>ElementId</c>: Revit 2024 có cả số 32 bit (<c>ElementId(int)</c>, <c>IntegerValue</c>) và 64 bit
    /// (<c>ElementId(long)</c>, <c>Value</c>); Revit 2026 và 2027 bỏ hẳn bản 32 bit. Dùng bản 64 bit cho cả bốn đời
    /// (kiểm trong RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, ngày 09/12/2026).</item>
    /// <item>Các hàm tạo phần tử dùng ở đây (Level.Create, Grid.Create, Wall.Create, Floor.Create, NewFamilyInstance,
    /// ViewPlan.Create, UnitUtils với ForgeTypeId) có cùng chữ ký ở cả bốn đời: không cần <c>#if</c>.</item>
    /// <item>Bước test tổng thể: <c>ElementTransformUtils.MoveElements</c> / <c>CopyElements(Document, ICollection&lt;ElementId&gt;,
    /// XYZ)</c>, <c>Element.Pinned</c>, thông số <c>WALL_HEIGHT_TYPE</c> / <c>FAMILY_TOP_LEVEL_PARAM</c> có ở cả bốn đời (kiểm
    /// RevitAPI.xml của gói Nice3point khi build bốn đời, 09/12/2026); gọi qua các hàm dưới đây.</item>
    /// </list>
    /// Đời mới đổi API thì sửa ở đây, không rải <c>#if</c> khắp mã.
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). "Một nơi" vẫn là lớp này: khác biệt giữa các đời mà đợt nâng cấp
    /// N&lt;N&gt; gặp ghi ở <c>RevitCompat.Nc&lt;N&gt;.cs</c> (cùng lớp). <c>#if</c> theo đời Revit chỉ được có trong các file
    /// <c>RevitCompat*.cs</c> (test tĩnh <c>StaticRulesTests</c> kiểm).
    /// </para>
    /// </summary>
    internal static partial class RevitCompat
    {
        public static ElementId ToId(long value) => new ElementId(value);

        public static long IdValue(ElementId id) => id.Value;

        public static bool IsCategory(Category? category, BuiltInCategory builtIn) =>
            category != null && category.Id.Value == (long)builtIn;

        /// <summary>
        /// Bước MT (đợt nâng cấp 2): tấm kính (Curtain Panels) và đố (Mullions) của tường kính là <c>FamilyInstance</c> thuộc nhóm
        /// mô hình, nhưng không phải "family đặt thêm": một mặt tiền kính có hàng trăm cái làm nhóm <c>family</c> của
        /// <c>find_elements</c> và <c>list_elements</c> phình ra. Cả hai lệnh bỏ chúng khỏi nhóm <c>family</c> bằng hàm này (số tấm và
        /// số đố đã có trong kết quả <c>create_curtain_walls</c>).
        /// </summary>
        public static bool IsCurtainWallPart(Category? category) =>
            IsCategory(category, BuiltInCategory.OST_CurtainWallPanels) || IsCategory(category, BuiltInCategory.OST_CurtainWallMullions);

        /// <summary>Bộ phận Revit sinh theo phần tử khác: đố / tấm tường kính, thanh lan can, family lồng trong family (<see cref="Nc5Placed.IsPart"/>).</summary>
        public static bool IsPartOfAnother(FamilyInstance instance) =>
            IsCurtainWallPart(instance.Category) || IsCategory(instance.Category, BuiltInCategory.OST_StairsRailingBaluster) || instance.SuperComponent != null;

        /// <summary>
        /// Giai đoạn 4, tài liệu workshared: phần tử đang do người khác giữ thì trả tên người giữ (chuỗi rỗng nếu Revit không
        /// cho biết), không thì null. Dùng <c>WorksharingUtils.GetCheckoutStatus(Document, ElementId, out string)</c>, có ở cả
        /// bốn đời 2024–2027 (kiểm RevitAPI.xml của gói Nice3point, 09/12/2026). Giá trị lấy từ bộ nhớ đệm của Revit nên chỉ là
        /// kiểm sớm để báo rõ; lúc commit Revit vẫn tự kiểm lần nữa (lỗi thì Transaction rollback).
        /// </summary>
        public static string? OtherOwner(Document document, ElementId id)
        {
            CheckoutStatus status = WorksharingUtils.GetCheckoutStatus(document, id, out string owner);
            return status == CheckoutStatus.OwnedByOtherUser ? (owner ?? string.Empty) : null;
        }

        /// <summary>Phần tử đã đổi hoặc đã xoá trên file trung tâm (máy này phải Reload Latest trước khi sửa).</summary>
        public static bool ChangedInCentral(Document document, ElementId id)
        {
            ModelUpdatesStatus status = WorksharingUtils.GetModelUpdatesStatus(document, id);
            return status == ModelUpdatesStatus.UpdatedInCentral || status == ModelUpdatesStatus.DeletedInCentral;
        }

        /// <summary>Tầng đỉnh gắn với phần tử (Top Constraint của tường, Top Level của cột), hoặc null.</summary>
        public static ElementId? TopLevelId(Element element)
        {
            Parameter? top = element is Wall
                ? element.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE)
                : element.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
            if (top == null || top.StorageType != StorageType.ElementId)
            {
                return null;
            }

            ElementId id = top.AsElementId();
            return id == null || id == ElementId.InvalidElementId ? null : id;
        }

        /// <summary>Dời các phần tử (Revit dời kèm phần tử gắn với chúng, vd cửa trên tường).</summary>
        public static void Move(Document document, IReadOnlyList<long> ids, XYZ offset) =>
            ElementTransformUtils.MoveElements(document, ids.Select(ToId).ToList(), offset);

        /// <summary>Sao chép các phần tử; trả id mới (kể cả phần tử Revit chép kèm).</summary>
        public static IReadOnlyList<long> Copy(Document document, IReadOnlyList<long> ids, XYZ offset) =>
            ElementTransformUtils.CopyElements(document, ids.Select(ToId).ToList(), offset).Select(IdValue).ToList();
    }
}
