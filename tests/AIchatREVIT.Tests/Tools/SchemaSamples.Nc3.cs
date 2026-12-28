using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp N3: mẫu đủ khoá cho kiểm schema của bốn lệnh.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc3() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ViewTools.ListViews] = "{\"kind\":\"floor_plan\",\"name_contains\":\"Level\",\"limit\":10,\"offset\":0}",
            [ViewTools.CreateViews] = "{\"views\":[{\"kind\":\"section\",\"name\":\"Section A\",\"view_type\":\"Section: Building Section\",\"level\":\"Level 1\","
                + "\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0},\"depth_mm\":3000,\"bottom_level\":\"Level 1\",\"top_level\":\"Level 2\","
                + "\"height_mm\":3000}]}",
            [SheetTools.CreateSheets] = "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Level 1 Plan\",\"title_block\":\"A1 metric: A1\",\"view_ids\":[100001]}]}",
            [ScheduleTools.CreateSchedule] = "{\"category\":\"doors\",\"fields\":[\"Type\",\"Width\"],\"name\":\"Door Schedule\",\"sort_by\":\"Type\",\"itemize\":true}",
        };
    }
}
