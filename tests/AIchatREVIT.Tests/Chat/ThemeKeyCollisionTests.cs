using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using AIchatREVIT.Chat.Theming;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Bước "ảnh giao diện" (09/12/2026): kiểu thanh cuộn trong RevitStyles.xaml từng có khoá "CR.ScrollThumb", trùng khoá màu
    /// của file theme. RevitStyles được gộp sau bộ màu nên {DynamicResource CR.ScrollThumb} trong mẫu thanh kéo lấy nhầm Style
    /// thay cho màu: vừa hiện thanh cuộn (danh sách skill dài, cửa sổ xem skill) là WPF ném InvalidCastException khi vẽ. Ảnh
    /// chụp trên CI (tests/AIchatREVIT.UiSnapshot) bắt được lỗi này. Không khoá x:Key nào trong XAML được trùng khoá theme.
    /// </summary>
    public sealed class ThemeKeyCollisionTests
    {
        private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void XamlResourceKeys_NeverShadowThemeKeys()
        {
            var themeKeys = new HashSet<string>(RevitTheme.Resources(ThemeKind.Light).Keys, StringComparer.Ordinal);
            themeKeys.UnionWith(RevitTheme.Resources(ThemeKind.Dark).Keys);
            var clashes = new List<string>();
            string separator = Path.DirectorySeparatorChar.ToString();
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("src"), "*.xaml", SearchOption.AllDirectories)
                .Where(f => !f.Contains(separator + "bin" + separator) && !f.Contains(separator + "obj" + separator)))
            {
                foreach (XAttribute key in XDocument.Load(file).Descendants().Attributes(Xaml + "Key"))
                {
                    if (themeKeys.Contains(key.Value))
                    {
                        clashes.Add(Path.GetFileName(file) + ": " + key.Value);
                    }
                }
            }

            Assert.True(clashes.Count == 0, "Khoá XAML trùng khoá theme (lấy nhầm giá trị khi vẽ):\n" + string.Join("\n", clashes));
        }
    }
}
