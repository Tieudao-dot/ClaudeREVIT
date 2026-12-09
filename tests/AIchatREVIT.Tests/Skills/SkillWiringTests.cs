using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AIchatREVIT.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>
    /// Chỗ nối Skill vẽ với phần còn lại (giai đoạn 5): skill mẫu đi kèm add-in đọc được và chỉ nhắc lệnh có thật, tên tiếng Việt
    /// của hai lệnh đọc skill có trong bảng tên lệnh, quy tắc gửi Claude nhắc tới skill, add-in chép skill mẫu vào bản xếp sẵn.
    /// </summary>
    public sealed class SkillWiringTests
    {
        private static string DefaultSkillsDirectory => RepoLayout.PathOf("src", "AIchatREVIT.Addin", "DefaultSkills");

        [Fact]
        public void DefaultSkills_ParseWithoutProblems_AndFolderMatchesName()
        {
            string[] folders = Directory.GetDirectories(DefaultSkillsDirectory);
            Assert.True(folders.Length >= 2, "Cần ít nhất hai skill mẫu.");
            Assert.True(folders.Length <= SkillLimits.MaxDefaultSkills);
            foreach (string folder in folders)
            {
                string file = Path.Combine(folder, SkillLocations.SkillFileName);
                Assert.True(File.Exists(file), file);
                Assert.Equal(new[] { file }, Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
                ParsedSkill parsed = SkillDocument.Parse(File.ReadAllText(file));
                Assert.True(parsed.HadFrontmatter, file);
                Assert.Empty(parsed.AllProblems);
                Assert.Empty(parsed.Warnings);
                Assert.Equal(Path.GetFileName(folder), parsed.Document.Name);
            }
        }

        [Fact]
        public void DefaultSkills_OnlyMentionRealToolsAndParameters()
        {
            // Skill mẫu nhắc lệnh và tham số bằng `tên`: mỗi tên phải là lệnh có thật, hoặc tên tham số / giá trị có trong schema.
            // Bước test giai đoạn 5 mở rộng từ tên có gạch dưới sang cả tên một từ (`polyline`, `closed`, `origin`...): trước đó
            // tên một từ viết sai không bị bắt.
            string schemas = string.Join("\n", ToolCatalog.CreateAll().Select(t => t.ToDefinition().ToJson().ToJson()));
            foreach (string file in Directory.GetFiles(DefaultSkillsDirectory, SkillLocations.SkillFileName, SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                string[] words = Regex.Matches(text, @"`([a-z]+(?:_[a-z]+)*)`")
                    .Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
                Assert.Contains(words, w => ToolNames.All.Contains(w));
                Assert.All(words, word => Assert.True(
                    ToolNames.All.Contains(word)
                        || word == SkillToolProvider.ListSkillsName
                        || word == SkillToolProvider.ReadSkillName
                        || schemas.Contains("\"" + word + "\""),
                    file + ": " + word));
            }
        }

        [Fact]
        public void DefaultSkills_LoadIntoLibrary_EnabledByDefault()
        {
            using var sandbox = new SkillSandbox(withDefault: false);
            var locations = new SkillLocations(DefaultSkillsDirectory, sandbox.Roaming, sandbox.Local);
            string before = SkillSandbox.Snapshot(DefaultSkillsDirectory);
            var library = new SkillLibrary(new SkillFileStore(locations), NoAdminSkills.Instance);
            library.Reload();

            Assert.Empty(library.LoadProblems);
            Assert.Equal(Directory.GetDirectories(DefaultSkillsDirectory).Length, library.Skills.Count);
            Assert.All(library.Skills, s => Assert.Equal(SkillLabel.Default, s.Label));
            Assert.All(library.Skills, s => Assert.True(s.Enabled));
            Assert.Equal(before, SkillSandbox.Snapshot(DefaultSkillsDirectory));
        }

        [Fact]
        public void SkillTools_HaveVietnameseNames_InToolNameTable()
        {
            foreach (var pair in SkillToolProvider.DisplayNames)
            {
                Assert.True(ToolNames.DisplayNames.TryGetValue(pair.Key, out string? name), pair.Key);
                Assert.Equal(pair.Value, name);
            }
        }

        [Fact]
        public void ClaudeRules_MentionSkillTools()
        {
            string rules = AIchatREVIT.Agent.RevitRules.Text;
            Assert.Contains(SkillToolProvider.ListSkillsName, rules);
            Assert.Contains(SkillToolProvider.ReadSkillName, rules);
        }

        [Fact]
        public void Addin_CopiesDefaultSkills_NextToTheDll()
        {
            string text = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "AIchatREVIT.Addin.csproj"));
            XDocument csproj = XDocument.Parse(text);
            XElement item = Assert.Single(csproj.Descendants("None"), e => ((string?)e.Attribute("Include") ?? string.Empty).StartsWith("DefaultSkills", StringComparison.Ordinal));
            Assert.Equal(@"DefaultSkills\**\SKILL.md", (string?)item.Attribute("Include"));
            Assert.StartsWith(SkillLocations.DefaultFolderName + @"\", (string?)item.Attribute("Link"));
            Assert.Equal("PreserveNewest", (string?)item.Attribute("CopyToOutputDirectory"));
            Assert.Contains(csproj.Descendants("ProjectReference"), r => ((string?)r.Attribute("Include") ?? string.Empty).EndsWith(@"AIchatREVIT.Skills.csproj", StringComparison.Ordinal));
        }
    }
}
