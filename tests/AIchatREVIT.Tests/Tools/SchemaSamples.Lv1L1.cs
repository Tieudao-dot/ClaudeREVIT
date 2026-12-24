using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt LV1, luồng L1: mẫu đủ khoá của hai lệnh mới (qua kiểm schema, không cần chạy được).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> Lv1L1() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TypeMaterialTools.CreateMaterial] = "{\"name\":\"Terracotta\",\"color_rgb\":[178,98,72],\"transparency_percent\":0,\"surface_pattern\":\"<Solid fill>\",\"cut_pattern\":\"Diagonal crosshatch\"}",
            [TypeMaterialTools.CreateType] = "{\"kind\":\"floor\",\"name\":\"Tiled floor\",\"based_on\":\"Floor: Generic 150mm\",\"layers\":[{\"material\":\"Tile\",\"thickness_mm\":10,\"function\":\"finish1\"},"
                + "{\"material\":\"Concrete\",\"thickness_mm\":140,\"function\":\"structure\"}]}",
        };
    }
}
