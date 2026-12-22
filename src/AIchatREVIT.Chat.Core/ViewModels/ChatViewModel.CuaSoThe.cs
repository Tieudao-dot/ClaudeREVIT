namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Feedback cụm 1: cửa sổ thẻ và báo cáo (<see cref="CardDeskViewModel"/>).</summary>
    public sealed partial class ChatViewModel
    {
        private CardDeskViewModel? _desk;

        public CardDeskViewModel Desk => _desk ?? (_desk = new CardDeskViewModel(this));

        /// <summary>Cửa sổ thẻ không mở được: một dòng trong khung chat, để việc bị tính là "Không" không diễn ra âm thầm.</summary>
        internal void AddCardWindowFailedLine(string text)
        {
            if (!_disposed)
            {
                Messages.Add(NewMessage(ChatRole.System, text, isError: true));
            }
        }
    }
}
