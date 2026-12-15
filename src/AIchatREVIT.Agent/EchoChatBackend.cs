using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Bên trả lời giả của giai đoạn 1 (từ giai đoạn 2 chỉ dùng cho test): lặp lại đúng câu người dùng gõ, hiện dần từng
    /// chữ, có độ trễ để thử nút Dừng.
    /// Giai đoạn 2 thay bằng lớp chạy Claude Code.
    /// </summary>
    public sealed class EchoChatBackend : IChatBackend
    {
        private readonly EchoChatBackendOptions _options;

        public EchoChatBackend()
            : this(EchoChatBackendOptions.Default)
        {
        }

        public EchoChatBackend(EchoChatBackendOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public string ModeDescription => "Chế độ thử: trả lời giả, lặp lại câu bạn gõ (chưa nối bên trả lời thật)";

        public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            sink.ReportStatus("Đang trả lời (trả lời giả)…");
            await DelayAsync(_options.FirstResponseDelay, cancellationToken).ConfigureAwait(false);

            IReadOnlyList<string> pieces = SplitForStreaming(request.Text);
            TimeSpan perPiece = PieceDelay(pieces.Count);
            foreach (string piece in pieces)
            {
                cancellationToken.ThrowIfCancellationRequested();
                sink.AppendText(piece);
                await DelayAsync(perPiece, cancellationToken).ConfigureAwait(false);
            }
        }

        public void ResetConversation()
        {
            // Trả lời giả không giữ ngữ cảnh.
        }

        /// <summary>
        /// Cắt chữ thành các mảnh "một từ kèm khoảng trắng phía sau", ghép lại đúng bằng chữ gốc.
        /// </summary>
        public static IReadOnlyList<string> SplitForStreaming(string text)
        {
            var pieces = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return pieces;
            }

            int start = 0;
            int i = 0;
            while (i < text.Length)
            {
                // Đi qua phần không phải khoảng trắng, rồi phần khoảng trắng theo sau: một mảnh.
                while (i < text.Length && !char.IsWhiteSpace(text[i]))
                {
                    i++;
                }

                while (i < text.Length && char.IsWhiteSpace(text[i]))
                {
                    i++;
                }

                pieces.Add(text.Substring(start, i - start));
                start = i;
            }

            return pieces;
        }

        private TimeSpan PieceDelay(int pieceCount)
        {
            if (pieceCount <= 0 || _options.PieceDelay <= TimeSpan.Zero)
            {
                return TimeSpan.Zero;
            }

            // Câu dài thì hiện nhanh hơn, để tổng thời gian không vượt MaxStreamingDuration.
            long capped = _options.MaxStreamingDuration.Ticks / pieceCount;
            return TimeSpan.FromTicks(Math.Min(_options.PieceDelay.Ticks, capped));
        }

        private static Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            return delay > TimeSpan.Zero ? Task.Delay(delay, cancellationToken) : Task.CompletedTask;
        }
    }

    /// <summary>Độ trễ của trả lời giả (số kỹ thuật cho chế độ thử, giai đoạn 2 bỏ).</summary>
    public sealed class EchoChatBackendOptions
    {
        /// <summary>Mặc định: chờ 0,6 giây rồi hiện dần, mỗi từ tối đa 0,05 giây, cả câu tối đa 3 giây.</summary>
        public static EchoChatBackendOptions Default { get; } = new EchoChatBackendOptions(
            TimeSpan.FromMilliseconds(600),
            TimeSpan.FromMilliseconds(50),
            TimeSpan.FromSeconds(3));

        /// <summary>Không trễ: dùng trong test.</summary>
        public static EchoChatBackendOptions Immediate { get; } = new EchoChatBackendOptions(TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);

        public EchoChatBackendOptions(TimeSpan firstResponseDelay, TimeSpan pieceDelay, TimeSpan maxStreamingDuration)
        {
            FirstResponseDelay = firstResponseDelay;
            PieceDelay = pieceDelay;
            MaxStreamingDuration = maxStreamingDuration;
        }

        public TimeSpan FirstResponseDelay { get; }

        public TimeSpan PieceDelay { get; }

        public TimeSpan MaxStreamingDuration { get; }
    }
}
