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
    /// Đợt LV1: MỌI mẫu trong <see cref="WriteToolSamples"/> (lệnh ghi thêm sau này tự vào test này) dựng được thẻ xác nhận đúng, và "Không" trên thẻ
    /// chặn lệnh trước khi mở Transaction (mô hình không đổi); "Đồng ý" thì lệnh chạy một Transaction như trước. Cổng thử hỏi MỌI lệnh để
    /// thẻ của lệnh nào cũng được kiểm (cổng thật chỉ hỏi khi quá ngưỡng).
    /// </summary>
    public sealed class EverySampleThroughTheCardTests
    {
        private sealed class AlwaysAskGate : ISafetyGate
        {
            private readonly ApprovalBroker _broker;

            public AlwaysAskGate(ApprovalBroker broker)
            {
                _broker = broker;
            }

            public SafetyDecision Review(WriteIntent intent) =>
                _broker.Confirm(intent) ? SafetyDecision.Allow : SafetyDecision.Declined("declined on the card");
        }

        private static (FakeRevit Revit, Func<string, string, McpToolResult> Call, Action Dispose) Rig(ApprovalBroker broker)
        {
            var main = new FakeMainThread();
            var revit = new FakeRevit { MainThread = main.Thread };
            var dispatcher = new MainThreadDispatcher<IRevitBackend>(main, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(20));
            main.OnRaise = () => dispatcher.Drain(revit);
            var service = new ToolService(dispatcher, new AlwaysAskGate(broker));
            return (revit,
                (tool, json) => service.CallToolAsync(tool, JsonParser.Parse(json), CancellationToken.None).GetAwaiter().GetResult(),
                () =>
                {
                    dispatcher.Shutdown();
                    main.Dispose();
                });
        }

        [Fact]
        public void No_OnTheCard_BlocksEveryWriteTool_ModelUnchanged_AndEveryCardIsWellFormed()
        {
            var surface = ScriptedSurface.Answering(1);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(10));
            broker.Attach(surface, () => true);
            var (revit, call, dispose) = Rig(broker);
            try
            {
                Dictionary<string, string> samples = WriteToolSamples.Create(revit);
                string before = revit.Fingerprint();
                foreach (KeyValuePair<string, string> sample in samples)
                {
                    McpToolResult result = call(sample.Key, sample.Value);
                    Assert.True(result.IsError, sample.Key + " phải bị chặn khi khách bấm Không");
                    Assert.Contains("declined on the card", result.Text);
                }

                Assert.Equal(before, revit.Fingerprint());
                Assert.Empty(revit.Committed);
                Assert.Equal(samples.Count, surface.Requests.Count);
                foreach (ApprovalRequest card in surface.Requests)
                {
                    Assert.False(string.IsNullOrWhiteSpace(card.Instruction));
                    Assert.DoesNotContain('\n', card.Instruction); // câu hỏi chính đúng một dòng (tên do Claude đặt đã làm phẳng)
                    Assert.EndsWith("?", card.Content.TrimEnd());
                    Assert.Equal(new[] { "Đồng ý", "Không" }, card.Choices.ToArray());
                    Assert.Equal(1, card.DeclineIndex);
                }
            }
            finally
            {
                dispose();
            }
        }

        [Fact]
        public void Yes_OnTheCard_RunsEveryWriteTool_InOneTransaction()
        {
            var surface = ScriptedSurface.Answering(0);
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(10));
            broker.Attach(surface, () => true);
            var (revit, call, dispose) = Rig(broker);
            try
            {
                foreach (KeyValuePair<string, string> sample in WriteToolSamples.Create(revit))
                {
                    int committed = revit.Committed.Count;
                    McpToolResult result = call(sample.Key, sample.Value);
                    Assert.False(result.IsError, sample.Key + ": " + result.Text);
                    Assert.Equal(committed + 1, revit.Committed.Count);
                }
            }
            finally
            {
                dispose();
            }
        }
    }
}
