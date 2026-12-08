using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AIchatREVIT.Chat.Theming;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>File theme, chọn bộ màu theo giao diện Revit, đăng ký / gỡ sự kiện đổi bộ màu (giai đoạn 1).</summary>
    public sealed class ThemeTests
    {
        /// <summary>Ngưỡng tương phản tối thiểu cho chữ thường theo WCAG 2.x mức AA.</summary>
        private const double MinTextContrast = 4.5;

        public static IEnumerable<object[]> Kinds => new[] { new object[] { ThemeKind.Light }, new object[] { ThemeKind.Dark } };

        [Theory]
        [InlineData("Dark", ThemeKind.Dark)]
        [InlineData("dark", ThemeKind.Dark)]
        [InlineData(" Dark ", ThemeKind.Dark)]
        [InlineData("Light", ThemeKind.Light)]
        [InlineData("", ThemeKind.Light)]
        [InlineData("HighContrast", ThemeKind.Light)]
        [InlineData(null, ThemeKind.Light)]
        public void FromRevitThemeName(string? name, ThemeKind expected)
        {
            Assert.Equal(expected, ThemeSelector.FromRevitThemeName(name));
        }

        [Theory]
        [InlineData("Dark", false, true, ThemeKind.Dark)] // Không theo Windows: lấy theo Revit.
        [InlineData("Light", false, false, ThemeKind.Light)]
        [InlineData("Light", true, false, ThemeKind.Dark)] // Theo Windows, Windows đang tối.
        [InlineData("Dark", true, true, ThemeKind.Light)] // Theo Windows, Windows đang sáng.
        [InlineData("Dark", true, null, ThemeKind.Dark)] // Theo Windows nhưng không đọc được Windows: lấy theo Revit.
        [InlineData(null, false, null, ThemeKind.Light)] // Không đọc được gì: bộ sáng.
        public void Resolve(string? revit, bool followsSystem, bool? windowsLight, ThemeKind expected)
        {
            Assert.Equal(expected, ThemeSelector.Resolve(revit, followsSystem, windowsLight));
        }

        [Fact]
        public void FromWindowsRegistryValue()
        {
            Assert.True(ThemeSelector.FromWindowsAppsUseLightTheme(1));
            Assert.False(ThemeSelector.FromWindowsAppsUseLightTheme(0));
            Assert.False(ThemeSelector.FromWindowsAppsUseLightTheme(0L));
            Assert.Null(ThemeSelector.FromWindowsAppsUseLightTheme(null));
            Assert.Null(ThemeSelector.FromWindowsAppsUseLightTheme("1"));
        }

        [Fact]
        public void ThemeState_RaisesOnlyOnRealChange()
        {
            var state = new ThemeState(ThemeKind.Light);
            var seen = new List<ThemeKind>();
            using (state.Subscribe(seen.Add))
            {
                Assert.False(state.Set(ThemeKind.Light));
                Assert.True(state.Set(ThemeKind.Dark));
                Assert.False(state.Set(ThemeKind.Dark));
                Assert.True(state.Set(ThemeKind.Light));
            }

            Assert.Equal(new[] { ThemeKind.Dark, ThemeKind.Light }, seen);
            Assert.Equal(ThemeKind.Light, state.Current);
        }

        [Fact]
        public void ThemeState_UnsubscribeLeavesNoHandlers_EvenAfterManyOpenClose()
        {
            var state = new ThemeState();
            for (int i = 0; i < 100; i++)
            {
                IDisposable subscription = state.Subscribe(_ => { });
                Assert.Equal(1, state.SubscriberCount);
                subscription.Dispose();
                subscription.Dispose(); // Gỡ hai lần vẫn an toàn.
                Assert.Equal(0, state.SubscriberCount);
            }

            int calls = 0;
            IDisposable removed = state.Subscribe(_ => calls++);
            removed.Dispose();
            state.Set(ThemeKind.Dark);
            Assert.Equal(0, calls);
        }

        [Fact]
        public void BothThemes_HaveSameKeys_AndCoverEveryThemeKey()
        {
            IReadOnlyDictionary<string, ThemeValue> light = RevitTheme.Resources(ThemeKind.Light);
            IReadOnlyDictionary<string, ThemeValue> dark = RevitTheme.Resources(ThemeKind.Dark);
            Assert.Equal(light.Keys.OrderBy(k => k), dark.Keys.OrderBy(k => k));

            foreach (string key in AllThemeKeyConstants())
            {
                Assert.True(light.ContainsKey(key), "Theme thiếu khoá " + key);
            }

            Assert.All(light.Keys, k => Assert.StartsWith(ThemeKeys.Prefix, k));
            foreach (string key in light.Keys)
            {
                Assert.Equal(light[key].Kind, dark[key].Kind);
            }
        }

        [Fact]
        public void OnlyColorsDifferBetweenThemes()
        {
            IReadOnlyDictionary<string, ThemeValue> light = RevitTheme.Resources(ThemeKind.Light);
            IReadOnlyDictionary<string, ThemeValue> dark = RevitTheme.Resources(ThemeKind.Dark);
            foreach (string key in light.Keys.Where(k => light[k].Kind != ThemeValueKind.Color))
            {
                Assert.Equal(light[key].ToString(), dark[key].ToString());
            }
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void TextHasEnoughContrast(ThemeKind kind)
        {
            string[] backgrounds =
            {
                ThemeKeys.PanelBackground, ThemeKeys.ChromeBackground, ThemeKeys.UserMessageBackground,
                ThemeKeys.InputBackground, ThemeKeys.CodeBackground, ThemeKeys.ButtonBackground,
                ThemeKeys.ButtonHoverBackground, ThemeKeys.ButtonPressedBackground,
            };

            foreach (string background in backgrounds)
            {
                AssertContrast(kind, ThemeKeys.Text, background, MinTextContrast);
            }

            foreach (string background in new[] { ThemeKeys.PanelBackground, ThemeKeys.ChromeBackground, ThemeKeys.UserMessageBackground, ThemeKeys.InputBackground })
            {
                AssertContrast(kind, ThemeKeys.TextSecondary, background, MinTextContrast);
            }

            AssertContrast(kind, ThemeKeys.TextError, ThemeKeys.PanelBackground, MinTextContrast);

            // Viền ô đang chọn và nét biểu tượng: tối thiểu 3:1 (thành phần giao diện, WCAG 1.4.11).
            AssertContrast(kind, ThemeKeys.FocusBorder, ThemeKeys.InputBackground, 3);
            AssertContrast(kind, ThemeKeys.IconStroke, ThemeKeys.ChromeBackground, 3);
            AssertContrast(kind, ThemeKeys.ScrollThumb, ThemeKeys.ScrollTrack, 1.3);
        }

        [Fact]
        public void LightIsLight_DarkIsDark()
        {
            Assert.True(Luminance(ThemeKind.Light, ThemeKeys.PanelBackground) > 0.8);
            Assert.True(Luminance(ThemeKind.Light, ThemeKeys.ChromeBackground) > 0.7);
            Assert.True(Luminance(ThemeKind.Dark, ThemeKeys.PanelBackground) < 0.1);
            Assert.True(Luminance(ThemeKind.Dark, ThemeKeys.ChromeBackground) < 0.1);
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void NoBrandColors(ThemeKind kind)
        {
            // Màu cam thương hiệu cũ của biểu tượng giai đoạn 0 không được dùng lại; mọi màu phải là xám / xanh dịu
            // (độ bão hoà thấp), trừ màu viền ô đang chọn và màu báo lỗi.
            string[] allowedSaturated = { ThemeKeys.FocusBorder, ThemeKeys.Selection, ThemeKeys.TextError, ThemeKeys.ButtonHoverBackground, ThemeKeys.ButtonPressedBackground };
            foreach (KeyValuePair<string, ThemeValue> pair in RevitTheme.Resources(kind).Where(p => p.Value.Kind == ThemeValueKind.Color))
            {
                Assert.NotEqual("#D97757", pair.Value.Text);
                if (!allowedSaturated.Contains(pair.Key))
                {
                    Assert.True(Saturation(pair.Value.Rgb) < 0.25, pair.Key + " " + pair.Value.Text + " quá sặc sỡ");
                }
            }
        }

        [Fact]
        public void Typography_UsesWindowsUiFontAtNinePoints()
        {
            Assert.Equal("Segoe UI", RevitTheme.UiFontFamily);
            Assert.Equal(12, RevitTheme.BodyFontSize); // 9 pt ở 96 DPI.
            Assert.True(RevitTheme.Heading1FontSize >= RevitTheme.Heading2FontSize);
            Assert.True(RevitTheme.Heading2FontSize >= RevitTheme.Heading3FontSize);
            Assert.True(RevitTheme.InputMaxHeight > RevitTheme.InputMinHeight);
        }

        [Theory]
        [InlineData("#12345")]
        [InlineData("123456")]
        [InlineData("#GG0000")]
        public void BadColor_IsRejected(string hex)
        {
            Assert.ThrowsAny<FormatException>(() => ThemeValue.FromColor(hex));
        }

        private static IEnumerable<string> AllThemeKeyConstants()
        {
            return typeof(ThemeKeys)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.Name != nameof(ThemeKeys.Prefix))
                .Select(f => (string)f.GetRawConstantValue()!);
        }

        private static void AssertContrast(ThemeKind kind, string foreground, string background, double minimum)
        {
            double ratio = Contrast(Luminance(kind, foreground), Luminance(kind, background));
            Assert.True(ratio >= minimum, kind + ": " + foreground + " trên " + background + " chỉ đạt " + ratio.ToString("0.00") + ":1");
        }

        private static double Luminance(ThemeKind kind, string key)
        {
            var (r, g, b) = ThemeValue.ParseHex(RevitTheme.ColorHex(kind, key));
            return (0.2126 * Channel(r)) + (0.7152 * Channel(g)) + (0.0722 * Channel(b));
        }

        private static double Channel(byte value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static double Contrast(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);

        private static double Saturation((byte R, byte G, byte B) rgb)
        {
            double max = Math.Max(rgb.R, Math.Max(rgb.G, rgb.B)) / 255.0;
            double min = Math.Min(rgb.R, Math.Min(rgb.G, rgb.B)) / 255.0;
            double lightness = (max + min) / 2;
            if (max == min)
            {
                return 0;
            }

            return (max - min) / (1 - Math.Abs((2 * lightness) - 1));
        }
    }
}
