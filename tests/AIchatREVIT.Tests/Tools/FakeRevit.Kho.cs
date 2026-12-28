using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N0: kho phần tử chung của Revit giả. Mọi đợt nâng cấp dựng phần tử giả (dầm, mái, phòng, view, tag…) bằng
    /// các hàm ở đây, trong test (dựng mô hình ban đầu) lẫn trong thao tác ghi giả của đợt (<c>FakeRevit.Nc&lt;N&gt;.cs</c>,
    /// gọi <see cref="WriteOp"/> trước). Phần tử nằm chung danh sách với phần tử của 16 lệnh cũ nên Ctrl+Z giả, rollback,
    /// <see cref="Fingerprint"/>, xoá kèm phần tử phụ thuộc (theo <see cref="FakeElement.HostId"/>, tầng, loại) tự đúng.
    /// Hàm phụ riêng của một đợt đặt tên có tiền tố đợt (vd <c>Nc1RoomAt</c>) để hai đợt song song không trùng tên.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        /// <summary>Id mới cho phần tử giả (cùng dãy với phần tử do lệnh tạo; hoàn tác trả lại dãy cũ).</summary>
        public long NewId() => _nextId++;

        /// <summary>
        /// Thêm một phần tử giả vào mô hình. Toạ độ là đơn vị nội bộ (dùng <see cref="Mm"/> để đổi từ mm). Trong thao tác ghi giả
        /// thì gọi <see cref="WriteOp"/> trước, như mọi thao tác ghi khác.
        /// </summary>
        public FakeElement AddElement(string category, string name, long? levelId = null, XY? start = null, XY? end = null, long? hostId = null, long? typeId = null)
        {
            var element = new FakeElement
            {
                Id = NewId(),
                Category = category ?? throw new ArgumentNullException(nameof(category)),
                Name = name ?? throw new ArgumentNullException(nameof(name)),
                LevelId = levelId,
                HostId = hostId,
                TypeId = typeId,
                Start = start ?? default(XY),
                End = end ?? start ?? default(XY),
            };
            Add(element);
            return element;
        }

        /// <summary>Các phần tử (không phải loại) của một nhóm Revit, theo tên nhóm (vd "Structural Framing").</summary>
        public IReadOnlyList<FakeElement> ElementsOf(string category) =>
            _elements.Where(e => !e.IsType && string.Equals(e.Category, category, StringComparison.Ordinal)).ToList();

        /// <summary>Thêm một loại cho <c>list_types</c> / <see cref="ToolContext.FindType"/>; <paramref name="isDefault"/>: loại mặc định của nhóm.</summary>
        public TypeInfo AddType(TypeKind kind, string familyName, string typeName, string category, bool isDefault = false)
        {
            var type = new TypeInfo(NewTypeId(), kind, familyName, typeName, category);
            Types.Add(type);
            if (isDefault)
            {
                DefaultTypes[kind] = type.Id;
            }

            return type;
        }

        /// <summary>Loại theo id, kiểm đúng nhóm loại (lỗi của test nếu sai).</summary>
        public TypeInfo TypeOf(long id, TypeKind kind) => Type(id, kind);

        /// <summary>Tầng theo id (lỗi của test nếu không có).</summary>
        public LevelInfo LevelOf(long id) => Level(id);

        private long _nextTypeId = 90001;

        private long NewTypeId()
        {
            while (Types.Any(t => t.Id == _nextTypeId))
            {
                _nextTypeId++;
            }

            return _nextTypeId++;
        }

        /// <summary>
        /// Loại có sẵn cho các <see cref="TypeKind"/> đợt N0 thêm (mục 3.5 của <c>docs/nang-cap/ke-hoach.md</c>), giống template
        /// kiến trúc hệ mét của Revit. Mái, cầu thang, ba loại view và kiểu kích thước có loại mặc định (như
        /// <c>Document.GetDefaultElementTypeId</c>); dầm, khung tên, tag thì không (Revit không có nhóm mặc định chung cho chúng).
        /// </summary>
        private void AddUpgradeTypes()
        {
            AddType(TypeKind.Beam, "M_Concrete-Rectangular Beam", "300 x 600mm", "Structural Framing");
            AddType(TypeKind.Roof, "Basic Roof", "Generic - 400mm", "Roofs", isDefault: true);
            AddType(TypeKind.Stairs, "Assembled Stair", "190mm max riser 250mm going", "Stairs", isDefault: true);
            AddType(TypeKind.TitleBlock, "A1 metric", "A1", "Title Blocks");
            AddType(TypeKind.FloorPlanView, "Floor Plan", "Floor Plan", "Views", isDefault: true);
            AddType(TypeKind.SectionView, "Section", "Building Section", "Views", isDefault: true);
            AddType(TypeKind.View3D, "3D View", "3D View", "Views", isDefault: true);
            AddType(TypeKind.Dimension, "Linear Dimension Style", "Diagonal - 3mm Arial", "Dimensions", isDefault: true);
            AddType(TypeKind.Tag, "M_Door Tag", "Standard", "Door Tags");
            AddType(TypeKind.Tag, "M_Window Tag", "Standard", "Window Tags");
            AddType(TypeKind.Tag, "M_Room Tag", "Room Tag", "Room Tags");

            // Đợt nâng cấp 2 (M0, cho M4): một loại tường kính, một loại đố, như template kiến trúc hệ mét. Không có loại mặc định
            // (Revit thật cũng không hỏi Document.GetDefaultElementTypeId cho hai nhóm này).
            AddType(TypeKind.CurtainWall, "Curtain Wall", "Storefront", "Walls");
            AddType(TypeKind.Mullion, "Rectangular Mullion", "50 x 150mm", "Curtain Wall Mullions");
        }
    }
}
