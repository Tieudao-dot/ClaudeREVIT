using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.IO.Packaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Threading;
using System.Windows.Xps.Packaging;
using AIchatREVIT.Chat.Markdown;
using AIchatREVIT.Chat.Theming;
using AIchatREVIT.Skills;
using Microsoft.Win32;

namespace AIchatREVIT.Chat.Skills
{
    /// <summary>
    /// Dựng PDF chỉ để xem / gửi người khác, không thư viện ngoài: skill → FlowDocument (WPF) → gói XPS trong bộ nhớ → máy in
    /// "Microsoft Print to PDF" của Windows qua <c>StartXpsPrintJob</c> (XpsPrint.dll) với tên file ra cho sẵn, nên không hiện
    /// hộp "Lưu thành". Chữ trong PDF là chữ thật (chọn, tìm được). Máy không có máy in này thì <see cref="IsAvailable"/> trả
    /// false kèm lý do, và lựa chọn PDF bị làm mờ.
    /// <para>
    /// Luồng: WPF và XPS cần luồng STA, nhưng chờ máy in trên luồng giao diện làm Revit đứng tới
    /// <see cref="SkillLimits.PdfRenderTimeout"/> nếu máy in treo (lỗi 16 của bước test giai đoạn 5). Nên mỗi lần tạo PDF chạy
    /// trên một luồng STA riêng (luồng nền, Revit đóng thì luồng tắt theo); luồng giao diện chỉ nhận Task. Huỷ hay quá hạn thì
    /// huỷ lệnh in ở máy in rồi trả lời ngay; phần file dở do bên gọi xoá (thư mục tạm của lần đó).
    /// </para>
    /// </summary>
    public sealed class XpsPdfRenderer : ISkillPdfRenderer
    {
        /// <summary>Tên máy in PDF có sẵn của Windows 10 / 11.</summary>
        public const string PrinterName = "Microsoft Print to PDF";

        /// <summary>Tên trình điều khiển của máy in đó (không đổi khi người dùng đổi tên máy in).</summary>
        private const string PdfDriverName = "Microsoft Print To PDF";

        // Khổ A4 theo đơn vị độc lập thiết bị của WPF (1/96 inch) và lề 2 cm: bố cục trang in, không phải giao diện.
        private const double PageWidth = 793.7;
        private const double PageHeight = 1122.5;
        private const double PageMargin = 75.6;

        private const int SOk = 0;

        public bool IsAvailable(out string reason)
        {
            reason = string.Empty;
            try
            {
                if (FindPrinter() == null)
                {
                    reason = "Máy này không có máy in \"" + PrinterName + "\" của Windows (bật lại trong Windows Features).";
                    return false;
                }

                string xpsPrint = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "XpsPrint.dll");
                if (!File.Exists(xpsPrint))
                {
                    reason = "Máy này thiếu thành phần in XPS của Windows (XpsPrint.dll).";
                    return false;
                }

                return true;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)
            {
                reason = "Không kiểm được máy in PDF: " + ex.Message;
                return false;
            }
        }

        public Task RenderAsync(SkillDocument document, string pdfPath, CancellationToken cancellation)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            string target = Path.GetFullPath(pdfPath);
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (cancellation.IsCancellationRequested)
            {
                done.TrySetCanceled();
                return done.Task;
            }

