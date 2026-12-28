using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt LV1, luồng "Gộp bước": <c>run_steps</c> với ba bước tạo mới (tường, cửa trên chính tường đó qua tham chiếu <c>$w.ids[0]</c>, sàn).
        /// Chỉ có bước tạo mới nên cổng thật chỉ thấy MỘT ý định (của cả nhóm): các bài kiểm "mỗi lệnh hỏi cổng đúng một lần, đúng một bước hoàn
        /// tác" vẫn đúng cho lệnh này.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> Lv1Rs(FakeRevit revit)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RunStepsTools.RunSteps] = "{\"steps\":["
                    + "{\"tool\":\"create_walls\",\"as\":\"w\",\"label\":\"tường\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":40000},\"end\":{\"x_mm\":5000,\"y_mm\":40000}}]}},"
                    + "{\"tool\":\"place_door_window\",\"args\":{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":\"$w.ids[0]\",\"offset_mm\":1500}]}},"
                    + "{\"tool\":\"create_floor\",\"args\":{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":40000},{\"x_mm\":5000,\"y_mm\":40000},{\"x_mm\":5000,\"y_mm\":44000},{\"x_mm\":0,\"y_mm\":44000}]}}"
                    + "]}",
            };
        }

        /// <summary>
        /// Số dòng của thẻ "Sẽ làm" khi mọi mẫu trong <paramref name="samples"/> cùng bị chặn ở chế độ Xem trước: mỗi lệnh một dòng, riêng
        /// <c>run_steps</c> mỗi BƯỚC một dòng (đợt LV1, gộp bước).
        /// </summary>
        internal static int PreviewLineCount(IReadOnlyDictionary<string, string> samples) =>
            samples.Sum(s => string.Equals(s.Key, RunStepsTools.RunSteps, StringComparison.Ordinal) ? JsonParser.Parse(s.Value)["steps"].Items.Count : 1);
    }
}
