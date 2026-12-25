using System;
using System.Collections.Generic;
using System.Threading;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Câu hỏi trước khi đọc file dự án.</summary>
    public sealed class ProjectReadQuestion
    {
        public ProjectReadQuestion(string projectName, IReadOnlyList<string> files, int charsAlreadyRead, int revitFiles = 0, long revitBytes = 0)
        {
            RevitFiles = revitFiles;
            RevitBytes = revitBytes;
            ProjectName = projectName;
            Files = files;
            CharsAlreadyRead = charsAlreadyRead;
        }

        public string ProjectName { get; }

        /// <summary>Mỗi dòng một file sắp đọc.</summary>
        public IReadOnlyList<string> Files { get; }

        /// <summary>Số file Revit sẽ mở ngầm và tổng dung lượng của chúng.</summary>
        public int RevitFiles { get; }

        public long RevitBytes { get; }

        /// <summary>Khác 0: đây là câu hỏi đọc tiếp sau một đoạn dài.</summary>
        public int CharsAlreadyRead { get; }
    }

    /// <summary>Chưa hiện được thẻ hỏi vì Revit đang bận: khách chưa trả lời gì, không phải từ chối.</summary>
    public sealed class ProjectPaneBusyException : Exception
    {
    }

    /// <summary>Hỏi khách trước khi đọc. True chỉ khi khách bấm đồng ý. Gọi trên luồng nền.</summary>
    public interface IProjectReadConsent
    {
        bool Ask(ProjectReadQuestion question, CancellationToken cancel);
    }

    /// <summary>
    /// Hỏi bằng thẻ ở cửa sổ thẻ, cùng nơi hiện thẻ với cổng an toàn (<see cref="ApprovalBroker"/>): hết giờ, khung chat đóng, không mở
    /// được cửa sổ, Dừng, lỗi đều là không đọc.
    /// </summary>
    public sealed class ApprovalProjectReadConsent : IProjectReadConsent
    {
        private readonly ApprovalBroker _broker;
        private readonly Func<bool> _paneShown;

        /// <param name="paneShown">
        /// Khung chat đang hiện (gọi được từ luồng nền). False thì không hỏi và không đọc; ném <see cref="TimeoutException"/> (Revit đang
        /// bận) thì <see cref="Ask"/> ném <see cref="ProjectPaneBusyException"/>, không tính là khách từ chối.
        /// </param>
        public ApprovalProjectReadConsent(ApprovalBroker broker, Func<bool> paneShown)
        {
            _broker = broker ?? throw new ArgumentNullException(nameof(broker));
            _paneShown = paneShown ?? throw new ArgumentNullException(nameof(paneShown));
        }

        public bool Ask(ProjectReadQuestion question, CancellationToken cancel)
        {
            if (question == null)
            {
                throw new ArgumentNullException(nameof(question));
            }

            string project = ProjectIdeas.OneLine(question.ProjectName);
            string instruction = question.CharsAlreadyRead > 0
                ? ChatTexts.ProjectReadMoreQuestion(question.CharsAlreadyRead, question.Files.Count, project)
                : ChatTexts.ProjectReadQuestion(question.Files.Count, project);
            if (question.RevitFiles > 0)
            {
                instruction += " " + ChatTexts.ProjectReadRevitWarning(question.RevitFiles, question.RevitBytes);
            }
            var request = new ApprovalRequest(SafetyTexts.DialogTitle, instruction, string.Empty, question.Files,
                new[] { ChatTexts.ProjectReadYes, ChatTexts.ProjectReadNo }, declineIndex: 1,
                automatic: new AutoApproval(CardEnd.AutoApprovedReadFiles, 0, project, question.Files.Count, question.Files));
            bool busy = false;
            ApprovalResponse answer = _broker.Ask(request, () =>
            {
                try
                {
                    return _paneShown();
                }
                catch (TimeoutException)
                {
                    busy = true; // Revit không trả lời kịp: thẻ chưa hiện, khách chưa được hỏi
                    return false;
                }
            }, cancel);
            return busy ? throw new ProjectPaneBusyException() : answer.Choice == 0;
        }
    }
}
