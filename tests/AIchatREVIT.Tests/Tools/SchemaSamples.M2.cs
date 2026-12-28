using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>Đợt nâng cấp 2, bước M2: mẫu đủ khoá cho kiểm schema của ba lệnh xuất.</summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> M2() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ExportSheetTools.ExportSheets] = "{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"views\":[\"Level 1\"],\"name\":\"Ho so\",\"dwg_setup\":\"Setup 1\"}",
            [ExportIfcTools.ExportIfc] = "{\"version\":\"ifc4_rv\",\"view\":\"{3D}\",\"name\":\"Mo hinh\"}",
            [ExportScheduleTools.ExportSchedules] = "{\"schedules\":[\"Door Schedule\"],\"name\":\"Thong ke\"}",
        };
    }
}
