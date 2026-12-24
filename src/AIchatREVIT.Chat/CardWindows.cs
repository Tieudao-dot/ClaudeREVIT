using System;
using System.Windows;
using System.Windows.Interop;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat.Views;

namespace AIchatREVIT.Chat
{
    /// <summary>
    /// Feedback F1 / F3: mở và đóng cửa sổ thẻ, cửa sổ báo cáo theo <see cref="CardDeskViewModel"/>. Cửa sổ không chặn (chỉ <c>Show</c>),
    /// thuộc cửa sổ Revit, mở giữa màn Revit, nhớ chỗ khách kéo tới trong phiên. Không hiện được cửa sổ thẻ thì
    /// mọi thẻ là "Không" (<see cref="CardDeskViewModel.WindowFailed"/>). Chỉ dùng trên luồng giao diện.
    /// </summary>
    public sealed class CardWindows : IDisposable
    {
        private readonly ChatViewModel _chat;
        private readonly ThemeState _theme;
        private readonly Func<IntPtr> _ownerHandle;
        private readonly Action<string, Exception?>? _autoDeclined;
        private readonly WindowPlacementMemory _place = new WindowPlacementMemory();
        private CardWindow? _card;
        private ChoiceReportWindow? _report;
        private bool _disposed;

        /// <param name="autoDeclined">Ghi lý do khi cửa sổ thẻ không hiện được hay bị đóng từ ngoài (S5: thẻ thành "Không" mà khách không bấm).</param>
        public CardWindows(ChatViewModel chat, ThemeState theme, Func<IntPtr> ownerHandle, Action<string, Exception?>? autoDeclined = null)
        {
            _autoDeclined = autoDeclined;
            _chat = chat ?? throw new ArgumentNullException(nameof(chat));
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _ownerHandle = ownerHandle ?? throw new ArgumentNullException(nameof(ownerHandle));
            CardDeskViewModel desk = chat.Desk;
            desk.ContentChanged += OnContentChanged;
            desk.ShowWindowRequested += OnShowWindowRequested;
            desk.AttentionRequested += OnAttentionRequested;
            desk.ReportRequested += OnReportRequested;
            desk.ReportCleared += OnReportCleared;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CardDeskViewModel desk = _chat.Desk;
            desk.ContentChanged -= OnContentChanged;
            desk.ShowWindowRequested -= OnShowWindowRequested;
            desk.AttentionRequested -= OnAttentionRequested;
            desk.ReportRequested -= OnReportRequested;
            desk.ReportCleared -= OnReportCleared;
            CloseCard();
            CloseReport();
        }

        private void OnContentChanged(object? sender, EventArgs e)
        {
            if (_chat.Desk.Content == CardDeskContent.None)
            {
                CloseCard();
            }
            else
            {
                ShowCard();
            }
        }

        private bool ShowCard()
        {
            try
            {
                if (_card == null)
                {
                    var window = new CardWindow(_chat, _theme);
                    _card = window; // trước Show: việc hết thẻ chen vào giữa Show vẫn đóng được đúng cửa sổ này
                    Place(window);
                    window.LocationChanged += OnCardMoved;
                    window.Closed += OnCardClosed;
                    window.Show();
                    if (_chat.Desk.Content == CardDeskContent.None)
                    {
                        CloseCard();
                    }
                }
                else
                {
                    _card.ShowContent(_chat.Desk.Content);
                }

                return true;
            }
            catch (Exception ex)
            {
                _autoDeclined?.Invoke("card_window_failed", ex);
                CloseCard();
                _chat.Desk.WindowFailed();
                return false;
            }
        }

        // Cửa sổ bị đóng mà không qua CloseCard (Windows hay Revit đóng nó): bỏ tham chiếu để thẻ sau có cửa sổ mới, và thẻ đang hiện là "Không".
        private void OnCardClosed(object? sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _card))
            {
                _card = null;
                _autoDeclined?.Invoke("card_window_closed_from_outside", null);
                _chat.Desk.CloseRequested();
            }
        }

        private void OnReportCleared(object? sender, EventArgs e) => CloseReport();

        private void OnShowWindowRequested(object? sender, EventArgs e)
        {
            if (_chat.Desk.Content == CardDeskContent.None || !ShowCard() || _card == null)
            {
                return;
            }

            if (_card.WindowState == WindowState.Minimized)
            {
                _card.WindowState = WindowState.Normal;
            }

            _card.Activate(); // chỉ khi khách vừa bấm (nút "Mở cửa sổ", gửi tin lúc thẻ còn mở)
        }

        private void OnAttentionRequested(bool sound) => AttentionSignal.Raise(Owner(), sound);

        private void OnReportRequested(object? sender, EventArgs e)
        {
            try
            {
                CloseReport();
                var window = new ChoiceReportWindow(_chat.Desk, _theme);
                Own(window);
                window.Closed += OnReportClosed;
                window.Show();
                _report = window;
            }
            catch (Exception)
            {
                CloseReport(); // khách bấm "Xem lại lựa chọn" trong khung chat để thử lại
            }
        }

        private void OnReportClosed(object? sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _report))
            {
                _report = null;
            }
        }

        private void OnCardMoved(object? sender, EventArgs e)
        {
            if (sender is CardWindow window && window.IsLoaded && window.WindowState == WindowState.Normal)
            {
                _place.Remember(window.Left, window.Top);
            }
        }

        private void Place(CardWindow window)
        {
            Own(window);
            if (_place.TryGet(double.IsNaN(window.Width) ? 2 * WindowPlacementMemory.MinVisible : window.Width, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight, out double left, out double top))
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = left;
                window.Top = top;
            }
        }

        private void Own(Window window)
        {
            IntPtr owner = Owner();
            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(window).Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                window.Topmost = true; // không biết cửa sổ Revit: không để thẻ nằm khuất sau nó
            }
        }

        private IntPtr Owner()
        {
            try
            {
                return _ownerHandle();
            }
            catch (Exception)
            {
                return IntPtr.Zero;
            }
        }

        private void CloseCard()
        {
            CardWindow? window = _card;
            _card = null;
            if (window != null)
            {
                window.LocationChanged -= OnCardMoved;
                window.Closed -= OnCardClosed;
                Close(window.CloseByCode);
            }
        }

        private void CloseReport()
        {
            ChoiceReportWindow? window = _report;
            _report = null;
            if (window != null)
            {
                window.Closed -= OnReportClosed;
                Close(window.Close);
            }
        }

        private static void Close(Action close)
        {
            try
            {
                close();
            }
            catch (Exception)
            {
                // Cửa sổ đang đóng hay Revit đang tắt: bỏ qua.
            }
        }
    }
}
