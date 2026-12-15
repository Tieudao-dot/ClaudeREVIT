using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.Settings
{
    /// <summary>Nơi nhớ "Câu của tôi" (đợt UX 2, đợt B, U10) qua các lần mở Revit.</summary>
    public interface ISavedPromptsStore
    {
        /// <summary>Đọc danh sách câu (mới nhất đứng đầu); không có file hay file hỏng thì rỗng. Không ném lỗi.</summary>
        IReadOnlyList<string> Load();

        /// <summary>Ghi danh sách; không ghi được thì ném <see cref="IOException"/> hoặc <see cref="UnauthorizedAccessException"/>.</summary>
        void Save(IReadOnlyList<string> prompts);
    }

    /// <summary>Nhớ trong bộ nhớ (test).</summary>
    public sealed class MemorySavedPromptsStore : ISavedPromptsStore
    {
        private List<string> _prompts = new List<string>();

        public bool FailOnSave { get; set; }

        public IReadOnlyList<string> Load() => new List<string>(_prompts);

        public void Save(IReadOnlyList<string> prompts)
        {
            if (FailOnSave)
            {
                throw new IOException("Không ghi được.");
            }

            _prompts = new List<string>(prompts);
        }
    }

    /// <summary>
    /// File <c>%LocalAppData%\AIchatREVIT\settings\saved-prompts.json</c>: <c>{"prompts":["câu 1","câu 2"]}</c>. Chỉ chữ khách đã chọn lưu; không có tài khoản hay
    /// đường dẫn. Đọc tối đa <see cref="Ux2BLimits.SavedPromptsMax"/> câu, mỗi câu tối đa <see cref="Ux2BLimits.SavedPromptMaxChars"/> ký tự (câu quá dài bị bỏ).
    /// Ghi qua file tạm; thư mục là lối tắt (symlink / junction) thì không đọc, không ghi.
    /// </summary>
    public sealed class SavedPromptsFile : ISavedPromptsStore
    {
        public const string FileName = "saved-prompts.json";

        /// <summary>File lớn hơn thế này là không phải file của add-in: bỏ qua.</summary>
        public const int MaxChars = Ux2BLimits.SavedPromptsMax * (Ux2BLimits.SavedPromptMaxChars * 6 + 8) + 64;

        public SavedPromptsFile(string addinDataDirectory)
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

        public IReadOnlyList<string> Load()
        {
            var result = new List<string>();
            try
            {
                if (File.Exists(Path) && !ChatHistoryStore.PassesThroughLink(DataDirectory, Path)
                    && new FileInfo(Path).Length <= MaxChars * 4L
                    && JsonParser.TryParse(File.ReadAllText(Path, Encoding.UTF8), MaxChars, out JsonValue root)
                    && root.Kind == JsonKind.Object)
                {
                    foreach (JsonValue item in root["prompts"].Items)
                    {
                        string? text = item.AsString?.Trim();
                        if (!string.IsNullOrEmpty(text) && text!.Length <= Ux2BLimits.SavedPromptMaxChars && result.Count < Ux2BLimits.SavedPromptsMax && !result.Contains(text))
                        {
                            result.Add(text);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được: danh sách rỗng.
            }

            return result;
        }

        public void Save(IReadOnlyList<string> prompts)
        {
            string folder = System.IO.Path.GetDirectoryName(Path)!;
            Directory.CreateDirectory(folder);
            if (ChatHistoryStore.PassesThroughLink(DataDirectory, Path))
            {
                throw new IOException("Thư mục cài đặt là lối tắt (symlink / junction): không ghi.");
            }

            JsonValue json = JsonValue.NewObject();
            json.Add("prompts", JsonValue.ArrayOf(prompts));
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
