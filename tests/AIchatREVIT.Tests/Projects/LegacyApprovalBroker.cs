// Bản nguyên văn ApprovalBroker ở commit 2f2f941 (trước TM3), chỉ đổi tên lớp: để test so hành vi cũ và mới. Không dùng trong sản phẩm.
using System;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// Đợt LV1 (chủ dự án dặn 11/12/2026: mọi thông báo của add-in nằm trong khung chat): người trung gian giữa cổng an toàn và khung
    /// chat. Thay <c>RevitConfirmation</c> và <c>RevitImageConsent</c> (hộp TaskDialog) bằng THẺ trong khung chat; luật của cổng không đổi.
    /// <list type="bullet">
    /// <item>Lệnh chờ câu trả lời (vẫn trong hạn <see cref="ToolLimits.FinishTimeout"/>); quá <see cref="SafetyLimits.ApprovalAnswerTimeout"/>
    /// thì thẻ biến mất và là "Không".</item>
    /// <item>Không có nơi hiện thẻ (chưa gắn, khung chat đóng mà không mở lại được, lỗi) thì là "Không": KHÔNG BAO GIỜ tự đồng ý.</item>
    /// <item>Mỗi lúc chỉ một thẻ: hai lệnh đồng thời xếp hàng, thẻ sau chờ thẻ trước.</item>
    /// <item>Không có tham số, cờ hay lệnh nào trả lời thay khách: câu trả lời chỉ đến từ nút trên thẻ (<see cref="IApprovalSurface"/>).</item>
    /// </list>
    /// </summary>
    internal sealed class LegacyApprovalBroker : IUserConfirmation, IImageConsent
    {
        private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1, 1);
        private readonly ThreadLocal<bool> _asking = new ThreadLocal<bool>();
        private readonly object _sync = new object();
        private readonly TimeSpan _timeout;
        private IApprovalSurface? _surface;
        private Func<bool>? _ensureVisible;
        private IApprovalWaiter _waiter;

        public LegacyApprovalBroker(TimeSpan? timeout = null, IApprovalWaiter? waiter = null)
        {
            _timeout = timeout ?? SafetyLimits.ApprovalAnswerTimeout;
            if (_timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            _waiter = waiter ?? new BlockingApprovalWaiter();
        }

        /// <summary>Gắn nơi hiện thẻ (khung chat) và cách mở khung chat nếu đang đóng (trả true khi khung đã hiện). Gọi null để gỡ.</summary>
        public void Attach(IApprovalSurface? surface, Func<bool>? ensureVisible)
        {
            lock (_sync)
            {
                _surface = surface;
                _ensureVisible = ensureVisible;
            }
        }

        /// <summary>Đổi cách chờ (add-in: bản bơm tin nhắn của luồng giao diện).</summary>
        public void UseWaiter(IApprovalWaiter waiter)
        {
            lock (_sync)
            {
                _waiter = waiter ?? throw new ArgumentNullException(nameof(waiter));
            }
        }

        /// <summary>Thẻ xác nhận cho lệnh ghi / xuất. True chỉ khi khách bấm "Đồng ý".</summary>
        public bool Confirm(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            ConfirmationText text = SafetyTexts.Confirmation(intent);
            var request = new ApprovalRequest(text.Title, text.Instruction, text.Content, text.Lines,
                new[] { SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo }, declineIndex: 1, showElementIds: intent.ElementIds);
            ApprovalResponse answer = Ask(request);
            return answer.Choice == 0;
        }

        /// <summary>Thẻ hỏi cho Claude xem ảnh view: ba nút và ô "Tắt hẳn" như hộp cũ. Mọi lỗi là "Không".</summary>
        public ImageConsentAnswer Ask(ImageConsentRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var card = new ApprovalRequest(
                ImageConsentTexts.Title,
                ImageConsentTexts.Instruction(request.ViewName, request.ImageCount),
                string.Empty, // 15/12/2026 (chủ dự án): bỏ dòng chữ nhỏ; thẻ chỉ còn câu hỏi và các nút
                new string[0],
                new[] { ImageConsentTexts.AllowThisTime, ImageConsentTexts.AllowUntilRevitCloses, ImageConsentTexts.Decline },
                declineIndex: 2,
                checkBoxText: ImageConsentTexts.TurnOffCheckBox);
            ApprovalResponse answer = Ask(card);
            if (answer.Choice < 0)
            {
                return ImageConsentAnswer.No; // hết giờ, huỷ, khung chat đóng: không gửi ảnh
            }

            if (answer.Checked)
            {
                return ImageConsentAnswer.TurnOff; // như hộp cũ: tích ô thì là tắt hẳn, bấm nút nào cũng vậy
            }

            switch (answer.Choice)
            {
                case 0:
                    return ImageConsentAnswer.ThisTime;
                case 1:
                    return ImageConsentAnswer.UntilRevitCloses;
                default:
                    return ImageConsentAnswer.No;
            }
        }

        /// <summary>
        /// Hiện thẻ và chờ. Mọi chuyện bất thường trả <see cref="ApprovalResponse.None"/> (= Không). Đợt LV1 (gộp bước): thời gian chờ khách
        /// (kể cả lúc xếp hàng sau thẻ khác) không tính vào hạn chờ lệnh (<see cref="CallWaitClock"/>, tối đa <see cref="ToolLimits.ApprovalPauseBudget"/>).
        /// </summary>
        public ApprovalResponse Ask(ApprovalRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            using (CallWaitClock.Pause())
            {
                return AskCore(request);
            }
        }

        private ApprovalResponse AskCore(ApprovalRequest request)
        {
            IApprovalSurface? surface;
            Func<bool>? ensureVisible;
            IApprovalWaiter waiter;
            lock (_sync)
            {
                surface = _surface;
                ensureVisible = _ensureVisible;
                waiter = _waiter;
            }

            if (surface == null)
            {
                return ApprovalResponse.None;
            }

            if (_asking.Value)
            {
                // Cùng luồng đang chờ một thẻ (cách chờ bơm tin nhắn có thể chạy một lệnh khác chen vào): chờ tiếp sẽ bế tắc tới hết giờ vì
                // thẻ đang mở không bấm được. Từ chối ngay, không hỏi.
                return ApprovalResponse.None;
            }

            bool entered = false;
            try
            {
                entered = _oneAtATime.Wait(_timeout);
                if (entered)
                {
                    _asking.Value = true;
                }

                if (!entered)
                {
                    return ApprovalResponse.None;
                }

                try
                {
                    if (ensureVisible != null && !ensureVisible())
                    {
                        return ApprovalResponse.None; // khung chat đóng và không mở lại được: từ chối an toàn
                    }
                }
                catch (Exception)
                {
                    return ApprovalResponse.None;
                }

                using (var cancel = new CancellationTokenSource())
                {
                    Task<ApprovalResponse>? answer;
                    try
                    {
                        answer = surface.Present(request, cancel.Token);
                    }
                    catch (Exception)
                    {
                        return ApprovalResponse.None;
                    }

                    if (answer == null)
                    {
                        return ApprovalResponse.None;
                    }

                    bool done;
                    try
                    {
                        done = waiter.Wait(answer, _timeout);
                    }
                    catch (Exception)
                    {
                        done = false;
                    }

                    if (!done)
                    {
                        try
                        {
                            cancel.Cancel(); // gỡ thẻ khỏi khung chat
                        }
                        catch (AggregateException)
                        {
                            // Lỗi trong hàm đăng ký huỷ của khung chat: câu trả lời vẫn là Không.
                        }

                        return ApprovalResponse.None;
                    }

                    try
                    {
                        ApprovalResponse result = answer.Result;
                        // Số nút ngoài tầm (khung chat lỗi) cũng là Không.
                        return result == null || result.Choice >= request.Choices.Count ? ApprovalResponse.None : result;
                    }
                    catch (Exception)
                    {
                        return ApprovalResponse.None;
                    }
                }
            }
            finally
            {
                if (entered)
                {
                    _asking.Value = false;
                    _oneAtATime.Release();
                }
            }
        }
    }
}
