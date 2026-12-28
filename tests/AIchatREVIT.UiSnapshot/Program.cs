using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using AIchatREVIT.Agent;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Progress;
using AIchatREVIT.Chat.Safety;
using AIchatREVIT.Chat.Settings;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Chat.Views;
using AIchatREVIT.Device;
using AIchatREVIT.Skills;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.UiSnapshot
{
    /// <summary>
    /// Chụp ảnh giao diện AIchatREVIT ngoài Revit. Tham số: --out &lt;thư mục&gt; (ghi các file PNG, index.html và
    /// ui-snapshot-&lt;nền&gt;.txt). Mỗi cảnh vẽ ở giao diện sáng và tối, cỡ 100% (96 DPI) và 150% (144 DPI). Mã thoát 0 khi mọi
    /// ảnh vẽ được và không trơn, 1 khi có ảnh lỗi, 3 khi quá hạn. Chữ in ra log là ASCII để log CI đọc được.
    /// </summary>
    internal static partial class Program
    {
        /// <summary>Bề rộng khung chat trong ảnh (px logic): cỡ một bảng dock cạnh Revit.</summary>
        private const double PaneWidth = 380;

        private const double PaneMinHeight = 560;
        private const double PaneMaxHeight = 1100;

        private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan WholeRunTimeout = TimeSpan.FromMinutes(8);
        private static readonly double[] Scales = { 1.0, 1.5 };
        private static readonly StringBuilder Report = new StringBuilder();
        private static readonly object ReportLock = new object();
        private static string _reportFile = string.Empty;

        [STAThread]
        private static int Main(string[] args)
        {
            string outDir = Path.Combine(Path.GetTempPath(), "aichatrevit-ui-" + Guid.NewGuid().ToString("N"));
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--out")
                {
                    outDir = args[i + 1];
                }
            }

            Directory.CreateDirectory(outDir);
            string tag = Environment.Version.Major >= 5 ? "net" + Environment.Version.Major : "net48";
            _reportFile = Path.Combine(outDir, "ui-snapshot-" + tag + ".txt");
            Log("AIchatREVIT UI snapshot");
            Log("utc=" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
            Log("framework=" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            Log("os=" + Environment.OSVersion.VersionString);
            StartWatchdog();

            var results = new List<(Scene Scene, ThemeKind Theme, double Scale, Shot? Shot, string? Error)>();
            foreach (Scene scene in Scenes().Concat(UxProgressScenes()).Concat(Ux3Scenes()).Concat(ProjectScenes()))
            {
                foreach (ThemeKind theme in new[] { ThemeKind.Light, ThemeKind.Dark })
                {
                    foreach (double scale in Scales)
                    {
                        string file = Path.Combine(outDir, FileName(scene, theme, scale));
                        try
                        {
                            Shot shot = scene.Shoot(theme, scale, file);
                            results.Add((scene, theme, scale, shot, null));
                            Log("shot=" + shot.File + " size=" + shot.PixelWidth + "x" + shot.PixelHeight + " colors=" + shot.Colors
                                + " transparent=" + shot.TransparentPercent.ToString("0.0", CultureInfo.InvariantCulture) + "%"
                                + (shot.LooksBlank ? " BLANK" : string.Empty));
                        }
                        catch (Exception ex)
                        {
                            string error = ex.GetType().Name + ": " + Ascii(ex.Message);
                            results.Add((scene, theme, scale, null, error));
                            Log("failed=" + Path.GetFileName(file) + " error=" + error);
                            if (ex.InnerException != null)
                            {
                                Log("inner=" + ex.InnerException.GetType().Name + ": " + Ascii(ex.InnerException.Message));
                            }

                            Log("stack=" + Ascii((ex.StackTrace ?? string.Empty).Replace("\r", string.Empty).Replace("\n", " | ")));
                        }
                    }
                }
            }

            WriteIndex(outDir, results);
            int images = results.Count(r => r.Shot != null);
            int blank = results.Count(r => r.Shot != null && r.Shot.LooksBlank);
            int failed = results.Count(r => r.Shot == null);
            Log("images=" + images + " blank=" + blank + " failed=" + failed);
            int exit = failed == 0 && blank == 0 ? 0 : 1;
            Log("exit=" + exit);
            return exit;
        }

        /// <summary>Ghi một dòng vào log (màn hình và file).</summary>
        public static void Log(string line)
        {
            lock (ReportLock)
            {
                Console.WriteLine(line);
                Report.AppendLine(line);
                if (_reportFile.Length > 0)
                {
                    File.WriteAllText(_reportFile, Report.ToString(), new UTF8Encoding(false));
                }
            }
        }

        public static string Ascii(string text)
        {
            var builder = new StringBuilder();
            foreach (char c in (text ?? string.Empty).Normalize(NormalizationForm.FormD))
            {
                if (c < 128)
                {
                    builder.Append(c);
                }
                else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'D' : '?');
                }
            }

            return builder.ToString();
        }

        private static string FileName(Scene scene, ThemeKind theme, double scale) =>
            scene.Id + "-" + (theme == ThemeKind.Light ? "sang" : "toi") + "-" + ((int)Math.Round(scale * 100)).ToString(CultureInfo.InvariantCulture) + ".png";

        /// <summary>Lưới cuối: một cảnh treo thì vẫn ghi log và thoát, không giữ máy CI tới hết hạn của bước.</summary>
        private static void StartWatchdog()
        {
            var thread = new Thread(() =>
            {
                Thread.Sleep(WholeRunTimeout);
                Log("timeout=whole run over " + WholeRunTimeout.TotalMinutes + " min");
                Log("exit=3");
                Environment.Exit(3);
            })
            {
                IsBackground = true,
            };
            thread.Start();
        }

        // ---------------- các cảnh ----------------

        private sealed class Scene
        {
            public Scene(string id, string caption, Func<ThemeKind, double, string, Shot> shoot)
            {
                Id = id;
                Caption = caption;
                Shoot = shoot;
            }

            public string Id { get; }

            public string Caption { get; }

            public Func<ThemeKind, double, string, Shot> Shoot { get; }
        }

        private static IEnumerable<Scene> Scenes()
        {
            yield return new Scene("01-khung-chat", "Khung chat đang trò chuyện: câu hỏi, câu trả lời có markdown, báo dùng skill, một lỗi", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    chat.Backend.Enqueue(ScriptedBackend.GridTurn);
                    chat.Backend.Enqueue(ScriptedBackend.ErrorTurn);
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.SendAndWait(SampleText.AskGrid);
                        chat.SendAndWait(SampleText.AskRename);
                    });
                }
            });

            yield return new Scene("02-khung-chat-dang-chay", "Khung chat khi Claude đang chạy lệnh: dòng trạng thái báo lệnh, nút Dừng", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    chat.Backend.Enqueue(ScriptedBackend.GridTurn);
                    chat.Backend.Enqueue(ScriptedBackend.RunningTurn);
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.SendAndWait(SampleText.AskGrid);
                        chat.ViewModel.InputText = SampleText.AskLevel;
                        chat.ViewModel.Send();
                        string using_ = AgentTexts.StatusUsingTool(SampleText.ToolName(ToolNames.CreateLevel));
                        Require(Renderer.PumpUntil(() => chat.ViewModel.StatusText == using_, StepTimeout), "running turn did not reach tool status");
                    });
                }
            });

            yield return new Scene("03-chua-dang-nhap", "Khung chat trống, Claude Code chưa đăng nhập: dòng nhắc kèm nút Đăng nhập (mở Cài đặt, phần Tài khoản)", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: false, withSkills: false))
                {
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, chat.WaitAccount);
                }
            });

            yield return new Scene("04-lan-chay-dau", "Màn hình giới thiệu (lần chạy đầu) phủ lên khung chat", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    // 15/12/2026: màn hình lần chạy đầu là màn hình giới thiệu (không còn bước đồng ý dữ liệu).
                    var step = new FirstRunStep(
                        FirstRunTexts.IntroStepId,
                        FirstRunTexts.IntroVersion,
                        AddinInfo.ProductName,
                        AddinInfo.IntroLines("26.12.3"),
                        FirstRunTexts.IntroAccept,
                        FirstRunTexts.IntroAcceptToolTip);
                    var state = new FirstRunState(new[] { step }, new MemoryFirstRunStore());
                    using (FirstRunPanel panel = FirstRunPanel.Attach(chat.Page, new FirstRunViewModel(state)))
                    {
                        return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, chat.WaitAccount);
                    }
                }
            });

            yield return new Scene("05-skill-ve", "Mục Skill vẽ: ba nhãn Default / You / Admin, thẻ Admin vừa thêm skill, Mở bằng, đang tạo PDF", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: true))
                {
                    SkillsPanelViewModel skills = chat.ViewModel.Skills!;
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        skills.SelectedOpenWith = skills.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);
                        chat.ViewModel.IsSkillsPanelOpen = true;
                        Renderer.Settle();
                        skills.Items.Single(i => i.Name == "luoi-truc-va-tang").OpenCommand.Execute(null);
                        Require(Renderer.PumpUntil(() => skills.IsMakingPdf, StepTimeout), "pdf progress not shown: " + string.Join(" / ", chat.Dialogs.Messages));
                    });
                }
            });

            yield return new Scene("06-skill-xem", "Cửa sổ xem một skill Default (bấm Xem trong mục Skill vẽ)", (theme, scale, file) =>
            {
                using (var sandbox = new SkillSandbox())
                {
                    var dialogs = new CapturingSkillDialogs();
                    using (SkillsPanelViewModel skills = NewSkillsPanel(sandbox, dialogs))
                    {
                        skills.Items.Single(i => i.Name == "luoi-truc-va-tang" && i.Entry.Label == SkillLabel.Default).ViewCommand.Execute(null);
                        SkillEditorRequest request = dialogs.LastEditor ?? throw new InvalidOperationException("view did not open the editor");
                        var window = new SkillEditorWindow(new SkillEditorViewModel(request), new ThemeState(theme));
                        return Renderer.RenderWindow(window, scale, file);
                    }
                }
            });

            yield return new Scene("07-hop-xac-nhan-xoa-skill", "Thẻ xác nhận xoá một skill You (thẻ trong khung chat, đợt LV1-TB)", (theme, scale, file) =>
            {
                using (var sandbox = new SkillSandbox())
                {
                    var dialogs = new CapturingSkillDialogs();
                    using (SkillsPanelViewModel skills = NewSkillsPanel(sandbox, dialogs))
                    {
                        skills.Items.Single(i => i.Name == "cot-vuong-400").DeleteCommand.Execute(null);
                        var asked = dialogs.LastConfirm ?? throw new InvalidOperationException("delete did not ask");
                        return ShootCard(theme, scale, file, new ApprovalRequest(string.Empty, asked.Title, asked.Message, new string[0], new[] { asked.Confirm, asked.Cancel }, 1));
                    }
                }
            });

            yield return new Scene("08-hop-xac-nhan-dang-xuat", "Thẻ xác nhận đăng xuất Claude Code (thẻ trong khung chat, đợt LV1-TB)", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    chat.ViewModel.EnsureAccountChecked();
                    chat.WaitAccount();
                    chat.ViewModel.LogoutCommand.Execute(null);
                    var asked = chat.Prompts.Last ?? throw new InvalidOperationException("logout did not ask");
                    return ShootCard(theme, scale, file, new ApprovalRequest(string.Empty, asked.Title, asked.Message, new string[0], new[] { asked.Confirm, asked.Cancel }, 1));
                }
            });
            // Lượt 3 của đợt nâng cấp (bước gộp G3): nút "Lịch sử" (N7) trên thanh trên cùng, thanh gợi ý / làm lại / đính kèm bảng
            // (N8) ngay trên ô nhập. Bảng của nút "Lịch sử" là Popup (cửa sổ riêng) nên không có trong ảnh khung chat.
            yield return new Scene("09-goi-y-va-lich-su", "Khung chat trống của một file: nút Lịch sử, gợi ý câu lệnh mẫu theo mô hình, nút Đính kèm bảng", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true))
                {
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        Require(chat.ViewModel.ShowPromptSuggestions, "prompt suggestions not shown");
                    });
                }
            });

            yield return new Scene("10-lam-lai-cau-truoc", "Sau một lượt đã vẽ: bấm Làm lại câu trước, câu cũ điền lại vào ô nhập kèm nhắc bấm Ctrl+Z", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true))
                {
                    chat.Backend.Enqueue(ScriptedBackend.GridTurn);
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.SendAndWait(SampleText.AskGrid);
                        chat.Tracker!.OnTransactions(ModelChangeKind.Committed, new[] { ToolNames.TransactionPrefix + ToolNames.CreateGrids });
                        chat.ViewModel.RedoLastCommand.Execute(null);
                        Require(chat.ViewModel.HasPromptNotice, "undo hint not shown");
                    });
                }
            });

            yield return new Scene("11-xem-truoc-bang", "Đính kèm bảng CSV toạ độ cột: xem trước rồi mới Chèn vào ô nhập", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true))
                {
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.ViewModel.InputText = "Đặt cột ở Level 1 theo bảng toạ độ (mm) đính kèm bên dưới:";
                        chat.ViewModel.AttachTableCommand.Execute(null);
                        Require(Renderer.PumpUntil(() => chat.ViewModel.HasPendingTable, StepTimeout), "table preview not shown: " + chat.ViewModel.PromptNotice);
                    });
                }
            });
            yield return new Scene("12-xem-truoc-se-lam", "Bật Xem trước rồi nhờ vẽ: thẻ nhắc đang bật, thẻ Sẽ làm (các lệnh ghi đã bị chặn) ở cửa sổ thẻ, với Làm thật / Thôi", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    // Như add-in (đợt N10): dòng của thẻ do cổng xem trước dựng từ ý định của lệnh ghi (PreviewTexts.PlanLines).
                    chat.ViewModel.AttachPreview(new SamplePreviewSession(PreviewTexts.PlanLines(new[]
                    {
                        new WriteIntent(ToolNames.CreateWalls, 4, false, "Vẽ 4 tường Generic - 200mm ở Level 1, cao 3000 mm.", new[] { "Tường bao 10 000 × 8 000 mm" }),
                        new WriteIntent(ToolNames.PlaceDoorWindow, 1, false, "Đặt 1 cửa đi Single-Flush 900 × 2100 mm."),
                    })));
                    chat.ViewModel.AttachAuto(new AutoTurn()); // ô tick "Tự động" trên nút Xem trước
                    chat.Backend.Enqueue(ScriptedBackend.PreviewTurn);
                    chat.WaitAccount();
                    chat.ViewModel.TogglePreviewCommand.Execute(null);
                    chat.SendAndWait(SampleText.AskWalls);
                    Require(chat.ViewModel.HasPreviewCard && chat.ViewModel.ShowPreviewReminder, "preview card not shown");
                    return ShootCardWindow(chat, theme, scale, file);
                }
            });

            // Đợt cải thiện UX (bước 2): bảng Cài đặt (Popup là cửa sổ riêng nên vẽ nội dung SettingsPanel trong một cửa sổ), lời chào ở
            // file chưa có chat, dòng nhắc khi gói Free. Thẻ hết thời hạn dùng chung DeviceCardsView với các thẻ thiết bị nên chỉ có
            // unit test (GreetingAndExpiryTests), chưa có ảnh.
            yield return new Scene("13-cai-dat", "Bảng Cài đặt: Tài khoản (gói Pro), Model đang chọn Sonnet, Mức suy nghĩ Vừa, Tuỳ chọn lưu lịch sử", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true, plan: AccountPlan.Pro))
                {
                    chat.ViewModel.EnsureAccountChecked();
                    chat.WaitAccount();
                    chat.ViewModel.AttachSettings(new MemoryChatPreferencesStore(new ChatPreferences("sonnet", ClaudeEffort.Medium)), p => { });
                    var panel = new SettingsPanel { DataContext = chat.ViewModel.Settings };
                    var window = new Window
                    {
                        Content = panel,
                        SizeToContent = SizeToContent.WidthAndHeight,
                        WindowStyle = WindowStyle.None,
                        ResizeMode = ResizeMode.NoResize,
                    };
                    window.SetResourceReference(Control.ForegroundProperty, "CR.Text");
                    window.SetResourceReference(Control.BackgroundProperty, "CR.PanelBackground");
                    window.SetResourceReference(Control.FontFamilyProperty, "CR.UiFont");
                    window.SetResourceReference(Control.FontSizeProperty, "CR.BodyFontSize");
                    using (ThemeResources.Attach(window, new ThemeState(theme)))
                    {
                        return Renderer.RenderWindow(window, scale, file);
                    }
                }
            });

            yield return new Scene("14-loi-chao", "Khung chat ở file chưa có chat: thẻ lời chào (liên hệ, bản đang cài, có bản mới) kèm nút Đóng", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withGreeting: true, plan: AccountPlan.Pro))
                {
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        Require(chat.ViewModel.Greeting!.IsVisible, "greeting not shown");
                    });
                }
            });

            yield return new Scene("15-goi-free", "Đã đăng nhập nhưng gói Free: dòng nhắc cần gói Pro, Max hoặc Ultra kèm nút Mở Cài đặt", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, plan: AccountPlan.Free))
                {
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        Require(chat.ViewModel.ShowAccountNag, "plan nag not shown");
                    });
                }
            });
        }

        /// <summary>Hàm dựng cảnh bảng Cài đặt có kết quả "Kiểm tra hệ thống" (đợt cải thiện UX, bước 3, nhóm B).</summary>
        private static IEnumerable<Scene> UxProgressScenes()
        {
            yield return new Scene("16-kiem-tra-he-thong", "Bảng Cài đặt sau khi bấm Kiểm tra hệ thống: 4 mục Đạt, 2 mục Lỗi kèm cách sửa; nút Xuất gói báo lỗi", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false, withRound3: true, plan: AccountPlan.Pro))
                {
                    chat.ViewModel.EnsureAccountChecked();
                    chat.WaitAccount();
                    chat.ViewModel.AttachSettings(new MemoryChatPreferencesStore(new ChatPreferences("sonnet", ClaudeEffort.Medium)), p => { });
                    string data = Path.Combine(Path.GetTempPath(), "aichatrevit-snapshot-" + Guid.NewGuid().ToString("N"));
                    try
                    {
                        chat.ViewModel.AttachDiagnostics(new SampleCheckHost(data));
                        SettingsViewModel settings = chat.ViewModel.Settings;
                        settings.RunCheckCommand.Execute(null);
                        Require(Renderer.PumpUntil(() => settings.CheckItems.Count == 6, StepTimeout), "system check did not finish");
                        var panel = new SettingsPanel { DataContext = settings };
                        var window = new Window
                        {
                            Content = panel,
                            SizeToContent = SizeToContent.WidthAndHeight,
                            WindowStyle = WindowStyle.None,
                            ResizeMode = ResizeMode.NoResize,
                        };
                        window.SetResourceReference(Control.ForegroundProperty, "CR.Text");
                        window.SetResourceReference(Control.BackgroundProperty, "CR.PanelBackground");
                        window.SetResourceReference(Control.FontFamilyProperty, "CR.UiFont");
                        window.SetResourceReference(Control.FontSizeProperty, "CR.BodyFontSize");
                        settings.Open(SettingsSection.Diagnostics);
                        using (ThemeResources.Attach(window, new ThemeState(theme)))
                        {
                            return Renderer.RenderWindow(window, scale, file);
                        }
                    }
                    finally
                    {
                        try
                        {
                            Directory.Delete(data, true);
                        }
                        catch (Exception)
                        {
                            // Thư mục thử không có thì bỏ qua.
                        }
                    }
                }
            });

            yield return new Scene("17-tien-do-lenh-dai", "Lệnh hàng loạt đang chạy: dòng nhắc sắp hết hạn mức (kèm phần trăm và giờ làm mới), dòng trạng thái có \"Đang làm 12/40\" và nút Dừng", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    var feed = new SampleProgressFeed();
                    chat.ViewModel.AttachToolProgress(feed);
                    chat.Backend.Enqueue(async (sink, token) =>
                    {
                        if (sink is IUsageWarningSink warnings)
                        {
                            warnings.ReportUsageWarning(new UsageWarning(85, new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.FromHours(7)), string.Empty));
                        }

                        sink.ReportStatus(AgentTexts.StatusUsingTool(SampleText.ToolName(ToolNames.CreateWalls)));
                        await System.Threading.Tasks.Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    });
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.ViewModel.InputText = SampleText.AskWalls;
                        chat.ViewModel.Send();
                        Require(Renderer.PumpUntil(() => chat.ViewModel.IsRunning, StepTimeout), "turn did not start");
                        feed.Raise(new ToolProgressSnapshot(12, 40));
                        Require(Renderer.PumpUntil(() => chat.ViewModel.HasToolProgress && chat.ViewModel.Messages.Any(m => m.Text.StartsWith("Gói của bạn sắp hết")), StepTimeout), "progress or usage warning not shown");
                    });
                }
            });

            // Đợt LV1 + feedback F1: thẻ xác nhận của cổng an toàn ở cửa sổ riêng: kế hoạch tạo mới của lệnh gộp.
            yield return new Scene("18-the-xac-nhan", "Cửa sổ thẻ: kế hoạch tạo mới \"24 tường, 3 sàn, 9 cửa\" với Đồng ý / Không, dòng nhắc hoàn thành thẻ trước khi gửi tin", (theme, scale, file) =>
            {
                ConfirmationText text = SafetyTexts.Confirmation(WriteIntent.ForCreationPlan(
                    ToolNames.CreateWalls, CreationPlan.Of(("tường", 24), ("sàn", 3), ("cửa", 9)), 0, false, "Dựng một tầng nhà 12 × 8 m ở Level 1."));
                return ShootCard(theme, scale, file,
                    new ApprovalRequest(text.Title, text.Instruction, text.Content, text.Lines, new[] { SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo }, 1),
                    (chat, card) =>
                    {
                        chat.ViewModel.InputText = SampleText.AskWalls;
                        chat.ViewModel.Send(); // tin không được gửi: thẻ nhắc hoàn thành trước
                        Require(card.ShowReminder, "reminder not shown");
                    });
            });
            // Đợt LV1-TB: thông báo của add-in là thẻ một nút "Đóng" trong khung chat (thay hộp TaskDialog của nút ribbon).
            yield return new Scene("19-the-thong-bao", "Thẻ thông báo một nút Đóng trong khung chat (nút Thư mục xuất không mở được thư mục)", (theme, scale, file) =>
                ShootCard(theme, scale, file, new ApprovalRequest(string.Empty, "Thư mục xuất",
                    "Không mở được thư mục xuất: không tìm thấy thư mục Documents, Documents nằm trên ổ mạng, hoặc trong thư mục AIchatREVIT có lối tắt.",
                    new string[0], new[] { ChatTexts.NoticeClose }, 0)));
            // Đợt LV1-HT: nút Hoàn tác trong khung chat. Ảnh 20: sau một việc Claude ghi 3 bước, khách đã tự sửa Revit một bước: nút tắt, có ô tích "Lùi cả phần tôi tự sửa sau đó".
            yield return new Scene("20-nut-hoan-tac", "Nút Hoàn tác sau một việc đã ghi vào mô hình, khách đã tự sửa Revit sau đó: nút tắt kèm lý do và ô tích Lùi cả phần tôi tự sửa", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    var dispatcher = new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher);
                    chat.ViewModel.AttachApproval(new ApprovalCardViewModel(dispatcher));
                    var undo = new UndoController(new UndoLedger(ToolNames.TransactionPrefix, ToolNames.InnerTransactionPrefix), new SampleUndoEnvironment(), dispatcher);
                    chat.ViewModel.AttachUndo(undo);
                    undo.FeatureEnabled = true;
                    undo.MarkTurnStart();
                    foreach (string tool in new[] { ToolNames.CreateWalls, ToolNames.CreateFloor, ToolNames.PlaceDoorWindow })
                    {
                        undo.OnDocumentChanged("doc:1", ModelChangeKind.Committed, new[] { ToolNames.TransactionName(tool) }, new long[] { 1 });
                    }

                    undo.OnDocumentChanged("doc:1", ModelChangeKind.Committed, new[] { "Move" }, new long[0]);
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        Require(Renderer.PumpUntil(() => undo.IsVisible && undo.ShowIncludeManual && !undo.CanUndo, StepTimeout), "undo bar not shown");
                    });
                }
            });
            // Ảnh 21: thẻ "Đồng ý / Hủy hoàn tác" sau khi đã lùi mô hình về trước việc đó (cùng thẻ xác nhận của khung chat).
            yield return new Scene("21-the-hoan-tac", "Thẻ sau khi bấm Hoàn tác: Đồng ý (giữ trạng thái đã lùi) hoặc Hủy hoàn tác (trả lại kết quả)", (theme, scale, file) =>
                ShootPaneCard(theme, scale, file, new ApprovalRequest(string.Empty, ChatTexts.UndoCardInstruction(3), ChatTexts.UndoCardContent, new string[0],
                    new[] { ChatTexts.UndoCardAgree, ChatTexts.UndoCardCancel }, 1, hint: ChatTexts.UndoCardHint, inChatPane: true)));

            // Feedback F1 / F3: dòng nhắc trong khung chat (ô nhập vẫn thấy), câu hỏi của trợ lý, cửa sổ báo cáo điều tự chọn.
            yield return new Scene("22-dong-nhac-dang-cho", "Khung chat khi một thẻ đang chờ ở cửa sổ riêng: dòng nhắc kèm nút Mở cửa sổ, ô nhập vẫn thấy", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    var card = new ApprovalCardViewModel(new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher));
                    chat.ViewModel.AttachApproval(card);
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        card.Present(new ApprovalRequest(string.Empty, "Tường cao bao nhiêu?", string.Empty, new string[0], new[] { "3000 mm", "3600 mm", ChatTexts.WindowClose }, 2), CancellationToken.None);
                        Require(Renderer.PumpUntil(() => chat.ViewModel.Desk.IsWaiting, StepTimeout), "waiting bar not shown");
                    });
                }
            });
            yield return new Scene("50-dinh-kem", "File đính kèm chờ gửi: nhãn ảnh và Word kèm nút Bỏ, dòng báo file được gửi tới máy chủ mô hình", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    chat.ViewModel.AttachFileTools(new WpfAttachmentPicker(), new WpfImagePreparer());
                    var pixels = new byte[64 * 48 * 3];
                    BitmapSource sample = BitmapSource.Create(64, 48, 96, 96, PixelFormats.Bgr24, null, pixels, 64 * 3);
                    return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                    {
                        chat.WaitAccount();
                        chat.ViewModel.AddPastedImage(WpfImagePreparer.ClipboardPng(sample));
                        Require(Renderer.PumpUntil(() => chat.ViewModel.HasAttachments, StepTimeout), "attachment not shown: " + chat.ViewModel.PromptNotice);
                        chat.ViewModel.InputText = "Vẽ tường theo ảnh này";
                    });
                }
            });
            yield return new Scene("23-cau-hoi", "Cửa sổ thẻ: câu hỏi của trợ lý với các nút lựa chọn và Đóng", (theme, scale, file) =>
                ShootCard(theme, scale, file, new ApprovalRequest(string.Empty, "Tường bao dùng loại nào?", string.Empty, new string[0],
                    new[] { "Generic - 200mm", "M_Tường gạch 220", ChatTexts.WindowClose }, 2, isQuestion: true)));
            // Câu hỏi của trợ lý chép y chữ và nút của thẻ xoá thật (ảnh 51) so với thẻ thật (ảnh 52): chỉ câu hỏi có nhãn trên đầu.
            yield return new Scene("51-cau-hoi-giong-the-xoa", "Câu hỏi của trợ lý chép chữ của thẻ xoá: vẫn có nhãn \"Câu hỏi của AIchatREVIT\" trên đầu cửa sổ", (theme, scale, file) =>
            {
                ConfirmationText text = SampleDelete();
                return ShootCard(theme, scale, file, new ApprovalRequest(string.Empty, text.Instruction + " " + text.Content, string.Empty, new string[0],
                    new[] { SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo, ChatTexts.WindowClose }, 2, isQuestion: true));
            });
            yield return new Scene("52-the-xoa-that", "Thẻ xin phép xoá thật (để so với ảnh 51): không có nhãn câu hỏi", (theme, scale, file) =>
            {
                ConfirmationText text = SampleDelete();
                return ShootCard(theme, scale, file, new ApprovalRequest(text.Title, text.Instruction, text.Content, text.Lines, new[] { SafetyTexts.ConfirmYes, SafetyTexts.ConfirmNo }, 1));
            });
            yield return new Scene("24-bao-cao-tu-chon", "Cửa sổ Những điều mình đã tự chọn", (theme, scale, file) =>
            {
                using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
                {
                    var log = new ChoiceLog();
                    chat.ViewModel.Desk.AttachChoices(log);
                    chat.Backend.Enqueue((sink, token) =>
                    {
                        log.Record("Chiều cao tường: 3000 mm, từ Level 1 lên Level 2.");
                        log.Record("Loại tường: Generic - 200mm.");
                        sink.AppendText("Đã vẽ xong.");
                        return Task.CompletedTask;
                    });
                    chat.WaitAccount();
                    chat.SendAndWait(SampleText.AskWalls);
                    Require(Renderer.PumpUntil(() => chat.ViewModel.Desk.HasReport, StepTimeout), "report not ready");
                    return Renderer.RenderWindow(new ChoiceReportWindow(chat.ViewModel.Desk, new ThemeState(theme)), scale, file);
                }
            });
        }

        /// <summary>Chữ thẻ xoá thật do add-in dựng, dùng cho cặp ảnh 51 / 52.</summary>
        private static ConfirmationText SampleDelete() =>
            SafetyTexts.Confirmation(new WriteIntent(ToolNames.DeleteElements, 12, true, "Xoá 12 tường ở Level 1."));

        /// <summary>Khung chat thật với một thẻ của khung chat đang mở (thẻ hoàn tác).</summary>
        private static Shot ShootPaneCard(ThemeKind theme, double scale, string file, ApprovalRequest request)
        {
            using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
            {
                var card = new ApprovalCardViewModel(new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher));
                chat.ViewModel.AttachApproval(card);
                return Renderer.RenderPage(chat.Page, PaneWidth, PaneMinHeight, PaneMaxHeight, scale, file, () =>
                {
                    chat.WaitAccount();
                    card.Present(request, CancellationToken.None);
                    Require(Renderer.PumpUntil(() => card.ShowsInPane, StepTimeout), "card not shown");
                });
            }
        }

        /// <summary>Cửa sổ thẻ (feedback F1) của một khung chat thật với một thẻ đang mở.</summary>
        private static Shot ShootCard(ThemeKind theme, double scale, string file, ApprovalRequest request, Action<ChatSetup, ApprovalCardViewModel>? then = null)
        {
            using (ChatSetup chat = ChatSetup.Create(theme, loggedIn: true, withSkills: false))
            {
                var card = new ApprovalCardViewModel(new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher));
                chat.ViewModel.AttachApproval(card);
                chat.WaitAccount();
                card.Present(request, CancellationToken.None);
                Require(Renderer.PumpUntil(() => card.IsOpen, StepTimeout), "card not shown");
                then?.Invoke(chat, card);
                return ShootCardWindow(chat, theme, scale, file);
            }
        }

        private static Shot ShootCardWindow(ChatSetup chat, ThemeKind theme, double scale, string file)
        {
            var window = new CardWindow(chat.ViewModel, new ThemeState(theme));
            try
            {
                return Renderer.RenderWindow(window, scale, file);
            }
            finally
            {
                window.CloseByCode();
            }
        }

        /// <summary>Phía khung chat của cổng xem trước (đợt N10), trả sẵn các dòng "Sẽ làm".</summary>
        private sealed class SamplePreviewSession : IChatPreviewSession
        {
            private readonly IReadOnlyList<string> _lines;

            public SamplePreviewSession(IReadOnlyList<string> lines)
            {
                _lines = lines;
            }

            public void StartChatTurn(bool preview)
            {
            }

            public IReadOnlyList<string> TakePlanLines() => _lines;
        }

        private static SkillsPanelViewModel NewSkillsPanel(SkillSandbox sandbox, CapturingSkillDialogs dialogs) =>
            new SkillsPanelViewModel(
                sandbox.Library,
                new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher),
                dialogs,
                new SampleOpener(),
                new PendingPdfRenderer(),
                pdfTimeout: TimeSpan.FromHours(1));

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        /// <summary>Khung chat thật (ChatPane + ChatViewModel) với bên trả lời và tài khoản giả.</summary>
        private sealed class ChatSetup : IDisposable
        {
            private SkillSandbox? _sandbox;
            private string? _dataDirectory;

            private ChatSetup(ScriptedBackend backend, ChatViewModel viewModel, ChatPane page, CapturingPrompts prompts, CapturingSkillDialogs dialogs)
            {
                Backend = backend;
                ViewModel = viewModel;
                Page = page;
                Prompts = prompts;
                Dialogs = dialogs;
            }

            public ScriptedBackend Backend { get; }

            public ChatViewModel ViewModel { get; }

            public ChatPane Page { get; }

            public CapturingPrompts Prompts { get; }

            public CapturingSkillDialogs Dialogs { get; }

            public static ChatSetup Create(ThemeKind theme, bool loggedIn, bool withSkills, bool withRound3 = false, bool withGreeting = false, AccountPlan plan = AccountPlan.Unknown)
            {
                var backend = new ScriptedBackend();
                var prompts = new CapturingPrompts();
                var dialogs = new CapturingSkillDialogs();
                var viewModel = new ChatViewModel(backend, new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher), new SampleAccount(loggedIn, plan), prompts);

                // Đồng hồ lượt và giờ trên tin đứng yên (đợt UX 3): đặt trước khi gắn gì, để cả tin "Hệ thống" cũng có giờ cố định.
                viewModel.ElapsedClock = () => Clock;
                viewModel.MessageClock = () => Clock;
                if (withGreeting)
                {
                    // Dữ liệu mẫu (tên và số giả): như thẻ chào thật nhưng không cần máy chủ quản lý thiết bị.
                    viewModel.AttachGreeting(new GreetingViewModel(
                        () => new GreetingViewModel.GreetingSource(DeviceContactInfo.Create("Nguyễn Văn A", "0900000000"), "0.1.0", "0.2.0"),
                        new WpfUiDispatcher(System.Windows.Threading.Dispatcher.CurrentDispatcher)));
                }

                SkillSandbox? sandbox = null;
                if (withSkills)
                {
                    sandbox = new SkillSandbox();
                    viewModel.AttachSkills(NewSkillsPanel(sandbox, dialogs));
                }

                PromptModelTracker? tracker = null;
                string? dataDirectory = null;
                if (withRound3)
                {
                    // Như ChatPaneHost: gắn phần gợi ý (PromptHost.Attach) rồi lịch sử (HistoryHost.Attach); file dự án mẫu chưa có
                    // lịch sử, thư mục dữ liệu tạm (xoá khi xong). Hộp chọn file trả bảng CSV mẫu.
                    dataDirectory = Path.Combine(Path.GetTempPath(), "aichatrevit-ui-data-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dataDirectory);
                    string table = Path.Combine(dataDirectory, "toa-do-cot.csv");
                    File.WriteAllText(table, SampleText.ColumnTableCsv, new UTF8Encoding(true));
                    tracker = new PromptModelTracker(ToolNames.TransactionPrefix);
                    tracker.SetSnapshot(PromptModelSnapshot.FromCounts(0, 0, new[] { "Level 1", "Level 2" }));
                    viewModel.AttachPromptTools(tracker, new SampleTablePicker(table));
                    var history = new ChatHistoryController(new ChatHistoryStore(dataDirectory, () => Clock), new MemoryChatHistorySettings(true), null);
                    viewModel.AttachHistory(history);
                    history.ActivateDocument(ProjectIdentity.From(new DocumentFacts
                    {
                        RuntimeKey = "doc:1",
                        PathName = @"D:\DuAn\NhaPho.rvt",
                        CreationGuid = "6f1c2a3b-0000-4000-8000-000000000001",
                        Title = "NhaPho",
                    }));
                }

                var page = new ChatPane(viewModel, new ThemeState(theme));
                return new ChatSetup(backend, viewModel, page, prompts, dialogs) { _sandbox = sandbox, Tracker = tracker, _dataDirectory = dataDirectory };
            }

            /// <summary>Tình trạng mô hình và số bước Ctrl+Z (cảnh lượt 3), null ở cảnh khác.</summary>
            public PromptModelTracker? Tracker { get; private set; }

            /// <summary>Chờ dòng tài khoản kiểm xong (khung chat tự kiểm khi hiện lên lần đầu).</summary>
            public void WaitAccount()
            {
                // Khung chat chỉ tự hỏi tài khoản khi trang được nạp; cảnh chụp riêng cửa sổ thẻ không nạp trang (bước test feedback F1).
                ViewModel.EnsureAccountChecked();
                Require(
                    Renderer.PumpUntil(() => !ViewModel.IsAccountBusy && ViewModel.AccountText != AgentTexts.AccountChecking, StepTimeout),
                    "account check did not finish");
            }

            public void SendAndWait(string text)
            {
                ViewModel.InputText = text;
                ViewModel.Send();
                Require(Renderer.PumpUntil(() => !ViewModel.IsRunning, StepTimeout), "turn did not finish");
            }

            public void Dispose()
            {
                Page.Dispose();
                Renderer.Settle();
                _sandbox?.Dispose();
                if (_dataDirectory != null)
                {
                    try
                    {
                        Directory.Delete(_dataDirectory, true);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }

        // ---------------- trang xem nhanh ----------------

        private static void WriteIndex(string outDir, List<(Scene Scene, ThemeKind Theme, double Scale, Shot? Shot, string? Error)> results)
        {
            var html = new StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang=\"vi\"><head><meta charset=\"utf-8\">");
            html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            html.AppendLine("<title>AIchatREVIT - ảnh giao diện</title>");
            html.AppendLine("<style>body{font-family:'Segoe UI',system-ui,sans-serif;margin:12px;background:#ddd;color:#222}"
                + "h1{font-size:20px}h2{font-size:16px;margin:24px 0 8px}figure{display:inline-block;vertical-align:top;margin:0 12px 12px 0}"
                + "figcaption{font-size:13px;margin-bottom:4px}img{max-width:100%;border:1px solid #888}.loi{color:#b00}</style>");
            html.AppendLine("</head><body>");
            html.AppendLine("<h1>AIchatREVIT - ảnh giao diện (chưa phải Revit thật)</h1>");
            html.AppendLine("<p>Các control WPF thật của add-in, dữ liệu mẫu, vẽ ngoài Revit trên máy CI Windows. Mỗi cảnh có giao diện sáng, tối, cỡ 100% và 150%. "
                + "Ảnh hộp thoại không có thanh tiêu đề của Windows.</p>");
            html.AppendLine("<p>Tạo lúc " + WebUtility.HtmlEncode(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) + " UTC.</p>");
            foreach (IGrouping<Scene, (Scene Scene, ThemeKind Theme, double Scale, Shot? Shot, string? Error)> group in results.GroupBy(r => r.Scene))
            {
                html.AppendLine("<h2>" + WebUtility.HtmlEncode(group.Key.Id + ": " + group.Key.Caption) + "</h2>");
                foreach (var r in group)
                {
                    string label = (r.Theme == ThemeKind.Light ? "Sáng" : "Tối") + ", " + ((int)Math.Round(r.Scale * 100)).ToString(CultureInfo.InvariantCulture) + "%";
                    html.Append("<figure><figcaption>" + WebUtility.HtmlEncode(label) + "</figcaption>");
                    if (r.Shot != null)
                    {
                        // Ảnh 150% hiện bằng đúng cỡ logic (chia 1,5) để so với ảnh 100%; bấm vào để xem cỡ thật.
                        double shown = r.Shot.PixelWidth / r.Scale;
                        string name = WebUtility.HtmlEncode(r.Shot.File);
                        html.Append("<a href=\"" + name + "\"><img src=\"" + name + "\" width=\"" + ((int)shown).ToString(CultureInfo.InvariantCulture) + "\" alt=\"" + name + "\"></a>");
                    }
                    else
                    {
                        html.Append("<p class=\"loi\">Không vẽ được: " + WebUtility.HtmlEncode(r.Error ?? string.Empty) + "</p>");
                    }

                    html.AppendLine("</figure>");
                }
            }

            html.AppendLine("</body></html>");
            File.WriteAllText(Path.Combine(outDir, "index.html"), html.ToString(), new UTF8Encoding(false));
        }
    }
}
