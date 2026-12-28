using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills;
using Xunit;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>
    /// Mục "Skill vẽ" trong khung chat (giai đoạn 5, phần không WPF): danh sách ba nhãn, bật / tắt, Tạo mới, Thêm, Sửa skill
    /// Default (tạo bản You), Xoá có hỏi, skill Admin phải xem trước khi bật, gợi ý "/", lời dặn đọc skill khi gọi đích danh,
    /// nháp do Claude viết, "Đang dùng skill vẽ …". Hộp thoại là bản giả ghi lại yêu cầu.
    /// </summary>
    public sealed class SkillsPanelViewModelTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        [Fact]
        public void Lists_AllLabels_WithSummary_AndOnlyUserSkillsDeletable()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            var admin = new FakeAdminSource();
            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn công ty.", "Theo quy chuẩn."));
            SkillLibrary library = sandbox.Library(admin);
            library.CreateUserSkill(new SkillDocument("nha-pho", "Nhà phố.", "Vẽ nhà phố."), true);

            using SkillsPanelViewModel panel = Panel(library, new FakeDialogs());

            Assert.Equal(3, panel.Items.Count);
            Assert.Contains(panel.Items, i => i.IdText == "default/luoi-truc" && i.IsEnabled && !i.CanDelete);
            Assert.Contains(panel.Items, i => i.IdText == "you/nha-pho" && i.IsEnabled && i.CanDelete);
            SkillItemViewModel adminItem = Assert.Single(panel.Items, i => i.IdText == "admin/quy-chuan");
            Assert.True(adminItem.NeedsReview);
            Assert.False(adminItem.IsEnabled);
            Assert.False(adminItem.CanDelete);
            Assert.Equal(SkillTexts.Summary(3, 2), panel.Summary);
            Assert.True(panel.HasAdminCard);
            Assert.Contains("quy-chuan", panel.AdminCardText);
            Assert.False(panel.IsEmpty);
        }

        [Fact]
        public void LabelFilter_ShowsOnlyThatLabel_AndKeepsSummaryOfAll()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            SkillLibrary library = sandbox.Library();
            library.CreateUserSkill(new SkillDocument("luoi-truc", "Bản của tôi.", "Bước 1, sửa."), true);
            using SkillsPanelViewModel panel = Panel(library, new FakeDialogs());

            Assert.Equal(new[] { SkillTexts.FilterAll, "Default", "You", "Admin" }, panel.LabelFilters.Select(f => f.Text));
            Assert.True(panel.LabelFilters[0].IsSelected);
            Assert.Equal(2, panel.Items.Count);

            panel.LabelFilters.Single(f => f.Text == "You").IsSelected = true;
            Assert.Equal("you/luoi-truc", Assert.Single(panel.Items).IdText);
            Assert.False(panel.LabelFilters[0].IsSelected);
            Assert.Equal(SkillTexts.Summary(2, 2), panel.Summary);

            panel.SelectedLabelFilter = panel.LabelFilters.Single(f => f.Text == "Admin");
            Assert.Empty(panel.Items);
            Assert.True(panel.IsFilteredEmpty);
            Assert.False(panel.IsEmpty);

            // Danh sách đổi khi đang lọc: vẫn giữ bộ lọc.
            panel.SelectedLabelFilter = panel.LabelFilters.Single(f => f.Text == "Default");
            library.CreateUserSkill(new SkillDocument("moi", "Mới.", "Nội dung."), true);
            Assert.Equal("default/luoi-truc", Assert.Single(panel.Items).IdText);
        }

        [Fact]
        public void Create_SavesUserSkill_Enabled_AndRejectsTakenName()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            library.CreateUserSkill(new SkillDocument("da-co", "Đã có.", "Nội dung."), true);
            var dialogs = new FakeDialogs();
            dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Equal(SkillTexts.TitleCreate, request.Title);
                Assert.Equal(SkillEditorMode.Edit, request.Mode);
                Assert.True(request.ShowEnableOption);
                Assert.True(request.EnableByDefault);
                Assert.Equal(SkillTexts.CreateTemplate, request.Document.Body);

                // Tên trùng skill You đã có: cửa sổ không cho lưu.
                Assert.NotEmpty(request.Validate!(new SkillDocument("da-co", "x", "y")));
                Assert.Empty(request.Validate!(new SkillDocument("moi", "x", "y")));
                return new SkillEditorResult(new SkillDocument("moi", "Skill mới.", "Vẽ theo cách mới."), true);
            });

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.CreateCommand.Execute(null);

            SkillItemViewModel created = Assert.Single(panel.Items, i => i.IdText == "you/moi");
            Assert.True(created.IsEnabled);
            Assert.True(File.Exists(Path.Combine(sandbox.Locations.UserDirectory, "moi", SkillLocations.SkillFileName)));
            Assert.Empty(dialogs.Messages);
        }

        [Fact]
        public void Create_Cancelled_ChangesNothing()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            var dialogs = new FakeDialogs();
            dialogs.EditorAnswers.Enqueue(_ => null);

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.CreateCommand.Execute(null);

            Assert.Empty(panel.Items);
            Assert.True(panel.IsEmpty);
        }

        [Fact]
        public void Add_ShowsPreviewFirst_AndImportedSkillStartsDisabled()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            string file = Path.Combine(sandbox.Root, "nhap.md");
            File.WriteAllText(file, new SkillDocument("tu-file", "Thêm từ file.", "Nội dung từ file.").ToMarkdown());
            var dialogs = new FakeDialogs { ImportFile = file };
            dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Equal(SkillEditorMode.Review, request.Mode);
                Assert.Equal(SkillTexts.TitleImport, request.Title);
                Assert.False(request.EnableByDefault);
                Assert.Equal("tu-file", request.Document.Name);
                Assert.Contains("Nội dung từ file.", request.Document.Body);
                return new SkillEditorResult(request.Document, false);
            });

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.AddCommand.Execute(null);

            SkillItemViewModel added = Assert.Single(panel.Items);
            Assert.Equal("you/tu-file", added.IdText);
            Assert.False(added.IsEnabled);
            Assert.Empty(dialogs.Messages);
        }

        [Fact]
        public void Add_BrokenFile_ShowsVietnameseMessage_AndAddsNothing()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            string file = Path.Combine(sandbox.Root, "hong.zip");
            File.WriteAllBytes(file, new byte[] { 1, 2, 3, 4, 5 });
            var dialogs = new FakeDialogs { ImportFile = file };

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.AddCommand.Execute(null);

            Assert.Empty(panel.Items);
            (string _, string message) = Assert.Single(dialogs.Messages);
            Assert.DoesNotContain("Exception", message);
            Assert.Empty(dialogs.EditorRequests);
        }

        [Fact]
        public void EditDefault_CreatesYouCopy_AndLeavesOriginalUntouched()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            string before = SkillSandbox.Snapshot(sandbox.DefaultDirectory);
            SkillLibrary library = sandbox.Library();
            var dialogs = new FakeDialogs();
            dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Contains(SkillTexts.LabelText(SkillLabel.Default), request.Intro);
                return new SkillEditorResult(new SkillDocument("luoi-truc", "Dựng lưới trục.", "Bước 1, sửa."), false);
            });

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.Items.Single(i => i.IdText == "default/luoi-truc").EditCommand.Execute(null);

            Assert.Equal(before, SkillSandbox.Snapshot(sandbox.DefaultDirectory));
            SkillItemViewModel copy = Assert.Single(panel.Items, i => i.IdText == "you/luoi-truc");
            Assert.True(copy.IsEnabled);
            Assert.True(copy.HasOrigin);
            Assert.False(panel.Items.Single(i => i.IdText == "default/luoi-truc").IsEnabled);
        }

        [Fact]
        public void Delete_AsksFirst_AndKeepsSkillWhenRefused()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            library.CreateUserSkill(new SkillDocument("xoa-thu", "Thử xoá.", "Nội dung."), true);
            var dialogs = new FakeDialogs { ConfirmAnswer = false };

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.Items.Single().DeleteCommand.Execute(null);
            Assert.Single(panel.Items);
            Assert.Single(dialogs.Confirms);

            dialogs.ConfirmAnswer = true;
            panel.Items.Single().DeleteCommand.Execute(null);
            Assert.Empty(panel.Items);
            Assert.Equal(2, dialogs.Confirms.Count);
        }

        [Fact]
        public void Delete_DefaultSkill_DoesNothing()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau", "Mẫu.", "Nội dung.");
            SkillLibrary library = sandbox.Library();
            var dialogs = new FakeDialogs { ConfirmAnswer = true };

            using SkillsPanelViewModel panel = Panel(library, dialogs);
            panel.Items.Single().DeleteCommand.Execute(null);

            Assert.Single(panel.Items);
            Assert.Empty(dialogs.Confirms);
            Assert.True(File.Exists(Path.Combine(sandbox.DefaultDirectory, "mau", SkillLocations.SkillFileName)));
        }

        [Fact]
        public void AdminSkill_MustBeReviewedBeforeEnabling()
        {
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn công ty.", "Theo quy chuẩn."));
            SkillLibrary library = sandbox.Library(admin);
            var dialogs = new FakeDialogs();

            using SkillsPanelViewModel panel = Panel(library, dialogs);

            // Người dùng đóng cửa sổ xem: vẫn tắt.
            dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Equal(SkillTexts.TitleAdminReview, request.Title);
                Assert.Equal(SkillEditorMode.View, request.Mode);
                return null;
            });
            panel.Items.Single().IsEnabled = true;
            Assert.False(library.Skills.Single().Enabled);
            Assert.True(library.Skills.Single().NeedsReview);

            // Xem xong, bấm "Đã xem, bật".
            dialogs.EditorAnswers.Enqueue(request => new SkillEditorResult(request.Document, true));
            panel.Items.Single().IsEnabled = true;
            Assert.True(library.Skills.Single().Enabled);
            Assert.False(panel.HasAdminCard);
        }

        [Fact]
        public async Task ChatCard_AdminAddedSkill_ShowsNamesOnly_OpensTheReview_AndHidesWhenPanelOpen()
        {
            // Phần D: thẻ "Admin vừa thêm skill" ở đầu khung chat (khi mục Skill vẽ đóng); bấm Xem thì mở mục và hộp xem skill.
            using var sandbox = new SkillSandbox();
            var admin = new FakeAdminSource();
            admin.Skills.Add(new SkillDocument("quy-chuan", "Quy chuẩn công ty.", "NỘI DUNG BÍ MẬT CỦA SKILL."));
            SkillLibrary library = sandbox.Library(admin);
            var dialogs = new FakeDialogs();
            var backend = new HeldBackend();
            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            Assert.False(vm.ShowAdminSkillCard);
            vm.AttachSkills(Panel(library, dialogs));

            Assert.True(vm.ShowAdminSkillCard);
            Assert.Contains("quy-chuan", vm.AdminSkillCardText);
            Assert.DoesNotContain("BÍ MẬT", vm.AdminSkillCardText);
            vm.IsSkillsPanelOpen = true;
            Assert.False(vm.ShowAdminSkillCard);
            vm.IsSkillsPanelOpen = false;

            dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Equal(SkillTexts.TitleAdminReview, request.Title);
                return new SkillEditorResult(request.Document, true);
            });
            vm.OpenAdminSkillsCommand.Execute(null);
            Assert.True(vm.IsSkillsPanelOpen);
            Assert.Single(dialogs.EditorRequests);
            Assert.False(vm.ShowAdminSkillCard);
            Assert.Equal(string.Empty, vm.AdminSkillCardText);

            // Thẻ không bao giờ thành tin nhắn gửi Claude.
            vm.InputText = "vẽ tường";
            vm.Send();
            backend.Release.TrySetResult(true);
            await WaitAsync(vm.CurrentTurn);
            Assert.All(vm.Messages, m => Assert.DoesNotContain("quy-chuan", m.Text));
        }

        [Fact]
        public void ToggleOff_DisablesSkill()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau", "Mẫu.", "Nội dung.");
            SkillLibrary library = sandbox.Library();

            using SkillsPanelViewModel panel = Panel(library, new FakeDialogs());
            panel.Items.Single().IsEnabled = false;

            Assert.False(library.Skills.Single().Enabled);
            Assert.False(panel.Items.Single().IsEnabled);
            Assert.Equal(SkillTexts.Summary(1, 0), panel.Summary);
        }

        [Fact]
        public void Suggestions_ListEnabledSkills_WhenTypingSlash()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            sandbox.AddDefault("tuong-bao", "Vẽ tường bao.", "Bước 1.");
            SkillLibrary library = sandbox.Library();
            library.CreateUserSkill(new SkillDocument("dang-tat", "Đang tắt.", "Nội dung."), false);

            using SkillsPanelViewModel panel = Panel(library, new FakeDialogs());

            panel.UpdateSuggestions("/");
            Assert.Equal(new[] { "default/luoi-truc", "default/tuong-bao" }, panel.Suggestions.Select(s => s.Id).OrderBy(s => s, StringComparer.Ordinal));
            Assert.True(panel.HasSuggestions);

            panel.UpdateSuggestions("/luoi");
            SkillSuggestion only = Assert.Single(panel.Suggestions);
            Assert.Equal("/default/luoi-truc ", only.InsertText);

            panel.UpdateSuggestions("/tường");
            Assert.Equal("default/tuong-bao", Assert.Single(panel.Suggestions).Id);

            panel.UpdateSuggestions("/luoi-truc vẽ 5 trục");
            Assert.Empty(panel.Suggestions);
            Assert.False(panel.HasSuggestions);

            panel.UpdateSuggestions("vẽ tường");
            Assert.Empty(panel.Suggestions);
        }

        [Theory]
        [InlineData("/default/luoi-truc 5 nhịp 6000 mm", "5 nhịp 6000 mm")]
        [InlineData("/luoi-truc 5 nhịp", "5 nhịp")]
        [InlineData("/luoi-truc", "Follow the skill.")]
        public void PrepareMessage_AddsReadSkillInstruction(string typed, string rest)
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            using SkillsPanelViewModel panel = Panel(sandbox.Library(), new FakeDialogs());

            string sent = panel.PrepareMessage(typed);

            Assert.Contains("read_skill", sent);
            Assert.Contains("\"default/luoi-truc\"", sent);
            Assert.EndsWith(rest, sent);
        }

        [Theory]
        [InlineData("vẽ 5 trục")]
        [InlineData("/khong-co-skill nay")]
        [InlineData("/dang-tat làm gì đó")]
        [InlineData("")]
        public void PrepareMessage_LeavesOtherTextUnchanged(string typed)
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            library.CreateUserSkill(new SkillDocument("dang-tat", "Đang tắt.", "Nội dung."), false);
            using SkillsPanelViewModel panel = Panel(library, new FakeDialogs());

            Assert.Equal(typed, panel.PrepareMessage(typed));
        }

        [Fact]
        public void ExtractDraft_TakesMarkdownBlock_UpToLastFence()
        {
            string answer = "Đây là bản nháp:\n\n```markdown\n---\nname: nha-pho\ndescription: Nhà phố.\n---\n\n# Nhà phố\n\n```text\nmã\n```\n\nHết.\n```\n\nCậu xem nhé.";

            string draft = SkillsPanelViewModel.ExtractDraft(answer);

            Assert.StartsWith("---\nname: nha-pho", draft);
            Assert.Contains("```text\nmã\n```", draft);
            Assert.EndsWith("Hết.", draft);
            Assert.DoesNotContain("Cậu xem", draft);
        }

        [Fact]
        public void ExtractDraft_WithoutFence_StartsAtFrontMatter()
        {
            string draft = SkillsPanelViewModel.ExtractDraft("Bản nháp:\r\n---\r\nname: a\r\ndescription: b\r\n---\r\nNội dung");

            Assert.Equal("---\nname: a\ndescription: b\n---\nNội dung", draft);
        }

        [Fact]
        public void OpenWith_PdfWithoutRenderer_IsUnavailable_AndSelectionIsRefused()
        {
            using var sandbox = new SkillSandbox();
            var dialogs = new FakeDialogs();
            using SkillsPanelViewModel panel = Panel(sandbox.Library(), dialogs);

            SkillOpenWithOption pdf = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);
            Assert.False(pdf.IsAvailable);
            Assert.False(panel.CanMakePdf);
            SkillOpenWithOption before = panel.SelectedOpenWith;

            panel.SelectedOpenWith = pdf;

            Assert.Same(before, panel.SelectedOpenWith);
            Assert.Single(dialogs.Messages);
        }

        [Fact]
        public void OpenWith_ButtonsFollowEveryChange_MadeByCodeOrByTheUser()
        {
            // Bước test tổng thể (ảnh giao diện "đang tạo PDF" vẫn đánh dấu Markdown): nút chọn "Mở bằng" gắn hai chiều vào
            // IsSelected; mã đổi lựa chọn thì mọi nút được báo, bấm nút thì lựa chọn đổi và được lưu.
            using var sandbox = new SkillSandbox();
            using SkillsPanelViewModel panel = Panel(sandbox.Library(), new FakeDialogs());
            SkillOpenWithOption markdown = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Markdown);
            SkillOpenWithOption word = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Word);
            Assert.Same(markdown, panel.SelectedOpenWith);
            Assert.Equal(new[] { true }, panel.OpenWithOptions.Where(o => o.IsSelected).Select(o => ReferenceEquals(o, markdown)));

            var changed = new List<SkillOpenWith>();
            foreach (SkillOpenWithOption option in panel.OpenWithOptions)
            {
                option.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(SkillOpenWithOption.IsSelected))
                    {
                        changed.Add(option.Kind);
                    }
                };
            }

            panel.SelectedOpenWith = word; // mã đổi
            Assert.True(word.IsSelected);
            Assert.False(markdown.IsSelected);
            Assert.Contains(SkillOpenWith.Word, changed);
            Assert.Contains(SkillOpenWith.Markdown, changed);

            markdown.IsSelected = true; // người dùng bấm nút
            Assert.Same(markdown, panel.SelectedOpenWith);
            Assert.False(word.IsSelected);
            markdown.IsSelected = false; // giao diện bỏ chọn: không đổi gì
            Assert.Same(markdown, panel.SelectedOpenWith);
            Assert.True(markdown.IsSelected);
        }

        [Fact]
        public void OpenWith_View_BindsTheButtonsTwoWay_NotOnlyWhenLoaded()
        {
            string xaml = System.IO.File.ReadAllText(System.IO.Path.Combine(RepoLayout.Root, "src", "AIchatREVIT.Chat", "Views", "SkillsPanelView.xaml"));
            int template = xaml.IndexOf("DataType=\"{x:Type vm:SkillOpenWithOption}\"", System.StringComparison.Ordinal);
            Assert.True(template > 0);
            string button = xaml.Substring(template, xaml.IndexOf("/>", template, System.StringComparison.Ordinal) - template);
            Assert.Contains("IsChecked=\"{Binding IsSelected, Mode=TwoWay}\"", button);
            Assert.DoesNotContain("Loaded=", button);
            Assert.DoesNotContain("Checked=\"", button.Replace("IsChecked=\"", string.Empty));
        }

        [Fact]
        public void OpenWith_RefusedChoice_ButtonGoesBackToTheCurrentOne()
        {
            using var sandbox = new SkillSandbox();
            var dialogs = new FakeDialogs();
            using SkillsPanelViewModel panel = Panel(sandbox.Library(), dialogs);
            SkillOpenWithOption pdf = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);
            SkillOpenWithOption before = panel.SelectedOpenWith;
            bool pdfReported = false;
            pdf.PropertyChanged += (_, e) => pdfReported |= e.PropertyName == nameof(SkillOpenWithOption.IsSelected);

            pdf.IsSelected = true;

            Assert.Same(before, panel.SelectedOpenWith);
            Assert.False(pdf.IsSelected);
            Assert.True(before.IsSelected);
            Assert.True(pdfReported, "nút PDF phải được báo để bỏ đánh dấu");
            Assert.Single(dialogs.Messages);
        }

        [Fact]
        public void OpenWith_Choice_IsSaved()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            using (SkillsPanelViewModel panel = Panel(library, new FakeDialogs()))
            {
                panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Word);
            }

            using SkillsPanelViewModel again = Panel(sandbox.Library(), new FakeDialogs());
            Assert.Equal(SkillOpenWith.Word, again.SelectedOpenWith.Kind);
        }

        [Fact]
        public void Open_Markdown_WritesTempCopy_InSessionTemp_AndOpensIt()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau", "Mẫu.", "Nội dung mẫu.");
            SkillLibrary library = sandbox.Library();
            var opener = new RecordingOpener();
            using SkillsPanelViewModel panel = Panel(library, new FakeDialogs(), opener);
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Markdown);

            SkillItemViewModel item = panel.Items.Single();
            item.OpenCommand.Execute(null);

            string opened = Assert.Single(opener.Opened);
            Assert.EndsWith(".md", opened);
            Assert.StartsWith(Path.GetFullPath(sandbox.Locations.TempRoot), Path.GetFullPath(opened));
            Assert.Contains("Nội dung mẫu.", File.ReadAllText(opened));
            Assert.True(item.HasExternalSession);
        }

        [Fact]
        public async Task ChatSend_WithSkillName_ShowsTypedText_ButSendsReadSkillInstruction()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            var backend = new ScriptedBackend("Đã dựng.");
            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachSkills(Panel(sandbox.Library(), new FakeDialogs()));

            vm.InputText = "/";
            Assert.True(vm.Skills!.HasSuggestions);
            vm.InputText = "/luoi-truc 5 nhịp";
            Assert.False(vm.Skills.HasSuggestions);
            vm.Send();
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal("/luoi-truc 5 nhịp", vm.Messages.First(m => m.Role == ChatRole.User).Text);
            string sent = Assert.Single(backend.Requests);
            Assert.Contains("read_skill", sent);
            Assert.EndsWith("5 nhịp", sent);
        }

        [Fact]
        public async Task SaveConversation_AsksClaudeForDraft_ThenShowsItForReview()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            string draft = new SkillDocument("nha-pho", "Nhà phố hai tầng.", "# Nhà phố\n\nVẽ tầng rồi trục.").ToMarkdown();
            var backend = new ScriptedBackend("Bản nháp:\n\n```markdown\n" + draft + "```\n");
            var dialogs = new FakeDialogs();
            dialogs.EditorAnswers.Enqueue(request =>
            {
                Assert.Equal(SkillTexts.TitleDraft, request.Title);
                Assert.Equal(SkillEditorMode.Review, request.Mode);
                Assert.Equal("nha-pho", request.Document.Name);
                return new SkillEditorResult(request.Document, true);
            });
            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachSkills(Panel(library, dialogs));

            vm.Skills!.SaveConversationCommand.Execute(null);
            await WaitAsync(vm.CurrentTurn);

            Assert.Equal(SkillTexts.DraftPrompt, Assert.Single(backend.Requests));
            Assert.Equal(SkillTexts.DraftShown, vm.Messages.First(m => m.Role == ChatRole.User).Text);
            Assert.Single(dialogs.EditorRequests);
            Assert.True(Assert.Single(library.Skills).Enabled);
            Assert.Equal("you/nha-pho", library.Skills.Single().Id.ToString());
        }

        [Fact]
        public async Task SaveConversation_WhileRunning_SaysBusy()
        {
            using var sandbox = new SkillSandbox();
            var backend = new HeldBackend();
            var dialogs = new FakeDialogs();
            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            vm.AttachSkills(Panel(sandbox.Library(), dialogs));

            vm.InputText = "vẽ tường";
            vm.Send();
            vm.Skills!.SaveConversationCommand.Execute(null);

            Assert.Equal(SkillTexts.DraftBusy, Assert.Single(dialogs.Messages).Message);
            backend.Release.TrySetResult(true);
            await WaitAsync(vm.CurrentTurn);
            Assert.Equal(1, backend.Calls);
        }

        [Fact]
        public async Task SkillUsed_ShowsNoticeOncePerTurn_BeforeTheAnswer()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("luoi-truc", "Dựng lưới trục.", "Bước 1.");
            SkillLibrary library = sandbox.Library();
            var backend = new HeldBackend();
            using var vm = new ChatViewModel(backend, new InlineUiDispatcher());
            var dialogs = new FakeDialogs();
            SkillsPanelViewModel panel = Panel(library, dialogs);
            vm.AttachSkills(panel);
            SkillId id = library.Skills.Single().Id;

            vm.InputText = "vẽ lưới";
            vm.Send();
            panel.OnSkillUsed(id);
            panel.OnSkillUsed(id);
            backend.Release.TrySetResult(true);
            await WaitAsync(vm.CurrentTurn);

            ChatMessageViewModel[] turn = vm.Messages.SkipWhile(m => m.Role != ChatRole.User).ToArray();
            // Đợt B (chủ dự án chốt 15/12/2026): chỉ còn dòng "Đã dùng skill" dưới câu trả lời, bỏ tin hệ thống "Đang dùng skill vẽ …".
            Assert.Equal(2, turn.Length);
            Assert.Equal(ChatRole.Assistant, turn[1].Role);
            Assert.DoesNotContain(turn, m => m.Role == ChatRole.System);

            // Đợt UX 2 (U15): dưới câu trả lời có đúng một dòng "Đã dùng skill" dù Claude đọc skill hai lần; bấm tên thì mở skill để xem.
            Assert.True(turn[1].HasUsedSkills);
            UsedSkillViewModel used = Assert.Single(turn[1].UsedSkills);
            Assert.EndsWith("(" + SkillTexts.LabelText(SkillLabel.Default) + ")", used.Text);
            used.OpenCommand.Execute(null);
            Assert.Equal(SkillEditorMode.View, Assert.Single(dialogs.EditorRequests).Mode);

            // Ngoài lượt: không hiện gì.
            panel.OnSkillUsed(id);
            Assert.Equal(2, vm.Messages.SkipWhile(m => m.Role != ChatRole.User).Count());
        }

        [Fact]
        public void ChatDispose_DisposesPanel_AndStopsListening()
        {
            using var sandbox = new SkillSandbox();
            SkillLibrary library = sandbox.Library();
            var vm = new ChatViewModel(new ScriptedBackend("x"), new InlineUiDispatcher());
            SkillsPanelViewModel panel = Panel(library, new FakeDialogs());
            vm.AttachSkills(panel);

            vm.Dispose();
            library.CreateUserSkill(new SkillDocument("sau-khi-dong", "Sau khi đóng.", "Nội dung."), true);

            Assert.Empty(panel.Items);
        }

        [Fact]
        public void Editor_ValidatesName_AndViewModeIsReadOnly()
        {
            var edit = new SkillEditorViewModel(new SkillEditorRequest(SkillEditorMode.Edit, "t", new SkillDocument("ten-hop-le", "Mô tả.", "Nội dung."))
            {
                AcceptText = SkillTexts.EditorSave,
                Validate = d => d.Name == "da-co" ? new[] { "trùng" } : Array.Empty<string>(),
            });
            Assert.True(edit.CanAccept);

            edit.Name = "Tên Có Dấu";
            Assert.True(edit.HasProblems);
            Assert.False(edit.CanAccept);

            edit.Name = "da-co";
            Assert.Contains("trùng", edit.ProblemsText);
            Assert.False(edit.CanAccept);

            edit.Name = "ten-moi";
            Assert.True(edit.CanAccept);
            edit.AcceptCommand.Execute(null);
            Assert.Equal("ten-moi", edit.Result!.Document.Name);

            var view = new SkillEditorViewModel(new SkillEditorRequest(SkillEditorMode.View, "t", new SkillDocument("a", "b", "c")));
            Assert.True(view.IsReadOnly);
            Assert.True(view.IsNameReadOnly);
            Assert.False(view.HasAccept);
            Assert.Equal(SkillTexts.EditorClose, view.CloseText);
        }

        private static SkillsPanelViewModel Panel(SkillLibrary library, FakeDialogs dialogs, ISkillFileOpener? opener = null) =>
            new SkillsPanelViewModel(library, new InlineUiDispatcher(), dialogs, opener ?? new RecordingOpener(), null, TimeSpan.FromMilliseconds(300));

        private static async Task WaitAsync(Task? task)
        {
            Assert.NotNull(task);
            Task finished = await Task.WhenAny(task!, Task.Delay(Timeout));
            Assert.Same(task, finished);
            await task!;
        }

        internal sealed class FakeDialogs : ISkillDialogs
        {
            public string? ImportFile { get; set; }

            public bool ConfirmAnswer { get; set; }

            public Queue<Func<SkillEditorRequest, SkillEditorResult?>> EditorAnswers { get; } = new Queue<Func<SkillEditorRequest, SkillEditorResult?>>();

            public List<SkillEditorRequest> EditorRequests { get; } = new List<SkillEditorRequest>();

            public List<(string Title, string Message)> Messages { get; } = new List<(string Title, string Message)>();

            public List<string> Confirms { get; } = new List<string>();

            public string? PickImportFile() => ImportFile;

            public string? PickExportPath(string suggestedFileName, SkillExportFormat format) => null;

            public SkillEditorResult? ShowEditor(SkillEditorRequest request)
            {
                EditorRequests.Add(request);
                return EditorAnswers.Count == 0 ? null : EditorAnswers.Dequeue()(request);
            }

            public bool Confirm(string title, string message, string confirmText, string cancelText)
            {
                Confirms.Add(message);
                return ConfirmAnswer;
            }

            public void ShowMessage(string title, string message) => Messages.Add((title, message));
        }

        internal sealed class RecordingOpener : ISkillFileOpener
        {
            public List<string> Opened { get; } = new List<string>();

            public bool CanOpen(string extension, out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public void Open(string path) => Opened.Add(path);
        }

        /// <summary>Trả một câu cố định và ghi lại câu khung chat gửi đi.</summary>
        private sealed class ScriptedBackend : IChatBackend
        {
            private readonly string _answer;

            public ScriptedBackend(string answer)
            {
                _answer = answer;
            }

            public List<string> Requests { get; } = new List<string>();

            public string ModeDescription => "thử";

            public Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Requests.Add(request.Text);
                sink.AppendText(_answer);
                return Task.CompletedTask;
            }

            public void ResetConversation()
            {
            }
        }

        /// <summary>Giữ lượt đang chạy tới khi test cho phép.</summary>
        private sealed class HeldBackend : IChatBackend
        {
            public TaskCompletionSource<bool> Release { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public int Calls { get; private set; }

            public string ModeDescription => "thử";

            public async Task RunTurnAsync(ChatTurnRequest request, IChatTurnSink sink, CancellationToken cancellationToken)
            {
                Calls++;
                await Release.Task.ConfigureAwait(false);
                sink.AppendText("xong");
            }

            public void ResetConversation()
            {
            }
        }
    }
}
