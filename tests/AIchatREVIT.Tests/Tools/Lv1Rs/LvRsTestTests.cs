using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1Rs
{
    /// <summary>
    /// Bước test LV1-RS (11/12/2026), agent test chưa viết phần nào của <c>run_steps</c>: thử lách cổng, tham chiếu <c>$…</c> lạ, danh sách lệnh được phép
    /// phải xếp loại đủ, hoàn tác khi Dừng / Không, lượt chạy thử không để dấu vết (ngưỡng cộng dồn, nhật ký, thẻ), đồng hồ đọc thẻ.
    /// </summary>
    public sealed class LvRsTestTests : IDisposable
    {
        private readonly ToolProgressHub _hub = new ToolProgressHub();
        private readonly ToolHarness _h;

        public LvRsTestTests()
        {
            _h = new ToolHarness(progress: _hub);
        }

        public void Dispose() => _h.Dispose();

        // ----- 1. danh sách lệnh cho phép: phải xếp loại đủ -----

        /// <summary>
        /// Lệnh GHI cố ý KHÔNG cho làm bước của run_steps, kèm lý do. Lệnh ghi mới thêm sau này mà chưa được xếp loại (có / không) làm test đỏ.
        /// </summary>
        private static readonly Dictionary<string, string> Excluded = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["run_steps"] = "không lồng",
            ["mirror_elements"] = "có thể sao chép (khó đếm phần tử mới)",
            ["create_views"] = "view không phải mô hình, có thẻ riêng",
            ["create_sheets"] = "sheet không phải mô hình",
            ["create_schedule"] = "bảng thống kê không phải mô hình",
            ["create_dimensions"] = "chú thích",
            ["tag_elements"] = "chú thích",
            ["renumber_elements"] = "đánh số hàng loạt, không phải dựng",
            ["export_sheets"] = "xuất file",
            ["export_ifc"] = "xuất file",
            ["export_schedules"] = "xuất file",
            ["load_family"] = "nạp file ngoài",
            ["set_view_3d"] = "view",
        };

        [Fact]
        public void EveryWriteCommand_IsClassified_AllowedOrExplicitlyExcluded_SoANewOneNeverSlipsIn()
        {
            string[] writes = ToolCatalog.CreateAll().Where(t => t.Writes).Select(t => t.Name).ToArray();
            string[] allowed = RunStepsCatalog.AllowedTools.ToArray();
            Assert.Empty(allowed.Intersect(Excluded.Keys)); // không vừa cho vừa cấm
            Assert.Empty(writes.Except(allowed).Except(Excluded.Keys)); // lệnh ghi chưa được xếp loại: thêm vào RunStepsCatalog hoặc Excluded kèm lý do
            Assert.Empty(allowed.Concat(Excluded.Keys).Except(writes)); // tên cũ không còn
            Assert.Equal(writes.Length, allowed.Length + Excluded.Count);
        }

        // ----- 2. tham chiếu $ lạ: bị từ chối trước khi chạy -----

        private static string Walls(string name) => RunStepsTests.Walls(name, RunStepsTests.Rect);

        private void ExpectRejectedBeforeAnything(string reference, string? expect = null)
        {
            string before = _h.Revit.Fingerprint();
            string json = "\"" + reference.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t").Replace("\0", "\\u0000") + "\"";
            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("w"), RunStepsTests.Door(json.Substring(1, json.Length - 2))));
            // Bị từ chối ở bước ĐỌC tham số (trước cả lượt chạy thử): câu lỗi chỉ ra tham số của bước 2, không phải lỗi lúc chạy "Step 2 (lệnh)".
            Assert.Contains("steps[1].args", text);
            Assert.DoesNotContain("Step 2 (", text);
            if (expect != null)
            {
                Assert.Contains(expect, text);
            }

            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.TemporaryGroups); // chưa chạy cả lượt chạy thử
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Confirmation.Asked);
        }

        [Theory]
        [InlineData("$w.ids[-1]")]
        [InlineData("$w.ids[99999999999999999999]")]
        [InlineData("$w.ids[2147483648]")]
        [InlineData("$w.ids[10000]")]
        [InlineData("$w.ids[0]\n")]
        [InlineData("$w.ids[0] ")]
        [InlineData("$w.ids[0]\0")]
        [InlineData("$w.ids[0]\u202e")]
        [InlineData("$w.ids[\uFF10]")] // chữ số toàn góc
        [InlineData("$w.IDS[0]")]
        [InlineData("$w.ids[0][0]")]
        [InlineData("$w.ids[0].x")]
        [InlineData("$w.result..a")]
        [InlineData("$w.result.a[")]
        [InlineData("$w.result.a[x]")]
        [InlineData("$w.result.a.b.c.d.e.f.g")]
        [InlineData("$w$w.ids[0]")]
        [InlineData("$w.ids[0]$w.ids[0]")]
        [InlineData("$")]
        [InlineData("$ w.ids[0]")]
        [InlineData("$w")]
        [InlineData("$w.")]
        [InlineData("$w.ids[0]-1")]
        [InlineData("$w.result['id']")]
        [InlineData("$(w.ids[0])")]
        [InlineData("$w.result.walls[0].id; calc")]
        public void WeirdReferences_AreRejectedBeforeAnythingRuns(string reference) => ExpectRejectedBeforeAnything(reference);

        [Fact]
        public void ATextNotStartingWithDollar_IsNeverAReference_ItGoesToTheCommandAsText_AndTheCommandRefusesIt()
        {
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("w"), RunStepsTests.Door(" $w.ids[0]")));
            Assert.Contains("Step 2 (place_door_window)", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ASelfReference_AndAForwardReference_AreRejectedBeforeAnythingRuns()
        {
            string before = _h.Revit.Fingerprint();
            // bước 2 (tên mặc định step2) tham chiếu chính nó
            string self = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("w"), RunStepsTests.Door("$step2.ids[0]")));
            Assert.Contains("not an EARLIER step", self);
            // bước 2 tham chiếu bước 3
            string forward = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("w"), RunStepsTests.Door("$step3.ids[0]"), Walls("z")));
            Assert.Contains("not an EARLIER step", forward);
            // tên bước trùng với tên mặc định của bước khác
            string clash = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("step2"), RunStepsTests.FloorStep));
            Assert.Contains("used twice", clash);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.TemporaryGroups);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void AHugeArgument_IsRefusedBeforeAnythingRuns_AndALongReferenceIsNeverHandedToARegexUnbounded()
        {
            string huge = new string('a', ToolLimits.MaxStepArgsChars + 10);
            string before = _h.Revit.Fingerprint();
            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("w"), RunStepsTests.Door("$" + huge)));
            Assert.Contains("too large", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.TemporaryGroups);

            // một tham chiếu dài trong giới hạn: chỉ báo "không hợp lệ", nhanh
            string longRef = "$w.result" + string.Concat(Enumerable.Repeat(".a", 5000));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.False(StepReferences.TryParse(longRef, out _, out string? error));
            Assert.NotNull(error);
            Assert.True(watch.ElapsedMilliseconds < 2000);
        }

        [Fact]
        public void DollarInsideAnotherString_OrAKey_IsPlainText_NeverReplaced()
        {
            var outputs = new Dictionary<string, StepOutput> { ["w"] = new StepOutput(JsonParser.Parse("{\"id\":5}"), new long[] { 5 }) };
            JsonValue r = StepReferences.Resolve(JsonParser.Parse("{\"$w.ids[0]\":\"x\",\"t\":\"abc $w.ids[0]\",\"u\":\"$w.ids[0] \"}".Replace("\"u\":\"$w.ids[0] \"", "\"u\":\"x\"")), "a", outputs);
            Assert.Equal("x", r["$w.ids[0]"].AsString);
            Assert.Equal("abc $w.ids[0]", r["t"].AsString);
            Assert.False(StepReferences.IsValidName("w\n"));
            Assert.False(StepReferences.IsValidName("W"));
            Assert.False(StepReferences.IsValidName("\uFF57"));
            Assert.False(StepReferences.IsValidName(new string('a', ToolLimits.MaxStepNameChars + 1)));
            Assert.True(StepReferences.IsValidName(new string('a', ToolLimits.MaxStepNameChars)));
        }

        // ----- 3. lách cổng -----

        private string Comments(IEnumerable<long> ids) =>
            "{\"tool\":\"set_parameter\",\"args\":{\"changes\":[" + string.Join(",", ids.Select(i =>
                "{\"element_id\":" + i.ToString(CultureInfo.InvariantCulture) + ",\"parameter\":\"Comments\",\"value\":\"x\"}")) + "]}}";

        private static int AskedCount(ToolHarness h) => h.Confirmation.Asked.Count;

        [Fact]
        public void EditSteps_SplitIntoSmallPieces_AskExactlyLikeTheSameCallsMadeAlone()
        {
            // 6 lần sửa, mỗi lần 10 phần tử có sẵn: riêng lẻ thì cộng dồn trong lượt chạm 50 và bị hỏi; gộp lại trong run_steps phải hỏi y như vậy.
            long[] ids;
            int direct;
            using (var alone = new ToolHarness())
            {
                ids = Enumerable.Range(0, 60).Select(i => alone.Revit.AddWall(new XY(0, 500000 + (i * 1000)), new XY(500, 500000 + (i * 1000))).Id).ToArray();
                for (int k = 0; k < 6; k++)
                {
                    alone.Ok(ToolNames.SetParameter, "{\"changes\":[" + string.Join(",", ids.Skip(k * 10).Take(10).Select(i =>
                        "{\"element_id\":" + i + ",\"parameter\":\"Comments\",\"value\":\"x\"}")) + "]}");
                }

                direct = AskedCount(alone);
            }

            Assert.True(direct > 0, "ngưỡng cộng dồn phải hỏi khi sửa 60 phần tử trong một lượt");
            long[] mine = Enumerable.Range(0, 60).Select(i => _h.Revit.AddWall(new XY(0, 500000 + (i * 1000)), new XY(500, 500000 + (i * 1000))).Id).ToArray();
            string[] steps = Enumerable.Range(0, 6).Select(k => Comments(mine.Skip(k * 10).Take(10))).ToArray();
            _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(steps));
            Assert.Equal(direct, AskedCount(_h));
        }

        [Fact]
        public void EditSteps_DeclinedAtTheThresholdCard_RollBackEverything_IncludingTheNewWalls()
        {
            long[] mine = Enumerable.Range(0, 60).Select(i => _h.Revit.AddWall(new XY(0, 500000 + (i * 1000)), new XY(500, 500000 + (i * 1000))).Id).ToArray();
            string[] steps = new[] { Walls("w") }.Concat(Enumerable.Range(0, 6).Select(k => Comments(mine.Skip(k * 10).Take(10)))).ToArray();
            string before = _h.Revit.Fingerprint();
            _h.Confirmation.Answer = false;
            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(steps));
            Assert.Contains("declined", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(CommandOutcome.DeclinedByUser, _h.Log.Last.Outcome);
        }

        [Fact]
        public void CreatesSplitAcrossManySteps_AreOneSharedPlan_AtTheSameBoundaryAsOneStep()
        {
            // 5 bước × 10 tường = 50: không hỏi. Thêm một tường nữa (51) thì hỏi MỘT thẻ. Chia nhỏ không né được ngưỡng.
            _h.Ok(RunStepsTools.RunSteps, RunStepsTests.BigPlan(5, 10));
            Assert.Empty(_h.Confirmation.Asked);
            _h.NewTurn();
            string[] fiftyOne = new[] { Many(1) }.Concat(Enumerable.Range(0, 25).Select(i => Many(2, 10000 + (i * 100)))).ToArray();
            _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(fiftyOne));
            WriteIntent card = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(51, card.Plan!.Total);
        }

        private static string Many(int count, int y = 900000)
        {
            var segments = new StringBuilder();
            for (int k = 0; k < count; k++)
            {
                segments.Append(k == 0 ? string.Empty : ",");
                segments.Append("{\"start\":[0," + (y + (k * 10)) + "],\"end\":[500," + (y + (k * 10)) + "]}");
            }

            return "{\"tool\":\"create_walls\",\"args\":{\"level\":\"Level 1\",\"segments\":[" + segments + "]}}";
        }

        [Fact]
        public void ThePlanOver300_SplitIntoManySmallSteps_IsStillRefusedAsOnePlan()
        {
            string before = _h.Revit.Fingerprint();
            // 31 bước × 10 tường = 310 > 300: mỗi bước một mình chỉ 10.
            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.BigPlan(31, 10));
            Assert.Contains("300", text);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void ARunStepsDelete_OfManyElements_AsksExactlyOneDeleteCard_EvenInsideALargeApprovedPlan()
        {
            long[] doomed = Enumerable.Range(0, 70).Select(i => _h.Revit.AddWall(new XY(0, 600000 + (i * 1000)), new XY(500, 600000 + (i * 1000))).Id).ToArray();
            string del = "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + string.Join(",", doomed) + "]}}";
            _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(Many(5), del));
            Assert.Equal(1, _h.Confirmation.Asked.Count(i => i.Destructive));
            Assert.Equal(5, _h.Revit.Elements.Count(e => e.Category == "Walls"));
            Assert.Equal(1, _h.Revit.UndoSteps);
        }

        // ----- 4. xem trước chặn -----

        [Fact]
        public async Task WhilePreviewing_RunSteps_IsRefusedByTheGate_NoCountingPass_NoGroup_NoQuestion()
        {
            var preview = new PreviewGate(_h.Gate);
            var service = new ToolService(_h.Dispatcher, preview, null, log: _h.Log, progress: _hub);
            preview.StartChatTurn(true);
            string before = _h.Revit.Fingerprint();
            McpToolResult result = await service.CallToolAsync(RunStepsTools.RunSteps, JsonParser.Parse(RunStepsTests.House()), CancellationToken.None);
            Assert.True(result.IsError);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.TemporaryGroups);
            Assert.Equal(0, _h.Revit.AssimilatedGroups);
            Assert.Empty(_h.Confirmation.Asked);
            IReadOnlyList<string> lines = preview.TakePlanLines();
            Assert.Equal(6, lines.Count); // mỗi bước một dòng
        }

        // ----- 5. Dừng / Không / lỗi: về như cũ -----

        [Fact]
        public void Stop_DuringTheCountingPass_StopsBeforeAnyCard_ModelUnchanged()
        {
            string before = _h.Revit.Fingerprint();
            _hub.Changed += info =>
            {
                if (info?.Label != null && info.Label.StartsWith("kiểm tra", StringComparison.Ordinal) && info.Done >= 1)
                {
                    _hub.RequestCancel();
                }
            };

            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.House());
            Assert.Contains("cancelled", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.AssimilatedGroups);
            Assert.True(_h.Revit.GroupInnerCommitted.Count <= 2, "Dừng lúc đếm phải dừng ngay, không chạy hết lượt chạy thử: " + _h.Revit.GroupInnerCommitted.Count);
            Assert.Equal(CommandOutcome.CancelledByUser, _h.Log.Last.Outcome);
        }

        [Fact]
        public void Stop_AfterTheLastStep_StillRollsTheWholeGroupBack()
        {
            string before = _h.Revit.Fingerprint();
            _hub.Changed += info =>
            {
                if (info != null && info.CountsSteps && info.Done == 6 && (info.Label == null || !info.Label.StartsWith("kiểm tra", StringComparison.Ordinal)))
                {
                    _hub.RequestCancel();
                }
            };

            McpToolResult result = _h.Call(RunStepsTools.RunSteps, RunStepsTests.House());
            // Dừng bấm sát cuối: hoặc hoàn tác cả nhóm (lỗi), hoặc đã xong trọn vẹn (một bước Ctrl+Z). Không bao giờ nửa chừng.
            if (result.IsError)
            {
                Assert.Equal(before, _h.Revit.Fingerprint());
                Assert.Equal(0, _h.Revit.UndoSteps);
            }
            else
            {
                Assert.Equal(1, _h.Revit.UndoSteps);
                Assert.Equal(1, _h.Revit.AssimilatedGroups);
            }
        }

        [Fact]
        public void ACancelRequestFromBeforeTheCall_DoesNotCancelTheNextRunSteps()
        {
            Assert.False(_hub.RequestCancel()); // không có lệnh đang chạy
            JsonValue ok = _h.Ok(RunStepsTools.RunSteps, RunStepsTests.House());
            Assert.Equal(6, ok["steps_run"].AsInt64);
        }

        [Fact]
        public async Task ADeleteDeclined_AfterAnApprovedPlanCard_RollsBackTheNewElementsToo_AndLogsTheDecline()
        {
            long old = _h.Revit.AddWall(new XY(0, 20000), new XY(5000, 20000)).Id;
            string before = _h.Revit.Fingerprint();
            // thẻ kế hoạch (72 phần tử) được đồng ý, thẻ xoá bị từ chối
            var gate = new ConfirmDestructiveGate(new DeclineDestructive(_h.Confirmation));
            var service = new ToolService(_h.Dispatcher, gate, null, log: _h.Log, progress: _hub);
            string del = "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + old + "]}}";
            string[] steps = Enumerable.Range(0, 12).Select(i => Many(6, 100000 + (i * 1000))).Concat(new[] { del }).ToArray();
            McpToolResult result = await service.CallToolAsync(RunStepsTools.RunSteps, JsonParser.Parse(RunStepsTests.Steps(steps)), CancellationToken.None);
            Assert.True(result.IsError, result.Text);
            Assert.Equal(2, _h.Confirmation.Asked.Count); // thẻ kế hoạch rồi thẻ xoá
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Equal(CommandOutcome.DeclinedByUser, _h.Log.Last.Outcome);
        }

        private sealed class DeclineDestructive : IUserConfirmation
        {
            private readonly FakeConfirmation _inner;

            public DeclineDestructive(FakeConfirmation inner)
            {
                _inner = inner;
            }

            public bool Confirm(WriteIntent intent)
            {
                _inner.Confirm(intent);
                return intent.Plan != null; // đồng ý thẻ kế hoạch, từ chối thẻ xoá
            }
        }

        [Fact]
        public void AnEditStep_ThatQuietlyMakesNewElements_RollsTheWholeGroupBack_WithTheStepNumber()
        {
            string before = _h.Revit.Fingerprint();
            _h.Revit.ExtraElementsPerEdit = 1; // lượt chạy thử không chạy bước sửa, nên chỉ lượt thật gặp phần tử lạ
            string text = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Walls("w"), RunStepsTests.Comment("$w.ids[0]")));
            Assert.Contains("Step 2 (set_parameter)", text);
            Assert.Contains("created new elements", text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.UndoSteps);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void APlanOfExactly300_IsAskedOnce_AndSucceeds_ButOneMoreIsRefusedWithoutAsking()
        {
            string before = _h.Revit.Fingerprint();
            string over = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(Enumerable.Range(0, 30).Select(i => Many(10, 100000 + (i * 1000))).Concat(new[] { Many(1, 800000) }).ToArray()));
            Assert.Contains("300", over);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, _h.Revit.Fingerprint());

            JsonValue ok = _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(Enumerable.Range(0, 30).Select(i => Many(10, 100000 + (i * 1000))).ToArray()));
            Assert.Equal(300, ok["new_elements_planned"].AsInt64);
            WriteIntent card = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(300, card.Plan!.Total);
            Assert.Equal(300, _h.Revit.Elements.Count(e => e.Category == "Walls"));
            Assert.Equal(1, _h.Revit.UndoSteps);
        }

        [Fact]
        public void TheNumbersTheCustomerMeets_ArePinnedToTheProposedValues_ChangingThemNeedsTheOwnersApproval()
        {
            Assert.Equal(2, ToolLimits.MinRunSteps);
            Assert.Equal(40, ToolLimits.MaxRunSteps);
            Assert.Equal(TimeSpan.FromMinutes(8), ToolLimits.RunStepsTimeout);
            Assert.Equal(TimeSpan.FromSeconds(210), SafetyLimits.ApprovalAnswerTimeout);
            Assert.Equal(TimeSpan.FromSeconds(630), ToolLimits.ApprovalPauseBudget);
            Assert.Equal(TimeSpan.FromMinutes(20), ToolLimits.ClaudeToolTimeout);
            Assert.Equal(300, SafetyLimits.MaxPlanElements);
            Assert.Equal(50, SafetyLimits.ConfirmAboveElementCount);
        }

        // ----- 6. lượt chạy thử không để dấu vết -----

        [Fact]
        public void TheCountingPass_LeavesNoTrace_OneLogLine_AndTheTurnTotalIsCountedOnce()
        {
            int logBefore = _h.Log.Entries.Count;
            _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(Many(30), Many(1, 800000))); // 31 phần tử
            Assert.Equal(logBefore + 1, _h.Log.Entries.Count);
            Assert.Empty(_h.Confirmation.Asked);
            // Nếu lượt chạy thử bị cộng vào ngưỡng cộng dồn thì 62 + 19 > 50 đã hỏi từ lúc chạy riêng 19; đúng là 31 + 19 = 50, chưa quá.
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[" + string.Join(",", Enumerable.Range(0, 19).Select(k =>
                "{\"start\":[0," + (950000 + (k * 10)) + "],\"end\":[500," + (950000 + (k * 10)) + "]}")) + "]}");
            Assert.Empty(_h.Confirmation.Asked);
            _h.Ok(ToolNames.CreateWalls, "{\"level\":\"Level 1\",\"segments\":[{\"start\":[0,970000],\"end\":[500,970000]}]}"); // phần tử thứ 51 trong lượt
            Assert.Single(_h.Confirmation.Asked);
        }

        [Fact]
        public void TheCountingPass_StaysSilentOnProgressAfterwards_AndKeepsNoIdsReusedAsReferences()
        {
            var seen = new List<string>();
            _hub.Changed += info =>
            {
                if (info != null)
                {
                    lock (seen)
                    {
                        seen.Add(info.Label ?? string.Empty);
                    }
                }
            };

            JsonValue ok = _h.Ok(RunStepsTools.RunSteps, RunStepsTests.House());
            // id của cửa nằm trên tường mà bước thật tạo (không phải tường của lượt chạy thử): tường mà cửa tham chiếu có thật trong mô hình
            long host = _h.Revit.Elements.Single(e => e.Category == "Doors").HostId!.Value;
            Assert.Contains(_h.Revit.Elements, e => e.Id == host && e.Category == "Walls");
            Assert.Equal(host, ok["steps"][0]["ids"][0].AsInt64);
            Assert.Equal(1, _h.Log.Entries.Count(e => e.Tool == RunStepsTools.RunSteps));
        }

        private sealed class BlockingConfirmation : IUserConfirmation
        {
            public readonly ManualResetEventSlim Entered = new ManualResetEventSlim();
            public readonly ManualResetEventSlim Release = new ManualResetEventSlim();

            public bool Confirm(WriteIntent intent)
            {
                Entered.Set();
                Release.Wait(TimeSpan.FromSeconds(30));
                return true; // khách bấm Đồng ý, nhưng quá muộn
            }
        }

        [Fact]
        public async Task WhenTheWaiterGivesUp_TheLongRun_IsCancelledNotLeftToCommitBehindClaudesBack()
        {
            // Hạn chạy lệnh hết ngay khi lệnh tới hộp hỏi; hộp hỏi kẹt tới khi test thả. Lúc đó bên chờ đã trả "chưa rõ kết quả" cho Claude.
            using (var main = new FakeMainThread())
            {
                var revit = new FakeRevit { MainThread = main.Thread };
                var blocking = new BlockingConfirmation();
                // hạn chạy lệnh (từ 1 phút) "hết" ngay khi lệnh đã tới hộp hỏi
                var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20),
                    (t, ct) => t >= TimeSpan.FromMinutes(1) ? Task.Run(() => blocking.Entered.Wait(TimeSpan.FromSeconds(20))) : Task.Delay(t, ct));
                main.OnRaise = () => dispatcher.Drain(revit);
                var service = new ToolService(dispatcher, new ConfirmDestructiveGate(blocking), null, log: _h.Log, progress: _hub);
                string before = revit.Fingerprint();
                Task<McpToolResult> call = service.CallToolAsync(RunStepsTools.RunSteps, JsonParser.Parse(RunStepsTests.BigPlan(12, 6)), CancellationToken.None);
                Assert.True(blocking.Entered.Wait(TimeSpan.FromSeconds(20)));
                McpToolResult unknown = await call;
                Assert.True(unknown.IsError);
                Assert.Contains("outcome is unknown", unknown.Text);
                Assert.Equal(before, revit.Fingerprint());

                blocking.Release.Set(); // thẻ được bấm Đồng ý quá muộn: lệnh tới điểm kiểm kế tiếp thì phải hoàn tác, không commit
                McpToolResult later = await service.CallToolAsync(ToolNames.ListLevels, JsonParser.Parse("{}"), CancellationToken.None); // xếp sau lệnh kia: chạy khi nó đã xong
                Assert.False(later.IsError, later.Text);
                Assert.Equal(before, revit.Fingerprint());
                Assert.Equal(0, revit.AssimilatedGroups);
                Assert.Equal(0, revit.UndoSteps);
                Assert.Empty(revit.Committed);
            }
        }

        // ----- 7. đồng hồ đọc thẻ -----

        [Fact]
        public void TheClock_NeverSubtractsMoreThanTheBudget_AndOverlappingCardsCountOnce()
        {
            var capped = new CallWaitClock(TimeSpan.FromMilliseconds(100));
            using (CallWaitClock.Enter(capped))
            {
                using (CallWaitClock.Pause())
                {
                    Thread.Sleep(450);
                }
            }

            Assert.True(capped.EverPaused);
            Assert.True(capped.ActiveElapsed >= TimeSpan.FromMilliseconds(300), "chỉ được trừ tối đa 100 ms: " + capped.ActiveElapsed);

            var overlap = new CallWaitClock(TimeSpan.FromSeconds(30));
            using (CallWaitClock.Enter(overlap))
            {
                Thread.Sleep(150); // không dừng
                IDisposable a = CallWaitClock.Pause();
                Thread.Sleep(100);
                IDisposable b = CallWaitClock.Pause();
                Thread.Sleep(100);
                a.Dispose();
                a.Dispose(); // huỷ hai lần không trừ hai lần
                Thread.Sleep(100);
                b.Dispose();
                Thread.Sleep(150); // không dừng
            }

            Assert.False(overlap.IsPaused);
            Assert.True(overlap.ActiveElapsed >= TimeSpan.FromMilliseconds(250), "hai thẻ chồng nhau chỉ được trừ một lần: " + overlap.ActiveElapsed);
        }

        [Fact]
        public void APauseWithNoClock_IsHarmless_AndAClockIsPerThread()
        {
            using (CallWaitClock.Pause())
            {
            }

            var clock = new CallWaitClock(TimeSpan.FromSeconds(5));
            using (CallWaitClock.Enter(clock))
            {
                bool otherThreadPaused = false;
                var t = new Thread(() =>
                {
                    using (CallWaitClock.Pause())
                    {
                        otherThreadPaused = true;
                    }
                });
                t.Start();
                t.Join();
                Assert.True(otherThreadPaused);
                Assert.False(clock.EverPaused); // luồng khác không có đồng hồ này
            }

            using (CallWaitClock.Pause())
            {
            }

            Assert.False(clock.EverPaused); // ra khỏi phạm vi thì thôi
        }

        [Fact]
        public void ClaudeToolTimeout_IsDerivedFromTheConstants_NoLooseNumber_AndCoversTheLongestCallWithAllThreeCards()
        {
            TimeSpan longest = ToolLimits.BusyTimeout + ToolLimits.RunStepsTimeout + ToolLimits.ApprovalPauseBudget;
            Assert.True(longest < ToolLimits.ClaudeToolTimeout);
            Assert.Equal(TimeSpan.FromTicks(SafetyLimits.ApprovalAnswerTimeout.Ticks * 3), ToolLimits.ApprovalPauseBudget);
            string code = StaticSources.Of("AIchatREVIT.Tools.Core").Single(f => f.Rel == "src/AIchatREVIT.Tools.Core/ToolLimits.cs").Code;
            int at = code.IndexOf("ClaudeToolTimeout", StringComparison.Ordinal);
            string expr = code.Substring(at, code.IndexOf(';', at) - at);
            Assert.DoesNotMatch(@"\d", expr);
            Assert.Contains("RunStepsTimeout", expr);
            Assert.Contains("ApprovalPauseBudget", expr);
        }
    }
}
