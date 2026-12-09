using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Cửa sổ sửa / xem một skill: ba ô Tên, Mô tả, Nội dung; danh sách lưu ý; lỗi hiện ngay khi gõ; nút đồng ý chỉ bấm được khi
    /// không còn lỗi. Nội dung từ ngoài (file, nháp của Claude) chỉ là dữ liệu hiện ra cho người dùng đọc và sửa.
    /// </summary>
    public sealed class SkillEditorViewModel : ObservableObject
    {
        private readonly SkillEditorRequest _request;
        private readonly RelayCommand _acceptCommand;
        private string _name;
        private string _description;
        private string _body;
        private bool _enable;
        private string _problemsText = string.Empty;

        public SkillEditorViewModel(SkillEditorRequest request)
        {
            _request = request ?? throw new ArgumentNullException(nameof(request));
            _name = request.Document.Name;
            _description = request.Document.Description;
            _body = request.Document.Body;
            _enable = request.EnableByDefault;
            _acceptCommand = new RelayCommand(Accept, () => CanAccept);
            Revalidate();
        }

        public string Title => _request.Title;

        public string Intro => _request.Intro;

        public bool HasIntro => Intro.Length > 0;

        public IReadOnlyList<string> Warnings => _request.Warnings;

        public bool HasWarnings => Warnings.Count > 0;

        public string WarningsText => string.Join("\n", Warnings.Select(w => "• " + w));

        public bool IsReadOnly => _request.Mode == SkillEditorMode.View;

        public bool IsNameReadOnly => IsReadOnly || !_request.NameEditable;

        public bool ShowEnableOption => _request.ShowEnableOption && !IsReadOnly;

        public bool HasAccept => _request.AcceptText.Length > 0;

        public string AcceptText => _request.AcceptText;

        public string CloseText => HasAccept ? SkillTexts.EditorCancel : SkillTexts.EditorClose;

        public string Name
        {
            get => _name;
            set
            {
                if (!IsNameReadOnly && SetProperty(ref _name, value ?? string.Empty))
                {
                    Revalidate();
                }
            }
        }

        public string Description
        {
            get => _description;
            set
            {
                if (!IsReadOnly && SetProperty(ref _description, value ?? string.Empty))
                {
                    Revalidate();
                }
            }
        }

        public string Body
        {
            get => _body;
            set
            {
                if (!IsReadOnly && SetProperty(ref _body, value ?? string.Empty))
                {
                    Revalidate();
                }
            }
        }

        public bool EnableAfterSave
        {
            get => _enable;
            set => SetProperty(ref _enable, value);
        }

        /// <summary>Lỗi còn lại (trống thì lưu được).</summary>
        public string ProblemsText
        {
            get => _problemsText;
            private set
            {
                if (SetProperty(ref _problemsText, value))
                {
                    OnPropertyChanged(nameof(HasProblems));
                    OnPropertyChanged(nameof(CanAccept));
                    _acceptCommand?.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasProblems => ProblemsText.Length > 0;

        public bool CanAccept => HasAccept && (IsReadOnly || !HasProblems);

        public RelayCommand AcceptCommand => _acceptCommand;

        /// <summary>Kết quả khi đã bấm nút đồng ý; null nếu chưa.</summary>
        public SkillEditorResult? Result { get; private set; }

        /// <summary>Cửa sổ đóng lại sau khi bấm nút đồng ý.</summary>
        public event EventHandler? Accepted;

        public SkillDocument CurrentDocument() => new SkillDocument(_name.Trim(), _description, _body);

        private void Accept()
        {
            if (!CanAccept)
            {
                return;
            }

            Result = new SkillEditorResult(IsReadOnly ? _request.Document : CurrentDocument(), ShowEnableOption && EnableAfterSave);
            Accepted?.Invoke(this, EventArgs.Empty);
        }

        private void Revalidate()
        {
            if (IsReadOnly)
            {
                ProblemsText = string.Empty;
                return;
            }

            SkillDocument document = CurrentDocument();
            var problems = new List<string>(document.Problems());
            if (problems.Count == 0 && _request.Validate != null)
            {
                problems.AddRange(_request.Validate(document));
            }

            ProblemsText = string.Join("\n", problems.Distinct());
        }
    }
}
