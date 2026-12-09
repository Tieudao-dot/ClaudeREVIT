using System;
using System.Collections.Generic;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.Mvvm
{
    /// <summary>Các kiểu mở cửa sổ sửa skill.</summary>
    public enum SkillEditorMode
    {
        /// <summary>Tạo mới / sửa: sửa được, nút Lưu.</summary>
        Edit,

        /// <summary>Xem trước khi thêm (từ file, nháp của Claude, bản sửa từ ứng dụng ngoài): sửa được, có danh sách lưu ý.</summary>
        Review,

        /// <summary>Chỉ xem (skill Default / Admin, bản gốc mới): không sửa được.</summary>
        View,
    }

    /// <summary>Yêu cầu mở cửa sổ sửa / xem skill.</summary>
    public sealed class SkillEditorRequest
    {
        public SkillEditorRequest(SkillEditorMode mode, string title, SkillDocument document)
        {
            Mode = mode;
            Title = title ?? string.Empty;
            Document = document ?? throw new ArgumentNullException(nameof(document));
        }

        public SkillEditorMode Mode { get; }

        public string Title { get; }

        public SkillDocument Document { get; }

        /// <summary>Câu giới thiệu trên cùng (có thể trống).</summary>
        public string Intro { get; set; } = string.Empty;

        /// <summary>Lưu ý (file bị bỏ qua, tên đã đổi…).</summary>
        public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();

        /// <summary>Chữ trên nút đồng ý (Lưu, Thêm, Đã xem…); trống thì chỉ có nút Đóng.</summary>
        public string AcceptText { get; set; } = string.Empty;

        /// <summary>Hiện ô "Bật skill sau khi lưu".</summary>
        public bool ShowEnableOption { get; set; }

        public bool EnableByDefault { get; set; }

        /// <summary>Tên có được đổi không (skill You đang sửa: được; xem: không).</summary>
        public bool NameEditable { get; set; } = true;

        /// <summary>Kiểm thêm ngoài <see cref="SkillDocument.Problems"/> (vd tên đã có). Trả danh sách lỗi; rỗng là được.</summary>
        public Func<SkillDocument, IReadOnlyList<string>>? Validate { get; set; }
    }

    /// <summary>Kết quả khi người dùng bấm nút đồng ý.</summary>
    public sealed class SkillEditorResult
    {
        public SkillEditorResult(SkillDocument document, bool enable)
        {
            Document = document;
            Enable = enable;
        }

        public SkillDocument Document { get; }

        public bool Enable { get; }
    }

    /// <summary>Hộp thoại của mục "Skill vẽ" (bản WPF theo bộ màu Revit; test dùng bản giả). Gọi trên luồng giao diện.</summary>
    public interface ISkillDialogs
    {
        /// <summary>Chọn file để thêm (SKILL.md, .md, .zip, .docx). Null nếu huỷ.</summary>
        string? PickImportFile();

        /// <summary>Chọn chỗ lưu khi xuất. Định dạng thư mục: trả đường dẫn một file trong thư mục cha đã chọn. Null nếu huỷ.</summary>
        string? PickExportPath(string suggestedFileName, SkillExportFormat format);

        /// <summary>Mở cửa sổ sửa / xem. Null nếu người dùng đóng / huỷ.</summary>
        SkillEditorResult? ShowEditor(SkillEditorRequest request);

        bool Confirm(string title, string message, string confirmText, string cancelText);

        void ShowMessage(string title, string message);
    }
}
