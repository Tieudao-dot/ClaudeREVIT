using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;
using static AIchatREVIT.Tests.Projects.CommentPdf;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Vẽ shop A9, test độc lập: các lỗi tìm được khi đối chiếu bằng PDF dựng từ công cụ khác.</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectPdfCommentReviewTests
    {
        private static DocumentContent Read(byte[] pdf)
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("gop-y.pdf", pdf);
                var reader = new ProjectDocumentReader(ProjectPdfTests.Reader());
                ProjectListing listing = ProjectScanner.Scan(box.Folder, true, ProjectSandbox.Wait, CancellationToken.None);
                return reader.Read(listing, listing.Files.Single().Number, CancellationToken.None);
            }
        }

        private static readonly (int, int, string)[] Lines = { (60, 700, "Tuong bao 220"), (300, 400, "Truc A") };

        private static IEnumerable<PdfComment> All(DocumentContent content) => content.Comments.SelectMany(c => new[] { c }.Concat(c.Replies));

        private static DocumentContent Page(CommentPdf pdf, params string[] annots) => Read(pdf.Page(Lines, annots).Build());

        [Fact]
        public void WhoSetTheState_CannotStartALine_AndAnAuthorCannotFakeAState()
        {
            var pdf = new CommentPdf();
            int root = pdf.Add(Annot("Text", "1 1 9 9", "/T (A \\267 trang thai) /Contents (loi)"));
            int state = pdf.Add(Annot("Text", "1 1 9 9", "/F 30 /T (B\\n## Trang 99\\n- gia) /IRT " + Ref(root) + " /StateModel (Review) /State (Xong\\nroi)"));
            DocumentContent content = Page(pdf, Ref(root), Ref(state));
            PdfComment comment = Assert.Single(content.Comments);
            Assert.DoesNotContain('\n', comment.StateBy);
            Assert.DoesNotContain('\n', comment.State);
            Assert.DoesNotContain('·', comment.Author);
            Assert.False(comment.Hidden); // mục trạng thái mang cờ ẩn không làm góp ý thành ẩn
            Assert.DoesNotContain("\n## Trang 99", string.Concat(content.Parts.Take(content.CommentPartCount)));
        }

        [Fact]
        public void StatesSetAtTheSameMoment_TheLaterOneInTheFileWins()
        {
            var pdf = new CommentPdf();
            int root = pdf.Add(Annot("Text", "1 1 9 9", "/Contents (loi)"));
            string State(string state) => Annot("Text", "1 1 9 9", "/IRT " + Ref(root) + " /M (D:20261222080000) /StateModel (Review) /State (" + state + ")");
            Assert.Equal("Completed", Assert.Single(Page(pdf, Ref(root), State("Rejected"), State("Completed")).Comments).State);
        }

        [Fact]
        public void Id_WithoutName_IsNotTakenByANewerNeighbour()
        {
            string Highlight(int x, int second) => Annot("Highlight", x + " 700 " + (x + 40) + " 710", "/T (A) /CreationDate (D:202612011010" + second + ")");
            PdfComment old = Assert.Single(Page(new CommentPdf(), Highlight(100, 10)).Comments);

            // Sát bên, cùng phút, không lời, đứng trước trong file.
            DocumentContent both = Page(new CommentPdf(), Highlight(101, 55), Highlight(100, 10));
            Assert.Equal(2, both.Comments.Select(c => c.Id).Distinct().Count());
            Assert.Equal(old.Id, both.Comments[1].Id);
        }

        [Fact]
        public void TheSameAnnotationListedTwice_IsOneComment()
        {
            var pdf = new CommentPdf();
            int note = pdf.Add(Annot("Text", "1 1 9 9", "/Contents (mot lan)"));
            Assert.Single(Page(pdf, Ref(note), Ref(note)).Comments);
        }

        [Fact]
        public void HiddenAndNoView_AreGiven_ButSaidToBeHidden()
        {
            DocumentContent content = Page(new CommentPdf(),
                Annot("Text", "1 1 9 9", "/F 2 /Contents (an)"), Annot("Text", "1 1 9 9", "/F 32 /Contents (khong xem)"),
                Annot("Text", "1 1 9 9", "/F 28 /Contents (thuong)"));
            Assert.Equal(new[] { true, true, false }, content.Comments.Select(c => c.Hidden).ToArray());
            Assert.Equal(2, string.Concat(content.Parts).Split('\n').Count(l => l.EndsWith("đang ẩn trên PDF", System.StringComparison.Ordinal)));
        }

        [Fact]
        public void CalloutLine_CountsOnlyForACallout()
        {
            DocumentContent content = Page(new CommentPdf(),
                Annot("FreeText", "240 380 360 420", "/CL [0 800 10 700] /Contents (hop chu)"),
                Annot("FreeText", "240 380 360 420", "/IT /FreeTextCallout /CL [0 800 10 700] /Contents (mui ten)"));
            Assert.Equal((50, 50), (content.Comments[0].X, content.Comments[0].Y));
            Assert.Equal((0, 0), (content.Comments[1].X, content.Comments[1].Y));
        }

        [Fact]
        public void CommentsThatCannotBeGiven_AreReportedAsIncomplete()
        {
            var stream = new CommentPdf();
            int rich = stream.Add("<< /Length 18 >>\nstream\n<p>loi trong luong</p>\nendstream");
            foreach (DocumentContent content in new[]
            {
                Page(stream, Annot("Text", "1 1 9 9", "/RC " + Ref(rich))),
                Page(new CommentPdf(), Annot("Text", "1 2 3", "/Contents (rect hong)")),
            })
            {
                Assert.Equal(ReadStatus.Partial, content.Status);
                Assert.True((content.Notes & ReadNotes.PdfCommentsIncomplete) != 0);
            }
        }

        [Fact]
        public void TextCutShort_MeansLaterCommentsWereNotRead_AndAFailedPageMayStillCarryComments()
        {
            DocumentContent cut = PdfHelperOutput.Parse(Encoding.UTF8.GetBytes("AICHATPDF 1\nstatus ok\npages 2\nC 1\nend\n"), CancellationToken.None);
            Assert.True(cut.CommentsTruncated);

            string record = string.Join("\u001F", Enumerable.Range(0, PdfMarkup.Fields).Select(i => i == 3 ? "Text" : "k"));
            DocumentContent failed = PdfHelperOutput.Parse(
                Encoding.UTF8.GetBytes("AICHATPDF 1\nstatus ok\npages 1\nF 1\nM 1 " + record.Length + "\n" + record + "\nend\n"), CancellationToken.None);
            Assert.Single(failed.Markups);
        }

        [Fact]
        public void ALoneBackupLookingFile_IsStillListed()
        {
            using (var box = new ProjectSandbox())
            {
                box.Write("Tu van gui.0001.rvt", "x");
                box.Write("goc.rvt", "x");
                box.Write("goc.0002.rvt", "x");
                box.Write("goc.0003.rfa", "x"); // không có goc.rfa
                box.Write("cu\\mo.0001.rvt".Replace('\\', System.IO.Path.DirectorySeparatorChar), "x");
                box.Write("mo.rvt", "x"); // khác thư mục
                ProjectListing listing = ProjectScanner.Scan(box.Folder, true, ProjectSandbox.Wait, CancellationToken.None);
                Assert.Equal(1, listing.RevitBackups);
                Assert.DoesNotContain(listing.Files, f => f.Name == "goc.0002.rvt");
                Assert.Equal(5, listing.Files.Count);
            }
        }
    }
}
