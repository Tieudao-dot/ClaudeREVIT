using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>Lỗi dùng thử S9: <c>create_rooms auto</c> bỏ riêng phòng diện tích 0.</summary>
    public sealed partial class FbS6789Tests
    {
        // ----- S9: create_rooms auto -----

        private void TwoBoxes()
        {
            foreach (double x in new double[] { 0, 10000 })
            {
                R.AddWall(new XY(x, 0), new XY(x + 4000, 0));
                R.AddWall(new XY(x + 4000, 0), new XY(x + 4000, 4000));
                R.AddWall(new XY(x + 4000, 4000), new XY(x, 4000));
                R.AddWall(new XY(x, 4000), new XY(x, 0));
            }
        }

        private const string Auto = "{\"level\":\"Level 1\",\"auto\":true}";

        [Fact]
        public void S9_OneAreaWithZeroSize_IsSkipped_TheOthersAreKept_NumbersHaveNoHole_OneUndoStep()
        {
            TwoBoxes();
            FakeElement old = R.Nc1AddRoom(1, new XY(100000, 100000), "Hở", "90");
            R.Lv1L2AutoMakesOpenRoom = true;
            R.FbOpenRoomFirst = true;
            R.Lv1L2CountBias = 1;
            string oldBefore = old.Name + "|" + old.Extra["nc1.number"] + "|" + old.Boundary.Count;

            JsonValue result = _h.Ok(RoomTools.CreateRooms, Auto);

            Assert.Equal(2, result["created"].AsInt64);
            Assert.Equal(1, result["skipped_not_enclosed"].AsInt64);
            Assert.Equal(3, R.ElementsOf("Rooms").Count); // hai phòng mới + phòng diện tích 0 khách đã đặt từ trước
            FakeElement stillThere = R.ElementsOf("Rooms").Single(r => r.Id == old.Id);
            Assert.Equal(oldBefore, stillThere.Name + "|" + stillThere.Extra["nc1.number"] + "|" + stillThere.Boundary.Count);
            long[] numbers = result["rooms"].Items.Select(r => long.Parse(r["number"].AsString!)).ToArray();
            Assert.Equal(numbers[0] + 1, numbers[1]);
            Assert.Equal(91, numbers[0]); // số Revit cấp cho phòng bị bỏ được dùng lại
            Assert.Single(R.Committed);
            Assert.Equal(1, R.UndoSteps);
            Assert.Equal(3, _h.Log.Last.ElementCount); // khai cho cổng: 3 vùng Revit đếm được
        }

        [Fact]
        public void S9_WhenEveryAreaHasZeroSize_ItFails_AndNothingChanges()
        {
            R.Lv1L2AutoMakesOpenRoom = true;
            R.Lv1L2CountBias = 1;
            string before = R.Fingerprint();
            string error = _h.Fail(RoomTools.CreateRooms, Auto);
            Assert.Contains("area 0", error);
            Assert.Equal(before, R.Fingerprint());
            Assert.Empty(R.Committed);
        }

        [Fact]
        public void RoomCleanup_NeverTouchesARoomThatExistedBefore()
        {
            var made = new List<Nc1CreatedRoom>
            {
                new Nc1CreatedRoom { Id = 5, Number = "1", Area = 0 },
                new Nc1CreatedRoom { Id = 7, Number = "2", Area = 0 },
                new Nc1CreatedRoom { Id = 8, Number = "3", Area = 10 },
            };
            RoomAutoCleanup plan = RoomAutoCleanup.Plan(made, new HashSet<long> { 5 });
            Assert.Equal(new long[] { 7 }, plan.Remove);
            Assert.Equal(new[] { new KeyValuePair<long, string>(8, "2") }, plan.Renumber);
        }
    }
}
