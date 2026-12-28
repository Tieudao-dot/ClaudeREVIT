using System.Windows;
using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    public partial class SuggestionItems : UserControl
    {
        public SuggestionItems()
        {
            InitializeComponent();
        }

        /// <summary>Khách vừa bấm một câu.</summary>
        public event System.EventHandler? Used;

        private void OnSuggestionClick(object sender, RoutedEventArgs e)
        {
            Used?.Invoke(this, System.EventArgs.Empty);
            PaneLocator.Find(this)?.FocusInputLater();
        }
    }
}
