using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Các phần tử lượt chat vừa tạo, đã đếm theo loại (đợt UX 2, đợt B, U4).</summary>
    public sealed class CreatedSummary
    {
        public CreatedSummary(IReadOnlyList<KeyValuePair<string, int>> kinds, IReadOnlyList<long> ids)
        {
            Kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
            Ids = ids ?? throw new ArgumentNullException(nameof(ids));
        }

        /// <summary>Số theo loại (tên tiếng Việt), từ nhiều tới ít.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Kinds { get; }

        /// <summary>Mã các phần tử còn tồn tại (đã bỏ những cái không có loại, và cái đã bị xoá).</summary>
        public IReadOnlyList<long> Ids { get; }

        public int Total => Kinds.Sum(k => k.Value);
    }

    /// <summary>
    /// Phần Revit của thẻ "Đã tạo". Add-in: <c>CreatedElementsHost</c> (qua <c>ExternalEvent</c> vì khách bấm nút ngoài ngữ cảnh lệnh của Revit); test: giả.
    /// Chỉ ĐỌC và chọn / phóng tới phần tử; không mở Transaction, không ghi mô hình, không có đường nào từ Claude hay lệnh MCP.
    /// </summary>
    public interface ICreatedElementsHost
    {
        /// <summary>Đếm theo loại các phần tử trong <paramref name="ids"/> còn trong tài liệu <paramref name="documentKey"/>; null nếu không đọc được.</summary>
        Task<CreatedSummary?> DescribeAsync(string documentKey, IReadOnlyList<long> ids);

        /// <summary>Chọn các phần tử (và phóng tới nếu <paramref name="zoom"/>).</summary>
        Task<ElementViewResult> ShowAsync(string documentKey, IReadOnlyList<long> ids, bool zoom);
    }

    /// <summary>
    /// Thẻ "Đã tạo: 12 tường, 1 sàn, 3 cửa" dưới câu trả lời (đợt UX 2, đợt B, U4) với nút Chọn, Phóng tới, và "Hoàn tác việc này" (nút của
    /// khung chat, xem <c>ChatPane.xaml</c>). Số liệu lấy từ sổ bước hoàn tác (phần tử Revit báo "vừa thêm" trong các Transaction của lượt), không
    /// phải từ chữ của Claude. Không ghi mô hình.
    /// </summary>
    public sealed class CreatedCardViewModel : ObservableObject
    {
        private readonly ICreatedElementsHost _host;
        private readonly IUiDispatcher _dispatcher;
        private readonly RelayCommand _selectCommand;
        private readonly RelayCommand _zoomCommand;
        private readonly RelayCommand _closeCommand;
        private string _documentKey = string.Empty;
        private CreatedSummary? _summary;
        private string _feedback = string.Empty;
        private bool _busy;
        private int _version;

        public CreatedCardViewModel(ICreatedElementsHost host, IUiDispatcher dispatcher)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _selectCommand = new RelayCommand(() => ShowAsync(false), () => _summary != null && !_busy);
            _zoomCommand = new RelayCommand(() => ShowAsync(true), () => _summary != null && !_busy);
            _closeCommand = new RelayCommand(Close);
        }

        public bool IsOpen => _summary != null;

        public string Title => _summary == null
            ? string.Empty
            : ChatTexts.CreatedTitle(ChatTexts.SelectionDescriptionKinds(_summary.Kinds, Ux2BLimits.CreatedMaxCategories));

        public string Feedback => _feedback;

        public bool HasFeedback => _feedback.Length > 0;

        public RelayCommand SelectCommand => _selectCommand;

        public RelayCommand ZoomCommand => _zoomCommand;

        public RelayCommand CloseCommand => _closeCommand;

        /// <summary>Việc chọn / phóng tới đang chạy (test chờ cho xong).</summary>
        internal Task CurrentShow { get; private set; } = Task.CompletedTask;

        internal CreatedSummary? Summary => _summary;

        /// <summary>Hiện thẻ cho các phần tử vừa tạo (không có phần tử nào thì không hiện).</summary>
        internal void Present(string documentKey, CreatedSummary summary)
        {
            if (summary == null || summary.Total == 0 || summary.Ids.Count == 0)
            {
                Close();
                return;
            }

            _version++;
            _documentKey = documentKey;
            _summary = summary;
            _feedback = string.Empty;
            RaiseAll();
        }

        internal int Version => _version;

        public void Close()
        {
            _version++;
            if (_summary == null && _feedback.Length == 0)
            {
                return;
            }

            _summary = null;
            _feedback = string.Empty;
            RaiseAll();
        }

        private void ShowAsync(bool zoom)
        {
            CreatedSummary? summary = _summary;
            if (summary == null || _busy)
            {
                return;
            }

            IReadOnlyList<long> ids = summary.Ids.Count > ToolLimits.ShowElementsMax ? summary.Ids.Take(ToolLimits.ShowElementsMax).ToList() : summary.Ids;
            int version = _version;
            _busy = true;
            RaiseAll();
            CurrentShow = Task.Run(async () =>
            {
                ElementViewResult result;
                try
                {
                    result = await _host.ShowAsync(_documentKey, ids, zoom).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    result = ElementViewResult.Failure();
                }

                _dispatcher.Post(() =>
                {
                    _busy = false;
                    if (version == _version)
                    {
                        _feedback = result.Failed || result.Shown == 0
                            ? ChatTexts.CreatedFailed
                            : result.Shown < summary.Total ? ChatTexts.CreatedMissing(result.Shown, summary.Total) : string.Empty;
                    }

                    RaiseAll();
                });
            });
        }

        private void RaiseAll()
        {
            OnPropertyChanged(nameof(IsOpen));
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Feedback));
            OnPropertyChanged(nameof(HasFeedback));
            _selectCommand.RaiseCanExecuteChanged();
            _zoomCommand.RaiseCanExecuteChanged();
        }
    }
}
