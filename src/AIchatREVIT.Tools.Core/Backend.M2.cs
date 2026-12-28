using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Đợt nâng cấp 2, bước M2 (xuất PDF, DWG, IFC, Excel): phần đọc Revit mới.</summary>
    public partial interface IRevitBackend
    {
        /// <summary>
        /// Trong <paramref name="viewIds"/>, các view (kể cả sheet) Revit không in / xuất được (<c>View.CanBePrinted</c> false), hoặc
        /// không còn là view. Lệnh xuất bỏ các view này và liệt kê cho Claude.
        /// </summary>
        IReadOnlyList<long> GetM2UnprintableViews(IReadOnlyList<long> viewIds);

        /// <summary>Tên các thiết lập xuất DWG đã lưu trong dự án (<c>ExportDWGSettings.ListNames</c>).</summary>
        IReadOnlyList<string> GetM2DwgSetupNames();
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M2: thao tác xuất (chạy bên trong <see cref="IRevitBackend.RunWrite{T}"/> với cách mở
    /// <see cref="WriteScope.Export"/>, riêng IFC là <see cref="WriteScope.ExportTemporaryTransaction"/>). Không thao tác nào đổi mô
    /// hình. Thư mục <c>folder</c> do add-in dựng (đã có trên đĩa); tên file do add-in đặt (đã làm sạch), không có đuôi: Revit tự
    /// thêm. Lớp lệnh kiểm lại file thật có trên đĩa sau mỗi lần gọi.
    /// </summary>
    public partial interface IRevitWriter
    {
        /// <summary>
        /// In các view / sheet <paramref name="viewIds"/> (đúng thứ tự) ra MỘT file PDF <c>&lt;folder&gt;\&lt;fileName&gt;.pdf</c>
        /// (<c>PDFExportOptions.Combine = true</c>, khổ giấy theo sheet). Trả giá trị Revit trả về (false: có view xuất lỗi).
        /// </summary>
        bool ExportM2Pdf(IReadOnlyList<long> viewIds, string folder, string fileName);

        /// <summary>
        /// Xuất MỘT view / sheet ra DWG vào <paramref name="folder"/>, tên <paramref name="name"/> (Revit thêm <c>.dwg</c>), theo thiết
        /// lập đã lưu <paramref name="setup"/> (null: thiết lập mặc định), gộp view trên sheet vào một file (không file xref rời).
        /// </summary>
        bool ExportM2Dwg(long viewId, string folder, string name, string? setup);

        /// <summary>
        /// Xuất IFC <c>&lt;folder&gt;\&lt;name&gt;.ifc</c>, phiên bản <paramref name="version"/>; <paramref name="viewId"/> (view 3D): chỉ
        /// phần tử thấy trong view, null: cả mô hình. Chạy trong Transaction tạm (luôn huỷ).
        /// </summary>
        bool ExportM2Ifc(string folder, string name, M2IfcVersion version, long? viewId);

        /// <summary>
        /// Đọc chữ trong các ô của bảng thống kê <paramref name="scheduleId"/> (phần tiêu đề rồi phần thân), tối đa
        /// <paramref name="maxRows"/> dòng thân. Chỉ đọc; gọi trong lệnh xuất để đọc sau khi cổng an toàn đã cho phép.
        /// </summary>
        M2ScheduleTable ReadM2Schedule(long scheduleId, int maxRows);

        /// <summary>Ghi file Excel <paramref name="path"/> (chưa có) bằng <see cref="XlsxWriter"/>.</summary>
        void WriteM2Workbook(string path, IReadOnlyList<XlsxSheet> sheets);
    }

    /// <summary>Phiên bản IFC của <c>export_ifc</c> (có ở cả bốn đời Revit 2024–2027).</summary>
    public enum M2IfcVersion
    {
        /// <summary>IFC2x3 Coordination View 2.0 (<c>IFCVersion.IFC2x3CV2</c>).</summary>
        Ifc2x3Cv2,

        /// <summary>IFC4 Reference View (<c>IFCVersion.IFC4RV</c>).</summary>
        Ifc4Rv,

        /// <summary>IFC4 Design Transfer View (<c>IFCVersion.IFC4DTV</c>).</summary>
        Ifc4Dtv,
    }

    /// <summary>Chữ của một bảng thống kê đã đọc.</summary>
    public sealed class M2ScheduleTable
    {
        public M2ScheduleTable(string name, IReadOnlyList<IReadOnlyList<string>> rows, int headerRows, int bodyRows, bool truncated)
        {
            Name = name ?? string.Empty;
            Rows = rows ?? throw new ArgumentNullException(nameof(rows));
            HeaderRows = headerRows;
            BodyRows = bodyRows;
            Truncated = truncated;
        }

        /// <summary>Bảng không đọc được thành ô chữ (vd bảng tủ điện, bảng cột đồ hoạ): lý do (tiếng Anh) cho Claude.</summary>
        public static M2ScheduleTable Unsupported(string name, string reason) =>
            new M2ScheduleTable(name, new IReadOnlyList<string>[0], 0, 0, false) { Problem = reason };

        public string Name { get; }

        /// <summary>Các dòng: tiêu đề bảng và tên cột (<see cref="HeaderRows"/> dòng đầu) rồi dữ liệu.</summary>
        public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

        /// <summary>Số dòng đầu là tiêu đề / tên cột (in đậm).</summary>
        public int HeaderRows { get; }

        /// <summary>Số dòng dữ liệu bảng có trong Revit (kể cả phần bị cắt).</summary>
        public int BodyRows { get; }

        /// <summary>Bảng dài quá giới hạn, chỉ ghi phần đầu.</summary>
        public bool Truncated { get; }

        public string? Problem { get; private set; }
    }

    /// <summary>Câu lỗi của bước M2 (gửi Claude, tiếng Anh, có gợi ý sửa) mà lớp Revit thật, Revit giả và lớp lệnh cùng dùng.</summary>
    public static class M2Errors
    {
        /// <summary>Revit không có mô-đun xuất định dạng này (<c>OptionalFunctionalityNotAvailableException</c>).</summary>
        public static string ModuleMissing(string format) =>
            "This Revit installation has no " + format + " export module, so AIchatREVIT cannot export " + format + ". Ask the user to install or "
            + "repair it (Revit installer) or export by hand. Nothing else was exported in this step.";

        /// <summary>Revit tạm tắt xuất, hoặc đang ở chế độ không cho xuất (<c>InvalidOperationException</c>).</summary>
        public static string ExportDisabled(string format, string revitMessage) =>
            "Revit refused to export " + format + " right now (" + revitMessage + "). Revit may be busy, in an edit mode, or background export may be "
            + "turned off; ask the user to finish what they are doing in Revit (or check Revit.ini export settings for PDF), then try again.";

        /// <summary>File đích đang bị chương trình khác mở / khoá.</summary>
        public static string FileLocked(string format, string revitMessage) =>
            "Revit could not write the " + format + " file (" + revitMessage + "). It may be open in another program. Try again; each export uses a "
            + "new folder.";

        /// <summary>Revit báo lỗi khác khi xuất.</summary>
        public static string Failed(string format, string revitMessage) =>
            "Revit reported an error while exporting " + format + ": " + revitMessage + ". Files already written stay in the export folder.";

        /// <summary>Thiết lập DWG không có trong dự án: liệt kê tên có thật.</summary>
        public static string DwgSetupNotFound(string setup, IReadOnlyList<string> names) =>
            "dwg_setup: the project has no DWG export setup named \"" + setup + "\". "
            + (names.Count == 0 ? "It has no saved DWG export setups; omit dwg_setup to use the default." : "Saved setups: " + ToolErrors.ListNames(names) + ".")
            + " Nothing was exported.";

        /// <summary>Đường dẫn thư mục xuất quá dài để còn chỗ cho tên file (Windows hay lỗi khi quá 260 ký tự).</summary>
        public static string PathTooLong(int length) =>
            "The export folder path is too long (" + length.ToString(CultureInfo.InvariantCulture) + " characters) to add file names under the "
            + "Windows 260-character limit. Nothing was exported. Ask the user to rename the Revit project file to a shorter name, or to use a "
            + "Documents folder with a shorter path.";

        /// <summary>File đã ghi nằm ngoài thư mục xuất của lần này (không được xảy ra).</summary>
        public static string OutsideFolder(string file) =>
            "Revit wrote \"" + file + "\" outside the export folder. The export was stopped; tell the user to check that file.";
    }

    /// <summary>
    /// Đợt nâng cấp 2, bước M2: phần dùng chung của ba lệnh xuất (tên file vừa đường dẫn, file mới trên đĩa, kết quả JSON). Không mở
    /// Transaction, không dựng ý định xuất: phần đó nằm trong file nhóm lệnh (<c>Groups/Export*.cs</c>).
    /// </summary>
    public static class M2Files
    {
        /// <summary>
        /// Độ dài tối đa của đường dẫn đầy đủ một file xuất (giới hạn MAX_PATH của Windows trừ ký tự kết thúc; số kỹ thuật): Revit 2024
        /// (.NET Framework 4.8) và các trình xuất DWG / IFC cũ hay lỗi khi vượt.
        /// </summary>
        public const int MaxPathChars = 259;

        /// <summary>Chỗ để dành cho hậu tố trùng tên (<c>_2</c>…<c>_99</c>) và dấu <c>_</c> trước tên thiết bị (số kỹ thuật).</summary>
        private const int SuffixReserve = 4;

        /// <summary>Tên file tối thiểu phải còn chỗ trong thư mục xuất (số kỹ thuật).</summary>
        private const int MinStemChars = 8;

        /// <summary>
        /// Kiểm thư mục của lần xuất (đã chọn, chưa tạo) còn chỗ cho tên file dưới <see cref="MaxPathChars"/>; không thì
        /// <see cref="ToolException"/> (trước khi hỏi, trước khi tạo gì).
        /// </summary>
        public static void CheckFolderLength(ExportFolder folder, string extension)
        {
            int needed = folder.FullPath.Length + 1 + MinStemChars + SuffixReserve + extension.Length;
            if (needed > MaxPathChars)
            {
                throw new ToolException(M2Errors.PathTooLong(folder.FullPath.Length));
            }
        }

        /// <summary>Số ký tự còn cho tên gốc một file trong <paramref name="folder"/> mà đường dẫn đầy đủ không quá <see cref="MaxPathChars"/>.</summary>
        public static int StemRoom(ExportFolder folder, string extension) => MaxPathChars - folder.FullPath.Length - 1 - extension.Length - SuffixReserve;

        /// <summary>
        /// Tên gốc (chưa đuôi) cho một file trong <paramref name="folder"/>: làm sạch như <see cref="ExportLocations.CleanName"/>, dấu chấm
        /// thành <c>_</c> (Revit tự thêm đuôi: tên có dấu chấm thì đoán trước được tên file thật), cắt cho đường dẫn đầy đủ (kể cả hậu tố
        /// trùng tên) không quá <see cref="MaxPathChars"/>.
        /// </summary>
        public static string Stem(ExportFolder folder, string? name, string extension)
        {
            string stem = ExportLocations.CleanName(name).Replace('.', '_');
            int room = StemRoom(folder, extension);
            if (room < MinStemChars)
            {
                throw new ToolException(M2Errors.PathTooLong(folder.FullPath.Length));
            }

            if (stem.Length > room)
            {
                stem = stem.Substring(0, room).TrimEnd(' ', '_', '-');
            }

            return stem.Length == 0 ? ExportLocations.FallbackName : stem;
        }

        /// <summary>Mọi file đang có trong thư mục xuất (cả thư mục con), đường dẫn đầy đủ.</summary>
        public static HashSet<string> Snapshot(ExportFolder folder) =>
            new HashSet<string>(
                System.IO.Directory.EnumerateFiles(folder.FullPath, "*", System.IO.SearchOption.AllDirectories)
                    .Where(f => !PathPin.IsKeeperName(System.IO.Path.GetFileName(f))), // file giữ chỗ của phiên Revit nào cũng không phải file xuất
                StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// File mới xuất hiện trong thư mục xuất sau một lần Revit ghi (so với <paramref name="before"/>), sắp theo tên. Kiểm mọi file
        /// nằm trong thư mục của lần này (lối tắt chen vào thì dừng).
        /// </summary>
        public static List<string> NewFiles(ExportFolder folder, HashSet<string> before)
        {
            List<string> added = Snapshot(folder).Where(f => !before.Contains(f)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (string file in added)
            {
                if (!SafePaths.IsInside(folder.FullPath, file) || SafePaths.PassesThroughLink(folder.FullPath, file))
                {
                    throw new ToolException(M2Errors.OutsideFolder(System.IO.Path.GetFileName(file)));
                }
            }

            return added;
        }

        /// <summary>Một file trong kết quả trả Claude: tên (tương đối với thư mục xuất), dung lượng KB.</summary>
        public static JsonValue FileJson(ExportFolder folder, string file)
        {
            string relative = file.Length > folder.FullPath.Length ? file.Substring(folder.FullPath.Length).TrimStart('\\', '/') : System.IO.Path.GetFileName(file);
            long bytes = new System.IO.FileInfo(file).Length;
            return JsonValue.NewObject()
                .Add("name", relative.Replace('/', '\\'))
                .Add("kb", JsonValue.From(Math.Round(bytes / 1024.0, 1)));
        }

        /// <summary>Thời gian chạy (giây, một chữ số lẻ) cho kết quả.</summary>
        public static double Seconds(TimeSpan elapsed) => Math.Round(elapsed.TotalSeconds, 1);
    }
}
