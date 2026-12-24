using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Những chỗ Revit 2024 thật chặt hơn Revit giả, thấy khi dùng thử 24/12/2026 (docs/dung-thu/selftest-26-12-6.md). Mỗi mục ghi rõ đã đối
    /// chiếu với Revit thật hay chỉ là suy đoán.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        private const string LockedKey = "dt.locked";
        private const string PartKey = "dt.part";

        /// <summary>
        /// Số nét sketch Revit sinh theo mỗi sàn (đối chiếu Revit 2024: sàn chữ nhật kéo theo 5). true: <see cref="ModelElementIds"/> đếm cả chúng
        /// như add-in trước khi sửa S4, để thử rằng cổng vẫn huỷ lệnh tạo thừa.
        /// </summary>
        public bool CountsSketchLines { get; set; }

        /// <summary>true: lần kiểm "xoá được không" trả sai (luôn cho xoá), để thử nhánh Revit từ chối lúc xoá. Suy đoán, chưa thấy trên Revit thật.</summary>
        public bool LockedCheckFails { get; set; }

        /// <summary>Phần tử Revit không cho xoá riêng (đối chiếu Revit 2024: đố của tường kính Storefront).</summary>
        public FakeElement AddLocked(string category, string name, long? levelId = null, long? hostId = null)
        {
            FakeElement element = AddElement(category, name, levelId, hostId: hostId);
            element.Extra[LockedKey] = true;
            return element;
        }

        private static bool IsLocked(FakeElement element) => element.Extra.ContainsKey(LockedKey);

        /// <summary>Bộ phận của phần tử khác (đối chiếu Revit 2024: thanh lan can, mọi thanh báo điểm đặt (0, 0); đố ở góc hai tường kính).</summary>
        public FakeElement AddPart(string category, string name, long? levelId, XY at)
        {
            FakeElement element = AddElement(category, name, levelId, at, at);
            element.Extra[PartKey] = true;
            return element;
        }

        private static bool IsPart(FakeElement element) => element.Extra.ContainsKey(PartKey);

        private IEnumerable<long> SketchLineIds() =>
            CountsSketchLines ? ElementsOf("Floors").SelectMany(f => Enumerable.Range(1, 5).Select(i => -((f.Id * 10) + i))) : Enumerable.Empty<long>();
    }
}
