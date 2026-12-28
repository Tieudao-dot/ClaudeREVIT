using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Test độc lập cuối của việc "Tên trợ lý AIchatREVIT" (15/12/2026): không còn chữ "Claude" đứng riêng để chỉ trợ lý trong các hằng chữ
    /// khách thấy. "Claude Code" và các chỗ về tài khoản (cài, đăng nhập, đăng xuất, gói cước, hạn mức) được giữ theo chốt của chủ dự án.
    /// Test chỉ quét các hằng chuỗi công khai của các lớp chữ; câu ghép từ hàm thì đã có test nguyên văn ở <c>CachXungTests</c>.
    /// </summary>
    public sealed class TenTroLyTestTests
    {
        private static readonly Regex BareClaude = new Regex(@"Claude(?! Code)", RegexOptions.CultureInvariant);

        // Ngữ cảnh được phép đứng cạnh chữ "Claude" riêng: nhóm tài khoản (chốt 15/12/2026).
        private static readonly Regex AccountContext = new Regex(
            @"(tài khoản|Tài khoản|gói|đăng nhập|Đăng nhập|đăng xuất|Đăng xuất|Cài và đăng nhập|hạn mức|Bedrock|trang Claude|claude\.ai|Free|Claude \()",
            RegexOptions.CultureInvariant);

        private static IEnumerable<KeyValuePair<string, string>> VisibleConstants()
        {
            Assembly[] assemblies =
            {
                typeof(ChatTexts).Assembly, typeof(AgentTexts).Assembly, typeof(SafetyTexts).Assembly, typeof(SkillErrors).Assembly,
            };
            foreach (Assembly assembly in assemblies.Distinct())
            {
                foreach (Type type in assembly.GetTypes().Where(t => t.IsClass && t.IsAbstract && t.IsSealed && t.IsPublic))
                {
                    if (!(type.Name.EndsWith("Texts", StringComparison.Ordinal) || type.Name.EndsWith("Errors", StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (field.IsLiteral && field.FieldType == typeof(string))
                        {
                            yield return new KeyValuePair<string, string>(type.Name + "." + field.Name, (string)field.GetRawConstantValue()!);
                        }
                    }
                }
            }
        }

        [Fact]
        public void NoVisibleConstant_NamesTheAssistantAsBareClaude_OutsideTheAccountGroup()
        {
            var offenders = new List<string>();
            int scanned = 0;
            foreach (KeyValuePair<string, string> item in VisibleConstants())
            {
                scanned++;
                foreach (Match match in BareClaude.Matches(item.Value))
                {
                    int from = Math.Max(0, match.Index - 28);
                    int length = Math.Min(item.Value.Length - from, 28 + 6 + 28);
                    string around = item.Value.Substring(from, length);
                    if (!AccountContext.IsMatch(around))
                    {
                        offenders.Add(item.Key + ": …" + around + "…");
                    }
                }
            }

            Assert.True(scanned > 400, "Quét quá ít hằng chữ (" + scanned + "): test không còn quét đúng chỗ.");
            Assert.True(offenders.Count == 0, "Còn chữ \"Claude\" đứng riêng ngoài nhóm tài khoản:\n" + string.Join("\n", offenders));
        }

        [Fact]
        public void TheScan_WouldCatchABareClaudeSentence()
        {
            // Cấy thử: câu cũ "Claude đang làm việc." phải bị coi là vi phạm (không có ngữ cảnh tài khoản).
            string old = "Claude đang làm việc. Bắt đầu cuộc trò chuyện mới sẽ dừng việc đó.";
            Match match = BareClaude.Match(old);
            Assert.True(match.Success);
            Assert.DoesNotMatch(AccountContext, old.Substring(Math.Max(0, match.Index - 28), Math.Min(old.Length, 62)));
            // Còn câu về tài khoản thì được giữ.
            string account = "Bạn chưa đăng nhập Claude. Bấm Đăng nhập để bắt đầu.";
            Match m2 = BareClaude.Match(account);
            Assert.Matches(AccountContext, account.Substring(Math.Max(0, m2.Index - 28), Math.Min(account.Length - Math.Max(0, m2.Index - 28), 62)));
        }
    }
}
