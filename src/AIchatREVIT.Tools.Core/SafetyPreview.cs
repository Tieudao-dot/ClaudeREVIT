using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp N10: cổng "Xem trước", bọc NGOÀI cổng an toàn (<see cref="SafetyPolicyGate"/>). Khách bật nút "Xem trước"
    /// cạnh nút Gửi thì lượt chat chạy với <see cref="StartChatTurn"/>(<c>true</c>):
    /// <list type="bullet">
    /// <item>MỌI lệnh ghi (kể cả xoá) bị từ chối ở đây, trước khi hỏi khách và trước khi mở Transaction (<see cref="ToolContext.Write{T}"/>
    /// gọi <see cref="Review"/> ngay trước <c>RunWrite</c>): mô hình không đổi, không hộp hỏi nào hiện;</item>
    /// <item>cổng an toàn bên trong KHÔNG được gọi, nên ý định bị chặn không cộng vào ngưỡng của lượt (cổng an toàn cộng ngay khi cho
    /// qua: bước khép K2, Quyết định tự chọn 4);</item>
    /// <item>cổng ghi lại ý định (<see cref="WriteIntent"/>: tên lệnh, số phần tử, câu tóm tắt, chi tiết) để khung chat hiện thẻ
    /// "Sẽ làm" (<see cref="TakePlanLines"/>);</item>
    /// <item>Claude nhận lời từ chối tiếng Anh (<see cref="PreviewTexts.Refusal"/>) dặn liệt kê các bước còn lại rồi dừng. Lệnh đọc
    /// không qua cổng nên chạy bình thường.</item>
    /// </list>
    /// Tắt xem trước (<see cref="StartChatTurn"/>(<c>false</c>), mặc định) thì mọi lệnh đi thẳng vào cổng an toàn như cũ. Cổng này chỉ
    /// chặt hơn: không có tham số, cờ hay đường nào bỏ qua cổng an toàn bên trong (<c>SafetyBypassTests</c> kiểm). Chế độ đặt theo
    /// lượt, do khung chat báo khi lượt bắt đầu (<c>PreviewChatBackend</c>); lượt xem trước xong mà chưa có lượt mới thì cổng vẫn ở
    /// chế độ xem trước (lệnh tới muộn của lượt đó vẫn bị chặn).
    /// </summary>
    public sealed class PreviewGate : ISafetyGate
    {
        /// <summary>Số ý định giữ tối đa mỗi lượt (số kỹ thuật; thẻ "Sẽ làm" chỉ hiện <c>MaxPreviewLines</c> dòng đầu).</summary>
        public const int MaxRecordedIntents = 1000;

        private readonly ISafetyGate _inner;
        private readonly object _sync = new object();
        private readonly List<WriteIntent> _intents = new List<WriteIntent>();
        private bool _previewing;
        private int _blocked;
        private int _unrecorded;

        public PreviewGate(ISafetyGate inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        /// <summary>Lượt đang chạy (hoặc lượt vừa xong) là lượt xem trước.</summary>
        public bool IsPreviewing
        {
            get
            {
                lock (_sync)
                {
                    return _previewing;
                }
            }
        }

        /// <summary>
        /// Khung chat báo một lượt bắt đầu: <paramref name="preview"/> = khách đang bật "Xem trước". Xoá ý định của lượt trước.
        /// Gọi được từ luồng bất kỳ.
        /// </summary>
        public void StartChatTurn(bool preview)
        {
            lock (_sync)
            {
                _previewing = preview;
                _intents.Clear();
                _blocked = 0;
                _unrecorded = 0;
            }
        }

        public SafetyDecision Review(WriteIntent intent)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            int step;
            lock (_sync)
            {
                if (!_previewing)
                {
                    step = 0;
                }
                else
                {
                    _blocked++;
                    step = _blocked;
                    if (_intents.Count < MaxRecordedIntents)
                    {
                        _intents.Add(intent);
                    }
                    else if (_unrecorded < int.MaxValue)
                    {
                        _unrecorded++; // bước NT: không giữ chi tiết nữa nhưng vẫn đếm, để thẻ "Sẽ làm" báo đủ số bước
                    }
                }
            }

            // Ngoài khoá: cổng an toàn có thể chờ khách bấm trong hộp hỏi.
            return step == 0 ? _inner.Review(intent) : SafetyDecision.Refuse(PreviewTexts.Refusal(intent, step));
        }

        /// <summary>
        /// Lấy (và xoá) các ý định đã chặn của lượt xem trước, theo thứ tự Claude gọi (chỉ <see cref="MaxRecordedIntents"/> ý định
        /// đầu; số bước bị chặn sau đó chỉ được đếm, xem <see cref="TakePlanLines"/>).
        /// </summary>
        public IReadOnlyList<WriteIntent> TakeIntents()
        {
            lock (_sync)
            {
                List<WriteIntent> taken = _intents.ToList();
                _intents.Clear();
                _unrecorded = 0;
                return taken;
            }
        }

        /// <summary>
        /// Các dòng của thẻ "Sẽ làm" (mỗi ý định một dòng, đã làm phẳng), rồi xoá ý định đã lấy. Quá <see cref="MaxRecordedIntents"/>
        /// bước thì mỗi bước không giữ chi tiết có một dòng ngắn (<see cref="PreviewTexts.UnrecordedLine"/>), để khung chat đếm đủ số bước
        /// ("… và N bước nữa"); thẻ chỉ hiện vài chục dòng đầu nên các dòng ngắn đó không hiện ra (bước NT).
        /// </summary>
        public IReadOnlyList<string> TakePlanLines()
        {
            List<WriteIntent> taken;
            int unrecorded;
            lock (_sync)
            {
                taken = _intents.ToList();
                unrecorded = _unrecorded;
                _intents.Clear();
                _unrecorded = 0;
            }

            var lines = new List<string>(PreviewTexts.PlanLines(taken));
            for (int i = 0; i < unrecorded; i++)
            {
                lines.Add(PreviewTexts.UnrecordedLine(lines.Count + 1));
            }

            return lines;
        }
    }

    /// <summary>
    /// Đợt nâng cấp N10: chữ của cổng xem trước. Lời từ chối gửi Claude (tiếng Anh, ngắn hơn nhiều so với
    /// <see cref="ToolLimits.MaxResultChars"/>); dòng của thẻ "Sẽ làm" (tiếng Việt, lấy từ câu tóm tắt tiếng Việt của lệnh).
    /// </summary>
    public static class PreviewTexts
    {
        /// <summary>Số ký tự tối đa của câu tóm tắt / phần chi tiết đưa vào một dòng (số kỹ thuật).</summary>
        public const int MaxSummaryChars = 300;

        /// <summary>Số dòng chi tiết đầu tiên ghép vào dòng của thẻ (số kỹ thuật).</summary>
        public const int MaxDetailsPerLine = 3;

        public const string RefusalPrefix = "Preview mode: not executed, nothing was changed.";

        /// <summary>Lời từ chối gửi Claude: ý định bị ghi lại, dặn đi tiếp các bước còn lại rồi dừng.</summary>
        public static string Refusal(WriteIntent intent, int step)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            return RefusalPrefix
                + " Would run " + Cut(OneLineText.Flatten(intent.ToolName)) + " on " + Math.Max(0, intent.ElementCount).ToString(CultureInfo.InvariantCulture)
                + " element(s): " + Cut(OneLineText.Flatten(intent.Summary))
                + " (recorded as planned step " + step.ToString(CultureInfo.InvariantCulture) + ")."
                + " The user turned on Preview to see the plan before anything is changed. Do not retry this command and do not try other"
                + " commands to get around Preview. Continue with the remaining steps of the request (read commands still run; every write"
                + " is recorded, not executed), then stop and list the planned steps for the user in Vietnamese. If a step needs the result"
                + " of an earlier write in this turn (for example the id of a wall drawn here), describe that step in words instead of"
                + " calling it. The user can then press the \"Làm thật\" (run for real) button to execute the plan.";
        }

        /// <summary>Mỗi ý định một dòng: "N. câu tóm tắt — chi tiết", không ký tự xuống dòng (<see cref="OneLineText.Flatten"/>).</summary>
        public static IReadOnlyList<string> PlanLines(IReadOnlyList<WriteIntent> intents)
        {
            if (intents == null)
            {
                throw new ArgumentNullException(nameof(intents));
            }

            var lines = new List<string>(intents.Count);
            for (int i = 0; i < intents.Count; i++)
            {
                WriteIntent intent = intents[i];
                if (intent.StepLines.Count > 0)
                {
                    // Đợt LV1 (gộp bước): một run_steps hiện từng bước một dòng, đánh số nối tiếp các ý định trước đó.
                    foreach (string stepLine in intent.StepLines)
                    {
                        lines.Add((lines.Count + 1).ToString(CultureInfo.InvariantCulture) + ". " + Cut(OneLineText.Flatten(stepLine)));
                    }

                    continue;
                }

                string line = (lines.Count + 1).ToString(CultureInfo.InvariantCulture) + ". " + Cut(OneLineText.Flatten(intent.Summary));
                List<string> details = intent.Details.Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
                if (details.Count > 0)
                {
                    string joined = string.Join("; ", details.Take(MaxDetailsPerLine)) + (details.Count > MaxDetailsPerLine ? "; …" : string.Empty);
                    line += " — " + Cut(OneLineText.Flatten(joined));
                }

                lines.Add(line);
            }

            return lines;
        }

        /// <summary>Dòng của một bước bị chặn mà cổng không giữ chi tiết (sau <see cref="PreviewGate.MaxRecordedIntents"/> bước).</summary>
        public static string UnrecordedLine(int step) => step.ToString(CultureInfo.InvariantCulture) + ". …";

        private static string Cut(string text) =>
            text.Length <= MaxSummaryChars ? text : text.Substring(0, MaxSummaryChars) + "…";
    }
}
