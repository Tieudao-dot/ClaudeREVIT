using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Controls
{
    /// <summary>
    /// Câu gợi ý gọn đúng một dòng (đợt UX 3, ý 16): câu không vừa thì ẩn sau nút "+N"; câu đầu quá dài thì cắt bằng "…" (rê chuột
    /// thấy đủ chữ). Câu nào vừa do <see cref="Ux3Layout.OneLineCount"/> tính.
    /// </summary>
    public sealed class SuggestionLine : Panel
    {
        public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
            nameof(ItemsSource), typeof(IReadOnlyList<PromptSuggestion>), typeof(SuggestionLine),
            new PropertyMetadata(null, (d, e) => ((SuggestionLine)d).Watch(e.OldValue, e.NewValue)));

        private readonly Button _more = new Button();
        private int _shown;

        public SuggestionLine()
        {
            _more.SetResourceReference(StyleProperty, "CR.TextButton");
            _more.SetResourceReference(MarginProperty, "CR.ControlGap");
            _more.Click += (sender, e) => MoreRequested?.Invoke(_more, EventArgs.Empty);
        }

        /// <summary>Khách bấm "+N"; sender là nút đó.</summary>
        public event EventHandler? MoreRequested;

        /// <summary>Khách bấm một câu trên dòng.</summary>
        public event EventHandler? Used;

        public IReadOnlyList<PromptSuggestion>? ItemsSource
        {
            get => (IReadOnlyList<PromptSuggestion>?)GetValue(ItemsSourceProperty);
            set => SetValue(ItemsSourceProperty, value);
        }

        private void Watch(object? oldValue, object? newValue)
        {
            if (oldValue is INotifyCollectionChanged old)
            {
                old.CollectionChanged -= OnItemsChanged;
            }

            if (newValue is INotifyCollectionChanged current)
            {
                current.CollectionChanged += OnItemsChanged;
            }

            Rebuild();
        }

        private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

        private void Rebuild()
        {
            Children.Clear();
            foreach (PromptSuggestion suggestion in ItemsSource ?? Array.Empty<PromptSuggestion>())
            {
                var button = new Button
                {
                    Content = new TextBlock { Text = suggestion.Text, TextTrimming = TextTrimming.CharacterEllipsis },
                    Command = suggestion.UseCommand,
                    ToolTip = suggestion.Text + "\n" + ChatTexts.PromptSuggestionToolTip,
                };
                AutomationProperties.SetName(button, suggestion.Text);
                button.SetResourceReference(StyleProperty, "CR.TextButton");
                button.SetResourceReference(MarginProperty, "CR.ControlGap");
                button.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((sender, e) => Used?.Invoke(this, EventArgs.Empty)));
                Children.Add(button);
            }

            Children.Add(_more);
            InvalidateMeasure();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int count = InternalChildren.Count - 1; // nút "+N" đứng cuối
            if (count <= 0)
            {
                _shown = 0;
                if (count == 0)
                {
                    _more.Measure(new Size());
                }

                return new Size();
            }

            var unlimited = new Size(double.PositiveInfinity, availableSize.Height);
            var widths = new double[count];
            for (int i = 0; i < count; i++)
            {
                InternalChildren[i].Measure(unlimited);
                widths[i] = InternalChildren[i].DesiredSize.Width;
            }

            SetMore(count);
            _more.Measure(unlimited);
            _shown = Ux3Layout.OneLineCount(availableSize.Width, widths, _more.DesiredSize.Width);
            int hidden = count - _shown;
            double reserved = 0;
            if (hidden > 0)
            {
                SetMore(hidden);
                _more.Measure(unlimited);
                reserved = _more.DesiredSize.Width;
            }

            if (_shown == 1 && widths[0] + reserved > availableSize.Width)
            {
                InternalChildren[0].Measure(new Size(Ux3Layout.FirstItemWidth(availableSize.Width, reserved), availableSize.Height));
            }

            double width = reserved;
            double height = hidden > 0 ? _more.DesiredSize.Height : 0;
            for (int i = 0; i < _shown; i++)
            {
                width += InternalChildren[i].DesiredSize.Width;
                height = Math.Max(height, InternalChildren[i].DesiredSize.Height);
            }

            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int count = InternalChildren.Count - 1;
            double x = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                bool show = i < count ? i < _shown : _shown < count;
                // Hidden (không phải Collapsed): không đo lại bố cục, và nút ẩn không nhận bàn phím.
                child.Visibility = show ? Visibility.Visible : Visibility.Hidden;
                child.Arrange(show ? new Rect(x, 0, child.DesiredSize.Width, finalSize.Height) : new Rect());
                if (show)
                {
                    x += child.DesiredSize.Width;
                }
            }

            return finalSize;
        }

        private void SetMore(int hidden)
        {
            string text = ChatTexts.HiddenSuggestions(hidden);
            if (!Equals(_more.Content, text))
            {
                string tip = ChatTexts.HiddenSuggestionsToolTip(hidden);
                _more.Content = text;
                _more.ToolTip = tip;
                AutomationProperties.SetName(_more, tip);
            }
        }
    }
}
