namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Đợt UX 3, sửa L1 và L2 (chủ dự án chốt 22/12/2026): khung chat làm gì theo khối "Bắt đầu nhanh". Tách khỏi WPF để test được.
    /// </summary>
    public sealed class QuickStartFollow
    {
        private bool _shown;

        /// <param name="shown">Khối đang hiện hay không lúc khung chat gắn view model.</param>
        public QuickStartFollow(bool shown) => _shown = shown;

        /// <summary>
        /// L1, "chỉ cuộn về đầu lúc vừa hiện": true chỉ khi khối vừa chuyển từ ẩn sang hiện. View model báo lại cùng một giá trị
        /// (chọn phần tử, sửa mô hình, bỏ câu đã lưu…) thì false, chỗ khách đang xem giữ nguyên.
        /// </summary>
        public bool Appeared(bool shown)
        {
            bool appeared = shown && !_shown;
            _shown = shown;
            return appeared;
        }

        /// <summary>L2, "ẩn nút khi khối đang hiện": nút "↓ Có tin mới" không hiện cùng khối; khối ẩn thì theo việc có tin chưa thấy.</summary>
        public static bool ShowNewMessagesButton(bool hasUnseen, bool quickStartShown) => hasUnseen && !quickStartShown;
    }
}
