using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt nâng cấp N1: mẫu đủ mọi khoá (chỉ để qua kiểm schema; có cả hai khoá loại trừ nhau).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc1() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TransformTools.RotateElements] = "{\"element_ids\":[1,2],\"angle_deg\":45,\"center\":{\"x_mm\":0,\"y_mm\":0}}",
            [TransformTools.MirrorElements] = "{\"element_ids\":[1],\"axis\":{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":1000}},"
                + "\"axis_grid\":\"3\",\"keep_original\":true}",
            [RoomTools.CreateRooms] = "{\"level\":\"Level 1\",\"rooms\":[{\"point\":{\"x_mm\":1000,\"y_mm\":1000},\"name\":\"Office\",\"number\":\"101\"}],\"auto\":false}",
            [RoomTools.ListRooms] = "{\"level\":\"Level 1\",\"limit\":10,\"offset\":0,\"with_boundary\":true}",
            [OpeningTools.CreateOpenings] = "{\"openings\":[{\"kind\":\"wall\",\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"host_id\":5,"
                + "\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":1000}],\"wall_id\":7,\"offset_mm\":1000,"
                + "\"width_mm\":900,\"height_mm\":2100,\"sill_mm\":0}]}",
        };
    }
}
