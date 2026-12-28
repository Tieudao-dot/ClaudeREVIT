using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// CHỖ DUY NHẤT ghi các con số của các lệnh mà khách sẽ gặp hoặc làm đổi kết quả khách nhận (giai đoạn 3). Mọi số ở đây
    /// là số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/gd3.md). Đổi số thì đổi ở
    /// đây; mô tả lệnh cho Claude và bộ kiểm tham số đọc từ đây nên tự khớp.
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). File này giữ số của 16 lệnh có từ trước; mỗi đợt nâng cấp ghi số
    /// của mình ở file riêng <c>ToolLimits.Nc&lt;N&gt;.cs</c> (cùng lớp <see cref="ToolLimits"/> / <see cref="ToolDefaults"/>),
    /// để các đợt chạy song song không sửa chung một file. Test <c>ToolCore_HasNoCustomerNumbersOutsideToolLimits</c> nhận mọi
    /// file <c>ToolLimits*.cs</c>.
    /// </para>
    /// </summary>
    public static partial class ToolLimits
    {
        // ----- Thời gian -----

        /// <summary>
        /// Chờ Revit nhận lệnh (rảnh để chạy ExternalEvent). Quá thì lệnh bị huỷ hẳn (không chạy muộn) và Claude nhận lỗi
        /// "Revit đang bận". Kế hoạch đề xuất 60 giây; giai đoạn 4 hoàn thiện.
        /// </summary>
        public static readonly TimeSpan BusyTimeout = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Lệnh đã bắt đầu chạy trong Revit (kể cả lúc chờ người dùng bấm hộp xác nhận xoá) mà quá khoảng này chưa xong thì
        /// MCP server thôi chờ và báo Claude "chưa rõ kết quả, hãy đọc lại mô hình". Phải nhỏ hơn <see cref="ClaudeToolTimeout"/>.
        /// </summary>
        public static readonly TimeSpan FinishTimeout = TimeSpan.FromMinutes(4);

        /// <summary>
        /// Khoảng dư giữa lúc MCP server tự trả lời muộn nhất (<see cref="BusyTimeout"/> + <see cref="FinishTimeout"/>) và lúc
        /// Claude Code thôi chờ (<see cref="ClaudeToolTimeout"/>), để Claude luôn nhận câu báo rõ ràng của add-in ("Revit đang
        /// bận" / "chưa rõ kết quả") thay vì lỗi hết giờ chung chung của Claude Code (số kỹ thuật, khách không thấy).
        /// </summary>
        public static readonly TimeSpan ClaudeTimeoutMargin = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Thời gian tối đa Claude Code chờ một lệnh (trường <c>timeout</c> của server trong file cấu hình MCP). Mặc định
        /// của Claude Code cho server HTTP là 60 giây mỗi yêu cầu, không đủ cho lúc người dùng đọc hộp xác nhận. Tính từ hai
        /// số trên cộng khoảng dư (5 phút 30 giây), để một lệnh chờ Revit gần hết <see cref="BusyTimeout"/> rồi chạy gần hết
        /// <see cref="FinishTimeout"/> vẫn được add-in trả lời trước khi Claude Code bỏ cuộc.
        /// </summary>
        /// <remarks>
        /// Đợt LV1 (gộp bước): cộng thêm hạn dài nhất của một lệnh (<see cref="FinishTimeout"/> hoặc <see cref="RunStepsTimeout"/> của
        /// <c>run_steps</c>) và thời gian khách đọc thẻ không tính vào hạn (<see cref="ApprovalPauseBudget"/>): tổng thời gian tường của
        /// lệnh dài nhất vẫn nhỏ hơn hạn Claude Code chờ (trường <c>timeout</c> của server trong file cấu hình MCP; tài liệu Claude Code
        /// đọc 11/12/2026: <c>timeout</c> cấp server chặn cả cuộc gọi, ghi đè <c>MCP_TOOL_TIMEOUT</c>, và cũng nới hạn "không có tin" của
        /// cuộc gọi HTTP, mặc định 5 phút). Tính lúc đọc (thuộc tính) để không phụ thuộc thứ tự khởi tạo giữa các file của lớp.
        /// </remarks>
        public static TimeSpan ClaudeToolTimeout =>
            BusyTimeout + (FinishTimeout > RunStepsTimeout ? FinishTimeout : RunStepsTimeout) + ApprovalPauseBudget + ClaudeTimeoutMargin;

        // ----- Số phần tử mỗi lần gọi -----

        public const int MaxLevels = 50;
        public const int MaxGridLines = 100;
        public const int MaxWalls = 200;
        public const int MaxFloorPoints = 200;
        public const int MaxColumns = 500;
        public const int MaxOpenings = 200;
        public const int MaxInstances = 500;
        public const int MaxParameterChanges = 200;
        public const int MaxDeleteIds = 500;

        // ----- Bước test tổng thể (chủ dự án dặn 09/12/2026): list_elements, move_elements, copy_elements -----
        // Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong docs/ban-giao/test-tong.md).

        /// <summary>
        /// Số dòng mặc định và tối đa một lần <c>list_elements</c> trả về. Còn nhiều hơn thì kết quả báo còn bao nhiêu và gợi ý
        /// lọc thêm hoặc đọc trang sau (<c>offset</c>). Trần giữ kết quả dưới <see cref="MaxResultChars"/>.
        /// </summary>
        public const int DefaultListElements = 100;
        public const int MaxListElements = 200;

        /// <summary>Số phần tử tối đa một lần <c>move_elements</c> (như <see cref="MaxDeleteIds"/>).</summary>
        public const int MaxMoveIds = 500;

        /// <summary>Số phần tử gốc tối đa một lần <c>copy_elements</c>.</summary>
        public const int MaxCopyIds = 200;

        /// <summary>Số bản sao tối đa một lần <c>copy_elements</c> (vd chép một tầng lặp 10 lần).</summary>
        public const int MaxCopies = 20;

        /// <summary>Tổng số phần tử mới tối đa một lần <c>copy_elements</c> (số phần tử gốc × số bản sao).</summary>
        public const int MaxCopiedElements = 1000;

        /// <summary>Số dòng tối đa của <c>list_types</c> và <c>get_selection</c> (mặc định và trần).</summary>
        public const int DefaultListItems = 200;
        public const int MaxListItems = 1000;

        /// <summary>
        /// Độ dài tối đa (ký tự) của kết quả một lệnh gửi cho Claude. Claude Code tự lưu kết quả dài hơn 50 000 ký tự ra file
        /// (trang MCP của Claude Code), mà Claude trong khung chat không có công cụ đọc file: giữ dưới mức đó.
        /// </summary>
        public const int MaxResultChars = 40000;

        // ----- Kích thước -----

        /// <summary>Toạ độ tuyệt đối lớn nhất nhận được (mm) theo mỗi trục: 1 000 km, đủ cho mọi công trình; chặn số vô lý.</summary>
        public const double MaxCoordinateMm = 1000000000;

        /// <summary>Đoạn tường / trục ngắn nhất (mm). Revit từ chối đường quá ngắn; báo sớm, rõ hơn.</summary>
        public const double MinSegmentMm = 10;

        /// <summary>Chiều cao tường / cột lớn nhất nhận được (mm).</summary>
        public const double MaxHeightMm = 1000000;

        /// <summary>Diện tích sàn nhỏ nhất (mm²) = 0,01 m².</summary>
        public const double MinFloorAreaMm2 = 10000;

        /// <summary>Hai điểm cách nhau dưới khoảng này (mm) coi là trùng.</summary>
        public const double PointToleranceMm = 1;

        /// <summary>Đoạn dư lớn nhất của trục ngoài trục biên khi dựng lưới chữ nhật (mm).</summary>
        public const double MaxGridOverhangMm = 1000000;

        /// <summary>Số lớn nhất của trục đầu tiên khi dựng lưới chữ nhật (<c>first_number</c>).</summary>
        public const int MaxGridFirstNumber = 100000;

        /// <summary>Số chữ cái tối đa của tên trục chữ đầu tiên (<c>first_letter</c>, vd "AA").</summary>
        public const int MaxGridLetterLength = 4;

        /// <summary>Góc xoay lớn nhất (độ, cả hai chiều) của cột và family.</summary>
        public const double MaxRotationDeg = 360;

        // ----- Chữ -----

        /// <summary>Độ dài tối đa (ký tự) của tên tầng, trục, loại, tham số Claude gửi tới.</summary>
        public const int MaxNameLength = 200;

        /// <summary>Độ dài tối đa (ký tự) của giá trị chữ khi sửa thông số.</summary>
        public const int MaxTextValueLength = 4000;

        /// <summary>Độ dài tối đa (ký tự) của chữ lọc <c>name_contains</c> trong <c>list_types</c> và <c>list_elements</c>.</summary>
        public const int MaxFilterLength = 100;
    }

    /// <summary>
    /// Giá trị mặc định khi người dùng không nói (chờ duyệt như <see cref="ToolLimits"/>). Nguyên tắc: không có mặc định
    /// ngầm nào làm sai mô hình; mặc định nào được dùng thì kết quả lệnh ghi rõ để Claude báo lại người dùng. Chia file như
    /// <see cref="ToolLimits"/>: số của đợt nâng cấp N&lt;N&gt; ở <c>ToolLimits.Nc&lt;N&gt;.cs</c>.
    /// </summary>
    public static partial class ToolDefaults
    {
        /// <summary>
        /// Chiều cao tường / cột khi không nói chiều cao và không nói tầng trên, và tầng đặt không có tầng nào cao hơn. Có tầng
        /// cao hơn thì tường / cột lên tới tầng đó (giống cách vẽ thường gặp trong Revit), không dùng số này.
        /// </summary>
        public const double WallHeightMm = 3000;

        /// <summary>Trục vẽ dư ra ngoài trục biên mỗi đầu (mm) khi dựng lưới trục chữ nhật.</summary>
        public const double GridOverhangMm = 1500;

        /// <summary>Chữ bỏ qua khi đặt tên trục bằng chữ (dễ nhầm với số 1 và 0).</summary>
        public const string SkippedGridLetters = "IO";

        /// <summary>Số đầu tiên của trục đánh số và chữ đầu tiên của trục đánh chữ.</summary>
        public const int FirstGridNumber = 1;

        public const string FirstGridLetter = "A";

        /// <summary>Tạo mặt bằng (floor plan) cho tầng mới, như khi vẽ tầng trong Revit.</summary>
        public const bool CreatePlanViews = true;
    }
}

