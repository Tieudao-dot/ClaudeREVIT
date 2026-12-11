using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools.Nc6;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1
{
    /// <summary>
    /// Bước test LV1-L3 "Nhìn 3D" (agent test, 11/12/2026): thử phá những chỗ test của thread triển khai chưa chạm. Luật ảnh view không
    /// được nới (cộng dồn qua nhiều lời gọi, trộn ảnh một view với nhiều góc, "tới khi đóng Revit" không bỏ trần), view tạm luôn huỷ,
    /// hình học máy ảnh ở biên (gần cực, hộp suy biến, số bất thường), tham số xấu của <c>set_view_3d</c> / <c>inspect_element</c>,
    /// chỉ đổi view không xoá gì, view do người khác giữ.
    /// </summary>
    public sealed class LvL3TestTests : IDisposable
    {
        private const double K = FakeUnits.Length;
        private readonly Nc6Rig _r = new Nc6Rig();

        public LvL3TestTests()
        {
            _r.H.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"polyline\":{\"closed\":true,\"points\":[[0,0],[24000,0],[24000,18000],[0,18000]]}}");
            _r.H.Revit.Committed.Clear();
            _r.H.Revit.CommittedScopes.Clear();
        }

        public void Dispose() => _r.Dispose();

        private ToolHarness H => _r.H;

        private FakeElement View(string name) => H.Revit.Nc3Views().First(v => v.Name == name);

        private JsonValue Set(string json) => H.Ok(View3DTools.SetView3D, json);

        private string SetFail(string json) => H.Fail(View3DTools.SetView3D, json);

        // ---------------------------------------------------------------- luật ảnh: cộng dồn, không nới

        [Fact]
        public void SingleViewPictures_AndAngles_CountTogetherAcrossCalls_InOneTurn()
        {
            _r.Ok("{}");
            _r.Ok("{}");
            _r.Ok("{}");
            Assert.Equal(3, _r.Policy.ImagesThisTurn);
            int asked = _r.Consent.Asked.Count;

            string text = _r.Fail("{\"angles\":[\"top\",\"front\",\"back\"]}");
            Assert.Contains("only 2 picture(s) are left", text);
            Assert.Equal(asked, _r.Consent.Asked.Count); // báo lỗi trước khi hỏi
            Assert.Empty(_r.H.Revit.Lv1L3Shots);

            _r.Ok("{\"angles\":[\"top\",\"front\"]}");
            Assert.Equal(ToolLimits.MaxImagesPerTurn, _r.Policy.ImagesThisTurn);
            Assert.Contains("per chat turn", _r.Fail("{}")); // ảnh một view cũng hết
            Assert.Contains("per chat turn", _r.Fail("{\"angles\":[\"left\"]}"));
            Assert.Equal(ToolLimits.MaxImagesPerTurn, _r.Policy.ImagesThisTurn);
        }

        [Fact]
        public void UntilRevitCloses_SkipsTheQuestion_ButNotTheFivePicturesPerTurnLimit()
        {
            _r.Consent.Answer = ImageConsentAnswer.UntilRevitCloses;
            _r.Ok("{\"angles\":[\"iso_ne\",\"iso_se\",\"iso_sw\",\"iso_nw\"]}");
            Assert.Single(_r.Consent.Asked);
            _r.Ok("{\"angles\":[\"top\"]}");
            Assert.Single(_r.Consent.Asked); // lời cho phép của phiên: không hỏi lại
            Assert.Equal(5, _r.Policy.ImagesThisTurn);

            Assert.Contains("per chat turn", _r.Fail("{\"angles\":[\"back\"]}"));
            Assert.Equal(5, _r.Policy.ImagesThisTurn);
            Assert.Equal(5, _r.H.Revit.Lv1L3Shots.Count);

            _r.Policy.NewChatTurn(); // lượt chat mới: đếm lại từ 0
            Assert.Equal(4, _r.Ok("{\"angles\":[\"top\",\"front\",\"back\",\"left\"]}").Images.Count);
        }

        [Fact]
        public void ThisTime_AsksAgainOnEveryAnglesCall()
        {
            _r.Ok("{\"angles\":[\"top\"]}");
            _r.Ok("{\"angles\":[\"front\"]}");
            Assert.Equal(2, _r.Consent.Asked.Count);
            Assert.All(_r.Consent.Asked, a => Assert.StartsWith("3D: ", a.ViewName));
        }

        [Fact]
        public void TheQuestionNamesEveryAngle_NoPictureIsSentWhenTheAnswerIsNo()
        {
            _r.Consent.Answer = ImageConsentAnswer.No;
            string before = _r.H.Revit.Fingerprint();
            McpToolResult result = _r.Call(ViewImageTools.GetViewImage, "{\"angles\":[\"top\",\"front\",\"back\",\"left\"]}");
            Assert.True(result.IsError);
            Assert.Empty(result.Images);
            Assert.Null(result.Image);
            Assert.Equal("3D: top, front, back, left", _r.Consent.Asked.Single().ViewName);
            Assert.Empty(_r.H.Revit.Lv1L3Shots);
            Assert.Empty(_r.H.Revit.Committed);
            Assert.Equal(before, _r.H.Revit.Fingerprint());
            Assert.Equal(0, _r.Policy.ImagesThisTurn);
        }

        [Fact]
        public void AFailureInTheMiddle_LeavesNoViewNoTempFile_AndTheModelByteForByteTheSame()
        {
            string before = _r.H.Revit.Fingerprint();
            int views = _r.H.Revit.Nc3Views().Count;
            int undo = _r.H.Revit.UndoSteps;
            _r.H.Revit.Lv1L3FailAtShot = 2;

            McpToolResult result = _r.Ok("{\"angles\":[\"iso_ne\",\"iso_se\",\"iso_sw\"]}");
            Assert.Single(result.Images);
            Assert.Equal(1, _r.Policy.ImagesThisTurn);
            Assert.Equal(before, _r.H.Revit.Fingerprint());
            Assert.Equal(views, _r.H.Revit.Nc3Views().Count);
            Assert.Equal(undo, _r.H.Revit.UndoSteps);
            Assert.All(_r.H.Revit.CommittedScopes, s => Assert.Equal(WriteScope.ExportTemporaryTransaction, s));
            Assert.Empty(_r.TempLeft());
            Assert.Empty(_r.H.Revit.WrongThreadCalls);
        }

        [Fact]
        public void MaxSizePx_IsBoundedOnTheAnglesPath_AndPassedToEveryShot()
        {
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"top\"],\"max_size_px\":" + (ToolLimits.ViewImageMinPx - 1) + "}"));
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"top\"],\"max_size_px\":" + (ToolLimits.ViewImageMaxPx + 1) + "}"));
            Assert.Empty(_r.Consent.Asked);
            _r.Ok("{\"angles\":[\"top\",\"front\"],\"max_size_px\":" + ToolLimits.ViewImageMinPx + "}");
            Assert.All(_r.H.Revit.Lv1L3Shots, s => Assert.Equal(ToolLimits.ViewImageMinPx, s.PixelSize));
        }

        [Fact]
        public void HideInAnglesIsOnlyForThePicture_NoPersistentView_AndBadCategoriesAreRefusedBeforeAsking()
        {
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"top\"],\"hide\":[]}"));
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"top\"],\"hide\":[\"cats\"]}"));
            Assert.Contains("Invalid arguments", _r.Fail("{\"angles\":[\"top\"],\"hide\":" + ArrayOfCategories(ToolLimits.MaxHiddenCategories + 1) + "}"));
            Assert.Empty(_r.Consent.Asked);

            int views = _r.H.Revit.Nc3Views().Count;
            _r.Ok("{\"angles\":[\"top\"],\"hide\":[\"roofs\",\"roofs\",\"ceilings\"]}");
            Assert.Equal(new[] { Lv1L3Category.Roofs, Lv1L3Category.Ceilings }, _r.H.Revit.Lv1L3Shots.Single().Shot.Hide);
            Assert.Equal(views, _r.H.Revit.Nc3Views().Count);
        }

        private static string ArrayOfCategories(int count)
        {
            var list = new List<string>();
            for (int i = 0; i < count; i++)
            {
                list.Add("\"" + Lv1L3Categories.Names[i % Lv1L3Categories.Names.Count] + "\"");
            }

            return "[" + string.Join(",", list) + "]";
        }

        // ---------------------------------------------------------------- hình học máy ảnh ở biên

        [Theory]
        [InlineData(double.NaN, 0, 0)]
        [InlineData(0, double.NaN, 0)]
        [InlineData(double.PositiveInfinity, 0, 0)]
        [InlineData(1e308, 0, 0)]
        public void EyeAndTarget_WithNonFiniteOrOverflowingNumbers_AreRefused_NeverAnInvalidCamera(double x, double y, double z)
        {
            Assert.Throws<ToolException>(() => View3DAngles.FromEyeAndTarget(new Vec3(-x, -y, -z), new Vec3(x, y, z)));
            Assert.Throws<ToolException>(() => View3DAngles.FromEyeAndTarget(new Vec3(0, 0, 0), new Vec3(x, y, z)));
        }

        [Fact]
        public void LookingAlmostStraightUpOrDown_StillGivesAUnitUpAtRightAngles()
        {
            foreach (double tilt in new[] { 0.0, 1e-12, 1e-9, 1e-6, 1e-3, 0.0447, 0.0448, 0.05, 0.5, 5, 100 })
            {
                foreach (double z in new[] { 1000.0, -1000.0 })
                {
                    View3DOrientation o = View3DAngles.FromEyeAndTarget(new Vec3(0, 0, 0), new Vec3(tilt, tilt / 2, z));
                    Assert.Equal(1, o.Up.Length, 9);
                    Assert.Equal(1, o.Forward.Length, 9);
                    Assert.Equal(0, o.Up.Dot(o.Forward), 9);
                }
            }
        }

        [Fact]
        public void DegenerateAndHugeBoxes_StillAimEveryAngleAtTheCentre_WithFiniteNumbers()
        {
            foreach (ViewBox3 box in new[]
            {
                new ViewBox3(new Vec3(5, 6, 7), new Vec3(5, 6, 7)),
                new ViewBox3(new Vec3(0, 0, 0), new Vec3(1e-9, 1e-9, 1e-9)),
                new ViewBox3(new Vec3(-1e9, -1e9, -1e9), new Vec3(1e9, 1e9, 1e9)),
            })
            {
                foreach (View3DAngle angle in Enum.GetValues(typeof(View3DAngle)))
                {
                    View3DOrientation o = View3DAngles.FromAngle(angle, box);
                    Assert.True(IsFinite(o.Eye) && IsFinite(o.Up) && IsFinite(o.Forward), angle.ToString());
                    Assert.True((o.Eye - box.Center).Length > 0, "mắt trùng tâm: " + angle);
                    Vec3 toCentre = (box.Center - o.Eye).Normalized();
                    Assert.Equal(1, toCentre.Dot(o.Forward), 6);
                    Assert.Equal(0, o.Up.Dot(o.Forward), 9);
                }
            }
        }

        private static bool IsFinite(Vec3 v) => !double.IsNaN(v.X + v.Y + v.Z) && !double.IsInfinity(v.X + v.Y + v.Z);

        [Fact]
        public void Perspective_ExactlyTheMinimumDistance_IsAllowed_JustUnderIsRefused_StraightDownHasAProperUp()
        {
            Assert.Contains("closer than", SetFail("{\"create\":true,\"perspective\":{\"eye\":[1000,1000,1000],\"target\":[1000,1000,1000]}}"));
            Assert.Contains("closer than", SetFail("{\"create\":true,\"perspective\":{\"eye\":[0,0,0],\"target\":[0,0,99.9]}}"));
            JsonValue made = Set("{\"create\":true,\"name\":\"Xuong\",\"perspective\":{\"eye\":[0,0,6000],\"target\":[0,0,0]}}");
            FakeElement view = View(made["name"].AsString!);
            Vec3 forward = H.Revit.Lv1L3Forward(view)!.Value;
            Vec3 up = H.Revit.Lv1L3Up(view)!.Value;
            Assert.Equal(-1, forward.Z, 9);
            Assert.Equal(1, up.Length, 9);
            Assert.Equal(0, up.Dot(forward), 9);
            Assert.Equal(6000 * K, H.Revit.Lv1L3Eye(view)!.Value.Z, 6);
        }

        [Fact]
        public void Perspective_NumbersOutOfRange_OrNotNumbers_AreRefusedWithoutAChange()
        {
            string before = H.Revit.Fingerprint();
            foreach (string bad in new[] { "[" + (ToolLimits.MaxCoordinateMm * 2) + ",0,0]", "[1e999,0,0]", "[-1e999,0,0]", "[\"1\",0,0]", "[null,0,0]", "[true,0,0]", "[0,0]", "[0,0,0,0]", "{\"x\":1}" })
            {
                string text = SetFail("{\"create\":true,\"perspective\":{\"eye\":" + bad + ",\"target\":[0,0,5000]}}");
                Assert.Contains("Invalid arguments", text);
            }

            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"perspective\":{\"eye\":[0,0,0]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"perspective\":{\"target\":[0,0,0]}}"));
            Assert.Equal(before, H.Revit.Fingerprint());
            Assert.Empty(H.Revit.Committed);
        }

        // ---------------------------------------------------------------- hộp cắt và ẩn nhóm

        [Fact]
        public void SectionBox_InvertedCorners_AreRefused_ZeroVolumeAndHugeMarginsAreRefused()
        {
            // Bước gộp LV1: hai góc đảo (min > max) bị từ chối, không tự xếp lại.
            string before = H.Revit.Fingerprint();
            Assert.Contains("lower corner", SetFail("{\"create\":true,\"name\":\"Nguoc\",\"section_box\":{\"min\":[9000,8000,3500],\"max\":[1000,2000,0]}}"));
            Assert.Contains("lower corner", SetFail("{\"create\":true,\"section_box\":{\"min\":[0,0,0],\"max\":[5000,5000,-1]}}")); // chỉ một trục đảo
            Assert.Equal(before, H.Revit.Fingerprint());

            Assert.Contains("flat", SetFail("{\"create\":true,\"section_box\":{\"min\":[0,0,0],\"max\":[0,0,0]}}"));
            Assert.Contains("flat", SetFail("{\"create\":true,\"section_box\":{\"min\":[0,0,0],\"max\":[5000,0.5,5000]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\"],\"margin_mm\":-1}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\"],\"margin_mm\":" + (ToolLimits.MaxCoordinateMm + 1) + "}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"min\":[0,0,0],\"max\":[1e999,5,5]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"levels\":[]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\",\"Level 2\",\"Level 1\"]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"element_ids\":[]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"element_ids\":[0]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"element_ids\":[-5]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"element_ids\":[" + string.Join(",", Enumerable.Range(1, ToolLimits.MaxSectionBoxElements + 1)) + "]}}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"section_box\":{\"unknown\":1}}"));
            Assert.Equal(before, H.Revit.Fingerprint());
        }

        [Fact]
        public void SectionBox_TwoLevelsWithTheSameElevation_IsAFlatBox_NotACrash()
        {
            H.Revit.Levels.Add(new LevelInfo(77, "Level 1b", 0));
            string text = SetFail("{\"create\":true,\"section_box\":{\"levels\":[\"Level 1\",\"Level 1b\"]}}");
            Assert.Contains("flat", text);
        }

        [Fact]
        public void HideAllFourteenGroups_ChangesOnlyTheView_NoElementIsRemoved()
        {
            long[] before = H.Revit.Elements.Where(e => e.Category == "Walls").Select(e => e.Id).OrderBy(i => i).ToArray();
            int levels = H.Revit.Levels.Count;
            string all = ArrayOfCategories(Lv1L3Categories.Names.Count);
            JsonValue made = Set("{\"create\":true,\"name\":\"Het\",\"hide\":" + all + "}");
            Assert.Equal(Lv1L3Categories.Names.Count, made["hidden"].Items.Count());
            Assert.Equal(Lv1L3Categories.Names.Count, H.Revit.Lv1L3HiddenOf(View("Het")).Count);
            Assert.Equal(before, H.Revit.Elements.Where(e => e.Category == "Walls").Select(e => e.Id).OrderBy(i => i).ToArray());
            Assert.Equal(levels, H.Revit.Levels.Count);

            Set("{\"view\":\"Het\",\"unhide\":" + all + "}");
            Assert.Empty(H.Revit.Lv1L3HiddenOf(View("Het")));
            Assert.Equal(before, H.Revit.Elements.Where(e => e.Category == "Walls").Select(e => e.Id).OrderBy(i => i).ToArray());

            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"hide\":" + ArrayOfCategories(ToolLimits.MaxHiddenCategories + 1) + "}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"hide\":[]}"));
            Assert.Contains("Invalid arguments", SetFail("{\"create\":true,\"unhide\":[]}"));
        }

        [Fact]
        public void ChangingAViewOwnedByAnotherUser_IsRefused_AndTheModelStays()
        {
            FakeElement view = H.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "Cua nguoi khac");
            H.Revit.OwnedByOthers[view.Id] = "Binh";
            string before = H.Revit.Fingerprint();
            string text = SetFail("{\"view\":\"Cua nguoi khac\",\"preset\":\"top\"}");
            Assert.Contains("Binh", text);
            Assert.Equal(before, H.Revit.Fingerprint());
            Assert.Empty(H.Revit.Committed);
        }

        // ---------------------------------------------------------------- inspect_element

        [Fact]
        public void Inspect_BadArguments_AreRefused_AndItNeverOpensATransaction()
        {
            foreach (string bad in new[] { "{}", "{\"element_id\":0}", "{\"element_id\":-1}", "{\"element_id\":1.5}", "{\"element_id\":\"7\"}", "{\"element_id\":null}", "{\"element_id\":1e999}",
                "{\"element_id\":1,\"extra\":2}", "{\"element_id\":[1]}" })
            {
                McpToolResult result = H.Call(InspectTools.InspectElement, bad);
                Assert.True(result.IsError, bad);
                Assert.Contains("Invalid arguments", result.Text);
            }

            Assert.Empty(H.Revit.Committed);
        }

        [Fact]
        public void Inspect_UnknownTypeViewAndLevelIds_AreCleanErrors_NotUnexpectedFailures()
        {
            Assert.Contains("does not exist", H.Fail(InspectTools.InspectElement, "{\"element_id\":99999999}"));
            long level = H.Revit.Levels[0].Id;
            long view = H.Revit.Nc3Views().First().Id;
            foreach (long id in new[] { level, view })
            {
                McpToolResult result = H.Call(InspectTools.InspectElement, "{\"element_id\":" + id + "}");
                Assert.True(result.IsError);
                Assert.DoesNotContain("unexpected", result.Text, StringComparison.OrdinalIgnoreCase);
            }

            Assert.Empty(H.Revit.Committed);
        }

        [Fact]
        public void Inspect_AnElementWithoutAShape_GivesValidJson_WithNoBoxAndNoVolume()
        {
            FakeElement thing = H.Revit.AddElement("Furniture", "Khong hinh", levelId: H.Revit.Levels[0].Id);
            JsonValue json = H.Ok(InspectTools.InspectElement, "{\"element_id\":" + thing.Id + "}");
            Assert.Equal(false, json["bbox"].AsBoolean);
            Assert.False(json["volume_m3"].HasValue);
            Assert.Equal(thing.Id, json["id"].AsInt64);
            Assert.Empty(json["joined_with"].Items);
            Assert.Empty(H.Revit.Committed);
        }

        [Fact]
        public void Inspect_UnitsStayInMillimetresAndMetres_WhateverTheInternalUnitIs()
        {
            long wall = H.Revit.Elements.First(e => e.Category == "Walls").Id;
            JsonValue json = H.Ok(InspectTools.InspectElement, "{\"element_id\":" + wall + "}");
            Assert.Equal(24000, json["bbox"]["size_mm"][0].AsDouble!.Value, 3);
            Assert.True(json["bbox"]["size_mm"][2].AsDouble > 100); // mm, không phải đơn vị nội bộ
            double volume = json["volume_m3"].AsDouble!.Value;
            double expected = 24 * 0.2 * json["bbox"]["size_mm"][2].AsDouble!.Value / 1000; // dài 24 m, dày 200 mm mặc định của Revit giả
            Assert.Equal(expected, volume, 1);
        }


        [Fact]
        public void Inspect_EveryListIsCutAtItsLimit_WithTheTotalNamed()
        {
            FakeElement wall = H.Revit.Elements.First(e => e.Category == "Walls");
            for (int i = 0; i < ToolLimits.MaxInspectCuts + 10; i++)
            {
                FakeElement other = H.Revit.AddElement("Floors", "Nối " + i, levelId: H.Revit.Levels[0].Id, start: new XY(0, 0), end: new XY(1000 * K, 1000 * K));
                H.Revit.Lv1L3Join(wall, other, firstCutsSecond: true);
            }

            wall.Extra["lv1l3.materials"] = string.Join("|", Enumerable.Range(1, ToolLimits.MaxInspectMaterials + 3).Select(i => "Vat lieu " + i));
            JsonValue json = H.Ok(InspectTools.InspectElement, "{\"element_id\":" + wall.Id + "}");
            int total = ToolLimits.MaxInspectCuts + 10;
            Assert.Equal(ToolLimits.MaxInspectJoined, json["joined_with"].Items.Count());
            Assert.Equal(total, json["joined_total"].AsInt64);
            Assert.Equal(ToolLimits.MaxInspectCuts, json["cuts"].Items.Count());
            Assert.Equal(total, json["cuts_total"].AsInt64);
            Assert.Equal(ToolLimits.MaxInspectMaterials, json["materials"].Items.Count());
            Assert.True(json.ToJson().Length < ToolLimits.MaxResultChars);
        }

        [Fact]
        public void TheRealRevitLayer_TakesAngleShotsOnlyInsideTheAlwaysCancelledTransaction_AndNeverDeletesOrCommitsThere()
        {
            string backend = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitBackend.Lv1L3.cs"));
            int start = backend.IndexOf("public void ExportLv1L3Angle", StringComparison.Ordinal);
            Assert.True(start >= 0);
            int end = backend.IndexOf("public Lv1L3Inspection InspectLv1L3Element", start, StringComparison.Ordinal);
            string method = backend.Substring(start, end - start);
            Assert.Contains("WriteScope.ExportTemporaryTransaction", method);
            Assert.DoesNotContain("WriteScope.Normal", method);
            Assert.DoesNotContain("WriteScope.Export,", method);
            Assert.Contains("ExportLv1L3AngleImage(", method);

            // Chỉ một chỗ gọi hàm chụp, và nó nằm trong hàm trên.
            foreach (string file in System.IO.Directory.GetFiles(RepoLayout.PathOf("src"), "*.cs", System.IO.SearchOption.AllDirectories)
                .Where(f => !f.Contains(System.IO.Path.DirectorySeparatorChar + "obj" + System.IO.Path.DirectorySeparatorChar)))
            {
                string text = System.IO.File.ReadAllText(file);
                int calls = System.Text.RegularExpressions.Regex.Matches(text, @"\.ExportLv1L3AngleImage\(").Count;
                Assert.True(calls == 0 || file.EndsWith("RevitBackend.Lv1L3.cs", StringComparison.Ordinal) && calls == 1, file + ": " + calls);
            }

            // Phần ghi view của luồng L3 chỉ đổi view: không xoá, không mở Transaction riêng, không tạo phần tử mô hình.
            string writer = System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitWriter.Lv1L3.cs"));
            Assert.DoesNotContain(".Delete(", writer);
            Assert.DoesNotContain("new Transaction", writer);
            Assert.DoesNotContain(".Commit(", writer);
            Assert.DoesNotContain("UnitUtils", writer);
            Assert.DoesNotContain("UnitUtils", backend);
            Assert.DoesNotContain("#if", writer);
            Assert.DoesNotContain("#if", backend);
        }

        // ---------------------------------------------------------------- sổ lệnh, chữ lời dặn

        [Fact]
        public void TheL3Group_HasExactlyItsTwoTools_AndBothAreInTheOnDemandInstructions()
        {
            IToolGroup group = ToolGroups.All.Single(g => g.Name == "lv1-l3-nhin-3d");
            Assert.Equal(new[] { View3DTools.SetView3D, InspectTools.InspectElement }, group.Tools.Select(t => t.Name).ToArray());
            Assert.Contains(View3DTools.SetView3D, LvCounts.Names);
            Assert.Contains(InspectTools.InspectElement, LvCounts.Names);
            Assert.Contains("set_view_3d", OnDemandTools.Instructions);
            Assert.Contains("inspect_element", OnDemandTools.Instructions);
            Assert.True(OnDemandTools.Instructions.Length <= 4096, OnDemandTools.Instructions.Length.ToString());
            ToolSpec image = ToolCatalog.CreateAll().Single(t => t.Name == ViewImageTools.GetViewImage);
            Assert.Contains("angles", image.Description);
            Assert.All(ToolCatalog.CreateAll().Where(t => LvCounts.Names.Contains(t.Name)), t => Assert.True(t.Description.Length <= 4096, t.Name));
        }

        [Fact]
        public void NoToolOfTheGroup_NorTheImageAndViewCommands_AcceptAWayToSkipTheQuestionOrTheGate()
        {
            string[] tools = { View3DTools.SetView3D, InspectTools.InspectElement, ViewImageTools.GetViewImage, ViewTools.CreateViews };
            foreach (ToolSpec spec in ToolCatalog.CreateAll().Where(t => tools.Contains(t.Name)))
            {
                foreach (string name in AllPropertyNames(spec.ToDefinition().ToJson()["inputSchema"]))
                {
                    Assert.DoesNotMatch("(?i)^(confirm|force|skip|consent|ask|allow|yes|silent|bypass|no_confirm|noconfirm|override|unsafe)", name);
                }
            }
        }

        private static IEnumerable<string> AllPropertyNames(JsonValue schema)
        {
            if (!schema.HasValue)
            {
                yield break;
            }

            foreach (KeyValuePair<string, JsonValue> p in schema["properties"].Properties)
            {
                yield return p.Key;
                foreach (string inner in AllPropertyNames(p.Value))
                {
                    yield return inner;
                }

                foreach (string inner in AllPropertyNames(p.Value["items"]))
                {
                    yield return inner;
                }
            }
        }
    }
}
