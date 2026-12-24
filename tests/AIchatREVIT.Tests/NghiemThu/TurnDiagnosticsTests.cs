using System;
using System.Threading;
using Xunit;

namespace AIchatREVIT.Tests.NghiemThu
{
    /// <summary>Gom chẩn đoán của lượt chat quá hạn không được che lỗi gốc: không ném, không đứng theo mục bị kẹt.</summary>
    public class TurnDiagnosticsTests
    {
        [Fact]
        public void AThrowingSectionAndAStuckSection_NeitherThrowNorBlock()
        {
            using (var release = new ManualResetEventSlim())
            {
                string text = TurnDiagnostics.Collect(
                    ("tốt", () => "xong"),
                    ("ném", () => throw new InvalidOperationException("hỏng")),
                    ("kẹt", () =>
                    {
                        release.Wait();
                        return "muộn";
                    }),
                    ("sau", () => "không tới"));
                release.Set();

                Assert.Contains("[tốt] xong", text);
                Assert.Contains("InvalidOperationException: hỏng", text);
                Assert.Contains("đang đứng ở mục: kẹt", text);
            }
        }
    }
}
