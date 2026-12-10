using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc1
{
    /// <summary>Đợt nâng cấp N1: <c>rotate_elements</c> và <c>mirror_elements</c> trên Revit giả, cổng an toàn thật.</summary>
    public sealed class Nc1TransformTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        // ----- rotate_elements -----

        [Fact]
        public void Rotate_ColumnAboutAGivenCenter_GivesTheRightPositionInMm_InOneTransaction()
        {
            FakeElement column = Column(6000, 0);
            JsonValue result = _h.Ok(TransformTools.RotateElements, "{\"element_ids\":[" + column.Id + "],\"angle_deg\":90,\"center\":{\"x_mm\":0,\"y_mm\":0}}");

            JsonValue location = result["elements"][0]["location"];
            Assert.Equal(0, location["x_mm"].AsDouble!.Value, 1);
            Assert.Equal(6000, location["y_mm"].AsDouble!.Value, 1);
            Assert.Equal(90, result["angle_deg"].AsDouble);
            Assert.Equal("given", result["center_source"].AsString);
            Assert.Equal(new[] { "AIchatREVIT: rotate_elements" }, _h.Revit.Committed);
            Assert.Equal(FakeUnits.Angle * 90, (double)column.Extra["nc1.rotation"]!, 9);
            Assert.Contains("One Ctrl+Z", result["undo"].AsString);
        }

        [Fact]
        public void Rotate_WithoutCenter_TurnsAboutTheCombinedBoundingBoxCenter()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(4000, 0));
            JsonValue result = _h.Ok(TransformTools.RotateElements, "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":90}");

            Assert.Equal(2000, result["center"]["x_mm"].AsDouble);
            Assert.Equal(0, result["center"]["y_mm"].AsDouble);
            Assert.StartsWith("default", result["center_source"].AsString);
            JsonValue moved = result["elements"][0];
            Assert.Equal(2000, moved["start"]["x_mm"].AsDouble!.Value, 1);
            Assert.Equal(-2000, moved["start"]["y_mm"].AsDouble!.Value, 1);
            Assert.Equal(2000, moved["end"]["x_mm"].AsDouble!.Value, 1);
            Assert.Equal(2000, moved["end"]["y_mm"].AsDouble!.Value, 1);
        }

        [Fact]
        public void Rotate_WallWithADoor_TurnsTheDoorToo_AndCountsIt()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":3000}]}");
            FakeElement door = _h.Revit.Elements.Single(e => e.Category == "Doors");

            JsonValue result = _h.Ok(TransformTools.RotateElements, "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":90,\"center\":{\"x_mm\":0,\"y_mm\":0}}");

            Assert.Equal(1, result["rotated_along"].AsInt64);
            Assert.Equal(0, _h.Revit.Nc1ToMm(door.Start.X), 1);
            Assert.Equal(3000, _h.Revit.Nc1ToMm(door.Start.Y), 1);
            Assert.Equal(2, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void Rotate_SixtyElements_AsksFirst_AndANoLeavesTheModelUnchanged()
        {
            string ids = string.Join(",", Enumerable.Range(0, 60).Select(i => Column(i * 1000, 0).Id));
            _h.Confirmation.Answer = false;
            string before = _h.Revit.Fingerprint();

            string error = _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + ids + "],\"angle_deg\":45}");

            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(60, asked.ElementCount);
            Assert.Contains("Xoay 60 phần tử 45°", asked.Summary);
            Assert.Contains("declined", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Rotate_ThenOneUndo_RestoresTheModel()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = _h.Revit.Fingerprint();
            _h.Ok(TransformTools.RotateElements, "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":-30}");
            Assert.NotEqual(before, _h.Revit.Fingerprint());
            Assert.Equal("AIchatREVIT: rotate_elements", _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void Rotate_FailureInsideRevit_RollsBackEverything()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAtWrite = 1;
            _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":45}");
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(new[] { "AIchatREVIT: rotate_elements" }, _h.Revit.RolledBack);
        }

        [Fact]
        public void Rotate_RefusesPinnedElements_LevelsTypes_RepeatedIds_ZeroAngle_AndUnknownIds()
        {
            FakeElement pinned = Column(0, 0);
            pinned.Pinned = true;
            FakeElement type = _h.Revit.AddTypeElement("Walls", "Generic - 200mm");
            _h.Ok(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"}]}");
            FakeElement level = _h.Revit.Elements.Last(e => e.Category == "Levels");
            _h.Revit.Committed.Clear();
            string before = _h.Revit.Fingerprint();

            Assert.Contains("pinned", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + pinned.Id + "],\"angle_deg\":45}"));
            Assert.Contains("types", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + type.Id + "],\"angle_deg\":45}"));
            Assert.Contains("levels", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + level.Id + "],\"angle_deg\":45}"));
            Assert.Contains("same id more than once", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + pinned.Id + "," + pinned.Id + "],\"angle_deg\":45}"));
            Assert.Contains("leaves every element where it is", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + pinned.Id + "],\"angle_deg\":360}"));
            Assert.Contains("do not exist", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[987654],\"angle_deg\":45}"));
            Assert.StartsWith("Invalid arguments", _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + pinned.Id + "],\"angle_deg\":400}"));
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Fact]
        public void Rotate_ElementOwnedByAnotherUser_IsRefusedBeforeAskingOrWriting()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Revit.OwnedByOthers[wall.Id] = "minh";
            string error = _h.Fail(TransformTools.RotateElements, "{\"element_ids\":[" + wall.Id + "],\"angle_deg\":45}");
            Assert.Contains("minh", error);
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        // ----- mirror_elements -----

        [Fact]
        public void Mirror_DefaultKeepsTheOriginal_AndCreatesAMirroredCopyAboutTheLine()
        {
            FakeElement column = Column(2000, 1000);
            JsonValue result = _h.Ok(TransformTools.MirrorElements,
                "{\"element_ids\":[" + column.Id + "],\"axis\":{\"start\":{\"x_mm\":5000,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":3000}}}");

            Assert.True(result["kept_original"].AsBoolean);
            Assert.Equal(1, result["created"].AsInt64);
            long copy = result["new_ids"][0].AsInt64!.Value;
            Assert.NotEqual(column.Id, copy);
            Assert.Equal(8000, result["elements"][0]["location"]["x_mm"].AsDouble!.Value, 1);
            Assert.Equal(1000, result["elements"][0]["location"]["y_mm"].AsDouble!.Value, 1);
            Assert.Equal(2000, _h.Revit.Nc1ToMm(column.Start.X), 1);
            Assert.Equal(1, _h.Log.Last.ElementCount);
            Assert.Equal(new[] { "AIchatREVIT: mirror_elements" }, _h.Revit.Committed);
        }

        [Fact]
        public void Mirror_AboutAGridByName_WithoutKeepingTheOriginal_FlipsInPlace_AndChecksOwnership()
        {
            _h.Ok(ToolNames.CreateGrids, "{\"lines\":[{\"name\":\"3\",\"start\":{\"x_mm\":10000,\"y_mm\":-5000},\"end\":{\"x_mm\":10000,\"y_mm\":20000}}]}");
            FakeElement column = Column(7000, 4000);
            int checks = _h.Revit.OwnershipChecks;
            int count = _h.Revit.Elements.Count;

            JsonValue result = _h.Ok(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "],\"axis_grid\":\"3\",\"keep_original\":false}");

            Assert.False(result["kept_original"].AsBoolean);
            Assert.Equal("3", result["axis_grid"].AsString);
            Assert.Equal(13000, _h.Revit.Nc1ToMm(column.Start.X), 1);
            Assert.Equal(count, _h.Revit.Elements.Count);
            Assert.True(_h.Revit.OwnershipChecks > checks);
            Assert.Equal(true, column.Extra["nc1.mirrored"]);
        }

        [Fact]
        public void Mirror_WallWithADoor_CopiesTheDoorWithItsWall_AndCountsBoth()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            _h.Ok(ToolNames.PlaceDoorWindow, "{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":" + wall.Id + ",\"offset_mm\":1500}]}");
            _h.NewTurn();

            JsonValue result = _h.Ok(TransformTools.MirrorElements,
                "{\"element_ids\":[" + wall.Id + "],\"axis\":{\"start\":{\"x_mm\":0,\"y_mm\":5000},\"end\":{\"x_mm\":1000,\"y_mm\":5000}}}");

            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);
            FakeElement newWall = _h.Revit.Elements.Last(e => e.Category == "Walls");
            FakeElement newDoor = _h.Revit.Elements.Last(e => e.Category == "Doors");
            Assert.Equal(newWall.Id, newDoor.HostId);
            Assert.Equal(10000, _h.Revit.Nc1ToMm(newDoor.Start.Y), 1);
        }

        [Fact]
        public void Mirror_RefusesBadAxes_AnnotationMixedWithModel_AndUnknownGrids()
        {
            FakeElement column = Column(0, 0);
            FakeElement note = _h.Revit.AddElement("Text Notes", "Text Note", 1);
            note.Extra["nc1.viewSpecific"] = true;
            _h.Ok(ToolNames.CreateGrids, "{\"lines\":[{\"name\":\"A\",\"start\":{\"x_mm\":0,\"y_mm\":0},\"end\":{\"x_mm\":10000,\"y_mm\":0}}]}");
            _h.Revit.Elements.Single(e => e.Category == "Grids").Extra["nc1.curved"] = true;
            _h.Revit.Committed.Clear();
            string before = _h.Revit.Fingerprint();
            string axis = ",\"axis\":{\"start\":{\"x_mm\":5000,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":3000}}";

            Assert.Contains("exactly one of", _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "]}"));
            Assert.Contains("not both", _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "]" + axis + ",\"axis_grid\":\"A\"}"));
            Assert.Contains("do not define a mirror line", _h.Fail(TransformTools.MirrorElements,
                "{\"element_ids\":[" + column.Id + "],\"axis\":{\"start\":{\"x_mm\":5000,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":5}}}"));
            Assert.Contains("one view only", _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "," + note.Id + "]" + axis + "}"));
            Assert.Contains("curved", _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "],\"axis_grid\":\"A\"}"));
            string unknown = _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "],\"axis_grid\":\"Z9\"}");
            Assert.Contains("Z9", unknown);
            Assert.Contains("A", unknown);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Mirror_InPlace_RefusesPinned_ButACopyOfAPinnedElementIsAllowed()
        {
            FakeElement column = Column(0, 0);
            column.Pinned = true;
            string axis = ",\"axis\":{\"start\":{\"x_mm\":5000,\"y_mm\":0},\"end\":{\"x_mm\":5000,\"y_mm\":3000}}";
            Assert.Contains("pinned", _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "]" + axis + ",\"keep_original\":false}"));
            JsonValue copied = _h.Ok(TransformTools.MirrorElements, "{\"element_ids\":[" + column.Id + "]" + axis + "}");
            Assert.Equal(1, copied["created"].AsInt64);
            Assert.False(_h.Revit.Find(copied["new_ids"][0].AsInt64!.Value)!.Pinned);
        }

        [Fact]
        public void Mirror_FiftyOneCopies_AsksFirst_AndANoChangesNothing()
        {
            string ids = string.Join(",", Enumerable.Range(0, 51).Select(i => Column(i * 1000, 0).Id));
            _h.Confirmation.Answer = false;
            string before = _h.Revit.Fingerprint();
            _h.Fail(TransformTools.MirrorElements, "{\"element_ids\":[" + ids + "],\"axis\":{\"start\":{\"x_mm\":0,\"y_mm\":5000},\"end\":{\"x_mm\":1000,\"y_mm\":5000}}}");
            Assert.Equal(51, Assert.Single(_h.Confirmation.Asked).ElementCount);
            Assert.Contains("giữ bản gốc", _h.Confirmation.Asked[0].Summary);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        private FakeElement Column(double xMm, double yMm)
        {
            FakeElement column = _h.Revit.AddElement("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", 1,
                new XY(_h.Revit.Mm(xMm), _h.Revit.Mm(yMm)));
            column.TopLevelId = 2;
            return column;
        }
    }
}
