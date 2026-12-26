using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Hộp chọn thư mục của Windows (test dùng bản giả). Gọi trên luồng giao diện; null là khách bấm huỷ.</summary>
    public interface IProjectFolderPicker
    {
        string? PickFolder();
    }

    /// <summary>
    /// Bảng "Dự án", dòng "Dự án: …" và các thẻ của thư mục dự án. Thuộc tính và danh sách chỉ đổi trên luồng giao diện; mọi việc đọc
    /// ghi đĩa chạy trên luồng nền. Không gọi Revit API. Trợ lý chỉ tới được <see cref="Offer"/>: mọi việc ghi, gắn, chọn bản đều do
    /// cú bấm của khách. Không đi qua <c>ApprovalBroker</c>; xoá và gỡ hỏi lại ngay trong bảng.
    /// </summary>
    public sealed class ProjectPanelViewModel : ObservableObject, IProjectIdeaSink, IDisposable
    {
        private readonly ProjectSession _session;
        private readonly IUiDispatcher _dispatcher;
        private readonly IProjectFolderPicker _picker;
        private string _areaMessage = string.Empty;
        private Func<bool>? _confirmDropsEditor;

        /// <summary>Mã file vừa lưu thành → file đầu chuỗi, để "Lưu thành" liền hai lần trước khi trả lời vẫn hỏi cho file cuối.</summary>
        private readonly Dictionary<string, ProjectIdentity> _savedFrom = new Dictionary<string, ProjectIdentity>(StringComparer.Ordinal);
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private readonly object _tasksGate = new object();
        private readonly List<Task> _tasks = new List<Task>();
        private readonly Dictionary<string, RuleFolderState> _states = new Dictionary<string, RuleFolderState>(StringComparer.Ordinal);
        private readonly HashSet<string> _folderChecks = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _folderTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _checking = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _checkAgain = new HashSet<string>(StringComparer.Ordinal);
        private List<ProjectInfo> _list = new List<ProjectInfo>();
        private ProjectIdentity _file = ProjectIdentity.None;
        private int _generation;
        private bool _checkActivePending;
        private int _pendingCards;
        private volatile bool _disposed;

        private bool _isOpen;
        private string? _selectedId;
        private string _busyText = string.Empty;
        private string _message = string.Empty;
        private bool _isError;
        private string _newName = string.Empty;
        private string? _pickedFolder;
        private string _renameText = string.Empty;
        private bool _canRestore;
        private string _confirmText = string.Empty;
        private Action? _confirmed;
        private string? _confirmProjectId;
        private string _editorOriginalName = string.Empty;
        private string _editorOriginalText = string.Empty;
        private readonly HashSet<string> _dismissed = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _changedRules = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _isEditing;
        private string _editorName = string.Empty;
        private string _editorText = string.Empty;
        private string? _editorRuleId;
        private string? _editorProjectId;
        private string? _editorHash;
        private bool _editorStale;
        private string? _importProjectId;
        private string _activeLine = string.Empty;
        private string? _activeProjectId;
        private bool _applyRules;
        private bool _isSwitchBusy;
        private bool _shownAvailable;

        public ProjectPanelViewModel(ProjectSession session, IUiDispatcher dispatcher, IProjectFolderPicker picker)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _picker = picker ?? throw new ArgumentNullException(nameof(picker));
            _shownAvailable = session.Allowed;
            session.AccessChanged += OnAccessChanged;
            ClearAreaMessageCommand = new RelayCommand(() => SetAreaMessage(string.Empty));
            ToggleCommand = new RelayCommand(() => IsOpen = !IsOpen);
            CloseCommand = new RelayCommand(() => IsOpen = false);
            PickFolderCommand = new RelayCommand(PickFolder, () => !IsBusy);
            CreateCommand = new RelayCommand(Create, () => !IsBusy && NewName.Trim().Length > 0 && _pickedFolder != null);
            BindCommand = new RelayCommand(Bind, () => !IsBusy && CanBind);
            UnbindCommand = new RelayCommand(Unbind, () => !IsBusy && CanUnbind);
            RenameCommand = new RelayCommand(Rename, () => !IsBusy && HasSelected && RenameText.Trim().Length > 0);
            RemoveCommand = new RelayCommand(Remove, () => !IsBusy && HasSelected);
            RestoreCommand = new RelayCommand(Restore, () => !IsBusy && CanRestore);
            ConfirmYesCommand = new RelayCommand(ConfirmYes, () => !IsBusy);
            ConfirmNoCommand = new RelayCommand(ClearConfirm);
            NewRuleCommand = new RelayCommand(NewRule, () => !IsBusy && HasSelected);
            FindRulesCommand = new RelayCommand(() => FindImportable(_selectedId, true), () => !IsBusy && HasSelected);
            SaveRuleCommand = new RelayCommand(SaveRule, () => !IsBusy && IsEditing && !_editorStale);
            CancelEditCommand = new RelayCommand(CloseEditor, () => !IsBusy);
            ReloadRuleCommand = new RelayCommand(ReloadRule, () => !IsBusy && _editorStale);
            ImportCommand = new RelayCommand(Import, () => !IsBusy && ImportRows.Any(r => r.IsChosen));
            SkipImportCommand = new RelayCommand(ClearImport, () => !IsBusy);
        }

        public ObservableCollection<ProjectRowViewModel> Projects { get; } = new ObservableCollection<ProjectRowViewModel>();

        public ObservableCollection<ProjectRuleRowViewModel> Rules { get; } = new ObservableCollection<ProjectRuleRowViewModel>();

        public ObservableCollection<string> BoundFileNames { get; } = new ObservableCollection<string>();

        public ObservableCollection<ProjectImportRowViewModel> ImportRows { get; } = new ObservableCollection<ProjectImportRowViewModel>();

        public ObservableCollection<ProjectIdeaCardViewModel> IdeaCards { get; } = new ObservableCollection<ProjectIdeaCardViewModel>();

        public ObservableCollection<ProjectConflictViewModel> Conflicts { get; } = new ObservableCollection<ProjectConflictViewModel>();

        public ObservableCollection<ProjectSaveAsViewModel> SaveAsCards { get; } = new ObservableCollection<ProjectSaveAsViewModel>();

        /// <summary>
        /// Kết quả của các thẻ (đã thêm ý, đã gắn file, đã cập nhật bản trong thư mục): hiện ngay trên khung chat, cả khi bảng đóng và
        /// không có lượt chat nào đang chạy.
        /// </summary>
        public string AreaMessage => _areaMessage;

        public bool HasAreaMessage => _areaMessage.Length > 0;

        public RelayCommand ClearAreaMessageCommand { get; }

        public RelayCommand ToggleCommand { get; }

        public RelayCommand CloseCommand { get; }

        public RelayCommand PickFolderCommand { get; }

        public RelayCommand CreateCommand { get; }

        public RelayCommand BindCommand { get; }

        public RelayCommand UnbindCommand { get; }

        public RelayCommand RenameCommand { get; }

        public RelayCommand RemoveCommand { get; }

        public RelayCommand RestoreCommand { get; }

        public RelayCommand ConfirmYesCommand { get; }

        public RelayCommand ConfirmNoCommand { get; }

        public RelayCommand NewRuleCommand { get; }

        public RelayCommand FindRulesCommand { get; }

        public RelayCommand SaveRuleCommand { get; }

        public RelayCommand CancelEditCommand { get; }

        public RelayCommand ReloadRuleCommand { get; }

        public RelayCommand ImportCommand { get; }

        public RelayCommand SkipImportCommand { get; }

        /// <summary>
        /// Máy được dùng tính năng (quyền theo máy). CHỖ DUY NHẤT giao diện dựa vào để ẩn: nút thư mục, dòng "Dự án:", công tắc, bảng, mọi thẻ,
        /// dòng Trợ giúp và cụm trong câu cảnh báo "Tự động". Không được thì ẩn hẳn, không đọc, không ghi.
        /// </summary>
        public bool IsAvailable => _session.Allowed;

        private void OnAccessChanged(object? sender, EventArgs e) => Post(RefreshAccess);

        /// <summary>Quyền vừa đổi (luồng giao diện): tắt thì đóng bảng và quên dòng dự án; bật lại thì đọc lại.</summary>
        private void RefreshAccess()
        {
            bool available = IsAvailable;
            if (available == _shownAvailable)
            {
                return;
            }

            _shownAvailable = available;
            if (!available)
            {
                IsOpen = false;
                ClearConfirm();
                SetActive(null);
            }

            OnPropertyChanged(nameof(IsAvailable));
            if (available)
            {
                Refresh(checkActive: true);
            }
        }

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (value && !IsAvailable)
                {
                    RefreshAccess();
                    return;
                }

                if (SetProperty(ref _isOpen, value))
                {
                    if (value)
                    {
                        // Khách chủ động mở bảng: thẻ đã "Để sau" hiện lại.
                        Recall(_activeProjectId);
                        Recall(_selectedId);
                        Refresh();
                        Check(_activeProjectId);
                        if (_selectedId != _activeProjectId)
                        {
                            Check(_selectedId);
                        }
                    }
                    else
                    {
                        ClearConfirm();
                    }
                }
            }
        }

        public bool IsBusy => _busyText.Length > 0;

        public string BusyText => _busyText;

        public string Message => _message;

        public bool HasMessage => _message.Length > 0;

        public bool IsError => _isError;

        public bool IsListEmpty => Projects.Count == 0 && !_canRestore && !_isError;

        public bool CanRestore
        {
            get => _canRestore;
            private set
            {
                if (SetProperty(ref _canRestore, value))
                {
                    OnPropertyChanged(nameof(IsListEmpty));
                    RaiseCommands();
                }
            }
        }

        public string NewName
        {
            get => _newName;
            set
            {
                if (SetProperty(ref _newName, value ?? string.Empty))
                {
                    CreateCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public string PickedFolderText => _pickedFolder ?? ChatTexts.ProjectNoFolderPicked;

        public bool HasSelected => Selected != null;

        public string SelectedName => Selected == null ? string.Empty : ProjectIdeas.OneLine(Selected.Name);

        public string SelectedFolder => Selected?.Folder ?? string.Empty;

        public string RenameText
        {
            get => _renameText;
            set
            {
                if (SetProperty(ref _renameText, value ?? string.Empty))
                {
                    RenameCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasNoRules => HasSelected && Rules.Count == 0;

        /// <summary>File đang mở gắn được vào dự án đang chọn.</summary>
        public bool CanBind => Selected != null && _file.IsSaved && BoundTo() == null;

        public bool CanUnbind => Selected != null && _file.IsSaved && BoundTo()?.Id == Selected.Id;

        public string BindHint
        {
            get
            {
                if (_file.IsNone)
                {
                    return ChatTexts.ProjectNoFile;
                }

                if (!_file.IsSaved)
                {
                    return ChatTexts.ProjectBindNeedsSave;
                }

                ProjectInfo? holder = BoundTo();
                return holder != null && holder.Id != _selectedId ? ChatTexts.ProjectBoundElsewhere(ProjectIdeas.OneLine(holder.Name)) : string.Empty;
            }
        }

        public bool HasBindHint => BindHint.Length > 0;

        /// <summary>Câu hỏi lại; việc sắp làm mà bỏ chữ đang sửa chưa lưu thì nói thêm (tính cả chữ gõ sau khi câu hỏi hiện).</summary>
        public string ConfirmText =>
            _confirmText.Length > 0 && _confirmDropsEditor?.Invoke() == true ? _confirmText + "\n" + ChatTexts.ProjectConfirmLosesText : _confirmText;

        public bool HasConfirm => _confirmText.Length > 0;

        public bool IsEditing => _isEditing;

        public bool IsEditingNew => _isEditing && _editorRuleId == null;

        public bool IsEditorStale => _editorStale;

        public string EditorName
        {
            get => _editorName;
            set
            {
                if (SetProperty(ref _editorName, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(ConfirmText));
                }
            }
        }

        public string EditorText
        {
            get => _editorText;
            set
            {
                if (SetProperty(ref _editorText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(EditorLength));
                    OnPropertyChanged(nameof(EditorHiddenText));
                    OnPropertyChanged(nameof(HasEditorHidden));
                    OnPropertyChanged(nameof(ConfirmText));
                }
            }
        }

        public string EditorLength => ChatTexts.ProjectRuleLength(ProjectRuleStore.Normalize(_editorText).Length);

        /// <summary>Báo (không xoá) ký tự ẩn trong ô sửa, cùng bộ nhận với thẻ hai bản lệch.</summary>
        public string EditorHiddenText
        {
            get
            {
                string text = ProjectRuleStore.Normalize(_editorText);
                int hidden = ProjectIdeas.Visible(text).Count(c => c == '\uFFFD') - text.Count(c => c == '\uFFFD');
                return _isEditing && hidden > 0 ? ChatTexts.ProjectRuleHidden(hidden) : string.Empty;
            }
        }

        public bool HasEditorHidden => EditorHiddenText.Length > 0;

        public bool HasImport => ImportRows.Count > 0;

        public string ActiveLine => _activeLine;

        public bool HasActiveProject => _activeProjectId != null;

        public bool IsSwitchBusy => _isSwitchBusy;

        public bool CanSwitch => !_isSwitchBusy;

        /// <summary>Công tắc "Áp dụng quy tắc dự án": ghi vào đúng chỗ TM3 đọc (<see cref="ProjectInfo.ApplyRules"/>).</summary>
        public bool ApplyRules
        {
            get => _applyRules;
            set
            {
                string? id = _activeProjectId;
                if (id == null || _isSwitchBusy || value == _applyRules || !IsAvailable)
                {
                    return;
                }

                _applyRules = value;
                SetSwitchBusy(true);
                OnPropertyChanged();
                Run(() => _session.Store.SetApplyRules(id, value), _ =>
                {
                    SetSwitchBusy(false);
                    Refresh();
                }, error =>
                {
                    SetSwitchBusy(false);
                    Report(error);
                    if (!IsOpen)
                    {
                        Notify(Explain(error)); // bảng đang đóng: công tắc tự bật lại thì phải nói vì sao
                    }

                    Refresh();
                });
            }
        }

        private ProjectInfo? Selected => _list.FirstOrDefault(p => p.Id == _selectedId);

        // ---------------- từ Revit và trợ lý ----------------

        /// <summary>File Revit đang hiện (luồng giao diện).</summary>
        public void SetActiveFile(ProjectIdentity? identity)
        {
            ProjectIdentity next = identity ?? ProjectIdentity.None;
            if (string.Equals(_file.RuntimeKey, next.RuntimeKey, StringComparison.Ordinal)
                && string.Equals(_file.HistoryCode, next.HistoryCode, StringComparison.Ordinal))
            {
                return;
            }

            _file = next;
            ClearConfirm();
            SetActive(null);
            RaiseSelection();
            Refresh(checkActive: true);
        }

        /// <summary>Sau "Lưu thành": file cũ thuộc dự án và file mới chưa gắn thì hỏi bằng thẻ. Không chặn.</summary>
        public void OnSavedAs(ProjectIdentity oldFile, ProjectIdentity newFile)
        {
            if (!IsAvailable || oldFile == null || newFile == null || !oldFile.IsSaved || !newFile.IsSaved
                || string.Equals(oldFile.HistoryCode, newFile.HistoryCode, StringComparison.Ordinal))
            {
                return;
            }

            ProjectIdentity first = _savedFrom.TryGetValue(oldFile.HistoryCode!, out ProjectIdentity? earlier) ? earlier : oldFile;
            _savedFrom[newFile.HistoryCode!] = first;
            Run(() =>
            {
                // File vừa rời đi chưa gắn (thẻ của nó chưa được trả lời): hỏi theo file đầu chuỗi.
                ProjectIdentity source = oldFile;
                ProjectInfo? holder = _session.Store.FindByFile(source);
                if (holder == null)
                {
                    source = first;
                    holder = _session.Store.FindByFile(source);
                }

                return holder == null || _session.Store.FindByFile(newFile) != null ? ((ProjectInfo, ProjectIdentity)?)null : (holder, source);
            }, found =>
            {
                if (found == null)
                {
                    return;
                }

                (ProjectInfo project, ProjectIdentity source) = found.Value;

                foreach (ProjectSaveAsViewModel stale in SaveAsCards.Where(c => c.NewFile.HistoryCode == newFile.HistoryCode).ToList())
                {
                    SaveAsCards.Remove(stale);
                }

                SaveAsCards.Add(new ProjectSaveAsViewModel(source, newFile, project.Id, project.Name, BindSaveAs, DeclineSaveAs, () => !IsBusy));
            }, _ => { });
        }

        /// <summary>Lệnh đề xuất ý (luồng nền): xếp thẻ rồi trả ngay.</summary>
        public bool Offer(ProjectIdeaBatch batch)
        {
            if (_disposed || !IsAvailable || batch == null || batch.Ideas == null || batch.Ideas.Count == 0)
            {
                return false;
            }

            if (Interlocked.Increment(ref _pendingCards) > ProjectLimits.MaxPendingIdeaCards)
            {
                Interlocked.Decrement(ref _pendingCards);
                return false;
            }

            _dispatcher.Post(() =>
            {
                if (_disposed)
                {
                    return;
                }

                var card = new ProjectIdeaCardViewModel(batch, AddIdeas, RemoveIdeaCard);
                IdeaCards.Add(card);
                LoadTargets(card);
            });
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _session.AccessChanged -= OnAccessChanged;
            _confirmed = null;
            try
            {
                _cancel.Cancel();
            }
            catch (AggregateException)
            {
                // Lỗi trong hàm đăng ký huỷ: bỏ qua.
            }
        }

        /// <summary>Test: chờ mọi việc nền xong.</summary>
        internal async Task IdleAsync()
        {
            while (true)
            {
                Task[] pending;
                lock (_tasksGate)
                {
                    _tasks.RemoveAll(t => t.IsCompleted);
                    pending = _tasks.ToArray();
                }

                if (pending.Length == 0)
                {
                    return;
                }

                await Task.WhenAll(pending).ConfigureAwait(false);
            }
        }

        // ---------------- việc nền ----------------

        private void Run<T>(Func<T> work, Action<T> done, Action<Exception> failed)
        {
            Task task = Task.Run(() =>
            {
                T result;
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    Post(() => failed(ex));
                    return;
                }

                Post(() => done(result));
            });
            lock (_tasksGate)
            {
                _tasks.RemoveAll(t => t.IsCompleted);
                _tasks.Add(task);
            }
        }

        private void Post(Action action) => _dispatcher.Post(() =>
        {
            if (!_disposed)
            {
                action();
            }
        });

        /// <summary>Việc khách bấm: một việc một lúc (bấm đúp không chạy hai lần).</summary>
        private void Do<T>(string busy, Func<T> work, Action<T> done, Action<Exception>? failed = null)
        {
            if (IsBusy || _disposed || !IsAvailable)
            {
                return;
            }

            SetMessage(string.Empty, false);
            SetBusy(busy);
            Run(work, result =>
            {
                SetBusy(string.Empty);
                done(result);
            }, error =>
            {
                SetBusy(string.Empty);
                if (failed != null)
                {
                    failed(error);
                }
                else
                {
                    Report(error);
                    Refresh();
                }
            });
        }

        private static string Explain(Exception error)
        {
            switch (error)
            {
                case ProjectException project:
                    return ChatTexts.ProjectErrorText(project.Error);
                case TimeoutException _:
                    return ChatTexts.ProjectErrorText(ProjectError.FolderUnavailable);
                default:
                    return ChatTexts.ProjectErrorText(ProjectError.StoreUnavailable);
            }
        }

        private void Report(Exception error)
        {
            if (!(error is OperationCanceledException))
            {
                SetMessage(Explain(error), true);
            }
        }

        private void SetBusy(string text)
        {
            _busyText = text;
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(BusyText));
            RaiseCommands();
        }

        private void SetSwitchBusy(bool busy)
        {
            _isSwitchBusy = busy;
            OnPropertyChanged(nameof(IsSwitchBusy));
            OnPropertyChanged(nameof(CanSwitch));
        }

        private void Notify(string line) => SetAreaMessage(_areaMessage.Length == 0 ? line : _areaMessage + "\n" + line);

        private void SetAreaMessage(string text)
        {
            _areaMessage = text;
            OnPropertyChanged(nameof(AreaMessage));
            OnPropertyChanged(nameof(HasAreaMessage));
        }

        private void SetMessage(string text, bool error)
        {
            _message = text;
            _isError = error;
            OnPropertyChanged(nameof(Message));
            OnPropertyChanged(nameof(HasMessage));
            OnPropertyChanged(nameof(IsError));
            OnPropertyChanged(nameof(IsListEmpty));
        }

        private void RaiseCommands()
        {
            foreach (RelayCommand command in new[]
            {
                PickFolderCommand, CreateCommand, BindCommand, UnbindCommand, RenameCommand, RemoveCommand, RestoreCommand, ConfirmYesCommand,
                NewRuleCommand, FindRulesCommand, SaveRuleCommand, CancelEditCommand, ReloadRuleCommand, ImportCommand, SkipImportCommand,
            })
            {
                command.RaiseCanExecuteChanged();
            }

            foreach (ProjectSaveAsViewModel card in SaveAsCards)
            {
                card.YesCommand.RaiseCanExecuteChanged();
            }
        }

        // ---------------- danh sách ----------------

        private sealed class Loaded
        {
            public List<ProjectInfo> Projects = new List<ProjectInfo>();
            public ProjectInfo? Active;
            public Exception? Error;
            public bool CanRestore;
        }

        /// <summary>Đọc lại danh sách (luồng nền). Kết quả cũ hơn lần gọi sau thì bỏ.</summary>
        public void Refresh() => Refresh(false);

        private void Refresh(bool checkActive)
        {
            if (_disposed || !IsAvailable)
            {
                return;
            }

            _checkActivePending |= checkActive;
            int generation = ++_generation;
            ProjectIdentity file = _file;
            Run(() =>
            {
                var loaded = new Loaded();
                try
                {
                    loaded.Projects = _session.Store.Load().ToList();
                    loaded.Active = _session.Store.FindByFile(file);
                }
                catch (ProjectException ex)
                {
                    loaded.Error = ex;
                    loaded.CanRestore = ex.Error == ProjectError.StoreDamaged && _session.Store.CanRestorePrevious();
                }

                return loaded;
            }, loaded =>
            {
                if (generation != _generation || !IsAvailable)
                {
                    return; // bản mới hơn sẽ tới
                }

                Apply(loaded);
                if (_checkActivePending)
                {
                    _checkActivePending = false;
                    Check(_activeProjectId);
                }
            }, Report);
        }

        private void Apply(Loaded loaded)
        {
            _list = loaded.Projects;
            CanRestore = loaded.CanRestore;
            if (loaded.Error != null)
            {
                Report(loaded.Error);
            }

            if (_selectedId == null || _list.All(p => p.Id != _selectedId))
            {
                _selectedId = loaded.Active?.Id;
                _renameText = SelectedName;
            }

            Projects.Clear();
            foreach (ProjectInfo project in _list)
            {
                var row = new ProjectRowViewModel(project.Id, project.Name, project.Folder, project.BoundFiles.Count, Select)
                {
                    IsSelected = project.Id == _selectedId,
                };
                if (_folderTexts.TryGetValue(project.Folder, out string? text))
                {
                    row.FolderText = text;
                }

                Projects.Add(row);
                if (IsOpen)
                {
                    CheckFolder(project.Folder);
                }
            }

            SetActive(loaded.Active);
            RaiseSelection();
            OnPropertyChanged(nameof(IsListEmpty));
            foreach (ProjectIdeaCardViewModel card in IdeaCards)
            {
                LoadTargets(card);
            }

            // Dự án đổi tên khi thẻ còn mở: thẻ hiện tên mới.
            foreach (ProjectInfo project in _list)
            {
                foreach (ProjectIdeaCardViewModel card in IdeaCards.Where(c => c.ProjectId == project.Id))
                {
                    card.SetProjectName(project.Name);
                }

                foreach (ProjectConflictViewModel card in Conflicts.Where(c => c.ProjectId == project.Id))
                {
                    card.SetProjectName(project.Name);
                }

                foreach (ProjectSaveAsViewModel card in SaveAsCards.Where(c => c.ProjectId == project.Id))
                {
                    card.SetProjectName(project.Name);
                }
            }

            // Thẻ của dự án hay quy tắc không còn thì bỏ.
            foreach (ProjectConflictViewModel conflict in Conflicts.ToList())
            {
                if (loaded.Error == null && !_list.Any(p => p.Id == conflict.ProjectId && p.RuleList.Any(r => r.Id == conflict.RuleId)))
                {
                    Conflicts.Remove(conflict);
                }
            }
        }

        private void CheckFolder(string folder)
        {
            if (!_folderChecks.Add(folder))
            {
                return;
            }

            CancellationToken token = _cancel.Token;
            Run(() => _session.Store.CheckFolder(folder, token), problem => FolderChecked(folder, problem), _ => FolderChecked(folder, ProjectError.FolderUnavailable));
        }

        private void FolderChecked(string folder, ProjectError? problem)
        {
            _folderChecks.Remove(folder);
            string text = problem == null ? ChatTexts.ProjectFolderOk : ChatTexts.ProjectErrorText(problem.Value);
            _folderTexts[folder] = text;
            foreach (ProjectRowViewModel row in Projects.Where(r => r.Folder == folder))
            {
                row.FolderText = text;
            }
        }

        private ProjectInfo? BoundTo() => !_file.IsSaved ? null : _list.FirstOrDefault(p => p.BoundFiles.Any(f => f.Matches(_file)));

        private void SetActive(ProjectInfo? project)
        {
            _activeProjectId = project?.Id;
            _activeLine = project == null ? string.Empty : ChatTexts.ProjectLine(ProjectIdeas.OneLine(project.Name));
            if (!_isSwitchBusy)
            {
                _applyRules = project?.ApplyRules ?? false;
                OnPropertyChanged(nameof(ApplyRules));
            }

            OnPropertyChanged(nameof(ActiveLine));
            OnPropertyChanged(nameof(HasActiveProject));
        }

        private void Select(string id)
        {
            if (_selectedId == id)
            {
                return;
            }

            if (_isEditing)
            {
                SetMessage(ChatTexts.ProjectRuleFinishEditing, true); // không bỏ mất chữ khách đang gõ
                return;
            }

            _selectedId = id;
            foreach (ProjectRowViewModel row in Projects)
            {
                row.IsSelected = row.Id == id;
            }

            ClearConfirm();
            CloseEditor();
            ClearImport();
            _renameText = SelectedName;
            RaiseSelection();
            Recall(id);
            Check(id);
        }

        private void RaiseSelection()
        {
            // Bảng vừa sang dự án khác (kể cả không qua cú bấm chọn): bỏ câu hỏi và danh sách nhập còn dang dở của dự án trước.
            if (_importProjectId != null && _importProjectId != _selectedId)
            {
                ClearImport();
            }

            if (_confirmProjectId != null && _confirmProjectId != _selectedId)
            {
                ClearConfirm();
            }

            ProjectInfo? selected = Selected;
            Rules.Clear();
            BoundFileNames.Clear();
            if (selected != null)
            {
                foreach (RuleInfo rule in selected.RuleList)
                {
                    Rules.Add(new ProjectRuleRowViewModel(rule.Id, rule.Name, rule.Enabled,
                        _states.TryGetValue(selected.Id + rule.Id, out RuleFolderState state) ? state : (RuleFolderState?)null,
                        Enable, Edit, Delete, WriteBack));
                }

                foreach (BoundFile file in selected.BoundFiles)
                {
                    BoundFileNames.Add(ProjectIdeas.OneLine(file.Name));
                }
            }

            foreach (string name in new[]
            {
                nameof(HasSelected), nameof(SelectedName), nameof(SelectedFolder), nameof(RenameText), nameof(HasNoRules), nameof(CanBind),
                nameof(CanUnbind), nameof(BindHint), nameof(HasBindHint),
            })
            {
                OnPropertyChanged(name);
            }

            RaiseCommands();
        }

        // ---------------- dự án ----------------

        private void PickFolder()
        {
            string? folder;
            try
            {
                folder = _picker.PickFolder();
            }
            catch (Exception)
            {
                SetMessage(ChatTexts.ProjectFolderPickerFailed, true); // khác khách bấm Huỷ (null): phải nói
                return;
            }

            if (folder != null && folder.Trim().Length > 0)
            {
                _pickedFolder = folder;
                OnPropertyChanged(nameof(PickedFolderText));
                CreateCommand.RaiseCanExecuteChanged();
            }
        }

        private void Create()
        {
            if (_isEditing)
            {
                SetMessage(ChatTexts.ProjectRuleFinishEditing, true);
                return;
            }

            string name = NewName;
            string folder = _pickedFolder!;
            CancellationToken token = _cancel.Token;
            Do(ChatTexts.ProjectChecking, () => _session.Store.Create(name, folder, token), project =>
            {
                _newName = string.Empty;
                _pickedFolder = null;
                OnPropertyChanged(nameof(NewName));
                OnPropertyChanged(nameof(PickedFolderText));
                ClearImport();
                _selectedId = project.Id;
                _renameText = ProjectIdeas.OneLine(project.Name);
                SetMessage(ChatTexts.ProjectCreated(_renameText), false);
                Refresh();
                FindImportable(project.Id, false);
            }, error =>
            {
                Report(error);
                if (error is ProjectException project && project.ProjectId != null)
                {
                    _selectedId = project.ProjectId;
                    _renameText = SelectedName;
                }

                Refresh();
            });
        }

        private void Bind()
        {
            string id = _selectedId!;
            ProjectIdentity file = _file;
            Do(ChatTexts.ProjectWorking, () => _session.Store.BindFile(id, file), _ => Refresh(checkActive: true));
        }

        private void Unbind()
        {
            ProjectIdentity file = _file;
            Do(ChatTexts.ProjectWorking, () =>
            {
                _session.Store.UnbindFile(file);
                return true;
            }, _ => Refresh());
        }

        private void Rename()
        {
            string id = _selectedId!;
            string name = RenameText;
            Do(ChatTexts.ProjectWorking, () => _session.Store.Rename(id, name), _ => Refresh());
        }

        private void Remove()
        {
            string id = _selectedId!;
            Ask(id, ChatTexts.ProjectRemoveQuestion(SelectedName), () => Do(ChatTexts.ProjectWorking, () =>
            {
                _session.Store.Remove(id);
                return true;
            }, _ =>
            {
                CloseEditor();
                ClearImport();
                _selectedId = null;
                Refresh();
            }), () => EditorChanged);
        }

        private void Restore() => Ask(null, ChatTexts.ProjectRestoreQuestion, () => Do(ChatTexts.ProjectWorking, () => _session.Store.RestorePrevious(), _ =>
        {
            CanRestore = false;
            Refresh();
        }));

        private void BindSaveAs(ProjectSaveAsViewModel card)
        {
            if (!SaveAsCards.Contains(card))
            {
                return;
            }

            Do(ChatTexts.ProjectWorking, () =>
            {
                // File cũ đã đổi dự án từ lúc hỏi: không gắn vào dự án khác với dự án ghi trên thẻ.
                if (_session.Store.FindByFile(card.OldFile)?.Id != card.ProjectId)
                {
                    throw new ProjectException(ProjectError.ProjectNotFound);
                }

                return _session.Store.BindSaveAs(card.OldFile, card.NewFile);
            }, _ =>
            {
                SaveAsCards.Remove(card);
                Notify(ChatTexts.ProjectSaveAsDone(card.FileName, card.ProjectName));
                Refresh(checkActive: true);
            }, error =>
            {
                SaveAsCards.Remove(card);
                Report(error);
                Notify(Explain(error));
            });
        }

        private bool EditorChanged => _isEditing && (_editorText != _editorOriginalText || _editorName != _editorOriginalName);

        private void DeclineSaveAs(ProjectSaveAsViewModel card)
        {
            // Đã từ chối gắn file này: lưu tiếp từ nó thì không hỏi theo chuỗi cũ nữa.
            _savedFrom.Remove(card.NewFile.HistoryCode!);
            SaveAsCards.Remove(card);
        }

        private void Ask(string? projectId, string question, Action confirmed, Func<bool>? dropsEditor = null)
        {
            _confirmDropsEditor = dropsEditor;
            _confirmProjectId = projectId;
            _confirmText = question;
            _confirmed = confirmed;
            OnPropertyChanged(nameof(ConfirmText));
            OnPropertyChanged(nameof(HasConfirm));
        }

        private void ConfirmYes()
        {
            Action? action = _confirmed;
            ClearConfirm();
            action?.Invoke();
        }

        private void ClearConfirm()
        {
            _confirmed = null;
            _confirmProjectId = null;
            _confirmDropsEditor = null;
            _confirmText = string.Empty;
            OnPropertyChanged(nameof(ConfirmText));
            OnPropertyChanged(nameof(HasConfirm));
        }

        // ---------------- quy tắc ----------------

        private void Enable(ProjectRuleRowViewModel row, bool enabled)
        {
            if (!IsAvailable)
            {
                return;
            }

            string id = _selectedId!;
            Run(() =>
            {
                _session.Rules.SetEnabled(id, row.Id, enabled);
                return true;
            }, _ => Refresh(), error =>
            {
                Report(error);
                Refresh();
            });
        }

        /// <summary>Đang gõ dở mà chưa lưu: không mở quy tắc khác đè lên.</summary>
        private bool HoldsTypedText()
        {
            if (!_isEditing || (_editorText == _editorOriginalText && _editorName == _editorOriginalName))
            {
                return false;
            }

            SetMessage(ChatTexts.ProjectRuleFinishEditing, true);
            return true;
        }

        private void NewRule()
        {
            if (HoldsTypedText())
            {
                return;
            }

            OpenEditor(_selectedId, null, string.Empty, string.Empty, null);
        }

        private void Edit(ProjectRuleRowViewModel row)
        {
            if (HoldsTypedText())
            {
                return;
            }

            string id = _selectedId!;
            Do(ChatTexts.ProjectWorking, () => _session.Rules.Read(id, row.Id), read =>
            {
                // Khách đã sang dự án khác trong lúc đọc: không mở quy tắc của dự án cũ dưới tên dự án mới.
                if (id == _selectedId && !HoldsTypedText())
                {
                    OpenEditor(id, row.Id, row.Name, read.Text, read.Hash);
                }
            });
        }

        private void OpenEditor(string? projectId, string? ruleId, string name, string text, string? hash)
        {
            _editorProjectId = projectId;
            _editorRuleId = ruleId;
            _editorName = name;
            _editorText = text;
            _editorOriginalName = name;
            _editorOriginalText = text;
            _editorHash = hash;
            _editorStale = false;
            _isEditing = true;
            RaiseEditor();
        }

        private void CloseEditor()
        {
            _isEditing = false;
            _editorStale = false;
            _editorRuleId = null;
            _editorProjectId = null;
            _editorText = string.Empty;
            _editorName = string.Empty;
            RaiseEditor();
        }

        private void RaiseEditor()
        {
            foreach (string name in new[]
            {
                nameof(IsEditing), nameof(IsEditingNew), nameof(IsEditorStale), nameof(EditorName), nameof(EditorText), nameof(EditorLength),
                nameof(EditorHiddenText), nameof(HasEditorHidden), nameof(ConfirmText),
            })
            {
                OnPropertyChanged(name);
            }

            RaiseCommands();
        }

        private void SaveRule()
        {
            string project = _editorProjectId!;
            string? rule = _editorRuleId;
            string name = EditorName;
            string text = EditorText;
            string? hash = _editorHash;
            CancellationToken token = _cancel.Token;
            Do(ChatTexts.ProjectWorking,
                () => rule == null ? _session.Rules.Create(project, name, text, token) : _session.Rules.Save(project, rule, text, hash, token),
                result =>
                {
                    if (EditorText == text && EditorName == name)
                    {
                        CloseEditor();
                    }
                    else
                    {
                        // Khách gõ tiếp trong lúc đang lưu (ổ mạng chậm): giữ ô sửa, lần lưu sau nối vào bản vừa lưu.
                        _editorRuleId = result.Rule.Id;
                        _editorHash = result.Hash;
                        _editorOriginalText = text;
                        _editorOriginalName = result.Rule.Name;
                        _editorName = result.Rule.Name;
                        RaiseEditor();
                    }

                    string saved = ProjectIdeas.OneLine(result.Rule.Name);
                    string state = ChatTexts.ProjectRuleState(result.Folder);
                    SetMessage(ChatTexts.ProjectRuleSaved(saved) + (state.Length == 0 ? string.Empty : " " + state), false);
                    _states[project + result.Rule.Id] = result.Folder;
                    Refresh();
                    if (result.Folder != RuleFolderState.InSync)
                    {
                        Check(project);
                    }
                },
                error =>
                {
                    Report(error);
                    if (error is ProjectException changed && changed.Error == ProjectError.RuleChanged)
                    {
                        // Giữ chữ khách đang gõ; chỉ khoá nút Lưu cho tới khi mở lại bản mới.
                        _editorStale = true;
                        SetMessage(ChatTexts.ProjectRuleStale, true);
                        RaiseEditor();
                    }
                });
        }

        private void ReloadRule()
        {
            string project = _editorProjectId!;
            string rule = _editorRuleId!;
            string name = EditorName;
            Do(ChatTexts.ProjectWorking, () => _session.Rules.Read(project, rule), read => OpenEditor(project, rule, name, read.Text, read.Hash));
        }

        private void Delete(ProjectRuleRowViewModel row)
        {
            string id = _selectedId!;
            Ask(id, ChatTexts.ProjectRuleDeleteQuestion(row.Name), () => Do(ChatTexts.ProjectWorking, () =>
            {
                _session.Rules.Delete(id, row.Id);
                return true;
            }, _ =>
            {
                if (_editorRuleId == row.Id)
                {
                    CloseEditor();
                }

                Refresh();
            }), () => _editorRuleId == row.Id && EditorChanged);
        }

        private void WriteBack(ProjectRuleRowViewModel row)
        {
            string id = _selectedId!;
            CancellationToken token = _cancel.Token;
            Do(ChatTexts.ProjectWorking, () =>
            {
                (string _, string hash) = _session.Rules.Read(id, row.Id);
                return _session.Rules.Resolve(id, row.Id, RuleSide.Addin, null, hash, token);
            }, result =>
            {
                _states[id + row.Id] = result.Folder;
                SetMessage(ChatTexts.ProjectRuleState(result.Folder), result.Folder != RuleFolderState.InSync);
                Refresh();
            }, error =>
            {
                Report(error);
                Check(id);
            });
        }

        // ---------------- nhập file có sẵn ----------------

        private void FindImportable(string? projectId, bool sayWhenNone)
        {
            if (projectId == null || !IsAvailable)
            {
                return;
            }

            CancellationToken token = _cancel.Token;
            Run(() => _session.Rules.FindImportable(projectId, token), listing =>
            {
                if (projectId != _selectedId)
                {
                    return;
                }

                ClearImport();
                _importProjectId = projectId;
                foreach (ImportCandidate candidate in listing.Candidates)
                {
                    ImportRows.Add(new ProjectImportRowViewModel(candidate, () => ImportCommand.RaiseCanExecuteChanged()));
                }

                OnPropertyChanged(nameof(HasImport));
                if (sayWhenNone && ImportRows.Count == 0)
                {
                    SetMessage(listing.Problem != null ? ChatTexts.ProjectRuleState(listing.Problem.Value) : ChatTexts.ProjectImportNone, listing.Problem != null);
                }
            }, error =>
            {
                if (sayWhenNone)
                {
                    Report(error);
                }
            });
        }

        private void Import()
        {
            string project = _importProjectId!;
            List<ImportCandidate> chosen = ImportRows.Where(r => r.IsChosen).Select(r => r.Candidate).ToList();
            CancellationToken token = _cancel.Token;
            Do(ChatTexts.ProjectWorking, () => _session.Rules.Import(project, chosen, token), _ =>
            {
                ClearImport();
                Refresh();
                Check(project);
            });
        }

        private void ClearImport()
        {
            ImportRows.Clear();
            _importProjectId = null;
            OnPropertyChanged(nameof(HasImport));
            ImportCommand.RaiseCanExecuteChanged();
        }

        // ---------------- thẻ ý ----------------

        private void LoadTargets(ProjectIdeaCardViewModel card)
        {
            Run(() => _session.Store.Get(card.ProjectId), project =>
            {
                if (IdeaCards.Contains(card) && !card.IsBusy)
                {
                    card.SetTargets(project.RuleList.Select(r => (r.Id, r.Name)).ToList());
                }
            }, error => card.Message = Explain(error));
        }

        private void RemoveIdeaCard(ProjectIdeaCardViewModel card)
        {
            if (IdeaCards.Remove(card))
            {
                Interlocked.Decrement(ref _pendingCards);
            }
        }

        private void AddIdeas(ProjectIdeaCardViewModel card)
        {
            if (!IsAvailable || !card.CanAdd || !IdeaCards.Contains(card))
            {
                return;
            }

            // Chụp lúc bấm: dự án của thẻ, ý đang tick, nơi thêm.
            string project = card.ProjectId;
            List<ProjectIdea> chosen = card.Chosen();
            string? rule = card.Target!.Id;
            string newName = card.NewName;
            CancellationToken token = _cancel.Token;
            card.IsBusy = true;
            card.Message = string.Empty;
            Run(() => ProjectIdeas.AddToRules(_session.Rules, project, chosen, rule, newName, token), result =>
            {
                RemoveIdeaCard(card);
                string saved = ProjectIdeas.OneLine(result.Rule.Name);
                string state = ChatTexts.ProjectRuleState(result.Folder);
                Notify(ChatTexts.ProjectIdeasAdded(chosen.Count(i => ProjectIdeas.OneLine(i.Text).Length > 0), saved)
                    + (state.Length == 0 ? string.Empty : " " + state));
                _states[project + result.Rule.Id] = result.Folder;
                Refresh();
                if (result.Folder != RuleFolderState.InSync)
                {
                    Check(project);
                }
            }, error =>
            {
                card.IsBusy = false;
                card.Message = Explain(error);
                Refresh();
            });
        }

        // ---------------- hai bản lệch ----------------

        private sealed class CheckResult
        {
            public ProjectInfo Project = null!;
            public List<(RuleSyncStatus Status, string? AddinText)> Rules = new List<(RuleSyncStatus, string?)>();
        }

        /// <summary>So bản trong thư mục với bản trong add-in (luồng nền); lệch thì hiện thẻ.</summary>
        private void Check(string? projectId, ProjectConflictViewModel? changedCard = null)
        {
            if (projectId == null || _disposed || !IsAvailable)
            {
                return;
            }

            if (changedCard != null)
            {
                _changedRules[projectId] = changedCard.RuleId;
            }

            if (!_checking.Add(projectId))
            {
                _checkAgain.Add(projectId);
                return;
            }

            _changedRules.TryGetValue(projectId, out string? changedRule);
            _changedRules.Remove(projectId);
            CancellationToken token = _cancel.Token;
            Run(() =>
            {
                var result = new CheckResult { Project = _session.Store.Get(projectId) };
                foreach (RuleSyncStatus status in _session.Rules.Check(projectId, token))
                {
                    string? addin = null;
                    if (status.State == RuleFolderState.Changed)
                    {
                        (string text, string hash) = _session.Rules.Read(projectId, status.Rule.Id);
                        addin = hash == status.AddinHash ? text : null;
                        if (addin == null)
                        {
                            continue; // vừa đổi tiếp: lần kiểm sau
                        }
                    }

                    result.Rules.Add((status, addin));
                }

                return result;
            }, result =>
            {
                _checking.Remove(projectId);
                bool again = _checkAgain.Remove(projectId);
                // Có việc mới xen vào từ lúc kiểm: kết quả này đã cũ, không dựng thẻ từ nó (dòng "đã cập nhật" thì vẫn báo).
                Show(result, changedRule, again);
                if (again)
                {
                    if (changedRule != null && !_changedRules.ContainsKey(projectId))
                    {
                        _changedRules[projectId] = changedRule;
                    }

                    Check(projectId);
                }
            }, _ =>
            {
                _checking.Remove(projectId);
                _checkAgain.Remove(projectId);
            });
        }

        private static string Seen(string projectId, RuleSyncStatus status) =>
            projectId + "|" + status.Rule.Id + "|" + status.FolderHash + "|" + status.AddinHash;

        private void Recall(string? projectId)
        {
            if (projectId != null)
            {
                _dismissed.RemoveWhere(k => k.StartsWith(projectId + "|", StringComparison.Ordinal));
            }
        }

        private void Show(CheckResult result, string? changedRule, bool outdated)
        {
            string projectId = result.Project.Id;
            foreach ((RuleSyncStatus status, string? addin) in result.Rules)
            {
                _states[projectId + status.Rule.Id] = status.State;
                if (status.Updated)
                {
                    Notify(ChatTexts.ProjectRuleUpdatedInFolder(ProjectIdeas.OneLine(status.Rule.Name)));
                }

                if (outdated)
                {
                    continue;
                }

                ProjectConflictViewModel? old = Conflicts.FirstOrDefault(c => c.ProjectId == projectId && c.RuleId == status.Rule.Id);
                bool conflict = status.State == RuleFolderState.Changed
                    || (status.State == RuleFolderState.AddinDamaged && status.FolderText != null);
                if (!conflict)
                {
                    if (old != null && !old.IsBusy)
                    {
                        Conflicts.Remove(old);
                    }

                    continue;
                }

                if (old != null && (old.IsBusy || (old.FolderHash == status.FolderHash && old.AddinHash == status.AddinHash)))
                {
                    continue;
                }

                string seen = Seen(projectId, status);
                if (old == null && status.Rule.Id != changedRule && _dismissed.Contains(seen))
                {
                    continue; // khách đã "Để sau" đúng hai bản này: đổi view qua lại không hỏi dồn
                }

                var card = new ProjectConflictViewModel(projectId, result.Project.Name, status, addin, Resolve, c =>
                {
                    _dismissed.Add(seen);
                    Conflicts.Remove(c);
                });
                if (status.Rule.Id == changedRule)
                {
                    card.Message = ChatTexts.ProjectConflictAgain;
                    card.IsOpen = true;
                }

                if (old != null)
                {
                    Conflicts[Conflicts.IndexOf(old)] = card;
                }
                else
                {
                    Conflicts.Add(card);
                }
            }

            if (projectId == _selectedId)
            {
                RaiseSelection();
            }
        }

        private void Resolve(ProjectConflictViewModel card, RuleSide side)
        {
            if (!IsAvailable || card.IsBusy || !Conflicts.Contains(card))
            {
                return;
            }

            card.IsBusy = true;
            card.Message = string.Empty;
            CancellationToken token = _cancel.Token;
            Run(() => _session.Rules.Resolve(card.ProjectId, card.RuleId, side, card.FolderHash, card.AddinHash, token), result =>
            {
                card.IsBusy = false;
                _states[card.ProjectId + card.RuleId] = result.Folder;
                if (result.Folder == RuleFolderState.InSync)
                {
                    Conflicts.Remove(card);
                    Check(card.ProjectId); // lần kiểm chạy song song có thể vừa đưa lại thẻ cũ
                    if (_editorRuleId == card.RuleId && side == RuleSide.Folder)
                    {
                        // Bản trong add-in vừa đổi dưới ô đang sửa.
                        _editorStale = true;
                        SetMessage(ChatTexts.ProjectRuleStale, true);
                        RaiseEditor();
                    }
                }
                else
                {
                    card.Message = ChatTexts.ProjectRuleState(result.Folder);
                }

                Refresh();
            }, error =>
            {
                card.IsBusy = false;
                card.Message = Explain(error);
                if (error is ProjectException changed && changed.Error == ProjectError.RuleChanged)
                {
                    // Bỏ thẻ cũ để không bấm lại được với bản đã xem; thẻ mới hiện sau khi kiểm lại.
                    Conflicts.Remove(card);
                    Check(card.ProjectId, card);
                }
                else
                {
                    Refresh();
                }
            });
        }
    }
}
