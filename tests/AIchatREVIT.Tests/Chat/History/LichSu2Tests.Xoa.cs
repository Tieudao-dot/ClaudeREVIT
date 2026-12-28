using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Hạt 13006, 19787 (có từ đợt 1): nội dung đã xoá ở cửa sổ kia không được quay lại dưới tên mới.</summary>
    public sealed partial class LichSu2Tests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ClearingAnAlreadyDeletedHistory_DoesNotBringItBackUnderTheNewName(bool clearAgainHere)
        {
            await SeedAsync(_b, "b", 1);
            var rig = new Rig(_temp.Path);
            rig.Go(_a);
            await rig.SayAsync("bi mat");
            var other = new Rig(_temp.Path);
            other.Go(_a);
            using (Hold(_b))
            {
                rig.History.DocumentIdentityChanged(Docs.File("doc:1", @"C:\Du an\Nha B.rvt", _a.CreationGuid));
                rig.Queue.Pump();
                rig.Go(Docs.File("doc:8", @"C:\Du an\Nha A.rvt", _a.CreationGuid)); // chưa ghi được tên mới, sang dự án khác ở tên cũ
            }

            other.History.ClearAllCommand.Execute(null); // cửa sổ kia xoá toàn bộ
            other.Queue.Pump();
            if (clearAgainHere)
            {
                rig.History.ClearProjectCommand.Execute(null); // file đó đã không còn
                rig.Queue.Pump();
            }

            rig.History.Flush();

            Assert.False(File.Exists(PathOf(_b)) && File.ReadAllText(PathOf(_b)).Contains("bi mat"));
        }
    }
}
