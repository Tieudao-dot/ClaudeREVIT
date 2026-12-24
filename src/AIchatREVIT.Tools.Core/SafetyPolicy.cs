using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Cổng an toàn của giai đoạn 4, gắn cho MỌI lệnh ghi (tạo, đặt, sửa thông số, dời, sao chép, xoá) qua
    /// <see cref="ToolContext.Write{T}"/>:
    /// <list type="bullet">
    /// <item>lệnh phá (xoá) luôn hỏi người dùng;</item>
    /// <item>lệnh nào thay đổi nhiều hơn <see cref="SafetyLimits.ConfirmAboveElementCount"/> phần tử một lần cũng hỏi;</item>
    /// <item>bước test tổng thể: trong một lượt chat, số phần tử các lệnh ghi đã thay đổi mà khách chưa xác nhận được cộng dồn;
    /// lệnh làm tổng vượt <see cref="SafetyLimits.ConfirmAboveTurnElementCount"/> cũng hỏi, dù riêng nó ít phần tử. Khách bấm Có
    /// thì mọi thay đổi tới đó coi như đã xác nhận, đếm lại từ 0; xoá (luôn hỏi riêng) không tính vào tổng;</item>
    /// <item>người dùng bấm Không (hoặc hộp không hiện được) thì lệnh bị từ chối, mô hình không đổi, tổng giữ nguyên;</item>
    /// <item>đợt nâng cấp 2 (M0), lệnh xuất (<see cref="WriteIntent.IsExport"/>): không đổi mô hình nên không tính vào cộng dồn và
    /// không đặt lại cộng dồn; xuất quá <see cref="ToolLimits.ConfirmAboveExportItems"/> sheet / view / bảng thì hỏi, xuất IFC
    /// (<see cref="WriteScope.ExportTemporaryTransaction"/>) luôn hỏi; mỗi lượt chat chạy tối đa
    /// <see cref="ToolLimits.MaxExportsPerTurn"/> lệnh xuất, quá thì từ chối không hỏi.</item>
    /// </list>
    /// Không có tham số, cờ hay chế độ nào tắt được các luật trên: ngưỡng đọc thẳng từ <see cref="SafetyLimits"/>, không nhận
    /// từ Claude, lời dặn hay skill (test <c>SafetyPolicyTests</c> kiểm). Lượt chat bắt đầu do khung chat báo
    /// (<see cref="BeginTurn"/>); chưa báo lượt nào thì mọi lệnh từ lúc dựng cổng tính là một lượt (chặt hơn, không lỏng hơn).
    /// </summary>
    public sealed class SafetyPolicyGate : ISafetyGate, ITurnAwareGate
    {
        private readonly IUserConfirmation _confirmation;
        private readonly object _turnSync = new object();
        private int _unconfirmedInTurn;
        private int _exportsInTurn;
        private int _planElementsInTurn;

        public SafetyPolicyGate(IUserConfirmation confirmation)
        {
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
            _misses = (confirmation as ApprovalBroker)?.Misses ?? new CardMissMemory();
        }

        private readonly CardMissMemory _misses;

        /// <summary>Số phần tử đã thay đổi trong lượt hiện tại mà khách chưa xác nhận (để test và nhật ký đọc).</summary>
        public int UnconfirmedInTurn
        {
            get
            {
                lock (_turnSync)
                {
                    return _unconfirmedInTurn;
                }
            }
        }

        public void BeginTurn()
        {
            lock (_turnSync)
            {
                _unconfirmedInTurn = 0;
                _exportsInTurn = 0;
                _planElementsInTurn = 0;
            }

            _misses.Reset();
        }

        /// <summary>
        /// Đợt LV1: số phần tử TẠO MỚI khách đã đồng ý bằng thẻ kế hoạch trong lượt hiện tại (chỉ để ghi nhận và test đọc; số này không
        /// nới ngưỡng của lệnh nào khác: lệnh thường vẫn cộng dồn như cũ).
        /// </summary>
        public int PlanElementsInTurn
        {
            get
            {
                lock (_turnSync)
                {
                    return _planElementsInTurn;
                }
            }
        }

        /// <summary>Đợt nâng cấp 2 (M0): số lệnh xuất cổng đã cho chạy trong lượt hiện tại (để test đọc).</summary>
        public int ExportsInTurn
        {
            get
            {
                lock (_turnSync)
                {
                    return _exportsInTurn;
                }
            }
        }

        /// <summary>Lý do phải hỏi người dùng khi xét riêng lệnh này (không tính cộng dồn), hoặc <see cref="ConfirmationReason.None"/>.</summary>
        public static ConfirmationReason ReasonFor(WriteIntent intent) => ReasonFor(intent, 0);

        /// <summary>Lý do phải hỏi khi trước lệnh này trong lượt đã có <paramref name="earlierInTurn"/> phần tử chưa xác nhận.</summary>
        public static ConfirmationReason ReasonFor(WriteIntent intent, int earlierInTurn)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            if (intent.Destructive)
            {
                return ConfirmationReason.Delete;
            }

            if (intent.IsProjectData)
            {
                return ConfirmationReason.ProjectData;
            }

            if (intent.IrreversibleWarning != null)
            {
                return ConfirmationReason.Irreversible;
            }

            if (intent.Plan != null)
            {
                // Đợt LV1: phần sửa cái có sẵn xét bằng luật cũ trước; rồi tới thẻ kế hoạch cho phần tạo mới.
                ConfirmationReason edits = intent.EditedCount > 0 ? ReasonFor(intent.EditPart(), earlierInTurn) : ConfirmationReason.None;
                return edits != ConfirmationReason.None ? edits : (PlanNeedsCard(intent.Plan, (int)Math.Min(int.MaxValue, (long)Math.Max(0, earlierInTurn) + intent.EditedCount)) ? ConfirmationReason.CreationPlan : ConfirmationReason.None);
            }

            if (intent.IsExport)
            {
                // Xuất không đổi mô hình (0 phần tử): chỉ hỏi khi xuất lớn hoặc IFC (luôn hỏi). Số âm cũng hỏi cho chắc.
                bool large = intent.Scope == WriteScope.ExportTemporaryTransaction
                    || intent.ExportItems > ToolLimits.ConfirmAboveExportItems
                    || intent.ExportItems < 0;
                return large ? ConfirmationReason.LargeExport : ConfirmationReason.None;
            }

            // Số âm (lệnh đếm sai) cũng coi là "không biết bao nhiêu": hỏi cho chắc.
            if (intent.ElementCount > SafetyLimits.ConfirmAboveElementCount || intent.ElementCount < 0)
            {
                return ConfirmationReason.ManyElements;
            }

            if ((long)Math.Max(0, earlierInTurn) + intent.ElementCount > SafetyLimits.ConfirmAboveTurnElementCount)
            {
                return ConfirmationReason.TurnTotal;
            }

            return ConfirmationReason.None;
        }

        /// <summary>Phần tạo mới của kế hoạch phải hỏi bằng thẻ kế hoạch: quá ngưỡng một lệnh, hoặc cộng dồn trong lượt vượt ngưỡng.</summary>
        private static bool PlanNeedsCard(CreationPlan plan, int earlierInTurn) =>
            plan.Total > SafetyLimits.ConfirmAboveElementCount
            || (long)Math.Max(0, earlierInTurn) + plan.Total > SafetyLimits.ConfirmAboveTurnElementCount;

        public SafetyDecision Review(WriteIntent intent)
        {
            SafetyDecision decision = ReviewByKind(intent);
            if (!decision.CardNotAsked && intent != null)
            {
                _misses.Clear(intent.ToolName);
            }

            return decision;
        }

        private SafetyDecision ReviewByKind(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            if (intent.IsProjectData)
            {
                return ReviewProjectData(intent);
            }

            if (intent.IsExport)
            {
                return ReviewExport(intent);
            }

            return intent.Plan != null ? ReviewPlan(intent) : ReviewOrdinary(intent);
        }

        /// <summary>
        /// Vẽ shop B1: ghi danh sách tờ / sổ trình duyệt. Không đổi mô hình nên không đụng bộ đếm nào; khách luôn phải bấm Đồng ý (dữ liệu này
        /// không hoàn tác được bằng Ctrl+Z).
        /// </summary>
        private SafetyDecision ReviewProjectData(WriteIntent intent)
        {
            bool agreed = Confirm(intent, out bool notAsked);
            return agreed ? SafetyDecision.Allow : No(intent, notAsked, ToolErrors.ProjectDataDeclined);
        }

        /// <summary>Hỏi khách. Chỉ <c>true</c> từ nơi hỏi mới là đồng ý; lý do thẻ kết thúc chỉ chọn câu báo khi KHÔNG đồng ý.</summary>
        private bool Confirm(WriteIntent intent, out bool notAsked)
        {
            var cards = new CardLog();
            bool agreed;
            try
            {
                using (CardTrace.Into(cards))
                {
                    agreed = _confirmation.Confirm(intent);
                }
            }
            catch (Exception)
            {
                // Không hỏi được (hộp thoại lỗi): coi như không đồng ý. An toàn hơn là làm mà không hỏi.
                agreed = false;
                cards = new CardLog();
            }

            notAsked = !agreed && cards.CouldNotAsk;
            return agreed;
        }

        private SafetyDecision No(WriteIntent intent, bool notAsked, string declined) =>
            notAsked ? SafetyDecision.NotAsked(_misses.Miss(intent.ToolName)) : SafetyDecision.Declined(declined);

        /// <summary>
        /// Đợt LV1 (Q2 phương án b): lệnh có kế hoạch tạo mới. (1) kế hoạch quá trần cứng thì từ chối, không hỏi; (2) phần sửa / xoá cái
        /// CÓ SẴN đi đường cũ (xoá luôn hỏi, quá ngưỡng thì hỏi); (3) phần tạo mới: dưới ngưỡng thì như lệnh thường (cộng dồn), quá
        /// ngưỡng thì MỘT thẻ kế hoạch, khách đồng ý thì lệnh được tạo mà không bị hỏi lại ngưỡng 50. Không có đường nào bỏ qua (1) và (2).
        /// </summary>
        private SafetyDecision ReviewPlan(WriteIntent intent)
        {
            CreationPlan plan = intent.Plan!;
            if (plan.Total > SafetyLimits.MaxPlanElements)
            {
                return SafetyDecision.Refuse(ToolErrors.PlanTooLarge(plan.Total));
            }

            if (intent.ElementCount < plan.Total)
            {
                return SafetyDecision.Refuse(ToolErrors.PlanInvalid);
            }

            int before;
            lock (_turnSync)
            {
                before = _unconfirmedInTurn;
            }

            if (intent.EditedCount > 0 || intent.Destructive)
            {
                SafetyDecision edits = ReviewOrdinary(intent.EditPart());
                if (!edits.Allowed)
                {
                    return edits;
                }
            }

            int earlier;
            lock (_turnSync)
            {
                earlier = _unconfirmedInTurn;
                if (!PlanNeedsCard(plan, earlier))
                {
                    Add(plan.Total);
                    return SafetyDecision.Allow;
                }
            }

            var cards = new CardLog();
            bool agreed;
            try
            {
                using (CardTrace.Into(cards))
                {
                    agreed = _confirmation.Confirm(intent.CreationPart());
                }
            }
            catch (Exception)
            {
                agreed = false;
                cards = new CardLog();
            }

            if (!agreed)
            {
                bool notAsked = cards.CouldNotAsk;
                if (notAsked && (intent.EditedCount > 0 || intent.Destructive))
                {
                    UndoEditCount(intent.EditPart(), before);
                }

                return No(intent, notAsked, ToolErrors.PlanDeclined(plan.Total));
            }

            lock (_turnSync)
            {
                long sum = (long)_planElementsInTurn + plan.Total;
                _planElementsInTurn = sum > int.MaxValue ? int.MaxValue : (int)sum;
            }

            return SafetyDecision.Allow;
        }

        /// <summary>
        /// Phần sửa / xoá của lệnh kế hoạch đã qua cổng nhưng cả lệnh không chạy vì thẻ kế hoạch chưa hỏi được: trả bộ đếm cộng dồn về
        /// như chưa có lệnh này (trừ phần vừa cộng, hoặc cộng lại phần thẻ sửa vừa đặt về 0).
        /// </summary>
        private void UndoEditCount(WriteIntent edits, int before)
        {
            ConfirmationReason reason = ReasonFor(edits, before);
            lock (_turnSync)
            {
                if (reason == ConfirmationReason.None)
                {
                    _unconfirmedInTurn = Math.Max(0, _unconfirmedInTurn - Math.Max(0, edits.ElementCount));
                }
                else if (!AlwaysAsked(reason))
                {
                    Add(before);
                }
            }
        }

        private SafetyDecision ReviewOrdinary(WriteIntent intent)
        {
            int earlier;
            ConfirmationReason reason;

            // Xét và cộng trong cùng một khoá: hai lệnh đến cùng lúc không cùng thấy tổng cũ rồi cùng lọt dưới ngưỡng (bước test
            // quản lý thiết bị, thử lách bằng lệnh song song).
            lock (_turnSync)
            {
                earlier = _unconfirmedInTurn;
                reason = ReasonFor(intent, earlier);
                if (reason == ConfirmationReason.None)
                {
                    Add(intent.ElementCount);
                    return SafetyDecision.Allow;
                }
            }

            bool agreed = Confirm(intent.WithEarlierInTurn(AlwaysAsked(reason) ? 0 : earlier), out bool notAsked);

            if (agreed)
            {
                if (!AlwaysAsked(reason))
                {
                    // Hộp vừa hỏi nêu cả phần cộng dồn: khách đã xác nhận mọi thay đổi tới đây.
                    lock (_turnSync)
                    {
                        _unconfirmedInTurn = 0;
                    }
                }

                return SafetyDecision.Allow;
            }

            if (notAsked)
            {
                return No(intent, notAsked, string.Empty);
            }

            switch (reason)
            {
                case ConfirmationReason.Delete:
                    return SafetyDecision.Declined(ToolErrors.DeleteDeclined);
                case ConfirmationReason.Irreversible:
                    return SafetyDecision.Declined(ToolErrors.IrreversibleDeclined);
                case ConfirmationReason.TurnTotal:
                    return SafetyDecision.Declined(ToolErrors.TurnTotalDeclined(earlier, intent.ElementCount));
                default:
                    return SafetyDecision.Declined(ToolErrors.ManyElementsDeclined(intent.ElementCount));
            }
        }

        /// <summary>
        /// Đợt nâng cấp 2 (M0): lệnh xuất. Quá số lệnh xuất mỗi lượt thì từ chối (không hỏi: khách gửi tin mới để xuất tiếp); xuất
        /// lớn / IFC thì hỏi; được chạy thì đếm một lệnh xuất. Không chạm bộ đếm phần tử cộng dồn.
        /// </summary>
        private SafetyDecision ReviewExport(WriteIntent intent)
        {
            // Bước test M2: xét và giữ chỗ trong CÙNG một khoá (như phần đếm phần tử ở Review). Trước đây xét ở một khoá, cộng ở khoá
            // khác: hai lệnh xuất đến cùng lúc (một lệnh đang chờ hộp hỏi) cùng thấy 9 rồi cùng chạy, thành 11 lệnh trong một lượt.
            // Chỗ được giữ ngay; khách bấm Không hoặc hộp hỏi lỗi thì trả chỗ lại (lần bị Không vẫn không bị đếm).
            lock (_turnSync)
            {
                if (_exportsInTurn >= ToolLimits.MaxExportsPerTurn)
                {
                    return SafetyDecision.Refuse(ExportErrors.TooManyExportsInTurn);
                }

                _exportsInTurn++;
            }

            if (ReasonFor(intent) != ConfirmationReason.None)
            {
                bool agreed = Confirm(intent, out bool notAsked);
                if (!agreed)
                {
                    lock (_turnSync)
                    {
                        // Lượt mới (BeginTurn) có thể đã đặt bộ đếm về 0 trong lúc chờ hộp hỏi: không để số âm.
                        if (_exportsInTurn > 0)
                        {
                            _exportsInTurn--;
                        }
                    }

                    return No(intent, notAsked, ExportErrors.ExportDeclined);
                }
            }

            return SafetyDecision.Allow;
        }

        /// <summary>Lý do luôn hỏi: thẻ không nêu cộng dồn, khách đồng ý cũng không đặt lại bộ đếm.</summary>
        private static bool AlwaysAsked(ConfirmationReason reason) => reason == ConfirmationReason.Delete || reason == ConfirmationReason.Irreversible;

        private void Add(int count)
        {
            lock (_turnSync)
            {
                long sum = (long)_unconfirmedInTurn + Math.Max(0, count);
                _unconfirmedInTurn = sum > int.MaxValue ? int.MaxValue : (int)sum;
            }
        }
    }

    /// <summary>Vì sao cổng hỏi người dùng.</summary>
    public enum ConfirmationReason
    {
        None,

        /// <summary>Lệnh xoá.</summary>
        Delete,

        /// <summary>Lệnh thay đổi quá <see cref="SafetyLimits.ConfirmAboveElementCount"/> phần tử một lần.</summary>
        ManyElements,

        /// <summary>
        /// Bước test tổng thể: riêng lệnh dưới ngưỡng, nhưng cộng với các lệnh trước trong cùng lượt chat thì vượt
        /// <see cref="SafetyLimits.ConfirmAboveTurnElementCount"/>.
        /// </summary>
        TurnTotal,

        /// <summary>
        /// Đợt nâng cấp 2 (M0): lệnh xuất quá <see cref="ToolLimits.ConfirmAboveExportItems"/> sheet / view / bảng, hoặc xuất IFC
        /// (luôn hỏi). Không đổi mô hình, chỉ ghi file và làm Revit bận.
        /// </summary>
        LargeExport,

        /// <summary>
        /// Đợt LV1 (Q2 phương án b): phần TẠO MỚI của lệnh gộp / <c>run_steps</c> quá ngưỡng, hỏi một lần bằng thẻ kế hoạch
        /// ("sẽ tạo 24 tường, 3 sàn…") thay cho hộp "quá 50 phần tử".
        /// </summary>
        CreationPlan,

        /// <summary>Vẽ shop A8: việc khó đảo (đánh dấu lần sửa đã phát hành), luôn hỏi.</summary>
        Irreversible,

        /// <summary>Vẽ shop B1: ghi dữ liệu dự án (danh sách tờ, sổ trình duyệt), luôn hỏi.</summary>
        ProjectData,
    }

    /// <summary>
    /// Lệnh ghi bị chặn trước khi mở Transaction: người dùng bấm Không, hoặc luật an toàn từ chối (tài liệu chỉ đọc, family
    /// editor, phần tử người khác giữ…). Mô hình không đổi. Nhật ký phân biệt hai trường hợp bằng <see cref="DeclinedByUser"/>.
    /// </summary>
    public sealed class SafetyRefusalException : ToolException
    {
        public SafetyRefusalException(string message, bool declinedByUser, bool cardNotAsked = false)
            : base(message)
        {
            DeclinedByUser = declinedByUser;
            CardNotAsked = cardNotAsked;
        }

        public bool CardNotAsked { get; }

        public bool DeclinedByUser { get; }
    }
}
