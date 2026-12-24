using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Báo cho <see cref="FileSwitchGate"/> file lúc bấm gửi của lượt sắp chạy, trước khi gửi gì đi (cùng chỗ với
    /// <see cref="PreviewChatBackend"/>). Báo lỗi thì lượt không chạy.
    /// </summary>
    public sealed class TurnDocumentChatBackend : IChatBackend
    {
        private readonly IChatBackend _inner;
        private readonly Action<TurnDocument?, CancellationToken> _startChatTurn;

        public TurnDocumentChatBackend(IChatBackend inner, Action<TurnDocument?, CancellationToken> startChatTurn)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _startChatTurn = startChatTurn ?? throw new ArgumentNullException(nameof(startChatTurn));
        }

        public string ModeDescription => _inner.ModeDescription;

        public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            _startChatTurn(request.Document as TurnDocument, cancellationToken);
            return _inner.RunTurnAsync(request, sink, cancellationToken);
        }

        public void ResetConversation() => _inner.ResetConversation();
    }
}
