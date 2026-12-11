using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt LV1, luồng L3: <c>set_view_3d</c> tạo một view 3D mới (khai 1 phần tử). Mẫu tự dựng một tường để view có gì mà nhìn
        /// (không dựa vào phần tử của bộ khác). Nâng cấp <c>create_views</c> (3D đặt sẵn) nằm ở mẫu N3.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Lv1L3(FakeRevit revit)
        {
            revit.AddElement("Walls", "Lv1L3 Sample Wall", levelId: 1, start: new XY(revit.Mm(300000), revit.Mm(0)), end: new XY(revit.Mm(306000), revit.Mm(0))).Value = revit.Mm(3000);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [View3DTools.SetView3D] = "{\"create\":true,\"name\":\"Lv1L3 Sample 3D\",\"preset\":\"iso_ne\",\"hide\":[\"roofs\"],\"style\":\"shaded\"}",
            };
        }
    }
}
