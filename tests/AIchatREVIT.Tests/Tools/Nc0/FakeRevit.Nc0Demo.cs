using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>Thao tác ghi của nhóm lệnh thử (đợt thật khai thao tác ghi trong <c>IRevitWriter</c> ở <c>Backend.Nc&lt;N&gt;.cs</c>).</summary>
    internal interface IDemoMarkerWriter
    {
        IReadOnlyList<long> PlaceDemoMarkers(long levelId, IReadOnlyList<XY> points);
    }

    /// <summary>Phần đọc của nhóm lệnh thử (đợt thật khai trong <c>IRevitBackend</c> ở <c>Backend.Nc&lt;N&gt;.cs</c>).</summary>
    internal interface IDemoMarkerReader
    {
        IReadOnlyList<ElementSummary> DemoMarkers();
    }
}

namespace AIchatREVIT.Tests.Tools
{
    using AIchatREVIT.Tests.Tools.Nc0;

    /// <summary>
    /// Đợt nâng cấp N0: phần giả của nhóm lệnh thử, viết như <c>FakeRevit.Nc&lt;N&gt;.cs</c> của một đợt thật: dùng kho phần tử
    /// chung (<see cref="AddElement"/>, <see cref="FakeElement.Extra"/>), gọi <see cref="WriteOp"/> trước mỗi thao tác ghi.
    /// </summary>
    internal sealed partial class FakeRevit : IDemoMarkerWriter, IDemoMarkerReader
    {
        private const string DemoMarkerCategory = "Generic Annotations";

        public IReadOnlyList<long> PlaceDemoMarkers(long levelId, IReadOnlyList<XY> points)
        {
            var ids = new List<long>();
            foreach (XY point in points)
            {
                WriteOp();
                FakeElement marker = AddElement(DemoMarkerCategory, "Demo Marker", LevelOf(levelId).Id, point);
                marker.InListElements = false; // ghi chú: Revit thật không liệt kê trong list_elements
                marker.Extra["nc0.marker"] = true;
                ids.Add(marker.Id);
            }

            return ids;
        }

        public IReadOnlyList<ElementSummary> DemoMarkers()
        {
            Touch("DemoMarkers");
            return ElementsOf(DemoMarkerCategory).Where(e => e.Extra.ContainsKey("nc0.marker"))
                .Select(e => new ElementSummary(e.Id, e.Category, e.Name) { Point = e.Start, LevelId = e.LevelId })
                .ToList();
        }
    }
}