namespace AIchatREVIT.Tools.Core
{
    // ===================================================================================================================
    // GIAI ĐOẠN 4 (an toàn và hoàn tác). Số đề xuất, chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" trong
    // docs/ban-giao/gd4.md). Thời gian chờ "Revit đang bận" vẫn là ToolLimits.BusyTimeout ở trên.
    // ===================================================================================================================

    /// <summary>Các con số của giới hạn an toàn và nhật ký lệnh (giai đoạn 4). Đổi số thì đổi ở đây.</summary>
    public static class SafetyLimits
    {
        /// <summary>
        /// Một lệnh ghi thay đổi NHIỀU HƠN số phần tử này một lần (tạo, đặt, sửa thông số) thì Revit hiện hộp xác nhận trước
        /// khi làm. Lệnh xoá luôn hỏi, bất kể số lượng. Kế hoạch đề xuất 50.
        /// </summary>
        public const int ConfirmAboveElementCount = 50;

        /// <summary>
        /// Bước test tổng thể (chủ dự án dặn 09/12/2026): trong MỘT lượt chat (từ lúc khách gửi tin tới khi Claude trả lời xong),
        /// cổng cộng số phần tử các lệnh ghi đã thay đổi mà khách chưa xác nhận; tổng vượt số này thì lệnh tiếp theo phải hỏi, dù
        /// riêng lệnh đó dưới <see cref="ConfirmAboveElementCount"/>. Số đề xuất: dùng lại ngưỡng 50 của từng lệnh.
        /// </summary>
        public const int ConfirmAboveTurnElementCount = 50;

