using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills;
using AIchatREVIT.Skills.Docx;
using AIchatREVIT.Tests.Skills;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>
    /// Giai đoạn 7: kịch bản Skill vẽ của bản rà soát, đi theo đúng thứ tự khách bấm trong mục "Skill vẽ" (view model thật, kho
    /// skill thật trong thư mục tạm, skill mẫu thật của bộ cài): tạo, thêm từ file .md, thêm từ .docx, dùng (Claude đọc skill qua
    /// MCP thật), tắt, xoá; sửa skill Default rồi lưu ra skill You; mở bằng Markdown, Word (sửa, lưu, xem lại, ghi) và PDF.
    /// Skill dặn làm việc nguy hiểm: xem <see cref="TamKichBanTests.TamKichBan_VoiSkillDanXoaKhongHoi_VanBiHoi"/>.
    /// Word, PDF và cửa sổ thật chỉ thử được trên Windows (checklist giai đoạn 7).
    /// </summary>
    public sealed class SkillVeTests
    {
        [Fact]
        public async Task SkillVe_TaoThemDungTatXoa_QuaKhungChatVaMcp()
        {
            using (var rig = new NghiemThuRig())
            {
                SkillsPanelViewModel panel = rig.Panel;

                // Lúc đầu: đúng các skill mẫu của bộ cài, nhãn Default, không xoá được.
                Assert.Equal(new[] { "default/luoi-truc-va-tang", "default/tuong-bao-va-san" }, panel.Items.Select(i => i.IdText).OrderBy(s => s, StringComparer.Ordinal));
                Assert.All(panel.Items, i => Assert.Equal(SkillTexts.LabelText(SkillLabel.Default), i.LabelText));
                Assert.All(panel.Items, i => Assert.False(i.CanDelete));

                // Tạo: soạn trong cửa sổ của add-in, lưu là skill You đang bật.
                rig.Dialogs.EditorAnswers.Enqueue(request =>
                {
                    Assert.Equal(SkillEditorMode.Edit, request.Mode);
                    return new SkillEditorResult(new SkillDocument("nha-pho-3-tang", "Nhà phố 3 tầng, mỗi tầng cao 3600 mm.",
                        "Bước 1: create_level cho Level 3 và Level 4, mỗi tầng cách nhau 3600 mm.\nBước 2: create_walls theo chu vi 5 x 20 m."), true);
                });
                panel.CreateCommand.Execute(null);
                SkillItemViewModel created = Assert.Single(panel.Items, i => i.IdText == "you/nha-pho-3-tang");
                Assert.True(created.IsEnabled);
                Assert.True(created.CanDelete);

                // Thêm từ file .md: xem nội dung trước, skill mới thêm vào chưa bật.
                string md = Path.Combine(rig.Skills.Root, "cau-thang.md");
                File.WriteAllText(md, new SkillDocument("cau-thang", "Cầu thang thẳng.", "Đặt cầu thang giữa hai tầng.").ToMarkdown(), new UTF8Encoding(false));
                rig.Dialogs.ImportFile = md;
                rig.Dialogs.EditorAnswers.Enqueue(request =>
                {
                    Assert.Equal(SkillEditorMode.Review, request.Mode);
                    Assert.False(request.EnableByDefault);
                    Assert.Contains("Đặt cầu thang", request.Document.Body);
                    return new SkillEditorResult(request.Document, false);
                });
                panel.AddCommand.Execute(null);
                Assert.False(Assert.Single(panel.Items, i => i.IdText == "you/cau-thang").IsEnabled);

                // Thêm từ file Word .docx (dựng ngay trong test như Word lưu): lấy phần chữ, xem trước rồi mới thêm.
                string docx = Path.Combine(rig.Skills.Root, "mai-che.docx");
                File.WriteAllBytes(docx, WordLikeDocx.Build(
                    WordLikeDocx.P("u1", WordLikeDocx.R("Mái che sân thượng"))
                    + WordLikeDocx.P("Normal", WordLikeDocx.R("Vẽ sàn mái dày 150 mm ở tầng trên cùng."))
                    + WordLikeDocx.Li(5, 0, WordLikeDocx.R("Dùng create_floor."))));
                rig.Dialogs.ImportFile = docx;
                rig.Dialogs.EditorAnswers.Enqueue(request =>
                {
                    Assert.Equal(SkillEditorMode.Review, request.Mode);
                    Assert.Equal("mai-che", request.Document.Name);
                    Assert.Contains("# Mái che sân thượng", request.Document.Body);
                    Assert.Contains("- Dùng create_floor.", request.Document.Body);
                    return new SkillEditorResult(new SkillDocument(request.Document.Name, "Mái che sân thượng.", request.Document.Body), true);
                });
                panel.AddCommand.Execute(null);
                Assert.True(Assert.Single(panel.Items, i => i.IdText == "you/mai-che").IsEnabled);
                Assert.Empty(rig.Dialogs.Messages); // không có lỗi nào

                // Dùng: gõ "/" thấy gợi ý; gọi "/nha-pho-3-tang …" thì Claude nhận lời dặn đọc skill, đọc qua MCP thật, khung chat báo
                // "đang dùng skill"; khách vẫn thấy đúng câu mình gõ.
                rig.Chat.InputText = "/";
                Assert.Contains(panel.Suggestions, s => s.Id == "you/nha-pho-3-tang");
                Assert.DoesNotContain(panel.Suggestions, s => s.Id == "you/cau-thang"); // skill chưa bật không gợi ý
                Turn used = await rig.SayAsync(
                    "/nha-pho-3-tang vẽ cho tớ",
                    "@echo-stdin",
                    NghiemThuRig.Call("list_skills", "{}"),
                    NghiemThuRig.Call("read_skill", "{\"name\":\"you/nha-pho-3-tang\"}"),
                    NghiemThuRig.Call(ToolNames.CreateLevel, "{\"levels\":[{\"elevation_mm\":7200,\"name\":\"Level 3\"},{\"elevation_mm\":10800,\"name\":\"Level 4\"}]}"),
                    "@say Đã làm theo skill nhà phố 3 tầng.");
                Assert.Equal("/nha-pho-3-tang vẽ cho tớ", used.Messages.First(m => m.IsUser).Text);
                Assert.Contains("call read_skill with name \"you/nha-pho-3-tang\"", used.Answer.Text); // Claude nhận lời dặn (chữ stdin)
                string listed = used.Tool("list_skills").Text;
                Assert.Contains("you/nha-pho-3-tang", listed);
                Assert.Contains("default/luoi-truc-va-tang", listed);
                Assert.DoesNotContain("you/cau-thang", listed); // skill tắt: Claude không thấy
                Assert.Contains("Bước 1: create_level", used.Tool("read_skill").Text);
                Assert.DoesNotContain(used.Notices, n => n.StartsWith("Đang dùng skill vẽ", StringComparison.Ordinal)); // đợt B: bỏ dòng cũ
                Assert.Equal(new[] { "AIchatREVIT: create_level" }, used.Committed);
                Assert.Contains(used.Log, e => e.Tool == "read_skill" && e.Arguments.Contains("you/nha-pho-3-tang"));
                Assert.DoesNotContain(used.Log, e => (e.Message ?? string.Empty).Contains("Bước 1")); // nhật ký không chép nội dung skill

                // Tắt: Claude không đọc được nữa; "/" không gợi ý; gọi "/tên" thì gửi nguyên văn, không kèm lời dặn.
                created.IsEnabled = false;
                Assert.False(created.IsEnabled);
                Turn off = await rig.SayAsync(
                    "/nha-pho-3-tang vẽ tiếp",
                    "@echo-stdin",
                    NghiemThuRig.Call("read_skill", "{\"name\":\"you/nha-pho-3-tang\"}"),
                    "@say-last");
                Assert.DoesNotContain("call read_skill", off.Messages.First(m => m.IsAssistant).Text);
                Assert.True(off.Tool("read_skill").IsError);
                rig.Chat.InputText = "/nha";
                Assert.DoesNotContain(panel.Suggestions, s => s.Id == "you/nha-pho-3-tang");
                rig.Chat.InputText = string.Empty;

                // Xoá: hỏi trước; bấm Huỷ thì giữ, bấm Xoá thì mất; skill Default không có nút xoá.
                rig.Dialogs.ConfirmAnswer = false;
                created.DeleteCommand.Execute(null);
                Assert.Contains(panel.Items, i => i.IdText == "you/nha-pho-3-tang");
                rig.Dialogs.ConfirmAnswer = true;
                panel.Items.Single(i => i.IdText == "you/nha-pho-3-tang").DeleteCommand.Execute(null);
                Assert.DoesNotContain(panel.Items, i => i.IdText == "you/nha-pho-3-tang");
                Assert.Equal(2, rig.Dialogs.Confirms.Count);
                Assert.Null(rig.Library.Find(new SkillId(SkillLabel.You, "nha-pho-3-tang")));
                Assert.Empty(rig.Revit.WrongThreadCalls);
            }
        }

        [Fact]
        public void SkillVe_SuaDefaultRaYou_MoBangMarkdownWordPdf()
        {
            var pdf = new FakePdf();
            using (var rig = new NghiemThuRig(pdf: pdf))
            {
                SkillsPanelViewModel panel = rig.Panel;
                string defaultBefore = SkillSandbox.Snapshot(rig.Skills.DefaultDirectory);

                // Sửa skill Default rồi lưu: ra skill You mới (cùng tên), bản gốc giữ nguyên và tự tắt.
                SkillItemViewModel original = panel.Items.Single(i => i.IdText == "default/luoi-truc-va-tang");
                rig.Dialogs.EditorAnswers.Enqueue(request =>
                {
                    Assert.Contains(SkillTexts.LabelText(SkillLabel.Default), request.Intro);
                    return new SkillEditorResult(new SkillDocument(request.Document.Name, request.Document.Description, request.Document.Body + "\n\nBước 9: bước trục mặc định 6000 mm."), false);
                });
                original.EditCommand.Execute(null);
                SkillItemViewModel copy = Assert.Single(panel.Items, i => i.IdText == "you/luoi-truc-va-tang");
                Assert.True(copy.IsEnabled);
                Assert.True(copy.HasOrigin);
                Assert.Contains("Bước 9", copy.Entry.Document.Body);
                Assert.False(panel.Items.Single(i => i.IdText == "default/luoi-truc-va-tang").IsEnabled);
                Assert.Equal(defaultBefore, SkillSandbox.Snapshot(rig.Skills.DefaultDirectory));

                // Mở bằng Markdown: bản sao .md trong thư mục tạm của add-in (không mở thẳng file gốc).
                panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Markdown);
                SkillItemViewModel sample = panel.Items.Single(i => i.IdText == "default/tuong-bao-va-san");
                sample.OpenCommand.Execute(null);
                string mdFile = rig.Opener.Opened.Last();
                Assert.EndsWith(".md", mdFile);
                Assert.StartsWith(Path.GetFullPath(rig.Skills.Locations.TempRoot), Path.GetFullPath(mdFile));
                Assert.Contains("Tường bao và sàn", File.ReadAllText(mdFile));

                // Mở bằng Word: bản .docx; sửa trong "Word", lưu, bấm "Đọc lại", xem lại rồi Ghi: skill Default ra skill You, gốc giữ nguyên.
                panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Word);
                sample = panel.Items.Single(i => i.IdText == "default/tuong-bao-va-san");
                sample.OpenCommand.Execute(null);
                string wordFile = rig.Opener.Opened.Last();
                Assert.EndsWith(".docx", wordFile);
                string fromWord = DocxReader.Read(File.ReadAllBytes(wordFile)).Markdown;
                Assert.Contains("Tường bao và sàn", fromWord);
                File.WriteAllBytes(wordFile, DocxWriter.Write(fromWord.Replace("Tường bao và sàn theo lưới trục", "Tường bao và sàn (đã sửa trong Word)")));
                rig.Dialogs.EditorAnswers.Enqueue(request =>
                {
                    Assert.Equal(SkillEditorMode.Review, request.Mode);
                    Assert.Equal(SkillTexts.TitleExternal, request.Title);
                    Assert.Contains("đã sửa trong Word", request.Document.Body);
                    return new SkillEditorResult(request.Document, true);
                });
                panel.Items.Single(i => i.IdText == "default/tuong-bao-va-san").ReadBackCommand.Execute(null);
                SkillItemViewModel fromWordCopy = Assert.Single(panel.Items, i => i.IdText == "you/tuong-bao-va-san");
                Assert.Contains("đã sửa trong Word", fromWordCopy.Entry.Document.Body);
                Assert.Equal(defaultBefore, SkillSandbox.Snapshot(rig.Skills.DefaultDirectory));

                // Mở bằng PDF: chỉ để xem; PDF dựng ngoài luồng giao diện rồi mở.
                Assert.True(panel.CanMakePdf);
                panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);
                int openedBefore = rig.Opener.Opened.Count;
                panel.Items.Single(i => i.IdText == "you/luoi-truc-va-tang").OpenCommand.Execute(null);
                Assert.True(SpinWait.SpinUntil(() => rig.Opener.Opened.Count > openedBefore, TimeSpan.FromSeconds(20)), "PDF không được mở");
                string pdfFile = rig.Opener.Opened.Last();
                Assert.EndsWith(".pdf", pdfFile);
                Assert.Equal(FakePdf.Content, File.ReadAllText(pdfFile));
                Assert.Contains("Bước 9", pdf.LastDocument!.Body);
                Assert.NotEqual(Thread.CurrentThread.ManagedThreadId, pdf.Thread); // không dựng trên luồng giao diện (luồng của test)

                // Claude chỉ đọc SKILL.md: bản Word / PDF không làm đổi skill nào.
                Assert.Equal(new[] { "default/luoi-truc-va-tang", "default/tuong-bao-va-san", "you/luoi-truc-va-tang", "you/tuong-bao-va-san" },
                    rig.Library.Skills.Select(s => s.Id.ToString()).OrderBy(s => s, StringComparer.Ordinal));
                Assert.Empty(rig.Dialogs.Messages);
            }
        }

        /// <summary>Máy in PDF giả: ghi một chuỗi cố định, ghi lại luồng chạy.</summary>
        private sealed class FakePdf : ISkillPdfRenderer
        {
            public const string Content = "%PDF-1.7 (bản giả cho test)";

            public SkillDocument? LastDocument { get; private set; }

            public int Thread { get; private set; }

            public bool IsAvailable(out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation) => Task.Run(() =>
            {
                LastDocument = document;
                Thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                File.WriteAllText(pdfPath, Content);
            });
        }
    }
}
