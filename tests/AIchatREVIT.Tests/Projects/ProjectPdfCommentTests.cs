using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using Xunit;
using static AIchatREVIT.Tests.Projects.CommentPdf;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Vẽ shop A9: đọc góp ý (ghi chú, đánh dấu) trên PDF bằng chương trình phụ chạy thật.</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectPdfCommentTests
    {
        private static DocumentContent Read(byte[] pdf, ProjectSandbox box, ProjectDocumentReader? reader = null)
        {
            box.WriteBytes("gop-y.pdf", pdf);
            reader = reader ?? new ProjectDocumentReader(ProjectPdfTests.Reader());
            ProjectListing listing = ProjectScanner.Scan(box.Folder, true, ProjectSandbox.Wait, CancellationToken.None);
            return reader.Read(listing, listing.Files.Single(f => f.Name == "gop-y.pdf").Number, CancellationToken.None);
        }

        private static DocumentContent Read(byte[] pdf)
        {
            using (var box = new ProjectSandbox())
            {
                return Read(pdf, box);
            }
        }

        private static IEnumerable<PdfComment> All(DocumentContent content) => content.Comments.SelectMany(c => new[] { c }.Concat(c.Replies));

        private static string Text(DocumentContent content) => string.Concat(content.Parts);

        private static readonly (int, int, string)[] Drawing =
        {
            (60, 700, "Tuong bao 220"), (60, 680, "Cua di D1 900x2200"), (300, 400, "Truc A truc B"),
            (430, 80, "So ban ve: KT-01"),
        };

        /// <summary>Một bộ góp ý mẫu đủ loại, ghi theo kiểu Acrobat, Bluebeam, Foxit; hai trang.</summary>
        private static byte[] ReviewSet()
        {
            var pdf = new CommentPdf();
            int sticky = pdf.Add(Annot("Text", "500 700 520 720", "/T (Tu van A) /NM (note-1) /CreationDate (D:20261220090000+07'00') /Contents " + Utf16("Kiểm tra lại bề dày tường.")));
            int popup = pdf.Add(Annot("Popup", "0 0 100 100", "/Parent " + Ref(sticky) + " /Contents (khong lay)"));
            int reply = pdf.Add(Annot("Text", "500 700 520 720", "/T (Nha thau) /CreationDate (D:20261221100000) /IRT " + Ref(sticky) + " /Contents " + Utf16("Đã sửa thành 200.")));
            int state1 = pdf.Add(Annot("Text", "500 700 520 720", "/T (Tu van A) /M (D:20261222080000) /IRT " + Ref(sticky) + " /StateModel (Review) /State (Accepted) /Contents (Accepted set by Tu van A)"));
            int state2 = pdf.Add(Annot("Text", "500 700 520 720", "/T (Tu van B) /M (D:20261223080000) /IRT " + Ref(state1) + " /StateModel (Review) /State (Completed) /Contents (Completed set by Tu van B)"));
            int marked = pdf.Add(Annot("Text", "500 700 520 720", "/T (X) /IRT " + Ref(sticky) + " /StateModel (Marked) /State (Marked)"));

            // Acrobat "thay chữ": dấu chèn giữ lời, gạch ngang cùng nhóm.
            int caret = pdf.Add(Annot("Caret", "128 690 136 700", "/T (Tu van A) /Contents " + Utf16("Đổi thành D2") + " /IT /Replace"));
            int strike = pdf.Add(Annot("StrikeOut", "58 677 105 690", "/T (Tu van A) /IRT " + Ref(caret) + " /RT /Group /QuadPoints [58 690 105 690 58 677 105 677]"));
            int highlight = pdf.Add(Annot("Highlight", "58 697 140 712", "/T (Tu van A) /QuadPoints [58 710 140 710 58 697 140 697]"));

            string callout = Annot("FreeText", "350 450 480 500", "/T (Foxit User) /IT /FreeTextCallout /CL [300 402 330 430 350 450] /Contents " + Utf16("Thiếu kích thước trục"));
            string cloud = Annot("Polygon", "40 660 260 730", "/T (Bluebeam User) /Subj (Cloud+) /IT /PolygonCloud /BE << /S /C /I 2 >> /Vertices [40 660 260 660 260 730 40 730] /Contents " + Utf16("Vùng này vẽ lại"));
            string rectangle = Annot("Square", "20 20 60 60", "/T (A) /RC (<?xml version=\"1.0\"?><body><p>Khung &amp; chu thich</p><p>dong hai</p></body>)");
            string circle = Annot("Circle", "540 20 580 60", "/T (A) /Contents (hinh tron)");
            string line = Annot("Line", "100 100 200 200", "/T (A) /L [100 100 200 200] /LE [/None /OpenArrow] /Contents (mui ten)");
            string polyline = Annot("PolyLine", "200 100 250 200", "/T (A) /Vertices [200 100 250 200] /Contents (duong gap)");
            string ink = Annot("Ink", "400 300 450 350", "/T (A) /InkList [[400 300 450 350]]");
            string link = Annot("Link", "0 0 10 10", "/A << /S /URI /URI (http://x.invalid) >>");
            string shx = Annot("Square", "420 390 430 410", "/T (AutoCAD SHX Text) /Contents (D200 SHX)");

            pdf.Page(Drawing, new[]
            {
                Ref(sticky), Ref(popup), Ref(reply), Ref(state1), Ref(state2), Ref(marked), Ref(caret), Ref(strike), Ref(highlight), callout,
                cloud, rectangle, circle, line, polyline, ink, link, shx,
            });

            int stamp = pdf.Add(Annot("Stamp", "300 700 450 740", "/T (A) /Name /NotApproved"));
            int attach = pdf.Add(Annot("FileAttachment", "10 10 20 20", "/T (A) /FS << /Type /Filespec /F (chi-tiet.pdf) /UF " + Utf16("chi tiết.pdf") + " >> /Contents (xem file)"));
            pdf.Page(new (int, int, string)[] { (60, 700, "Trang hai") }, new[] { Ref(stamp), Ref(attach) });
            return pdf.Build();
        }

        [Fact]
        public void TheWholeReviewSet_EveryComment_OnItsPage_WithStateRepliesAndPlace()
        {
            DocumentContent content = Read(ReviewSet());
            Assert.Equal(ReadStatus.Full, content.Status);
            Assert.True((content.Notes & ReadNotes.PdfComments) != 0);

            // Đủ 10 góp ý ở trang 1 (gạch ngang gộp vào dấu chèn, trả lời nằm dưới, trạng thái không tính), 2 ở trang 2.
            Assert.Equal(10, content.Comments.Count(c => c.Page == 1));
            Assert.Equal(2, content.Comments.Count(c => c.Page == 2));
            Assert.DoesNotContain(All(content), c => c.Text.Contains("khong lay") || c.Text.Contains("SHX") || c.Text.Contains("set by"));

            PdfComment sticky = content.Comments.Single(c => c.Text == "Kiểm tra lại bề dày tường.");
            Assert.Equal("Tu van A", sticky.Author);
            Assert.Equal("2026-12-20 09:00", sticky.Date);
            Assert.Equal("Completed", sticky.State);
            Assert.Equal("Tu van B", sticky.StateBy);
            Assert.Equal("Đã sửa thành 200.", Assert.Single(sticky.Replies).Text);
            Assert.Equal("KT-01", sticky.SheetNumber);
            Assert.Equal((85, 11), (sticky.X, sticky.Y));

            PdfComment replace = content.Comments.Single(c => c.Kind == "Caret");
            Assert.Equal("Đổi thành D2", replace.Text);
            Assert.Equal("Cua di D1", replace.Quoted);

            PdfComment highlight = content.Comments.Single(c => c.Kind == "Highlight");
            Assert.Equal("Tuong bao 220", highlight.Quoted);
            Assert.Equal(string.Empty, highlight.Text);

            PdfComment callout = content.Comments.Single(c => c.Kind == "FreeText");
            Assert.Contains("Truc", callout.Nearby); // chỗ mũi tên chỉ, không phải chỗ hộp chữ
            Assert.Equal((50, 50), (callout.X, callout.Y));

            PdfComment cloud = content.Comments.Single(c => c.Intent == "Cloud");
            Assert.Contains("Cua di D1", cloud.Nearby);
            Assert.Equal("Khung & chu thich dong hai", content.Comments.Single(c => c.Kind == "Square" && c.Intent != "Cloud").Text);
            Assert.Contains(content.Comments, c => c.Kind == "Ink" && c.Text.Length == 0);
            Assert.Equal("NotApproved", content.Comments.Single(c => c.Kind == "Stamp").Extra);
            Assert.Equal("chi tiết.pdf", content.Comments.Single(c => c.Kind == "FileAttachment").Extra);
            Assert.Equal(string.Empty, content.Comments.Single(c => c.Kind == "Stamp").SheetNumber); // trang 2 không có khung tên

            string list = string.Concat(content.Parts.Take(content.CommentPartCount));
            Assert.StartsWith("## Góp ý trên PDF (12 mục)", list);
            Assert.Contains("[" + sticky.Id + "] Trang 1, tờ KT-01 · ghi chú dán · góc trên phải (x 85%, y 11%) · Tu van A · 2026-12-20 09:00 · trạng thái: đã xong (Tu van B đặt)", list);
            Assert.Contains("(đánh dấu không có lời)", list);
            Assert.Contains("đám mây", list);
            Assert.DoesNotContain("## Trang", list);
            Assert.Contains("## Trang 1\n", Text(content));
            Assert.Equal(12, content.Comments.Select(c => c.Id).Distinct().Count());
        }

        [Fact]
        public void Ids_StayTheSame_WhenThePdfIsSavedAgain_AndDiffer_BetweenComments()
        {
            string[] first = All(Read(ReviewSet())).Select(c => c.Id).ToArray();
            Assert.Equal(first, All(Read(ReviewSet())).Select(c => c.Id).ToArray());
            Assert.All(first, id => Assert.Matches("^GY-[0-9a-f]{8}(-[0-9]+)?$", id));

            // Có /NM: thêm trang phía trước, mã không đổi.
            var moved = new CommentPdf().Page(new (int, int, string)[0], new string[0])
                .Page(Drawing, new[] { Annot("Text", "1 1 9 9", "/NM (note-1) /Contents (khac)") });
            Assert.Contains(first[0].Substring(0, 3), "GY-");
            string named = All(Read(moved.Build())).Single().Id;
            Assert.Contains(named, first);

            // Hai ghi chú y hệt: mã thêm số.
            string same = Annot("Text", "1 1 9 9", "/Contents (trung)");
            string[] twins = All(Read(new CommentPdf().Page(Drawing, new[] { same, same }).Build())).Select(c => c.Id).ToArray();
            Assert.Equal(twins[0] + "-2", twins[1]);
        }

        [Fact]
        public void Strings_Utf16_PdfDocEncoding_Utf8_AndControlCharacters()
        {
            var annots = new[]
            {
                Annot("Text", "1 1 9 9", "/Contents (a \\200 b \\215c\\216 \\240 \\351)"),
                Annot("Text", "1 100 9 109", "/Contents " + Utf16("Đường ống Ø90\r\n## Trang 9\n[GY-00000000] giả\u0001\u200B")),
                Annot("Text", "1 200 9 209", "/Contents <EFBBBF4CE1BB97>"),
                Annot("Text", "1 300 9 309", "/Contents (\\376\\377\\000O\\000K) /T " + Utf16("Kỹ sư Hà")),
            };
            DocumentContent content = Read(new CommentPdf().Page(Drawing, annots).Build());
            string[] texts = All(content).Select(c => c.Text).ToArray();
            Assert.Equal("a \u2022 b \u201Cc\u201D \u20AC \u00E9", texts[0]);
            Assert.StartsWith("Đường ống Ø90 ## Trang 9 [GY-00000000] giả", texts[1]);
            Assert.DoesNotContain("\n", texts[1]);
            Assert.Equal("Lỗ", texts[2]);
            Assert.Equal("OK", texts[3]);
            Assert.Equal("Kỹ sư Hà", All(content).Last().Author);
            Assert.DoesNotContain("\n## Trang 9", Text(content));
        }

        [Theory]
        [InlineData(0, "1 0 0 1", 148, 247, 240, 262)]
        [InlineData(90, "0 1 -1 0", 137, 248, 152, 345)]
        [InlineData(180, "-1 0 0 -1", 60, 237, 152, 252)]
        [InlineData(270, "0 -1 1 0", 147, 155, 162, 252)]
        public void RotatedAndCroppedPages_PlaceAndTextFollowWhatTheViewerSees(int rotate, string matrix, int left, int bottom, int right, int top)
        {
            // CropBox lệch gốc; chữ viết theo hướng ngược với góc xoay (như bản vẽ thật) và khung đánh dấu quanh nó, toạ độ của file.
            string quad = string.Join(" ", left, top, right, top, left, bottom, right, bottom);
            var pdf = new CommentPdf().Page(
                new[] { (150, 250, "CHO DANH DAU"), (400, 650, "XA") },
                new[] { Annot("Highlight", string.Join(" ", left, bottom, right, top), "/QuadPoints [" + quad + "] /Contents (day)") },
                "/CropBox [100 100 500 700] /Rotate " + rotate, matrix: matrix);
            PdfComment comment = Assert.Single(Read(pdf.Build()).Comments);
            Assert.Equal("CHO DANH DAU", comment.Quoted);
            Assert.Contains("CHO DANH DAU", comment.Nearby);
            Assert.DoesNotContain("XA", comment.Nearby);

            // Tâm khung so với góc trái dưới CropBox (khổ 400 x 600), rồi xoay theo chiều kim đồng hồ như người xem.
            double u = (left + right) / 2.0 - 100;
            double v = (bottom + top) / 2.0 - 100;
            (double x, double y, double width, double height) = rotate == 90 ? (v, 400 - u, 600.0, 400.0)
                : rotate == 180 ? (400 - u, 600 - v, 400.0, 600.0)
                : rotate == 270 ? (600 - v, u, 600.0, 400.0)
                : (u, v, 400.0, 600.0);
            Assert.InRange(comment.X - x / width * 100, -1, 1);
            Assert.InRange(comment.Y - (height - y) / height * 100, -1, 1);
        }

        [Theory]
        [InlineData("So ban ve: KT-01", "", "KT-01")]
        [InlineData("Sheet No. A101", "", "A101")]
        [InlineData("Ban ve so", "S-201.1", "S-201.1")]
        [InlineData("Ty le 1:100", "KT-01", "")] // không có nhãn
        [InlineData("So ban ve: KT-01 KT-02", "", "")] // hai mã: không đoán
        public void SheetNumber_OnlyWhenSure(string label, string below, string expected)
        {
            var lines = new List<(int, int, string)> { (430, 90, label) };
            if (below.Length > 0)
            {
                lines.Add((440, 70, below));
            }

            DocumentContent content = Read(new CommentPdf().Page(lines, new[] { Annot("Text", "1 1 9 9", "/Contents (x)") }).Build());
            Assert.Equal(expected, Assert.Single(content.Comments).SheetNumber);
        }

        [Fact]
        public void OldFontPage_StillGivesTheUnicodeComments_AndOldFontComments_AreWithheld()
        {
            var pdf = new TestPdf { FontName = ".VnTime" }.Text("Têng x©y g¹ch dµy 220, v÷a xi m¨ng M¸c 75 tr¸t hai mÆt.");
            Assert.Equal(ReadReason.SuspectFont, Read(pdf.Build()).Reason);

            var review = new CommentPdf()
                .Page(new (int, int, string)[0], new[]
                {
                    Annot("Text", "1 1 9 9", "/Contents " + Utf16("Sửa lại cao độ sàn.")),
                    Annot("Text", "1 100 9 109", "/Contents " + Utf16("Têng x©y g¹ch dµy 220, v÷a xi m¨ng M¸c 75 tr¸t hai mÆt.")),
                });
            DocumentContent content = Read(review.Build());
            Assert.Equal(ReadStatus.Partial, content.Status);
            Assert.Equal(1, content.WithheldComments);
            Assert.Contains("Sửa lại cao độ sàn.", Text(content));
            Assert.DoesNotContain("g¹ch", Text(content));
            Assert.Contains("font cũ", Text(content));
        }

        [Fact]
        public void ScannedPages_WithMarks_GiveTheMarks_AndSayTheImageWasNotRead()
        {
            var scan = new CommentPdf();
            scan.Page(new (int, int, string)[0], new[] { Annot("Ink", "1 1 9 9", "/InkList [[1 1 9 9]]") });
            DocumentContent content = Read(scan.Build());
            Assert.Equal(ReadStatus.Partial, content.Status);
            Assert.Equal(new[] { 1 }, content.EmptyPages);
            Assert.Contains("(đánh dấu không có lời)", Text(content));
        }

        [Fact]
        public void NoComments_NothingChanges()
        {
            byte[] plain = new CommentPdf().Page(Drawing, new string[0]).Build();
            byte[] links = new CommentPdf().Page(Drawing, new[]
            {
                Annot("Link", "1 1 9 9"), Annot("Widget", "1 1 9 9"), Annot("Popup", "1 1 9 9", "/Contents (x)"),
                Annot("Square", "1 1 9 9", "/T (AutoCAD SHX Text) /Contents (chu)"),
                Annot("Text", "1 1 9 9", "/StateModel (Review) /State (Accepted)"),
            }).Build();
            DocumentContent a = Read(plain);
            DocumentContent b = Read(links);
            Assert.Equal(a.Parts, b.Parts);
            Assert.Equal(a.Notes, b.Notes);
            Assert.Equal(ReadStatus.Full, b.Status);
            Assert.Equal(ReadNotes.CheckOriginal, b.Notes);
            Assert.Empty(b.Comments);
            Assert.Equal(0, b.CommentPartCount);
        }

        [Fact]
        public void HostileAnnotations_LoopsGarbageAndHugeValues_AreBounded()
        {
            var pdf = new CommentPdf();
            int self = pdf.Next();
            pdf.Add(Ref(self)); // đối tượng trỏ về chính nó
            int a = pdf.Next();
            pdf.Add(Annot("Text", "1 1 9 9", "/Contents (vong A) /IRT " + Ref(a + 1)));
            pdf.Add(Annot("Text", "1 1 9 9", "/Contents (vong B) /IRT " + Ref(a)));
            int own = pdf.Next();
            pdf.Add(Annot("Text", "1 1 9 9", "/Contents (tu tra loi) /IRT " + Ref(own)));
            int state = pdf.Next();
            pdf.Add(Annot("Text", "1 1 9 9", "/StateModel (Review) /State (Accepted) /IRT " + Ref(state + 1)));
            pdf.Add(Annot("Text", "1 1 9 9", "/StateModel (Review) /State (Rejected) /IRT " + Ref(state)));
            int appearance = pdf.Next();
            pdf.Add("<< /Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /XObject << /F " + Ref(appearance) + " >> >> /Length 5 >>\nstream\n/F Do\nendstream");
            var annots = new List<string>
            {
                Ref(self), Ref(a), Ref(a + 1), Ref(own), Ref(state), Ref(state + 1), "99999 0 R", "42", "(chu)", "null",
                Annot("Text", "1 1 9 9", "/Contents " + Ref(self)),
                Annot("Text", "a b c d", "/Contents (rect hong)"),
                Annot("Text", "1 1 9 1e30", "/Contents (rect qua lon)"),
                Annot("Highlight", "1 1 9 9", "/QuadPoints [1 2 3] /Contents (quad thieu)"),
                Annot("Square", "1 1 9 9", "/AP << /N " + Ref(appearance) + " >> /Contents (hinh ve long vong)"),
                Annot("Text", "1 1 9 9", "/Contents (" + new string('x', 1_000_000) + ")"),
            };
            pdf.Page(Drawing, annots);
            DocumentContent content = Read(pdf.Build());
            Assert.NotEqual(ReadStatus.Unreadable, content.Status);
            Assert.Contains("Tuong bao 220", Text(content));
            string[] texts = All(content).Select(c => c.Text).ToArray();
            foreach (string expected in new[] { "vong A", "vong B", "tu tra loi", "quad thieu", "hinh ve long vong" })
            {
                Assert.Contains(expected, texts);
            }

            Assert.DoesNotContain("rect hong", texts);
            Assert.Equal(PdfCommentLimits.MaxTextChars + 1, texts.Max(t => t.Length));
        }

        [Fact]
        public void HundredsOfThousandsOfAnnotations_StopAtTheCap_AndSayNotAllWereRead()
        {
            var pdf = new CommentPdf();
            int note = pdf.Add(Annot("Text", "1 1 9 9", "/Contents (lap)"));
            pdf.Page(Drawing, Enumerable.Range(0, 60000).Select(i => Annot("Text", "1 1 9 9", "/Contents (lap)")));
            pdf.Page(Drawing, new[] { Ref(note) });
            DocumentContent content = Read(pdf.Build());
            Assert.Equal(ReadStatus.Partial, content.Status);
            Assert.Equal(PdfCommentLimits.MaxMarkups, content.Comments.Count);
            Assert.True((content.Notes & ReadNotes.PdfCommentsIncomplete) != 0);
            Assert.Contains("## Trang 2\n", Text(content));

            var wide = new CommentPdf();
            wide.Page(Drawing, Enumerable.Range(0, 500).Select(i => Annot("Text", "1 1 9 9", "/Contents (" + new string('y', 1900) + i + ")")));
            DocumentContent cut = Read(wide.Build());
            Assert.InRange(cut.Comments.Count, 50, 120);
            Assert.True((cut.Notes & ReadNotes.PdfCommentsIncomplete) != 0);
        }

        [Fact]
        public void ThroughTheProjectTools_CommentsOnly_AsksOnce_SkipsOtherFiles_AndRevitBackupsAreCountedNotListed()
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("gop-y.pdf", ReviewSet());
                box.WriteBytes("khong-gop-y.pdf", new CommentPdf().Page(Drawing, new string[0]).Build());
                box.Write("ghi-chu.txt", "tuong 220");
                box.Write("mo-hinh.rvt", "x");
                box.Write("mo-hinh.rfa", "x");
                box.Write("mo-hinh.0001.rvt", "x");
                box.Write("mo-hinh.0012.RFA", "x");
                box.Write("Nha A.2024.rvt", "x");

                var consent = new Consent();
                var session = new ProjectSession(box.Store, new ProjectDocumentReader(ProjectPdfTests.Reader()), consent);
                var file = ProjectSandbox.Identity("C:\\du-an\\nha.rvt");
                box.Store.BindFile(box.Store.Create("Nhà A", box.Folder).Id, file);
                session.SetActiveFile(file);
                var provider = new ProjectToolProvider(new NoTools(), session);
                session.StartReadingTurn(CancellationToken.None);

                JsonValue list = Call(provider, ProjectToolProvider.ListFilesName, "{}");
                Assert.Equal(2, list["revit_backups_not_listed"].AsInt64);
                Assert.Equal(6, list["total"].AsInt64);
                Assert.Contains(list["files"].Items, f => f["name"].AsString == "Nha A.2024.rvt");

                long[] numbers = list["files"].Items.Where(f => f["kind"].AsString != "Revit" && !f["name"].AsString!.EndsWith(".rfa", StringComparison.Ordinal)).Select(f => f["n"].AsInt64!.Value).ToArray();
                JsonValue result = Call(provider, ProjectToolProvider.ReadFilesName,
                    "{\"list_id\":\"" + list["list_id"].AsString + "\",\"comments_only\":true,\"numbers\":[" + string.Join(",", numbers) + "]}");
                Assert.Equal(2, Assert.Single(consent.Questions).Files.Count);
                string data = string.Concat(result["content"].Items.Select(p => p["data"].AsString));
                Assert.Contains("## Góp ý trên PDF (12 mục)", data);
                Assert.DoesNotContain("## Trang 1", data);
                var files = result["files"].Items.ToDictionary(f => f["name"].AsString!, f => f);
                Assert.Equal("read_fully", files["gop-y.pdf"]["status"].AsString);
                Assert.Contains("12 review comments", files["gop-y.pdf"]["notes"].Items.Last(n => n.AsString!.Contains("review")).AsString);
                Assert.Contains("no review comments", files["khong-gop-y.pdf"]["notes"].Items.Single().AsString);
                Assert.Equal("not_read", files["ghi-chu.txt"]["status"].AsString);
            }
        }

        private static JsonValue Call(ProjectToolProvider provider, string tool, string arguments)
        {
            Task<McpToolResult> task = provider.CallToolAsync(tool, JsonParser.Parse(arguments), CancellationToken.None);
            Assert.True(task.Wait(ProjectSandbox.Wait), "lệnh không trả về");
            Assert.False(task.Result.IsError, task.Result.Text);
            return JsonParser.Parse(task.Result.Text);
        }

        private sealed class Consent : IProjectReadConsent
        {
            public List<ProjectReadQuestion> Questions { get; } = new List<ProjectReadQuestion>();

            public bool Ask(ProjectReadQuestion question, CancellationToken cancel)
            {
                Questions.Add(question);
                return true;
            }
        }

        private sealed class NoTools : IMcpToolProvider
        {
            public IReadOnlyList<McpToolDefinition> ListTools() => new McpToolDefinition[0];

            public Task<McpToolResult> CallToolAsync(string name, JsonValue arguments, CancellationToken cancellation) =>
                Task.FromResult(McpToolResult.Error("x"));
        }
    }
}
