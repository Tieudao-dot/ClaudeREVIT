using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Test độc lập lỗi F5: bản giữ không bị lịch sử rỗng đè, nhật ký ghi khi bản giữ bị đè, và ca "mã tạo file đổi ở mỗi lần mở".
    /// </summary>
    public sealed partial class LichSuF5Tests
    {
        private void WriteJson(string json)
        {
            Directory.CreateDirectory(Store.Directory);
            File.WriteAllText(Json, json, new UTF8Encoding(false));
        }

        private static string Now => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);

        private static string Message(string role, string text) => "{\"role\":\"" + role + "\",\"text\":\"" + text + "\"}";

        /// <summary>File đọc được một phần: tin cuộc đang mở như đã cho, một cuộc đã cất hỏng (thiếu mã) mang các tin đã cho.</summary>
        private static string Partly(string guid, string active, string damaged) =>
            "{\"format\":1,\"creationGuid\":\"" + guid + "\",\"lastOpened\":\"" + Now + "\",\"messages\":[" + active
            + "],\"archived\":[{\"id\":\"hong\",\"messages\":[" + damaged + "]}]}";

        /// <summary>Bản giữ sẵn có chứa "cau cu" (file mã Old bị file mã New thay).</summary>
        private async Task<byte[]> ExistingCopy()
        {
            await Session(Old, "cau cu");
            await Session(New, "cau moi");
            Assert.True(Has(Kept, "cau cu"));
            return File.ReadAllBytes(Kept);
        }

        private async Task<HistoryChat> OpenAndType(string guid)
        {
            var window = new HistoryChat(_temp.Path);
            Go(window, Doc(guid));
            await window.SayAsync("cau sau");
            window.History.Flush();
            return window;
        }

        [Theory]
        [InlineData(Old)] // cùng mã: chỉ đường chép bản hỏng một phần
        [InlineData(Third)] // khác mã: cả đường chép bản hỏng và đường giữ trước khi thay
        public async Task APartlyDamagedHistoryWithoutAnyCustomerText_NeverOverwritesTheKeptCopy(string openedAs)
        {
            byte[] kept = await ExistingCopy();
            WriteJson(Partly(Old, Message("assistant", "chi tro ly"), Message("system", "thong bao")));

            await OpenAndType(openedAs);

            Assert.Equal(kept, File.ReadAllBytes(Kept));
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task APartlyDamagedHistoryWhoseDamagedPartHasCustomerText_NeverOverwritesAReadableKeptCopy()
        {
            byte[] kept = await ExistingCopy();
            WriteJson(Partly(Old, Message("assistant", "chi tro ly"), Message("user", "cau trong phan hong")));

            await OpenAndType(Old);

            Assert.Equal(kept, File.ReadAllBytes(Kept));
        }

        [Fact]
        public async Task APartlyDamagedHistoryWithoutCustomerText_IsStillKeptWhenThereIsNoCopyYet()
        {
            WriteJson(Partly(Old, Message("assistant", "chi tro ly"), Message("system", "thong bao")));

            await OpenAndType(Old);

            Assert.True(Has(Kept, "chi tro ly"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   \r\n\t  ")]
        [InlineData("\0\0\0\0\0\0\0\0")]
        public async Task ABlankFile_NeverOverwritesTheKeptCopy(string content)
        {
            byte[] kept = await ExistingCopy();
            WriteJson(content);

            await OpenAndType(New);

            Assert.Equal(kept, File.ReadAllBytes(Kept));
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task AFileWithABrokenDateButOnlyAssistantMessages_NeverOverwritesTheKeptCopy()
        {
            byte[] kept = await ExistingCopy();
            WriteJson("{\"format\":1,\"lastOpened\":\"sai\",\"messages\":[" + Message("assistant", "a") + "]}");

            await OpenAndType(New);

            Assert.Equal(kept, File.ReadAllBytes(Kept));
        }

        /// <summary>Chốt 23/12/2026 "Không đè": file hỏng không đọc được nội dung không đè bản giữ còn đọc được.</summary>
        [Fact]
        public async Task AnUnreadableGarbageFile_NeverReplacesAReadableKeptCopy()
        {
            byte[] kept = await ExistingCopy();
            WriteJson("{\"format\":1,\"messages\":[{\"role\":\"user\",\"text\":\"do");

            await OpenAndType(New);

            Assert.Equal(kept, File.ReadAllBytes(Kept));
            Assert.True(Has(Json, "cau sau"));
        }

        [Fact]
        public async Task TheJournal_SaysWhenAKeptCopyIsOverwritten()
        {
            var lines = new List<string>();
            var journal = new HistoryJournal(lines.Add);
            async Task Run(string guid, string text)
            {
                var window = new HistoryChat(_temp.Path);
                window.History.AttachJournal(journal);
                Go(window, Doc(guid));
                await window.SayAsync(text);
                window.History.Flush();
            }

            List<string> Copies() => lines.Where(l => l.StartsWith("kept", StringComparison.Ordinal)).ToList();

            await Run(Old, "cau bi mat 1");
            Assert.Empty(Copies());
            await Run(New, "cau bi mat 2");
            Assert.Equal("kept | key=" + Code + " | why=replaced", Assert.Single(Copies()));
            lines.Clear();
            await Run(Third, "cau bi mat 3");
            Assert.Equal("kept-overwritten | key=" + Code + " | why=replaced", Assert.Single(Copies()));
            lines.Clear();
            File.WriteAllText(Kept, "ban giu cung hong"); // bản giữ còn đọc được thì file hỏng không đè (chốt 23/12)
            WriteJson("rac bi mat");
            await Run(Third, "cau bi mat 4");
            Assert.Equal("kept-overwritten | key=" + Code + " | why=damaged", Assert.Single(Copies()));
            lines.Clear();
            File.WriteAllText(Kept, "ban giu cung hong");
            WriteJson(Partly(Third, Message("user", "cau bi mat 5"), Message("user", "cau bi mat 6")));
            await Run(Third, "cau bi mat 7");
            Assert.Equal("kept-overwritten | key=" + Code + " | why=partly", Assert.Single(Copies()));
            Assert.DoesNotContain(lines, l => l.Contains("bi mat") || l.Contains("Nha A"));
        }

        /// <summary>Ghi hụt sau khi đã giữ rồi thử lại: không báo "đè bản giữ" cho chính bản vừa giữ.</summary>
        [Fact]
        public async Task ARetriedWrite_DoesNotReportOverwritingItsOwnCopy()
        {
            await Session(Old, "cau cu");
            var lines = new List<string>();
            HistoryChat window = Window();
            window.History.AttachJournal(new HistoryJournal(lines.Add));
            int fails = 1;
            Action<string, string> replace = window.Store.Replace;
            window.Store.Replace = (temporary, path) =>
            {
                if (fails-- > 0)
                {
                    throw new IOException("gia");
                }

                replace(temporary, path);
            };
            Go(window, Doc(New));
            await Say(window, "cau moi");

            Assert.True(Has(Json, "cau moi"));
            Assert.Single(lines, l => l.StartsWith("kept", StringComparison.Ordinal));
        }

        /// <summary>
        /// Giới hạn đã biết (chỉ giữ một bản): nếu Revit trả mã tạo file khác ở MỖI lần mở thì sau 4 lần mở có chat, đĩa còn lần cuối,
        /// bản giữ còn lần liền trước, hai lần đầu mất; khung chat không bao giờ hiện lại lịch sử cũ.
        /// </summary>
        [Fact]
        public async Task ANewCreationCodeOnEveryOpen_KeepsOnlyTheLastTwoSessions_TheEarlierOnesAreGone()
        {
            string[] codes = { Old, New, Third, Fourth };
            for (int i = 0; i < codes.Length; i++)
            {
                var window = new HistoryChat(_temp.Path);
                Go(window, Doc(codes[i]));
                Assert.DoesNotContain(window.Chat.Messages, m => m.Text.StartsWith("lan ", StringComparison.Ordinal));
                await window.SayAsync("lan " + (i + 1));
                window.History.Flush();
            }

            Assert.True(Has(Json, "lan 4"));
            Assert.True(Has(Kept, "lan 3"));
            foreach (string file in Directory.GetFiles(Store.Directory))
            {
                string content = Read(file);
                Assert.DoesNotContain("\"lan 1\"", content);
                Assert.DoesNotContain("\"lan 2\"", content);
            }
        }

        [Fact]
        public async Task ARuntimeKeyReusedAfterClose_DoesNotInheritTheClosedDocumentsPath()
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau cua file A");
            revit.Close(Facts());

            revit.Router.ViewActivated(Facts(path: "", guid: New));

            Assert.Empty(revit.FromUser);
            await revit.Window.SayAsync("cau file moi");
            revit.Router.ApplicationClosing();
            Assert.False(Has(Json, "cau file moi"));
        }

        /// <summary>Lịch sử cũ chỉ còn câu của khách ở cuộc đã cất (đã bấm "Cuộc mới" rồi đóng): vẫn phải giữ.</summary>
        [Fact]
        public async Task CustomerTextOnlyInAnEarlierConversation_IsStillKept()
        {
            HistoryChat first = Window();
            Go(first, Doc(Old));
            await Say(first, "cau da cat");
            first.Chat.NewConversation();
            _queue.Pump();
            first.History.Flush();

            await Session(New, "cau moi");

            Assert.True(Has(Kept, "cau da cat"));
        }

        [Theory]
        [InlineData("central")]
        [InlineData("cloud")]
        public async Task AFailedReadOfTheCentralOrCloudFields_KeepsTheSameHistory(string kind)
        {
            DocumentFacts Full() => new DocumentFacts
            {
                RuntimeKey = "doc:1", PathName = @"C:\Local\Nha A_user.rvt", CreationGuid = Old, Title = "t",
                IsWorkshared = kind == "central", CentralPath = kind == "central" ? @"\\srv\Nha A.rvt" : null,
                IsCloud = kind == "cloud", CloudModelGuid = kind == "cloud" ? Fourth : null,
            };
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Full());
            await revit.Window.SayAsync("cau 1");
            string key = revit.Window.History.ActiveProject!.HistoryCode!;

            DocumentFacts failed = Full();
            failed.IsWorkshared = false;
            failed.CentralPath = null;
            failed.IsCloud = kind == "cloud";
            failed.CloudModelGuid = null;
            revit.Router.ViewActivated(failed);

            Assert.Equal(key, revit.Window.History.ActiveProject!.HistoryCode);
            Assert.Equal(new[] { "cau 1" }, revit.FromUser);
        }

        [Fact]
        public async Task APathThatArrivesAfterTheCustomerTyped_KeepsTheScreenAndMergesBothHistories()
        {
            await Session(Old, "cau cu");
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts(path: ""));
            await revit.Window.SayAsync("cau moi go");

            revit.Router.ViewActivated(Facts());

            Assert.Equal(new[] { "cau moi go" }, revit.FromUser);
            revit.Router.ApplicationClosing();
            Assert.True(Has(Json, "cau moi go"));
            Assert.True(Has(Json, "cau cu"));
        }

        [Fact]
        public async Task APathThatArrivesWhileTheFirstAnswerIsRunning_DoesNotClearTheScreen()
        {
            await Session(Old, "cau cu");
            var revit = new Revit(_temp.Path, dispatcher: _queue); // như WPF: chưa có lần đọc màn hình nào khi lượt đang chạy
            revit.Router.ViewActivated(Facts(path: ""));
            revit.Window.Backend.Gate = new TaskCompletionSource<bool>();
            revit.Window.Chat.InputText = "cau dang chay";
            revit.Window.Chat.Send();

            revit.Router.DocumentOpened(Facts());

            Assert.Equal(new[] { "cau dang chay" }, revit.FromUser);
            revit.Window.Backend.Gate.SetResult(true);
            await revit.Window.Chat.CurrentTurn;
            _queue.Pump();
            revit.Router.ApplicationClosing();
            Assert.Equal(new[] { "cau dang chay" }, revit.FromUser);
            Assert.True(Has(Json, "cau dang chay"));
            Assert.True(Has(Json, "cau cu"));
        }

        [Fact]
        public async Task ApplicationClosing_WritesWhatCouldNotBeWrittenBefore()
        {
            var revit = new Revit(_temp.Path, dispatcher: _queue);
            revit.Router.ViewActivated(Facts());
            Action<string, string> replace = revit.Window.Store.Replace;
            await Say(revit.Window, "cau 1");
            revit.Window.Store.Replace = (temporary, path) => throw new IOException("gia");
            await Say(revit.Window, "cau 2");
            Assert.False(Has(Json, "cau 2"));
            revit.Window.Store.Replace = replace;

            revit.Router.ApplicationClosing();

            Assert.True(Has(Json, "cau 2"));
        }

        [Fact]
        public void ASaveBeforeTheChatPaneExists_IsFollowed_WhenThePaneAttaches()
        {
            var revit = new Revit(_temp.Path, attach: false);
            revit.Router.ViewActivated(Facts(path: ""));
            revit.Router.DocumentSaved(Facts(), savedAs: true);

            revit.Router.Attach(revit.Window.History);

            Assert.Equal(Code, revit.Window.History.ActiveProject!.HistoryCode);
        }

        [Fact]
        public void ShutdownBeforeTheChatPane_AndTwice_DoesNothing()
        {
            var router = new HistoryEventRouter();
            router.ViewActivated(Facts());
            router.Shutdown();
            router.Shutdown();

            Assert.False(File.Exists(Json));
        }
    }
}
