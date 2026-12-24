using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools.Lv1At;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.DungThu
{
    /// <summary>Lượt test độc lập của đợt sửa lỗi dùng thử (24/12/2026): ca biên, thử phá quanh S3, S5, S8, S9, S10, S12.</summary>
    public sealed class SelftestFixAttackTests
    {
        // ======================= S3: thứ tự đổi tầng đỉnh =======================

        /// <summary>
        /// Đỉnh đang ràng tầng <paramref name="currentTop"/> với độ lệch giữ đỉnh ở <paramref name="top"/>, đổi sang tầng <paramref name="newTop"/>:
        /// trạng thái giữa hai lần đặt không được thấp hơn đỉnh thật (nếu thấp hơn, chiều cao có lúc bằng 0 hay âm).
        /// </summary>
        [Theory]
        [InlineData(7000, 3500, 3500)] // chép tường tầng 2 (đỉnh tầng 3) xuống tầng 1: đặt tầng trước thì đỉnh tạm = chân
        [InlineData(7000, 3500, 3300)]
        [InlineData(3500, 7000, 7000)] // chép lên
        [InlineData(3500, 7000, 6800)]
        [InlineData(10500, 7000, 7400)]
        [InlineData(0, 7000, 7100)]
        public void S3_ChangingTheTopLevel_NeverDropsTheTopBelowItsRealHeight(double currentTop, double newTop, double top)
        {
            double between = LevelCopy.SetTopLevelBeforeOffset(currentTop, newTop)
                ? newTop + (top - currentTop) // đã đổi tầng, độ lệch cũ
                : currentTop + (top - newTop); // đã đổi độ lệch, tầng cũ
            Assert.True(between >= top, "đỉnh tạm " + between + " thấp hơn đỉnh " + top);
        }

        [Fact]
        public void S3_TheRevitLayer_OrdersTheTopLevelAndOffsetByThatRule()
        {
            string code = StaticSources.Of("AIchatREVIT.Tools").Single(f => f.Rel.EndsWith("/RevitWriter.cs", StringComparison.Ordinal)).Code;
            int start = code.IndexOf("private void KeepTopOnALevelAbove(", StringComparison.Ordinal);
            string body = code.Substring(start, code.IndexOf("private static string What(", StringComparison.Ordinal) - start);
            Assert.Contains("if (LevelCopy.SetTopLevelBeforeOffset(BaseZ(top), BaseZ(newTop)))", body);
            int otherwise = body.IndexOf("else", StringComparison.Ordinal);
            Assert.True(otherwise > 0);
            string second = body.Substring(otherwise);
            Assert.True(second.IndexOf("SetDouble(element, topOffsetParameter", StringComparison.Ordinal) < second.IndexOf("SetId(element, topLevelParameter", StringComparison.Ordinal));
        }

        /// <summary>Nhiều tầng phía trên tầng đích: chọn tầng gần đỉnh nhất, không phải tầng thấp nhất hay cao nhất.</summary>
        [Theory]
        [InlineData(10500, 7100, 2)]
        [InlineData(3500, 10400, 3)]
        [InlineData(10500, 3600, 1)]
        public void S3_WithSeveralLevelsAbove_TheNearestToTheTopHoldsIt(double currentTop, double top, int expected) =>
            Assert.Equal(expected, LevelCopy.TopLevelFor(new double[] { 0, 3500, 7000, 10500 }, 0, currentTop, top, 1));

        // ======================= S8: xoá =======================

        [Fact]
        public void S8_TheSameLockedIdTwice_OrInPreview_DeletesNothing_AndAsksNothing()
        {
            using (var h = new ToolHarness())
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
                FakeElement mullion = h.Revit.AddLocked("Curtain Wall Mullions", "Rectangular Mullion", 1, wall.Id);
                string before = h.Revit.Fingerprint();
                h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + mullion.Id + "," + mullion.Id + "]}");
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void S8_RunSteps_WithALaterLockedDelete_DoesNotEvenAskForTheEarlierGoodDelete()
        {
            using (var h = new ToolHarness())
            {
                FakeElement wall = h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
                FakeElement free = h.Revit.AddWall(new XY(0, 3000), new XY(6000, 3000));
                FakeElement mullion = h.Revit.AddLocked("Curtain Wall Mullions", "Rectangular Mullion", 1, wall.Id);
                string before = h.Revit.Fingerprint();
                string error = h.Fail("run_steps", "{\"steps\":[{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + free.Id + "]}},"
                    + "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + mullion.Id + "]}}]}");
                Assert.StartsWith("Step 2 (delete_elements): Revit does not allow", error);
                Assert.Empty(h.Confirmation.Asked);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        // ======================= S9: phòng diện tích 0 =======================

        private const string TwoWalledRooms = "{\"level\":\"Level 1\",\"floors\":false,\"create_rooms\":false,\"rooms\":[{\"name\":\"A\",\"x_mm\":0,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000},"
            + "{\"name\":\"B\",\"x_mm\":3200,\"y_mm\":0,\"w_mm\":3000,\"h_mm\":4000}]}";

        [Fact]
        public void S9_DroppingTheEmptyRoom_TouchesNoRoomThatWasAlreadyThere_AndUndoesInOneStep()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, TwoWalledRooms);
                h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                List<long> old = h.Revit.ElementsOf("Rooms").Select(e => e.Id).ToList();
                Assert.Equal(2, old.Count);
                h.Ok(RoomLayoutTools.CreateRoomLayout, TwoWalledRooms.Replace("\"y_mm\":0", "\"y_mm\":8000"));
                string before = h.Revit.Fingerprint();
                h.Revit.Lv1L2AutoMakesOpenRoom = true;
                h.Revit.Lv1L2CountBias = 1;

                JsonValue done = h.Ok(RoomTools.CreateRooms, "{\"level\":\"Level 1\",\"auto\":true}");
                Assert.Equal(2, done["created"].AsInt64);
                Assert.All(old, id => Assert.NotNull(h.Revit.Find(id)));
                Assert.Equal(4, h.Revit.ElementsOf("Rooms").Count());
                h.Revit.Undo();
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void S9_AsAStepOfRunSteps_TheEmptyRoomIsDroppedToo()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(RoomLayoutTools.CreateRoomLayout, TwoWalledRooms);
                h.Revit.Lv1L2AutoMakesOpenRoom = true;
                h.Revit.Lv1L2CountBias = 1;
                h.Ok("run_steps", "{\"steps\":[{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,9000],\"end\":[6000,9000]}]}},"
                    + "{\"tool\":\"create_rooms\",\"args\":{\"level\":\"Level 1\",\"auto\":true}}]}");
                Assert.Equal(2, h.Revit.ElementsOf("Rooms").Count());
            }
        }

        // ======================= S10: cầu thang không lan can =======================

        private static string Stairs(string extra) =>
            "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[2000,3000],\"direction_deg\":90" + extra + "}";

        [Fact]
        public void S10_ARailingTypeTogetherWithRailingsFalse_StillGivesNoRailings()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc2RailingsPerStairs = 2;
                JsonValue done = h.Ok(StairsTools.CreateStairs, Stairs(",\"railings\":false,\"railing_type\":\"Guardrail - Pipe\""));
                Assert.Equal(0, done["railings"].AsInt64);
                Assert.Empty(h.Revit.ElementsOf("Railings"));
            }
        }

        [Fact]
        public void S10_AsAStepOfRunSteps_RemovesOnlyTheNewRailings()
        {
            using (var h = new ToolHarness())
            {
                h.Revit.Nc2RailingsPerStairs = 2;
                h.Ok(StairsTools.CreateStairs, Stairs(string.Empty));
                List<long> kept = h.Revit.ElementsOf("Railings").Select(e => e.Id).ToList();
                h.Ok("run_steps", "{\"steps\":[{\"tool\":\"create_stairs\",\"args\":" + Stairs(",\"railings\":false").Replace("2000,3000", "9000,3000") + "},"
                    + "{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,9000],\"end\":[6000,9000]}]}}]}");
                Assert.Equal(kept, h.Revit.ElementsOf("Railings").Select(e => e.Id));
            }
        }

        // ======================= S5: không đường nào thành "Đồng ý" =======================

        private static WriteIntent Delete() => new WriteIntent(ToolNames.DeleteElements, 2, true, "Xoá 2 phần tử.");

        [Theory]
        [InlineData(-1, false)]
        [InlineData(-1, true)]
        [InlineData(2, true)]
        [InlineData(int.MaxValue, false)]
        public void S5_AnOddAnswer_IsNeverYes_EvenWhenMarkedDismissed(int choice, bool dismissed)
        {
            var lines = new List<string>();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5), journal: new ErrorJournal(lines.Add));
            broker.Attach(new ScriptedSurface { OnPresent = (r, c) => Task.FromResult(new ApprovalResponse(choice, true, dismissed)) }, () => true);
            Assert.False(broker.Confirm(Delete()));
            Assert.Single(lines);
        }

        [Fact]
        public async Task S5_Stop_WhileTheCardIsOpen_IsNo()
        {
            var lines = new List<string>();
            var card = new ApprovalCardViewModel(new InlineUiDispatcher(), TimeSpan.Zero);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(20), journal: new ErrorJournal(lines.Add));
            broker.Attach(card, () => true);
            Task<bool> asked = Task.Run(() => broker.Confirm(Delete()));
            Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(20)));
            card.DeclineAll();
            Assert.False(await asked);
            Assert.StartsWith("card_auto_no | ", Assert.Single(lines));
        }

        // ======================= S12: đọc một lỗi lạ không được làm hỏng gì =======================

        private sealed class UnreadableError : ArgumentException
        {
            public override string ParamName => throw new InvalidOperationException("không đọc được");
        }

        [Fact]
        public void S12_AnErrorThatCannotBeDescribed_NeitherThrows_NorChangesAnAnswer()
        {
            var lines = new List<string>();
            var journal = new ErrorJournal(lines.Add);
            journal.ToolFailed(ToolNames.CreateWalls, new UnreadableError());
            journal.AutoDeclined("present_error", new UnreadableError());
            Assert.Empty(lines);

            var broker = new ApprovalBroker(TimeSpan.FromSeconds(5), journal: journal);
            broker.Attach(new ScriptedSurface { OnPresent = (r, c) => throw new UnreadableError() }, () => true);
            Assert.False(broker.Confirm(Delete()));
        }

        [Fact]
        public void S12_AFileNameOrAnArgumentInTheMessage_NeverReachesTheJournal()
        {
            const string secret = @"C:\Du an\Nha ong An.rvt";
            var inner = new InvalidOperationException(secret, new ArgumentException(secret, "level"));
            var lines = new List<string>();
            new ErrorJournal(lines.Add).ToolFailed(ToolNames.CreateWalls, new ToolException(secret, inner));
            string line = Assert.Single(lines);
            Assert.DoesNotContain("ong An", line);
            Assert.DoesNotContain(".rvt", line);
            Assert.Contains("param=level", line);
        }
    }
}
