namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// <c>create_type</c> (lỗi dùng thử S2): dựng cấu trúc lớp của loại mới từ đâu. Phần quyết định thuần để lớp Revit và Revit giả dùng chung.
    /// </summary>
    public sealed class LayerStructurePlan
    {
        /// <summary>Lấy cấu trúc của loại vừa nhân bản rồi thay toàn bộ lớp (<c>CompoundStructure.SetLayers</c>).</summary>
        public bool EditSourceStructure { get; private set; }

        /// <summary>Cấu trúc dựng mới phải đặt <c>EndCap = NoEndCap</c> (tài liệu API: sàn và mái bắt buộc dùng giá trị này).</summary>
        public bool NewStructureNeedsNoEndCap { get; private set; }

        /// <remarks>Tường và mái giữ nguyên đường cũ (đang chạy được trên Revit thật); chỉ sàn và trần đổi.</remarks>
        public static LayerStructurePlan For(TypeKind kind, bool sourceHasStructure)
        {
            bool flat = kind == TypeKind.Floor || kind == TypeKind.Ceiling;
            return new LayerStructurePlan
            {
                EditSourceStructure = flat && sourceHasStructure,
                NewStructureNeedsNoEndCap = flat && !sourceHasStructure,
            };
        }
    }
}
