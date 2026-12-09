using System;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.Revit.UI;
using AIchatREVIT.Agent;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Addin
{
    /// <summary>
    /// Đợt nâng cấp N6: hộp hỏi "Claude muốn xem ảnh chụp view" bằng TaskDialog của chính Revit (như hộp xác nhận xoá, theo giao
    /// diện sáng / tối của Revit). Ba lựa chọn: cho xem lần này, cho xem tới khi đóng Revit, Không (mặc định, để lỡ tay Enter cũng
    /// không gửi). Ô "Tắt hẳn" là công tắc tắt hẳn (ghi file cài đặt; tích ô thì là Không, bấm nút nào cũng vậy). Đóng hộp, hay
    /// không hiện được hộp, đều là Không. Lời văn ở <see cref="ImageConsentTexts"/>. Gọi trên luồng chính.
    /// <para>
    /// Luật của cả phiên Revit (<see cref="Session"/>): McpHost truyền cho ToolService; khung chat báo lượt mới qua
    /// <see cref="CountImageTurns"/> (SafetyServices.Guard) để đếm số ảnh mỗi lượt.
    /// </para>
    /// </summary>
    internal sealed class RevitImageConsent : IImageConsent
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
                    return _session ?? (_session = new ViewImagePolicy(new RevitImageConsent(), SafetyServices.DataDirectory));
                }
            }
        }

        /// <summary>Bọc bên trả lời của khung chat: mỗi lượt chat mới thì số ảnh đếm lại từ 0.</summary>
        public static IChatBackend CountImageTurns(IChatBackend inner) => new ImageTurnBackend(inner ?? throw new ArgumentNullException(nameof(inner)), Session);

        public ImageConsentAnswer Ask(ImageConsentRequest request)
        {
            try
            {
                using (var dialog = new TaskDialog(ImageConsentTexts.Title)
                {
                    MainInstruction = ImageConsentTexts.Instruction(request.ViewName),
                    MainContent = ImageConsentTexts.Content(request.PixelSize),
                    VerificationText = ImageConsentTexts.TurnOffCheckBox,
                    CommonButtons = TaskDialogCommonButtons.None,
                    AllowCancellation = true,
                    TitleAutoPrefix = false,
                })
                {
                    dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, ImageConsentTexts.AllowThisTime);
                    dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, ImageConsentTexts.AllowUntilRevitCloses);
                    dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, ImageConsentTexts.Decline);
                    dialog.DefaultButton = TaskDialogResult.CommandLink3;

                    TaskDialogResult result = dialog.Show();
                    if (dialog.WasVerificationChecked())
                    {
                        return ImageConsentAnswer.TurnOff;
                    }

                    switch (result)
                    {
                        case TaskDialogResult.CommandLink1:
                            return ImageConsentAnswer.ThisTime;
                        case TaskDialogResult.CommandLink2:
                            return ImageConsentAnswer.UntilRevitCloses;
                        default:
                            return ImageConsentAnswer.No;
                    }
                }
            }
            catch (Exception)
            {
                // Không hiện được hộp thoại thì coi như Không: không gửi ảnh khi chưa hỏi được.
                return ImageConsentAnswer.No;
            }
        }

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
                _images.NewChatTurn();
                return _inner.RunTurnAsync(request, sink, cancellationToken);
            }

            public void ResetConversation() => _inner.ResetConversation();
        }
    }
}
