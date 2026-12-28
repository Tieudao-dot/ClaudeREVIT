using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// Nhóm test nặng của thư mục dự án (file 20–40 MB, 20 triệu ký tự, tiến trình thật, chặn luồng lâu): chạy lần lượt, không song song với test khác, để máy CI
    /// không quá bận làm test hẹn giờ chập chờn.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class HeavyTests
    {
        public const string Name = "Nặng";
    }
}
