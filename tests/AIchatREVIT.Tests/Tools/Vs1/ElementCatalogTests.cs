using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Vs1
{
    /// <summary>
    /// Đợt vẽ shop, việc A1: danh mục loại phần tử mở. (1) Thêm một loại chỉ là thêm một dòng vào danh mục, không sửa lệnh nào;
    /// (2) loại cũ cho kết quả như trước; (3) loại của phần tử đúng như trước với phần tử cũ.
    /// </summary>
    public sealed class ElementCatalogTests : IDisposable
    {
        /// <summary>Loại giả: bãi đỗ xe (family mô hình), thêm đúng một dòng.</summary>
        private static readonly ElementCategoryDef Parking = new ElementCategoryDef("parking", "parking_spaces", "chỗ đỗ xe", new[] { "OST_Parking" })
        {
            ScheduleCategory = "OST_Parking",
            Tags = new[] { new TagTarget("OST_Parking", "OST_ParkingTags", "parking space", "parking spaces", "chỗ đỗ xe") },
            Renumber = true,
        };

        private readonly ToolHarness _h = new ToolHarness(elements: ElementCatalog.Default.With(Parking));

        public void Dispose() => _h.Dispose();

        private List<FakeElement> AddParking(int count)
        {
            return Enumerable.Range(0, count).Select(i =>
            {
                FakeElement e = _h.Revit.AddElement("OST_Parking", "Parking: Standard", 1, new XY(_h.Revit.Mm(i * 3000), 0));
                e.Params["Mark"] = new FakeParam(ParameterKind.Text, false, null);
                e.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
                return e;
            }).ToList();
        }

        private static string Ids(IEnumerable<FakeElement> elements) => "[" + string.Join(",", elements.Select(e => e.Id)) + "]";

        [Fact]
        public void ANewLineInTheCatalog_WorksInEveryCoreCommand_WithoutTouchingThem()
        {
            List<FakeElement> parking = AddParking(3);

            JsonValue listed = _h.Ok(ToolNames.ListElements, "{\"category\":\"parking\"}");
            Assert.Equal(3, listed["total"].AsInt64);

            JsonValue found = _h.Ok(BulkTools.FindElements, "{\"category\":\"parking\"}");
            Assert.Equal(3, found["total"].AsInt64);

            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + Ids(parking) + ",\"prefix\":\"P\",\"digits\":2}");
            Assert.Equal(new[] { "P01", "P02", "P03" }, parking.Select(e => (string)e.Params["Mark"].Value!).OrderBy(m => m, StringComparer.Ordinal));

            JsonValue set = _h.Ok(BulkTools.SetParametersByFilter,
                "{\"element_ids\":" + Ids(parking) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"A\"}]}");
            Assert.False(set.ToJson().Length == 0);
            Assert.All(parking, e => Assert.Equal("A", e.Params["Comments"].Value));

            JsonValue schedule = _h.Ok(ScheduleTools.CreateSchedule, "{\"category\":\"parking_spaces\",\"fields\":[\"Type\",\"Count\"]}");
            Assert.Equal(3, schedule["element_count"].AsInt64);

            _h.Revit.AddType(TypeKind.Tag, "M_Parking Tag", "Standard", "OST_ParkingTags");
            FakeElement view = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "P1", levelId: 1);
            JsonValue tagged = _h.Ok(AnnotationTools.TagElements, "{\"view_id\":" + view.Id + ",\"categories\":[\"parking_spaces\"]}");
            Assert.Equal(3, tagged["created"].AsInt64);
            Assert.All(tagged["tags"].Items, t => Assert.Equal("parking space", t["category"].AsString));

        }

        [Fact]
        public void TheConfirmationOfANewLine_UsesItsVietnameseName()
        {
            List<FakeElement> many = AddParking((int)SafetyLimits.ConfirmAboveElementCount + 1);
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + Ids(many) + "}");
            Assert.Contains("chỗ đỗ xe", Assert.Single(_h.Confirmation.Asked).Summary);
        }

        [Fact]
        public void ANewLineNeverChangesTheCommandList()
        {
            Assert.Equal(
                ToolCatalog.CreateAll().Select(t => t.ToDefinition().ToJson().ToJson()),
                _h.Service.Tools.Select(t => t.ToDefinition().ToJson().ToJson()));
        }

        [Fact]
        public void UnknownName_ListsTheNamesOfTheCatalogInUse()
        {
            string error = _h.Fail(BulkTools.FindElements, "{\"category\":\"nope\"}");
            Assert.Contains("\"wall\"", error);
            Assert.Contains("\"parking\"", error);
            Assert.DoesNotContain("\"grid\"", error);
        }

        [Fact]
        public void TheDefaultCatalog_KeepsTheOldNames_AndAddsTheCommonOnes()
        {
            ElementCatalog c = ElementCatalog.Default;
            foreach (string name in new[] { "wall", "curtain_wall", "floor", "ceiling", "roof", "column", "beam", "door", "window", "room", "stairs", "railing", "family" })
            {
                Assert.True(c.Findable.Any(e => e.Name == name), name);
            }

            foreach (string name in new[] { "walls", "doors", "windows", "rooms", "floors", "ceilings", "roofs", "columns", "structural_columns", "beams", "stairs", "furniture", "generic_models" })
            {
                Assert.True(c.Schedulable.Any(e => e.Plural == name), name);
            }

            foreach (string name in new[] { "doors", "windows", "rooms", "walls", "columns", "beams", "pipes", "ducts", "furniture" })
            {
                Assert.True(c.Taggable.Any(e => e.Plural == name), name);
            }

            foreach (string name in new[] { "ceiling", "roof", "stairs", "railing", "curtain_panel", "mullion", "beam", "foundation", "furniture", "generic_model", "plumbing_fixture", "pipe", "duct", "cable_tray", "mechanical_equipment" })
            {
                Assert.True(c.Listable.Any(e => e.Name == name), name);
            }

            // Đánh số như trước cho loại gốc (tường, cột… chưa đánh số được; A6 bật bằng cờ Renumber của dòng đó).
            Assert.Equal(new[] { "door", "window", "room" }, c.Renumberable.Where(e => e.Primary).Select(e => e.Name));
            Assert.All(c.All.SelectMany(e => e.RevitCategories.Concat(e.Tags.Select(t => t.TagCategory))), n => Assert.StartsWith("OST_", n));
            Assert.Equal(new[] { "OST_Doors", "OST_Windows", "OST_Rooms", "OST_Walls", "OST_Columns", "OST_StructuralColumns", "OST_StructuralFraming" },
                c.TagTargets.Take(7).Select(t => t.ElementCategory));
        }

        [Theory]
        [InlineData("OST_Walls", false, false, "wall")]
        [InlineData("OST_Walls", true, false, "curtain_wall")]
        [InlineData("OST_Columns", false, true, "column")]
        [InlineData("OST_StructuralColumns", false, true, "column")]
        [InlineData("OST_StructuralFraming", false, true, "beam")]
        [InlineData("OST_Furniture", false, true, "family")]
        [InlineData("OST_PlumbingFixtures", false, true, "family")]
        [InlineData("OST_CurtainWallPanels", false, true, "curtain_panel")]
        [InlineData("OST_PipeCurves", false, false, "pipe")]
        [InlineData("OST_StructuralFoundation", false, false, "foundation")]
        [InlineData("OST_Grids", false, false, null)]
        [InlineData("OST_Levels", false, false, null)]
        public void PrimaryKind_IsAsBefore_ForTheOldCategories(string ost, bool curtain, bool family, string? expected)
        {
            var facts = new ElementFacts { RevitCategory = ost, IsWall = ost == "OST_Walls", IsCurtainWall = curtain, IsModelFamily = family };
            Assert.Equal(expected, ElementCatalog.Default.PrimaryOf(facts)?.Name);
        }

        [Fact]
        public void FindFamily_StillIncludesFurniture_AndFurnitureIsAlsoItsOwnCategory()
        {
            FakeElement chair = _h.Revit.AddElement("Furniture", "Chair: A", 1, new XY(0, 0));
            chair.Params["Mark"] = new FakeParam(ParameterKind.Text, false, null);
            Assert.Equal(1, _h.Ok(BulkTools.FindElements, "{\"category\":\"family\"}")["total"].AsInt64);
            Assert.Equal(1, _h.Ok(BulkTools.FindElements, "{\"category\":\"furniture\"}")["total"].AsInt64);
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":[" + chair.Id + "],\"prefix\":\"F\"}");
            Assert.Equal("F1", chair.Params["Mark"].Value);
        }

        [Fact]
        public void Columns_FindIncludesStructural_AndStructuralColumnsIsASubset()
        {
            _h.Revit.AddElement("Columns", "Col: A", 1, new XY(0, 0));
            _h.Revit.AddElement("Structural Columns", "SCol: A", 1, new XY(_h.Revit.Mm(1000), 0));
            Assert.Equal(2, _h.Ok(BulkTools.FindElements, "{\"category\":\"column\"}")["total"].AsInt64);
            Assert.Equal(1, _h.Ok(BulkTools.FindElements, "{\"category\":\"structural_column\"}")["total"].AsInt64);
            Assert.Equal(1, _h.Ok(ToolNames.ListElements, "{\"category\":\"architectural_column\"}")["total"].AsInt64);
        }
    }
}
