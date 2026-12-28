using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.NghiemThu;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1At
{
    /// <summary>
    /// Đợt LV1: cổng an toàn hỏi bằng THẺ trong khung chat, thử qua đường thật của bước nghiệm thu: khung chat, Claude giả, MCP HTTP trên
    /// 127.0.0.1 có Bearer, hàng đợi luồng chính, cổng thật, nhật ký lệnh, Revit giả. Test đóng vai khách (bấm nút trên thẻ từ một luồng khác).
    /// </summary>
    public sealed class ChatCardE2ETests
    {
        private const string Probe = "lv1_probe_house";

        private static string Delete(long id) => NghiemThuRig.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + id + "]}");

        /// <summary>Khách: chờ thẻ hiện, ghi lại nội dung thẻ, làm <paramref name="act"/>; lặp cho <paramref name="cards"/> thẻ.</summary>
        private static Task<List<Snapshot>> Customer(ApprovalCardViewModel card, int cards, Action<ApprovalCardViewModel, int> act) => Task.Run(() =>
        {
            var seen = new List<Snapshot>();
            for (int i = 0; i < cards; i++)
            {
                Assert.True(SpinWait.SpinUntil(() => card.IsOpen, TimeSpan.FromSeconds(30)), "thẻ không hiện");
                seen.Add(new Snapshot(card.Instruction, card.Content, card.Lines.ToArray(), card.Choices.Select(c => c.Text).ToArray()));
                act(card, i);
                Assert.True(SpinWait.SpinUntil(() => !card.IsOpen || card.Instruction != seen[i].Instruction, TimeSpan.FromSeconds(30)));
            }

            return seen;
        });

        private sealed class Snapshot
        {
            public Snapshot(string instruction, string content, string[] lines, string[] choices)
            {
                Instruction = instruction;
                Content = content;
                Lines = lines;
                Choices = choices;
            }

            public string Instruction { get; }

            public string Content { get; }

            public string[] Lines { get; }

            public string[] Choices { get; }
        }

        private static ToolSpec HouseTool(int declaredWalls, int createdWalls) =>
            new ToolSpec(Probe, "test", new ObjectSchema(), true, false, args => context =>
            {
                WriteOutcome<int> outcome = context.Write(
                    WriteIntent.ForCreationPlan(Probe, CreationPlan.Of(("tường", declaredWalls), ("sàn", 2)), 0, false, "Dựng nhà thử."),
                    w =>
                    {
                        var revit = (FakeRevit)w;
                        for (int i = 0; i < createdWalls; i++)
                        {
                            revit.AddWall(new XY(2000000 + (i * 1000), 0), new XY(2000500 + (i * 1000), 0));
                        }

                        return createdWalls;
                    });
                return JsonValue.NewObject().Add("created", JsonValue.From(outcome.Value));
            });

        [Fact]
        public async Task Delete_ShowsACardInTheChat_AgreeingDeletes_AndTypedMessagesWaitForTheCard()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                long wallId = rig.OnMain(r => r.AddWall(new XY(0, 0), new XY(6000, 0)).Id);
                Task<List<Snapshot>> customer = Customer(rig.Card!, 1, (card, i) =>
                {
                    // Khách gõ tin lúc thẻ còn mở: khung chat nhắc, không gửi gì cho Claude, nội dung ô nhập giữ nguyên.
                    int messagesBefore = rig.Chat.Messages.Count;
                    rig.Chat.InputText = "Vẽ thêm cho tớ một bức tường";
                    rig.Chat.Send();
                    Assert.True(card.ShowReminder);
                    Assert.Equal(messagesBefore, rig.Chat.Messages.Count);
                    Assert.Equal("Vẽ thêm cho tớ một bức tường", rig.Chat.InputText);
                    rig.Chat.InputText = string.Empty;
                    card.Choose(0);
                });

                Turn turn = await rig.SayAsync("Xoá bức tường đó", Delete(wallId), "@say Đã xoá.");
                List<Snapshot> seen = await customer;
                Assert.False(turn.Tool(ToolNames.DeleteElements).IsError, turn.Tool(ToolNames.DeleteElements).Text);
                Assert.Empty(rig.OnMain(r => r.Elements.Where(e => e.Id == wallId).ToList()));
                Snapshot card0 = Assert.Single(seen);
                Assert.Equal(new[] { "Đồng ý", "Không" }, card0.Choices);
                Assert.Contains("xoá", card0.Instruction);
                Assert.False(rig.Card!.IsOpen);
                Assert.Empty(rig.Confirmation.Asked); // không còn hộp giả nào: thẻ là đường duy nhất
                Assert.Contains(turn.Messages, m => m.IsUser && m.Text == "Xoá bức tường đó");
                Assert.DoesNotContain(turn.Messages, m => m.IsUser && m.Text.Contains("Vẽ thêm"));
            }
        }

        [Fact]
        public async Task Declining_RefusesTheDelete_ModelUnchanged_LogSaysTheUserDeclined()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                long wallId = rig.OnMain(r => r.AddWall(new XY(0, 0), new XY(6000, 0)).Id);
                string before = rig.OnMain(r => r.Fingerprint());
                Task<List<Snapshot>> customer = Customer(rig.Card!, 1, (card, i) => card.Choose(1));
                Turn turn = await rig.SayAsync("Xoá bức tường đó", Delete(wallId), "@say Bạn đã từ chối.");
                await customer;
                Assert.True(turn.Tool(ToolNames.DeleteElements).IsError);
                Assert.Contains("declined", turn.Tool(ToolNames.DeleteElements).Text);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                Assert.Equal(CommandOutcome.DeclinedByUser, rig.Recorded.Entries.Last(e => e.Tool == ToolNames.DeleteElements).Outcome);
            }
        }

        [Fact]
        public async Task ChatPaneClosedAndCannotOpen_RefusesSafely_NoCardEverShown()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                long wallId = rig.OnMain(r => r.AddWall(new XY(0, 0), new XY(6000, 0)).Id);
                rig.PaneShown = false;
                int opened = 0;
                rig.Card!.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(ApprovalCardViewModel.IsOpen) && rig.Card.IsOpen)
                    {
                        Interlocked.Increment(ref opened);
                    }
                };

                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync("Xoá bức tường đó", Delete(wallId), "@say Không xoá được.");
                Assert.True(turn.Tool(ToolNames.DeleteElements).IsError);
                Assert.Equal(0, opened);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task NobodyAnswers_TheCardExpires_AsNo_AndDisappears()
        {
            using (var rig = new NghiemThuRig(chatCards: true, approvalTimeout: TimeSpan.FromMilliseconds(600)))
            {
                long wallId = rig.OnMain(r => r.AddWall(new XY(0, 0), new XY(6000, 0)).Id);
                string before = rig.OnMain(r => r.Fingerprint());
                Turn turn = await rig.SayAsync("Xoá bức tường đó", Delete(wallId), "@say Hết giờ.");
                Assert.True(turn.Tool(ToolNames.DeleteElements).IsError);
                Assert.False(rig.Card!.IsOpen);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
            }
        }

        [Fact]
        public async Task PressingStopWhileTheCardIsOpen_IsNo()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                long wallId = rig.OnMain(r => r.AddWall(new XY(0, 0), new XY(6000, 0)).Id);
                string before = rig.OnMain(r => r.Fingerprint());
                Task turn = rig.BeginSay("Xoá bức tường đó", Delete(wallId), "@say Xong.");
                Assert.True(SpinWait.SpinUntil(() => rig.Card!.IsOpen, TimeSpan.FromSeconds(30)));
                rig.Chat.Stop();
                Assert.False(rig.Card!.IsOpen);
                Assert.True(SpinWait.SpinUntil(() => rig.Recorded.Entries.Any(e => e.Tool == ToolNames.DeleteElements), TimeSpan.FromSeconds(30)));
                Assert.Equal(CommandOutcome.DeclinedByUser, rig.Recorded.Entries.Last(e => e.Tool == ToolNames.DeleteElements).Outcome);
                Assert.Equal(before, rig.OnMain(r => r.Fingerprint()));
                await Task.WhenAny(turn, Task.Delay(TimeSpan.FromSeconds(10)));
            }
        }

        [Fact]
        public async Task TwoDeletesInOneTurn_TwoCards_OneAtATime()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                long a = rig.OnMain(r => r.AddWall(new XY(0, 0), new XY(6000, 0)).Id);
                long b = rig.OnMain(r => r.AddWall(new XY(0, 3000), new XY(6000, 3000)).Id);
                Task<List<Snapshot>> customer = Customer(rig.Card!, 2, (card, i) => card.Choose(i == 0 ? 0 : 1));
                Turn turn = await rig.SayAsync("Xoá hai tường", new[] { Delete(a), Delete(b), "@say Xong." }, true);
                List<Snapshot> seen = await customer;
                Assert.Equal(2, seen.Count);
                Assert.Empty(rig.OnMain(r => r.Elements.Where(e => e.Id == a).ToList()));
                Assert.Single(rig.OnMain(r => r.Elements.Where(e => e.Id == b).ToList()));
            }
        }

        [Fact]
        public async Task BigPlanCommand_OneCardWithTheList_AgreeOnce_ThenItRunsWithoutAskingAgain()
        {
            using (var rig = new NghiemThuRig(chatCards: true, extraTools: new[] { HouseTool(declaredWalls: 60, createdWalls: 60) }))
            {
                int walls = rig.OnMain(r => r.Elements.Count);
                Task<List<Snapshot>> customer = Customer(rig.Card!, 1, (card, i) => card.Choose(0));
                Turn turn = await rig.SayAsync("Dựng nhà thử", NghiemThuRig.Call(Probe, "{}"), "@say Xong.");
                Snapshot card0 = Assert.Single(await customer);
                Assert.Equal(new[] { "60 tường", "2 sàn" }, card0.Lines);
                Assert.Contains("62 phần tử mới", card0.Instruction);
                Assert.False(turn.Tool(Probe).IsError, turn.Tool(Probe).Text);
                Assert.Equal(walls + 60, rig.OnMain(r => r.Elements.Count));
                Assert.Equal(62, rig.Gate.PlanElementsInTurn);
                Assert.Equal(ToolNames.TransactionName(Probe), Assert.Single(turn.Committed));
            }
        }

        [Fact]
        public async Task PlanCommandThatCreatesMoreThanItsPlan_IsRolledBack_AfterTheUserAgreed()
        {
            using (var rig = new NghiemThuRig(chatCards: true, extraTools: new[] { HouseTool(declaredWalls: 60, createdWalls: 90) }))
            {
                int walls = rig.OnMain(r => r.Elements.Count);
                Task<List<Snapshot>> customer = Customer(rig.Card!, 1, (card, i) => card.Choose(0));
                Turn turn = await rig.SayAsync("Dựng nhà thử", NghiemThuRig.Call(Probe, "{}"), "@say Lỗi.");
                await customer;
                Assert.True(turn.Tool(Probe).IsError);
                Assert.Contains("rolled back", turn.Tool(Probe).Text);
                Assert.Equal(walls, rig.OnMain(r => r.Elements.Count));
            }
        }

        [Fact]
        public async Task PlanAboveTheCeiling_NeverShowsACard()
        {
            using (var rig = new NghiemThuRig(chatCards: true, extraTools: new[] { HouseTool(declaredWalls: SafetyLimits.MaxPlanElements, createdWalls: 1) }))
            {
                int opened = 0;
                rig.Card!.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(ApprovalCardViewModel.IsOpen) && rig.Card.IsOpen)
                    {
                        Interlocked.Increment(ref opened);
                    }
                };

                Turn turn = await rig.SayAsync("Dựng nhà thử", NghiemThuRig.Call(Probe, "{}"), "@say Lỗi.");
                Assert.True(turn.Tool(Probe).IsError);
                Assert.Contains("Split the work", turn.Tool(Probe).Text);
                Assert.Equal(0, opened);
            }
        }

        [Fact]
        public void NoMcpCommandOrSchemaCanAnswerACard()
        {
            using (var rig = new NghiemThuRig(chatCards: true))
            {
                IReadOnlyList<McpToolDefinition> tools = rig.Service.ListTools();
                Assert.DoesNotContain(tools, t => System.Text.RegularExpressions.Regex.IsMatch(t.Name, "approve|answer|card|consent|accept", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
                Assert.DoesNotContain(tools.SelectMany(t => t.InputSchema["properties"].Properties.Select(p => p.Key)),
                    n => System.Text.RegularExpressions.Regex.IsMatch(n, "approve|answer|card|consent|accept|yes|^plan$|creation_plan|approved_plan", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            }
        }
    }
}
