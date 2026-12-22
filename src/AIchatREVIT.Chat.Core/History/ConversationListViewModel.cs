using System;
using System.Collections.ObjectModel;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.History
{
    /// <summary>Hộp "Lưu cuộc trò chuyện" của Windows (đợt UX 2, đợt C, U16). Add-in: <c>WpfConversationExportDialog</c>; test: giả.</summary>
    public interface IConversationExportTarget
    {
        /// <summary>Hỏi khách nơi lưu; null nếu khách bấm Huỷ. Đuôi file (.md hoặc .txt) quyết định kiểu chữ xuất ra.</summary>
        string? ChoosePath(string suggestedFileName);
    }

    /// <summary>Một dòng trong danh sách các cuộc trò chuyện của file (đợt UX 2, đợt C, U16).</summary>
    public sealed class ConversationRowViewModel : ObservableObject
    {
        private bool _isRenaming;
        private string _editText = string.Empty;

        internal ConversationRowViewModel(
            string id, string line, bool isCurrent, RelayCommand open, RelayCommand export, RelayCommand delete, string title, Func<string, bool> rename, bool canRename = true)
        {
            CanRename = canRename;
            RenameCommand = new RelayCommand(() =>
            {
                EditText = title;
                IsRenaming = true;
            }, () => canRename);
            ConfirmRenameCommand = new RelayCommand(() =>
            {
                if (!canRename || !rename(EditText))
                {
                    IsRenaming = false; // tên trống: giữ tên cũ
                }
            });
            CancelRenameCommand = new RelayCommand(() => IsRenaming = false);
            Id = id;
            Title = title;
            Line = line;
            IsCurrent = isCurrent;
            OpenCommand = open;
            ExportCommand = export;
            DeleteCommand = delete;
        }

        public string Id { get; }

        /// <summary>Tên hiện tại của cuộc (đợt UX 3: để nhận lại đúng dòng đang đổi tên dở).</summary>
        internal string Title { get; }

        /// <summary>Mở lại ô đổi tên với chữ khách đang gõ dở.</summary>
        internal void ResumeRename(string text)
        {
            if (CanRename)
            {
                EditText = text;
                IsRenaming = true;
            }
        }

        /// <summary>"Tên — ngày — N tin (đang mở)".</summary>
        public string Line { get; }

        public bool IsCurrent { get; }

        /// <summary>Cuộc đang mở không có nút Mở lại và Xoá (xoá bằng "Xoá lịch sử của file này").</summary>
        public bool CanOpenOrDelete => !IsCurrent;

        public RelayCommand OpenCommand { get; }

        public RelayCommand ExportCommand { get; }

        public RelayCommand DeleteCommand { get; }

        public RelayCommand RenameCommand { get; }

        /// <summary>Đổi tên chỉ khi lịch sử bật và file Revit đã lưu (đổi tên ghi vào file lịch sử); không thì nút tắt và rê chuột thấy lý do.</summary>
        public bool CanRename { get; }

        public string RenameToolTip => CanRename ? ChatTexts.ConversationRenameToolTip : ChatTexts.ConversationRenameDisabledToolTip;

        public RelayCommand ConfirmRenameCommand { get; }

        public RelayCommand CancelRenameCommand { get; }

        /// <summary>Số ký tự tối đa của ô nhập tên (ô không cho gõ thêm quá số này).</summary>
        public int TitleMaxLength => HistoryLimits.TitleMaxChars;

        /// <summary>Đang sửa tên ở dòng này (hiện ô nhập thay cho chữ và các nút).</summary>
        public bool IsRenaming
        {
            get => _isRenaming;
            private set
            {
                if (SetProperty(ref _isRenaming, value))
                {
                    OnPropertyChanged(nameof(IsNotRenaming));
                }
            }
        }

        public bool IsNotRenaming => !_isRenaming;

        /// <summary>Chữ trong ô nhập tên; cắt ở <see cref="HistoryLimits.TitleMaxChars"/> ký tự.</summary>
        public string EditText
        {
            get => _editText;
            set
            {
                string text = value ?? string.Empty;
                if (text.Length > HistoryLimits.TitleMaxChars)
                {
                    text = text.Substring(0, HistoryLimits.TitleMaxChars);
                }

                SetProperty(ref _editText, text);
            }
        }
    }

    /// <summary>
    /// Danh sách "Các cuộc trò chuyện của file này" (đợt UX 2, đợt C, U16): cuộc đang mở và các cuộc đã cất của file dự án đang theo, tìm theo chữ,
    /// mở lại, xuất ra file, xoá từng cuộc. Việc thật nằm ở <see cref="ChatHistoryController"/> (<c>ChatHistoryController.Conversations.cs</c>);
    /// đây chỉ là dữ liệu cho giao diện. Không dính WPF.
    /// </summary>
    public sealed class ConversationListViewModel : ObservableObject
    {
        private readonly RelayCommand _closeCommand;
        private bool _isOpen;
        private string _query = string.Empty;
        private string _feedback = string.Empty;
        private string _stateText = string.Empty;
        private string _emptyText = string.Empty;

        internal ConversationListViewModel(Action<bool> openChanged, Action queryChanged)
        {
            Rows = new ObservableCollection<ConversationRowViewModel>();
            OpenChanged = openChanged;
            QueryChanged = queryChanged;
            _closeCommand = new RelayCommand(() => IsOpen = false);
        }

        private Action<bool> OpenChanged { get; }

        private Action QueryChanged { get; }

        public ObservableCollection<ConversationRowViewModel> Rows { get; }

        public RelayCommand CloseCommand => _closeCommand;

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (SetProperty(ref _isOpen, value))
                {
                    OpenChanged(value);
                }
            }
        }

        /// <summary>Chữ khách gõ ở ô tìm (cắt ở <see cref="HistoryLimits.SearchMaxChars"/> ký tự).</summary>
        public string Query
        {
            get => _query;
            set
            {
                string text = value ?? string.Empty;
                if (text.Length > HistoryLimits.SearchMaxChars)
                {
                    text = text.Substring(0, HistoryLimits.SearchMaxChars);
                }

                if (SetProperty(ref _query, text))
                {
                    QueryChanged();
                }
            }
        }

        /// <summary>Kết quả việc vừa làm (mở lại, xuất, xoá, lỗi).</summary>
        public string Feedback
        {
            get => _feedback;
            internal set
            {
                if (SetProperty(ref _feedback, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasFeedback));
                }
            }
        }

        public bool HasFeedback => _feedback.Length > 0;

        /// <summary>Dòng nhắc khi lịch sử không được lưu (đang tắt hay file chưa lưu).</summary>
        public string StateText
        {
            get => _stateText;
            internal set
            {
                if (SetProperty(ref _stateText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasStateText));
                }
            }
        }

        public bool HasStateText => _stateText.Length > 0;

        /// <summary>Chữ khi danh sách trống ("Chưa có…" hay "Không có cuộc nào có chữ này").</summary>
        public string EmptyText
        {
            get => _emptyText;
            internal set
            {
                if (SetProperty(ref _emptyText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasEmptyText));
                }
            }
        }

        public bool HasEmptyText => _emptyText.Length > 0;

        internal void SetRows(System.Collections.Generic.IReadOnlyList<ConversationRowViewModel> rows)
        {
            Rows.Clear();
            foreach (ConversationRowViewModel row in rows)
            {
                Rows.Add(row);
            }
        }
    }
}
