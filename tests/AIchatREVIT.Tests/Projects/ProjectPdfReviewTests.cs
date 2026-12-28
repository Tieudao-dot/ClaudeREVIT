using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Chat.Projects;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM2, bước test độc lập: phá chương trình phụ, đầu ra của nó và các giới hạn.</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectPdfReviewTests
    {
        private static bool Windows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        /// <summary>Chương trình phụ thật: net48 trên Windows, net10.0 nơi khác.</summary>
        private static PdfHelperReader Reader(IProcessLauncher? launcher = null)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string bin = RepoLayout.PathOf("src", "AIchatREVIT.PdfReader", "bin", baseDir.Parent!.Name, Windows ? "net48" : "net10.0");
            if (Windows)
            {
                return new PdfHelperReader(Path.Combine(bin, PdfHelperReader.HelperFile), null, launcher);
            }

            string host = Process.GetCurrentProcess().MainModule!.FileName!;
            if (Path.GetFileNameWithoutExtension(host) != "dotnet")
            {
                host = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "/usr/share/dotnet", "dotnet");
            }

            return new PdfHelperReader(host, new[] { Path.Combine(bin, "AIchatREVIT.PdfReader.dll") }, launcher);
        }

        private static DocumentContent Read(byte[] pdf) => Reader().Read(pdf, CancellationToken.None);

        private static string All(DocumentContent content) => string.Concat(content.Parts);

        private static byte[] Output(int pages, params (string Mark, string? Body)[] entries)
        {
            var output = new MemoryStream();
            void Ascii(string s) => output.Write(Encoding.UTF8.GetBytes(s), 0, Encoding.UTF8.GetByteCount(s));
            Ascii("AICHATPDF 1\nstatus ok\npages " + pages + "\n");
            foreach ((string mark, string? body) in entries)
            {
                if (body == null)
                {
                    Ascii(mark + "\n");
                }
                else
                {
                    Ascii(mark + " " + Encoding.UTF8.GetByteCount(body) + "\n");
                    Ascii(body);
                    Ascii("\n");
                }
            }

            Ascii("end\n");
            return output.ToArray();
        }

        private static DocumentContent Parse(byte[] output) => PdfHelperOutput.Parse(output, CancellationToken.None);

        /// <summary>Đúng ngần ấy byte: PDF thật, phần còn lại là dấu cách sau %%EOF.</summary>
        private static byte[] Padded(int size)
        {
            byte[] pdf = new TestPdf().Text("đệm cho đủ cỡ").Build();
            byte[] result = Enumerable.Repeat((byte)' ', size).ToArray();
            // Giữ "startxref ... %%EOF" ở cuối file: đệm vào giữa, trước mục cuối.
            int tail = 200;
            Array.Copy(pdf, result, pdf.Length - tail);
            Array.Copy(pdf, pdf.Length - tail, result, size - tail, tail);
            return result;
        }

        [Theory]
        [InlineData("## Trang 7")]
        [InlineData("  # TRANG 7")]
        [InlineData("\u00A0###trang  7 tiếp")]
        [InlineData("x\u2028## Trang 7")]
        public void TextOfAPage_CannotFakeAPageHeading(string fake)
        {
            string text = All(Parse(Output(2, ("T 1", "Mở đầu\n" + fake + "\nTường dày 999"), ("T 2", "Trang hai"))));
            string[] headings = text.Split('\n', '\u2028').Select(l => l.Trim()).Where(l => l.StartsWith("#", StringComparison.Ordinal)).ToArray();
            Assert.Equal(new[] { "## Trang 1", "## Trang 2" }, headings);
            Assert.Contains("\\#", text, StringComparison.Ordinal);
        }

        [Fact]
        public void OrdinaryHashText_IsLeftAlone_AndTheRealHelperEscapesTheFake()
        {
            string plain = "#5 thép chờ\nMã #Trang trí\nxem ## Trang 3 ở trên\n## Trang trí nội thất";
            Assert.Contains(plain, All(Parse(Output(1, ("T 1", plain)))), StringComparison.Ordinal);

            string text = All(Read(new TestPdf().Text("Mở đầu", "## Trang 7", "Tường giả").Text("Trang hai").Build()));
            Assert.Contains("\n\\## Trang 7\n", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\n## Trang 7", text, StringComparison.Ordinal);
        }

        [Fact]
        public void CharacterBudget_CountsPageTextOnly_LikeTheHelper()
        {
            // Chương trình phụ dừng ("C") theo số chữ của trang; tiêu đề "## Trang n" add-in thêm vào không được làm cả file hỏng.
            string half = new string('a', ProjectLimits.MaxExtractedChars / 2);
            Assert.Equal(ReadStatus.Full, Parse(Output(2, ("T 1", half), ("T 2", half))).Status);
            Assert.Equal(ReadReason.ReaderFailed, Parse(Output(3, ("T 1", half), ("T 2", half), ("T 3", "a"))).Reason);
        }

        [Fact]
        public void CutFailedAndLegacyMarks_GiveTheRightStatus()
        {
            DocumentContent cut = Parse(Output(9, ("T 1", "một"), ("T 2", "hai"), ("C 3", null)));
            Assert.Equal(ReadStatus.Partial, cut.Status);
            Assert.True((cut.Notes & ReadNotes.CutShort) != 0);
            Assert.Equal(2, cut.LastPage);
            Assert.Equal(9, cut.PageCount);
            Assert.Equal(ReadReason.ReaderFailed, Parse(Output(9, ("C 1", null), ("E 2", null))).Reason);

            Assert.Equal(ReadReason.Damaged, Parse(Output(2, ("F 1", null), ("F 2", null))).Reason);
            Assert.Equal(ReadReason.NoText, Parse(Output(2, ("F 1", null), ("I 2", null))).Reason);
            DocumentContent failed = Parse(Output(2, ("F 1", null), ("T 2", "chữ")));
            Assert.Equal(ReadStatus.Partial, failed.Status);
            Assert.Equal(new[] { 1 }, failed.FailedPages);

            // Một trang font cũ giữa nhiều trang tốt: không đọc cả file (chủ dự án chốt).
            DocumentContent legacy = Parse(Output(3, ("T 1", "tốt"), ("L 2", null), ("T 2", "x"), ("T 3", "tốt")));
            Assert.Equal(ReadStatus.Unreadable, legacy.Status);
            Assert.Equal(ReadReason.SuspectFont, legacy.Reason);
            Assert.Empty(legacy.Parts);
        }

        [Theory]
        [InlineData(".VnArialH", "\u00A9\u00A9", false)]
        [InlineData(".VnArialH", "\u00A9\u00A9\u00A9", true)]
        [InlineData("VNI-Times", "\u00F8\u00F8\u00F8", true)]
        [InlineData("Arial.VnTime", "\u00A9\u00A9\u00A9", false)]
        [InlineData("Arial", "\u00A9\u00A9\u00A9", false)]
        public void LegacyFontInPdf_NeedsThreeLatin1Letters(string font, string letters, bool suspect)
        {
            DocumentContent content = Read(new TestPdf { FontName = font }.Text("GOOD TEXT", "A" + letters).Build());
            Assert.Equal(suspect, content.Reason == ReadReason.SuspectFont);
        }

        [Fact]
        public void DeclaredLegacyFontInWord_LowersWhatIsNeeded()
        {
            // Hai tiếng nghi, chỉ một mang dấu hiệu mạnh: chỉ đủ khi file có khai font cũ.
            byte[] plain = AIchatREVIT.Skills.Docx.DocxWriter.Write("C\u00ABng ch\u00F1");
            var declared = new MemoryStream();
            declared.Write(plain, 0, plain.Length);
            using (var zip = new ZipArchive(declared, ZipArchiveMode.Update, true))
            {
                zip.GetEntry("word/styles.xml")?.Delete();
                using (var writer = new StreamWriter(zip.CreateEntry("word/styles.xml").Open()))
                {
                    writer.Write("<w:styles xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:docDefaults><w:rPrDefault><w:rPr>"
                        + "<w:rFonts w:ascii=\".VnTime\"/></w:rPr></w:rPrDefault></w:docDefaults></w:styles>");
                }
            }

            using (var box = new ProjectSandbox())
            {
                Assert.Equal(ReadStatus.Full, box.ReadFile("thuong.docx", plain).Status);
                Assert.Equal(ReadReason.SuspectFont, box.ReadFile("cu.docx", declared.ToArray()).Reason);
            }
        }

        [Fact]
        public void WholeTwentyMegabytes_GoThrough_AndOneByteMoreIsTooLarge()
        {
            DocumentContent full = Read(Padded((int)ProjectLimits.MaxPdfBytes));
            Assert.Equal(ReadStatus.Full, full.Status);
            Assert.Contains("đệm cho đủ cỡ", All(full), StringComparison.Ordinal);

            // Chương trình phụ ngừng đọc stdin sớm và thoát: add-in không treo, không coi là sập.
            var watch = Stopwatch.StartNew();
            Assert.Equal(ReadReason.TooLarge, Read(Padded((int)ProjectLimits.MaxPdfBytes + 1)).Reason);
            Assert.Equal(ReadReason.TooLarge, Read(new byte[40 * 1024 * 1024]).Reason);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
        }

        [Fact]
        public void MemoryCap_IsReallyEnforcedOnWindows()
        {
            if (!Windows)
            {
                return; // Job Object chỉ có trên Windows.
            }

            // Cùng file: trần thật thì đọc được; trần 40 MB thì chỉ riêng byte đầu vào (bộ đệm và bản chép, 40 MB) đã vượt.
            byte[] pdf = Padded((int)ProjectLimits.MaxPdfBytes);
            Assert.Equal(ReadStatus.Full, Read(pdf).Status);
            DocumentContent small = Reader(new Capped(40 * 1024 * 1024)).Read(pdf, CancellationToken.None);
            Assert.Equal(ReadReason.ReaderFailed, small.Reason);
        }

        private sealed class Capped : IProcessLauncher
        {
            private readonly long _limit;

            public Capped(long limit) => _limit = limit;

            public IChildProcess Start(ProcessStartSpec spec)
            {
                spec.MemoryLimitBytes = _limit;
                return new SystemProcessLauncher().Start(spec);
            }
        }

        [Fact]
        public void ApprovedNumbers_AndNoMemoryCapForOtherPrograms()
        {
            Assert.Equal(TimeSpan.FromSeconds(60), ProjectLimits.PdfReadTimeout);
            Assert.Equal(20L * 1024 * 1024, ProjectLimits.MaxPdfBytes);
            Assert.Equal(1024L * 1024 * 1024, ProjectLimits.PdfHelperMemoryBytes);
            Assert.Equal(0, new ProcessStartSpec("a", new string[0]).MemoryLimitBytes);
            string[] setters = Directory.EnumerateFiles(RepoLayout.PathOf("src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("MemoryLimitBytes ="))
                .Select(f => Path.GetFileName(f)).ToArray();
            Assert.Equal(new[] { "PdfHelperReader.cs" }, setters);
        }

        [Fact]
        public void TheHelperSpec_UsesTheApprovedTimeAndMemory_AndRunsBesideItsFile()
        {
            var fake = new Fake(Output(1, ("T 1", "chữ")), 0);
            using (var box = new ProjectSandbox())
            {
                string exe = box.Write("gia.exe", "x");
                var reader = new PdfHelperReader(exe, launcher: fake);
                Assert.Equal(TimeSpan.FromSeconds(60), reader.Timeout);
                Assert.Equal(ReadStatus.Full, reader.Read(new byte[] { 1, 2, 3 }, CancellationToken.None).Status);
                Assert.Equal(ProjectLimits.PdfHelperMemoryBytes, fake.Spec!.MemoryLimitBytes);
                Assert.Equal(Path.GetDirectoryName(exe), fake.Spec.WorkingDirectory);
                Assert.Empty(fake.Spec.Arguments);
                Assert.Equal(new byte[] { 1, 2, 3 }, fake.Input.ToArray());
                Assert.True(fake.Killed);
            }
        }

        [Theory]
        [InlineData("sleep 60", ReadReason.TimedOut)] // treo, không đọc stdin (ống đầy)
        [InlineData("yes >&2", ReadReason.TimedOut)] // in lỗi vô hạn
        [InlineData("yes", ReadReason.ReaderFailed)] // in ra vô hạn
        [InlineData("exit 0", ReadReason.ReaderFailed)] // thoát ngay, đóng stdin sớm
        [InlineData("printf 'AICHATPDF 1\\nstatus ok\\npages 1\\nT 1 100\\nabc'", ReadReason.ReaderFailed)] // nửa chừng
        public void RealMisbehavingProcess_WithTwentyMegabytesIn_EndsAndLeavesNothing(string script, ReadReason reason)
        {
            if (Windows)
            {
                return; // chạy bằng /bin/sh; trên Windows các đường này đi qua test chương trình phụ thật và bản giả ở trên.
            }

            var launcher = new Recording();
            var reader = new PdfHelperReader("/bin/sh", new[] { "-c", script }, launcher) { Timeout = TimeSpan.FromSeconds(3) };
            var watch = Stopwatch.StartNew();
            Assert.Equal(reason, reader.Read(new byte[20 * 1024 * 1024], CancellationToken.None).Reason);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
            while (Directory.Exists("/proc/" + launcher.Id) && watch.Elapsed < TimeSpan.FromSeconds(40))
            {
                Thread.Sleep(50);
            }

            Assert.False(Directory.Exists("/proc/" + launcher.Id) && !File.ReadAllText("/proc/" + launcher.Id + "/status").Contains("State:\tZ"));
        }

        private sealed class Recording : IProcessLauncher
        {
            public int Id;

            public IChildProcess Start(ProcessStartSpec spec)
            {
                IChildProcess child = new SystemProcessLauncher().Start(spec);
                Id = child.Id;
                return child;
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(-532462766)] // .NET Framework sập vì ngoại lệ
        public void NonZeroExit_RefusesEvenWellFormedOutput(int code)
        {
            using (var box = new ProjectSandbox())
            {
                var fake = new Fake(Output(1, ("T 1", "chữ")), code);
                Assert.Equal(ReadReason.ReaderFailed, new PdfHelperReader(box.Write("gia.exe", "x"), launcher: fake).Read(new byte[1], CancellationToken.None).Reason);
            }
        }

        [Fact]
        public void PipesOfTheHelper_AreNotPumpedOnThreadPoolThreads()
        {
            // Đọc / ghi ống chặn luồng tới khi chương trình phụ xong: chiếm luồng pool thì việc khác phải xếp hàng.
            var fake = new Watched(Output(1, ("T 1", "chữ")));
            using (var box = new ProjectSandbox())
            {
                Assert.Equal(ReadStatus.Full, new PdfHelperReader(box.Write("gia.exe", "x"), launcher: fake).Read(new byte[1], CancellationToken.None).Status);
            }

            Assert.Equal(new bool?[] { false, false, false }, new[] { fake.In.OnPool, fake.Out.OnPool, fake.Err.OnPool });
        }

        [Fact]
        public void PipesOfTheHelper_AreClosedAsSoonAsTheFileIsRead()
        {
            // Process.Dispose không đóng ống đã lấy ra: không tự đóng thì mỗi file PDF để lại handle chờ GC.
            var fake = new Watched(Output(1, ("T 1", "chữ")));
            using (var box = new ProjectSandbox())
            {
                Assert.Equal(ReadStatus.Full, new PdfHelperReader(box.Write("gia.exe", "x"), launcher: fake).Read(new byte[1], CancellationToken.None).Status);
            }

            Assert.False(fake.In.CanWrite);
            Assert.False(fake.Out.CanRead);
            Assert.False(fake.Err.CanRead);
        }

        [Fact]
        public void Cancel_WhileTheHelperHangs_ReturnsAtOnce_AndKillsIt()
        {
            var fake = new Hanging();
            using (var box = new ProjectSandbox())
            using (var cancel = new CancellationTokenSource(200))
            {
                var reader = new PdfHelperReader(box.Write("gia.exe", "x"), launcher: fake) { Timeout = TimeSpan.FromSeconds(30) };
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Assert.ThrowsAny<OperationCanceledException>(() => reader.Read(new byte[1], cancel.Token));
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), watch.Elapsed.ToString());
                Assert.True(fake.Killed);
            }
        }

        private sealed class Hanging : IProcessLauncher, IChildProcess
        {
            private readonly TaskCompletionSource<int> _exited = new TaskCompletionSource<int>();

            public bool Killed;

            public IChildProcess Start(ProcessStartSpec spec) => this;

            public int Id => 1;

            public Stream? StandardInput { get; } = new MemoryStream();

            public Stream? StandardOutput { get; } = new MemoryStream();

            public Stream? StandardError { get; } = new MemoryStream();

            public Task<int> Exited => _exited.Task;

            public void KillTree() => Killed = true;

            public void Dispose()
            {
            }
        }

        private sealed class Probe : MemoryStream
        {
            public bool? OnPool;

            public Probe(byte[] content)
                : base(content)
            {
            }

            public Probe()
            {
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                OnPool = Thread.CurrentThread.IsThreadPoolThread;
                return base.Read(buffer, offset, count);
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                OnPool = Thread.CurrentThread.IsThreadPoolThread;
                base.Write(buffer, offset, count);
            }
        }

        private sealed class Watched : IProcessLauncher, IChildProcess
        {
            public readonly Probe In = new Probe();
            public readonly Probe Out;
            public readonly Probe Err = new Probe();

            public Watched(byte[] output) => Out = new Probe(output);

            public IChildProcess Start(ProcessStartSpec spec) => this;

            public int Id => 1;

            public Stream? StandardInput => In;

            public Stream? StandardOutput => Out;

            public Stream? StandardError => Err;

            public Task<int> Exited => Task.FromResult(0);

            public void KillTree()
            {
            }

            public void Dispose()
            {
            }
        }

        private sealed class Fake : IProcessLauncher, IChildProcess
        {
            private readonly byte[] _output;
            private readonly int _code;

            public Fake(byte[] output, int code)
            {
                _output = output;
                _code = code;
            }

            public ProcessStartSpec? Spec;
            public MemoryStream Input = new MemoryStream();
            public bool Killed;

            public IChildProcess Start(ProcessStartSpec spec)
            {
                Spec = spec;
                StandardOutput = new MemoryStream(_output);
                return this;
            }

            public int Id => 1;

            public Stream? StandardInput => Input;

            public Stream? StandardOutput { get; private set; }

            public Stream? StandardError { get; } = new MemoryStream();

            public Task<int> Exited => Task.FromResult(_code);

            public void KillTree() => Killed = true;

            public void Dispose()
            {
            }
        }
    }
}
