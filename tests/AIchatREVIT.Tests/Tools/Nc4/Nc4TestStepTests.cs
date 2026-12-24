using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc4
{
    /// <summary>
    /// Bước test N4 (agent khác agent viết, 09/12/2026): ngưỡng hỏi lại cộng dồn khi gắn tag theo nhóm trên mô hình lớn, mọi loại view
    /// không phải mặt bằng (kể cả view đang mở và view template), family editor, phần tử người khác giữ, số biên / rất lớn, kết quả lớn
    /// vẫn là JSON hợp lệ dưới trần. Chi tiết ở docs/ban-giao/nc4-test.md.
    /// </summary>
    public sealed class Nc4TestStepTests : IDisposable
    {
        private const string GridDims = "\"dimensions\":[{\"grids\":[\"1\",\"2\"]}]";

        private readonly ToolHarness _h = new ToolHarness();
        private readonly Nc4Model _m;

        public Nc4TestStepTests()
        {
            _m = Nc4Model.Build(_h.Revit);
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ---------------- Ngưỡng hỏi lại cộng dồn ----------------

        [Fact]
        public void GroupTagging_OnALargeModel_ManyCallsUnderTheThreshold_AddUpInTheTurn()
        {
            AddDoors(20, -500);
            AddWindows(20, -900);
            _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "Standard", "Wall Tags");
            _h.NewTurn();

            // 23 cửa, 21 cửa sổ, 2 đường kích thước, 2 phòng: 48, chưa quá 50, không hỏi.
            Assert.Equal(23, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}")["created"].AsInt64);
            Assert.Equal(21, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"windows\"]}")["created"].AsInt64);
            Assert.Equal(2, _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"2\",\"3\"]},{\"grids\":[\"A\",\"B\"]}]}")["created"].AsInt64);
            Assert.Equal(2, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"rooms\"]}")["created"].AsInt64);
            Assert.Empty(_h.Confirmation.Asked);

            // Gọi lại khi mọi cửa đã có tag: không tạo gì, không cộng, không hỏi.
            Assert.Equal(0, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}")["created"].AsInt64);
            Assert.Empty(_h.Confirmation.Asked);

            // 5 tường: 48 + 5 = 53 > 50, hỏi một lần; hộp hỏi ghi 48 phần tử trước đó trong lượt.
            Assert.Equal(5, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"walls\"]}")["created"].AsInt64);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(5, asked.ElementCount);
            Assert.Equal(48, asked.EarlierInTurn);
            Assert.Equal(53, asked.TurnTotal);
            Assert.Equal("Gắn tag cho 5 phần tử ở view \"Level 1\": 5 tường.", asked.Summary);

            // Khách đã xác nhận phần cộng dồn: lệnh nhỏ tiếp theo trong lượt không hỏi lại.
            Assert.Equal(1, _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"C\",\"D\"]}]}")["created"].AsInt64);
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(51, _h.Revit.Nc4Tags().Count);
            Assert.Equal(3, _h.Revit.Nc4Dimensions().Count);
        }

        [Fact]
        public void OnlyUntagged_DeclaresOnlyTheNewTagsToTheGate_AndADeclineKeepsTheEarlierCalls()
        {
            List<FakeElement> doors = AddDoors(60, -500);
            foreach (FakeElement door in doors.Take(25))
            {
                _h.Revit.Nc4AddTag(_m.Plan1, door);
            }

            _h.NewTurn();

            // 63 cửa, 25 đã có tag: chỉ 38 tag mới, cổng nhận 38 (không phải 63), không hỏi.
            JsonValue first = _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}");
            Assert.Equal(38, first["created"].AsInt64);
            Assert.Equal(25, first["already_tagged"].Count);
            Assert.Empty(_h.Confirmation.Asked);

            // Tag lại cả 63 cửa (only_untagged=false): 38 + 63 > 50, hỏi; khách bấm Không thì không có tag nào thêm, 38 tag trước còn nguyên.
            _h.Confirmation.Answer = false;
            string declined = _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"],\"only_untagged\":false}");
            Assert.Contains("declined", declined);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(63, asked.ElementCount);
            Assert.Equal(38, asked.EarlierInTurn);
            Assert.Equal(25 + 38, _h.Revit.Nc4Tags().Count);
            Assert.Equal(new[] { "AIchatREVIT: tag_elements" }, _h.Revit.Committed);

            // Lượt mới: bộ đếm về 0.
            _h.NewTurn();
            _h.Confirmation.Answer = true;
            Assert.Equal(1, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"windows\"]}")["created"].AsInt64);
            Assert.Single(_h.Confirmation.Asked);
        }

        [Fact]
        public void ExactlyFiftyInATurn_DoesNotAsk_TheFiftyFirstDoes()
        {
            AddDoors(47, -500);
            _h.NewTurn();
            Assert.Equal(50, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}")["created"].AsInt64);
            Assert.Empty(_h.Confirmation.Asked);

            Assert.Equal(1, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"windows\"]}")["created"].AsInt64);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(50, asked.EarlierInTurn);

            // Một lệnh riêng lẻ đúng 50 đường kích thước: không hỏi; 51 thì schema chặn trước khi chạm Revit.
            _h.NewTurn();
            string fifty = "{\"dimensions\":[" + string.Join(",", Enumerable.Repeat("{\"grids\":[\"1\",\"2\"]}", ToolLimits.MaxDimensions)) + "]}";
            Assert.Equal(ToolLimits.MaxDimensions, _h.Ok(AnnotationTools.CreateDimensions, fifty)["created"].AsInt64);
            Assert.Single(_h.Confirmation.Asked);
        }

        // ---------------- View không phải mặt bằng ----------------

        [Fact]
        public void EveryNonPlanView_IsRefusedByBothTools_WithAHint_ByIdByNameAndAsTheActiveView()
        {
            var views = new List<FakeElement>
            {
                _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "{3D}"),
                _h.Revit.Nc3AddView(Nc3ViewKind.Section, "Section 1"),
                _h.Revit.Nc3AddView(Nc3ViewKind.Elevation, "Elev X"),
                _h.Revit.Nc3AddView(Nc3ViewKind.Detail, "Callout 1"),
                _h.Revit.Nc3AddView(Nc3ViewKind.Drafting, "Drafting 1"),
                _h.Revit.Nc3AddView(Nc3ViewKind.Legend, "Legend 1"),
                _h.Revit.Nc3AddSheet("A101", "Plans"),
                _h.Revit.Nc3AddSchedule("Door Schedule", Nc3ScheduleCategory.Doors),
            };
            string[] calls =
            {
                AnnotationTools.CreateDimensions + "|" + GridDims,
                AnnotationTools.TagElements + "|\"categories\":[\"doors\"]",
            };

            foreach (FakeElement view in views)
            {
                foreach (string call in calls)
                {
                    string tool = call.Split('|')[0];
                    string rest = call.Split('|')[1];

                    // Vẽ shop A6: gắn tag được trên mặt cắt, mặt đứng, chi tiết (ShopTakeoffToolTests); kích thước theo trục thiếu through vẫn bị từ chối.
                    if (tool == AnnotationTools.TagElements && view.Extra.TryGetValue("nc3.kind", out object? kind)
                        && kind is "Section" or "Elevation" or "Detail")
                    {
                        continue;
                    }

                    AssertRefusedAsNotAPlan(_h.Fail(tool, "{\"view_id\":" + view.Id + "," + rest + "}"), view);
                    AssertRefusedAsNotAPlan(_h.Fail(tool, "{\"view\":\"" + view.Name + "\"," + rest + "}"), view);

                    // View đang mở là view đó (khách đang đứng ở sheet, 3D…), Claude không nêu view.
                    SetActive(view);
                    AssertRefusedAsNotAPlan(_h.Fail(tool, "{" + rest + "}"), view);
                    SetActive(_m.Plan1);
                }
            }

            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ViewTemplates_AreNotOfferedAsViews_AndTheErrorSaysSoWithAHint()
        {
            // Revit thật không đưa view template vào list_views (RevitBackend.Nc3: bỏ IsTemplate); Revit giả: id không phải view.
            FakeElement template = _h.Revit.AddElement("View Templates", "Architectural Plan");
            template.InListElements = false;
            foreach (string tool in new[] { AnnotationTools.CreateDimensions, AnnotationTools.TagElements })
            {
                string rest = tool == AnnotationTools.CreateDimensions ? GridDims : "\"categories\":[\"doors\"]";
                string byId = _h.Fail(tool, "{\"view_id\":" + template.Id + "," + rest + "}");
                Assert.Contains("no view has id " + template.Id, byId);
                Assert.Contains("view templates are not views", byId);
                Assert.Contains("list_views", byId);
                Assert.Contains("Nothing was changed", byId);

                string byName = _h.Fail(tool, "{\"view\":\"Architectural Plan\"," + rest + "}");
                Assert.Contains("No view named", byName);
                Assert.Contains("View templates are not views", byName);
                Assert.Contains("list_views", byName);
            }

            Assert.Empty(_h.Revit.Committed);
        }

        // ---------------- Tài liệu, workshared ----------------

        [Fact]
        public void FamilyEditor_RefusesBothTools_BeforeAnyWrite()
        {
            _h.Revit.Problem = ToolErrors.FamilyDocument;
            _h.Revit.ProblemOnlyForWrite = true;
            Assert.Equal(ToolErrors.FamilyDocument, _h.Fail(AnnotationTools.CreateDimensions, "{" + GridDims + "}"));
            Assert.Equal(ToolErrors.FamilyDocument, _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}"));
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.Nc4Tags());
            Assert.Empty(_h.Revit.Nc4Dimensions());
        }

        [Fact]
        public void ElementsOwnedByOthers_CanStillBeDimensionedAndTagged_BecauseNothingOfTheirsChanges()
        {
            // Quyết định tự chọn 8 của N4: kích thước và tag là phần tử mới, không sửa phần tử được đo / gắn tag, nên không kiểm người
            // khác giữ (Revit cũng không đòi mượn). Test giữ hành vi này; checklist N4 có bước thử trên Revit thật có làm việc nhóm.
            _h.Revit.OwnedByOthers[_m.WallA.Id] = "anna";
            _h.Revit.OwnedByOthers[_m.WallE.Id] = "anna";
            _h.Revit.OwnedByOthers[_m.Doors[0].Id] = "anna";
            Assert.Equal(1, _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.WallA.Id + "," + _m.WallE.Id + "]}]}")["created"].AsInt64);
            Assert.Equal(1, _h.Ok(AnnotationTools.TagElements, "{\"element_ids\":[" + _m.Doors[0].Id + "]}")["created"].AsInt64);
            Assert.Equal(0, _h.Revit.OwnershipChecks);
        }

        // ---------------- Số biên, rất lớn, id sai ----------------

        [Fact]
        public void HugeOrMalformedNumbers_AndWrongIds_AreRefusedBeforeRevitIsTouched()
        {
            string Dim(string item) => _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[" + item + "]}");
            Assert.Contains("Invalid arguments", Dim("{\"grids\":[\"1\",\"2\"],\"offset_mm\":1e400}"));
            Assert.Contains("Invalid arguments", Dim("{\"grids\":[\"1\",\"2\"],\"offset_mm\":-1e400}"));
            Assert.Contains("Invalid arguments", Dim("{\"grids\":[\"1\",\"2\"],\"through\":{\"x_mm\":1e400,\"y_mm\":0}}"));
            Assert.Contains("Invalid arguments", Dim("{\"grids\":[\"1\",\"2\"],\"through\":{\"x_mm\":\"NaN\",\"y_mm\":0}}"));
            Assert.Contains("Invalid arguments", Dim("{\"grids\":[\"1\",\"2\"],\"offset_mm\":\"800\"}"));
            Assert.Contains("Invalid arguments", Dim("{\"wall_ids\":[0," + _m.WallA.Id + "]}"));
            Assert.Contains("Invalid arguments", Dim("{\"wall_ids\":[-5," + _m.WallA.Id + "]}"));
            Assert.Contains("Invalid arguments", Dim("{\"wall_ids\":[1.5," + _m.WallA.Id + "]}"));
            Assert.Contains("Invalid arguments", Dim("{\"grids\":[\"\",\"2\"]}"));
            string tooManyGrids = "{\"grids\":[" + string.Join(",", Enumerable.Range(0, ToolLimits.MaxDimensionReferences + 1).Select(i => "\"g" + i + "\"")) + "]}";
            Assert.Contains("Invalid arguments", Dim(tooManyGrids));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.CreateDimensions, "{\"view_id\":-1," + GridDims + "}"));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.CreateDimensions, "{\"view\":\"\"," + GridDims + "}"));

            string tooManyTags = "{\"element_ids\":[" + string.Join(",", Enumerable.Range(1, ToolLimits.MaxTags + 1)) + "]}";
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.TagElements, tooManyTags));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.TagElements, "{\"element_ids\":[0]}"));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"Doors\"]}"));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"],\"leader\":\"yes\"}"));
            Assert.Equal(0, _h.Revit.Nc4Reads);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void WrongKindsOfIds_AreRefusedWithAHint()
        {
            // Lưới trục, tag, kích thước, view đưa vào wall_ids / element_ids.
            FakeElement grid = _h.Revit.ElementsOf("Grids").First();
            string notAWall = _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"wall_ids\":[" + _m.WallA.Id + "," + grid.Id + "]}]}");
            Assert.Contains("is not a wall", notAWall);
            Assert.Contains("list_elements", notAWall);

            _h.Ok(AnnotationTools.CreateDimensions, "{" + GridDims + "}");
            _h.Ok(AnnotationTools.TagElements, "{\"element_ids\":[" + _m.Doors[0].Id + "]}");
            long tagId = _h.Revit.Nc4Tags().Single().Id;
            long dimensionId = _h.Revit.Nc4Dimensions().Single().Id;
            foreach (long id in new[] { tagId, dimensionId, grid.Id, _m.Plan1.Id })
            {
                string error = _h.Fail(AnnotationTools.TagElements, "{\"element_ids\":[" + id + "]}");
                Assert.Contains("is not a door, window, room, wall, column or beam", error);
                Assert.Contains("Nothing was changed", error);
            }

            // Tên trục là tên tầng: không có trục đó, liệt kê trục có sẵn.
            Assert.Contains("list_elements with category=grid", _h.Fail(AnnotationTools.CreateDimensions, "{\"dimensions\":[{\"grids\":[\"1\",\"Level 1\"]}]}"));
            Assert.Equal(2, _h.Revit.Committed.Count);
        }

        [Fact]
        public void WallDimension_Through_PlacesTheLine_OtherwiseItCrossesTheMiddleOfTheCommonLength()
        {
            // Cấy lỗi M22 (bước test N4): bỏ qua "through" của dãy tường mà không test nào đỏ.
            string walls = "\"wall_ids\":[" + _m.WallA.Id + "," + _m.WallE.Id + "]";
            JsonValue middle = _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{" + walls + "}]}")["dimensions"][0];
            Assert.Equal(12000, middle["line"]["start"]["x_mm"].AsDouble);
            Assert.Equal(12000, middle["line"]["end"]["x_mm"].AsDouble);

            JsonValue through = _h.Ok(AnnotationTools.CreateDimensions, "{\"dimensions\":[{" + walls + ",\"measure\":\"faces\",\"through\":{\"x_mm\":3500,\"y_mm\":-777}}]}")["dimensions"][0];
            Assert.Equal(3500, through["line"]["start"]["x_mm"].AsDouble);
            Assert.Equal(3500, through["line"]["end"]["x_mm"].AsDouble);
            Assert.Equal(new[] { 200.0, 17800, 200 }, through["segments_mm"].Items.Select(v => v.AsDouble!.Value));
        }

        // ---------------- Kết quả lớn ----------------

        [Fact]
        public void ThousandsOfAlreadyTaggedElements_StillGiveValidJsonUnderTheCap()
        {
            // Mô hình lớn: 9 000 cửa sổ (cùng cửa sổ của mô hình mẫu) đã có tag trong view. Trước bước test N4, danh sách already_tagged không có trần nên kết quả
            // vượt 40 000 ký tự và bị cắt giữa chừng.
            foreach (FakeElement window in AddWindows(9000, -900))
            {
                _h.Revit.Nc4AddTag(_m.Plan1, window);
            }

            _h.Revit.Nc4AddTag(_m.Plan1, _m.Window);

            McpToolResult none = _h.Call(AnnotationTools.TagElements, "{\"categories\":[\"windows\"]}");
            Assert.False(none.IsError, none.Text);
            Assert.True(none.Text.Length < ToolLimits.MaxResultChars, none.Text.Length.ToString(CultureInfo.InvariantCulture));
            JsonValue json = JsonParser.Parse(none.Text);
            Assert.Equal(0, json["created"].AsInt64);
            Assert.Equal(9001, json["already_tagged_count"].AsInt64);
            Assert.True(json["already_tagged"].Count < 9001);
            Assert.Contains("already has a tag", json["note"].AsString);
            Assert.Contains("already-tagged element ids are listed", json["note"].AsString);

            // Cùng lúc gắn đủ 500 tag mới (danh sách tag cũng bị cắt): vẫn JSON hợp lệ, dưới trần.
            AddDoors(ToolLimits.MaxTags - 3, -1300);
            foreach (FakeElement door in _h.Revit.ElementsOf("Doors").Where(d => d.LevelId == 1).ToList())
            {
                _h.Revit.Nc4AddTag(_m.Plan1, door);
            }

            AddDoors(ToolLimits.MaxTags, -1700);
            McpToolResult both = _h.Call(AnnotationTools.TagElements, "{\"categories\":[\"doors\",\"windows\"]}");
            Assert.False(both.IsError, both.Text);
            Assert.True(both.Text.Length < ToolLimits.MaxResultChars, both.Text.Length.ToString(CultureInfo.InvariantCulture));
            JsonValue all = JsonParser.Parse(both.Text);
            Assert.Equal(ToolLimits.MaxTags, all["created"].AsInt64);
            Assert.Equal(9001 + ToolLimits.MaxTags, all["already_tagged_count"].AsInt64);
            Assert.Contains("all were created", all["note"].AsString);
        }

        [Fact]
        public void TheLargestDimensionCall_StillGivesValidJsonUnderTheCap()
        {
            // 50 đường kích thước, mỗi đường đo hai mặt của 50 tường song song (99 khoảng): trước bước test N4 kết quả khoảng 100 000
            // ký tự, bị cắt giữa chừng thành JSON hỏng.
            var walls = new List<long>();
            for (int i = 0; i < ToolLimits.MaxDimensionReferences; i++)
            {
                double y = -100000 - (i * 1000.123);
                walls.Add(_h.Revit.AddWall(new XY(0, y), new XY(10000, y)).Id);
            }

            string item = "{\"wall_ids\":[" + string.Join(",", walls) + "],\"measure\":\"faces\"}";
            string call = "{\"dimensions\":[" + string.Join(",", Enumerable.Repeat(item, ToolLimits.MaxDimensions)) + "]}";
            McpToolResult result = _h.Call(AnnotationTools.CreateDimensions, call);
            Assert.False(result.IsError, result.Text);
            Assert.True(result.Text.Length < ToolLimits.MaxResultChars, result.Text.Length.ToString(CultureInfo.InvariantCulture));
            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Equal(ToolLimits.MaxDimensions, json["created"].AsInt64);
            Assert.True(json["dimensions"].Count < ToolLimits.MaxDimensions);
            Assert.Contains("all were created", json["note"].AsString);
            Assert.Equal((2 * ToolLimits.MaxDimensionReferences) - 1, json["dimensions"][0]["segments_mm"].Count);
            Assert.Equal(ToolLimits.MaxDimensions, _h.Revit.Nc4Dimensions().Count);
        }

        // ---------------- Hàm phụ ----------------

        private List<FakeElement> AddDoors(int count, double yMm) =>
            Enumerable.Range(0, count).Select(i => _h.Revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", 1, new XY(_h.Revit.Mm(100 * i), _h.Revit.Mm(yMm)))).ToList();

        private List<FakeElement> AddWindows(int count, double yMm) =>
            Enumerable.Range(0, count).Select(i => _h.Revit.AddElement("Windows", "M_Fixed: 0915 x 1220mm", 1, new XY(_h.Revit.Mm(100 * i), _h.Revit.Mm(yMm)))).ToList();

        private void SetActive(FakeElement view)
        {
            foreach (FakeElement v in _h.Revit.Nc3Views())
            {
                v.Extra.Remove("nc3.active");
            }

            view.Extra["nc3.active"] = true;
        }

        private static void AssertRefusedAsNotAPlan(string error, FakeElement view)
        {
            Assert.Contains("View \"" + view.Name + "\" is a", error);
            Assert.Contains("not a plan", error);
            Assert.True(error.Contains("list_views kind=floor_plan") || error.Contains("by hand (Annotate tab)"), error);
            Assert.Contains("Nothing was changed", error);
        }
    }
}
