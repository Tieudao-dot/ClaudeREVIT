using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Đợt LV1 (11/12/2026): các nhóm lệnh của đợt nâng cấp lệnh vẽ (tên nhóm bắt đầu bằng "lv1-") đăng ký sau mọi nhóm của đợt 1 và
    /// đợt 2. Các test cũ đếm "50 lệnh", "36 lệnh ghi" hay "lệnh lượt B nằm cuối" tính phần của đợt cũ bằng số này thay vì viết cứng,
    /// nên mỗi luồng LV1 thêm lệnh không phải sửa lại từng test đếm.
    /// </summary>
    internal static class Lv1Registry
    {
        /// <summary>Tiền tố tên nhóm của đợt LV1.</summary>
        public const string GroupPrefix = "lv1-";

        public static bool IsLv1(string groupName) => groupName.StartsWith(GroupPrefix, System.StringComparison.Ordinal);

        /// <summary>Tên lệnh của các nhóm LV1, theo thứ tự đăng ký.</summary>
        public static IReadOnlyList<string> Names => ToolGroups.All.Where(g => IsLv1(g.Name)).SelectMany(g => g.Tools).Select(t => t.Name).ToList();

        public static int Count => Names.Count;

        public static int Writes
        {
            get
            {
                var names = new HashSet<string>(Names);
                return ToolCatalog.CreateAll().Count(t => names.Contains(t.Name) && t.Writes);
            }
        }

        public static int Reads => Count - Writes;

        /// <summary>Tên lệnh Revit đã đăng ký, không kể các nhóm LV1 (phần của đợt 1 và đợt 2).</summary>
        public static List<string> RegisteredBeforeLv1() =>
            ToolGroups.All.Where(g => !IsLv1(g.Name)).SelectMany(g => g.Tools).Select(t => t.Name).ToList();
    }
}
