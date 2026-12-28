using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    public class GeometryTests
    {
        [Fact]
        public void GridLetters_SkipIAndO_AndContinueWithDoubleLetters()
        {
            IReadOnlyList<string> letters = GridLabels.Letters("A", 26);
            Assert.DoesNotContain("I", letters);
            Assert.DoesNotContain("O", letters);
            Assert.Equal("H", letters[7]);
            Assert.Equal("J", letters[8]);
            Assert.Equal("Z", letters[23]);
            Assert.Equal("AA", letters[24]);
            Assert.Equal("AB", letters[25]);
            Assert.Equal(new[] { "Y", "Z", "AA" }, GridLabels.Letters("Y", 3));
            for (int i = 0; i < 700; i++)
            {
                Assert.Equal(i, GridLabels.LetterIndex(GridLabels.LetterAt(i)));
            }

            Assert.Equal(-1, GridLabels.LetterIndex("I"));
            Assert.Equal(-1, GridLabels.LetterIndex("a"));
            Assert.Equal(-1, GridLabels.LetterIndex(""));
            Assert.Throws<ToolException>(() => GridLabels.Letters("O", 2));
            Assert.Equal(new[] { "3", "4" }, GridLabels.Numbers(3, 2));
        }

        [Fact]
        public void Names_RejectCharactersRevitRefuses()
        {
            Assert.Null(GridLabels.CheckName("Tầng 1"));
            Assert.NotNull(GridLabels.CheckName("A:1"));
            Assert.NotNull(GridLabels.CheckName("A{1}"));
            Assert.NotNull(GridLabels.CheckName("  "));
            Assert.NotNull(GridLabels.CheckName("a\tb"));
        }

        [Fact]
        public void Polygon_AreaOrientationAndIntersections()
        {
            var square = new List<XY> { new XY(0, 0), new XY(0, 10), new XY(10, 10), new XY(10, 0) };
            Assert.Equal(-100, PlanGeometry.SignedArea(square));
            Assert.Equal(40, PlanGeometry.Perimeter(square));
            List<XY> normal = PlanGeometry.NormalizeBoundary(square.Select(p => new XY(p.X * 1000, p.Y * 1000)).ToList(), "b");
            Assert.True(PlanGeometry.SignedArea(normal) > 0);

            Assert.True(PlanGeometry.SegmentsIntersect(new XY(0, 0), new XY(10, 10), new XY(0, 10), new XY(10, 0)));
            Assert.False(PlanGeometry.SegmentsIntersect(new XY(0, 0), new XY(10, 0), new XY(0, 5), new XY(10, 5)));
            Assert.True(PlanGeometry.SegmentsIntersect(new XY(0, 0), new XY(10, 0), new XY(5, 0), new XY(15, 0)));

            // Hình chữ L (lõm) hợp lệ.
            var lShape = new List<XY> { new XY(0, 0), new XY(6000, 0), new XY(6000, 3000), new XY(3000, 3000), new XY(3000, 6000), new XY(0, 6000) };
            Assert.Equal(6, PlanGeometry.NormalizeBoundary(lShape, "b").Count);

            // Điểm đi ngược lại cạnh cũ (chồng cạnh) là tự cắt.
            var spike = new List<XY> { new XY(0, 0), new XY(6000, 0), new XY(6000, 3000), new XY(6000, 1000), new XY(0, 3000) };
            Assert.Throws<ToolException>(() => PlanGeometry.NormalizeBoundary(spike, "b"));
        }

        [Fact]
        public void Units_RoundToTenthOfMm_WithoutNegativeZero()
        {
            var units = new FakeUnits();
            Assert.Equal(1234.6, units.ToMm(units.Mm(1234.56)));
            Assert.Equal("0", UnitConverterExtensions.Round(-0.00001, 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
