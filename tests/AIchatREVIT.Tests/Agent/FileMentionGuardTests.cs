using System.Text.RegularExpressions;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Lớp tách <c>@</c> trong lời gửi đi (<see cref="FileMentionGuard"/>).</summary>
    public sealed class FileMentionGuardTests
    {
        [Theory]
        [InlineData("@/etc/passwd", "@ /etc/passwd")]
        [InlineData("Đọc @C:\\Users\\An\\bi mat.txt giúp mình", "Đọc @ C:\\Users\\An\\bi mat.txt giúp mình")]
        [InlineData("@C:/Users/An/a.txt", "@ C:/Users/An/a.txt")]
        [InlineData("xem @\"C:\\Thư mục có cách\\a.txt\"", "xem @ \"C:\\Thư mục có cách\\a.txt\"")]
        [InlineData("@~/.ssh/id_rsa", "@ ~/.ssh/id_rsa")]
        [InlineData("@./a.txt và @../b.txt", "@ ./a.txt và @ ../b.txt")]
        [InlineData("@\\\\may-chu\\chia-se\\a.txt", "@ \\\\may-chu\\chia-se\\a.txt")]
        [InlineData("@secrets.txt", "@ secrets.txt")]
        [InlineData("dòng một\n\u0040a.txt\r\n\t\u0040b.txt", "dòng một\n@ a.txt\r\n\t@ b.txt")]
        [InlineData("(@a.txt) [@b.txt] {@c.txt} \"@d.txt\" '@e.txt' `@f.txt`", "(@ a.txt) [@ b.txt] {@ c.txt} \"@ d.txt\" '@ e.txt' `@ f.txt`")]
        [InlineData("a,@x.txt;b:@y.txt=@z.txt", "a,@ x.txt;b:@ y.txt=@ z.txt")]
        [InlineData("文件。@a.txt，@b.txt", "文件。@ a.txt，@ b.txt")]
        [InlineData("đọc đ@a.txt", "đọc đ@ a.txt")]
        [InlineData("@@/etc/hosts", "@ @ /etc/hosts")]
        [InlineData("x@/etc/hosts", "x@ /etc/hosts")]
        [InlineData("x@C:\\a.txt", "x@ C:\\a.txt")]
        [InlineData("x@thu-muc\\a.txt", "x@ thu-muc\\a.txt")]
        [InlineData("x@~/a", "x@ ~/a")]
        [InlineData("x@\"a b\"", "x@ \"a b\"")]
        [InlineData("\u00A0\u0040a.txt \u3000\u0040b.txt \uFEFF\u0040c.txt \u200B\u0040d.txt", "\u00A0@ a.txt \u3000@ b.txt \uFEFF@ c.txt \u200B@ d.txt")]
        [InlineData("@\u00A0/etc/hosts", "@ \u00A0/etc/hosts")]
        [InlineData("@\u200B/etc/hosts", "@ \u200B/etc/hosts")]
        [InlineData("@server:repos/a/b", "@ server:repos/a/b")]
        public void PathMentions_AreBrokenApart(string typed, string sent) => Assert.Equal(sent, FileMentionGuard.Neutralize(typed));

        [Theory]
        [InlineData("")]
        [InlineData("Vẽ 4 tường cao 3000 mm")]
        [InlineData("gửi cho an.nguyen+revit\u0040cong-ty.com.vn nhé")]
        [InlineData("(user_1\u0040example.org), x\u0040y.vn.")]
        [InlineData("git\u0040github.com:to-chuc/kho.git")]
        [InlineData("tường @ 3000, cột @\nhết @")]
        [InlineData("tỉ lệ A@1")]
        public void EmailsAndHarmlessUses_AreUntouched(string typed) => Assert.Equal(typed, FileMentionGuard.Neutralize(typed));

        [Fact]
        public void OnlySpacesAreAdded_AndRunningTwiceChangesNothing()
        {
            const string typed = "@@a @\"b c\" (@d) e\u0040f.com @";
            string once = FileMentionGuard.Neutralize(typed);

            Assert.Equal(typed.Replace(" ", string.Empty), once.Replace(" ", string.Empty));
            Assert.Equal(once, FileMentionGuard.Neutralize(once));
            // Không còn @ nào dính liền với chữ phía sau mà đứng đầu dòng hay sau một ký tự không phải chữ / số.
            Assert.DoesNotMatch(new Regex(@"(^|[^A-Za-z0-9_])@[^ \t\r\n]"), once);
        }
    }
}
