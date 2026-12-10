using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class SchemaSamples
    {
        /// <summary>Đợt nâng cấp 2, bước M1: mẫu đủ mọi khoá (chỉ để qua kiểm schema).</summary>
        [SchemaSampleSet]
        internal static Dictionary<string, string> M1() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [BulkTools.FindElements] = "{\"category\":\"door\",\"level\":\"Level 1\",\"type\":\"M_Single-Flush: 0915 x 2134mm\",\"selected_only\":false,"
                + "\"where\":[{\"parameter\":\"Mark\",\"op\":\"equals\",\"value\":\"D1\"}]}",
            [BulkTools.ChangeTypes] = "{\"element_ids\":[1,2],\"new_type\":\"D2\"}",
            [BulkTools.SetParametersByFilter] = "{\"element_ids\":[1,2],\"changes\":[{\"parameter\":\"Sill Height\",\"value\":900}]}",
            [NumberingTools.RenumberElements] = "{\"element_ids\":[1,2],\"mode\":\"sequence\",\"order\":\"rows\",\"prefix\":\"D\",\"suffix\":\"a\","
                + "\"start\":1,\"step\":1,\"digits\":2}",
        };
    }
}
