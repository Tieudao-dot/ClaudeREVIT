using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AIchatREVIT.Chat.Theming;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Kiểm mã giao diện theo quy tắc "Giao diện theo kiểu Revit" và "Tách phần test được" của CLAUDE.md
    /// (giai đoạn 1): không viết cứng màu, phông, cỡ chữ, khoảng cách ngoài file theme; mọi khoá theme dùng trong giao
    /// diện đều có thật; phần lõi không dính WPF / Revit; đăng ký sự kiện có gỡ khi Revit đóng.
    /// </summary>
    public sealed class UiHygieneTests
    {
        private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

        /// <summary>Thuộc tính giao diện phải lấy từ theme (giá trị bắt đầu bằng "{").</summary>
        private static readonly string[] ThemedProperties =
        {
            "Foreground", "Background", "BorderBrush", "Fill", "Stroke", "CaretBrush", "SelectionBrush", "Color",
            "FontFamily", "FontSize", "FontWeight",
            "Margin", "Padding", "BorderThickness",
            "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight",
        };

        /// <summary>Giá trị chữ được phép (không phải màu hay số của theme).</summary>
        private static readonly string[] AllowedLiterals = { "0", "Auto", "Transparent", "*" };

        [Fact]
        public void Xaml_HasNoHardCodedThemeValues()
        {
            var problems = new List<string>();
            foreach (string file in XamlFiles())
            {
                XDocument doc = XDocument.Load(file);
                string name = Path.GetFileName(file);

                foreach (XElement element in doc.Descendants())
                {
                    // Thuộc tính viết trên thẻ: <TextBlock FontSize="12" />
                    foreach (XAttribute attribute in element.Attributes())
                    {
                        string property = attribute.Name.LocalName;
                        if (attribute.Name.Namespace == XNamespace.None && IsThemed(property) && !IsAllowed(attribute.Value))
                        {
                            problems.Add(name + ": " + element.Name.LocalName + "." + property + "=\"" + attribute.Value + "\"");
                        }
                    }

                    // Setter trong Style: <Setter Property="FontSize" Value="12" />
                    if (element.Name.LocalName == "Setter")
                    {
                        string? property = (string?)element.Attribute("Property");
                        string? value = (string?)element.Attribute("Value");
                        if (property != null && value != null && IsThemed(property.Split('.').Last()) && !IsAllowed(value))
                        {
                            problems.Add(name + ": Setter " + property + "=\"" + value + "\"");
                        }
                    }
                }

                string text = File.ReadAllText(file);
                foreach (Match match in Regex.Matches(text, "\"#[0-9A-Fa-f]{3,8}\""))
                {
                    problems.Add(name + ": mã màu " + match.Value);
                }
            }

            Assert.True(problems.Count == 0, "Giá trị viết cứng ngoài file theme:\n" + string.Join("\n", problems));
        }

        [Fact]
        public void AccountNag_KeepsItsTextOnItsOwnLine_AndTheAccountBarIsGone()
        {
            // Đợt cải thiện UX: khối tài khoản ở đầu khung chat (ba nút Đăng nhập / Đăng xuất / Kiểm lại) đã chuyển vào Cài đặt. Còn
            // lại một dòng nhắc khi chưa đăng nhập: chữ một hàng riêng, một nút ở hàng dưới trong WrapPanel (xuống dòng khi khung hẹp,
            // bước test giai đoạn 2: bề rộng tối thiểu RevitTheme.PaneMinWidth = 240).
            XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            Assert.DoesNotContain(doc.Descendants(), e => (string?)e.Attribute(Xaml + "Name") == "AccountBar");
            XElement bar = doc.Descendants().Single(e => (string?)e.Attribute(Xaml + "Name") == "AccountNag");
            XElement text = bar.Descendants().Single(e => (string?)e.Attribute(Xaml + "Name") == "AccountNagTextBlock");
            XElement buttons = bar.Descendants().Single(e => (string?)e.Attribute(Xaml + "Name") == "AccountNagButtons");

            Assert.Equal("StackPanel", text.Parent!.Name.LocalName);
            Assert.Null((string?)text.Parent.Attribute("Orientation"));
            Assert.Same(text.Parent, buttons.Parent);
            Assert.Equal("WrapPanel", buttons.Name.LocalName);
            Assert.Single(buttons.Elements(), e => e.Name.LocalName == "Button");
            Assert.DoesNotContain(bar.Descendants(), e => e.Name.LocalName == "DockPanel");
        }

        [Fact]
        public void Toolbar_StaysOnOneLine_WithAllItsButtons()
        {
            // Đợt UX 3 (ý 8, chốt 22/12/2026): thanh một dòng, nút đầu co lại, không xuống dòng. Thay cho quy tắc xuống dòng cũ.
            XDocument doc = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            XElement toolbar = doc.Descendants().First(e => e.Name.LocalName == "Border" && (string?)e.Attribute("Padding") == "{DynamicResource CR.ToolbarPadding}");
            XElement panel = Assert.Single(toolbar.Elements());
            Assert.Equal("ShrinkFirstPanel", panel.Name.LocalName);
            Assert.DoesNotContain(toolbar.Descendants(), e => e.Name.LocalName == "WrapPanel");
            Assert.Equal(
                new[] { "Button", "SettingsBar", "ToggleButton", "HistoryBar", "ToggleButton", "Popup" },
                panel.Elements().Select(e => e.Name.LocalName));
            Assert.Equal(
                new[] { "NewConversationButton", "MoreButton", "HistoryMenu", "HelpToggle", "MorePopup" },
                panel.Elements().Select(e => (string?)e.Attribute(Xaml + "Name")).Where(n => n != null));
        }

        [Fact]
        public void SettingsPanel_IsAThemedPopup_NotAWindowsContextMenu_AndHasTheFourSections()
        {
            string bar = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "SettingsBar.xaml"));
            Assert.Contains("<Popup", bar);
            Assert.Contains("SettingsPanel", bar);
            string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "SettingsPanel.xaml"));
            foreach (string text in new[] { bar, xaml })
            {
                Assert.DoesNotContain("<ContextMenu", text);
                Assert.DoesNotContain(".ContextMenu", text);
                Assert.DoesNotContain("<RadioButton", text);
                Assert.DoesNotContain("<CheckBox", text);
            }

            foreach (string header in new[] { "SettingsAccountHeader", "SettingsModelHeader", "SettingsEffortHeader", "SettingsOptionsHeader" })
            {
                Assert.Contains(header, xaml);
            }
        }

        [Fact]
        public void EveryThemeKeyUsed_Exists()
        {
            var known = new HashSet<string>(RevitTheme.Resources(ThemeKind.Light).Keys, StringComparer.Ordinal);
            foreach (string file in XamlFiles())
            {
                foreach (XAttribute key in XDocument.Load(file).Descendants().Attributes(Xaml + "Key"))
                {
                    known.Add(key.Value);
                }
            }

            var missing = new List<string>();
            var keyUse = new Regex(@"(?:DynamicResource|StaticResource)\s+(CR\.[A-Za-z0-9]+)|""(CR\.[A-Za-z0-9]+)""", RegexOptions.CultureInvariant);
            foreach (string file in XamlFiles().Concat(SourceFiles("AIchatREVIT.Chat")).Concat(SourceFiles("AIchatREVIT.Addin")))
            {
                foreach (Match match in keyUse.Matches(File.ReadAllText(file)))
                {
                    string key = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                    if (!known.Contains(key))
                    {
                        missing.Add(Path.GetFileName(file) + ": " + key);
                    }
                }
            }

            Assert.True(missing.Count == 0, "Khoá theme không có thật:\n" + string.Join("\n", missing));
        }

        [Fact]
        public void CSharpUiCode_HasNoHardCodedColorsOrFonts()
        {
            // Chỉ ThemeResources.cs được đổi mã màu của file theme sang Color của WPF.
            // Độ đậm chữ (FontWeights.*) cũng là giá trị của theme (khoá CR.StrongFontWeight); cỡ chữ gán số trực tiếp
            // (FontSize = 12) cũng bị bắt.
            var pattern = new Regex(
                @"Color\.From(A?)Rgb\(|\bBrushes\.|\bColors\.|SystemColors\.|new FontFamily\(""|\bFontWeights\.|\bFontSize\s*=\s*\d",
                RegexOptions.CultureInvariant);
            var problems = new List<string>();
            foreach (string file in SourceFiles("AIchatREVIT.Chat").Concat(SourceFiles("AIchatREVIT.Addin")))
            {
                if (Path.GetFileName(file) == "ThemeResources.cs")
                {
                    continue;
                }

                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (pattern.IsMatch(lines[i]))
                    {
                        problems.Add(Path.GetFileName(file) + ":" + (i + 1) + ": " + lines[i].Trim());
                    }
                }
            }

            Assert.True(problems.Count == 0, "Màu / phông viết cứng ngoài file theme:\n" + string.Join("\n", problems));
        }

        [Fact]
        public void NoBrandOrangeAnywhereInSource()
        {
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("src"), "*.*", SearchOption.AllDirectories).Where(IsSourceFile))
            {
                string text = File.ReadAllText(file);
                Assert.DoesNotContain("D97757", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("0xD9, 0x77, 0x57", text, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void ChatCore_IsNetStandard_WithoutWpfOrRevit()
        {
            XDocument csproj = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "AIchatREVIT.Chat.Core.csproj"));
            Assert.Equal("netstandard2.0", csproj.Descendants("TargetFramework").Single().Value);
            Assert.Empty(csproj.Descendants("TargetFrameworks"));
            Assert.DoesNotContain(csproj.Descendants("UseWPF"), e => e.Value == "true");
            Assert.DoesNotContain(csproj.Descendants("UseWindowsForms"), e => e.Value == "true");
            Assert.Empty(csproj.Descendants("PackageReference"));
            Assert.Empty(csproj.Descendants("Reference"));
            // Giai đoạn 5: thêm kho Skill vẽ; quản lý thiết bị mức 1: thêm Device (cả hai netstandard2.0, không WPF / Revit).
            Assert.Equal(
                new[] { "AIchatREVIT.Agent.csproj", "AIchatREVIT.Device.csproj", "AIchatREVIT.Skills.csproj", "AIchatREVIT.Tools.Core.csproj" }, // đợt LV1: thẻ xác nhận dùng IApprovalSurface của Tools.Core
                csproj.Descendants("ProjectReference").Select(r => Path.GetFileName(((string?)r.Attribute("Include") ?? string.Empty).Replace('\\', '/'))).OrderBy(n => n, StringComparer.Ordinal));

            // Mã lõi chỉ được dùng System.Windows.Input (ICommand, có sẵn trong netstandard2.0), không dùng gì khác của WPF.
            var forbidden = new Regex(@"^\s*using\s+(System\.Windows(?!\.Input;)|Autodesk\.)", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            foreach (string file in SourceFiles("AIchatREVIT.Chat.Core"))
            {
                Assert.False(forbidden.IsMatch(File.ReadAllText(file)), file + " dùng WPF hoặc Revit");
            }
        }

        [Fact]
        public void ChatCore_IsLoadedOnTestRuntime()
        {
            // Test chạy được trên máy không có WPF / Revit chứng tỏ lõi không cần chúng lúc chạy.
            Assert.Equal("AIchatREVIT.Chat.Core", typeof(RevitTheme).Assembly.GetName().Name);
            Assert.DoesNotContain(
                typeof(RevitTheme).Assembly.GetReferencedAssemblies(),
                a => a.Name!.StartsWith("PresentationFramework", StringComparison.Ordinal) || a.Name.StartsWith("RevitAPI", StringComparison.Ordinal));
        }

        [Fact]
        public void Addin_UnsubscribesEverythingOnShutdown()
        {
            string app = ReadAddin("App.cs");
            string onShutdown = app.Substring(app.IndexOf("public Result OnShutdown", StringComparison.Ordinal));
            Assert.Contains("_ribbon?.Dispose()", onShutdown);
            Assert.Contains("AddinServices.ChatPane?.Dispose()", onShutdown);
            Assert.Contains("_theme?.Dispose()", onShutdown);

            string coordinator = ReadAddin("ThemeCoordinator.cs");
            Assert.Contains("RevitUiCompat.SubscribeThemeChanged", coordinator);
            Assert.Contains("RevitUiCompat.UnsubscribeThemeChanged", coordinator);
            Assert.Contains("SystemEvents.UserPreferenceChanged += OnWindowsPreferenceChanged", coordinator);
            Assert.Contains("SystemEvents.UserPreferenceChanged -= OnWindowsPreferenceChanged", coordinator);

            string compat = ReadAddin("RevitUiCompat.cs");
            Assert.Contains("application.ThemeChanged += handler", compat);
            Assert.Contains("application.ThemeChanged -= handler", compat);

            // Revit API về theme chỉ được gọi trong RevitUiCompat.cs (chỗ khác nhau giữa các đời gom về một nơi).
            foreach (string file in SourceFiles("AIchatREVIT.Addin").Where(f => Path.GetFileName(f) != "RevitUiCompat.cs"))
            {
                string text = File.ReadAllText(file);
                Assert.DoesNotContain("UIThemeManager", text);
                Assert.DoesNotContain(".ThemeChanged +=", text);
            }

            // Khung chat: theme gắn bằng IDisposable và gỡ trong Dispose.
            string pane = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml.cs"));
            Assert.Contains("_theme = ThemeResources.Attach(this, themeState)", pane);
            Assert.Contains("_theme.Dispose()", pane);
            Assert.Contains("ViewModel.Dispose()", pane);

            // Cửa sổ Giới thiệu đã bỏ (bước gộp LV1): nút ribbon mở Cài đặt > Kiểm tra hệ thống trong khung chat.
            Assert.False(File.Exists(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "AboutWindow.xaml.cs")));
        }

        [Fact]
        public void Addin_NeverLetsExceptionsEscapeToRevit()
        {
            // Mỗi điểm Revit gọi vào (khởi động, đóng, lệnh, dựng khung) có try/catch bao toàn bộ.
            foreach (string file in new[] { "App.cs", "ChatPaneHost.cs", Path.Combine("Commands", "ChatToggleCommand.cs"), Path.Combine("Commands", "AboutCommand.cs") })
            {
                Assert.Contains("catch (Exception", ReadAddin(file));
            }

            string host = ReadAddin("ChatPaneHost.cs");
            string setup = host.Substring(host.IndexOf("public void SetupDockablePane", StringComparison.Ordinal));
            Assert.True(setup.IndexOf("try", StringComparison.Ordinal) < setup.IndexOf("GetOrCreateContent", StringComparison.Ordinal));
            Assert.Contains("DockPosition = DockPosition.Right", host);
        }

        [Fact]
        public void RibbonButtons_HaveLargeAndSmallIcons_ForBothThemes()
        {
            string ribbon = ReadAddin("RibbonSetup.cs");
            Assert.Contains("button.LargeImage = icon(RibbonIcons.LargeSize, kind)", ribbon);
            Assert.Contains("button.Image = icon(RibbonIcons.SmallSize, kind)", ribbon);
            Assert.Contains("theme.Subscribe(UpdateIcons)", ribbon);
            Assert.Contains("\"Chat\"", ribbon);
            Assert.Contains("\"Giới thiệu\"", ribbon);

            string icons = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Icons", "RibbonIcons.cs"));
            Assert.Contains("public const int LargeSize = 32;", icons);
            Assert.Contains("public const int SmallSize = 16;", icons);
            Assert.Contains("new RenderTargetBitmap(size, size, 96, 96", icons);
        }

        private static bool IsThemed(string property) => ThemedProperties.Contains(property, StringComparer.Ordinal);

        private static bool IsAllowed(string value) => value.StartsWith("{", StringComparison.Ordinal) || AllowedLiterals.Contains(value);

        private static IEnumerable<string> XamlFiles() =>
            Directory.GetFiles(RepoLayout.PathOf("src"), "*.xaml", SearchOption.AllDirectories).Where(f => !IsBuildOutput(f));

        private static IEnumerable<string> SourceFiles(string project) =>
            Directory.GetFiles(RepoLayout.PathOf("src", project), "*.cs", SearchOption.AllDirectories).Where(f => !IsBuildOutput(f));

        private static bool IsSourceFile(string file) =>
            !IsBuildOutput(file) && (file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".xaml", StringComparison.Ordinal));

        private static bool IsBuildOutput(string file)
        {
            string separator = Path.DirectorySeparatorChar.ToString();
            return file.Contains(separator + "obj" + separator) || file.Contains(separator + "bin" + separator);
        }

        private static string ReadAddin(string relative) => File.ReadAllText(Path.Combine(RepoLayout.PathOf("src", "AIchatREVIT.Addin"), relative));
    }
}
