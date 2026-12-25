using System;
using System.IO;
using System.Text;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Json;

namespace AIchatREVIT.Chat.Settings
{
    /// <summary>
    /// Lựa chọn model và mức suy nghĩ của khách trong Cài đặt (đợt cải thiện UX, nhóm A). Mặc định (không model, mức
    /// <see cref="ClaudeEffort.Default"/>) là "Theo Claude Code". Chỉ chứa tên model đã kiểm và mức suy nghĩ, không có tài khoản.
    /// </summary>
    public sealed class ChatPreferences
    {
        public static readonly ChatPreferences Default = new ChatPreferences(null, ClaudeEffort.Default);

        public ChatPreferences(string? model, ClaudeEffort effort, bool onDemandTools = false, bool autoUndo = false, int fontScalePercent = ChatFontScale.DefaultPercent, bool muteAnswerSound = false, bool autoWarningSeen = false)
        {
            MuteAnswerSound = muteAnswerSound;
            AutoWarningSeen = autoWarningSeen;
            FontScalePercent = ChatFontScale.Normalize(fontScalePercent);
            OnDemandTools = onDemandTools;
            AutoUndo = autoUndo;
            Model = ClaudeRunPreferences.IsValidModelName(model) ? model : null;
            Effort = Enum.IsDefined(typeof(ClaudeEffort), effort) ? effort : ClaudeEffort.Default;
        }

        /// <summary>Tên model đã kiểm (<see cref="ClaudeRunPreferences.IsValidModelName"/>); null là "Theo Claude Code".</summary>
        public string? Model { get; }

        public ClaudeEffort Effort { get; }

        /// <summary>Thử nghiệm: nạp lệnh theo nhu cầu (mặc định tắt).</summary>
        public bool OnDemandTools { get; }

        /// <summary>Thử nghiệm (đợt LV1-HT): nút Hoàn tác tự bấm Undo / Redo của Revit (mặc định tắt: nút chỉ hướng dẫn Ctrl+Z).</summary>
        public bool AutoUndo { get; }

        /// <summary>Đợt UX 2 (U14): mức cỡ chữ của khung chat, phần trăm (một trong <see cref="ChatFontScale.Levels"/>; mặc định 100).</summary>
        public int FontScalePercent { get; }

        /// <summary>Feedback F3: khách tắt tiếng báo khi chờ trả lời (mặc định có tiếng).</summary>
        public bool MuteAnswerSound { get; }

        public ChatPreferences WithOnDemandTools(bool value) => new ChatPreferences(Model, Effort, value, AutoUndo, FontScalePercent, MuteAnswerSound, AutoWarningSeen);

        public ChatPreferences WithAutoUndo(bool value) => new ChatPreferences(Model, Effort, OnDemandTools, value, FontScalePercent, MuteAnswerSound, AutoWarningSeen);

        public ChatPreferences WithModel(string? model) => new ChatPreferences(model, Effort, OnDemandTools, AutoUndo, FontScalePercent, MuteAnswerSound, AutoWarningSeen);

        public ChatPreferences WithEffort(ClaudeEffort effort) => new ChatPreferences(Model, effort, OnDemandTools, AutoUndo, FontScalePercent, MuteAnswerSound, AutoWarningSeen);

        public ChatPreferences WithFontScale(int percent) => new ChatPreferences(Model, Effort, OnDemandTools, AutoUndo, percent, MuteAnswerSound, AutoWarningSeen);

        public ChatPreferences WithMuteAnswerSound(bool value) => new ChatPreferences(Model, Effort, OnDemandTools, AutoUndo, FontScalePercent, value, AutoWarningSeen);

        /// <summary>Khách đã đọc và đồng ý lời báo khi tick "Tự động" lần đầu. KHÔNG bật được chế độ: trạng thái tick không lưu ra đĩa.</summary>
        public bool AutoWarningSeen { get; }

        public ChatPreferences WithAutoWarningSeen() => new ChatPreferences(Model, Effort, OnDemandTools, AutoUndo, FontScalePercent, MuteAnswerSound, true);

        public ClaudeRunPreferences ToRunPreferences() => ClaudeRunPreferences.FromSaved(Model, Effort, OnDemandTools);
    }

    /// <summary>Nơi nhớ lựa chọn của Cài đặt.</summary>
    public interface IChatPreferencesStore
    {
        /// <summary>Đọc lựa chọn; không có hoặc hỏng thì <see cref="ChatPreferences.Default"/>. Không ném lỗi.</summary>
        ChatPreferences Load();

        /// <summary>Ghi lựa chọn; không ghi được thì ném <see cref="IOException"/> hoặc <see cref="UnauthorizedAccessException"/>.</summary>
        void Save(ChatPreferences preferences);
    }

    /// <summary>Nhớ trong bộ nhớ (test).</summary>
    public sealed class MemoryChatPreferencesStore : IChatPreferencesStore
    {
        public MemoryChatPreferencesStore(ChatPreferences? initial = null)
        {
            Current = initial ?? ChatPreferences.Default;
        }

