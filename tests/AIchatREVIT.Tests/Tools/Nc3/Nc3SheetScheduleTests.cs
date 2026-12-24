using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc3
{
    /// <summary>Đợt nâng cấp N3: <c>create_sheets</c>, <c>create_schedule</c> trên Revit giả và cách xếp view lên sheet.</summary>
    public sealed class Nc3SheetScheduleTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public Nc3SheetScheduleTests()
        {
            _h.Revit.Nc3SeedTemplateViews();
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeElement Plan(string level) =>
            _h.Revit.Nc3Views().First(v => FakeRevit.Nc3KindOf(v) == Nc3ViewKind.FloorPlan && v.Name == level);

        // ---------------- create_sheets ----------------

        [Fact]
        public void CreateSheets_PlacesViewsInsideTheSheet_WithoutOverlap_InOneUndoStep()
        {
            FakeElement plan1 = Plan("Level 1");
            FakeElement plan2 = Plan("Level 2");
            FakeElement east = _h.Revit.Nc3Views().First(v => v.Name == "East");
            int undo = _h.Revit.UndoSteps;

            JsonValue result = _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Plans\",\"view_ids\":["
                + plan1.Id + "," + plan2.Id + "," + east.Id + "]},{\"number\":\"A102\",\"name\":\"Empty sheet\"}]}");
            Assert.Equal(new[] { "AIchatREVIT: create_sheets" }, _h.Revit.Committed);
            Assert.Equal(undo + 1, _h.Revit.UndoSteps);
            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(3, result["viewports"].AsInt64);
            Assert.Equal(5, _h.Log.Last.ElementCount); // 2 sheet + 3 khung view
            Assert.False(result["note"].HasValue);

            JsonValue sheet = result["sheets"][0];
            Assert.Equal("A101", sheet["number"].AsString);
            Assert.Equal("Plans", sheet["name"].AsString);
            Assert.Equal("A1 metric: A1", sheet["title_block"].AsString); // dự án có đúng một khung tên: tự dùng
            Assert.Equal(true, sheet["views_fit"].AsBoolean);
            List<JsonValue> ports = sheet["viewports"].Items.ToList();
            Assert.Equal(new[] { plan1.Id, plan2.Id, east.Id }, ports.Select(p => p["view_id"].AsInt64!.Value));
            Assert.Equal(new[] { "Level 1", "Level 2", "East" }, ports.Select(p => p["view_name"].AsString));

            // Hộp view nằm trong khổ trừ lề và không chồng nhau.
            var boxes = ports.Select(p => (cx: p["center_on_sheet"]["x_mm"].AsDouble!.Value, cy: p["center_on_sheet"]["y_mm"].AsDouble!.Value,
                w: p["width_mm"].AsDouble!.Value, h: p["height_mm"].AsDouble!.Value)).ToList();
            foreach (var b in boxes)
            {
                Assert.True(b.cx - (b.w / 2) >= ToolDefaults.SheetMarginMm - 0.01 && b.cx + (b.w / 2) <= ToolDefaults.SheetWidthMm - ToolDefaults.SheetMarginMm + 0.01);
                Assert.True(b.cy - (b.h / 2) >= ToolDefaults.SheetMarginMm - 0.01 && b.cy + (b.h / 2) <= ToolDefaults.SheetHeightMm - ToolDefaults.SheetMarginMm + 0.01);
            }

            for (int i = 0; i < boxes.Count; i++)
            {
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    bool apartX = Math.Abs(boxes[i].cx - boxes[j].cx) >= ((boxes[i].w + boxes[j].w) / 2) - 0.01;
                    bool apartY = Math.Abs(boxes[i].cy - boxes[j].cy) >= ((boxes[i].h + boxes[j].h) / 2) - 0.01;
                    Assert.True(apartX || apartY, "khung view " + i + " và " + j + " chồng nhau");
                }
            }

            Assert.Empty(result["sheets"][1]["viewports"].Items);

            JsonValue listed = _h.Ok(ViewTools.ListViews, "{\"kind\":\"floor_plan\"}");
            Assert.Equal("A101", listed["views"][0]["on_sheets"][0]["number"].AsString);
        }

        [Fact]
        public void CreateSheets_TooManyViewsForTheSheet_StillPlaces_ButSaysTheyDoNotFit()
        {
            var big = Enumerable.Range(0, 3).Select(i =>
            {
                FakeElement v = _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Big " + i);
                v.Extra["nc3.paper"] = new XY(_h.Revit.Mm(500), _h.Revit.Mm(400));
                return v;
            }).ToList();
            JsonValue result = _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A201\",\"name\":\"Crowded\",\"view_ids\":[" + string.Join(",", big.Select(v => v.Id)) + "]}]}");
            Assert.Equal(false, result["sheets"][0]["views_fit"].AsBoolean);
            Assert.Contains("do not fit", result["note"].AsString);
        }

        [Fact]
        public void CreateSheets_ViewAlreadyOnASheet_IsRefused_LegendIsAllowedTwice()
        {
            FakeElement plan = Plan("Level 1");
            FakeElement legend = _h.Revit.Nc3AddView(Nc3ViewKind.Legend, "Wall Legend");
            _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"First\",\"view_ids\":[" + plan.Id + "," + legend.Id + "]}]}");
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A102\",\"name\":\"Second\",\"view_ids\":[" + plan.Id + "]}]}");
            Assert.Contains("already on sheet A101 (\"First\")", error);
            Assert.Contains("Duplicate View", error);
            Assert.Equal(before, _h.Revit.Fingerprint());

            _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A102\",\"name\":\"Second\",\"view_ids\":[" + legend.Id + "]}]}");
        }

        [Fact]
        public void CreateSheets_SheetsSchedulesAndUnknownIds_CannotBePlaced()
        {
            FakeElement sheet = _h.Revit.Nc3AddSheet("A100", "Cover");
            FakeElement schedule = _h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(1000, 0));
            Assert.Contains("is a sheet", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[" + sheet.Id + "]}]}"));
            Assert.Contains("drag the schedule", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[" + schedule.Id + "]}]}"));
            Assert.Contains("is not a view in this project", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[" + wall.Id + "]}]}"));
            Assert.Contains("list_views", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[999999999]}]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CreateSheets_EmptyViewRefusedByRevit_RollsBackTheWholeCall()
        {
            FakeElement plan = Plan("Level 1");
            FakeElement empty = _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Nothing drawn");
            empty.Extra["nc3.empty"] = true;
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"Ok\",\"view_ids\":[" + plan.Id + "]},"
                + "{\"number\":\"A102\",\"name\":\"Bad\",\"view_ids\":[" + empty.Id + "]}]}");
            Assert.Contains("may be empty", error);
            Assert.Contains("A102", error);
            Assert.Equal(new[] { "AIchatREVIT: create_sheets" }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CreateSheets_DuplicateNumbersOrViews_AndExistingNumbers_AreRefused()
        {
            FakeElement plan = Plan("Level 1");
            Assert.Contains("used twice", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"X\"},{\"number\":\"a101\",\"name\":\"Y\"}]}"));
            Assert.Contains("listed twice", _h.Fail(SheetTools.CreateSheets,
                "{\"sheets\":[{\"number\":\"A101\",\"name\":\"X\",\"view_ids\":[" + plan.Id + "]},{\"number\":\"A102\",\"name\":\"Y\",\"view_ids\":[" + plan.Id + "]}]}"));
            _h.Revit.Nc3AddSheet("A101", "Existing");
            string taken = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"X\"}]}");
            Assert.Contains("sheet A101 already exists (\"Existing\")", taken);
            Assert.Contains("list_views kind=sheet", taken);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CreateSheets_TitleBlock_NamedOrChosen_SeveralWithoutChoiceAsks_NoneGivesABlankSheet()
        {
            _h.Revit.AddType(TypeKind.TitleBlock, "A3 metric", "A3", "Title Blocks");
            string several = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"X\"}]}");
            Assert.Contains("several title blocks", several);
            Assert.Contains("A1 metric: A1", several);
            Assert.Contains("A3 metric: A3", several);

            JsonValue named = _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"X\",\"title_block\":\"A3 metric: A3\"}]}");
            Assert.Equal("A3 metric: A3", named["sheets"][0]["title_block"].AsString);
            Assert.Contains("list_types kind=title_block", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A102\",\"name\":\"X\",\"title_block\":\"A0\"}]}"));

            _h.Revit.Types.RemoveAll(t => t.Kind == TypeKind.TitleBlock);
            JsonValue blank = _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A103\",\"name\":\"No frame\"}]}");
            Assert.Equal(JsonKind.Null, blank["sheets"][0]["title_block"].Kind);
        }

        [Fact]
        public void CreateSheets_LimitsComeFromToolLimits()
        {
            string sheets = string.Join(",", Enumerable.Range(0, ToolLimits.MaxSheets + 1).Select(i => "{\"number\":\"S" + i + "\",\"name\":\"S\"}"));
            Assert.Contains("sheets", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[" + sheets + "]}"));
            string ids = string.Join(",", Enumerable.Range(0, ToolLimits.MaxViewsPerSheet + 1).Select(i => (1000 + i).ToString()));
            Assert.Contains("view_ids", _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[" + ids + "]}]}"));
        }

        [Fact]
        public void CreateSheets_ManyViewportsAboveTheThreshold_AsksTheUser_DeclineChangesNothing()
        {
            var drafts = Enumerable.Range(0, 56).Select(i => _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "D" + i.ToString("D2"))).ToList();
            string sheets = string.Join(",", Enumerable.Range(0, 7).Select(s => "{\"number\":\"B" + s + "\",\"name\":\"Details " + s + "\",\"view_ids\":["
                + string.Join(",", drafts.Skip(s * 8).Take(8).Select(d => d.Id)) + "]}"));
            _h.Confirmation.Answer = false;
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[" + sheets + "]}");
            Assert.Contains("declined", error);
            WriteIntent asked = _h.Confirmation.Asked.Single();
            Assert.Equal(7 + 56, asked.ElementCount);
            Assert.Equal("Tạo 7 sheet, đặt 56 view lên sheet.", asked.Summary);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        // ---------------- create_schedule ----------------

        [Fact]
        public void CreateSchedule_DoorTypeWidthHeightCount_GivesColumnsAndRowCount_InOneUndoStep()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(8000, 0));
            for (int i = 0; i < 3; i++)
            {
                _h.Revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", 1, new XY(_h.Revit.Mm(1000 + (2000 * i)), 0), hostId: wall.Id);
            }

            string before = _h.Revit.Fingerprint();
            JsonValue result = _h.Ok(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"type\",\"Width\",\"Height\",\"Count\"],\"sort_by\":\"Type\"}");
            Assert.Equal(new[] { "AIchatREVIT: create_schedule" }, _h.Revit.Committed);
            Assert.Equal(1, _h.Log.Last.ElementCount);
            Assert.Equal("Door Schedule", result["name"].AsString);
            Assert.Equal("doors", result["category"].AsString);
            Assert.Equal(new[] { "Type", "Width", "Height", "Count" }, result["fields"].Items.Select(f => f.AsString)); // tên đúng như Revit
            Assert.Equal("Type", result["sort_by"].AsString);
            Assert.Equal(true, result["itemize"].AsBoolean);
            Assert.Equal(3, result["element_count"].AsInt64);
            Assert.Equal(3, result["rows"].AsInt64);
            Assert.Contains("Schedules/Quantities", result["note"].AsString);

            JsonValue listed = _h.Ok(ViewTools.ListViews, "{\"kind\":\"schedule\"}");
            Assert.Equal(result["id"].AsInt64, listed["views"][0]["id"].AsInt64);

            Assert.Equal("AIchatREVIT: create_schedule", _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CreateSchedule_NotItemized_HasNoRowCount_AndSecondScheduleGetsAFreeName()
        {
            _h.Ok(ScheduleTools.CreateSchedule, "{\"category\":\"walls\",\"fields\":[\"Type\",\"Length\"]}");
            JsonValue second = _h.Ok(ScheduleTools.CreateSchedule, "{\"category\":\"walls\",\"fields\":[\"Type\",\"Count\"],\"sort_by\":\"Type\",\"itemize\":false}");
            Assert.Equal("Wall Schedule 2", second["name"].AsString);
            Assert.Equal(false, second["itemize"].AsBoolean);
            Assert.False(second["rows"].HasValue);
        }

        [Fact]
        public void CreateSchedule_UnknownField_ListsTheRealFields_AndRollsBack()
        {
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\",\"Chiều rộng\"]}");
            Assert.Contains("\"Chiều rộng\" is not a schedulable field of Doors", error);
            Assert.Contains("\"Width\"", error);
            Assert.Contains("\"Height\"", error);
            Assert.Equal(new[] { "AIchatREVIT: create_schedule" }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CreateSchedule_BadArguments_AreRefusedBeforeRevit()
        {
            Assert.Contains("more than once", _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\",\"type\"]}"));
            Assert.Contains("must be one of fields", _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"],\"sort_by\":\"Mark\"}"));
            Assert.Contains("generic_models", _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"rebars\",\"fields\":[\"Type\"]}"));
            string many = string.Join(",", Enumerable.Range(0, ToolLimits.MaxScheduleFields + 1).Select(i => "\"F" + i + "\""));
            Assert.Contains("fields", _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[" + many + "]}"));
            Assert.Empty(_h.Revit.RolledBack);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void CreateSchedule_NameInUse_IsRefused()
        {
            _h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
            string error = _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"],\"name\":\"door schedule\"}");
            Assert.Contains("already exists", error);
            Assert.Contains("list_views kind=schedule", error);
        }

        // ---------------- Nc3SheetLayout ----------------

        [Fact]
        public void Layout_FillsRowsLeftToRight_ThenTopToBottom_WithTheGap()
        {
            var sizes = new[] { new XY(40, 20), new XY(40, 30), new XY(40, 10) };
            IReadOnlyList<XY> centers = Nc3SheetLayout.Arrange(new XY(0, 0), new XY(100, 100), sizes, 5, out bool fits);
            Assert.True(fits);
            Assert.Equal(new XY(20, 90), centers[0]);
            Assert.Equal(new XY(65, 85), centers[1]);
            Assert.Equal(new XY(20, 100 - 30 - 5 - 5), centers[2]); // hàng hai dưới hộp cao nhất của hàng một
        }

        [Fact]
        public void Layout_TooWideOrTooTall_DoesNotFit()
        {
            Nc3SheetLayout.Arrange(new XY(0, 0), new XY(100, 100), new[] { new XY(120, 10) }, 5, out bool wide);
            Assert.False(wide);
            Nc3SheetLayout.Arrange(new XY(0, 0), new XY(100, 100), new[] { new XY(60, 60), new XY(60, 60) }, 5, out bool tall);
            Assert.False(tall);
            Assert.Empty(Nc3SheetLayout.Arrange(new XY(0, 0), new XY(100, 100), new XY[0], 5, out bool none));
            Assert.True(none);
        }
    }
}
