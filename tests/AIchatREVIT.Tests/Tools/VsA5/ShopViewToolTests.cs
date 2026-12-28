using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.VsA5
{
    /// <summary>Vẽ shop A5: cài đặt view, mẫu view, ẩn hiện, lỗi có gợi ý, khoá của mẫu, run_steps.</summary>
    public sealed class ShopViewToolTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly FakeElement _plan;

        public ShopViewToolTests()
        {
            _plan = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB 1", _h.Revit.Levels[0].Id);
        }

        public void Dispose() => _h.Dispose();

        private string Unchanged(string tool, string args)
        {
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(tool, args);
            Assert.Equal(before, _h.Revit.Fingerprint());
            return error;
        }

        [Fact]
        public void Settings_ChangeScaleDetailStyleNameAndCrop_InOneStep()
        {
            _h.Ok("set_view_settings", "{\"view\":\"MB 1\",\"scale\":50,\"detail_level\":\"fine\",\"style\":\"shaded\",\"name\":\"MB tầng 1\","
                + "\"crop\":{\"min\":[-1000,-1000],\"max\":[9000,7000]},\"crop_visible\":false}");
            Assert.Equal(50, _plan.Extra["nc3.scale"]);
            Assert.Equal("Fine", _plan.Extra["vsa5.detail"]);
            Assert.Equal("Shaded", _plan.Extra["vsa5.style"]);
            Assert.Equal("MB tầng 1", _plan.Name);
            Assert.True((bool)_plan.Extra["vsa5.cropOn"]!);
            Assert.False((bool)_plan.Extra["vsa5.cropVisible"]!);
            Assert.Equal("AIchatREVIT: set_view_settings", Assert.Single(_h.Revit.Committed));
        }

        [Fact]
        public void Settings_CropAroundElements_UsesAMargin()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(4000, 0));
            _h.Ok("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"crop\":{\"element_ids\":[" + wall.Id + "],\"margin_mm\":100}}");
            var first = (Vec3)_plan.Extra["vsa5.crop.first"]!;
            var second = (Vec3)_plan.Extra["vsa5.crop.second"]!;
            double mm = _h.Revit.Mm(1);
            Assert.Equal(new[] { -200.0, -200, 4200, 200 }, new[] { first.X, first.Y, second.X, second.Y }.Select(v => Math.Round(v / mm)).ToArray());
        }

        [Fact]
        public void LockedByTemplate_IsRefused_NamingTheTemplate()
        {
            FakeElement template = _h.Revit.VsA5AddTemplate("Mẫu MB", Nc3ViewKind.FloorPlan);
            _h.Revit.VsA5UseTemplate(_plan, template, VsA5Locked.Scale | VsA5Locked.Visibility);
            Assert.Contains("view template \"Mẫu MB\", which locks its scale", Unchanged("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"scale\":50}"));
            Assert.Contains("locks its category", Unchanged("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"hide\":[\"grid\"]}"));
            _h.Ok("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"detail_level\":\"coarse\"}");
            _h.Ok("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"template\":\"none\"}");
            _h.Ok("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"scale\":50}");
        }

        [Fact]
        public void BadArguments_AreRefusedWithAHint()
        {
            FakeElement schedule = _h.Revit.Nc3AddSchedule("Bảng cửa", Nc3ScheduleCategory.Doors);
            Assert.Contains("is a schedule view", Unchanged("set_view_settings", "{\"view_id\":" + schedule.Id + ",\"scale\":50}"));
            Assert.Contains("at least one of", Unchanged("set_view_settings", "{\"view_id\":" + _plan.Id + "}"));
            Assert.Contains("cannot be combined", Unchanged("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"template\":\"x\",\"scale\":5}"));
            Assert.Contains("No view template named", Unchanged("set_view_settings", "{\"view_id\":" + _plan.Id + ",\"template\":\"x\"}"));
            Assert.Contains("unknown category", Unchanged("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"hide\":[\"ufo\"]}"));
            Assert.Contains("#RRGGBB", Unchanged("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"graphics\":{\"categories\":[\"wall\"],\"color\":\"#GGGGGG\"}}"));
            Assert.Contains("does not exist", Unchanged("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"hide_ids\":[987654]}"));
            Assert.Contains("edges cross", Unchanged("create_detail_items", "{\"view_id\":" + _plan.Id + ",\"regions\":[{\"boundary\":[[0,0],[1000,1000],[1000,0],[0,1000]]}]}"));
            Assert.Contains("No line style named", Unchanged("create_detail_items", "{\"view_id\":" + _plan.Id + ",\"lines\":[{\"from\":[0,0],\"to\":[10,0],\"style\":\"?\"}]}"));
            Assert.Contains("Nothing to dimension", Unchanged("auto_dimension_plan", "{\"view_id\":" + _plan.Id + "}"));
            FakeElement section = _h.Revit.Nc3AddView(Nc3ViewKind.Section, "MC");
            section.End = new XY(_h.Revit.Mm(1000), 0);
            Assert.Contains("is a section view", Unchanged("auto_dimension_plan", "{\"view_id\":" + section.Id + "}"));
            Assert.Contains("work in section and elevation views only",
                Unchanged("create_dimensions", "{\"view_id\":" + _plan.Id + ",\"dimensions\":[{\"levels\":[\"Level 1\",\"Level 2\"]}]}"));
        }

        [Fact]
        public void Visibility_HidesShowsAndOverrides_AndCanBeUndone()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(4000, 0));
            JsonValue done = _h.Ok("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"hide\":[\"grid\",\"level\"],\"hide_ids\":[" + wall.Id + "],"
                + "\"graphics\":{\"categories\":[\"wall\"],\"color\":\"#FF0000\",\"line_weight\":5}}");
            Assert.Equal("OST_Grids", _plan.Extra["vsa5.hidden"]);
            Assert.Equal("OST_Levels", done["categories_revit_cannot_hide"][0].AsString);
            Assert.Equal("color=16711680;weight=5;halftone=", _plan.Extra["vsa5.override.OST_Walls"]);
            _h.Ok("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"unhide\":[\"grid\"],\"unhide_ids\":[" + wall.Id + "],\"graphics\":{\"categories\":[\"wall\"],\"reset\":true}}");
            Assert.Equal(string.Empty, _plan.Extra["vsa5.hidden"]);
            Assert.Equal(string.Empty, _plan.Extra["vsa5.hiddenIds"]);
            Assert.Equal(string.Empty, _plan.Extra["vsa5.override.OST_Walls"]);
        }

        [Fact]
        public void HidingManyElements_AsksFirst()
        {
            long[] ids = Enumerable.Range(0, 60).Select(i => _h.Revit.AddWall(new XY(i * 10, 0), new XY(i * 10, 1000)).Id).ToArray();
            _h.Confirmation.Answer = false;
            Unchanged("set_view_visibility", "{\"view_id\":" + _plan.Id + ",\"hide_ids\":[" + string.Join(",", ids) + "]}");
            Assert.Single(_h.Confirmation.Asked);
        }

        [Fact]
        public void Templates_ListCreateApplyUpdate_NeverDelete()
        {
            _h.Ok("manage_view_templates", "{\"action\":\"create\",\"view_id\":" + _plan.Id + ",\"name\":\"MB chuẩn\"}");
            FakeElement other = _h.Revit.Nc3AddView(Nc3ViewKind.FloorPlan, "MB 2", _h.Revit.Levels[1].Id);
            _h.Ok("manage_view_templates", "{\"action\":\"apply\",\"template\":\"MB chuẩn\",\"view_ids\":[" + other.Id + "]}");
            _h.Ok("manage_view_templates", "{\"action\":\"update\",\"template\":\"MB chuẩn\",\"scale\":200}");
            JsonValue list = _h.Ok("manage_view_templates", "{\"action\":\"list\"}");
            Assert.Equal("MB chuẩn", list["templates"][0]["name"].AsString);
            Assert.Equal(200, _h.Revit.Find(list["templates"][0]["id"].AsInt64!.Value)!.Extra["nc3.scale"]);
            Assert.Equal(3, _h.Revit.Committed.Count);
            FakeElement section = _h.Revit.Nc3AddView(Nc3ViewKind.Section, "MC 1");
            Assert.Contains("cannot be applied", Unchanged("manage_view_templates", "{\"action\":\"apply\",\"template\":\"MB chuẩn\",\"view_ids\":[" + section.Id + "]}"));
            Assert.Contains("already exists", Unchanged("manage_view_templates", "{\"action\":\"create\",\"view_id\":" + _plan.Id + ",\"name\":\"MB chuẩn\"}"));
        }

        [Fact]
        public void RunSteps_AcceptsAnnotationsAndViewSettings_AsOneUndoStep()
        {
            JsonValue done = _h.Ok("run_steps", "{\"steps\":["
                + "{\"tool\":\"set_view_settings\",\"args\":{\"view_id\":" + _plan.Id + ",\"scale\":50}},"
                + "{\"tool\":\"create_text_notes\",\"args\":{\"view_id\":" + _plan.Id + ",\"notes\":[{\"text\":\"a\",\"at\":[0,0]}]}}]}");
            Assert.False(done["steps"].IsMissing && done.Count == 0);
            Assert.Single(_h.Revit.Committed);
            Assert.Equal(50, _h.Revit.Find(_plan.Id)!.Extra["nc3.scale"]); // chạy thử của run_steps trả mô hình bằng bản sao
            Assert.Single(_h.Revit.VsA5Items(FakeRevit.VsA5TextCategory));
        }
    }
}
