using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp N4: mẫu đủ khoá cho kiểm schema của hai lệnh.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc4() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [AnnotationTools.CreateDimensions] = "{\"view\":\"Level 1\",\"dimension_type\":\"Linear Dimension Style: Diagonal - 3mm Arial\",\"dimensions\":["
                + "{\"grids\":[\"A\",\"B\"],\"side\":\"start\",\"offset_mm\":800,\"through\":{\"x_mm\":0,\"y_mm\":0}},"
                + "{\"wall_ids\":[100001,100002],\"measure\":\"faces\"}]}",
            [AnnotationTools.TagElements] = "{\"view_id\":100001,\"categories\":[\"doors\",\"rooms\"],\"tag_type\":\"M_Door Tag: Standard\",\"only_untagged\":true,"
                + "\"leader\":false,\"element_ids\":[100002]}",
        };
    }
}
