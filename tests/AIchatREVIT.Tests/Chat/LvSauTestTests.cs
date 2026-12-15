using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AIchatREVIT.Chat.Safety;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>
    /// Bước test LV1-SAU (11/12/2026), sửa 15/12/2026: lời "dữ liệu và an toàn" bản 3 đã bỏ cùng màn hình đồng ý. Nay kiểm: file cài đặt cũ
    /// (có mục bản 2 hoặc bản 3) vẫn đọc được và chỉ khiến màn hình GIỚI THIỆU hiện đúng một lần; file hỏng hay thiếu thì hiện; bước khác
    /// (quản lý thiết bị) không bị đặt lại.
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

        private static FirstRunStep Intro() => new FirstRunStep(
            FirstRunTexts.IntroStepId, FirstRunTexts.IntroVersion, AIchatREVIT.Chat.AddinInfo.ProductName,
            AIchatREVIT.Chat.AddinInfo.IntroLines(null, "26.12.3"), FirstRunTexts.IntroAccept);

        private FirstRunFileStore WriteFile(string content)
        {
            var store = new FirstRunFileStore(_dir);
            Directory.CreateDirectory(Path.GetDirectoryName(store.Path)!);
            File.WriteAllText(store.Path, content);
            return store;
        }

        [Fact]
        public void TheOldPrivacyStepAndItsWording_AreGone()
        {
            Type texts = typeof(FirstRunTexts);
            foreach (string name in new[] { "PrivacyVersion", "PrivacyStepId", "PrivacyTitle", "PrivacyAccept", "PrivacyAcceptToolTip" })
            {
                Assert.Null(texts.GetField(name));
            }

            Assert.Null(texts.GetMethod("PrivacyParagraphs"));
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public void CustomerWhoAcceptedTheOldPrivacyStep_SeesTheIntroExactlyOnce(int oldVersion)
        {
            var store = WriteFile("{\"accepted\":{\"du-lieu-va-an-toan\":{\"version\":" + oldVersion + ",\"at\":\"2026-12-09T10:00:00+07:00\"}}}");
            var state = new FirstRunState(new[] { Intro() }, store);
            Assert.False(state.IsComplete);
            Assert.Equal(FirstRunTexts.IntroStepId, state.Current!.Id);

            state.Accept(state.Current);
            Assert.True(state.IsComplete);
            Assert.False(state.LastSaveFailed);

            // Lần mở sau: đọc lại từ file thật, không hiện nữa.
            Assert.True(new FirstRunState(new[] { Intro() }, new FirstRunFileStore(_dir)).IsComplete);
            Assert.Equal(FirstRunTexts.IntroVersion, new FirstRunFileStore(_dir).Load()[FirstRunTexts.IntroStepId]);
        }

        [Fact]
        public void FileWithTheIntroAlreadyShown_IsNotShownAgain()
        {
            var store = WriteFile("{\"accepted\":{\"" + FirstRunTexts.IntroStepId + "\":{\"version\":1}}}");
            Assert.True(new FirstRunState(new[] { Intro() }, store).IsComplete);
        }

        [Theory]
        [InlineData("")]
        [InlineData("khong phai json")]
        [InlineData("{")]
        [InlineData("{}")]
        [InlineData("{\"accepted\":{}}")]
        public void BrokenOrEmptyFile_ShowsTheIntro(string content)
        {
            Assert.False(new FirstRunState(new[] { Intro() }, WriteFile(content)).IsComplete);
        }

        [Fact]
        public void MissingFile_ShowsTheIntro()
        {
            Assert.False(new FirstRunState(new[] { Intro() }, new FirstRunFileStore(_dir)).IsComplete);
        }

        [Fact]
        public void OtherStepsAreIndependent_ShowingTheIntroDoesNotResetThem()
        {
            // Bước khác (vd quản lý thiết bị) đã đồng ý vẫn giữ; chỉ bước giới thiệu hiện.
            var other = new FirstRunStep("buoc-khac", 1, "T", new[] { "p" }, "OK");
            var store = WriteFile("{\"accepted\":{\"du-lieu-va-an-toan\":{\"version\":2},\"buoc-khac\":{\"version\":1}}}");
            var state = new FirstRunState(new[] { Intro(), other }, store);
            Assert.False(state.IsAccepted(Intro()));
            Assert.True(state.IsAccepted(other));
            state.Accept(state.Current!);
            Assert.True(state.IsComplete);
            Assert.Equal(1, new FirstRunFileStore(_dir).Load()["buoc-khac"]);
        }
    }
}
