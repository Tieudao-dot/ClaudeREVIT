using System;
using System.IO;
using System.Text;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.History
{
    /// <summary>Công tắc "Lưu lịch sử trò chuyện" (điểm Đ1: mặc định bật, tắt được).</summary>
    public interface IChatHistorySettings
    {
        bool Enabled { get; }

        /// <summary>Đổi công tắc. Không lưu được thì vẫn đổi trong phiên này và ném lỗi để nơi gọi báo.</summary>
        void SetEnabled(bool enabled);
    }

    /// <summary>Nhớ trong bộ nhớ (test).</summary>
    public sealed class MemoryChatHistorySettings : IChatHistorySettings
    {
        public MemoryChatHistorySettings(bool enabled = HistoryLimits.HistoryEnabledByDefault)
        {
            Enabled = enabled;
        }

        public bool Enabled { get; private set; }

        public void SetEnabled(bool enabled) => Enabled = enabled;
    }

    /// <summary>
    /// File <c>%LocalAppData%\AIchatREVIT\settings\chat-history.json</c>: <c>{"enabled":true}</c>. Không có hoặc hỏng thì theo
    /// <see cref="HistoryLimits.HistoryEnabledByDefault"/>. Ghi ra file tạm rồi đổi tên; thư mục là lối tắt thì không ghi.
    /// </summary>
    public sealed class ChatHistorySettingsFile : IChatHistorySettings
    {
        public const string FolderName = "settings";
        public const string FileName = "chat-history.json";

        private bool? _enabled;

        public ChatHistorySettingsFile(string addinDataDirectory)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            DataDirectory = addinDataDirectory;
            Path = System.IO.Path.Combine(System.IO.Path.Combine(addinDataDirectory, FolderName), FileName);
        }

        public string DataDirectory { get; }

        public string Path { get; }

        public bool Enabled => _enabled ?? (_enabled = Read()).Value;

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            string folder = System.IO.Path.GetDirectoryName(Path)!;
            Directory.CreateDirectory(folder);
            if (ChatHistoryStore.PassesThroughLink(DataDirectory, Path))
            {
                throw new IOException("Thư mục cài đặt là lối tắt (symlink / junction): không ghi.");
            }

            string temporary = Path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonValue.NewObject().Add("enabled", enabled).ToJson(), new UTF8Encoding(false));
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

        private bool Read()
        {
            try
            {
                // Đo cỡ file trước khi đọc: file cài đặt bị thay bằng file rất lớn thì không nạp cả file vào bộ nhớ (bước test N7).
                if (File.Exists(Path) && !ChatHistoryStore.PassesThroughLink(DataDirectory, Path)
                    && new FileInfo(Path).Length <= HistoryLimits.MaxSettingsChars * 4L
                    && JsonParser.TryParse(File.ReadAllText(Path, Encoding.UTF8), HistoryLimits.MaxSettingsChars, out JsonValue root)
                    && root["enabled"].AsBoolean is bool value)
                {
                    return value;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được: theo mặc định.
            }

            return HistoryLimits.HistoryEnabledByDefault;
        }
    }
}
