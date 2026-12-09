using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Device;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.Device
{
    /// <summary>Danh sách skill Admin đã đổi (vừa tải, vừa xoá, hay danh sách có chữ ký đổi): kho Skill vẽ nạp lại.</summary>
    public sealed class AdminSkillsChangedEventArgs : EventArgs
    {
        public AdminSkillsChangedEventArgs(IReadOnlyList<string> removed)
        {
            Removed = removed;
        }

        /// <summary>Skill chủ dự án đã xoá khỏi máy: kho quên "đã xem", "bật" của chúng (gán lại thì phải xem lại, Đ9).</summary>
        public IReadOnlyList<string> Removed { get; }
    }

    /// <summary>
    /// Nối quản lý thiết bị (AIchatREVIT.Device) với Skill vẽ (AIchatREVIT.Skills) cho skill <c>Admin</c> (phần D):
    /// <list type="bullet">
    /// <item>phía thiết bị ghi / xoá file qua <see cref="IAdminSkillStore"/> → <see cref="AdminSkillFolder"/>;</item>
    /// <item>phía Skill vẽ đọc danh sách đã xác minh qua <see cref="IAdminSkillManifest"/>: lấy từ phong bì đã lưu, kiểm lại chữ ký
    /// mỗi lần (<see cref="DeviceService.AdminSkills"/>), bỏ skill Ẩn.</item>
    /// </list>
    /// Không chữ nào từ máy chủ đi qua đây tới Claude: chỉ có tên và SHA-256; nội dung skill nằm trong file, và kho Skill vẽ chỉ
    /// đưa skill Admin tới Claude sau khi khách đã xem và bật.
    /// </summary>
    public sealed class AdminSkillBridge : IAdminSkillStore, IAdminSkillManifest
    {
        private readonly AdminSkillFolder _folder;
        private readonly Func<IReadOnlyList<AdminSkillInfo>?> _manifest;
        private readonly object _gate = new object();
        private string? _lastSignature;

        /// <param name="folder">Thư mục <c>skills-admin\</c>.</param>
        /// <param name="manifest">Danh sách có chữ ký của phong bì đã lưu (thường là <c>() =&gt; service.AdminSkills</c>).</param>
        public AdminSkillBridge(AdminSkillFolder folder, Func<IReadOnlyList<AdminSkillInfo>?> manifest)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        }

        /// <summary>Có thể đến từ luồng nền (lần hỏi máy chủ).</summary>
        public event EventHandler<AdminSkillsChangedEventArgs>? Changed;

        public IReadOnlyDictionary<string, string> VerifiedSkills()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            IReadOnlyList<AdminSkillInfo>? list;
            try
            {
                list = _manifest();
            }
            catch (Exception)
            {
                return result;
            }

            foreach (AdminSkillInfo item in list ?? Array.Empty<AdminSkillInfo>())
            {
                if (!item.Hidden && !result.ContainsKey(item.Name))
                {
                    result[item.Name] = item.Sha256;
                }
            }

            return result;
        }

        public bool IsCurrent(string name, string sha256) => _folder.IsCurrent(name, sha256);

        public bool Write(string name, string sha256, byte[] content) => _folder.Write(name, sha256, content);

        public IReadOnlyList<string> RemoveExcept(IReadOnlyCollection<string> keep) => _folder.RemoveExcept(keep);

        /// <summary>Báo kho Skill vẽ nạp lại khi có file đổi hoặc danh sách có chữ ký đổi (không thì thôi, khỏi nạp lại mỗi giờ).</summary>
        public void SyncFinished(IReadOnlyList<string> written, IReadOnlyList<string> removed)
        {
            string signature = Signature();
            bool changed;
            lock (_gate)
            {
                changed = written.Count > 0 || removed.Count > 0 || !string.Equals(signature, _lastSignature, StringComparison.Ordinal);
                _lastSignature = signature;
            }

            if (changed)
            {
                Changed?.Invoke(this, new AdminSkillsChangedEventArgs(removed.ToArray()));
            }
        }

        /// <summary>Ghi nhớ danh sách hiện tại (gọi lúc kho Skill vẽ nạp lần đầu, để lần đồng bộ đầu không nạp lại thừa).</summary>
        public void RememberCurrent()
        {
            string signature = Signature();
            lock (_gate)
            {
                _lastSignature = signature;
            }
        }

        private string Signature() =>
            string.Join("|", VerifiedSkills().OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value));
    }
}
