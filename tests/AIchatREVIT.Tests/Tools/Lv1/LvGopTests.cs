using System;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Bước gộp đợt LV1 (11/12/2026): các việc nối giữa các luồng. Ảnh nhiều góc (số ảnh trong thẻ hỏi, tài liệu chỉ đọc báo lỗi trước khi hỏi, hộp cắt đảo góc),
    /// cao độ hình học thay hiệu <c>Level.Elevation</c>, lệnh L2 trong <c>run_steps</c>, lời dặn Claude về <c>run_steps</c>.
    /// </summary>
    public sealed class LvGopTests
    {
        private const string FourAngles = "{\"angles\":[\"iso_ne\",\"iso_se\",\"iso_sw\",\"iso_nw\"],\"max_size_px\":512}";

        private const string House = "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[[0,0],[24000,0],[24000,18000],[0,18000]]}}";

        // ---------------------------------------------------------------- 1. ảnh nhiều góc

        [Fact]
        public void Angles_AskedOnce_WithTheNumberOfPictures_AndTheCardSaysIt()
        {
            using (var r = new Nc6Rig())
            {
                r.H.Ok(ToolNames.CreateWalls, House);
                r.Ok(FourAngles);
                ImageConsentRequest asked = Assert.Single(r.Consent.Asked);
                Assert.Equal(4, asked.ImageCount);

                string instruction = ImageConsentTexts.Instruction(asked.ViewName, asked.ImageCount);
                Assert.Contains("4 ảnh", instruction);
                Assert.Contains("4 ảnh", ImageConsentTexts.Content(asked.PixelSize, asked.ImageCount));
                Assert.Contains("512", ImageConsentTexts.Content(asked.PixelSize, asked.ImageCount));
            }
        }

        [Fact]
        public void SingleView_StillAsksForOnePicture_WithTheNewWording()
        {
            var request = new ImageConsentRequest("Level 1", 1024);
            Assert.Equal(1, request.ImageCount);
            Assert.Equal(1, new ImageConsentRequest("Level 1", 1024, 0).ImageCount); // 0 hay âm coi là 1
            Assert.Equal("AIchatREVIT muốn xem ảnh của view «Level 1» để phân tích. Cho phép gửi ảnh này?", ImageConsentTexts.Instruction("Level 1"));
            Assert.Equal("AIchatREVIT muốn xem 4 ảnh của view «Level 1» để phân tích. Cho phép gửi 4 ảnh này?", ImageConsentTexts.Instruction("Level 1", 4));
            Assert.StartsWith("Ảnh (cạnh dài 1024 điểm ảnh)", ImageConsentTexts.Content(1024));
        }

        [Theory]
        [InlineData("The active Revit document is read-only, so it cannot be changed. Ask the user to open an editable copy.")]
        [InlineData("Another Transaction is open.")]
        public void Angles_OnAReadOnlyDocument_FailBeforeAnyQuestion(string problem)
        {
            using (var r = new Nc6Rig())
            {
                r.H.Ok(ToolNames.CreateWalls, House);
                r.H.Revit.Problem = problem;
                r.H.Revit.ProblemOnlyForWrite = true; // lệnh đọc vẫn chạy; ghi (cả Transaction tạm của từng góc) bị chặn
                string error = r.Fail(FourAngles);
                Assert.Contains(problem, error);
                Assert.Contains("Nothing was sent", error);
                Assert.Empty(r.Consent.Asked); // không hỏi rồi mới báo lỗi
                Assert.Equal(0, r.Policy.ImagesThisTurn);
                Assert.Empty(r.TempLeft());
            }
        }

        [Fact]
        public void SingleViewPicture_OnAReadOnlyDocument_StillWorks()
        {
            using (var r = new Nc6Rig())
            {
                r.H.Revit.Problem = "The active Revit document is read-only, so it cannot be changed. Ask the user to open an editable copy.";
                r.H.Revit.ProblemOnlyForWrite = true;
                r.Ok("{}");
                Assert.Single(r.Consent.Asked);
            }
        }

        [Theory]
        [InlineData("[9000,8000,3500]", "[1000,2000,0]")]
        [InlineData("[0,0,0]", "[5000,5000,-1]")]
        [InlineData("[0,5001,0]", "[5000,5000,3000]")]
        public void SectionBox_WithMinGreaterThanMaxOnAnyAxis_IsRefused(string min, string max)
        {
            using (var h = new ToolHarness())
            {
                string before = h.Revit.Fingerprint();
                string error = h.Fail("set_view_3d", "{\"create\":true,\"name\":\"Nguoc\",\"section_box\":{\"min\":" + min + ",\"max\":" + max + "}}");
                Assert.Contains("lower corner", error);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void SectionBox_WithMinNotGreaterThanMax_IsStillAccepted()
        {
            using (var h = new ToolHarness())
            {
                h.Ok("set_view_3d", "{\"create\":true,\"name\":\"Dung\",\"section_box\":{\"min\":[1000,2000,0],\"max\":[9000,8000,3500]}}");
            }
        }

        // ---------------------------------------------------------------- 4. cao độ hình học

        /// <summary>
        /// A: Elevation 0 / hình học 0; C: Elevation 3000 / hình học 5000; B: Elevation 1000 / hình học 9000. Theo Elevation thứ tự là A, B, C;
        /// theo cao độ hình học thật là A, C, B.
        /// </summary>
        private static void MixedLevels(ToolHarness h)
        {
            h.Revit.Levels.Clear();
            h.Revit.Levels.Add(new LevelInfo(1, "A", 0));
            h.Revit.Levels.Add(new LevelInfo(2, "B", h.Revit.Mm(1000)) { ProjectElevation = h.Revit.Mm(9000) });
            h.Revit.Levels.Add(new LevelInfo(3, "C", h.Revit.Mm(3000)) { ProjectElevation = h.Revit.Mm(5000) });
        }

        [Fact]
        public void ListLevels_SortsByTheGeometricElevation_AndHeightToNextIsTheRealGap()
        {
            using (var h = new ToolHarness())
            {
                MixedLevels(h);
                JsonValue levels = h.Ok(ToolNames.ListLevels, "{}")["levels"];
                Assert.Equal(new[] { "A", "C", "B" }, levels.Items.Select(l => l["name"].AsString));
                Assert.Equal(5000, levels.Items.ElementAt(0)["height_to_next_mm"].AsDouble.GetValueOrDefault(), 3); // A → C theo hình học
                Assert.Equal(4000, levels.Items.ElementAt(1)["height_to_next_mm"].AsDouble.GetValueOrDefault(), 3); // C → B
            }
        }

        [Fact]
        public void Walls_WithoutHeight_RiseToTheNextLevelByGeometricElevation()
        {
            using (var h = new ToolHarness())
            {
                // Tầng 2 thuộc loại tầng đo từ gốc khác: Elevation 4000, hình học 5500. Tường tầng 1 lên tầng 2 cao 5500 mm, không phải 4000.
                h.Revit.Levels[1] = new LevelInfo(2, "Level 2", h.Revit.Mm(4000)) { ProjectElevation = h.Revit.Mm(5500) };
                JsonValue result = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}");
                                Assert.Equal(5500, result["top_z_mm"].AsDouble.GetValueOrDefault(), 3);
                Assert.Equal("Level 2", result["top_level"].AsString);
            }
        }

        [Fact]
        public void Stairs_RefuseATopLevelThatIsLowerByGeometry_EvenWhenItsElevationLooksHigher()
        {
            using (var h = new ToolHarness())
            {
                MixedLevels(h);
                // C có Elevation 3000 (> B 1000) nhưng cao độ hình học 5000 (< B 9000): đỉnh thấp hơn chân thật.
                string error = h.Fail(StairsTools.CreateStairs, "{\"base_level\":\"B\",\"top_level\":\"C\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":90}");
                Assert.Contains("not above", error);
            }
        }

        [Fact]
        public void Stairs_AcceptATopLevelThatIsHigherByGeometry_EvenWhenItsElevationLooksLower()
        {
            using (var h = new ToolHarness())
            {
                MixedLevels(h);
                string result = h.Call(StairsTools.CreateStairs, "{\"base_level\":\"C\",\"top_level\":\"B\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"direction_deg\":90,\"railings\":false}").Text;
                Assert.DoesNotContain("not above", result);
            }
        }

        [Fact]
        public void Openings_UseTheGeometricElevationToOrderTheLevels()
        {
            using (var h = new ToolHarness())
            {
                MixedLevels(h);
                string error = h.Fail("create_openings", "{\"openings\":[{\"kind\":\"shaft\",\"base_level\":\"B\",\"top_level\":\"C\",\"boundary\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":0},{\"x_mm\":1000,\"y_mm\":1000},{\"x_mm\":0,\"y_mm\":1000}]}]}");
                Assert.Contains("must be above", error);
            }
        }

        [Fact]
        public void NoToolCoreCodeComparesLevelElevations_OnlyDisplaysThem()
        {
            // Mọi so sánh / sắp xếp / hiệu giữa các tầng dùng ProjectElevation; Level.Elevation (LevelInfo.Elevation) chỉ để hiện cho khách và để tạo tầng.
            string root = RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core");
            var pattern = new System.Text.RegularExpressions.Regex(@"\b[a-z]\w*\.Elevation\b\s*(<=|>=|<|>|-\s|\+\s)|(<=|>=|<|>)\s*\w+\.Elevation\b|OrderBy\(\w+ => \w+\.Elevation\)");
            var offenders = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => File.ReadAllLines(f).Select((line, i) => new { File = Path.GetFileName(f), Line = line, No = i + 1 }))
                .Where(x => !x.Line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .Where(x => !x.Line.Contains("import.Elevation")) // cao độ của bản CAD nhập, không phải của tầng
                .Where(x => pattern.IsMatch(x.Line))
                .Select(x => x.File + ":" + x.No + ": " + x.Line.Trim())
                .ToList();
            Assert.True(offenders.Count == 0, "còn so sánh / sắp xếp bằng Level.Elevation (dùng ProjectElevation):\n" + string.Join("\n", offenders));
        }

        // ---------------------------------------------------------------- 5, 7. run_steps

        [Fact]
        public void ClaudeRules_TellClaudeToUseRunSteps()
        {
            string rules = AIchatREVIT.Agent.RevitRules.Text;
            Assert.Contains("run_steps", rules);
            Assert.Contains("one undo step", rules);
            Assert.Contains("create_room_layout", rules);
        }

        [Fact]
        public void RunSteps_AcceptsTheThreeL2CreationCommands_AsCreateSteps()
        {
            foreach (string tool in new[] { "create_room_layout", "place_openings_by_room", "create_ceiling" })
            {
                Assert.True(RunStepsCatalog.TryGet(tool, out StepRule rule), tool);
                Assert.Equal(StepKind.Create, rule.Kind);
                Assert.False(string.IsNullOrEmpty(rule.PlanLabel));
            }
        }

        [Fact]
        public void RunSteps_NeverAllowsItself_OrAReadCommand()
        {
            Assert.DoesNotContain("run_steps", RunStepsCatalog.AllowedTools);
            string[] reads = ToolCatalog.CreateAll().Where(t => !t.Writes).Select(t => t.Name).ToArray();
            Assert.Empty(RunStepsCatalog.AllowedTools.Intersect(reads));
        }
    }
}
