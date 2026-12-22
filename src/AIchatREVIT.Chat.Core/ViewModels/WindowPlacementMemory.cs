namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Feedback F1: chỗ khách kéo cửa sổ thẻ tới, nhớ trong phiên Revit. Chưa kéo, hay chỗ cũ nay nằm ngoài mọi màn hình (rút màn hình
    /// phụ), thì cửa sổ mở giữa màn Revit.
    /// </summary>
    public sealed class WindowPlacementMemory
    {
        /// <summary>Phần cửa sổ tối thiểu phải còn trong màn hình để khách kéo được (đơn vị WPF; số kỹ thuật).</summary>
        public const double MinVisible = 48;

        private double _left;
        private double _top;
        private bool _has;

        public void Remember(double left, double top)
        {
            if (double.IsNaN(left) || double.IsNaN(top) || double.IsInfinity(left) || double.IsInfinity(top))
            {
                return;
            }

            _left = left;
            _top = top;
            _has = true;
        }

        /// <summary>Chỗ đã nhớ, chỉ khi thanh tiêu đề của cửa sổ còn nằm trong vùng màn hình cho trước.</summary>
        public bool TryGet(double width, double screenLeft, double screenTop, double screenWidth, double screenHeight, out double left, out double top)
        {
            left = _left;
            top = _top;
            return _has
                && _left + width >= screenLeft + MinVisible
                && _left <= screenLeft + screenWidth - MinVisible
                && _top >= screenTop
                && _top <= screenTop + screenHeight - MinVisible;
        }
    }
}
