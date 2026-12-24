using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một lệnh ghi sắp chạy, mô tả cho cổng an toàn.</summary>
    public sealed class WriteIntent
    {
        /// <param name="scope">
        /// Đợt nâng cấp N0: cách mở bước hoàn tác. Mặc định <see cref="WriteScope.Normal"/> (một Transaction); chỉ lệnh cầu thang
        /// (đợt N2) dùng <see cref="WriteScope.StairsEdit"/>. Không đổi gì ở cổng an toàn: cổng vẫn hỏi như mọi lệnh ghi.
        /// </param>
        public WriteIntent(string toolName, int elementCount, bool destructive, string summary, IReadOnlyList<string>? details = null, IReadOnlyList<long>? elementIds = null,
            WriteScope scope = WriteScope.Normal)
            : this(toolName, elementCount, destructive, summary, details, elementIds, 0, RefuseExportScope(scope), 0, null, null, null)
        {
        }

        private WriteIntent(string toolName, int elementCount, bool destructive, string summary, IReadOnlyList<string>? details, IReadOnlyList<long>? elementIds, int earlierInTurn,
            WriteScope scope, int exportItems, string? exportFormat, string? exportFolder, CreationPlan? plan, IReadOnlyList<string>? stepLines = null, HardToUndo? caution = null)
        {
            StepLines = stepLines ?? new string[0];
            Caution = caution;
            if (!Enum.IsDefined(typeof(WriteScope), scope))
            {
                throw new ArgumentOutOfRangeException(nameof(scope));
            }

            Plan = plan;
            ExportItems = exportItems;
            ExportFormat = exportFormat;
            ExportFolder = exportFolder;
            Scope = scope;
            EarlierInTurn = earlierInTurn;
            ToolName = toolName;
            ElementCount = elementCount;
            Destructive = destructive;
            Summary = summary;
            Details = details ?? new string[0];
            ElementIds = elementIds ?? new long[0];
        }

        public string ToolName { get; }

        /// <summary>
        /// Đợt LV1 (gộp bước): mỗi bước của một <c>run_steps</c> một dòng ("Bước 3/12: Vẽ tường — tường tầng 2"), chỉ để thẻ "Sẽ làm" của chế độ
        /// Xem trước hiện từng bước. Lệnh thường: rỗng. Không ảnh hưởng gì tới việc cổng cho qua hay hỏi.
        /// </summary>
        public IReadOnlyList<string> StepLines { get; }

        /// <summary>Bản sao kèm các dòng từng bước (<see cref="StepLines"/>); chỉ để hiện trong thẻ "Sẽ làm".</summary>
        public WriteIntent WithStepLines(IReadOnlyList<string> lines) =>
            new WriteIntent(ToolName, ElementCount, Destructive, Summary, Details, ElementIds, EarlierInTurn, Scope, ExportItems, ExportFormat, ExportFolder, Plan,
                lines ?? throw new ArgumentNullException(nameof(lines)), Caution);

        private HardToUndo? Caution { get; }

        /// <summary>Câu mở đầu và câu hỏi cuối thẻ của việc khó đảo; null = lời của việc phát hành lần sửa.</summary>
        public string? CautionHeadline => Caution?.Headline;

        /// <inheritdoc cref="CautionHeadline"/>
        public string? CautionQuestion => Caution?.Question;

        /// <summary>
        /// Vẽ shop A8: việc khó đảo (đánh dấu lần sửa đã phát hành). Khi có, cổng LUÔN hỏi và thẻ hiện đúng câu cảnh báo này. Chỉ làm cổng
        /// chặt hơn: không có giá trị nào tắt được câu hỏi.
        /// </summary>
        public string? IrreversibleWarning => Caution?.Warning;

        /// <summary>Bản sao bắt buộc hỏi người dùng, kèm câu cảnh báo tiếng Việt về việc khó đảo.</summary>
        public WriteIntent RequiringConfirmation(string warning, string? headline = null, string? question = null)
        {
            if (string.IsNullOrWhiteSpace(warning))
            {
                throw new ArgumentException("A warning is required.", nameof(warning));
            }

            if (IsExport || Plan != null)
            {
                throw new InvalidOperationException("Only an ordinary write can be marked as hard to undo.");
            }

            return new WriteIntent(ToolName, ElementCount, Destructive, Summary, Details, ElementIds, EarlierInTurn, Scope, ExportItems, ExportFormat, ExportFolder, Plan,
                StepLines, new HardToUndo(OneLine(warning), headline, question));
        }

        private sealed class HardToUndo
        {
            public HardToUndo(string warning, string? headline, string? question)
            {
                Warning = warning;
                Headline = headline;
                Question = question;
            }

            public string Warning { get; }

            public string? Headline { get; }

            public string? Question { get; }
        }

        /// <summary>Số phần tử lệnh định tạo / sửa / xoá.</summary>
        public int ElementCount { get; }

        /// <summary>Lệnh phá (xoá) — luôn phải hỏi người dùng.</summary>
        public bool Destructive { get; }

        /// <summary>Câu tóm tắt tiếng Việt (hiện trong hộp xác nhận).</summary>
        public string Summary { get; }

        /// <summary>Các dòng chi tiết tiếng Việt (vd "2 Walls", "1 Doors").</summary>
        public IReadOnlyList<string> Details { get; }

        /// <summary>
        /// Id các phần tử ĐÃ CÓ mà lệnh sẽ sửa hoặc xoá (kể cả phần tử Revit xoá kèm, tường nhận cửa). Giai đoạn 4: trước khi
        /// hỏi và trước khi mở Transaction, <see cref="ToolContext.Write{T}"/> kiểm các phần tử này trong tài liệu workshared
        /// (người khác đang giữ thì từ chối). Lệnh chỉ tạo mới thì rỗng.
        /// </summary>
        public IReadOnlyList<long> ElementIds { get; }

        /// <summary>
        /// Vẽ shop B1: ý định chỉ ghi DỮ LIỆU DỰ ÁN trên máy (danh sách tờ, sổ trình duyệt), không đổi mô hình: cổng luôn hỏi, không tính vào số
        /// phần tử, không có Transaction. Chỉ dựng qua <see cref="ForProjectData"/>.
        /// </summary>
        public bool IsProjectData => _projectData;

        /// <summary>Vẽ shop B1: các dòng hiện đủ trên thẻ duyệt (danh sách tờ, góp ý…), rỗng với mọi lệnh khác.</summary>
        public IReadOnlyList<string> DataLines => _dataLines;

        private bool _projectData;

        private IReadOnlyList<string> _dataLines = new string[0];

        /// <summary>Vẽ shop B1: ý định ghi dữ liệu dự án. Luôn 0 phần tử, không phải lệnh phá; khách xem đủ <paramref name="lines"/> rồi mới ghi.</summary>
        public static WriteIntent ForProjectData(string toolName, string summary, IReadOnlyList<string> lines)
        {
            var intent = new WriteIntent(toolName, 0, false, OneLine(summary));
            intent._projectData = true;
            intent._dataLines = lines.Select(OneLine).ToList();
            return intent;
        }


        /// <summary>Đợt nâng cấp N0: cách mở bước hoàn tác (<see cref="IRevitBackend.RunWrite{T}"/> nhận đúng giá trị này).</summary>
        public WriteScope Scope { get; }

        /// <summary>
        /// Bước test tổng thể: số phần tử các lệnh ghi TRƯỚC lệnh này trong cùng lượt chat đã thay đổi mà khách chưa xác nhận.
        /// Chỉ cổng an toàn đặt (bản sao gửi hộp xác nhận, <see cref="WithEarlierInTurn"/>); lệnh không đặt được.
        /// </summary>
        public int EarlierInTurn { get; }

        /// <summary>Tổng cộng dồn trong lượt nếu lệnh này chạy: <see cref="EarlierInTurn"/> + <see cref="ElementCount"/>.</summary>
        public long TurnTotal => (long)EarlierInTurn + Math.Max(0, ElementCount);

        /// <summary>Bản sao kèm số phần tử đã đổi trước đó trong lượt (để hộp xác nhận nói rõ là cộng dồn).</summary>
        internal WriteIntent WithEarlierInTurn(int earlier) =>
            new WriteIntent(ToolName, ElementCount, Destructive, Summary, Details, ElementIds, Math.Max(0, earlier), Scope, ExportItems, ExportFormat, ExportFolder, Plan,
                caution: Caution);

        /// <summary>
        /// Đợt LV1 (cổng trong khung chat): kế hoạch TẠO MỚI của lệnh gộp / <c>run_steps</c>, hoặc null (mọi lệnh thường). Chỉ mã lệnh
        /// dựng được (<see cref="ForCreationPlan"/>); không có tham số lệnh nào đặt nó. Khi có, <see cref="ElementCount"/> =
        /// <see cref="CreationPlan.Total"/> + số phần tử CÓ SẴN lệnh sửa / xoá (<see cref="EditedCount"/>).
        /// </summary>
        public CreationPlan? Plan { get; }

        /// <summary>Lệnh có kế hoạch tạo mới.</summary>
        public bool HasPlan => Plan != null;

        /// <summary>Lệnh có kế hoạch: số phần tử có sẵn lệnh sửa / xoá (phần ngoài kế hoạch). Lệnh thường: bằng <see cref="ElementCount"/>.</summary>
        public int EditedCount => Plan == null ? ElementCount : Math.Max(0, ElementCount - Plan.Total);

        /// <summary>
        /// Đợt LV1: ý định của lệnh có kế hoạch tạo mới. <paramref name="editedExisting"/> = số phần tử CÓ SẴN lệnh cũng sửa hoặc xoá
        /// (đi đường hỏi cũ, ngoài kế hoạch); <paramref name="elementIds"/> = id của chúng (kiểm workshared như mọi lệnh).
        /// <see cref="ElementCount"/> luôn bằng tổng kế hoạch cộng <paramref name="editedExisting"/> (không có cách khai khác).
        /// </summary>
        public static WriteIntent ForCreationPlan(string toolName, CreationPlan plan, int editedExisting, bool destructive, string summary,
            IReadOnlyList<string>? details = null, IReadOnlyList<long>? elementIds = null, WriteScope scope = WriteScope.Normal)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (editedExisting < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(editedExisting));
            }

            long total = (long)plan.Total + editedExisting;
            return new WriteIntent(toolName, total > int.MaxValue ? int.MaxValue : (int)total, destructive, summary, details, elementIds, 0, RefuseExportScope(scope), 0, null, null, plan);
        }

        /// <summary>Phần "sửa / xoá cái có sẵn" của lệnh có kế hoạch, như một lệnh thường (cổng xét riêng bằng luật cũ).</summary>
        internal WriteIntent EditPart() =>
            new WriteIntent(ToolName, EditedCount, Destructive, Summary, Details, ElementIds, 0, Scope, 0, null, null, null);

        /// <summary>Phần "tạo mới" của lệnh có kế hoạch: chỉ kế hoạch, không xoá, không sửa cái có sẵn (nội dung thẻ kế hoạch).</summary>
        internal WriteIntent CreationPart() =>
            new WriteIntent(ToolName, Plan!.Total, false, Summary, Details, null, 0, Scope, 0, null, null, Plan);

        /// <summary>
        /// Đợt nâng cấp 2 (M0): lệnh xuất file (<see cref="WriteScope.Export"/> hoặc <see cref="WriteScope.ExportTemporaryTransaction"/>).
        /// Không đổi mô hình: <see cref="ElementCount"/> luôn 0, không tính vào cộng dồn trong lượt; cổng an toàn xét
        /// <see cref="ExportItems"/> thay cho số phần tử.
        /// </summary>
        public bool IsExport => IsExportScope(Scope);

        /// <summary>Lệnh xuất: số sheet / view / bảng sẽ xuất (cổng hỏi khi quá <see cref="ToolLimits.ConfirmAboveExportItems"/>). Lệnh khác: 0.</summary>
        public int ExportItems { get; }

        /// <summary>Lệnh xuất: định dạng hiện trong hộp hỏi (vd "PDF", "DWG", "IFC2x3", "Excel"). Lệnh khác: null.</summary>
        public string? ExportFormat { get; }

        /// <summary>Lệnh xuất: thư mục xuất dạng rút gọn hiện trong hộp hỏi (<c>Files/ExportFolder.DisplayPath</c>). Lệnh khác: null.</summary>
        public string? ExportFolder { get; }

        /// <summary>
        /// Đợt nâng cấp 2 (M0): CÁCH DUY NHẤT dựng ý định của một lệnh xuất. Số phần tử luôn 0 (không có tham số nào đặt khác
        /// được), không phải lệnh phá, không có phần tử đã có bị sửa. Câu tóm tắt tự ghép: "Xuất &lt;what&gt; ra &lt;format&gt;.".
        /// </summary>
        /// <param name="toolName">Tên lệnh, phải bắt đầu bằng <c>export_</c>.</param>
        /// <param name="exportItems">Số sheet / view / bảng sẽ xuất (≥ 1; IFC: 1).</param>
        /// <param name="what">Chữ tiếng Việt nói xuất gì, kèm số (vd "24 sheet", "mô hình", "3 bảng thống kê").</param>
        /// <param name="format">Định dạng (vd "PDF").</param>
        /// <param name="folder">Thư mục xuất dạng rút gọn (<c>Files/ExportFolder.DisplayPath</c>).</param>
        /// <param name="scope"><see cref="WriteScope.Export"/> (mặc định) hoặc <see cref="WriteScope.ExportTemporaryTransaction"/> (IFC).</param>
        /// <param name="details">Dòng chi tiết tiếng Việt cho hộp hỏi (vd tên sheet), hoặc null.</param>
        public static WriteIntent ForExport(string toolName, int exportItems, string what, string format, string folder, WriteScope scope = WriteScope.Export,
            IReadOnlyList<string>? details = null)
        {
            if (toolName == null || !toolName.StartsWith(ExportToolPrefix, StringComparison.Ordinal))
            {
                throw new ArgumentException("An export command's name must start with \"" + ExportToolPrefix + "\".", nameof(toolName));
            }

            if (!IsExportScope(scope))
            {
                throw new ArgumentException("An export command must use WriteScope.Export or WriteScope.ExportTemporaryTransaction.", nameof(scope));
            }

            if (exportItems < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(exportItems));
            }

            if (string.IsNullOrWhiteSpace(what) || string.IsNullOrWhiteSpace(format) || string.IsNullOrWhiteSpace(folder))
            {
                throw new ArgumentException("An export needs what, format and folder for the question shown to the user.");
            }

            // Bước test M0: chữ trong hộp hỏi xuất (nhất là tên sheet / view / bảng ở dòng chi tiết, có thể do Claude đặt) không được
            // mang ký tự xuống dòng hay ký tự điều khiển, để không tự chèn thành dòng riêng kiểu "Người dùng đã đồng ý" trong hộp hỏi.
            List<string>? oneLineDetails = details?.Select(OneLine).ToList();
            string cleanFormat = OneLine(format).Trim();
            return new WriteIntent(toolName, 0, false, "Xuất " + OneLine(what).Trim() + " ra " + cleanFormat + ".", oneLineDetails, null, 0, scope, exportItems, cleanFormat,
                OneLine(folder).Trim(), null);
        }

        /// <summary>Một dòng: dùng chung <see cref="OneLineText.Flatten"/> (ký tự điều khiển, xuống dòng Unicode, ký tự định dạng vô hình; bước MG gom về một hàm).</summary>
        private static string OneLine(string? text) => OneLineText.Flatten(text);

        /// <summary>Tiền tố bắt buộc của tên lệnh xuất.</summary>
        public const string ExportToolPrefix = "export_";

        private static bool IsExportScope(WriteScope scope) => scope == WriteScope.Export || scope == WriteScope.ExportTemporaryTransaction;

        /// <summary>Hàm dựng thường không nhận cách mở của lệnh xuất: lệnh xuất chỉ dựng qua <see cref="ForExport"/> (số phần tử 0).</summary>
        private static WriteScope RefuseExportScope(WriteScope scope)
        {
            if (IsExportScope(scope))
            {
                throw new ArgumentException("Export commands must build their intent with WriteIntent.ForExport.", nameof(scope));
            }

            return scope;
        }
    }

    /// <summary>
    /// Bước test tổng thể: cổng an toàn biết lúc một lượt chat bắt đầu (khách bấm Gửi), để cộng dồn số phần tử trong lượt.
    /// </summary>
    public interface ITurnAwareGate
    {
        /// <summary>Lượt chat mới bắt đầu: số phần tử cộng dồn về 0. Gọi được từ luồng bất kỳ.</summary>
        void BeginTurn();
    }

    public sealed class SafetyDecision
    {
        private SafetyDecision(bool allowed, string? reason)
        {
            Allowed = allowed;
            Reason = reason;
        }

        public static SafetyDecision Allow { get; } = new SafetyDecision(true, null);

        public bool Allowed { get; }

        /// <summary>Lý do từ chối, tiếng Anh, gửi Claude.</summary>
        public string? Reason { get; }

        public static SafetyDecision Refuse(string reason) => new SafetyDecision(false, reason);

        /// <summary>Người dùng bấm Không ở hộp xác nhận (khác với bị luật từ chối): nhật ký ghi "người dùng từ chối".</summary>
        public bool DeclinedByUser { get; private set; }

        public static SafetyDecision Declined(string reason) => new SafetyDecision(false, reason) { DeclinedByUser = true };

        /// <summary>Thẻ hỏi không hiện được hay không ai trả lời được: vẫn là "Không", nhưng không phải khách từ chối.</summary>
        public bool CardNotAsked { get; private set; }

        public static SafetyDecision NotAsked(string reason) => new SafetyDecision(false, reason) { CardNotAsked = true };
    }

    /// <summary>
    /// CỔNG AN TOÀN DUY NHẤT: mọi lệnh ghi đi qua <see cref="Review"/> ngay trước khi mở Transaction (trên luồng chính).
    /// Giai đoạn 3: lệnh phá phải được người dùng xác nhận. Giai đoạn 4 gắn thêm vào đây (ngưỡng số phần tử, nhật ký lệnh,
    /// từ chối ghi phần tử workshared người khác giữ…) mà không phải sửa từng lệnh.
    /// </summary>
    public interface ISafetyGate
    {
        SafetyDecision Review(WriteIntent intent);
    }

    /// <summary>Hỏi người dùng trong Revit (hộp thoại kiểu Revit). Gọi trên luồng chính; chặn tới khi người dùng chọn.</summary>
    public interface IUserConfirmation
    {
        bool Confirm(WriteIntent intent);
    }

    /// <summary>
    /// Tên cũ của cổng (giai đoạn 3), giữ để mã và test viết theo tên này vẫn chạy. Từ giai đoạn 4 nó áp dụng ĐỦ chính sách
    /// của <see cref="SafetyPolicyGate"/> (xoá luôn hỏi; mọi lệnh ghi quá ngưỡng số phần tử cũng hỏi): không còn cổng nào yếu
    /// hơn để lỡ tay dùng nhầm.
    /// </summary>
    public sealed class ConfirmDestructiveGate : ISafetyGate, ITurnAwareGate
    {
        private readonly SafetyPolicyGate _policy;

        public ConfirmDestructiveGate(IUserConfirmation confirmation)
        {
            _policy = new SafetyPolicyGate(confirmation);
        }

        public SafetyDecision Review(WriteIntent intent) => _policy.Review(intent);

        public void BeginTurn() => _policy.BeginTurn();
    }
}
