using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using AIchatREVIT.Chat.Markdown;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Ba loại tin nhắn trong khung chat.</summary>
    public enum ChatRole
    {
        User,
        Assistant,
        System,
    }

    /// <summary>Một skill Claude đã đọc trong lượt (đợt UX 2, U15): chữ "Tên (Nhãn)" và lệnh mở skill để xem.</summary>
    public sealed class UsedSkillViewModel
    {
        internal UsedSkillViewModel(string text, string toolTip, Action open)
        {
            Text = text;
            ToolTip = toolTip;
            OpenCommand = new RelayCommand(open);
        }

        public string Text { get; }

        public string ToolTip { get; }

        public RelayCommand OpenCommand { get; }
    }

    /// <summary>Trạng thái một bước trong "Việc đã làm" (đợt UX 2, đợt B, U11).</summary>
    public enum ChatStepState
    {
        Running,
        Done,
        Failed,
        Stopped,
    }

    /// <summary>Một bước trong "Việc đã làm": tên tiếng Việt của lệnh Claude đã gọi, và nó đã xong hay chưa.</summary>
    public sealed class ToolStepViewModel : ObservableObject
    {
        private ChatStepState _state = ChatStepState.Running;

        internal ToolStepViewModel(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public ChatStepState State
        {
            get => _state;
            internal set
            {
                if (SetProperty(ref _state, value))
                {
                    OnPropertyChanged(nameof(Mark));
                    OnPropertyChanged(nameof(Text));
                    OnPropertyChanged(nameof(IsFailed));
                }
            }
        }

        public bool IsFailed => _state == ChatStepState.Failed;

        public string Mark
        {
            get
            {
                switch (_state)
                {
                    case ChatStepState.Done:
                        return ChatTexts.StepMarkDone;
                    case ChatStepState.Failed:
                        return ChatTexts.StepMarkFailed;
                    case ChatStepState.Stopped:
                        return ChatTexts.StepMarkStopped;
                    default:
                        return ChatTexts.StepMarkRunning;
                }
            }
        }

        /// <summary>Dòng hiện: dấu, tên, và ghi chú nếu đang làm / lỗi / đã dừng.</summary>
        public string Text
        {
            get
            {
                switch (_state)
                {
                    case ChatStepState.Failed:
                        return Mark + " " + Name + " (" + ChatTexts.StepFailed + ")";
                    case ChatStepState.Stopped:
                        return Mark + " " + Name + " (" + ChatTexts.StepStopped + ")";
                    case ChatStepState.Running:
                        return Mark + " " + Name + " (" + ChatTexts.StepRunning + ")";
                    default:
                        return Mark + " " + Name;
                }
            }
        }
    }

    /// <summary>Một tin nhắn. Chữ đổi (hiện dần) thì phần markdown đã phân tích đổi theo.</summary>
    public sealed class ChatMessageViewModel : ObservableObject
    {
        private string _text;
        private IReadOnlyList<MarkdownBlock> _blocks;
        private bool _isStreaming;

        private string _timeText = string.Empty;
        private bool _isExpanded;
        private RelayCommand? _toggleExpandedCommand;

        public ChatMessageViewModel(ChatRole role, string text, bool isError = false, DateTimeOffset? time = null)
        {
            Time = time;
            Role = role;
            IsError = isError;
            _text = text ?? string.Empty;
            _blocks = MarkdownParser.Parse(_text, tables: role == ChatRole.Assistant);
        }

        public ChatRole Role { get; }

        /// <summary>Feedback F2: chữ khách gõ, không kèm dòng tên file đính kèm; null với tin hiện lại từ lịch sử và tin khác.</summary>
        public string? TypedText { get; internal set; }

        /// <summary>Lúc tin xuất hiện (đợt UX 3, ý 11); null: tin từ lịch sử cũ, không có giờ.</summary>
        public DateTimeOffset? Time { get; }

        /// <summary>Chữ giờ cạnh nhãn người nói: "14:32", khác ngày hôm nay thì kèm ngày; rỗng khi không có giờ.</summary>
        public string TimeText
        {
            get => _timeText;
            private set => SetProperty(ref _timeText, value);
        }

        /// <summary>Tính lại chữ giờ theo "bây giờ" (khung chat gọi khi thêm tin và khi sang ngày).</summary>
        internal void UpdateTimeText(DateTimeOffset now) => TimeText = Time.HasValue ? ChatTexts.MessageTime(Time.Value, now) : string.Empty;

        /// <summary>Đợt UX 3 (ý 12): tin dài của khách đang mở đủ (chỉ đổi cách hiện, <see cref="Text"/> luôn đầy đủ).</summary>
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (SetProperty(ref _isExpanded, value))
                {
                    OnPropertyChanged(nameof(ExpandText));
                }
            }
        }

        public string ExpandText => _isExpanded ? ChatTexts.ShowLess : ChatTexts.ShowMore;

        public RelayCommand ToggleExpandedCommand => _toggleExpandedCommand ?? (_toggleExpandedCommand = new RelayCommand(() => IsExpanded = !IsExpanded));

        /// <summary>Các skill Claude đã đọc khi viết câu trả lời này (đợt UX 2, U15). Rỗng với tin khác.</summary>
        public ObservableCollection<UsedSkillViewModel> UsedSkills { get; } = new ObservableCollection<UsedSkillViewModel>();

        public bool HasUsedSkills => UsedSkills.Count > 0;

        public string UsedSkillsLabel => ChatTexts.UsedSkillsLabel;

        internal void AddUsedSkill(UsedSkillViewModel skill)
        {
            UsedSkills.Add(skill);
            OnPropertyChanged(nameof(HasUsedSkills));
        }

        // ---- Đợt UX 2, đợt B (U11): "Việc đã làm" trong lượt ----
        private readonly Dictionary<string, ToolStepViewModel> _stepsById = new Dictionary<string, ToolStepViewModel>(StringComparer.Ordinal);
        private readonly List<ToolStepViewModel> _allSteps = new List<ToolStepViewModel>();
        private bool _isStepsOpen;
        private bool _stepsFinished;
        private RelayCommand? _toggleStepsCommand;

        /// <summary>Các bước hiện ra (tối đa <see cref="Ux2BLimits.StepListMax"/>; phần còn lại gộp thành "và N bước nữa").</summary>
        public ObservableCollection<ToolStepViewModel> Steps { get; } = new ObservableCollection<ToolStepViewModel>();

        public bool HasSteps => _allSteps.Count > 0;

        public int StepCount => _allSteps.Count;

        public bool HasMoreSteps => _allSteps.Count > Ux2BLimits.StepListMax;

        public string MoreStepsText => ChatTexts.StepsMore(Math.Max(0, _allSteps.Count - Ux2BLimits.StepListMax));

        /// <summary>Đang chạy: "Việc đã làm (N bước)"; xong: "N bước".</summary>
        public string StepsHeader => _stepsFinished ? ChatTexts.StepsHeaderDone(_allSteps.Count) : ChatTexts.StepsHeaderRunning(_allSteps.Count);

        public string StepsToolTip => ChatTexts.StepsToolTip;

        /// <summary>Danh sách đang mở: mở khi lượt đang chạy, gập khi lượt xong (khách bấm để mở lại).</summary>
        public bool IsStepsOpen
        {
            get => _isStepsOpen;
            set => SetProperty(ref _isStepsOpen, value);
        }

        public RelayCommand ToggleStepsCommand => _toggleStepsCommand ?? (_toggleStepsCommand = new RelayCommand(() => IsStepsOpen = !IsStepsOpen));

        internal void StartStep(string id, string name)
        {
            if (_stepsById.ContainsKey(id))
            {
                return;
            }

            var step = new ToolStepViewModel(name);
            _stepsById[id] = step;
            _allSteps.Add(step);
            if (Steps.Count < Ux2BLimits.StepListMax)
            {
                Steps.Add(step);
            }

            if (_allSteps.Count == 1)
            {
                _isStepsOpen = true;
                OnPropertyChanged(nameof(IsStepsOpen));
            }

            RaiseStepsChanged();
        }

        internal void FinishStep(string id, bool failed)
        {
            if (_stepsById.TryGetValue(id, out ToolStepViewModel? step) && step.State == ChatStepState.Running)
            {
                step.State = failed ? ChatStepState.Failed : ChatStepState.Done;
            }
        }

        /// <summary>Lượt kết thúc: bước nào chưa có kết quả thì coi là xong (lượt bình thường) hoặc đã dừng (lượt bị Dừng / lỗi); gập danh sách.</summary>
        internal void FinishSteps(bool completedNormally)
        {
            if (_allSteps.Count == 0)
            {
                return;
            }

            foreach (ToolStepViewModel step in _allSteps)
            {
                if (step.State == ChatStepState.Running)
                {
                    step.State = completedNormally ? ChatStepState.Done : ChatStepState.Stopped;
                }
            }

            _stepsFinished = true;
            IsStepsOpen = false;
            RaiseStepsChanged();
        }

        private void RaiseStepsChanged()
        {
            OnPropertyChanged(nameof(HasSteps));
            OnPropertyChanged(nameof(StepCount));
            OnPropertyChanged(nameof(HasMoreSteps));
            OnPropertyChanged(nameof(MoreStepsText));
            OnPropertyChanged(nameof(StepsHeader));
        }

        public bool IsUser => Role == ChatRole.User;

        public bool IsAssistant => Role == ChatRole.Assistant;

        public bool IsSystem => Role == ChatRole.System;

        /// <summary>Tin hệ thống báo lỗi (hiện bằng màu báo lỗi).</summary>
        public bool IsError { get; }

        public string RoleLabel
        {
            get
            {
                switch (Role)
                {
                    case ChatRole.User:
                        return ChatTexts.RoleUser;
                    case ChatRole.Assistant:
                        return ChatTexts.RoleAssistant;
                    default:
                        return ChatTexts.RoleSystem;
                }
            }
        }

        /// <summary>Chữ gốc (markdown). Nút "Chép" chép đúng chữ này.</summary>
        public string Text
        {
            get => _text;
            private set
            {
                if (SetProperty(ref _text, value ?? string.Empty))
                {
                    Blocks = MarkdownParser.Parse(_text, tables: Role == ChatRole.Assistant);
                }
            }
        }

        /// <summary>Chữ đã phân tích thành khối markdown để hiển thị.</summary>
        public IReadOnlyList<MarkdownBlock> Blocks
        {
            get => _blocks;
            private set => SetProperty(ref _blocks, value);
        }

        /// <summary>Câu trả lời đang hiện dần.</summary>
        public bool IsStreaming
        {
            get => _isStreaming;
            internal set => SetProperty(ref _isStreaming, value);
        }

        internal void Append(string delta)
        {
            if (!string.IsNullOrEmpty(delta))
            {
                Text = _text + delta;
            }
        }

        public override string ToString() => Role + ": " + Text;
    }
}
