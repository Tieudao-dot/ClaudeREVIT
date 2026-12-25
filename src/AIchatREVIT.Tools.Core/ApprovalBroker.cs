using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Điều một thẻ xác nhận trong khung chat cần nói và các nút của nó (đợt LV1).</summary>
    public sealed class ApprovalRequest
    {
        public ApprovalRequest(string title, string instruction, string content, IReadOnlyList<string> lines, IReadOnlyList<string> choices, int declineIndex,
            string? checkBoxText = null, string? hint = null, bool isNotice = false, IReadOnlyList<long>? showElementIds = null,
            bool inChatPane = false, bool isQuestion = false, AutoApproval? automatic = null)
        {
            if (choices == null || choices.Count == 0)
            {
                throw new ArgumentException("A card needs at least one button.", nameof(choices));
            }

            if (declineIndex < 0 || declineIndex >= choices.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(declineIndex));
            }

            Title = title ?? string.Empty;
            Instruction = instruction ?? string.Empty;
            Content = content ?? string.Empty;
            Lines = lines ?? new string[0];
            Choices = choices;
            DeclineIndex = declineIndex;
            CheckBoxText = checkBoxText;
            Hint = hint;
            IsNotice = isNotice;
            ShowElementIds = showElementIds ?? new long[0];
            InChatPane = inChatPane;
            IsQuestion = isQuestion;
            if (automatic != null && (automatic.Choice < 0 || automatic.Choice >= choices.Count || automatic.Choice == declineIndex))
            {
                throw new ArgumentOutOfRangeException(nameof(automatic));
            }

            Automatic = automatic;
        }

        /// <summary>
        /// Thẻ này tự đồng ý được ở lượt "Tự động" (và đồng ý là nút nào). Mặc định null: KHÔNG, luôn hỏi khách (thẻ đổi file, câu hỏi,
        /// thông báo, hoàn tác…).
        /// </summary>
        public AutoApproval? Automatic { get; }

        /// <summary>
        /// Câu hỏi của trợ lý (<c>ask_user</c>): trả lời nó không cấp quyền gì. Thẻ của cổng xếp sau câu hỏi này thì
        /// hạn trả lời của nó chỉ tính từ khi câu hỏi xong, không trôi trong lúc khách chưa thấy thẻ (<see cref="IApprovalQuestions"/>).
        /// </summary>
        public bool IsQuestion { get; }

        /// <summary>
        /// Thẻ này hiện trong khung chat chứ không ở cửa sổ thẻ (feedback F1 chỉ chuyển thẻ hỏi và thông báo). Chỉ thẻ hoàn tác đặt: nó ở
        /// nguyên chỗ cũ, ngay trên ô nhập. Không đổi gì về việc ai trả lời được thẻ.
        /// </summary>
        public bool InChatPane { get; }

        /// <summary>
        /// Đợt UX 2 (U3): id các phần tử CÓ SẴN mà lệnh sẽ sửa / xoá, để thẻ có nút "Cho tôi xem" (chọn và phóng tới trong Revit, không ghi
        /// mô hình). Rỗng thì thẻ không có nút. Chỉ để xem: không ảnh hưởng gì tới việc cổng hỏi hay cho qua.
        /// </summary>
        public IReadOnlyList<long> ShowElementIds { get; }

        /// <summary>
        /// Thẻ chỉ báo tin (một nút "Đóng", không chờ ai). Thẻ hỏi (của lệnh Claude, của cổng, hoàn tác…) luôn đứng trước thẻ báo tin trong hàng
        /// đợi và chen lên thẻ báo tin đang hiện (thẻ báo tin hiện lại sau), vì thẻ báo tin không có hạn giờ còn thẻ hỏi thì có (bước gộp LV1).
        /// </summary>
        public bool IsNotice { get; }

        public string Title { get; }

        public string Instruction { get; }

        public string Content { get; }

        /// <summary>Danh sách kế hoạch (mỗi dòng một mục), hoặc rỗng.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>Chữ các nút, theo thứ tự hiện.</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>Nút "Không" (mặc định): thẻ bị đóng, hết giờ hay bị huỷ cũng tính là nút này.</summary>
        public int DeclineIndex { get; }

        /// <summary>Chữ của ô tích kèm theo (vd "Tắt hẳn"), hoặc null.</summary>
        public string? CheckBoxText { get; }

        /// <summary>Dòng nhắc dưới các nút của thẻ (đợt LV1-HT: thẻ hoàn tác nhắc khác thẻ của cổng); null thì dùng dòng nhắc mặc định của khung chat.</summary>
        public string? Hint { get; }
    }

    /// <summary>Câu trả lời của khách trên thẻ. <see cref="Choice"/> = -1 khi không có lựa chọn (hết giờ, huỷ, khung chat đóng).</summary>
    public sealed class ApprovalResponse
    {
        public ApprovalResponse(int choice, bool isChecked)
            : this(choice, isChecked, CardEnd.Unknown)
        {
        }

        public ApprovalResponse(int choice, bool isChecked, CardEnd end)
        {
            Choice = choice;
            Checked = isChecked;
            End = end;
        }

        /// <summary>Thẻ kết thúc mà không nút nào được chọn.</summary>
        public static ApprovalResponse Ended(CardEnd end) => new ApprovalResponse(-1, false, end);

        /// <summary>Vì sao thẻ kết thúc (nhật ký và câu báo trợ lý). Không quyết định việc đồng ý: chỉ <see cref="Choice"/> làm việc đó.</summary>
        public CardEnd End { get; }

        /// <summary>Không ai bấm gì: luôn coi như "Không".</summary>
        public static ApprovalResponse None { get; } = new ApprovalResponse(-1, false);

        public int Choice { get; }

        public bool Checked { get; }
    }

    /// <summary>
    /// Nơi hiện thẻ xác nhận: khung chat (<c>ApprovalCardViewModel</c>). Gọi được từ luồng bất kỳ. Chỉ khách bấm nút trên thẻ mới
    /// hoàn tất được câu trả lời: không có lệnh MCP, skill hay tham số nào chạm tới nơi này.
    /// </summary>
    public interface IApprovalSurface
    {
        /// <summary>
        /// Hiện thẻ. Trả công việc hoàn tất khi khách bấm một nút; huỷ <paramref name="cancel"/> (hết giờ) thì thẻ biến mất và công việc
        /// hoàn tất với <see cref="ApprovalResponse.None"/>. Trả null nếu không hiện được (khung chat đã đóng).
        /// </summary>
        Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel);
    }

    /// <summary>
    /// Nơi hiện thẻ đếm số lần "gạt mọi thẻ" (Dừng, cuộc trò chuyện mới, khung chat đóng): câu hỏi còn đang xếp hàng sau thẻ khác lúc đó
    /// chưa nằm trên khung chat nên không bị gạt cùng, phải tự là "Không" khi tới lượt.
    /// </summary>
    public interface IApprovalDismissals
    {
        int DeclinedAllCount { get; }
    }

    /// <summary>Nơi hiện thẻ cho biết nó đã đóng hẳn (khác với khách bấm Dừng).</summary>
    public interface IApprovalClosure
    {
        bool IsClosed { get; }
    }

    /// <summary>
    /// Nơi hiện thẻ cũng hiện câu hỏi của trợ lý (không đi qua <see cref="ApprovalBroker"/>): cổng cần biết khi nào các câu hỏi đó xong.
    /// </summary>
    public interface IApprovalQuestions
    {
        /// <summary>Công việc xong khi mọi câu hỏi đang hiện hoặc đang chờ lúc gọi đã xong; null nếu không có câu nào.</summary>
        Task? PendingQuestions();
    }

    /// <summary>
    /// Cách chờ câu trả lời trên luồng đang chạy lệnh. Luồng chính của Revit cũng là luồng giao diện của khung chat nên không được chặn
    /// cứng: add-in cài bản bơm tin nhắn (<c>DispatcherFrame</c>); mặc định (test, luồng nền) chặn luồng tới khi xong hoặc hết giờ.
    /// </summary>
    public interface IApprovalWaiter
    {
        /// <summary>Chờ <paramref name="task"/> xong, tối đa <paramref name="timeout"/>. True nếu đã xong.</summary>
        bool Wait(Task task, TimeSpan timeout);
    }

    /// <summary>Chờ bằng cách chặn luồng gọi (dùng khi luồng gọi không phải luồng giao diện).</summary>
    public sealed class BlockingApprovalWaiter : IApprovalWaiter
    {
        public bool Wait(Task task, TimeSpan timeout)
        {
            try
            {
                return task.Wait(timeout);
            }
            catch (AggregateException)
            {
                return task.IsCompleted;
            }
        }
    }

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
    public sealed class ApprovalBroker : IUserConfirmation, IImageConsent, IFileSwitchConfirmation
    {
        private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1, 1);
        private readonly ThreadLocal<bool> _asking = new ThreadLocal<bool>();
        private readonly object _sync = new object();
        private readonly TimeSpan _timeout;
        private IApprovalSurface? _surface;
        private Func<bool>? _ensureVisible;
        private Func<CardEnd>? _whyNotVisible;
        private IApprovalWaiter _waiter;

        public ApprovalBroker(TimeSpan? timeout = null, IApprovalWaiter? waiter = null, AutoTurn? auto = null)
        {
            Auto = auto;
            _timeout = timeout ?? SafetyLimits.ApprovalAnswerTimeout;
            if (_timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            _waiter = waiter ?? new BlockingApprovalWaiter();
        }

        /// <summary>Công tắc của chế độ "Tự động"; null = không bao giờ tự đồng ý. Chỉ đặt lúc dựng.</summary>
        internal AutoTurn? Auto { get; }

        /// <summary>Đếm lần "chưa hỏi được" liên tiếp, dùng chung cho mọi nơi hỏi qua broker này.</summary>
        public CardMissMemory Misses { get; } = new CardMissMemory();

        /// <summary>Gắn nơi hiện thẻ (khung chat) và cách mở khung chat nếu đang đóng (trả true khi khung đã hiện). Gọi null để gỡ.</summary>
        /// <param name="whyNotVisible">Hỏi ngay sau khi <paramref name="ensureVisible"/> trả false: lý do, chỉ để ghi nhật ký.</param>
        public void Attach(IApprovalSurface? surface, Func<bool>? ensureVisible, Func<CardEnd>? whyNotVisible = null)
        {
            lock (_sync)
            {
                _surface = surface;
                _ensureVisible = ensureVisible;
                _whyNotVisible = whyNotVisible;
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
                new[] { SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo }, declineIndex: 1, showElementIds: intent.ElementIds, automatic: AutomaticFor(intent));
            ApprovalResponse answer = Ask(request);
            return answer.Choice == 0;
        }

        /// <summary>Loại thẻ của cổng khi tự đồng ý (mã nhật ký và dòng báo cáo). Theo đúng thứ tự xét của thẻ.</summary>
        private static AutoApproval AutomaticFor(WriteIntent intent)
        {
            CardEnd kind = intent.Destructive ? CardEnd.AutoApprovedDelete
                : intent.IsProjectData ? CardEnd.AutoApprovedProjectData
                : intent.IrreversibleWarning != null ? CardEnd.AutoApprovedIrreversible
                : intent.Plan != null ? CardEnd.AutoApprovedPlan
                : intent.IsExport ? CardEnd.AutoApprovedExport
                : intent.ElementCount > SafetyLimits.ConfirmAboveElementCount || intent.ElementCount < 0 ? CardEnd.AutoApprovedManyElements
                : CardEnd.AutoApprovedTurnTotal;
            int count = kind == CardEnd.AutoApprovedExport ? intent.ExportItems : kind == CardEnd.AutoApprovedPlan ? intent.Plan!.Total : intent.ElementCount;
            return new AutoApproval(kind, 0, OneLineText.Flatten(intent.Summary), count);
        }

        /// <summary>Thẻ "ghi vào file này?" khi khách đổi file sau khi gửi tin. True chỉ khi khách bấm "Ghi vào file này".</summary>
        public bool ConfirmFileSwitch(string? currentTitle, string? sentTitle, CancellationToken stop = default)
        {
            var request = new ApprovalRequest(SafetyTexts.DialogTitle, FileSwitchTexts.Switched(currentTitle), FileSwitchTexts.Content(sentTitle),
                new string[0], new[] { FileSwitchTexts.Yes, FileSwitchTexts.No }, declineIndex: 1);
            return Ask(request, cancel: stop).Choice == 0;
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
                checkBoxText: ImageConsentTexts.TurnOffCheckBox,
                automatic: new AutoApproval(CardEnd.AutoApprovedViewImage, 0, OneLineText.Flatten(request.ViewName), request.ImageCount)); // "lần này"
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
        /// <param name="ensureVisibleOverride">
        /// Thay cách kiểm khung chat đã gắn, cho câu hỏi đến từ luồng nền (đọc thư mục dự án): ở đó không mở lại được khung chat bằng
        /// Revit API. Null là dùng cách đã gắn.
        /// </param>
        /// <param name="cancel">Huỷ (Dừng lượt, đổi file) thì thẻ bị gỡ và là "Không".</param>
        public ApprovalResponse Ask(ApprovalRequest request, Func<bool>? ensureVisibleOverride = null, CancellationToken cancel = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            // Lượt "Tự động": CHỖ DUY NHẤT add-in tự đồng ý. Chỉ thẻ được đánh dấu, chỉ khi lượt tự động đang chạy và chưa Dừng.
            AutoApproval? automatic = request.Automatic;
            if (automatic != null && Auto != null && Auto.TryApprove(automatic, cancel))
            {
                CardTrace.Record(automatic.Kind);
                return new ApprovalResponse(automatic.Choice, false, automatic.Kind);
            }

            using (CallWaitClock.Pause())
            {
                ApprovalResponse response = AskCore(request, ensureVisibleOverride, cancel);
                CardTrace.Record(response.End);
                return response;
            }
        }

        private ApprovalResponse AskCore(ApprovalRequest request, Func<bool>? ensureVisibleOverride, CancellationToken stop)
        {
            IApprovalSurface? surface;
            Func<bool>? ensureVisible;
            IApprovalWaiter waiter;
            Func<CardEnd>? whyNotVisible;
            lock (_sync)
            {
                whyNotVisible = _whyNotVisible;
                surface = _surface;
                ensureVisible = _ensureVisible;
                waiter = _waiter;
            }

            if (ensureVisibleOverride != null)
            {
                ensureVisible = ensureVisibleOverride;
                whyNotVisible = null;
            }

            if (surface == null)
            {
                return ApprovalResponse.Ended(CardEnd.NoSurface);
            }

            if (stop.IsCancellationRequested)
            {
                return ApprovalResponse.Ended(CardEnd.Cancelled);
            }

            if (_asking.Value)
            {
                // Cùng luồng đang chờ một thẻ (cách chờ bơm tin nhắn có thể chạy một lệnh khác chen vào): chờ tiếp sẽ bế tắc tới hết giờ vì
                // thẻ đang mở không bấm được. Từ chối ngay, không hỏi.
                return ApprovalResponse.Ended(CardEnd.NestedAsk);
            }

            bool entered = false;
            int declinedAll = (surface as IApprovalDismissals)?.DeclinedAllCount ?? 0;
            try
            {
                _asking.Value = true;
                entered = WaitForTurn(waiter, stop);
                if (!entered)
                {
                    return ApprovalResponse.Ended(stop.IsCancellationRequested ? CardEnd.Cancelled : CardEnd.TurnWaitFailed);
                }

                try
                {
                    if (ensureVisible != null && !ensureVisible())
                    {
                        // Khung chat đóng và không mở lại được: từ chối an toàn. Lý do hỏi thêm chỉ nhận loại "chưa hỏi được".
                        CardEnd why = whyNotVisible?.Invoke() ?? CardEnd.PaneNotShown;
                        return ApprovalResponse.Ended(CardEnds.CouldNotAsk(why) ? why : CardEnd.PaneNotShown);
                    }
                }
                catch (Exception)
                {
                    return ApprovalResponse.Ended(CardEnd.PaneCheckFailed);
                }

                if (((surface as IApprovalDismissals)?.DeclinedAllCount ?? 0) != declinedAll)
                {
                    return ApprovalResponse.Ended(Dismissed(surface)); // khách đã Dừng trong lúc câu hỏi này còn xếp hàng
                }

                using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    // Câu hỏi của trợ lý đang chiếm chỗ hiện thẻ thì thẻ này xếp sau nó: hạn trả lời chỉ tính từ khi câu hỏi xong.
                    // Lấy trước khi đưa thẻ lên, nên câu hỏi đến sau (đứng sau thẻ này) không kéo dài gì.
                    Task? questions = (surface as IApprovalQuestions)?.PendingQuestions();
                    Task<ApprovalResponse>? answer;
                    try
                    {
                        answer = surface.Present(request, cancel.Token);
                    }
                    catch (Exception)
                    {
                        return ApprovalResponse.Ended(CardEnd.PresentFailed);
                    }

                    if (answer == null)
                    {
                        return ApprovalResponse.Ended((surface as IApprovalClosure)?.IsClosed == true ? CardEnd.SurfaceClosed : CardEnd.PresentFailed);
                    }

                    // Dừng có thể rơi vào khe giữa lần kiểm ở trên và Present. DeclineAll tăng bộ đếm trước khi chụp hàng đợi: thẻ hoặc đã
                    // nằm trong hàng bị chụp, hoặc ở đây thấy số mới. Số đã đổi thì không chờ: gỡ thẻ và là Không, kể cả khi vừa có người bấm.
                    bool stoppedMeanwhile = ((surface as IApprovalDismissals)?.DeclinedAllCount ?? 0) != declinedAll;
                    bool done = false;
                    bool waiterFailed = false;
                    var waited = Stopwatch.StartNew();
                    try
                    {
                        if (!stoppedMeanwhile)
                        {
                            if (questions != null)
                            {
                                // Câu hỏi có hạn riêng nên không chờ vô hạn; Dừng hay huỷ thì thẻ này được trả lời "Không" ngay.
                                waiter.Wait(Task.WhenAny(answer, questions), _timeout);
                            }

                            done = waiter.Wait(answer, _timeout);
                        }
                    }
                    catch (Exception)
                    {
                        done = false;
                        waiterFailed = true;
                    }

                    if (!done || stop.IsCancellationRequested)
                    {
                        CardEnd end = stoppedMeanwhile ? Dismissed(surface)
                            : stop.IsCancellationRequested ? CardEnd.Cancelled
                            : waiterFailed ? CardEnd.WaiterFailed
                            // Vòng chờ trả về sớm hơn hạn (trừ sai số đồng hồ) mà chưa có câu trả lời: không phải khách để hết giờ.
                            : waited.Elapsed >= _timeout - TimeSpan.FromTicks(Math.Min(TimeSpan.TicksPerSecond, _timeout.Ticks / 10)) ? CardEnd.Timeout
                            : CardEnd.WaiterReturnedEarly;

                        try
                        {
                            cancel.Cancel(); // gỡ thẻ khỏi khung chat
                        }
                        catch (AggregateException)
                        {
                            // Lỗi trong hàm đăng ký huỷ của khung chat: câu trả lời vẫn là Không.
                        }

                        return ApprovalResponse.Ended(end);
                    }

                    try
                    {
                        ApprovalResponse result = answer.Result;
                        // Số nút ngoài tầm (khung chat lỗi) cũng là Không.
                        return Classify(request, result);
                    }
                    catch (Exception)
                    {
                        return ApprovalResponse.Ended(CardEnd.PresentFailed);
                    }
                }
            }
            finally
            {
                _asking.Value = false;
                if (entered)
                {
                    _oneAtATime.Release();
                }
            }
        }

        private static CardEnd Dismissed(IApprovalSurface surface) =>
            (surface as IApprovalClosure)?.IsClosed == true ? CardEnd.SurfaceClosed : CardEnd.StopOrNewChat;

        /// <summary>Gắn lý do cho câu trả lời của nơi hiện thẻ. Không bao giờ đổi nút được chọn.</summary>
        private static ApprovalResponse Classify(ApprovalRequest request, ApprovalResponse? result)
        {
            if (result == null)
            {
                return ApprovalResponse.Ended(CardEnd.Unknown);
            }

            if (result.Choice >= request.Choices.Count)
            {
                return ApprovalResponse.Ended(CardEnd.BadChoice);
            }

            if (result.Choice < 0)
            {
                return ApprovalResponse.Ended(result.End == CardEnd.Yes || CardEnds.IsAutoApproval(result.End) ? CardEnd.Unknown : result.End);
            }

            CardEnd end = result.Choice != request.DeclineIndex ? CardEnd.Yes
                : result.End == CardEnd.EscapeOrClose ? CardEnd.EscapeOrClose
                : CardEnd.ButtonNo;
            return new ApprovalResponse(result.Choice, result.Checked, end);
        }

        /// <summary>
        /// Chờ tới lượt hiện thẻ bằng cùng cách chờ câu trả lời: thẻ đang mở có thể do luồng nền hỏi (đọc thư mục dự án), nên luồng chính
        /// phải tiếp tục bơm tin nhắn để khách bấm được thẻ đó, không được chặn cứng.
        /// </summary>
        private bool WaitForTurn(IApprovalWaiter waiter, CancellationToken stop)
        {
            if (_oneAtATime.Wait(0))
            {
                return true;
            }

            using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                Task turn = _oneAtATime.WaitAsync(cancel.Token);
                try
                {
                    waiter.Wait(turn, _timeout);
                }
                catch (Exception)
                {
                    // Cách chờ lỗi: coi như không tới lượt (trừ khi đã tới).
                }

                cancel.Cancel();
                try
                {
                    turn.Wait(Timeout.Infinite); // đã huỷ nên xong ngay; đã kịp tới lượt thì giữ lượt
                    return true;
                }
                catch (AggregateException)
                {
                    return false;
                }
            }
        }
    }
}
