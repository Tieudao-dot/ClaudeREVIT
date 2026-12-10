using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt nâng cấp 2, bước M5: mẫu đủ khoá (qua kiểm schema, không cần chạy được).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> M5() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [HostedFamilyTools.PlaceHostedFamilies] = "{\"family_type\":\"M_Wall Lamp: Standard\",\"instances\":["
                + "{\"host_id\":100001,\"along_mm\":1200,\"elevation_mm\":1500,\"side\":\"interior\"},"
                + "{\"host_id\":100002,\"x_mm\":3000,\"y_mm\":2000,\"rotation_deg\":90}]}",
            [LibraryFamilyTools.FindLibraryFamilies] = "{\"name_contains\":\"Table\",\"folder_contains\":\"Furniture\",\"limit\":20,\"offset\":0}",
            [LibraryFamilyTools.LoadFamily] = "{\"library\":\"Metric Library\",\"rfa\":\"Furniture/Tables/M_Table-Round.rfa\",\"types\":[\"0915mm Diameter\"]}",
        };
    }
}
