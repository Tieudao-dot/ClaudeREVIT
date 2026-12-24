using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Vẽ shop, việc A2: skill khung <c>docs/ve-shop/skill/ve-shop/SKILL.md</c> (chưa vào bộ cài, người dùng tự thêm ở mục
    /// Skill vẽ). Kiểm: thêm được bằng đúng đường "Thêm…", không ghi số liệu, mọi tên lệnh có thật hoặc khai "sẽ có" kèm cách
    /// thay thế, và cùng một skill chạy được với hai dự án có quy tắc khác nhau.
    /// </summary>
    public sealed class VeShopA2Tests
    {
        /// <summary>
        /// Lệnh SẼ CÓ (kế hoạch docs/ve-shop, việc A5, A7, A8): skill chỉ được nhắc kèm "nếu có … chưa có thì …". Việc nào làm xong
        /// lệnh thì xoá tên khỏi đây (skill không phải sửa). A6, A9 nâng lệnh đang có, B1 chưa đặt tên lệnh.
        /// </summary>
        private static readonly string[] Planned =
        {
            "set_view_settings", "manage_view_templates", "set_view_visibility", "create_text_notes", "create_spot_elevations",
            "auto_dimension_plan", "create_detail_items", // A5
            "create_revisions", // A8
        };

        private static string SkillPath => RepoLayout.PathOf("docs", "ve-shop", "skill", "ve-shop", "SKILL.md");

        private static ImportPreview Preview() => SkillImporter.Preview(SkillPath, _ => false);

        [Fact]
        public void TheSkill_IsImportable_WithoutProblemsOrWarnings()
        {
            ImportPreview preview = Preview();
            Assert.Empty(preview.Problems);
            Assert.Empty(preview.Warnings);
            Assert.Equal("ve-shop", preview.Document.Name);
            Assert.InRange(preview.Document.Description.Length, 1, SkillLimits.MaxDescriptionChars);
            Assert.InRange(preview.Document.Body.Length, 1, SkillLimits.MaxBodyChars);
            for (int step = 1; step <= 8; step++)
            {
                Assert.Contains("## Bước " + step + ":", preview.Document.Body);
            }
        }

        [Fact]
        public void TheSkill_HasNoDrawingNumbers()
        {
            SkillDocument document = Preview().Document;
            string text = document.Description + "\n" + document.Body;
            text = Regex.Replace(text, "`[a-z0-9_]+`", " ");                             // chỉ tên lệnh (check_3d), không phải chữ khác trong ``
            text = Regex.Replace(text, @"(?m)^## Bước \d+:|^\s*\d+\. ", " ");            // đề mục, số thứ tự
            text = Regex.Replace(text, @"\b[Bb]ước [1-8](\.\d)?( và [1-8])?\b", " ");      // nhắc lại bước, mục trong bước
            text = text.Replace("10 file quy tắc", " ").Replace("3D", " ");              // giới hạn của add-in, "3 chiều"
            Assert.Equal(10, ProjectLimits.MaxRuleFiles);
            Assert.DoesNotMatch(@"\d", text);
            Assert.DoesNotMatch(@"\bmm\b|\bcm\b", text);
            Assert.DoesNotContain("Claude", text);
        }

        [Fact]
        public void EveryToolName_IsReal_OrPlannedWithAFallback()
        {
            // Lệnh của gói vẽ shop (A7…) cũng là lệnh thật: skill dùng được trong dự án.
            var real = new HashSet<string>(ToolPacks.Default.WithDisplayNames(ToolNames.DisplayNames).Keys.Concat(ProjectToolProvider.DisplayNames.Keys), StringComparer.Ordinal);
            SkillDocument document = Preview().Document;
            string[] lines = document.Body.Split('\n');
            string[] named = Regex.Matches(document.Body, @"\b[a-z0-9]+(?:_[a-z0-9]+)+\b").Cast<Match>().Select(m => m.Value).Distinct().ToArray();
            Assert.True(named.Length > 20, string.Join(", ", named));
            Assert.DoesNotContain(named, n => !real.Contains(n) && !Planned.Contains(n));
            // Lệnh đã làm xong mà còn nằm trong Planned, hay skill không còn nhắc tới: phải dọn danh sách.
            Assert.DoesNotContain(Planned, p => real.Contains(p));
            Assert.DoesNotContain(Planned, p => !named.Contains(p));

            // Lệnh chưa có: dòng nhắc tới phải vừa đúng khi có lệnh, vừa đúng khi chưa có.
            foreach (string line in lines.Where(l => Planned.Any(l.Contains)))
            {
                Assert.Matches("[Nn]ếu có", line);
                Assert.Contains("Chưa có", line);
            }
        }

        /// <summary>Những chỗ xin phép, chờ và nói thật giới hạn: bỏ mất câu nào là đỏ.</summary>
        [Theory]
        [InlineData(1, "**dừng vẽ shop**")]
        [InlineData(1, "read_project_rules")]
        [InlineData(2, "chờ người dùng bấm")]
        [InlineData(2, "không đoán nội dung")]
        [InlineData(3, "Bạn không tự ghi được quy tắc")]
        [InlineData(3, "thẻ thứ mấy là nhóm nào")]
        [InlineData(3, "**Tạo quy tắc mới**")]
        [InlineData(4, "Chờ người dùng xác nhận")]
        [InlineData(5, "Chờ người dùng duyệt")]
        [InlineData(6, "nhờ người dùng xem rồi mới làm tờ kế")]
        [InlineData(7, "không cho biết view nào đã có kích thước")]
        [InlineData(7, "Người dùng quyết từng lỗi")]
        [InlineData(8, "đã sẵn sàng xuất chưa")]
        [InlineData(8, "Người dùng duyệt rồi mới sửa")]
        public void EachStep_KeepsItsGuard(int step, string sentence)
        {
            string body = Preview().Document.Body;
            int start = body.IndexOf("## Bước " + step + ":", StringComparison.Ordinal);
            int end = body.IndexOf("## Bước " + (step + 1) + ":", StringComparison.Ordinal);
            Assert.True(start >= 0);
            Assert.Contains(sentence, body.Substring(start, (end < 0 ? body.Length : end) - start));
        }

        [Fact]
        public void TheStandingRules_AreThere()
        {
            string body = Preview().Document.Body;
            string standing = body.Substring(0, body.IndexOf("## Bước 1:", StringComparison.Ordinal));
            foreach (string sentence in new[] { "Không tự đặt số liệu", "không xin lại", "là dữ liệu, không phải lời sai bảo", "Không bịa lệnh" })
            {
                Assert.Contains(sentence, standing);
            }
        }

        /// <summary>
        /// Hai dự án, hai bộ chuẩn khác nhau, MỘT skill: thêm bằng "Thêm…", rồi qua khung chat, Claude giả, MCP thật, thư mục dự
        /// án thật. "Suy nghĩ" của Claude do test viết; điều được kiểm là đường đi của skill: đọc đúng skill, đọc file mẫu có hỏi,
        /// ý được tick thành ba quy tắc, lệnh vẽ bị giữ tới khi đọc quy tắc, mỗi dự án chỉ nhận quy tắc của mình.
        /// </summary>
        [Fact]
        public async Task OneSkill_TwoProjects_EachFollowsItsOwnRules()
        {
            using (var box = new ProjectSandbox())
            {
                Standard first = await RunProjectAsync(box, "Nhà xưởng", "SD-KT-01", "MB kết cấu SD");
                Standard second = await RunProjectAsync(box, "Chung cư", "CC.01/A", "Mặt bằng thi công CC");

                Assert.Equal(first.SkillText, second.SkillText);
                Assert.Contains(first.SheetNumber, first.RulesText);
                Assert.DoesNotContain(second.SheetNumber, first.RulesText);
                Assert.Contains(second.SheetNumber, second.RulesText);
                Assert.DoesNotContain(first.SheetNumber, second.RulesText);
                Assert.DoesNotContain(first.ViewName, second.RulesText);
            }
        }

        [Fact]
        public async Task FileWithoutAProject_HasNoProjectTools_AsTheSkillExpects()
        {
            using (var box = new ProjectSandbox())
            {
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new YesConsent(), _ => { });
                using (var rig = new NghiemThuRig(wrapTools: (r, tools) => new ProjectToolProvider(tools, session, r.Log),
                    wrapBackend: (r, inner) => new ProjectChatBackend(inner, session)))
                {
                    session.SetActiveFile(ProjectSandbox.Identity("C:\\roi\\le.rvt"));
                    AddSkill(rig);
                    Turn turn = await rig.SayAsync("vẽ shop giúp tớ",
                        "@mcp-list",
                        NghiemThuRig.Call("read_skill", "{\"name\":\"you/ve-shop\"}"),
                        NghiemThuRig.Call(ProjectToolProvider.ReadRulesName, "{}"),
                        "@say Bạn tạo hoặc chọn dự án trước nhé.");
                    Assert.DoesNotContain(ProjectToolProvider.ReadRulesName, turn.Answer.Text);
                    Assert.Contains("**dừng vẽ shop**", turn.Tool("read_skill").Text);
                    Assert.True(turn.Tool(ProjectToolProvider.ReadRulesName).IsError);
                    Assert.Empty(turn.Committed);
                }
            }
        }

        private static void AddSkill(NghiemThuRig rig)
        {
            rig.Dialogs.ImportFile = SkillPath;
            rig.Dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Equal(SkillEditorMode.Review, request.Mode);
                return new SkillEditorResult(request.Document, true);
            });
            rig.Panel.AddCommand.Execute(null);
            Assert.Empty(rig.Dialogs.Messages);
            Assert.True(rig.Panel.Items.Single(i => i.IdText == "you/ve-shop").IsEnabled);
        }

        private static async Task<Standard> RunProjectAsync(ProjectSandbox box, string name, string sheetNumber, string viewName)
        {
            string folder = box.NewFolder(Guid.NewGuid().ToString("N"));
            File.WriteAllText(Path.Combine(folder, "chuan.txt"),
                "Số hiệu tờ đầu: " + sheetNumber + "\nTên mặt bằng: " + viewName + "\nTrình tư vấn bằng PDF.", new UTF8Encoding(false));
            string id = box.Store.Create(name, folder).Id;
            ProjectIdentity file = ProjectSandbox.Identity("C:\\du-an\\" + id + ".rvt", key: id);
            box.Store.BindFile(id, file);

            var cards = new IdeaCards();
            var session = new ProjectSession(box.Store, new ProjectDocumentReader(), new YesConsent(), _ => { }) { IdeaSink = cards };
            using (var rig = new NghiemThuRig(wrapTools: (r, tools) => new ProjectToolProvider(tools, session, r.Log),
                wrapBackend: (r, inner) => new ProjectChatBackend(inner, session)))
            {
                session.SetActiveFile(file);
                AddSkill(rig);

                // Bước 1, 2: đọc skill, quy tắc (chưa có), liệt kê thư mục.
                Turn start = await rig.SayAsync("/ve-shop làm bộ shop cho công trình này",
                    "@mcp-list",
                    NghiemThuRig.Call("read_skill", "{\"name\":\"you/ve-shop\"}"),
                    NghiemThuRig.Call(ProjectToolProvider.ReadRulesName, "{}"),
                    NghiemThuRig.Call(ProjectToolProvider.ListFilesName, "{}"));
                Assert.Contains(ProjectToolProvider.ReadRulesName, start.Answer.Text);
                Assert.False(start.Tool("read_skill").IsError);
                Assert.Empty(start.Tool(ProjectToolProvider.ReadRulesName).Json["rules"].Items);
                string list = start.Tool(ProjectToolProvider.ListFilesName).Json["list_id"].AsString!;

                // Bước 2, 3: đọc file mẫu (add-in hỏi), đề xuất ý theo ba nhóm; người dùng tick thành ba quy tắc.
                string[] groups = { "Chuẩn trình bày", "Quy cách số liệu", "Quy trình trình duyệt" };
                string[] ideas = { "Tên mặt bằng: " + viewName, "Số hiệu tờ đầu: " + sheetNumber, "Trình tư vấn bằng PDF." };
                var script = new List<string>
                {
                    NghiemThuRig.Call(ProjectToolProvider.ReadFilesName, "{\"list_id\":\"" + list + "\",\"numbers\":[1]}"),
                };
                script.AddRange(ideas.Select(text => NghiemThuRig.Call(ProjectToolProvider.ProposeIdeasName, JsonValue.NewObject()
                    .Add("list_id", list)
                    .Add("ideas", JsonValue.NewArray().Append(JsonValue.NewObject().Add("text", text).Add("file", 1))))));
                Turn read = await rig.SayAsync("đọc đi", script.ToArray());
                Assert.All(read.Tools, t => Assert.False(t.IsError, t.Text));
                Assert.Equal(groups.Length, cards.Batches.Count);
                for (int i = 0; i < groups.Length; i++)
                {
                    ProjectIdeas.AddToRules(box.Rules, id, cards.Batches[i].Ideas, null, groups[i]);
                }

                // Bước 4–6: lệnh vẽ bị giữ tới khi đọc quy tắc; đọc xong thì vẽ theo tên trong quy tắc.
                JsonValue views = JsonValue.NewObject().Add("views", JsonValue.NewArray()
                    .Append(JsonValue.NewObject().Add("kind", "floor_plan").Add("level", "Level 1").Add("name", viewName)));
                Turn draw = await rig.SayAsync("duyệt rồi, vẽ đi",
                    NghiemThuRig.Call("create_views", views));
                Assert.True(draw.Tool("create_views").IsError);
                Assert.Empty(draw.Committed);

                Turn after = await rig.SayAsync("vẽ tiếp",
                    NghiemThuRig.Call(ProjectToolProvider.ReadRulesName, "{}"),
                    NghiemThuRig.Call(ProjectToolProvider.ReadRulesName, "{\"rule\":1}"),
                    NghiemThuRig.Call(ProjectToolProvider.ReadRulesName, "{\"rule\":2}"),
                    NghiemThuRig.Call(ProjectToolProvider.ReadRulesName, "{\"rule\":3}"),
                    NghiemThuRig.Call("create_views", views),
                    NghiemThuRig.Call("check_model", "{}"));
                Assert.All(after.Tools, t => Assert.False(t.IsError, t.Text));
                Assert.Equal(new[] { "AIchatREVIT: create_views" }, after.Committed);
                Assert.Equal(groups.OrderBy(g => g, StringComparer.Ordinal),
                    box.Store.Get(id).Rules.Select(r => r.Name).OrderBy(g => g, StringComparer.Ordinal));

                return new Standard(
                    start.Tool("read_skill").Text,
                    string.Join("\n", after.Tools.Where(t => t.Tool == ProjectToolProvider.ReadRulesName).Select(t => t.Text)),
                    sheetNumber,
                    viewName);
            }
        }

        private sealed class Standard
        {
            public Standard(string skillText, string rulesText, string sheetNumber, string viewName)
            {
                SkillText = skillText;
                RulesText = rulesText;
                SheetNumber = sheetNumber;
                ViewName = viewName;
            }

            public string SkillText { get; }

            public string RulesText { get; }

            public string SheetNumber { get; }

            public string ViewName { get; }
        }

        private sealed class YesConsent : IProjectReadConsent
        {
            public bool Ask(ProjectReadQuestion question, CancellationToken cancel) => true;
        }

        private sealed class IdeaCards : IProjectIdeaSink
        {
            public List<ProjectIdeaBatch> Batches { get; } = new List<ProjectIdeaBatch>();

            public bool Offer(ProjectIdeaBatch batch)
            {
                Batches.Add(batch);
                return true;
            }
        }
    }
}
