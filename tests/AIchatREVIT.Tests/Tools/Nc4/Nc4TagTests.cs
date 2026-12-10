using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc4
{
    /// <summary>Đợt nâng cấp N4: <c>tag_elements</c> trên Revit giả (theo nhóm, theo id, bỏ phần tử đã có tag, loại tag, cổng an toàn).</summary>
    public sealed class Nc4TagTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly Nc4Model _m;

        public Nc4TagTests()
        {
            _m = Nc4Model.Build(_h.Revit);
        }

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        [Fact]
        public void EveryDoorAndRoomOfThePlan_IsTagged_InOneUndoStep_WithTheTextRevitShows()
        {
            JsonValue result = _h.Ok(AnnotationTools.TagElements, "{\"view\":\"Level 1\",\"categories\":[\"doors\",\"rooms\"]}");

            Assert.Equal(5, result["created"].AsInt64);
            Assert.Equal("Level 1", result["view"]["name"].AsString);
            Assert.Equal(new[] { "M_Door Tag: Standard", "M_Room Tag: Room Tag" }, result["tag_types"].Items.Select(v => v.AsString).OrderBy(s => s, StringComparer.Ordinal));
            Assert.False(result["leader"].AsBoolean);
            Assert.Equal(new[] { "D1", "D2", "D3", "Living 101", "Bedroom 102" },
                result["tags"].Items.Select(t => t["text"].AsString).OrderBy(s => s!.Length).ThenBy(s => s, StringComparer.Ordinal));
            Assert.Equal(_m.Doors.Select(d => d.Id).Concat(_m.Rooms.Select(r => r.Id)).OrderBy(i => i),
                result["tags"].Items.Select(t => t["element_id"].AsInt64!.Value).OrderBy(i => i));
            JsonValue firstDoor = result["tags"].Items.First(t => t["element_id"].AsInt64 == _m.Doors[0].Id);
            Assert.Equal("door", firstDoor["category"].AsString);
            Assert.Equal(3000, firstDoor["at"]["x_mm"].AsDouble);
            Assert.Empty(result["already_tagged"].Items);

            // Cửa ở tầng 2 và cửa sổ không bị gắn tag; một Transaction, một lần hoàn tác bỏ hết.
            Assert.DoesNotContain(_h.Revit.Nc4Tags(), t => (long)t.Extra["nc4.tagged"]! == _m.UpperDoor.Id || (long)t.Extra["nc4.tagged"]! == _m.Window.Id);
            Assert.Equal(new[] { "AIchatREVIT: tag_elements" }, _h.Revit.Committed);
            _h.Revit.Undo();
            Assert.Empty(_h.Revit.Nc4Tags());
        }

        [Fact]
        public void OnlyUntagged_LeavesOutElementsAlreadyTagged_ByDefault()
        {
            _h.Revit.Nc4AddTag(_m.Plan1, _m.Doors[1]);
            JsonValue result = _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}");
            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(new[] { _m.Doors[1].Id }, result["already_tagged"].Items.Select(v => v.AsInt64!.Value));

            // Gọi lại: mọi cửa đã có tag, không ghi gì, không mở Transaction.
            JsonValue again = _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}");
            Assert.Equal(0, again["created"].AsInt64);
            Assert.Contains("already has a tag", again["note"].AsString);
            Assert.Single(_h.Revit.Committed);

            // Tag ở view khác (tầng 1 trần) không tính.
            FakeElement ceiling = _h.Revit.Nc3Views().First(v => v.Name == "Level 1" && FakeRevit.Nc3KindOf(v) == Nc3ViewKind.CeilingPlan);
            Assert.Equal(3, _h.Ok(AnnotationTools.TagElements, "{\"view_id\":" + ceiling.Id + ",\"categories\":[\"doors\"]}")["created"].AsInt64);

            // only_untagged=false: gắn thêm tag cho cả cửa đã có.
            Assert.Equal(3, _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"],\"only_untagged\":false,\"leader\":true}")["created"].AsInt64);
            Assert.All(_h.Revit.Nc4Tags().Where(t => t.Extra.ContainsKey("nc4.leader") && (bool)t.Extra["nc4.leader"]!), t => Assert.Equal(_m.Plan1.Id, t.Extra["nc4.view"]));
        }

        [Fact]
        public void NothingOfTheCategoryInTheView_CreatesNothing_WithANote()
        {
            JsonValue result = _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"beams\"]}");
            Assert.Equal(0, result["created"].AsInt64);
            Assert.Contains("No element of these categories is visible", result["note"].AsString);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ElementIds_MustBeTaggableAndVisibleInTheView()
        {
            JsonValue ok = _h.Ok(AnnotationTools.TagElements, "{\"element_ids\":[" + _m.Window.Id + "," + _m.Window.Id + "]}");
            Assert.Equal(1, ok["created"].AsInt64);
            Assert.Equal("M_Window Tag: Standard", ok["tag_types"][0].AsString);

            string otherLevel = _h.Fail(AnnotationTools.TagElements, "{\"element_ids\":[" + _m.Doors[0].Id + "," + _m.UpperDoor.Id + "]}");
            Assert.Contains("element " + _m.UpperDoor.Id + " (Doors) is not a door, window, room, wall, column or beam visible in view \"Level 1\"", otherLevel);
            Assert.Contains("element 987654 does not exist", _h.Fail(AnnotationTools.TagElements, "{\"element_ids\":[987654]}"));
            Assert.Contains("is not a door", _h.Fail(AnnotationTools.TagElements, "{\"element_ids\":[" + _m.Plan1.Id + "]}"));
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void TagType_MustFitEveryChosenCategory_AndMissingTagsAreReported()
        {
            string mismatch = _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\",\"rooms\"],\"tag_type\":\"M_Door Tag: Standard\"}");
            Assert.Contains("tags doors only, but rooms are also chosen", mismatch);
            Assert.Contains("list_types", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"],\"tag_type\":\"Nope\"}"));

            string walls = _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"walls\",\"doors\"]}");
            Assert.Contains("no tag loaded for walls", walls);
            Assert.Contains("Load Family", walls);
            Assert.Empty(_h.Revit.Committed);

            // Nạp tag tường: lệnh dùng được, loại mặc định thắng loại nạp trước.
            _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "First", "Wall Tags");
            TypeInfo preferred = _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "Preferred", "Wall Tags");
            _h.Revit.Nc4DefaultTags[Nc4TagTarget.Wall] = preferred.Id;
            JsonValue result = _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"walls\"]}");
            Assert.Equal(5, result["created"].AsInt64);
            Assert.Equal(new[] { "M_Wall Tag: Preferred" }, result["tag_types"].Items.Select(v => v.AsString));
            Assert.Equal("wall", result["tags"][0]["category"].AsString);
        }

        [Fact]
        public void BulkTagging_AsksTheUserAboveTheThreshold_AndCountsTowardsTheTurn()
        {
            for (int i = 0; i < 60; i++)
            {
                FakeElement door = _h.Revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", 1, new XY(_h.Revit.Mm(100 * i), _h.Revit.Mm(-500)));
                door.Extra["nc4.bulk"] = true;
            }

            _h.NewTurn();
            _h.Confirmation.Answer = false;
            string declined = _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}");
            Assert.Contains("declined", declined);
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(63, _h.Confirmation.Asked[0].ElementCount);
            Assert.Equal("Gắn tag cho 63 phần tử ở view \"Level 1\": 63 cửa đi.", _h.Confirmation.Asked[0].Summary);
            Assert.False(_h.Confirmation.Asked[0].Destructive);
            Assert.Empty(_h.Revit.Nc4Tags());

            // Cộng dồn trong một lượt: 30 tag rồi 33 tag thì lần hai phải hỏi.
            _h.NewTurn();
            _h.Confirmation.Answer = true;
            string firstHalf = string.Join(",", _h.Revit.ElementsOf("Doors").Where(d => d.LevelId == 1).Take(30).Select(d => d.Id));
            _h.Ok(AnnotationTools.TagElements, "{\"element_ids\":[" + firstHalf + "]}");
            Assert.Single(_h.Confirmation.Asked);
            _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"doors\"]}");
            Assert.Equal(2, _h.Confirmation.Asked.Count);
            Assert.Equal(63, _h.Revit.Nc4Tags().Count);
        }

        [Fact]
        public void MoreThanTheTagLimit_IsRefused_AndALargeResultStaysValidJson()
        {
            for (int i = 0; i < ToolLimits.MaxTags + 1; i++)
            {
                _h.Revit.AddElement("Windows", "M_Fixed: 0915 x 1220mm", 1, new XY(_h.Revit.Mm(50 * i), _h.Revit.Mm(-900)));
            }

            string error = _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"windows\"]}");
            Assert.Contains("more than " + ToolLimits.MaxTags, error);
            Assert.Contains("Nothing was changed", error);
            Assert.Empty(_h.Revit.Committed);

            // Đúng giới hạn: tạo đủ, kết quả vẫn là JSON hợp lệ dưới trần, ghi chú nếu không liệt kê hết.
            _h.Revit.Nc4AddTag(_m.Plan1, _m.Window);
            _h.Revit.Nc4AddTag(_m.Plan1, _h.Revit.ElementsOf("Windows").Last());
            McpToolResult result = _h.Call(AnnotationTools.TagElements, "{\"categories\":[\"windows\"]}");
            Assert.False(result.IsError, result.Text);
            Assert.True(result.Text.Length < ToolLimits.MaxResultChars, result.Text.Length.ToString());
            JsonValue json = JsonParser.Parse(result.Text);
            Assert.Equal(ToolLimits.MaxTags, json["created"].AsInt64);
            Assert.True(json["tags"].Count <= ToolLimits.MaxTags);
            if (json["tags"].Count < ToolLimits.MaxTags)
            {
                Assert.Contains("all were created", json["note"].AsString);
            }
        }

        [Fact]
        public void ArgumentsAreChecked_BeforeRevitIsTouched()
        {
            Assert.Contains("element_ids", _h.Fail(AnnotationTools.TagElements, "{}"));
            Assert.Contains("element_ids", _h.Fail(AnnotationTools.TagElements, "{\"element_ids\":[1],\"categories\":[\"doors\"]}"));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"furniture\"]}"));
            Assert.Contains("Invalid arguments", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[]}"));
            Assert.Contains("skip_tagged", _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"doors\"],\"skip_tagged\":true}"));
            Assert.Contains("is a 3d view", _h.Fail(AnnotationTools.TagElements,
                "{\"view_id\":" + _h.Revit.Nc3AddView(Nc3ViewKind.ThreeD, "{3D}").Id + ",\"categories\":[\"doors\"]}"));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ColumnsCategory_CoversArchitecturalAndStructuralColumns()
        {
            _h.Revit.AddElement("Columns", "M_Rectangular Column: 457 x 457mm", 1, new XY(0, 0));
            _h.Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1, new XY(_h.Revit.Mm(6000), 0));
            string missing = _h.Fail(AnnotationTools.TagElements, "{\"categories\":[\"columns\"]}");
            Assert.Contains("columns, structural columns", missing);

            _h.Revit.AddType(TypeKind.Tag, "M_Column Tag", "Standard", "Column Tags");
            _h.Revit.AddType(TypeKind.Tag, "M_Structural Column Tag", "Standard", "Structural Column Tags");
            JsonValue result = _h.Ok(AnnotationTools.TagElements, "{\"categories\":[\"columns\"]}");
            Assert.Equal(2, result["created"].AsInt64);
            Assert.All(result["tags"].Items, t => Assert.Equal("column", t["category"].AsString));
        }
    }
}
