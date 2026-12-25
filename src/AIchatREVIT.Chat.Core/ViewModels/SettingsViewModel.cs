using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Theming;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Phần của bảng Cài đặt (để mở thẳng tới đúng phần).</summary>
    public enum SettingsSection
    {
        Account,
        Model,
        Effort,
        Options,
        Diagnostics,
    }

    /// <summary>Một dòng chọn trong Cài đặt (model hoặc mức suy nghĩ): tên, một câu giải thích, đang chọn hay không.</summary>
    public sealed class SettingsChoiceViewModel : ObservableObject
    {
        private readonly Action<SettingsChoiceViewModel> _select;
        private bool _isSelected;

        internal SettingsChoiceViewModel(string? key, string name, string description, Action<SettingsChoiceViewModel> select)
        {
            Key = key;
            Name = name;
            Description = description;
            _select = select;
        }

        /// <summary>Tên model (đã kiểm) hoặc tên mức suy nghĩ; null là "Theo Claude Code".</summary>
        public string? Key { get; }

        public string Name { get; }

        public string Description { get; }

        public bool HasDescription => Description.Length > 0;

        /// <summary>Bấm dòng đang chọn thì vẫn là đang chọn (chọn một trong nhiều, không bỏ chọn).</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (value)
                {
                    _select(this);
                }
                else
                {
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
        }

        internal void SetSelected(bool selected)
        {
            if (_isSelected != selected)
            {
                _isSelected = selected;
                OnPropertyChanged(nameof(IsSelected));
            }
        }
    }

    /// <summary>
    /// Bảng Cài đặt của khung chat (đợt cải thiện UX, nhóm A): Tài khoản, Model, Mức suy nghĩ, Tuỳ chọn. Không dính WPF. Phần tài
    /// khoản dùng chung việc đăng nhập / đăng xuất của <see cref="ChatViewModel"/>; model và mức suy nghĩ lưu qua
    /// <see cref="IChatPreferencesStore"/> và đặt vào <see cref="ClaudeCodeOptions.RunPreferences"/> cho lượt sau.
    /// </summary>
    public sealed partial class SettingsViewModel : ObservableObject
    {
        private readonly ChatViewModel _owner;
        private readonly RelayCommand _copyCommand;
        private readonly RelayCommand _closeCommand;
        private IChatPreferencesStore? _store;
        private Action<ClaudeRunPreferences>? _apply;
        private ChatPreferences _current = ChatPreferences.Default;
        private IReadOnlyList<ModelChoice> _modelChoices = ClaudeModelCatalog.Fallback;
        private bool _isOpen;
        private bool _modelsLoaded;
        private bool _modelsLoading;
        private bool _saveFailed;
        private string? _copyFeedback;

        internal SettingsViewModel(ChatViewModel owner)
        {
            _owner = owner;
            _copyCommand = new RelayCommand(Copy, () => _owner.CopyableCommand != null);
            _closeCommand = new RelayCommand(() => IsOpen = false);
            InitDiagnostics();
            BuildModels();
            BuildEfforts();
        }

        /// <summary>Báo khung nhìn cuộn tới một phần (khi mở thẳng tới phần đó).</summary>
        public event EventHandler<SettingsSection>? SectionRequested;

        public ObservableCollection<SettingsChoiceViewModel> Models { get; } = new ObservableCollection<SettingsChoiceViewModel>();

        public ObservableCollection<SettingsChoiceViewModel> Efforts { get; } = new ObservableCollection<SettingsChoiceViewModel>();

        /// <summary>Bảng đang mở.</summary>
        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (SetProperty(ref _isOpen, value) && value)
                {
                    EnsureModelsLoaded();
                    RefreshAbout();
                }
            }
        }

        /// <summary>Mở bảng (tới thẳng một phần nếu có).</summary>
        public void Open(SettingsSection? section = null)
        {
            IsOpen = true;
            if (section.HasValue)
            {
                SectionRequested?.Invoke(this, section.Value);
            }
        }

        public RelayCommand CloseCommand => _closeCommand;

        // ---- Tài khoản ----
        public bool HasAccount => _owner.HasAccount;

        public string StatusText => _owner.HasAccount ? _owner.AccountText : ChatTexts.SettingsNoAccount;

        public string? StatusDetail => _owner.AccountDetail;

        public bool HasStatusDetail => !string.IsNullOrEmpty(_owner.AccountDetail);

        public string PlanLine => ChatTexts.SettingsPlanLine(_owner.CurrentPlan);

        public bool HasPlanLine => PlanLine.Length > 0;

        public bool HasPlanWarning => _owner.PlanNotUsable;

        public string PlanWarning => ChatTexts.AccountPlanNotUsableLine;

        public RelayCommand LoginCommand => _owner.LoginCommand;

        public RelayCommand LogoutCommand => _owner.LogoutCommand;

        public RelayCommand RefreshAccountCommand => _owner.RefreshAccountCommand;

        /// <summary>Cài ngầm không được: hiện lệnh để khách tự cài và nút "Chép lệnh cài".</summary>
        public bool HasCopyableCommand => _owner.CopyableCommand != null;

        public string? CopyableCommand => _owner.CopyableCommand;

        public RelayCommand CopyCommand => _copyCommand;

        public string? CopyFeedback
        {
            get => _copyFeedback;
            private set
            {
                if (SetProperty(ref _copyFeedback, value))
                {
                    OnPropertyChanged(nameof(HasCopyFeedback));
                }
            }
        }

        public bool HasCopyFeedback => !string.IsNullOrEmpty(_copyFeedback);

        // ---- Model và mức suy nghĩ ----
        public bool ModelsLoading
        {
            get => _modelsLoading;
            private set
            {
                if (SetProperty(ref _modelsLoading, value))
                {
                    OnPropertyChanged(nameof(ModelsStatus));
                }
            }
        }

        /// <summary>"Đang lấy danh sách model…" khi đang hỏi Claude Code; rỗng khi xong.</summary>
        public string ModelsStatus => _modelsLoading ? ChatTexts.SettingsModelLoading : string.Empty;

        /// <summary>Model đang chọn; null là "Theo Claude Code".</summary>
        public string? SelectedModel => _current.Model;

        public ClaudeEffort SelectedEffort => _current.Effort;

        /// <summary>Lần ghi gần nhất không được (hiện một dòng báo; lựa chọn vẫn dùng đến khi đóng Revit).</summary>
        public bool SaveFailed
        {
            get => _saveFailed;
            private set => SetProperty(ref _saveFailed, value);
        }

        public string SaveFailedText => ChatTexts.SettingsSaveFailed;

        // ---- Cỡ chữ (đợt UX 2, U14) ----

        /// <summary>Báo khi mức cỡ chữ đổi (cả lúc đọc lại từ file đã lưu); khung chat đổi theme theo. Tham số là phần trăm.</summary>
        public event EventHandler<int>? FontScaleChanged;

        /// <summary>Mức cỡ chữ đang dùng, phần trăm (85, 100, 115, 130, 150).</summary>
        public int FontScalePercent => _current.FontScalePercent;

        public string FontScaleText => ChatTexts.SettingsFontScaleValue(_current.FontScalePercent);

        public bool CanIncreaseFont => _current.FontScalePercent < ChatFontScale.MaxPercent;

        public bool CanDecreaseFont => _current.FontScalePercent > ChatFontScale.MinPercent;

        public RelayCommand IncreaseFontCommand => _increaseFontCommand ?? (_increaseFontCommand = new RelayCommand(() => StepFont(+1), () => CanIncreaseFont));

        public RelayCommand DecreaseFontCommand => _decreaseFontCommand ?? (_decreaseFontCommand = new RelayCommand(() => StepFont(-1), () => CanDecreaseFont));

        /// <summary>Tăng (+1) hay giảm (-1) một mức cỡ chữ và nhớ cho lần sau (Ctrl + lăn chuột trong khung chat cũng gọi vào đây).</summary>
        public void StepFont(int steps)
        {
            int next = ChatFontScale.Step(_current.FontScalePercent, steps);
            if (next != _current.FontScalePercent)
            {
                Commit(_current.WithFontScale(next));
            }
        }

        /// <summary>Về cỡ chữ 100%.</summary>
        public void ResetFont()
        {
            if (_current.FontScalePercent != ChatFontScale.DefaultPercent)
            {
                Commit(_current.WithFontScale(ChatFontScale.DefaultPercent));
            }
        }

        private RelayCommand? _increaseFontCommand;
        private RelayCommand? _decreaseFontCommand;
        private int _announcedFontScale = ChatFontScale.DefaultPercent;

        private void SyncFontScale()
        {
            OnPropertyChanged(nameof(FontScalePercent));
            OnPropertyChanged(nameof(FontScaleText));
            OnPropertyChanged(nameof(CanIncreaseFont));
            OnPropertyChanged(nameof(CanDecreaseFont));
            _increaseFontCommand?.RaiseCanExecuteChanged();
            _decreaseFontCommand?.RaiseCanExecuteChanged();
            if (_announcedFontScale != _current.FontScalePercent)
            {
                _announcedFontScale = _current.FontScalePercent;
                FontScaleChanged?.Invoke(this, _announcedFontScale);
            }
        }

        // ---- Thử nghiệm ----

        /// <summary>
        /// Công tắc thử nghiệm "nạp lệnh theo nhu cầu" (mặc định tắt). Có hiệu lực từ lượt chat sau, không cần đóng Revit; không
        /// hỏi lại, bật tắt tuỳ ý.
        /// </summary>
        public bool OnDemandToolsEnabled
        {
            get => _current.OnDemandTools;
            set
            {
                if (value != _current.OnDemandTools)
                {
                    Commit(_current.WithOnDemandTools(value));
                    OnPropertyChanged(nameof(OnDemandToolsEnabled));
                    OnPropertyChanged(nameof(OnDemandToolsStateText));
                }
            }
        }

        public string OnDemandToolsStateText => _current.OnDemandTools ? ChatTexts.SettingsHistoryOn : ChatTexts.SettingsHistoryOff;

        /// <summary>
        /// Công tắc thử nghiệm "nút Hoàn tác tự động" (đợt LV1-HT, mặc định TẮT cho tới khi chủ dự án thử thành công trên Revit thật): bật thì nút
        /// Hoàn tác tự bấm Undo / Redo của Revit; tắt thì nút chỉ hướng dẫn Ctrl+Z. Có hiệu lực ngay, bật tắt tuỳ ý.
        /// </summary>
        public bool AutoUndoEnabled
        {
            get => _current.AutoUndo;
            set
            {
                if (value != _current.AutoUndo)
                {
                    Commit(_current.WithAutoUndo(value));
                    OnPropertyChanged(nameof(AutoUndoEnabled));
                    OnPropertyChanged(nameof(AutoUndoStateText));
                }
            }
        }

        public string AutoUndoStateText => _current.AutoUndo ? ChatTexts.SettingsHistoryOn : ChatTexts.SettingsHistoryOff;

        /// <summary>Feedback F3: tiếng báo khi một thẻ chờ trả lời (mặc định bật).</summary>
        public bool AnswerSoundEnabled
        {
            get => !_current.MuteAnswerSound;
            set
            {
                if (value == _current.MuteAnswerSound)
                {
                    Commit(_current.WithMuteAnswerSound(!value));
                    OnPropertyChanged(nameof(AnswerSoundEnabled));
                    OnPropertyChanged(nameof(AnswerSoundStateText));
                }
            }
        }

        public string AnswerSoundStateText => _current.MuteAnswerSound ? ChatTexts.SettingsHistoryOff : ChatTexts.SettingsHistoryOn;

        /// <summary>Khách đã xem lời báo của ô "Tự động" (nhớ theo máy; không bật được gì).</summary>
        internal bool AutoWarningSeen => _current.AutoWarningSeen;

        internal void MarkAutoWarningSeen() => Commit(_current.WithAutoWarningSeen());

        // ---- Tuỳ chọn ----
        public bool HasHistoryToggle => _owner.History != null;

        public bool CanChangeHistory => _owner.History?.ToggleEnabledCommand.CanExecute(null) ?? false;

        public string HistoryStateText => _owner.History?.StateText ?? string.Empty;

        /// <summary>Công tắc "Lưu lịch sử trò chuyện" (cùng công tắc với menu Lịch sử).</summary>
        public bool HistoryEnabled
        {
            get => _owner.History?.IsEnabled ?? false;
            set
            {
                ChatHistoryController? history = _owner.History;
                if (history != null && value != history.IsEnabled && history.ToggleEnabledCommand.CanExecute(null))
                {
                    history.ToggleEnabledCommand.Execute(null);
                }

                OnPropertyChanged(nameof(HistoryEnabled));
            }
        }

        /// <summary>Việc lấy danh sách model đang chạy (để test chờ).</summary>
        internal Task ModelsTask { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Gắn nơi nhớ lựa chọn và nơi áp lựa chọn vào lượt chạy sau. Đọc lựa chọn đã lưu và áp ngay (lượt đầu đã dùng lựa chọn đó).
        /// </summary>
        internal void AttachPreferences(IChatPreferencesStore store, Action<ClaudeRunPreferences> apply)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
            _current = store.Load();
            _owner.SyncUndoFeature(_current.AutoUndo);
            _apply(_current.ToRunPreferences());
            BuildModels();
            BuildEfforts();
            OnPropertyChanged(nameof(SelectedModel));
            OnPropertyChanged(nameof(SelectedEffort));
            OnPropertyChanged(nameof(OnDemandToolsEnabled));
            OnPropertyChanged(nameof(OnDemandToolsStateText));
            OnPropertyChanged(nameof(AutoUndoEnabled));
            OnPropertyChanged(nameof(AutoUndoStateText));
            OnPropertyChanged(nameof(AnswerSoundEnabled));
            OnPropertyChanged(nameof(AnswerSoundStateText));
            SyncFontScale();
        }

        /// <summary>Lịch sử trò chuyện vừa được gắn: nghe đổi của công tắc.</summary>
        internal void HistoryAttached(ChatHistoryController history)
        {
            history.PropertyChanged += (s, e) =>
            {
                OnPropertyChanged(nameof(HistoryEnabled));
                OnPropertyChanged(nameof(CanChangeHistory));
                OnPropertyChanged(nameof(HistoryStateText));
            };
            OnPropertyChanged(nameof(HasHistoryToggle));
            OnPropertyChanged(nameof(HistoryEnabled));
            OnPropertyChanged(nameof(CanChangeHistory));
            OnPropertyChanged(nameof(HistoryStateText));
        }

        /// <summary>Tài khoản đổi (trạng thái, gói, lệnh chép, đăng nhập xong / đăng xuất): làm mới các dòng của phần Tài khoản.</summary>
        internal void AccountChanged(bool listMayDiffer)
        {
            if (listMayDiffer)
            {
                _modelsLoaded = false; // Gói khác thì danh sách model có thể khác: hỏi lại lần mở sau.
            }

            OnPropertyChanged(nameof(HasAccount));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusDetail));
            OnPropertyChanged(nameof(HasStatusDetail));
            OnPropertyChanged(nameof(PlanLine));
            OnPropertyChanged(nameof(HasPlanLine));
            OnPropertyChanged(nameof(HasPlanWarning));
            OnPropertyChanged(nameof(HasCopyableCommand));
            OnPropertyChanged(nameof(CopyableCommand));
            if (_owner.CopyableCommand == null)
            {
                CopyFeedback = null;
            }

            _copyCommand.RaiseCanExecuteChanged();
        }

        private void Copy()
        {
            string? command = _owner.CopyableCommand;
            Action<string>? writer = _owner.ClipboardWriter;
            if (command == null || writer == null)
            {
                return;
            }

            try
            {
                writer(command);
                CopyFeedback = ChatTexts.SettingsCopied;
            }
            catch (Exception)
            {
                CopyFeedback = null; // Bộ nhớ tạm đang bị chương trình khác giữ: bấm lại được.
            }
        }

        private void BuildEfforts()
        {
            Efforts.Clear();
            AddEffort(ClaudeEffort.Default, ChatTexts.SettingsFollowClaudeCode, ChatTexts.SettingsFollowEffortDescription);
            AddEffort(ClaudeEffort.Low, ChatTexts.EffortLowName, ChatTexts.EffortLowDescription);
            AddEffort(ClaudeEffort.Medium, ChatTexts.EffortMediumName, ChatTexts.EffortMediumDescription);
            AddEffort(ClaudeEffort.High, ChatTexts.EffortHighName, ChatTexts.EffortHighDescription);
        }

        private void AddEffort(ClaudeEffort effort, string name, string description)
        {
            var choice = new SettingsChoiceViewModel(ChatPreferencesFile.EffortName(effort), name, description, SelectEffort);
            choice.SetSelected(effort == _current.Effort);
            Efforts.Add(choice);
        }

        private void BuildModels()
        {
            Models.Clear();
            var follow = new SettingsChoiceViewModel(null, ChatTexts.SettingsFollowClaudeCode, ChatTexts.SettingsFollowModelDescription, SelectModel);
            follow.SetSelected(_current.Model == null);
            Models.Add(follow);

            bool found = _current.Model == null;
            foreach (ModelChoice model in _modelChoices)
            {
                var choice = new SettingsChoiceViewModel(model.Id, model.DisplayName, model.Description, SelectModel);
                bool selected = string.Equals(model.Id, _current.Model, StringComparison.Ordinal);
                choice.SetSelected(selected);
                found |= selected;
                Models.Add(choice);
            }

            if (!found)
            {
                // Model đã lưu mà danh sách không có (vd danh sách do Claude Code báo thay đổi): vẫn hiện để khách thấy và đổi lại được.
                var custom = new SettingsChoiceViewModel(_current.Model, _current.Model!, ChatTexts.SettingsCustomModelDescription, SelectModel);
                custom.SetSelected(true);
                Models.Add(custom);
            }
        }

        private void SelectModel(SettingsChoiceViewModel choice)
        {
            foreach (SettingsChoiceViewModel other in Models)
            {
                other.SetSelected(ReferenceEquals(other, choice));
            }

            Commit(_current.WithModel(choice.Key));
        }

        private void SelectEffort(SettingsChoiceViewModel choice)
        {
            foreach (SettingsChoiceViewModel other in Efforts)
            {
                other.SetSelected(ReferenceEquals(other, choice));
            }

            Commit(_current.WithEffort(ChatPreferencesFile.ParseEffort(choice.Key)));
        }

        private void Commit(ChatPreferences next)
        {
            _current = next;
            _owner.SyncUndoFeature(next.AutoUndo);
            _apply?.Invoke(next.ToRunPreferences());
            OnPropertyChanged(nameof(SelectedModel));
            OnPropertyChanged(nameof(SelectedEffort));
            SyncFontScale();
            if (_store == null)
            {
                return;
            }

            try
            {
                _store.Save(next);
                SaveFailed = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                SaveFailed = true;
            }
        }

        /// <summary>Lần mở đầu (và sau khi đổi tài khoản): hỏi Claude Code danh sách model; không được thì giữ danh sách cố định.</summary>
        private void EnsureModelsLoaded()
        {
            IAccountSetupService? setup = _owner.SetupService;
            if (setup == null || _modelsLoaded || _modelsLoading)
            {
                return;
            }

            _modelsLoaded = true;
            ModelsLoading = true;
            ModelsTask = Task.Run(async () =>
            {
                IReadOnlyList<ModelChoice>? choices = null;
                try
                {
                    choices = await setup.GetModelChoicesAsync(_owner.AccountCancellationToken).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Không hỏi được: dùng danh sách cố định.
                }

                _owner.PostToUi(() =>
                {
                    if (choices != null && choices.Count > 0)
                    {
                        _modelChoices = choices;
                        BuildModels();
                    }

                    ModelsLoading = false;
                });
            });
        }
    }
}
