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
        /// <c>&lt;mã&gt;.json.hong</c>, nên lần lưu sau không đè lên nó.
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
    }

    /// <summary>Kết quả <see cref="ChatHistoryStore.Load"/>.</summary>
    public sealed class HistoryLoadResult
    {
        public HistoryLoadResult(HistoryLoadStatus status, ChatHistoryRecord? record = null)
        {
            Status = status;
            Record = record;
        }

        public HistoryLoadStatus Status { get; }

        public ChatHistoryRecord? Record { get; }
    }

    /// <summary>
    /// Thư mục lịch sử trò chuyện <c>%LocalAppData%\AIchatREVIT\history\</c>: mỗi file dự án một file <c>&lt;mã&gt;.json</c>
    /// (<see cref="ProjectIdentity.HistoryCode"/>). Nằm trong hồ sơ Windows của người dùng, không gửi đi đâu, không mã hoá (điểm Đ1).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Ghi ra file tạm cạnh file đích rồi đổi tên: không để lại file dở; hai cửa sổ Revit cùng ghi một file thì bản ghi sau
    /// thắng.</item>
    /// <item>Không đọc, ghi hay xoá qua lối tắt (symlink, junction): thư mục <c>history\</c> hay file trong đó là lối tắt thì bỏ qua
    /// (cùng cách <c>SkillFileStore.PassesThroughLink</c> của Skill vẽ).</item>
    /// <item>Giữ tối đa <see cref="HistoryLimits.HistoryMaxMessages"/> tin, file tối đa <see cref="HistoryLimits.HistoryMaxFileBytes"/>
    /// byte (bỏ tin cũ nhất), tối đa <see cref="HistoryLimits.HistoryMaxProjects"/> file (bỏ file lâu không mở nhất), xoá file
    /// không mở quá <see cref="HistoryLimits.HistoryKeepDays"/> ngày.</item>
    /// </list>
    /// Lớp này không tự quyết có được ghi đè hay không: chỗ chặn "chưa đọc được thì không ghi, không xoá" nằm ở một nơi,
    /// <c>ChatHistoryController.Save</c>.
    /// Mọi hàm ném <see cref="IOException"/> / <see cref="UnauthorizedAccessException"/> khi ổ đĩa lỗi; nơi gọi bắt và báo.
    /// </remarks>
    public sealed class ChatHistoryStore
    {
        public const string FolderName = "history";
        public const string FileExtension = ".json";

        /// <summary>Đuôi thêm sau <c>&lt;mã&gt;.json</c> của bản giữ lại file hỏng.</summary>
        public const string DamagedExtension = ".hong";

        private const string TruncatedMark = "\n\n[…]";

        private readonly Func<DateTimeOffset> _clock;

        /// <summary>Các mã mà lần đọc gần nhất không được (bận, lối tắt): <see cref="Prune"/> không bỏ vì quá số lượng.</summary>
        private readonly HashSet<string> _unread = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Nghỉ giữa hai lần thử đọc (test thay để nhả file đúng lúc, không phải đo giờ).</summary>
        internal Action<TimeSpan> Pause { get; set; } = Thread.Sleep;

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
            if (result.Status == HistoryLoadStatus.Busy || result.Status == HistoryLoadStatus.Linked)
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
            ChatHistoryRecord? record = null;
            for (int attempt = 1; ; attempt++)
            {
                LinkState link = InspectLinks(Directory, path);
                if (link == LinkState.Link)
                {
                    return new HistoryLoadResult(HistoryLoadStatus.Linked);
                }

                if (link == LinkState.None)
                {
                    try
                    {
                        // Không dùng File.Exists: nó trả "không có" cả khi bị từ chối quyền.
                        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                        {
                            if (stream.Length <= HistoryLimits.MaxReadBytes)
                            {
                                using (var reader = new StreamReader(stream, Encoding.UTF8))
                                {
                                    if (JsonParser.TryParse(reader.ReadToEnd(), (int)HistoryLimits.MaxReadBytes, out JsonValue root))
                                    {
                                        record = ChatHistoryRecord.FromJson(root);
                                    }
                                }
                            }
                        }

                        break;
                    }
                    catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
                    {
                        return new HistoryLoadResult(HistoryLoadStatus.NotFound);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        // Đang bận: thử lại.
                    }
                }

                if (attempt >= HistoryLimits.ReadAttempts)
                {
                    return new HistoryLoadResult(HistoryLoadStatus.Busy);
                }

                Pause(HistoryLimits.ReadRetryDelay);
            }

            if (record == null)
            {
                return new HistoryLoadResult(KeepDamaged(code) ? HistoryLoadStatus.Unreadable : HistoryLoadStatus.Busy);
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
                }

                return new HistoryLoadResult(HistoryLoadStatus.Expired);
            }

            if (record.CreationGuid != null && creationGuid != null
                && !string.Equals(record.CreationGuid, creationGuid, StringComparison.OrdinalIgnoreCase))
            {
                return new HistoryLoadResult(HistoryLoadStatus.OtherFile);
            }

            return new HistoryLoadResult(HistoryLoadStatus.Loaded, record);
        }

        /// <summary>
        /// Ghi lịch sử (cắt bớt cho vừa giới hạn, đóng dấu <see cref="ChatHistoryRecord.LastOpened"/> là lúc ghi). Không còn tin
        /// nào thì xoá file. Trả về true nếu vừa tạo file mới (nơi gọi dọn
        /// bớt file cũ bằng <see cref="Prune"/>).
        /// </summary>
        public bool Save(string code, ChatHistoryRecord record)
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

            // Lần ghi là lần dùng: thời hạn giữ (HistoryKeepDays) tính từ lần ghi cuối.
            ChatHistoryRecord fitted = Fit(record);
            fitted.LastOpened = Now;
            byte[] bytes = Serialize(fitted);
            System.IO.Directory.CreateDirectory(Directory);
            if (PassesThroughLink(Directory, path))
            {
                throw new IOException("Thư mục lịch sử là lối tắt (symlink / junction): không ghi.");
            }

            bool created = !File.Exists(path);
            WriteAtomic(path, bytes);
            return created;
        }

        /// <summary>
        /// Đổi tên file hỏng thành <c>&lt;mã&gt;.json.hong</c> (mỗi file dự án một bản, bản mới đè bản cũ). False nếu chưa đổi được.
        /// </summary>
        private bool KeepDamaged(string code)
        {
            string path = PathOf(code);
            string kept = DamagedPathOf(code);
            if (InspectLinks(Directory, path) != LinkState.None || InspectLinks(Directory, kept) != LinkState.None)
            {
                return false;
            }

            try
            {
                if (File.Exists(kept))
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

            return true;
        }

        /// <summary>Xoá file <c>&lt;mã&gt;.json</c> (không có thì thôi). Không đụng bản giữ lại của file hỏng.</summary>
        public void Delete(string code)
        {
            string path = PathOf(code);
            if (PassesThroughLink(Directory, path))
            {
                return;
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// Khách bấm "Xoá lịch sử của file này": xoá file lịch sử, bản giữ lại và file tạm của đúng file dự án đó. Xoá không hết
        /// thì ném <see cref="IOException"/>.
        /// </summary>
        public void DeleteProject(string code)
        {
            string path = PathOf(code);
            bool failed = InspectLinks(Directory, path) == LinkState.Unknown;
            foreach (string file in OwnFiles(includeTemporary: true))
            {
                if (Path.GetFileName(file).StartsWith(code, StringComparison.Ordinal))
                {
                    int ignored = 0;
                    failed |= !TryDelete(file, ref ignored);
                }
            }

            if (failed)
            {
                throw new IOException("Chưa xoá hết lịch sử của file dự án.");
            }
        }

        /// <summary>
        /// Xoá toàn bộ lịch sử trên máy này. Chỉ xoá file của add-in (lịch sử, bản giữ lại, file tạm), không đi qua lối tắt. Thử hết
        /// mọi file rồi mới ném <see cref="IOException"/> nếu còn sót.
        /// </summary>
        public int DeleteAll()
        {
            int deleted = 0;
            bool failed = InspectLinks(Directory, Directory) == LinkState.Unknown;
            foreach (string file in OwnFiles(includeTemporary: true))
            {
                failed |= !TryDelete(file, ref deleted);
            }

            if (failed)
            {
                throw new IOException("Chưa xoá hết lịch sử.");
            }

            return deleted;
        }

        /// <summary>
        /// Xoá lịch sử quá hạn (bản giữ lại quá <see cref="HistoryLimits.DamagedKeepDays"/> ngày), rồi bỏ file lâu không mở nhất cho
        /// còn tối đa <see cref="HistoryLimits.HistoryMaxProjects"/> file. File mà phiên này đọc chưa được thì không bỏ vì quá số lượng.
        /// </summary>
        public int Prune()
        {
            DateTimeOffset now = Now;
            int deleted = 0;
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
                if (age > keep || (temporary && age > TimeSpan.FromDays(1)))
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
                if (_unread.Contains(Path.GetFileNameWithoutExtension(old.Key)))
                {
                    continue;
                }

                TryDelete(old.Key, ref deleted);
                string copy = old.Key + DamagedExtension;
                if (File.Exists(copy) && !PassesThroughLink(Directory, copy))
                {
                    TryDelete(copy, ref deleted);
                }
            }

            return deleted;
        }

        /// <summary>Cắt bản ghi cho vừa: tối đa <see cref="HistoryLimits.HistoryMaxMessages"/> tin, file tối đa <see cref="HistoryLimits.HistoryMaxFileBytes"/> byte.</summary>
        internal static ChatHistoryRecord Fit(ChatHistoryRecord record)
        {
            ChatHistoryRecord copy = record.Copy();
            if (copy.Messages.Count > HistoryLimits.HistoryMaxMessages)
            {
                copy.Messages.RemoveRange(0, copy.Messages.Count - HistoryLimits.HistoryMaxMessages);
            }

            // Đợt UX 2, đợt C (U16): các cuộc đã cất. Tối đa MaxConversationsPerFile cuộc kể cả cuộc đang mở, mỗi cuộc tối đa HistoryMaxMessages tin;
            // file quá cỡ thì bỏ cuộc cất cũ nhất (cuối danh sách) trước, cuộc đang mở được giữ nguyên tới khi hết cuộc cất.
            if (copy.Archived.Count > HistoryLimits.MaxConversationsPerFile - 1)
            {
                copy.Archived.RemoveRange(HistoryLimits.MaxConversationsPerFile - 1, copy.Archived.Count - (HistoryLimits.MaxConversationsPerFile - 1));
            }

            foreach (ArchivedConversation archived in copy.Archived)
            {
                if (archived.Messages.Count > HistoryLimits.HistoryMaxMessages)
                {
                    archived.Messages.RemoveRange(0, archived.Messages.Count - HistoryLimits.HistoryMaxMessages);
                }
            }

            if (copy.Archived.Count > 0 && Serialize(copy).Length > HistoryLimits.HistoryMaxFileBytes)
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

        private static void WriteAtomic(string path, byte[] bytes)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(path))
                        {
                            File.Replace(temporary, path, null);
                        }
                        else
                        {
                            File.Move(temporary, path);
                        }

                        return;
                    }
                    catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < HistoryLimits.WriteAttempts)
                    {
                        // File đang bị giữ (cửa sổ Revit khác vừa ghi, trình diệt virus đang quét): thử lại.
                        Thread.Sleep(HistoryLimits.WriteRetryDelay);
                    }
                }
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }

        private static bool TryDelete(string file, ref int deleted)
        {
            try
            {
                File.Delete(file);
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

    /// <summary>Kết quả kiểm lối tắt trên đường tới một file.</summary>
    internal enum LinkState
    {
        None,
        Link,
        Unknown,
    }
}
