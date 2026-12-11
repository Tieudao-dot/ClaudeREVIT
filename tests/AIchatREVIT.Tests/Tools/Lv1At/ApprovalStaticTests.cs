using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Lv1At
{
    /// <summary>
    /// Đợt LV1: quét mã để giữ các luật của thẻ xác nhận trong khung chat: không còn hộp TaskDialog cho cổng an toàn, chỉ nút trên thẻ do khách
    /// bấm mới trả lời được, kế hoạch tạo mới chỉ do mã lệnh dựng, cổng vẫn chỉ một chỗ dựng.
    /// </summary>
    public sealed class ApprovalStaticTests
    {
        private static readonly List<(string Rel, string Code)> Src = StaticSources.Of(StaticSources.AllProjects).ToList();

        [Fact]
        public void TheGateAndTheImageQuestion_NoLongerUseARevitDialog()
        {
            Assert.DoesNotContain(Src, s => s.Rel.EndsWith("/RevitConfirmation.cs", StringComparison.Ordinal));
            Assert.DoesNotContain("TaskDialog", Src.Single(s => s.Rel == "src/AIchatREVIT.Addin/RevitImageConsent.cs").Code);
            Assert.DoesNotContain("TaskDialog", Src.Single(s => s.Rel == "src/AIchatREVIT.Addin/SafetyServices.cs").Code);
            string services = Src.Single(s => s.Rel == "src/AIchatREVIT.Addin/SafetyServices.cs").Code;
            Assert.Contains("new SafetyPolicyGate(Approvals)", services);
            string image = Src.Single(s => s.Rel == "src/AIchatREVIT.Addin/RevitImageConsent.cs").Code;
            Assert.Contains("new ViewImagePolicy(SafetyServices.Approvals, SafetyServices.DataDirectory)", image);
        }

        [Fact]
        public void OnlyTheBrokerAnswersTheGate_AndOnlyTheCardViewModelIsASurface()
        {
            Assert.Equal(new[] { "src/AIchatREVIT.Tools.Core/ApprovalBroker.cs" },
                Src.Where(s => Regex.IsMatch(s.Code, @"class\s+\w+\s*:\s*[^{]*\b(IUserConfirmation|IImageConsent)\b")).Select(s => s.Rel).ToArray());
            Assert.Equal(new[] { "src/AIchatREVIT.Chat.Core/Safety/ApprovalCardViewModel.cs" },
                Src.Where(s => Regex.IsMatch(s.Code, @"class\s+\w+\s*:\s*[^{]*\bIApprovalSurface\b")).Select(s => s.Rel).ToArray());
            // Chỉ nút trên thẻ (lệnh của ApprovalChoiceViewModel) gọi Choose; không đường nào khác trả lời thay khách.
            Assert.Equal(new[] { "src/AIchatREVIT.Chat.Core/Safety/ApprovalCardViewModel.cs" },
                Src.Where(s => Regex.IsMatch(s.Code, @"\bChoose\(")).Select(s => s.Rel).ToArray());
            // Gắn nơi hiện thẻ vào broker chỉ ở khung chat (ChatPaneHost).
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/ChatPaneHost.cs" },
                Src.Where(s => Regex.IsMatch(s.Code, @"Approvals\.Attach\(")).Select(s => s.Rel).ToArray());
        }

        [Fact]
        public void TheAnswerNeverComesFromTheMcpOrSkillProjects()
        {
            foreach ((string rel, string code) in Src.Where(s => s.Rel.StartsWith("src/AIchatREVIT.Mcp/", StringComparison.Ordinal)
                || s.Rel.StartsWith("src/AIchatREVIT.Skills/", StringComparison.Ordinal) || s.Rel.StartsWith("src/AIchatREVIT.Agent/", StringComparison.Ordinal)))
            {
                Assert.DoesNotContain("Approval", code);
                Assert.DoesNotContain("IApprovalSurface", code);
            }
        }

        [Fact]
        public void CreationPlans_AreBuiltOnlyByCommandCode_NeverFromArguments()
        {
            // Lõi lệnh dựng được kế hoạch; add-in, khung chat, MCP, skill, agent không dựng và không đọc "plan" từ tham số.
            foreach (var s in Src.Where(s => !s.Rel.StartsWith("src/AIchatREVIT.Tools.Core/", StringComparison.Ordinal)))
            {
                Assert.DoesNotMatch(@"CreationPlan\.(Of|Create)\(|ForCreationPlan\(", s.Code);
            }

            // Trong lõi: chỉ các file nhóm lệnh và chính các kiểu kế hoạch / cổng nhắc tới ForCreationPlan; ToolContext không đọc kế hoạch từ JsonValue.
            string context = Src.Single(s => s.Rel == "src/AIchatREVIT.Tools.Core/ToolContext.cs").Code;
            int writeStart = context.IndexOf("public WriteOutcome<T> Write<T>", StringComparison.Ordinal);
            string write = context.Substring(writeStart, context.IndexOf("public LevelInfo FindLevel", writeStart, StringComparison.Ordinal) - writeStart);
            Assert.DoesNotContain("JsonValue", write);
            // Đối chiếu sau khi chạy nằm trước khi Transaction kết thúc (trong lời gọi RunWrite).
            Assert.Contains("CountModelElements()", context);
            Assert.Contains("ToolErrors.PlanExceeded", context);
        }

        [Fact]
        public void ThePolicyGate_ChecksThePlanCeilingBeforeAskingAnything()
        {
            string policy = Src.Single(s => s.Rel == "src/AIchatREVIT.Tools.Core/SafetyPolicy.cs").Code;
            int body = policy.IndexOf("private SafetyDecision ReviewPlan", StringComparison.Ordinal);
            Assert.True(body > 0);
            int ceiling = policy.IndexOf("SafetyLimits.MaxPlanElements", body, StringComparison.Ordinal);
            int edits = policy.IndexOf("ReviewOrdinary(intent.EditPart())", body, StringComparison.Ordinal);
            int card = policy.IndexOf("_confirmation.Confirm(intent.CreationPart())", body, StringComparison.Ordinal);
            Assert.True(ceiling > 0 && ceiling < edits && edits < card, "trần cứng → phần sửa / xoá (hỏi như cũ) → thẻ kế hoạch");
        }
    }
}
