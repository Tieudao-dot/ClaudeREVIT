using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Attachments;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Feedback F2: đính kèm ảnh, Word theo từng tin (đọc file và khung chat).</summary>
    public sealed class AttachmentTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private sealed class FakePreparer : IImagePreparer
        {
            public PreparedImage Prepare(byte[] content, int width, int height) => new PreparedImage(new byte[] { 9, 9 }, "image/jpeg");
        }

        private sealed class NoPicker : IAttachmentPicker
        {
            public string[] PickAttachmentFiles() => new string[0];
        }

        internal static byte[] PngHeader(int width, int height)
        {
            var data = new byte[33];
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(data, 0);
            for (int i = 0; i < 4; i++)
            {
                data[16 + i] = (byte)(width >> (24 - 8 * i));
                data[20 + i] = (byte)(height >> (24 - 8 * i));
            }

            return data;
        }

        private string Write(string name, byte[] content)
        {
            string path = Path.Combine(_temp.Path, name);
            File.WriteAllBytes(path, content);
            return path;
        }

        // ---------------- đọc file ----------------

        [Fact]
        public void TheType_IsReadFromTheContent_NotTheExtension()
        {
            var preparer = new FakePreparer();
            Assert.True(AttachmentLoader.Load("a.docx", PngHeader(10, 10), preparer).Attachment!.IsImage);
            Assert.Equal(ChatTexts.AttachPdf("a.png"), AttachmentLoader.Load("a.png", Encoding.ASCII.GetBytes("%PDF-1.7 ..."), preparer).Error);
            Assert.Equal(ChatTexts.AttachUnsupported("a.png"), AttachmentLoader.Load("a.png", Encoding.ASCII.GetBytes("GIF89a...."), preparer).Error);
            Assert.Equal(ChatTexts.AttachUnsupported("a.zip"), AttachmentLoader.Load("a.zip", DocxWriter.Write("x"), preparer).Error);
            Assert.Equal(ChatTexts.AttachUnsupported("cu.doc"), AttachmentLoader.Load("cu.doc", new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }, preparer).Error);
        }

        [Theory]
        [InlineData(20001, 10)]
        [InlineData(10, 20001)]
        [InlineData(8000, 8000)]
        public void HugePixelSizes_AreRefused_BeforeDecoding(int width, int height)
        {
            var preparer = new ThrowingPreparer();
            Assert.Equal(ChatTexts.AttachImageTooBig("a.png"), AttachmentLoader.Load("a.png", PngHeader(width, height), preparer).Error);
            Assert.False(preparer.Called);
        }

        private sealed class ThrowingPreparer : IImagePreparer
        {
            public bool Called { get; private set; }

            public PreparedImage Prepare(byte[] content, int width, int height)
            {
                Called = true;
                throw new InvalidOperationException();
            }
        }

        [Fact]
        public void JpegSize_IsReadFromTheFrameHeader()
        {
            byte[] jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0, 0xFF, 0xC0, 0, 11, 8, 0x01, 0x00, 0x02, 0x00, 1, 0, 0, 0 };
            Assert.True(AttachmentLoader.TryReadSize(jpeg, false, out int width, out int height));
            Assert.Equal((512, 256), (width, height));
            Assert.False(AttachmentLoader.TryReadSize(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }, false, out _, out _));
        }

        [Fact]
        public void Word_GivesTextOnly_AndLongTextIsCutAndMarked()
        {
            TurnAttachment small = AttachmentLoader.Load("a.docx", DocxWriter.Write("# Quy định\n\nTường cao 3000."), null).Attachment!;
            Assert.Contains("Tường cao 3000.", small.Text);
            Assert.False(small.Truncated);

            TurnAttachment big = AttachmentLoader.Load("b.docx", DocxWriter.Write(new string('a', AttachmentLimits.MaxDocumentChars + 5000)), null).Attachment!;
            Assert.Equal(AttachmentLimits.MaxDocumentChars, big.Text!.Length);
            Assert.True(big.Truncated);
        }

        [Fact]
        public void Word_WithDtd_OrNotAWordFile_IsRefused_AndTooLargeFilesAreNotRead()
        {
            using (var buffer = new MemoryStream())
            {
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
                using (var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open()))
                {
                    writer.Write("<!DOCTYPE x [<!ENTITY a \"b\">]><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>&a;</w:t></w:r></w:p></w:body></w:document>");
                }

                Assert.Equal(ChatTexts.AttachDocumentBad("x.docx"), AttachmentLoader.Load("x.docx", buffer.ToArray(), null).Error);
            }

            string large = Write("to.png", new byte[AttachmentLimits.MaxFileBytes + 1]);
            Assert.Equal(ChatTexts.AttachTooLarge("to.png"), AttachmentLoader.LoadFile(large, new FakePreparer()).Error);
        }

        [Fact]
        public void DisplayName_KeepsOnlyTheFileName()
        {
            Assert.Equal("a.png", AttachmentLoader.DisplayName(@"C:\Users\ai\du an\a.png"));
            Assert.Equal("a_b_.docx", AttachmentLoader.DisplayName("/home/x/a[b]\n.docx"));
            Assert.Equal(AttachmentLimits.MaxNameLength, AttachmentLoader.DisplayName(new string('n', 300) + ".docx").Length);
        }

        // ---------------- khung chat ----------------

        private sealed class Backend : IChatBackend, IChatSessionMemory
        {
            public List<ChatTurnRequest> Requests { get; } = new List<ChatTurnRequest>();

            public Exception? Fail { get; set; }

            public TaskCompletionSource<bool>? Hold { get; set; }

            public string ModeDescription => string.Empty;

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                if (Hold != null)
                {
                    await Hold.Task;
                }

                if (Fail != null)
                {
                    throw Fail;
                }

                sink.AppendText("xong");
            }

            public void ResetConversation()
            {
            }

            public string? CurrentSessionId => null;

            public string ResumeCode => "x";

            public void Restore(string? sessionId)
            {
            }
        }

        private static ChatViewModel Chat(Backend backend)
        {
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachFileTools(new NoPicker(), new FakePreparer());
            return vm;
        }

        private async Task Attach(ChatViewModel vm, params string[] paths)
        {
            vm.AddAttachmentFiles(paths);
            await vm.CurrentAttachmentRead;
        }

        private string Image(string name = "a.png") => Write(name, PngHeader(10, 10));

        private static async Task Send(ChatViewModel vm, string text)
        {
            vm.InputText = text;
            vm.Send();
            await vm.CurrentTurn;
        }

        [Fact]
        public async Task SentFiles_GoWithThatMessageOnly_AndTheMessageShowsOnlyNames()
        {
            var backend = new Backend();
            ChatViewModel vm = Chat(backend);
            await Attach(vm, Image(), Write("q.docx", DocxWriter.Write("bí mật trong tài liệu")));
            Assert.Equal(2, vm.Attachments.Count);
            Assert.StartsWith(ChatTexts.AttachNote, vm.AttachmentNote);

            await Send(vm, "vẽ theo");
            await Send(vm, "tiếp");

            Assert.Equal(2, backend.Requests[0].Attachments.Count);
            Assert.Equal("vẽ theo", backend.Requests[0].Text);
            Assert.Empty(backend.Requests[1].Attachments);
            string shown = vm.Messages.First(m => m.Role == ChatRole.User).Text;
            Assert.Equal("vẽ theo\n\n" + ChatTexts.AttachedLine("a.png, q.docx"), shown);
            Assert.DoesNotContain("bí mật", shown);
            Assert.DoesNotContain(_temp.Path, shown);
            Assert.False(vm.HasAttachments);
        }

        [Fact]
        public async Task AtMostFiveFiles_AndOneCanBeRemoved()
        {
            ChatViewModel vm = Chat(new Backend());
            await Attach(vm, Enumerable.Range(1, 7).Select(i => Image(i + ".png")).ToArray());

            Assert.Equal(AttachmentLimits.MaxFiles, vm.Attachments.Count);
            Assert.Contains(ChatTexts.AttachTooMany, vm.PromptNotice);
            vm.Attachments[0].RemoveCommand.Execute(null);
            Assert.Equal(4, vm.Attachments.Count);
        }

        [Fact]
        public async Task FailedTurn_GivesTheFilesBack_AndNewConversationDropsThem()
        {
            var backend = new Backend { Fail = new ChatBackendException("lỗi thử") };
            ChatViewModel vm = Chat(backend);
            await Attach(vm, Image());

            await Send(vm, "vẽ");

            Assert.Single(vm.Attachments);
            Assert.Equal(ChatTexts.AttachKeptAfterError, vm.PromptNotice);
            vm.NewConversation();
            Assert.Empty(vm.Attachments);
        }

        [Fact]
        public async Task Stop_BeforeAnyAnswer_KeepsTheFiles()
        {
            var backend = new Backend { Hold = new TaskCompletionSource<bool>() };
            ChatViewModel vm = Chat(backend);
            await Attach(vm, Image());
            vm.InputText = "vẽ";
            vm.Send();
            Assert.Empty(vm.Attachments);

            vm.Stop();

            Assert.Single(vm.Attachments);
            backend.Hold.SetResult(true);
            await vm.CurrentTurn;
        }

        [Fact]
        public async Task QueuedMessage_CarriesItsFiles()
        {
            var backend = new Backend { Hold = new TaskCompletionSource<bool>() };
            ChatViewModel vm = Chat(backend);
            vm.InputText = "một";
            vm.Send();
            Task first = vm.CurrentTurn;
            await Attach(vm, Image());
            vm.InputText = "hai";
            vm.Send();
            Assert.Empty(vm.Attachments);
            Assert.EndsWith(ChatTexts.QueuedFiles(1), vm.QueuedChipText);

            backend.Hold.SetResult(true);
            await first;
            await vm.CurrentTurn;

            Assert.Equal(2, backend.Requests.Count);
            Assert.Empty(backend.Requests[0].Attachments);
            Assert.Single(backend.Requests[1].Attachments);
        }

        [Fact]
        public async Task SwitchingDocument_DropsUnsentFiles_AndHistoryKeepsOnlyNames()
        {
            var chat = new HistoryChat(_temp.Path);
            chat.Chat.AttachFileTools(new NoPicker(), new FakePreparer());
            ProjectIdentity a = Docs.File("1", Path.Combine(_temp.Path, "a.rvt"));
            ProjectIdentity b = Docs.File("2", Path.Combine(_temp.Path, "b.rvt"), "6f1c2a3b-0000-4000-8000-00000000000b");
            chat.History.ActivateDocument(a);
            await Attach(chat.Chat, Write("q.docx", DocxWriter.Write("noi dung rieng")));
            await chat.SayAsync("đọc giúp");

            await Attach(chat.Chat, Image());
            chat.History.ActivateDocument(b);

            Assert.Empty(chat.Chat.Attachments);
            Assert.Equal(ChatTexts.AttachDroppedDocumentChanged, chat.Chat.PromptNotice);
            string saved = string.Join("\n", chat.Saved(a));
            Assert.Contains("q.docx", saved);
            Assert.DoesNotContain("noi dung rieng", saved);
        }

        [Fact]
        public async Task QueuedMessageWithFiles_IsNotSentIntoAnotherDocument()
        {
            var backend = new FakeSessionBackend();
            var dispatcher = new QueuedUiDispatcher();
            var chat = new HistoryChat(_temp.Path, backend, dispatcher);
            chat.Chat.AttachFileTools(new NoPicker(), new FakePreparer());
            chat.History.ActivateDocument(Docs.File("1", Path.Combine(_temp.Path, "a.rvt")));
            dispatcher.Pump();

            backend.Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            chat.Chat.InputText = "một";
            chat.Chat.Send();
            Task first = chat.Chat.CurrentTurn;
            chat.Chat.AddAttachmentFiles(new[] { Image() });
            await chat.Chat.CurrentAttachmentRead;
            dispatcher.Pump();
            chat.Chat.InputText = "hai";
            chat.Chat.Send();
            chat.History.ActivateDocument(Docs.File("2", Path.Combine(_temp.Path, "b.rvt"), "6f1c2a3b-0000-4000-8000-00000000000b"));
            backend.Gate.SetResult(true);
            for (int i = 0; i < 200 && (chat.Chat.IsRunning || !first.IsCompleted); i++)
            {
                await Task.Delay(20);
                dispatcher.Pump();
            }

            dispatcher.Pump();

            Assert.DoesNotContain(chat.Chat.Messages, m => m.Text.StartsWith("hai", StringComparison.Ordinal));
            Assert.Equal("hai", chat.Chat.InputText);
            Assert.Empty(chat.Chat.Attachments);
        }
    }
}
