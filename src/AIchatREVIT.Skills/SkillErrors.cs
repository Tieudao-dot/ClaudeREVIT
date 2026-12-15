using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Skills
{
    /// <summary>Lỗi có câu báo tiếng Việt cho người dùng (hiện nguyên văn trong khung chat / hộp thoại).</summary>
    public sealed class SkillException : Exception
    {
        public SkillException(string message)
            : base(message)
        {
        }

        public SkillException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }

    /// <summary>Câu báo lỗi và cảnh báo của Skill vẽ cho người dùng (tiếng Việt). Chữ cho Claude (tiếng Anh) ở <see cref="SkillToolProvider"/>.</summary>
    public static class SkillErrors
    {
        public const string NameMissing = "Skill cần có tên.";

        public static readonly string NameTooLong = "Tên skill dài quá " + N(SkillLimits.MaxNameLength) + " ký tự.";

        public static string NameBadCharacters(string suggestion) =>
            "Tên skill chỉ dùng chữ thường không dấu (a–z), số và gạch nối, vd \"" + suggestion + "\".";

        public static string NameBadHyphens(string suggestion) =>
            "Tên skill không bắt đầu, kết thúc bằng gạch nối và không có hai gạch nối liền nhau, vd \"" + suggestion + "\".";

        public const string NameReserved = "Tên này trùng tên thiết bị của Windows (con, nul, com1…), hãy chọn tên khác.";

        public static string NameTaken(string name) => "Đã có skill You tên \"" + name + "\". Hãy chọn tên khác.";

        public const string DescriptionMissing = "Skill cần có mô tả \"dùng khi nào\" để AIchatREVIT biết lúc nào dùng skill này.";

        public static readonly string DescriptionTooLong = "Mô tả dài quá " + N(SkillLimits.MaxDescriptionChars) + " ký tự.";

        public const string BodyMissing = "Skill chưa có nội dung hướng dẫn.";

        public static string BodyTooLong(int length) =>
            "Nội dung skill dài " + N(length) + " ký tự, quá giới hạn " + N(SkillLimits.MaxBodyChars) + " ký tự. Hãy rút gọn.";

        public const string ControlCharacters = "Skill có ký tự điều khiển lạ (không phải chữ). Hãy xoá rồi thử lại.";

        public const string FrontmatterUnclosed = "Phần đầu của SKILL.md mở bằng \"---\" mà không có dòng \"---\" đóng lại.";

        public static string FrontmatterBadLine(int line) => "Phần đầu của SKILL.md, dòng " + N(line) + ": không đọc được (cần dạng \"tên: giá trị\").";

        public static readonly string TooManyUserSkills = "Đã có " + N(SkillLimits.MaxUserSkills) + " skill You, đủ giới hạn. Hãy xoá bớt skill không dùng.";

        public const string NotUserSkill = "Skill Default và Admin không sửa đè, đổi tên hay xoá được. Sửa rồi Lưu sẽ tạo skill You mới.";

        public const string SkillNotFound = "Không tìm thấy skill này (có thể vừa bị xoá). Hãy mở lại danh sách.";

        public const string AdminNotReviewed = "Hãy bấm Xem và đọc skill Admin này trước khi bật.";

        public const string NoPreviousVersion = "Skill này chưa có bản trước để hoàn lại.";

        public static readonly string FileTooLarge = "File quá lớn (tối đa " + N(SkillLimits.MaxMarkdownFileBytes / 1024) + " KB cho file .md).";

        public static readonly string ArchiveTooLarge = "File nén quá lớn (tối đa " + N(SkillLimits.MaxArchiveBytes / (1024 * 1024)) + " MB).";

        public static readonly string ArchiveTooManyEntries = "File nén có quá nhiều file (tối đa " + N(SkillLimits.MaxArchiveEntries) + ").";

        public const string ArchiveTooBigUnpacked = "File nén giải ra quá lớn, có thể là file nén hỏng hay cố ý. Không thêm.";

        public static string ArchiveBadPath(string entry) =>
            "File nén có đường dẫn lạ (\"" + Shorten(entry) + "\": trỏ ra ngoài thư mục, đường dẫn tuyệt đối hay tên thiết bị). Không thêm gì từ file này.";

        public const string ArchiveNoSkill = "Trong file nén không có SKILL.md.";

        public const string ArchiveManySkills = "File nén có nhiều SKILL.md. Mỗi lần chỉ thêm một skill: hãy nén riêng từng skill.";

        public const string ArchiveDamaged = "File nén bị hỏng hoặc không phải file .zip.";

        public static readonly string DocxTooLarge = "File Word quá lớn (tối đa " + N(SkillLimits.MaxDocxBytes / (1024 * 1024)) + " MB).";

        public const string DocxDamaged = "File Word bị hỏng hoặc không phải file .docx.";

        public const string DocxTooBigUnpacked = "File Word giải ra quá lớn, có thể là file hỏng hay cố ý. Không đọc.";

        public const string DocxNoText = "File Word không có chữ.";

        public const string UnsupportedFile = "Chỉ thêm được SKILL.md, file .md, file nén .zip hoặc file Word .docx.";

        public static string ReadFailed(string reason) => "Không đọc được file: " + reason;

        public static string WriteFailed(string reason) => "Không ghi được skill: " + reason;

        /// <summary>File chữ không phải UTF-8 (vd lưu kiểu ANSI / Windows-1258): không đoán, báo người dùng lưu lại.</summary>
        public const string NotUtf8 = "File không lưu theo bảng mã UTF-8 nên dấu tiếng Việt sẽ bị hỏng. Hãy mở file, chọn Lưu thành với bảng mã UTF-8 rồi thử lại.";

        /// <summary>Đường dẫn đi qua lối tắt thư mục (symlink / junction): add-in không đi theo.</summary>
        public const string LinkedPath = "đường dẫn đi qua lối tắt thư mục (symlink / junction); add-in không đi theo lối tắt này.";

        // ---- cảnh báo khi thêm (vẫn thêm được) ----

        public static string WarningExecutablesSkipped(IEnumerable<string> files) =>
            "Có file chạy được hay script đi kèm (" + List(files) + "). Add-in không bao giờ chạy và không chép các file này; chỉ lấy SKILL.md.";

        public static string WarningOtherFilesSkipped(IEnumerable<string> files) =>
            "Có file khác đi kèm (" + List(files) + "). Skill vẽ chỉ là chữ: add-in chỉ lấy SKILL.md, không chép các file này.";

        public static string WarningFieldsDropped(IEnumerable<string> keys) =>
            "Phần đầu của SKILL.md có trường add-in không dùng (" + List(keys) + "), đã bỏ. Các trường này không cho skill thêm quyền gì.";

        public static string WarningNameChanged(string from, string to) =>
            "Tên \"" + Shorten(from) + "\" không hợp lệ hoặc đã có, đổi thành \"" + to + "\". Cậu sửa lại được trước khi lưu.";

        public const string WarningNoFrontmatter = "File không có phần đầu (tên, mô tả); add-in đã điền thử từ tên file và đoạn đầu, hãy kiểm lại.";

        public const string WarningDocxMacro = "File Word có macro: add-in không chạy macro, chỉ lấy phần chữ.";

        public const string WarningDocxDropped = "Ảnh, màu, phông chữ, ghi chú và nội dung nhúng trong file Word không được giữ; chỉ lấy phần chữ.";

        public const string WarningDocxTrackedChanges = "File Word có ghi thay đổi (track changes): đã lấy phần thêm vào, bỏ phần đã xoá.";

        /// <summary>Số kiểu Việt Nam: 40.000 (không dựa vào dữ liệu văn hoá của máy, để net48 / net8 / net10 cho cùng kết quả).</summary>
        internal static string N(long value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');

        internal static string Shorten(string text) => text.Length <= 80 ? text : text.Substring(0, 80) + "…";

        private static string List(IEnumerable<string> items)
        {
            List<string> all = items.ToList();
            string shown = string.Join(", ", all.Take(5).Select(Shorten));
            return all.Count > 5 ? shown + "… và " + N(all.Count - 5) + " file khác" : shown;
        }
    }
}
