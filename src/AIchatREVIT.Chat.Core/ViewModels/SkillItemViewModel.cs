using System;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Một dòng trong danh sách "Skill vẽ": tên, nhãn, mô tả, ô bật / tắt và các nút. Việc thật do <see cref="SkillsPanelViewModel"/> làm.</summary>
    public sealed class SkillItemViewModel : ObservableObject
    {
        private readonly SkillsPanelViewModel _panel;
        private bool _isEnabled;
        private bool _hasExternalSession;

        internal SkillItemViewModel(SkillsPanelViewModel panel, SkillEntry entry, bool hasPrevious, bool hasExternalSession)
        {
            _panel = panel;
            Entry = entry;
            _isEnabled = entry.Enabled;
            HasPrevious = hasPrevious;
            _hasExternalSession = hasExternalSession;

            ViewCommand = new RelayCommand(() => _panel.View(this));
            EditCommand = new RelayCommand(() => _panel.Edit(this));
            OpenCommand = new RelayCommand(() => _panel.Open(this));
            ReadBackCommand = new RelayCommand(() => _panel.ReadBack(this));
            DeleteCommand = new RelayCommand(() => _panel.Delete(this), () => CanDelete);
            RestoreCommand = new RelayCommand(() => _panel.Restore(this), () => HasPrevious);
            ViewOriginCommand = new RelayCommand(() => _panel.ViewOrigin(this));
            ExportMarkdownCommand = new RelayCommand(() => _panel.Export(this, SkillExportFormat.Markdown));
            ExportFolderCommand = new RelayCommand(() => _panel.Export(this, SkillExportFormat.Folder));
            ExportZipCommand = new RelayCommand(() => _panel.Export(this, SkillExportFormat.Zip));
            ExportDocxCommand = new RelayCommand(() => _panel.Export(this, SkillExportFormat.Docx));
            ExportPdfCommand = new RelayCommand(() => _panel.Export(this, SkillExportFormat.Pdf), () => _panel.CanMakePdf);
        }

        public SkillEntry Entry { get; }

        public SkillId Id => Entry.Id;

        /// <summary>Mã Claude thấy (vd "default/luoi-truc-va-tang").</summary>
        public string IdText => Entry.Id.ToString();

        public string Name => Entry.Name;

        public string Description => Entry.Description;

        public string LabelText => SkillTexts.LabelText(Entry.Label);

        public string LabelToolTip => SkillTexts.LabelToolTip(Entry.Label);

        public bool IsUserOwned => Entry.IsUserOwned;

        public bool CanDelete => Entry.IsUserOwned;

        public bool HasPrevious { get; }

        public bool NeedsReview => Entry.NeedsReview;

        public bool OriginHasNewVersion => Entry.OriginHasNewVersion;

        public bool HasOrigin => Entry.Origin != null;

        public string OriginText => Entry.Origin == null ? string.Empty : SkillTexts.OriginText(Entry.Origin.Source);

        public string EditToolTip => Entry.IsUserOwned ? SkillTexts.EditToolTipUser : SkillTexts.EditToolTipCopy;

        /// <summary>Đang mở bằng ứng dụng ngoài trong phiên này (hiện nút "Lấy lại từ Word").</summary>
        public bool HasExternalSession
        {
            get => _hasExternalSession;
            internal set => SetProperty(ref _hasExternalSession, value);
        }

        /// <summary>Ô bật / tắt. Skill Admin chưa xem: bấm bật thì mở cửa sổ xem trước.</summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (_isEnabled == value)
                {
                    return;
                }

                bool applied = _panel.SetEnabled(this, value);
                if (applied)
                {
                    _isEnabled = value;
                }

                // Báo lại cả khi không đổi, để ô tích trên giao diện trở về đúng trạng thái.
                OnPropertyChanged();
            }
        }

        public RelayCommand ViewCommand { get; }

        public RelayCommand EditCommand { get; }

        public RelayCommand OpenCommand { get; }

        public RelayCommand ReadBackCommand { get; }

        public RelayCommand DeleteCommand { get; }

        public RelayCommand RestoreCommand { get; }

        public RelayCommand ViewOriginCommand { get; }

        public RelayCommand ExportMarkdownCommand { get; }

        public RelayCommand ExportFolderCommand { get; }

        public RelayCommand ExportZipCommand { get; }

        public RelayCommand ExportDocxCommand { get; }

        public RelayCommand ExportPdfCommand { get; }
    }

    /// <summary>
    /// Một lựa chọn trong "Mở bằng". Bước test tổng thể: nút chọn trong giao diện gắn hai chiều vào <see cref="IsSelected"/>
    /// (như bộ lọc nhãn). Trước đây nút chỉ đọc lựa chọn một lần lúc hiện, mã đổi lựa chọn sau đó (vd đang tạo PDF) thì nút
    /// vẫn đánh dấu lựa chọn cũ.
    /// </summary>
    public sealed class SkillOpenWithOption : ObservableObject
    {
        private bool _isSelected;

        public SkillOpenWithOption(SkillOpenWith kind, string text, bool isAvailable, string toolTip)
        {
            Kind = kind;
            Text = text;
            IsAvailable = isAvailable;
            ToolTip = toolTip;
        }

        public SkillOpenWith Kind { get; }

        public string Text { get; }

        public bool IsAvailable { get; }

        public string ToolTip { get; }

        /// <summary>Đang chọn. Đặt true là xin chọn lựa chọn này (mục Skill vẽ quyết định); đặt false thì bỏ qua: chỉ chọn lựa
        /// chọn khác mới bỏ chọn lựa chọn này.</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (value && !_isSelected)
                {
                    Select?.Invoke(this);
                }
            }
        }

        /// <summary>Mục Skill vẽ nhận yêu cầu chọn.</summary>
        internal Action<SkillOpenWithOption>? Select { get; set; }

        /// <summary>Đặt trạng thái và luôn báo cho giao diện (kể cả khi không đổi), để nút bị bấm mà bị từ chối trở lại đúng.</summary>
        internal void SetSelected(bool selected)
        {
            _isSelected = selected;
            OnPropertyChanged(nameof(IsSelected));
        }

        public override string ToString() => Text;
    }

    /// <summary>Một lựa chọn lọc danh sách theo nhãn (Tất cả, Default, You, Admin).</summary>
    public sealed class SkillLabelFilter : ObservableObject
    {
        private readonly Action<SkillLabelFilter> _select;
        private bool _isSelected;

        internal SkillLabelFilter(SkillLabel? label, string text, Action<SkillLabelFilter> select)
        {
            Label = label;
            Text = text;
            _select = select;
        }

        /// <summary>Nhãn được giữ lại; null là tất cả.</summary>
        public SkillLabel? Label { get; }

        public string Text { get; }

        /// <summary>Đang chọn (nút chọn trong giao diện gắn hai chiều vào đây).</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (value && !_isSelected)
                {
                    _select(this);
                }
                else if (!value)
                {
                    SetSelected(false);
                }
            }
        }

        public bool Matches(SkillLabel label) => Label == null || Label.Value == label;

        internal void SetSelected(bool selected) => SetProperty(ref _isSelected, selected, nameof(IsSelected));

        public override string ToString() => Text;
    }

    /// <summary>Một gợi ý khi gõ / ở ô nhập.</summary>
    public sealed class SkillSuggestion
    {
        public SkillSuggestion(string id, string description)
        {
            Id = id;
            Description = description;
        }

        public string Id { get; }

        public string Description { get; }

        /// <summary>Chữ chèn vào ô nhập khi chọn.</summary>
        public string InsertText => "/" + Id + " ";
    }

    /// <summary>Khung chat cho mục "Skill vẽ" dùng (ChatViewModel làm).</summary>
    public interface ISkillChatHost
    {
        /// <summary>Gửi một lượt đặc biệt; khi Claude trả lời xong (không lỗi) gọi <paramref name="onAnswer"/> trên luồng giao diện. False nếu đang bận.</summary>
        bool SendSkillDraftRequest(string shownText, string prompt, Action<string> onAnswer);

        /// <summary>Claude vừa đọc một skill (gọi trên luồng giao diện).</summary>
        void ReportSkillUsed(string skillId);
    }
}
