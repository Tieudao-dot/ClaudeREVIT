using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: <c>set_parameters_by_filter</c>. Kiểm mọi phần tử trước; một chỗ sai (không có thông số, chỉ đọc,
    /// của loại, trỏ tới tầng, sai kiểu) thì không sửa gì và nêu đúng chỗ đó. Một bước hoàn tác; lỗi giữa chừng thì rollback.
    /// </summary>
    public sealed class M1SetParametersTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeRevit Revit => _h.Revit;

        [Fact]
        public void SillHeight900_OnEveryWindow_InMillimetres_OneUndoStep()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 4);
            string before = Revit.Fingerprint();

            JsonValue result = _h.Ok(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows)
                + ",\"changes\":[{\"parameter\":\"sill height\",\"value\":1100},{\"parameter\":\"Comments\",\"value\":\"đã sửa\"}]}");

            Assert.Equal(4, result["changed_elements"].AsInt64);
            Assert.Equal("Sill Height", result["changes"][0]["parameter"].AsString);
            Assert.All(windows, w => Assert.Equal(Revit.Mm(1100), (double)w.Params["Sill Height"].Value!, 9));
            Assert.All(windows, w => Assert.Equal("đã sửa", w.Params["Comments"].Value));
            Assert.Equal(new[] { "AIchatREVIT: set_parameters_by_filter" }, Revit.Committed);
            Assert.Equal(1, Revit.UndoSteps);
            Assert.Equal(4, _h.Log.Last.ElementCount);

            Revit.Undo();
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void OneElementWithoutTheParameter_ChangesNothing_AndNamesIt()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 3);
            windows[2].Params.Remove("Sill Height");
            string before = Revit.Fingerprint();

            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":900}]}");

            Assert.Contains("element " + windows[2].Id, error);
            Assert.Contains("Its instance parameters: \"Comments\", \"Mark\"", error);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void ReadOnlyParameter_IsRefused()
        {
            List<FakeElement> walls = new[] { Revit.AddWall(new XY(0, 0), new XY(5000, 0)) }.ToList();
            walls[0].Params["Area"] = new FakeParam(ParameterKind.Area, true, 1.0);
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(walls) + ",\"changes\":[{\"parameter\":\"Area\",\"value\":5}]}");
            Assert.Contains("read-only", error);
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void TypeParameter_IsNotChanged_TheErrorPointsToChangeTypes()
        {
            Revit.M1TypeParams[M1Scene.DoorType] = new Dictionary<string, FakeParam> { ["Width"] = new FakeParam(ParameterKind.Length, false, Revit.Mm(915)) };
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"changes\":[{\"parameter\":\"Width\",\"value\":1000}]}");
            Assert.Contains("type parameter", error);
            Assert.Contains("change_types", error);
            Assert.Equal(Revit.Mm(915), (double)Revit.M1TypeParams[M1Scene.DoorType]["Width"].Value!);
        }

        [Fact]
        public void LevelParameter_AndLevelsThemselves_AreNotTakenInBulk()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            doors.ForEach(d => d.Params["Level"] = new FakeParam(ParameterKind.ElementId, false, 1L));
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"changes\":[{\"parameter\":\"Level\",\"value\":2}]}");
            Assert.Contains("points to another element", error);

            FakeElement level = Revit.AddElement("Levels", "Level 3");
            level.Params["Elevation"] = new FakeParam(ParameterKind.Length, false, 0.0);
            Assert.Contains("Levels and grids are not changed in bulk",
                _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":[" + level.Id + "],\"changes\":[{\"parameter\":\"Elevation\",\"value\":9000}]}"));
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void WrongKindOfValue_IsRefused_ForTheFirstElement()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 2);
            string error = _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":\"cao\"}]}");
            Assert.Contains("changes[0].value", error);
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void TheSameParameterTwice_OrTwoParametersWithOneName_AreRefused()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 1);
            Assert.Contains("more than once", _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows)
                + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"a\"},{\"parameter\":\"comments\",\"value\":\"b\"}]}"));
            windows[0].Extra[FakeRevit.M1DuplicatePrefix + "Comments"] = 2;
            Assert.Contains("2 parameters named", _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":\"a\"}]}"));
        }

        [Fact]
        public void SixtyElements_AreAsked_TheValueTextIsOneShortLine()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 60);
            _h.Confirmation.Answer = false;
            string value = "dòng 1\ndòng 2" + (char)0x2029 + new string('y', 150);
            string before = Revit.Fingerprint();

            _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Comments\",\"value\":"
                + JsonValue.From(value).ToJson() + "}]}");

            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(60, asked.ElementCount);
            Assert.Equal("Đặt 1 thông số cho 60 cửa sổ.", asked.Summary);
            string detail = Assert.Single(asked.Details);
            Assert.StartsWith("Comments = dòng 1 dòng 2 yyy", detail);
            Assert.True(detail.Length <= ToolLimits.MaxValueCharsInQuestion + 20, detail);
            Assert.DoesNotContain(detail, c => char.IsControl(c) || c == (char)0x2028 || c == (char)0x2029);
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void AFailureInsideRevit_RollsBackTheWholeCommand()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 5);
            string before = Revit.Fingerprint();
            Revit.FailAtWrite = 3;

            _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Sill Height\",\"value\":1000}]}");

            Assert.Equal(new[] { "AIchatREVIT: set_parameters_by_filter" }, Revit.RolledBack);
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void AWindowOwnedByAnotherUser_RefusesEverything()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 3);
            Revit.OwnedByOthers[windows[0].Id] = "hà";
            string before = Revit.Fingerprint();
            Assert.Contains("hà", _h.Fail(BulkTools.SetParametersByFilter, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"changes\":[{\"parameter\":\"Mark\",\"value\":\"W\"}]}"));
            Assert.Equal(before, Revit.Fingerprint());
        }
    }
}
