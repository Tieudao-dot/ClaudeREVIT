using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA5
{
    /// <summary>Vẽ shop A5, bước test độc lập: nhà không vuông góc, callout, mẫu view khi tạo, ghi chú nhiều dòng, luật lớp Revit.</summary>
    public sealed class ShopViewCheckTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly FakeElement _plan;

        public ShopViewCheckTests()
        {
            _plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB 1", _h.Revit.Levels[0].Id);
        }

        public void Dispose() => _h.Dispose();

        private string Unchanged(string tool, string args)
        {
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(tool, args);
            Assert.Equal(before, _h.Revit.Fingerprint());
            return error;
        }

        private void Square()
        {
            _h.Revit.AddWall(new XY(0, 0), new XY(8000, 0));
            _h.Revit.AddWall(new XY(0, 0), new XY(0, 6000));
            _h.Revit.AddWall(new XY(8000, 0), new XY(8000, 6000));
        }

        [Fact]
        public void SlantedWallsRotatedColumnsAndSlantedGrids_AreReported_NotSilentlyLeftOut()
        {
            Square();
            FakeElement slanted = _h.Revit.AddWall(new XY(0, 6000), new XY(8000, 7000));
            FakeElement column = _h.Revit.AddElement("Columns", "C", _h.Revit.Levels[0].Id, new XY(_h.Revit.Mm(4000), 0));
            column.Extra["vsa5.facing"] = new XY(Math.Sqrt(0.5), Math.Sqrt(0.5));
            _h.Revit.Nc4AddGrid("X", new XY(0, 9000), new XY(8000, 11000));
            JsonValue done = _h.Ok("auto_dimension_plan", "{\"view_id\":" + _plan.Id + "}");
            string note = done["note"].AsString!;
            Assert.Contains("1 walls not along X or Y", note);
            Assert.Contains(slanted.Id.ToString(), note);
            Assert.Contains("1 rotated columns", note);
            Assert.Contains("1 grids", note);
            Assert.All(_h.Revit.Nc4Dimensions(), d => Assert.DoesNotContain("ColumnCenter", (string)d.Extra["vsa5.kinds"]!));
        }

        [Fact]
        public void OnlySlantedWalls_SaysWhy()
        {
            _h.Revit.AddWall(new XY(0, 0), new XY(5000, 2000));
            _h.Revit.AddWall(new XY(0, 3000), new XY(5000, 5000));
            string error = Unchanged("auto_dimension_plan", "{\"view_id\":" + _plan.Id + "}");
            Assert.Contains("Nothing to dimension", error);
            Assert.Contains("2 walls not along X or Y", error);
        }

        [Fact]
        public void AGridHiddenInTheView_IsNotDimensioned()
        {
            Square();
            _h.Revit.Nc4AddGrid("A", new XY(1000, -1000), new XY(1000, 7000));
            _h.Revit.Nc4AddGrid("B", new XY(5000, -1000), new XY(5000, 7000)).Extra["nc4.hidden"] = true;
            _h.Ok("auto_dimension_plan", "{\"view_id\":" + _plan.Id + ",\"sides\":[\"bottom\"]}");
            Assert.DoesNotContain(_h.Revit.Nc4Dimensions(), d => ((string)d.Extra["vsa5.kinds"]!).Contains("Grid"));
        }

        [Fact]
        public void MultiLineNotes_UseRevitLineBreaks()
        {
            _h.Ok("create_text_notes", "{\"view_id\":" + _plan.Id + ",\"notes\":[{\"text\":\"a\\r\\nb\\nc\",\"at\":[0,0]}]}");
            Assert.Equal("a\rb\rc", _h.Revit.VsA5Items(FakeRevit.VsA5TextCategory).Single().Extra["vsa5.text"]);
        }

        [Theory]
        [InlineData(Nc3ViewKind.CeilingPlan)]
        [InlineData(Nc3ViewKind.AreaPlan)]
        public void Callout_OnACeilingOrAreaPlan_IsRefusedWithAHint(Nc3ViewKind kind)
        {
            _h.Revit.Nc3AddView(kind, "Cha", _h.Revit.Levels[0].Id);
            string error = Unchanged("create_views", "{\"views\":[{\"kind\":\"callout\",\"view\":\"Cha\",\"start\":[0,0],\"end\":[1000,1000]}]}");
            Assert.Contains("floor_plan", error);
        }

        [Fact]
        public void CreateViews_TemplateOfAnotherKind_IsRefusedBeforeAnything()
        {
            _h.Revit.VsA5AddTemplate("Mẫu cắt", Nc3ViewKind.Section);
            string error = Unchanged("create_views", "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"template\":\"Mẫu cắt\"}]}");
            Assert.Contains("cannot be applied", error);
            Assert.Empty(_h.Confirmation.Asked);
            _h.Revit.VsA5AddTemplate("Mẫu bằng", Nc3ViewKind.FloorPlan);
            _h.Ok("create_views", "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 2\",\"template\":\"Mẫu bằng\"}]}");
        }

        [Fact]
        public void SheetNames_MayRepeat_ViewNamesMayNot()
        {
            FakeElement a = _h.Revit.Nc3AddSheet("A1", "Mặt bằng");
            _h.Revit.Nc3AddSheet("A2", "Mặt cắt");
            _h.Ok("set_view_settings", "{\"view_id\":" + a.Id + ",\"name\":\"Mặt cắt\"}");
            _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB 2", _h.Revit.Levels[1].Id);
            Assert.Contains("already named", Unchanged("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"name\":\"MB 2\"}"));
        }

        [Fact]
        public void TooCrowdedTags_AreSaidToStillOverlap()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(8000, 0));
            var ids = Enumerable.Range(0, 40).Select(_ => _h.Revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", wall.LevelId,
                new XY(_h.Revit.Mm(3000), 0), hostId: wall.Id).Id).ToList();
            _h.Confirmation.Answer = true;
            JsonValue done = _h.Ok("tag_elements", "{\"view_id\":" + _plan.Id + ",\"element_ids\":[" + string.Join(",", ids) + "],\"avoid_overlap\":true}");
            Assert.Contains("still overlap", done["note"].AsString);
        }

        [Fact]
        public void RandomWallsAtAnyAngle_NeverFailInAnUnexplainedWay()
        {
            var random = new Random(5);
            for (int round = 0; round < 40; round++)
            {
                using var harness = new ToolHarness();
                FakeElement view = harness.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB r", harness.Revit.Levels[0].Id);
                int count = 1 + random.Next(6);
                for (int i = 0; i < count; i++)
                {
                    var from = new XY(random.Next(10) * 1000, random.Next(10) * 1000);
                    XY to = random.Next(3) == 0 ? new XY(from.X + 1000 + random.Next(3000), from.Y + 700)
                        : random.Next(2) == 0 ? new XY(from.X + 1000 + random.Next(3000), from.Y) : new XY(from.X, from.Y + 1000 + random.Next(3000));
                    harness.Revit.AddWall(from, to);
                }

                var result = harness.Call("auto_dimension_plan", "{\"view_id\":" + view.Id + "}");
                Assert.True(!result.IsError || result.Text.Contains("Nothing to dimension"), "vòng " + round + ": " + result.Text);
            }
        }

        /// <summary>
        /// Luật của Revit API mà Revit giả không kiểm được: tham chiếu trong bản sao <c>GetInstanceGeometry</c> không dùng được cho
        /// kích thước / cao độ; <c>GetReferences</c> và <c>TextPosition</c> có thể trả null.
        /// </summary>
        [Fact]
        public void RevitLayer_KeepsTheApiRulesTheFakeCannotCheck()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "AIchatREVIT.sln")))
            {
                folder = folder.Parent;
            }

            string code = Regex.Replace(File.ReadAllText(Path.Combine(folder!.FullName, "src", "AIchatREVIT.Tools", "RevitWriter.VsA5.cs")), @"//.*", string.Empty);
            Assert.DoesNotContain("GetInstanceGeometry", code);
            Assert.Contains("GetSymbolGeometry", code);
            Assert.Matches(@"GetReferences\(kind\)\?\.", code);
            Assert.Matches(@"if \(text != null\)", code);
            Assert.Contains("IsViewFamilyTypeValidForCallout", code);
        }
    }
}
