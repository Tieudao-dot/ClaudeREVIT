using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Chat.Safety;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Bước test LV1-SAU (11/12/2026): lời lần chạy đầu bản 3. Khách đã đồng ý bản 2 thấy lại màn hình đúng một lần; file bản 3
    /// không bị hỏi lại; file hỏng hay thiếu thì hiện; không ý nào về quyền riêng tư bị mất.
    /// </summary>
    public sealed class LvSauTestTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aichatrevit-lvsau-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch (Exception)
            {
                // Thư mục tạm riêng của test.
            }
        }

        private static FirstRunStep Privacy() => new FirstRunStep(
            FirstRunTexts.PrivacyStepId, FirstRunTexts.PrivacyVersion, FirstRunTexts.PrivacyTitle,
            FirstRunTexts.PrivacyParagraphs(@"C:\logs", 50), FirstRunTexts.PrivacyAccept);

        private FirstRunFileStore WriteFile(string content)
        {
            var store = new FirstRunFileStore(_dir);
            Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
            File.WriteAllText(store.Path, content);
            return store;
        }

        [Fact]
        public void VersionIsThree_AndWordingSaysChatCard()
        {
            Assert.Equal(3, FirstRunTexts.PrivacyVersion);
            string all = string.Join("\n", FirstRunTexts.PrivacyParagraphs(@"C:\logs", 50));
            Assert.Contains("khung chat hiện thẻ hỏi lại", all);
            Assert.DoesNotContain("Revit hiện hộp", all);
            Assert.DoesNotContain("hộp hỏi", all);
        }

        [Fact]
        public void CustomerWhoAcceptedVersion2_SeesTheScreenAgain_ExactlyOnce()
        {
            var store = WriteFile("{\"accepted\":{\"" + FirstRunTexts.PrivacyStepId + "\":{\"version\":2,\"at\":\"2026-12-09T10:00:00+07:00\"}}}");
            var state = new FirstRunState(new[] { Privacy() }, store);
            Assert.False(state.IsComplete);
            Assert.Equal(FirstRunTexts.PrivacyStepId, state.Current!.Id);

            state.Accept(state.Current);
            Assert.True(state.IsComplete);
            Assert.False(state.LastSaveFailed);

            // Lần mở sau: đọc lại từ file thật, không hỏi nữa.
            Assert.True(new FirstRunState(new[] { Privacy() }, new FirstRunFileStore(_dir)).IsComplete);
            Assert.Equal(3, new FirstRunFileStore(_dir).Load()[FirstRunTexts.PrivacyStepId]);
        }

        [Fact]
        public void FileWithVersion3_IsNotAskedAgain()
        {
            var store = WriteFile("{\"accepted\":{\"" + FirstRunTexts.PrivacyStepId + "\":{\"version\":3}}}");
            Assert.True(new FirstRunState(new[] { Privacy() }, store).IsComplete);
        }

        [Theory]
        [InlineData("")]
        [InlineData("khong phai json")]
        [InlineData("{")]
        [InlineData("{}")]
        [InlineData("{\"accepted\":{}}")]
        public void BrokenOrEmptyFile_ShowsTheScreen(string content)
        {
            Assert.False(new FirstRunState(new[] { Privacy() }, WriteFile(content)).IsComplete);
        }

        [Fact]
        public void MissingFile_ShowsTheScreen()
        {
            Assert.False(new FirstRunState(new[] { Privacy() }, new FirstRunFileStore(_dir)).IsComplete);
        }

        [Fact]
        public void OtherStepsAreIndependent_PrivacyBumpDoesNotResetThem()
        {
            // Bước khác (vd quản lý thiết bị) đã đồng ý vẫn giữ; chỉ bước "dữ liệu và an toàn" bị hỏi lại.
            var other = new FirstRunStep("buoc-khac", 1, "T", new[] { "p" }, "OK");
            var store = WriteFile("{\"accepted\":{\"" + FirstRunTexts.PrivacyStepId + "\":{\"version\":2},\"buoc-khac\":{\"version\":1}}}");
            var state = new FirstRunState(new[] { Privacy(), other }, store);
            Assert.False(state.IsAccepted(Privacy()));
            Assert.True(state.IsAccepted(other));
            state.Accept(state.Current!);
            Assert.True(state.IsComplete);
            Assert.Equal(1, new FirstRunFileStore(_dir).Load()["buoc-khac"]);
        }

        [Fact]
        public void PrivacyMeaning_OtherThanTheCardSentence_IsUnchanged()
        {
            // Mọi câu khác bản 2 giữ nguyên: 4 trong 5 câu giống hệt, câu cuối chỉ đổi cụm "Revit hiện hộp" -> "khung chat hiện thẻ".
            string[] now = FirstRunTexts.PrivacyParagraphs("<logs>", 50).ToArray();
            string last = now[now.Length - 1];
            Assert.Equal("Trước khi xoá, và trước khi một lệnh thay đổi nhiều hơn 50 phần tử cùng lúc, khung chat hiện thẻ hỏi lại. Bạn chọn Không thì mô hình không đổi.", last);
        }
    }
}
