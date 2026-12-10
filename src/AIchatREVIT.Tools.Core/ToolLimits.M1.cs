namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1 (sửa hàng loạt, tự đánh số): số khách gặp, cột "Đề xuất" của mục 6 trong
    /// <c>docs/nang-cap-2/ke-hoach.md</c> (số 7–14), chờ chủ dự án duyệt (bảng "Con số chờ chủ dự án duyệt" của
    /// <c>docs/ban-giao/m1.md</c>). Ngưỡng hỏi lại 50 phần tử và cộng dồn 50 trong lượt giữ nguyên (<see cref="SafetyLimits"/>).
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Số 7: một lần sửa hàng loạt (đổi loại, đổi thông số) tối đa bấy nhiêu phần tử (quá 50 vẫn hỏi).</summary>
        public const int MaxBulkElements = 2000;

        /// <summary>Số 8: một bộ lọc tối đa bấy nhiêu điều kiện <c>where</c>.</summary>
        public const int MaxFilterConditions = 5;

        /// <summary>Số 9: một lần đổi tối đa bấy nhiêu thông số cho cả tập phần tử.</summary>
        public const int MaxBulkParameterChanges = 10;

        /// <summary>Số 10: một lần đánh số tối đa bấy nhiêu phần tử.</summary>
        public const int MaxRenumberElements = 1000;

        /// <summary>Số 13: phòng / cửa lệch nhau theo chiều dọc (theo hàng) hay chiều ngang (theo cột) dưới mức này coi như cùng hàng / cột.</summary>
        public const double RowToleranceMm = 1000;

        /// <summary>Số 14: số phòng / Mark mới dài hơn bấy nhiêu ký tự thì từ chối.</summary>
        public const int MaxNumberChars = 30;

        /// <summary>Số đề xuất thêm của M1 (bàn giao M1, số M1-a): số bắt đầu lớn nhất khi đánh số.</summary>
        public const int MaxNumberingStart = 999999;

        /// <summary>Số đề xuất thêm của M1 (số M1-b): bước nhảy lớn nhất khi đánh số.</summary>
        public const int MaxNumberingStep = 1000;

        /// <summary>Số đề xuất thêm của M1 (số M1-c): số chữ số tối thiểu lớn nhất (thêm số 0 đằng trước).</summary>
        public const int MaxNumberingDigits = 9;

        /// <summary>Số kỹ thuật (khách không thấy): số tên thông số / loại liệt kê trong một câu báo lỗi cho Claude.</summary>
        public const int MaxNamesInBulkError = 30;

        /// <summary>Số kỹ thuật: số id / dòng liệt kê trong một câu báo lỗi cho Claude (còn lại ghi "and N more").</summary>
        public const int MaxIdsInBulkError = 40;

        /// <summary>
        /// Số kỹ thuật: dung sai so sánh "equals" cho số không phải chiều dài (độ, m², m³, số thường), tính theo đơn vị khách dùng,
        /// nhân với độ lớn của số (tối thiểu 1). Chiều dài dùng <see cref="PointToleranceMm"/>.
        /// </summary>
        public const double FilterNumberTolerance = 0.000001;

        /// <summary>Số kỹ thuật: độ dài tối đa của một giá trị chữ hiện trong hộp hỏi (dài hơn thì cắt, thêm "…").</summary>
        public const int MaxValueCharsInQuestion = 60;
    }

    /// <summary>Đợt nâng cấp 2, bước M1: giá trị mặc định khi Claude không nói (số 11, 12 của kế hoạch; chờ duyệt).</summary>
    public static partial class ToolDefaults
    {
        /// <summary>Số 11: không nói thì đánh từ 1, bước 1, không thêm số 0 (1, 2, 3…).</summary>
        public const int NumberingStart = 1;

        public const int NumberingStep = 1;

        public const int NumberingDigits = 1;

        /// <summary>Số 12: không nói thứ tự thì đánh theo hàng: trái → phải, trên → dưới (như đọc sách).</summary>
        public const string NumberingOrder = "rows";
    }
}
