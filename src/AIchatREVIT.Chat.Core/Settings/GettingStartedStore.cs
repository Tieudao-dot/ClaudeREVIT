using System;
using System.IO;
using System.Text;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.Settings
{
    /// <summary>Thẻ "Bắt đầu" (đợt UX 2, đợt B, U9) ở trạng thái nào.</summary>
    public enum GettingStartedState
    {
        /// <summary>Chưa từng thấy máy cần thiết lập (hoặc khách đã dùng được từ trước): không hiện thẻ.</summary>
        Unknown,

        /// <summary>Đã thấy máy cần cài hoặc đăng nhập Claude, chưa xong cả ba bước: hiện thẻ.</summary>
        Pending,

        /// <summary>Đã xong (gửi được một lượt) hoặc khách bấm "Để sau": không hiện nữa.</summary>
        Done,
    }

    /// <summary>Nơi nhớ trạng thái thẻ "Bắt đầu" qua các lần mở Revit.</summary>
    public interface IGettingStartedStore
    {
        /// <summary>Đọc trạng thái; không có file hay file hỏng thì <see cref="GettingStartedState.Unknown"/>. Không ném lỗi.</summary>
        GettingStartedState Load();

        /// <summary>Ghi trạng thái; không ghi được thì ném <see cref="IOException"/> hoặc <see cref="UnauthorizedAccessException"/>.</summary>
        void Save(GettingStartedState state);
    }

    /// <summary>Nhớ trong bộ nhớ (test).</summary>
    public sealed class MemoryGettingStartedStore : IGettingStartedStore
    {
        public MemoryGettingStartedStore(GettingStartedState initial = GettingStartedState.Unknown)
        {
            Current = initial;
        }

        public GettingStartedState Current { get; private set; }

        public bool FailOnSave { get; set; }

        public GettingStartedState Load() => Current;

        public void Save(GettingStartedState state)
        {
            if (FailOnSave)
            {
                throw new IOException("Không ghi được.");
            }

            Current = state;
        }
    }

    /// <summary>
    /// File <c>%LocalAppData%\AIchatREVIT\settings\getting-started.json</c>: <c>{"state":"pending"}</c> hoặc <c>{"state":"done"}</c>. Chỉ một trường; không có tài
    /// khoản, tên file hay dữ liệu dự án. Ghi qua file tạm; thư mục là lối tắt (symlink / junction) thì không đọc, không ghi.
    /// </summary>
    public sealed class GettingStartedFile : IGettingStartedStore
    {
        public const string FileName = "getting-started.json";

        public const int MaxChars = 256;

        public GettingStartedFile(string addinDataDirectory)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            DataDirectory = addinDataDirectory;
            Path = System.IO.Path.Combine(System.IO.Path.Combine(addinDataDirectory, ChatHistorySettingsFile.FolderName), FileName);
        }

        public string DataDirectory { get; }

        public string Path { get; }

        public GettingStartedState Load()
        {
            try
            {
                if (File.Exists(Path) && !ChatHistoryStore.PassesThroughLink(DataDirectory, Path)
                    && new FileInfo(Path).Length <= MaxChars * 4L
                    && JsonParser.TryParse(File.ReadAllText(Path, Encoding.UTF8), MaxChars, out JsonValue root)
                    && root.Kind == JsonKind.Object)
                {
                    switch (root["state"].AsString)
                    {
                        case "pending":
                            return GettingStartedState.Pending;
                        case "done":
                            return GettingStartedState.Done;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được: coi như chưa biết.
            }

            return GettingStartedState.Unknown;
        }

        public void Save(GettingStartedState state)
        {
            string folder = System.IO.Path.GetDirectoryName(Path)!;
            Directory.CreateDirectory(folder);
            if (ChatHistoryStore.PassesThroughLink(DataDirectory, Path))
            {
                throw new IOException("Thư mục cài đặt là lối tắt (symlink / junction): không ghi.");
            }

            JsonValue json = JsonValue.NewObject();
            json.Add("state", state == GettingStartedState.Pending ? "pending" : state == GettingStartedState.Done ? "done" : "unknown");
            string temporary = Path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                File.WriteAllText(temporary, json.ToJson(), new UTF8Encoding(false));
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
}
