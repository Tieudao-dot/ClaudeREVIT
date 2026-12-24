using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>
    /// Lỗi dùng thử S10 (<c>create_stairs railings:false</c> vẫn có lan can) và S11 (<c>create_material</c> không nhận "Solid fill").
    /// Revit 2024 thật tự dựng 2 lan can cho cầu thang tạo qua API: Revit giả làm thế bằng <c>Nc2RailingsPerStairs = 2</c>.
    /// </summary>
    public sealed partial class FbS10S11Tests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        private FakeRevit R => _h.Revit;

        public void Dispose() => _h.Dispose();

        private static string Stairs(int x, string more = "") =>
            "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[" + x + ",3000],\"direction_deg\":90" + more + "}";

        private const string NoRailings = ",\"railings\":false";

        private long[] RailingIds() => R.ElementsOf("Railings").Select(e => e.Id).OrderBy(i => i).ToArray();

        // ======================= S10 =======================

        [Fact]
        public void S10_RailingsFalse_RemovesOnlyTheRailingsOfTheNewStairs_OneUndoStep_NoQuestion()
        {
            R.Nc2RailingsPerStairs = 2;
            _h.Ok(StairsTools.CreateStairs, Stairs(2000)); // cầu thang khác, giữ lan can của nó
            FakeElement alone = R.AddElement("Railings", "Railing: đứng riêng", 1, new XY(9000, 0), new XY(9000, 3000));
            long[] before = RailingIds();
            Assert.Equal(3, before.Length);
            string model = R.Fingerprint();
            int steps = R.Committed.Count;

            JsonValue result = _h.Ok(StairsTools.CreateStairs, Stairs(9000, NoRailings));

            Assert.Equal(before, RailingIds());
            Assert.NotNull(R.Find(alone.Id));
            Assert.Equal(0, result["railings"].AsInt64);
            Assert.Equal(2, result["railings_removed"].AsInt64);
            Assert.False(result["railings_note"].HasValue);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(steps + 1, R.Committed.Count);
            Assert.Equal(ToolNames.TransactionName(StairsTools.CreateStairs), R.Undo());
            Assert.Equal(model, R.Fingerprint());
        }

        [Theory]
        [InlineData("")]
        [InlineData(",\"railings\":true")]
        public void S10_RailingsTrueOrOmitted_KeepsWhatRevitMade(string more)
        {
            R.Nc2RailingsPerStairs = 2;
            JsonValue result = _h.Ok(StairsTools.CreateStairs, Stairs(2000, more));
            Assert.Equal(2, result["railings"].AsInt64);
            Assert.Equal(2, RailingIds().Length);
            Assert.False(result["railings_removed"].HasValue);
        }

        [Fact]
        public void S10_ThroughLevels_AlsoHaveNoRailings()
        {
            R.Nc2RailingsPerStairs = 2;
            R.Levels.Add(new LevelInfo(3, "Level 3", R.Mm(8000)));
            JsonValue result = _h.Ok(StairsTools.CreateStairs, Stairs(2000, NoRailings + ",\"through_levels\":[\"Level 3\"]"));
            Assert.Empty(RailingIds());
            Assert.Equal(2, result["railings_removed"].AsInt64);
            Assert.Equal(1, result["levels_connected"].AsInt64);
        }

        [Fact]
        public void S10_InsideRunSteps_StillOneUndoStep()
        {
            R.Nc2RailingsPerStairs = 2;
            string model = R.Fingerprint();
            JsonValue result = _h.Ok(RunStepsTools.RunSteps, "{\"steps\":[{\"tool\":\"create_stairs\",\"args\":" + Stairs(2000, NoRailings)
                + "},{\"tool\":\"create_stairs\",\"args\":" + Stairs(9000, NoRailings) + "}]}");
            Assert.Equal(2, result["steps_run"].AsInt64);
            Assert.Empty(RailingIds());
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(ToolNames.TransactionName(RunStepsTools.RunSteps), R.Undo());
            Assert.Equal(model, R.Fingerprint());
        }

        [Fact]
        public void S10_ARailingThatExistedBefore_IsNeverRemoved_EvenIfRevitListsItForTheNewStairs()
        {
            R.Nc2RailingsPerStairs = 2;
            FakeElement old = R.AddElement("Railings", "Railing: có sẵn", 1);
            R.FbAlsoAssociated.Add(old.Id);
            JsonValue result = _h.Ok(StairsTools.CreateStairs, Stairs(2000, NoRailings));
            Assert.Equal(new[] { old.Id }, RailingIds());
            Assert.Equal(2, result["railings_removed"].AsInt64);
        }

        [Fact]
        public void S10_Plan_KeepsOnlyRailingsThatAreBothOnTheNewStairs_AndNew()
        {
            Assert.Equal(new long[] { 7, 8 }, StairsRailingCleanup.Plan(new long[] { 5, 7, 8, 7 }, new HashSet<long> { 5, 6 }));
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void S10_WhenTheyCannotBeRemovedInTheSameStep_TheStairsAreKept_AndTheResultSaysSo(bool noGroup, bool fails)
        {
            R.Nc2RailingsPerStairs = 2;
            R.FbStairsNoGroup = noGroup;
            R.FbRailingRemovalFails = fails;
            JsonValue result = _h.Ok(StairsTools.CreateStairs, Stairs(2000, NoRailings));
            Assert.Single(R.ElementsOf("Stairs"));
            Assert.Equal(2, result["railings"].AsInt64);
            Assert.False(result["railings_removed"].HasValue);
            Assert.Contains("could not be removed", result["railings_note"].AsString);
            Assert.Single(R.Committed);
        }

        [Fact]
        public void S10_SpiralAndSketchedStairs_HaveNoRailingsParameter()
        {
            foreach (ToolSpec tool in ToolCatalog.CreateAll().Where(t => t.Name.EndsWith("_stairs", StringComparison.Ordinal)))
            {
                Assert.Equal(tool.Name == StairsTools.CreateStairs, tool.Schema.ToJson()["properties"]["railings"].HasValue);
            }
        }

        // ======================= S11 =======================

        [Theory]
        [InlineData("<Solid fill>")]
        [InlineData("<solid FILL>")]
        [InlineData("Solid fill")]
        [InlineData("solid")]
        public void S11_SolidFill_IsAccepted_InEitherSpelling(string name)
        {
            _h.Ok(TypeMaterialTools.CreateMaterial, "{\"name\":\"Mau\",\"surface_pattern\":\"" + name + "\",\"cut_pattern\":\"" + name + "\"}");
        }

        [Fact]
        public void S11_Patterns_ExactNameWins_ThenBrackets_ThenTheSolidFlag()
        {
            var patterns = new[]
            {
                new FillPatternName(1, "Solid fill", false, false),
                new FillPatternName(2, "<Solid fill>", true, true),
                new FillPatternName(3, "<Đặc>", true, true), // bản Revit ngôn ngữ khác
                new FillPatternName(4, "Gạch", true, false),
            };
            Assert.Equal(1, FillPatternNames.Find(patterns, "solid fill")!.Id);
            Assert.Equal(2, FillPatternNames.Find(patterns, "<solid fill>")!.Id);
            Assert.Equal(3, FillPatternNames.Find(patterns, "Đặc")!.Id);
            Assert.Equal(3, FillPatternNames.Find(patterns.Skip(2), "Solid fill")!.Id);
            Assert.Equal(4, FillPatternNames.Find(patterns, "<gạch>")!.Id);
            Assert.Null(FillPatternNames.Find(patterns, "Solid fills"));
        }

        [Fact]
        public void S11_TheRevitWriter_ChoosesThePattern_WithTheSharedRule()
        {
            string code = StaticSources.Of("AIchatREVIT.Tools").Single(f => f.Rel.EndsWith("/RevitWriter.Lv1L1.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("fill.IsSolidFill", code);
            Assert.Contains("FillPatternNames.Find(patterns, name)", code);
            Assert.DoesNotContain("GetFillPatternElementByName(", code);
        }

        // ======================= S1 (cách sửa thử, chưa chứng minh trên Revit thật) =======================

        [Fact]
        public void S1_TheModelCurveArray_IsCreatedBeforeTheRoofCall()
        {
            // Chỉ canh mã: lỗi "Value cannot be null" không dựng lại được trên Revit giả.
            string code = StaticSources.Of("AIchatREVIT.Tools").Single(f => f.Rel.EndsWith("/RevitWriter.Nc2.cs", StringComparison.Ordinal)).Code;
            Assert.Matches(@"var modelCurves = new ModelCurveArray\(\);\s*FootPrintRoof roof = _doc\.Create\.NewFootPrintRoof\(footprint, level, type, out modelCurves\);", code);
        }

        [Fact]
        public void S11_AnUnknownPattern_IsStillRefused()
        {
            string error = _h.Fail(TypeMaterialTools.CreateMaterial, "{\"name\":\"Mau\",\"surface_pattern\":\"Solid fills\"}");
            Assert.Contains("Solid fills", error);
        }
    }
}
