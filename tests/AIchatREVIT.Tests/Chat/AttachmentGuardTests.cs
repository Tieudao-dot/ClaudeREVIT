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
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Feedback F2, test độc lập: file không đi sang cuộc khác, file Word dựng để phá, phiên sau lượt ảnh hỏng.</summary>
    public sealed class AttachmentGuardTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose() => _temp.Dispose();

        private sealed class Preparer : IImagePreparer
        {
            public PreparedImage Prepare(byte[] content, int width, int height) => new PreparedImage(new byte[] { 9 }, "image/png");
        }

        private sealed class NoPicker : IAttachmentPicker
        {
            public string[] PickAttachmentFiles() => new string[0];
        }

        private string Write(string name, byte[] content)
        {
            string path = Path.Combine(_temp.Path, name);
            File.WriteAllBytes(path, content);
            return path;
        }

        private string Image(string name = "a.png") => Write(name, AttachmentTests.PngHeader(10, 10));

        private static async Task Attach(ChatViewModel vm, params string[] paths)
        {
            vm.AddAttachmentFiles(paths);
            await vm.CurrentAttachmentRead;
        }

        // ---------------- cuộc trò chuyện khác ----------------

        [Fact]
        public async Task OpeningAnotherConversationOfTheSameFile_DropsUnsentFiles()
        {
            var chat = new HistoryChat(_temp.Path);
            chat.Chat.AttachFileTools(new NoPicker(), new Preparer());
            chat.History.ActivateDocument(Docs.File("1", Path.Combine(_temp.Path, "a.rvt")));
            await chat.SayAsync("cuộc một");
            chat.Chat.NewConversation();
            await chat.SayAsync("cuộc hai");
            await Attach(chat.Chat, Image());
            Assert.Single(chat.Chat.Attachments);

            chat.History.Conversations.IsOpen = true;
            chat.History.Conversations.Rows.First(r => !r.IsCurrent).OpenCommand.Execute(null);

            Assert.Contains(chat.Chat.Messages, m => m.Text == "cuộc một");
            Assert.Empty(chat.Chat.Attachments);
        }

        // ---------------- trả file ----------------

        private sealed class HeldBackend : IChatBackend
        {
            public TaskCompletionSource<bool> Hold { get; } = new TaskCompletionSource<bool>();

            public List<ChatTurnRequest> Requests { get; } = new List<ChatTurnRequest>();

            public string ModeDescription => string.Empty;

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                await Hold.Task;
                throw new ChatBackendException("lỗi thử");
            }

            public void ResetConversation()
            {
            }
        }

        [Fact]
        public async Task RestoringFiles_NeverPassesTheTotalTextLimit()
        {
            var backend = new HeldBackend();
            var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachFileTools(new NoPicker(), new Preparer());
            byte[] big = DocxWriter.Write(new string('a', AttachmentLimits.MaxDocumentChars + 10));
            await Attach(vm, Write("1.docx", big), Write("2.docx", big));
            vm.InputText = "một";
            vm.Send();
            await Attach(vm, Write("3.docx", big));

            backend.Hold.SetResult(true);
            await vm.CurrentTurn;

            Assert.True(vm.Attachments.Sum(a => a.Attachment.Text!.Length) <= AttachmentLimits.MaxTotalDocumentChars);
            Assert.Equal(ChatTexts.AttachNotKept, vm.PromptNotice);
        }

        // ---------------- file Word dựng để phá ----------------

        private static byte[] Docx(params (string Name, string Xml)[] parts)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach ((string name, string xml) in parts)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                    writer.Write(xml);
                }
            }

            return stream.ToArray();
        }

        private const string Ns = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";

        private static string Repeat(string part, int count) => new StringBuilder(part.Length * count).Insert(0, part, count).ToString();

        [Theory]
        [InlineData("hyperlink")]
        [InlineData("ins")]
        public void DeeplyNestedXml_IsRefused_InsteadOfOverflowingTheStack(string tag)
        {
            // Trước bản sửa: đệ quy theo độ sâu làm tràn ngăn xếp, tắt cả tiến trình (tức cả Revit).
            string xml = "<w:document " + Ns + "><w:body><w:p>" + Repeat("<w:" + tag + ">", 100000) + "<w:r><w:t>x</w:t></w:r>"
                + Repeat("</w:" + tag + ">", 100000) + "</w:p></w:body></w:document>";

            AttachmentLoadResult result = AttachmentLoader.Load("sau.docx", Docx(("word/document.xml", xml)), null);

            Assert.Equal(ChatTexts.AttachDocumentBad("sau.docx"), result.Error);
        }

        [Fact]
        public void AVeryLongStyleChain_DoesNotOverflowTheStack()
        {
            var styles = new StringBuilder("<w:styles " + Ns + ">");
            for (int i = 0; i < 100000; i++)
            {
                styles.Append("<w:style w:styleId=\"s").Append(i).Append("\"><w:basedOn w:val=\"s").Append(i + 1).Append("\"/></w:style>");
            }

            styles.Append("</w:styles>");
            string document = "<w:document " + Ns + "><w:body><w:p><w:pPr><w:pStyle w:val=\"s0\"/></w:pPr><w:r><w:t>chữ</w:t></w:r></w:p></w:body></w:document>";

            AttachmentLoadResult result = AttachmentLoader.Load("kieu.docx", Docx(("word/document.xml", document), ("word/styles.xml", styles.ToString())), null);

            Assert.Contains("chữ", result.Attachment!.Text);
        }

        [Fact]
        public void NestedTables_OfOrdinaryDepth_AreStillRead()
        {
            string xml = "<w:document " + Ns + "><w:body>" + Repeat("<w:tbl><w:tr><w:tc>", 20) + "<w:p><w:r><w:t>trong cùng</w:t></w:r></w:p>"
                + Repeat("</w:tc></w:tr></w:tbl>", 20) + "</w:body></w:document>";

            Assert.Contains("trong cùng", DocxReader.Read(Docx(("word/document.xml", xml))).Markdown);
        }

        [Fact]
        public void AZipBombWord_IsRefused()
        {
            string xml = "<w:document " + Ns + "><w:body><w:p><w:r><w:t>" + new string('a', (int)AttachmentLimits.MaxDocxUncompressedBytes + 1)
                + "</w:t></w:r></w:p></w:body></w:document>";
            byte[] content = Docx(("word/document.xml", xml));

            Assert.True(content.Length < AttachmentLimits.MaxFileBytes);
            Assert.Equal(ChatTexts.AttachDocumentBad("bom.docx"), AttachmentLoader.Load("bom.docx", content, null).Error);
        }

        [Fact]
        public void LongNames_AreNotCutInTheMiddleOfACharacter()
        {
            string name = AttachmentLoader.DisplayName(new string('a', AttachmentLimits.MaxNameLength - 6) + "\U0001F3E0" + new string('b', 20) + ".png");

            for (int i = 0; i < name.Length; i++)
            {
                Assert.False(char.IsHighSurrogate(name[i]) && (i + 1 == name.Length || !char.IsLowSurrogate(name[i + 1])), name);
            }
        }

        [Fact]
        public void FiveLargestImagesAndTheLongestText_StayUnderTenMegabytes()
        {
            TurnAttachment[] images = Enumerable.Range(0, AttachmentLimits.MaxFiles)
                .Select(i => TurnAttachment.Image(i + ".jpg", new byte[AttachmentLimits.MaxEncodedImageBytes], "image/jpeg")).ToArray();
            string text = new string('ệ', AIchatREVIT.Agent.ClaudeCodeLimits.MaxPromptLength + AttachmentLimits.MaxTotalDocumentChars);

            int bytes = Encoding.UTF8.GetByteCount(AttachmentPrompt.StreamJsonLine(text, images));

            Assert.InRange(bytes, 1, 10 * 1000 * 1000);
        }
    }
}
