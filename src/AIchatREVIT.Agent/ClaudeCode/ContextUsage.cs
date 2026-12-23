using System;
using System.Collections.Generic;
using System.Globalization;
using AIchatREVIT.Json;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Độ dài hiện tại của cuộc trò chuyện với trợ lý, đo ở lần gọi model cuối cùng: <c>input_tokens + cache_read_input_tokens +
    /// cache_creation_input_tokens</c> (sự kiện <c>message_start</c>) cộng <c>output_tokens</c> (sự kiện <c>message_delta</c>).
    /// Chỉ để hiện và ghi nhật ký: add-in chưa nén, chưa đặt ngưỡng (nấc 1 của docs/feedback/tu-nen-addin-phuong-an.md).
    /// </summary>
    public sealed class ContextUsage
    {
        public ContextUsage(long tokens, long? window, DateTimeOffset measuredAt)
        {
            Tokens = tokens;
            Window = window;
            MeasuredAt = measuredAt;
        }

        public long Tokens { get; }

        /// <summary>Cửa sổ của model theo Claude Code (<c>result.modelUsage[model].contextWindow</c>); null nếu luồng không báo.</summary>
        public long? Window { get; }

        public DateTimeOffset MeasuredAt { get; }

        /// <summary>Dòng nhật ký chẩn đoán: chỉ có số (<paramref name="usage"/> null: lượt xong mà không đọc được số).</summary>
        public static string LogLine(ContextUsage? usage) =>
            "context | tokens=" + Number(usage?.Tokens) + " | window=" + Number(usage?.Window);

        private static string Number(long? value) => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "?";
    }

    /// <summary>Cửa sổ của một model trong <c>result.modelUsage</c>.</summary>
    public sealed class ModelWindow
    {
        public ModelWindow(string model, string? canonicalModel, long window)
        {
            Model = model;
            CanonicalModel = canonicalModel;
            Window = window;
        }

        public string Model { get; }

        public string? CanonicalModel { get; }

        public long Window { get; }

        /// <summary>
        /// Cửa sổ của model <paramref name="model"/> (tên trong <c>message_start</c>): khớp đúng tên, rồi tên có hậu tố kiểu
        /// <c>[1m]</c>, rồi <c>canonicalModel</c>; chỉ có một model trong danh sách thì lấy model đó khi không biết tên. Không
        /// khớp chắc chắn thì null.
        /// </summary>
        public static long? For(IReadOnlyList<ModelWindow> windows, string? model)
        {
            if (string.IsNullOrEmpty(model))
            {
                return windows.Count == 1 ? windows[0].Window : (long?)null;
            }

            foreach (ModelWindow w in windows)
            {
                if (string.Equals(w.Model, model, StringComparison.Ordinal))
                {
                    return w.Window;
                }
            }

            foreach (ModelWindow w in windows)
            {
                if (w.Model.StartsWith(model + "[", StringComparison.Ordinal) || string.Equals(w.CanonicalModel, model, StringComparison.Ordinal))
                {
                    return w.Window;
                }
            }

            return null;
        }
    }

    /// <summary>Đọc các trường <c>usage</c>. Số thiếu, sai kiểu, âm hay quá lớn thì bỏ, không đoán.</summary>
    internal static class ClaudeUsage
    {
        /// <summary>Số kỹ thuật bên trong: số token lớn hơn mức này coi là rác.</summary>
        internal const long MaxTokens = 100_000_000;

        internal static long? Count(JsonValue value)
        {
            long? number = value.AsInt64;
            return number.HasValue && number.Value >= 0 && number.Value <= MaxTokens ? number : null;
        }

        /// <summary>Tổng ba số đầu vào; thiếu <c>input_tokens</c>, có số sai, hay tổng bằng 0 thì null.</summary>
        internal static long? Input(JsonValue usage)
        {
            long? input = Count(usage["input_tokens"]);
            long? read = CountOrZero(usage["cache_read_input_tokens"]);
            long? created = CountOrZero(usage["cache_creation_input_tokens"]);
            if (input == null || read == null || created == null)
            {
                return null;
            }

            long sum = input.Value + read.Value + created.Value;
            return sum > 0 && sum <= MaxTokens ? sum : (long?)null;
        }

        private static long? CountOrZero(JsonValue value) => value.HasValue ? Count(value) : 0;

        internal static IReadOnlyList<ModelWindow> Windows(JsonValue modelUsage)
        {
            var list = new List<ModelWindow>();
            foreach (KeyValuePair<string, JsonValue> entry in modelUsage.Properties)
            {
                long? window = Count(entry.Value["contextWindow"]);
                if (window > 0)
                {
                    list.Add(new ModelWindow(entry.Key, entry.Value["canonicalModel"].AsString, window.Value));
                }
            }

            return list;
        }
    }
}
