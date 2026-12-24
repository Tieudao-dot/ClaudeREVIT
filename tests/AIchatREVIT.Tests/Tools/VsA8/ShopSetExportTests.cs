using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA8
{
    /// <summary>Vẽ shop A8: export_shop_set (đúng danh sách, thứ tự, thiếu / thừa / lỗi, layer DWG) và phần thuần.</summary>
    public sealed class ShopSetExportTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            _h.Revit.DeleteExportBaseFolder();
            _h.Dispose();
        }

        private List<FakeElement> Sheets(params string[] numbers) =>
            numbers.Select(n => _h.Revit.Nc3AddSheet(n, "Tờ " + n)).ToList();

        private static List<string> Names(JsonValue result) => result["files"].Items.Select(f => f["name"].AsString!).ToList();

        [Fact]
        public void TheWholeSet_InTheGivenOrder_AndOneRevisedSheetCarriesItsRevisionInTheFileName()
        {
            List<FakeElement> sheets = Sheets("A101", "A102", "A103");
            _h.Ok(ShopRevisionTools.CreateRevisions, "{\"description\":\"Góp ý\",\"sheets\":[\"A102\"]}");

            JsonValue result = _h.Ok(ExportShopSetTools.ExportShopSet,
                "{\"format\":\"pdf\",\"combine\":false,\"sheets\":[\"A103\",\"A101\",\"A102\"],\"file_name\":\"{order}_{number} - {name} - {rev}\"}");

            Assert.Equal(new[] { "01_A103 - To A103.pdf", "02_A101 - To A101.pdf", "03_A102 - To A102 - 1.pdf" }, Names(result));
            Assert.Equal(new[] { "pdf " + sheets[2].Id, "pdf " + sheets[0].Id, "pdf " + sheets[1].Id }, _h.Revit.M2ExportCalls);
            Assert.Equal(new[] { "A103", "A101", "A102" }, result["sheets"].Items.Select(s => s["number"].AsString));
            Assert.Equal("1", result["sheets"].Items.Last()["rev"].AsString);
            Assert.Empty(result["missing"].Items);
            Assert.Equal(0, result["not_in_list"]["count"].AsInt64);
            Assert.All(result["sheets"].Items, s => Assert.Equal("ok", s["status"].AsString));
        }

        [Fact]
        public void CombinedPdf_ReportsMissingRepeatedUnlistedAndUnprintable()
        {
            List<FakeElement> sheets = Sheets("A101", "A102", "A103", "A104");
            _h.Revit.M2Unprintable.Add(sheets[2].Id);
            JsonValue result = _h.Ok(ExportShopSetTools.ExportShopSet,
                "{\"format\":\"pdf\",\"name\":\"Bộ shop\",\"sheets\":[\"A102\",\"A999\",\"a102\",\"A103\",\"A101\"]}");

            Assert.Equal(new[] { "Bo shop.pdf" }, Names(result));
            Assert.Equal(new[] { "pdf " + sheets[1].Id + "," + sheets[0].Id }, _h.Revit.M2ExportCalls);
            Assert.Equal("A999", Assert.Single(result["missing"].Items).AsString);
            Assert.Equal("a102", Assert.Single(result["repeated"].Items).AsString);
            Assert.Equal("A104", Assert.Single(result["not_in_list"]["numbers"].Items).AsString);
            Assert.Equal(new[] { "ok", "cannot_print", "ok" }, result["sheets"].Items.Select(s => s["status"].AsString));
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void PlaceholderSheets_AreNotReportedAsMissing()
        {
            Sheets("A101");
            _h.Revit.VsA8Placeholders.Add("A900");
            JsonValue result = _h.Ok(ExportShopSetTools.ExportShopSet, "{\"format\":\"pdf\",\"sheets\":[\"a900\",\"A101\",\"A999\"]}");
            Assert.Equal("a900", Assert.Single(result["placeholder_sheets"].Items).AsString);
            Assert.Equal("A999", Assert.Single(result["missing"].Items).AsString);
            Assert.Equal("A101", Assert.Single(result["sheets"].Items)["number"].AsString);

            string error = _h.Fail(ExportShopSetTools.ExportShopSet, "{\"format\":\"pdf\",\"sheets\":[\"A900\"]}");
            Assert.Contains("Placeholder", error);
            Assert.Contains("A900", error);
            Assert.DoesNotContain("Not found", error);
        }

        [Fact]
        public void FailedSheets_AreReported_AndTheRestIsExported()
        {
            List<FakeElement> sheets = Sheets("A101", "A102");
            _h.Revit.M2FailingViews.Add(sheets[0].Id);
            JsonValue result = _h.Ok(ExportShopSetTools.ExportShopSet, "{\"format\":\"dwg\",\"sheets\":[\"A101\",\"A102\"]}");
            Assert.Equal(new[] { "failed", "ok" }, result["sheets"].Items.Select(s => s["status"].AsString));
            Assert.Equal("A101", Assert.Single(result["failed"].Items).AsString);
        }

        [Fact]
        public void Dwg_UsesSetupVersionAndLayers_AndSaysWhichLayersCouldNotBeSet()
        {
            Sheets("A101");
            _h.Revit.VsA8UnknownCategories.Add("grid");
            JsonValue result = _h.Ok(ExportShopSetTools.ExportShopSet,
                "{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"dwg_setup\":\"setup 1\",\"dwg_version\":\"2013\",\"merge_views\":false,"
                + "\"layers\":[{\"category\":\"walls\",\"layer\":\"A-WALL\",\"color\":3},{\"category\":\"grid\",\"layer\":\"A-GRID\",\"cut_layer\":\"A-GRID-CUT\"}]}");
            VsA8DwgOptions options = Assert.Single(_h.Revit.VsA8DwgExports);
            Assert.Equal("Setup 1", options.Setup);
            Assert.Equal("2013", options.Version);
            Assert.False(options.MergeViews);
            Assert.Equal(new[] { "wall:A-WALL:3", "grid:A-GRID:" }, options.Layers.Select(l => l.Category + ":" + l.Layer + ":" + l.Color));
            Assert.Equal(new[] { "OST_Walls" }, options.Layers[0].RevitCategories);
            Assert.Equal("grid", Assert.Single(result["layers_not_applied"].Items).AsString);
            Assert.Equal(new[] { "A101 - To A101.dwg" }, Names(result));
        }

        [Theory]
        [InlineData("{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"layers\":[{\"category\":\"family\",\"layer\":\"X\"}]}", "Use one of these")]
        [InlineData("{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"layers\":[{\"category\":\"wall\",\"layer\":\"A|B\"}]}", "layer name")]
        [InlineData("{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"layers\":[{\"category\":\"wall\",\"layer\":\"A\"},{\"category\":\"curtain_wall\",\"layer\":\"B\"}]}", "same Revit category")]
        [InlineData("{\"format\":\"dwg\",\"sheets\":[\"A101\"],\"dwg_setup\":\"Không có\"}", "Setup 1")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"A101\"],\"layers\":[{\"category\":\"wall\",\"layer\":\"A\"}]}", "only for format dwg")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"A101\"],\"combine\":false,\"file_name\":\"{sheet}\"}", "braces")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"Z9\"]}", "Z9")]
        [InlineData("{\"format\":\"pdf\",\"sheets\":[\"A101\"],\"combine\":false,\"name\":\"x\"}", "file_name")]
        public void BadRequests_ExportNothing(string args, string expected)
        {
            Sheets("A101");
            McpToolResult result = _h.Call(ExportShopSetTools.ExportShopSet, args);
            Assert.True(result.IsError);
            Assert.Contains(expected, result.Text);
            Assert.Empty(_h.Revit.ExportedFiles);
            Assert.False(Directory.Exists(Path.Combine(_h.Revit.ExportBaseFolder, "AIchatREVIT")));
        }

        [Fact]
        public void ManySheets_AskFirst_AndDecliningWritesNothing()
        {
            string[] numbers = Enumerable.Range(1, ToolLimits.ConfirmAboveExportItems + 1).Select(i => "B" + i).ToArray();
            Sheets(numbers);
            _h.Confirmation.Answer = false;
            McpToolResult result = _h.Call(ExportShopSetTools.ExportShopSet,
                "{\"format\":\"pdf\",\"sheets\":[" + string.Join(",", numbers.Select(n => "\"" + n + "\"")) + "]}");
            Assert.True(result.IsError);
            Assert.Single(_h.Confirmation.Asked);
            Assert.Empty(_h.Revit.ExportedFiles);
        }

        // ------------------------------------------------------------------ phần thuần

        [Fact]
        public void Compare_KeepsOrder_AndFindsMissingRepeatedAndExtra()
        {
            ShopSet.Match match = ShopSet.Compare(new[] { " a2", "A9", "A2", "A1" }, new[] { "A1", "A2", "A3" });
            Assert.Equal(new[] { "A2", "A1" }, match.Found);
            Assert.Equal(new[] { "A9" }, match.Missing);
            Assert.Equal(new[] { "A2" }, match.Duplicates);
            Assert.Equal(new[] { "A3" }, match.NotListed);
        }

        [Theory]
        [InlineData("{number} - {name} - {rev}", "A1", "Mặt bằng", "B", "A1 - Mặt bằng - B")]
        [InlineData("{number} - {name} - {rev}", "A1", "Mặt bằng", "", "A1 - Mặt bằng")]
        [InlineData("{rev}_{number}", "A1", "x", "", "A1")]
        [InlineData("{number} ({rev}) shop", "A1", "x", "2", "A1 (2) shop")]
        [InlineData("{order}-{number}", "A1", "x", "", "03-A1")]
        public void FileNames_FollowThePattern(string pattern, string number, string name, string rev, string expected) =>
            Assert.Equal(expected, ShopSet.FileName(pattern, number, name, rev, 3, 12));

        [Theory]
        [InlineData("{number}{x}")]
        [InlineData("{number")]
        [InlineData("a}b")]
        public void BadPatterns_AreReported(string pattern) => Assert.NotNull(ShopSet.PatternProblem(pattern));

        [Fact]
        public void Outlines_AreAlwaysClockwise()
        {
            var ccw = new List<XY> { new XY(0, 0), new XY(1, 0), new XY(1, 1), new XY(0, 1) };
            Assert.True(ShopSet.SignedArea(ShopSet.Clockwise(ccw)) < 0);
            ccw.Reverse();
            Assert.Equal(ccw, ShopSet.Clockwise(ccw));
        }
    }
}
