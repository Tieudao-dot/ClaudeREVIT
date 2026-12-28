using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp N5: mẫu đủ khoá cho kiểm schema của lệnh <c>check_model</c>.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc5() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CheckTools.CheckModel] = "{\"checks\":[\"wall_gaps\",\"duplicates\",\"doors_without_wall\",\"rooms_not_enclosed\"],\"level\":\"Level 1\",\"limit\":10}",
        };
    }
}
