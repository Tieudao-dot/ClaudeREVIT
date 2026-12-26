using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.ViewModels
{
    /// <summary>
    /// Ô tick "Tự động" cạnh nút Gửi (chủ dự án chốt 25/12/2026). Mặc định tắt, chỉ nhớ trong phiên Revit, không lưu ra đĩa. Lần đầu trên
    /// máy phải đồng ý một lời báo. Chỉ hiện khi add-in đã nối <c>AutoChatBackend</c> (<see cref="AttachAuto"/>). Đang chạy thì khoá.
    /// </summary>
    public sealed partial class ChatViewModel
    {
        /// <summary>Số lần add-in tự gửi "tự quyết và làm tiếp" cho mỗi tin của khách (một chỗ để đổi).</summary>
        public const int AutoFollowUpsPerMessage = 1;

        /// <summary>Lời gửi trợ lý của lượt tự làm tiếp (tiếng Anh cho Claude đọc).</summary>
        public const string AutoFollowUpPrompt =
            "[Sent by the add-in, not typed by the user] Your last reply ended with a question, but automatic mode is on. Decide it yourself, "
            + "record the decision with mcp__aichatrevit__record_choice, finish the rest of the same task, and do not ask again. Do not start "
            + "anything the user's message did not ask for.";

        private AutoTurn? _autoTurn;
        private bool _autoOn;
        private bool? _sendingAuto;
        private int _sendingFollowUps;
        private readonly List<AutoRecord> _autoRecords = new List<AutoRecord>();

        public bool HasAutoMode => _autoTurn != null;

        public bool IsAutoMode
        {
            get => _autoOn;
            set
            {
                if (value != _autoOn && CanToggleAutoMode)
                {
                    if (value && !_settingsPanel.AutoWarningSeen)
                    {
                        _dispatcher.Post(ConfirmAutoMode); // hỏi sau khi ô tick xử lý xong cú bấm
                    }
                    else
                    {
                        _autoOn = value;
                    }
                }

                RefreshAutoMode(); // không đổi được thì ô tick trở lại đúng trạng thái
            }
        }

        public bool CanToggleAutoMode => HasAutoMode && !_disposed && !IsRunning;

        public void AttachAuto(AutoTurn autoTurn)
        {
            _autoTurn = autoTurn ?? throw new ArgumentNullException(nameof(autoTurn));
            OnPropertyChanged(nameof(HasAutoMode));
            RefreshAutoMode();
        }

        private void ConfirmAutoMode()
        {
            // Không hỏi được (không có nơi hỏi, thẻ khác đang mở) hay khách không đồng ý: không bật.
            if (!_autoOn && CanToggleAutoMode && _prompts != null
                && _prompts.Confirm(ChatTexts.AutoWarningTitle,
                    ProjectFeatureAvailable ? ChatTexts.AutoWarningMessage : ChatTexts.AutoWarningMessageNoProject, ChatTexts.AutoWarningConfirm, ChatTexts.CancelButton)
                && CanToggleAutoMode)
            {
                _autoOn = true;
                _settingsPanel.MarkAutoWarningSeen();
            }

            RefreshAutoMode();
        }

        private void RefreshAutoMode()
        {
            OnPropertyChanged(nameof(IsAutoMode));
            OnPropertyChanged(nameof(CanToggleAutoMode));
        }

        private void CollectAutoRecords()
        {
            if (_autoTurn != null)
            {
                _autoRecords.AddRange(_autoTurn.TakeRecords());
            }
        }

        private void DropAutoRecords()
        {
            CollectAutoRecords();
            _autoRecords.Clear();
        }

        /// <summary>Lượt tự động xong không lỗi mà câu trả lời kết thúc bằng câu hỏi: tự gửi một lần "tự quyết và làm tiếp".</summary>
        private bool TryAutoFollowUp(TurnSink turn)
        {
            if (!turn.Auto || turn.Preview || turn.OnAnswer != null || turn.FollowUps >= AutoFollowUpsPerMessage || HasQueuedMessage
                || !EndsWithQuestion(turn.Answer.Text))
            {
                return false;
            }

            Task before = CurrentTurn;
            _sendingAuto = true;
            _sendingFollowUps = turn.FollowUps + 1;
            StartTurn(ChatTexts.AutoFollowUpShown, AutoFollowUpPrompt, null, null, turn.Document?.FollowUp() ?? CaptureDocument());
            return !ReferenceEquals(before, CurrentTurn);
        }

        /// <summary>Dòng cuối có chữ kết thúc bằng dấu hỏi (bỏ dấu định dạng, ngoặc đứng sau).</summary>
        internal static bool EndsWithQuestion(string? text)
        {
            string? last = text?.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0);
            string end = last?.TrimEnd(' ', '*', '_', '`', '"', '\'', ')', ']', '»', '”', '’') ?? string.Empty;
            return end.EndsWith("?", StringComparison.Ordinal) || end.EndsWith("？", StringComparison.Ordinal);
        }

        /// <summary>Báo cáo cuối của một tin tự động: xong (kèm số điều tự chọn) hay dừng giữa chừng, và mọi lần tự đồng ý.</summary>
        private void ReportAuto(bool completed)
        {
            CollectAutoRecords();
            var lines = new List<string>();
            foreach (AutoRecord record in _autoRecords.Where(r => r.Approval != null).Take(ChatTexts.AutoReportMaxLines))
            {
                lines.Add("• " + Describe(record.Approval!) + (record.Failed ? ChatTexts.AutoCommandFailed : string.Empty));
            }

            int approved = _autoRecords.Count(r => r.Approval != null);
            if (approved > ChatTexts.AutoReportMaxLines)
            {
                lines.Add(ChatTexts.AutoMore(approved - ChatTexts.AutoReportMaxLines));
            }

            if (lines.Count > 0)
            {
                lines.Insert(0, ChatTexts.AutoApprovedHeader);
            }

            lines.AddRange(_autoRecords.Where(r => r.RefusedFile != null).Select(r => ChatTexts.AutoFileRefused(OneLineText.Flatten(r.RefusedFile))).Distinct());
            _autoRecords.Clear();
            if (!completed && lines.Count == 0)
            {
                return;
            }

            lines.Insert(0, completed ? ChatTexts.AutoModeDone(Desk.LastTurnChoiceCount) : ChatTexts.AutoStopped);
            Messages.Add(NewMessage(ChatRole.System, string.Join("\n", lines)));
        }

        private static string Describe(AutoApproval approval)
        {
            switch (approval.Kind)
            {
                case CardEnd.AutoApprovedDelete:
                    return ChatTexts.AutoDeleted(approval.Count, approval.Text);
                case CardEnd.AutoApprovedProjectData:
                    return ChatTexts.AutoProjectData(approval.Text);
                case CardEnd.AutoApprovedIrreversible:
                    return ChatTexts.AutoIrreversible(approval.Text);
                case CardEnd.AutoApprovedExport:
                    return ChatTexts.AutoExported(approval.Count, approval.Text);
                case CardEnd.AutoApprovedReadFiles:
                    string names = string.Join("; ", approval.Names.Take(ChatTexts.AutoReportMaxNames).Select(n => OneLineText.Flatten(n)));
                    return ChatTexts.AutoReadFiles(approval.Count, approval.Names.Count > ChatTexts.AutoReportMaxNames ? names + "; …" : names);
                case CardEnd.AutoApprovedViewImage:
                    return ChatTexts.AutoViewImage(approval.Count, approval.Text);
                default:
                    return ChatTexts.AutoManyElements(approval.Count, approval.Text);
            }
        }
    }
}
