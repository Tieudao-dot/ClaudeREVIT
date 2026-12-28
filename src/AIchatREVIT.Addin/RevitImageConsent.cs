using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt nâng cấp N6: luật ảnh view của phiên Revit (công tắc tắt hẳn, số ảnh mỗi lượt). Đợt LV1: câu hỏi "Claude muốn xem ảnh chụp view"
    /// là THẺ trong khung chat (<see cref="ApprovalBroker"/>, ba lựa chọn và ô "Tắt hẳn" như hộp thoại cũ; Không là mặc định, hết giờ
    /// hay khung chat đóng cũng là Không). Lời văn ở <see cref="ImageConsentTexts"/>.
    /// <para>
    /// Luật của cả phiên Revit (<see cref="Session"/>): McpHost truyền cho ToolService; khung chat báo lượt mới qua
    /// <see cref="CountImageTurns"/> (SafetyServices.Guard) để đếm số ảnh mỗi lượt.
    /// </para>
    /// </summary>
    internal sealed class RevitImageConsent
    {
        private static readonly object Sync = new object();
        private static ViewImagePolicy? _session;

        /// <summary>Luật ảnh view của phiên Revit này (dựng lười, dùng chung).</summary>
        public static ViewImagePolicy Session
        {
            get
            {
                lock (Sync)
                {
                    return _session ?? (_session = new ViewImagePolicy(SafetyServices.Approvals, SafetyServices.DataDirectory));
                }
            }
        }

        /// <summary>Bọc bên trả lời của khung chat: mỗi lượt chat mới thì số ảnh đếm lại từ 0.</summary>
        public static IChatBackend CountImageTurns(IChatBackend inner) => new ImageTurnBackend(inner ?? throw new ArgumentNullException(nameof(inner)), Session);

        /// <summary>Báo luật ảnh view lúc một lượt chat bắt đầu, rồi chạy lượt như thường.</summary>
        private sealed class ImageTurnBackend : IChatBackend
        {
            private readonly IChatBackend _inner;
            private readonly ViewImagePolicy _images;

            public ImageTurnBackend(IChatBackend inner, ViewImagePolicy images)
            {
                _inner = inner;
                _images = images;
            }

            public string ModeDescription => _inner.ModeDescription;

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                if (request?.ContinuesTurn != true) // lượt tự làm tiếp: số ảnh đếm tiếp
                {
                    _images.NewChatTurn();
                }

                return _inner.RunTurnAsync(request, sink, cancellationToken);
            }

            public void ResetConversation() => _inner.ResetConversation();
        }
    }
}
