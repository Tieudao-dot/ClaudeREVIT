using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt LV1, luồng "Gộp bước": mẫu đủ khoá cho kiểm schema của <c>run_steps</c>.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Lv1Rs() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RunStepsTools.RunSteps] = "{\"steps\":["
                + "{\"tool\":\"create_walls\",\"as\":\"w\",\"label\":\"tường tầng 1\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}},"
                + "{\"tool\":\"place_door_window\",\"as\":\"d\",\"label\":\"cửa\",\"args\":{\"kind\":\"door\",\"type\":\"x\",\"openings\":[{\"wall_id\":\"$w.ids[0]\",\"offset_mm\":1000}]}}"
                + "]}",
        };
    }
}
