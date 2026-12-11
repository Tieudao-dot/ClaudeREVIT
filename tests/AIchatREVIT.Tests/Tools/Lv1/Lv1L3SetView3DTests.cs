using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>Đợt LV1, luồng L3: <c>set_view_3d</c> trên Revit giả (có nhà 24 × 18 m, hai tầng 0 và 4 000 mm).</summary>
    public sealed class Lv1L3SetView3DTests : IDisposable
    {
        private const double K = FakeUnits.Length;
        private readonly ToolHarness _h = new ToolHarness();

        public Lv1L3SetView3DTests()
        {
            _h.Revit.Nc3SeedTemplateViews();
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[[0,0],[24000,0],[24000,18000],[0,18000]]}}");
            _h.Revit.Committed.Clear();
            _undoBase = _h.Revit.UndoSteps;
        }

        private readonly int _undoBase;

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeElement View(string name) => _h.Revit.Nc3Views().First(v => v.Name == name);

        private JsonValue Set(string json) => _h.Ok(View3DTools.SetView3D, json);

        [Fact]
        public void Catalog_IsAWriteCommand_NotDestructive_WithNoWayToSkipTheGate()
        {
            ToolSpec spec = ToolCatalog.CreateAll().Single(t => t.Name == View3DTools.SetView3D);
            Assert.True(spec.Writes);
            Assert.False(spec.Destructive);
            Assert.Equal("Chỉnh view 3D", spec.Title);
            string[] names = spec.Schema.Properties.Select(p => p.Name).ToArray();
            Assert.DoesNotContain(names, n => System.Text.RegularExpressions.Regex.IsMatch(n, "confirm|force|skip|consent|ask|allow", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            Assert.Equal(ToolLimits.MaxAnglesPerImageCall, 4);
            Assert.Equal(0, spec.Schema.Properties.Count(p => p.IsRequired));
        }

        [Fact]
        public void Create_IsoNe_MakesANewViewAimedAtTheModel_InOneUndoStep()
        {
            JsonValue result = Set("{\"create\":true,\"name\":\"Phoi canh ĐB\",\"preset\":\"iso_ne\"}");

            Assert.Equal(true, result["created"].AsBoolean);
            Assert.Equal("Phoi canh ĐB", result["name"].AsString);
            Assert.Equal("isometric", result["projection"].AsString);
            Assert.Equal("iso_ne", result["preset"].AsString);
            Assert.Equal(false, result["section_box"].AsBoolean);
            Assert.Equal(new[] { "AIchatREVIT: set_view_3d" }, _h.Revit.Committed);
            Assert.Equal(_undoBase + 1, _h.Revit.UndoSteps);

            FakeElement view = View("Phoi canh ĐB");
            Vec3 forward = _h.Revit.Lv1L3Forward(view)!.Value;
            Assert.True(forward.X < 0 && forward.Y < 0 && forward.Z < 0);
            Vec3 eye = _h.Revit.Lv1L3Eye(view)!.Value;
            Assert.True(eye.X > 12000 * K && eye.Y > 9000 * K); // phía Đông Bắc của tâm nhà
            JsonValue eyeMm = result["eye_mm"];
            Assert.Equal(eye.X / K, eyeMm[0].AsDouble!.Value, 0);
        }

        [Theory]
        [InlineData("iso_ne")]
        [InlineData("iso_se")]
        [InlineData("iso_sw")]
        [InlineData("iso_nw")]
        [InlineData("top")]
        [InlineData("front")]
        [InlineData("back")]
        [InlineData("left")]
        [InlineData("right")]
        public void EveryPreset_Works(string preset)
        {
            JsonValue result = Set("{\"create\":true,\"preset\":\"" + preset + "\"}");
            Assert.Equal(preset, result["preset"].AsString);
            Vec3 forward = _h.Revit.Lv1L3Forward(View(result["name"].AsString!))!.Value;
            Assert.Equal(View3DAngles.ForwardOf(View3DAngles.Parse(preset)).X, forward.X, 6);
            Assert.Equal(View3DAngles.ForwardOf(View3DAngles.Parse(preset)).Z, forward.Z, 6);
        }

        [Fact]
        public void FourCorners_AreFourDifferentCameras()
        {
            var seen = new HashSet<string>();
            foreach (string corner in new[] { "iso_ne", "iso_se", "iso_sw", "iso_nw" })
            {
                JsonValue r = Set("{\"create\":true,\"preset\":\"" + corner + "\"}");
                Vec3 f = _h.Revit.Lv1L3Forward(View(r["name"].AsString!))!.Value;
                seen.Add(Math.Sign(f.X) + "," + Math.Sign(f.Y));
            }

            Assert.Equal(4, seen.Count);
            Assert.Equal(4, _h.Revit.Committed.Count);
        }

        [Fact]
        public void Perspective_CreatesAPerspectiveView_FromEyeInMmToTarget()
        {
            JsonValue result = Set("{\"create\":true,\"perspective\":{\"eye\":[12000,-25000,1700],\"target\":[12000,9000,1700]}}");
            Assert.Equal("perspective", result["projection"].AsString);
            FakeElement view = View(result["name"].AsString!);
            Assert.Equal(true, view.Extra["lv1l3.persp"]);
            Vec3 eye = _h.Revit.Lv1L3Eye(view)!.Value;
            Assert.Equal(12000 * K, eye.X, 9);
            Assert.Equal(-25000 * K, eye.Y, 9);
            Assert.Equal(1700 * K, eye.Z, 9);
            Vec3 forward = _h.Revit.Lv1L3Forward(view)!.Value;
            Assert.Equal(1, forward.Y, 9);
            Assert.Equal(new[] { 12000.0, -25000.0, 1700.0 }, result["eye_mm"].Items.Select(v => v.AsDouble!.Value));
        }

        [Fact]
        public void Perspective_ChangesTheCameraOfAnIsometricView_AndSaysItStaysIsometric()
        {
            _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "Iso co san");
            JsonValue result = Set("{\"view\":\"Iso co san\",\"perspective\":{\"eye\":[0,-9000,2000],\"target\":[0,0,2000]}}");
            Assert.Equal("isometric", result["projection"].AsString);
            Assert.Contains("isometric", result["skipped"][0].AsString);
            Assert.Equal(false, result["created"].AsBoolean);
        }

        [Fact]
        public void SectionBox_ByLevel_UsesTheModelFootprintPlusMargin_AndTheLevelHeights()
        {
            JsonValue result = Set("{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\"]}}");
            ViewBox3 box = _h.Revit.Lv1L3SectionBox(View(result["name"].AsString!))!;
            Assert.Equal(0, box.Min.Z, 9);
            Assert.Equal(4000 * K, box.Max.Z, 9); // một tầng: tới tầng trên liền kề
            Assert.Equal(-ToolDefaults.SectionMarginMm * K, box.Min.X, 9);
            Assert.Equal((24000 + ToolDefaults.SectionMarginMm) * K, box.Max.X, 9);
            Assert.Equal(new[] { -ToolDefaults.SectionMarginMm, -ToolDefaults.SectionMarginMm, 0 }, result["section_box"]["min_mm"].Items.Select(v => v.AsDouble!.Value));
            Assert.Equal(4000, result["section_box"]["max_mm"][2].AsDouble);

            JsonValue both = Set("{\"create\":true,\"section_box\":{\"levels\":[\"Level 2\",\"Level 1\"],\"margin_mm\":0}}");
            ViewBox3 two = _h.Revit.Lv1L3SectionBox(View(both["name"].AsString!))!;
            Assert.Equal(0, two.Min.Z, 9);
            Assert.Equal(4000 * K, two.Max.Z, 9);
            Assert.Equal(0, two.Min.X, 9);
        }

        [Fact]
        public void SectionBox_TopLevel_HasNoLevelAbove_SoItUsesTheDefaultWallHeight()
        {
            JsonValue result = Set("{\"create\":true,\"section_box\":{\"levels\":[\"Level 2\"]}}");
            Assert.Equal(4000 + ToolDefaults.WallHeightMm, result["section_box"]["max_mm"][2].AsDouble);
        }

        [Fact]
        public void SectionBox_ByElements_GrowsAllAroundTheirBox()
        {
            long wall = _h.Revit.Elements.First(e => e.Category == "Walls").Id; // tường dọc trục X, cao 4 000
            JsonValue result = Set("{\"create\":true,\"section_box\":{\"element_ids\":[" + wall + "],\"margin_mm\":100}}");
            ViewBox3 box = _h.Revit.Lv1L3SectionBox(View(result["name"].AsString!))!;
            Assert.Equal(-100 * K, box.Min.Z, 9);
            Assert.Equal(4100 * K, box.Max.Z, 9);
            Assert.Equal(-100 * K, box.Min.X, 9);
            Assert.Equal(24100 * K, box.Max.X, 9);
        }

        [Fact]
        public void SectionBox_ByCorners_IsTakenAsGiven_AndOffSwitchesItOff()
        {
            JsonValue made = Set("{\"create\":true,\"name\":\"Hop\",\"section_box\":{\"min\":[1000,2000,0],\"max\":[9000,8000,3500]}}");
            ViewBox3 box = _h.Revit.Lv1L3SectionBox(View("Hop"))!;
            Assert.Equal(new Vec3(1000 * K, 2000 * K, 0), box.Min);
            Assert.Equal(3500 * K, box.Max.Z, 9);
            Assert.True(made["section_box"]["max_mm"].HasValue);

            JsonValue off = Set("{\"view\":\"Hop\",\"section_box_off\":true}");
            Assert.Equal(false, off["section_box"].AsBoolean);
            Assert.Null(_h.Revit.Lv1L3SectionBox(View("Hop")));
        }

        [Fact]
        public void SectionBox_Mistakes_AreRefusedWithoutChangingAnything()
        {
            string before = _h.Revit.Fingerprint();
            Assert.Contains("exactly one", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\"],\"min\":[0,0,0],\"max\":[1,1,1]}}"));
            Assert.Contains("exactly one", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"margin_mm\":10}}"));
            Assert.Contains("together", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"min\":[0,0,0]}}"));
            Assert.Contains("flat", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"min\":[0,0,0],\"max\":[5000,5000,0]}}"));
            Assert.Contains("Level 9", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"levels\":[\"Level 9\"]}}"));
            Assert.Contains("section_box or section_box_off", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\"]},\"section_box_off\":true}"));
            Assert.Contains("no 3D shape", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"section_box\":{\"element_ids\":[" + View("Level 1").Id + "]}}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Hide_RoofsAndCeilings_AndUnhideRestores()
        {
            Set("{\"create\":true,\"name\":\"Nhin vao trong\",\"hide\":[\"roofs\",\"ceilings\"],\"style\":\"hidden_line\"}");
            Assert.Equal(new[] { "ceilings", "roofs" }, _h.Revit.Lv1L3HiddenOf(View("Nhin vao trong")).OrderBy(x => x));
            Assert.Equal("hidden_line", View("Nhin vao trong").Extra["lv1l3.style"]);

            JsonValue back = Set("{\"view\":\"Nhin vao trong\",\"unhide\":[\"roofs\"],\"hide\":[\"floors\"]}");
            Assert.Equal(new[] { "ceilings", "floors" }, _h.Revit.Lv1L3HiddenOf(View("Nhin vao trong")).OrderBy(x => x));
            Assert.Equal(new[] { "floors" }, back["hidden"].Items.Select(v => v.AsString));
            Assert.Equal(new[] { "roofs" }, back["unhidden"].Items.Select(v => v.AsString));
        }

        [Fact]
        public void Hide_InAViewTemplateControlledView_IsSkippedWithAReason_NotAnError()
        {
            FakeElement locked = _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "Co view template");
            locked.Extra["lv1l3.template"] = true;
            JsonValue result = Set("{\"view\":\"Co view template\",\"hide\":[\"roofs\"],\"preset\":\"top\"}");
            Assert.Empty(result["hidden"].Items);
            Assert.Contains("roofs", result["skipped"][0].AsString);
            Assert.NotNull(_h.Revit.Lv1L3Forward(locked)); // phần còn lại vẫn làm
        }

        [Fact]
        public void ExistingView_ByNameOrId_IsChangedInPlace_AndAWrongKindIsRefused()
        {
            FakeElement existing = _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "{3D}");
            JsonValue byName = Set("{\"view\":\"{3d}\",\"preset\":\"top\"}");
            Assert.Equal(existing.Id, byName["view_id"].AsInt64);
            Assert.Equal(false, byName["created"].AsBoolean);
            JsonValue byId = Set("{\"view_id\":" + existing.Id + ",\"preset\":\"front\"}");
            Assert.Equal(existing.Id, byId["view_id"].AsInt64);
            Assert.Equal(1, _h.Revit.Lv1L3Forward(existing)!.Value.Y, 9);

            Assert.Contains("3D view", _h.Fail(View3DTools.SetView3D, "{\"view\":\"Level 1\",\"preset\":\"top\"}"));
            Assert.Contains("view_id", _h.Fail(View3DTools.SetView3D, "{\"view_id\":" + View("Level 1").Id + ",\"preset\":\"top\"}"));
            Assert.Contains("3D view", _h.Fail(View3DTools.SetView3D, "{\"view\":\"Khong co\",\"preset\":\"top\"}"));
        }

        [Fact]
        public void ALockedView_IsRefused_AndNothingChanges()
        {
            FakeElement locked = _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "Khoa");
            locked.Extra["lv1l3.locked"] = true;
            string before = _h.Revit.Fingerprint();
            Assert.Contains("locked", _h.Fail(View3DTools.SetView3D, "{\"view\":\"Khoa\",\"preset\":\"top\"}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void BadCombinations_AreRefusedBeforeAnything_IsAskedOrChanged()
        {
            string before = _h.Revit.Fingerprint();
            Assert.Contains("create:true for a new one", _h.Fail(View3DTools.SetView3D, "{\"preset\":\"top\"}"));
            Assert.Contains("do not also give", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"view\":\"x\"}"));
            Assert.Contains("only used with create", _h.Fail(View3DTools.SetView3D, "{\"view\":\"x\",\"name\":\"y\"}"));
            Assert.Contains("not both", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"preset\":\"top\",\"perspective\":{\"eye\":[0,0,0],\"target\":[0,0,9000]}}"));
            Assert.Contains("both hide and unhide", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"hide\":[\"roofs\"],\"unhide\":[\"roofs\"]}"));
            Assert.Contains("closer than", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"perspective\":{\"eye\":[0,0,0],\"target\":[0,0,50]}}"));
            Assert.Contains("Invalid arguments", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"preset\":\"iso_up\"}"));
            Assert.Contains("Invalid arguments", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"hide\":[\"roofs\",\"cats\"]}"));
            Assert.Contains("Invalid arguments", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"perspective\":{\"eye\":[0,0],\"target\":[0,0,9000]}}"));
            Assert.Contains("Invalid arguments", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"style\":\"neon\"}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void NewName_MustBeFree_AndAnEmptyModelCannotBeAimedAt()
        {
            _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "Da co");
            Assert.Contains("already exists", _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"name\":\"da CO\"}"));

            using (var empty = new ToolHarness())
            {
                string text = empty.Fail(View3DTools.SetView3D, "{\"create\":true,\"preset\":\"iso_ne\"}");
                Assert.Contains("nothing to aim the view at", text);
                Assert.Empty(empty.Revit.Committed);
                // Phối cảnh theo mắt / đích không cần mô hình.
                empty.Ok(View3DTools.SetView3D, "{\"create\":true,\"perspective\":{\"eye\":[0,-9000,1700],\"target\":[0,0,1700]}}");
                Assert.Single(empty.Revit.Committed);
            }
        }

        [Fact]
        public void TheCommand_GoesThroughTheSafetyGate_AsOneChangedElement()
        {
            using (var harness = new ToolHarness())
            {
                harness.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[5000,0]}]}");
                harness.Confirmation.Asked.Clear();
                FakeElement existing = harness.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "Gate");
                harness.Ok(View3DTools.SetView3D, "{\"view\":\"Gate\",\"preset\":\"iso_se\"}");
                Assert.Equal("AIchatREVIT: set_view_3d", harness.Revit.Committed.Last());
                Assert.Empty(harness.Confirmation.Asked); // một phần tử: dưới ngưỡng hỏi lại
                Assert.NotNull(harness.Revit.Lv1L3Forward(existing));
            }

        }

        [Fact]
        public void DocumentProblems_RefuseTheWrite()
        {
            _h.Revit.Problem = ToolErrors.ReadOnlyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            string text = _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"preset\":\"top\"}");
            Assert.Contains("read-only", text, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ARevitFailureInTheMiddle_RollsBackTheWholeCommand()
        {
            _h.Revit.FailAtWrite = 1;
            string before = _h.Revit.Fingerprint();
            _h.Fail(View3DTools.SetView3D, "{\"create\":true,\"preset\":\"top\"}");
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }
    }
}
