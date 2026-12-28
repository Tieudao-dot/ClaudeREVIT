using System;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Lệnh ghi (và xuất) chỉ chạy khi tài liệu sẽ bị ghi đúng là tài liệu khách đang xem. So mã tài liệu do chính Revit đưa
    /// (<see cref="IRevitBackend.DocumentKey"/>): lưu lần đầu hay "Lưu thành" không đổi mã, hai file chưa lưu hay cùng tên vẫn khác mã.
    /// </summary>
    internal static class DocumentGuard
    {
        public const string SwitchedFile = "The user switched to another Revit file while this command was waiting. Nothing was changed. "
            + "Ask the user which file to work on, then retry.";

        /// <summary>
        /// Ném <see cref="SafetyRefusalException"/> nếu khách đang xem file khác. Gọi trên luồng chính. <paramref name="expected"/> là mã lấy lúc
        /// lệnh tới; null = chỉ đòi tài liệu sẽ ghi là tài liệu đang xem.
        /// </summary>
        public static void Check(IRevitBackend backend, string? expected = null)
        {
            string? target = backend.DocumentKey;
            string? wanted = expected ?? target;
            if (!string.Equals(target, wanted, StringComparison.Ordinal) || !string.Equals(backend.ActiveDocumentKey, wanted, StringComparison.Ordinal))
            {
                throw new SafetyRefusalException(SwitchedFile, declinedByUser: false);
            }
        }
    }
}
