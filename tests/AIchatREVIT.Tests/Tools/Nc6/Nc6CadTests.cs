using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc6
{
    /// <summary>
    /// Đợt nâng cấp N6: lệnh <c>read_cad_lines</c>. Liệt kê file CAD và lớp, đổi nét sang toạ độ dự án (mm, theo phép đặt của
    /// file: dời, xoay, phóng), lọc lớp, chia trang, giới hạn độ dài kết quả, không chạm mô hình.
    /// </summary>
    public sealed class Nc6CadTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.RolledBack);
            Assert.Empty(_h.Confirmation.Asked);
            _h.Dispose();
        }

        private JsonValue Read(string json) => _h.Ok(CadTools.ReadCadLines, json);

        private string Fail(string json) => _h.Fail(CadTools.ReadCadLines, json);

        private Nc6Transform Placed(double xMm, double yMm, double zMm, double angleDeg = 0, double scale = 1)
        {
            double a = angleDeg * Math.PI / 180;
            double c = Math.Round(Math.Cos(a), 12) * scale;
            double s = Math.Round(Math.Sin(a), 12) * scale;
            return new Nc6Transform(new Nc6Point(_h.Revit.Mm(xMm), _h.Revit.Mm(yMm), _h.Revit.Mm(zMm)),
                new Nc6Point(c, s, 0), new Nc6Point(-s, c, 0), new Nc6Point(0, 0, scale));
        }

        private static double[] Nums(JsonValue array) => array.Items.Select(v => v.AsDouble ?? double.NaN).ToArray();

        private static JsonValue Layer(JsonValue result, string name) => result["layers"].Items.Single(l => l["name"].AsString == name);

        [Fact]
        public void Catalog_HasReadCadLines_ReadOnly()
        {
            ToolSpec spec = ToolCatalog.CreateAll().Single(t => t.Name == CadTools.ReadCadLines);
            Assert.False(spec.Writes);
            Assert.False(spec.Destructive);
            JsonValue schema = spec.ToDefinition().ToJson()["inputSchema"];
            Assert.Equal(new[] { "cad", "cad_id", "layers", "level", "limit", "offset" }, schema["properties"].Properties.Select(p => p.Key));
            Assert.Equal(ToolLimits.MaxCadSegments, schema["properties"]["limit"]["maximum"].AsDouble);
            Assert.Equal(ToolLimits.MaxCadSegments, schema["properties"]["limit"]["default"].AsDouble);
            Assert.Equal(ToolLimits.MaxCadLayersListed, schema["properties"]["layers"]["maxItems"].AsDouble);
        }

        [Fact]
        public void NoCadFiles_ListSaysHowToLinkOne()
        {
            JsonValue result = Read("{}");
            Assert.Equal(0, result["total"].AsDouble);
            Assert.Empty(result["cad_files"].Items);
            Assert.Contains("Link CAD", result["note"].AsString);
        }

        [Fact]
        public void List_ShowsEveryFile_SortedByName_WithLevelViewElevationAndLayers()
        {
            Nc6FakeCad site = _h.Revit.Nc6AddCad("site.dxf", linked: false, transform: Placed(0, 0, -500), onlyInView: "Level 1");
            site.Line("C-ROAD", 0, 0, 1000, 0);
            Nc6FakeCad plan = _h.Revit.Nc6AddCad("Plan.dwg", levelId: 2, transform: Placed(0, 0, 4000));
            plan.Line("A-WALL", 0, 0, 1000, 0).Line("a-door", 0, 0, 0, 900);
            plan.ExtraLayers.Add("A-TEXT");

            JsonValue result = Read("{}");
            Assert.Equal(2, result["total"].AsDouble);
            JsonValue[] files = result["cad_files"].Items.ToArray();
            Assert.Equal(new[] { "Plan.dwg", "site.dxf" }, files.Select(f => f["name"].AsString));

            Assert.Equal(plan.Id, files[0]["id"].AsInt64);
            Assert.True(files[0]["linked"].AsBoolean);
            Assert.Equal("Level 2", files[0]["level"].AsString);
            Assert.False(files[0]["only_in_view"].HasValue);
            Assert.Equal(0, files[0]["elevation_mm"].AsDouble); // đặt đúng cao độ Level 2
            Assert.Equal("level Level 2", files[0]["elevation_from"].AsString);
            Assert.Equal(3, files[0]["layer_count"].AsDouble);
            Assert.Equal(new[] { "a-door", "A-TEXT", "A-WALL" }, files[0]["layers"].Items.Select(v => v.AsString));

            Assert.False(files[1]["linked"].AsBoolean);
            Assert.False(files[1]["level"].HasValue);
            Assert.Equal("Level 1", files[1]["only_in_view"].AsString);
            Assert.Equal(-500, files[1]["elevation_mm"].AsDouble);
            Assert.Equal("internal origin", files[1]["elevation_from"].AsString);

            // level: cao độ tính từ tầng được chọn.
            JsonValue fromLevel1 = Read("{\"level\":\"Level 1\"}");
            Assert.Equal(4000, fromLevel1["cad_files"][0]["elevation_mm"].AsDouble);
            Assert.Equal("level Level 1", fromLevel1["cad_files"][0]["elevation_from"].AsString);
            Assert.Contains("Level 9", Fail("{\"level\":\"Level 9\"}"));
            Assert.False(result["note"].HasValue);
        }

        [Fact]
        public void Read_AppliesThePlacement_MovedRotatedScaled_InProjectMm()
        {
            Nc6FakeCad cad = _h.Revit.Nc6AddCad("plan.dwg", levelId: 1, transform: Placed(1000, 2000, 0, angleDeg: 90));
            cad.Line("A-WALL", 0, 0, 1000, 0)
                .Arc("A-WALL", 1000, 0, 0, 1000, -1000, 0)
                .Circle("A-COLS", 500, 0, 200);
            Nc6FakeCad scaled = _h.Revit.Nc6AddCad("detail.dwg", transform: Placed(0, 0, 0, scale: 2));
            scaled.Circle("A-COLS", 100, 100, 50).Line("A-COLS", 0, 0, 10, 0);

            JsonValue result = Read("{\"cad\":\"plan.dwg\"}");
            Assert.Equal(cad.Id, result["id"].AsInt64);
            Assert.Equal("Level 1", result["level"].AsString);
            Assert.Equal(3, result["total"].AsDouble);
            Assert.Equal(3, result["returned"].AsDouble);
            Assert.Equal(0, result["offset"].AsDouble);
            Assert.Equal(new[] { "A-COLS", "A-WALL" }, result["layers"].Items.Select(l => l["name"].AsString));

            JsonValue wall = Layer(result, "A-WALL");
            Assert.Equal(new double[] { 1000, 2000, 1000, 3000 }, Nums(wall["lines"][0]));
            Assert.Equal(new double[] { 1000, 3000, 0, 2000, 1000, 1000 }, Nums(wall["arcs"][0]));
            Assert.False(wall["circles"].HasValue);
            Assert.Equal(new double[] { 1000, 2500, 200 }, Nums(Layer(result, "A-COLS")["circles"][0]));

            JsonValue counts = result["layer_counts"];
            Assert.Equal(new[] { "A-COLS:1", "A-WALL:2" }, counts.Items.Select(c => c["name"].AsString + ":" + c["segments"].AsDouble));

            JsonValue detail = Read("{\"cad\":\"detail\"}"); // bỏ đuôi file vẫn tìm được
            JsonValue cols = Layer(detail, "A-COLS");
            Assert.Equal(new double[] { 200, 200, 100 }, Nums(cols["circles"][0])); // bán kính nhân theo tỉ lệ đặt
            Assert.Equal(new double[] { 0, 0, 20, 0 }, Nums(cols["lines"][0]));
            Assert.Empty(_h.Revit.Nc6Exports);
            Assert.Equal(ToolLimits.MaxCadCurvesRead, _h.Revit.Nc6LastMaxCurves);
        }

        [Fact]
        public void Polylines_BecomeLines_TinySegmentsAreSkipped_ApproximatedAreCounted()
        {
            Nc6FakeCad cad = _h.Revit.Nc6AddCad("plan.dwg");
            cad.Polyline("A-WALL", false, 0, 0, 1000, 0, 1000, 0.01, 1000, 1000)
                .Polyline("A-SPLN", true, 0, 0, 100, 50, 200, 0)
                .Line("A-WALL", 5, 5, 5.02, 5);

            JsonValue result = Read("{\"cad\":\"plan.dwg\"}");
            JsonValue wall = Layer(result, "A-WALL");
            Assert.Equal(2, wall["lines"].Items.Count());
            Assert.Equal(new double[] { 0, 0, 1000, 0 }, Nums(wall["lines"][0]));
            Assert.Equal(new double[] { 1000, 0, 1000, 1000 }, Nums(wall["lines"][1]));
            Assert.Equal(2, Layer(result, "A-SPLN")["lines"].Items.Count());
            Assert.Equal(4, result["total"].AsDouble);
            Assert.Equal(2, result["approximated"].AsDouble);
            Assert.Contains("2 segments approximate", result["note"].AsString);
        }

        [Fact]
        public void Layers_FilterIsCaseInsensitive_UnknownLayerListsTheKnownOnes_EmptyLayerSaysSo()
        {
            Nc6FakeCad cad = _h.Revit.Nc6AddCad("plan.dwg");
            cad.Line("A-WALL", 0, 0, 1000, 0).Line("A-DOOR", 0, 0, 0, 900).Line("A-WALL", 0, 1000, 1000, 1000);
            cad.ExtraLayers.Add("A-TEXT");

            JsonValue walls = Read("{\"cad\":\"plan.dwg\",\"layers\":[\"a-wall\"]}");
            Assert.Equal(2, walls["total"].AsDouble);
            Assert.Equal(new[] { "A-WALL" }, walls["layers"].Items.Select(l => l["name"].AsString));
            Assert.Equal(3, walls["layer_counts"].Items.Sum(c => c["segments"].AsDouble ?? 0)); // số đoạn của cả file, để Claude chọn lớp

            string unknown = Fail("{\"cad\":\"plan.dwg\",\"layers\":[\"A-WALL\",\"S-COLS\"]}");
            Assert.Contains("S-COLS", unknown);
            Assert.Contains("A-DOOR", unknown);
            Assert.Contains("A-TEXT", unknown);

            JsonValue text = Read("{\"cad\":\"plan.dwg\",\"layers\":[\"A-TEXT\"]}");
            Assert.Equal(0, text["total"].AsDouble);
            Assert.Contains("These layers have no lines", text["note"].AsString);

            Assert.Contains("layers needs cad", Fail("{\"layers\":[\"A-WALL\"]}"));
            Assert.Contains("layers", Fail("{\"cad\":\"plan.dwg\",\"layers\":[]}"));
        }

        [Fact]
        public void Paging_LimitAndOffset_WithNotes()
        {
            Nc6FakeCad cad = _h.Revit.Nc6AddCad("plan.dwg");
            for (int i = 0; i < 12; i++)
            {
                cad.Line("A-WALL", 0, i * 100, 1000, i * 100);
            }

            JsonValue first = Read("{\"cad\":\"plan.dwg\",\"limit\":5}");
            Assert.Equal(12, first["total"].AsDouble);
            Assert.Equal(5, first["returned"].AsDouble);
            Assert.Contains("7 more segments", first["note"].AsString);
            Assert.Contains("offset=5", first["note"].AsString);
            Assert.True(first["layer_counts"].HasValue);

            JsonValue last = Read("{\"cad\":\"plan.dwg\",\"limit\":5,\"offset\":10}");
            Assert.Equal(2, last["returned"].AsDouble);
            Assert.Equal(new double[] { 0, 1000, 1000, 1000 }, Nums(Layer(last, "A-WALL")["lines"][0]));
            Assert.False(last["note"].HasValue);
            Assert.False(last["layer_counts"].HasValue);

            JsonValue past = Read("{\"cad\":\"plan.dwg\",\"offset\":20}");
            Assert.Equal(0, past["returned"].AsDouble);
            Assert.Contains("past the end", past["note"].AsString);

            Assert.Contains("limit", Fail("{\"cad\":\"plan.dwg\",\"limit\":" + (ToolLimits.MaxCadSegments + 1) + "}"));
            Assert.Contains("limit", Fail("{\"cad\":\"plan.dwg\",\"limit\":0}"));
            Assert.Contains("offset", Fail("{\"cad\":\"plan.dwg\",\"offset\":-1}"));
        }

        [Fact]
        public void ManySegments_StayUnderTheResultLimit_AndSayWhereToContinue()
        {
            Nc6FakeCad cad = _h.Revit.Nc6AddCad("big.dwg");
            for (int i = 0; i < 3000; i++)
            {
                cad.Line("LAYER-" + (i % 150).ToString("000") + "-" + new string('X', 40), 123456.7 + i, 765432.1 + i, 223456.7 + i, 865432.1 + i);
            }

            var reply = _h.Call(CadTools.ReadCadLines, "{\"cad\":\"big.dwg\"}");
            Assert.False(reply.IsError, reply.Text);
            string text = reply.Text;
            Assert.True(text.Length <= ToolLimits.MaxResultChars, "kết quả dài " + text.Length);
            JsonValue result = JsonParser.Parse(text);
            int returned = (int)result["returned"].AsDouble!.Value;
            Assert.InRange(returned, 1, ToolLimits.MaxCadSegments);
            Assert.Contains("offset=" + returned, result["note"].AsString);
            Assert.Equal(3000, result["total"].AsDouble);

            JsonValue list = Read("{}");
            Assert.Equal(150, list["cad_files"][0]["layer_count"].AsDouble);
        }

        [Fact]
        public void List_CapsLayerNamesInTotal_AndSaysSo()
        {
            for (int f = 0; f < 3; f++)
            {
                Nc6FakeCad cad = _h.Revit.Nc6AddCad("f" + f + ".dwg");
                for (int i = 0; i < ToolLimits.MaxCadLayersListed / 2 + 10; i++)
                {
                    cad.ExtraLayers.Add("L" + i);
                }
            }

            JsonValue list = Read("{}");
            Assert.Equal(ToolLimits.MaxCadLayersListed, list["cad_files"].Items.Sum(f => f["layers"].Items.Count()));
            Assert.Equal(ToolLimits.MaxCadLayersListed / 2 + 10, list["cad_files"][2]["layer_count"].AsDouble);
            Assert.Contains("layer names are listed", list["note"].AsString);
        }

        [Fact]
        public void SameFilePlacedTwice_NeedsCadId_UnknownFileListsTheFiles()
        {
            Nc6FakeCad a = _h.Revit.Nc6AddCad("plan.dwg", levelId: 1);
            a.Line("A-WALL", 0, 0, 1000, 0);
            Nc6FakeCad b = _h.Revit.Nc6AddCad("plan.dwg", levelId: 2, transform: Placed(0, 0, 4000));
            b.Line("A-WALL", 0, 0, 2000, 0);

            string twice = Fail("{\"cad\":\"PLAN.DWG\"}");
            Assert.Contains("more than once", twice);
            Assert.Contains("id " + a.Id, twice);
            Assert.Contains("id " + b.Id, twice);

            JsonValue second = Read("{\"cad_id\":" + b.Id + "}");
            Assert.Equal("Level 2", second["level"].AsString);
            Assert.Equal(new double[] { 0, 0, 2000, 0 }, Nums(Layer(second, "A-WALL")["lines"][0]));

            string missing = Fail("{\"cad\":\"site.dwg\"}");
            Assert.Contains("site.dwg", missing);
            Assert.Contains("plan.dwg", missing);
            Assert.Contains("cad_id", Fail("{\"cad_id\":987654}"));
            Assert.Contains("cad", Fail("{\"cad\":\"plan.dwg\",\"cad_id\":" + a.Id + "}"));
        }

        [Fact]
        public void HugeFile_ReadsAtMostTheCap_AndSaysItWasCut()
        {
            Nc6FakeCad cad = _h.Revit.Nc6AddCad("plan.dwg");
            cad.Line("A-WALL", 0, 0, 1000, 0);
            cad.ForceTruncated = true;

            JsonValue result = Read("{\"cad\":\"plan.dwg\"}");
            Assert.Equal(ToolLimits.MaxCadCurvesRead, _h.Revit.Nc6LastMaxCurves);
            Assert.Contains("more than " + ToolLimits.MaxCadCurvesRead + " curves", result["note"].AsString);
        }

        [Fact]
        public void EmptyFile_SaysItHasNothingReadable()
        {
            _h.Revit.Nc6AddCad("empty.dwg").ExtraLayers.Add("0");
            JsonValue result = Read("{\"cad\":\"empty.dwg\"}");
            Assert.Equal(0, result["total"].AsDouble);
            Assert.Contains("no lines, arcs or circles", result["note"].AsString);
        }

        [Fact]
        public void NoDocument_IsAnError_NotAnException()
        {
            _h.Revit.Problem = ToolErrors.NoDocument;
            Assert.Contains(ToolErrors.NoDocument, Fail("{}"));
        }
    }
}
