using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA5
{
    /// <summary>
    /// Vẽ shop A5, điều kiện xong: một tờ mẫu có đủ mặt bằng, mặt cắt, kích thước, cao độ, ghi chú (Revit giả), không chỉnh tay. Số đo
    /// được đối chiếu với hình học của mô hình mẫu.
    /// </summary>
    public sealed class SampleSheetTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly Building _b;

        public SampleSheetTests()
        {
            _b = new Building(_h.Revit);
        }

        public void Dispose() => _h.Dispose();

        private static double[] Numbers(JsonValue array) => array.Items.Select(v => Math.Round(v.AsDouble!.Value, 1)).ToArray();

        [Fact]
        public void OneSheet_HasPlanSectionDimensionsElevationsAndNotes()
        {
            // 1. View: mặt bằng 1:100, mặt cắt, mặt đứng, chi tiết phóng to.
            JsonValue first = _h.Ok("create_views", "{\"views\":[{\"kind\":\"floor_plan\",\"level\":\"Level 1\",\"name\":\"A5 MB tầng 1\",\"scale\":100}]}");
            long plan = first["views"][0]["id"].AsInt64!.Value;
            JsonValue views = _h.Ok("create_views", "{\"views\":["
                + "{\"kind\":\"section\",\"name\":\"A5 MC 1-1\",\"start\":[-1000,3000],\"end\":[9000,3000]},"
                + "{\"kind\":\"elevation\",\"name\":\"A5 MĐ Nam\",\"start\":[4000,-4000],\"facing\":\"north\",\"scale\":100},"
                + "{\"kind\":\"callout\",\"name\":\"A5 Phóng to cửa\",\"view\":\"A5 MB tầng 1\",\"start\":[2000,-500],\"end\":[4000,500]},"
                + "{\"kind\":\"ceiling_plan\",\"level\":\"Level 1\",\"name\":\"A5 Trần tầng 1\"}]}");
            Assert.Equal(4, views["created"].AsInt64);
            long section = views["views"][0]["id"].AsInt64!.Value;

            // 2. Kích thước mặt bằng tự động, phía dưới và trái.
            JsonValue auto = _h.Ok("auto_dimension_plan", "{\"view_id\":" + plan + ",\"sides\":[\"bottom\",\"left\"]}");
            List<JsonValue> bottom = auto["dimensions"].Items.Where(d => d["side"].AsString == "bottom").ToList();
            Assert.Equal(new[] { "openings", "walls", "grids", "overall" }, bottom.Select(d => d["string"].AsString));
            Assert.Equal(new[] { 200.0, 2450, 900, 4450, 200 }, Numbers(bottom[0]["segments_mm"]));
            Assert.Equal(new[] { 200.0, 7800, 200 }, Numbers(bottom[1]["segments_mm"]));
            Assert.Equal(new[] { 8000.0 }, Numbers(bottom[2]["segments_mm"]));
            Assert.Equal(new[] { 8200.0 }, Numbers(bottom[3]["segments_mm"]));
            Assert.True(auto["text_moved"].AsInt64 > 0, "đoạn 200 mm ở 1:100 phải được dời chữ");

            // Đường kích thước cách mép ngoài 10 mm giấy, rồi mỗi chuỗi 8 mm giấy (1:100), không đè nhau.
            double[] lines = bottom.Select(d => _h.Revit.Find(d["id"].AsInt64!.Value)!).Select(e => ((Vec3)e.Extra["vsa5.line.start"]!).Y / _h.Revit.Mm(1)).ToArray();
            Assert.Equal(new[] { -1100.0, -1900, -2700, -3500 }, lines.Select(v => Math.Round(v)).ToArray());

            // 3. Kích thước mặt cắt: cao độ tầng, mặt sàn, trục, tường.
            JsonValue cut = _h.Ok("create_dimensions", "{\"view_id\":" + section + ",\"dimensions\":["
                + "{\"levels\":[\"Level 1\",\"Level 2\"],\"through\":[9500,0]},"
                + "{\"element_ids\":[" + _b.Floor.Id + "],\"through\":[500,0]},"
                + "{\"grids\":[\"A\",\"B\"],\"through\":[0,-600]},"
                + "{\"wall_ids\":[" + _b.Left.Id + "," + _b.Right.Id + "],\"measure\":\"faces\",\"through\":[0,4600]}]}");
            Assert.Equal(4, cut["created"].AsInt64);
            Assert.Equal(new[] { 4000.0 }, Numbers(cut["dimensions"][0]["segments_mm"]));
            Assert.Equal(new[] { 150.0 }, Numbers(cut["dimensions"][1]["segments_mm"]));
            Assert.Equal(new[] { 8000.0 }, Numbers(cut["dimensions"][2]["segments_mm"]));
            Assert.Equal(new[] { 200.0, 7800, 200 }, Numbers(cut["dimensions"][3]["segments_mm"]));

            // 4. Cao độ trên mặt cắt, ghi chú, nét và vùng tô.
            JsonValue spot = _h.Ok("create_spot_elevations", "{\"view_id\":" + section + ",\"targets\":[{\"element_id\":" + _b.Floor.Id + ",\"at\":[2000,0]},"
                + "{\"element_id\":" + _b.Floor.Id + ",\"at\":[2000,0],\"face\":\"bottom\"}]}");
            Assert.Equal(new[] { 0.0, -150 }, spot["marks"].Items.Select(m => Math.Round(m["elevation_mm"].AsDouble!.Value, 1)).ToArray());
            _h.Ok("create_text_notes", "{\"view_id\":" + section + ",\"notes\":[{\"text\":\"Sàn BTCT\",\"at\":[1000,4500],\"leader_to\":[2000,0]}]}");
            _h.Ok("create_detail_items", "{\"view_id\":" + section + ",\"lines\":[{\"from\":[0,0],\"to\":[1000,0],\"style\":\"Thin Lines\"}],"
                + "\"regions\":[{\"boundary\":[[0,-150],[500,-150],[500,0],[0,0]],\"type\":\"Concrete Hatch\"}],"
                + "\"components\":[{\"type\":\"Break Line: Standard\",\"at\":[3000,0],\"rotation_deg\":90}]}");

            // Ghi chú đặt đúng chỗ trong mặt phẳng mặt cắt: u theo trục X, mặt phẳng ở y = 3000, cao 4500.
            var at = (Vec3)_h.Revit.VsA5Items(FakeRevit.VsA5TextCategory).Single().Extra["vsa5.at"]!;
            Assert.Equal(new[] { 1000.0, 3000, 4500 }, new[] { at.X, at.Y, at.Z }.Select(v => Math.Round(v / _h.Revit.Mm(1))).ToArray());

            // 5. Tag cửa trên mặt bằng và đặt lên tờ.
            _h.Ok("tag_elements", "{\"view_id\":" + plan + ",\"element_ids\":[" + _b.Door.Id + "]}");
            JsonValue sheets = _h.Ok("create_sheets", "{\"sheets\":[{\"number\":\"A5-01\",\"name\":\"Tờ mẫu\",\"view_ids\":[" + plan + "," + section + "]}]}");
            Assert.Equal(2, sheets["sheets"][0]["viewports"].Count);

            Assert.NotEmpty(_h.Revit.Nc4Dimensions());
            Assert.NotEmpty(_h.Revit.VsA5Items(FakeRevit.VsA5SpotCategory));
            Assert.NotEmpty(_h.Revit.Nc4Tags());
            Assert.All(_h.Revit.Committed, name => Assert.StartsWith("AIchatREVIT: ", name));
        }

        [Fact]
        public void TheSameChainsAtAnotherScale_KeepTheSameDistanceOnPaper()
        {
            FakeElement plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A5 1:50", _h.Revit.Levels[0].Id, scale: 50);
            JsonValue auto = _h.Ok("auto_dimension_plan", "{\"view_id\":" + plan.Id + ",\"sides\":[\"bottom\"],\"strings\":[\"walls\",\"overall\"],\"first_offset_mm\":12,\"spacing_mm\":10}");
            double[] lines = auto["dimensions"].Items.Select(d => _h.Revit.Find(d["id"].AsInt64!.Value)!)
                .Select(e => Math.Round(((Vec3)e.Extra["vsa5.line.start"]!).Y / _h.Revit.Mm(1))).ToArray();
            Assert.Equal(new[] { -700.0, -1200 }, lines);
        }

        [Fact]
        public void AWallRevitMeasuresDifferently_RollsBackEveryChain()
        {
            _b.Right.Extra["nc4.measureOff"] = true;
            FakeElement plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A5 lỗi", _h.Revit.Levels[0].Id);
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail("auto_dimension_plan", "{\"view_id\":" + plan.Id + "}");
            Assert.Contains("rolled back", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void TagsThatWouldOverlap_AreSpread_OnlyWhenAsked()
        {
            FakeElement plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "A5 tag", _h.Revit.Levels[0].Id);
            FakeElement near = _h.Revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", _b.Door.LevelId, new XY(_b.Door.Start.X + _h.Revit.Mm(100), _b.Door.Start.Y), hostId: _b.Bottom.Id);
            string args = "{\"view_id\":" + plan.Id + ",\"element_ids\":[" + _b.Door.Id + "," + near.Id + "]";
            JsonValue plain = _h.Ok("tag_elements", args + "}");
            Assert.True(plain["moved_to_avoid_overlap"].IsMissing);
            JsonValue spread = _h.Ok("tag_elements", args + ",\"only_untagged\":false,\"avoid_overlap\":true}");
            Assert.Equal(1, spread["moved_to_avoid_overlap"].AsInt64);
            Assert.NotEqual(spread["tags"][0]["at"].ToJson(), spread["tags"][1]["at"].ToJson());
        }

        /// <summary>Nhà hộp 8000 × 6000 (tim tường), tường dày 200, một cửa 900 ở tường dưới tại x = 3000, hai trục, một sàn.</summary>
        private sealed class Building
        {
            public Building(FakeRevit revit)
            {
                Bottom = revit.AddWall(new XY(0, 0), new XY(8000, 0));
                revit.AddWall(new XY(0, 6000), new XY(8000, 6000));
                Left = revit.AddWall(new XY(0, 0), new XY(0, 6000));
                Right = revit.AddWall(new XY(8000, 0), new XY(8000, 6000));
                Door = revit.AddElement("Doors", "M_Single-Flush: 0915 x 2134mm", Bottom.LevelId, new XY(revit.Mm(3000), 0), hostId: Bottom.Id);
                revit.Nc4AddGrid("A", new XY(0, -1500), new XY(0, 7500));
                revit.Nc4AddGrid("B", new XY(8000, -1500), new XY(8000, 7500));
                revit.Nc4AddGrid("1", new XY(-1500, 0), new XY(9500, 0));
                revit.Nc4AddGrid("2", new XY(-1500, 6000), new XY(9500, 6000));
                Floor = revit.AddElement("Floors", "Floor", revit.Levels[0].Id);
                Floor.Boundary.AddRange(new[] { new XY(0, 0), new XY(revit.Mm(8000), 0), new XY(revit.Mm(8000), revit.Mm(6000)), new XY(0, revit.Mm(6000)) });
            }

            public FakeElement Bottom { get; }

            public FakeElement Left { get; }

            public FakeElement Right { get; }

            public FakeElement Door { get; }

            public FakeElement Floor { get; }
        }
    }
}
