using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA6
{
    /// <summary>Vẽ shop A6: luật gom / sinh mã và xếp tờ (thuần), kể cả dữ liệu ngẫu nhiên.</summary>
    public sealed class CodeRulesTests
    {
        private static List<CodeItem> Random(Random r)
        {
            int count = r.Next(1, 40);
            var order = Enumerable.Range(0, count).OrderBy(_ => r.Next()).ToList();
            return Enumerable.Range(0, count).Select(i =>
            {
                bool selected = r.Next(5) > 0;
                return new CodeItem
                {
                    Id = 100 + i,
                    Order = selected ? order[i] : int.MaxValue,
                    Selected = selected,
                    Existing = r.Next(3) == 0 ? "W" + r.Next(1, 6) : null,
                    Key = r.Next(3).ToString(),
                    Values = new double?[] { r.Next(4) * 10 + (r.NextDouble() * 0.4), r.Next(6) == 0 ? (double?)null : r.Next(3) },
                    Level = "L" + r.Next(2),
                };
            }).ToList();
        }

        private static readonly double[] Tolerances = { 1, 0.01 };

        [Fact]
        public void RandomModels_KeepTheRules()
        {
            for (int seed = 0; seed < 600; seed++)
            {
                var r = new Random(seed);
                List<CodeItem> items = Random(r);
                bool replace = r.Next(2) == 0;
                bool group = r.Next(4) > 0;
                var format = new CodeFormat { Prefix = "W", Start = 1, Step = 1 };
                CodePlan plan = CodeRules.Plan(items, group ? Tolerances : new double[0], group, replace, format);

                // Không phụ thuộc thứ tự đưa vào.
                CodePlan again = CodeRules.Plan(items.OrderBy(_ => r.Next()).ToList(), group ? Tolerances : new double[0], group, replace, format);
                Assert.Equal(plan.Changes.Select(c => c.Key.Id + "=" + c.Value), again.Changes.Select(c => c.Key.Id + "=" + c.Value));

                Assert.All(plan.Changes, c => Assert.True(c.Key.Selected));
                if (!replace)
                {
                    Assert.All(plan.Changes, c => Assert.Null(c.Key.Existing));
                }

                if (group)
                {
                    Assert.All(plan.Groups, g => Assert.All(g.Items, i => Assert.True(CodeRules.Same(g.Items[0], i, Tolerances), "seed " + seed)));
                }

                // Mã MỚI (không lấy lại của phần tử đang có) không trùng mã đang giữ, và hai nhóm không chung một mã mới.
                var kept = new HashSet<string>(items.Where(i => i.Existing != null && (!replace || !i.Selected)).Select(i => i.Existing!), StringComparer.OrdinalIgnoreCase);
                List<string> fresh = plan.Groups.Where(g => g.Code != null && !kept.Contains(g.Code!)).Select(g => g.Code!).ToList();
                Assert.Equal(fresh.Count, fresh.Distinct().Count());
                if (replace)
                {
                    Assert.All(plan.Changes, c => Assert.DoesNotContain(c.Value, kept));
                }

                // Mỗi phần tử được chọn nằm đúng một nhóm; sau khi ghi, nó có mã hoặc nhóm đang xung đột.
                foreach (CodeItem item in items.Where(i => i.Selected))
                {
                    CodeGroup g = Assert.Single(plan.Groups, x => x.Items.Contains(item));
                    bool coded = (!replace && item.Existing != null) || plan.Changes.Any(c => c.Key == item) || string.Equals(item.Existing, g.Code);
                    Assert.True(coded || g.ExistingCodes.Count > 1, "seed " + seed);
                }
            }
        }

        [Fact]
        public void RandomBoxes_NeverOverlapAndStayInside()
        {
            for (int seed = 0; seed < 400; seed++)
            {
                var r = new Random(seed);
                var area = new SheetRect(20, 20, 800, 570);
                var occupied = new List<SheetRect>();
                double gap = r.Next(0, 15);
                for (int i = 0; i < 25; i++)
                {
                    var size = new XY(r.Next(20, 400), r.Next(10, 250));
                    XY? center = SheetPacking.Find(area, occupied, size, gap);
                    if (center == null)
                    {
                        continue;
                    }

                    SheetRect rect = SheetRect.Around(center.Value, size);
                    Assert.True(rect.Inside(area), "seed " + seed);
                    Assert.DoesNotContain(occupied, o => o.Overlaps(rect, gap));
                    occupied.Add(rect);
                }

                Assert.NotEmpty(occupied);
            }
        }

        [Fact]
        public void ABoxLargerThanTheArea_HasNoPlace()
        {
            Assert.Null(SheetPacking.Find(new SheetRect(0, 0, 100, 100), new SheetRect[0], new XY(101, 10), 0));
            Assert.NotNull(SheetPacking.Find(new SheetRect(0, 0, 100, 100), new SheetRect[0], new XY(100, 100), 5));
        }
    }
}
