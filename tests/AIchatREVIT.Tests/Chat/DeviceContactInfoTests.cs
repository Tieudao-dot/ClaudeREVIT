using AIchatREVIT.Chat;
using Xunit;

namespace AIchatREVIT.Tests.Chat
{
    /// <summary>Làm sạch chữ liên hệ (chuyển từ DeviceContactTests khi liên hệ thôi đi qua Sheet, 15/12/2026). Giá trị giả.</summary>
    public sealed class DeviceContactInfoTests
    {
        [Fact]
        public void Contact_IsCleanedAndCapped_AndNullWhenBothEmpty()
        {
            Assert.Null(DeviceContactInfo.Create(null, null));
            Assert.Null(DeviceContactInfo.Create("  \n ", "‮"));
            DeviceContactInfo c = DeviceContactInfo.Create("Tên\u0000 Giả", " 0900\r\n000 ")!;
            Assert.Equal("Tên Giả", c.Name);
            Assert.Equal("0900000", c.Phone);
            Assert.Equal(DeviceContactInfo.PhoneMaxCodePoints, DeviceContactInfo.Create(null, new string('9', 500))!.Phone.Length);

            // Biểu tượng cảm xúc đếm một điểm mã và không bị cắt đôi; nửa cặp lẻ bị bỏ.
            string emojis = string.Concat(System.Linq.Enumerable.Repeat("\U0001F600", 100));
            string cut = DeviceContactInfo.Create(emojis, null)!.Name;
            Assert.Equal(DeviceContactInfo.NameMaxCodePoints * 2, cut.Length);
            Assert.Equal("ab", DeviceContactInfo.Create("a\uD83Db", null)!.Name);
        }
    }
}
