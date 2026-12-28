using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: <c>find_elements</c> và bộ lọc (nhóm, tầng, loại, đang chọn, từng phép so <c>where</c>, đơn vị mm /
    /// độ, dung sai, chữ hoa thường, thông số loại chỉ để lọc, tên sai có gợi ý). Lệnh chỉ đọc: không mở bước hoàn tác.
    /// </summary>
    public sealed class M1FindTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            Assert.Empty(_h.Revit.Committed);
            _h.Dispose();
        }

        private FakeRevit Revit => _h.Revit;

        [Fact]
        public void DoorsOfALevel_ReturnsCountAllIdsAndDetails()
        {
            List<FakeElement> level1 = M1Scene.Doors(Revit, 3, level: 1);
            List<FakeElement> level2 = M1Scene.Doors(Revit, 2, level: 2);
            M1Scene.Windows(Revit, 2, level: 2);

            JsonValue result = _h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"level\":\"level 2\"}");

            Assert.Equal("door", result["category"].AsString);
            Assert.Equal(2, result["total"].AsInt64);
            Assert.Equal(level2.Select(e => e.Id), M1Scene.IdsOf(result));
            JsonValue first = result["elements"][0];
            Assert.Equal(level2[0].Id, first["id"].AsInt64);
            Assert.Equal(M1Scene.DoorTypeName, first["name"].AsString);
            Assert.Equal("Level 2", first["level"].AsString);
            Assert.Equal(0, _h.Revit.UndoSteps);
        }

        [Fact]
        public void TypeFilter_TakesFullNameOrTypeName_AndAWrongTypeListsTheTypesInUse()
        {
            TypeInfo d2 = M1Scene.AddD2(Revit);
            M1Scene.Doors(Revit, 2);
            FakeElement other = Revit.M1AddInstance("Doors", d2.Id, 1, new XY(9000, 0));

            Assert.Equal(new[] { other.Id }, M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"type\":\"d2\"}")));
            Assert.Equal(new[] { other.Id }, M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"type\":\"M_Single-Flush: D2\"}")));

            string error = _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"type\":\"D9\"}");
            Assert.Contains("Types in use", error);
            Assert.Contains("\"M_Single-Flush: D2\"", error);
            Assert.Contains("\"" + M1Scene.DoorTypeName + "\"", error);
        }

        [Fact]
        public void WrongLevel_ListsTheLevels()
        {
            M1Scene.Doors(Revit, 1);
            string error = _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"level\":\"Tầng 9\"}");
            Assert.Contains("level", error);
            Assert.Contains("Level 2", error);
        }

        [Fact]
        public void SelectedOnly_KeepsOnlyTheUsersSelection()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            Revit.Selection.Add(doors[1].Id);
            Assert.Equal(new[] { doors[1].Id }, M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"door\",\"selected_only\":true}")));
        }

        [Theory]
        [InlineData("equals", "3000", new[] { 0, 1 })]
        [InlineData("equals", "3000.8", new[] { 0, 1 })] // trong dung sai 1 mm
        [InlineData("equals", "3002", new int[0])]
        [InlineData("not_equals", "3000", new[] { 2, 3 })]
        [InlineData("greater_than", "3000", new[] { 2 })]
        [InlineData("less_than", "3000", new[] { 3 })]
        [InlineData("equals", "\"3000\"", new[] { 0, 1 })] // số viết dạng chữ
        public void LengthConditions_AreInMillimetres_WithTolerance(string op, string value, int[] expected)
        {
            List<FakeElement> walls = Walls(3000, 3000.4, 4500, 2500);
            JsonValue result = _h.Ok(BulkTools.FindElements, "{\"category\":\"wall\",\"where\":[{\"parameter\":\"Unconnected Height\",\"op\":\"" + op + "\",\"value\":" + value + "}]}");
            Assert.Equal(expected.Select(i => walls[i].Id), M1Scene.IdsOf(result));
            if (expected.Length > 0)
            {
                Assert.Equal(walls[expected[0]].Params["Unconnected Height"].Value is double v ? Math.Round(v / FakeUnits.Length, 3) : 0,
                    result["elements"][0]["values"]["Unconnected Height"].AsDouble);
            }
        }

        [Fact]
        public void AngleCondition_IsInDegrees()
        {
            FakeElement a = Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1, new XY(0, 0));
            a.Params["Rotation"] = new FakeParam(ParameterKind.Angle, true, 90 * FakeUnits.Angle);
            FakeElement b = Revit.AddElement("Columns", "M_Rectangular Column: 457 x 457mm", 1, new XY(1, 0));
            b.Params["Rotation"] = new FakeParam(ParameterKind.Angle, true, 0.0);

            Assert.Equal(new[] { a.Id }, M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"column\",\"where\":[{\"parameter\":\"rotation\",\"op\":\"equals\",\"value\":90}]}")));
            Assert.Equal(new[] { b.Id }, M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"column\",\"where\":[{\"parameter\":\"Rotation\",\"op\":\"less_than\",\"value\":45}]}")));
        }

        [Fact]
        public void TextConditions_IgnoreCase_AndEmptyMeansNoValue()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 4);
            doors[0].Params["Comments"].Value = "Cửa thoát hiểm";
            doors[1].Params["Comments"].Value = "CỬA THOÁT HIỂM";
            doors[2].Params["Comments"].Value = "Cửa phụ";

            Assert.Equal(new[] { doors[0].Id, doors[1].Id }, Find("Comments", "equals", "\"cửa thoát hiểm\""));
            Assert.Equal(new[] { doors[0].Id, doors[1].Id }, Find("comments", "contains", "\"thoát\""));
            Assert.Equal(new[] { doors[2].Id, doors[3].Id }, Find("Comments", "not_equals", "\"Cửa thoát hiểm\"")); // không có giá trị cũng "khác"
            Assert.Equal(new[] { doors[3].Id }, Find("Comments", "is_empty", null));
            Assert.Equal(new[] { doors[0].Id, doors[1].Id, doors[2].Id }, Find("Comments", "is_not_empty", null));
        }

        [Fact]
        public void TextThatIsANumber_ComparesAsANumber()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[0].Params["Mark"].Value = "9";
            doors[1].Params["Mark"].Value = "101";
            doors[2].Params["Mark"].Value = "D1";
            Assert.Equal(new[] { doors[1].Id }, Find("Mark", "greater_than", "50"));
            Assert.Contains("needs a number", _h.Fail(BulkTools.FindElements, Json("Mark", "greater_than", "\"abc\"")));
        }

        [Fact]
        public void YesNoCondition_TakesTrueOrFalse()
        {
            List<FakeElement> walls = Walls(3000, 3000);
            walls[1].Params["Room Bounding"] = new FakeParam(ParameterKind.YesNo, false, 0L);
            walls[0].Params["Room Bounding"] = new FakeParam(ParameterKind.YesNo, false, 1L);
            Assert.Equal(new[] { walls[0].Id }, Find("Room Bounding", "equals", "true", "wall"));
            Assert.Equal(new[] { walls[1].Id }, Find("Room Bounding", "not_equals", "true", "wall"));
            Assert.Contains("Yes/No", _h.Fail(BulkTools.FindElements, Json("Room Bounding", "greater_than", "1", "wall")));
        }

        [Fact]
        public void TypeParameter_CanFilter_WhenTheElementHasNoSuchInstanceParameter()
        {
            TypeInfo d2 = M1Scene.AddD2(Revit);
            Revit.M1TypeParams[d2.Id] = new Dictionary<string, FakeParam> { ["Fire Rating"] = new FakeParam(ParameterKind.Text, false, "EI 60") };
            M1Scene.Doors(Revit, 2);
            FakeElement rated = Revit.M1AddInstance("Doors", d2.Id, 1, new XY(5000, 0));

            Assert.Equal(new[] { rated.Id }, Find("fire rating", "equals", "\"ei 60\""));
        }

        [Fact]
        public void WrongParameterName_ListsTheParametersOfTheFirstElement_InstanceAndType()
        {
            Revit.M1TypeParams[M1Scene.DoorType] = new Dictionary<string, FakeParam> { ["Width"] = new FakeParam(ParameterKind.Length, false, 1.0) };
            M1Scene.Doors(Revit, 2);
            string error = _h.Fail(BulkTools.FindElements, Json("Chiều cao bậu", "equals", "900"));
            Assert.Contains("where[0].parameter", error);
            Assert.Contains("\"Chiều cao bậu\"", error);
            Assert.Contains("\"Comments\"", error);
            Assert.Contains("\"Mark\"", error);
            Assert.Contains("of its type: \"Width\"", error);
        }

        [Fact]
        public void BadValues_AreRefusedWithAHint()
        {
            M1Scene.Doors(Revit, 1);
            Assert.Contains("value is required", _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Mark\",\"op\":\"equals\"}]}"));
            Assert.Contains("must be left out", _h.Fail(BulkTools.FindElements, "{\"category\":\"door\",\"where\":[{\"parameter\":\"Mark\",\"op\":\"is_empty\",\"value\":\"x\"}]}"));
            Assert.Contains("not true/false", _h.Fail(BulkTools.FindElements, Json("Mark", "contains", "true")));
            Walls(3000);
            Assert.Contains("millimetres", _h.Fail(BulkTools.FindElements, Json("Unconnected Height", "equals", "\"cao\"", "wall")));
        }

        [Fact]
        public void TwoParametersWithTheSameName_AreRefused_NotGuessed()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 1);
            doors[0].Extra[FakeRevit.M1DuplicatePrefix + "Comments"] = 2;
            string error = _h.Fail(BulkTools.FindElements, Json("Comments", "is_empty", null));
            Assert.Contains("2 parameters named \"Comments\"", error);
        }

        [Fact]
        public void CurtainWalls_AreTheirOwnCategory_AndGroupedElementsAreFlagged()
        {
            List<FakeElement> walls = Walls(3000);
            TypeInfo curtain = Revit.Types.First(t => t.Kind == TypeKind.CurtainWall);
            FakeElement glass = Revit.AddElement("Walls", curtain.FullName, 1, new XY(0, 0), new XY(Revit.Mm(1000), 0), typeId: curtain.Id);
            glass.Extra[FakeRevit.M1GroupKey] = true;

            Assert.Equal(walls.Select(w => w.Id), M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"wall\"}")));
            JsonValue found = _h.Ok(BulkTools.FindElements, "{\"category\":\"curtain_wall\"}");
            Assert.Equal(new[] { glass.Id }, M1Scene.IdsOf(found));
            Assert.Equal(true, found["elements"][0]["in_group"].AsBoolean);
            Assert.Contains("inside Revit groups", found["groups"].AsString);
        }

        [Fact]
        public void RoomsAndMarks_ShowTheirNumbers()
        {
            FakeElement room = Revit.Nc1AddRoom(1, new XY(1000, 1000), "Phòng ngủ", "101", placed: false);
            List<FakeElement> doors = M1Scene.Doors(Revit, 1);
            doors[0].Params["Mark"].Value = "D1";
            Assert.Equal("101", _h.Ok(BulkTools.FindElements, "{\"category\":\"room\"}")["elements"][0]["number"].AsString);
            Assert.Equal(room.Id, M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, "{\"category\":\"room\"}")).Single());
            Assert.Equal("D1", _h.Ok(BulkTools.FindElements, "{\"category\":\"door\"}")["elements"][0]["mark"].AsString);
        }

        [Fact]
        public void MoreThanTheBulkLimit_GivesNoIds_AndSaysToNarrow()
        {
            for (int i = 0; i <= ToolLimits.MaxBulkElements; i++)
            {
                Revit.AddElement("Doors", M1Scene.DoorTypeName, 1, new XY(i, 0));
            }

            JsonValue result = _h.Ok(BulkTools.FindElements, "{\"category\":\"door\"}");
            Assert.Equal(ToolLimits.MaxBulkElements + 1, result["total"].AsInt64);
            Assert.False(result["ids"].HasValue);
            Assert.Contains("Narrow the filter", result["ids_note"].AsString);
            Assert.True(result["elements"].Count <= ToolLimits.DefaultListElements);
            Assert.Contains("first", result["note"].AsString);
            Assert.True(result.ToJson().Length <= ToolLimits.MaxResultChars);
        }

        [Fact]
        public void ManyMatches_TheResultStaysUnderTheCharacterLimit_AndListsEveryId()
        {
            for (int i = 0; i < ToolLimits.MaxBulkElements; i++)
            {
                FakeElement door = Revit.AddElement("Doors", M1Scene.DoorTypeName, 1, new XY(i, 0));
                door.Params["Comments"] = new FakeParam(ParameterKind.Text, false, new string('x', 300));
            }

            JsonValue result = _h.Ok(BulkTools.FindElements, Json("Comments", "is_not_empty", null));
            Assert.Equal(ToolLimits.MaxBulkElements, M1Scene.IdsOf(result).Count);
            Assert.True(result.ToJson().Length <= ToolLimits.MaxResultChars, result.ToJson().Length.ToString());
        }

        private List<FakeElement> Walls(params double[] heightsMm) => heightsMm.Select((height, i) =>
        {
            FakeElement wall = Revit.AddWall(new XY(0, i * 3000), new XY(5000, i * 3000));
            wall.Params["Unconnected Height"] = new FakeParam(ParameterKind.Length, false, Revit.Mm(height));
            return wall;
        }).ToList();

        private List<long> Find(string parameter, string op, string? value, string category = "door") =>
            M1Scene.IdsOf(_h.Ok(BulkTools.FindElements, Json(parameter, op, value, category)));

        private static string Json(string parameter, string op, string? value, string category = "door") =>
            "{\"category\":\"" + category + "\",\"where\":[{\"parameter\":\"" + parameter + "\",\"op\":\"" + op + "\"" + (value == null ? string.Empty : ",\"value\":" + value) + "}]}";
    }
}
