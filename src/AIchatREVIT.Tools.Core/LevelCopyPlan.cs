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

        /// <summary>Độ lệch so với tầng mới sao cho phần tử đứng nguyên chỗ.</summary>
        public static double Offset(double levelElevation, double offset, double newLevelElevation) => levelElevation + offset - newLevelElevation;
    }
}
