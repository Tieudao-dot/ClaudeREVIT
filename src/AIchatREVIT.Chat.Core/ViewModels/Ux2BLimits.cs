using System;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Con số khách gặp của đợt UX 2, đợt B (U1, U2, U10, U11), để ở một chỗ cho dễ đổi. Số do chủ dự án chốt ở mục 8 của
    /// <c>docs/cai-thien/de-xuat-ux.md</c> (15/12/2026).
    /// </summary>
    public static class Ux2BLimits
    {
        /// <summary>U1: hàng chờ tin nhắn tối đa ngần này tin (chốt: 1).</summary>
        public const int QueueMaxMessages = 1;

        /// <summary>U1: tin chờ tự bỏ sau chừng này nếu Claude vẫn chưa xong (chốt: 10 phút).</summary>
        public static readonly TimeSpan QueueExpiry = TimeSpan.FromMinutes(10);

        /// <summary>U2: gửi kèm tối đa ngần này mã phần tử đang chọn; quá thì chỉ gửi số lượng (chốt: 200).</summary>
        public const int SelectionMaxIds = 200;

        /// <summary>U10: "Câu của tôi" tối đa ngần này câu (chốt: 20).</summary>
        public const int SavedPromptsMax = 20;

        /// <summary>U10: mỗi câu lưu tối đa ngần này ký tự (chốt: 500).</summary>
        public const int SavedPromptMaxChars = 500;

        /// <summary>U11: danh sách "Việc đã làm" hiện tối đa ngần này dòng rồi gộp "và N bước nữa" (chốt: 50).</summary>
        public const int StepListMax = 50;

        // ---------------- số kỹ thuật, khách không thấy ----------------

        /// <summary>U2: tối đa ngần này loại phần tử hiện trên nhãn chọn.</summary>
        internal const int SelectionMaxCategories = 6;

        /// <summary>U4: tối đa ngần này loại hiện trên thẻ "Đã tạo".</summary>
        internal const int CreatedMaxCategories = 6;

        /// <summary>U4: nhớ tối đa ngần này mã phần tử vừa tạo cho thẻ.</summary>
        internal const int CreatedMaxIds = 2000;
    }
}
