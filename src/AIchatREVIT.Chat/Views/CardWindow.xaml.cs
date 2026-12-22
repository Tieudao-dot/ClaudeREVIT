using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Cửa sổ thẻ. Khách đóng (X, Alt+F4, Esc) thì <see cref="CardDeskViewModel.CloseRequested"/> ("Không" / "Đóng" / "Thôi"); Enter không
    /// bao giờ bấm nút nào ngoài nút từ chối. Cửa sổ không tự lấy bàn phím khi hiện.
    /// </summary>
    public partial class CardWindow : Window
    {
        private readonly IDisposable _theme;
        private readonly CardDeskViewModel _desk;
        private readonly DispatcherTimer _unlock;
        private bool _closingByCode;

        public CardWindow(ChatViewModel viewModel, ThemeState themeState)
        {
            if (viewModel == null)
            {
                throw new ArgumentNullException(nameof(viewModel));
            }

            _desk = viewModel.Desk;
            InitializeComponent();
            _theme = ThemeResources.Attach(this, themeState);
            DataContext = viewModel;
            _unlock = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = SafetyLimits.ApprovalIgnoreClicksFor };
            _unlock.Tick += OnUnlock;
            PreviewKeyDown += OnPreviewKeys;
            ShowContent(_desk.Content);
        }

        /// <summary>Đổi phần đang hiện. Thẻ "Sẽ làm" vừa hiện thì chưa bấm được ngay (chống bấm đúp, như thẻ xác nhận).</summary>
        public void ShowContent(CardDeskContent content)
        {
            bool plan = content == CardDeskContent.Preview;
            if (plan && Plan.Visibility != Visibility.Visible)
            {
                Plan.IsEnabled = false;
                _unlock.Stop();
                _unlock.Start();
            }

            Plan.Visibility = plan ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Đóng do add-in (hết việc, Revit đóng): không trả lời gì.</summary>
        public void CloseByCode()
        {
            _closingByCode = true;
            Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Không còn gì để hiện thì cho đóng: không bao giờ để lại một cửa sổ trống không đóng được.
            if (!_closingByCode && _desk.Content != CardDeskContent.None)
            {
                // Khách đóng: từ chối thẻ; cửa sổ tự đóng khi không còn gì để hiện (không gọi Close lại trong lúc đang đóng).
                e.Cancel = true;
                Dispatcher.BeginInvoke(new Action(_desk.CloseRequested));
            }

            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            _unlock.Stop();
            _unlock.Tick -= OnUnlock;
            PreviewKeyDown -= OnPreviewKeys;
            _theme.Dispose();
            base.OnClosed(e);
        }

        private void OnUnlock(object? sender, EventArgs e)
        {
            _unlock.Stop();
            Plan.IsEnabled = true;
        }

        private void OnPreviewKeys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                _desk.CloseRequested();
                return;
            }

            if (e.Key == Key.Enter && !(e.OriginalSource is FrameworkElement { DataContext: ApprovalChoiceViewModel { IsDecline: true } }))
            {
                e.Handled = true;
            }
        }
    }
}
