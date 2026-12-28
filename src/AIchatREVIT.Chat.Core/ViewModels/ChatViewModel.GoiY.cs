using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Tables;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Một câu gợi ý trong khung chat trống: bấm thì điền vào ô nhập (không gửi).</summary>
    public sealed class PromptSuggestion
    {
        public PromptSuggestion(string text, RelayCommand useCommand)
        {
            Text = text ?? string.Empty;
            UseCommand = useCommand ?? throw new ArgumentNullException(nameof(useCommand));
        }

        public string Text { get; }

        public RelayCommand UseCommand { get; }
    }

    /// <summary>
    /// Phần đợt N8 của khung chat (thanh ngay trên ô nhập, <c>Views/PromptBar.xaml</c>):
    /// <list type="bullet">
    /// <item><b>Gợi ý câu lệnh mẫu</b> khi khung chat trống: câu chọn theo tình trạng mô hình (<see cref="IPromptModelInfo"/>),
    /// không gọi Claude; bấm thì điền vào ô nhập, không gửi.</item>
    /// <item><b>Làm lại câu trước</b>: điền lại câu cuối của khách vào ô nhập; không tự gửi, không tự Ctrl+Z (Đ10). Lượt đó đã
    /// ghi vào mô hình thì hiện câu nhắc bấm Ctrl+Z bao nhiêu lần.</item>
    /// <item><b>Đính kèm bảng</b>: chọn file .csv / .txt / .xlsx, xem trước, rồi mới chèn vào ô nhập dạng bảng Markdown; dán bảng
    /// từ Excel vào ô nhập thì tự đổi thành bảng Markdown. Bảng đi trong tin nhắn nên khách thấy đúng thứ gửi Claude.</item>
    /// </list>
    /// Phần này chỉ đọc trạng thái của khung chat qua sự kiện (danh sách tin nhắn, <see cref="IsRunning"/>, ô nhập), không đổi
    /// cách gửi / dừng; chỉ ghi vào <see cref="InputText"/> khi khách bấm.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private readonly ObservableCollection<PromptSuggestion> _promptSuggestions = new ObservableCollection<PromptSuggestion>();
        private RelayCommand _redoLastCommand = null!;
        private RelayCommand _attachTableCommand = null!;
        private RelayCommand _insertTableCommand = null!;
        private RelayCommand _discardTableCommand = null!;
        private IPromptModelInfo? _promptModel;
        private ITablePicker? _tablePicker;
        private PromptModelSnapshot? _shownSnapshot;
        private string _shownSelectionKey = string.Empty;
        private string? _lastUserText;
        private int? _turnStartSteps;
        private bool _hasUserMessages;
        private string _promptNotice = string.Empty;
        private bool _isPromptNoticeError;
        private TableAttachment? _pendingTable;
        private bool _isReadingTable;

        /// <summary>Câu gợi ý đang có (tối đa <see cref="PromptLimits.MaxPromptSuggestions"/>).</summary>
        public ObservableCollection<PromptSuggestion> PromptSuggestions => _promptSuggestions;

        /// <summary>
        /// Gợi ý ở cuộc trò chuyện trống (nằm trong khối "Bắt đầu nhanh"): chưa có câu nào của khách, ô nhập trống, không đang chạy.
        /// Sau khi đã chat thì là <see cref="ShowSuggestionLine"/> (đợt UX 3, ý 16).
        /// </summary>
        public bool ShowPromptSuggestions =>
            !_disposed && !IsRunning && !IsInputLocked && !_hasUserMessages && InputText.Length == 0 && _pendingTable == null
            && _promptSuggestions.Count > 0;

        /// <summary>Nút "Làm lại câu trước".</summary>
        public RelayCommand RedoLastCommand => _redoLastCommand;

        /// <summary>Đã có câu của khách để làm lại (nút hiện; bấm được khi không đang chạy).</summary>
        public bool HasLastUserText => _lastUserText != null && !_disposed;

        public bool CanRedoLast => _lastUserText != null && !_disposed && !IsRunning && !IsInputLocked;

        /// <summary>Có hộp chọn file bảng (add-in thật); không có thì nút "Đính kèm bảng" ẩn.</summary>
        public bool HasTablePicker => _tablePicker != null;

        public RelayCommand AttachTableCommand => _attachTableCommand;

        public bool CanAttachTable => _tablePicker != null && !_disposed && !_isReadingTable && !IsInputLocked;

        /// <summary>Bảng vừa đọc, đang chờ khách xem trước (Chèn / Bỏ).</summary>
        public TableAttachment? PendingTable => _pendingTable;

        public bool HasPendingTable => _pendingTable != null;

        public string PendingTableTitle => _pendingTable == null
            ? string.Empty
            : ChatTexts.TablePreviewTitle(_pendingTable.SourceName, _pendingTable.Table.DataRowCount, _pendingTable.Table.ColumnCount);

        /// <summary>Đúng phần chữ sẽ chèn vào ô nhập.</summary>
        public string PendingTableText => _pendingTable?.Markdown ?? string.Empty;

        public RelayCommand InsertTableCommand => _insertTableCommand;

        public RelayCommand DiscardTableCommand => _discardTableCommand;

        /// <summary>Dòng thông báo trên ô nhập (câu nhắc Ctrl+Z, đã đổi bảng dán, lỗi đọc bảng…); trống thì ẩn.</summary>
        public string PromptNotice => _promptNotice;

        public bool HasPromptNotice => _promptNotice.Length > 0;

        public bool IsPromptNoticeError => _isPromptNoticeError;

        /// <summary>Việc đọc bảng đang chạy (để test chờ cho xong).</summary>
        internal Task CurrentTableRead { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Gắn nguồn tình trạng mô hình (gợi ý, số bước Ctrl+Z) và hộp chọn file bảng. Thiếu cái nào thì phần đó dùng mặc định:
        /// gợi ý chung, không có câu nhắc Ctrl+Z, không có nút "Đính kèm bảng".
        /// </summary>
        public void AttachPromptTools(IPromptModelInfo? model, ITablePicker? tablePicker)
        {
            if (_promptModel != null)
            {
                _promptModel.Changed -= OnPromptModelChanged;
            }

            _promptModel = model;
            _tablePicker = tablePicker;
            if (model != null)
            {
                model.Changed += OnPromptModelChanged;
            }

            RefreshPromptSuggestions();
            RaisePromptState();
        }

        /// <summary>
        /// Khách vừa dán chữ vào ô nhập: nếu là bảng chép từ Excel (tab, nhiều dòng, cùng số cột) thì trả bảng Markdown để chèn
        /// thay chữ gốc và báo số dòng / cột; không phải bảng thì false (dán như thường).
        /// </summary>
        public bool TryConvertPastedTable(string? text, out string markdown)
        {
            markdown = string.Empty;
            if (_disposed || !DelimitedTableReader.TryParsePasted(text, out TableData? table) || table == null)
            {
                return false;
            }

            var attachment = new TableAttachment(string.Empty, table);
            markdown = attachment.Markdown;
            SetPromptNotice(ChatTexts.TablePasted(table.DataRowCount, table.ColumnCount), false);
            return true;
        }

        private void InitGoiY()
        {
            _redoLastCommand = new RelayCommand(RedoLast, () => CanRedoLast);
            _attachTableCommand = new RelayCommand(AttachTable, () => CanAttachTable);
            _insertTableCommand = new RelayCommand(InsertPendingTable, () => _pendingTable != null && !_disposed);
            _discardTableCommand = new RelayCommand(DiscardPendingTable, () => _pendingTable != null);
            Messages.CollectionChanged += OnMessagesChangedGoiY;
            PropertyChanged += OnOwnPropertyChangedGoiY;
            RefreshPromptSuggestions();
        }

        private void RedoLast()
        {
            string? text = _lastUserText;
            if (text == null || !CanRedoLast)
            {
                return;
            }

            InputText = text;
            int steps = LastTurnUndoSteps();
            SetPromptNotice(steps > 0 ? ChatTexts.RedoUndoHint(steps) : string.Empty, false);
        }

        /// <summary>Số bước Ctrl+Z lượt cuối đã ghi vào mô hình (và chưa bị hoàn tác); không biết thì 0.</summary>
        internal int LastTurnUndoSteps()
        {
            IPromptModelInfo? model = _promptModel;
            if (model == null || !_turnStartSteps.HasValue)
            {
                return 0;
            }

            return Math.Max(0, model.AddinUndoSteps - _turnStartSteps.Value);
        }

        private void AttachTable()
        {
            ITablePicker? picker = _tablePicker;
            if (picker == null || !CanAttachTable)
            {
                return;
            }

            string? path = picker.PickTableFile();
            if (string.IsNullOrEmpty(path) || _disposed)
            {
                return;
            }

            _isReadingTable = true;
            SetPromptNotice(ChatTexts.TableReading, false);
            RaisePromptState();

            // Đọc ngoài luồng giao diện (file tới 5 MB, .xlsx giải nén tới 20 MB): Revit không bị đơ.
            CurrentTableRead = Task.Run(() =>
            {
                TableAttachment? result = null;
                string? error = null;
                try
                {
                    result = TableFileReader.Read(path!);
                }
                catch (TableException ex)
                {
                    error = ex.Message;
                }
                catch (Exception ex)
                {
                    error = ChatTexts.TableUnexpected + ex.GetType().Name;
                }

                _dispatcher.Post(() => FinishTableRead(result, error));
            });
        }

        private void FinishTableRead(TableAttachment? result, string? error)
        {
            _isReadingTable = false;
            if (_disposed)
            {
                return;
            }

            if (result == null)
            {
                SetPromptNotice(error ?? ChatTexts.TableEmpty, true);
            }
            else
            {
                _pendingTable = result;
                SetPromptNotice(string.Empty, false);
            }

            RaisePromptState();
        }

        private void InsertPendingTable()
        {
            TableAttachment? table = _pendingTable;
            if (table == null || _disposed)
            {
                return;
            }

            _pendingTable = null;
            string current = InputText.TrimEnd();
            InputText = (current.Length > 0 ? current + "\n\n" : string.Empty) + table.Markdown;
            SetPromptNotice(ChatTexts.TableInserted, false);
            RaisePromptState();
        }

        private void DiscardPendingTable()
        {
            _pendingTable = null;
            SetPromptNotice(string.Empty, false);
            RaisePromptState();
        }

        private void UseSuggestion(string text)
        {
            if (_disposed || IsRunning || IsInputLocked)
            {
                return;
            }

            InputText = text;
        }

        private void OnPromptModelChanged(object? sender, EventArgs e)
        {
            _dispatcher.Post(() =>
            {
                if (_disposed)
                {
                    if (_promptModel != null)
                    {
                        _promptModel.Changed -= OnPromptModelChanged;
                    }

                    return;
                }

                RefreshPromptSuggestions();
            });
        }

        private void RefreshPromptSuggestions()
        {
            PromptModelSnapshot snapshot = _promptModel?.Snapshot ?? PromptModelSnapshot.Unknown;
            string selectionKey = SelectionSuggestionKey();
            if (ReferenceEquals(snapshot, _shownSnapshot) && selectionKey == _shownSelectionKey)
            {
                return;
            }

            _shownSnapshot = snapshot;
            _shownSelectionKey = selectionKey;
            _promptSuggestions.Clear();
            foreach (string text in SelectionSuggestions().Concat(ChatTexts.PromptSuggestionsFor(snapshot)).Distinct().Take(PromptLimits.MaxPromptSuggestions))
            {
                string chosen = text;
                _promptSuggestions.Add(new PromptSuggestion(chosen, new RelayCommand(() => UseSuggestion(chosen))));
            }

            OnPropertyChanged(nameof(ShowPromptSuggestions));
            RebuildPromptTemplates(); // đợt UX 2, đợt B (U10)
            RaiseQuickStartState(); // đợt UX 3 (ý 9, 16)
        }

        private void OnMessagesChangedGoiY(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                // "Cuộc trò chuyện mới": không còn câu để làm lại, câu nhắc cũ hết nghĩa.
                _lastUserText = null;
                _turnStartSteps = null;
                SetPromptNotice(string.Empty, false);
            }
            else if (e.NewItems != null)
            {
                foreach (ChatMessageViewModel message in e.NewItems.OfType<ChatMessageViewModel>())
                {
                    if (message.Role == ChatRole.User)
                    {
                        _lastUserText = message.TypedText ?? message.Text; // feedback F2: làm lại câu, không kèm dòng tên file
                        if (!IsRunning)
                        {
                            // Tin của khách thêm ngoài một lượt (vd hiện lại lịch sử): chưa biết lượt đó ghi gì vào mô hình.
                            _turnStartSteps = null;
                        }
                    }
                }
            }

            _hasUserMessages = Messages.Any(m => m.Role == ChatRole.User);
            RaisePromptState();
        }

        private void OnOwnPropertyChangedGoiY(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(IsRunning):
                    if (IsRunning)
                    {
                        // Lượt mới bắt đầu: nhớ số bước Ctrl+Z hiện có; câu nhắc của lượt trước hết nghĩa.
                        _turnStartSteps = _promptModel?.AddinUndoSteps;
                        if (!_isReadingTable)
                        {
                            SetPromptNotice(string.Empty, false);
                        }
                    }

                    RaisePromptState();
                    break;
                case nameof(InputText):
                case nameof(IsInputLocked):
                case nameof(CanSend):
                    RaisePromptState();
                    break;
            }
        }

        private void SetPromptNotice(string text, bool isError)
        {
            text = text ?? string.Empty;
            if (_promptNotice == text && _isPromptNoticeError == isError)
            {
                return;
            }

            _promptNotice = text;
            _isPromptNoticeError = isError;
            OnPropertyChanged(nameof(PromptNotice));
            OnPropertyChanged(nameof(HasPromptNotice));
            OnPropertyChanged(nameof(IsPromptNoticeError));
        }

        private void RaisePromptState()
        {
            OnPropertyChanged(nameof(ShowPromptSuggestions));
            OnPropertyChanged(nameof(ShowPromptTemplates)); // đợt UX 2, đợt B (U10)
            OnPropertyChanged(nameof(ShowSavedPrompts));
            OnPropertyChanged(nameof(ShowPromptLibraryEmpty)); // đợt UX 2, đợt C
            RaiseQuickStartState(); // đợt UX 3 (ý 9, 16)
            OnPropertyChanged(nameof(HasLastUserText));
            OnPropertyChanged(nameof(CanRedoLast));
            OnPropertyChanged(nameof(HasTablePicker));
            OnPropertyChanged(nameof(CanAttachTable));
            OnPropertyChanged(nameof(PendingTable));
            OnPropertyChanged(nameof(HasPendingTable));
            OnPropertyChanged(nameof(PendingTableTitle));
            OnPropertyChanged(nameof(PendingTableText));
            _redoLastCommand.RaiseCanExecuteChanged();
            _attachTableCommand.RaiseCanExecuteChanged();
            _insertTableCommand.RaiseCanExecuteChanged();
            _discardTableCommand.RaiseCanExecuteChanged();
        }
    }
}
