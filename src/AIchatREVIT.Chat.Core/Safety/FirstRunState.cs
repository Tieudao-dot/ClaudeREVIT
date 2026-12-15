using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Một bước của màn hình lần chạy đầu. Màn hình là một DANH SÁCH bước làm lần lượt: giai đoạn 4 có một bước ("dữ liệu và
    /// an toàn"); phần quản lý thiết bị sau này thêm bước kích hoạt vào danh sách (lớp con riêng nếu cần ô nhập, kèm mẫu hiển
    /// thị riêng trong FirstRunPanel) mà không phải viết lại màn hình.
    /// </summary>
    public class FirstRunStep
    {
        public FirstRunStep(string id, int version, string title, IReadOnlyList<string> paragraphs, string acceptText, string? acceptToolTip = null, string? footer = null)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Cần mã bước.", nameof(id));
            }

            if (version < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(version));
            }

            Id = id;
            Version = version;
            Title = title ?? string.Empty;
            Paragraphs = paragraphs ?? new string[0];
            AcceptText = acceptText ?? string.Empty;
            AcceptToolTip = acceptToolTip ?? acceptText ?? string.Empty;
            Footer = footer ?? string.Empty;
        }

        /// <summary>Mã cố định, ghi trong file cài đặt.</summary>
        public string Id { get; }

        /// <summary>Phiên bản lời văn: người dùng đã đồng ý bản cũ hơn thì được hỏi lại.</summary>
        public int Version { get; }

        public string Title { get; }

        public IReadOnlyList<string> Paragraphs { get; }

        public string AcceptText { get; }

        public string AcceptToolTip { get; }

        /// <summary>Câu nhắc dưới dải nút (rỗng: không có).</summary>
        public string Footer { get; }
    }

    /// <summary>Nơi nhớ các bước người dùng đã đồng ý (mã bước → phiên bản).</summary>
    public interface IFirstRunStore
    {
        IReadOnlyDictionary<string, int> Load();

        void Save(IReadOnlyDictionary<string, int> accepted);
    }

    /// <summary>Nhớ trong bộ nhớ (test, hoặc khi không có thư mục cài đặt).</summary>
    public sealed class MemoryFirstRunStore : IFirstRunStore
    {
        private Dictionary<string, int> _accepted = new Dictionary<string, int>(StringComparer.Ordinal);

        public int Saves { get; private set; }

        public bool FailSaves { get; set; }

        public IReadOnlyDictionary<string, int> Load() => new Dictionary<string, int>(_accepted, StringComparer.Ordinal);

        public void Save(IReadOnlyDictionary<string, int> accepted)
        {
            if (FailSaves)
            {
                throw new IOException("Không ghi được (test).");
            }

            Saves++;
            _accepted = accepted.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// File cài đặt của add-in theo người dùng Windows (không dùng registry): <c>%LocalAppData%\AIchatREVIT\settings\first-run.json</c>
    /// trên máy thật. Nội dung: <c>{"accepted":{"&lt;mã bước&gt;":{"version":1,"at":"…"}}}</c>. File hỏng hoặc không đọc được
    /// thì coi như chưa đồng ý gì (hỏi lại, an toàn). Ghi ra file tạm rồi đổi tên để không để lại file dở.
    /// </summary>
    public sealed class FirstRunFileStore : IFirstRunStore
    {
        public const string FolderName = "settings";
        public const string FileName = "first-run.json";

        /// <summary>File nhỏ: đọc tối đa ngần này ký tự, lớn hơn coi là hỏng (số kỹ thuật).</summary>
        private const int MaxFileChars = 64 * 1024;

        public FirstRunFileStore(string addinDataDirectory, string fileName = FileName)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            Path = System.IO.Path.Combine(System.IO.Path.Combine(addinDataDirectory, FolderName), fileName);
        }

        public string Path { get; }

        public IReadOnlyDictionary<string, int> Load()
        {
            var accepted = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(Path))
                {
                    return accepted;
                }

                string text = File.ReadAllText(Path, Encoding.UTF8);
                if (!JsonParser.TryParse(text, MaxFileChars, out JsonValue root))
                {
                    return accepted;
                }

                foreach (KeyValuePair<string, JsonValue> step in root["accepted"].Properties)
                {
                    long? version = step.Value["version"].AsInt64;
                    if (version.HasValue && version.Value >= 1 && version.Value <= int.MaxValue)
                    {
                        accepted[step.Key] = (int)version.Value;
                    }
                }
            }
            catch (Exception)
            {
                // Không đọc được: coi như chưa đồng ý gì.
                accepted.Clear();
            }

            return accepted;
        }

        public void Save(IReadOnlyDictionary<string, int> accepted)
        {
            JsonValue steps = JsonValue.NewObject();
            string now = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
            foreach (KeyValuePair<string, int> pair in accepted.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                steps.Add(pair.Key, JsonValue.NewObject().Add("version", pair.Value).Add("at", now));
            }

            string json = JsonValue.NewObject().Add("accepted", steps).ToJson();
            string folder = System.IO.Path.GetDirectoryName(Path)!;
            Directory.CreateDirectory(folder);
            string temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (File.Exists(Path))
                {
                    File.Replace(temporary, Path, null);
                }
                else
                {
                    File.Move(temporary, Path);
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
    }

    /// <summary>
    /// Trạng thái màn hình lần chạy đầu: bước nào người dùng chưa đồng ý (ở đúng phiên bản lời văn hiện tại). Chưa xong thì
    /// khung chat không gửi được tin (<see cref="GuardedChatBackend"/>). Dùng trên luồng giao diện.
    /// </summary>
    public sealed class FirstRunState
    {
        private readonly IFirstRunStore _store;
        private readonly Dictionary<string, int> _accepted;
        private readonly object _sync = new object();

        public FirstRunState(IEnumerable<FirstRunStep> steps, IFirstRunStore store)
        {
            Steps = (steps ?? throw new ArgumentNullException(nameof(steps))).ToList();
            if (Steps.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != Steps.Count)
            {
                throw new ArgumentException("Mã bước bị trùng.", nameof(steps));
            }

            _store = store ?? throw new ArgumentNullException(nameof(store));
            IReadOnlyDictionary<string, int> loaded;
            try
            {
                loaded = _store.Load();
            }
            catch (Exception)
            {
                loaded = new Dictionary<string, int>();
            }

            _accepted = loaded.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        }

        public IReadOnlyList<FirstRunStep> Steps { get; }

        /// <summary>Bước đầu tiên chưa đồng ý (ở phiên bản hiện tại), hoặc null nếu xong hết.</summary>
        public FirstRunStep? Current => Steps.FirstOrDefault(s => !IsAccepted(s));

        public bool IsComplete => Current == null;

        /// <summary>Lần lưu gần nhất lỗi (vẫn dùng được trong phiên này, lần sau hỏi lại).</summary>
        public bool LastSaveFailed { get; private set; }

        public event EventHandler? Changed;

        /// <summary>
        /// Đã đồng ý ĐÚNG phiên bản lời văn đang hiện. Phiên bản ghi trong file lớn hơn bản hiện tại (file bị sửa tay, hoặc cài
        /// lại bản add-in cũ hơn với lời văn khác) cũng hỏi lại: nghiêng về hỏi lại khi không chắc (bước test giai đoạn 4).
        /// </summary>
        public bool IsAccepted(FirstRunStep step) => step != null && IsAccepted(step.Id, step.Version);

        /// <summary>
        /// Như trên, theo mã và phiên bản bước; gọi được từ luồng nền (quản lý thiết bị hỏi "khách đã đồng ý gửi dữ liệu chưa"
        /// trước mỗi lần tự hỏi máy chủ).
        /// </summary>
        public bool IsAccepted(string stepId, int version)
        {
            lock (_sync)
            {
                return stepId != null && _accepted.TryGetValue(stepId, out int accepted) && accepted == version;
            }
        }

        /// <summary>Người dùng đồng ý một bước. Chỉ nhận đúng bước đang hiện (không nhảy cóc).</summary>
        public void Accept(FirstRunStep step)
        {
            if (step == null || !ReferenceEquals(step, Current))
            {
                return;
            }

            Dictionary<string, int> snapshot;
            lock (_sync)
            {
                _accepted[step.Id] = step.Version;
                snapshot = new Dictionary<string, int>(_accepted, StringComparer.Ordinal);
            }

            try
            {
                _store.Save(snapshot);
                LastSaveFailed = false;
            }
            catch (Exception)
            {
                LastSaveFailed = true;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
