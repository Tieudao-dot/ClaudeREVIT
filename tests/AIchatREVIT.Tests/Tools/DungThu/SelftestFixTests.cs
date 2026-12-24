using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools.Lv1At;
using AIchatREVIT.Tests.Tools.M1;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.DungThu
{
    /// <summary>
    /// Mười hai lỗi thấy khi dùng thử bản 26.12.6 trên Revit 2024 thật (24/12/2026, docs/dung-thu/selftest-26-12-6.md). Mỗi lỗi có bài hỏng ở mã cũ.
    /// Phần chỉ Revit thật mới chạy được (S1, S2, S3 lúc gắn tầng) canh bằng cách đọc mã nguồn: các bài đó giữ cho cách sửa không bị gỡ mất,
    /// KHÔNG chứng minh Revit chấp nhận.
    /// </summary>
    public sealed class SelftestFixTests
    {
        private static string Source(string file) => StaticSources.Of("AIchatREVIT.Tools").Single(f => f.Rel.EndsWith("/" + file, StringComparison.Ordinal)).Code;

        /// <summary>Thân hàm bắt đầu ở <paramref name="signature"/> (đếm ngoặc nhọn).</summary>
        private static string Body(string file, string signature)
        {
            string text = Source(file);
            int start = text.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, file + ": " + signature);
            int open = text.IndexOf('{', start);
            for (int i = open, depth = 0; i < text.Length; i++)
            {
                depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return text.Substring(open, i - open + 1);
                }
            }

            throw new InvalidOperationException(signature);
        }

        private static int At(string body, string text)
        {
            int index = body.IndexOf(text, StringComparison.Ordinal);
            Assert.True(index >= 0, "thiếu: " + text);
            return index;
        }

        // ======================= S1: create_roof =======================

        [Fact]
        public void S1_FootprintRoof_GetsAnArrayMadeBeforeTheCall()
        {
            string code = Source("RevitWriter.Nc2.cs");
            Assert.True(At(code, "var modelCurves = new ModelCurveArray();") < At(code, "NewFootPrintRoof(footprint, level, type, out modelCurves)"));

            // Khai biến ngay trong lời gọi (out ModelCurveArray x) là đưa biến rỗng cho Revit: không chỗ nào được làm lại.
            Assert.All(StaticSources.Of("AIchatREVIT.Tools"), f => Assert.DoesNotMatch(new Regex(@"out\s+(var|ModelCurveArray)\s+\w+\s*\)\s*;?\s*$", RegexOptions.Multiline),
                string.Join("\n", f.Code.Split('\n').Where(l => l.Contains("NewFootPrintRoof(")))));
        }

        // ======================= S2: create_type sàn, trần có lớp =======================

        [Fact]
        public void S2_LayeredFloorsAndCeilings_KeepTheEndCapOfTheTypeTheyCopy()
        {
            string code = Source("RevitWriter.Lv1L1.cs");
            int endCap = At(code, "structure.EndCap = host.GetCompoundStructure()?.EndCap ?? EndCapCondition.NoEndCap;");
            Assert.True(endCap < At(code, "host.SetCompoundStructure(structure);"));
            Assert.Matches(new Regex(@"if \(host is FloorType \|\| host is CeilingType\)\s*\{\s*(//[^\n]*\s*)*structure\.EndCap ="), code);
        }

        // ======================= S3: copy_elements sang tầng, tường có cửa =======================

        [Theory]
        [InlineData(3500, 3500, 7000, 2)] // tường tầng 1 (0 tới 3500) chép lên tầng 2: đỉnh bám tầng 3
        [InlineData(3500, 7000, 7000, null)] // đã bám đúng tầng: không đổi
        [InlineData(7000, 3500, 10500, null)] // tầng đích là tầng cao nhất: để nguyên
        [InlineData(3500, 3500, 7400, 2)] // không có tầng đúng cao độ đỉnh: tầng gần nhất, phần lệch bù vào độ lệch đỉnh
        [InlineData(0, 7000, 3300, 1)] // chép xuống
        public void S3_TheTopOfTheCopy_IsHeldByTheNearestLevelAboveTheTargetLevel(double target, double currentTop, double top, int? expected) =>
            Assert.Equal(expected, LevelCopy.TopLevelFor(new double[] { 0, 3500, 7000 }, target, currentTop, top, 1));

        [Fact]
        public void S3_NoLevelAtAll_OrOnlyLevelsBelow_LeaveTheTopAlone()
        {
            Assert.Null(LevelCopy.TopLevelFor(new double[0], 0, 0, 3000, 1));
            Assert.Null(LevelCopy.TopLevelFor(new double[] { 0, 0.5 }, 0, 0, 3000, 1)); // 0,5 nằm trong sai số: cùng tầng, không phải tầng phía trên
        }

        [Fact]
        public void S3_AWallWithADoor_IsCopiedToTheNextLevel_WithItsDoor()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":8000,\"name\":\"Level 3\"}]}");
                long wall = h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[6000,0]}]}")["walls"][0]["id"].AsInt64!.Value;
                h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall + ",\"offset_mm\":1500}]}");
                h.Revit.Committed.Clear();

                JsonValue copied = h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + wall + "],\"to_level\":\"Level 2\"}");
                Assert.Equal(2, copied["created"].AsInt64);
                Assert.Equal(new[] { "AIchatREVIT: copy_elements" }, h.Revit.Committed);
                FakeElement newWall = h.Revit.Elements.Single(e => e.Category == "Walls" && e.Id != wall);
                FakeElement newDoor = h.Revit.Elements.Single(e => e.HostId == newWall.Id);
                Assert.Equal(2, newWall.LevelId);
                Assert.Equal(2, newDoor.LevelId);
            }
        }

        [Fact]
        public void S3_TheRevitLayer_CopiesStraightToTheNewHeight_ThenAttaches_AndChecksTheHeight()
        {
            string copy = Body("RevitWriter.cs", "public IReadOnlyList<IReadOnlyList<long>> Copy(");
            int lifted = At(copy, "new XYZ(step.X, step.Y, BaseZ(target) - group.Key)");
            int attached = At(copy, "AttachToLevel(copy, target);");
            int check = At(copy, "did not keep its height");
            Assert.True(lifted < attached && attached < check);
            Assert.Contains("if (!FollowsAnotherCopy(copy, createdSet))", copy);
            Assert.Matches(new Regex(@"if \(element is CurveElement\)\s*\{\s*(//[^\n]*\s*)*throw new ToolException"), Body("RevitWriter.cs", "private Level LevelToLeave("));
            Assert.Contains("copy is Sketch || copy is SketchPlane || copy is CurveElement", copy);
            Assert.DoesNotContain("new XYZ(step.X, step.Y, 0)", copy); // cách cũ: chép tại chỗ rồi đổi tầng, cửa rơi khỏi tường
        }

        // ======================= S4: create_room_layout có sàn =======================

        private const string TwoRooms = "{\"level\":\"Level 1\",\"floors\":true,\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000},"
            + "{\"name\":\"B\",\"x_mm\":3200,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000}]}";

        [Fact]
        public void S4_CountingSketchLines_CancelsEveryLayoutWithFloors_AsOnTheRealRevit()
        {
            using (var h = new ToolHarness())
            {
                var lines = new List<string>();
                h.Service.Errors = new ErrorJournal(lines.Add);
                h.Revit.CountsSketchLines = true;
                string before = h.Revit.Fingerprint();
                Assert.Contains("rolled back", h.Fail(RoomLayoutTools.CreateRoomLayout, TwoRooms));
                Assert.Equal(before, h.Revit.Fingerprint());

                // Nhật ký chẩn đoán nói ngay thứ gì được đếm: đúng 5 tường, 2 sàn, 2 phòng, tức phần thừa không phải các nhóm này.
                string line = Assert.Single(lines);
                Assert.Contains("create_room_layout", line);
                Assert.Contains("plan_exceeded", line);
                Assert.Contains("Walls=5", line);
                Assert.Contains("Floors=2", line);

                h.Revit.CountsSketchLines = false; // như add-in sau khi sửa
                Assert.Equal(2, h.Ok(RoomLayoutTools.CreateRoomLayout, TwoRooms)["created"]["floors"].AsInt64);
            }
        }

        [Fact]
        public void S4_TheRevitLayer_CountsWithTheSameFilterAsTheDeleteCard_WithoutSketchLines()
        {
            Assert.Contains("IsUserVisible(e) && e.Category.CategoryType == CategoryType.Model", Body("RevitBackend.Lv1At.cs", "ModelElementIds()"));
            string filter = Body("RevitBackend.cs", "private static bool IsUserVisible(");
            Assert.Contains("OST_SketchLines", filter);
            Assert.Contains("element is Sketch || element is SketchPlane", filter);
            Assert.Contains("IsUserVisible(doc.GetElement(dependentId))", Source("RevitBackend.cs"));
        }

        // ======================= S6: thông số có sẵn trùng tên =======================

        [Theory]
        [InlineData(1, 0, 1)]
        [InlineData(2, 0, 1)] // "Base Offset" của cột kết cấu: hai thông số có sẵn cùng tên
        [InlineData(0, 1, 1)]
        [InlineData(1, 1, 2)] // thông số dự án trùng tên thông số có sẵn: vẫn phải hỏi
        [InlineData(2, 1, 2)]
        [InlineData(0, 2, 2)]
        public void S6_OnlyCustomParameters_MakeANameAmbiguous(int builtIn, int custom, int expected) =>
            Assert.Equal(expected, M1Parameter.CountAmbiguous(builtIn, custom));

        [Fact]
        public void S6_TheRevitLayer_ReadsTheParameterThatLookupParameterWrites()
        {
            string read = Body("RevitBackend.M1.cs", "private static M1Parameter? M1ParameterOf(");
            Assert.Contains("M1Parameter.CountAmbiguous(builtIn, sameName.Count - builtIn)", read);
            Assert.Contains("element.LookupParameter(parameter.Definition.Name)", read);
        }

        // ======================= S7: check_model và thanh lan can =======================

        [Fact]
        public void S7_FiftySevenBalustersAtOnePoint_AreNotDuplicates_ButRealDuplicatesStillAre()
        {
            using (var h = new ToolHarness())
            {
                for (int i = 0; i < 57; i++)
                {
                    h.Revit.AddPart("Railings", "Baluster - Square: 25mm", 1, new XY(0, 0));
                }

                long a = h.Revit.Nc5AddPoint("Furniture", "Table: 1", new XY(4000, 0), 6001).Id;
                long b = h.Revit.Nc5AddPoint("Furniture", "Table: 1", new XY(4000, 0), 6001).Id;
                JsonValue found = h.Ok(CheckTools.CheckModel, "{\"checks\":[\"duplicates\"]}")[CheckTools.Duplicates];
                Assert.Equal(new[] { a, b }, found["findings"].Items.Single()["element_ids"].Items.Select(i => i.AsInt64!.Value));
            }
        }

        [Fact]
        public void S7_TheRevitLayer_SkipsBalusters_CurtainWallParts_AndNestedFamilies()
        {
            string list = Source("RevitBackend.Nc5.cs");
            Assert.Matches(new Regex(@"if \(RevitCompat\.IsPartOfAnother\(instance\)\)\s*\{\s*continue;"), list);
            string rule = Source("RevitCompat.cs");
            string part = rule.Substring(At(rule, "public static bool IsPartOfAnother("), 260);
            Assert.Contains("IsCurtainWallPart(instance.Category)", part);
            Assert.Contains("OST_StairsRailingBaluster", part);
            Assert.Contains("instance.SuperComponent != null", part);
        }

        // ======================= S8: xoá phần tử Revit không cho xoá riêng =======================

        [Fact]
        public void S8_AnElementRevitWillNotDelete_IsRefusedBeforeTheUserIsAsked_NamingTheIdAndItsHost()
        {
            using (var h = new ToolHarness())
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
                FakeElement free = h.Revit.AddWall(new XY(0, 3000), new XY(6000, 3000));
                FakeElement mullion = h.Revit.AddLocked("Curtain Wall Mullions", "Rectangular Mullion", 1, wall.Id);
                string before = h.Revit.Fingerprint();

                string error = h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + free.Id + "," + mullion.Id + "]}");
                Assert.Contains(mullion.Id + " (Curtain Wall Mullions, part of element " + wall.Id + ")", error);
                Assert.DoesNotContain(free.Id + " (", error);
                Assert.Contains("the user was not asked", error);
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(before, h.Revit.Fingerprint());

                // Xoá cả phần tử chứa nó thì vẫn được, và vẫn hỏi như mọi lần xoá.
                h.Ok(ToolNames.DeleteElements, "{\"element_ids\":[" + wall.Id + "]}");
                Assert.Single(h.Confirmation.Asked);
                Assert.Null(h.Revit.Find(mullion.Id));
            }
        }

        [Fact]
        public void S8_RunSteps_RefusesALockedDelete_BeforeAnyCard_AndBeforeAnyStepRuns()
        {
            using (var h = new ToolHarness())
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
                FakeElement mullion = h.Revit.AddLocked("Curtain Wall Mullions", "Rectangular Mullion", 1, wall.Id);
                string before = h.Revit.Fingerprint();
                string error = h.Fail("run_steps", "{\"steps\":[{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,5000],\"end\":[6000,5000]}]}},"
                    + "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + mullion.Id + "]}}]}");
                Assert.StartsWith("Step 2 (delete_elements): Revit does not allow", error);
                Assert.Contains(mullion.Id + " (Curtain Wall Mullions, part of element " + wall.Id + ")", error);
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void S8_WhenOnlyTheDeleteItselfIsRefused_TheMessageSaysWhy_AndNothingChanges()
        {
            using (var h = new ToolHarness())
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
                FakeElement mullion = h.Revit.AddLocked("Curtain Wall Mullions", "Rectangular Mullion", 1, wall.Id);
                h.Revit.LockedCheckFails = true;
                string before = h.Revit.Fingerprint();
                string error = h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + mullion.Id + "]}");
                Assert.Contains("does not allow", error);
                Assert.Contains("rolled back", error);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }

            Assert.Contains("DocumentValidation.CanDeleteElement(doc, element.Id)", Source("RevitBackend.cs"));
            Assert.Contains("throw new ToolException(ToolErrors.DeleteRefusedByRevit, ex);", Body("RevitWriter.cs", "public int Delete("));
        }

        [Fact]
        public void S8_ALongListOfLockedElements_IsCutWithACount()
        {
            var locked = Enumerable.Range(1, 25).Select(i => new KeyValuePair<ElementInfo, IReadOnlyList<long>>(
                new ElementInfo(i, "Curtain Wall Mullions", "Rectangular Mullion"), new long[0])).ToList();
            string text = ToolErrors.CannotDelete(locked);
            Assert.Contains("20 (Curtain Wall Mullions)", text);
            Assert.DoesNotContain("21 (", text);
            Assert.Contains("and 5 more", text);
        }

        // ======================= S9: phòng diện tích 0 (chủ dự án duyệt 24/12/2026) =======================

        [Fact]
        public void S9_AreaZeroRooms_AreDropped_ValidOnesStay_AndTheCountIsReported()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, TwoRooms.Replace("\"floors\":true", "\"create_rooms\":false"));
                h.Revit.Lv1L2AutoMakesOpenRoom = true;
                h.Revit.Lv1L2CountBias = 1;
                h.Revit.Committed.Clear();
                JsonValue done = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                Assert.Equal(2, done["created"].AsInt64);
                Assert.Equal(2, done["rooms"].Count);
                Assert.All(done["rooms"].Items, r => Assert.NotNull(h.Revit.Find(r["id"].AsInt64!.Value)));
                Assert.Equal(1, done["skipped_areas"].AsInt64);
                Assert.Contains("Tell the user", done["skipped_note"].AsString);
                Assert.Equal(2, h.Revit.ElementsOf("Rooms").Count());
                Assert.Equal(new[] { "AIchatREVIT: create_rooms" }, h.Revit.Committed);
            }
        }

        [Fact]
        public void S9_WhenEveryNewRoomHasAreaZero_TheCommandFails_AndNothingChanges()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Lv1L2AutoMakesOpenRoom = true;
                h.Revit.Lv1L2CountBias = 1;
                string before = h.Revit.Fingerprint();
                Assert.Contains("area 0 for every new room", h.Fail(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}"));
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        // ======================= S10: cầu thang không lan can (chủ dự án duyệt 24/12/2026) =======================

        private static string Stairs(int x, string extra) =>
            "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[" + x + ",3000],\"direction_deg\":90" + extra + "}";

        [Fact]
        public void S10_RailingsFalse_RemovesOnlyTheRailingsOfTheNewStairs_InOneUndoStep_WithoutAsking()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc2RailingsPerStairs = 2;
                JsonValue with = h.Ok(StairsTools.CreateStairs, Stairs(2000, string.Empty));
                Assert.Equal(2, with["railings"].AsInt64);
                Assert.False(with["railings_removed"].HasValue);
                List<long> kept = h.Revit.ElementsOf("Railings").Select(e => e.Id).ToList();
                Assert.Equal(2, kept.Count);
                string before = h.Revit.Fingerprint();
                h.Revit.Committed.Clear();

                JsonValue without = h.Ok(StairsTools.CreateStairs, Stairs(9000, ",\"railings\":false"));
                Assert.Equal(0, without["railings"].AsInt64);
                Assert.Equal(2, without["railings_removed"].AsInt64);
                Assert.Equal(kept, h.Revit.ElementsOf("Railings").Select(e => e.Id)); // lan can của cầu thang cũ còn nguyên
                Assert.Empty(h.Confirmation.Asked);
                Assert.Single(h.Revit.Committed);
                h.Revit.Undo();
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void SelfCreatedDeletes_TakeTheirIdsOnlyFromWhatTheSameCommandJustMade()
        {
            // S10: danh sách chỉ lấy từ lan can Revit gắn với cầu thang mới; id cầu thang do chính CreateStraightStairs đưa sang.
            string railings = Body("RevitWriter.Lv1L1.cs", "private int RemoveOwnRailings(");
            Assert.Contains("List<long> ownRailings = stairs.GetAssociatedRailings().Select(RevitCompat.IdValue).ToList();", railings);
            Assert.Contains("_doc.GetElement(newStairsId)", railings);
            Assert.DoesNotContain("request", railings);
            Assert.Single(Regex.Matches(Source("RevitWriter.Lv1L1.cs"), @"RemoveOwnRailings\(stairsId\)").Cast<Match>());
            Assert.Matches(new Regex(@"if \(request\.RemoveRailings\)\s*\{[^{}]*RemoveOwnRailings\(stairsId\)"), Source("RevitWriter.Lv1L1.cs"));

            // Chỉ lệnh cầu thang đặt cờ này, từ đúng tham số railings của khách.
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/Groups/StairsTools.cs" },
                StaticSources.Of("AIchatREVIT.Tools.Core").Where(f => Regex.IsMatch(f.Code, @"RemoveRailings\s*=")).Select(f => f.Rel));

            // S9: danh sách chỉ lấy từ phòng NewRooms2 của lời gọi này vừa trả, và chỉ phòng diện tích 0.
            string rooms = Body("RevitWriter.Lv1L2.cs", "Lv1L2CreateRoomsAuto(");
            Assert.True(At(rooms, "NewRooms2(") < At(rooms, "List<long> emptyRooms = created.Where(r => r.Area <= 0).Select(r => r.Id).ToList();"));
            Assert.Single(Regex.Matches(rooms, @"\bDelete\(").Cast<Match>());
        }

        // ======================= S11: tên mẫu tô có ngoặc nhọn =======================

        [Theory]
        [InlineData("<Solid fill>", "Solid fill", true)]
        [InlineData("<Solid fill>", "<solid FILL>", true)]
        [InlineData("Diagonal crosshatch", "<Diagonal crosshatch>", true)]
        [InlineData("<Solid fill>", "Solid", false)]
        [InlineData("<>", "", false)]
        [InlineData(null, "Solid fill", false)]
        public void S11_FillPatternNames_IgnoreAngleBrackets(string? actual, string? wanted, bool same) => Assert.Equal(same, FillPatternNames.Same(actual, wanted));

        [Fact]
        public void S11_SolidFill_WithoutBrackets_IsFound_AndAnUnknownPatternStillFails()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(TypeMaterialTools.CreateMaterial, "{\"name\":\"Xanh\",\"color_rgb\":[10,20,30],\"surface_pattern\":\"Solid fill\"}");
                Assert.Contains("not found", h.Fail(TypeMaterialTools.CreateMaterial, "{\"name\":\"Xanh 2\",\"color_rgb\":[10,20,30],\"surface_pattern\":\"Solid\"}"));
            }

            Assert.Contains("FillPatternNames.Same(p.Name, name)", Source("RevitWriter.Lv1L1.cs"));
        }

        // ======================= S12: nhật ký chẩn đoán =======================

        [Fact]
        public void S12_AnUnexpectedError_LeavesItsTypeAndPlace_ButNeverItsMessage()
        {
            using (var h = new ToolHarness())
            {
                var lines = new List<string>();
                h.Service.Errors = new ErrorJournal(lines.Add);
                h.Revit.FailAtWrite = 1;
                h.Revit.FailWithUnexpected = true;
                h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[6000,0]}]}");
                string line = Assert.Single(lines);
                Assert.StartsWith("tool_error | create_walls | type=System.InvalidOperationException", line);
                Assert.Contains("FakeRevit.WriteOp", line);
                Assert.DoesNotContain("hỏng giữa chừng", line); // câu báo có thể chứa tên của dự án
                Assert.DoesNotContain("Level 1", line);
                Assert.DoesNotContain(".cs", line); // không có đường dẫn file nguồn
                Assert.DoesNotContain("\n", line);
            }
        }

        [Fact]
        public void S12_OrdinaryRefusals_AreNotLogged_AndABrokenJournalNeverBreaksACommand()
        {
            using (var h = new ToolHarness())
            {
                var lines = new List<string>();
                h.Service.Errors = new ErrorJournal(lines.Add);
                h.Fail(ToolNames.CreateWalls, "{\"level\":\"Tầng của khách\",\"segments\":[{\"start\":[0,0],\"end\":[6000,0]}]}");
                h.Fail(ToolNames.CreateWalls, "{\"level\":5}");
                Assert.Empty(lines);

                h.Service.Errors = new ErrorJournal(_ => throw new IOException("đĩa đầy"));
                h.Revit.FailAtWrite = 1;
                h.Revit.FailWithUnexpected = true;
                Assert.DoesNotContain("đĩa đầy", h.Fail(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[6000,0]}]}"));
            }
        }

        [Fact]
        public void S12_AStepOfRunSteps_StillLeavesTheInnerError()
        {
            using (var h = new ToolHarness())
            {
                var lines = new List<string>();
                h.Service.Errors = new ErrorJournal(lines.Add);
                h.Revit.FailAtWrite = 1;
                h.Revit.FailWithUnexpected = true;
                h.Fail("run_steps", "{\"steps\":[{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,0],\"end\":[6000,0]}]}},"
                    + "{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,5000],\"end\":[6000,5000]}]}}]}");
                Assert.Contains("type=System.InvalidOperationException", Assert.Single(lines));
            }
        }

        [Fact]
        public void S12_Describe_KeepsParameterNames_AndStopsAtThreeNestedErrors()
        {
            string argument = ErrorJournal.Describe(new ArgumentNullException("modelCurves", "Dự án của khách.rvt"))!;
            Assert.Equal("type=System.ArgumentNullException param=modelCurves", argument);
            Exception deep = new InvalidOperationException("a", new IOException("b", new FormatException("c", new TimeoutException("d"))));
            string nested = ErrorJournal.Describe(new ToolException("câu gửi trợ lý", deep))!;
            Assert.Equal("type=System.InvalidOperationException || inner type=System.IO.IOException || inner type=System.FormatException", nested);
            Assert.Null(ErrorJournal.Describe(new ToolException("sai tham số")));
        }

        // ======================= S5: vì sao thẻ tự thành "Không" (chỉ ghi, chưa đổi hành vi) =======================

        private static WriteIntent Delete() => new WriteIntent(ToolNames.DeleteElements, 2, true, "AIchatREVIT muốn xoá 2 phần tử của Nhà ông An.");

        private static (bool Answer, List<string> Lines) Ask(Action<ApprovalBroker>? attach, TimeSpan? timeout = null)
        {
            var lines = new List<string>();
            var broker = new ApprovalBroker(timeout ?? TimeSpan.FromSeconds(5), journal: new ErrorJournal(lines.Add));
            attach?.Invoke(broker);
            return (broker.Confirm(Delete()), lines);
        }

        [Fact]
        public void S5_AnAnswerTheUserGave_IsNeverLogged()
        {
            (bool yes, List<string> yesLines) = Ask(b => b.Attach(ScriptedSurface.Answering(0), () => true));
            (bool no, List<string> noLines) = Ask(b => b.Attach(ScriptedSurface.Answering(1), () => true));
            Assert.True(yes);
            Assert.False(no);
            Assert.Empty(yesLines);
            Assert.Empty(noLines);
        }

        [Fact]
        public void S5_EveryAutomaticNo_LeavesOneReason_WithoutTheTextOfTheCard()
        {
            var cases = new Dictionary<string, Action<ApprovalBroker>?>
            {
                ["no_chat_pane"] = null,
                ["chat_pane_not_shown"] = b => b.Attach(ScriptedSurface.Answering(0), () => false),
                ["chat_pane_error"] = b => b.Attach(ScriptedSurface.Answering(0), () => throw new InvalidOperationException("Nhà ông An")),
                ["card_not_accepted"] = b => b.Attach(new ScriptedSurface { OnPresent = (r, c) => null }, () => true),
                ["present_error"] = b => b.Attach(new ScriptedSurface { OnPresent = (r, c) => throw new InvalidOperationException("Nhà ông An") }, () => true),
                ["answer_error"] = b => b.Attach(new ScriptedSurface { OnPresent = (r, c) => Task.FromException<ApprovalResponse>(new InvalidOperationException("Nhà ông An")) }, () => true),
                ["card_removed_without_a_click"] = b => b.Attach(ScriptedSurface.Answering(-1), () => true),
                ["choice_out_of_range"] = b => b.Attach(ScriptedSurface.Answering(9), () => true),
            };
            foreach (KeyValuePair<string, Action<ApprovalBroker>?> c in cases)
            {
                (bool answer, List<string> lines) = Ask(c.Value);
                Assert.False(answer, c.Key);
                string line = Assert.Single(lines);
                Assert.True(line.StartsWith("card_auto_no | " + c.Key, StringComparison.Ordinal) || (c.Key == "answer_error" && line.StartsWith("card_auto_no | wait_error", StringComparison.Ordinal)), c.Key + ": " + line);
                Assert.DoesNotContain("Nhà ông An", line);
            }

            (bool late, List<string> lateLines) = Ask(b => b.Attach(ScriptedSurface.Silent(), () => true), TimeSpan.FromMilliseconds(50));
            Assert.False(late);
            Assert.StartsWith("card_auto_no | wait_ended_without_answer after ", Assert.Single(lateLines));
        }

        [Fact]
        public async Task S5_ClosingTheCardWithEscOrX_IsStillNo_AndIsLoggedApartFromTheNoButton()
        {
            var lines = new List<string>();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(20), journal: new ErrorJournal(lines.Add));
            broker.Attach(card, () => true);

            Task<bool> closed = Task.Run(() => broker.Confirm(Delete()));
            Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(20)));
            Assert.True(card.Dismiss());
            Assert.False(await closed);
            Assert.Matches(new Regex(@"^card_auto_no \| closed_by_esc_or_x after [0-9]+ ms\z"), Assert.Single(lines));

            Task<bool> refused = Task.Run(() => broker.Confirm(Delete()));
            Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(20)));
            card.Choose(1);
            Assert.False(await refused);
            Assert.Single(lines); // bấm nút "Không": không ghi thêm
        }

        [Fact]
        public void S5_TheJournal_CannotBeReplacedAfterTheBrokerIsBuilt_AndABrokenOneChangesNoAnswer()
        {
            Assert.DoesNotContain(typeof(ApprovalBroker).GetProperties(), p => p.PropertyType == typeof(ErrorJournal));
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5), journal: new ErrorJournal(_ => throw new IOException()));
            broker.Attach(ScriptedSurface.Answering(-1), () => true);
            Assert.False(broker.Confirm(Delete()));
            broker.Attach(ScriptedSurface.Answering(0), () => true);
            Assert.True(broker.Confirm(Delete()));
        }

        [Fact]
        public void S12_TheAddin_WiresTheJournal_WithTheRedactorAndTheSharedLimits()
        {
            string safety = StaticSources.Of("AIchatREVIT.Addin").Single(f => f.Rel.EndsWith("/SafetyServices.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("new CommandLogFile(LogDirectory, SensitiveText.Redact, filePrefix: ErrorJournal.FilePrefix, header: ErrorJournal.Header)", safety);
            Assert.Contains("new ErrorJournal(line => file.AppendLine(SensitiveText.Redact(line)))", safety);
            Assert.Contains("new ApprovalBroker(journal: Errors)", safety);
            string mcp = StaticSources.Of("AIchatREVIT.Addin").Single(f => f.Rel.EndsWith("/McpHost.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("tools.Errors = SafetyServices.Errors;", mcp);
        }
    }
}
