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

        /// <summary>File hỏng, sai định dạng, quá lớn hoặc nằm sau lối tắt: bỏ qua, báo một dòng; lần lưu sau ghi đè.</summary>
        Unreadable,

        /// <summary>Không mở quá <see cref="HistoryLimits.HistoryKeepDays"/> ngày: đã xoá.</summary>
        Expired,

        /// <summary>Cùng đường dẫn nhưng mã tạo file khác (file khác chép đè lên chỗ cũ): bắt đầu lịch sử mới.</summary>
        OtherFile,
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
    /// Mọi hàm ném <see cref="IOException"/> / <see cref="UnauthorizedAccessException"/> khi ổ đĩa lỗi; nơi gọi bắt và báo.
    /// </remarks>
    public sealed class ChatHistoryStore
    {
        public const string FolderName = "history";
        public const string FileExtension = ".json";

        private const string TruncatedMark = "\n\n[…]";

        private readonly Func<DateTimeOffset> _clock;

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

        /// <summary>
        /// Đọc lịch sử. <paramref name="creationGuid"/>: mã tạo file của tài liệu đang mở; khác mã đã lưu thì là file khác
        /// (<see cref="HistoryLoadStatus.OtherFile"/>). Lịch sử quá hạn thì xoá và báo <see cref="HistoryLoadStatus.Expired"/>.
        /// </summary>
        public HistoryLoadResult Load(string code, string? creationGuid)
        {
            string path = PathOf(code);
            if (PassesThroughLink(Directory, path))
            {
                return new HistoryLoadResult(HistoryLoadStatus.Unreadable);
            }

            if (!File.Exists(path))
            {
                return new HistoryLoadResult(HistoryLoadStatus.NotFound);
            }

            ChatHistoryRecord? record = null;
            try
            {
                var info = new FileInfo(path);
                if (info.Length <= HistoryLimits.MaxReadBytes)
                {
                    string text = File.ReadAllText(path, Encoding.UTF8);
                    if (JsonParser.TryParse(text, (int)HistoryLimits.MaxReadBytes, out JsonValue root))
                    {
                        record = ChatHistoryRecord.FromJson(root);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is DecoderFallbackException)
            {
                record = null;
            }

            if (record == null)
            {
                return new HistoryLoadResult(HistoryLoadStatus.Unreadable);
            }

            if (Now - record.LastOpened > HistoryLimits.KeepPeriod)
            {
                Delete(code);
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

        /// <summary>Xoá lịch sử của một file dự án (không có thì thôi).</summary>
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

        /// <summary>Xoá toàn bộ lịch sử trên máy này. Chỉ xoá file <c>&lt;mã&gt;.json</c> và file tạm của add-in, không đi qua lối tắt.</summary>
        public int DeleteAll()
        {
            int deleted = 0;
            foreach (string file in OwnFiles(includeTemporary: true))
            {
                File.Delete(file);
                deleted++;
            }

            return deleted;
        }

        /// <summary>Xoá lịch sử quá hạn, rồi bỏ file lâu không mở nhất cho còn tối đa <see cref="HistoryLimits.HistoryMaxProjects"/> file.</summary>
        public int Prune()
        {
            DateTimeOffset now = Now;
            int deleted = 0;
            var kept = new List<KeyValuePair<string, DateTime>>();
            foreach (string file in OwnFiles(includeTemporary: true))
            {
                DateTime written = File.GetLastWriteTimeUtc(file);
                bool temporary = file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
                if (now.UtcDateTime - written > HistoryLimits.KeepPeriod || (temporary && now.UtcDateTime - written > TimeSpan.FromDays(1)))
                {
                    TryDelete(file, ref deleted);
                }
                else if (!temporary)
                {
                    kept.Add(new KeyValuePair<string, DateTime>(file, written));
                }
            }

            foreach (KeyValuePair<string, DateTime> old in kept.OrderByDescending(p => p.Value).Skip(HistoryLimits.HistoryMaxProjects))
            {
                TryDelete(old.Key, ref deleted);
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
        /// không. Không kiểm được thì coi là có (an toàn). Cùng cách <c>SkillFileStore.PassesThroughLink</c> của Skill vẽ.
        /// </summary>
        internal static bool PassesThroughLink(string root, string full)
        {
            try
            {
                string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string current = Path.GetFullPath(full);
                while (current.Length >= fullRoot.Length)
                {
                    if ((File.Exists(current) || System.IO.Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    {
                        return true;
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

                return false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return true;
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

        /// <summary>Tên file của add-in: 32 chữ số hex + ".json", hoặc file tạm "&lt;tên&gt;.&lt;số&gt;.tmp" của nó.</summary>
        internal static bool IsOwnFileName(string name, bool includeTemporary)
        {
            if (name.Length == 32 + FileExtension.Length && name.EndsWith(FileExtension, StringComparison.Ordinal))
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
                    catch (IOException) when (attempt < HistoryLimits.WriteAttempts)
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

        private static void TryDelete(string file, ref int deleted)
        {
            try
            {
                File.Delete(file);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Đang bị giữ: lần sau dọn.
            }
        }
    }
}
