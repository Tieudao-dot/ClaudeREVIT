using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA6
{
    /// <summary>
    /// Vẽ shop A6 (Revit giả): đánh mã theo quy tắc, bảng khối lượng, đặt lên tờ, đối chiếu. Điều kiện xong của kế hoạch: mã trên
    /// bản vẽ khớp mã trong bảng, số lượng khớp bản đếm tay.
    /// </summary>
    public sealed class ShopTakeoffToolTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly FakeElement _plan;
        private readonly List<FakeElement> _long = new List<FakeElement>();
        private readonly List<FakeElement> _short = new List<FakeElement>();

        public ShopTakeoffToolTests()
        {
            _plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A6 MB", _h.Revit.Levels[0].Id);

            // Đếm tay: 3 tường dài 4000, 2 tường dài 2500.
            for (int i = 0; i < 3; i++)
            {
                _long.Add(_h.Revit.AddWall(new XY(0, i * 3000), new XY(4000, i * 3000)));
            }

            for (int i = 0; i < 2; i++)
            {
                _short.Add(_h.Revit.AddWall(new XY(6000, i * 3000), new XY(8500, i * 3000)));
            }
        }

        public void Dispose() => _h.Dispose();

        private string Mark(FakeElement e) => _h.Revit.Find(e.Id)!.Params.TryGetValue("Mark", out FakeParam? p) ? p.Display() ?? string.Empty : string.Empty;

        private static string Ids(IEnumerable<FakeElement> elements) => "[" + string.Join(",", elements.Select(e => e.Id)) + "]";

        [Fact]
        public void Number_Tag_Schedule_Place_ThenDrawingAndTableAgree()
        {
            JsonValue numbered = _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"T-\",\"digits\":2,\"order\":\"rows\"}");
            Assert.Equal(5, numbered["changed"].AsInt64);
            Assert.Equal(2, numbered["codes"].AsInt64);
            string longCode = Mark(_long[0]);
            string shortCode = Mark(_short[0]);
            Assert.NotEqual(longCode, shortCode);
            Assert.All(_long, w => Assert.Equal(longCode, Mark(w)));
            Assert.All(_short, w => Assert.Equal(shortCode, Mark(w)));

            _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "Mark", "Wall Tags", isDefault: false);
            _h.Ok("tag_elements", "{\"view_id\":" + _plan.Id + ",\"categories\":[\"walls\"]}");
            JsonValue schedule = _h.Ok("create_takeoff_schedule", "{\"category\":\"walls\",\"name\":\"BK tường\",\"columns\":[{\"field\":\"Mark\",\"heading\":\"Mã\"},"
                + "{\"field\":\"Type\"},{\"field\":\"Length\",\"unit\":\"mm\",\"decimals\":0},{\"field\":\"Count\",\"total\":true}],"
                + "\"group_by\":[\"Mark\"],\"itemize\":false,\"grand_total\":true}");
            Assert.Equal(5, schedule["element_count"].AsInt64);
            long scheduleId = schedule["id"].AsInt64!.Value;

            JsonValue placed = _h.Ok("place_on_sheet", "{\"number\":\"S-01\",\"name\":\"Tường\",\"items\":[{\"view_id\":" + _plan.Id + "},{\"view_id\":" + scheduleId + "}]}");
            Assert.Equal(2, placed["placed"].Count);
            Assert.All(placed["placed"].Items, p => Assert.True(p["overlaps_or_outside"].IsMissing));

            JsonValue check = _h.Ok("check_drawing_codes", "{\"schedule_id\":" + scheduleId + ",\"view_ids\":[" + placed["sheet_id"].AsInt64 + "]}");
            Assert.True(check["matches"].AsBoolean, check.ToJson());
            Dictionary<string, (long, long)> counts = check["codes"].Items.ToDictionary(c => c["code"].AsString!, c => (c["in_schedule"].AsInt64!.Value, c["tagged"].AsInt64!.Value));
            Assert.Equal((3L, 3L), counts[longCode]);
            Assert.Equal((2L, 2L), counts[shortCode]);
            Assert.All(_h.Revit.Committed, name => Assert.StartsWith("AIchatREVIT: ", name));

            // Thêm một tường cùng cỡ sau khi đã gắn tag: dùng lại mã cũ, đối chiếu chỉ ra phần tử chưa có tag.
            FakeElement extra = _h.Revit.AddWall(new XY(0, 9000), new XY(4000, 9000));
            JsonValue more = _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"T-\",\"digits\":2}");
            Assert.Equal(1, more["changed"].AsInt64);
            Assert.Equal(longCode, Mark(extra));
            JsonValue after = _h.Ok("check_drawing_codes", "{\"schedule_id\":" + scheduleId + ",\"view_ids\":[" + _plan.Id + "]}");
            Assert.False(after["matches"].AsBoolean);
            Assert.Equal(extra.Id, after["scheduled_without_tag"][0].AsInt64);
        }

        [Fact]
        public void ExistingCodes_AreKept_NeverReused_AndConflictsReported()
        {
            _long[0].Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W1");
            _long[1].Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W9");
            _short[0].Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W1");
            JsonValue result = _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"W\"}");
            Assert.Equal("W1", Mark(_long[0]));
            Assert.Equal("W9", Mark(_long[1]));
            Assert.Equal(string.Empty, Mark(_long[2])); // hai mã trong một nhóm giống nhau: không đoán
            Assert.Equal("W1", Mark(_short[1]));
            Assert.Contains("conflicting_codes", result.ToJson());

            // W1 đang ở cả tường dài lẫn tường ngắn.
            JsonValue again = _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"W\",\"same_code_by\":[\"type\",\"length\"]}");
            Assert.Equal(0, again["changed"].AsInt64);

            JsonValue replaced = _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"N\",\"existing\":\"replace\",\"order\":\"as_listed\"}");
            Assert.Equal(5, replaced["changed"].AsInt64);
            Assert.All(_long, w => Assert.Equal(Mark(_long[0]), Mark(w)));
            Assert.NotEqual(Mark(_long[0]), Mark(_short[0]));
        }

        [Fact]
        public void OverwritingExistingCodes_AlwaysAsks_EvenBelowTheThreshold()
        {
            _long[0].Params["Mark"] = new FakeParam(ParameterKind.Text, false, "CU-1");
            _short[0].Params["Mark"] = new FakeParam(ParameterKind.Text, false, "CU-2");
            _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"W\"}"); // giữ mã cũ: không hỏi
            Assert.Empty(_h.Confirmation.Asked);
            // replace mà chỉ điền chỗ trống / không đổi gì thì cũng không hỏi.
            _h.Ok("number_by_rule", "{\"element_ids\":" + Ids(new[] { _long[1] }) + ",\"prefix\":\"X\",\"same_code_by\":[],\"existing\":\"keep\"}");
            Assert.Empty(_h.Confirmation.Asked);

            const string replace = "{\"category\":\"wall\",\"prefix\":\"N\",\"existing\":\"replace\"}";
            _h.Confirmation.Answer = false;
            string before = _h.Revit.Fingerprint();
            _h.Fail("number_by_rule", replace);
            Assert.Equal(before, _h.Revit.Fingerprint());
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            ConfirmationText card = SafetyTexts.Confirmation(asked);
            Assert.Contains("ghi đè 5 mã", card.Instruction);
            Assert.Contains("đồng ý ghi đè", card.Content);
            Assert.DoesNotContain("PHÁT HÀNH", card.Instruction + card.Content);

            _h.Confirmation.Answer = true;
            _h.Ok("number_by_rule", replace);
            Assert.Equal(2, _h.Confirmation.Asked.Count);
        }

        [Fact]
        public void PerLevel_LevelCodes_AndGrid()
        {
            _short[0].LevelId = _h.Revit.Levels[1].Id;
            _short[1].LevelId = _h.Revit.Levels[1].Id;
            _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"{level}-\",\"per_level\":true,"
                + "\"level_codes\":[{\"level\":\"Level 1\",\"code\":\"T1\"},{\"level\":\"Level 2\",\"code\":\"T2\"}]}");
            Assert.Equal("T1-1", Mark(_long[0]));
            Assert.Equal("T2-1", Mark(_short[0]));

            _h.Revit.Nc4AddGrid("A", new XY(0, -1000), new XY(0, 9000));
            _h.Revit.Nc4AddGrid("C", new XY(6000, -1000), new XY(6000, 9000));
            _h.Revit.Nc4AddGrid("1", new XY(-1000, 0), new XY(9000, 0));
            _h.Ok("number_by_rule", "{\"element_ids\":" + Ids(new[] { _short[0] }) + ",\"prefix\":\"{grid}/\",\"same_code_by\":[],\"existing\":\"replace\"}");
            Assert.Equal("C-1/1", Mark(_short[0]));
        }

        [Fact]
        public void BadRules_AreRefused_AndChangeNothing()
        {
            string before = _h.Revit.Fingerprint();
            Assert.Contains("{level}", _h.Fail("number_by_rule", "{\"category\":\"wall\",\"per_level\":true}"));
            Assert.Contains("{grid}", _h.Fail("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"{grid}\"}"));
            Assert.Contains("renumber_elements", _h.Fail("number_by_rule", "{\"category\":\"room\"}"));
            Assert.Contains("writable text", _h.Fail("number_by_rule", "{\"category\":\"wall\",\"parameter\":\"Unconnected Height\"}"));
            Assert.Contains("longer than", _h.Fail("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"123456789012345678901234567890\"}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void AnotherParameter_HoldsTheCode()
        {
            JsonValue result = _h.Ok("number_by_rule", "{\"category\":\"wall\",\"parameter\":\"Comments\",\"prefix\":\"C\"}");
            Assert.Equal(5, result["changed"].AsInt64);
            Assert.StartsWith("C", _long[0].Id > 0 ? _h.Revit.Find(_long[0].Id)!.Params["Comments"].Display() : null);
            Assert.Equal(string.Empty, Mark(_long[0]));
        }

        [Fact]
        public void RenumberElements_NowTakesTheBaseCategories()
        {
            JsonValue result = _h.Ok("renumber_elements", "{\"element_ids\":" + Ids(_long) + ",\"prefix\":\"V\"}");
            Assert.Equal(3, result["renumbered"].AsInt64);
            Assert.Equal(new[] { "V1", "V2", "V3" }, _long.Select(Mark).OrderBy(m => m, StringComparer.Ordinal));
        }

        [Fact]
        public void EveryCategoryThatListsAndIsMarked_CanBeNumbered()
        {
            List<string> not = ElementCatalog.Default.Findable.Where(c => !c.Renumber).Select(c => c.Name).ToList();
            Assert.Empty(not);
        }

        [Fact]
        public void PlaceOnSheet_AddsToAnExistingSheet_WithoutOverlap_OrChangesNothing()
        {
            FakeElement sheet = _h.Revit.Nc3AddSheet("S-02", "Có sẵn");
            sheet.Params["Drawn By"] = new FakeParam(ParameterKind.Text, false, null);
            FakeElement other = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A6 MB 2", _h.Revit.Levels[1].Id);
            _h.Ok("place_on_sheet", "{\"number\":\"S-02\",\"items\":[{\"view_id\":" + _plan.Id + "}]}");
            JsonValue second = _h.Ok("place_on_sheet", "{\"number\":\"s-02\",\"items\":[{\"view_id\":" + other.Id + "}],\"info\":[{\"parameter\":\"Drawn By\",\"value\":\"An\"}]}");
            Assert.False(second["created"].AsBoolean);
            Assert.Equal("sheet", second["info"][0]["on"].AsString);
            Assert.Equal("An", _h.Revit.Find(sheet.Id)!.Params["Drawn By"].Display());

            List<FakeElement> ports = _h.Revit.Nc3Viewports().Where(v => v.HostId == sheet.Id).ToList();
            Assert.Equal(2, ports.Count);
            Assert.False(SheetRect.Around(ports[0].Start, (XY)ports[0].Extra["nc3.size"]!)
                .Overlaps(SheetRect.Around(ports[1].Start, (XY)ports[1].Extra["nc3.size"]!), 0));

            string before = _h.Revit.Fingerprint();
            Assert.Contains("already on", _h.Fail("place_on_sheet", "{\"number\":\"S-02\",\"items\":[{\"view_id\":" + _plan.Id + "}]}"));
            FakeElement big = _h.Revit.Nc3AddView(Nc3ViewKind.Section, "A6 lớn");
            big.Extra["nc3.paper"] = new XY(_h.Revit.Mm(2000), _h.Revit.Mm(2000));
            before = _h.Revit.Fingerprint();
            Assert.Contains("does not fit", _h.Fail("place_on_sheet", "{\"number\":\"S-03\",\"name\":\"x\",\"items\":[{\"view_id\":" + big.Id + "}]}"));
            Assert.Contains("no writable parameter", _h.Fail("place_on_sheet", "{\"number\":\"S-02\",\"info\":[{\"parameter\":\"Nope\",\"value\":\"x\"}]}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void ATagShowingOtherText_IsReported_RoomStyleTextIsNot()
        {
            _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"T\"}");
            _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "Mark", "Wall Tags", isDefault: false);
            _h.Ok("tag_elements", "{\"view_id\":" + _plan.Id + ",\"categories\":[\"walls\"]}");
            long schedule = _h.Ok("create_takeoff_schedule", "{\"category\":\"walls\",\"columns\":[{\"field\":\"Mark\"}]}")["id"].AsInt64!.Value;
            List<FakeElement> tags = _h.Revit.Nc4Tags().ToList();
            tags[0].Extra["vsa6.text"] = "Tường " + Mark(_h.Revit.Find((long)tags[0].Extra["nc4.tagged"]!)!);
            tags[1].Extra["vsa6.text"] = "Generic - 200mm";
            JsonValue check = _h.Ok("check_drawing_codes", "{\"schedule_id\":" + schedule + ",\"view_ids\":[" + _plan.Id + "]}");
            Assert.Equal(tags[1].Id, Assert.Single(check["tags_showing_other_text"].Items).AsInt64);
        }

        [Fact]
        public void TagsInASection_AreCreated_AndUntaggedOnesCounted()
        {
            FakeElement section = _h.Revit.Nc3AddView(Nc3ViewKind.Section, "A6 MC");
            _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "Mark", "Wall Tags", isDefault: false);
            JsonValue one = _h.Ok("tag_elements", "{\"view_id\":" + section.Id + ",\"element_ids\":[" + _long[0].Id + "]}");
            Assert.Equal(1, one["created"].AsInt64);
            Assert.Equal(4, one["untagged_left"].AsInt64);
            JsonValue rest = _h.Ok("tag_elements", "{\"view_id\":" + section.Id + ",\"categories\":[\"walls\"]}");
            Assert.Equal(4, rest["created"].AsInt64);
            Assert.True(rest["untagged_left"].IsMissing);
        }
    }
}
