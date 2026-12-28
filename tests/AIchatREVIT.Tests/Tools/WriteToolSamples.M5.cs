using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    internal static partial class WriteToolSamples
    {
        /// <summary>Thư viện family giả dùng chung cho mẫu của M5 (thư mục tạm, xoá khi tiến trình test thoát).</summary>
        private static readonly Lazy<M5Library> M5SampleLibrary = new Lazy<M5Library>(() =>
        {
            var library = new M5Library("M5 Sample Library");
            AppDomain.CurrentDomain.ProcessExit += (sender, args) => library.Dispose();
            return library;
        });

        /// <summary>
        /// Đợt nâng cấp 2, bước M5: đặt một family gắn chủ lên tường riêng của mẫu (khai 1 phần tử) và nạp một family có tên mới
        /// mỗi lần dựng mẫu, nêu một loại (khai 1 + 1 = family và loại đó, đúng số phần tử Revit giả thêm). Toạ độ xa các mẫu khác.
        /// </summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> M5(FakeRevit revit)
        {
            FakeElement wall = revit.AddWall(new XY(400000, 0), new XY(405000, 0));
            M5Library library = M5SampleLibrary.Value;
            if (!revit.M5LibraryRoots.Exists(r => r.Name == library.Name))
            {
                library.On(revit);
            }

            string relative = "Furniture/M5 Sample " + Guid.NewGuid().ToString("N").Substring(0, 8) + ".rfa";
            library.Add(relative, types: "Small|Large");
            revit.FamilyLibrary.Remember(library.Name, relative);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [HostedFamilyTools.PlaceHostedFamilies] = "{\"family_type\":\"M_Wall Lamp: Standard\",\"instances\":[{\"host_id\":"
                    + wall.Id.ToString(CultureInfo.InvariantCulture) + ",\"along_mm\":2500,\"elevation_mm\":1800}]}",
                [LibraryFamilyTools.LoadFamily] = "{\"library\":\"" + library.Name + "\",\"rfa\":\"" + relative + "\",\"types\":[\"Small\"]}",
            };
        }
    }
}
