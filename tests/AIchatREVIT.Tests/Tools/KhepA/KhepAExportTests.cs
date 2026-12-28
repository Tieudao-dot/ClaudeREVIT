using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.KhepA
{
    /// <summary>
    /// Bước khép lượt A của đợt nâng cấp 2: hai lỗi nhỏ bước test M2 ghi cho bước khép (file chung của M0).
    /// (1) Thư mục xuất: tên chọn cho hộp hỏi (<see cref="ExportLocations.Plan"/>) là đúng thư mục được tạo, kể cả khi một lần xuất
    /// khác trong cùng giây tạo thư mục trước. (2) Excel: ổ không đủ chỗ thì báo trước khi tạo file; đĩa lỗi giữa lúc ghi thì câu lỗi
    /// nêu tên file có thể dở (lớp lõi không xoá file).
    /// </summary>
    public sealed class KhepAExportTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 12, 9, 10, 10, 10);

        private static IReadOnlyList<IReadOnlyList<string>> Rows(params string[][] rows) => rows;

        [Fact]
        public void TheFolderShownInTheDialog_IsTheFolderCreated_EvenWhenAnotherExportInTheSameSecondCreatesFirst()
        {
            using (var temp = new M0TempFolder())
            {
                // Mỗi lệnh có ToolContext (và ExportLocations) riêng: hai đối tượng khác nhau, cùng Documents.
                ExportFolder first = new ExportLocations(temp.Path, () => Noon, _ => null).Plan("P");
                ExportFolder second = new ExportLocations(temp.Path, () => Noon, _ => null).Plan("P");
                string firstShown = first.DisplayPath;
                string secondShown = second.DisplayPath;
                Assert.NotEqual(firstShown, secondShown);

                // Lần xuất chọn sau được khách bấm Có trước (lỗi cũ: lần đầu bị đẩy sang _2 dù hộp hỏi ghi tên không có _2).
                second.Create();
                first.Create();

                Assert.Equal(firstShown, first.DisplayPath);
                Assert.Equal(secondShown, second.DisplayPath);
                Assert.Equal("2026-12-09_101010", first.Name);
                Assert.Equal("2026-12-09_101010_2", second.Name);
                Assert.True(Directory.Exists(first.FullPath));
                Assert.True(Directory.Exists(second.FullPath));
            }
        }

        [Fact]
        public void ManyExportsPlannedAtOnce_GetDistinctFolders_AndEachCreatesItsOwn()
        {
            using (var temp = new M0TempFolder())
            {
                const int count = 24;
                var start = new ManualResetEventSlim(false);
                Task<ExportFolder>[] plans = Enumerable.Range(0, count).Select(_ => Task.Run(() =>
                {
                    start.Wait();
                    return new ExportLocations(temp.Path, () => Noon, _ => null).Plan("P");
                })).ToArray();
                start.Set();
                ExportFolder[] folders = plans.Select(t => t.Result).ToArray();

                string[] shown = folders.Select(f => f.DisplayPath).ToArray();
                Assert.Equal(count, shown.Distinct(StringComparer.OrdinalIgnoreCase).Count());

                Parallel.ForEach(folders.AsEnumerable().Reverse(), f => f.Create());
                Assert.Equal(shown, folders.Select(f => f.DisplayPath).ToArray());
                Assert.Equal(count, Directory.GetDirectories(Path.Combine(temp.Path, "AIchatREVIT", "Xuat", "P")).Length);
            }
        }

        [Fact]
        public void ADeclinedExport_DoesNotHoldANameForLaterSeconds_AndCanStillBeCreatedUnderItsOwnName()
        {
            using (var temp = new M0TempFolder())
            {
                DateTime now = Noon;
                var locations = new ExportLocations(temp.Path, () => now, _ => null);
                ExportFolder declined = locations.Plan("P"); // khách bấm Không: không bao giờ Create
                ExportFolder waiting = locations.Plan("P");  // hộp hỏi còn mở qua giây sau
                Assert.Equal("2026-12-09_101010_2", waiting.Name);

                now = Noon.AddSeconds(1);
                ExportFolder later = locations.Plan("P");
                ExportFolder laterSecond = locations.Plan("P");
                Assert.Equal("2026-12-09_101011", later.Name);
                Assert.Equal("2026-12-09_101011_2", laterSecond.Name);

                // Lần xuất cũ được bấm Có sau: vẫn đúng tên hộp hỏi đã ghi, không làm mất chỗ giữ của giây mới.
                waiting.Create();
                Assert.Equal("2026-12-09_101010_2", waiting.Name);
                Assert.Equal("2026-12-09_101011_3", locations.Plan("P").Name);
                Assert.False(Directory.Exists(declined.FullPath));
            }
        }

        [Fact]
        public void AFolderMadeByAnotherProgramAfterTheDialog_StillMovesTheExportOn_AndTheRealFolderIsReported()
        {
            using (var temp = new M0TempFolder())
            {
                ExportFolder folder = new ExportLocations(temp.Path, () => Noon, _ => null).Plan("P");
                string shown = folder.DisplayPath;
                Directory.CreateDirectory(folder.FullPath);
                File.WriteAllText(Path.Combine(folder.FullPath, "cua-chuong-trinh-khac.txt"), "giữ nguyên");

                folder.Create();
                Assert.Equal(shown + "_2", folder.DisplayPath);
                Assert.Equal("giữ nguyên", File.ReadAllText(Path.Combine(temp.Path, "AIchatREVIT", "Xuat", "P", "2026-12-09_101010", "cua-chuong-trinh-khac.txt")));
            }
        }

        [Fact]
        public void Excel_NotEnoughSpaceForTheWholeFile_FailsBeforeTheFileIsCreated()
        {
            using (var temp = new M0TempFolder())
            {
                string path = temp.Sub("Bang.xlsx");
                var sheets = new[] { new XlsxSheet("S", Rows(new[] { "a", "1" }, new[] { "b", "2" }), 1) };

                ToolException error = Assert.Throws<ToolException>(() => XlsxWriter.Write(path, sheets, _ => 100, null));
                Assert.False(File.Exists(path));
                Assert.Contains("\"Bang.xlsx\"", error.Message, StringComparison.Ordinal);
                Assert.Contains("not created", error.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(temp.Path, error.Message, StringComparison.Ordinal);

                // Đủ chỗ (hoặc không đọc được dung lượng): ghi bình thường.
                XlsxWriter.Write(path, sheets, _ => null, null);
                Assert.True(new FileInfo(path).Length > 100);
                string second = temp.Sub("Bang2.xlsx");
                XlsxWriter.Write(second, sheets, _ => long.MaxValue, null);
                Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(second));
            }
        }

        [Fact]
        public void Excel_DiskFullWhileWriting_NamesTheIncompleteFile_AndRemovesNothing()
        {
            using (var temp = new M0TempFolder())
            {
                string folder = temp.Sub("2026-12-09_101010");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "Bang.xlsx");
                var sheets = new[] { new XlsxSheet("S", Rows(Enumerable.Range(0, 200).Select(i => new[] { "row " + i, i.ToString() }).ToArray()), 1) };

                ToolException error = Assert.Throws<ToolException>(() =>
                    XlsxWriter.Write(path, sheets, _ => long.MaxValue, inner => new DiskFullStream(inner, 64)));

                Assert.IsAssignableFrom<IOException>(error.InnerException);
                Assert.Contains("\"Bang.xlsx\"", error.Message, StringComparison.Ordinal);
                Assert.Contains("\"2026-12-09_101010\"", error.Message, StringComparison.Ordinal);
                Assert.Contains("delete that file", error.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(temp.Path, error.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("not enough space on the disk", error.Message, StringComparison.OrdinalIgnoreCase);

                // Lớp lõi không xoá: file dở còn đó (để khách tự xoá), đúng tên đã báo.
                Assert.Equal(new[] { path }, Directory.GetFiles(folder));
                Assert.Equal(64, new FileInfo(path).Length);
            }
        }

        [Fact]
        public void Excel_AnExistingFile_IsStillRefusedBeforeWriting_WithoutTheIncompleteFileMessage()
        {
            using (var temp = new M0TempFolder())
            {
                string path = temp.Sub("a.xlsx");
                File.WriteAllText(path, "cua-khach");
                var sheets = new[] { new XlsxSheet("S", Rows(new[] { "1" }), 0) };
                Exception error = Assert.ThrowsAny<IOException>(() => XlsxWriter.Write(path, sheets, _ => long.MaxValue, null));
                Assert.IsNotType<ToolException>(error);
                Assert.Equal("cua-khach", File.ReadAllText(path));
            }
        }

        /// <summary>Luồng ghi giả: nhận đúng <c>limit</c> byte rồi báo đĩa đầy (như Windows khi ổ hết chỗ).</summary>
        private sealed class DiskFullStream : Stream
        {
            private readonly Stream _inner;
            private readonly int _limit;
            private int _written;

            public DiskFullStream(Stream inner, int limit)
            {
                _inner = inner;
                _limit = limit;
            }

            public override bool CanRead => false;

            public override bool CanSeek => false;

            public override bool CanWrite => true;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                int room = Math.Max(0, _limit - _written);
                int take = Math.Min(room, count);
                _inner.Write(buffer, offset, take);
                _written += take;
                if (take < count)
                {
                    throw new IOException("There is not enough space on the disk.");
                }
            }

            public override void Flush() => _inner.Flush();

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();
        }
    }
}
