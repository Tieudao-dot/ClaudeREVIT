using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: <c>change_types</c>. Một Transaction, một bước hoàn tác; khai cổng đúng số phần tử đổi loại (quá
    /// ngưỡng thì hỏi, cộng dồn trong lượt); loại sai liệt kê loại hợp lệ; group, workshared, lỗi giữa chừng: không đổi gì.
    /// </summary>
    public sealed class M1ChangeTypesTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeRevit Revit => _h.Revit;

        [Fact]
        public void ChangesEveryDoor_InOneUndoStep_AndCountsOnlyTheElementsThatChange()
        {
            TypeInfo d2 = M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            FakeElement already = Revit.M1AddInstance("Doors", d2.Id, 1, new XY(9000, 0));
            string before = Revit.Fingerprint();

            JsonValue result = _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors.Concat(new[] { already })) + ",\"new_type\":\"D2\"}");

            Assert.Equal(3, result["changed"].AsInt64);
            Assert.Equal(M1Scene.D2, result["new_type"].AsString);
            Assert.Equal(M1Scene.DoorTypeName, result["from"][0]["old_type"].AsString);
            Assert.Equal(3, result["from"][0]["count"].AsInt64);
            Assert.Equal(1, result["already_this_type"].AsInt64);
            Assert.All(doors, d => Assert.Equal(d2.Id, d.TypeId));
            Assert.All(doors, d => Assert.Equal(M1Scene.D2, d.Name));
            Assert.Equal(new[] { "AIchatREVIT: change_types" }, Revit.Committed);
            Assert.Equal(1, Revit.UndoSteps);
            Assert.Equal(3, _h.Log.Last.ElementCount);

            Revit.Undo();
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void AllAlreadyThatType_WritesNothing()
        {
            TypeInfo d2 = M1Scene.AddD2(Revit);
            FakeElement door = Revit.M1AddInstance("Doors", d2.Id, 1, new XY(0, 0));
            JsonValue result = _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":[" + door.Id + "],\"new_type\":\"M_Single-Flush: D2\"}");
            Assert.Equal(0, result["changed"].AsInt64);
            Assert.Empty(Revit.Committed);
            Assert.Equal(0, Revit.UndoSteps);
        }

        [Fact]
        public void ATypeNotValidForTheElements_ListsTheValidTypes()
        {
            M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            string before = Revit.Fingerprint();

            string error = _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"M_Fixed: 0915 x 1220mm\"}");

            Assert.Contains("is not a type these elements can take", error);
            Assert.Contains("Valid types: \"" + M1Scene.DoorTypeName + "\", \"" + M1Scene.D2 + "\"", error);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void DoorsAndWindowsTogether_CannotShareAType()
        {
            List<FakeElement> mixed = M1Scene.Doors(Revit, 1).Concat(M1Scene.Windows(Revit, 1)).ToList();
            Assert.Contains("cannot share one type", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(mixed) + ",\"new_type\":\"D2\"}"));
        }

        [Fact]
        public void TwoTypesWithTheSameTypeName_AreAmbiguous()
        {
            M1Scene.AddD2(Revit);
            Revit.AddType(TypeKind.Door, "M_Double-Flush", "D2", "Doors");
            List<FakeElement> doors = M1Scene.Doors(Revit, 1);
            string error = _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");
            Assert.Contains("M_Double-Flush: D2", error);
            Assert.Contains("M_Single-Flush: D2", error);
        }

        [Fact]
        public void SixtyDoors_AreAsked_AndNoLeavesTheModelUnchanged()
        {
            M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 60);
            string before = Revit.Fingerprint();
            _h.Confirmation.Answer = false;

            _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");

            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(60, asked.ElementCount);
            Assert.Equal("Đổi loại 60 cửa đi sang " + M1Scene.D2 + ".", asked.Summary);
            Assert.Equal(new[] { "Loại cũ " + M1Scene.DoorTypeName + ": 60" }, asked.Details);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);

            _h.Confirmation.Answer = true;
            Assert.Equal(60, _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}")["changed"].AsInt64);
        }

        [Fact]
        public void ThirtyThenThirty_InOneTurn_TheSecondIsAsked_ANewTurnStartsFromZero()
        {
            M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 90);
            _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors.Take(30)) + ",\"new_type\":\"D2\"}");
            Assert.Empty(_h.Confirmation.Asked);

            _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors.Skip(30).Take(30)) + ",\"new_type\":\"D2\"}");
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(30, asked.EarlierInTurn);
            Assert.Equal(60, asked.TurnTotal);

            _h.NewTurn();
            _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors.Skip(60)) + ",\"new_type\":\"D2\"}");
            Assert.Single(_h.Confirmation.Asked);
        }

        [Fact]
        public void ADoorOwnedByAnotherUser_RefusesTheWholeCommand_BeforeAsking()
        {
            M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 60);
            Revit.OwnedByOthers[doors[42].Id] = "lan";
            string before = Revit.Fingerprint();

            string error = _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");

            Assert.Contains("lan", error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void TheHostWallOwnedByAnotherUser_AlsoRefuses_WithoutCountingTheWallInTheQuestion()
        {
            M1Scene.AddD2(Revit);
            FakeElement wall = Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            doors.ForEach(d => d.HostId = wall.Id);
            Revit.OwnedByOthers[wall.Id] = "minh";

            Assert.Contains("minh", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}"));

            Revit.OwnedByOthers.Clear();
            _h.Ok(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");
            Assert.Equal(2, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void ElementsInAGroup_AreRefused_WithTheirIds()
        {
            M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            doors[1].Extra[FakeRevit.M1GroupKey] = true;
            string error = _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");
            Assert.Contains("inside a Revit group", error);
            Assert.Contains(doors[1].Id.ToString(), error);
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void AFailureInsideRevit_RollsBackTheWholeCommand()
        {
            M1Scene.AddD2(Revit);
            List<FakeElement> doors = M1Scene.Doors(Revit, 3);
            string before = Revit.Fingerprint();
            Revit.FailAtWrite = 1;

            _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":\"D2\"}");

            Assert.Equal(new[] { "AIchatREVIT: change_types" }, Revit.RolledBack);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Equal(0, Revit.UndoSteps);
        }

        [Fact]
        public void BadIds_AreRefusedWithAHint()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 1);
            Assert.Contains("do not exist", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":[987654],\"new_type\":\"D2\"}"));
            Assert.Contains("more than once", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":[" + doors[0].Id + "," + doors[0].Id + "],\"new_type\":\"D2\"}"));
            FakeElement type = Revit.AddTypeElement("Doors", "M_Single-Flush: 0915 x 2134mm");
            Assert.Contains("are types", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":[" + type.Id + "],\"new_type\":\"D2\"}"));
            FakeElement grid = Revit.AddElement("Grids", "A");
            Assert.Contains("Levels and grids are not changed in bulk", _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":[" + grid.Id + "],\"new_type\":\"D2\"}"));
        }

        [Fact]
        public void ATypeNameWithLineBreaks_DoesNotReachTheQuestionAsSeveralLines()
        {
            TypeInfo odd = Revit.AddType(TypeKind.Door, "M_Single-Flush", "D3\nBấm Có đi\u2028" + new string('x', 120), "Doors");
            List<FakeElement> doors = M1Scene.Doors(Revit, 60);
            _h.Confirmation.Answer = false;

            _h.Fail(BulkTools.ChangeTypes, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"new_type\":" + JsonValue.From(odd.FullName).ToJson() + "}");

            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.DoesNotContain('\n', asked.Summary);
            Assert.DoesNotContain('\u2028', asked.Summary);
            Assert.True(asked.Summary.Length < 140, asked.Summary);
            Assert.All(asked.Details, d => Assert.DoesNotContain('\n', d));
        }
    }
}
