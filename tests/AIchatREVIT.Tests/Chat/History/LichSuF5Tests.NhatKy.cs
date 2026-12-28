using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Lỗi F5, phần S5: nhật ký chẩn đoán <c>logs\history.log</c>.</summary>
    public sealed partial class LichSuF5Tests
    {
        private static Revit Logged(string directory, List<string> lines)
        {
            var journal = new HistoryJournal(lines.Add);
            var revit = new Revit(directory, attach: false, journal: journal);
            revit.Window.History.AttachJournal(journal);
            revit.Router.Attach(revit.Window.History);
            return revit;
        }

        private static string Code => Doc(Old).HistoryCode!;

        [Fact]
        public async Task TheJournal_TellsAReopenWithAnotherCreationCodeApart_AndKeepsNoNamesOrText()
        {
            var first = new List<string>();
            Revit one = Logged(_temp.Path, first);
            one.Router.ViewActivated(Facts(path: ""));
            await one.Window.SayAsync("noi dung bi mat");
            one.Router.DocumentSaved(Facts(), savedAs: true);
            var second = new List<string>();
            Revit two = Logged(_temp.Path, second);
            two.Router.ViewActivated(Facts(guid: New));
            await two.Window.SayAsync("cau moi");

            Assert.Contains(first, l => l.StartsWith("ViewActivated", StringComparison.Ordinal) && l.Contains("kind=Unsaved") && l.Contains("doc=doc:1"));
            Assert.Contains(first, l => l.StartsWith("DocumentSavedAs", StringComparison.Ordinal) && l.Contains("key=" + Code));
            Assert.Contains(first, l => l.StartsWith("write", StringComparison.Ordinal) && l.Contains("result=created") && l.Contains("key=" + Code));
            string read = second.First(l => l.StartsWith("read", StringComparison.Ordinal));
            Assert.Contains("result=OtherFile", read);
            Assert.Contains("mine=" + HistoryJournal.ShortCode(New), read);
            Assert.Contains("disk=" + HistoryJournal.ShortCode(Old), read);
            Assert.Contains(second, l => l.StartsWith("kept", StringComparison.Ordinal) && l.Contains("key=" + Code));
            foreach (string line in first.Concat(second))
            {
                foreach (string banned in new[] { "Nha A", "Du an", ".rvt", "bi mat", "cau moi", "Project1", Old, New })
                {
                    Assert.DoesNotContain(banned, line, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        [Fact]
        public async Task TheJournal_WritesOnlyWhatChanges()
        {
            var lines = new List<string>();
            Revit revit = Logged(_temp.Path, lines);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau 1");
            int count = lines.Count;

            for (int i = 0; i < 20; i++)
            {
                revit.Router.ViewActivated(Facts());
                revit.Router.DocumentOpened(Facts(@"C:\x\link.rvt", New, "doc:9"));
            }

            Assert.InRange(lines.Count, count, count + 1); // một dòng cho tài liệu link
            await revit.Window.SayAsync("cau 2");
            Assert.InRange(lines.Count, count, count + 2);
        }

        [Fact]
        public async Task TheJournal_NamesOnlyTheTypeOfASwallowedError_AndItsOwnFailureDoesNotTouchHistory()
        {
            var lines = new List<string>();
            var journal = new HistoryJournal(lines.Add);
            journal.Failed("ViewActivated", new IOException(@"C:\Du an\Nha A.rvt dang ban"));
            Assert.Equal("error | where=ViewActivated | type=IOException", Assert.Single(lines));

            var broken = new HistoryJournal(_ => throw new InvalidOperationException("hong"));
            var revit = new Revit(_temp.Path, attach: false, journal: broken);
            revit.Window.History.AttachJournal(broken);
            revit.Router.Attach(revit.Window.History);
            revit.Router.ViewActivated(Facts());
            await revit.Window.SayAsync("cau 1");
            revit.Router.ApplicationClosing();

            Assert.True(Has(Json, "cau 1"));
        }

        [Fact]
        public void TheJournalFile_IsSeparateFromTheCommandLog()
        {
            var commands = new CommandLogFile(_temp.Path, SensitiveText.Redact);
            var history = new CommandLogFile(_temp.Path, SensitiveText.Redact, maxFileBytes: 1024, maxFiles: 2,
                filePrefix: HistoryJournal.FilePrefix, header: HistoryJournal.Header);
            commands.Record(new CommandLogEntry(DateTimeOffset.UtcNow, "list_levels", "{}", CommandOutcome.Success, null, null, TimeSpan.Zero));
            byte[] before = File.ReadAllBytes(commands.CurrentPath);

            for (int i = 0; i < 40; i++)
            {
                history.AppendLine("write | key=" + new string('a', 32) + " | result=written");
            }

            Assert.Equal(before, File.ReadAllBytes(commands.CurrentPath));
            Assert.Equal(Path.Combine(_temp.Path, "history.log"), history.CurrentPath);
            Assert.StartsWith(HistoryJournal.Header, File.ReadAllText(history.CurrentPath));
            Assert.Equal(2, Directory.GetFiles(_temp.Path, "history*.log").Length);
            Assert.Contains(" | pid ", File.ReadAllLines(history.CurrentPath)[1]);
        }
    }
}