        /// <summary>
        /// Đợt LV1 (cổng trong khung chat, Q2 phương án b, chủ dự án chốt 11/12/2026): trần CỨNG số phần tử TẠO MỚI của một kế hoạch
        /// (lệnh gộp / <c>run_steps</c>). Vượt trần thì cổng từ chối, không hỏi (không có đồng ý nào nới được trần). Đề xuất 300: một
        /// tầng nhà (vài chục tường, sàn, cửa) còn xa mới tới; chống một kế hoạch "vô hạn" chỉ cần một cái bấm.
        /// </summary>
        public const int MaxPlanElements = 300;

        /// <summary>Số dòng loại phần tử tối đa của một kế hoạch (số kỹ thuật: thẻ trong khung chat không dài quá màn hình).</summary>
        public const int MaxPlanItems = 20;

        /// <summary>Độ dài tối đa tên một loại phần tử trong kế hoạch (số kỹ thuật; tên do mã lệnh đặt, không do Claude).</summary>
        public const int MaxPlanLabelChars = 40;

        /// <summary>
        /// Số phần tử mô hình thực tế được phép NHIỀU HƠN kế hoạch đã khai (đếm trước / sau khi chạy). Đề xuất 0: tạo thừa dù một phần
        /// tử so với kế hoạch là hoàn tác cả lệnh. Revit thật có thể tạo thêm phần tử phụ (vd bản phác thảo của sàn): nếu thử tay thấy
        /// lệnh bị hoàn tác oan thì nới ở đây, kèm lý do ghi vào bàn giao.
        /// </summary>
        public const int PlanOvershootAllowed = 0;

