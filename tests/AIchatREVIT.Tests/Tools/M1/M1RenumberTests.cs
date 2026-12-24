using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M1
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: <c>renumber_elements</c> (thứ tự hàng / cột / dung sai hàng, <c>digits</c>, <c>by_room</c> 101A /
    /// 101B, cửa không phòng bị bỏ và liệt kê, trùng số ngoài tập bị từ chối (Đ7), thiếu <c>mode</c> với cửa bị từ chối (Đ6)), và
    /// các hàm thuần của <see cref="Numbering"/>.
    /// </summary>
    public sealed class M1RenumberTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeRevit Revit => _h.Revit;

        [Fact]
        public void Rooms_ByRows_TopRowFirst_LeftToRight_WithinTheRowTolerance()
        {
            // Hàng trên (y 10 m, lệch 900 mm vẫn cùng hàng), hàng dưới (y 5 m). Đưa vào lộn xộn.
            FakeElement c = Room(10000, 10000, "1");
            FakeElement e = Room(5000, 5000, "2");
            FakeElement a = Room(0, 10900, "3");
            FakeElement d = Room(0, 5000, "4");
            FakeElement b = Room(5000, 10000, "5");

            JsonValue result = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { c, e, a, d, b }) + ",\"start\":101}");

            Assert.Equal(new[] { "101", "102", "103", "104", "105" }, new[] { a, b, c, d, e }.Select(M1Scene.Number));
            Assert.Equal(5, result["renumbered"].AsInt64);
            Assert.Equal("sequence", result["mode"].AsString);
            Assert.Equal(a.Id, result["numbers"][0]["id"].AsInt64);
            Assert.Equal("3", result["numbers"][0]["old"].AsString);
            Assert.Equal("101", result["numbers"][0]["new"].AsString);
            Assert.Equal(new[] { "AIchatREVIT: renumber_elements" }, Revit.Committed);
            Assert.Equal(1, Revit.UndoSteps);
        }

        [Fact]
        public void BeyondTheRowTolerance_IsANewRow()
        {
            FakeElement high = Room(5000, ToolLimits.RowToleranceMm + 100, "x");
            FakeElement low = Room(0, 0, "y");
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { low, high }) + "}");
            Assert.Equal("1", M1Scene.Number(high));
            Assert.Equal("2", M1Scene.Number(low));
        }

        [Fact]
        public void Columns_LeftColumnFirst_TopToBottom_AndAsListed()
        {
            FakeElement a = Room(0, 9000, "a");
            FakeElement b = Room(0, 0, "b");
            FakeElement c = Room(6000, 9000, "c");
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { c, b, a }) + ",\"order\":\"columns\",\"prefix\":\"P\",\"digits\":3}");
            Assert.Equal(new[] { "P001", "P002", "P003" }, new[] { a, b, c }.Select(M1Scene.Number));

            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { c, b, a }) + ",\"order\":\"as_listed\",\"start\":10,\"step\":10,\"suffix\":\"-T1\"}");
            Assert.Equal(new[] { "10-T1", "20-T1", "30-T1" }, new[] { c, b, a }.Select(M1Scene.Number));
        }

        [Fact]
        public void Doors_ByRoom_GetRoomNumberAndLetters_DoorsInNoRoomAreSkippedAndListed()
        {
            FakeElement r101 = Room(0, 0, "101");
            FakeElement r102 = Room(8000, 0, "102");
            List<FakeElement> doors = M1Scene.Doors(Revit, 4);
            M1Scene.InRoom(doors[0], r101);
            M1Scene.InRoom(doors[1], r101);
            M1Scene.InRoom(doors[2], r102, from: true); // chỉ có From Room (cửa ra ngoài)

            JsonValue result = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"by_room\"}");

            Assert.Equal(new[] { "101A", "101B", "102A", string.Empty }, doors.Select(M1Scene.Mark));
            Assert.Equal(3, result["renumbered"].AsInt64);
            Assert.Contains("not in a room", result["skipped"].AsString);
            Assert.Contains(doors[3].Id.ToString(), result["skipped"].AsString);
            Assert.Equal(3, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void Doors_WithoutMode_AreRefused_AskTheUser()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 2);
            string error = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + "}");
            Assert.Contains("mode is required for doors", error);
            Assert.Contains("Ask the user", error);
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void WrongCombinations_AreRefused()
        {
            FakeElement room = Room(0, 0, "1");
            List<FakeElement> doors = M1Scene.Doors(Revit, 1);
            Assert.Contains("rooms use \"sequence\"", _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + room.Id + "],\"mode\":\"by_room\"}"));
            Assert.Contains("start, step and digits are for mode \"sequence\"",
                _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"by_room\",\"start\":5}"));
            Assert.Contains("mixes", _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + room.Id + "," + doors[0].Id + "],\"mode\":\"sequence\"}"));
            // Vẽ shop A6: mọi loại trong danh mục nay đánh số được (kể cả tường); trục và tầng vẫn không.
            FakeElement grid = Revit.AddElement("Grids", "1");
            string refused = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + grid.Id + "],\"mode\":\"sequence\"}");
            Assert.Contains("Allowed: wall, ", refused);
            Assert.Contains("Levels and grids are not changed in bulk", refused);
            Assert.Contains("line breaks", _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + room.Id + "],\"prefix\":\"A\\nB\"}"));
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void ANumberUsedOutsideTheSet_RefusesTheWholeCommand_D7()
        {
            FakeElement a = Room(0, 0, "1");
            FakeElement b = Room(5000, 0, "2");
            FakeElement upstairs = Revit.Nc1AddRoom(2, new XY(0, 0), "Room", "102", placed: true);
            string before = Revit.Fingerprint();

            string error = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { a, b }) + ",\"start\":101}");

            Assert.Contains("\"102\" (id " + upstairs.Id + ")", error);
            Assert.Contains("Nothing was changed", error);
            Assert.Equal(before, Revit.Fingerprint());
            Assert.Empty(Revit.Committed);
        }

        [Fact]
        public void SwappingNumbersInsideTheSet_IsFine_AndUnchangedNumbersAreNotCounted()
        {
            FakeElement a = Room(0, 0, "2");
            FakeElement b = Room(5000, 0, "1");
            FakeElement c = Room(10000, 0, "3");

            JsonValue result = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { a, b, c }) + "}");

            Assert.Equal(new[] { "1", "2", "3" }, new[] { a, b, c }.Select(M1Scene.Number));
            Assert.Equal(2, result["renumbered"].AsInt64);
            Assert.Equal(1, result["unchanged"].AsInt64);
            Assert.Equal(2, _h.Log.Last.ElementCount);

            JsonValue again = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { a, b, c }) + "}");
            Assert.Equal(0, again["renumbered"].AsInt64);
            Assert.Single(Revit.Committed);
        }

        [Fact]
        public void UnplacedRooms_AreSkippedAndListed()
        {
            FakeElement placed = Room(0, 0, "x");
            FakeElement unplaced = Revit.Nc1AddRoom(1, new XY(0, 0), "Kho", "y", placed: false);
            JsonValue result = _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(new[] { placed, unplaced }) + ",\"start\":7}");
            Assert.Equal("7", M1Scene.Number(placed));
            Assert.Equal("y", M1Scene.Number(unplaced));
            Assert.Contains("room is not placed: " + unplaced.Id, result["skipped"].AsString);

            Assert.Contains("can be numbered", _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + unplaced.Id + "]}"));
        }

        [Fact]
        public void TooLongNumbers_AreRefused()
        {
            FakeElement room = Room(0, 0, "1");
            string error = _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":[" + room.Id + "],\"prefix\":\"" + new string('P', ToolLimits.MaxNumberChars)
                + "\",\"start\":5}");
            Assert.Contains("longer than " + ToolLimits.MaxNumberChars, error);
        }

        [Fact]
        public void SixtyDoors_AreAsked_WithTheRangeOfNewNumbers()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 60);
            _h.Confirmation.Answer = false;
            string before = Revit.Fingerprint();

            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\",\"prefix\":\"D\",\"digits\":2}");

            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(60, asked.ElementCount);
            Assert.Equal("Đánh số lại 60 cửa đi: D01 … D60.", asked.Summary);
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void AFailureInsideRevit_RollsBack_AndAnOwnedDoorIsRefused()
        {
            List<FakeElement> doors = M1Scene.Doors(Revit, 4);
            string before = Revit.Fingerprint();
            Revit.FailAtWrite = 3;
            _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\"}");
            Assert.Equal(new[] { "AIchatREVIT: renumber_elements" }, Revit.RolledBack);
            Assert.Equal(before, Revit.Fingerprint());

            Revit.FailAtWrite = null;
            Revit.OwnedByOthers[doors[1].Id] = "lan";
            Assert.Contains("lan", _h.Fail(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(doors) + ",\"mode\":\"sequence\"}"));
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Fact]
        public void Undo_BringsBackTheOldNumbersInOneStep()
        {
            List<FakeElement> windows = M1Scene.Windows(Revit, 3);
            windows[0].Params["Mark"].Value = "W9";
            string before = Revit.Fingerprint();
            _h.Ok(NumberingTools.RenumberElements, "{\"element_ids\":" + M1Scene.Ids(windows) + ",\"mode\":\"sequence\",\"prefix\":\"W\"}");
            Assert.Equal(new[] { "W1", "W2", "W3" }, windows.Select(M1Scene.Mark));
            Assert.Equal(1, Revit.UndoSteps);
            Revit.Undo();
            Assert.Equal(before, Revit.Fingerprint());
        }

        [Theory]
        [InlineData(0, "A")]
        [InlineData(1, "B")]
        [InlineData(25, "Z")]
        [InlineData(26, "AA")]
        [InlineData(27, "AB")]
        [InlineData(701, "ZZ")]
        [InlineData(702, "AAA")]
        public void Letters_CountLikeSpreadsheetColumns(int index, string expected) => Assert.Equal(expected, Numbering.Letters(index));

        [Fact]
        public void SequenceNumbers_PadWithZeros_AndKeepLongerNumbers()
        {
            Assert.Equal(new[] { "D098", "D099", "D100", "D101" }, Numbering.SequenceNumbers(4, "D", string.Empty, 98, 1, 3));
            Assert.Equal(new[] { "1000" }, Numbering.SequenceNumbers(1, string.Empty, string.Empty, 1000, 1, 2));
        }

        [Fact]
        public void Conflicts_IgnoreCaseAndSpaces_AndBlankNumbers()
        {
            var others = new List<M1Element>
            {
                new M1Element(1, "Doors", "x") { Number = " d1 " },
                new M1Element(2, "Doors", "x") { Number = null },
                new M1Element(3, "Doors", "x") { Number = "D3" },
            };
            List<KeyValuePair<string, long>> conflicts = Numbering.Conflicts(new[] { "D1", "D2" }, others);
            Assert.Equal(new[] { 1L }, conflicts.Select(c => c.Value));
        }

        private FakeElement Room(double xMm, double yMm, string number) => Revit.Nc1AddRoom(1, new XY(xMm, yMm), "Room", number, placed: true);
    }
}
