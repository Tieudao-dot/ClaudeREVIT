using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using AIchatREVIT.Tests.Tools.Lv1Rs;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>Test độc lập cho lỗi dùng thử S6, S7, S11: ca biên quanh phần quyết định thuần.</summary>
    public sealed class FbKiemBAttackTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        // ----- S11 -----

        [Theory]
        [InlineData("<>")]
        [InlineData("<Solid")]
        [InlineData("Solid>")]
        [InlineData("<<Solid fill>>")]
        [InlineData("fill")]
        public void S11_HalfBracketsAndJunk_MatchNothing(string wanted)
        {
            var patterns = new[] { new FillPatternName(1, "<Solid fill>", true, true) };
            Assert.Null(FillPatternNames.Find(patterns, wanted));
        }

        [Fact]
        public void S11_TheSameNameAsDraftingAndModel_GivesTheDraftingOne_WhateverTheOrder()
        {
            var patterns = new[] { new FillPatternName(1, "Brick", false, false), new FillPatternName(2, "Brick", true, false) };
            Assert.Equal(2, FillPatternNames.Find(patterns, "brick")!.Id);
            Assert.Equal(2, FillPatternNames.Find(Enumerable.Reverse(patterns), "<brick>")!.Id);
        }

        [Fact]
        public void S11_Solid_PrefersTheDraftingSolid_AndGivesNothingWhenThereIsNone()
        {
            var patterns = new[] { new FillPatternName(1, "Плотный", false, true), new FillPatternName(2, "Сплошной", true, true) };
            Assert.Equal(2, FillPatternNames.Find(patterns, "solid")!.Id);
            Assert.Null(FillPatternNames.Find(new[] { new FillPatternName(1, "Brick", true, false) }, "solid"));
        }

        // ----- S6 -----

        [Theory]
        [InlineData(new[] { true }, 1)]
        [InlineData(new[] { false }, 1)]
        [InlineData(new[] { true, true }, 1)]
        [InlineData(new[] { true, true, true }, 1)]
        [InlineData(new[] { true, false }, 2)]
        [InlineData(new[] { false, false }, 2)]
        public void S6_OnlyAllBuiltInTwinsAreClear(bool[] builtIn, int count) => Assert.Equal(count, SameNameParameters.UnclearCount(builtIn));

        [Fact]
        public void S6_ASharedTwin_IsRefusedByFindElementsToo()
        {
            FakeElement column = _h.Revit.AddElement("Structural Columns", "UC", 1, new XY(0, 0), new XY(0, 0));
            column.Params["Base Offset"] = new FakeParam(ParameterKind.Length, false, _h.Revit.Mm(0));
            column.Extra[FakeRevit.M1DuplicatePrefix + "Base Offset"] = 2;
            string error = _h.Fail(BulkTools.FindElements, "{\"category\":\"column\",\"where\":[{\"parameter\":\"Base Offset\",\"op\":\"equals\",\"value\":0}]}");
            Assert.Contains("not built into Revit", error);
        }

        // ----- S7 -----

        /// <summary>Cấy lỗi S7c: lớp Revit tính luật bộ phận con rồi bỏ kết quả mà không bài nào đỏ.</summary>
        [Fact]
        public void S7_TheRevitBackend_StoresTheAnswerOnThePlacedElement() => Assert.Contains("placed.IsPartOfAnother = PlacedParts.IsPartOfAnother(",
            System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitBackend.Nc5.cs")));

        [Theory]
        [InlineData("OST_Doors", false, false)]
        [InlineData("OST_Columns", false, false)]
        [InlineData(null, false, false)]
        [InlineData("OST_Furniture", true, true)]
        [InlineData("OST_CurtainWallPanels", false, true)]
        [InlineData("OST_CurtainWallMullions", false, true)]
        [InlineData("OST_StairsRailingBaluster", false, true)]
        public void S7_OnlyPartsAreLeftOut(string? category, bool nested, bool part) => Assert.Equal(part, PlacedParts.IsPartOfAnother(category, nested));
    }
}
