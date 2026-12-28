using System.Windows;
using System.Windows.Controls;

namespace AIchatREVIT.Chat.Views
{
    public partial class SavedPromptList : UserControl
    {
        public SavedPromptList()
        {
            InitializeComponent();
        }

        private void OnFillInputClick(object sender, RoutedEventArgs e) => PaneLocator.Find(this)?.FocusInputLater();
    }
}
