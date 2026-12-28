using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Skills;
using Xunit;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>
    /// Bước gộp giai đoạn 4, 5, 6, lỗi 16 của bước test giai đoạn 5: tạo PDF (Mở bằng PDF, Xuất PDF) từng chạy trên luồng giao
    /// diện, Revit đứng tới 60 giây nếu máy in treo, trái quy tắc "Không treo Revit". Nay việc tạo PDF chạy ngoài luồng gọi; mục
    /// Skill vẽ hiện "Đang tạo PDF…" kèm nút Huỷ; huỷ / quá hạn / lỗi thì không mở, không ghi gì và xoá file tạm của lần đó.
    /// Bộ in thật (luồng STA riêng, huỷ lệnh in) thử trên Windows bằng tests/AIchatREVIT.PdfProbe ở CI.
    /// </summary>
    public sealed class SkillPdfOffUiThreadTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(20);

        [Fact]
        public void OpenWithPdf_ReturnsAtOnce_ShowsProgress_ThenOpensTheFile()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new GatedRenderer();
            var opener = new RecordingOpener();
            var dialogs = new Dialogs();
            using SkillsPanelViewModel panel = Panel(sandbox, renderer, opener, dialogs);
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);

            panel.Items.Single().OpenCommand.Execute(null);

            // Lệnh trả về ngay khi máy in chưa xong: luồng giao diện không chờ.
            Assert.True(panel.IsMakingPdf);
            Assert.Equal(SkillTexts.PdfInProgress("mau-pdf"), panel.PdfProgressText);
            Assert.True(panel.CancelPdfCommand.CanExecute(null));
            Assert.Empty(opener.Opened);
            Assert.Single(renderer.Calls);

            renderer.Finish();
            Assert.True(WaitUntil(() => opener.Opened.Count == 1 && !panel.IsMakingPdf));
            string opened = opener.Opened.Single();
            Assert.Equal(renderer.Calls.Single().Path, opened);
            Assert.True(File.Exists(opened));
            Assert.Equal(string.Empty, panel.PdfProgressText);
            Assert.False(panel.CancelPdfCommand.CanExecute(null));
            Assert.Empty(dialogs.Messages);
        }

        [Fact]
        public void Cancel_StopsThePrintJob_OpensNothing_AndRemovesTheTempFolder()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new GatedRenderer();
            var opener = new RecordingOpener();
            var dialogs = new Dialogs();
            using SkillsPanelViewModel panel = Panel(sandbox, renderer, opener, dialogs);
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);

            panel.Items.Single().OpenCommand.Execute(null);
            string folder = Path.GetDirectoryName(renderer.Calls.Single().Path)!;
            Assert.True(Directory.Exists(folder));

            panel.CancelPdfCommand.Execute(null);

            Assert.False(panel.IsMakingPdf); // khung chat trở lại ngay, không chờ máy in
            Assert.True(renderer.Calls.Single().Token.IsCancellationRequested);
            Assert.True(WaitUntil(() => !Directory.Exists(folder)), "thư mục tạm của lần bị huỷ phải bị xoá");
            Assert.Empty(opener.Opened);
            Assert.Empty(dialogs.Messages);
        }

        [Fact]
        public void PrinterThatNeverAnswers_TimesOut_FreesThePanel_AndSaysSo()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new GatedRenderer();
            var opener = new RecordingOpener();
            var dialogs = new Dialogs();
            using SkillsPanelViewModel panel = Panel(sandbox, renderer, opener, dialogs, TimeSpan.FromMilliseconds(200));
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);

            panel.Items.Single().OpenCommand.Execute(null);
            string folder = Path.GetDirectoryName(renderer.Calls.Single().Path)!;

            Assert.True(WaitUntil(() => !panel.IsMakingPdf));
            Assert.True(WaitUntil(() => dialogs.Messages.Contains(SkillTexts.PdfTimedOut)));
            Assert.True(renderer.Calls.Single().Token.IsCancellationRequested, "quá hạn thì lệnh in bị huỷ");
            Assert.True(WaitUntil(() => !Directory.Exists(folder)));
            Assert.Empty(opener.Opened);

            // Kết quả về muộn (máy in trả lời sau khi đã huỷ) bị bỏ: không mở gì.
            renderer.Finish();
            Thread.Sleep(100);
            Assert.Empty(opener.Opened);
        }

        [Fact]
        public void SecondPdf_WhileOneIsRunning_IsRefusedWithAMessage()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new GatedRenderer();
            var dialogs = new Dialogs { ExportPath = Path.Combine(sandbox.Root, "xuat", "mau.pdf") };
            using SkillsPanelViewModel panel = Panel(sandbox, renderer, new RecordingOpener(), dialogs);
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);
            SkillItemViewModel item = panel.Items.Single();

            item.OpenCommand.Execute(null);
            item.OpenCommand.Execute(null);
            item.ExportPdfCommand.Execute(null);

            Assert.Single(renderer.Calls);
            Assert.Equal(new[] { SkillTexts.PdfBusy, SkillTexts.PdfBusy }, dialogs.Messages.ToArray());
            panel.CancelPdfCommand.Execute(null);
        }

        [Fact]
        public void ExportPdf_RunsOffTheCallingThread_WritesOnlyWhenDone_AndCancelWritesNothing()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            string target = Path.Combine(sandbox.Root, "xuat", "mau.pdf");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var renderer = new GatedRenderer();
            var dialogs = new Dialogs { ExportPath = target };
            using SkillsPanelViewModel panel = Panel(sandbox, renderer, new RecordingOpener(), dialogs);
            SkillItemViewModel item = panel.Items.Single();

            // Huỷ: không có file ở nơi đã chọn.
            item.ExportPdfCommand.Execute(null);
            Assert.True(panel.IsMakingPdf);
            string firstFolder = Path.GetDirectoryName(renderer.Calls.Single().Path)!;
            panel.CancelPdfCommand.Execute(null);
            Assert.True(WaitUntil(() => !Directory.Exists(firstFolder)));
            Assert.False(File.Exists(target));
            Assert.Empty(dialogs.Messages);

            // Xong: file được chép ra nơi đã chọn, thư mục tạm của lần đó bị xoá.
            renderer.Reset();
            item.ExportPdfCommand.Execute(null);
            Assert.True(panel.IsMakingPdf);
            Assert.False(File.Exists(target));
            string secondFolder = Path.GetDirectoryName(renderer.Calls.Last().Path)!;
            renderer.Finish();
            Assert.True(WaitUntil(() => dialogs.Messages.Count == 1 && !panel.IsMakingPdf));
            Assert.Equal(SkillTexts.ExportDone + target, dialogs.Messages.Single());
            Assert.Equal(GatedRenderer.Content, File.ReadAllText(target));
            Assert.True(WaitUntil(() => !Directory.Exists(secondFolder)));
        }

        [Fact]
        public void PrinterError_IsShown_AndNothingIsOpened()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new GatedRenderer();
            var opener = new RecordingOpener();
            var dialogs = new Dialogs();
            using SkillsPanelViewModel panel = Panel(sandbox, renderer, opener, dialogs);
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);

            panel.Items.Single().OpenCommand.Execute(null);
            string folder = Path.GetDirectoryName(renderer.Calls.Single().Path)!;
            renderer.Fail(new SkillException(SkillErrors.WriteFailed("máy in PDF báo lỗi (Failed).")));

            Assert.True(WaitUntil(() => dialogs.Messages.Count == 1 && !panel.IsMakingPdf));
            Assert.Equal(SkillErrors.WriteFailed("máy in PDF báo lỗi (Failed)."), dialogs.Messages.Single());
            Assert.True(WaitUntil(() => !Directory.Exists(folder)));
            Assert.Empty(opener.Opened);
        }

        [Fact]
        public void ClosingTheChatPane_CancelsAPdfInProgress()
        {
            using var sandbox = new SkillSandbox();
            sandbox.AddDefault("mau-pdf", "Mẫu.", "Nội dung.");
            var renderer = new GatedRenderer();
            var opener = new RecordingOpener();
            SkillsPanelViewModel panel = Panel(sandbox, renderer, opener, new Dialogs());
            panel.SelectedOpenWith = panel.OpenWithOptions.Single(o => o.Kind == SkillOpenWith.Pdf);
            panel.Items.Single().OpenCommand.Execute(null);

            panel.Dispose();

            Assert.True(renderer.Calls.Single().Token.IsCancellationRequested);
            renderer.Finish();
            Thread.Sleep(100);
            Assert.Empty(opener.Opened);
        }

        [Fact]
        public void Static_PdfIsNeverMadeSynchronously_AndTheRealRendererUsesItsOwnStaThread()
        {
            string src = RepoLayout.PathOf("src");
            List<(string Rel, string Code)> files = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                .Select(f => (f.Substring(src.Length + 1).Replace('\\', '/'), File.ReadAllText(f)))
                .ToList();

            // Giao diện bộ in chỉ có bản bất đồng bộ; không ai gọi bản đồng bộ cũ.
            string exporter = files.Single(f => f.Rel == "AIchatREVIT.Skills/SkillExporter.cs").Code;
            Assert.Contains("Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation);", exporter);
            Assert.DoesNotMatch(new Regex(@"\bvoid\s+Render\s*\("), exporter);
            Assert.DoesNotContain(files, f => Regex.IsMatch(f.Code, @"\.Render\s*\(\s*\w+(\.\w+)*\s*,"));

            // View model mục Skill vẽ không chặn luồng giao diện chờ việc tạo PDF.
            string panel = files.Single(f => f.Rel == "AIchatREVIT.Chat.Core/ViewModels/SkillsPanelViewModel.cs").Code;
            Assert.DoesNotMatch(new Regex(@"\.Wait\s*\(|GetAwaiter\s*\(\s*\)\s*\.\s*GetResult|\.Result\b(?!\w)"), panel);

            // Bộ in thật: luồng STA riêng, luồng nền; chờ máy in vừa theo hạn vừa theo nút Huỷ.
            string renderer = files.Single(f => f.Rel == "AIchatREVIT.Chat/Skills/XpsPdfRenderer.cs").Code;
            Assert.Contains("new Thread(", renderer);
            Assert.Contains("SetApartmentState(ApartmentState.STA)", renderer);
            Assert.Contains("IsBackground = true", renderer);
            Assert.Contains("WaitHandle.WaitAny(new[] { completed, cancellation.WaitHandle }, timeout)", renderer);
            Assert.Contains("job.Cancel()", renderer);
            Assert.DoesNotMatch(new Regex(@"completed\.WaitOne\s*\("), renderer);
        }

        private static SkillsPanelViewModel Panel(SkillSandbox sandbox, ISkillPdfRenderer renderer, RecordingOpener opener, Dialogs dialogs, TimeSpan? timeout = null) =>
            new SkillsPanelViewModel(sandbox.Library(), new InlineUiDispatcher(), dialogs, opener, renderer, TimeSpan.FromMilliseconds(300), timeout ?? Wait);

        private static bool WaitUntil(Func<bool> condition)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < Wait)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(10);
            }

            return condition();
        }

        /// <summary>
        /// Bộ in giả: chỉ xong khi test cho phép; huỷ thì kết thúc bằng huỷ như bộ in thật. Báo xong / báo lỗi trên một luồng
        /// riêng (như luồng STA của bộ in thật) và các việc nối tiếp chạy ngay trên luồng đó: test không đợi thread pool, vốn có
        /// lúc nghẽn hơn hạn chờ khi cả bộ test đang chạy (CI 51177607331).
        /// </summary>
        private sealed class GatedRenderer : ISkillPdfRenderer
        {
            public const string Content = "%PDF-giả";

            private TaskCompletionSource<bool> _gate = NewGate();

            public List<(string Path, CancellationToken Token)> Calls { get; } = new List<(string Path, CancellationToken Token)>();

            public bool IsAvailable(out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation)
            {
                lock (Calls)
                {
                    Calls.Add((pdfPath, cancellation));
                }

                TaskCompletionSource<bool> gate = _gate;
                cancellation.Register(() => OnPrinterThread(() => gate.TrySetCanceled()));
                return gate.Task.ContinueWith(
                    t =>
                    {
                        if (t.IsCanceled)
                        {
                            throw new OperationCanceledException(cancellation);
                        }

                        if (t.IsFaulted)
                        {
                            throw t.Exception!.GetBaseException();
                        }

                        File.WriteAllText(pdfPath, Content);
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            public void Finish()
            {
                TaskCompletionSource<bool> gate = _gate;
                OnPrinterThread(() => gate.TrySetResult(true));
            }

            public void Fail(Exception error)
            {
                TaskCompletionSource<bool> gate = _gate;
                OnPrinterThread(() => gate.TrySetException(error));
            }

            public void Reset() => _gate = NewGate();

            private static TaskCompletionSource<bool> NewGate() => new TaskCompletionSource<bool>();

            private static void OnPrinterThread(Action complete) => new Thread(() => complete()) { IsBackground = true }.Start();
        }

        private sealed class RecordingOpener : ISkillFileOpener
        {
            private readonly List<string> _opened = new List<string>();

            public List<string> Opened
            {
                get
                {
                    lock (_opened)
                    {
                        return _opened.ToList();
                    }
                }
            }

            public bool CanOpen(string extension, out string reason)
            {
                reason = string.Empty;
                return true;
            }

            public void Open(string path)
            {
                lock (_opened)
                {
                    _opened.Add(path);
                }
            }
        }

        private sealed class Dialogs : ISkillDialogs
        {
            private readonly List<string> _messages = new List<string>();

            public string? ExportPath { get; set; }

            public List<string> Messages
            {
                get
                {
                    lock (_messages)
                    {
                        return _messages.ToList();
                    }
                }
            }

            public string? PickImportFile() => null;

            public string? PickExportPath(string suggestedFileName, SkillExportFormat format) => ExportPath;

            public SkillEditorResult? ShowEditor(SkillEditorRequest request) => null;

            public bool Confirm(string title, string message, string confirmText, string cancelText) => false;

            public void ShowMessage(string title, string message)
            {
                lock (_messages)
                {
                    _messages.Add(message);
                }
            }
        }
    }
}
