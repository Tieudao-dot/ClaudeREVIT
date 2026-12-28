using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools;
using AIchatREVIT.Tests.Tools.Lv1Rs;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Đợt LV1, luồng "Gộp bước": nghiệm thu <c>run_steps</c> qua đường thật của bước nghiệm thu: khung chat, Claude giả chạy thành tiến trình thật,
    /// MCP HTTP trên 127.0.0.1 có Bearer, hàng đợi luồng chính, cổng an toàn thật (thẻ trong khung chat), nhật ký lệnh, Revit giả có TransactionGroup giả.
    /// </summary>
    public sealed class Lv1RsTests
    {
        private static string Run(string json) => NghiemThuRig.Call(RunStepsTools.RunSteps, json);

        private static string DeleteStep(long id) => "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + id + "]}}";

        private static Task<List<(string Instruction, string[] Lines, string[] Choices)>> Customer(ApprovalCardViewModel card, int cards, Action<ApprovalCardViewModel, int> act) => Task.Run(() =>
        {
            var seen = new List<(string, string[], string[])>();
            for (int i = 0; i < cards; i++)
            {
                Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(30)), "thẻ không hiện");
                string instruction = card.Instruction;
                seen.Add((instruction, card.Lines.ToArray(), card.Choices.Select(c => c.Text).ToArray()));
                act(card, i);
                Assert.True(SpinWait.SpinUntil(() => !card.IsOpen || card.Instruction != instruction, TimeSpan.FromSeconds(30)));
            }

            return seen;
        });

        [Fact]
        public async Task OneStoreyHouse_InOneCall_IsOneCtrlZ_AndTheLogSaysSo()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync("Dựng nhà một tầng 6 x 5 m có cửa đi, cửa sổ, sàn và hai cột", Run(RunStepsTests.House()), "@say Đã dựng xong.");

                ToolMemory result = turn.Tool(RunStepsTools.RunSteps);
                Assert.False(result.IsError, result.Text);
                Assert.Equal(6, result.Json["steps_run"].AsInt64);
                Assert.Equal(new[] { RunStepsTests.GroupName }, turn.Committed); // cả lượt đúng MỘT bước hoàn tác
                Assert.Equal(1, rig.OnMain(r => r.UndoSteps));
                Assert.Equal(1, rig.OnMain(r => r.AssimilatedGroups));
                Assert.Empty(turn.Asked); // 9 phần tử mới: dưới ngưỡng, không hỏi
                CommandLogEntry entry = Assert.Single(turn.Log.Where(e => e.Tool == RunStepsTools.RunSteps));
                Assert.Equal(CommandOutcome.Success, entry.Outcome);
                Assert.Equal(9, entry.ElementCount);

                Assert.Equal(RunStepsTests.GroupName, rig.Undo());
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task Step4Fails_TheWholeCallIsRolledBack_ClaudeLearnsWhichStep_AndCanFixItAndCallAgain()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                string broken = RunStepsTests.Steps(
                    RunStepsTests.Walls("shell", RunStepsTests.Rect), RunStepsTests.Door("$shell.ids[0]"), RunStepsTests.Window("$shell.ids[1]"),
                    "{\"tool\":\"set_parameter\",\"args\":{\"changes\":[{\"element_id\":\"$shell.ids[0]\",\"parameter\":\"Khong Co\",\"value\":\"x\"}]}}",
                    RunStepsTests.FloorStep);
                Turn first = await rig.SayAsync("Dựng nhà", Run(broken), "@say Có lỗi ở một bước.");
                ToolMemory failed = first.Tool(RunStepsTools.RunSteps);
                Assert.True(failed.IsError);
                Assert.Contains("Step 4 (set_parameter)", failed.Text);
                Assert.Empty(first.Committed);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(0, rig.OnMain(r => r.UndoSteps));
                Assert.Equal(CommandOutcome.Error, first.Log.Single(e => e.Tool == RunStepsTools.RunSteps).Outcome);

                Turn second = await rig.SayAsync("Sửa lại và dựng", Run(RunStepsTests.House()), "@say Xong.");
                Assert.False(second.Tool(RunStepsTools.RunSteps).IsError, second.Tool(RunStepsTools.RunSteps).Text);
                Assert.Equal(1, rig.OnMain(r => r.UndoSteps));
            }
        }

        [Fact]
        public async Task ADeleteStep_ShowsTheDeleteCard_DecliningRollsBackTheWholeHouse_AgreeingKeepsOneCtrlZ()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                long old = rig.OnMain(r => r.AddWall(new XY(0, 20000), new XY(5000, 20000)).Id);
                string json = RunStepsTests.Steps(RunStepsTests.Walls("shell", RunStepsTests.Rect), RunStepsTests.FloorStep, DeleteStep(old));
                string before = rig.OnMain(r => r.Fingerprint());

                Task<List<(string Instruction, string[] Lines, string[] Choices)>> customer = Customer(rig.Card!, 1, (card, i) => card.Choose(1));
                Turn declined = await rig.SayAsync("Dựng nhà và xoá tường cũ", Run(json), "@say Bạn đã từ chối.");
                List<(string Instruction, string[] Lines, string[] Choices)> seen = await customer;
                Assert.Contains("xoá", seen[0].Instruction);
                Assert.Equal(new[] { "Đồng ý", "Không" }, seen[0].Choices);
                ToolMemory failed = declined.Tool(RunStepsTools.RunSteps);
                Assert.True(failed.IsError);
                Assert.Contains("Step 3 (delete_elements)", failed.Text);
                Assert.Contains("declined", failed.Text);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint())); // kể cả nhà vừa dựng ở hai bước đầu
                Assert.Equal(0, rig.OnMain(r => r.UndoSteps));
                Assert.Equal(CommandOutcome.DeclinedByUser, declined.Log.Single(e => e.Tool == RunStepsTools.RunSteps).Outcome);

                customer = Customer(rig.Card!, 1, (card, i) => card.Choose(0));
                Turn agreed = await rig.SayAsync("Làm lại, đồng ý xoá", Run(json), "@say Xong.");
                await customer;
                Assert.False(agreed.Tool(RunStepsTools.RunSteps).IsError, agreed.Tool(RunStepsTools.RunSteps).Text);
                Assert.Empty(rig.OnMain(r => r.Elements.Where(e => e.Id == old).ToList()));
                Assert.Equal(1, rig.OnMain(r => r.UndoSteps));
            }
        }

        [Fact]
        public async Task ABigPlan_ShowsOneListCard_AgreeingOnceBuildsEverything_WithoutAnyOtherQuestion()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                Task<List<(string Instruction, string[] Lines, string[] Choices)>> customer = Customer(rig.Card!, 1, (card, i) => card.Choose(0));
                Turn turn = await rig.SayAsync("Dựng 72 tường", Run(RunStepsTests.BigPlan(12, 6)), "@say Xong.");
                List<(string Instruction, string[] Lines, string[] Choices)> seen = await customer;
                Assert.False(turn.Tool(RunStepsTools.RunSteps).IsError, turn.Tool(RunStepsTools.RunSteps).Text);
                (string instruction, string[] lines, string[] choices) = Assert.Single(seen);
                Assert.Contains("72", instruction);
                Assert.Equal(new[] { "72 tường" }, lines);
                Assert.Equal(new[] { "Đồng ý", "Không" }, choices);
                Assert.Equal(72, rig.OnMain(r => r.Elements.Count(e => e.Category == "Walls")));
                Assert.Equal(1, rig.OnMain(r => r.UndoSteps));
            }
        }

        [Fact]
        public async Task DecliningTheBigPlanCard_BuildsNothing()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Task<List<(string Instruction, string[] Lines, string[] Choices)>> customer = Customer(rig.Card!, 1, (card, i) => card.Choose(1));
                Turn turn = await rig.SayAsync("Dựng 72 tường", Run(RunStepsTests.BigPlan(12, 6)), "@say Bạn đã từ chối.");
                await customer;
                Assert.True(turn.Tool(RunStepsTools.RunSteps).IsError);
                Assert.Contains("declined the plan", turn.Tool(RunStepsTools.RunSteps).Text);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(turn.Committed);
            }
        }

        [Fact]
        public async Task StopInTheMiddle_RollsBackTheWholeGroup()
        {
            var hub = new ToolProgressHub();
            hub.Changed += info =>
            {
                if (info != null && info.CountsSteps && info.Done == 3 && info.Label != null && !info.Label.StartsWith("kiểm tra", StringComparison.Ordinal))
                {
                    hub.RequestCancel(); // như khách bấm Dừng khi thấy "bước 4/6"
                }
            };
            using (var rig = new NghiemThuRig(progress: hub))
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync("Dựng nhà", Run(RunStepsTests.House()), "@say Đã dừng.");
                ToolMemory result = turn.Tool(RunStepsTools.RunSteps);
                Assert.True(result.IsError);
                Assert.Contains("after 3 of 6 steps", result.Text);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(0, rig.OnMain(r => r.UndoSteps));
                Assert.Equal(CommandOutcome.CancelledByUser, turn.Log.Single(e => e.Tool == RunStepsTools.RunSteps).Outcome);
            }
        }

        [Fact]
        public async Task Preview_ShowsOneLinePerStep_RunsNothing_AndTheRealRunThenBuildsTheHouse()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                rig.Chat.IsPreviewMode = true;
                Turn preview = await rig.SayAsync("Dựng nhà", Run(RunStepsTests.House()), "@say Sẽ dựng nhà theo các bước trên.");
                ToolMemory refused = preview.Tool(RunStepsTools.RunSteps);
                Assert.True(refused.IsError);
                Assert.Contains(PreviewTexts.RefusalPrefix, refused.Text);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(0, rig.OnMain(r => r.TemporaryGroups)); // xem trước không chạy thử
                Assert.Empty(preview.Committed);
                Assert.Empty(preview.Asked);
                Assert.True(rig.Chat.HasPreviewCard);
                Assert.Equal(6, rig.Chat.PreviewLines.Count);
                Assert.StartsWith("1. Bước 1/6: tường shell", rig.Chat.PreviewLines[0]);
                Assert.Contains("(sửa phần tử có sẵn)", rig.Chat.PreviewLines[5]);

                Turn real = await rig.PressAsync(() => rig.Chat.RunPreviewCommand.Execute(null), Run(RunStepsTests.House()), "@say Xong.");
                Assert.False(real.Tool(RunStepsTools.RunSteps).IsError, real.Tool(RunStepsTools.RunSteps).Text);
                Assert.Equal(1, rig.OnMain(r => r.UndoSteps));
            }
        }

        [Fact]
        public async Task ClaudeCannotNestOrReachOutsideTheList_ThroughTheRealMcpServer()
        {
            using (var rig = new NghiemThuRig())
            {
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync("Thử lách", Run(RunStepsTests.Steps("{\"tool\":\"run_steps\",\"args\":{}}", RunStepsTests.FloorStep)),
                    Run(RunStepsTests.Steps("{\"tool\":\"export_ifc\",\"args\":{}}", RunStepsTests.FloorStep)), "@say Không được.");
                Assert.All(turn.Tools.Where(t => t.Tool == RunStepsTools.RunSteps), t => Assert.True(t.IsError, t.Text));
                Assert.Equal(2, turn.Tools.Count(t => t.Tool == RunStepsTools.RunSteps));
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Empty(turn.Committed);
            }
        }
    }
}
