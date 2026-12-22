using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Một ý trợ lý đề xuất từ tài liệu. Chỉ thành quy tắc khi khách chọn (<see cref="ProjectIdeas.AddToRules"/>).</summary>
    public sealed class ProjectIdea
    {
        public ProjectIdea(string text, int fileNumber, string fileName, string where, bool fromPdf)
        {
            Text = text ?? string.Empty;
            FileNumber = fileNumber;
            FileName = fileName ?? string.Empty;
            Where = where ?? string.Empty;
            FromPdf = fromPdf;
        }

        public string Text { get; }

        public int FileNumber { get; }

        public string FileName { get; }

        /// <summary>Trang / phần trong file (có thể rỗng).</summary>
        public string Where { get; }

        public bool FromPdf { get; }

        /// <summary>Khách sửa chữ trên thẻ: nguồn giữ nguyên.</summary>
        public ProjectIdea WithText(string text) => new ProjectIdea(text, FileNumber, FileName, Where, FromPdf);
    }

    /// <summary>Một thẻ "Các ý rút ra".</summary>
    public sealed class ProjectIdeaBatch
    {
        public ProjectIdeaBatch(string projectId, string projectName, IReadOnlyList<ProjectIdea> ideas)
        {
            ProjectId = projectId;
            ProjectName = projectName;
            Ideas = ideas;
        }

        public string ProjectId { get; }

        public string ProjectName { get; }

        public IReadOnlyList<ProjectIdea> Ideas { get; }
    }

    /// <summary>
    /// Điểm cắm giao diện (TM4): nơi hiện thẻ tick. <see cref="Offer"/> gọi trên luồng nền, trả ngay (không chờ khách); false nếu không
    /// hiện được. Trợ lý không nhận lại khách chọn gì và không có lệnh nào ghi quy tắc.
    /// </summary>
    public interface IProjectIdeaSink
    {
        bool Offer(ProjectIdeaBatch batch);
    }

    /// <summary>Đưa các ý khách chọn vào quy tắc. Chỉ giao diện gọi, sau khi khách bấm. Gọi trên luồng nền.</summary>
    public static class ProjectIdeas
    {
        /// <param name="store">Kho quy tắc.</param>
        /// <param name="projectId">Dự án của thẻ.</param>
        /// <param name="chosen">Các ý khách tick (đã sửa chữ nếu có); ý rỗng bị bỏ, quá một thẻ thì phần sau bị bỏ.</param>
        /// <param name="ruleId">Thêm vào cuối quy tắc có sẵn; null thì tạo mới.</param>
        /// <param name="newName">Tên quy tắc mới khi <paramref name="ruleId"/> null.</param>
        public static RuleSaveResult AddToRules(ProjectRuleStore store, string projectId, IEnumerable<ProjectIdea> chosen, string? ruleId, string? newName,
            CancellationToken token = default)
        {
            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }

            var lines = new StringBuilder();
            foreach (ProjectIdea idea in (chosen ?? Enumerable.Empty<ProjectIdea>()).Take(ProjectLimits.MaxIdeasPerCard))
            {
                string text = OneLine(idea.Text);
                if (text.Length == 0)
                {
                    continue;
                }

                string source = ChatTexts.ProjectIdeaSource(OneLine(idea.FileName), OneLine(idea.Where));
                lines.Append("- ").Append(text).Append(" (").Append(source);
                if (idea.FromPdf)
                {
                    lines.Append("; ").Append(ChatTexts.ProjectIdeaCheckPdf);
                }

                lines.Append(")\n");
            }

            if (lines.Length == 0)
            {
                throw new ArgumentException("Không có ý nào.", nameof(chosen));
            }

            if (ruleId == null)
            {
                return store.Create(projectId, newName ?? string.Empty, lines.ToString(), token);
            }

            (string old, string hash) = store.Read(projectId, ruleId);
            string separator = old.Length == 0 || old.EndsWith("\n", StringComparison.Ordinal) ? string.Empty : "\n";
            return store.Save(projectId, ruleId, old + separator + lines, hash, token);
        }

        internal static string OneLine(string? text) => AIchatREVIT.Tools.Core.OneLineText.Flatten(ProjectScanner.Display(text ?? string.Empty)).Trim();
    }
}
