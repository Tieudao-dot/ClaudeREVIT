using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test quản lý thiết bị (rà độc lập ngưỡng cộng dồn của bước test tổng thể): hai lệnh ghi xét cùng lúc không được cùng
    /// thấy tổng cũ rồi cùng lọt dưới ngưỡng. Trong Revit các lệnh ghi chạy lần lượt trên luồng chính, nên đây là lưới an toàn
    /// cho cổng (ai dùng cổng ở chỗ khác vẫn đúng).
    /// </summary>
    public sealed class TurnTotalRaceTests
    {
        [Fact]
        public async Task TwoWritesAtTheSameTime_CannotBothSlipUnderTheTurnLimit()
        {
            int limit = SafetyLimits.ConfirmAboveTurnElementCount;
            int part = (limit / 2) + 1; // một lệnh lọt, hai lệnh thì vượt
            for (int round = 0; round < 3000; round++)
            {
                var gate = new SafetyPolicyGate(new FakeConfirmation { Answer = false });
                using (var start = new Barrier(2))
                {
                    SafetyDecision? first = null;
                    SafetyDecision? second = null;
                    Task a = Task.Run(() =>
                    {
                        start.SignalAndWait();
                        first = gate.Review(new WriteIntent(ToolNames.CreateWalls, part, false, "a"));
                    });
                    Task b = Task.Run(() =>
                    {
                        start.SignalAndWait();
                        second = gate.Review(new WriteIntent(ToolNames.CreateWalls, part, false, "b"));
                    });
                    await Task.WhenAll(a, b);

                    Assert.False(first!.Allowed && second!.Allowed, "Vòng " + round + ": hai lệnh cùng lọt, tổng " + gate.UnconfirmedInTurn + " > " + limit);
                    Assert.True(gate.UnconfirmedInTurn <= limit);
                }
            }
        }
    }
}
