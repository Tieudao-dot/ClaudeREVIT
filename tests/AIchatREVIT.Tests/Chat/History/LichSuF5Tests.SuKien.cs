using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Lỗi F5, phần S3 và S4: mô phỏng đúng thứ tự sự kiện của Revit qua <see cref="HistoryEventRouter"/>.</summary>
    public sealed partial class LichSuF5Tests
    {
        private static DocumentFacts Facts(string? path = FilePath, string? guid = Old, string runtimeKey = "doc:1") =>
            new DocumentFacts { RuntimeKey = runtimeKey, PathName = path, CreationGuid = guid, Title = path == null || path.Length == 0 ? "Project1" : "t" };

        /// <summary>Một phiên Revit: khung chat và bộ nhận sự kiện.</summary>
        private sealed class Revit
        {
            public readonly HistoryChat Window;
            public readonly HistoryEventRouter Router;
            private int _documentId;

            public Revit(string directory, bool attach = true, HistoryJournal? journal = null, AIchatREVIT.Chat.Mvvm.IUiDispatcher? dispatcher = null)
            {
                Router = new HistoryEventRouter(journal);
                Window = new HistoryChat(directory, dispatcher: dispatcher);
                if (attach)
                {
                    Router.Attach(Window.History);
                }
            }

            public void Close(DocumentFacts facts, bool succeeded = true)
            {
                int id = ++_documentId;
                Router.DocumentClosing(id, facts);
                Router.DocumentClosed(id, succeeded);
            }

            public System.Collections.Generic.List<string> FromUser =>
                Window.Chat.Messages.Where(m => m.Role == AIchatREVIT.Chat.ViewModels.ChatRole.User).Select(m => m.Text).ToList();
        }

        [Theory]
        [InlineData("opened")]
        [InlineData("activated")]
        [InlineData("closing")]
        public async Task APathThatArrivesAfterTheFirstViewActivated_ShowsTheHistoryOfTheFile(string how)
        {
            await Session(Old, "cau cu");
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts(path: ""));
            Assert.Empty(revit.FromUser);

            if (how == "opened")
            {
                revit.Router.DocumentOpened(Facts());
            }
            else if (how == "activated")
            {
                revit.Router.ViewActivated(Facts());
            }
            else
            {
                revit.Router.DocumentClosing(7, Facts());
            }

            Assert.Equal(new[] { "cau cu" }, revit.FromUser);
            revit.Router.ApplicationClosing();
            Assert.True(Has(Json, "cau cu"));
            Assert.False(File.Exists(Kept));
        }

        [Fact]
        public async Task ACreationCodeThatReadsDifferentlyAtFirst_ShowsTheHistoryOnceItIsRight()
        {
            await Session(Old, "cau cu");
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts(guid: New));
            Assert.Empty(revit.FromUser);

            revit.Router.ViewActivated(Facts());

            Assert.Equal(new[] { "cau cu" }, revit.FromUser);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public async Task AReadThatMomentarilyFails_DoesNotTurnASavedFileIntoAnUnsavedOne(string? path)
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau 1");

            revit.Router.ViewActivated(Facts(path: path, guid: null));
            await revit.Window.SayAsync("cau 2");

            Assert.True(revit.Window.History.ActiveProject!.IsSaved);
            Assert.Equal(Old, revit.Window.History.ActiveProject.CreationGuid);
            Assert.True(Has(Json, "cau 2"));
            Assert.Contains(Old, Read(Json));
        }

        [Fact]
        public async Task AMomentarilyFailingSave_KeepsThePath()
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts());
            revit.Router.DocumentSaved(Facts(path: ""), savedAs: false);
            await revit.Window.SayAsync("cau 1");

            Assert.True(Has(Json, "cau 1"));
        }

        [Fact]
        public async Task ALinkedFileOpenedInTheBackground_DoesNotTakeOverTheChat()
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau 1");

            revit.Router.DocumentOpened(Facts(@"C:\Du an\Link.rvt", New, "doc:9"));
            await revit.Window.SayAsync("cau 2");

            Assert.Equal("Nha A.rvt", revit.Window.History.ActiveProject!.DisplayName);
            Assert.Equal(new[] { "cau 1", "cau 2" }, revit.FromUser);
            Assert.True(Has(Json, "cau 2"));
        }

        [Fact]
        public async Task OpenedAndClosedWithoutTyping_LosesNothing()
        {
            await Session(Old, "cau cu");
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts(path: ""));
            revit.Router.DocumentOpened(Facts());

            revit.Close(Facts());

            Assert.True(Has(Json, "cau cu"));
            Assert.False(File.Exists(Kept));
        }

        [Fact]
        public async Task ANewFileSavedAtThePrompt_AfterApplicationClosing_IsStillWritten()
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts(path: ""));
            await revit.Window.SayAsync("cau 1");

            revit.Router.ApplicationClosing();
            revit.Router.DocumentClosing(1, Facts(path: ""));
            revit.Router.DocumentSaved(Facts(), savedAs: true);
            revit.Router.DocumentClosed(1, true);

            Assert.True(Has(Json, "cau 1"));
        }

        [Fact]
        public async Task ExitThatIsCancelled_KeepsSavingAfterwards()
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau 1");

            revit.Router.ApplicationClosing();
            revit.Close(Facts(), succeeded: false);
            await revit.Window.SayAsync("cau 2");

            Assert.True(Has(Json, "cau 2"));
        }

        [Fact]
        public async Task ACancelledClose_KeepsTheConversation_ARealCloseEmptiesTheChat()
        {
            var revit = new Revit(_temp.Path);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau 1");

            revit.Close(Facts(), succeeded: false);
            Assert.Equal(new[] { "cau 1" }, revit.FromUser);

            revit.Close(Facts());
            Assert.Empty(revit.FromUser);
        }

        [Fact]
        public async Task ViewActivatedBeforeTheChatExists_IsReplayedOnAttach()
        {
            await Session(Old, "cau cu");
            var revit = new Revit(_temp.Path, attach: false);
            revit.Router.ViewActivated(Facts());

            revit.Router.Attach(revit.Window.History);

            Assert.Equal(new[] { "cau cu" }, revit.FromUser);
        }

        [Fact]
        public async Task ReopenedWithAnotherCreationCode_ThroughTheEvents_IsBlankAndKeptAfterChatting()
        {
            var first = new Revit(_temp.Path);
            first.Router.ViewActivated(Facts(path: ""));
            await first.Window.SayAsync("cau cu");
            first.Router.DocumentSaved(Facts(), savedAs: true);
            first.Router.ApplicationClosing();
            first.Close(Facts());

            var second = new Revit(_temp.Path);
            second.Router.DocumentOpened(Facts(guid: New));
            second.Router.ViewActivated(Facts(guid: New));
            Assert.Empty(second.FromUser);
            await second.Window.SayAsync("cau moi");

            Assert.True(Has(Json, "cau moi"));
            Assert.True(Has(Kept, "cau cu"));
        }

        [Fact]
        public async Task TwoRevitWindows_OnTheSameFile_LoseNothing()
        {
            var first = new Revit(_temp.Path);
            var second = new Revit(_temp.Path);
            first.Router.ViewActivated(Facts(path: ""));
            second.Router.ViewActivated(Facts());
            await second.Window.SayAsync("cua so 2");
            first.Router.DocumentOpened(Facts());
            await first.Window.SayAsync("cua so 1");
            second.Router.ApplicationClosing();
            first.Router.ApplicationClosing();

            Assert.True(Has(Json, "cua so 1"));
            Assert.True(Has(Json, "cua so 2"));
        }

        [Fact]
        public void TheAddin_KeepsListeningAfterApplicationClosing_AndStopsOnlyOnShutdown()
        {
            string host = File.ReadAllText(Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Addin", "HistoryHost.cs"));
            string handler = host.Substring(host.IndexOf("private static void OnApplicationClosing", StringComparison.Ordinal));
            handler = handler.Substring(0, handler.IndexOf(";", StringComparison.Ordinal));
            Assert.DoesNotContain("Stop", handler);
            Assert.DoesNotContain("-=", handler);
            Assert.Contains("HistoryHost.Shutdown", File.ReadAllText(Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Addin", "App.cs")));
            foreach (string name in new[] { "ViewActivated", "DocumentOpened", "DocumentClosing", "DocumentClosed", "DocumentSaved", "DocumentSavedAs", "ApplicationClosing" })
            {
                Assert.Contains("." + name + " += On" + name, host);
                Assert.Contains("." + name + " -= On" + name, host);
            }

            Assert.DoesNotContain("IdentityOf(document, refresh: false)", host); // không dùng bản nhớ tạm cũ
        }
    }
}
