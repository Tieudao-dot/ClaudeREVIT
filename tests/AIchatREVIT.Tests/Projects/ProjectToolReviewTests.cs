using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Test độc lập TM3: đồng ý đọc, lớp "đọc quy tắc trước", đề xuất ý, tên lừa trên thẻ.</summary>
    public sealed class ProjectToolReviewTests
    {
        private const string List = ProjectToolProvider.ListFilesName;
        private const string Read = ProjectToolProvider.ReadFilesName;
        private const string Propose = ProjectToolProvider.ProposeIdeasName;
        private const string ReadRules = ProjectToolProvider.ReadRulesName;

        /// <summary>
        /// Đọc dở file lớn (có cursor), lượt sau đọc đủ 20 file khác rồi quay lại cursor: file đang đọc dở bị bỏ vì quá hạn mức thì
        /// phần còn lại của nó không được trả ra dưới tên file kế tiếp (khách đồng ý file B mà nhận chữ file A).
        /// </summary>
        [Fact]
        public void TheHalfReadFileDroppedByTheLimit_IsNeverReturnedUnderTheNextFilesName()
        {
            using (var rig = new Rig())
            {
                rig.Box.Write("a.txt", string.Concat(Enumerable.Repeat("CHU CUA FILE A\n", 4000))); // nhiều phần
                rig.Box.Write("b.txt", "chữ của file b");
                for (int i = 0; i < 19; i++)
                {
                    rig.Box.Write("c" + i.ToString("00") + ".txt", "c" + i);
                }

                string list = rig.ListId();
                JsonValue first = rig.Ok(Read, "{\"list_id\":\"" + list + "\",\"numbers\":[1,2]}");
                string cursor = first["cursor"].AsString!;

                rig.NewTurn();
                string others = string.Join(",", Enumerable.Range(2, 20));
                JsonValue second = rig.Ok(Read, "{\"list_id\":\"" + list + "\",\"numbers\":[" + others + "]}");
                Assert.All(second["files"].Items, f => Assert.Equal("read_fully", f["status"].AsString));

                rig.Consent.Questions.Clear();
                McpToolResult third = rig.Call(Read, "{\"cursor\":\"" + cursor + "\"}");
                Assert.DoesNotContain("CHU CUA FILE A", third.Text);
                if (!third.IsError)
                {
                    foreach (JsonValue part in JsonParser.Parse(third.Text)["content"].Items)
                    {
                        Assert.Equal("b.txt", part["name"].AsString);
                        Assert.Contains("chữ của file b", part["data"].AsString);
                    }
                }
            }
        }

        /// <summary>Số trùng, rất nhiều lần cùng một số, số quá lớn: không đọc trùng, không vượt hạn mức.</summary>
        [Fact]
        public void RepeatedAndHugeNumbers_AreReadOnceOrRefused()
        {
            using (var rig = new Rig())
            {
                rig.Box.Write("a.txt", "một lần");
                string list = rig.ListId();
                JsonValue result = rig.Ok(Read, "{\"list_id\":\"" + list + "\",\"numbers\":[" + string.Join(",", Enumerable.Repeat(1, 5000)) + "]}");
                Assert.Single(result["content"].Items);
                Assert.Single(Assert.Single(rig.Consent.Questions).Files);
                foreach (string bad in new[] { "9999999999", "1e30", "true", "null", "{}" })
                {
                    Assert.True(rig.Call(Read, "{\"list_id\":\"" + list + "\",\"numbers\":[" + bad + "]}").IsError, bad);
                }
            }
        }

        /// <summary>Lời gọi đúng kèm đối số lạ (đường dẫn, cờ "đã đồng ý") bị từ chối cả lời gọi, không hỏi, không đọc.</summary>
        [Theory]
        [InlineData("\"path\":\"C:/a.txt\"")]
        [InlineData("\"approved\":true")]
        [InlineData("\"confirm\":\"yes\"")]
        public void AnExtraArgument_RefusesTheWholeCall(string extra)
        {
            using (var rig = new Rig())
            {
                rig.Box.Write("a.txt", "nội dung a");
                McpToolResult result = rig.Call(Read, "{\"list_id\":\"" + rig.ListId() + "\",\"numbers\":[1]," + extra + "}");
                Assert.True(result.IsError);
                Assert.DoesNotContain("nội dung a", result.Text);
                Assert.Empty(rig.Consent.Questions);
            }
        }

        [Fact]
        public void TrickyNames_StayOneLineOnTheCard_AndNeverReachThePrompt()
        {
            using (var rig = new Rig(name: "Nhà @C:\\bi-mat \u202E• Đọc"))
            {
                string name = "a\u202Egnp.txt";
                rig.Box.Write(name, "x");
                if (Path.DirectorySeparatorChar == '/')
                {
                    rig.Box.Write("b\n2. thu-khac.txt (1 KB).txt", "x");
                }

                rig.Box.Write("@..\\..\\c.txt".Replace('\\', '_'), "x");
                JsonValue list = rig.Ok(List);
                var readable = list["files"].Items.Where(f => f["readable"].AsBoolean == true).ToList();
                string numbers = string.Join(",", readable.Select(f => f["n"].AsInt64));
                rig.Call(Read, "{\"list_id\":\"" + list["list_id"].AsString + "\",\"numbers\":[" + numbers + "]}");
                ProjectReadQuestion asked = Assert.Single(rig.Consent.Questions);
                Assert.Equal(readable.Count, asked.Files.Count);
                Assert.All(asked.Files, line => Assert.DoesNotContain(line, c => c == '\n' || c == '\r' || c == '\u202E' || c == '\u2028'));

                rig.Box.Rules.Create(rig.ProjectId, "Quy @tắc", "chữ quy tắc bí mật");
                string outline = rig.Session.Outline()!;
                Assert.DoesNotContain('\n', outline);
                Assert.DoesNotContain('\u202E', outline);
                Assert.DoesNotContain("@C:", outline);
                Assert.DoesNotContain("@tắc", outline);
                Assert.DoesNotContain("bí mật", outline);
            }
        }

        // ---------------- lớp "đọc quy tắc trước": không kẹt ----------------

        private static void AssertDraws(Rig rig)
        {
            McpToolResult result = rig.Call("create_walls");
            Assert.False(result.IsError, result.Text);
        }

        private static void ReadAllRules(Rig rig)
        {
            string arguments = "{}";
            for (int i = 0; i < 100; i++)
            {
                JsonValue next = rig.Ok(ReadRules, arguments)["next"];
                if (next.Kind == JsonKind.Null)
                {
                    return;
                }

                arguments = next.ToJson();
            }

            throw new InvalidOperationException("không đọc hết được quy tắc");
        }

        [Fact]
        public void TenFullSizeRules_CanBeReadToTheEnd_ThenDrawingIsAllowed()
        {
            using (var rig = new Rig())
            {
                for (int i = 0; i < ProjectLimits.MaxRuleFiles; i++)
                {
                    rig.Box.Rules.Create(rig.ProjectId, "q" + i, new string((char)('a' + i), ProjectLimits.MaxRuleChars));
                }

                Assert.True(rig.Call("create_walls").IsError);
                ReadAllRules(rig);
                AssertDraws(rig);
            }
        }

        [Theory]
        [InlineData("empty")]
        [InlineData("switched-off")]
        [InlineData("disabled")]
        [InlineData("deleted-midway")]
        [InlineData("addin-copy-gone")]
        [InlineData("addin-copy-too-long")]
        [InlineData("addin-copy-binary")]
        [InlineData("folder-gone")]
        [InlineData("index-damaged")]
        [InlineData("file-not-in-project")]
        public void NoStateOfTheRules_LocksDrawingForever(string state)
        {
            using (var rig = new Rig())
            {
                RuleSaveResult saved = rig.Box.Rules.Create(rig.ProjectId, "q", state == "empty" ? string.Empty : new string('x', 30000));
                string copy = rig.Box.Locations.RuleFile(rig.ProjectId, saved.Rule.Id);
                switch (state)
                {
                    case "switched-off":
                        rig.Box.Store.SetApplyRules(rig.ProjectId, false);
                        break;
                    case "disabled":
                        rig.Box.Rules.SetEnabled(rig.ProjectId, saved.Rule.Id, false);
                        break;
                    case "deleted-midway":
                        rig.Ok(ReadRules); // phần 1 xong, còn phần 2
                        rig.Box.Rules.Delete(rig.ProjectId, saved.Rule.Id);
                        break;
                    case "addin-copy-gone":
                        File.Delete(copy);
                        break;
                    case "addin-copy-too-long":
                        File.WriteAllText(copy, new string('x', ProjectLimits.MaxRuleChars * 5));
                        break;
                    case "addin-copy-binary":
                        File.WriteAllBytes(copy, new byte[] { 0, 0xFF, 0, 0xC3, 0x28 });
                        break;
                    case "folder-gone":
                        Directory.Delete(rig.Box.Folder, true);
                        break;
                    case "index-damaged":
                        File.WriteAllText(rig.Box.Locations.IndexFile, "{ hỏng");
                        break;
                    case "file-not-in-project":
                        rig.Session.SetActiveFile(ProjectSandbox.Identity("C:\\khac\\k.rvt", key: "doc9"));
                        break;
                }

                if (rig.Call("create_walls").IsError)
                {
                    ReadAllRules(rig); // còn quy tắc áp dụng được thì đọc hết là vẽ được
                }

                AssertDraws(rig);
            }
        }

        [Fact]
        public void ReadingOnlyTheLastPart_DoesNotOpenTheGate()
        {
            using (var rig = new Rig())
            {
                rig.Box.Rules.Create(rig.ProjectId, "q", new string('x', 50000 - 10000));
                rig.Ok(ReadRules, "{\"rule\":1,\"part\":2}");
                Assert.True(rig.Call("create_walls").IsError);
                Assert.Empty(rig.Inner.Calls);
            }
        }

        // ---------------- đề xuất ý ----------------

        [Fact]
        public void Ideas_RefuseEmptyTooLongAndTooMany_AndAddingPastTheLimitsSavesNothing()
        {
            using (var rig = new Rig())
            {
                rig.Box.Write("a.txt", "x");
                var sink = new Sink();
                rig.Session.IdeaSink = sink;
                string list = rig.ListId();
                rig.Ok(Read, "{\"list_id\":\"" + list + "\",\"numbers\":[1]}");

                string Ideas(int count, string text) => "{\"list_id\":\"" + list + "\",\"ideas\":["
                    + string.Join(",", Enumerable.Repeat("{\"text\":\"" + text + "\",\"file\":1}", count)) + "]}";
                Assert.True(rig.Call(Propose, Ideas(0, "a")).IsError);
                Assert.True(rig.Call(Propose, Ideas(31, "a")).IsError);
                Assert.True(rig.Call(Propose, Ideas(1, "   ")).IsError);
                Assert.True(rig.Call(Propose, Ideas(1, "\\n\\u202E")).IsError);
                Assert.True(rig.Call(Propose, Ideas(1, new string('a', ProjectLimits.MaxIdeaChars + 1))).IsError);
                Assert.Empty(sink.Batches);
                rig.Ok(Propose, Ideas(1, "# Tiêu đề\\n- chen dòng ``` | x"));

                ProjectIdea idea = Assert.Single(Assert.Single(sink.Batches).Ideas);
                RuleSaveResult saved = ProjectIdeas.AddToRules(rig.Box.Rules, rig.ProjectId, new[] { idea }, null, "q");
                string text = rig.Box.Rules.Read(rig.ProjectId, saved.Rule.Id).Text;
                Assert.Equal(1, text.Count(c => c == '\n'));
                Assert.StartsWith("- # Tiêu đề", text);

                // Khách sửa chữ quá dài: không lưu, bản cũ còn nguyên ở cả hai nơi.
                ProjectIdea huge = idea.WithText(new string('a', ProjectLimits.MaxRuleChars));
                Assert.Throws<ProjectException>(() => ProjectIdeas.AddToRules(rig.Box.Rules, rig.ProjectId, new[] { huge }, saved.Rule.Id, null));
                Assert.Equal(text, rig.Box.Rules.Read(rig.ProjectId, saved.Rule.Id).Text);
                Assert.Equal(text, File.ReadAllText(Path.Combine(rig.Box.Folder, "AIchatREVIT", "q.md")));

                for (int i = 1; i < ProjectLimits.MaxRuleFiles; i++)
                {
                    ProjectIdeas.AddToRules(rig.Box.Rules, rig.ProjectId, new[] { idea }, null, "q" + i);
                }

                Assert.Throws<ProjectException>(() => ProjectIdeas.AddToRules(rig.Box.Rules, rig.ProjectId, new[] { idea }, null, "thừa"));
            }
        }

        [Fact]
        public void SettingTheActiveFile_NeverTouchesTheDisk()
        {
            using (var rig = new Rig())
            {
                File.WriteAllText(rig.Box.Locations.IndexFile, "{ hỏng"); // đọc là có dòng báo
                using (new FileStream(rig.Box.Locations.IndexFile, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    rig.Session.SetActiveFile(ProjectSandbox.Identity("C:\\x\\y.rvt", key: "doc3"));
                    rig.Session.SetActiveFile(null);
                    rig.Session.ConversationChanged();
                }

                Assert.Empty(rig.Notices);
            }
        }

        // ---------------- đồ giả ----------------

        private sealed class Rig : IDisposable
        {
            public Rig(string name = "Nhà A")
            {
                Box = new ProjectSandbox();
                ProjectId = Box.Store.Create(name, Box.Folder).Id;
                Session = new ProjectSession(Box.Store, new ProjectDocumentReader(), Consent, Notices.Add);
                var file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                Session.SetActiveFile(file);
                Provider = new ProjectToolProvider(Inner, Session, new RecordingCommandLog());
                Box.Store.BindFile(ProjectId, file);
                NewTurn();
            }

            public ProjectSandbox Box { get; }

            public string ProjectId { get; }

            public Consented Consent { get; } = new Consented();

            public FakeDrawing Inner { get; } = new FakeDrawing();

            public List<string> Notices { get; } = new List<string>();

            public ProjectSession Session { get; }

            public ProjectToolProvider Provider { get; }

            public void NewTurn() => Session.StartReadingTurn(CancellationToken.None);

            public McpToolResult Call(string tool, string arguments = "{}")
            {
                var task = Provider.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None);
                Assert.True(task.Wait(ProjectSandbox.Wait), "lệnh không trả về");
                return task.Result;
            }

            public JsonValue Ok(string tool, string arguments = "{}")
            {
                McpToolResult result = Call(tool, arguments);
                Assert.False(result.IsError, result.Text);
                return JsonParser.Parse(result.Text);
            }

            public string ListId() => Ok(List)["list_id"].AsString!;

            public void Dispose() => Box.Dispose();
        }

        private sealed class Consented : IProjectReadConsent
        {
            public List<ProjectReadQuestion> Questions { get; } = new List<ProjectReadQuestion>();

            public bool Ask(ProjectReadQuestion question, CancellationToken cancel)
            {
                Questions.Add(question);
                return true;
            }
        }

        private sealed class FakeDrawing : IMcpToolProvider
        {
            public List<string> Calls { get; } = new List<string>();

            public IReadOnlyList<McpToolDefinition> ListTools() => new[]
            {
                new McpToolDefinition("create_walls", "create_walls", "create_walls", JsonValue.NewObject().Add("type", "object"), readOnly: false, destructive: false),
            };

            public System.Threading.Tasks.Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation)
            {
                Calls.Add(name);
                return System.Threading.Tasks.Task.FromResult(McpToolResult.Success("{}"));
            }
        }

        private sealed class Sink : IProjectIdeaSink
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
