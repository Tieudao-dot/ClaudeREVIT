using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc3
{
    /// <summary>
    /// Bước test N3 (09/12/2026, agent khác agent viết N3): thử lách giới hạn của bốn lệnh view / sheet / bảng thống kê, ngưỡng cộng
    /// dồn trong một lượt khi đặt nhiều khung view, chỗ xoá duy nhất ngoài <c>delete_elements</c> (mặt cắt tự kiểm hướng nhìn), và
    /// hợp đồng kết quả <c>list_views</c> cho đợt N4 / N6.
    /// </summary>
    public sealed class Nc3AttackTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public Nc3AttackTests()
        {
            _h.Revit.Nc3SeedTemplateViews();
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ---------------- Tham số biên: mọi lời gọi sai đều không mở Transaction ----------------

        public static IEnumerable<object[]> BadCalls() => new[]
        {
            // list_views
            new object[] { ViewTools.ListViews, "{\"limit\":0}", "limit" },
            new object[] { ViewTools.ListViews, "{\"limit\":-5}", "limit" },
            new object[] { ViewTools.ListViews, "{\"limit\":2.5}", "limit" },
            new object[] { ViewTools.ListViews, "{\"limit\":\"10\"}", "limit" },
            new object[] { ViewTools.ListViews, "{\"limit\":1e400}", "limit" },
            new object[] { ViewTools.ListViews, "{\"offset\":-1}", "offset" },
            new object[] { ViewTools.ListViews, "{\"offset\":1e300}", "offset" },
            new object[] { ViewTools.ListViews, "{\"name_contains\":\"\"}", "name_contains" },
            new object[] { ViewTools.ListViews, "{\"kind\":\"FLOOR_PLAN\"}", "kind" },

            // create_views
            new object[] { ViewTools.CreateViews, "{\"views\":[]}", "views" },
            new object[] { ViewTools.CreateViews, "{\"views\":{}}", "views" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"drafting\",\"level\":\"Level 1\"}]}", "kind" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"sheet\"}]}", "kind" },
            new object[] { ViewTools.CreateViews, Section("\"depth_mm\":0"), "depth_mm" },
            new object[] { ViewTools.CreateViews, Section("\"depth_mm\":-100"), "depth_mm" },
            new object[] { ViewTools.CreateViews, Section("\"depth_mm\":100001"), "depth_mm" },
            new object[] { ViewTools.CreateViews, Section("\"depth_mm\":1e400"), "depth_mm" },
            new object[] { ViewTools.CreateViews, Section("\"height_mm\":0"), "height_mm" },
            new object[] { ViewTools.CreateViews, Section("\"height_mm\":-3000"), "height_mm" },
            new object[] { ViewTools.CreateViews, Section("\"height_mm\":1e12"), "height_mm" },
            new object[] { ViewTools.CreateViews, Section("\"top_level\":\"Level 2\",\"height_mm\":3000"), "height_mm" },
            new object[] { ViewTools.CreateViews, Section("\"level\":\"Level 1\""), "level" },
            new object[] { ViewTools.CreateViews, Section("\"bottom_level\":\"Level 9\""), "Level 9" },
            new object[] { ViewTools.CreateViews, Section("\"bottom_level\":\"Level 2\",\"top_level\":\"Level 1\""), "above" },
            new object[] { ViewTools.CreateViews, Section("\"bottom_level\":\"Level 2\",\"top_level\":\"Level 2\""), "above" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":0.5,\"y_mm\":0}}]}", "shorter" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0}}]}", "start and end" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":1e15,\"y_mm\":0},\"end\":{\"x_mm\":0,\"y_mm\":0}}]}", "x_mm" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"depth_mm\":3000}]}", "depth_mm" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"level\":\"Level 9\"}]}", "Level 9" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"view_type\":\"Section: Building Section\"}]}", "floor_plan_view" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"   \"}]}", "empty" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"A{B}\"}]}", "name" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"" + new string('x', ToolLimits.MaxNameLength + 1) + "\"}]}", "name" },
            new object[] { ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\",\"name\":\"Same\"},{\"kind\":\"3d\",\"name\":\"SAME\"}]}", "twice" },

            // create_sheets
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[]}", "sheets" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[]}]}", "view_ids" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[0]}]}", "view_ids" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[-7]}]}", "view_ids" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[1.5]}]}", "view_ids" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[\"5\"]}]}", "view_ids" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\",\"view_ids\":[99999999]}]}", "list_views" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"\",\"name\":\"X\"}]}", "number" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"  \",\"name\":\"X\"}]}", "empty" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X;Y\"}]}", "name" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A1\",\"name\":\"X\"},{\"number\":\"a1\",\"name\":\"Y\"}]}", "twice" },
            new object[] { SheetTools.CreateSheets, "{\"sheets\":[{\"name\":\"X\"}]}", "number" },

            // create_schedule
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[]}", "fields" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\"}", "fields" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"door\",\"fields\":[\"Type\"]}", "category" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"views\",\"fields\":[\"Type\"]}", "category" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"\"]}", "fields" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"   \"]}", "fields" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\",\"type\"]}", "more than once" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\",\" Type \"]}", "more than once" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"],\"sort_by\":\"Width\"}", "sort_by" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"],\"itemize\":\"no\"}", "itemize" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"],\"name\":\"  \"}", "empty" },
            new object[] { ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[" + string.Join(",", Enumerable.Range(0, ToolLimits.MaxScheduleFields + 1).Select(i => "\"F" + i + "\"")) + "]}", "fields" },
        };

        [Theory]
        [MemberData(nameof(BadCalls))]
        public void BadArguments_AreRefusedWithAHint_AndNothingChanges(string tool, string json, string hint)
        {
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(tool, json);
            Assert.Contains(hint, error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.False(_h.Revit.InTransaction);
        }

        [Fact]
        public void Section_TopAboveTheHighestLevelWithHeight_AndBottomLevelOnly_GoFromTheLevel()
        {
            JsonValue result = _h.Ok(ViewTools.CreateViews, Section("\"bottom_level\":\"Level 2\""));
            JsonValue view = result["views"][0];
            LevelInfo level2 = _h.Revit.Levels.Single(l => l.Name == "Level 2");
            LevelInfo top = _h.Revit.Levels.OrderBy(l => l.Elevation).Last();
            Assert.Equal(_h.Revit.Units.ToMm(level2.Elevation), view["bottom_elevation_mm"].AsDouble!.Value, 3);
            Assert.Equal(_h.Revit.Units.ToMm(top.Elevation) + ToolDefaults.SectionMarginMm, view["top_elevation_mm"].AsDouble!.Value, 3);
        }

        [Fact]
        public void Section_LooksToTheLeftOfStartToEnd_InEveryDirection()
        {
            // Đứng ở start nhìn về end: bên trái. Đông → nhìn bắc; bắc → nhìn tây; tây → nhìn nam; nam → nhìn đông.
            var cases = new[]
            {
                (sx: 0, sy: 0, ex: 5000, ey: 0, lx: 0.0, ly: 1.0),
                (sx: 0, sy: 0, ex: 0, ey: 5000, lx: -1.0, ly: 0.0),
                (sx: 5000, sy: 0, ex: 0, ey: 0, lx: 0.0, ly: -1.0),
                (sx: 0, sy: 5000, ex: 0, ey: 0, lx: 1.0, ly: 0.0),
            };
            foreach (var c in cases)
            {
                JsonValue view = _h.Ok(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":" + c.sx + ",\"y_mm\":" + c.sy + "},\"end\":{\"x_mm\":"
                    + c.ex + ",\"y_mm\":" + c.ey + "}}]}")["views"][0];
                Assert.Equal(c.lx, view["looking_toward"]["x"].AsDouble!.Value, 6);
                Assert.Equal(c.ly, view["looking_toward"]["y"].AsDouble!.Value, 6);
            }
        }

        // ---------------- view_ids: view mẫu, view trên sheet khác, bảng thống kê, phần tử không phải view ----------------

        [Fact]
        public void ViewIds_ThatAreNotPlaceableViews_AreRefusedBeforeRevit_WithAHint()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(5000, 0));
            FakeElement plan = _h.Revit.Nc3Views().First();
            FakeElement other = _h.Revit.Nc3AddSheet("A100", "Old sheet");
            _h.Revit.Nc3PlaceOnSheet(plan, other);
            FakeElement schedule = _h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors);
            TypeInfo titleBlockType = _h.Revit.Types.First(t => t.Kind == TypeKind.TitleBlock);
            string before = _h.Revit.Fingerprint();

            Assert.Contains("not a view", Sheet(wall.Id));
            Assert.Contains("not a view", Sheet(titleBlockType.Id));
            Assert.Contains("already on sheet A100", Sheet(plan.Id));
            Assert.Contains("Duplicate View", Sheet(plan.Id));
            Assert.Contains("schedule", Sheet(schedule.Id));
            Assert.Contains("a sheet cannot be placed", Sheet(other.Id));

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ViewTemplate_IsNotListed_AndCannotBePlaced()
        {
            // Revit thật bỏ view mẫu khỏi GetNc3Views; Revit giả không có view mẫu, nên giả một view không có trong danh sách: lệnh
            // phải từ chối mọi id không do GetNc3Views trả về (không tự đoán là view).
            FakeElement template = _h.Revit.AddElement("View Templates", "Architectural Plan Template");
            template.InListElements = false;
            Assert.DoesNotContain(_h.Ok(ViewTools.ListViews, "{}")["views"].Items, v => v["id"].AsInt64 == template.Id);
            Assert.Contains("templates are not placeable", Sheet(template.Id));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void SameViewTwice_OnTheSameSheet_IsRefused_EvenALegend()
        {
            FakeElement legend = _h.Revit.Nc3AddView(Nc3ViewKind.Legend, "Legend 1");
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"L1\",\"name\":\"X\",\"view_ids\":[" + legend.Id + "," + legend.Id + "]}]}");
            Assert.Contains("twice", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Legend_OnTwoNewSheetsInOneCall_IsAllowed_LikeInTwoCalls()
        {
            // Chú giải đặt được lên nhiều sheet (Quyết định tự chọn 6 của N3); một lần gọi hay hai lần gọi phải như nhau.
            FakeElement legend = _h.Revit.Nc3AddView(Nc3ViewKind.Legend, "Legend 1");
            JsonValue result = _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"L1\",\"name\":\"X\",\"view_ids\":[" + legend.Id + "]},"
                + "{\"number\":\"L2\",\"name\":\"Y\",\"view_ids\":[" + legend.Id + "]}]}");
            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(2, _h.Revit.Nc3Viewports().Count(v => v.TypeId == legend.Id));
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void NonLegendView_OnTwoNewSheetsInOneCall_IsRefused()
        {
            FakeElement plan = _h.Revit.Nc3Views().First();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"P1\",\"name\":\"X\",\"view_ids\":[" + plan.Id + "]},"
                + "{\"number\":\"P2\",\"name\":\"Y\",\"view_ids\":[" + plan.Id + "]}]}");
            Assert.Contains("one sheet only", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void SeveralTitleBlocks_ErrorListsThemAll_AndNamesTheSheet_ModelUnchanged()
        {
            _h.Revit.AddType(TypeKind.TitleBlock, "A3 metric", "A3", "Title Blocks");
            _h.Revit.AddType(TypeKind.TitleBlock, "A0 metric", "A0", "Title Blocks");
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"A101\",\"name\":\"X\",\"title_block\":\"A1 metric: A1\"},{\"number\":\"A102\",\"name\":\"Y\"}]}");
            Assert.Contains("sheets[1].title_block", error);
            Assert.Contains("A0 metric: A0", error);
            Assert.Contains("A1 metric: A1", error);
            Assert.Contains("A3 metric: A3", error);
            Assert.True(error.IndexOf("A0 metric", StringComparison.Ordinal) < error.IndexOf("A3 metric", StringComparison.Ordinal), "danh sách sắp theo chữ");
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        // ---------------- Ngưỡng cộng dồn trong một lượt ----------------

        [Fact]
        public void SheetsWithViewports_AddUpAcrossCallsInOneTurn_ThenAsk_AndDeclineLeavesTheModel()
        {
            // Mỗi lần gọi dưới ngưỡng (5 sheet × 8 view = 45 phần tử), lần sau cộng dồn vượt 50 thì hỏi; khung view tính vào tổng.
            _h.NewTurn();
            List<FakeElement> drafts = Enumerable.Range(0, 80).Select(i => _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "D" + i.ToString("D2"))).ToList();
            _h.Ok(SheetTools.CreateSheets, Sheets("A", 5, drafts.Take(40).ToList()));
            Assert.Empty(_h.Confirmation.Asked);

            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            string error = _h.Fail(SheetTools.CreateSheets, Sheets("B", 1, drafts.Skip(40).Take(5).ToList()));
            Assert.Contains("declined", error);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(6, asked.ElementCount);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Single(_h.Revit.Committed);

            // Lượt mới đếm lại từ 0: cùng lời gọi chạy không hỏi.
            _h.NewTurn();
            _h.Confirmation.Answer = true;
            _h.Ok(SheetTools.CreateSheets, Sheets("B", 1, drafts.Skip(40).Take(5).ToList()));
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(2, _h.Revit.Committed.Count);
        }

        [Fact]
        public void ViewsThenSheetsThenSchedule_AddUpInOneTurn()
        {
            // Ba lệnh N3 khác nhau trong một lượt: 20 view + 4 sheet kèm 5 khung view mỗi sheet (24) = 44, rồi một bảng thống kê
            // (45), rồi thêm 6 view (51) thì hỏi.
            _h.NewTurn();
            JsonValue views = _h.Ok(ViewTools.CreateViews, "{\"views\":[" + string.Join(",", Enumerable.Range(0, 20).Select(i => "{\"kind\":\"3d\"}")) + "]}");
            List<long> ids = views["views"].Items.Select(v => v["id"].AsInt64!.Value).ToList();
            string sheets = string.Join(",", Enumerable.Range(0, 4).Select(s => "{\"number\":\"C" + s + "\",\"name\":\"S\",\"view_ids\":["
                + string.Join(",", ids.Skip(s * 5).Take(5)) + "]}"));
            _h.Ok(SheetTools.CreateSheets, "{\"sheets\":[" + sheets + "]}");
            _h.Ok(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"]}");
            Assert.Empty(_h.Confirmation.Asked);

            _h.Confirmation.Answer = false;
            Assert.Contains("declined", _h.Fail(ViewTools.CreateViews, "{\"views\":[" + string.Join(",", Enumerable.Range(0, 6).Select(i => "{\"kind\":\"3d\"}")) + "]}"));
            Assert.Equal(6, _h.Confirmation.Asked.Single().ElementCount);
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(3, _h.Revit.Committed.Count);
        }

        [Fact]
        public void DeclinedCall_DoesNotCountTowardsTheTurn()
        {
            // Lời gọi bị từ chối không cộng vào tổng: sau đó một lời gọi nhỏ vẫn chạy mà không hỏi lại nếu tổng đã làm dưới ngưỡng.
            _h.NewTurn();
            List<FakeElement> drafts = Enumerable.Range(0, 60).Select(i => _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "E" + i.ToString("D2"))).ToList();
            _h.Confirmation.Answer = false;
            _h.Fail(SheetTools.CreateSheets, Sheets("D", 7, drafts.Take(56).ToList()));
            Assert.Single(_h.Confirmation.Asked);
            _h.Ok(SheetTools.CreateSheets, Sheets("E", 1, drafts.Skip(56).Take(4).ToList()));
            Assert.Single(_h.Confirmation.Asked);
        }

        // ---------------- Tài liệu chỉ đọc, family editor, phần tử người khác giữ ----------------

        [Theory]
        [InlineData(ToolErrors.ReadOnlyDocument)]
        [InlineData(ToolErrors.FamilyDocument)]
        public void WritesRefused_OnReadOnlyOrFamilyDocument_ListViewsStillAnswers(string problem)
        {
            FakeElement drafting = _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Detail 1");
            _h.Revit.Problem = problem;
            _h.Revit.ProblemOnlyForWrite = true;
            string before = _h.Revit.Fingerprint();
            Assert.Equal(problem, _h.Fail(ViewTools.CreateViews, "{\"views\":[{\"kind\":\"3d\"}]}"));
            Assert.Equal(problem, _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"F1\",\"name\":\"X\",\"view_ids\":[" + drafting.Id + "]}]}"));
            Assert.Equal(problem, _h.Fail(ScheduleTools.CreateSchedule, "{\"category\":\"doors\",\"fields\":[\"Type\"]}"));
            _h.Ok(ViewTools.ListViews, "{}");
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void OneViewOwnedByAnotherUser_AmongSeveralSheets_RefusesTheWholeCall()
        {
            List<FakeElement> drafts = Enumerable.Range(0, 3).Select(i => _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "W" + i)).ToList();
            _h.Revit.OwnedByOthers[drafts[2].Id] = "colleague";
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"W1\",\"name\":\"X\",\"view_ids\":[" + drafts[0].Id + "," + drafts[1].Id
                + "]},{\"number\":\"W2\",\"name\":\"Y\",\"view_ids\":[" + drafts[2].Id + "]}]}");
            Assert.Contains("colleague", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void FailureOnTheSecondSheet_RollsBackTheFirst()
        {
            FakeElement good = _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Good");
            FakeElement empty = _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Empty");
            empty.Extra["nc3.empty"] = true;
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"G1\",\"name\":\"X\",\"view_ids\":[" + good.Id + "]},{\"number\":\"G2\",\"name\":\"Y\","
                + "\"view_ids\":[" + empty.Id + "]}]}");
            Assert.Contains("Nothing was changed", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Single(_h.Revit.RolledBack);
        }

        // ---------------- Mặt cắt tự xoá view vừa tạo: chỗ xoá duy nhất ngoài delete_elements ----------------

        [Fact]
        public void SectionSelfCheck_IsTheOnlyOtherDelete_AndCanOnlyDeleteTheViewItJustCreated()
        {
            string tools = RepoLayout.PathOf("src", "AIchatREVIT.Tools");
            var callers = new List<string>();
            foreach (string file in Directory.EnumerateFiles(tools, "*.cs"))
            {
                string code = StripComments(File.ReadAllText(file));
                foreach (Match call in Regex.Matches(code, @"(?<![\w.])Delete\s*\("))
                {
                    callers.Add(Path.GetFileName(file) + ": " + code.Substring(call.Index, Math.Min(80, code.Length - call.Index)).Split('\n')[0].Trim());
                }

                Assert.DoesNotMatch(@"\.\s*Delete\s*\(\s*(?!ids\.Select)", code.Replace("_doc.Delete(ids.Select", string.Empty));
            }

            // RevitWriter.cs: định nghĩa Delete (gọi Document.Delete); RevitWriter.Nc3.cs: đúng một lời gọi, với đúng id mặt cắt vừa tạo.
            // RevitWriter.Lv1L2.cs (lỗi dùng thử S9): đúng một lời gọi, với danh sách của RoomAutoCleanup (chỉ phòng vừa tạo, diện tích 0).
            // RevitWriter.Lv1L1.cs (lỗi dùng thử S10): đúng một lời gọi, với lan can gắn với cầu thang vừa tạo và chưa có trước lệnh.
            Assert.Equal(4, callers.Count);
            Assert.Contains("RevitWriter.Lv1L1.cs: Delete(own);", callers);
            string follow = StripComments(File.ReadAllText(Path.Combine(tools, "RevitWriter.Lv1L1.cs")));
            string remove = Body(follow, "private int RemoveOwnRailings(");
            Assert.Matches(@"var stairs = \(Autodesk\.Revit\.DB\.Architecture\.Stairs\)_doc\.GetElement\(stairsId\);\s*IReadOnlyList<long> own = StairsRailingCleanup\.Plan\(stairs\.GetAssociatedRailings\(\)\.Select\(RevitCompat\.IdValue\), before\);", remove);
            Assert.Single(Regex.Matches(remove, @"\bown\s*=").Cast<Match>());
            // Ảnh chụp "lan can có trước" lấy TRƯỚC khi cầu thang được tạo, và chỉ khi khách xin railings:false; gỡ chỉ được gọi từ một chỗ,
            // với id cầu thang của chính lệnh.
            string creator = Body(StripComments(File.ReadAllText(Path.Combine(tools, "RevitWriter.Nc2.cs"))), "public CreatedStairs CreateStraightStairs(");
            Assert.Matches(@"HashSet<long>\? railingsBefore = request\.RemoveRailings \? AllRailingIds\(\) : null;[\s\S]*ElementId stairsId = RevitTransactions\.StartNewStairs\(", creator);
            Assert.Single(Regex.Matches(follow, @"RemoveOwnRailings\(stairsId, railingsBefore\)").Cast<Match>());
            Assert.Equal(2, Regex.Matches(follow, @"\bRemoveOwnRailings\(").Count);
            Assert.Contains("RevitWriter.Lv1L2.cs: Delete(cleanup.Remove);", callers);
            string rooms = Body(StripComments(File.ReadAllText(Path.Combine(tools, "RevitWriter.Lv1L2.cs"))), "public AutoRooms Lv1L2CreateRoomsAuto(");
            Assert.Matches(@"var before = new HashSet<long>\(new FilteredElementCollector\(_doc\)\.OfCategory\(BuiltInCategory\.OST_Rooms\)[^;]*;\s*ICollection<ElementId> ids = _doc\.Create\.NewRooms2\(level\);", rooms);
            Assert.Matches(@"RoomAutoCleanup cleanup = RoomAutoCleanup\.Plan\(created, before\);\s*if \(cleanup\.Remove\.Count > 0\)\s*\{\s*Delete\(cleanup\.Remove\);", rooms);
            Assert.Single(Regex.Matches(rooms, @"\bcleanup\s*=").Cast<Match>());
            Assert.Contains(callers, c => c.StartsWith("RevitWriter.cs: Delete(IReadOnlyList<long> ids)", StringComparison.Ordinal));
            Assert.Contains("RevitWriter.Nc3.cs: Delete(new[] { RevitCompat.IdValue(section.Id) });", callers);

            // Lời gọi nằm trong CreateNc3Section, ngay sau khi chính hàm đó dựng mặt cắt và kiểm hướng ngược; biến section không
            // được gán từ chỗ nào khác ngoài Nc3NewSection (không lấy phần tử có sẵn của mô hình).
            string writer = StripComments(File.ReadAllText(Path.Combine(tools, "RevitWriter.Nc3.cs")));
            string method = Body(writer, "public Nc3CreatedView CreateNc3Section(");
            Assert.Matches(@"ViewSection section = Nc3NewSection\([^;]*flipped: false\);\s*if \(section\.ViewDirection\.DotProduct\(towardViewer\) < 0\)\s*\{\s*Delete\(new\[\] \{ RevitCompat\.IdValue\(section\.Id\) \}\);\s*section = Nc3NewSection\([^;]*flipped: true\);", method);
            Assert.Equal(2, Regex.Matches(method, @"\bsection\s*=").Count);
            Assert.Equal(2, Regex.Matches(method, @"Nc3NewSection\(").Count);
            string build = Body(writer, "private ViewSection Nc3NewSection(");
            Assert.Contains("ViewSection.CreateSection(_doc", build);
            Assert.DoesNotContain("GetElement", build);

            // Mặt cắt không khai là lệnh xoá, cổng vẫn hỏi đúng số view; không có đường nào khác từ lớp lệnh tới writer.Delete.
            Assert.False(ToolCatalog.CreateAll().Single(t => t.Name == ViewTools.CreateViews).Destructive);
            foreach (string file in new[] { "ViewTools.cs", "SheetTools.cs", "ScheduleTools.cs" })
            {
                string code = StripComments(File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Groups", file)));
                Assert.DoesNotMatch(@"\.Delete\s*\(", code);
            }

            Assert.DoesNotMatch(@"\bDelete\b", StripComments(File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Backend.Nc3.cs"))));
        }

        [Fact]
        public void Sections_DeclareOnlyTheViewsTheyCreate_AndUndoLeavesThePreviousModel()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = _h.Revit.Fingerprint();
            _h.NewTurn();
            JsonValue result = _h.Ok(ViewTools.CreateViews, "{\"views\":[" + string.Join(",", Enumerable.Range(0, ToolLimits.MaxViews).Select(i =>
                "{\"kind\":\"section\",\"start\":{\"x_mm\":" + (i * 100) + ",\"y_mm\":-1000},\"end\":{\"x_mm\":" + (i * 100) + ",\"y_mm\":1000}}")) + "]}");
            Assert.Equal(ToolLimits.MaxViews, result["created"].AsInt64);
            Assert.NotNull(_h.Revit.Find(wall.Id));
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal("AIchatREVIT: create_views", Assert.Single(_h.Revit.Committed));
            _h.Revit.Undo();
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        // ---------------- Hợp đồng list_views cho N4 / N6 ----------------

        [Fact]
        public void ListViews_Contract_KindNamesAndKeysStayStable()
        {
            Assert.Equal(new[] { "floor_plan", "ceiling_plan", "structural_plan", "area_plan", "elevation", "section", "detail", "3d", "drafting", "legend",
                "sheet", "schedule", "other" }, ViewTools.KindNames.Select(k => k.Key));
            Assert.Equal(Enum.GetValues(typeof(Nc3ViewKind)).Length, ViewTools.KindNames.Count);
            foreach (KeyValuePair<string, Nc3ViewKind> pair in ViewTools.KindNames)
            {
                Assert.Equal(pair.Value, ViewTools.ParseKind(pair.Key));
                Assert.Equal(pair.Key, ViewTools.KindName(pair.Value));
            }

            var plan = new Nc3ViewInfo(11, "Level 1", Nc3ViewKind.FloorPlan)
            {
                LevelId = 5,
                LevelName = "Level 1",
                Scale = 100,
                IsActive = true,
                OnSheets = new[] { new Nc3SheetRef(20, "A101", "Plans") },
            };
            Assert.Equal("{\"id\":11,\"name\":\"Level 1\",\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"scale\":100,\"on_sheets\":[{\"id\":20,\"number\":\"A101\",\"name\":\"Plans\"}],\"active\":true}",
                ViewTools.ViewJson(plan).ToJson());
            var sheet = new Nc3ViewInfo(20, "Plans", Nc3ViewKind.Sheet) { SheetNumber = "A101", PlacedViewCount = 1 };
            Assert.Equal("{\"id\":20,\"name\":\"Plans\",\"kind\":\"sheet\",\"number\":\"A101\",\"views_on_sheet\":1}", ViewTools.ViewJson(sheet).ToJson());
            var section = new Nc3ViewInfo(30, "Section 1", Nc3ViewKind.Section) { Scale = 50 };
            Assert.Equal("{\"id\":30,\"name\":\"Section 1\",\"kind\":\"section\",\"scale\":50}", ViewTools.ViewJson(section).ToJson());

            JsonValue page = _h.Ok(ViewTools.ListViews, "{\"limit\":2}");
            Assert.Equal(new[] { "kind", "total", "offset", "returned", "views", "note" }, Keys(page));
            JsonValue all = _h.Ok(ViewTools.ListViews, "{}");
            Assert.Equal(new[] { "kind", "total", "offset", "returned", "views" }, Keys(all));

            // Bàn giao N3 ghi hợp đồng này: mỗi khoá có trong bảng "list_views cho đợt sau".
            string handover = File.ReadAllText(RepoLayout.PathOf("docs", "ban-giao", "nc3.md"));
            foreach (string key in new[] { "`id`", "`name`", "`kind`", "`number`, `views_on_sheet`", "`level`", "`scale`", "`on_sheets`", "`active`" })
            {
                Assert.Contains("| " + key + " |", handover);
            }
        }

        [Fact]
        public void ListViews_OffsetPastTheEnd_SaysSo_AndPagesNeverOverlapOrSkip()
        {
            for (int i = 0; i < 25; i++)
            {
                _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Page view " + i.ToString("D2"));
            }

            var seen = new List<long>();
            int offset = 0;
            while (true)
            {
                JsonValue page = _h.Ok(ViewTools.ListViews, "{\"kind\":\"drafting\",\"limit\":7,\"offset\":" + offset + "}");
                List<long> ids = page["views"].Items.Select(v => v["id"].AsInt64!.Value).ToList();
                seen.AddRange(ids);
                if (!page["note"].HasValue)
                {
                    break;
                }

                offset = int.Parse(Regex.Match(page["note"].AsString!, @"offset=(\d+)").Groups[1].Value);
            }

            Assert.Equal(25, seen.Count);
            Assert.Equal(25, seen.Distinct().Count());

            JsonValue past = _h.Ok(ViewTools.ListViews, "{\"kind\":\"drafting\",\"offset\":100}");
            Assert.Equal(0, past["returned"].AsInt64);
            Assert.Equal(25, past["total"].AsInt64);
            Assert.Contains("offset", past["note"].AsString);
        }

        // ---------------- Con số mới của N3 nằm trong bảng chờ duyệt ----------------

        [Fact]
        public void EveryNumberInToolLimitsNc3_IsInTheApprovalTableOfTheHandover()
        {
            string limits = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "ToolLimits.Nc3.cs"));
            List<string> names = Regex.Matches(limits, @"public const (?:int|double) (\w+) =").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.Equal(13, names.Count);
            string handover = File.ReadAllText(RepoLayout.PathOf("docs", "ban-giao", "nc3.md"));
            int start = handover.IndexOf("## Con số chờ chủ dự án duyệt", StringComparison.Ordinal);
            string table = handover.Substring(start, handover.IndexOf("\n## ", start + 5, StringComparison.Ordinal) - start);
            foreach (string name in names)
            {
                Assert.Contains("`" + name + "`", table);
            }
        }

        // ---------------- Phụ trợ ----------------

        private static string Section(string extra) =>
            "{\"views\":[{\"kind\":\"section\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":0}," + extra + "}]}";

        private string Sheet(long viewId) => _h.Fail(SheetTools.CreateSheets, "{\"sheets\":[{\"number\":\"Z1\",\"name\":\"X\",\"view_ids\":[" + viewId + "]}]}");

        private static string Sheets(string prefix, int count, List<FakeElement> views)
        {
            int per = (views.Count + count - 1) / count;
            return "{\"sheets\":[" + string.Join(",", Enumerable.Range(0, count).Select(s => "{\"number\":\"" + prefix + s + "\",\"name\":\"S\",\"view_ids\":["
                + string.Join(",", views.Skip(s * per).Take(per).Select(v => v.Id)) + "]}")) + "]}";
        }

        private static List<string> Keys(JsonValue value) => value.Properties.Select(p => p.Key).ToList();

        private static string StripComments(string code) => Regex.Replace(code, @"//.*|/\*[\s\S]*?\*/", string.Empty);

        /// <summary>Thân hàm bắt đầu ở <paramref name="signature"/> (đếm ngoặc nhọn).</summary>
        private static string Body(string code, string signature)
        {
            int start = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature);
            int open = code.IndexOf('{', start);
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                depth += code[i] == '{' ? 1 : code[i] == '}' ? -1 : 0;
                if (depth == 0)
                {
                    return code.Substring(start, i - start + 1);
                }
            }

            throw new InvalidOperationException(signature);
        }
    }
}
