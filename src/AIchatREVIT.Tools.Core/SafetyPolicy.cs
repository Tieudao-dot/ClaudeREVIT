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

        public SafetyPolicyGate(IUserConfirmation confirmation)
        {
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
        }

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

        public SafetyDecision Review(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            if (intent.IsExport)
            {
                return ReviewExport(intent);
            }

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

            bool agreed;
            try
            {
                agreed = _confirmation.Confirm(intent.WithEarlierInTurn(reason == ConfirmationReason.Delete ? 0 : earlier));
            }
            catch (Exception)
            {
                // Không hỏi được (hộp thoại lỗi): coi như không đồng ý. An toàn hơn là làm mà không hỏi.
                agreed = false;
            }

            if (agreed)
            {
                if (reason != ConfirmationReason.Delete)
                {
                    // Hộp vừa hỏi nêu cả phần cộng dồn: khách đã xác nhận mọi thay đổi tới đây.
                    lock (_turnSync)
                    {
                        _unconfirmedInTurn = 0;
                    }
                }

                return SafetyDecision.Allow;
            }

            switch (reason)
            {
                case ConfirmationReason.Delete:
                    return SafetyDecision.Declined(ToolErrors.DeleteDeclined);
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
                bool agreed;
                try
                {
                    agreed = _confirmation.Confirm(intent);
                }
                catch (Exception)
                {
                    // Không hỏi được: coi như không đồng ý.
                    agreed = false;
                }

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

                    return SafetyDecision.Declined(ExportErrors.ExportDeclined);
                }
            }

            return SafetyDecision.Allow;
        }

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
    }

    /// <summary>
    /// Lệnh ghi bị chặn trước khi mở Transaction: người dùng bấm Không, hoặc luật an toàn từ chối (tài liệu chỉ đọc, family
    /// editor, phần tử người khác giữ…). Mô hình không đổi. Nhật ký phân biệt hai trường hợp bằng <see cref="DeclinedByUser"/>.
    /// </summary>
    public sealed class SafetyRefusalException : ToolException
    {
        public SafetyRefusalException(string message, bool declinedByUser)
            : base(message)
        {
            DeclinedByUser = declinedByUser;
        }

        public bool DeclinedByUser { get; }
    }
}
