using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.History
{
    /// <summary>Kết quả đọc lịch sử của một file dự án.</summary>
    public enum HistoryLoadStatus
    {
        /// <summary>Chưa có lịch sử.</summary>
        NotFound,

        /// <summary>Đọc được.</summary>
        Loaded,

        /// <summary>
        /// File hỏng thật (đọc trọn được nhưng sai JSON / định dạng, rỗng, quá lớn): đã đổi tên giữ lại thành
        /// <c>&lt;mã&gt;.json.hong</c>, nên lần lưu sau không đè lên nó. Đang có bản giữ còn đọc được thì không giữ file hỏng
        /// (<see cref="HistoryLoadResult.OlderCopyKept"/>): nó nằm nguyên chỗ tới lần lưu sau ghi đè.
        /// </summary>
        Unreadable,

        /// <summary>Không mở quá <see cref="HistoryLimits.HistoryKeepDays"/> ngày: đã xoá.</summary>
        Expired,

        /// <summary>Cùng đường dẫn nhưng mã tạo file khác (file khác chép đè lên chỗ cũ): bắt đầu lịch sử mới.</summary>
        OtherFile,

        /// <summary>
        /// Chưa đọc được (file đang bị chương trình khác giữ, bị từ chối tạm thời, hoặc file hỏng mà chưa đổi tên được). Phiên này
        /// không được ghi hay xoá file đó cho tới khi đọc được.
        /// </summary>
        Busy,

        /// <summary>Thư mục hay file lịch sử là lối tắt (symlink, junction): không đọc, không ghi, không xoá.</summary>
        Linked,

        /// <summary>File do bản add-in mới hơn ghi (định dạng cao hơn): không ghi, không xoá, không đổi tên.</summary>
        Newer,
    }

    /// <summary>Kết quả <see cref="ChatHistoryStore.Load"/>.</summary>
    public sealed class HistoryLoadResult
    {
        public HistoryLoadResult(HistoryLoadStatus status, ChatHistoryRecord? record = null, string? stamp = null, bool partlyDamaged = false)
        {
            Status = status;
            Record = record;
            Stamp = stamp ?? ChatHistoryStore.NoFile;
            PartlyDamaged = partlyDamaged;
        }

        /// <summary>Dấu vân tay nội dung file đã đọc (<see cref="ChatHistoryStore.NoFile"/>: không có file).</summary>
        internal string Stamp { get; }

        /// <summary>Đọc được nhưng có cuộc hỏng bị bỏ; bản nguyên vẹn đã chép giữ sang <c>.hong</c>.</summary>
        internal bool PartlyDamaged { get; }

        /// <summary>File hỏng (cả hay một phần) không được cất vì bản giữ cũ hơn được giữ nguyên.</summary>
        internal bool OlderCopyKept { get; set; }

        public HistoryLoadStatus Status { get; }

        public ChatHistoryRecord? Record { get; }

        /// <summary>Mã tạo file ghi trong file trên đĩa (cho nhật ký chẩn đoán; có cả khi là <see cref="HistoryLoadStatus.OtherFile"/>).</summary>
        internal string? CreationGuid { get; set; }
    }

    /// <summary>
    /// Thư mục lịch sử trò chuyện <c>%LocalAppData%\AIchatREVIT\history\</c>: mỗi file dự án một file <c>&lt;mã&gt;.json</c>
    /// (<see cref="ProjectIdentity.HistoryCode"/>). Nằm trong hồ sơ Windows của người dùng, không gửi đi đâu, không mã hoá (điểm Đ1).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Ghi ra file tạm cạnh file đích rồi đổi tên: không để lại file dở; hai cửa sổ Revit cùng một file thì bên ghi sau đọc lại,
    /// gộp rồi mới ghi.</item>
    /// <item>Không đọc, ghi hay xoá qua lối tắt (symlink, junction): thư mục <c>history\</c> hay file trong đó là lối tắt thì bỏ qua
    /// (cùng cách <c>SkillFileStore.PassesThroughLink</c> của Skill vẽ).</item>
    /// <item>Giữ tối đa <see cref="HistoryLimits.HistoryMaxMessages"/> tin, file tối đa <see cref="HistoryLimits.HistoryMaxFileBytes"/>
    /// byte (bỏ tin cũ nhất), tối đa <see cref="HistoryLimits.HistoryMaxProjects"/> file (bỏ file lâu không mở nhất), xoá file
    /// không mở quá <see cref="HistoryLimits.HistoryKeepDays"/> ngày.</item>
    /// </list>
    /// Khung chat ghi qua đúng một hàm, <see cref="Commit"/>: đọc lại file ngay trước khi ghi, khác bản đã đọc thì không ghi. Mọi lần
    /// đọc, ghi, đổi tên giữ một khoá đặt tên theo file (hai cửa sổ Revit không chen nhau). Mọi chỗ ghi / xoá / đổi tên nằm trong file
    /// này và được liệt kê ở bảng của <c>docs/ban-giao/ux3.md</c>.
    /// Mọi hàm ném <see cref="IOException"/> / <see cref="UnauthorizedAccessException"/> khi ổ đĩa lỗi; nơi gọi bắt và báo.
    /// </remarks>
    public sealed class ChatHistoryStore
    {
        public const string FolderName = "history";
        public const string FileExtension = ".json";

        /// <summary>Đuôi thêm sau <c>&lt;mã&gt;.json</c> của bản giữ lại (file hỏng, hoặc lịch sử bị mã tạo file khác thay).</summary>
        public const string DamagedExtension = ".hong";

        /// <summary>
        /// File trong thư mục <c>settings\</c> nhớ file hỏng nào đã báo cho khách: <c>{"&lt;mã lịch sử&gt;":"&lt;dấu vân tay&gt;"}</c>, không tên
        /// file, đường dẫn hay chữ trò chuyện. Tách khỏi file công tắc "Lưu lịch sử" để ghi mục nhớ không bao giờ đè lựa chọn đó.
        /// </summary>
        public const string NoticeFileName = "chat-history-notices.json";

        private const string NoticeLock = "notices";

        /// <summary>Dấu vân tay của "không có file".</summary>
        internal const string NoFile = "-";

        private const string TruncatedMark = "\n\n[…]";

        private readonly Func<DateTimeOffset> _clock;

        /// <summary>Các mã mà lần đọc gần nhất không được (bận, lối tắt): <see cref="Prune"/> không bỏ vì quá số lượng.</summary>
        private readonly HashSet<string> _unread = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Nghỉ giữa hai lần thử đọc (test thay để nhả file đúng lúc, không phải đo giờ).</summary>
        internal Action<TimeSpan> Pause { get; set; } = Thread.Sleep;

        /// <summary>Thay file đích bằng file tạm (test thay để giả hụt giữa chừng).</summary>
        internal Action<string, string> Replace { get; set; } = (temporary, path) => File.Replace(temporary, path, null);

        /// <summary>Xoá một file (test thay để giả file đang bị giữ: trên Linux không khoá được việc xoá như Windows).</summary>
        internal Action<string> DeleteFile { get; set; } = File.Delete;

        /// <summary>Chép bản lịch sử sắp bị mã tạo file khác thay sang chỗ giữ (test thay để giả chép hụt, hay để xem bản bị đè).</summary>
        internal Action<string, string> CopyReplaced { get; set; } = (from, to) => File.Copy(from, to, overwrite: true);

        /// <summary>
        /// Vừa ghi một bản giữ (mã lịch sử, lý do "replaced" / "damaged" / "partly", true nếu đè lên bản giữ khác đang có) — cho
        /// nhật ký chẩn đoán.
        /// </summary>
        internal Action<string, string, bool>? CopyKept { get; set; }

        /// <summary>
        /// Vừa bỏ qua không giữ một file hỏng vì bản giữ cũ còn đọc được (mã lịch sử, "damaged" / "partly", dấu vân tay file hỏng
        /// để nơi ghi nhật ký khỏi lặp; dấu này không được ghi ra).
        /// </summary>
        internal Action<string, string, string>? CopySkipped { get; set; }

        /// <summary>
        /// Xoá một cuộc vừa đụng bản giữ (mã lịch sử, true nếu xoá cả bản giữ, lý do "conversation" / "empty" / "unreadable" /
        /// "partly" / "newer") — cho nhật ký chẩn đoán.
        /// </summary>
        internal Action<string, bool, string>? CopyStripped { get; set; }

        public ChatHistoryStore(string addinDataDirectory, Func<DateTimeOffset>? clock = null)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            DataDirectory = addinDataDirectory;
            Directory = Path.Combine(addinDataDirectory, FolderName);
            _clock = clock ?? (() => DateTimeOffset.UtcNow);
        }

        public string DataDirectory { get; }

        /// <summary>Thư mục lịch sử.</summary>
        public string Directory { get; }

        public DateTimeOffset Now => _clock();

        public string PathOf(string code)
        {
            CheckCode(code);
            return Path.Combine(Directory, code + FileExtension);
        }

        /// <summary>Giờ ghi gần nhất của file lịch sử (xem được cả khi file đang bị giữ); null: không có hay không xem được.</summary>
        internal DateTime? WrittenAt(string code)
        {
            try
            {
                string path = PathOf(code);
                return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : (DateTime?)null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Chỗ giữ lại file hỏng của một file dự án.</summary>
        public string DamagedPathOf(string code) => PathOf(code) + DamagedExtension;

        /// <summary>
        /// Đọc lịch sử. <paramref name="creationGuid"/>: mã tạo file của tài liệu đang mở; khác mã đã lưu thì là file khác
        /// (<see cref="HistoryLoadStatus.OtherFile"/>). Lịch sử quá hạn thì xoá và báo <see cref="HistoryLoadStatus.Expired"/>.
        /// File đang bận thì thử <see cref="HistoryLimits.ReadAttempts"/> lần, cách <see cref="HistoryLimits.ReadRetryDelay"/>.
        /// File hỏng thật thì đổi tên giữ lại (<see cref="HistoryLoadStatus.Unreadable"/>).
        /// </summary>
        public HistoryLoadResult Load(string code, string? creationGuid)
        {
            HistoryLoadResult result = Read(code, creationGuid);
            if (result.Status == HistoryLoadStatus.Busy || result.Status == HistoryLoadStatus.Linked || result.Status == HistoryLoadStatus.Newer)
            {
                _unread.Add(code);
            }
            else
            {
                _unread.Remove(code);
            }

            return result;
        }

        private HistoryLoadResult Read(string code, string? creationGuid)
        {
            string path = PathOf(code);
            for (int attempt = 1; ; attempt++)
            {
                LinkState link = InspectLinks(Directory, path);
                if (link == LinkState.Link)
                {
                    return new HistoryLoadResult(HistoryLoadStatus.Linked);
                }

                if (link == LinkState.None)
                {
                    using (FileLock held = Lock(code))
                    {
                        if (held.Taken)
                        {
                            try
                            {
                                return Parse(code, creationGuid, ReadBytes(path));
                            }
                            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
                            {
                                if (!RestoreFromTemporary(code))
                                {
                                    return new HistoryLoadResult(HistoryLoadStatus.NotFound);
                                }
                            }
                            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                            {
                                // Đang bận: thử lại.
                            }
                        }
                    }
                }

                if (attempt >= HistoryLimits.ReadAttempts)
                {
                    return new HistoryLoadResult(HistoryLoadStatus.Busy);
                }

                Pause(HistoryLimits.ReadRetryDelay);
            }
        }

        /// <summary>Nội dung file; null nếu quá <see cref="HistoryLimits.MaxReadBytes"/>. Không dùng File.Exists: nó trả "không có" cả khi bị từ chối quyền.</summary>
        private static byte[]? ReadBytes(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length > HistoryLimits.MaxReadBytes)
                {
                    return null;
                }

                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    return copy.ToArray();
                }
            }
        }

        private static bool TryParseJson(byte[] bytes, out JsonValue root)
        {
            using (var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8))
            {
                return JsonParser.TryParse(reader.ReadToEnd(), (int)HistoryLimits.MaxReadBytes, out root);
            }
        }

        private static bool IsNewerFormat(JsonValue root) =>
            root.Kind == JsonKind.Object && root["format"].AsInt64 > ChatHistoryRecord.CurrentFormat;

        private static string StampOf(byte[]? bytes)
        {
            if (bytes == null)
            {
                return "?";
            }

            ulong hash = 14695981039346656037UL;
            foreach (byte b in bytes)
            {
                hash = unchecked((hash ^ b) * 1099511628211UL);
            }

            return bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }

        private HistoryLoadResult Parse(string code, string? creationGuid, byte[]? bytes)
        {
            ChatHistoryRecord? record = null;
            bool partly = false;
            if (bytes != null && TryParseJson(bytes, out JsonValue root))
            {
                if (IsNewerFormat(root))
                {
                    return new HistoryLoadResult(HistoryLoadStatus.Newer);
                }

                record = ChatHistoryRecord.FromJson(root, out partly);
            }

            if (record == null)
            {
                // File chắc chắn không có câu nào của khách (rỗng, chỉ byte trống): không đè lên bản đang giữ.
                if (ProvenNoCustomerText(bytes) && File.Exists(DamagedPathOf(code)))
                {
                    // Câu "vẫn còn một bản cũ hơn" chỉ đúng khi bản đang giữ còn quý; giữ lại cả bản rác thì dùng câu cũ.
                    return new HistoryLoadResult(HistoryLoadStatus.Unreadable, stamp: StampOf(bytes)) { OlderCopyKept = HasWorthyCopy(code) };
                }

                if (!KeepDamaged(code, StampOf(bytes), out bool skipped))
                {
                    return new HistoryLoadResult(HistoryLoadStatus.Busy);
                }

                // Không cất thì file hỏng còn nằm đó: dấu vân tay của nó để lần lưu sau được ghi đè.
                return new HistoryLoadResult(HistoryLoadStatus.Unreadable, stamp: skipped ? StampOf(bytes) : null) { OlderCopyKept = skipped };
            }

            if (Now - record.LastOpened > HistoryLimits.KeepPeriod)
            {
                try
                {
                    Delete(code);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Đã quá hạn giữ: xoá chưa được thì lần lưu sau ghi đè hoặc Prune dọn.
                    return new HistoryLoadResult(HistoryLoadStatus.Expired, stamp: StampOf(bytes));
                }

                return new HistoryLoadResult(HistoryLoadStatus.Expired);
            }

            bool olderKept = false;
            if (partly && !CopyDamaged(code, bytes!, out olderKept))
            {
                return new HistoryLoadResult(HistoryLoadStatus.Busy);
            }

            if (record.CreationGuid != null && creationGuid != null
                && !string.Equals(record.CreationGuid, creationGuid, StringComparison.OrdinalIgnoreCase))
            {
                return new HistoryLoadResult(HistoryLoadStatus.OtherFile, stamp: StampOf(bytes), partlyDamaged: partly)
                {
                    CreationGuid = record.CreationGuid,
                    // Phần đọc được còn câu của khách thì lúc thay sẽ được cất đè lên bản cũ (KeepReplaced): không hứa còn bản cũ.
                    OlderCopyKept = olderKept && !HasCustomerText(record),
                };
            }

            return new HistoryLoadResult(HistoryLoadStatus.Loaded, record, StampOf(bytes), partly) { CreationGuid = record.CreationGuid, OlderCopyKept = olderKept };
        }

        /// <summary>
        /// File lịch sử không có mà còn file tạm đọc được (ghi hụt giữa chừng làm mất file đích): đưa bản tạm mới nhất về chỗ cũ.
        /// </summary>
        private bool RestoreFromTemporary(string code)
        {
            string path = PathOf(code);
            foreach (string temporary in TemporaryFiles(code).Where(f => !IsTemporaryOfCopy(f, code)).OrderByDescending(File.GetLastWriteTimeUtc))
            {
                byte[]? bytes = ReadBytes(temporary);
                if (bytes != null && TryParseJson(bytes, out JsonValue root) && (IsNewerFormat(root) || ChatHistoryRecord.FromJson(root) != null))
                {
                    File.Move(temporary, path);
                    return true;
                }
            }

            return false;
        }

        private IEnumerable<string> TemporaryFiles(string code) =>
            OwnFiles(includeTemporary: true).Where(f => f.EndsWith(".tmp", StringComparison.Ordinal)
                && Path.GetFileName(f).StartsWith(code, StringComparison.Ordinal));

        /// <summary>File tạm của bản giữ (lúc gỡ một cuộc): không bao giờ đưa về làm file lịch sử chính.</summary>
        private static bool IsTemporaryOfCopy(string file, string code) =>
            Path.GetFileName(file).StartsWith(code + FileExtension + DamagedExtension + ".", StringComparison.Ordinal);

        /// <summary>
        /// Đường ghi duy nhất của khung chat: đọc lại file ngay trước khi ghi; nội dung khác <paramref name="expectedStamp"/> (bản đã
        /// đọc / ghi lần cuối) thì không ghi gì và trả <see cref="HistoryCommit.Changed"/>. <paramref name="addedContent"/>: khách đã
        /// thêm nội dung mới (chỉ khi đó mới được bỏ cuộc cũ theo cỡ file). Không còn tin nào thì xoá file.
        /// </summary>
        internal HistoryCommit Commit(string code, string expectedStamp, ChatHistoryRecord record, bool addedContent)
        {
            string path = PathOf(code);
            for (int attempt = 1; ; attempt++)
            {
                LinkState link = InspectLinks(Directory, path);
                if (link == LinkState.Link)
                {
                    throw new IOException("Thư mục lịch sử là lối tắt (symlink / junction): không ghi.");
                }

                using (FileLock held = Lock(code))
                {
                    if (held.Taken && link == LinkState.None)
                    {
                        try
                        {
                            byte[]? before = null;
                            string current;
                            try
                            {
                                before = ReadBytes(path);
                                current = StampOf(before);
                            }
                            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
                            {
                                current = NoFile;
                            }

                            if (!string.Equals(current, expectedStamp, StringComparison.Ordinal))
                            {
                                return new HistoryCommit(true, false, current);
                            }

                            if (record.Messages.Count == 0 && record.Archived.Count == 0)
                            {
                                // File hỏng để nguyên chỗ (không cất được vì bản giữ cũ còn quý): không có gì ghi đè thì không đụng.
                                // Chắc chắn không có câu nào của khách (chỉ byte trống) thì dọn như cũ, khỏi báo "bị hỏng" lại mỗi lần mở.
                                if (current != NoFile && !IsReadable(before) && !ProvenNoCustomerText(before))
                                {
                                    return new HistoryCommit(false, false, current);
                                }

                                KeepReplaced(code, before, record.CreationGuid, null);
                                Delete(code);
                                return new HistoryCommit(false, false, NoFile);
                            }

                            record.FileId = record.FileId ?? Guid.NewGuid().ToString("N");
                            byte[] bytes = SerializeFitted(record, addedContent);
                            KeepReplaced(code, before, record.CreationGuid, bytes); // trước khi thay
                            WriteBytes(path, bytes);
                            return new HistoryCommit(false, current == NoFile, StampOf(bytes), record.FileId);
                        }
                        catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < HistoryLimits.WriteAttempts)
                        {
                            // Đang bận: thử lại.
                        }
                    }
                }

                if (attempt >= HistoryLimits.WriteAttempts)
                {
                    throw new IOException("File lịch sử đang bận.");
                }

                Pause(HistoryLimits.WriteRetryDelay);
            }
        }

        /// <summary>
        /// Ghi thẳng, không so bản đã đọc (dựng dữ liệu cho test; khung chat dùng <see cref="Commit"/>). Trả về true nếu vừa tạo file mới.
        /// </summary>
        internal bool Save(string code, ChatHistoryRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            string path = PathOf(code);
            if (record.Messages.Count == 0 && record.Archived.Count == 0)
            {
                Delete(code);
                return false;
            }

            bool created = !File.Exists(path);
            Write(path, record, addedContent: true);
            return created;
        }

        private void Write(string path, ChatHistoryRecord record, bool addedContent) => WriteBytes(path, SerializeFitted(record, addedContent));

        private void WriteBytes(string path, byte[] bytes)
        {
            System.IO.Directory.CreateDirectory(Directory);
            if (PassesThroughLink(Directory, path))
            {
                throw new IOException("Thư mục lịch sử là lối tắt (symlink / junction): không ghi.");
            }

            WriteAtomic(path, bytes);
        }

        /// <summary>
        /// Chỗ duy nhất giữ bản cũ (lỗi F5, chốt "chỉ giữ, không hiện"): file đang trên đĩa mang mã tạo file khác với bản sắp ghi (hay
        /// sắp xoá) mà nội dung của nó không nằm trọn trong bản mới thì chép sang <c>&lt;mã&gt;.json.hong</c> (mỗi file dự án một bản,
        /// bản mới đè bản cũ). Chép không được thì ném lỗi: không thay, không xoá, thử lại ở dịp sau. Bản chắc chắn không có câu nào
        /// của khách thì không đè lên bản giữ đang có. Bản hỏng một phần mà mọi phần đọc được đã nằm trọn trong bản mới (chỉ phần
        /// hỏng có nguy cơ mất) thì coi như file hỏng: không đè bản giữ còn đọc được.
        /// </summary>
        /// <param name="next">Nội dung sắp ghi; null: sắp xoá file.</param>
        private void KeepReplaced(string code, byte[]? current, string? creationGuid, byte[]? next)
        {
            if (current == null || creationGuid == null)
            {
                return; // không có file, hoặc không biết mã của mình: không kết luận được là "file khác"
            }

            // Xem nhanh đầu file (đường thường, không phải phân tích cả file): cùng mã thì thôi.
            string head = Encoding.UTF8.GetString(current, 0, Math.Min(current.Length, 200));
            if (head.IndexOf("\"creationGuid\":\"" + creationGuid + "\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            if (!TryParseJson(current, out JsonValue root))
            {
                return;
            }

            ChatHistoryRecord? old = ChatHistoryRecord.FromJson(root, out bool partly);
            if (old?.CreationGuid == null || string.Equals(old.CreationGuid, creationGuid, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ChatHistoryRecord? written = null;
            if (next != null && TryParseJson(next, out JsonValue nextRoot))
            {
                written = ChatHistoryRecord.FromJson(nextRoot);
            }

            bool heldByNext = HoldsAll(written, old);
            if (!partly && heldByNext)
            {
                return; // đã gộp đủ vào bản mới
            }

            string path = PathOf(code);
            string kept = DamagedPathOf(code);
            if (InspectLinks(Directory, kept) != LinkState.None)
            {
                throw new IOException("Chưa giữ được bản lịch sử cũ (lối tắt).");
            }

            bool had = File.Exists(kept);
            if (had && ProvenNoCustomerText(current))
            {
                return;
            }

            bool same = had && HasContentOf(kept, current); // lần thử ghi lại: bản giữ đã đúng là bản này
            if (had && !same && heldByNext && IsWorthKeeping(kept)) // tới đây mà heldByNext thì là hỏng một phần
            {
                CopySkipped?.Invoke(code, "partly", StampOf(current));
                return;
            }

            CopyReplaced(path, kept);
            try
            {
                File.SetLastWriteTimeUtc(kept, Now.UtcDateTime); // đủ DamagedKeepDays tính từ lúc giữ
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Giữ giờ cũ: bản giữ được dọn sớm hơn.
            }

            if (!same)
            {
                CopyKept?.Invoke(code, "replaced", had);
            }
        }

        /// <summary>
        /// Chỉ true khi chắc chắn không có câu nào của khách: file chỉ có byte trống, hoặc đọc trọn được đúng định dạng và mọi tin
        /// (cả cuộc đã cất) đều của trợ lý hay hệ thống. Không chắc (không đọc được, sai cấu trúc) thì false.
        /// </summary>
        private static bool ProvenNoCustomerText(byte[]? bytes)
        {
            if (bytes == null)
            {
                return false; // quá lớn, không đọc
            }

            if (bytes.All(b => b == 0 || b == ' ' || b == '\t' || b == '\r' || b == '\n'))
            {
                return true;
            }

            if (!TryParseJson(bytes, out JsonValue root) || root.Kind != JsonKind.Object || root["format"].AsInt64 != ChatHistoryRecord.CurrentFormat)
            {
                return false;
            }

            JsonValue archived = root["archived"];
            if (archived.Kind != JsonKind.Array && archived.Kind != JsonKind.Missing && archived.Kind != JsonKind.Null)
            {
                return false;
            }

            bool NoUser(JsonValue messages) => messages.Kind == JsonKind.Array && messages.Items.All(m =>
                m["role"].AsString == ChatHistoryRecord.RoleName(HistoryRole.Assistant) || m["role"].AsString == ChatHistoryRecord.RoleName(HistoryRole.System));

            return NoUser(root["messages"]) && archived.Items.All(a => NoUser(a["messages"]));
        }

        /// <summary>
        /// Bản giữ đang có còn quý (chủ dự án chốt 23/12/2026: file hỏng không đè lên nó): đọc được trọn hay một phần và có ít nhất
        /// một câu của khách, hoặc do bản add-in mới hơn ghi (không chắc thì giữ). Bản giữ đang bị giữ / từ chối quyền thì ném lỗi:
        /// nơi gọi coi là bận, không đè gì.
        /// </summary>
        private static bool IsWorthKeeping(string kept)
        {
            byte[]? bytes = ReadBytes(kept);
            if (bytes == null || !TryParseJson(bytes, out JsonValue root))
            {
                return false;
            }

            if (IsNewerFormat(root))
            {
                return true;
            }

            ChatHistoryRecord? record = ChatHistoryRecord.FromJson(root);
            return record != null && HasCustomerText(record);
        }

        private static bool HasCustomerText(ChatHistoryRecord record) =>
            record.Messages.Concat(record.Archived.SelectMany(a => a.Messages)).Any(m => m.Role == HistoryRole.User);

        /// <summary>
        /// Chỉ để chọn câu báo: có bản giữ còn quý không. Lối tắt, bản giữ đang bị giữ hay từ chối quyền thì coi là không chắc
        /// (false); không ghi gì lên nó nên không cần báo bận.
        /// </summary>
        private bool HasWorthyCopy(string code)
        {
            string kept = DamagedPathOf(code);
            try
            {
                return !PassesThroughLink(Directory, kept) && File.Exists(kept) && IsWorthKeeping(kept);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static bool HasContentOf(string file, byte[] content)
        {
            try
            {
                byte[]? bytes = ReadBytes(file);
                return bytes != null && bytes.SequenceEqual(content);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Mọi cuộc có câu của khách trong <paramref name="old"/> đều là phần đầu của một cuộc trong <paramref name="next"/>.</summary>
        private static bool HoldsAll(ChatHistoryRecord? next, ChatHistoryRecord old)
        {
            var lists = new List<IReadOnlyList<ChatHistoryMessage>> { old.Messages };
            lists.AddRange(old.Archived.Select(a => (IReadOnlyList<ChatHistoryMessage>)a.Messages));
            return lists.Where(l => l.Any(m => m.Role == HistoryRole.User)).All(l => next != null
                && (IsStartOf(l, next.Messages) || next.Archived.Any(a => IsStartOf(l, a.Messages))));
        }

        private static bool IsStartOf(IReadOnlyList<ChatHistoryMessage> start, IReadOnlyList<ChatHistoryMessage> whole) =>
            start.Count <= whole.Count && !start.Where((m, i) => m.Role != whole[i].Role || !string.Equals(m.Text, whole[i].Text, StringComparison.Ordinal)).Any();

        /// <summary>
        /// Nội dung sẽ ghi: như <see cref="Fit(ChatHistoryRecord, bool)"/> rồi <see cref="Serialize"/>, nhưng file không phải cắt gì thì chỉ
        /// dựng JSON cả file một lần (file gần 8 MB: ghi nhanh hơn rõ rệt, từng byte như nhau).
        /// </summary>
        private byte[] SerializeFitted(ChatHistoryRecord record, bool addedContent)
        {
            // Lần ghi là lần dùng: thời hạn giữ (HistoryKeepDays) tính từ lần ghi cuối.
            DateTimeOffset now = Now;
            int? length = null;
            if (record.Messages.Count <= HistoryLimits.HistoryMaxMessages && record.Archived.All(a => a.Messages.Count <= HistoryLimits.HistoryMaxMessages))
            {
                ChatHistoryRecord whole = record.Copy();
                whole.LastOpened = now;
                byte[] all = Serialize(whole);
                // Chừa 32 byte: phần cắt tin theo cỡ ước lượng dư vài byte, nên sát trần thì để nó quyết.
                if (all.Length <= (addedContent ? HistoryLimits.HistoryMaxFileBytes - 32 : HistoryLimits.MaxReadBytes))
                {
                    return all;
                }

                length = all.Length; // độ dài không đổi theo giờ (dạng cố định): Fit khỏi dựng lại để so
            }

            ChatHistoryRecord fitted = Fit(record, addedContent, length);
            fitted.LastOpened = now;
            return Serialize(fitted);
        }

        /// <summary>
        /// Đổi tên file hỏng thành <c>&lt;mã&gt;.json.hong</c> (mỗi file dự án một bản, bản mới đè bản cũ). Bản giữ đang có còn quý
        /// (<see cref="IsWorthKeeping"/>) thì không đụng gì, <paramref name="skipped"/> = true. False nếu chưa đổi được, hay chưa đọc
        /// được bản giữ.
        /// </summary>
        private bool KeepDamaged(string code, string stamp, out bool skipped)
        {
            skipped = false;
            string path = PathOf(code);
            string kept = DamagedPathOf(code);
            if (InspectLinks(Directory, path) != LinkState.None || InspectLinks(Directory, kept) != LinkState.None)
            {
                return false;
            }

            bool had = File.Exists(kept);
            try
            {
                if (had && IsWorthKeeping(kept))
                {
                    skipped = true;
                    CopySkipped?.Invoke(code, "damaged", stamp);
                    return true;
                }

                if (had)
                {
                    File.Replace(path, kept, null);
                }
                else
                {
                    File.Move(path, kept);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }

            try
            {
                File.SetLastWriteTimeUtc(kept, Now.UtcDateTime); // đủ DamagedKeepDays tính từ lúc giữ
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Giữ giờ cũ: bản giữ được dọn sớm hơn.
            }

            CopyKept?.Invoke(code, "damaged", had);
            return true;
        }

        /// <summary>
        /// Chép file hỏng một phần sang <c>.hong</c> trước khi lần ghi sau bỏ phần hỏng. Bản giữ đang có còn quý thì không chép,
        /// <paramref name="skipped"/> = true (file chắc chắn không có câu nào của khách: cũng không chép, true chỉ khi bản đang giữ
        /// còn quý). False nếu chưa chép được.
        /// </summary>
        private bool CopyDamaged(string code, byte[] bytes, out bool skipped)
        {
            skipped = false;
            string path = PathOf(code);
            string kept = DamagedPathOf(code);
            if (InspectLinks(Directory, kept) != LinkState.None)
            {
                return false;
            }

            bool had = File.Exists(kept);
            if (had && ProvenNoCustomerText(bytes))
            {
                skipped = HasWorthyCopy(code); // phần đọc được lẫn phần hỏng đều không có câu nào của khách: giữ bản đang có
                return true;
            }

            try
            {
                bool same = had && HasContentOf(kept, bytes);
                if (had && !same && IsWorthKeeping(kept))
                {
                    skipped = true;
                    CopySkipped?.Invoke(code, "partly", StampOf(bytes));
                    return true;
                }

                File.Copy(path, kept, overwrite: true);
                File.SetLastWriteTimeUtc(kept, Now.UtcDateTime);
                if (!same)
                {
                    CopyKept?.Invoke(code, "partly", had);
                }

                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Xoá file <c>&lt;mã&gt;.json</c> và file tạm sót của nó (không có thì thôi). Không đụng bản giữ lại của file hỏng.
        /// </summary>
        public void Delete(string code)
        {
            string path = PathOf(code);
            if (PassesThroughLink(Directory, path))
            {
                return;
            }

            // File tạm trước: để lại thì lần đọc sau coi là bản còn sót của file đích.
            foreach (string temporary in TemporaryFiles(code).ToList())
            {
                int ignored = 0;
                TryDelete(temporary, ref ignored);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// Khách bấm "Xoá lịch sử của file này": xoá file lịch sử, bản giữ lại và file tạm của đúng file dự án đó, giữ khoá file trong
        /// lúc xoá. Không xoá hết được (bận, lối tắt) thì ném <see cref="HistoryDeleteException"/>; file <c>.json</c> chỉ bị xoá khi
        /// mọi thứ khác đã xoá xong, để khung chat không giả như đã xoá.
        /// </summary>
        public void DeleteProject(string code)
        {
            CheckCode(code);
            ChangeDamagedNotices(seen => seen.RemoveAll(e => e.Key == code));
            CheckDirectoryForDelete();
            int ignored = 0;
            DeleteCode(code, ref ignored);
        }

        /// <summary>
        /// Xoá toàn bộ lịch sử trên máy này. Chỉ xoá file của add-in (lịch sử, bản giữ lại, file tạm), không đi qua lối tắt. Thử hết
        /// mọi file dự án rồi mới ném <see cref="HistoryDeleteException"/> (kèm mã các dự án còn sót) nếu chưa xoá hết.
        /// </summary>
        public int DeleteAll()
        {
            DeleteDamagedNotices();
            CheckDirectoryForDelete();
            int deleted = 0;
            bool linked = false;
            var remaining = new HashSet<string>(StringComparer.Ordinal);
            foreach (string code in AllFiles().Select(f => Path.GetFileName(f).Substring(0, 32)).Distinct().ToList())
            {
                try
                {
                    DeleteCode(code, ref deleted);
                }
                catch (HistoryDeleteException ex)
                {
                    linked |= ex.Linked;
                    remaining.Add(code);
                }
            }

            if (remaining.Count > 0)
            {
                throw new HistoryDeleteException(linked, remaining);
            }

            return deleted;
        }

        /// <summary>Thư mục lịch sử là lối tắt thì không xoá được gì (và không được báo là đã xoá).</summary>
        private void CheckDirectoryForDelete()
        {
            LinkState link = InspectLinks(Directory, Directory);
            if (link != LinkState.None)
            {
                throw new HistoryDeleteException(link == LinkState.Link, null);
            }
        }

        /// <summary>Mọi file của add-in trong thư mục, kể cả file là lối tắt (để báo, không xoá).</summary>
        private IEnumerable<string> AllFiles()
        {
            if (!System.IO.Directory.Exists(Directory))
            {
                return new string[0];
            }

            return System.IO.Directory.GetFiles(Directory).Where(f => IsOwnFileName(Path.GetFileName(f), includeTemporary: true)).ToList();
        }

        private void DeleteCode(string code, ref int deleted)
        {
            string path = PathOf(code);
            string copies = code + FileExtension;
            for (int attempt = 1; ; attempt++)
            {
                using (FileLock held = Lock(code))
                {
                    if (held.Taken)
                    {
                        bool linked = InspectLinks(Directory, path) == LinkState.Link;
                        bool failed = InspectLinks(Directory, path) == LinkState.Unknown;
                        // Bản giữ lại và file tạm trước; file .json sau cùng và chỉ khi các bản kia đã hết.
                        foreach (string file in AllFiles().Where(f => Path.GetFileName(f).StartsWith(copies + ".", StringComparison.Ordinal)))
                        {
                            LinkState state = InspectLinks(Directory, file);
                            linked |= state == LinkState.Link;
                            failed |= state == LinkState.Unknown || (state == LinkState.None && !TryDelete(file, ref deleted));
                        }

                        if (!failed && !linked && File.Exists(path))
                        {
                            failed = !TryDelete(path, ref deleted);
                        }

                        if (!failed && !linked)
                        {
                            return;
                        }

                        if (linked || attempt >= HistoryLimits.WriteAttempts)
                        {
                            throw new HistoryDeleteException(linked, new HashSet<string>(StringComparer.Ordinal) { code });
                        }
                    }
                    else if (attempt >= HistoryLimits.WriteAttempts)
                    {
                        throw new HistoryDeleteException(false, new HashSet<string>(StringComparer.Ordinal) { code });
                    }
                }

                Pause(HistoryLimits.WriteRetryDelay);
            }
        }

        /// <summary>
        /// Xoá thật một cuộc khỏi lịch sử trên đĩa của một dự án (kể cả khi đang tắt lưu). Bản giữ lại và file tạm trước:
        /// <paramref name="stripCopy"/> gỡ đúng cuộc đó, các cuộc khác và giờ sửa giữ nguyên, không có cuộc đó thì không đụng một
        /// byte; bản không đọc trọn được (rác, hỏng một phần, quá cỡ, định dạng mới hơn) thì không gỡ riêng được nên xoá cả bản;
        /// gỡ xong không còn cuộc nào thì xoá. Đọc hết các bản rồi mới sửa (một bản đang bận thì chưa đụng gì), sau đó
        /// <paramref name="strip"/> bỏ cuộc đó khỏi file chính. File chính hỏng không đọc ra được thì không đụng gì và ném lỗi.
        /// File chính của bản mới hơn thì không đụng một byte. Bận, lối tắt: ném <see cref="HistoryDeleteException"/>.
        /// File tạm của chính file <c>.json</c> (không phải bản giữ) mà gỡ xong vẫn còn nội dung đã xoá
        /// (<paramref name="stillHoldsDeleted"/>) thì xoá cả: để lại thì lần đọc sau có thể đưa nó về làm file chính.
        /// </summary>
        internal HistoryRemoval RemoveConversation(string code, Func<ChatHistoryRecord, bool> strip, Func<ChatHistoryRecord, bool> stripCopy,
            Func<ChatHistoryRecord, bool>? stillHoldsDeleted = null)
        {
            string path = PathOf(code);
            CheckDirectoryForDelete();
            for (int attempt = 1; ; attempt++)
            {
                LinkState link = InspectLinks(Directory, path);
                if (link == LinkState.Link)
                {
                    throw new HistoryDeleteException(true, null);
                }

                using (FileLock held = Lock(code))
                {
                    if (held.Taken && link == LinkState.None)
                    {
                        try
                        {
                            return RemoveLocked(code, path, strip, stripCopy, stillHoldsDeleted);
                        }
                        catch (Exception ex) when (!(ex is HistoryDeleteException) && (ex is IOException || ex is UnauthorizedAccessException)
                            && attempt < HistoryLimits.WriteAttempts)
                        {
                            // Đang bận: thử lại.
                        }
                    }
                }

                if (attempt >= HistoryLimits.WriteAttempts)
                {
                    throw new HistoryDeleteException(false, null);
                }

                Pause(HistoryLimits.WriteRetryDelay);
            }
        }

        private HistoryRemoval RemoveLocked(string code, string path, Func<ChatHistoryRecord, bool> strip, Func<ChatHistoryRecord, bool> stripCopy,
            Func<ChatHistoryRecord, bool>? stillHoldsDeleted)
        {
            byte[]? bytes = null;
            bool exists = true;
            try
            {
                bytes = ReadBytes(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                // Chỉ còn bản tạm (ghi hụt giữa chừng): đưa về chỗ cũ trước, nếu không xoá bản tạm là mất cả các cuộc khác.
                exists = RestoreFromTemporary(code);
                bytes = exists ? ReadBytes(path) : null;
            }

            ChatHistoryRecord? record = null;
            bool partly = false;
            if (bytes != null && TryParseJson(bytes, out JsonValue root))
            {
                if (IsNewerFormat(root))
                {
                    return new HistoryRemoval(newer: true, NoFile, NoFile);
                }

                record = ChatHistoryRecord.FromJson(root, out partly);
            }

            // Cả file hỏng (không đọc ra cuộc nào) thì không bỏ riêng được một cuộc: không huỷ gì, không nói đã xoá. Lần đọc sau giữ nó
            // thành bản .hong, hoặc để nguyên cho lần lưu sau ghi đè nếu đang có bản giữ quý.
            if (exists && record == null && (bytes == null || bytes.Length > 0))
            {
                throw new HistoryDeleteException(false, null) { Damaged = true };
            }

            bool linked = false;
            bool failed = false;
            var edits = new List<CopyEdit>();
            foreach (string file in AllFiles().Where(f => Path.GetFileName(f).StartsWith(code + FileExtension + ".", StringComparison.Ordinal)))
            {
                LinkState state = InspectLinks(Directory, file);
                linked |= state == LinkState.Link;
                failed |= state == LinkState.Unknown;
                bool mainTemporary = file.EndsWith(".tmp", StringComparison.Ordinal) && !IsTemporaryOfCopy(file, code);
                if (state == LinkState.None && PlanCopy(file, stripCopy, mainTemporary ? stillHoldsDeleted : null) is CopyEdit edit)
                {
                    edits.Add(edit);
                }
            }

            if (linked || failed)
            {
                throw new HistoryDeleteException(linked, null);
            }

            foreach (CopyEdit edit in edits)
            {
                ApplyCopy(code, edit);
            }

            if (!exists)
            {
                return new HistoryRemoval(false, NoFile, NoFile);
            }

            string before = StampOf(bytes);
            bool changed = record != null && (strip(record) | partly);
            if (record != null && !changed)
            {
                return new HistoryRemoval(false, before, before);
            }

            if (record == null || (record.Messages.Count == 0 && record.Archived.Count == 0))
            {
                DeleteFile(path);
                return new HistoryRemoval(false, before, NoFile);
            }

            byte[] next = Serialize(record);
            RewriteKeepingTime(path, next);
            return new HistoryRemoval(false, before, StampOf(next));
        }

        /// <summary>Ghi lại phần còn lại sau khi gỡ một cuộc, giữ nguyên giờ sửa: xoá bớt không kéo dài hạn giữ.</summary>
        private void RewriteKeepingTime(string path, byte[] bytes)
        {
            DateTime written = File.GetLastWriteTimeUtc(path);
            WriteAtomic(path, bytes);
            try
            {
                File.SetLastWriteTimeUtc(path, written);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Giữ giờ mới: file được dọn muộn hơn một chút.
            }
        }

        /// <summary>Việc phải làm với một bản giữ / file tạm khi xoá một cuộc; null: không đụng. Đang bận thì ném lỗi.</summary>
        private static CopyEdit? PlanCopy(string file, Func<ChatHistoryRecord, bool> strip, Func<ChatHistoryRecord, bool>? mustNotHold)
        {
            byte[]? bytes;
            try
            {
                bytes = ReadBytes(file);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return null;
            }

            if (bytes == null || !TryParseJson(bytes, out JsonValue root))
            {
                return new CopyEdit(file, null, "unreadable");
            }

            if (IsNewerFormat(root))
            {
                return new CopyEdit(file, null, "newer");
            }

            ChatHistoryRecord? record = ChatHistoryRecord.FromJson(root, out bool partly);
            if (record == null || partly)
            {
                return new CopyEdit(file, null, record == null ? "unreadable" : "partly");
            }

            bool changed = strip(record);
            if (mustNotHold != null && mustNotHold(record))
            {
                return new CopyEdit(file, null, "conversation");
            }

            if (!changed)
            {
                return null;
            }

            return record.Messages.Count == 0 && record.Archived.Count == 0
                ? new CopyEdit(file, null, "empty")
                : new CopyEdit(file, Serialize(record), "conversation");
        }

        private void ApplyCopy(string code, CopyEdit edit)
        {
            if (edit.Rest == null)
            {
                int ignored = 0;
                if (!TryDelete(edit.File, ref ignored))
                {
                    throw new HistoryDeleteException(false, null);
                }
            }
            else
            {
                RewriteKeepingTime(edit.File, edit.Rest);
            }

            if (edit.File.EndsWith(DamagedExtension, StringComparison.Ordinal))
            {
                CopyStripped?.Invoke(code, edit.Rest == null, edit.Why);
            }
        }

        private sealed class CopyEdit
        {
            public CopyEdit(string file, byte[]? rest, string why)
            {
                File = file;
                Rest = rest;
                Why = why;
            }

            public string File { get; }

            /// <summary>Nội dung còn lại; null: xoá cả file.</summary>
            public byte[]? Rest { get; }

            public string Why { get; }
        }

        /// <summary>
        /// File mà phiên này đã đọc / ghi (lần cuối lúc <paramref name="seenAt"/>) nay chắc chắn đã mất theo cách chỉ có thể là khách
        /// xoá: thư mục lịch sử còn và không phải lối tắt, không còn file, bản giữ lại hay file tạm, chưa quá hạn giữ (không phải dọn
        /// quá hạn) và số file dự án dưới giới hạn (không phải dọn vì quá số dự án). Không chắc thì false.
        /// </summary>
        internal bool ConfirmedDeleted(string code, DateTimeOffset seenAt, Func<ChatHistoryRecord, bool> stillHolds) =>
            ConfirmedReplaced(code, seenAt, stillHolds)
            && System.IO.Directory.EnumerateFiles(Directory, code + "*").All(f => IsCopyOfSomethingElse(f, stillHolds));

        /// <summary>
        /// Bản giữ đọc được trọn vẹn mà không có tin nào của cuộc đang hỏi: bản của lịch sử khác bị thay sau đó, không nói gì về việc
        /// khách có xoá hay không. Bản giữ của file hỏng, hay bản còn chứa tin của cuộc này, thì vẫn là "không chắc".
        /// </summary>
        private static bool IsCopyOfSomethingElse(string file, Func<ChatHistoryRecord, bool> stillHolds)
        {
            if (!file.EndsWith(DamagedExtension, StringComparison.Ordinal))
            {
                return false;
            }

            try
            {
                byte[]? bytes = ReadBytes(file);
                if (bytes == null || !TryParseJson(bytes, out JsonValue root) || IsNewerFormat(root))
                {
                    return false;
                }

                ChatHistoryRecord? record = ChatHistoryRecord.FromJson(root, out bool partly);
                return record != null && !partly && !stillHolds(record);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Như <see cref="ConfirmedDeleted"/> cho trường hợp đã có file mới (mã file khác) ở chỗ cũ: cùng các điều kiện loại trừ việc
        /// dọn tự động và file hỏng.
        /// </summary>
        internal bool ConfirmedReplaced(string code, DateTimeOffset seenAt, Func<ChatHistoryRecord, bool> stillHolds)
        {
            try
            {
                return Now - seenAt <= HistoryLimits.KeepPeriod
                    && System.IO.Directory.Exists(Directory)
                    && InspectLinks(Directory, PathOf(code)) == LinkState.None
                    && System.IO.Directory.EnumerateFiles(Directory, code + "*" + DamagedExtension).All(f => IsCopyOfSomethingElse(f, stillHolds))
                    && AllFiles().Count(f => f.EndsWith(FileExtension, StringComparison.Ordinal)) < HistoryLimits.HistoryMaxProjects;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Xem nhanh, không chờ khoá và không đổi gì: file lịch sử đã bị xoá ở nơi khác từ lần đọc / ghi cuối (bản
        /// <paramref name="stamp"/>, mã file <paramref name="fileId"/>) chưa. Bận hay không chắc thì false.
        /// </summary>
        internal bool DeletedElsewhere(string code, string stamp, string? fileId, DateTimeOffset seenAt, Func<ChatHistoryRecord, bool> stillHolds)
        {
            string path = PathOf(code);
            if (InspectLinks(Directory, path) != LinkState.None)
            {
                return false;
            }

            using (FileLock held = Lock(code))
            {
                if (!held.Taken)
                {
                    return false;
                }

                try
                {
                    byte[]? bytes = ReadBytes(path);
                    if (fileId == null || bytes == null || string.Equals(StampOf(bytes), stamp, StringComparison.Ordinal)
                        || !TryParseJson(bytes, out JsonValue root) || IsNewerFormat(root))
                    {
                        return false;
                    }

                    ChatHistoryRecord? record = ChatHistoryRecord.FromJson(root);
                    return record?.FileId != null && record.FileId != fileId && !stillHolds(record) && ConfirmedReplaced(code, seenAt, stillHolds);
                }
                catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
                {
                    return ConfirmedDeleted(code, seenAt, stillHolds);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Xoá lịch sử quá hạn (bản giữ lại quá <see cref="HistoryLimits.DamagedKeepDays"/> ngày), rồi bỏ file lâu không mở nhất cho
        /// còn tối đa <see cref="HistoryLimits.HistoryMaxProjects"/> file. File mà phiên này đọc chưa được thì không bỏ vì quá số lượng.
        /// </summary>
        public int Prune() => Prune(leftoversOnly: false);

        // ---- File hỏng đã báo: mỗi file hỏng chỉ báo một lần ----

        private string NoticePath => Path.Combine(Path.Combine(DataDirectory, ChatHistorySettingsFile.FolderName), NoticeFileName);

        /// <summary>Khoá nhận một file hỏng còn nằm tại chỗ: dấu vân tay nội dung; file quá cỡ (không đọc) thì theo giờ ghi.</summary>
        internal string NoticeKey(string code, string stamp) =>
            stamp == "?" ? "?" + (WrittenAt(code)?.Ticks ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture) : stamp;

        /// <summary>Đã báo cho khách về đúng file hỏng này chưa. Không đọc được mục nhớ thì coi là chưa.</summary>
        internal bool DamagedNoticeShown(string code, string key) => ReadDamagedNotices().Any(e => e.Key == code && e.Value == key);

        /// <summary>Câu báo đã hiện: nhớ lại. Ghi không được thì thôi (lần sau báo lại).</summary>
        internal void RememberDamagedNotice(string code, string key) => ChangeDamagedNotices(seen =>
        {
            seen.RemoveAll(e => e.Key == code);
            seen.Add(new KeyValuePair<string, string>(code, key));
        });

        private List<KeyValuePair<string, string>> ReadDamagedNotices()
        {
            var seen = new List<KeyValuePair<string, string>>();
            try
            {
                string path = NoticePath;
                if (File.Exists(path) && !PassesThroughLink(DataDirectory, path) && new FileInfo(path).Length <= HistoryLimits.MaxNoticeFileBytes
                    && JsonParser.TryParse(File.ReadAllText(path, Encoding.UTF8), HistoryLimits.MaxNoticeFileBytes, out JsonValue root))
                {
                    seen.AddRange(root.Properties.Where(p => IsCode(p.Key) && p.Value.AsString != null)
                        .Select(p => new KeyValuePair<string, string>(p.Key, p.Value.AsString!)));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được: báo lại.
            }

            return seen;
        }

        /// <summary>Đổi mục nhớ rồi bỏ mục của file lịch sử không còn; quá số lượng thì bỏ mục cũ nhất. Không có gì đổi thì không ghi.</summary>
        private void ChangeDamagedNotices(Action<List<KeyValuePair<string, string>>> change)
        {
            using (FileLock held = Lock(NoticeLock))
            {
                if (!held.Taken)
                {
                    return;
                }

                List<KeyValuePair<string, string>> before = ReadDamagedNotices();
                var seen = new List<KeyValuePair<string, string>>(before);
                change(seen);
                seen.RemoveAll(e => !File.Exists(PathOf(e.Key)) && InspectLinks(Directory, PathOf(e.Key)) == LinkState.None);
                seen.RemoveRange(0, Math.Max(0, seen.Count - HistoryLimits.MaxDamagedNotices));
                if (seen.SequenceEqual(before))
                {
                    return;
                }

                try
                {
                    string path = NoticePath;
                    System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    if (PassesThroughLink(DataDirectory, path))
                    {
                        return;
                    }

                    JsonValue root = JsonValue.NewObject();
                    foreach (KeyValuePair<string, string> entry in seen)
                    {
                        root.Add(entry.Key, entry.Value);
                    }

                    WriteAtomic(path, new UTF8Encoding(false).GetBytes(root.ToJson()));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Không nhớ được: lần sau báo lại.
                }
            }
        }

        /// <summary>Nút "Xoá toàn bộ": bỏ cả file nhớ và file tạm sót của nó.</summary>
        private void DeleteDamagedNotices()
        {
            try
            {
                string folder = Path.GetDirectoryName(NoticePath)!;
                if (!System.IO.Directory.Exists(folder) || PassesThroughLink(DataDirectory, folder))
                {
                    return;
                }

                int ignored = 0;
                foreach (string file in System.IO.Directory.GetFiles(folder, NoticeFileName + "*"))
                {
                    TryDelete(file, ref ignored);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Chỉ là mã băm: còn lại thì lần sau dọn.
            }
        }

        /// <summary>
        /// <paramref name="leftoversOnly"/> (đang tắt lưu lịch sử): chỉ dọn bản giữ lại và file tạm quá hạn, không đụng file
        /// <c>.json</c>.
        /// </summary>
        internal int Prune(bool leftoversOnly)
        {
            DateTimeOffset now = Now;
            int deleted = 0;
            ChangeDamagedNotices(seen => { }); // bỏ mục nhớ của file không còn
            var kept = new List<KeyValuePair<string, DateTime>>();
            foreach (string file in OwnFiles(includeTemporary: true))
            {
                if (!File.Exists(file))
                {
                    continue; // vừa bị đổi tên (cửa sổ Revit khác đang ghi)
                }

                DateTime written = File.GetLastWriteTimeUtc(file);
                TimeSpan age = now.UtcDateTime - written;
                bool temporary = file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
                bool damaged = file.EndsWith(DamagedExtension, StringComparison.OrdinalIgnoreCase);
                TimeSpan keep = damaged ? TimeSpan.FromDays(HistoryLimits.DamagedKeepDays) : HistoryLimits.KeepPeriod;
                if (leftoversOnly && !temporary && !damaged)
                {
                    continue;
                }

                // File tạm quá một ngày: xoá khi còn file đích hoặc khi nó dở dang; bản đủ mà là bản duy nhất thì giữ tới hạn thường.
                if (age > keep || (temporary && age > TimeSpan.FromDays(1)
                    && (File.Exists(file.Substring(0, file.IndexOf(FileExtension + ".", StringComparison.Ordinal) + FileExtension.Length)) || !IsUnderstood(file))))
                {
                    TryDelete(file, ref deleted);
                }
                else if (!temporary && !damaged)
                {
                    kept.Add(new KeyValuePair<string, DateTime>(file, written));
                }
            }

            foreach (KeyValuePair<string, DateTime> old in kept.OrderByDescending(p => p.Value).Skip(HistoryLimits.HistoryMaxProjects))
            {
                string code = Path.GetFileNameWithoutExtension(old.Key);
                if (_unread.Contains(code))
                {
                    continue;
                }

                using (FileLock held = Lock(code))
                {
                    // Chỉ bỏ file vừa đọc được và hiểu được: file bận, hỏng hay của bản mới hơn thì giữ.
                    if (!held.Taken || !IsUnderstood(old.Key) || !TryDelete(old.Key, ref deleted))
                    {
                        continue;
                    }

                    string copy = old.Key + DamagedExtension;
                    if (File.Exists(copy) && !PassesThroughLink(Directory, copy))
                    {
                        TryDelete(copy, ref deleted);
                    }
                }
            }

            return deleted;
        }

        private static bool IsReadable(byte[]? bytes) =>
            bytes != null && TryParseJson(bytes, out JsonValue root) && ChatHistoryRecord.FromJson(root) != null;

        private static bool IsUnderstood(string file)
        {
            try
            {
                return IsReadable(ReadBytes(file));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Cắt bản ghi cho vừa: tối đa <see cref="HistoryLimits.HistoryMaxMessages"/> tin, file tối đa <see cref="HistoryLimits.HistoryMaxFileBytes"/> byte.</summary>
        internal static ChatHistoryRecord Fit(ChatHistoryRecord record) => Fit(record, addedContent: true);

        /// <summary>
        /// <paramref name="addedContent"/> false (vd vừa gộp, khách chưa thêm gì): không bỏ cuộc nào theo cỡ file, trừ khi
        /// quá cỡ còn đọc được. Theo số cuộc thì không bao giờ.
        /// </summary>
        internal static ChatHistoryRecord Fit(ChatHistoryRecord record, bool addedContent) => Fit(record, addedContent, null);

        /// <summary><paramref name="length"/>: cỡ JSON của cả bản ghi nếu đã biết (chỉ khi không cuộc nào quá số tin).</summary>
        private static ChatHistoryRecord Fit(ChatHistoryRecord record, bool addedContent, int? length)
        {
            ChatHistoryRecord copy = record.Copy();

            // Số tin: chỉ cắt tin cũ của đúng cuộc quá dài, không kéo theo trần số cuộc hay cỡ file.
            TrimMessages(copy.Messages);
            foreach (ArchivedConversation archived in copy.Archived)
            {
                TrimMessages(archived.Messages);
            }

            if (!addedContent && (length ?? Serialize(copy).Length) <= HistoryLimits.MaxReadBytes)
            {
                return copy;
            }

            // Đợt UX 2, đợt C (U16): các cuộc đã cất, mỗi cuộc tối đa HistoryMaxMessages tin. KHÔNG cắt theo số cuộc ở đây (gộp và ghi giữ
            // hết; chỉ lúc khách gửi tin đầu của cuộc mới mới bỏ, xem DropOldestForFirstMessage). File quá cỡ thì bỏ cuộc cất cũ nhất (cuối danh sách) trước,
            // cuộc đang mở được giữ nguyên tới khi hết cuộc cất.
            if (copy.Archived.Count > 0 && (length ?? Serialize(copy).Length) > HistoryLimits.HistoryMaxFileBytes)
            {
                // Cỡ từng cuộc cất ước lượng một lần (không tuần tự hoá lại cả file mỗi lần bỏ một cuộc).
                int overheadWithoutArchived = Serialize(WithoutArchived(copy)).Length;
                long archivedTotal = overheadWithoutArchived + copy.Archived.Sum(a => (long)ArchivedSize(a));
                while (copy.Archived.Count > 0 && archivedTotal > HistoryLimits.HistoryMaxFileBytes)
                {
                    archivedTotal -= ArchivedSize(copy.Archived[copy.Archived.Count - 1]);
                    copy.Archived.RemoveAt(copy.Archived.Count - 1);
                }

                while (copy.Archived.Count > 0 && Serialize(copy).Length > HistoryLimits.HistoryMaxFileBytes)
                {
                    copy.Archived.RemoveAt(copy.Archived.Count - 1); // lưới an toàn nếu ước lượng sai
                }
            }

            // Ước lượng cỡ từng tin một lần (không tuần tự hoá lại cả file mỗi khi bỏ một tin), bỏ tin cũ nhất cho vừa.
            int overhead = Serialize(WithoutMessages(copy)).Length + 16;
            int budget = HistoryLimits.HistoryMaxFileBytes - overhead;
            var sizes = copy.Messages.Select(SizeOf).ToList();
            long total = sizes.Sum(s => (long)s);
            int drop = 0;
            while (total > budget && drop < copy.Messages.Count - 1)
            {
                total -= sizes[drop];
                drop++;
            }

            copy.Messages.RemoveRange(0, drop);

            // Còn một tin mà vẫn quá cỡ: cắt chữ (một ký tự tốn tối đa 6 byte trong JSON).
            if (total > budget && copy.Messages.Count == 1)
            {
                ChatHistoryMessage only = copy.Messages[0];
                int keep = Math.Max(0, (budget / 6) - TruncatedMark.Length - 64);
                copy.Messages[0] = new ChatHistoryMessage(only.Role, Truncate(only.Text, keep) + TruncatedMark, only.IsError, only.Time);
            }

            // Lưới an toàn nếu ước lượng sai.
            while (copy.Messages.Count > 1 && Serialize(copy).Length > HistoryLimits.HistoryMaxFileBytes)
            {
                copy.Messages.RemoveAt(0);
            }

            return copy;
        }

        private static void TrimMessages(List<ChatHistoryMessage> messages)
        {
            if (messages.Count > HistoryLimits.HistoryMaxMessages)
            {
                messages.RemoveRange(0, messages.Count - HistoryLimits.HistoryMaxMessages);
            }
        }

        internal static byte[] Serialize(ChatHistoryRecord record) => new UTF8Encoding(false).GetBytes(record.ToJson().ToJson());

        /// <summary>
        /// Có lối tắt (symlink, junction) nào trên đường từ <paramref name="root"/> tới <paramref name="full"/> (kể cả hai đầu)
        /// không. <see cref="PassesThroughLink"/>: không kiểm được thì coi là có (an toàn). Cùng cách <c>SkillFileStore.PassesThroughLink</c> của Skill vẽ.
        /// </summary>
        internal static bool PassesThroughLink(string root, string full) => InspectLinks(root, full) != LinkState.None;

        /// <summary>Như <see cref="PassesThroughLink"/> nhưng tách "đúng là lối tắt" khỏi "chưa kiểm được".</summary>
        internal static LinkState InspectLinks(string root, string full)
        {
            try
            {
                string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string current = Path.GetFullPath(full);
                while (current.Length >= fullRoot.Length)
                {
                    if ((File.Exists(current) || System.IO.Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    {
                        return LinkState.Link;
                    }

                    if (string.Equals(current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), fullRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    string? parent = Path.GetDirectoryName(current);
                    if (parent == null || parent.Length >= current.Length)
                    {
                        break;
                    }

                    current = parent;
                }

                return LinkState.None;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return LinkState.Unknown;
            }
        }

        private IEnumerable<string> OwnFiles(bool includeTemporary)
        {
            if (!System.IO.Directory.Exists(Directory) || PassesThroughLink(Directory, Directory))
            {
                return new string[0];
            }

            return System.IO.Directory.GetFiles(Directory)
                .Where(f => IsOwnFileName(Path.GetFileName(f), includeTemporary) && !PassesThroughLink(Directory, f))
                .ToList();
        }

        /// <summary>Tên file của add-in: 32 chữ số hex + ".json", bản giữ lại ".json.hong", hoặc file tạm "&lt;tên&gt;.&lt;số&gt;.tmp" của nó.</summary>
        internal static bool IsOwnFileName(string name, bool includeTemporary)
        {
            if (name.Length == 32 + FileExtension.Length && name.EndsWith(FileExtension, StringComparison.Ordinal))
            {
                return IsCode(name.Substring(0, 32));
            }

            if (name.Length == 32 + FileExtension.Length + DamagedExtension.Length && name.EndsWith(FileExtension + DamagedExtension, StringComparison.Ordinal))
            {
                return IsCode(name.Substring(0, 32));
            }

            if (includeTemporary && name.EndsWith(".tmp", StringComparison.Ordinal) && name.Length > 32 + FileExtension.Length)
            {
                return IsCode(name.Substring(0, 32)) && name.Substring(32, FileExtension.Length) == FileExtension;
            }

            return false;
        }

        private static bool IsCode(string code) =>
            code.Length == 32 && code.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        private static void CheckCode(string code)
        {
            if (code == null || !IsCode(code))
            {
                throw new ArgumentException("Mã lịch sử không hợp lệ.", nameof(code));
            }
        }

        private static ChatHistoryRecord WithoutMessages(ChatHistoryRecord record)
        {
            ChatHistoryRecord copy = record.Copy();
            copy.Messages.Clear();
            return copy;
        }

        private static ChatHistoryRecord WithoutArchived(ChatHistoryRecord record)
        {
            ChatHistoryRecord copy = record.Copy();
            copy.Archived.Clear();
            return copy;
        }

        private static int ArchivedSize(ArchivedConversation conversation)
        {
            var one = new ChatHistoryRecord();
            one.Archived.Add(conversation);
            return Serialize(one).Length - Serialize(new ChatHistoryRecord()).Length + 1;
        }

        private static int SizeOf(ChatHistoryMessage message)
        {
            var one = new ChatHistoryRecord();
            one.Messages.Add(message);
            return Serialize(one).Length - Serialize(new ChatHistoryRecord()).Length + 1;
        }

        private static string Truncate(string text, int keep)
        {
            if (text.Length <= keep)
            {
                return text;
            }

            // Không cắt giữa một cặp surrogate.
            if (keep > 0 && char.IsHighSurrogate(text[keep - 1]))
            {
                keep--;
            }

            return text.Substring(0, keep);
        }

        /// <summary>
        /// Ghi ra file tạm rồi đổi tên. Thay file hụt giữa chừng mà file đích mất thì đưa bản tạm vào; vẫn không được thì để nguyên
        /// bản tạm (bản duy nhất), lần đọc sau lấy lại.
        /// </summary>
        private void WriteAtomic(string path, byte[] bytes)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            bool existed = File.Exists(path);
            bool complete = false;
            try
            {
                File.WriteAllBytes(temporary, bytes);
                complete = true;
                if (File.Exists(path))
                {
                    Replace(temporary, path);
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && complete && existed && !File.Exists(path))
            {
                File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary) && (!complete || File.Exists(path)))
                {
                    int ignored = 0;
                    TryDelete(temporary, ref ignored);
                }
            }
        }

        /// <summary>Khoá theo từng file lịch sử, giữa các cửa sổ Revit. Không lấy được ngay thì coi là bận.</summary>
        private FileLock Lock(string code) => new FileLock(LockName(code));

        internal string LockName(string code)
        {
            byte[] folder = Encoding.UTF8.GetBytes(Path.GetFullPath(Directory).ToUpperInvariant());
            return "AIchatREVIT-history-" + StampOf(folder).Replace(':', '-') + "-" + code;
        }

        private sealed class FileLock : IDisposable
        {
            private readonly Mutex _mutex;

            public FileLock(string name)
            {
                _mutex = new Mutex(false, name);
                try
                {
                    Taken = _mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    Taken = true; // cửa sổ Revit giữ khoá đã tắt ngang: khoá thuộc về mình
                }
            }

            public bool Taken { get; }

            public void Dispose()
            {
                if (Taken)
                {
                    _mutex.ReleaseMutex();
                }

                _mutex.Dispose();
            }
        }

        private bool TryDelete(string file, ref int deleted)
        {
            try
            {
                DeleteFile(file);
                deleted++;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Đang bị giữ: lần sau dọn.
                return false;
            }
        }
    }

    /// <summary>Kết quả <see cref="ChatHistoryStore.Commit"/>.</summary>
    internal readonly struct HistoryCommit
    {
        public HistoryCommit(bool changed, bool created, string stamp, string? fileId = null)
        {
            FileId = fileId;
            Changed = changed;
            Created = created;
            Stamp = stamp;
        }

        /// <summary>File đã khác bản đã đọc: chưa ghi gì.</summary>
        public bool Changed { get; }

        public bool Created { get; }

        public string Stamp { get; }

        /// <summary>Mã file vừa ghi (<see cref="ChatHistoryRecord.FileId"/>); null khi không ghi.</summary>
        public string? FileId { get; }
    }

    /// <summary>Kết quả <see cref="ChatHistoryStore.RemoveConversation"/>.</summary>
    internal readonly struct HistoryRemoval
    {
        public HistoryRemoval(bool newer, string before, string after)
        {
            Newer = newer;
            Before = before;
            After = after;
        }

        /// <summary>File do bản add-in mới hơn ghi: không đụng gì.</summary>
        public bool Newer { get; }

        /// <summary>Dấu vân tay nội dung trước và sau khi bỏ.</summary>
        public string Before { get; }

        public string After { get; }
    }

    /// <summary>Chưa xoá được (hết) lịch sử: đang bận, hoặc là lối tắt.</summary>
    public sealed class HistoryDeleteException : IOException
    {
        public HistoryDeleteException(bool linked, ISet<string>? remaining)
            : base(linked ? "Lịch sử là lối tắt (symlink / junction): chưa xoá." : "Chưa xoá hết lịch sử.")
        {
            Linked = linked;
            Remaining = remaining;
        }

        public bool Linked { get; }

        /// <summary>Xoá một cuộc: file lịch sử chính hỏng, không đọc ra cuộc nào (không phải đang bận).</summary>
        internal bool Damaged { get; set; }

        /// <summary>Mã các dự án còn file (<see cref="ChatHistoryStore.DeleteAll"/>); null: không xoá được gì cả.</summary>
        internal ISet<string>? Remaining { get; }
    }

    /// <summary>Kết quả kiểm lối tắt trên đường tới một file.</summary>
    internal enum LinkState
    {
        None,
        Link,
        Unknown,
    }
}
