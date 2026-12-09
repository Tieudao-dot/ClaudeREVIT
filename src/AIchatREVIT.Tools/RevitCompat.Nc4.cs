using System.Collections.Generic;
using AIchatREVIT.Tools.Core;
using Autodesk.Revit.DB;

namespace AIchatREVIT.Tools
{
    /// <summary>
    /// Đợt nâng cấp N4 (kích thước, tag): khác biệt Revit API giữa các đời.
    /// <list type="bullet">
    /// <item><c>IndependentTag.Create</c>: bản <c>(Document, ElementId tagTypeId, ElementId viewId, Reference, XYZ, double)</c> chỉ có ở
    /// Revit 2024, không còn từ 2025. Bản <c>(Document, ElementId tagTypeId, ElementId viewId, Reference, bool addLeader, TagOrientation,
    /// XYZ)</c> có ở cả bốn đời (kiểm RevitAPI.xml của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, ngày 09/12/2026), nên chỉ
    /// dùng bản đó, và chỉ gọi ở đây.</item>
    /// <item><c>Creation.ItemFactoryBase.NewDimension</c>, <c>Creation.Document.NewRoomTag</c>, <c>HostObjectUtils.GetSideFaces</c>,
    /// <c>IndependentTag.GetTaggedLocalElementIds</c>, <c>RoomTag.TaggedLocalRoomId</c>, <c>Dimension.Segments</c> có cùng chữ ký ở
    /// cả bốn đời (kiểm cùng ngày). Vì vậy hiện không cần <c>#if</c>; đời mới đổi các hàm này thì sửa ở đây.</item>
    /// </list>
    /// </summary>
    internal static partial class RevitCompat
    {
        /// <summary>Tag theo nhóm (cửa, cửa sổ, tường, cột, dầm), chữ nằm ngang, đặt ở <paramref name="head"/>.</summary>
        public static IndependentTag Nc4CreateIndependentTag(Document document, ElementId tagTypeId, ElementId viewId, Reference reference, bool leader, XYZ head) =>
            IndependentTag.Create(document, tagTypeId, viewId, reference, leader, TagOrientation.Horizontal, head);

        /// <summary>Các mặt bên phẳng của tường (mặt ngoài rồi mặt trong) kèm tham chiếu; mặt cong bỏ qua.</summary>
        public static IReadOnlyList<KeyValuePair<Reference, PlanarFace>> Nc4WallSideFaces(Wall wall)
        {
            var faces = new List<KeyValuePair<Reference, PlanarFace>>();
            foreach (ShellLayerType side in new[] { ShellLayerType.Exterior, ShellLayerType.Interior })
            {
                IList<Reference> references;
                try
                {
                    references = HostObjectUtils.GetSideFaces(wall, side);
                }
                catch (Autodesk.Revit.Exceptions.ArgumentException)
                {
                    continue;
                }

                foreach (Reference reference in references)
                {
                    if (wall.GetGeometryObjectFromReference(reference) is PlanarFace face)
                    {
                        faces.Add(new KeyValuePair<Reference, PlanarFace>(reference, face));
                    }
                }
            }

            return faces;
        }
    }
}
