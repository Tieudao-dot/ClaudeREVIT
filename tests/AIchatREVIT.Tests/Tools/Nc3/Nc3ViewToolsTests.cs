using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc3
{
    /// <summary>Đợt nâng cấp N3: <c>list_views</c> và <c>create_views</c> trên Revit giả.</summary>
    public sealed class Nc3ViewToolsTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public Nc3ViewToolsTests()
        {
            _h.Revit.Nc3SeedTemplateViews();
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ---------------- list_views ----------------

        [Fact]
        public void ListViews_GivesIdNameKindLevelScaleAndActive_SortedByKindThenName_WithoutTouchingTheModel()
        {
            string before = _h.Revit.Fingerprint();
            JsonValue result = _h.Ok(ViewTools.ListViews, "{}");
            Assert.Equal("all", result["kind"].AsString);
            Assert.Equal(8, result["total"].AsInt64);
            Assert.Equal(8, result["returned"].AsInt64);
            List<JsonValue> views = result["views"].Items.ToList();
            Assert.Equal(new[] { "floor_plan", "floor_plan", "ceiling_plan", "ceiling_plan", "elevation", "elevation", "elevation", "elevation" },
                views.Select(v => v["kind"].AsString));
            Assert.Equal(new[] { "Level 1", "Level 2", "Level 1", "Level 2", "East", "North", "South", "West" }, views.Select(v => v["name"].AsString));

            JsonValue plan = views[0];
            Assert.Equal(_h.Revit.Nc3Views().First().Id, plan["id"].AsInt64);
            Assert.Equal("Level 1", plan["level"].AsString);
            Assert.Equal(100, plan["scale"].AsInt64);
            Assert.Equal(true, plan["active"].AsBoolean);
            Assert.False(views[1]["active"].HasValue);
            Assert.False(views[4]["level"].HasValue);
            Assert.False(result["note"].HasValue);

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ListViews_FiltersByKindAndName_AndPagesWithOffset()
        {
            JsonValue elevations = _h.Ok(ViewTools.ListViews, "{\"kind\":\"elevation\",\"limit\":3}");
            Assert.Equal(4, elevations["total"].AsInt64);
            Assert.Equal(3, elevations["returned"].AsInt64);
            Assert.Contains("1 more views", elevations["note"].AsString);
            Assert.Contains("offset=3", elevations["note"].AsString);

            JsonValue next = _h.Ok(ViewTools.ListViews, "{\"kind\":\"elevation\",\"limit\":3,\"offset\":3}");
            Assert.Equal("West", next["views"][0]["name"].AsString);
            Assert.False(next["note"].HasValue);

            JsonValue named = _h.Ok(ViewTools.ListViews, "{\"name_contains\":\"level 2\"}");
            Assert.Equal(new[] { "floor_plan", "ceiling_plan" }, named["views"].Items.Select(v => v["kind"].AsString));

            JsonValue none = _h.Ok(ViewTools.ListViews, "{\"kind\":\"legend\"}");
            Assert.Equal(0, none["total"].AsInt64);
            Assert.Equal("No views match these filters.", none["note"].AsString);
        }

        [Fact]
        public void ListViews_Sheets_ShowNumberAndPlacedViews_AndViewsShowTheirSheet()
        {
            FakeElement plan = _h.Revit.Nc3Views().First();
            FakeElement sheet = _h.Revit.Nc3AddSheet("A101", "Level 1 Plan");
            _h.Revit.Nc3PlaceOnSheet(plan, sheet);
            _h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);

            JsonValue sheets = _h.Ok(ViewTools.ListViews, "{\"kind\":\"sheet\"}");
            JsonValue only = sheets["views"].Items.Single();
            Assert.Equal("A101", only["number"].AsString);
            Assert.Equal(1, only["views_on_sheet"].AsInt64);
            Assert.False(only["scale"].HasValue);

            JsonValue byNumber = _h.Ok(ViewTools.ListViews, "{\"name_contains\":\"a10\"}");
            Assert.Equal(sheet.Id, byNumber["views"].Items.Single()["id"].AsInt64);

            JsonValue plans = _h.Ok(ViewTools.ListViews, "{\"kind\":\"floor_plan\"}");
            JsonValue onSheet = plans["views"][0]["on_sheets"].Items.Single();
            Assert.Equal(sheet.Id, onSheet["id"].AsInt64);
            Assert.Equal("A101", onSheet["number"].AsString);
            Assert.Equal("Level 1 Plan", onSheet["name"].AsString);
            Assert.False(plans["views"][1]["on_sheets"].HasValue);

            JsonValue schedules = _h.Ok(ViewTools.ListViews, "{\"kind\":\"schedule\"}");
            Assert.Equal("Door Schedule", schedules["views"][0]["name"].AsString);
            Assert.False(schedules["views"][0]["scale"].HasValue);
        }

        [Fact]
        public void ListViews_LimitDefaultAndMaximum_ComeFromToolLimits_AndTheResultStaysUnderTheCap()
        {
            for (int i = 0; i < ToolLimits.MaxListViews + 30; i++)
            {
                _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Drafting view with a fairly long name to fill the result " + i.ToString("D3"));
            }

            JsonValue first = _h.Ok(ViewTools.ListViews, "{\"kind\":\"drafting\"}");
            Assert.Equal(ToolLimits.DefaultListViews, first["returned"].AsInt64);
            Assert.Equal(ToolLimits.MaxListViews + 30, first["total"].AsInt64);

            string tooMany = _h.Fail(ViewTools.ListViews, "{\"limit\":" + (ToolLimits.MaxListViews + 1) + "}");
            Assert.Contains("limit", tooMany);

            McpToolResultLength(ViewTools.ListViews, "{\"kind\":\"drafting\",\"limit\":" + ToolLimits.MaxListViews + "}");
        }

        [Fact]
        public void ListViews_UnknownKind_IsRejectedBySchema_WithTheList()
        {
            string error = _h.Fail(ViewTools.ListViews, "{\"kind\":\"plan\"}");
            Assert.Contains("floor_plan", error);
        }

        // ---------------- create_views: floor plans ----------------

        [Fact]
        public void CreateViews_FloorPlansForEveryLevelWithout_OneUndoStep_NamesAndNote()
        {
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}],\"create_plan_views\":false}");
            _h.Revit.Committed.Clear();
            int undo = _h.Revit.UndoSteps;

            JsonValue result = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 3\"},"
                + "{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"Level 1 - Furniture\"}]}");
            Assert.Equal(new[] { "AIchatREVIT: create_views" }, _h.Revit.Committed);
            Assert.Equal(undo + 1, _h.Revit.UndoSteps);
            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);

            JsonValue level3 = result["views"][0];
            Assert.Equal("Level 3", level3["name"].AsString);
            Assert.Equal("floor_plan", level3["kind"].AsString);
            Assert.Equal("Floor Plan: Floor Plan", level3["view_type"].AsString);
            Assert.Equal("Level 3", level3["level"].AsString);
            Assert.Equal(100, level3["scale"].AsInt64);
            Assert.False(level3["note"].HasValue);

            JsonValue second = result["views"][1];
            Assert.Equal("Level 1 - Furniture", second["name"].AsString);
            Assert.Contains("Level 1 already had floor plan(s): \"Level 1\"", second["note"].AsString);
            Assert.Contains("not opened", result["note"].AsString);

            JsonValue listed = _h.Ok(ViewTools.ListViews, "{\"kind\":\"floor_plan\"}");
            Assert.Equal(4, listed["total"].AsInt64);
        }

        [Fact]
        public void CreateViews_UndoRemovesAllViewsOfTheCall()
        {
            string before = _h.Revit.Fingerprint();
            _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 2\",\"name\":\"L2 copy\"},{\"kind\":\"3d\"}]}");
            Assert.NotEqual(before, _h.Revit.Fingerprint());
            Assert.Equal("AIchatREVIT: create_views", _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CreateViews_NameAlreadyUsedBySameKind_IsRefused_ButAnotherKindMayShareIt()
        {
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"level 2\"}]}");
            Assert.Contains("floor plan named \"level 2\" already exists", error);
            Assert.Contains("list_views kind=floor_plan", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);

            // Mặt cắt được trùng tên với mặt bằng (Revit cho phép, như mặt bằng sàn và mặt bằng trần cùng tên "Level 1").
            _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"name\":\"Level 1\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}");
        }

        [Fact]
        public void CreateViews_SameNameTwiceInOneCall_OrBadCharacters_AreRefusedBeforeRevit()
        {
            int reads = _h.Revit.Reads;
            Assert.Contains("used twice", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"3d\",\"name\":\"Iso\"},{\"kind\":\"3d\",\"name\":\"iso\"}]}"));
            Assert.Contains("name", _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"name\":\"Plan {A}\"}]}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.True(_h.Revit.Reads - reads <= 2, "lỗi tham số phải bị chặn trước khi đọc mô hình");
        }

        [Fact]
        public void CreateViews_FloorPlanWithoutLevel_OrUnknownLevel_SaysWhatToDo()
        {
            Assert.Contains("level: is required for a floor_plan", _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\"}]}"));
            string unknown = _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 9\"}]}");
            Assert.Contains("Level 9", unknown);
            Assert.Contains("Level 1", unknown); // liệt kê tầng có sẵn
        }

        [Fact]
        public void CreateViews_KeysOfAnotherKind_AreRefused()
        {
            Assert.Contains("views[0].start: is not used for kind \"floor_plan\"", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"start\":{\"x_mm\":0,\"y_mm\":0}}]}"));
            Assert.Contains("views[0].level: is not used for kind \"section\"", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"level\":\"Level 1\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}}]}"));
            Assert.Contains("is not used for kind \"3d\"", _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"depth_mm\":100}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CreateViews_UnknownViewType_ListsTheTypes()
        {
            string error = _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"view_type\":\"Structural Plan\"}]}");
            Assert.Contains("Floor Plan: Floor Plan", error);
            Assert.Contains("list_types kind=floor_plan_view", error);
        }

        // ---------------- create_views: sections ----------------

        [Fact]
        public void CreateViews_Section_DefaultSpansAllLevelsWithMargin_AndReportsRealSizesInMm()
        {
            JsonValue result = _h.Ok(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"name\":\"Section 2\",\"start\":{\"x_mm\":6000,\"y_mm\":-2000},\"end\":{\"x_mm\":6000,\"y_mm\":10000}}]}");
            JsonValue section = result["views"][0];
            Assert.Equal("Section 2", section["name"].AsString);
            Assert.Equal("Section: Building Section", section["view_type"].AsString);
            Assert.Equal(6000, section["start"]["x_mm"].AsDouble);
            Assert.Equal(10000, section["end"]["y_mm"].AsDouble);
            Assert.Equal(-1, section["looking_toward"]["x"].AsDouble); // đi theo +Y, nhìn sang trái = -X
            Assert.Equal(0, section["looking_toward"]["y"].AsDouble);
            Assert.Equal(-ToolDefaults.SectionMarginMm, section["bottom_elevation_mm"].AsDouble);
            Assert.Equal(4000 + ToolDefaults.SectionMarginMm, section["top_elevation_mm"].AsDouble);
            Assert.Equal(12000, section["width_mm"].AsDouble);
            Assert.Equal(4000 + (2 * ToolDefaults.SectionMarginMm), section["height_mm"].AsDouble);
            Assert.Equal(ToolDefaults.SectionDepthMm, section["depth_mm"].AsDouble);

            FakeElement view = _h.Revit.Nc3Views().Single(v => v.Id == section["id"].AsInt64);
            Assert.Equal(_h.Revit.Mm(6000), view.Start.X); // đổi mm qua bộ đổi đơn vị
            Assert.Equal(_h.Revit.Mm(ToolDefaults.SectionDepthMm), (double)view.Extra["nc3.depth"]!);
        }

        [Fact]
        public void CreateViews_Section_BetweenLevelsOrWithHeight_AndCustomDepth()
        {
            JsonValue between = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":8000,\"y_mm\":0},"
                + "\"bottom_level\":\"Level 1\",\"top_level\":\"Level 2\",\"depth_mm\":2500}]}");
            Assert.Equal(0, between["views"][0]["bottom_elevation_mm"].AsDouble);
            Assert.Equal(4000, between["views"][0]["top_elevation_mm"].AsDouble);
            Assert.Equal(2500, between["views"][0]["depth_mm"].AsDouble);
            Assert.Equal("Section 1", between["views"][0]["name"].AsString);

            JsonValue height = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":8000,\"y_mm\":0},"
                + "\"bottom_level\":\"Level 2\",\"height_mm\":3000}]}");
            Assert.Equal(4000, height["views"][0]["bottom_elevation_mm"].AsDouble);
            Assert.Equal(7000, height["views"][0]["top_elevation_mm"].AsDouble);
            Assert.Equal("Section 2", height["views"][0]["name"].AsString);
        }

        [Fact]
        public void CreateViews_Section_BadGeometry_IsRefusedWithAHint()
        {
            Assert.Contains("needs start and end", _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0}}]}"));
            Assert.Contains("start and end must be different points", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}"));
            Assert.Contains("top_level", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0},\"top_level\":\"Level 2\",\"height_mm\":3000}]}"));
            string upsideDown = _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0},\"bottom_level\":\"Level 2\",\"top_level\":\"Level 1\"}]}");
            Assert.Contains("must be above its bottom", upsideDown);
            Assert.Contains("depth_mm", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0},\"depth_mm\":0}]}"));
            Assert.Contains("depth_mm", _h.Fail(ViewTools.CreateViews,
                "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0},\"depth_mm\":" + (ToolLimits.MaxSectionDepthMm + 1) + "}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        // ---------------- create_views: 3D ----------------

        [Fact]
        public void CreateViews_3D_OfOneStorey_CropsToTheLevelAboveAroundTheModel()
        {
            _h.Revit.AddWall(new XY(0, 0), new XY(10000, 0));
            _h.Revit.AddWall(new XY(0, 0), new XY(0, 6000));
            JsonValue result = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"level\":\"Level 1\",\"name\":\"3D - Level 1\"},{\"kind\":\"3d\"}]}");
            JsonValue storey = result["views"][0];
            Assert.Equal("3D - Level 1", storey["name"].AsString);
            Assert.Equal(true, storey["section_box"].AsBoolean);
            Assert.Equal("Level 1", storey["section_box_level"].AsString);
            Assert.Equal("3D View: 3D View", storey["view_type"].AsString);
            FakeElement view = _h.Revit.Nc3Views().Single(v => v.Id == storey["id"].AsInt64);
            double margin = _h.Revit.Mm(ToolDefaults.SectionMarginMm);
            Assert.Equal(new XY(_h.Revit.Mm(0) - margin, _h.Revit.Mm(0) - margin), (XY)view.Extra["nc3.box.min"]!);
            Assert.Equal(new XY(_h.Revit.Mm(10000) + margin, _h.Revit.Mm(6000) + margin), (XY)view.Extra["nc3.box.max"]!);
            Assert.Equal(0, (double)view.Extra["nc3.box.bottom"]!);
            Assert.Equal(_h.Revit.Mm(4000), (double)view.Extra["nc3.box.top"]!);

            JsonValue whole = result["views"][1];
            Assert.Equal(false, whole["section_box"].AsBoolean);
            Assert.Equal("3D View 1", whole["name"].AsString);
            Assert.False(whole["section_box_level"].HasValue);
        }

        [Fact]
        public void CreateViews_3D_OfTopLevel_UsesTheDefaultStoreyHeight_AndEmptyModelSaysSo()
        {
            JsonValue empty = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"level\":\"Level 2\"}]}");
            Assert.Equal(false, empty["views"][0]["section_box"].AsBoolean);
            Assert.Contains("no walls, floors or other model elements", empty["views"][0]["note"].AsString);

            _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            JsonValue top = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"level\":\"Level 2\"}]}");
            FakeElement view = _h.Revit.Nc3Views().Single(v => v.Id == top["views"][0]["id"].AsInt64);
            Assert.Equal(_h.Revit.Mm(4000 + ToolDefaults.WallHeightMm), (double)view.Extra["nc3.box.top"]!);
        }

        // ---------------- create_views: chung ----------------

        [Fact]
        public void CreateViews_AtMostMaxViews_PerCall()
        {
            string many = string.Join(",", Enumerable.Range(0, ToolLimits.MaxViews + 1).Select(i => "{\"kind\":\"3d\"}"));
            Assert.Contains("views", _h.Fail(ViewTools.CreateViews, "{\"views\":[" + many + "]}"));

            string max = string.Join(",", Enumerable.Range(0, ToolLimits.MaxViews).Select(i => "{\"kind\":\"3d\"}"));
            JsonValue ok = _h.Ok(ViewTools.CreateViews, "{\"views\":[" + max + "]}");
            Assert.Equal(ToolLimits.MaxViews, ok["created"].AsInt64);
            Assert.Equal(ToolLimits.MaxViews, _h.Revit.Nc3Views().Count(v => FakeRevit.Nc3KindOf(v) == Nc3ViewKind.ThreeD));
        }

        [Fact]
        public void CreateViews_FailureInRevit_RollsBackEveryView()
        {
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAtWrite = 2;
            _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"A\"},{\"kind\":\"3d\"}]}");
            Assert.Equal(new[] { "AIchatREVIT: create_views" }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CreateViews_ReadOnlyDocument_IsRefused_ListViewsStillWorks()
        {
            _h.Revit.Problem = ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            Assert.Equal(ToolErrors.ReadOnlyDocument, _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\"}]}"));
            _h.Ok(ViewTools.ListViews, "{}");
        }

        private void McpToolResultLength(string tool, string json)
        {
            AIchatREVIT.Mcp.McpToolResult result = _h.Call(tool, json);
            Assert.False(result.IsError, result.Text);
            Assert.True(result.Text.Length <= ToolLimits.MaxResultChars, "kết quả dài " + result.Text.Length);
        }
    }
}
