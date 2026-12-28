using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>Loại ô của câu mẫu có chỗ trống.</summary>
    public enum PromptFieldKind
    {
        /// <summary>Số mét lớn hơn 0.</summary>
        Meters,

        /// <summary>Tên tầng, chọn từ danh sách tầng thật của dự án (hoặc gõ tay khi chưa đọc được).</summary>
        Level,
    }

    /// <summary>Định nghĩa một ô của câu mẫu.</summary>
    public sealed class PromptFieldDefinition
    {
        public PromptFieldDefinition(string key, string label, PromptFieldKind kind, string defaultValue)
        {
            Key = key;
            Label = label;
            Kind = kind;
            DefaultValue = defaultValue;
        }

        public string Key { get; }

        public string Label { get; }

        public PromptFieldKind Kind { get; }

        public string DefaultValue { get; }
    }

    /// <summary>Câu mẫu có chỗ trống (đợt UX 2, đợt B, U10): mẫu chữ có <c>{khoá}</c> và các ô để điền.</summary>
    public sealed class PromptTemplateDefinition
    {
        public PromptTemplateDefinition(string pattern, string preview, IReadOnlyList<PromptFieldDefinition> fields)
        {
            Pattern = pattern;
            Preview = preview;
            Fields = fields;
        }

        /// <summary>Mẫu câu, chỗ trống viết <c>{khoá}</c>.</summary>
        public string Pattern { get; }

        /// <summary>Dòng hiện trong danh sách gợi ý (chỗ trống viết "…").</summary>
        public string Preview { get; }

        public IReadOnlyList<PromptFieldDefinition> Fields { get; }
    }

    /// <summary>Một ô trong hộp điền chỗ trống.</summary>
    public sealed class PromptFieldViewModel : ObservableObject
    {
        private string _value;

        internal PromptFieldViewModel(PromptFieldDefinition definition, IReadOnlyList<string> options, string value)
        {
            Definition = definition;
            Options = options;
            _value = value;
        }

        public PromptFieldDefinition Definition { get; }

        public string Label => Definition.Label;

        public bool IsLevel => Definition.Kind == PromptFieldKind.Level;

        /// <summary>Tên tầng có thể chọn (rỗng với ô số).</summary>
        public IReadOnlyList<string> Options { get; }

        public string Value
        {
            get => _value;
            set => SetProperty(ref _value, value ?? string.Empty);
        }
    }

    /// <summary>Hộp nhỏ điền chỗ trống của một câu mẫu: bấm Điền thì ghép thành câu rồi điền vào ô nhập (chưa gửi).</summary>
    public sealed class PromptTemplateForm : ObservableObject
    {
        /// <summary>Số kỹ thuật: ô số lớn hơn mức này (mét) coi là gõ nhầm.</summary>
        internal const double MaxMeters = 10000;

        private readonly PromptTemplateDefinition _definition;
        private readonly Action<string> _fill;
        private readonly Action _close;
        private string _error = string.Empty;

        internal PromptTemplateForm(PromptTemplateDefinition definition, IReadOnlyList<PromptFieldViewModel> fields, Action<string> fill, Action close)
        {
            _definition = definition;
            Fields = fields;
            _fill = fill;
            _close = close;
            FillCommand = new RelayCommand(Fill);
            CancelCommand = new RelayCommand(_close);
        }

        public IReadOnlyList<PromptFieldViewModel> Fields { get; }

        public string Preview => _definition.Preview;

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        public RelayCommand FillCommand { get; }

        public RelayCommand CancelCommand { get; }

        /// <summary>Ghép các ô vào mẫu; ô số không hợp lệ (không phải số, ≤ 0, quá lớn) hay tầng trống thì báo, chưa điền.</summary>
        public void Fill()
        {
            string? sentence = Compose(out string? problem);
            if (sentence == null)
            {
                Error = problem ?? ChatTexts.TemplateInvalid;
                return;
            }

            Error = string.Empty;
            _fill(sentence);
            _close();
        }

        internal string? Compose(out string? problem)
        {
            problem = null;
            string text = _definition.Pattern;
            foreach (PromptFieldViewModel field in Fields)
            {
                string value;
                if (field.IsLevel)
                {
                    value = (field.Value ?? string.Empty).Trim();
                    if (value.Length == 0 || value.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                    {
                        problem = ChatTexts.TemplateInvalid;
                        return null;
                    }
                }
                else
                {
                    if (!TryFormatMeters(field.Value, out value))
                    {
                        problem = ChatTexts.TemplateInvalid;
                        return null;
                    }
                }

                text = text.Replace("{" + field.Definition.Key + "}", value);
            }

            return text;
        }

        /// <summary>Số khách gõ ("12", "3,3", "3.3") thành chữ trong câu ("12", "3,3"); không hợp lệ thì false.</summary>
        internal static bool TryFormatMeters(string? input, out string formatted)
        {
            formatted = string.Empty;
            string text = (input ?? string.Empty).Trim().Replace(',', '.');
            if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)
                || double.IsNaN(value) || double.IsInfinity(value) || value <= 0 || value > MaxMeters)
            {
                return false;
            }

            formatted = value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
            return true;
        }
    }

    /// <summary>Một dòng câu mẫu có chỗ trống trong danh sách gợi ý: bấm thì mở hộp điền.</summary>
    public sealed class PromptTemplateItem
    {
        internal PromptTemplateItem(string preview, RelayCommand openCommand)
        {
            Preview = preview;
            OpenCommand = openCommand;
        }

        public string Preview { get; }

        public RelayCommand OpenCommand { get; }
    }

    /// <summary>Các câu mẫu có chỗ trống (chữ ở <c>ChatTexts.Ux2B.cs</c>).</summary>
    internal static class PromptTemplateCatalog
    {
        public static IReadOnlyList<PromptTemplateDefinition> All { get; } = new[]
        {
            new PromptTemplateDefinition(
                "Vẽ tường bao hình chữ nhật {dai} × {rong} m ở {tang}, cao {cao} m.",
                "Vẽ tường bao hình chữ nhật … × … m ở …, cao … m.",
                new[]
                {
                    new PromptFieldDefinition("dai", ChatTexts.TemplateLengthLabel, PromptFieldKind.Meters, "12"),
                    new PromptFieldDefinition("rong", ChatTexts.TemplateWidthLabel, PromptFieldKind.Meters, "8"),
                    new PromptFieldDefinition("cao", ChatTexts.TemplateHeightLabel, PromptFieldKind.Meters, "3"),
                    new PromptFieldDefinition("tang", ChatTexts.TemplateLevelLabel, PromptFieldKind.Level, string.Empty),
                }),
            new PromptTemplateDefinition(
                "Vẽ sàn hình chữ nhật {dai} × {rong} m ở {tang}.",
                "Vẽ sàn hình chữ nhật … × … m ở ….",
                new[]
                {
                    new PromptFieldDefinition("dai", ChatTexts.TemplateLengthLabel, PromptFieldKind.Meters, "12"),
                    new PromptFieldDefinition("rong", ChatTexts.TemplateWidthLabel, PromptFieldKind.Meters, "8"),
                    new PromptFieldDefinition("tang", ChatTexts.TemplateLevelLabel, PromptFieldKind.Level, string.Empty),
                }),
            new PromptTemplateDefinition(
                "Tạo thêm một tầng cao hơn {tang} {cao} m.",
                "Tạo thêm một tầng cao hơn … … m.",
                new[]
                {
                    new PromptFieldDefinition("tang", ChatTexts.TemplateLevelLabel, PromptFieldKind.Level, string.Empty),
                    new PromptFieldDefinition("cao", ChatTexts.TemplateHeightLabel, PromptFieldKind.Meters, "3,2"),
                }),
        };
    }
}
