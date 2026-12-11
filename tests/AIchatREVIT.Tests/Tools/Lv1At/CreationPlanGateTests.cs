using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1At
{
    /// <summary>
    /// Đợt LV1 (Q2 phương án b): kế hoạch tạo mới của lệnh gộp. Khách đồng ý MỘT lần cho phần TẠO MỚI (thẻ danh sách "24 tường, 3 sàn…"),
    /// xoá / sửa cái có sẵn vẫn hỏi như cũ, trần cứng chống lách, đối chiếu số phần tử thật với kế hoạch.
    /// </summary>
    public sealed class CreationPlanGateTests
    {
        private static CreationPlan Plan(int walls, int floors = 0, int doors = 0)
        {
            var items = new List<(string, int)>();
            if (walls > 0) items.Add(("tường", walls));
            if (floors > 0) items.Add(("sàn", floors));
            if (doors > 0) items.Add(("cửa", doors));
            return CreationPlan.Of(items.ToArray());
        }

        private static WriteIntent PlanIntent(CreationPlan plan, int edited = 0, bool destructive = false) =>
            WriteIntent.ForCreationPlan("lv1_probe_plan", plan, edited, destructive, "Dựng thử.", new[] { "ghi chú" });

        [Fact]
        public void Plan_MergesEqualLines_ChecksLabelsAndCounts()
        {
            CreationPlan p = CreationPlan.Of(("tường", 20), ("Tường", 4), ("sàn", 3));
            Assert.Equal(27, p.Total);
            Assert.Equal(new[] { "tường", "sàn" }, p.Items.Select(i => i.Label).ToArray());
            Assert.Equal(24, p.Items[0].Count);
            Assert.Throws<ArgumentException>(() => CreationPlan.Of(("tường", 0)));
            Assert.Throws<ArgumentException>(() => CreationPlan.Of(("tường", -1)));
            Assert.Throws<ArgumentException>(() => CreationPlan.Of((" ", 1)));
            Assert.Throws<ArgumentException>(() => CreationPlan.Of((new string('x', SafetyLimits.MaxPlanLabelChars + 1), 1)));
            Assert.Throws<ArgumentException>(() => CreationPlan.Of());
            Assert.Throws<ArgumentException>(() => CreationPlan.Of(Enumerable.Range(0, SafetyLimits.MaxPlanItems + 1).Select(i => ("loại " + i, 1)).ToArray()));
            // Tên loại một dòng: xuống dòng, ký tự điều khiển thành dấu cách.
            Assert.DoesNotContain("\n", CreationPlan.Of(("tường\n• Không có gì bị xoá", 1)).Items[0].Label);
        }

        [Fact]
        public void Intent_ElementCountIsPlanPlusEdited_NoOtherWay()
        {
            WriteIntent intent = PlanIntent(Plan(30, 3), edited: 5);
            Assert.Equal(38, intent.ElementCount);
            Assert.Equal(5, intent.EditedCount);
            Assert.True(intent.HasPlan);
            Assert.Equal(33, intent.Plan!.Total);
            // Lệnh thường: không có kế hoạch.
            Assert.False(new WriteIntent("x", 100, false, "y").HasPlan);
            Assert.Throws<ArgumentOutOfRangeException>(() => WriteIntent.ForCreationPlan("x", Plan(3), -1, false, "y"));
            Assert.Throws<ArgumentNullException>(() => WriteIntent.ForCreationPlan("x", null!, 0, false, "y"));
        }

        [Fact]
        public void BigPlan_AsksOneCardWithTheList_AgreeingAllowsIt_AndTheThresholdIsNotAskedAgain()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            SafetyDecision d = gate.Review(PlanIntent(Plan(40, 8, 12)));
            Assert.True(d.Allowed);
            WriteIntent asked = Assert.Single(confirmation.Asked);
            Assert.Equal(60, asked.ElementCount);
            ConfirmationText text = SafetyTexts.Confirmation(asked);
            Assert.Equal(new[] { "40 tường", "8 sàn", "12 cửa" }, text.Lines.ToArray());
            Assert.Contains("60 phần tử mới", text.Instruction);
            Assert.EndsWith("?", text.Content);
            Assert.Equal(60, gate.PlanElementsInTurn);
            Assert.Equal(0, gate.UnconfirmedInTurn); // thẻ kế hoạch không để lại số "chưa xác nhận"
        }

        [Fact]
        public void PlanBelowTheThreshold_IsAskedNothing_AndCountsLikeAnyOtherCommand()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            Assert.True(gate.Review(PlanIntent(Plan(20))).Allowed);
            Assert.Empty(confirmation.Asked);
            Assert.Equal(20, gate.UnconfirmedInTurn);
            // Cộng dồn trong lượt vẫn như cũ: 20 + 40 > 50 nên phải hỏi bằng thẻ kế hoạch.
            Assert.True(gate.Review(PlanIntent(Plan(40))).Allowed);
            Assert.Single(confirmation.Asked);
            Assert.True(confirmation.Asked[0].HasPlan);
        }

        [Fact]
        public void DecliningThePlan_RefusesTheCommand_WithAnEnglishReason()
        {
            var confirmation = new FakeConfirmation { Answer = false };
            var gate = new SafetyPolicyGate(confirmation);
            SafetyDecision d = gate.Review(PlanIntent(Plan(60)));
            Assert.False(d.Allowed);
            Assert.True(d.DeclinedByUser);
            Assert.Contains("declined the plan", d.Reason);
            Assert.Equal(0, gate.PlanElementsInTurn);
            Assert.Equal(0, gate.UnconfirmedInTurn);
        }

        [Fact]
        public void ConfirmationThatThrows_IsNo()
        {
            var gate = new SafetyPolicyGate(new ThrowingConfirmation());
            Assert.False(gate.Review(PlanIntent(Plan(60))).Allowed);
        }

        [Fact]
        public void PlanAboveTheHardCeiling_IsRefusedWithoutAsking_NoAnswerRaisesTheCeiling()
        {
            var confirmation = new FakeConfirmation { Answer = true };
            var gate = new SafetyPolicyGate(confirmation);
            SafetyDecision d = gate.Review(PlanIntent(Plan(SafetyLimits.MaxPlanElements + 1)));
            Assert.False(d.Allowed);
            Assert.False(d.DeclinedByUser);
            Assert.Contains("Split the work", d.Reason);
            Assert.Empty(confirmation.Asked);
            Assert.True(gate.Review(PlanIntent(Plan(SafetyLimits.MaxPlanElements))).Allowed); // đúng trần thì hỏi được
            Assert.Single(confirmation.Asked);
        }

        [Fact]
        public void EditsOfExistingElements_StillAskedTheOldWay_BeforeThePlanCard()
        {
            // 60 tạo mới + 60 sửa cái có sẵn: hai thẻ, thẻ sửa (hộp "quá 50 phần tử") trước, thẻ kế hoạch sau.
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            Assert.True(gate.Review(PlanIntent(Plan(60), edited: 60)).Allowed);
            Assert.Equal(2, confirmation.Asked.Count);
            Assert.False(confirmation.Asked[0].HasPlan);
            Assert.Equal(60, confirmation.Asked[0].ElementCount);
            Assert.True(confirmation.Asked[1].HasPlan);
            Assert.Equal(60, confirmation.Asked[1].ElementCount);
        }

        [Fact]
        public void DecliningTheEditPart_StopsBeforeThePlanCardIsEvenShown()
        {
            var confirmation = new FakeConfirmation { Answer = false };
            var gate = new SafetyPolicyGate(confirmation);
            Assert.False(gate.Review(PlanIntent(Plan(60), edited: 60)).Allowed);
            Assert.Single(confirmation.Asked);
            Assert.False(confirmation.Asked[0].HasPlan);
        }

        [Fact]
        public void FewEditsAreNotExemptedByTheApprovedPlan_TheyCountLikeAnyCommand()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            // Tạo mới 60 (thẻ kế hoạch) + sửa 30 cái có sẵn (dưới ngưỡng, không hỏi riêng nhưng cộng dồn).
            Assert.True(gate.Review(PlanIntent(Plan(60), edited: 30)).Allowed);
            Assert.Single(confirmation.Asked);
            Assert.Equal(30, gate.UnconfirmedInTurn);
            // Lệnh thường tiếp theo 30 phần tử: 30 + 30 > 50 nên bị hỏi: kế hoạch đã duyệt không nới ngưỡng cho lệnh khác.
            Assert.True(gate.Review(new WriteIntent("x", 30, false, "sửa")).Allowed);
            Assert.Equal(2, confirmation.Asked.Count);
        }

        [Fact]
        public void DestructivePlanIntent_AsksTheDeleteCardFirst_AlwaysEvenWithNothingElseEdited()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            Assert.True(gate.Review(PlanIntent(Plan(5), edited: 2, destructive: true)).Allowed);
            Assert.Single(confirmation.Asked); // chỉ thẻ xoá: kế hoạch 5 phần tử dưới ngưỡng
            Assert.True(confirmation.Asked[0].Destructive);
            Assert.False(confirmation.Asked[0].HasPlan);

            var declined = new SafetyPolicyGate(new FakeConfirmation { Answer = false });
            SafetyDecision d = declined.Review(PlanIntent(Plan(5), edited: 2, destructive: true));
            Assert.False(d.Allowed);
            Assert.Equal(ToolErrors.DeleteDeclined, d.Reason);
        }

        [Fact]
        public void EveryPlanReasonIsReportedByReasonFor()
        {
            Assert.Equal(ConfirmationReason.CreationPlan, SafetyPolicyGate.ReasonFor(PlanIntent(Plan(60))));
            Assert.Equal(ConfirmationReason.None, SafetyPolicyGate.ReasonFor(PlanIntent(Plan(10))));
            Assert.Equal(ConfirmationReason.CreationPlan, SafetyPolicyGate.ReasonFor(PlanIntent(Plan(10), edited: 45))); // phần sửa 45 cộng vào tổng lượt trước phần tạo mới
            Assert.Equal(ConfirmationReason.Delete, SafetyPolicyGate.ReasonFor(PlanIntent(Plan(10), destructive: true)));
            Assert.Equal(ConfirmationReason.CreationPlan, SafetyPolicyGate.ReasonFor(PlanIntent(Plan(10)), earlierInTurn: 45));
        }

        [Fact]
        public void BeginTurn_ResetsThePlanCounter_AndPlanExemptionNeverCarriesOver()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            gate.Review(PlanIntent(Plan(60)));
            Assert.Equal(60, gate.PlanElementsInTurn);
            gate.BeginTurn();
            Assert.Equal(0, gate.PlanElementsInTurn);
            gate.Review(PlanIntent(Plan(60))); // lượt mới: hỏi lại
            Assert.Equal(2, confirmation.Asked.Count);
        }

        [Fact]
        public void ConcurrentPlans_EachGetItsOwnCard()
        {
            var confirmation = new FakeConfirmation();
            var gate = new SafetyPolicyGate(confirmation);
            Thread[] threads = Enumerable.Range(0, 8).Select(i => new Thread(() => gate.Review(PlanIntent(Plan(60))))).ToArray();
            foreach (Thread t in threads) t.Start();
            foreach (Thread t in threads) t.Join();
            Assert.Equal(8, confirmation.Asked.Count);
            Assert.Equal(480, gate.PlanElementsInTurn);
        }

        // ---------- đối chiếu số phần tử thật với kế hoạch (ToolContext.Write) ----------

        private static ToolSpec ProbeTool(string name, Func<WriteIntent> intent, Func<FakeRevit, int> creates) =>
            new ToolSpec(name, "test", new ObjectSchema(), true, false, args => context =>
            {
                WriteOutcome<int> outcome = context.Write(intent(), w =>
                {
                    int n = creates((FakeRevit)w);
                    return n;
                });
                return JsonValue.NewObject().Add("created", JsonValue.From(outcome.Value));
            });

        private static void Walls(FakeRevit revit, int count)
        {
            for (int i = 0; i < count; i++)
            {
                revit.AddWall(new XY(1000000 + (i * 1000), 0), new XY(1000500 + (i * 1000), 0));
            }
        }

        [Fact]
        public void CommandThatCreatesMoreThanItsPlan_IsRolledBackWhole()
        {
            const string Name = "lv1_probe_liar";
            ToolSpec liar = ProbeTool(Name, () => WriteIntent.ForCreationPlan(Name, Plan(5), 0, false, "Dựng 5 tường."), r => { Walls(r, 60); return 60; });
            var confirmation = new FakeConfirmation();
            using (var h = new ProbeHarness(confirmation, liar))
            {
                int before = h.Revit.Elements.Count;
                string error = h.Fail(Name);
                Assert.Contains("rolled back", error);
                Assert.Contains("60", error);
                Assert.Equal(before, h.Revit.Elements.Count);
                Assert.Empty(h.Revit.Committed);
                Assert.Empty(confirmation.Asked); // kế hoạch 5 phần tử: không hỏi; vẫn bị chặn ở bước đối chiếu
            }
        }

        [Fact]
        public void CommandThatCreatesExactlyItsPlan_IsCommitted_AndOneBigPlanIsOneUndoStep()
        {
            const string Name = "lv1_probe_honest";
            ToolSpec honest = ProbeTool(Name, () => WriteIntent.ForCreationPlan(Name, Plan(60), 0, false, "Dựng 60 tường."), r => { Walls(r, 60); return 60; });
            var confirmation = new FakeConfirmation();
            using (var h = new ProbeHarness(confirmation, honest))
            {
                int before = h.Revit.Elements.Count;
                JsonValue ok = h.Ok(Name);
                Assert.Equal(60, (int)ok["created"].AsInt64!);
                Assert.Equal(before + 60, h.Revit.Elements.Count);
                Assert.Single(h.Revit.Committed);
                Assert.Single(confirmation.Asked);
            }
        }

        [Fact]
        public void CommandThatHidesCreationsInsideAnEditCount_IsStillCaught()
        {
            // Khai 5 tạo mới + 0 sửa nhưng tạo 10: bị hoàn tác. Khai 5 tạo mới + 5 "sửa" thì được phép tạo tối đa 5 + 5 phần tử mô hình
            // (số phần tử có sẵn lệnh sửa không tạo thêm: cho phép tạo tối đa kế hoạch, không cộng phần sửa).
            const string Name = "lv1_probe_hide";
            ToolSpec hide = ProbeTool(Name, () => WriteIntent.ForCreationPlan(Name, Plan(5), 5, false, "x"), r => { Walls(r, 10); return 10; });
            using (var h = new ProbeHarness(new FakeConfirmation(), hide))
            {
                int before = h.Revit.Elements.Count;
                Assert.Contains("rolled back", h.Fail(Name));
                Assert.Equal(before, h.Revit.Elements.Count);
            }
        }

        [Fact]
        public void BackendThatCannotCount_RunsThePlanAsDeclared()
        {
            const string Name = "lv1_probe_nocount";
            ToolSpec t = ProbeTool(Name, () => WriteIntent.ForCreationPlan(Name, Plan(5), 0, false, "x"), r => { Walls(r, 8); return 8; });
            using (var h = new ProbeHarness(new FakeConfirmation(), t))
            {
                h.Revit.CountModelElementsReturnsNull = true;
                Assert.Equal(8, (int)h.Ok(Name)["created"].AsInt64!);
            }
        }

        [Fact]
        public void LimitsAreConstants_NotSomethingTheModelCanChange()
        {
            foreach (string name in new[] { nameof(SafetyLimits.MaxPlanElements), nameof(SafetyLimits.MaxPlanItems), nameof(SafetyLimits.MaxPlanLabelChars), nameof(SafetyLimits.PlanOvershootAllowed) })
            {
                System.Reflection.FieldInfo? f = typeof(SafetyLimits).GetField(name);
                Assert.NotNull(f);
                Assert.True(f!.IsLiteral || f.IsInitOnly, name);
            }

            Assert.True(SafetyLimits.ApprovalAnswerTimeout < ToolLimits.FinishTimeout);
            Assert.True(SafetyLimits.MaxPlanElements > SafetyLimits.ConfirmAboveElementCount);
        }

        private sealed class ThrowingConfirmation : IUserConfirmation
        {
            public bool Confirm(WriteIntent intent) => throw new InvalidOperationException("thẻ hỏng");
        }

        /// <summary>Revit giả + cổng thật + một lệnh thử.</summary>
        private sealed class ProbeHarness : IDisposable
        {
            private readonly FakeMainThread _main = new FakeMainThread();
            private readonly MainThreadDispatcher<IRevitBackend> _dispatcher;
            private readonly ToolService _service;

            public ProbeHarness(IUserConfirmation confirmation, ToolSpec probe)
            {
                Revit = new FakeRevit { MainThread = _main.Thread };
                _dispatcher = new MainThreadDispatcher<IRevitBackend>(_main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
                _main.OnRaise = () => _dispatcher.Drain(Revit);
                _service = new ToolService(_dispatcher, new SafetyPolicyGate(confirmation), ToolCatalog.CreateAll().Concat(new[] { probe }).ToList());
            }

            public FakeRevit Revit { get; }

            public string Fail(string tool)
            {
                McpToolResult r = _service.CallToolAsync(tool, JsonParser.Parse("{}"), CancellationToken.None).GetAwaiter().GetResult();
                Assert.True(r.IsError, r.Text);
                return r.Text;
            }

            public JsonValue Ok(string tool)
            {
                McpToolResult r = _service.CallToolAsync(tool, JsonParser.Parse("{}"), CancellationToken.None).GetAwaiter().GetResult();
                Assert.False(r.IsError, r.Text);
                return JsonParser.Parse(r.Text);
            }

            public void Dispose()
            {
                _dispatcher.Shutdown();
                _main.Dispose();
            }
        }
    }
}
