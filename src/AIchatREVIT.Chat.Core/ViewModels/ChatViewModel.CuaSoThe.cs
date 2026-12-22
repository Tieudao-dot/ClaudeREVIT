namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Feedback cụm 1: cửa sổ thẻ và báo cáo (<see cref="CardDeskViewModel"/>).</summary>
    public sealed partial class ChatViewModel
    {
        private CardDeskViewModel? _desk;

        public CardDeskViewModel Desk => _desk ?? (_desk = new CardDeskViewModel(this));
    }
}
