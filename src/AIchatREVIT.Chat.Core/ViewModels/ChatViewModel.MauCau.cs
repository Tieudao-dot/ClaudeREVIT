using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Tables;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Một câu trong "Câu của tôi": bấm thì điền vào ô nhập (chưa gửi); có nút xoá.</summary>
    public sealed class SavedPromptViewModel
    {
        internal SavedPromptViewModel(string text, RelayCommand use, RelayCommand remove)
        {
            Text = text;
            UseCommand = use;
            RemoveCommand = remove;
        }

        public string Text { get; }

        public RelayCommand UseCommand { get; }

        public RelayCommand RemoveCommand { get; }
    }

    /// <summary>
    /// Đợt UX 2, đợt B (U10): câu mẫu có chỗ trống và "Câu của tôi".
    /// <list type="bullet">
    /// <item>Câu mẫu có chỗ trống hiện cạnh các câu gợi ý (khung chat trống). Bấm thì mở hộp nhỏ với 2 đến 4 ô (số mét, tên tầng chọn từ danh sách tầng thật của
    /// dự án); bấm Điền thì ghép thành câu rồi điền vào ô nhập, chưa gửi, khách vẫn sửa được. Con số chỉ nằm trong chữ của câu, không đổi quy tắc an toàn.</item>
    /// <item>"Câu của tôi": dấu sao trên câu khách đã gửi lưu câu vào danh sách (tối đa <see cref="Ux2BLimits.SavedPromptsMax"/> câu, mỗi câu tối đa
    /// <see cref="Ux2BLimits.SavedPromptMaxChars"/> ký tự), lưu ở máy khách; lần sau hiện cạnh gợi ý. Không gửi đi đâu.</item>
    /// </list>
    /// </summary>
    public sealed partial class ChatViewModel
    {
        private readonly ObservableCollection<PromptTemplateItem> _promptTemplates = new ObservableCollection<PromptTemplateItem>();
        private readonly ObservableCollection<SavedPromptViewModel> _savedPrompts = new ObservableCollection<SavedPromptViewModel>();
        private PromptTemplateForm? _templateForm;
        private ISavedPromptsStore? _savedStore;
        private List<string> _savedTexts = new List<string>();

        /// <summary>Câu mẫu có chỗ trống (hiện cùng khối gợi ý).</summary>
        public ObservableCollection<PromptTemplateItem> PromptTemplates => _promptTemplates;

        public bool HasPromptTemplates => _promptTemplates.Count > 0;

        /// <summary>Hộp điền chỗ trống đang mở; null khi không mở.</summary>
        public PromptTemplateForm? TemplateForm => _templateForm;

        public bool HasTemplateForm => _templateForm != null;

        /// <summary>"Câu của tôi".</summary>
        public ObservableCollection<SavedPromptViewModel> SavedPrompts => _savedPrompts;

        public bool HasSavedPrompts => _savedPrompts.Count > 0;

        /// <summary>Hiện khối "Câu của tôi" cạnh gợi ý (cùng điều kiện với gợi ý: khung chat trống).</summary>
        public bool ShowSavedPrompts => ShowSavedAndTemplateArea && HasSavedPrompts;

        /// <summary>Hiện khối câu mẫu có chỗ trống cạnh gợi ý.</summary>
        public bool ShowPromptTemplates => ShowSavedAndTemplateArea && HasPromptTemplates;

        private bool ShowSavedAndTemplateArea =>
            !_disposed && !IsRunning && !IsInputLocked && _pendingTable == null && (_promptLibraryOpen || (!_hasUserMessages && InputText.Length == 0));

        private bool _promptLibraryOpen;

        /// <summary>
        /// Đợt UX 2, đợt C (chủ dự án chốt 15/12/2026 về U10): nút "Mẫu câu" ở thanh trên mở khối câu mẫu có chỗ trống và "Câu của tôi" bất cứ lúc nào, kể cả
        /// giữa cuộc trò chuyện. Tự đóng khi khách dùng một câu, gửi tin, hay Claude bắt đầu làm việc.
        /// </summary>
        public bool IsPromptLibraryOpen
        {
            get => _promptLibraryOpen;
            set
            {
                if (value && ShowQuickStart)
                {
                    // Đợt UX 3 (ý 9): cuộc trò chuyện trống thì câu mẫu đã ở khối "Bắt đầu nhanh": nút "Mẫu câu" chỉ trỏ về đó.
                    CloseOtherPanels(ChatPanel.PromptLibrary);
                    RequestQuickStart();
                    OnPropertyChanged();
                    return;
                }

                if (_promptLibraryOpen != value)
                {
                    _promptLibraryOpen = value;
                    OnPropertyChanged();
                    RaisePromptState();
                    if (value)
                    {
                        CloseOtherPanels(ChatPanel.PromptLibrary); // đợt UX 3 (ý 3)
                    }
                }
            }
        }

        /// <summary>Khối mở bằng nút "Mẫu câu" mà chưa có câu mẫu nào lẫn câu đã lưu: hiện một dòng giải thích thay vì trống.</summary>
        public bool ShowPromptLibraryEmpty => ShowSavedAndTemplateArea && _promptLibraryOpen && !HasPromptTemplates && !HasSavedPrompts;

        private void ClosePromptLibrary() => IsPromptLibraryOpen = false;

        /// <summary>Gắn nơi nhớ "Câu của tôi" (add-in thật). Không gắn thì dấu sao chỉ nhớ trong phiên.</summary>
        public void AttachSavedPrompts(ISavedPromptsStore store)
        {
            _savedStore = store ?? throw new ArgumentNullException(nameof(store));
            try
            {
                _savedTexts = store.Load().Take(Ux2BLimits.SavedPromptsMax).ToList();
            }
            catch (Exception)
            {
                _savedTexts = new List<string>();
            }

            RebuildSavedPrompts();
        }

        /// <summary>Dấu sao trên một câu khách đã gửi: lưu vào "Câu của tôi". Câu quá dài, trùng, hay danh sách đã đầy thì báo, không lưu.</summary>
        public void SavePrompt(string? text)
        {
            string value = (text ?? string.Empty).Trim();
            if (_disposed || value.Length == 0)
            {
                return;
            }

            if (value.Length > Ux2BLimits.SavedPromptMaxChars)
            {
                SetPromptNotice(ChatTexts.SavedPromptTooLong, true);
                return;
            }

            if (_savedTexts.Contains(value))
            {
                SetPromptNotice(ChatTexts.SavedPromptDuplicate, false);
                return;
            }

            if (_savedTexts.Count >= Ux2BLimits.SavedPromptsMax)
            {
                SetPromptNotice(ChatTexts.SavedPromptFull, true);
                return;
            }

            _savedTexts.Insert(0, value);
            bool saved = PersistSavedPrompts();
            RebuildSavedPrompts();
            SetPromptNotice(saved ? ChatTexts.SavedPromptSaved : ChatTexts.SavedPromptSaveFailed, !saved);
        }

        private void RemoveSavedPrompt(string text)
        {
            if (_savedTexts.Remove(text))
            {
                bool saved = PersistSavedPrompts();
                RebuildSavedPrompts();
                if (!saved)
                {
                    SetPromptNotice(ChatTexts.SavedPromptSaveFailed, true);
                }
            }
        }

        private bool PersistSavedPrompts()
        {
            if (_savedStore == null)
            {
                return true; // chỉ nhớ trong phiên
            }

            try
            {
                _savedStore.Save(_savedTexts);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void RebuildSavedPrompts()
        {
            _savedPrompts.Clear();
            foreach (string text in _savedTexts)
            {
                string chosen = text;
                _savedPrompts.Add(new SavedPromptViewModel(
                    chosen,
                    new RelayCommand(() =>
                    {
                        UseSuggestion(chosen);
                        ClosePromptLibrary();
                    }),
                    new RelayCommand(() => RemoveSavedPrompt(chosen))));
            }

            OnPropertyChanged(nameof(HasSavedPrompts));
            OnPropertyChanged(nameof(ShowSavedPrompts));
            RaiseQuickStartState(); // đợt UX 3 (ý 9)
        }

        /// <summary>Dựng lại danh sách câu mẫu có chỗ trống (khung chat và danh sách tầng của dự án đã đổi).</summary>
        private void RebuildPromptTemplates()
        {
            _promptTemplates.Clear();
            bool known = (_promptModel?.Snapshot.State ?? PromptModelState.Unknown) != PromptModelState.NoDocument
                && (_promptModel?.Snapshot.State ?? PromptModelState.Unknown) != PromptModelState.FamilyDocument;
            if (known)
            {
                foreach (PromptTemplateDefinition definition in PromptTemplateCatalog.All)
                {
                    PromptTemplateDefinition chosen = definition;
                    _promptTemplates.Add(new PromptTemplateItem(chosen.Preview, new RelayCommand(() => OpenTemplate(chosen))));
                }
            }

            OnPropertyChanged(nameof(HasPromptTemplates));
            OnPropertyChanged(nameof(ShowPromptTemplates));
        }

        private void OpenTemplate(PromptTemplateDefinition definition)
        {
            if (_disposed || IsRunning || IsInputLocked)
            {
                return;
            }

            PromptModelSnapshot snapshot = _promptModel?.Snapshot ?? PromptModelSnapshot.Unknown;
            IReadOnlyList<string> levels = snapshot.LevelNames;
            string lowest = snapshot.LowestLevel ?? ChatTexts.DefaultLowestLevel;
            string highest = levels.Count > 0 ? levels[levels.Count - 1] : lowest;
            var fields = new List<PromptFieldViewModel>();
            bool firstLevel = true;
            foreach (PromptFieldDefinition field in definition.Fields)
            {
                if (field.Kind == PromptFieldKind.Level)
                {
                    // Câu "tạo thêm tầng cao hơn …" gợi ý tầng cao nhất; các câu vẽ gợi ý tầng thấp nhất.
                    string initial = definition.Pattern.Contains("Tạo thêm") && firstLevel ? highest : lowest;
                    fields.Add(new PromptFieldViewModel(field, levels, initial));
                    firstLevel = false;
                }
                else
                {
                    fields.Add(new PromptFieldViewModel(field, new string[0], field.DefaultValue));
                }
            }

            _templateForm = new PromptTemplateForm(
                definition,
                fields,
                text =>
                {
                    InputText = text;
                    ClosePromptLibrary();
                },
                CloseTemplateForm);
            OnPropertyChanged(nameof(TemplateForm));
            OnPropertyChanged(nameof(HasTemplateForm));
        }

        private void CloseTemplateForm()
        {
            _templateForm = null;
            OnPropertyChanged(nameof(TemplateForm));
            OnPropertyChanged(nameof(HasTemplateForm));
        }
    }
}
