using System.Globalization;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): câu gửi Claude (tiếng Anh, có gợi ý sửa) của đường lệnh xuất: cổng từ chối, thư mục xuất không an
    /// toàn, thiếu dung lượng. Câu khách thấy (tiếng Việt) ở <see cref="SafetyTexts"/>.
    /// </summary>
    public static class ExportErrors
    {
        /// <summary>Khách bấm Không ở hộp hỏi trước khi xuất.</summary>
        public const string ExportDeclined =
            "The user declined the export. Nothing was exported and the model was not changed. Do not retry the same export unless the user asks again.";

        /// <summary>Đã chạy đủ số lệnh xuất cho phép trong lượt chat này.</summary>
        public static string TooManyExportsInTurn =>
            "This chat turn already ran " + ToolLimits.MaxExportsPerTurn.ToString(CultureInfo.InvariantCulture)
            + " export commands, the most AIchatREVIT allows in one turn. Nothing was exported. Tell the user what was exported so far "
            + "and ask them to send a new message to continue exporting.";

        /// <summary>Thư mục xuất (hoặc đường dẫn file trong đó) không an toàn để ghi.</summary>
        public static string UnsafeExportPath(string reason) =>
            "AIchatREVIT cannot write the export there: " + reason + " Nothing was exported. Export files only go to the user's "
            + "Documents\\AIchatREVIT\\Xuat folder, which must be a normal local folder (not a network path, junction or symbolic link).";

        /// <summary>Không giữ được thư mục xuất trong lúc ghi (<c>Files/PathPin.cs</c>).</summary>
        public static string CannotHold(string reason) =>
            "AIchatREVIT could not lock the export folder for writing: " + reason + " Nothing was exported there. Ask the user to close programs that "
            + "are moving or syncing that folder, then try again.";

        /// <summary>Đuôi của lỗi Revit khi xuất: nói rõ add-in đang giữ thư mục, để người đọc nhật ký biết mà xét.</summary>
        public static string WhileHeld(string message) =>
            message + " (While Revit writes, AIchatREVIT keeps the export folder locked against renaming and deleting.)";

        /// <summary>Ổ chứa thư mục xuất còn quá ít chỗ.</summary>
        public static string NotEnoughDiskSpace(long freeMb) =>
            "Not enough free disk space for the export: the drive of the Documents\\AIchatREVIT\\Xuat folder has "
            + freeMb.ToString(CultureInfo.InvariantCulture) + " MB free and AIchatREVIT needs at least "
            + ToolLimits.ExportMinFreeDiskMb.ToString(CultureInfo.InvariantCulture)
            + " MB. Nothing was exported. Ask the user to free some disk space, then try again.";

        /// <summary>Bước khép lượt A: ổ không đủ chỗ cho một file sắp ghi (kiểm trước khi tạo file, nên không có file dở).</summary>
        public static string NotEnoughDiskSpaceForFile(string file, long neededBytes, long freeBytes) =>
            "Not enough free disk space to write \"" + file + "\": it needs " + Kb(neededBytes) + " KB and the drive of the "
            + "Documents\\AIchatREVIT\\Xuat folder has " + Kb(freeBytes) + " KB free. The file was not created. Ask the user to free some "
            + "disk space, then try again.";

        /// <summary>
        /// Bước khép lượt A: lỗi đĩa giữa lúc ghi một file (thường là ổ đầy). Lớp lõi không xoá file, nên nêu đúng tên file có thể dở để
        /// khách tự xoá. Không kèm câu lỗi gốc của hệ điều hành (có thể chứa đường dẫn đầy đủ, tên tài khoản Windows).
        /// </summary>
        public static string IncompleteFile(string file, string? exportFolder) =>
            "Writing \"" + file + "\" failed part way with a disk error (the disk may be full). AIchatREVIT does not remove files, so an "
            + "incomplete \"" + file + "\" may remain in the export folder" + (string.IsNullOrEmpty(exportFolder) ? string.Empty : " \"" + exportFolder + "\"")
            + " under Documents\\AIchatREVIT\\Xuat. Tell the user to delete that file and free some disk space, then export again.";

        /// <summary>Không tạo được thư mục xuất mới (trùng tên quá nhiều lần, lỗi đĩa…).</summary>
        public static string CannotCreateFolder(string reason) =>
            "AIchatREVIT could not create a new export folder: " + reason + " Nothing was exported. Try again in a moment.";

        private static string Kb(long bytes) => ((bytes + 1023) / 1024).ToString(CultureInfo.InvariantCulture);
    }
}
