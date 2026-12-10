using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Nghiệm thu đợt N7 (lịch sử trò chuyện theo từng file dự án) qua đường thật: khung chat, <see cref="ClaudeCodeBackend"/> chạy
    /// Claude giả thành tiến trình, lịch sử ghi đĩa trong thư mục dữ liệu tạm của rig. Kiểm: đóng Revit rồi mở lại thì lịch sử
    /// của file hiện lại và lượt sau chạy <c>--resume</c> đúng mã phiên cũ; hai file mở xen kẽ không lẫn lịch sử, mỗi file nối
    /// lại đúng phiên của mình.
    /// </summary>
    public sealed class Nc7Tests
    {
        private const string SessionA = "0a0a0a0a-1111-4222-8333-0000000000a1";
        private const string SessionB = "0b0b0b0b-1111-4222-8333-0000000000b2";

        private static readonly ProjectIdentity FileA = Docs.File("doc:1", @"D:\DuAn\NhaPho.rvt", "11111111-0000-4000-8000-000000000001");
        private static readonly ProjectIdentity FileB = Docs.File("doc:2", @"D:\DuAn\VanPhong.rvt", "22222222-0000-4000-8000-000000000002");

        [Fact]
        public async Task ReopeningRevit_ShowsTheFileHistory_AndResumesTheSameClaudeSession()
        {
            string saved = Path.Combine(Path.GetTempPath(), "aichat-nc7-" + Guid.NewGuid().ToString("N"));
            try
            {
                // Lần mở Revit thứ nhất: một lượt chat trên file A, Claude Code mở phiên SessionA.
                using (var rig = new NghiemThuRig())
                {
                    ChatHistoryController history = AttachHistory(rig);
                    history.ActivateDocument(FileA);
                    await rig.SayAsync("Vẽ tường cho nhà phố", Script(SessionA, "@say Đã vẽ 4 tường."), wrap: false);
                    Assert.Equal(SessionA, rig.Backend.CurrentSessionId);
                    history.Flush();
                    CopyDirectory(Path.Combine(rig.DataDirectory, "history"), saved);
                }

                Assert.NotEmpty(Directory.GetFiles(saved, "*.json"));
                foreach (string file in Directory.GetFiles(saved))
                {
                    string text = File.ReadAllText(file);
                    Assert.DoesNotContain("NhaPho", text, StringComparison.OrdinalIgnoreCase); // tên file lịch sử là chuỗi băm,
                    Assert.DoesNotContain("NhaPho", Path.GetFileName(file), StringComparison.OrdinalIgnoreCase); // nội dung không ghi đường dẫn
                }

                // Lần mở Revit thứ hai: cùng thư mục dữ liệu, cùng bản add-in và quy tắc gửi Claude.
                using (var rig = new NghiemThuRig())
                {
                    CopyDirectory(saved, Path.Combine(rig.DataDirectory, "history"));
                    ChatHistoryController history = AttachHistory(rig);
                    history.ActivateDocument(FileA);

                    List<string> shown = Shown(rig.Chat);
                    Assert.Contains(shown, m => m.Contains("Vẽ tường cho nhà phố"));
                    Assert.Contains(shown, m => m.Contains("Đã vẽ 4 tường."));
                    Assert.Equal(SessionA, rig.Backend.CurrentSessionId);

                    Turn turn = await rig.SayAsync("Thêm cửa", Script(SessionA, "@echo-args"), wrap: false);
                    List<string> arguments = Arguments(turn);
                    Assert.Equal(SessionA, arguments[arguments.IndexOf("--resume") + 1]);
                }
            }
            finally
            {
                if (Directory.Exists(saved))
                {
                    Directory.Delete(saved, true);
                }
            }
        }

        [Fact]
        public async Task TwoFilesSwitchedBackAndForth_KeepTheirOwnHistoryAndSession()
        {
            using (var rig = new NghiemThuRig())
            {
                ChatHistoryController history = AttachHistory(rig);

                history.ActivateDocument(FileA);
                await rig.SayAsync("Câu của file A", Script(SessionA, "@say Trả lời cho A."), wrap: false);

                history.ActivateDocument(FileB);
                Assert.DoesNotContain(Shown(rig.Chat), m => m.Contains("file A") || m.Contains("cho A"));
                Assert.Null(rig.Backend.CurrentSessionId); // file B chưa có phiên: lượt đầu mở phiên mới
                Turn first = await rig.SayAsync("Câu của file B", Script(SessionB, "@echo-args"), wrap: false);
                Assert.DoesNotContain("--resume", Arguments(first));

                history.ActivateDocument(FileA);
                List<string> shownA = Shown(rig.Chat);
                Assert.Contains(shownA, m => m.Contains("Câu của file A"));
                Assert.DoesNotContain(shownA, m => m.Contains("file B"));
                Turn backToA = await rig.SayAsync("Tiếp file A", Script(SessionA, "@echo-args"), wrap: false);
                List<string> argsA = Arguments(backToA);
                Assert.Equal(SessionA, argsA[argsA.IndexOf("--resume") + 1]);

                history.ActivateDocument(FileB);
                List<string> shownB = Shown(rig.Chat);
                Assert.Contains(shownB, m => m.Contains("Câu của file B"));
                Assert.DoesNotContain(shownB, m => m.Contains("file A"));
                Turn backToB = await rig.SayAsync("Tiếp file B", Script(SessionB, "@echo-args"), wrap: false);
                List<string> argsB = Arguments(backToB);
                Assert.Equal(SessionB, argsB[argsB.IndexOf("--resume") + 1]);

                // Đóng file A rồi mở lại (khoá tài liệu mới trong phiên Revit): lịch sử đọc lại từ đĩa, vẫn đúng của A.
                history.CloseDocument(FileA.RuntimeKey);
                history.ActivateDocument(Docs.File("doc:3", @"D:\DuAn\NhaPho.rvt", "11111111-0000-4000-8000-000000000001"));
                List<string> reopened = Shown(rig.Chat);
                Assert.Contains(reopened, m => m.Contains("Tiếp file A"));
                Assert.DoesNotContain(reopened, m => m.Contains("file B"));
                Assert.Equal(SessionA, rig.Backend.CurrentSessionId);
                Assert.Equal(2, Directory.GetFiles(Path.Combine(rig.DataDirectory, "history"), "*.json").Length);
            }
        }

        private static ChatHistoryController AttachHistory(NghiemThuRig rig)
        {
            var history = new ChatHistoryController(
                new ChatHistoryStore(rig.DataDirectory),
                new MemoryChatHistorySettings(true),
                new ClaudeSessionMemory(rig.Backend));
            rig.Chat.AttachHistory(history);
            return history;
        }

        /// <summary>Một lượt của Claude giả với mã phiên riêng (dòng init và dòng result mang đúng mã đó).</summary>
        private static string[] Script(string sessionId, params string[] body)
        {
            var lines = new List<string> { StreamSamples.Init.Replace(StreamSamples.SessionId, sessionId) };
            lines.AddRange(body);
            lines.Add(StreamSamples.ResultSuccess.Replace(StreamSamples.SessionId, sessionId));
            return lines.ToArray();
        }

        /// <summary>Tham số dòng lệnh Claude giả nhận (tin <c>@echo-args</c>).</summary>
        private static List<string> Arguments(Turn turn)
        {
            return JsonParser.Parse(turn.Answer.Text).Items.Select(v => v.AsString!).ToList();
        }

        private static List<string> Shown(ChatViewModel chat) => chat.Messages.Select(m => m.Text).ToList();

        private static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            }
        }
    }
}
