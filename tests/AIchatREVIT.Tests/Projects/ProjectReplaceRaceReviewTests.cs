using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Test độc lập cho phần đọc lúc file đang được thay.</summary>
    [Collection(HeavyTests.Name)]
    public sealed class ProjectReplaceRaceReviewTests
    {
        /// <summary>
        /// File bị đổi tên đúng lúc kiểm lối tắt (Word, Excel, phiên Revit khác đang lưu): không được báo là lối tắt. Kiểm ở lớp
        /// đọc của thư mục dự án (thử lại cả vòng), không kiểm hàm dùng chung <c>SafePaths</c>.
        /// </summary>
        [Fact]
        public void LinkCheck_AFileRenamedUnderneath_IsNotReportedAsALink()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                box.Rules.Create(project.Id, "Tường", "tường 220");
                string copy = Path.Combine(box.Folder, "AIchatREVIT", "Tường.md");
                string path = box.Write("ghi chú.txt", "tường 220");
                ProjectListing listing = box.Scan();
                int number = listing.Files.Single(f => f.DisplayPath == "ghi chú.txt").Number;
                bool stop = false;
                var replacer = new Thread(() =>
                {
                    while (!Volatile.Read(ref stop))
                    {
                        // Windows có thể từ chối đổi tên trong chốc lát (diệt virus): thử tiếp, đừng làm sập lượt chạy.
                        foreach (string file in new[] { path, copy })
                        {
                            TryMove(file, file + ".dang-thay");
                            TryMove(file + ".dang-thay", file);
                        }

                        Thread.Sleep(1); // lưu dồn dập nhưng không liên tục tuyệt đối
                    }
                });
                replacer.Start();
                int wrong = 0;
                try
                {
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < 2000)
                    {
                        wrong += box.Read(listing, number).Reason == ReadReason.Unsafe ? 1 : 0;
                        wrong += Assert.Single(box.Rules.Check(project.Id)).State == RuleFolderState.Unsafe ? 1 : 0;
                    }
                }
                finally
                {
                    Volatile.Write(ref stop, true);
                    replacer.Join();
                }

                Assert.Equal(0, wrong);
            }
        }

        /// <summary>
        /// Hàng rào dùng chung, hai nhánh không dựng lại được bằng file thật (lỗi đĩa khi đọc thuộc tính; lối tắt chen vào ngay sau
        /// khi tạo thư mục con) nên canh bằng mã nguồn: hàm kiểm lối tắt không nuốt lỗi nào (lỗi nào, kể cả "vừa vắng", cũng là từ
        /// chối); ghi quy tắc kiểm lại sau khi tạo thư mục con, trước khi ghi.
        /// </summary>
        [Fact]
        public void LinkGuards_StayStrict()
        {
            string safe = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Files", "SafePaths.cs")).Replace("\r\n", "\n");
            string isLink = safe.Substring(safe.IndexOf("private static bool IsLink(", StringComparison.Ordinal));
            isLink = isLink.Substring(0, isLink.IndexOf("private static IEnumerable<string> RelativeSegments", StringComparison.Ordinal));
            Assert.DoesNotContain("catch", isLink);

            string rules = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat.Core", "Projects", "ProjectRuleStore.cs")).Replace("\r\n", "\n");
            string write = rules.Substring(rules.IndexOf("private RuleFolderState WriteFolder(", StringComparison.Ordinal));
            int created = write.IndexOf("Directory.CreateDirectory(", StringComparison.Ordinal);
            int checkedAgain = write.IndexOf("Files.LinkFree(project.Folder, path", created, StringComparison.Ordinal);
            int written = write.IndexOf("FolderAccess.WriteAtomic(", created, StringComparison.Ordinal);
            Assert.True(created > 0 && checkedAgain > created && written > checkedAgain);
        }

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

        [Fact]
        public void SteadyRead_StopsWhenCancelled_AndDoesNotRetryOtherErrors()
        {
            using (var cancel = new CancellationTokenSource())
            {
                int calls = 0;
                Assert.Throws<OperationCanceledException>(() => FolderAccess.ReadSteadily<int>(
                    () =>
                    {
                        calls++;
                        cancel.Cancel();
                        throw new IOException();
                    },
                    cancel.Token));
                Assert.Equal(1, calls);

                calls = 0;
                Assert.Throws<InvalidOperationException>(() => FolderAccess.ReadSteadily<int>(() =>
                {
                    calls++;
                    throw new InvalidOperationException();
                }));
                Assert.Equal(1, calls);
            }
        }

        /// <summary>Chờ có hạn: hết lượt thì ném đúng lỗi gốc, không treo.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SteadyRead_GivesUpAfterTheLimit(bool denied)
        {
            int calls = 0;
            var watch = Stopwatch.StartNew();
            Exception thrown = Assert.ThrowsAny<Exception>(() => FolderAccess.ReadSteadily<int>(() =>
            {
                calls++;
                throw denied ? new UnauthorizedAccessException() : (Exception)new IOException();
            }));
            Assert.IsType(denied ? typeof(UnauthorizedAccessException) : typeof(IOException), thrown);
            Assert.Equal(20, calls);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), watch.Elapsed.ToString());
        }

        /// <summary>Bản trong thư mục bị giữ lâu hơn hạn thử lại: báo không vào được, không coi là thiếu rồi ghi đè.</summary>
        [Fact]
        public void Save_AFolderCopyHeldTooLong_IsUnavailableAndKept()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "tường 220").Rule.Id;
                string copy = Path.Combine(box.Folder, "AIchatREVIT", "Tường.md");
                File.WriteAllText(copy, "người khác sửa");
                using (new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.Equal(RuleFolderState.Unavailable, box.Rules.Save(project.Id, rule, "bản mới").Folder);
                    Assert.Equal(RuleFolderState.Unavailable, Assert.Single(box.Rules.Check(project.Id)).State);
                }

                Assert.Equal("người khác sửa", File.ReadAllText(copy));
            }
        }

        /// <summary>Bản add-in bị giữ lâu: báo kho không đọc được, không báo hỏng.</summary>
        [Fact]
        public void AddinRule_HeldTooLong_IsStoreUnavailableNotDamaged()
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                string rule = box.Rules.Create(project.Id, "Tường", "tường 220").Rule.Id;
                using (new FileStream(box.Locations.RuleFile(project.Id, rule), FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    ProjectException ex = Assert.Throws<ProjectException>(() => box.Rules.Read(project.Id, rule));
                    Assert.Equal(ProjectError.StoreUnavailable, ex.Error);
                }
            }
        }

        [Fact]
        public void Document_HeldTooLong_CannotOpen()
        {
            using (var box = new ProjectSandbox())
            {
                string path = box.Write("ghi chú.txt", "tường 220");
                ProjectListing listing = box.Scan();
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.Equal(ReadReason.CannotOpen, box.Read(listing, listing.Files.Single().Number).Reason);
                }
            }
        }

        /// <summary>
        /// Trong lúc chờ thử lại, đường dẫn thành lối tắt ra ngoài: lần kiểm sau khi mở phải chặn, không đọc nội dung bên ngoài.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void APathThatBecomesALinkWhileWaiting_IsRefused(bool folderCopy)
        {
            using (var box = new ProjectSandbox())
            {
                ProjectInfo project = box.Store.Create("a", box.Folder);
                box.Rules.Create(project.Id, "Tường", "tường 220");
                string path = folderCopy ? Path.Combine(box.Folder, "AIchatREVIT", "Tường.md") : box.Write("ghi chú.txt", "tường 220");
                ProjectListing listing = box.Scan();
                string secret = Path.Combine(box.Outside, "bi-mat.txt");
                File.WriteAllText(secret, "bí mật");
                // Tạo lối tắt trước rồi chỉ việc đổi tên vào: tạo lúc đang chờ (mklink trên net48) có thể quá chậm.
                string staged = Path.Combine(box.Outside, "loi-tat");
                if (!ProjectSandbox.TryLinkFile(staged, secret))
                {
                    return; // máy không cho tạo lối tắt
                }

                File.Delete(path);
                var swap = new Thread(() =>
                {
                    Thread.Sleep(60);
                    TryMove(staged, path);
                });
                swap.Start();
                if (folderCopy)
                {
                    RuleSyncStatus status = Assert.Single(box.Rules.Check(project.Id));
                    swap.Join();
                    Assert.Equal(RuleFolderState.Unsafe, status.State);
                    Assert.Null(status.FolderText);
                }
                else
                {
                    DocumentContent content = box.Read(listing, listing.Files.Single(f => f.DisplayPath == "ghi chú.txt").Number);
                    swap.Join();
                    Assert.Equal(ReadReason.Unsafe, content.Reason);
                }

                Assert.Equal("bí mật", File.ReadAllText(secret));
            }
        }
    }
}
