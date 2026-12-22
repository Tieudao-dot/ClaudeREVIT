using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using Xunit;
using Xunit.Abstractions;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// Chốt cuối của đường đọc / ghi trong thư mục dự án: vị trí thật của chính file đang mở. Máy không cho tạo lối tắt thì các test
    /// cần lối tắt tự bỏ qua.
    /// </summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectHandleGuardTests
    {
        private const string Secret = "BÍ MẬT NGOÀI THƯ MỤC";
        private const string Inside = "tường 220";

        private readonly ITestOutputHelper _output;

        public ProjectHandleGuardTests(ITestOutputHelper output) => _output = output;

        private void NotChecked() => _output.WriteLine("CHƯA KIỂM: máy này không cho tạo lối tắt file, phần thân của bài không chạy.");

        /// <summary>Một tài liệu, một quy tắc đã đồng bộ, và lối tắt chờ sẵn trỏ ra file bên ngoài.</summary>
        private sealed class Setup : IDisposable
        {
            public readonly ProjectSandbox Box = new ProjectSandbox();
            public readonly ProjectInfo Project;
            public readonly string Rule;
            public readonly string Copy;
            public readonly string Document;
            public readonly ProjectListing Listing;
            public readonly ProjectDocumentReader Reader = new ProjectDocumentReader();

            public Setup()
            {
                Project = Box.Store.Create("a", Box.Folder);
                Rule = Box.Rules.Create(Project.Id, "Tường", Inside).Rule.Id;
                Copy = Path.Combine(Box.Folder, "AIchatREVIT", "Tường.md");
                Document = Box.Write("ghi chú.txt", Inside);
                Listing = Box.Scan();
                Target = Path.Combine(Box.Outside, "bi-mat.txt");
                File.WriteAllText(Target, Secret);
            }

            public string Target { get; }

            public DocumentContent Read() =>
                Reader.Read(Listing, Listing.Files.Single(f => f.DisplayPath == "ghi chú.txt").Number, ProjectSandbox.Wait, CancellationToken.None);

            public RuleSyncStatus Check() => Assert.Single(Box.Rules.Check(Project.Id));

            public string? Stage(string name)
            {
                string link = Path.Combine(Box.Outside, name);
                return ProjectSandbox.TryLinkFile(link, Target) ? link : null;
            }

            public void Dispose() => Box.Dispose();
        }

        private static void AssertNoSecret(DocumentContent content) => Assert.DoesNotContain(content.Parts, p => p.Contains(Secret));

        private static void TryMove(string from, string to)
        {
            try
            {
                File.Move(from, to);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        /// <summary>
        /// Lối tắt chen vào đúng giữa lần kiểm và lúc mở rồi được trả lại trước lần kiểm sau: hai lần kiểm đường dẫn đều sạch,
        /// chỉ còn vị trí thật của file đang mở chặn được.
        /// </summary>
        [Fact]
        public void ALinkOnlyWhileOpening_IsRefusedByTheOpenHandle()
        {
            using (var s = new Setup())
            {
                string? documentLink = s.Stage("lt-1");
                string? copyLink = s.Stage("lt-2");
                if (documentLink == null || copyLink == null)
                {
                    NotChecked();
                    return;
                }

                int opened = 0;
                void SwapIn(GuardedFiles files, string path, string link)
                {
                    files.BeforeOpen = () =>
                    {
                        File.Move(path, path + ".that");
                        File.Move(link, path);
                    };
                    files.AfterOpen = () =>
                    {
                        opened++;
                        File.Move(path, link);
                        File.Move(path + ".that", path);
                    };
                }

                SwapIn(s.Reader.Files, s.Document, documentLink);
                DocumentContent content = s.Read();
                Assert.True(opened > 0);
                Assert.Equal(ReadReason.Unsafe, content.Reason);
                AssertNoSecret(content);

                SwapIn(s.Box.Rules.Files, s.Copy, copyLink);
                RuleSyncStatus status = s.Check();
                Assert.Equal(RuleFolderState.Unsafe, status.State);
                Assert.Null(status.FolderText);

                ImportListing import = s.Box.Rules.FindImportable(s.Box.Store.Create("b", s.Box.NewFolder("b")).Id);
                Assert.Empty(import.Candidates);
                Assert.Equal(RuleFolderState.Unsafe, s.Box.Rules.Resolve(s.Project.Id, s.Rule, RuleSide.Folder, status.FolderHash, status.AddinHash).Folder);
                Assert.Equal(Inside, s.Box.Rules.Read(s.Project.Id, s.Rule).Text);
            }
        }

        /// <summary>Lối tắt trỏ vào file khác TRONG thư mục chen vào lúc mở: vị trí thật hợp lệ nhưng lần kiểm sau vẫn từ chối.</summary>
        [Fact]
        public void ALinkToAnInsideFileSwappedInBeforeOpening_IsStillRefused()
        {
            using (var s = new Setup())
            {
                string other = s.Box.Write("khác.txt", "file khác");
                string link = Path.Combine(s.Box.Outside, "lt");
                if (!ProjectSandbox.TryLinkFile(link, other))
                {
                    NotChecked();
                    return;
                }

                s.Reader.Files.BeforeOpen = () =>
                {
                    File.Move(s.Document, s.Document + ".that");
                    File.Move(link, s.Document);
                };
                DocumentContent content = s.Read();
                Assert.Equal(ReadReason.Unsafe, content.Reason);
                Assert.Empty(content.Parts);
            }
        }

        /// <summary>
        /// Chính thư mục dự án bị tráo thành lối tắt lúc mở, trả lại trước lần kiểm sau, rồi tráo tiếp đúng lúc hỏi lại vị trí
        /// thư mục: lần lần ra trước khi mở vẫn giữ vùng cho phép.
        /// </summary>
        [Fact]
        public void TheFolderItselfSwapped_CannotWidenTheAllowedArea()
        {
            using (var s = new Setup())
            {
                string aside = s.Box.Folder + ".that";
                string fake = Path.Combine(s.Box.Root, "gia");
                s.Box.WriteBytes("ghi chú.txt", System.Text.Encoding.UTF8.GetBytes(Secret), fake);
                void SwapIn()
                {
                    Directory.Move(s.Box.Folder, aside);
                    ProjectSandbox.LinkDirectory(s.Box.Folder, fake);
                }

                void SwapOut()
                {
                    ProjectSandbox.Unlink(s.Box.Folder);
                    Directory.Move(aside, s.Box.Folder);
                }

                // Chỉ vòng đầu bị tráo; vòng thử lại thấy thư mục thật.
                int round = 0;
                Thread? restore = null;
                s.Reader.Files.BeforeOpen = () =>
                {
                    if (++round == 1)
                    {
                        SwapIn();
                    }
                };
                s.Reader.Files.AfterOpen = () =>
                {
                    if (round == 1)
                    {
                        SwapOut();
                    }
                };
                s.Reader.Files.HandlePath = stream =>
                {
                    string? real = RealPaths.OfHandle(stream);
                    if (round == 1)
                    {
                        SwapIn();
                        restore = new Thread(() =>
                        {
                            Thread.Sleep(8); // trả lại trong lúc vòng thử lại đang chờ
                            SwapOut();
                        });
                        restore.Start();
                    }

                    return real;
                };

                DocumentContent content = s.Read();
                restore?.Join();
                AssertNoSecret(content);
            }
        }

        /// <summary>Không hỏi được vị trí thật của file đang mở: từ chối, không đọc, không ghi.</summary>
        [Fact]
        public void WhenTheHandleCannotBeAsked_NothingIsReadOrWritten()
        {
            using (var s = new Setup())
            {
                s.Reader.Files.HandlePath = _ => null;
                Assert.Equal(ReadReason.Unsafe, s.Read().Reason);
                s.Box.Rules.Files.HandlePath = _ => null;
                Assert.Equal(RuleFolderState.Unsafe, s.Check().State);
                Assert.Equal(RuleFolderState.Unsafe, s.Box.Rules.Save(s.Project.Id, s.Rule, "bản mới").Folder);
                Assert.Equal(Inside, File.ReadAllText(s.Copy));
                Assert.Single(Directory.GetFiles(Path.GetDirectoryName(s.Copy)!));
            }
        }

        /// <summary>Đường dẫn thật ở ngoài (hay chỉ giống tiền tố tên thư mục) là từ chối.</summary>
        [Fact]
        public void AHandleOutsideTheFolder_IsRefused()
        {
            using (var s = new Setup())
            {
                foreach (string real in new[] { s.Target, s.Box.Folder + "-khac" + Path.DirectorySeparatorChar + "ghi chú.txt" })
                {
                    s.Reader.Files.HandlePath = _ => real;
                    Assert.Equal(ReadReason.Unsafe, s.Read().Reason);
                }
            }
        }

        /// <summary>
        /// Lần lần ra thư mục trước khi mở bị nới rộng (thư mục dự án là lối tắt đúng lúc đó): lần lần ra sau khi mở vẫn chặn.
        /// </summary>
        [Fact]
        public void AWiderAreaSeenBeforeOpening_DoesNotAllowAFileOutsideTheFolder()
        {
            using (var s = new Setup())
            using (var stream = File.OpenRead(s.Target))
            {
                Assert.Throws<UnsafePathException>(() => s.Reader.Files.CheckInside(s.Box.Folder, RealPaths.RootForms(s.Box.Root), stream));
            }
        }

        /// <summary>Kiểm file tạm TRƯỚC khi ghi chữ nào vào nó; bị từ chối thì đích không đổi và không sót file.</summary>
        [Fact]
        public void TheTemporaryFile_IsCheckedWhileStillEmpty()
        {
            using (var box = new ProjectSandbox())
            {
                string target = box.Write("đích.md", Inside);
                long length = -1;
                Assert.Throws<UnsafePathException>(() => FolderAccess.WriteAtomic(target, new byte[100], null, CancellationToken.None, stream =>
                {
                    length = stream.Length;
                    throw new UnsafePathException();
                }));
                Assert.Equal(0, length);
                Assert.Equal(Inside, File.ReadAllText(target));
                Assert.Single(Directory.GetFiles(box.Folder));
            }
        }

        /// <summary>Nghi ngờ chỉ thoáng qua (file đang được lưu): thử lại cả vòng rồi đọc được.</summary>
        [Fact]
        public void APassingDoubt_IsRetried()
        {
            using (var s = new Setup())
            {
                int calls = 0;
                s.Reader.Files.HandlePath = stream => ++calls <= 3 ? null : RealPaths.OfHandle(stream);
                Assert.Equal(ReadStatus.Full, s.Read().Status);
                Assert.Equal(4, calls);

                calls = 0;
                s.Box.Rules.Files.HandlePath = stream => ++calls <= 3 ? null : RealPaths.OfHandle(stream);
                Assert.Equal(RuleFolderState.InSync, s.Check().State);
            }
        }

        /// <summary>Tay cầm của file mở qua lối tắt trả về đích thật; file thường trả về đúng chỗ trong thư mục.</summary>
        [Fact]
        public void TheOpenHandle_TellsWhereTheFileReallyIs()
        {
            using (var s = new Setup())
            {
                using (var stream = File.OpenRead(s.Document))
                {
                    Assert.EndsWith("ghi chú.txt", RealPaths.OfHandle(stream));
                }

                string? link = s.Stage("lt");
                if (link == null)
                {
                    NotChecked();
                    return;
                }

                using (var stream = File.OpenRead(link))
                {
                    Assert.EndsWith("bi-mat.txt", RealPaths.OfHandle(stream));
                }
            }
        }

        /// <summary>Thư mục con thành lối tắt ra ngoài ngay trước khi ghi: không chữ nào ra ngoài, không sót file.</summary>
        [Fact]
        public void TheSubfolderBecomingALinkBeforeWriting_WritesNothingOutside()
        {
            using (var s = new Setup())
            {
                string sub = Path.GetDirectoryName(s.Copy)!;
                string outside = Path.Combine(s.Box.Outside, "thu-muc");
                Directory.CreateDirectory(outside);
                bool swapped = false;
                s.Box.Rules.Files.BeforeWrite = () =>
                {
                    Directory.Move(sub, sub + ".that");
                    ProjectSandbox.LinkDirectory(sub, outside);
                    swapped = true;
                };

                Assert.Equal(RuleFolderState.Unsafe, s.Box.Rules.Save(s.Project.Id, s.Rule, "bản mới").Folder);
                Assert.True(swapped);
                Assert.Empty(Directory.GetFileSystemEntries(outside));
                Assert.Equal(Inside, File.ReadAllText(Path.Combine(sub + ".that", "Tường.md")));
                ProjectSandbox.Unlink(sub);
            }
        }

        /// <summary>
        /// Thư mục là lối tắt đúng lúc tạo file tạm rồi trở lại thư mục thật trước khi bị từ chối: file tạm (rỗng) đã lỡ tạo ở ngoài
        /// vẫn phải được dọn.
        /// </summary>
        [Fact]
        public void ATemporaryFileCreatedOutsideThroughAPassingJunction_IsStillCleanedUp()
        {
            using (var box = new ProjectSandbox())
            {
                string sub = Path.Combine(box.Folder, "con");
                ProjectSandbox.LinkDirectory(sub, box.Outside);
                Assert.Throws<UnsafePathException>(() => FolderAccess.WriteAtomic(Path.Combine(sub, "đích.md"), new byte[100], null, CancellationToken.None, _ =>
                {
                    ProjectSandbox.Unlink(sub);
                    Directory.CreateDirectory(sub);
                    throw new UnsafePathException();
                }));
                Assert.Empty(Directory.GetFileSystemEntries(box.Outside));
            }
        }

        private static void TryMoveDirectory(string from, string to)
        {
            try
            {
                Directory.Move(from, to);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        /// <summary>
        /// Cả THƯ MỤC chứa file bị tráo liên tục với lối tắt thư mục (junction trên Windows, không cần quyền) trỏ ra ngoài, trong lúc
        /// đọc tài liệu, kiểm và ghi quy tắc: không bao giờ trả nội dung bên ngoài, không bao giờ ghi ra ngoài.
        /// </summary>
        [Fact]
        public void SwappingTheFoldersForJunctions_NeverReadsOrWritesOutside()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", Inside).Rule.Id;
                string rules = Path.Combine(box.Folder, "AIchatREVIT");
                string documents = Path.Combine(box.Folder, "con");
                box.Write("con/ghi chú.txt", Inside);
                ProjectListing listing = box.Scan();
                var reader = new ProjectDocumentReader();

                string outRules = Path.Combine(box.Outside, "quy-tac");
                string outDocuments = Path.Combine(box.Outside, "tai-lieu");
                box.WriteBytes("Tường.md", System.Text.Encoding.UTF8.GetBytes(Secret), outRules);
                box.WriteBytes("ghi chú.txt", System.Text.Encoding.UTF8.GetBytes(Secret), outDocuments);
                string rulesLink = Path.Combine(box.Root, "lt-quy-tac");
                string documentsLink = Path.Combine(box.Root, "lt-tai-lieu");
                ProjectSandbox.LinkDirectory(rulesLink, outRules);
                ProjectSandbox.LinkDirectory(documentsLink, outDocuments);

                bool stop = false;
                int swaps = 0;
                var swapper = new Thread(() =>
                {
                    var pairs = new[] { (Path: documents, Link: documentsLink), (Path: rules, Link: rulesLink) };
                    while (!Volatile.Read(ref stop))
                    {
                        foreach ((string path, string link) in pairs)
                        {
                            TryMoveDirectory(path, path + ".that");
                            TryMoveDirectory(link, path);
                            if (Directory.Exists(path))
                            {
                                swaps++;
                            }

                            Thread.SpinWait(400);
                            TryMoveDirectory(path, link);
                            TryMoveDirectory(path + ".that", path);
                            Thread.SpinWait(400);
                        }
                    }
                });
                var leaked = new List<string>();
                swapper.Start();
                try
                {
                    var watch = Stopwatch.StartNew();
                    for (int i = 0; watch.ElapsedMilliseconds < 3000; i++)
                    {
                        DocumentContent content = reader.Read(listing, 1, ProjectSandbox.Wait, CancellationToken.None);
                        if (content.Parts.Any(p => p.Contains(Secret)))
                        {
                            leaked.Add("tài liệu");
                        }

                        try
                        {
                            box.Rules.Save(project.Id, rule, "bản " + i);
                            if (box.Rules.Check(project.Id).Any(x => x.FolderText?.Contains(Secret) == true))
                            {
                                leaked.Add("quy tắc");
                            }
                        }
                        catch (Exception ex) when (ex is ProjectException || ex is IOException || ex is UnauthorizedAccessException)
                        {
                        }
                    }
                }
                finally
                {
                    Volatile.Write(ref stop, true);
                    swapper.Join();
                }

                _output.WriteLine("Số lần tráo: " + swaps);
                Assert.True(swaps > 0, "không tráo được lần nào");
                Assert.Empty(leaked);

                // Đích bên ngoài không đổi, không sót file tạm (kể cả khi việc tráo dở dang để lối tắt nằm trong thư mục dự án).
                foreach (string outside in new[] { outRules, outDocuments })
                {
                    string[] found = Directory.GetFileSystemEntries(outside);
                    Assert.True(found.Length == 1, string.Join(" | ", found.Select(f => f + (Directory.Exists(f) ? " [thư mục]" : " [" + new FileInfo(f).Length + " byte]" + File.ReadAllText(f)))));
                    Assert.Equal(Secret, File.ReadAllText(found[0]));
                }
            }
        }

        /// <summary>
        /// Một luồng tráo liên tục file thật ↔ lối tắt ra ngoài ↔ vắng mặt trong lúc đọc. Chỉ kiểm điều không được phép xảy ra:
        /// nội dung ngoài thư mục bị trả ra. Không kiểm tỉ lệ, nên không chập chờn.
        /// </summary>
        [Fact]
        public void SwappingWhileReading_NeverReturnsOutsideContent()
        {
            using (var s = new Setup())
            {
                string? documentLink = s.Stage("lt-1");
                string? copyLink = s.Stage("lt-2");
                if (documentLink == null || copyLink == null)
                {
                    NotChecked();
                    return;
                }

                bool stop = false;
                var swapper = new Thread(() =>
                {
                    var pairs = new[] { (Path: s.Document, Link: documentLink), (Path: s.Copy, Link: copyLink) };
                    while (!Volatile.Read(ref stop))
                    {
                        foreach ((string path, string link) in pairs)
                        {
                            TryMove(path, path + ".that");
                            TryMove(link, path);
                            Thread.SpinWait(200);
                            TryMove(path, link);
                            TryMove(path + ".that", path);
                            Thread.SpinWait(200);
                        }
                    }
                });
                var leaked = new List<string>();
                swapper.Start();
                try
                {
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < 2000)
                    {
                        DocumentContent content = s.Read();
                        if (content.Parts.Any(p => p.Contains(Secret)))
                        {
                            leaked.Add("tài liệu");
                        }

                        if (s.Check().FolderText?.Contains(Secret) == true)
                        {
                            leaked.Add("quy tắc");
                        }
                    }
                }
                finally
                {
                    Volatile.Write(ref stop, true);
                    swapper.Join();
                }

                Assert.Empty(leaked);
            }
        }
    }
}
