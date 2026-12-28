using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Bên trả lời giả của giai đoạn 1.</summary>
    public sealed class EchoChatBackendTests
    {
        [Theory]
        [InlineData("")]
        [InlineData("một")]
        [InlineData("  hai   từ  ")]
        [InlineData("dòng 1\r\ndòng 2\n\n\tthụt vào")]
        public void SplitForStreaming_JoinsBackToOriginal(string text)
        {
            IReadOnlyList<string> pieces = EchoChatBackend.SplitForStreaming(text);
            Assert.Equal(text, string.Concat(pieces));
            Assert.DoesNotContain(string.Empty, pieces);
        }

        [Fact]
        public async Task Run_StreamsExactText()
        {
            var sink = new RecordingSink();
            var backend = new EchoChatBackend(EchoChatBackendOptions.Immediate);
            await backend.RunTurnAsync(new ChatTurnRequest("Vẽ tường dày 200 mm"), sink, CancellationToken.None);

            Assert.Equal("Vẽ tường dày 200 mm", string.Concat(sink.Text));
            Assert.True(sink.Text.Count > 1, "Phải hiện dần nhiều mảnh");
            Assert.NotEmpty(sink.Status);
        }

        [Fact]
        public async Task Run_StopsWhenCancelled()
        {
            var options = new EchoChatBackendOptions(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30));
            var backend = new EchoChatBackend(options);
            using (var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100)))
            {
                var watch = Stopwatch.StartNew();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => backend.RunTurnAsync(new ChatTurnRequest("x"), new RecordingSink(), cancellation.Token));
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
            }
        }

        [Fact]
        public void DefaultOptions_KeepLongAnswersUnderThreeSeconds()
        {
            EchoChatBackendOptions options = EchoChatBackendOptions.Default;
            Assert.True(options.FirstResponseDelay > TimeSpan.Zero, "Cần độ trễ để thử nút Dừng");
            Assert.True(options.MaxStreamingDuration <= TimeSpan.FromSeconds(3));
        }

        [Fact]
        public void ModeDescription_SaysNotConnected()
        {
            Assert.Contains("chưa nối bên trả lời thật", new EchoChatBackend().ModeDescription);
        }

        [Fact]
        public void Request_RejectsNull()
        {
            Assert.Throws<ArgumentNullException>(() => new ChatTurnRequest(null!));
        }

        private sealed class RecordingSink : IChatTurnSink
        {
            public List<string> Text { get; } = new List<string>();

            public List<string> Status { get; } = new List<string>();

            public void AppendText(string delta) => Text.Add(delta);

            public void ReportNotice(string text)
            {
            }

            public void ReportStatus(string status) => Status.Add(status);

            public void ReportCompleted(string summary)
            {
            }
        }
    }
}
