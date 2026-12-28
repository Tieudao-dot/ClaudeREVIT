using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một dòng của kế hoạch tạo mới: "24 tường".</summary>
    public sealed class CreationPlanItem
    {
        internal CreationPlanItem(string label, int count)
        {
            Label = label;
            Count = count;
        }

        /// <summary>Tên loại phần tử bằng tiếng Việt (do MÃ lệnh đặt, đã làm thành một dòng).</summary>
        public string Label { get; }

        /// <summary>Số phần tử sẽ tạo (≥ 1).</summary>
        public int Count { get; }
    }

    /// <summary>
    /// Đợt LV1 (cổng trong khung chat, Q2 phương án b, chủ dự án chốt 11/12/2026): kế hoạch TẠO MỚI của một lệnh gộp / <c>run_steps</c>
    /// ("sẽ tạo 24 tường, 3 sàn, 9 cửa"). Do MÃ lệnh tính từ chính danh sách nó sắp tạo, không do Claude khai: lệnh không có tham số nào
    /// nhận kế hoạch. Cổng an toàn hỏi khách MỘT lần cho cả kế hoạch (<see cref="SafetyPolicyGate"/>); khách đồng ý thì phần tạo mới
    /// được miễn ngưỡng <see cref="SafetyLimits.ConfirmAboveElementCount"/>. Xoá và sửa phần tử có sẵn không nằm trong kế hoạch,
    /// vẫn đi đường hỏi cũ. Kế hoạch lớn hơn <see cref="SafetyLimits.MaxPlanElements"/> bị từ chối không hỏi; sau khi chạy,
    /// <see cref="ToolContext.Write{T}"/> đối chiếu số phần tử thật với kế hoạch và hoàn tác cả lệnh nếu thật nhiều hơn.
    /// </summary>
    public sealed class CreationPlan
    {
        private CreationPlan(IReadOnlyList<CreationPlanItem> items, int total)
        {
            Items = items;
            Total = total;
        }

        /// <summary>Các dòng của kế hoạch, theo thứ tự lệnh khai (loại trùng tên đã gộp).</summary>
        public IReadOnlyList<CreationPlanItem> Items { get; }

        /// <summary>Tổng số phần tử tạo mới (cộng mọi dòng; chặn ở <see cref="int.MaxValue"/>).</summary>
        public int Total { get; }

        /// <summary>
        /// Dựng kế hoạch. Tên loại một dòng (<see cref="OneLineText.Flatten"/>), không rỗng, không dài hơn
        /// <see cref="SafetyLimits.MaxPlanLabelChars"/>; số lượng ≥ 1; nhiều nhất <see cref="SafetyLimits.MaxPlanItems"/> dòng khác tên.
        /// Vi phạm là lỗi của mã lệnh (ném <see cref="ArgumentException"/>). Tổng quá trần <see cref="SafetyLimits.MaxPlanElements"/> vẫn
        /// dựng được: cổng từ chối nó.
        /// </summary>
        public static CreationPlan Create(IEnumerable<KeyValuePair<string, int>> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            var merged = new List<CreationPlanItem>();
            long total = 0;
            foreach (KeyValuePair<string, int> pair in items)
            {
                string label = OneLineText.Flatten(pair.Key).Trim();
                if (label.Length == 0 || label.Length > SafetyLimits.MaxPlanLabelChars)
                {
                    throw new ArgumentException("A plan line needs a label of 1 to " + SafetyLimits.MaxPlanLabelChars + " characters.", nameof(items));
                }

                if (pair.Value < 1)
                {
                    throw new ArgumentException("A plan line needs a count of at least 1.", nameof(items));
                }

                int existing = merged.FindIndex(m => string.Equals(m.Label, label, StringComparison.OrdinalIgnoreCase));
                if (existing >= 0)
                {
                    long sum = (long)merged[existing].Count + pair.Value;
                    merged[existing] = new CreationPlanItem(merged[existing].Label, sum > int.MaxValue ? int.MaxValue : (int)sum);
                }
                else
                {
                    merged.Add(new CreationPlanItem(label, pair.Value));
                }

                total += pair.Value;
            }

            if (merged.Count == 0)
            {
                throw new ArgumentException("A plan needs at least one line.", nameof(items));
            }

            if (merged.Count > SafetyLimits.MaxPlanItems)
            {
                throw new ArgumentException("A plan has at most " + SafetyLimits.MaxPlanItems + " lines.", nameof(items));
            }

            return new CreationPlan(merged, total > int.MaxValue ? int.MaxValue : (int)total);
        }

        /// <summary>Tiện cho mã lệnh: <c>CreationPlan.Of(("tường", 24), ("sàn", 3))</c>.</summary>
        public static CreationPlan Of(params (string Label, int Count)[] items) =>
            Create((items ?? throw new ArgumentNullException(nameof(items))).Select(i => new KeyValuePair<string, int>(i.Label, i.Count)));
    }
}
