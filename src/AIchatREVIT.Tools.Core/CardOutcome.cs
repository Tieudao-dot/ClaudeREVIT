using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Vì sao một thẻ hỏi kết thúc (lỗi dùng thử S5). Chỉ <see cref="Yes"/> (khách bấm) và các mã <c>AutoApproved…</c> (lượt "Tự động") là đồng ý; mọi giá trị
    /// khác, kể cả giá trị lạ, đều là "Không". Tên giá trị đi vào nhật ký lệnh và gói báo lỗi: tên cố định, không kèm chữ nào của khách.
    /// </summary>
    public enum CardEnd
    {
        /// <summary>Không rõ: không ai trả lời.</summary>
        Unknown = 0,

        /// <summary>Khách bấm một nút không phải nút "Không".</summary>
        Yes,

        // Khách từ chối (hay coi như từ chối).
        ButtonNo,
        EscapeOrClose,
        StopOrNewChat,
        Timeout,
        Cancelled,

        /// <summary>
        /// Cửa sổ thẻ đóng mà không qua add-in và không qua đường X / Esc (vd cửa sổ chủ biến mất). Suy từ cách WPF / Windows đóng cửa
        /// sổ, chưa kiểm trên Revit: không chắc nên tính là từ chối (không gợi ý thử lại), chỉ ghi riêng để biết.
        /// </summary>
        WindowClosedExternally,

        // Chưa hỏi được khách.
        NoSurface,
        SurfaceClosed,
        NoRevitContext,
        PaneNotShown,
        PaneCheckFailed,
        NestedAsk,
        TurnWaitFailed,
        PresentFailed,
        WindowFailed,
        WaiterFailed,
        WaiterReturnedEarly,
        BadChoice,

        // Lượt "Tự động" (chủ dự án chốt 25/12/2026): add-in tự đồng ý, khách không bấm. Mã riêng theo loại thẻ, không lẫn với Yes.
        AutoApprovedDelete,
        AutoApprovedManyElements,
        AutoApprovedTurnTotal,
        AutoApprovedPlan,
        AutoApprovedProjectData,
        AutoApprovedIrreversible,
        AutoApprovedExport,
        AutoApprovedReadFiles,
        AutoApprovedViewImage,
    }

    public static class CardEnds
    {
        public static bool IsUserRefusal(CardEnd end) =>
            end == CardEnd.ButtonNo || end == CardEnd.EscapeOrClose || end == CardEnd.StopOrNewChat || end == CardEnd.Timeout || end == CardEnd.Cancelled
            || end == CardEnd.WindowClosedExternally;

        /// <summary>Add-in tự đồng ý ở lượt "Tự động".</summary>
        public static bool IsAutoApproval(CardEnd end) => end >= CardEnd.AutoApprovedDelete && end <= CardEnd.AutoApprovedViewImage;

        /// <summary>Không phải đồng ý, cũng không phải khách từ chối.</summary>
        public static bool CouldNotAsk(CardEnd end) => end != CardEnd.Yes && !IsAutoApproval(end) && !IsUserRefusal(end);
    }

    /// <summary>Các thẻ đã kết thúc trong một đoạn việc.</summary>
    public sealed class CardLog
    {
        /// <summary>Số kỹ thuật: nhật ký không cần hơn (một lệnh <c>run_steps</c> có thể hỏi nhiều lần).</summary>
        private const int Max = 20;

        private readonly object _sync = new object();
        private readonly List<CardEnd> _ends = new List<CardEnd>();

        internal void Add(CardEnd end)
        {
            lock (_sync)
            {
                if (_ends.Count == Max)
                {
                    _ends.RemoveAt(0);
                }

                _ends.Add(end);
            }
        }

        public IReadOnlyList<CardEnd> Ends
        {
            get
            {
                lock (_sync)
                {
                    return _ends.ToArray();
                }
            }
        }

        /// <summary>Thẻ cuối cùng không hỏi được khách. Không có thẻ nào thì false: coi như khách từ chối, như trước.</summary>
        public bool CouldNotAsk
        {
            get
            {
                lock (_sync)
                {
                    return _ends.Count > 0 && CardEnds.CouldNotAsk(_ends[_ends.Count - 1]);
                }
            }
        }
    }

    /// <summary>Đường đưa lý do từ <see cref="ApprovalBroker"/> về nơi đã hỏi, trên cùng luồng. Chỉ để ghi và chọn câu báo.</summary>
    public static class CardTrace
    {
        [ThreadStatic]
        private static Scope? _current;

        /// <summary>Mọi thẻ kết thúc trên luồng này tới khi đóng được ghi vào <paramref name="log"/> (lồng được).</summary>
        public static IDisposable Into(CardLog log) => _current = new Scope(log, _current);

        internal static void Record(CardEnd end)
        {
            for (Scope? s = _current; s != null; s = s.Previous)
            {
                s.Log.Add(end);
            }
        }

        private sealed class Scope : IDisposable
        {
            public Scope(CardLog log, Scope? previous)
            {
                Log = log ?? throw new ArgumentNullException(nameof(log));
                Previous = previous;
            }

            public CardLog Log { get; }

            public Scope? Previous { get; }

            public void Dispose() => _current = Previous;
        }
    }

    /// <summary>
    /// Đếm lần "chưa hỏi được" liên tiếp theo lệnh: lần đầu trợ lý được thử lại một lần, từ lần sau thì không. Không nhớ câu trả lời
    /// nào: chỉ chọn câu báo.
    /// </summary>
    public sealed class CardMissMemory
    {
        private readonly object _sync = new object();
        private readonly HashSet<string> _missed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Ghi một lần hụt và trả câu gửi trợ lý (đề xuất, chờ chủ dự án duyệt).</summary>
        public string Miss(string tool)
        {
            lock (_sync)
            {
                return _missed.Add(tool ?? string.Empty) ? CardMissTexts.MayRetryOnce : CardMissTexts.DoNotRetry;
            }
        }

        public void Clear(string tool)
        {
            lock (_sync)
            {
                _missed.Remove(tool ?? string.Empty);
            }
        }

        /// <summary>Tin mới của khách.</summary>
        public void Reset()
        {
            lock (_sync)
            {
                _missed.Clear();
            }
        }
    }

    /// <summary>Câu gửi trợ lý khi thẻ không hỏi được (đề xuất, chờ chủ dự án duyệt).</summary>
    public static class CardMissTexts
    {
        public const string MayRetryOnce = "The AIchatREVIT confirmation card could not be shown or answered, so nothing was changed. "
            + "The user did not decline. You may try this call once more; if it fails again, tell the user.";

        public const string DoNotRetry = "The AIchatREVIT confirmation card could not be shown or answered again, so nothing was changed. "
            + "The user did not decline. Do not retry; tell the user that the confirmation card did not work.";
    }
}
