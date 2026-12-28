using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using AIchatREVIT.Agent.Processes;
using AIchatREVIT.Chat.Projects;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM2: đọc PDF bằng chương trình phụ chạy thật (net48 trên Windows, net10.0 ở nơi khác).</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectPdfTests
    {
        private static string HelperOutput(string framework)
        {
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return RepoLayout.PathOf("src", "AIchatREVIT.PdfReader", "bin", baseDir.Parent!.Name, framework);
        }

        private static bool Windows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        internal static PdfHelperReader Reader()
        {
            if (Windows)
            {
                string exe = Path.Combine(HelperOutput("net48"), PdfHelperReader.HelperFile);
                Assert.True(File.Exists(exe), "Chưa build: " + exe);
                return new PdfHelperReader(exe);
            }

            string dll = Path.Combine(HelperOutput("net10.0"), "AIchatREVIT.PdfReader.dll");
            Assert.True(File.Exists(dll), "Chưa build: " + dll);
            string host = Process.GetCurrentProcess().MainModule!.FileName!;
            if (Path.GetFileNameWithoutExtension(host) != "dotnet")
            {
                host = Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "/usr/share/dotnet", "dotnet");
            }

            return new PdfHelperReader(host, new[] { dll });
        }

        private static DocumentContent Read(byte[] pdf) => Reader().Read(pdf, CancellationToken.None);

        private static string All(DocumentContent content) => string.Concat(content.Parts);

        [Theory]
        [InlineData(NormalizationForm.FormC)]
        [InlineData(NormalizationForm.FormD)]
        public void Vietnamese_ComesOutAsNfc_PageByPage(NormalizationForm form)
        {
            const string First = "Tường bao ngoài dày 220, chiều cao tầng 3600.";
            const string Second = "Ghi chú: Ø10a200, sai số ±5 mm, diện tích 25 m², góc 90°.";
            DocumentContent content = Read(new TestPdf().Text(First.Normalize(form)).Text(Second.Normalize(form)).Build());

            Assert.Equal(ReadStatus.Full, content.Status);
            Assert.Equal(2, content.PageCount);
            Assert.True((content.Notes & ReadNotes.CheckOriginal) != 0);
            Assert.Contains("## Trang 1\n" + First, All(content));
            Assert.Contains("## Trang 2\n" + Second, All(content));
        }

        [Fact]
        public void ManyPages_AllCome()
        {
            var pdf = new TestPdf();
            for (int i = 1; i <= 300; i++)
            {
                pdf.Text("Dòng của trang số " + i + " trong hồ sơ thử.");
            }

            DocumentContent content = Read(pdf.Build());
            Assert.Equal(300, content.PageCount);
            Assert.Contains("trang số 300 trong", All(content));
        }

        [Fact]
        public void ImageOnlyAndEmptyPages_AreListed_AndTheTextPagesStillCome()
        {
            DocumentContent content = Read(new TestPdf().Text("Có chữ").ImagePage().Empty().Build());
            Assert.Equal(ReadStatus.Partial, content.Status);
            Assert.Equal(new[] { 2 }, content.ImageOnlyPages);
            Assert.Equal(new[] { 3 }, content.EmptyPages);
            Assert.Empty(content.FailedPages);
            Assert.True((content.Notes & ReadNotes.EmptyPages) != 0);
            Assert.Contains("Có chữ", All(content));

            // Chỉ có trang không chữ không ảnh (không trang ảnh, không trang lỗi): vẫn là "một phần", nêu đúng số trang.
            DocumentContent blank = Read(new TestPdf().Empty().Text("Có chữ").Empty().Build());
            Assert.Equal(ReadStatus.Partial, blank.Status);
            Assert.Equal(new[] { 1, 3 }, blank.EmptyPages);
            Assert.Empty(blank.ImageOnlyPages);
            Assert.Empty(blank.FailedPages);
            Assert.Equal(ReadNotes.CheckOriginal | ReadNotes.EmptyPages, blank.Notes);

            DocumentContent nothing = Read(new TestPdf().Empty().Empty().Build());
            Assert.Equal(ReadStatus.Unreadable, nothing.Status);
            Assert.Equal(ReadReason.NoText, nothing.Reason);
            Assert.Equal(new[] { 1, 2 }, nothing.EmptyPages);

            DocumentContent scan = Read(new TestPdf().ImagePage().ImagePage().Build());
            Assert.Equal(ReadStatus.Unreadable, scan.Status);
            Assert.Equal(ReadReason.NoText, scan.Reason);
            Assert.Equal(new[] { 1, 2 }, scan.ImageOnlyPages);
            Assert.Equal(2, scan.PageCount);
        }

        [Fact]
        public void BrokenPage_IsNamed_AndTheOthersStillCome()
        {
            DocumentContent content = Read(new TestPdf().Text("trang một").BrokenPage().Text("trang ba").Build());
            Assert.Equal(ReadStatus.Partial, content.Status);
            Assert.Equal(new[] { 2 }, content.FailedPages);
            Assert.Contains("trang một", All(content));
            Assert.Contains("## Trang 3\ntrang ba", All(content));
        }

        [Fact]
        public void Password_Damaged_AndOwnerOnlyPassword()
        {
            Assert.Equal(ReadReason.Protected, Read(new TestPdf().Text("bí mật").Build("mat-khau")).Reason);

            // Chỉ đặt mật khẩu chủ (mật khẩu mở rỗng): đọc được.
            Assert.Contains("mở được", All(Read(new TestPdf().Text("mở được").Build(string.Empty))));

            byte[] good = new TestPdf().Text("x").Build();
            foreach (byte[] bad in new[] { new byte[0], Encoding.ASCII.GetBytes("day khong phai pdf"), good.Take(60).ToArray() })
            {
                DocumentContent content = Read(bad);
                Assert.Equal(ReadStatus.Unreadable, content.Status);
                Assert.Equal(ReadReason.Damaged, content.Reason);
            }
        }

        [Fact]
        public void DeeplyNestedForms_CrashTheHelper_NotTheCaller_AndTheNextFileStillReads()
        {
            DocumentContent crash = Read(new TestPdf().Text("trước").NestedForms(100000).Build());
            Assert.Equal(ReadStatus.Unreadable, crash.Status);
            Assert.Equal(ReadReason.ReaderFailed, crash.Reason);
            Assert.Contains("sau đó", All(Read(new TestPdf().Text("sau đó").Build())));
        }

        [Fact]
        public void LegacyFontName_WithLatin1Letters_IsSuspect()
        {
            var pdf = new TestPdf { FontName = "ABCDEF+.VnTime" }.Text("C\u00E9ng h\u00DFa x\u00B7 h\u00E9i");
            Assert.Equal(ReadReason.SuspectFont, Read(pdf.Build()).Reason);

            // Font cũ nhưng chỉ có chữ ASCII (bản vẽ tiếng Anh gõ bằng .VnTime): không sai.
            Assert.Equal(ReadStatus.Full, Read(new TestPdf { FontName = "VNI-Times" }.Text("GENERAL NOTES").Build()).Status);
        }

        [Fact]
        public void TextOfALegacyPdfWithoutItsFontName_IsCaughtByTheDetector_ThroughTheDocumentReader()
        {
            using (var box = new ProjectSandbox())
            {
                box.WriteBytes("cu.pdf", new TestPdf().Text("C\u00E9ng h\u00DFa x\u00B7 h\u00E9i ch\u00F1 ngh\u00DCa Vi\u00D6t Nam", "\u00AE\u00E9c l\u00CBp - T\u00F9 do - H\u00B9nh ph\u00F3c").Build());
                box.WriteBytes("moi.pdf", new TestPdf().Text("Cộng hòa xã hội chủ nghĩa Việt Nam").Build());
                var reader = new ProjectDocumentReader(Reader());
                ProjectListing listing = ProjectScanner.Scan(box.Folder, reader.PdfAvailable, ProjectSandbox.Wait, CancellationToken.None);
                Assert.Equal(ReadReason.SuspectFont, reader.Read(listing, 1, ProjectSandbox.Wait, CancellationToken.None).Reason);
                Assert.Equal(ReadStatus.Full, reader.Read(listing, 2, ProjectSandbox.Wait, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void MissingHelper_OnlyPdfIsUnavailable()
        {
            using (var box = new ProjectSandbox())
            {
                Assert.Null(PdfHelperReader.ForFolder(box.Folder));
                Assert.Null(PdfHelperReader.ForFolder("tuong-doi"));
                Assert.Null(PdfHelperReader.ForFolder(null));
                Directory.CreateDirectory(Path.Combine(box.Outside, "pdf"));
                File.WriteAllText(Path.Combine(box.Outside, "pdf", PdfHelperReader.HelperFile), "x");
                Assert.NotNull(PdfHelperReader.ForFolder(box.Outside));

                // Bị xoá sau đó (phần mềm diệt virus), hay không chạy được: vẫn chỉ là "chưa đọc được".
                Assert.Equal(ReadReason.PdfNotAvailable, new PdfHelperReader(Path.Combine(box.Folder, "khong-co.exe")).Read(new byte[1], CancellationToken.None).Reason);
                Assert.Equal(ReadReason.PdfNotAvailable, new PdfHelperReader(box.Write("hong.exe", "x"), launcher: new Failing()).Read(new byte[1], CancellationToken.None).Reason);
                Assert.Contains("x", All(box.ReadFile("a.txt", Encoding.UTF8.GetBytes("x"))));
            }
        }

        private sealed class Failing : IProcessLauncher
        {
            public IChildProcess Start(ProcessStartSpec spec) => throw new InvalidOperationException();
        }

        [Fact]
        public void TooSlow_IsKilled_AndReportedForThatFile()
        {
            var launcher = new Recording();
            PdfHelperReader real = Reader();
            var slow = new PdfHelperReader(Private<string>(real, "_fileName"), Private<IReadOnlyList<string>>(real, "_arguments"), launcher) { Timeout = TimeSpan.FromMilliseconds(1) };
            Assert.Equal(ReadReason.TimedOut, slow.Read(new TestPdf().Text("x").Build(), CancellationToken.None).Reason);
            AssertGone(launcher.Last!.Id);
            Assert.True(launcher.Spec!.KillTreeOnClose);
            Assert.True(launcher.Spec.MemoryLimitBytes > 0);
            Assert.False(launcher.Spec.Interactive); // không cửa sổ console

            using (var cancel = new CancellationTokenSource(1))
            {
                Assert.ThrowsAny<OperationCanceledException>(() => new PdfHelperReader(Private<string>(real, "_fileName"), Private<IReadOnlyList<string>>(real, "_arguments"), launcher)
                    .Read(new TestPdf().NestedForms(2000).Build(), cancel.Token));
                AssertGone(launcher.Last!.Id);
            }
        }

        private static void AssertGone(int id)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                try
                {
                    using (Process process = Process.GetProcessById(id))
                    {
                        if (process.HasExited)
                        {
                            return;
                        }
                    }
                }
                catch (ArgumentException)
                {
                    return;
                }

                Thread.Sleep(50);
            }

            Assert.Fail("tiến trình " + id + " phải bị tắt");
        }

        private static T Private<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;

        private sealed class Recording : IProcessLauncher
        {
            public IChildProcess? Last;
            public ProcessStartSpec? Spec;

            public IChildProcess Start(ProcessStartSpec spec)
            {
                Spec = spec;
                return Last = new SystemProcessLauncher().Start(spec);
            }
        }

        public static IEnumerable<object[]> Garbage()
        {
            yield return new object[] { "" };
            yield return new object[] { "rác\n" };
            yield return new object[] { "AICHATPDF 2\nend\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 1\nT 1 3\nabc\n" }; // sập giữa chừng
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 2\nT 1 3\nabc\nend\n" }; // thiếu trang
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 1\nT 2 3\nabc\nend\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 1\nT 1 999999999\nabc\nend\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 1\nT 1 -1\nabc\nend\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 999999999\nend\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 1\nZ 1\nend\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 0\nend\nthừa" };
            yield return new object[] { "AICHATPDF 1\nstatus password\nthừa\n" };
            yield return new object[] { "AICHATPDF 1\nstatus ok\npages 1\nL 1\nend\n" };
        }

        [Theory]
        [MemberData(nameof(Garbage))]
        public void GarbageFromTheHelper_IsAFailureOfThatFile(string output) =>
            Assert.Equal(ReadReason.ReaderFailed, PdfHelperOutput.Parse(Encoding.UTF8.GetBytes(output), CancellationToken.None).Reason);

        [Fact]
        public void OutputText_IsCleaned_AndBadUtf8IsRefused()
        {
            string body = "a\u0001b\r\u0085c\uFFFE" + new string('\u0301', 100000);
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            byte[] output = Encoding.UTF8.GetBytes("AICHATPDF 1\nstatus ok\npages 1\nT 1 " + bytes.Length + "\n")
                .Concat(bytes).Concat(Encoding.UTF8.GetBytes("\nend\n")).ToArray();
            string text = All(PdfHelperOutput.Parse(output, CancellationToken.None));
            Assert.Contains("a\uFFFDb\uFFFDc\uFFFD", text, StringComparison.Ordinal);
            Assert.True(text.Count(c => c == '\u0301') <= 30);

            byte[] bad = Encoding.UTF8.GetBytes("AICHATPDF 1\nstatus ok\npages 1\nT 1 2\n").Concat(new byte[] { 0xC3, 0x28 }).Concat(Encoding.UTF8.GetBytes("\nend\n")).ToArray();
            Assert.Equal(ReadReason.ReaderFailed, PdfHelperOutput.Parse(bad, CancellationToken.None).Reason);
        }

        [Fact]
        public void TooMuchOutput_IsRefused_WithoutWaitingForTheHelper()
        {
            var launcher = new Flood();
            var watch = Stopwatch.StartNew();
            using (var box = new ProjectSandbox())
            {
                DocumentContent content = new PdfHelperReader(box.Write("gia.exe", "x"), launcher: launcher).Read(new byte[1], CancellationToken.None);
                Assert.Equal(ReadReason.ReaderFailed, content.Reason);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
                Assert.True(launcher.Killed);
            }
        }

        private sealed class Flood : IProcessLauncher, IChildProcess
        {
            private readonly System.Threading.Tasks.TaskCompletionSource<int> _exited = new System.Threading.Tasks.TaskCompletionSource<int>();

            public bool Killed;

            public IChildProcess Start(ProcessStartSpec spec) => this;

            public int Id => 1;

            public Stream? StandardInput { get; } = new MemoryStream();

            public Stream? StandardOutput { get; } = new Endless();

            public Stream? StandardError { get; } = new MemoryStream();

            public System.Threading.Tasks.Task<int> Exited => _exited.Task;

            public void KillTree() => Killed = true;

            public void Dispose()
            {
            }

            private sealed class Endless : MemoryStream
            {
                public override int Read(byte[] buffer, int offset, int count) => count;
            }
        }

        [Fact]
        public void HelperFolder_HasEveryAssemblyVersionItsReferencesAskFor()
        {
            // net48 không tự nối phiên bản: thiếu binding redirect thì chương trình phụ chỉ sập trên máy Windows thật.
            string folder = HelperOutput("net48");
            Assert.True(Directory.Exists(folder), folder);
            var versions = Directory.GetFiles(folder, "*.dll").Select(f => AssemblyName.GetAssemblyName(f)).ToDictionary(n => n.Name!, n => n.Version);
            Assert.Contains("UglyToad.PdfPig", versions.Keys);
            string config = File.ReadAllText(Path.Combine(folder, PdfHelperReader.HelperFile + ".config"));
            foreach (string file in Directory.GetFiles(folder, "*.dll").Concat(new[] { Path.Combine(folder, PdfHelperReader.HelperFile) }))
            {
                foreach ((string name, Version version) in References(file))
                {
                    if (versions.TryGetValue(name, out Version? present) && present != version)
                    {
                        Assert.True(config.Contains(name), Path.GetFileName(file) + " cần " + name + " " + version + " nhưng có " + present);
                    }
                }
            }
        }

        private static IEnumerable<(string, Version)> References(string file)
        {
#if NETFRAMEWORK
            return Assembly.ReflectionOnlyLoadFrom(file).GetReferencedAssemblies().Select(n => (n.Name!, n.Version!));
#else
            using (var stream = File.OpenRead(file))
            using (var pe = new System.Reflection.PortableExecutable.PEReader(stream))
            {
                System.Reflection.Metadata.MetadataReader reader = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
                return reader.AssemblyReferences.Select(h => reader.GetAssemblyReference(h))
                    .Select(r => (reader.GetString(r.Name), r.Version)).ToList();
            }
#endif
        }

        [Fact]
        public void OnlyTheHelperProject_ReferencesPdfPig()
        {
            foreach (string project in Directory.EnumerateFiles(RepoLayout.Root, "*.csproj", SearchOption.AllDirectories))
            {
                bool helper = Path.GetFileName(project) == "AIchatREVIT.PdfReader.csproj";
                Assert.Equal(helper, File.ReadAllText(project).Contains("Include=\"PdfPig\""));
            }

            Assert.DoesNotContain(typeof(PdfHelperReader).Assembly.GetReferencedAssemblies(), a => a.Name!.Contains("PdfPig") || a.Name.Contains("PdfReader"));
        }
    }
}
