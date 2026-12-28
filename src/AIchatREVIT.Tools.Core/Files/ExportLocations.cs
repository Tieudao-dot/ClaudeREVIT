using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0, Đ2): nơi lệnh xuất ghi file. Mọi file xuất nằm trong
    /// <c>&lt;Documents&gt;\AIchatREVIT\Xuat\&lt;tên dự án làm sạch&gt;\&lt;yyyy-MM-dd_HHmmss&gt;\</c>, mỗi lệnh xuất một thư mục MỚI
    /// (trùng giây thì thêm <c>_2</c>, <c>_3</c>…), không bao giờ ghi vào thư mục đã có file, không ghi đè file nào. Lệnh xuất
    /// không bao giờ nhận đường dẫn từ Claude: tên thư mục, tên file do add-in ghép từ tên dự án / tên sheet đã làm sạch
    /// (<see cref="CleanName"/>), rồi kiểm bằng <see cref="SafePaths"/>.
    /// <para>
    /// Cách dùng trong một lệnh xuất (M2): <c>ExportFolder folder = context.Exports.Plan(projectTitle);</c> (kiểm dung lượng, chưa
    /// tạo gì) → <c>WriteIntent.ForExport(…, folder.DisplayPath, …)</c> → trong <c>context.Write</c>: <c>folder.Create();</c> rồi
    /// <c>folder.FilePath(sheetName, ".pdf")</c>. Khách bấm Không thì không có thư mục, không có file.
    /// </para>
    /// <para>
    /// Gốc (<see cref="BaseFolder"/>) lấy từ <see cref="IRevitBackend.ExportBaseFolder"/>: Documents thật trong add-in, thư mục tạm
    /// trong test. Đồng hồ và cách đọc dung lượng ổ thay được bằng hàm dựng <c>internal</c> cho test.
    /// </para>
    /// </summary>
    public sealed class ExportLocations
    {
        /// <summary>Thư mục của add-in trong Documents.</summary>
        public const string AppFolderName = "AIchatREVIT";

        /// <summary>Thư mục chứa mọi lần xuất (không dấu: trình xuất DWG / IFC cũ hay lỗi với đường dẫn có dấu).</summary>
        public const string ExportFolderName = "Xuat";

        /// <summary>Tên dùng khi tên dự án / tên file làm sạch xong thành rỗng.</summary>
        public const string FallbackName = "AIchatREVIT";

        /// <summary>Định dạng tên thư mục con của một lần xuất (số kỹ thuật).</summary>
        public const string StampFormat = "yyyy-MM-dd_HHmmss";

        /// <summary>Chữ đứng đầu đường dẫn rút gọn khách thấy (thay cho đường dẫn đầy đủ tới Documents).</summary>
        public const string DisplayBase = "Documents";

        /// <summary>Số lần thử thêm hậu tố <c>_2</c>, <c>_3</c>… khi trùng tên (số kỹ thuật, khách không gặp).</summary>
        private const int MaxNameAttempts = 99;

        private static readonly Regex ExtensionPattern = new Regex(@"^\.[A-Za-z0-9]{1,8}$");

        // Bước khép lượt A: tên thư mục đã chọn cho hộp hỏi nhưng chưa tạo, giữ chung cho mọi lần xuất trong Revit này (mỗi lệnh có
        // ToolContext, ExportLocations riêng). Khoá: thư mục dự án; chỉ giữ tên của đúng một dấu ngày giờ (dấu mới thì bỏ dấu cũ: lần
        // chọn sau không bao giờ ra tên của giây cũ), nên không phình ra. Xem ExportFolder.PickFreeName.
        private static readonly object ReservationLock = new object();
        private static readonly Dictionary<string, Reservation> Reservations = new Dictionary<string, Reservation>(StringComparer.OrdinalIgnoreCase);

        private readonly Func<DateTime> _now;
        private readonly Func<string, long?> _freeBytes;

        /// <param name="baseFolder">Thư mục Documents (<see cref="IRevitBackend.ExportBaseFolder"/>).</param>
        public ExportLocations(string baseFolder)
            : this(baseFolder, () => DateTime.Now, FreeBytesOf)
        {
        }

        /// <summary>Cho test: đồng hồ giả (hai lần xuất cùng giây), dung lượng ổ giả (thiếu chỗ). null = không đọc được.</summary>
        internal ExportLocations(string baseFolder, Func<DateTime> now, Func<string, long?> freeBytes)
        {
            BaseFolder = baseFolder ?? string.Empty;
            _now = now ?? throw new ArgumentNullException(nameof(now));
            _freeBytes = freeBytes ?? throw new ArgumentNullException(nameof(freeBytes));
        }

        /// <summary>Thư mục Documents (gốc); chính nó không bị kiểm lối tắt, các thư mục con của add-in thì có.</summary>
        public string BaseFolder { get; }

        /// <summary>Thư mục chứa mọi lần xuất: <c>&lt;Documents&gt;\AIchatREVIT\Xuat</c> (nút "Thư mục xuất" của M2 mở thư mục này).</summary>
        public string Root => Path.Combine(BaseFolder, AppFolderName, ExportFolderName);

        /// <summary>
        /// Vẽ shop B1: có file tên <paramref name="fileName"/> (chỉ tên, không đường dẫn) trong một lần xuất nào của dự án
        /// <paramref name="projectTitle"/> không. Chỉ nhìn, không mở file; không đi qua lối tắt; không đọc được thì coi là không thấy.
        /// </summary>
        public bool HasExportedFile(string? projectTitle, string fileName)
        {
            if (string.IsNullOrWhiteSpace(BaseFolder) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.IndexOfAny(new[] { '\\', '/', ':' }) >= 0)
            {
                return false;
            }

            try
            {
                string project = Path.Combine(Root, CleanName(WithoutRevitExtension(projectTitle)));
                return Directory.Exists(project) && Directory.EnumerateDirectories(project)
                    .Any(run => !SafePaths.PassesThroughLink(BaseFolder, Path.Combine(run, fileName)) && File.Exists(Path.Combine(run, fileName)));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>
        /// Cho nút "Thư mục xuất": giữ <see cref="Root"/> (đã tạo) và các thư mục cha trong lúc gọi Explorer. Null nếu không giữ được
        /// (có lối tắt, tráo, đang bị chương trình khác đổi). Explorer đọc thư mục sau khi đã nhả: việc giữ không che được phần đó.
        /// </summary>
        public IDisposable? HoldRoot()
        {
            try
            {
                return PinChain.Acquire(BaseFolder, Root, targetIsFile: false, checkRootLink: false);
            }
            catch (PinException)
            {
                return null;
            }
        }

        /// <summary>
        /// Chọn (CHƯA tạo) thư mục mới cho một lần xuất của dự án <paramref name="projectTitle"/>. Kiểm: Documents có thật, không
        /// phải đường mạng, đường dẫn an toàn, ổ còn đủ <see cref="ToolLimits.ExportMinFreeDiskMb"/> MB. Lỗi thì
        /// <see cref="ToolException"/> có lời cho Claude; không có gì được tạo.
        /// </summary>
        public ExportFolder Plan(string? projectTitle)
        {
            if (string.IsNullOrWhiteSpace(BaseFolder))
            {
                throw new ToolException(ExportErrors.UnsafeExportPath("the Documents folder of this Windows user was not found."));
            }

            string project = CleanName(WithoutRevitExtension(projectTitle));
            string stamp = _now().ToString(StampFormat, CultureInfo.InvariantCulture);
            ExportFolder folder = new ExportFolder(this, project, stamp);
            folder.PickFreeName(planning: true);

            long? free = _freeBytes(BaseFolder);
            if (free.HasValue && free.Value < ToolLimits.ExportMinFreeDiskMb * 1024 * 1024)
            {
                throw new ToolException(ExportErrors.NotEnoughDiskSpace(free.Value / (1024 * 1024)));
            }

            return folder;
        }

        /// <summary>
        /// Làm sạch một tên (dự án, sheet, bảng) thành tên thư mục / file an toàn: bỏ dấu tiếng Việt (đ → d), bỏ ký tự
        /// <c>\ / : * ? " &lt; &gt; |</c> và ký tự điều khiển, ký tự ngoài ASCII khác thành <c>_</c>, bỏ khoảng trắng đầu / cuối và
        /// dấu chấm cuối, cắt còn <see cref="ToolLimits.MaxExportFileNameChars"/> ký tự, tên thiết bị Windows (<c>CON</c>,
        /// <c>NUL</c>, <c>COM1</c>…) thêm <c>_</c> phía trước; rỗng thì <see cref="FallbackName"/>.
        /// </summary>
        public static string CleanName(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return FallbackName;
            }

            var builder = new StringBuilder();
            foreach (char c in WithoutDiacritics(name!))
            {
                if (char.IsControl(c) || "\\/:*?\"<>|".IndexOf(c) >= 0)
                {
                    continue;
                }

                builder.Append(c >= ' ' && c <= '~' ? c : '_');
            }

            string cleaned = TrimName(builder.ToString());
            if (cleaned.Length > ToolLimits.MaxExportFileNameChars)
            {
                cleaned = TrimName(cleaned.Substring(0, ToolLimits.MaxExportFileNameChars));
            }

            if (cleaned.Length == 0)
            {
                return FallbackName;
            }

            if (SafePaths.IsReservedDeviceName(cleaned))
            {
                cleaned = TrimName(("_" + cleaned).Substring(0, Math.Min(cleaned.Length + 1, ToolLimits.MaxExportFileNameChars)));
            }

            return cleaned;
        }

        /// <summary>Đường dẫn rút gọn khách thấy: <c>Documents\AIchatREVIT\Xuat\…</c> (dấu <c>\</c> như Windows).</summary>
        internal string Display(string fullPath)
        {
            string fullBase = Path.GetFullPath(BaseFolder).TrimEnd('\\', '/');
            string rest = fullPath.Length > fullBase.Length ? fullPath.Substring(fullBase.Length) : string.Empty;
            return DisplayBase + rest.Replace('/', '\\');
        }

        /// <summary>Đuôi file do mã add-in truyền (vd ".pdf"); sai dạng là lỗi lập trình.</summary>
        internal static void CheckExtension(string extension)
        {
            if (extension == null || !ExtensionPattern.IsMatch(extension))
            {
                throw new ArgumentException("Bad export file extension.", nameof(extension));
            }
        }

        internal static int NameAttempts => MaxNameAttempts;

        internal static object ReservationGate => ReservationLock;

        /// <summary>
        /// Giữ tên <paramref name="fullPath"/> cho <paramref name="folder"/> (gọi trong <see cref="ReservationGate"/>). false = tên đang do
        /// một lần xuất khác giữ (đã chọn cho hộp hỏi của nó, chưa tạo). <paramref name="planning"/>: lần chọn cho hộp hỏi (dấu ngày giờ
        /// mới nhất của thư mục dự án); lúc tạo của một dấu cũ hơn thì chỉ tránh tên đang giữ của đúng dấu đó, không xoá chỗ giữ mới.
        /// </summary>
        internal static bool TryReserve(ExportFolder folder, string fullPath, bool planning)
        {
            string key = Path.GetDirectoryName(fullPath) ?? fullPath;
            if (!Reservations.TryGetValue(key, out Reservation? reservation) || (planning && reservation.Stamp != folder.Stamp))
            {
                if (!planning)
                {
                    return true;
                }

                reservation = new Reservation(folder.Stamp);
                Reservations[key] = reservation;
            }

            if (reservation.Stamp != folder.Stamp)
            {
                return true;
            }

            if (reservation.Owners.TryGetValue(fullPath, out ExportFolder? owner) && !ReferenceEquals(owner, folder))
            {
                return false;
            }

            reservation.Owners[fullPath] = folder;
            return true;
        }

        private static string TrimName(string name) => name.Trim().TrimEnd('.', ' ');

        private sealed class Reservation
        {
            public Reservation(string stamp)
            {
                Stamp = stamp;
            }

            public string Stamp { get; }

            public Dictionary<string, ExportFolder> Owners { get; } = new Dictionary<string, ExportFolder>(StringComparer.OrdinalIgnoreCase);
        }

        private static string? WithoutRevitExtension(string? title)
        {
            string? t = title?.Trim();
            return t != null && t.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase) ? t.Substring(0, t.Length - 4) : t;
        }

        private static string WithoutDiacritics(string text)
        {
            var builder = new StringBuilder();
            foreach (char c in text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Dung lượng trống của ổ chứa <paramref name="path"/> (byte); null = không đọc được.</summary>
        internal static long? FreeBytesOf(string path)
        {
            try
            {
                string? root = Path.GetPathRoot(Path.GetFullPath(path));
                return string.IsNullOrEmpty(root) ? (long?)null : new DriveInfo(root).AvailableFreeSpace;
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                // Không đọc được dung lượng (ổ lạ): không chặn; ghi file thiếu chỗ thì lệnh báo lỗi như mọi lỗi đĩa.
                return null;
            }
        }
    }

    /// <summary>
    /// Đợt nâng cấp 2 (M0): thư mục của MỘT lần xuất, do <see cref="ExportLocations.Plan"/> chọn. Chỉ tạo trên đĩa khi lệnh đã qua
    /// cổng an toàn (<see cref="Create"/> gọi trong <c>context.Write</c>).
    /// </summary>
    public sealed class ExportFolder
    {
        private readonly ExportLocations _locations;
        private int _attempt = 1;

        internal ExportFolder(ExportLocations locations, string projectName, string stamp)
        {
            _locations = locations;
            ProjectName = projectName;
            Stamp = stamp;
        }

        /// <summary>Tên dự án đã làm sạch (thư mục cấp trên).</summary>
        public string ProjectName { get; }

        /// <summary>Ngày giờ lúc chọn (<see cref="ExportLocations.StampFormat"/>).</summary>
        public string Stamp { get; }

        /// <summary>Tên thư mục của lần xuất này: <see cref="Stamp"/>, hoặc <c>Stamp_2</c>, <c>Stamp_3</c>… khi trùng.</summary>
        public string Name => _attempt == 1 ? Stamp : Stamp + "_" + _attempt.ToString(CultureInfo.InvariantCulture);

        /// <summary>Đường dẫn đầy đủ (đã kiểm an toàn).</summary>
        public string FullPath { get; private set; } = string.Empty;

        /// <summary>Đường dẫn rút gọn khách thấy (hộp hỏi, kết quả trả Claude): <c>Documents\AIchatREVIT\Xuat\&lt;dự án&gt;\&lt;ngày_giờ&gt;</c>.</summary>
        public string DisplayPath => _locations.Display(FullPath);

        /// <summary>Đã tạo trên đĩa chưa.</summary>
        public bool Created { get; private set; }

        /// <summary>
        /// Tạo thư mục (chỉ gọi bên trong <c>context.Write</c>, sau cổng an toàn). Thư mục vừa bị ai tạo trước (trùng giây) thì chọn
        /// tên kế tiếp; không bao giờ dùng thư mục đã có file. Gọi lại khi đã tạo thì không làm gì.
        /// </summary>
        public void Create()
        {
            if (Created)
            {
                return;
            }

            try
            {
                for (int i = 0; i < ExportLocations.NameAttempts; i++)
                {
                    PickFreeName(planning: false);
                    PinChain.CreateFolders(_locations.BaseFolder, FullPath);

                    // Kiểm lại sau khi tạo: giữa lúc kiểm và lúc tạo có thể có lối tắt chen vào, hay một lần xuất khác đã ghi vào.
                    string? problem = SafePaths.Problem(_locations.BaseFolder, Relative(), out string full, checkRootForLink: false);
                    if (problem != null)
                    {
                        throw new ToolException(ExportErrors.UnsafeExportPath(problem));
                    }

                    if (!Directory.EnumerateFileSystemEntries(full).Any())
                    {
                        Created = true;
                        return;
                    }

                    _attempt++;
                }
            }
            catch (PinException ex)
            {
                throw new ToolException(ExportErrors.UnsafeExportPath(ex.Message), ex);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new ToolException(ExportErrors.CannotCreateFolder(ex.Message), ex);
            }

            throw new ToolException(ExportErrors.CannotCreateFolder("too many export folders with the same time stamp."));
        }

        /// <summary>Giữ thư mục này (đã tạo) trong lúc ghi file vào đó; bỏ (<c>Dispose</c>) ngay khi ghi xong.</summary>
        internal ExportHold Hold()
        {
            try
            {
                return ExportHold.Acquire(_locations.BaseFolder, FullPath);
            }
            catch (PinException ex)
            {
                throw new ToolException(ExportErrors.CannotHold(ex.Message), ex);
            }
        }

        /// <summary>
        /// Đường dẫn đầy đủ cho một file mới trong thư mục này (thư mục phải đã tạo): tên làm sạch bằng
        /// <see cref="ExportLocations.CleanName"/>, đuôi do mã truyền (vd ".pdf"); trùng file đã có thì thêm <c>_2</c>, <c>_3</c>…
        /// Không tạo file. Kiểm lối tắt trên MỌI chặng từ thư mục con của Documents tới file, nên gọi ngay trước mỗi lần ghi file.
        /// </summary>
        public string FilePath(string? name, string extension)
        {
            ExportLocations.CheckExtension(extension);
            if (!Created)
            {
                throw new InvalidOperationException("Create the export folder (inside context.Write) before naming files in it.");
            }

            string stem = ExportLocations.CleanName(name);
            for (int i = 1; i <= ExportLocations.NameAttempts; i++)
            {
                string file = (i == 1 ? stem : stem + "_" + i.ToString(CultureInfo.InvariantCulture)) + extension;

                // Kiểm lại từ gốc Documents, không chỉ từ thư mục của lần xuất (bước test M0): giữa Create() và lúc đặt tên file
                // (Revit đang ghi file trước), một chặng phía trên (AIchatREVIT, Xuat, thư mục dự án) có thể bị đổi thành lối tắt.
                string? problem = SafePaths.Problem(_locations.BaseFolder, Path.Combine(Relative(), file), out string full, checkRootForLink: false);
                if (problem != null)
                {
                    throw new ToolException(ExportErrors.UnsafeExportPath(problem));
                }

                if (!File.Exists(full) && !Directory.Exists(full))
                {
                    return full;
                }
            }

            throw new ToolException(ExportErrors.CannotCreateFolder("too many files with the same name."));
        }

        /// <summary>
        /// Chọn tên chưa có trên đĩa và chưa do lần xuất khác giữ, bắt đầu từ lần thử hiện tại; kiểm đường dẫn an toàn. Bước khép lượt A:
        /// tên chọn lúc <see cref="ExportLocations.Plan"/> (hiện trong hộp hỏi) được giữ tới lúc <see cref="Create"/>, nên hai lần xuất
        /// trong cùng giây không còn lấy cùng một tên rồi một bên phải sang <c>_2</c> khác chữ trong hộp hỏi. Chỉ khi một chương trình
        /// khác tạo đúng thư mục đó trên đĩa thì <see cref="Create"/> mới phải chọn tên sau (kết quả gửi Claude vẫn ghi thư mục thật).
        /// </summary>
        internal void PickFreeName(bool planning)
        {
            lock (ExportLocations.ReservationGate)
            {
                for (int i = 0; i < ExportLocations.NameAttempts; i++)
                {
                    string? problem = SafePaths.Problem(_locations.BaseFolder, Relative(), out string full, checkRootForLink: false);
                    if (problem != null)
                    {
                        throw new ToolException(ExportErrors.UnsafeExportPath(problem));
                    }

                    FullPath = full;
                    if (!Directory.Exists(full) && !File.Exists(full) && ExportLocations.TryReserve(this, full, planning))
                    {
                        return;
                    }

                    _attempt++;
                }
            }

            throw new ToolException(ExportErrors.CannotCreateFolder("too many export folders with the same time stamp."));
        }

        private string Relative() => Path.Combine(ExportLocations.AppFolderName, ExportLocations.ExportFolderName, ProjectName, Name);
    }
}
