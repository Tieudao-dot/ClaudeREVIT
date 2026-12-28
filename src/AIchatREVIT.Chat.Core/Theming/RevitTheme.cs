using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Chat.Theming
{
    /// <summary>
    /// FILE THEME DUY NHẤT của AIchatREVIT: mọi màu, phông, cỡ chữ, khoảng cách của khung chat, cửa sổ Giới thiệu và
    /// biểu tượng trên ribbon đều lấy từ đây. Giao diện (XAML) chỉ gọi tên khoá (<see cref="ThemeKeys"/>), không ghi số.
    /// </summary>
    /// <remarks>
    /// Cách chọn số (09/12/2026), chờ chủ dự án xem trên Revit thật rồi chỉnh tại đây:
    /// <list type="bullet">
    /// <item>Phông Segoe UI 12 px (= 9 pt), cỡ chữ giao diện mặc định của Windows; bảng Properties và Project Browser
    /// của Revit dùng chữ cỡ này (theo quan sát, chưa có tài liệu Autodesk ghi số).</item>
    /// <item>Bộ màu sáng: nền trắng, khung xám nhạt, viền xám. Bộ màu tối: xám xanh đậm (Revit 2024 trở lên đổi ribbon
    /// từ xám nhạt sang xám đậm). Autodesk không công bố mã màu của giao diện Revit, nên các mã dưới đây là ước lượng.</item>
    /// <item>Màu nhấn duy nhất là xanh của viền ô đang chọn (giống cách Revit tô ô đang sửa), không dùng màu thương hiệu.</item>
    /// <item>Mọi kích thước tính bằng đơn vị độc lập thiết bị của WPF (1/96 inch): Windows phóng to 125%, 150%, 200% thì
    /// mọi thứ to theo, chữ không vỡ.</item>
    /// </list>
    /// </remarks>
    public static class RevitTheme
    {
        // ---- Phông và cỡ chữ (dùng chung hai bộ màu) ----
        public const string UiFontFamily = "Segoe UI";
        public const string CodeFontFamily = "Consolas";
        public const double BodyFontSize = 12;
        public const double CodeFontSize = 12;
        public const double Heading1FontSize = 15;
        public const double Heading2FontSize = 13.5;
        public const double Heading3FontSize = 12;
        public const double TitleFontSize = 15;
        public const string StrongFontWeight = "SemiBold";

        // ---- Kích thước (đơn vị độc lập thiết bị) ----
        public const double BorderWidth = 1;
        public const double ScrollBarSize = 12;
        public const double ButtonMinWidth = 64;
        public const double InputMinHeight = 40;
        public const double InputMaxHeight = 160;
        public const double PaneMinWidth = 240;
        public const double ListIndentPerLevel = 14;
        public const double ListMarkerWidth = 18;

        /// <summary>Bảng màu: khoá → (sáng, tối). Mã #RRGGBB.</summary>
        private static readonly (string Key, string Light, string Dark)[] Colors =
        {
            (ThemeKeys.PanelBackground, "#FFFFFF", "#3B4453"),
            (ThemeKeys.ChromeBackground, "#F0F0F0", "#333A47"),
            (ThemeKeys.Border, "#C8C8C8", "#556073"),
            (ThemeKeys.Text, "#1E1E1E", "#F5F5F5"),
            (ThemeKeys.TextSecondary, "#5C5C5C", "#C3CAD4"),
            (ThemeKeys.TextDisabled, "#A0A0A0", "#7D8697"),
            (ThemeKeys.TextError, "#B3261E", "#FFA29A"),
            (ThemeKeys.UserMessageBackground, "#F0F0F0", "#444E60"),
            (ThemeKeys.CodeBackground, "#F5F5F5", "#2C323D"),
            (ThemeKeys.CodeBorder, "#DADADA", "#4A5466"),
            (ThemeKeys.InputBackground, "#FFFFFF", "#2C323D"),
            (ThemeKeys.InputBorder, "#ABABAB", "#5E697C"),
            (ThemeKeys.FocusBorder, "#0696D7", "#38ABDF"),
            (ThemeKeys.Selection, "#0696D7", "#38ABDF"),
            (ThemeKeys.ButtonBackground, "#F5F5F5", "#444E60"),
            (ThemeKeys.ButtonBorder, "#ABABAB", "#5E697C"),
            (ThemeKeys.ButtonHoverBackground, "#E5F1FB", "#4F5A6E"),
            (ThemeKeys.ButtonPressedBackground, "#CCE4F7", "#5A677D"),
            (ThemeKeys.ScrollTrack, "#F0F0F0", "#333A47"),
            (ThemeKeys.ScrollThumb, "#C2C2C2", "#5F6A7D"),
            (ThemeKeys.ScrollThumbHover, "#A6A6A6", "#77839A"),
            (ThemeKeys.IconStroke, "#3C3C3C", "#E8EBF0"),
            (ThemeKeys.IconFill, "#FFFFFF", "#5A6578"),
            (ThemeKeys.IconDetail, "#3C3C3C", "#E8EBF0"),
        };

        /// <summary>Khoảng cách (trái, trên, phải, dưới).</summary>
        private static readonly (string Key, double Left, double Top, double Right, double Bottom)[] Thicknesses =
        {
            (ThemeKeys.BorderThickness, BorderWidth, BorderWidth, BorderWidth, BorderWidth),
            (ThemeKeys.TopBorderThickness, 0, BorderWidth, 0, 0),
            (ThemeKeys.BottomBorderThickness, 0, 0, 0, BorderWidth),
            (ThemeKeys.ToolbarPadding, 6, 4, 6, 4),
            (ThemeKeys.MessagePadding, 8, 6, 8, 6),
            (ThemeKeys.MessageHeaderMargin, 0, 0, 0, 2),
            (ThemeKeys.BlockMargin, 0, 0, 0, 4),
            (ThemeKeys.CodePadding, 6, 4, 6, 4),
            (ThemeKeys.InputAreaPadding, 6, 6, 6, 6),
            (ThemeKeys.InputPadding, 3, 2, 3, 2),
            (ThemeKeys.InputPlaceholderMargin, 6, 3, 4, 2),
            (ThemeKeys.ScrollThumbMargin, 3, 3, 3, 3),
            (ThemeKeys.ButtonPadding, 10, 2, 10, 2),
            (ThemeKeys.ControlGap, 6, 0, 0, 0),
            (ThemeKeys.ToolbarGap, 2, 0, 0, 0), // TM4: thêm nút thư mục, khung 240 px vẫn đủ chỗ cho "Cuộc mới" ở cỡ chữ 100 %
            (ThemeKeys.ToolbarIconPadding, 4, 2, 4, 2), // nút chỉ có hình: rộng khoảng 24 px
            (ThemeKeys.StatusPadding, 6, 2, 6, 2),
            (ThemeKeys.SkillsPanelPadding, 8, 6, 8, 8),
            (ThemeKeys.DialogPadding, 16, 16, 16, 16),
            (ThemeKeys.DialogParagraphMargin, 0, 4, 0, 12),
            (ThemeKeys.DialogButtonsMargin, 0, 12, 0, 0),

            // Skill vẽ (giai đoạn 5)
            (ThemeKeys.SkillItemPadding, 0, 4, 0, 4),
            (ThemeKeys.SkillBadgePadding, 4, 0, 4, 0),
            (ThemeKeys.SkillCardPadding, 6, 4, 6, 4),
            (ThemeKeys.SkillFieldMargin, 0, 8, 0, 2),

            // Đợt UX 3: ô bảng vẽ viền phải và dưới, khung bảng vẽ viền trái và trên, nên đường kẻ luôn mảnh một nét.
            (ThemeKeys.TableOuterBorderThickness, BorderWidth, BorderWidth, 0, 0),
            (ThemeKeys.TableCellBorderThickness, 0, 0, BorderWidth, BorderWidth),
            (ThemeKeys.TableCellPadding, 6, 2, 6, 2),
            (ThemeKeys.FloatingButtonMargin, 0, 0, 16, 8),
            (ThemeKeys.ToolbarButtonPadding, 6, 2, 6, 2), // đợt UX 3 (ý 8): nút trên thanh một dòng hẹp hơn nút thường
        };

        private static readonly (string Key, double Value)[] Numbers =
        {
            (ThemeKeys.BodyFontSize, BodyFontSize),
            (ThemeKeys.CodeFontSize, CodeFontSize),
            (ThemeKeys.Heading1FontSize, Heading1FontSize),
            (ThemeKeys.Heading2FontSize, Heading2FontSize),
            (ThemeKeys.Heading3FontSize, Heading3FontSize),
            (ThemeKeys.TitleFontSize, TitleFontSize),
            (ThemeKeys.ScrollBarSize, ScrollBarSize),
            (ThemeKeys.ButtonMinWidth, ButtonMinWidth),
            (ThemeKeys.InputMinHeight, InputMinHeight),
            (ThemeKeys.InputMaxHeight, InputMaxHeight),
            (ThemeKeys.ListIndentPerLevel, ListIndentPerLevel),
            (ThemeKeys.ListMarkerWidth, ListMarkerWidth),
            (ThemeKeys.DialogDetailsMinHeight, 140),
            (ThemeKeys.DialogWidth, 520),

            // Skill vẽ (giai đoạn 5)
            (ThemeKeys.SkillListMaxHeight, 260),
            (ThemeKeys.SkillSuggestionMaxHeight, 200),
            (ThemeKeys.SkillEditorWidth, 640),
            (ThemeKeys.SkillEditorHeight, 600),
            (ThemeKeys.CardWindowWidth, 420),
            (ThemeKeys.CardWindowMaxHeight, 560),
            (ThemeKeys.SkillEditorBodyMinHeight, 200),

            // Cài đặt (đợt cải thiện UX)
            (ThemeKeys.SettingsPopupWidth, 340),
            (ThemeKeys.SettingsPopupMaxHeight, 480),

            // Danh sách cuộc trò chuyện trong khung chat (đợt UX 2)
            (ThemeKeys.HelpPanelMaxHeight, 300),

            // Đợt UX 3: ô bảng rộng hơn mức này thì xuống dòng trong ô (ý 1); nút Chép mờ khi chưa rê chuột (ý 2).
            (ThemeKeys.TableCellMaxWidth, 240),
            (ThemeKeys.FadedOpacity, 0.55),
        };

        private static readonly (string Key, string Value)[] Fonts =
        {
            (ThemeKeys.UiFont, UiFontFamily),
            (ThemeKeys.CodeFont, CodeFontFamily),
        };

        /// <summary>Các khoá cỡ chữ: là những khoá nhân theo mức "Cỡ chữ" khách chọn (đợt UX 2, U14). Cỡ chữ của khung chat chỉ đổi ở đây.</summary>
        private static readonly string[] FontSizeKeys =
        {
            ThemeKeys.BodyFontSize,
            ThemeKeys.CodeFontSize,
            ThemeKeys.Heading1FontSize,
            ThemeKeys.Heading2FontSize,
            ThemeKeys.Heading3FontSize,
            ThemeKeys.TitleFontSize,
        };

        /// <summary>Toàn bộ giá trị của một bộ màu, theo khoá (cỡ chữ 100%). Hai bộ có đúng cùng một tập khoá.</summary>
        public static IReadOnlyDictionary<string, ThemeValue> Resources(ThemeKind kind) => Resources(kind, ChatFontScale.DefaultPercent);

        /// <summary>
        /// Như <see cref="Resources(ThemeKind)"/>, các cỡ chữ nhân với <paramref name="fontScalePercent"/> / 100 (đợt UX 2, U14; giá trị
        /// ngoài các mức của <see cref="ChatFontScale"/> thì lấy mức gần nhất). Màu, khoảng cách, phông giữ nguyên.
        /// </summary>
        public static IReadOnlyDictionary<string, ThemeValue> Resources(ThemeKind kind, int fontScalePercent)
        {
            double factor = ChatFontScale.Normalize(fontScalePercent) / 100.0;
            var result = new Dictionary<string, ThemeValue>(StringComparer.Ordinal);
            foreach (var c in Colors)
            {
                result.Add(c.Key, ThemeValue.FromColor(kind == ThemeKind.Dark ? c.Dark : c.Light));
            }

            foreach (var t in Thicknesses)
            {
                result.Add(t.Key, ThemeValue.FromThickness(t.Left, t.Top, t.Right, t.Bottom));
            }

            foreach (var n in Numbers)
            {
                bool isFontSize = Array.IndexOf(FontSizeKeys, n.Key) >= 0;
                result.Add(n.Key, ThemeValue.FromNumber(isFontSize ? n.Value * factor : n.Value));
            }

            foreach (var f in Fonts)
            {
                result.Add(f.Key, ThemeValue.FromFontFamily(f.Value));
            }

            result.Add(ThemeKeys.StrongFontWeight, ThemeValue.FromFontWeight(StrongFontWeight));
            return result;
        }

        /// <summary>Mã màu #RRGGBB của một khoá màu trong một bộ màu.</summary>
        public static string ColorHex(ThemeKind kind, string key)
        {
            var entry = Colors.FirstOrDefault(c => c.Key == key);
            if (entry.Key == null)
            {
                throw new KeyNotFoundException("Không có màu " + key + " trong theme.");
            }

            return kind == ThemeKind.Dark ? entry.Dark : entry.Light;
        }
    }
}
