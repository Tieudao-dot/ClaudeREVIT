using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một phần tử gốc của <c>copy_elements to_level</c>, cao độ tính theo <c>Level.ProjectElevation</c> (đơn vị nội bộ).</summary>
    public sealed class LevelCopySource
    {
        public long Id { get; set; }

        public long BaseLevelId { get; set; }

        public double BaseElevation { get; set; }

        /// <summary>Tầng đỉnh gắn (tường, cột), nếu có.</summary>
        public double? TopElevation { get; set; }

        public double TopOffset { get; set; }

        /// <summary>Phần tử chủ (cửa trên tường), nếu có.</summary>
        public long? HostId { get; set; }
    }

    /// <summary>Một lần chép: các phần tử cùng tầng chân và cùng ràng buộc đỉnh, dịch đứng <see cref="Rise"/>.</summary>
    public sealed class LevelCopyGroup
    {
        public List<long> Ids { get; } = new List<long>();

        /// <summary>Độ dịch đứng của lần chép: chênh cao độ tầng đích với tầng chân gốc.</summary>
        public double Rise { get; set; }

        /// <summary>Cao độ tầng đỉnh GỐC của nhóm, hoặc null khi không gắn tầng đỉnh.</summary>
        public double? TopElevation { get; set; }

        public double TopOffset { get; set; }
    }

    /// <summary>
    /// Lỗi dùng thử S3: chép phần tử lên tầng khác. Chép thẳng tới đúng cao độ (không chép chồng lên bản gốc rồi mới đổi tầng), sau đó đổi
    /// tầng và tính lại độ lệch để vị trí thật không đổi.
    /// </summary>
    public static class LevelCopyPlan
    {
        /// <summary>
        /// Chia các phần tử thành từng lần chép: cùng tầng chân, cùng tầng đỉnh và độ lệch đỉnh. Phần tử có chủ cũng nằm trong danh sách thì
        /// đi cùng lần chép với chủ (chép cùng nhau mới gắn lại đúng chủ).
        /// </summary>
        public static IReadOnlyList<LevelCopyGroup> Groups(IReadOnlyList<LevelCopySource> sources, double targetElevation)
        {
            Dictionary<long, LevelCopySource> byId = sources.ToDictionary(s => s.Id);
            var groups = new List<LevelCopyGroup>();
            var keys = new Dictionary<(long, double?, double), LevelCopyGroup>();
            foreach (LevelCopySource source in sources)
            {
                LevelCopySource root = source;
                var seen = new HashSet<long> { root.Id };
                while (root.HostId.HasValue && byId.TryGetValue(root.HostId.Value, out LevelCopySource? host) && seen.Add(host.Id))
                {
                    root = host;
                }

                (long, double?, double) key = (root.BaseLevelId, root.TopElevation, root.TopElevation.HasValue ? root.TopOffset : 0);
                if (!keys.TryGetValue(key, out LevelCopyGroup? group))
                {
                    group = new LevelCopyGroup { Rise = targetElevation - root.BaseElevation, TopElevation = root.TopElevation, TopOffset = key.Item3 };
                    keys.Add(key, group);
                    groups.Add(group);
                }

                group.Ids.Add(source.Id);
            }

            return groups;
        }

        /// <summary>
        /// Tầng giữ đỉnh của bản sao (tường, cột). Có tầng đúng cao độ giữ nguyên độ lệch đỉnh thì lấy tầng đó; không thì (các tầng cao không
        /// đều) lấy tầng phía trên tầng đích gần đỉnh thật nhất, nơi gọi bù độ lệch để đỉnh không dời (ý của <c>LevelCopy.TopLevelFor</c> ở
        /// nhánh rvt/fb-dung-thu-12-loi). Phía trên tầng đích không có tầng nào thì null.
        /// </summary>
        /// <param name="levels">Cao độ mọi tầng; kết quả là vị trí trong danh sách này.</param>
        /// <param name="target">Cao độ tầng đích.</param>
        /// <param name="sameOffsetElevation">Cao độ tầng đỉnh gốc cộng độ dịch đứng.</param>
        /// <param name="top">Cao độ thật của đỉnh (đã kể độ lệch).</param>
        /// <param name="tolerance">Sai số coi là cùng cao độ.</param>
        public static int? TopLevelFor(IReadOnlyList<double> levels, double target, double sameOffsetElevation, double top, double tolerance)
        {
            int? nearest = null;
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] <= target + tolerance)
                {
                    continue;
                }

                if (Math.Abs(levels[i] - sameOffsetElevation) < tolerance)
                {
                    return i;
                }

                if (nearest == null || Math.Abs(levels[i] - top) < Math.Abs(levels[nearest.Value] - top))
                {
                    nearest = i;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Cột (khác tường) được gắn đỉnh vào chính tầng chân, chiều cao nằm ở độ lệch đỉnh. Cột như vậy chép lên tầng khác thì đỉnh
        /// gắn tầng đích và giữ độ lệch, không nhảy sang tầng phía trên với độ lệch âm (như mã trước đợt sửa S3).
        /// </summary>
        public static bool ColumnTopStaysOnBase(double sameOffsetElevation, double target, double tolerance) =>
            Math.Abs(sameOffsetElevation - target) < tolerance;

        /// <summary>
        /// Thứ tự đổi tầng đỉnh của cột từ <paramref name="currentTop"/> sang <paramref name="newTop"/> (cao độ hai tầng) để đỉnh không tụt
        /// xuống giữa chừng: true = đặt tầng trước, false = đặt độ lệch trước (ý của <c>LevelCopy.SetTopLevelBeforeOffset</c> ở nhánh
        /// rvt/fb-dung-thu-12-loi @ 85e2d14).
        /// </summary>
        public static bool SetTopLevelBeforeOffset(double currentTop, double newTop) => newTop > currentTop;

        /// <summary>Phần tử (đường nét khách chọn, family không có độ lệch…) mà add-in không gắn lại tầng được.</summary>
        public static string CannotPut(string what) =>
            what + " cannot be put on another level by AIchatREVIT; copy it with dz_mm instead. The whole command was rolled back; nothing was changed.";

        /// <summary>Phần tử đã ở tầng đích (Revit tự gắn lúc chép) và không có ràng buộc đỉnh: không phải sửa gì.</summary>
        public static bool AlreadyAttached(bool onTargetLevel, bool keepsATop) => onTargetLevel && !keepsATop;

        /// <summary>Đáy hay đỉnh khung bao lệch sau khi gắn tầng: bản sao không còn đứng đúng chỗ.</summary>
        public static bool Moved(double bottomBefore, double topBefore, double bottomAfter, double topAfter, double tolerance) =>
            Math.Abs(bottomAfter - bottomBefore) > tolerance || Math.Abs(topAfter - topBefore) > tolerance;

        public static string HeightNotKept(string what, string level) =>
            what + " did not keep its height when it was put on " + level + "; copy it with dz_mm instead. The whole command was rolled back; nothing was changed.";

        /// <summary>Độ lệch so với tầng mới sao cho phần tử đứng nguyên chỗ.</summary>
        public static double Offset(double levelElevation, double offset, double newLevelElevation) => levelElevation + offset - newLevelElevation;
    }
}