            var worker = new Thread(() =>
            {
                try
                {
                    RenderOnThisThread(document, target, cancellation);
                    done.TrySetResult(true);
                }
                catch (OperationCanceledException)
                {
                    done.TrySetCanceled();
                }
                catch (Exception ex)
                {
                    done.TrySetException(ex);
                }
                finally
                {
                    // Trả tài nguyên WPF của luồng này (Dispatcher được tạo ngầm khi dựng FlowDocument).
                    try
                    {
                        Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown();
                    }
                    catch (Exception)
                    {
                        // Luồng sắp tắt: bỏ qua.
                    }
                }
            })
            {
                IsBackground = true,
                Name = "AIchatREVIT: PDF",
            };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return done.Task;
        }

        /// <summary>Dựng và in trên luồng STA hiện tại (luồng riêng của <see cref="RenderAsync"/>), trong hạn <see cref="SkillLimits.PdfRenderTimeout"/>.</summary>
        private static void RenderOnThisThread(SkillDocument document, string pdfPath, CancellationToken cancellation)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            cancellation.ThrowIfCancellationRequested();
            byte[] xps = BuildXps(document);
            cancellation.ThrowIfCancellationRequested();
            string printer = FindPrinter() ?? throw new SkillException(SkillErrors.WriteFailed("máy này không có máy in \"" + PrinterName + "\"."));
            TimeSpan remaining = SkillLimits.PdfRenderTimeout - clock.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                throw new SkillException(SkillErrors.WriteFailed("tạo PDF quá lâu, đã huỷ."));
            }

            Print(xps, pdfPath, document.Name, printer, remaining, cancellation);
        }

        /// <summary>
        /// Tên máy in PDF của Windows trên máy này: đúng tên "Microsoft Print to PDF" nếu có; không thì máy in đầu tiên dùng trình
        /// điều khiển "Microsoft Print To PDF" (người dùng có thể đã đổi tên máy in). Không có thì null.
        /// </summary>
        private static string? FindPrinter()
        {
            const string printers = @"SYSTEM\CurrentControlSet\Control\Print\Printers";
            using (RegistryKey? root = Registry.LocalMachine.OpenSubKey(printers, false))
            {
                if (root == null)
                {
                    return null;
                }

                using (RegistryKey? exact = root.OpenSubKey(PrinterName, false))
                {
                    if (exact != null)
                    {
                        return PrinterName;
                    }
                }

                foreach (string name in root.GetSubKeyNames().OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                {
                    using (RegistryKey? printer = root.OpenSubKey(name, false))
                    {
                        if (printer?.GetValue("Printer Driver") is string driver && string.Equals(driver.Trim(), PdfDriverName, StringComparison.OrdinalIgnoreCase))
                        {
                            return name;
                        }
                    }
                }

                return null;
            }
        }

        /// <summary>Gói XPS của skill (bộ màu sáng, khổ A4).</summary>
        public static byte[] BuildXps(SkillDocument document)
        {
            FlowDocument flow = BuildFlowDocument(document);
            using (var memory = new MemoryStream())
            {
                using (Package package = Package.Open(memory, FileMode.Create, FileAccess.ReadWrite))
                using (var xps = new XpsDocument(package, CompressionOption.Maximum))
                {
                    XpsDocument.CreateXpsDocumentWriter(xps).Write(((IDocumentPaginatorSource)flow).DocumentPaginator);
                }

                return memory.ToArray();
            }
        }

        private static FlowDocument BuildFlowDocument(SkillDocument document)
        {
            var flow = new FlowDocument
            {
                PageWidth = PageWidth,
                PageHeight = PageHeight,
                PagePadding = new Thickness(PageMargin),
                ColumnWidth = PageWidth,
            };
            flow.Resources.MergedDictionaries.Add(ThemeResources.Create(ThemeKind.Light));
            flow.SetResourceReference(FlowDocument.FontFamilyProperty, ThemeKeys.UiFont);
            flow.SetResourceReference(FlowDocument.FontSizeProperty, ThemeKeys.BodyFontSize);
            flow.SetResourceReference(FlowDocument.ForegroundProperty, ThemeKeys.Text);
            flow.SetResourceReference(FlowDocument.BackgroundProperty, ThemeKeys.PanelBackground);

            var title = new Paragraph(new Run(document.Name));
            title.SetResourceReference(TextElement.FontSizeProperty, ThemeKeys.Heading1FontSize);
            title.SetResourceReference(TextElement.FontWeightProperty, ThemeKeys.StrongFontWeight);
            flow.Blocks.Add(title);

            var description = new Paragraph(new Run(document.Description));
            description.SetResourceReference(TextElement.ForegroundProperty, ThemeKeys.TextSecondary);
            flow.Blocks.Add(description);

            foreach (MarkdownBlock block in MarkdownParser.Parse(document.Body))
            {
                flow.Blocks.Add(BuildBlock(block));
            }

            return flow;
        }

        private static Block BuildBlock(MarkdownBlock block)
        {
            var paragraph = new Paragraph();
            switch (block.Kind)
            {
                case MarkdownBlockKind.Heading:
                    paragraph.SetResourceReference(TextElement.FontWeightProperty, ThemeKeys.StrongFontWeight);
                    paragraph.SetResourceReference(
                        TextElement.FontSizeProperty,
                        block.Level <= 1 ? ThemeKeys.Heading1FontSize : block.Level == 2 ? ThemeKeys.Heading2FontSize : ThemeKeys.Heading3FontSize);
                    AddInlines(paragraph, block);
                    break;
                case MarkdownBlockKind.ListItem:
                    paragraph.Margin = new Thickness((block.Level + 1) * RevitTheme.ListIndentPerLevel, 0, 0, 0);
                    paragraph.Inlines.Add(new Run(block.Marker + " "));
                    AddInlines(paragraph, block);
                    break;
                case MarkdownBlockKind.CodeBlock:
                    paragraph.SetResourceReference(TextElement.FontFamilyProperty, ThemeKeys.CodeFont);
                    paragraph.SetResourceReference(TextElement.FontSizeProperty, ThemeKeys.CodeFontSize);
                    paragraph.SetResourceReference(Block.BackgroundProperty, ThemeKeys.CodeBackground);
                    string[] lines = block.Code.Replace("\r\n", "\n").Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (i > 0)
                        {
                            paragraph.Inlines.Add(new LineBreak());
                        }

                        paragraph.Inlines.Add(new Run(lines[i]));
                    }

                    break;
                default:
                    AddInlines(paragraph, block);
                    break;
            }

            return paragraph;
        }

        private static void AddInlines(Paragraph paragraph, MarkdownBlock block)
        {
            foreach (MarkdownInline inline in block.Inlines)
            {
                if (inline.Kind == MarkdownInlineKind.LineBreak)
                {
                    paragraph.Inlines.Add(new LineBreak());
                    continue;
                }

                var run = new Run(inline.Text);
                if (inline.Kind == MarkdownInlineKind.Code)
                {
                    run.SetResourceReference(TextElement.FontFamilyProperty, ThemeKeys.CodeFont);
                }

                if (inline.Bold)
                {
                    run.SetResourceReference(TextElement.FontWeightProperty, ThemeKeys.StrongFontWeight);
                }

                if (inline.Italic)
                {
                    run.FontStyle = FontStyles.Italic;
                }

                paragraph.Inlines.Add(run);
            }
        }

        /// <summary>Gửi gói XPS cho máy in PDF, ra đúng file <paramref name="pdfPath"/>, chờ in xong (tối đa <paramref name="timeout"/>, huỷ được).</summary>
        private static void Print(byte[] xps, string pdfPath, string jobName, string printer, TimeSpan timeout, CancellationToken cancellation)
        {
            using (var completed = new EventWaitHandle(false, EventResetMode.ManualReset))
            {
                IXpsPrintJob? job = null;
                IXpsPrintJobStream? stream = null;
                try
                {
                    int hr = NativeMethods.StartXpsPrintJob(
                        printer,
                        "AIchatREVIT - " + jobName,
                        pdfPath,
                        IntPtr.Zero,
                        completed.SafeWaitHandle.DangerousGetHandle(),
                        null,
                        0,
                        out job,
                        out stream,
                        IntPtr.Zero);
                    if (hr != SOk || job == null || stream == null)
                    {
                        throw new SkillException(SkillErrors.WriteFailed("máy in PDF của Windows không nhận lệnh in (mã " + hr.ToString("X8", System.Globalization.CultureInfo.InvariantCulture) + ")."));
                    }

                    stream.Write(xps, (uint)xps.Length, out uint written);
                    if (written != xps.Length)
                    {
                        throw new SkillException(SkillErrors.WriteFailed("máy in PDF nhận thiếu dữ liệu."));
                    }

                    stream.Close();
                    int signaled = WaitHandle.WaitAny(new[] { completed, cancellation.WaitHandle }, timeout);
                    if (signaled != 0)
                    {
                        // Huỷ (người dùng bấm Huỷ, khung chat đóng) hay quá hạn: huỷ lệnh in ở máy in, không chờ thêm.
                        job.Cancel();
                        if (signaled == 1)
                        {
                            throw new OperationCanceledException(cancellation);
                        }

                        throw new SkillException(SkillErrors.WriteFailed("tạo PDF quá lâu, đã huỷ."));
                    }

                    job.GetJobStatus(out XpsJobStatus status);
                    if (status.Completion != XpsJobCompletion.Completed || !File.Exists(pdfPath))
                    {
                        throw new SkillException(SkillErrors.WriteFailed("máy in PDF báo lỗi (" + status.Completion + ")."));
                    }
                }
                catch (Exception ex) when (ex is COMException || ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is Win32Exception)
                {
                    throw new SkillException(SkillErrors.WriteFailed("không tạo được PDF: " + ex.Message), ex);
                }
                finally
                {
                    if (stream != null)
                    {
                        Marshal.ReleaseComObject(stream);
                    }

                    if (job != null)
                    {
                        Marshal.ReleaseComObject(job);
                    }
                }
            }
        }

        private enum XpsJobCompletion
        {
            InProgress = 0,
            Completed = 1,
            Cancelled = 2,
            Failed = 3,
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XpsJobStatus
        {
            public uint JobId;
            public int CurrentDocument;
            public int CurrentPage;
            public int CurrentPageTotal;
            public XpsJobCompletion Completion;
            public int JobStatus;
        }

        /// <summary>XpsPrint.h: IXpsPrintJob.</summary>
        [ComImport]
        [Guid("5ab89b06-8194-425f-ab3b-d7a96e350161")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IXpsPrintJob
        {
            void Cancel();

            void GetJobStatus(out XpsJobStatus status);
        }

        /// <summary>XpsPrint.h: IXpsPrintJobStream (kế thừa ISequentialStream: Read, Write; rồi Close).</summary>
        [ComImport]
        [Guid("7a77dc5f-45d6-4dff-9307-d8cb846347ca")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IXpsPrintJobStream
        {
            void Read([MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] byte[] buffer, uint count, out uint read);

            void Write([MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] byte[] buffer, uint count, out uint written);

            void Close();
        }

        private static class NativeMethods
        {
            // XpsPrint.dll không thuộc nhóm DLL hệ thống nạp sẵn (KnownDLLs): chỉ nạp từ System32, không tìm theo thư mục của
            // Revit hay thư mục hiện hành.
            [DllImport("XpsPrint.dll", EntryPoint = "StartXpsPrintJob", CharSet = CharSet.Unicode)]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            public static extern int StartXpsPrintJob(
                string printerName,
                string? jobName,
                string? outputFileName,
                IntPtr progressEvent,
                IntPtr completionEvent,
                [MarshalAs(UnmanagedType.LPArray)] byte[]? printablePagesOn,
                uint printablePagesOnCount,
                out IXpsPrintJob job,
                out IXpsPrintJobStream documentStream,
                IntPtr printTicketStream);
        }
    }
}
