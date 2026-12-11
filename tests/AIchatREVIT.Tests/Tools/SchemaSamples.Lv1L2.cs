using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt LV1, luồng L2: mẫu đủ khoá cho kiểm schema của bốn lệnh mới.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Lv1L2() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RoomLayoutTools.CreateRoomLayout] = "{\"level\":\"Level 1\",\"base_level\":\"Level 1\",\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000}],"
                + "\"size_basis\":\"clear\",\"exterior_type\":\"Basic Wall: Generic - 200mm\",\"interior_type\":\"Basic Wall: Generic - 200mm\",\"floors\":true,"
                + "\"floor_type\":\"Floor: Generic 150mm\",\"create_rooms\":true,\"base_offset_mm\":0,\"top_level\":\"Level 2\",\"top_offset_mm\":0}",
            [OpeningsByRoomTools.PlaceOpeningsByRoom] = "{\"level\":\"Level 1\",\"items\":[{\"kind\":\"door\",\"type\":\"M_Single-Flush\",\"room\":\"A\",\"wall\":\"between:B\","
                + "\"at\":\"left:600\",\"swing_into\":\"B\",\"sill_height_mm\":0,\"flip_hand\":false}]}",
            [ResolvePointsTools.ResolvePoints] = "{\"refs\":[\"A/1\",\"room:A:corner:SW\"],\"level\":\"Level 1\"}",
            [CeilingTools.CreateCeiling] = "{\"level\":\"Level 1\",\"ceiling_type\":\"Compound Ceiling: 600 x 600mm Grid\",\"rooms\":[\"A\"],"
                + "\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":1000}],\"height_mm\":2700}",
        };
    }
}
