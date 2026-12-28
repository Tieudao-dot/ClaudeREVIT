using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Một dòng trong danh sách dự án.</summary>
    public sealed class ProjectRowViewModel : ObservableObject
    {
        private bool _isSelected;
        private string _folderText = ChatTexts.ProjectFolderChecking;

        internal ProjectRowViewModel(string id, string name, string folder, int bound, Action<string> select)
        {
            Id = id;
            Name = ProjectIdeas.OneLine(name);
            Folder = folder;
            BoundText = ChatTexts.ProjectBoundCount(bound);
            SelectCommand = new RelayCommand(() => select(id));
        }

        public string Id { get; }

        public string Name { get; }

        public string Folder { get; }

        public string BoundText { get; }

        public RelayCommand SelectCommand { get; }

        public bool IsSelected
        {
            get => _isSelected;
            internal set => SetProperty(ref _isSelected, value);
        }

        /// <summary>"Đang kiểm tra", "Mở được" hoặc lý do không mở được.</summary>
        public string FolderText
        {
            get => _folderText;
            internal set => SetProperty(ref _folderText, value);
        }
    }

    /// <summary>Một quy tắc của dự án đang chọn.</summary>
    public sealed class ProjectRuleRowViewModel : ObservableObject
    {
        private readonly Action<ProjectRuleRowViewModel, bool> _enable;
        private bool _isEnabled;

        internal ProjectRuleRowViewModel(string id, string name, bool enabled, RuleFolderState? state, Action<ProjectRuleRowViewModel, bool> enable,
            Action<ProjectRuleRowViewModel> edit, Action<ProjectRuleRowViewModel> delete, Action<ProjectRuleRowViewModel> writeBack)
        {
            Id = id;
            Name = ProjectIdeas.OneLine(name);
            _isEnabled = enabled;
            _enable = enable;
            StateText = state == null ? string.Empty : ChatTexts.ProjectRuleState(state.Value);
            CanWriteBack = state == RuleFolderState.Missing;
            EditCommand = new RelayCommand(() => edit(this));
            DeleteCommand = new RelayCommand(() => delete(this));
            WriteBackCommand = new RelayCommand(() => writeBack(this));
        }

        public string Id { get; }

        public string Name { get; }

        public string StateText { get; }

        public bool HasState => StateText.Length > 0;

        public bool CanWriteBack { get; }

        public RelayCommand EditCommand { get; }

        public RelayCommand DeleteCommand { get; }

        public RelayCommand WriteBackCommand { get; }

        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (SetProperty(ref _isEnabled, value))
                {
                    _enable(this, value);
                }
            }
        }
    }

    /// <summary>Một file quy tắc có sẵn trong thư mục, chờ khách xem rồi nhập.</summary>
    public sealed class ProjectImportRowViewModel : ObservableObject
    {
        private bool _isChosen;
        private bool _isPreviewOpen;

        internal ProjectImportRowViewModel(ImportCandidate candidate, Action changed)
        {
            Candidate = candidate;
            _changed = changed;
            TogglePreviewCommand = new RelayCommand(() => IsPreviewOpen = !IsPreviewOpen);
        }

        private readonly Action _changed;

        internal ImportCandidate Candidate { get; }

        public string Name => ProjectIdeas.OneLine(Candidate.Name);

        /// <summary>Chữ thường, không dựng Markdown.</summary>
        public string Preview => ProjectIdeas.Visible(Candidate.Text ?? string.Empty);

        public bool CanChoose => Candidate.Problem == null;

        public string ProblemText => Candidate.Problem == null ? string.Empty : ChatTexts.ProjectErrorText(Candidate.Problem.Value);

        public bool HasProblem => Candidate.Problem != null;

        public RelayCommand TogglePreviewCommand { get; }

        public bool IsPreviewOpen
        {
            get => _isPreviewOpen;
            set => SetProperty(ref _isPreviewOpen, value);
        }

        public bool IsChosen
        {
            get => _isChosen;
            set
            {
                if (SetProperty(ref _isChosen, value && CanChoose))
                {
                    _changed();
                }
            }
        }
    }

    /// <summary>Một ý trên thẻ: ô tick, chữ sửa được, nguồn.</summary>
    public sealed class ProjectIdeaRowViewModel : ObservableObject
    {
        private readonly Action _changed;
        private readonly Func<bool> _locked;
        private bool _isChosen;
        private string _text;

        internal ProjectIdeaRowViewModel(ProjectIdea idea, Action changed, Func<bool> locked)
        {
            Idea = idea;
            _changed = changed;
            _locked = locked;
            _text = ProjectIdeas.OneLine(idea.Text);
            string source = ChatTexts.ProjectIdeaSource(ProjectIdeas.OneLine(idea.FileName), ProjectIdeas.OneLine(idea.Where));
            SourceText = idea.FromPdf ? source + "; " + ChatTexts.ProjectIdeaCheckPdf : source;
        }

        internal ProjectIdea Idea { get; }

        public string SourceText { get; }

        public bool IsChosen
        {
            get => _isChosen;
            set
            {
                if (!_locked() && SetProperty(ref _isChosen, value))
                {
                    _changed();
                }
            }
        }

        public string Text
        {
            get => _text;
            set
            {
                if (!_locked() && SetProperty(ref _text, value ?? string.Empty))
                {
                    _changed();
                }
            }
        }
    }

    /// <summary>Chỗ để thêm ý vào: quy tắc có sẵn, hoặc <see cref="Id"/> null là tạo mới.</summary>
    public sealed class ProjectRuleTarget
    {
        internal ProjectRuleTarget(string? id, string name)
        {
            Id = id;
            Name = name;
        }

        public string? Id { get; }

        public string Name { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Thẻ "Các ý rút ra". Luôn thuộc dự án của lần đề xuất (<see cref="ProjectId"/>), không phải dự án đang mở lúc khách bấm. Chỉ cú
    /// bấm của khách mới ghi.
    /// </summary>
    public sealed class ProjectIdeaCardViewModel : ObservableObject
    {
        private ProjectRuleTarget? _target;
        private string _newName = ChatTexts.ProjectIdeasDefaultRuleName;
        private string _message = string.Empty;
        private bool _isBusy;

        internal ProjectIdeaCardViewModel(ProjectIdeaBatch batch, Action<ProjectIdeaCardViewModel> add, Action<ProjectIdeaCardViewModel> dismiss)
        {
            ProjectId = batch.ProjectId;
            SetProjectName(batch.ProjectName);
            AddCommand = new RelayCommand(() => add(this), () => CanAdd);
            DismissCommand = new RelayCommand(() => dismiss(this), () => !IsBusy);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ProjectIdea idea in batch.Ideas)
            {
                // Ý trùng chữ hệt nhau trong cùng một lần đề xuất chỉ hiện một dòng.
                if (seen.Add(ProjectIdeas.OneLine(idea.Text)))
                {
                    Ideas.Add(new ProjectIdeaRowViewModel(idea, Changed, () => IsBusy));
                }
            }
        }

        public string ProjectId { get; }

        public string Title { get; private set; } = string.Empty;

        /// <summary>Dự án đổi tên khi thẻ còn mở: thẻ hiện tên mới, vẫn ghi theo <see cref="ProjectId"/>.</summary>
        internal void SetProjectName(string name)
        {
            Title = ChatTexts.ProjectIdeasTitle(ProjectIdeas.OneLine(name));
            OnPropertyChanged(nameof(Title));
        }

        public ObservableCollection<ProjectIdeaRowViewModel> Ideas { get; } = new ObservableCollection<ProjectIdeaRowViewModel>();

        public ObservableCollection<ProjectRuleTarget> Targets { get; } = new ObservableCollection<ProjectRuleTarget>();

        public RelayCommand AddCommand { get; }

        public RelayCommand DismissCommand { get; }

        public ProjectRuleTarget? Target
        {
            get => _target;
            set
            {
                if (!IsBusy && SetProperty(ref _target, value))
                {
                    OnPropertyChanged(nameof(IsNewTarget));
                    Changed();
                }
            }
        }

        public bool IsNewTarget => _target != null && _target.Id == null;

        public string NewName
        {
            get => _newName;
            set
            {
                if (!IsBusy && SetProperty(ref _newName, value ?? string.Empty))
                {
                    Changed();
                }
            }
        }

        public string Message
        {
            get => _message;
            internal set
            {
                if (SetProperty(ref _message, value))
                {
                    OnPropertyChanged(nameof(HasMessage));
                }
            }
        }

        public bool HasMessage => _message.Length > 0;

        public bool IsBusy
        {
            get => _isBusy;
            internal set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    Changed();
                }
            }
        }

        /// <summary>Đang ghi thì khoá thẻ: chữ gõ thêm lúc này sẽ không vào quy tắc.</summary>
        public bool CanEdit => !IsBusy;

        public bool CanAdd => !IsBusy && _target != null && (_target.Id != null || _newName.Trim().Length > 0)
            && Ideas.Any(i => i.IsChosen && ProjectIdeas.OneLine(i.Text).Length > 0);

        /// <summary>Vì sao nút "Thêm vào quy tắc" đang mờ; rỗng khi bấm được, đang ghi hay đang tải danh sách quy tắc.</summary>
        public string MissingText
        {
            get
            {
                if (IsBusy || _target == null || CanAdd)
                {
                    return string.Empty;
                }

                return Ideas.Any(i => i.IsChosen && ProjectIdeas.OneLine(i.Text).Length > 0)
                    ? ChatTexts.ProjectIdeasNeedName
                    : ChatTexts.ProjectIdeasNeedTick;
            }
        }

        public bool HasMissing => MissingText.Length > 0;

        /// <summary>Các ý đang tick, với chữ khách đã sửa.</summary>
        internal List<ProjectIdea> Chosen() => Ideas.Where(i => i.IsChosen).Select(i => i.Idea.WithText(i.Text)).ToList();

        internal void SetTargets(IEnumerable<(string Id, string Name)> rules)
        {
            string? keep = _target?.Id;
            bool keepNew = _target != null && _target.Id == null;
            var list = rules.Select(r => new ProjectRuleTarget(r.Id, ProjectIdeas.OneLine(r.Name))).ToList();
            list.Add(new ProjectRuleTarget(null, ChatTexts.ProjectIdeasNewTarget));
            Targets.Clear();
            foreach (ProjectRuleTarget target in list)
            {
                Targets.Add(target);
            }

            // Quy tắc khách đang chọn không còn: chuyển sang "tạo mới" (chưa có tên thì chưa bấm được), không lặng lẽ sang quy tắc khác.
            ProjectRuleTarget fresh = list[list.Count - 1];
            ProjectRuleTarget? same = keep == null ? null : list.FirstOrDefault(t => t.Id == keep);
            if (!keepNew && keep != null && same == null)
            {
                NewName = string.Empty;
                Message = ChatTexts.ProjectIdeasTargetGone;
            }

            Target = keepNew ? fresh : keep == null ? list[0] : same ?? fresh;
        }

        private void Changed()
        {
            OnPropertyChanged(nameof(CanAdd));
            OnPropertyChanged(nameof(CanEdit));
            OnPropertyChanged(nameof(MissingText));
            OnPropertyChanged(nameof(HasMissing));
            AddCommand.RaiseCanExecuteChanged();
            DismissCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Thẻ "Quy tắc trong thư mục đã đổi". Chữ của hai bản hiện như chữ thường.</summary>
    public sealed class ProjectConflictViewModel : ObservableObject
    {
        private bool _isOpen;
        private bool _isBusy;
        private string _message = string.Empty;

        internal ProjectConflictViewModel(string projectId, string projectName, RuleSyncStatus status, string? addinText,
            Action<ProjectConflictViewModel, RuleSide> resolve, Action<ProjectConflictViewModel> later)
        {
            ProjectId = projectId;
            RuleId = status.Rule.Id;
            FolderHash = status.FolderHash;
            AddinHash = status.AddinHash;
            _ruleName = ProjectIdeas.OneLine(status.Rule.Name);
            SetProjectName(projectName);
            AddinText = addinText == null ? ChatTexts.ProjectConflictAddinDamaged : ProjectIdeas.Visible(addinText);
            FolderText = status.FolderText == null ? ChatTexts.ProjectConflictFolderUnreadable : ProjectIdeas.Visible(status.FolderText);
            bool readable = status.FolderText != null;
            HasAddin = addinText != null;
            ToggleCommand = new RelayCommand(() => IsOpen = !IsOpen);
            KeepAddinCommand = new RelayCommand(() => resolve(this, RuleSide.Addin), () => !IsBusy && HasAddin);
            TakeFolderCommand = new RelayCommand(() => resolve(this, RuleSide.Folder), () => !IsBusy && readable);
            LaterCommand = new RelayCommand(() => later(this), () => !IsBusy);
        }

        public string ProjectId { get; }

        public string RuleId { get; }

        internal string? FolderHash { get; }

        internal string? AddinHash { get; }

        private readonly string _ruleName;

        public string Name { get; private set; } = string.Empty;

        internal void SetProjectName(string name)
        {
            Name = ChatTexts.ProjectConflictName(_ruleName, ProjectIdeas.OneLine(name));
            OnPropertyChanged(nameof(Name));
        }

        public string AddinText { get; }

        public string FolderText { get; }

        public bool HasAddin { get; }

        public RelayCommand ToggleCommand { get; }

        public RelayCommand KeepAddinCommand { get; }

        public RelayCommand TakeFolderCommand { get; }

        public RelayCommand LaterCommand { get; }

        public bool IsOpen
        {
            get => _isOpen;
            set => SetProperty(ref _isOpen, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            internal set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    KeepAddinCommand.RaiseCanExecuteChanged();
                    TakeFolderCommand.RaiseCanExecuteChanged();
                    LaterCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public string Message
        {
            get => _message;
            internal set
            {
                if (SetProperty(ref _message, value))
                {
                    OnPropertyChanged(nameof(HasMessage));
                }
            }
        }

        public bool HasMessage => _message.Length > 0;
    }

    /// <summary>Thẻ hỏi sau "Lưu thành": gắn file mới vào cùng dự án không.</summary>
    public sealed class ProjectSaveAsViewModel : ObservableObject
    {
        internal ProjectSaveAsViewModel(History.ProjectIdentity oldFile, History.ProjectIdentity newFile, string projectId, string projectName,
            Action<ProjectSaveAsViewModel> yes, Action<ProjectSaveAsViewModel> no, Func<bool> canYes)
        {
            OldFile = oldFile;
            NewFile = newFile;
            ProjectId = projectId;
            FileName = ProjectIdeas.OneLine(newFile.DisplayName);
            SetProjectName(projectName);
            YesCommand = new RelayCommand(() => yes(this), canYes);
            NoCommand = new RelayCommand(() => no(this));
        }

        internal History.ProjectIdentity OldFile { get; }

        internal string ProjectId { get; }

        internal History.ProjectIdentity NewFile { get; }

        internal string FileName { get; }

        internal string ProjectName { get; private set; } = string.Empty;

        public string Question { get; private set; } = string.Empty;

        internal void SetProjectName(string name)
        {
            ProjectName = ProjectIdeas.OneLine(name);
            Question = ChatTexts.ProjectSaveAsQuestion(FileName, ProjectName);
            OnPropertyChanged(nameof(Question));
        }

        public RelayCommand YesCommand { get; }

        public RelayCommand NoCommand { get; }
    }
}
