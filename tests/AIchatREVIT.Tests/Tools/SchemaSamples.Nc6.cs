using System;
using System.Collections.Generic;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp N6: mẫu đủ khoá cho kiểm schema của hai lệnh. Mẫu có cả hai khoá loại trừ nhau (view và view_id, cad và
    /// cad_id) nên lệnh tự từ chối trước khi tới Revit: test chung "tài liệu chỉ đọc" bỏ qua theo chính lệnh. Hai lệnh chạy thật
    /// trong test riêng của đợt (tests/AIchatREVIT.Tests/Tools/Nc6/), vì get_view_image cần người dùng cho phép.
    /// </summary>
    internal static partial class SchemaSamples
    {
        [SchemaSampleSet]
        internal static Dictionary<string, string> Nc6() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ViewImageTools.GetViewImage] = "{\"view\":\"Level 1\",\"kind\":\"floor_plan\",\"view_id\":100001,\"max_size_px\":800,\"angles\":[\"iso_ne\",\"top\"],\"level\":\"Level 1\",\"hide\":[\"roofs\"]}",
            [CadTools.ReadCadLines] = "{\"cad\":\"plan.dwg\",\"cad_id\":100001,\"layers\":[\"A-WALL\"],\"level\":\"Level 1\",\"limit\":100,\"offset\":0}",
        };
    }
}
