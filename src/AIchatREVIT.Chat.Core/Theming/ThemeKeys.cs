namespace AIchatREVIT.Chat.Theming
{
    /// <summary>
    /// Tên khoá tài nguyên theme. XAML gọi bằng <c>{DynamicResource CR.…}</c> để đổi sáng / tối ngay lập tức.
    /// Giá trị của từng khoá nằm trong <see cref="RevitTheme"/>.
    /// </summary>
    public static class ThemeKeys
    {
        public const string Prefix = "CR.";

        // Màu (bản WPF đổi thành SolidColorBrush)
        public const string PanelBackground = "CR.PanelBackground";
        public const string ChromeBackground = "CR.ChromeBackground";
        public const string Border = "CR.Border";
        public const string Text = "CR.Text";
        public const string TextSecondary = "CR.TextSecondary";
        public const string TextDisabled = "CR.TextDisabled";
        public const string TextError = "CR.TextError";
        public const string UserMessageBackground = "CR.UserMessageBackground";
        public const string CodeBackground = "CR.CodeBackground";
        public const string CodeBorder = "CR.CodeBorder";
        public const string InputBackground = "CR.InputBackground";
        public const string InputBorder = "CR.InputBorder";
        public const string FocusBorder = "CR.FocusBorder";
        public const string Selection = "CR.Selection";
        public const string ButtonBackground = "CR.ButtonBackground";
        public const string ButtonBorder = "CR.ButtonBorder";
        public const string ButtonHoverBackground = "CR.ButtonHoverBackground";
        public const string ButtonPressedBackground = "CR.ButtonPressedBackground";
        public const string ScrollTrack = "CR.ScrollTrack";
        public const string ScrollThumb = "CR.ScrollThumb";
        public const string ScrollThumbHover = "CR.ScrollThumbHover";
        public const string IconStroke = "CR.IconStroke";
        public const string IconFill = "CR.IconFill";
        public const string IconDetail = "CR.IconDetail";

        // Phông
        public const string UiFont = "CR.UiFont";
        public const string CodeFont = "CR.CodeFont";
        public const string StrongFontWeight = "CR.StrongFontWeight";

        // Cỡ chữ và kích thước (số)
        public const string BodyFontSize = "CR.BodyFontSize";
        public const string CodeFontSize = "CR.CodeFontSize";
        public const string Heading1FontSize = "CR.Heading1FontSize";
        public const string Heading2FontSize = "CR.Heading2FontSize";
        public const string Heading3FontSize = "CR.Heading3FontSize";
        public const string TitleFontSize = "CR.TitleFontSize";
        public const string ScrollBarSize = "CR.ScrollBarSize";
        public const string ButtonMinWidth = "CR.ButtonMinWidth";
        public const string InputMinHeight = "CR.InputMinHeight";
        public const string InputMaxHeight = "CR.InputMaxHeight";
        public const string ListIndentPerLevel = "CR.ListIndentPerLevel";
        public const string ListMarkerWidth = "CR.ListMarkerWidth";
        public const string DialogDetailsMinHeight = "CR.DialogDetailsMinHeight";
        public const string DialogWidth = "CR.DialogWidth";

        // Khoảng cách (Thickness)
        public const string BorderThickness = "CR.BorderThickness";
        public const string TopBorderThickness = "CR.TopBorderThickness";
        public const string BottomBorderThickness = "CR.BottomBorderThickness";
        public const string ToolbarPadding = "CR.ToolbarPadding";
        public const string MessagePadding = "CR.MessagePadding";
        public const string MessageHeaderMargin = "CR.MessageHeaderMargin";
        public const string BlockMargin = "CR.BlockMargin";
        public const string CodePadding = "CR.CodePadding";
        public const string InputAreaPadding = "CR.InputAreaPadding";
        public const string InputPadding = "CR.InputPadding";
        public const string InputPlaceholderMargin = "CR.InputPlaceholderMargin";
        public const string ScrollThumbMargin = "CR.ScrollThumbMargin";
        public const string ButtonPadding = "CR.ButtonPadding";
        public const string ControlGap = "CR.ControlGap";
        public const string ToolbarGap = "CR.ToolbarGap";
        public const string ToolbarIconPadding = "CR.ToolbarIconPadding";
        public const string StatusPadding = "CR.StatusPadding";
        public const string SkillsPanelPadding = "CR.SkillsPanelPadding";
        public const string DialogPadding = "CR.DialogPadding";
        public const string DialogParagraphMargin = "CR.DialogParagraphMargin";
        public const string DialogButtonsMargin = "CR.DialogButtonsMargin";

        // Skill vẽ (giai đoạn 5): danh sách skill, gợi ý khi gõ /, cửa sổ sửa skill
        public const string SkillItemPadding = "CR.SkillItemPadding";
        public const string SkillBadgePadding = "CR.SkillBadgePadding";
        public const string SkillCardPadding = "CR.SkillCardPadding";
        public const string SkillFieldMargin = "CR.SkillFieldMargin";
        public const string SkillListMaxHeight = "CR.SkillListMaxHeight";
        public const string SkillSuggestionMaxHeight = "CR.SkillSuggestionMaxHeight";
        public const string SkillEditorWidth = "CR.SkillEditorWidth";
        public const string SkillEditorHeight = "CR.SkillEditorHeight";

        /// <summary>Feedback F1: bề rộng cửa sổ thẻ, cửa sổ báo cáo và chiều cao tối đa của chúng (số chờ duyệt).</summary>
        public const string CardWindowWidth = "CR.CardWindowWidth";

        public const string CardWindowMaxHeight = "CR.CardWindowMaxHeight";
        public const string SkillEditorBodyMinHeight = "CR.SkillEditorBodyMinHeight";

        // Cài đặt (đợt cải thiện UX): bảng mở ra từ nút Cài đặt
        public const string SettingsPopupWidth = "CR.SettingsPopupWidth";
        public const string SettingsPopupMaxHeight = "CR.SettingsPopupMaxHeight";

        /// <summary>
        /// Chiều cao tối đa của danh sách cuộc trò chuyện (cuộn khi dài hơn). Tên cũ từ đợt UX 2; bảng Trợ giúp không còn dùng
        /// (chốt 22/12/2026).
        /// </summary>
        public const string HelpPanelMaxHeight = "CR.HelpPanelMaxHeight";

        // Đợt UX 3: bảng trong câu trả lời (ý 1), nút Chép mờ (ý 2), nút "Có tin mới" (ý 4)
        public const string TableOuterBorderThickness = "CR.TableOuterBorderThickness";
        public const string TableCellBorderThickness = "CR.TableCellBorderThickness";
        public const string TableCellPadding = "CR.TableCellPadding";
        public const string TableCellMaxWidth = "CR.TableCellMaxWidth";
        public const string FadedOpacity = "CR.FadedOpacity";
        public const string FloatingButtonMargin = "CR.FloatingButtonMargin";
        public const string ToolbarButtonPadding = "CR.ToolbarButtonPadding";
    }
}
