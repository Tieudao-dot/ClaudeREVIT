using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using AIchatREVIT.Chat.Theming.Styles;

namespace AIchatREVIT.Chat.Theming
{
    /// <summary>
    /// Đổi các giá trị trong file theme (<see cref="RevitTheme"/>) sang tài nguyên WPF và gắn vào một cửa sổ / khung.
    /// File này chỉ chuyển kiểu, không chứa màu hay số nào.
    /// </summary>
    public static class ThemeResources
    {
        /// <summary>Dựng bộ tài nguyên WPF của một bộ màu.</summary>
        public static ResourceDictionary Create(ThemeKind kind) => Create(kind, ChatFontScale.DefaultPercent);

        /// <summary>Như <see cref="Create(ThemeKind)"/>, các cỡ chữ nhân theo mức cỡ chữ (đợt UX 2, U14).</summary>
        public static ResourceDictionary Create(ThemeKind kind, int fontScalePercent)
        {
            var dictionary = new ResourceDictionary();
            foreach (KeyValuePair<string, ThemeValue> pair in RevitTheme.Resources(kind, fontScalePercent))
            {
                dictionary[pair.Key] = ToWpf(pair.Value);
            }

            return dictionary;
        }

        /// <summary>Màu của một khoá trong một bộ màu (dùng khi vẽ biểu tượng).</summary>
        public static Color ColorOf(ThemeKind kind, string key)
        {
            var (r, g, b) = ThemeValue.ParseHex(RevitTheme.ColorHex(kind, key));
            return Color.FromRgb(r, g, b);
        }

        /// <summary>
        /// Gắn theme vào <paramref name="root"/> (khung chat, cửa sổ): thêm bộ màu hiện tại và các kiểu nút, ô nhập, thanh
        /// cuộn; đổi bộ màu ngay khi <paramref name="state"/> đổi. Dispose kết quả khi đóng để gỡ đăng ký.
        /// </summary>
        public static IDisposable Attach(FrameworkElement root, ThemeState state)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            var binding = new Binding(root, state);
            binding.Subscription = state.Subscribe(binding.OnThemeChanged);
            return binding;
        }

        private static object ToWpf(ThemeValue value)
        {
            switch (value.Kind)
            {
                case ThemeValueKind.Color:
                    var (r, g, b) = value.Rgb;
                    var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
                    brush.Freeze();
                    return brush;
                case ThemeValueKind.Number:
                    return value.Number;
                case ThemeValueKind.Thickness:
                    return new Thickness(value.Numbers[0], value.Numbers[1], value.Numbers[2], value.Numbers[3]);
                case ThemeValueKind.FontFamily:
                    return new FontFamily(value.Text);
                case ThemeValueKind.FontWeight:
                    object? weight = new FontWeightConverter().ConvertFromInvariantString(value.Text);
                    return weight ?? FontWeights.Normal;
                default:
                    throw new NotSupportedException("Loại giá trị theme chưa hỗ trợ: " + value.Kind);
            }
        }

        private sealed class Binding : IDisposable
        {
            private readonly FrameworkElement _root;
            private readonly ThemeState _state;
            private ResourceDictionary? _values;

            public Binding(FrameworkElement root, ThemeState state)
            {
                _root = root;
                _state = state;
                _values = Create(state.Current, state.FontScalePercent);
                root.Resources.MergedDictionaries.Add(_values);
                root.Resources.MergedDictionaries.Add(new RevitStyles());
            }

            public IDisposable? Subscription { get; set; }

            public void OnThemeChanged(ThemeKind kind)
            {
                if (_root.Dispatcher.CheckAccess())
                {
                    Apply(kind);
                }
                else
                {
                    _root.Dispatcher.BeginInvoke(new Action(() => Apply(kind)));
                }
            }

            public void Dispose()
            {
                Subscription?.Dispose();
                Subscription = null;
            }

            private void Apply(ThemeKind kind)
            {
                if (Subscription == null || _values == null)
                {
                    return;
                }

                // Thay cả bộ tài nguyên: mọi {DynamicResource CR.…} trong cây giao diện cập nhật ngay.
                int index = _root.Resources.MergedDictionaries.IndexOf(_values);
                ResourceDictionary next = Create(kind, _state.FontScalePercent);
                if (index >= 0)
                {
                    _root.Resources.MergedDictionaries[index] = next;
                }
                else
                {
                    _root.Resources.MergedDictionaries.Insert(0, next);
                }

                _values = next;
            }
        }
    }
}
