using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Chế độ "Tự động": nơi DUY NHẤT bật công tắc <see cref="AutoTurn"/>, theo <see cref="ChatTurnRequest.Auto"/> và chỉ trong lúc lượt
    /// chạy; gắn lời dặn (tiếng Anh, khách không thấy, không vào lịch sử) vào cuối lời gửi. Lượt thường đầu tiên sau một lượt tự động gắn
    /// một câu báo đã tắt, vì cuộc trò chuyện còn nhớ lời dặn cũ. Chưa từng tick thì lời gửi giữ nguyên từng ký tự.
    /// </summary>
    public sealed class AutoChatBackend : IChatBackend
    {
        /// <summary>Lời dặn của lượt tự động.</summary>
        public const string AutomaticNote =
            "\n\n[AIchatREVIT automatic mode: the user ticked \"Tự động\" for this message. Do the whole task without asking them anything. "
            + "Choose the most suitable option yourself (types, sizes, heights, layout, method) and call mcp__aichatrevit__record_choice once "
            + "for each choice. Do not call ask_user and do not end your reply with a question. In this mode the add-in approves its own "
            + "confirmations for the user (deleting, changing or creating many elements, exporting, reading project files, sending view images), "
            + "even where a tool description says the user is asked. Nobody checks before the change happens: be careful, read first, delete or "
            + "change only what the task asks for. If something cannot be decided or done, or is refused, do not work around it: do the rest "
            + "and say so. End with a short report of what you created, changed and deleted.]";

        /// <summary>Câu báo ở lượt thường đầu tiên sau một lượt tự động.</summary>
        public const string OffNote =
            "\n\n[AIchatREVIT: automatic mode is now off. The add-in's confirmations are answered by the user again; ask the user when a choice is theirs.]";

        private readonly IChatBackend _inner;
        private readonly AutoTurn _turn;
        private volatile bool _lastWasAuto;

        public AutoChatBackend(IChatBackend inner, AutoTurn turn)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
        }

        public string ModeDescription => _inner.ModeDescription;

        public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            bool auto = request.Auto;
            if (auto)
            {
                request = request.WithText(request.Text + AutomaticNote);
            }
            else if (_lastWasAuto)
            {
                request = request.WithText(request.Text + OffNote);
            }

            _lastWasAuto = auto;
            using (_turn.StartChatTurn(auto, cancellationToken))
            {
                await _inner.RunTurnAsync(request, sink, cancellationToken).ConfigureAwait(false);
            }
        }

        public void ResetConversation()
        {
            _lastWasAuto = false; // cuộc trò chuyện mới không nhớ lời dặn cũ
            _inner.ResetConversation();
        }
    }
}
