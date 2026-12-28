using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc4
{
    /// <summary>Đợt nâng cấp N4: <c>create_dimensions</c> trên Revit giả (trục, tường, chọn view, thử lách, rollback khi Revit đo khác).</summary>
    public sealed class Nc4DimensionTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly Nc4Model _m;

        public Nc4DimensionTests()
        {
            _m = Nc4Model.Build(_h.Revit);
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private static double[] Segments(JsonValue dimension) => dimension["segments_mm"].Items.Select(v => v.AsDouble!.Value).ToArray();

        [Fact]
        public void GridsOneToFive_AndAToE_TwoStringsInOneUndoStep_WithRevitValuesInMm()
        {
            JsonValue result = _h.Ok(AnnotationTools.CreateDimensions,
                "{\"view\":\"Level 1\",\"dimensions\":[{\"grids\":[\"1\",\"2\",\"3\",\"4\",\"5\"]},{\"grids\":[\"A\",\"B\",\"C\",\"D\",\"E\"]}]}");

            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal("Level 1", result["view"]["name"].AsString);
            Assert.Equal("floor_plan", result["view"]["kind"].AsString);
            Assert.Equal("Linear Dimension Style: Diagonal - 3mm Arial", result["dimension_type"].AsString);
            JsonValue numbers = result["dimensions"][0];
            JsonValue letters = result["dimensions"][1];
            Assert.Equal(new[] { 6000.0, 6000, 6000, 6000 }, Segments(numbers));
            Assert.Equal(24000, numbers["total_mm"].AsDouble);
            Assert.Equal(new[] { "6000", "6000", "6000", "6000" }, numbers["revit_text"].Items.Select(v => v.AsString));
            Assert.Equal(new[] { 4500.0, 4500, 4500, 4500 }, Segments(letters));
            Assert.Equal(18000, letters["total_mm"].AsDouble);

            // Đường kích thước nằm cách đầu cuối của trục 800 mm vào trong (trục 1–5 dài tới y = 20 000), chạy suốt từ trục 1 tới trục 5.
            Assert.Equal(19200, numbers["line"]["start"]["y_mm"].AsDouble);
            Assert.Equal(19200, numbers["line"]["end"]["y_mm"].AsDouble);
            Assert.Equal(new[] { 0.0, 24000 }, new[] { numbers["line"]["start"]["x_mm"].AsDouble!.Value, numbers["line"]["end"]["x_mm"].AsDouble!.Value }.OrderBy(v => v));
            Assert.Equal(25200, letters["line"]["start"]["x_mm"].AsDouble);

            Assert.Equal(new[] { "AIchatREVIT: create_dimensions" }, _h.Revit.Committed);
            Assert.Equal(2, _h.Revit.Nc4Dimensions().Count);
            Assert.All(_h.Revit.Nc4Dimensions(), d => Assert.Equal(_m.Plan1.Id, d.Extra["nc4.view"]));
            Assert.Contains("Ctrl+Z", result["undo"].AsString);

            // Một lần hoàn tác bỏ cả hai đường kích thước.
            _h.Revit.Undo();
            Assert.Empty(_h.Revit.Nc4Dimensions());
        }

        [Fact]
        public void SideStart_Offset_AndThrough_PlaceTheLine()
        {
            JsonValue start = _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"3\"],\"side\":\"start\",\"offset_mm\":1500}]}");
            Assert.Equal(-500, start["dimensions"][0]["line"]["start"]["y_mm"].AsDouble);
            Assert.Equal(new[] { 12000.0 }, Segments(start["dimensions"][0]));

            JsonValue through = _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"B\",\"A\"],\"through\":{\"x_mm\":7000,\"y_mm\":123}}]}");
            Assert.Equal(7000, through["dimensions"][0]["line"]["start"]["x_mm"].AsDouble);
            Assert.Equal(new[] { "A", "B" }, through["dimensions"][0]["grids"].Items.Select(v => v.AsString));
        }

        [Fact]
        public void ActiveViewIsUsed_WhenNoViewIsGiven_AndTheNamedViewPrefersTheFloorPlanOverTheCeilingPlan()
        {
            JsonValue active = _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}");
            Assert.Equal(_m.Plan1.Id, active["view"]["id"].AsInt64);

            // "Level 1" là tên của cả mặt bằng sàn và mặt bằng trần: lấy mặt bằng sàn.
            JsonValue named = _h.Ok(AnnotationTools.CreateDimensions, "{\"view\":\"level 1\",\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}");
            Assert.Equal(_m.Plan1.Id, named["view"]["id"].AsInt64);

            FakeElement ceiling = _h.Revit.Nc3Views().First(v => v.Name == "Level 1" && FakeRevit.Nc3KindOf(v) == Nc3ViewKind.CeilingPlan);
            JsonValue byId = _h.Ok(AnnotationTools.CreateDimensions, "{\"view_id\":" + ceiling.Id + ",\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}");
            Assert.Equal("ceiling_plan", byId["view"]["kind"].AsString);
        }

        [Fact]
        public void WallCenters_AndWallFaces_MeasureTheGeometry()
        {
            JsonValue centers = _h.Ok(AnnotationTools.CreateDimensions,
                "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Wall3.Id + "," + _m.Wall5.Id + "]}]}");
            JsonValue c = centers["dimensions"][0];
            Assert.Equal(new[] { 12000.0, 12000 }, Segments(c));
            Assert.Equal("centers", c["measure"].AsString);
            // Mặc định đường kích thước đi qua giữa đoạn chung của các tường (y = 9 000).
            Assert.Equal(9000, c["line"]["start"]["y_mm"].AsDouble);

            JsonValue faces = _h.Ok(AnnotationTools.CreateDimensions,
                "{\"dimensions\":[{\"wall_ids\":[" + _m.WallA.Id + "," + _m.WallE.Id + "],\"measure\":\"faces\"}]}");
            JsonValue f = faces["dimensions"][0];
            Assert.Equal(new[] { 200.0, 17800, 200 }, Segments(f));
            Assert.Equal(18200, f["total_mm"].AsDouble);
            Assert.Equal(new[] { _m.WallA.Id, _m.WallE.Id }, f["wall_ids"].Items.Select(v => v.AsInt64!.Value).OrderBy(v => v));
        }

        [Fact]
        public void GridsThatAreNotParallel_AreRefused_NothingChanged()
        {
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"A\"]}]}");
            Assert.Contains("not parallel", error);
            Assert.Contains("° apart", error);
            Assert.Contains("Nothing was changed", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);

            // Lệch nhỏ hơn dung sai thì vẫn coi là song song; lệch hơn thì không.
            _h.Revit.Nc4AddGrid("1'", new XY(30000, -2000), new XY(30000 + (22000 * Math.Tan(0.05 * Math.PI / 180)), 20000));
            _h.Revit.Nc4AddGrid("1''", new XY(36000, -2000), new XY(36000 + (22000 * Math.Tan(1 * Math.PI / 180)), 20000));
            _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"1'\"]}]}");
            Assert.Contains("not parallel", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"1''\"]}]}"));
        }

        [Fact]
        public void WallsThatAreNotParallel_OrCurved_OrOnAnotherLevel_OrHidden_AreRefused()
        {
            Assert.Contains("not parallel", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.WallA.Id + "," + _m.Wall1.Id + "]}]}"));

            _m.Wall3.Extra["nc4.curved"] = true;
            Assert.Contains("curved", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Wall3.Id + "]}]}"));
            _m.Wall3.Extra.Remove("nc4.curved");

            _m.Wall3.Extra["nc4.hidden"] = true;
            Assert.Contains("not visible in view", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Wall3.Id + "]}]}"));
            _m.Wall3.Extra.Remove("nc4.hidden");

            string level2 = _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"Level 2\",\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Wall3.Id + "]}]}");
            Assert.Contains("not visible in view \"Level 2\"", level2);
            Assert.Contains("plan view of the wall's level", level2);

            Assert.Contains("not a wall", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Doors[0].Id + "]}]}"));
            Assert.Contains("not a wall", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + ",987654]}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CurtainWall_AndWallWithoutUsableFaces_AreRefusedWithAClearReason_NeverDrawnWrong()
        {
            FakeElement curtain = _h.Revit.AddWall(new XY(6000, 0), new XY(6000, 18000));
            curtain.Name = "Curtain Wall: Generic - 200mm";
            string error = _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + curtain.Id + "]}]}");
            Assert.Contains("curtain wall", error);
            Assert.Contains("by hand", error);

            _m.Wall3.Extra["nc4.noFaces"] = true;
            Assert.Contains("two flat side faces", _h.Fail(AnnotationTools.CreateDimensions,
                "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Wall3.Id + "],\"measure\":\"faces\"}]}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.Nc4Dimensions());
        }

        [Fact]
        public void RevitMeasuringSomethingElse_RollsBackTheWholeCommand_ModelUnchanged()
        {
            // Dãy thứ nhất đúng, dãy thứ hai Revit lấy nhầm tham chiếu (đo lệch 10 mm): không để lại kích thước nào.
            _m.Wall3.Extra["nc4.measureOff"] = true;
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(AnnotationTools.CreateDimensions,
                "{\"dimensions\":[{\"grids\":[\"1\",\"2\"]},{\"wall_ids\":[" + _m.Wall1.Id + "," + _m.Wall3.Id + "]}]}");
            Assert.Contains("dimensions[1]", error);
            Assert.Contains("Revit measured 12010 mm but the geometry gives 12000 mm", error);
            Assert.Contains("rolled back", error);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(new[] { "AIchatREVIT: create_dimensions" }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Nc4Dimensions());
        }

        [Fact]
        public void CoincidentReferences_AreRefused_InsteadOfAZeroSegment()
        {
            FakeElement twin = _h.Revit.AddWall(new XY(0, 20000), new XY(0, 25000));
            Assert.Contains("same line", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.Wall1.Id + "," + twin.Id + "]}]}"));
            _h.Revit.Nc4AddGrid("1b", new XY(0, 30000), new XY(0, 40000));
            Assert.Contains("same line", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"1b\"]}]}"));
        }

        [Fact]
        public void UnknownGrid_ListsTheGrids_AndPointsToListElements()
        {
            string error = _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"9\"]}]}");
            Assert.Contains("No grid named \"9\"", error);
            Assert.Contains("\"5\"", error);
            Assert.Contains("list_elements with category=grid", error);
        }

        [Fact]
        public void NonPlanViews_AreRefused_WithAHint()
        {
            FakeElement threeD = _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "{3D}");
            FakeElement section = _h.Revit.Nc3AddView(Nc3ViewKind.Section, "Section 1");
            string grids = ",\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}";
            string error3D = _h.Fail(AnnotationTools.CreateDimensions, "{\"view_id\":" + threeD.Id + grids);
            Assert.Contains("is a 3d view, not a plan", error3D);
            Assert.Contains("list_views kind=floor_plan", error3D);
            Assert.Contains("by hand", _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"Section 1\"" + grids));
            Assert.Contains("not a plan", _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"North\"" + grids));
            Assert.Contains("No view named", _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"Nowhere\"" + grids));
            Assert.Contains("no view has id", _h.Fail(AnnotationTools.CreateDimensions, "{\"view_id\":1" + grids));
            Assert.Contains("view_id", _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"Level 1\",\"view_id\":" + _m.Plan1.Id + grids));

            // Không có view đang mở và không nêu view: lỗi rõ.
            _m.Plan1.Extra.Remove("nc3.active");
            Assert.Contains("No view is open", _h.Fail(AnnotationTools.CreateDimensions, "{" + grids.Substring(1)));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void TwoViewsWithTheSameNameAndNoFloorPlan_AskForViewId()
        {
            _h.Revit.Nc3AddView(Nc3ViewKind.StructuralPlan, "Twin", 1);
            _h.Revit.Nc3AddView(Nc3ViewKind.AreaPlan, "Twin", 1);
            string error = _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"Twin\",\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}");
            Assert.Contains("several views are named \"Twin\"", error);
            Assert.Contains("view_id", error);
        }

        [Fact]
        public void MalformedItems_AreRefusedBeforeRevitIsTouched()
        {
            string Fail(string item) => _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[" + item + "]}");
            Assert.Contains("exactly one of \"grids\" or \"wall_ids\"", Fail("{\"grids\":[\"1\",\"2\"],\"wall_ids\":[1,2]}"));
            Assert.Contains("exactly one of \"grids\" or \"wall_ids\"", Fail("{\"measure\":\"faces\"}"));
            Assert.Contains("measure does not apply", Fail("{\"grids\":[\"1\",\"2\"],\"measure\":\"faces\"}"));
            Assert.Contains("side does not apply", Fail("{\"wall_ids\":[1,2],\"side\":\"start\"}"));
            Assert.Contains("offset_mm does not apply", Fail("{\"wall_ids\":[1,2],\"offset_mm\":10}"));
            Assert.Contains("twice", Fail("{\"grids\":[\"1\",\"1\"]}"));
            Assert.Contains("twice", Fail("{\"wall_ids\":[5,5]}"));
            Assert.Contains("Invalid arguments", Fail("{\"grids\":[\"1\"]}"));
            Assert.Contains("Invalid arguments", Fail("{\"grids\":[\"1\",\"2\"],\"offset_mm\":1e9}"));
            Assert.Contains("Invalid arguments", Fail("{\"grids\":[\"1\",\"2\"],\"measure\":\"edges\"}"));
            string tooMany = "{\"dimensions\":[" + string.Join(",", Enumerable.Repeat("{\"grids\":[\"1\",\"2\"]}", ToolLimits.MaxDimensions + 1)) + "]}";
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.CreateDimensions, tooMany));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void DimensionType_ByName_OrUnknown()
        {
            JsonValue named = _h.Ok(AnnotationTools.CreateDimensions, "{\"dimension_type\":\"Diagonal - 3mm Arial\",\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}");
            Assert.Equal("Linear Dimension Style: Diagonal - 3mm Arial", named["dimension_type"].AsString);
            Assert.Contains("list_types with kind=dimension", _h.Fail(AnnotationTools.CreateDimensions,
                "{\"dimension_type\":\"Nope\",\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}"));
        }

        [Fact]
        public void ManyDimensions_GoThroughTheGate_AndCountTowardsTheTurn()
        {
            _h.NewTurn();
            string thirty = "{\"dimensions\":[" + string.Join(",", Enumerable.Repeat("{\"grids\":[\"1\",\"2\"]}", 30)) + "]}";
            _h.Ok(AnnotationTools.CreateDimensions, thirty);
            Assert.Empty(_h.Confirmation.Asked);
            _h.Confirmation.Answer = false;
            Assert.Contains("declined", _h.Fail(AnnotationTools.CreateDimensions, thirty));
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(AnnotationTools.CreateDimensions, _h.Confirmation.Asked[0].ToolName);
            Assert.Equal(30, _h.Revit.Nc4Dimensions().Count);
        }

        [Fact]
        public void ReadOnlyDocument_IsRefused_BeforeAnyWrite()
        {
            _h.Revit.Problem = ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            Assert.Equal(ToolErrors.ReadOnlyDocument, _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.Nc4Dimensions());
        }
    }
}
