using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test tổng thể (chủ dự án dặn 09/12/2026): ba lệnh thêm <c>list_elements</c>, <c>move_elements</c>,
    /// <c>copy_elements</c> chạy trên Revit giả. Lệnh đọc không mở Transaction, không hỏi cổng; lệnh ghi đi qua cổng an toàn, một
    /// Transaction, rollback khi lỗi, đổi mm qua bộ đổi đơn vị, từ chối ghi như các lệnh ghi khác.
    /// </summary>
    public sealed class ElementToolsTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ---------------- list_elements ----------------

        [Fact]
        public void ListElements_Columns_GiveIdTypeLevelsAndPositionInMm_WithoutTouchingTheModel()
        {
            PlaceColumns("Level 1", (0, 0), (6000, 0), (12000, 3000));
            PlaceColumns("Level 2", (0, 0), (6000, 0));
            _h.NewTurn();
            string before = _h.Revit.Fingerprint();
            int committed = _h.Revit.Committed.Count;
            int asked = _h.Confirmation.Asked.Count;

            JsonValue all = _h.Ok(ToolNames.ListElements, "{\"category\":\"column\"}");
            Assert.Equal(5, all["total"].AsInt64);
            Assert.Equal(5, all["returned"].AsInt64);
            List<JsonValue> items = all["elements"].Items.ToList();
            Assert.Equal(items.Select(i => i["id"].AsInt64!.Value).OrderBy(i => i), items.Select(i => i["id"].AsInt64!.Value)); // theo id
            JsonValue third = items[2];
            Assert.Equal("M_Concrete-Rectangular-Column: 300 x 450mm", third["name"].AsString);
            Assert.Equal("Structural Columns", third["category"].AsString);
            Assert.Equal("Level 1", third["level"].AsString);
            Assert.Equal("Level 2", third["top_level"].AsString);
            Assert.Equal(12000, third["location"]["x_mm"].AsDouble);
            Assert.Equal(3000, third["location"]["y_mm"].AsDouble);
            Assert.False(all["note"].HasValue);

            JsonValue upper = _h.Ok(ToolNames.ListElements, "{\"category\":\"column\",\"level\":\"level 2\"}");
            Assert.Equal(2, upper["total"].AsInt64);
            Assert.All(upper["elements"].Items, e => Assert.Equal("Level 2", e["level"].AsString));

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(committed, _h.Revit.Committed.Count);
            Assert.Equal(asked, _h.Confirmation.Asked.Count);
        }

        [Fact]
        public void ListElements_OverTheLimit_SaysHowManyMore_AndOffsetReadsTheNextPage()
        {
            PlaceColumns("Level 1", Enumerable.Range(0, 25).Select(i => ((double)i * 1000, 0.0)).ToArray());
            JsonValue first = _h.Ok(ToolNames.ListElements, "{\"category\":\"column\",\"limit\":10}");
            Assert.Equal(25, first["total"].AsInt64);
            Assert.Equal(10, first["returned"].AsInt64);
            Assert.Contains("15 more column elements", first["note"].AsString);
            Assert.Contains("offset=10", first["note"].AsString);
            Assert.Contains("level", first["note"].AsString);

            JsonValue last = _h.Ok(ToolNames.ListElements, "{\"category\":\"column\",\"limit\":10,\"offset\":20}");
            Assert.Equal(5, last["returned"].AsInt64);
            Assert.False(last["note"].HasValue);
            Assert.Equal(20000, last["elements"][0]["location"]["x_mm"].AsDouble);
        }

        [Fact]
        public void ListElements_LimitDefaultAndMaximum_ComeFromToolLimits()
        {
            JsonValue schema = ToolCatalog.CreateAll().Single(t => t.Name == ToolNames.ListElements).Schema.ToJson();
            Assert.Equal(ToolLimits.DefaultListElements, schema["properties"]["limit"]["default"].AsInt64);
            Assert.Equal(ToolLimits.MaxListElements, schema["properties"]["limit"]["maximum"].AsInt64);
            string error = _h.Fail(ToolNames.ListElements, "{\"category\":\"column\",\"limit\":" + (ToolLimits.MaxListElements + 1) + "}");
            Assert.StartsWith("Invalid arguments:", error);

            PlaceColumns("Level 1", Enumerable.Range(0, ToolLimits.DefaultListElements + 5).Select(i => ((double)i * 1000, 0.0)).ToArray());
            JsonValue page = _h.Ok(ToolNames.ListElements, "{\"category\":\"column\"}");
            Assert.Equal(ToolLimits.DefaultListElements, page["returned"].AsInt64);
            Assert.Contains("5 more", page["note"].AsString);
        }

        [Fact]
        public void ListElements_LongNames_StayUnderTheResultLimit_AndSayThereIsMore()
        {
            var type = new TypeInfo(3999, TypeKind.Column, new string('F', 90), new string('T', 90), "Columns") { Placement = PlacementKind.TwoLevels };
            _h.Revit.Types.Add(type);
            string points = string.Join(",", Enumerable.Range(0, ToolLimits.MaxColumns).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":0}"));
            _h.Confirmation.Answer = true;
            _h.Ok(ToolNames.PlaceColumns, "{\"level\":\"Level 1\",\"column_type\":\"" + type.FullName + "\",\"points\":[" + points + "]}");

            McpToolResult result = _h.Call(ToolNames.ListElements, "{\"category\":\"column\",\"limit\":" + ToolLimits.MaxListElements + "}");
            Assert.False(result.IsError, result.Text);
            Assert.True(result.Text.Length <= ToolLimits.MaxResultChars);
            JsonValue body = JsonParser.Parse(result.Text);
            long returned = body["returned"].AsInt64!.Value;
            Assert.InRange(returned, 1, ToolLimits.MaxListElements - 1);
            Assert.Contains("offset=" + returned, body["note"].AsString);
        }

        [Fact]
        public void ListElements_SelectedOnly_AndNameContains_FilterTheList()
        {
            FakeElement[] walls = Enumerable.Range(0, 4).Select(i => _h.Revit.AddWall(new XY(0, i * 3000), new XY(6000, i * 3000))).ToArray();
            walls[3].Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W-EXT-4");
            JsonValue none = _h.Ok(ToolNames.ListElements, "{\"category\":\"wall\",\"selected_only\":true}");
            Assert.Equal(0, none["total"].AsInt64);
            Assert.Equal("Nothing is selected in Revit.", none["note"].AsString);

            _h.Revit.Selection.AddRange(new[] { walls[1].Id, walls[2].Id });
            JsonValue selected = _h.Ok(ToolNames.ListElements, "{\"category\":\"wall\",\"selected_only\":true}");
            Assert.Equal(new[] { walls[1].Id, walls[2].Id }, selected["elements"].Items.Select(e => e["id"].AsInt64!.Value));

            JsonValue byMark = _h.Ok(ToolNames.ListElements, "{\"category\":\"wall\",\"name_contains\":\"ext\"}");
            Assert.Equal(walls[3].Id, Assert.Single(byMark["elements"].Items)["id"].AsInt64);
            Assert.Equal("W-EXT-4", byMark["elements"][0]["mark"].AsString);

            JsonValue noMatch = _h.Ok(ToolNames.ListElements, "{\"category\":\"door\"}");
            Assert.Equal("No door elements in the model.", noMatch["note"].AsString);
        }

        [Fact]
        public void ListElements_EveryCategory_GivesItsMainPosition()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(1000, 2000), new XY(7000, 2000));
            _h.Ok(ToolNames.CreateFloor, "{\"level\":\"Level 1\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":4000},{\"x_mm\":0,\"y_mm\":4000}]}");
            _h.Ok(ToolNames.CreateGrids, "{\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":-1000},\"end\":{\"x_mm\":0,\"y_mm\":9000},\"name\":\"1\"}]}");
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":3000}]}");
            _h.Ok(ToolNames.PlaceFamilyInstance, "{\"family_type\":\"M_Table: 1525 x 762mm\",\"level\":\"Level 1\",\"instances\":[{\"x_mm\":2500,\"y_mm\":1500}]}");

            JsonValue walls = _h.Ok(ToolNames.ListElements, "{\"category\":\"wall\"}")["elements"][0];
            Assert.Equal(1000, walls["start"]["x_mm"].AsDouble);
            Assert.Equal(7000, walls["end"]["x_mm"].AsDouble);
            JsonValue floor = _h.Ok(ToolNames.ListElements, "{\"category\":\"floor\"}")["elements"][0];
            Assert.Equal(6000, floor["plan_max"]["x_mm"].AsDouble);
            Assert.Equal(4000, floor["plan_max"]["y_mm"].AsDouble);
            JsonValue grid = _h.Ok(ToolNames.ListElements, "{\"category\":\"grid\"}")["elements"][0];
            Assert.Equal("1", grid["name"].AsString);
            Assert.Equal(9000, grid["end"]["y_mm"].AsDouble);
            JsonValue door = _h.Ok(ToolNames.ListElements, "{\"category\":\"door\"}")["elements"][0];
            Assert.Equal(4000, door["location"]["x_mm"].AsDouble);
            JsonValue table = _h.Ok(ToolNames.ListElements, "{\"category\":\"family\"}")["elements"][0];
            Assert.Equal("Furniture", table["category"].AsString);
            JsonValue levels = _h.Ok(ToolNames.ListElements, "{\"category\":\"level\"}");
            Assert.Equal(new[] { 0.0, 4000.0 }, levels["elements"].Items.Select(l => l["elevation_mm"].AsDouble!.Value));
        }

        [Fact]
        public void ListElements_BadArguments_ExplainWhatIsValid()
        {
            string category = _h.Fail(ToolNames.ListElements, "{\"category\":\"rebar\"}");
            Assert.Contains("\"column\"", category);
            Assert.Contains("\"family\"", category);
            string gridLevel = _h.Fail(ToolNames.ListElements, "{\"category\":\"grid\",\"level\":\"Level 1\"}");
            Assert.Contains("grids have no base level", gridLevel);
            string level = _h.Fail(ToolNames.ListElements, "{\"category\":\"wall\",\"level\":\"Tầng 9\"}");
            Assert.Contains("Level 1", level);
            Assert.Contains("list_levels", level);
        }

        [Fact]
        public void ListElements_IsReadOnly_WorksOnReadOnlyDocuments_ButNotWithoutADocument()
        {
            _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.Problem = ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            Assert.Equal(1, _h.Ok(ToolNames.ListElements, "{\"category\":\"wall\"}")["total"].AsInt64);
            _h.Revit.Problem = ToolErrors.NoDocument;
            _h.Revit.ProblemOnlyForWrite = false;
            Assert.Equal(ToolErrors.NoDocument, _h.Fail(ToolNames.ListElements, "{\"category\":\"wall\"}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        // ---------------- move_elements ----------------

        [Fact]
        public void MoveElements_MovesByTheVectorInMm_HostedDoorsFollow_OneTransaction()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            FakeElement door = _h.Revit.Elements.Single(e => e.HostId == wall.Id);
            int conversions = _h.Revit.FakeUnits.Calls;
            _h.Revit.Committed.Clear();

            JsonValue result = _h.Ok(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "],\"dx_mm\":500,\"dy_mm\":-250}");
            Assert.Equal(new[] { "AIchatREVIT: move_elements" }, _h.Revit.Committed);
            Assert.True(_h.Revit.FakeUnits.Calls > conversions); // mm đi qua bộ đổi đơn vị
            Assert.Equal(_h.Revit.Mm(500), wall.Start.X, 9);
            Assert.Equal(_h.Revit.Mm(-250), wall.Start.Y, 9);
            Assert.Equal(_h.Revit.Mm(2000), door.Start.X, 9);
            Assert.Equal(1, result["moved"].AsInt64);
            Assert.Equal(1, result["moved_along"].AsInt64);
            Assert.Equal(500, result["elements"][0]["start"]["x_mm"].AsDouble);
            Assert.Equal(6500, result["elements"][0]["end"]["x_mm"].AsDouble);
            Assert.Contains("Ctrl+Z", result["undo"].AsString);
            Assert.Equal(2, _h.Log.Last.ElementCount); // tường + cửa dời theo

            Assert.Equal("AIchatREVIT: move_elements", _h.Revit.Undo());
            Assert.Equal(0, _h.Revit.Find(wall.Id)!.Start.X); // Ctrl+Z trả tường về chỗ cũ
        }

        [Fact]
        public void MoveElements_Refuses_Pinned_Levels_Types_Missing_Repeated_AndZero()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            FakeElement pinned = _h.Revit.AddWall(new XY(0, 3000), new XY(6000, 3000));
            pinned.Pinned = true;
            FakeElement type = _h.Revit.AddTypeElement("Walls", "Generic - 200mm");
            long level = _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}")["levels"][0]["id"].AsInt64!.Value;
            _h.Revit.Committed.Clear();
            string before = _h.Revit.Fingerprint();

            Assert.Contains("pinned", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "," + pinned.Id + "],\"dx_mm\":100}"));
            Assert.Contains("set_parameter (Elevation)", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + level + "],\"dz_mm\":100}"));
            Assert.Contains("types, not elements", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + type.Id + "],\"dx_mm\":100}"));
            Assert.Contains("do not exist", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[987654],\"dx_mm\":100}"));
            Assert.Contains("more than once", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "," + wall.Id + "],\"dx_mm\":100}"));
            Assert.Contains("shorter than", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "]}"));

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void MoveElements_ElementHeldByAnotherUser_IsRefusedBeforeAsking()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.OwnedByOthers[wall.Id] = "minh";
            string before = _h.Revit.Fingerprint();
            Assert.Contains("minh", _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "],\"dx_mm\":100}"));
            Assert.Equal(CommandOutcome.Refused, _h.Log.Last.Outcome);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void MoveElements_MoreThanTheThreshold_AsksFirst_NoLeavesTheModelUnchanged()
        {
            PlaceColumns("Level 1", Enumerable.Range(0, SafetyLimits.ConfirmAboveElementCount + 1).Select(i => ((double)i * 1000, 0.0)).ToArray());
            _h.NewTurn();
            _h.Revit.Committed.Clear();
            int asked = _h.Confirmation.Asked.Count;
            string ids = string.Join(",", _h.Revit.Elements.Where(e => e.Category == "Structural Columns").Select(e => e.Id));
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;

            string error = _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + ids + "],\"dx_mm\":500}");
            Assert.Contains("declined", error);
            WriteIntent intent = _h.Confirmation.Asked.Skip(asked).Single();
            Assert.Equal(SafetyLimits.ConfirmAboveElementCount + 1, intent.ElementCount);
            Assert.Equal(ToolNames.MoveElements, intent.ToolName);
            Assert.Contains("Dời 51 phần tử (dx 500, dy 0, dz 0 mm)", SafetyTexts.Confirmation(intent).Content);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void MoveElements_FailureInRevit_RollsBackEverything()
        {
            FakeElement a = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAtWrite = 1;
            _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + a.Id + "],\"dx_mm\":100}");
            Assert.Equal(new[] { "AIchatREVIT: move_elements" }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        // ---------------- copy_elements ----------------

        [Fact]
        public void CopyElements_Array_CreatesEvenlySpacedCopies_InOneTransaction()
        {
            PlaceColumns("Level 1", (0, 0));
            FakeElement column = _h.Revit.Elements.Single(e => e.Category == "Structural Columns");
            _h.Revit.Committed.Clear();

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + column.Id + "],\"dx_mm\":6000,\"copies\":3}");
            Assert.Equal(new[] { "AIchatREVIT: copy_elements" }, _h.Revit.Committed);
            Assert.Equal(3, result["created"].AsInt64);
            Assert.Equal(3, result["copies_detail"].Count);
            Assert.Equal(new[] { 6000.0, 12000.0, 18000.0 }, result["elements"].Items.Select(e => e["location"]["x_mm"].AsDouble!.Value));
            List<long> newIds = result["copies_detail"].Items.SelectMany(c => c["new_ids"].Items.Select(i => i.AsInt64!.Value)).ToList();
            Assert.DoesNotContain(column.Id, newIds);
            Assert.All(newIds, id => Assert.NotNull(_h.Revit.Find(id)));
            Assert.Equal(3, _h.Log.Last.ElementCount);
            Assert.Equal(0, column.Start.X); // bản gốc không đổi
        }

        [Fact]
        public void CopyElements_WallWithDoor_CopiesTheDoor_AndCountsIt()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":5000}");
            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);
            FakeElement newWall = _h.Revit.Elements.Single(e => e.Category == "Walls" && e.Id != wall.Id);
            FakeElement newDoor = _h.Revit.Elements.Single(e => e.HostId == newWall.Id);
            Assert.Equal(_h.Revit.Mm(5000), newDoor.Start.Y, 9);
        }

        [Fact]
        public void CopyElements_ToLevel_PutsTheCopyOnThatLevel_AndKeepsTheTopAttachedToTheLevelAbove()
        {
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}");
            JsonValue walls = _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}]}");
            long wallId = walls["walls"][0]["id"].AsInt64!.Value;
            long level3 = _h.Revit.Levels.Single(l => l.Name == "Level 3").Id;

            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wallId + "],\"to_level\":\"Level 2\"}");
            Assert.Equal("Level 2", result["to_level"].AsString);
            JsonValue copy = Assert.Single(result["elements"].Items);
            Assert.Equal("Level 2", copy["level"].AsString);
            Assert.Equal("Level 3", copy["top_level"].AsString);
            FakeElement original = _h.Revit.Find(wallId)!;
            Assert.Equal(1, original.LevelId);
            Assert.Equal(2, original.TopLevelId);
            Assert.Equal(level3, _h.Revit.Find(copy["id"].AsInt64!.Value)!.TopLevelId);
        }

        [Fact]
        public void CopyElements_ToTheTopLevel_KeepsTheHeight_WhenThereIsNoLevelAbove()
        {
            JsonValue walls = _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":6000,\"y_mm\":0}}]}");
            long wallId = walls["walls"][0]["id"].AsInt64!.Value;
            JsonValue result = _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wallId + "],\"to_level\":\"Level 2\"}");
            FakeElement copy = _h.Revit.Find(result["elements"][0]["id"].AsInt64!.Value)!;
            Assert.Equal(2, copy.LevelId);
            Assert.Null(copy.TopLevelId);
            Assert.Equal(_h.Revit.Find(wallId)!.Value, copy.Value);
        }

        [Fact]
        public void CopyElements_BadCombinations_AreRefusedBeforeRevit()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.CreateGrids, "{\"lines\":[{\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":9000},\"name\":\"1\"}]}");
            long grid = _h.Revit.Elements.Single(e => e.Category == "Grids").Id;
            _h.Revit.Committed.Clear();
            string before = _h.Revit.Fingerprint();

            Assert.Contains("exactly one copy", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\",\"copies\":2}"));
            Assert.Contains("do not combine it with dz_mm", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 2\",\"dz_mm\":4000}"));
            Assert.Contains("exactly on the originals", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "]}"));
            Assert.Contains("already on \"Level 1\"", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Level 1\"}"));
            Assert.Contains("no base level", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + grid + "],\"to_level\":\"Level 2\"}"));
            Assert.Contains("Level 1", _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"to_level\":\"Tầng 9\"}"));
            string many = "{\"element_ids\":[" + string.Join(",", Enumerable.Range(1, ToolLimits.MaxCopyIds)) + "],\"dx_mm\":100,\"copies\":" + ToolLimits.MaxCopies + "}";
            Assert.Contains("new elements in one call", _h.Fail(ToolNames.CopyElements, many));

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void CopyElements_NewElementsCountTowardsTheThreshold()
        {
            PlaceColumns("Level 1", Enumerable.Range(0, 30).Select(i => ((double)i * 1000, 0.0)).ToArray());
            _h.NewTurn();
            string ids = string.Join(",", _h.Revit.Elements.Where(e => e.Category == "Structural Columns").Select(e => e.Id));
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            _h.Fail(ToolNames.CopyElements, "{\"element_ids\":[" + ids + "],\"dy_mm\":6000,\"copies\":2}");
            WriteIntent asked = _h.Confirmation.Asked.Last();
            Assert.Equal(60, asked.ElementCount); // 30 cột × 2 bản
            Assert.Equal(0, asked.EarlierInTurn);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void CopyElements_DoesNotNeedOwnershipOfTheOriginals_ButMoveDoes()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.OwnedByOthers[wall.Id] = "lan";
            _h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":3000}");
            _h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + wall.Id + "],\"dy_mm\":3000}");
        }

        // ---------------- set_parameter: đổi cao độ tầng ----------------

        [Fact]
        public void SetParameter_LevelElevation_AlsoCountsWallsAndColumnsWhoseTopIsOnThatLevel()
        {
            // Lỗi chuyển từ bước test giai đoạn 7: trước đây chỉ đếm phần tử có CHÂN trên tầng (phụ thuộc khi xoá tầng); tường và
            // cột chỉ có ĐỈNH gắn tầng cũng đổi chiều cao khi tầng đổi cao độ.
            long level3 = _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}")["levels"][0]["id"].AsInt64!.Value;
            string walls = string.Join(",", Enumerable.Range(0, 30).Select(i => "{\"start\":{\"x_mm\":0,\"y_mm\":" + (i * 1000) + "},\"end\":{\"x_mm\":5000,\"y_mm\":" + (i * 1000) + "}}"));
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 2\",\"top_level\":\"Level 3\",\"segments\":[" + walls + "]}");
            PlaceColumns("Level 2", Enumerable.Range(0, 21).Select(i => ((double)i * 1000, 40000.0)).ToArray());
            Assert.All(_h.Revit.Elements.Where(e => e.Category == "Walls" || e.Category == "Structural Columns"), e => Assert.Equal(level3, e.TopLevelId));
            _h.NewTurn();
            _h.Confirmation.Answer = false;
            int asked = _h.Confirmation.Asked.Count;

            string error = _h.Fail(ToolNames.SetParameter, "{\"changes\":[{\"element_id\":" + level3 + ",\"parameter\":\"Elevation\",\"value\":9000}]}");
            Assert.Contains("declined", error);
            WriteIntent intent = _h.Confirmation.Asked.Skip(asked).Single();
            Assert.Equal(1 + 30 + 21, intent.ElementCount);
            Assert.Contains("dời theo 51 phần tử", intent.Summary);
        }

        private void PlaceColumns(string level, params (double X, double Y)[] points)
        {
            string list = string.Join(",", points.Select(p => "{\"x_mm\":" + p.X + ",\"y_mm\":" + p.Y + "}"));
            _h.Ok(ToolNames.PlaceColumns, "{\"level\":\"" + level + "\",\"column_type\":\"300 x 450mm\",\"points\":[" + list + "]}");
        }
    }
}
