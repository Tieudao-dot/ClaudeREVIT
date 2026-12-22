using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Feedback F3 (22/12/2026): số của hai lệnh hỏi khách (<c>ask_user</c>) và ghi điều tự chọn (<c>record_choice</c>). Trừ thời gian chờ
    /// (dùng lại <see cref="SafetyLimits.ApprovalAnswerTimeout"/>, chủ dự án chốt 3 phút 30), các số khác là số đề xuất, chờ duyệt
    /// (bảng trong docs/ban-giao/fb-cua-so.md).
    /// </summary>
    public static partial class ToolLimits
    {
        /// <summary>Câu hỏi dài tối đa (ký tự).</summary>
        public const int MaxQuestionLength = 500;

        /// <summary>Số lựa chọn tối thiểu và tối đa của một câu hỏi (chưa kể nút "Đóng").</summary>
        public const int MinQuestionOptions = 2;

        public const int MaxQuestionOptions = 4;

        /// <summary>Chữ một nút lựa chọn dài tối đa (ký tự).</summary>
        public const int MaxOptionLength = 60;

        /// <summary>Một điều đã tự chọn dài tối đa (ký tự).</summary>
        public const int MaxChoiceLength = 300;

        /// <summary>Số điều tự chọn tối đa ghi trong một lượt.</summary>
        public const int MaxChoicesPerTurn = 50;
    }
}
