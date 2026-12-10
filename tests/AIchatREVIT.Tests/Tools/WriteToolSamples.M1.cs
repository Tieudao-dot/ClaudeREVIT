using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>
        /// Đợt nâng cấp 2, bước M1: mẫu của ba lệnh ghi (đổi loại, đổi thông số, đánh số). Phần tử dựng ở vùng xa gốc toạ độ (x từ
        /// 500 m) để không lẫn với bộ mẫu khác; số mẫu có tiền tố "M1S-" để không trùng số của phần tử khác. Cả ba lệnh sửa phần tử
        /// đã có, nên đếm phần tử đã có.
        /// </summary>
        [WriteToolSampleSet(CountsExistingElements = new[] { BulkTools.ChangeTypes, BulkTools.SetParametersByFilter, NumberingTools.RenumberElements })]
        internal static Dictionary<string, string> M1(FakeRevit revit)
        {
            TypeInfo door = revit.Types.First(t => t.Id == 4001);
            TypeInfo other = revit.Types.FirstOrDefault(t => t.FullName == "M_Single-Flush: M1S 0864 x 2032mm")
                ?? revit.AddType(TypeKind.Door, "M_Single-Flush", "M1S 0864 x 2032mm", "Doors");
            FakeElement changed1 = revit.M1AddInstance("Doors", door.Id, 1, new XY(500000, 0));
            FakeElement changed2 = revit.M1AddInstance("Doors", door.Id, 1, new XY(502000, 0));
            FakeElement window1 = revit.M1AddInstance("Windows", 5001, 1, new XY(504000, 0));
            FakeElement window2 = revit.M1AddInstance("Windows", 5001, 1, new XY(506000, 0));
            FakeElement numbered1 = revit.M1AddInstance("Doors", door.Id, 1, new XY(508000, 0));
            FakeElement numbered2 = revit.M1AddInstance("Doors", door.Id, 1, new XY(510000, 0));
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [BulkTools.ChangeTypes] = "{\"element_ids\":[" + changed1.Id + "," + changed2.Id + "],\"new_type\":\"" + other.FullName + "\"}",
                [BulkTools.SetParametersByFilter] = "{\"element_ids\":[" + window1.Id + "," + window2.Id + "],\"changes\":[{\"parameter\":\"Comments\",\"value\":\"M1S\"}]}",
                [NumberingTools.RenumberElements] = "{\"element_ids\":[" + numbered1.Id + "," + numbered2.Id + "],\"mode\":\"sequence\",\"prefix\":\"M1S-\"}",
            };
        }
    }
}
