using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA6
{
    /// <summary>Vẽ shop A6, test độc lập: chung mã phải giống nhau thật; đối chiếu không được báo sạch sai.</summary>
    public sealed class ShopSameCodeTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose() => _h.Dispose();

        private FakeElement Wall(double y, params double[] doorsAt)
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, y), new XY(4000, y));
            foreach (double x in doorsAt)
            {
                Door(wall, x, y);
            }

            return wall;
        }

        private void Door(FakeElement wall, double x, double y)
        {
            FakeElement door = _h.Revit.AddElement("Doors", "D", hostId: wall.Id, typeId: 9001);
            door.Start = new XY(_h.Revit.Mm(x), _h.Revit.Mm(y));
        }

        private string Mark(FakeElement e) => _h.Revit.Find(e.Id)!.Params.TryGetValue("Mark", out FakeParam? p) ? p.Display() ?? string.Empty : string.Empty;

        private JsonValue Number(string extra = "") => _h.Ok("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"W\"" + extra + "}");

        [Fact]
        public void Openings_AtOtherPlaces_GetOtherCodes_ReversedDrawingKeepsTheCode()
        {
            FakeElement left = Wall(0, 500);
            FakeElement same = Wall(3000, 500);
            FakeElement right = Wall(6000, 3500);
            FakeElement two = Wall(9000, 500, 2000);
            FakeElement plain = Wall(12000);

            // Vẽ từ phải sang trái, cửa ở chỗ tương ứng: cùng cấu kiện quay 180 độ.
            FakeElement reversed = _h.Revit.AddWall(new XY(4000, 15000), new XY(0, 15000));
            Door(reversed, 3500, 15000);
            JsonValue result = Number();
            Assert.Equal(Mark(left), Mark(same));
            Assert.Equal(Mark(left), Mark(reversed));
            Assert.Equal(4, new[] { left, right, two, plain }.Select(Mark).Distinct().Count());
            Assert.Equal(4, result["codes"].AsInt64);
        }

        [Fact]
        public void AnotherMaterial_GetsAnotherCode()
        {
            FakeElement a = Wall(0);
            FakeElement painted = Wall(3000);
            painted.Extra["vsa6.materials"] = "p5";
            Number();
            Assert.NotEqual(Mark(a), Mark(painted));
        }

        [Fact]
        public void LooserRule_SharesTheCode_ButWarnsWithIds()
        {
            FakeElement left = Wall(0, 500);
            FakeElement right = Wall(3000, 3500);
            JsonValue result = Number(",\"same_code_by\":[\"type\",\"length\"]");
            Assert.Equal(Mark(left), Mark(right));
            Assert.Equal(new[] { left.Id, right.Id }, result["same_code_different_shape"].Items.Select(i => i.AsInt64!.Value).OrderBy(i => i));
            Assert.Contains("WARNING", result["note"].AsString);
        }

        [Fact]
        public void UnreadableShape_NeverShares_AndIsReported()
        {
            FakeElement a = Wall(0);
            FakeElement b = Wall(3000);
            a.Extra["vsa6.noshape"] = true;
            b.Extra["vsa6.noshape"] = true;
            JsonValue result = Number();
            Assert.NotEqual(Mark(a), Mark(b));
            Assert.Equal(2, result["shape_unreadable"].Count);
        }

        [Fact]
        public void ABlankElement_DoesNotTakeTheCodeOfADifferentOne()
        {
            FakeElement coded = Wall(0, 500);
            coded.Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W7");
            FakeElement other = Wall(3000, 3500);
            Number();
            Assert.Equal("W7", Mark(coded));
            Assert.NotEqual("W7", Mark(other));
            Assert.NotEqual(string.Empty, Mark(other));
        }

        [Fact]
        public void ACodeSharedWithAnElementOutsideTheSelection_ThatDiffers_IsReported()
        {
            FakeElement here = Wall(0, 500);
            FakeElement upstairs = Wall(3000, 3500);
            upstairs.LevelId = _h.Revit.Levels[1].Id;
            here.Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W1");
            upstairs.Params["Mark"] = new FakeParam(ParameterKind.Text, false, "W1");
            JsonValue result = Number(",\"level\":\"Level 1\"");
            Assert.Equal("W1", Assert.Single(result["duplicate_codes"].Items).AsString);
        }

        [Fact]
        public void GridToken_WithoutGrids_IsRefused()
        {
            Wall(0);
            string before = _h.Revit.Fingerprint();
            Assert.Contains("{grid}", _h.Fail("number_by_rule", "{\"category\":\"wall\",\"prefix\":\"{grid}-\",\"same_code_by\":[]}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void EmptyOrLinkedSchedule_IsNeverReportedAsMatching()
        {
            Wall(0);
            Number();
            FakeElement plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A6 MB", _h.Revit.Levels[0].Id);
            long empty = _h.Ok("create_takeoff_schedule", "{\"category\":\"doors\",\"columns\":[{\"field\":\"Mark\"}]}")["id"].AsInt64!.Value;
            JsonValue check = _h.Ok("check_drawing_codes", "{\"schedule_id\":" + empty + ",\"view_ids\":[" + plan.Id + "]}");
            Assert.False(check["matches"].AsBoolean, check.ToJson());
            Assert.Contains("no element", check["note"].AsString);

            _h.Revit.AddType(TypeKind.Tag, "M_Wall Tag", "Mark", "Wall Tags", isDefault: false);
            _h.Ok("tag_elements", "{\"view_id\":" + plan.Id + ",\"categories\":[\"walls\"]}");
            long walls = _h.Ok("create_takeoff_schedule", "{\"category\":\"walls\",\"columns\":[{\"field\":\"Mark\"}]}")["id"].AsInt64!.Value;
            string args = "{\"schedule_id\":" + walls + ",\"view_ids\":[" + plan.Id + "]}";
            Assert.True(_h.Ok("check_drawing_codes", args)["matches"].AsBoolean);
            _h.Revit.Find(walls)!.Extra["vsa6.links"] = true;
            JsonValue linked = _h.Ok("check_drawing_codes", args);
            Assert.False(linked["matches"].AsBoolean);
            Assert.Contains("linked", linked["note"].AsString);
        }
    }
}
