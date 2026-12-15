using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test tổng thể (chủ dự án dặn 09/12/2026): cổng an toàn cộng dồn số phần tử các lệnh ghi trong một lượt chat; tổng
    /// vượt <see cref="SafetyLimits.ConfirmAboveTurnElementCount"/> thì lệnh tiếp theo phải hỏi. Có: đếm lại từ 0. Không: lệnh
    /// không làm, tổng giữ. Xoá luôn hỏi riêng, không cộng vào tổng. Lượt mới (khách gửi tin) đếm lại từ 0.
    /// </summary>
    public sealed class TurnTotalTests
    {
        private static WriteIntent Writes(int count, string tool = ToolNames.CreateWalls) => new WriteIntent(tool, count, false, "Vẽ " + count + " tường.");

        [Fact]
        public void SmallWrites_AddUp_AndTheOneThatCrossesTheLimitIsAsked()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            int limit = SafetyLimits.ConfirmAboveTurnElementCount;

            Assert.True(gate.Review(Writes(limit - 20)).Allowed);
            Assert.True(gate.Review(Writes(20)).Allowed); // đúng bằng ngưỡng: chưa hỏi
            Assert.Empty(confirmation.Asked);
            Assert.Equal(limit, gate.UnconfirmedInTurn);

            Assert.True(gate.Review(Writes(1)).Allowed); // vượt: hỏi, khách bấm Có
            WriteIntent asked = Assert.Single(confirmation.Asked);
            Assert.Equal(limit, asked.EarlierInTurn);
            Assert.Equal(1, asked.ElementCount);
            Assert.Equal(limit + 1, asked.TurnTotal);
            Assert.Equal(ConfirmationReason.TurnTotal, SafetyPolicyGate.ReasonFor(Writes(1), limit));
            Assert.Equal(0, gate.UnconfirmedInTurn); // đã xác nhận tới đây: đếm lại

            Assert.True(gate.Review(Writes(limit)).Allowed);
            Assert.Single(confirmation.Asked);
        }

        [Fact]
        public void Declined_ChangesNothing_AndTheTotalStays()
        {
            var confirmation = new FakeConfirmation { Answer = false };
            var gate = new SafetyPolicyGate(confirmation);
            Assert.True(gate.Review(Writes(40)).Allowed);
            SafetyDecision declined = gate.Review(Writes(20));
            Assert.False(declined.Allowed);
            Assert.True(declined.DeclinedByUser);
            Assert.Contains("already changed in this chat turn", declined.Reason);
            Assert.Contains("do not split the change into smaller calls or wait for a new turn", declined.Reason);
            Assert.Equal(40, gate.UnconfirmedInTurn);

            // Chia nhỏ hơn nữa vẫn bị hỏi khi tổng vượt.
            Assert.False(gate.Review(Writes(11)).Allowed);
            Assert.True(gate.Review(Writes(10)).Allowed);
            Assert.Equal(2, confirmation.Asked.Count);
        }

        [Fact]
        public void NewTurn_StartsFromZero()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            gate.Review(Writes(45));
            gate.BeginTurn();
            Assert.Equal(0, gate.UnconfirmedInTurn);
            Assert.True(gate.Review(Writes(45)).Allowed);
            Assert.Empty(confirmation.Asked);
        }

        [Fact]
        public void Delete_IsAlwaysAskedOnItsOwn_AndDoesNotResetOrAddToTheTotal()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            gate.Review(Writes(40));
            Assert.True(gate.Review(new WriteIntent(ToolNames.DeleteElements, 30, true, "Claude muốn xoá 30 phần tử.")).Allowed);
            Assert.Equal(0, confirmation.Asked.Single().EarlierInTurn); // hộp xoá nói về xoá, không trộn phần cộng dồn
            Assert.Equal(40, gate.UnconfirmedInTurn);
            Assert.True(gate.Review(Writes(11)).Allowed);
            Assert.Equal(2, confirmation.Asked.Count);
        }

        [Fact]
        public void BigCommand_AfterSmallOnes_SaysItIsCumulative_AndNegativeCountsAsk()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            gate.Review(Writes(10));
            gate.Review(Writes(60));
            WriteIntent big = confirmation.Asked.Single();
            Assert.Equal(10, big.EarlierInTurn);
            Assert.Contains("cộng dồn cả lượt chat này là 70 phần tử", SafetyTexts.Confirmation(big).Instruction);
            Assert.Equal(0, gate.UnconfirmedInTurn);

            Assert.True(gate.Review(Writes(-1)).Allowed);
            Assert.Equal(2, confirmation.Asked.Count);
        }

        [Fact]
        public void ConfirmationThatThrows_CountsAsNo()
        {
            var gate = new SafetyPolicyGate(new ThrowingConfirmation());
            gate.Review(Writes(50));
            Assert.False(gate.Review(Writes(1)).Allowed);
            Assert.Equal(50, gate.UnconfirmedInTurn);
        }

        [Fact]
        public void DialogText_SaysTheWholeTurnIsCounted_InVietnamese_WithTheLimitAndUndo()
        {
            WriteIntent asked = null!;
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            gate.Review(Writes(45));
            gate.Review(Writes(8, ToolNames.PlaceColumns));
            asked = confirmation.Asked.Single();
            ConfirmationText text = SafetyTexts.Confirmation(asked);
            Assert.Equal("AIchatREVIT muốn thay đổi thêm 8 phần tử (lệnh \"Đặt cột\"); cộng dồn cả lượt chat này là 53 phần tử.", text.Instruction);
            Assert.Contains("Trong lượt chat này (từ tin nhắn bạn gửi tới khi AIchatREVIT trả lời xong) AIchatREVIT đã thay đổi 45 phần tử", text.Content);
            Assert.Contains("hỏi lại khi tổng vượt " + SafetyLimits.ConfirmAboveTurnElementCount + " phần tử", text.Content);
            Assert.Contains("Ctrl+Z", text.Content);
            Assert.EndsWith("?", text.Content);
        }

        [Fact]
        public void ThroughTheTools_TwoCallsInOneTurnAreAsked_ButNotAcrossTurns()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(ToolNames.PlaceColumns, Columns(30, 0));
                h.NewTurn();
                h.Ok(ToolNames.PlaceColumns, Columns(30, 5000));
                Assert.Empty(h.Confirmation.Asked);

                // Cùng lượt: dời 25 cột sau khi chép ra 30 cột mới → 55 > 50, lệnh dời bị hỏi.
                List<long> ids = h.Revit.Elements.Where(e => e.Category == "Structural Columns").Select(e => e.Id).Take(30).ToList();
                h.NewTurn();
                h.Ok(ToolNames.CopyElements, "{\"element_ids\":[" + string.Join(",", ids) + "],\"dy_mm\":20000}");
                h.Confirmation.Answer = false;
                string before = h.Revit.Fingerprint();
                string error = h.Fail(ToolNames.MoveElements, "{\"element_ids\":[" + string.Join(",", ids.Take(25)) + "],\"dx_mm\":100}");
                Assert.Contains("already changed in this chat turn", error);
                WriteIntent asked = Assert.Single(h.Confirmation.Asked);
                Assert.Equal(30, asked.EarlierInTurn);
                Assert.Equal(25, asked.ElementCount);
                Assert.Equal(before, h.Revit.Fingerprint());
                Assert.Equal(CommandOutcome.DeclinedByUser, h.Log.Last.Outcome);
            }
        }

        [Fact]
        public void ReadCommands_DoNotCount()
        {
            using (var h = new ToolHarness())
            {
                h.Ok(ToolNames.PlaceColumns, Columns(50, 0));
                for (int i = 0; i < 5; i++)
                {
                    h.Ok(ToolNames.ListElements, "{\"category\":\"column\"}");
                }

                Assert.Empty(h.Confirmation.Asked);
                h.Ok(ToolNames.PlaceColumns, Columns(1, 9000)); // 50 + 1: hỏi; năm lệnh đọc không cộng gì
                Assert.Equal(50, Assert.Single(h.Confirmation.Asked).EarlierInTurn);
            }
        }

        [Fact]
        public async Task ChatGuard_StartsATurn_OnlyWhenTheTurnMayRun_AndBeforeClaudeIsCalled()
        {
            var events = new List<string>();
            var inner = new LoggingBackend(events);
            bool accepted = false;
            var guard = new GuardedChatBackend(inner, () => accepted, null, () => events.Add("turn"));

            await Assert.ThrowsAsync<ChatBackendException>(() => guard.RunTurnAsync(new ChatTurnRequest("a"), new NullSink(), CancellationToken.None));
            Assert.Empty(events);

            accepted = true;
            await guard.RunTurnAsync(new ChatTurnRequest("b"), new NullSink(), CancellationToken.None);
            await guard.RunTurnAsync(new ChatTurnRequest("c"), new NullSink(), CancellationToken.None);
            Assert.Equal(new[] { "turn", "run", "turn", "run" }, events);
        }

        private static string Columns(int count, double y) =>
            "{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + string.Join(",", Enumerable.Range(0, count).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":" + y + "}")) + "]}";

        private sealed class ThrowingConfirmation : IUserConfirmation
        {
            public bool Confirm(WriteIntent intent) => throw new InvalidOperationException("hộp thoại hỏng");
        }

        private sealed class LoggingBackend : IChatBackend
        {
            private readonly List<string> _events;

            public LoggingBackend(List<string> events)
            {
                _events = events;
            }

            public string ModeDescription => "test";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                _events.Add("run");
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        private sealed class NullSink : IChatTurnSink
        {
            public void AppendText(string delta)
            {
            }

            public void ReportStatus(string status)
            {
            }

            public void ReportNotice(string text)
            {
            }

            public void ReportCompleted(string summary)
            {
            }
        }
    }
}