        public ChatPreferences Current { get; private set; }

        /// <summary>Đặt để thử lỗi ghi.</summary>
        public bool FailOnSave { get; set; }

        public ChatPreferences Load() => Current;

        public void Save(ChatPreferences preferences)
        {
            if (FailOnSave)
            {
                throw new IOException("Không ghi được.");
            }

            Current = preferences;
        }
    }

    /// <summary>
    /// File <c>%LocalAppData%\AIchatREVIT\settings\chat-preferences.json</c>: <c>{"model":"sonnet","effort":"medium"}</c> (thêm <c>"onDemandTools":true</c> khi khách bật thử nghiệm nạp lệnh theo nhu cầu, <c>"autoUndo":true</c> khi bật nút Hoàn tác tự động). Chỉ bốn trường
    /// này; trường lạ bị bỏ khi đọc và không bao giờ ghi lại. Tên model lạ hay mức suy nghĩ lạ thì dùng mặc định. Ghi ra file tạm
    /// rồi đổi tên; thư mục là lối tắt (symlink / junction) thì không đọc, không ghi (như <see cref="ChatHistorySettingsFile"/>).
    /// </summary>
    public sealed class ChatPreferencesFile : IChatPreferencesStore
    {
        public const string FileName = "chat-preferences.json";

        /// <summary>File lớn hơn thế này (ký tự) là không phải file của add-in: bỏ qua.</summary>
        public const int MaxChars = 2048;

        public ChatPreferencesFile(string addinDataDirectory)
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

        public ChatPreferences Load()
        {
            try
            {
                if (File.Exists(Path) && !ChatHistoryStore.PassesThroughLink(DataDirectory, Path)
                    && new FileInfo(Path).Length <= MaxChars * 4L
                    && JsonParser.TryParse(File.ReadAllText(Path, Encoding.UTF8), MaxChars, out JsonValue root)
                    && root.Kind == JsonKind.Object)
                {
                    return new ChatPreferences(root["model"].AsString, ParseEffort(root["effort"].AsString), root["onDemandTools"].AsBoolean == true, root["autoUndo"].AsBoolean == true,
                        ReadFontScale(root["fontScale"]), root["muteAnswerSound"].AsBoolean == true, root["autoWarningSeen"].AsBoolean == true);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được: theo Claude Code.
            }

            return ChatPreferences.Default;
        }

        public void Save(ChatPreferences preferences)
        {
            if (preferences == null)
            {
                throw new ArgumentNullException(nameof(preferences));
            }

            string folder = System.IO.Path.GetDirectoryName(Path)!;
            Directory.CreateDirectory(folder);
            if (ChatHistoryStore.PassesThroughLink(DataDirectory, Path))
            {
                throw new IOException("Thư mục cài đặt là lối tắt (symlink / junction): không ghi.");
            }

            JsonValue json = JsonValue.NewObject();
            if (preferences.Model != null)
            {
                json.Add("model", preferences.Model);
            }

            json.Add("effort", EffortName(preferences.Effort));
            if (preferences.OnDemandTools)
            {
                json.Add("onDemandTools", true); // Chỉ ghi khi bật: file của khách không bật vẫn như cũ.
            }

            if (preferences.AutoUndo)
            {
                json.Add("autoUndo", true); // Như trên: chỉ ghi khi bật.
            }

            if (preferences.FontScalePercent != ChatFontScale.DefaultPercent)
            {
                json.Add("fontScale", preferences.FontScalePercent); // Như trên: chỉ ghi khi khác 100%.
            }

            if (preferences.MuteAnswerSound)
            {
                json.Add("muteAnswerSound", true); // Như trên: chỉ ghi khi tắt tiếng.
            }

            if (preferences.AutoWarningSeen)
            {
                json.Add("autoWarningSeen", true); // Chỉ là "đã xem lời báo".
            }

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

        /// <summary>Số nguyên trong file (có thể viết tay): lạ hay thiếu thì 100%, số khác các mức thì về mức gần nhất.</summary>
        private static int ReadFontScale(JsonValue value)
        {
            long? number = value.AsInt64;
            return number.HasValue && number.Value > int.MinValue && number.Value < int.MaxValue
                ? ChatFontScale.Normalize((int)number.Value)
                : ChatFontScale.DefaultPercent;
        }

        internal static string EffortName(ClaudeEffort effort)
        {
            switch (effort)
            {
                case ClaudeEffort.Low:
                    return "low";
                case ClaudeEffort.Medium:
                    return "medium";
                case ClaudeEffort.High:
                    return "high";
                default:
                    return "default";
            }
        }

        internal static ClaudeEffort ParseEffort(string? name)
        {
            switch (name)
            {
                case "low":
                    return ClaudeEffort.Low;
                case "medium":
                    return ClaudeEffort.Medium;
                case "high":
                    return ClaudeEffort.High;
                default:
                    return ClaudeEffort.Default;
            }
        }
    }
}
