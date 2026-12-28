using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt LV1, luồng L3: mẫu đủ khoá cho kiểm schema của <c>set_view_3d</c> và <c>inspect_element</c>.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Lv1L3() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [View3DTools.SetView3D] = "{\"view\":\"3D View 1\",\"view_id\":100001,\"create\":false,\"name\":\"Nhin 3D\",\"view_type\":\"3D View: 3D View\",\"preset\":\"iso_ne\","
                + "\"perspective\":{\"eye\":[0,-20000,5000],\"target\":[0,0,1500]},"
                + "\"section_box\":{\"levels\":[\"Level 1\",\"Level 2\"],\"element_ids\":[100001],\"min\":[0,0,0],\"max\":[1000,1000,1000],\"margin_mm\":500},"
                + "\"section_box_off\":false,\"hide\":[\"roofs\",\"ceilings\"],\"unhide\":[\"walls\"],\"style\":\"hidden_line\"}",
            [InspectTools.InspectElement] = "{\"element_id\":100001}",
        };
    }
}
