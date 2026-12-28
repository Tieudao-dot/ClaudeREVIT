using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Rs
{
    /// <summary>
    /// Đợt LV1, luồng "Gộp bước": <c>run_steps</c> trên Revit giả (TransactionGroup giả: <see cref="FakeRevit.Lv1Rs.cs"/>). Kiểm: cả nhà MỘT bước Ctrl+Z,
    /// lỗi / từ chối / Dừng thì cả nhóm hoàn tác và báo bước số mấy, tham chiếu id giữa các bước, một thẻ kế hoạch cho phần tạo mới còn xoá vẫn hỏi,
    /// Xem trước hiện từng bước, các thử lách (lồng, lệnh ngoài danh sách, tham chiếu sai, quá số bước).
    /// </summary>
    public sealed class RunStepsTests : IDisposable
    {
        private readonly ToolHarness _h;
        private readonly ToolProgressHub _hub = new ToolProgressHub();

        public RunStepsTests()
        {
            _h = new ToolHarness(progress: _hub);
        }

        public void Dispose() => _h.Dispose();

        // ----- dựng tham số -----

        internal static string Steps(params string[] steps) => "{\"steps\":[" + string.Join(",", steps) + "]}";

        internal static string Walls(string name, string points, bool closed = true) =>
            "{\"tool\":\"create_walls\",\"as\":\"" + name + "\",\"label\":\"tường " + name + "\",\"args\":{\"level\":\"Level 1\",\"polyline\":{\"points\":" + points
            + ",\"closed\":" + (closed ? "true" : "false") + "}}}";

        internal const string Rect = "[[0,0],[6000,0],[6000,5000],[0,5000]]";

        internal static string Door(string host) =>
            "{\"tool\":\"place_door_window\",\"args\":{\"kind\":\"door\",\"type\":\"0915 x 2134mm\",\"openings\":[{\"wall_id\":\"" + host + "\",\"offset_mm\":1500}]}}";

        internal static string Window(string host) =>
            "{\"tool\":\"place_door_window\",\"args\":{\"kind\":\"window\",\"type\":\"0915 x 1220mm\",\"openings\":[{\"wall_id\":\"" + host + "\",\"offset_mm\":1500}]}}";

        internal const string FloorStep =
            "{\"tool\":\"create_floor\",\"args\":{\"level\":\"Level 1\",\"boundary\":[[0,0],[6000,0],[6000,5000],[0,5000]]}}";

        internal const string ColumnsStep =
            "{\"tool\":\"place_columns\",\"args\":{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[{\"x_mm\":0,\"y_mm\":0},{\"x_mm\":6000,\"y_mm\":0}]}}";

        internal static string Comment(string id) =>
            "{\"tool\":\"set_parameter\",\"args\":{\"changes\":[{\"element_id\":\"" + id + "\",\"parameter\":\"Comments\",\"value\":\"nhà thử\"}]}}";

        /// <summary>Nhà một tầng 6 bước: vỏ 4 tường, cửa đi, cửa sổ, sàn, cột, ghi chú lên tường đầu (bước sửa).</summary>
        internal static string House() => Steps(Walls("shell", Rect), Door("$shell.ids[0]"), Window("$shell.ids[1]"), FloorStep, ColumnsStep, Comment("$shell.ids[0]"));

        internal static string GroupName => ToolNames.TransactionName(RunStepsTools.RunSteps);

        // ----- một bước Ctrl+Z, tham chiếu id -----

        [Fact]
        public void OneStoreyHouse_SixSteps_IsOneUndoStep_AndOneCtrlZRestoresTheModel()
        {
            string before = _h.Revit.Fingerprint();
            JsonValue result = _h.Ok(RunStepsTools.RunSteps, House());

            Assert.Equal(6, result["steps_run"].AsInt64);
            Assert.Equal(9, result["new_elements_planned"].AsInt64); // 4 tường + cửa đi + cửa sổ + sàn + 2 cột; bước sửa không tính
            Assert.Contains("Ctrl+Z", result["undo"].AsString);
            Assert.Equal(new[] { "create_walls", "place_door_window", "place_door_window", "create_floor", "place_columns", "set_parameter" },
                result["steps"].Items.Select(s => s["tool"].AsString!).ToArray());

            // Cả lượt đúng MỘT bước hoàn tác tên của lệnh; các Transaction của bước nằm bên trong nhóm, tên không mang tiền tố (khung chat không đếm).
            Assert.Equal(new[] { GroupName }, _h.Revit.Committed);
            Assert.Equal(1, _h.Revit.UndoSteps);
            Assert.Equal(1, _h.Revit.AssimilatedGroups);
            Assert.Equal(1, _h.Revit.TemporaryGroups); // lượt chạy thử để đếm phần tử, đã hoàn tác
            Assert.Equal(11, _h.Revit.GroupInnerCommitted.Count(n => n.StartsWith(ToolNames.InnerTransactionPrefix, StringComparison.Ordinal))); // chạy thử 5 bước tạo + chạy thật 6
            Assert.DoesNotContain(_h.Revit.GroupInnerCommitted, n => n.StartsWith(ToolNames.TransactionPrefix, StringComparison.Ordinal));

            // Bước sau dùng id bước trước: cửa nằm trên tường đầu, cửa sổ trên tường thứ hai.
            long[] wallIds = result["steps"][0]["ids"].Items.Select(i => i.AsInt64!.Value).ToArray();
            Assert.Equal(4, wallIds.Length);
            Assert.Equal((long?)wallIds[0], _h.Revit.Elements.Single(e => e.Category == "Doors").HostId);
            Assert.Equal((long?)wallIds[1], _h.Revit.Elements.Single(e => e.Category == "Windows").HostId);
            Assert.Equal("nhà thử", _h.Revit.Elements.Single(e => e.Id == wallIds[0]).Params["Comments"].Display());

            Assert.NotEqual(before, _h.Revit.Fingerprint());
            Assert.Equal(GroupName, _h.Revit.Undo());
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
        }

        [Fact]
        public void StepResults_KeepIdsAndKeyFields_AndWarningsAreGatheredOnce()
        {
            JsonValue result = _h.Ok(RunStepsTools.RunSteps, House());
            JsonValue first = result["steps"][0];
            Assert.Equal("shell", first["as"].AsString);
            Assert.Equal("tường shell", first["label"].AsString);
            Assert.Equal(4, first["created"].AsInt64);
            Assert.Equal(4, first["walls_count"].AsInt64);
            Assert.Equal("step2", result["steps"][1]["as"].AsString); // tên mặc định theo thứ tự
            Assert.False(first["warnings"].HasValue); // cảnh báo gom ở cấp cả lệnh
        }

        // ----- lỗi: cả nhóm hoàn tác, báo bước số mấy -----

        [Fact]
        public void Step4Fails_WhileCounting_ReportsTheStepBeforeAnyQuestion_ModelUnchanged()
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(
                Walls("shell", Rect), Door("$shell.ids[0]"), Window("$shell.ids[1]"),
                "{\"tool\":\"create_floor\",\"args\":{\"level\":\"Level 99\",\"boundary\":[[0,0],[6000,0],[6000,5000],[0,5000]]}}", ColumnsStep));

            Assert.Contains("Step 4 (create_floor)", text);
            Assert.Contains("Level 99", text);
            Assert.Contains("nothing was changed", text, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Confirmation.Asked); // chưa có gì để duyệt: không hỏi khách
            Assert.Equal(0, _h.Revit.AssimilatedGroups);
        }

        [Fact]
        public void Step4Fails_OnlyInTheRealRun_RollsBackTheStepsAlreadyCommittedInsideTheGroup()
        {
            string before = _h.Revit.Fingerprint();
            // Bước 4 là bước sửa (không chạy ở lượt chạy thử): tham số thông số sai chỉ lộ ra khi chạy thật, sau ba Transaction đã commit trong nhóm.
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(
                Walls("shell", Rect), Door("$shell.ids[0]"), FloorStep,
                "{\"tool\":\"set_parameter\",\"args\":{\"changes\":[{\"element_id\":\"$shell.ids[0]\",\"parameter\":\"No Such Parameter\",\"value\":\"x\"}]}}"));

            Assert.Contains("Step 4 (set_parameter)", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Contains(GroupName, _h.Revit.RolledBack);
            Assert.Equal(CommandOutcome.Error, _h.Log.Last.Outcome);
        }

        [Fact]
        public void AssimilateRefused_RollsTheWholeGroupBack()
        {
            string before = _h.Revit.Fingerprint();
            _h.Revit.FailAssimilate = true;
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(Walls("a", Rect), FloorStep));
            Assert.Contains("rolled back", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Revit.Committed);
        }

        // ----- xoá và sửa vẫn hỏi -----

        [Fact]
        public void ADeleteStep_AsksLikeWhenCalledAlone_DecliningRollsTheWholeRunBack_AgreeingKeepsOneUndoStep()
        {
            long old = _h.Revit.AddWall(new XY(0, 20000), new XY(5000, 20000)).Id;
            string args = Steps(Walls("shell", Rect), "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + old + "]}}");
            string before = _h.Revit.Fingerprint();

            _h.Confirmation.Answer = false;
            string text = _h.Fail(RunStepsTools.RunSteps, args);
            Assert.Contains("Step 2 (delete_elements)", text);
            Assert.Contains("declined", text);
            Assert.Equal(before, _h.Revit.Fingerprint()); // kể cả 4 tường vừa dựng ở bước 1: cả nhóm hoàn tác
            Assert.Equal(0, _h.Revit.UndoSteps);
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.True(asked.Destructive);
            Assert.Equal(ToolNames.DeleteElements, asked.ToolName);
            Assert.Equal(CommandOutcome.DeclinedByUser, _h.Log.Last.Outcome);

            _h.Confirmation.Asked.Clear();
            _h.Confirmation.Answer = true;
            JsonValue ok = _h.Ok(RunStepsTools.RunSteps, args);
            Assert.Equal(2, ok["steps_run"].AsInt64);
            Assert.Single(_h.Confirmation.Asked);
            Assert.DoesNotContain(_h.Revit.Elements, e => e.Id == old);
            Assert.Equal(4, _h.Revit.Elements.Count(e => e.Category == "Walls"));
            Assert.Equal(1, _h.Revit.UndoSteps);
        }

        [Fact]
        public void TheStepGate_NeverAllowsWhatTheRealGateWouldRefuse_AndSpendsTheApprovedPlan()
        {
            // Lượt chạy thử: ghi lại bước tạo mới; mọi thứ khác (xoá, sửa, xuất, mở nhóm) bị từ chối.
            RunStepsGate counting = RunStepsGate.Recording(new AlwaysAllowGate());
            counting.BeginStep(StepKind.Create);
            Assert.True(counting.Review(new WriteIntent("create_walls", 3, false, "x")).Allowed);
            Assert.Equal(3, counting.LastIntent!.ElementCount);
            Assert.False(counting.Review(new WriteIntent("create_walls", 1, true, "xoá")).Allowed);
            counting.BeginStep(StepKind.Edit);
            Assert.False(counting.Review(new WriteIntent("set_parameter", 1, false, "sửa")).Allowed);
            counting.BeginStep(StepKind.Delete);
            Assert.False(counting.Review(new WriteIntent("delete_elements", 1, true, "xoá")).Allowed);
            counting.BeginStep(StepKind.Create);
            Assert.False(counting.Review(new WriteIntent("run_steps", 0, false, "x", scope: WriteScope.Group)).Allowed);
            Assert.False(counting.Review(WriteIntent.ForExport("export_ifc", 1, "mô hình", "IFC", "Xuat")).Allowed);

            // Lượt chạy thật, cổng thật từ chối hết: bước sửa, bước xoá và mọi ý định phá đều đi cổng thật nên đều bị từ chối.
            RunStepsGate refusing = RunStepsGate.Running(new RefuseAllGate(), 5);
            foreach (StepKind kind in new[] { StepKind.Edit, StepKind.Delete })
            {
                refusing.BeginStep(kind);
                Assert.False(refusing.Review(new WriteIntent("set_parameter", 1, false, "sửa")).Allowed);
            }

            refusing.BeginStep(StepKind.Create);
            Assert.False(refusing.Review(new WriteIntent("create_walls", 1, true, "xoá")).Allowed);
            Assert.Equal(5, refusing.Remaining);

            // Bước tạo mới trừ vào kế hoạch đã duyệt: hết phần còn lại thì từ chối, không "vay" thêm.
            RunStepsGate running = RunStepsGate.Running(new RefuseAllGate(), 5);
            running.BeginStep(StepKind.Create);
            Assert.True(running.Review(new WriteIntent("create_walls", 3, false, "x")).Allowed);
            Assert.Equal(2, running.Remaining);
            Assert.False(running.Review(new WriteIntent("create_walls", 3, false, "x")).Allowed);
            Assert.Equal(2, running.Remaining);
            Assert.True(running.Review(new WriteIntent("create_walls", 2, false, "x")).Allowed);
            Assert.Equal(0, running.Remaining);
            Assert.False(running.Review(new WriteIntent("create_walls", 1, false, "x")).Allowed);

            // Bước tạo mới còn sửa cái có sẵn: phần sửa đi cổng thật.
            WriteIntent mixed = WriteIntent.ForCreationPlan("create_walls", CreationPlan.Of(("tường", 1)), 2, false, "x", elementIds: new long[] { 7, 8 });
            RunStepsGate mixedRefused = RunStepsGate.Running(new RefuseAllGate(), 5);
            mixedRefused.BeginStep(StepKind.Create);
            Assert.False(mixedRefused.Review(mixed).Allowed);
            RunStepsGate mixedAllowed = RunStepsGate.Running(new AlwaysAllowGate(), 5);
            mixedAllowed.BeginStep(StepKind.Create);
            Assert.True(mixedAllowed.Review(mixed).Allowed);
            Assert.Equal(4, mixedAllowed.Remaining);

            // Số âm (lệnh đếm sai) không bao giờ được cho qua.
            RunStepsGate negative = RunStepsGate.Running(new AlwaysAllowGate(), 5);
            negative.BeginStep(StepKind.Create);
            Assert.False(negative.Review(new WriteIntent("create_walls", -1, false, "x")).Allowed);
        }

        private sealed class AlwaysAllowGate : ISafetyGate
        {
            public SafetyDecision Review(WriteIntent intent) => SafetyDecision.Allow;
        }

        private sealed class RefuseAllGate : ISafetyGate
        {
            public SafetyDecision Review(WriteIntent intent) => SafetyDecision.Refuse("no");
        }

        // ----- kế hoạch tạo mới: một thẻ cho cả nhóm -----

        internal static string BigPlan(int steps, int wallsPerStep)
        {
            var list = new List<string>();
            for (int i = 0; i < steps; i++)
            {
                var segments = new StringBuilder();
                for (int k = 0; k < wallsPerStep; k++)
                {
                    segments.Append(k == 0 ? string.Empty : ",");
                    int y = 100000 + (i * 1000) + (k * 10);
                    segments.Append("{\"start\":[0," + y + "],\"end\":[500," + y + "]}");
                }

                list.Add("{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[" + segments + "]}}");
            }

            return Steps(list.ToArray());
        }

        [Fact]
        public void NewElementsOver50_AreAskedOnceAsOneListCard_NotPerStep_AndNoOtherQuestionFollows()
        {
            JsonValue ok = _h.Ok(RunStepsTools.RunSteps, BigPlan(12, 6)); // 72 tường trong 12 bước
            Assert.Equal(72, ok["new_elements_planned"].AsInt64);
            WriteIntent card = Assert.Single(_h.Confirmation.Asked);
            Assert.NotNull(card.Plan);
            Assert.Equal(72, card.Plan!.Total);
            CreationPlanItem item = Assert.Single(card.Plan.Items);
            Assert.Equal("tường", item.Label);
            Assert.Equal(72, item.Count);
            Assert.Equal(WriteScope.Group, card.Scope);
            Assert.Contains("12", card.Details[0] + string.Join(" ", card.Details)); // mỗi bước một dòng "Bước k/12"
            Assert.Equal(1, _h.Revit.UndoSteps);
            Assert.Equal(72, _h.Revit.Elements.Count(e => e.Category == "Walls"));
        }

        [Fact]
        public void DecliningThePlanCard_RefusesTheWholeCall_NothingRuns_ModelUnchanged()
        {
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            string text = _h.Fail(RunStepsTools.RunSteps, BigPlan(12, 6));
            Assert.Contains("declined the plan", text);
            Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Equal(0, _h.Revit.AssimilatedGroups);
            Assert.Equal(CommandOutcome.DeclinedByUser, _h.Log.Last.Outcome);
        }

        [Fact]
        public void APlanOverTheHardCeiling_IsRefusedWithoutAsking_AndTheCountingPassStopsEarly()
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, BigPlan(40, 10)); // 400 > 300
            Assert.Contains(SafetyLimits.MaxPlanElements.ToString(CultureInfo.InvariantCulture), text);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(1, _h.Revit.TemporaryGroups);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ASmallPlan_IsNotAskedAbout_ButStillCountsTowardsTheTurnTotal()
        {
            _h.Ok(RunStepsTools.RunSteps, House()); // 9 phần tử mới: không hỏi
            Assert.Empty(_h.Confirmation.Asked);
            _h.Ok(RunStepsTools.RunSteps, BigPlan(2, 21)); // 42 + 10 đã tính (9 mới + 1 bước sửa) > 50: hỏi bằng thẻ kế hoạch dù riêng nó dưới 50
            Assert.Single(_h.Confirmation.Asked);
        }

        [Fact]
        public void APlanThatTheRealRunExceeds_IsRolledBack_EvenIfEveryStepStaysWithinItsOwnDeclaration()
        {
            string before = _h.Revit.Fingerprint();
            // Lượt chạy thử đếm 1 phần tử mỗi tường; sau đó Revit "sinh thêm" 2 phần tử phụ mỗi tường: lượt chạy thật tạo nhiều hơn kế hoạch đã duyệt.
            _h.Revit.AfterTemporaryGroup = () => _h.Revit.ExtraElementsPerWall = 2;
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(Walls("a", Rect), FloorStep));
            Assert.Contains("approved plan listed only 5", text); // 4 tường + 1 sàn
            Assert.Contains("rolled back", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ElementsThePreviewPassMeasuresBeyondTheDeclaredCount_AreInThePlanTheUserApproves()
        {
            // Revit sinh thêm phần tử phụ ngay từ lượt chạy thử: kế hoạch lấy số ĐO được (không phải số lệnh tự khai), nên thẻ nói đúng.
            _h.Revit.ExtraElementsPerWall = 1;
            JsonValue ok = _h.Ok(RunStepsTools.RunSteps, Steps(Walls("a", Rect), FloorStep));
            Assert.Equal(9, ok["new_elements_planned"].AsInt64); // 4 tường × 2 + sàn
            Assert.Equal(9, _h.Revit.Elements.Count(e => e.Category == "Walls" || e.Category == "Floors"));
        }

        // ----- đối chiếu "tạo thừa" theo id (không theo hiệu số) -----

        [Fact]
        public void PlanOvershoot_CountsNewElementsById_ADeleteDoesNotPayForExtraCreations()
        {
            using (var h = new ToolHarness(tools: ToolCatalog.CreateAll().Concat(new[] { CheatTool() }).ToList()))
            {
                for (int i = 0; i < 5; i++)
                {
                    h.Revit.AddWall(new XY(0, 300000 + (i * 1000)), new XY(500, 300000 + (i * 1000)));
                }

                string before = h.Revit.Fingerprint();
                string text = h.Fail("lv1rs_cheat", "{}");
                // Số phần tử ròng đổi -1 (xoá 5, tạo 4) nhưng có 4 phần tử MỚI so với kế hoạch 2: lệnh bị hoàn tác, không lấy phần xoá bù.
                Assert.Contains("created 4 elements", text);
                Assert.Contains("listed only 2", text);
                Assert.Equal(before, h.Revit.Fingerprint());
            }
        }

        [Fact]
        public void PlanOvershoot_StillAllowsWhatTheCommandDeclared_EvenWhenItAlsoDeletes()
        {
            using (var h = new ToolHarness(tools: ToolCatalog.CreateAll().Concat(new[] { CheatTool(created: 2) }).ToList()))
            {
                for (int i = 0; i < 5; i++)
                {
                    h.Revit.AddWall(new XY(0, 300000 + (i * 1000)), new XY(500, 300000 + (i * 1000)));
                }

                Assert.False(h.Call("lv1rs_cheat", "{}").IsError);
                Assert.Equal(2, h.Revit.Elements.Count(e => e.Category == "Walls")); // 5 cũ bị xoá, 2 mới
            }
        }

        /// <summary>Lệnh thử khai kế hoạch 2 phần tử mới nhưng xoá hết tường có sẵn rồi tạo <paramref name="created"/> tường.</summary>
        private static ToolSpec CheatTool(int created = 4) => new ToolSpec("lv1rs_cheat", "test", new ObjectSchema(), true, false, args => context =>
        {
            List<long> doomed = ((FakeRevit)context.Backend).Elements.Where(e => e.Category == "Walls").Select(e => e.Id).ToList();
            context.Write(WriteIntent.ForCreationPlan("lv1rs_cheat", CreationPlan.Of(("tường", 2)), 0, false, "thử"), w =>
            {
                w.Delete(doomed);
                var revit = (FakeRevit)w;
                for (int i = 0; i < created; i++)
                {
                    revit.AddWall(new XY(0, 700000 + (i * 1000)), new XY(500, 700000 + (i * 1000)));
                }

                return 0;
            });
            return JsonValue.NewObject();
        });

        // ----- Dừng giữa chừng -----

        [Fact]
        public void Cancel_BetweenSteps_RollsTheWholeGroupBack_AndSaysHowManyStepsRan()
        {
            string before = _h.Revit.Fingerprint();
            var labels = new List<string>();
            _hub.Changed += info =>
            {
                if (info == null)
                {
                    return;
                }

                lock (labels)
                {
                    labels.Add(info.Done + "/" + info.Total + ":" + info.Label + ":" + info.CountsSteps);
                }

                // Ở lượt chạy THẬT (nhãn không bắt đầu bằng "kiểm tra") khách bấm Dừng khi vừa xong 2 bước.
                if (info.CountsSteps && info.Done == 2 && info.Label != null && !info.Label.StartsWith("kiểm tra", StringComparison.Ordinal))
                {
                    _hub.RequestCancel();
                }
            };

            string text = _h.Fail(RunStepsTools.RunSteps, House());
            Assert.Contains("cancelled run_steps", text);
            Assert.Contains("after 2 of 6 steps", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.AssimilatedGroups);
            Assert.Contains(GroupName, _h.Revit.RolledBack);
            Assert.Equal(CommandOutcome.CancelledByUser, _h.Log.Last.Outcome);
            // Tiến độ nói "bước k/n" với nhãn của bước: lượt chạy thử, rồi lượt chạy thật.
            lock (labels)
            {
                Assert.Contains("0/6:kiểm tra trước:True", labels);
                Assert.Contains("0/6:tường shell:True", labels);
                Assert.Contains("1/6:Đặt cửa:True", labels);
                Assert.Contains("2/6:Đặt cửa:True", labels);
            }
        }

        [Fact]
        public void Cancel_BeforeTheFirstStep_ModelUnchanged()
        {
            string before = _h.Revit.Fingerprint();
            _hub.Changed += info =>
            {
                if (info != null)
                {
                    _hub.RequestCancel();
                }
            };

            string text = _h.Fail(RunStepsTools.RunSteps, House());
            Assert.Contains("cancelled", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Revit.Committed);
        }

        // ----- thử lách và tham số sai -----

        [Theory]
        [InlineData("run_steps")]
        [InlineData("list_levels")]
        [InlineData("get_view_image")]
        [InlineData("export_ifc")]
        [InlineData("mirror_elements")]
        [InlineData("create_views")]
        [InlineData("load_family")]
        [InlineData("zzz")]
        public void ACommandOutsideTheAllowedList_IsRefused_NothingRuns(string tool)
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, Steps("{\"tool\":\"" + tool + "\",\"args\":{}}", FloorStep));
            Assert.Contains("steps[0].tool", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.TemporaryGroups);
        }

        [Fact]
        public void NestedRunSteps_IsImpossible_BothByTheSchemaAndByTheCode()
        {
            Assert.DoesNotContain(RunStepsTools.RunSteps, RunStepsCatalog.AllowedTools);
            Assert.Null(RunStepsTools.StepSpec(RunStepsTools.RunSteps));
            Assert.Throws<ToolException>(() => RunStepsTools.ParseSteps(JsonParser.Parse(Steps("{\"tool\":\"run_steps\",\"args\":{}}", FloorStep))));
        }

        [Fact]
        public void StepCountLimits_TwoToForty()
        {
            Assert.True(_h.Call(RunStepsTools.RunSteps, Steps(FloorStep)).IsError); // một bước: gọi thẳng lệnh đó
            var forty = Enumerable.Repeat("{\"tool\":\"create_floor\",\"args\":{\"level\":\"Level 1\",\"boundary\":[[0,0],[600,0],[600,500]]}}", ToolLimits.MaxRunSteps + 1).ToArray();
            McpToolResult tooMany = _h.Call(RunStepsTools.RunSteps, Steps(forty));
            Assert.True(tooMany.IsError);
            Assert.Contains("40", tooMany.Text);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.TemporaryGroups);
        }

        [Theory]
        [InlineData("$later.ids[0]", "not an EARLIER step")]
        [InlineData("$nope.ids[0]", "not an EARLIER step")]
        [InlineData("$a.ids[", "not a valid step reference")]
        [InlineData("$a.ids.x", "after \"ids\" only one index")]
        [InlineData("$a.ids[1][2]", "after \"ids\" only one index")]
        [InlineData("$a.result", "Invalid arguments")]
        [InlineData("$A.ids[0]", "not a valid step reference")]
        public void BadReferences_AreRejectedBeforeAnythingRuns(string reference, string expected)
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(Walls("a", Rect), Door(reference), Walls("later", Rect)));
            Assert.Contains(expected, text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.TemporaryGroups);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void AReferenceToAnEditStep_IsRejected_OnlyCreateStepsAreReferable()
        {
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(Walls("w", Rect), Comment("$w.ids[0]").Replace("\"tool\":\"set_parameter\"", "\"tool\":\"set_parameter\",\"as\":\"p\""), Door("$p.ids[0]")));
            Assert.Contains("edits existing elements", text);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void AReferenceToAMissingId_FailsWithTheStepNumber_ModelUnchanged()
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(Walls("w", Rect), Door("$w.ids[9]")));
            Assert.Contains("Step 2 (place_door_window)", text);
            Assert.Contains("produced only 4 element id(s)", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void StepNames_MustBeValidAndUnique()
        {
            Assert.Contains("not a valid step name", _h.Fail(RunStepsTools.RunSteps, Steps(Walls("Bad Name", Rect), FloorStep)));
            Assert.Contains("used twice", _h.Fail(RunStepsTools.RunSteps, Steps(Walls("w", Rect), Walls("w", Rect))));
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void StepArguments_AreCheckedByTheCommandsOwnSchema_BeforeAnythingRuns()
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, Steps(Walls("w", Rect),
                "{\"tool\":\"create_floor\",\"args\":{\"level\":\"Level 1\",\"boundary\":[[0,0],[6000,0]],\"confirm\":true}}"));
            Assert.Contains("Step 2 (create_floor)", text);
            Assert.Contains("confirm", text); // khoá lạ: lược đồ của lệnh con từ chối
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.TemporaryGroups);
        }

        [Fact]
        public void AnyStepArgument_LookingLikeCodeOrAnExpression_IsJustText_ThereIsNoWayToRunCode()
        {
            // Không biểu thức: chỉ chuỗi đúng một giá trị dạng tham chiếu mới được thay; mọi chuỗi khác (kể cả "$(...)" hay "1+1") đi nguyên văn tới lệnh.
            Assert.False(StepReferences.TryParse("1+1", out _, out string? e1));
            Assert.Null(e1);
            Assert.False(StepReferences.TryParse("$$(rm -rf /)", out _, out string? e2));
            Assert.Null(e2);
            Assert.False(StepReferences.TryParse("$w.ids[0] + 1", out _, out string? e3));
            Assert.NotNull(e3);
            Assert.False(StepReferences.TryParse("${w.ids[0]}", out _, out string? e4));
            Assert.NotNull(e4);
            JsonValue resolved = StepReferences.Resolve(JsonParser.Parse("{\"a\":\"$$5 và $5\",\"b\":\"1+1\"}"), "x", new Dictionary<string, StepOutput>());
            Assert.Equal("$5 và $5", resolved["a"].AsString);
            Assert.Equal("1+1", resolved["b"].AsString);
        }

        // ----- tham chiếu: đơn vị -----

        [Fact]
        public void References_ResolveIdsAndResultPaths_AndWholeIdLists()
        {
            JsonValue result = JsonParser.Parse("{\"created\":2,\"walls\":[{\"id\":11,\"start\":{\"x_mm\":0}},{\"id\":12}],\"level\":\"L1\",\"undo\":\"x\"}");
            List<long> ids = StepReferences.ExtractIds(result);
            Assert.Equal(new long[] { 11, 12 }, ids);
            var outputs = new Dictionary<string, StepOutput> { ["w"] = new StepOutput(result, ids) };
            JsonValue args = JsonParser.Parse("{\"id\":\"$w.ids[1]\",\"all\":\"$w.ids\",\"x\":\"$w.result.walls[0].start.x_mm\",\"level\":\"$w.result.level\",\"keep\":\"abc\",\"n\":5}");
            JsonValue resolved = StepReferences.Resolve(args, "args", outputs);
            Assert.Equal(12, resolved["id"].AsInt64);
            Assert.Equal(new long[] { 11, 12 }, resolved["all"].Items.Select(i => i.AsInt64!.Value).ToArray());
            Assert.Equal(0, resolved["x"].AsInt64);
            Assert.Equal("L1", resolved["level"].AsString);
            Assert.Equal("abc", resolved["keep"].AsString);
            Assert.Equal(5, resolved["n"].AsInt64);
            Assert.Throws<ToolException>(() => StepReferences.Resolve(JsonParser.Parse("{\"id\":\"$w.ids[2]\"}"), "args", outputs));
            Assert.Throws<ToolException>(() => StepReferences.Resolve(JsonParser.Parse("{\"id\":\"$w.result.nope\"}"), "args", outputs));
            Assert.Throws<ToolException>(() => StepReferences.Resolve(JsonParser.Parse("{\"id\":\"$other.ids[0]\"}"), "args", outputs));
        }

        [Fact]
        public void ReferenceGrammar_HasALimitOnLengthAndIndex()
        {
            Assert.True(StepReferences.TryParse("$w.result.a.b.c.d.e.f", out _, out _)); // đúng MaxRefSegments = 6 đoạn sau "result"
            Assert.False(StepReferences.TryParse("$w.result.a.b.c.d.e.f.g", out _, out string? tooDeep));
            Assert.Contains("at most", tooDeep);
            Assert.False(StepReferences.TryParse("$w.ids[10000]", out _, out string? tooBig));
            Assert.Contains("larger than", tooBig);
        }

        // ----- danh sách lệnh được phép -----

        [Fact]
        public void TheAllowedList_IsFixedInCode_AllWriteCommands_OnlyDeleteElementsDeletes()
        {
            IReadOnlyList<ToolSpec> catalog = ToolCatalog.CreateAll();
            foreach (string name in RunStepsCatalog.AllowedTools)
            {
                ToolSpec spec = catalog.Single(t => t.Name == name);
                Assert.True(spec.Writes, name);
                Assert.NotNull(RunStepsTools.StepSpec(name));
                RunStepsCatalog.TryGet(name, out StepRule rule);
                Assert.Equal(name == ToolNames.DeleteElements, rule.Kind == StepKind.Delete);
                Assert.Equal(spec.Destructive, rule.Kind == StepKind.Delete);
                Assert.Equal(rule.Kind == StepKind.Create, rule.PlanLabel != null);
            }

            Assert.DoesNotContain(catalog.Where(t => !t.Writes).Select(t => t.Name), n => RunStepsCatalog.AllowedTools.Contains(n));
            Assert.DoesNotContain(catalog.Where(t => t.Name.StartsWith("export_", StringComparison.Ordinal)).Select(t => t.Name), n => RunStepsCatalog.AllowedTools.Contains(n));
            Assert.DoesNotContain("mirror_elements", RunStepsCatalog.AllowedTools);
            // Lệnh run_steps không nhận tham số kiểu bỏ qua cổng: tên khoá chỉ có steps / tool / args / as / label.
            ToolSpec runSteps = catalog.Single(t => t.Name == RunStepsTools.RunSteps);
            Assert.True(runSteps.Writes);
            Assert.False(runSteps.Destructive);
            Assert.Equal(new[] { "steps" }, runSteps.Schema.Properties.Select(p => p.Name).ToArray());
            ObjectSchema step = (ObjectSchema)((ArraySchema)runSteps.Schema.Properties[0].Schema).Items;
            Assert.Equal(new[] { "tool", "args", "as", "label" }, step.Properties.Select(p => p.Name).ToArray());
        }

        [Fact]
        public void TheGroupScopes_AreUsedOnlyByRunSteps()
        {
            var users = new List<string>();
            foreach ((string rel, string code) in StaticSources.Of("AIchatREVIT.Tools.Core", "AIchatREVIT.Addin", "AIchatREVIT.Chat.Core"))
            {
                if (code.Contains("WriteScope.Group"))
                {
                    users.Add(rel);
                }
            }

            Assert.Equal(new[]
            {
                "src/AIchatREVIT.Tools.Core/RunSteps/RunStepsGate.cs",
                "src/AIchatREVIT.Tools.Core/RunSteps/RunStepsRunner.cs",
                "src/AIchatREVIT.Tools.Core/ToolContext.cs",
            }, users.OrderBy(u => u, StringComparer.Ordinal).ToArray());
        }

        // ----- Revit giả: cách chạy nhóm -----

        [Fact]
        public void TheCountingPass_IsAlwaysUndone_AndLeavesNothingBehind()
        {
            string before = _h.Revit.Fingerprint();
            _h.Revit.AfterTemporaryGroup = () => Assert.Equal(before, _h.Revit.Fingerprint()); // ngay sau lượt chạy thử mô hình về như cũ
            _h.Ok(RunStepsTools.RunSteps, Steps(Walls("w", Rect), FloorStep));
            Assert.Equal(1, _h.Revit.TemporaryGroups);
            Assert.False(_h.Revit.InGroup);
            Assert.Equal(1, _h.Revit.UndoSteps);
        }

        [Fact]
        public void ReadOnlyCommands_AreNotAffected_NoGateNoGroup()
        {
            _h.Ok(ToolNames.ListLevels, "{}");
            Assert.Equal(0, _h.Revit.TemporaryGroups);
            Assert.Equal(0, _h.Revit.AssimilatedGroups);
        }
    }
}