        /// <summary>
        /// Thẻ xác nhận trong khung chat chờ khách tối đa bấy lâu; hết giờ coi như "Không". Nhỏ hơn
        /// <see cref="ToolLimits.FinishTimeout"/> để lệnh còn kịp trả lời Claude trước khi MCP server thôi chờ (đề xuất 3 phút 30 giây).
        /// </summary>
        public static readonly TimeSpan ApprovalAnswerTimeout = TimeSpan.FromSeconds(210);

        /// <summary>
        /// Thẻ trong khung chat vừa hiện ra thì bỏ qua mọi cú bấm trong khoảng này (chống bấm đúp: cú bấm thứ hai của "Đồng ý" không được rơi
        /// vào thẻ kế tiếp khách chưa đọc). Áp cho MỌI thẻ (xác nhận lệnh, kế hoạch, ảnh view, xác nhận của skill, thông báo). Đề xuất
        /// 0,5 giây (đợt LV1-TB, 11/12/2026).
        /// </summary>
        public static readonly TimeSpan ApprovalIgnoreClicksFor = TimeSpan.FromMilliseconds(500);

        /// <summary>Cỡ tối đa của file nhật ký đang ghi (byte); vượt thì đổi sang file mới.</summary>
        public const long LogMaxFileBytes = 1024 * 1024;

        /// <summary>Số file nhật ký giữ lại (kể cả file đang ghi); file cũ hơn bị xoá.</summary>
        public const int LogMaxFiles = 10;

        /// <summary>Tham số của một lệnh dài hơn số ký tự này thì nhật ký cắt bớt.</summary>
        public const int LogMaxArgumentChars = 2000;

        /// <summary>Câu kết quả / câu lỗi dài hơn số ký tự này thì nhật ký cắt bớt.</summary>
        public const int LogMaxMessageChars = 500;
    }
}
