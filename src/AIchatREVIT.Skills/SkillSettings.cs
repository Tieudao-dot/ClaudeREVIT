using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Skills
{
    /// <summary>Cách mở skill bằng ứng dụng ngoài.</summary>
    public enum SkillOpenWith
    {
        Markdown,
        Word,
        Pdf,
    }

    /// <summary>Bản <c>You</c> được tạo từ skill nào, phiên bản nào (để báo "bản gốc đã có bản mới").</summary>
    public sealed class SkillOrigin
    {
        public SkillOrigin(SkillId source, string version)
        {
            Source = source;
            Version = version ?? string.Empty;
        }

        public SkillId Source { get; }

        public string Version { get; }
    }

    /// <summary>
    /// File cài đặt của Skill vẽ (<c>%AppData%\AIchatREVIT\skills-settings.json</c>): bật / tắt của cả ba nhãn, skill
    /// <c>Admin</c> đã xem ở phiên bản nào, nguồn gốc của bản <c>You</c>, cách mở mặc định. Không ghi gì vào thư mục
    /// <c>Default</c> hay <c>skills-admin\</c>. File hỏng thì dùng mặc định (không chặn khung chat).
    /// </summary>
    public sealed class SkillSettings
    {
        private const int MaxSettingsBytes = 1024 * 1024;

        public Dictionary<string, bool> Enabled { get; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> ReviewedAdmin { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, SkillOrigin> Origins { get; } = new Dictionary<string, SkillOrigin>(StringComparer.OrdinalIgnoreCase);

        public SkillOpenWith OpenWith { get; set; } = SkillOpenWith.Markdown;

        public static SkillSettings Load(string path)
        {
            var settings = new SkillSettings();
            if (!System.IO.File.Exists(path))
            {
                return settings;
            }

            JsonValue root;
            try
            {
                string text = SkillFileStore.ReadText(path, MaxSettingsBytes);
                if (!JsonParser.TryParse(text, out root) || root.Kind != JsonKind.Object)
                {
                    return settings;
                }
            }
            catch (SkillException)
            {
                return settings;
            }

            foreach (KeyValuePair<string, JsonValue> pair in root["enabled"].Properties)
            {
                if (pair.Value.AsBoolean is bool on && SkillId.TryParse(pair.Key, out _))
                {
                    settings.Enabled[pair.Key] = on;
                }
            }

            foreach (KeyValuePair<string, JsonValue> pair in root["reviewedAdmin"].Properties)
            {
                if (pair.Value.AsString is string version && SkillId.TryParse(pair.Key, out _))
                {
                    settings.ReviewedAdmin[pair.Key] = version;
                }
            }

            foreach (KeyValuePair<string, JsonValue> pair in root["origins"].Properties)
            {
                if (SkillId.TryParse(pair.Key, out _) && SkillId.TryParse(pair.Value["source"].AsString, out SkillId source))
                {
                    settings.Origins[pair.Key] = new SkillOrigin(source, pair.Value["version"].AsString ?? string.Empty);
                }
            }

            string? openWith = root["openWith"].AsString;
            if (openWith != null && Enum.TryParse(openWith, true, out SkillOpenWith parsed) && Enum.IsDefined(typeof(SkillOpenWith), parsed))
            {
                settings.OpenWith = parsed;
            }

            return settings;
        }

        public string ToJson()
        {
            JsonValue enabled = JsonValue.NewObject();
            foreach (KeyValuePair<string, bool> pair in Enabled.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                enabled.Add(pair.Key, pair.Value);
            }

            JsonValue reviewed = JsonValue.NewObject();
            foreach (KeyValuePair<string, string> pair in ReviewedAdmin.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                reviewed.Add(pair.Key, pair.Value);
            }

            JsonValue origins = JsonValue.NewObject();
            foreach (KeyValuePair<string, SkillOrigin> pair in Origins.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                origins.Add(pair.Key, JsonValue.NewObject().Add("source", pair.Value.Source.ToString()).Add("version", pair.Value.Version));
            }

            return JsonValue.NewObject()
                .Add("version", 1)
                .Add("openWith", OpenWith.ToString().ToLowerInvariant())
                .Add("enabled", enabled)
                .Add("reviewedAdmin", reviewed)
                .Add("origins", origins)
                .ToJson();
        }
    }
}
