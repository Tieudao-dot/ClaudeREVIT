using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt cải thiện UX, nhóm D: lệnh ghi hàng loạt báo tiến độ và dừng được giữa chừng. Dừng = rollback nguyên Transaction của lệnh
    /// (mô hình về như trước lệnh), Claude nhận "người dùng đã huỷ" kèm số phần tử đã làm tới lúc huỷ. Chạy trên Revit giả trong bộ nhớ.
    /// </summary>
    public sealed class ToolProgressTests : IDisposable
    {
        /// <summary>
        /// Các lệnh có vòng lặp theo phần tử và báo tiến độ (qua <see cref="ToolContext.Steps{TItem,TResult}(IEnumerable{TItem},Func{TItem,TResult})"/>).
        /// Lệnh khác (một lần gọi Revit cho cả danh sách: dời, sao chép, xoá, xoay, lật, đổi loại, xuất file; hay một phần tử: sàn, mái,
        /// cầu thang…) không báo tiến độ: xem docs/ban-giao/ux-tien-do.md.
        /// </summary>
        private static readonly string[] ReportingTools =
        {
            ToolNames.CreateGrids, ToolNames.CreateWalls, ToolNames.PlaceColumns, ToolNames.PlaceDoorWindow, ToolNames.PlaceFamilyInstance,
            ToolNames.SetParameter, "create_curtain_walls", "create_dimensions", "tag_elements", "create_rooms", "create_openings", "create_sheets",
            "place_hosted_families", "create_beams", "renumber_elements", "set_parameters_by_filter", "create_views", RunStepsTools.RunSteps,
            "create_room_layout", "place_openings_by_room", "create_ceiling",
        };

        private readonly ToolProgressHub _hub = new ToolProgressHub();
        private readonly ToolHarness _h;

        public ToolProgressTests()
        {
            _h = new ToolHarness(progress: _hub);
        }

        public void Dispose() => _h.Dispose();

        private string Fingerprint()
        {
            string value = string.Empty;
            _h.Main.RunAndWait(() => value = _h.Revit.Fingerprint());
            return value;
        }

        private Dictionary<string, string> Samples()
        {
            Dictionary<string, string> samples = null!;
            _h.Main.RunAndWait(() => samples = WriteToolSamples.Create(_h.Revit));
            return samples;
        }

        private static string WallsJson(int count)
        {
            var sb = new StringBuilder("{\"level\":\"Level 1\",\"segments\":[");
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                int y = 10000 + (i * 1000);
                sb.Append("{\"start\":{\"x_mm\":0,\"y_mm\":").Append(y).Append("},\"end\":{\"x_mm\":4000,\"y_mm\":").Append(y).Append("}}");
            }

            return sb.Append("]}").ToString();
        }

        [Fact]
        public void LongCommand_ReportsDoneOverTotal_ThenClears_AndNothingStaysActive()
        {
            var seen = new List<ToolProgressInfo?>();
            _hub.Changed += seen.Add;

            McpToolResult result = _h.Call(ToolNames.CreateWalls, WallsJson(15));

            Assert.False(result.IsError, result.Text);
            Assert.Equal(15, JsonParser.Parse(result.Text)["created"].AsInt64 ?? JsonParser.Parse(result.Text)["walls"].Items.Count());
            Assert.Null(seen.Last()); // lệnh kết thúc
            List<ToolProgressInfo> reports = seen.Where(i => i != null).Select(i => i!).ToList();
            Assert.Equal(16, reports.Count); // đầu lệnh (0/15) rồi trước mỗi phần tử 0..14 — 1 + 15
            Assert.All(reports, r => Assert.Equal(15, r.Total));
            Assert.All(reports, r => Assert.Equal(ToolNames.CreateWalls, r.Tool));
            Assert.Equal(Enumerable.Range(0, 15).Prepend(0).ToArray(), reports.Select(r => r.Done).ToArray());
            Assert.All(reports, r => Assert.True(r.IsLong));
            Assert.False(_hub.IsActive);
        }

        [Fact]
        public void ShortCommand_IsReportedButNotMarkedLong_SoTheChatShowsNothing()
        {
            var seen = new List<ToolProgressInfo?>();
            _hub.Changed += seen.Add;
            Assert.False(_h.Call(ToolNames.CreateWalls, WallsJson(ToolLimits.ProgressMinElements - 1)).IsError);
            Assert.All(seen.Where(i => i != null), i => Assert.False(i!.IsLong));
            Assert.True(ToolLimits.ProgressMinElements == 10);
            Assert.True(new ToolProgressInfo("x", 0, ToolLimits.ProgressMinElements).IsLong);
        }

        [Fact]
        public void Cancel_MidWay_RollsBackTheWholeCommand_AndTellsClaudeHowFarItGot()
        {
            string before = Fingerprint();
            _hub.Changed += info =>
            {
                if (info != null && info.Done == 5)
                {
                    Assert.True(_hub.RequestCancel());
                }
            };

            McpToolResult result = _h.Call(ToolNames.CreateWalls, WallsJson(15));

            Assert.True(result.IsError);
            Assert.Contains("người dùng đã huỷ", result.Text);
            Assert.Contains("after 5 of 15 elements", result.Text);
            Assert.Contains("rolled back", result.Text);
            Assert.Contains("nothing was changed", result.Text);
            Assert.Equal(before, Fingerprint()); // mô hình như cũ, không còn bức tường nào
            Assert.Empty(_h.Revit.Committed);
            Assert.Single(_h.Revit.RolledBack);
            Assert.Equal(CommandOutcome.CancelledByUser, _h.Log.Last.Outcome);
            Assert.False(_hub.IsActive);
            Assert.Empty(_h.Revit.WrongThreadCalls);

            // Yêu cầu huỷ không "để dành": lệnh kế tiếp chạy bình thường.
            Assert.False(_hub.RequestCancel());
            McpToolResult again = _h.Call(ToolNames.CreateWalls, WallsJson(3));
            Assert.False(again.IsError, again.Text);
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void Cancel_WhenNothingRuns_DoesNothing()
        {
            Assert.False(_hub.RequestCancel());
            Assert.False(_h.Call(ToolNames.CreateWalls, WallsJson(2)).IsError);
        }

        [Fact]
        public void EveryCommandThatReportsProgress_CanBeCancelledBeforeItsFirstElement_ModelUnchanged()
        {
            Dictionary<string, string> samples = Samples();
            var reporting = new HashSet<string>(StringComparer.Ordinal);
            var cancelFirst = new List<string>();

            // Vòng 1: không huỷ, xem lệnh nào báo tiến độ.
            foreach (KeyValuePair<string, string> sample in samples)
            {
                string tool = sample.Key;
                bool reported = false;
                Action<ToolProgressInfo?> listener = info => reported |= info != null;
                _hub.Changed += listener;
                try
                {
                    _h.NewTurn();
                    _h.Call(tool, sample.Value); // kết quả không quan trọng ở đây
                }
                finally
                {
                    _hub.Changed -= listener;
                }

                if (reported)
                {
                    reporting.Add(tool);
                }
            }

            Assert.Equal(ReportingTools.OrderBy(n => n, StringComparer.Ordinal).ToArray(), reporting.OrderBy(n => n, StringComparer.Ordinal).ToArray());

            // Vòng 2: dựng lại mô hình sạch cho từng lệnh, huỷ ngay lúc lệnh báo bắt đầu: rollback, không đổi gì.
            foreach (string tool in ReportingTools)
            {
                using (var h = new ToolHarness(progress: new ToolProgressHub()))
                {
                    Dictionary<string, string> fresh = null!;
                    h.Main.RunAndWait(() => fresh = WriteToolSamples.Create(h.Revit));
                    string before = string.Empty;
                    h.Main.RunAndWait(() => before = h.Revit.Fingerprint());
                    h.Progress!.Changed += info =>
                    {
                        if (info != null)
                        {
                            h.Progress.RequestCancel();
                        }
                    };

                    McpToolResult result = h.Call(tool, fresh[tool]);

                    Assert.True(result.IsError, tool + ": " + result.Text);
                    Assert.Contains("người dùng đã huỷ", result.Text);
                    Assert.Contains("after 0 of ", result.Text);
                    string after = string.Empty;
                    h.Main.RunAndWait(() => after = h.Revit.Fingerprint());
                    Assert.Equal(before, after);
                    Assert.Empty(h.Revit.Committed);
                    Assert.Equal(CommandOutcome.CancelledByUser, h.Log.Last.Outcome);
                    cancelFirst.Add(tool);
                }
            }

            Assert.Equal(ReportingTools.Length, cancelFirst.Count);
        }

        [Fact]
        public void CancelMidWay_InAnEditCommand_UndoesTheFirstChanges()
        {
            // set_parameter: sửa 12 thông số, huỷ sau 4: không thông số nào đổi.
            string before = Fingerprint();
            JsonValue walls = _h.Ok(ToolNames.CreateWalls, WallsJson(12));
            var ids = walls["walls"].Items.Select(w => w["id"].AsInt64!.Value).ToList();
            string afterCreate = Fingerprint();
            Assert.NotEqual(before, afterCreate);
            string changes = string.Join(",", ids.Select(id => "{\"element_id\":" + id + ",\"parameter\":\"Comments\",\"value\":\"x\"}"));
            _hub.Changed += info =>
            {
                if (info != null && info.Done == 4)
                {
                    _hub.RequestCancel();
                }
            };

            McpToolResult result = _h.Call(ToolNames.SetParameter, "{\"changes\":[" + changes + "]}");
            Assert.True(result.IsError, result.Text);
            Assert.Contains("after 4 of 12 elements", result.Text);
            Assert.Equal(afterCreate, Fingerprint());
        }

        [Fact]
        public void TheSafetyGate_StillRunsFirst_ACancelNeverSkipsConfirmation()
        {
            // Lệnh xoá không báo tiến độ và vẫn hỏi như cũ; huỷ không phải đường lách.
            JsonValue walls = _h.Ok(ToolNames.CreateWalls, WallsJson(2));
            long id = walls["walls"].Items.First()["id"].AsInt64!.Value;
            _h.Confirmation.Answer = false;
            McpToolResult declined = _h.Call(ToolNames.DeleteElements, "{\"element_ids\":[" + id + "]}");
            Assert.True(declined.IsError);
            Assert.Single(_h.Confirmation.Asked);
        }

        [Fact]
        public void WithoutAHub_NothingChanges_CommandsRunLikeBefore()
        {
            using (var plain = new ToolHarness())
            {
                McpToolResult result = plain.Call(ToolNames.CreateWalls, WallsJson(15));
                Assert.False(result.IsError, result.Text);
                Assert.Single(plain.Revit.Committed);
            }
        }

        [Fact]
        public void Steps_OutsideAToolService_NeverCancels()
        {
            var context = new ToolContext(new FakeRevit(), new ConfirmDestructiveGate(new FakeConfirmation()));
            List<int> results = context.Steps(new[] { 1, 2, 3 }, x => x * 2);
            Assert.Equal(new[] { 2, 4, 6 }, results.ToArray());
            Assert.Equal(new[] { 0, 1, 2 }, context.Steps(new[] { "a", "b", "c" }, (x, i) => i).ToArray());
        }
    }
}
