using System;
using System.Collections.Generic;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Device;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Thẻ lời chào ở đầu khung chat (đợt cải thiện UX, nhóm E): hiện ở mỗi file dự án chưa có lịch sử chat, có nút đóng. Không phải
    /// tin nhắn: nằm ngoài danh sách tin nên không vào lời gửi Claude, không vào lịch sử. Chữ liên hệ và số phiên bản mới nhất lấy
    /// từ máy chủ quản lý thiết bị (đã làm sạch, chỉ để hiện); chưa nối máy chủ hay mất mạng thì dùng liên hệ đã nhớ, hoặc bỏ dòng đó.
    /// </summary>
    public sealed class GreetingViewModel : ObservableObject, IDisposable
    {
        private readonly Func<GreetingSource> _source;
        private readonly IUiDispatcher _dispatcher;
        private readonly Action? _unsubscribe;
        private readonly HashSet<string> _done = new HashSet<string>(StringComparer.Ordinal);
        private readonly RelayCommand _closeCommand;
        private string _key = string.Empty;
        private bool _hasConversation;
        private bool _disposed;
        private IReadOnlyList<string> _lines = new string[0];

        /// <summary>Nguồn dữ liệu của lời chào: liên hệ, bản đang cài, bản mới nhất.</summary>
        public sealed class GreetingSource
        {
            public GreetingSource(DeviceContactInfo? contact, string installedVersion, string? latestVersion)
            {
                Contact = contact;
                InstalledVersion = installedVersion ?? string.Empty;
                LatestVersion = latestVersion;
            }

            public DeviceContactInfo? Contact { get; }

            public string InstalledVersion { get; }

            public string? LatestVersion { get; }
        }

        /// <summary>Nối với dịch vụ thiết bị của add-in (đổi trạng thái thì tính lại lời chào).</summary>
        public GreetingViewModel(DeviceService service, IUiDispatcher dispatcher)
            : this(() => FromService(service), dispatcher)
        {
            EventHandler handler = OnServiceChanged;
            service.Changed += handler;
            _unsubscribe = () => service.Changed -= handler;
        }

        /// <summary>Nguồn tự cấp (test).</summary>
        public GreetingViewModel(Func<GreetingSource> source, IUiDispatcher dispatcher)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _closeCommand = new RelayCommand(Close);
            Rebuild();
        }

        /// <summary>Có hiện thẻ: file đang theo chưa có chat và khách chưa đóng thẻ ở file này.</summary>
        public bool IsVisible => !_disposed && !_hasConversation && !_done.Contains(_key);

        /// <summary>Các dòng của lời chào (mỗi dòng một đoạn).</summary>
        public IReadOnlyList<string> Lines => _lines;

        public RelayCommand CloseCommand => _closeCommand;

        public string CloseText => ChatTexts.GreetingClose;

        public string CloseToolTip => ChatTexts.GreetingCloseToolTip;

        /// <summary>
        /// File đang theo đổi (hoặc lần đầu gắn). <paramref name="hasConversation"/>: file đã có tin của người dùng hoặc của trợ lý
        /// (lịch sử mở lại, hoặc đã chat trong phiên này): không chào, và không chào lại trong phiên này.
        /// </summary>
        public void SetContext(string documentKey, bool hasConversation)
        {
            _key = documentKey ?? string.Empty;
            _hasConversation = hasConversation;
            if (hasConversation)
            {
                _done.Add(_key);
            }

            OnPropertyChanged(nameof(IsVisible));
        }

        /// <summary>Khách vừa gửi câu đầu ở file này: thôi chào ở file này.</summary>
        public void ChatStarted(string documentKey)
        {
            string key = documentKey ?? string.Empty;
            _done.Add(key);
            if (key == _key)
            {
                _hasConversation = true;
            }

            OnPropertyChanged(nameof(IsVisible));
        }

        /// <summary>Tính lại chữ (liên hệ hay bản mới nhất vừa đổi).</summary>
        public void Refresh()
        {
            if (!_disposed)
            {
                Rebuild();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _unsubscribe?.Invoke();
        }

        private void Close()
        {
            _done.Add(_key);
            OnPropertyChanged(nameof(IsVisible));
        }

        private void OnServiceChanged(object? sender, EventArgs e) => _dispatcher.Post(Refresh);

        private void Rebuild()
        {
            GreetingSource source;
            try
            {
                source = _source();
            }
            catch (Exception)
            {
                source = new GreetingSource(null, string.Empty, null);
            }

            _lines = Compose(source);
            OnPropertyChanged(nameof(Lines));
        }

        /// <summary>Soạn các dòng chào từ nguồn (hàm tĩnh để test).</summary>
        public static IReadOnlyList<string> Compose(GreetingSource source)
        {
            var lines = new List<string> { ChatTexts.GreetingHello };
            string? support = ChatTexts.GreetingSupportLine(source.Contact);
            if (support != null)
            {
                lines.Add(support);
            }

            VersionComparison comparison = VersionComparison.Compare(source.InstalledVersion, source.LatestVersion);
            string? version = ChatTexts.GreetingVersionLine(comparison.Installed, comparison.Latest);
            if (version != null)
            {
                lines.Add(version);
            }

            if (comparison.State == VersionState.NewerAvailable && comparison.Latest != null)
            {
                lines.Add(ChatTexts.GreetingNewerLine(comparison.Latest, source.Contact));
            }
            else if (comparison.State == VersionState.Latest)
            {
                lines.Add(ChatTexts.GreetingLatest);
            }

            return lines;
        }

        private static GreetingSource FromService(DeviceService service)
        {
            DeviceStatus status = service.Status;
            string installed = service.Machine.AddinVersion;
            return new GreetingSource(status.Contact, DeviceVersion.IsValid(installed) ? installed : string.Empty, status.Version.Latest);
        }
    }
}
