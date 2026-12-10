using System;
using System.Windows;
using System.Windows.Controls;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Views
{
    /// <summary>
    /// Nội dung bảng Cài đặt. Việc thật nằm ở <see cref="SettingsViewModel"/>; ở đây chỉ cuộn tới phần được yêu cầu (khi mở thẳng tới
    /// phần Tài khoản hay Model sau một lỗi).
    /// </summary>
    public partial class SettingsPanel : UserControl
    {
        private SettingsViewModel? _subscribed;

        public SettingsPanel()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            Unloaded += (s, e) => Unsubscribe();
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            Unsubscribe();
            _subscribed = e.NewValue as SettingsViewModel;
            if (_subscribed != null)
            {
                _subscribed.SectionRequested += OnSectionRequested;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed != null)
            {
                _subscribed.SectionRequested -= OnSectionRequested;
                _subscribed = null;
            }
        }

        private void OnSectionRequested(object? sender, SettingsSection section)
        {
            // Bảng chưa vẽ xong khi vừa mở: cuộn sau khi bố cục xong.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                FrameworkElement target;
                switch (section)
                {
                    case SettingsSection.Model:
                        target = ModelHeader;
                        break;
                    case SettingsSection.Effort:
                        target = EffortHeader;
                        break;
                    case SettingsSection.Options:
                        target = OptionsHeader;
                        break;
                    case SettingsSection.Diagnostics:
                        target = DiagnosticsHeader;
                        break;
                    default:
                        target = AccountHeader;
                        break;
                }

                target.BringIntoView();
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
