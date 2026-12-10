using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AIchatREVIT.Skills
{
    /// <summary>Một skill trong danh sách (ảnh chụp, không đổi).</summary>
    public sealed class SkillEntry
    {
        internal SkillEntry(SkillLabel label, SkillDocument document, bool enabled, bool needsReview, SkillOrigin? origin, bool originHasNewVersion)
        {
            Label = label;
            Document = document;
            Id = new SkillId(label, document.Name);
            Version = document.Version;
            Enabled = enabled;
            NeedsReview = needsReview;
            Origin = origin;
            OriginHasNewVersion = originHasNewVersion;
        }

        public SkillId Id { get; }

        public SkillLabel Label { get; }

        public string Name => Document.Name;

        public string Description => Document.Description;

        public SkillDocument Document { get; }

        /// <summary>Mã phiên bản nội dung.</summary>
        public string Version { get; }

        /// <summary>Đang bật (Claude thấy skill này). Skill Admin chưa xem bản hiện tại thì luôn tắt.</summary>
        public bool Enabled { get; }

        /// <summary>Skill Admin mới hoặc vừa đổi, người dùng chưa xem: hiện thẻ "Admin vừa thêm skill".</summary>
        public bool NeedsReview { get; }

        /// <summary>Bản You được tạo từ skill nào (null nếu tự tạo / tự thêm).</summary>
        public SkillOrigin? Origin { get; }

        /// <summary>Bản gốc đã đổi sau khi tạo bản You này.</summary>
        public bool OriginHasNewVersion { get; }

        public bool IsUserOwned => SkillLabels.IsUserOwned(Label);
    }

    /// <summary>
    /// Thư viện Skill vẽ của một phiên Revit: ba nhãn, bật / tắt, tạo, sửa, xoá, bản trước. Dùng chung cho khung chat (luồng
    /// giao diện) và lệnh MCP đọc skill (luồng nền): mọi thao tác có khoá, đổi gì có hiệu lực ngay ở lượt kế tiếp.
    /// Quy tắc nhãn (chủ dự án dặn 09/12/2026): nhãn theo nơi lưu; thao tác của người dùng không bao giờ ghi đè hay xoá skill
    /// <c>Default</c> và <c>Admin</c> — sửa rồi lưu luôn tạo skill <c>You</c> mới, bản gốc tự tắt.
    /// </summary>
    public sealed class SkillLibrary
    {
        private readonly object _lock = new object();
        private readonly SkillFileStore _store;
        private readonly IAdminSkillSource _admin;
        private SkillSettings _settings = new SkillSettings();
        private IReadOnlyList<SkillEntry> _skills = Array.Empty<SkillEntry>();
        private IReadOnlyList<string> _loadProblems = Array.Empty<string>();

        public SkillLibrary(SkillFileStore store, IAdminSkillSource admin)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _admin = admin ?? throw new ArgumentNullException(nameof(admin));
            Reload();
        }

        /// <summary>Danh sách đổi (bật / tắt, thêm, xoá…). Có thể được gọi từ bất kỳ luồng nào.</summary>
        public event EventHandler? Changed;

        public SkillLocations Locations => _store.Locations;

        public SkillFileStore Store => _store;

        /// <summary>Mọi skill, thứ tự: Admin, You, Default; trong mỗi nhãn theo tên.</summary>
        public IReadOnlyList<SkillEntry> Skills
        {
            get
            {
                lock (_lock)
                {
                    return _skills;
                }
            }
        }

        /// <summary>Skill không nạp được ở lần nạp gần nhất (câu tiếng Việt, kèm tên thư mục).</summary>
        public IReadOnlyList<string> LoadProblems
        {
            get
            {
                lock (_lock)
                {
                    return _loadProblems;
                }
            }
        }

        public SkillOpenWith OpenWith
        {
            get
            {
                lock (_lock)
                {
                    return _settings.OpenWith;
                }
            }

            set
            {
                lock (_lock)
                {
                    _settings.OpenWith = value;
                    SaveSettings();
                }
            }
        }

        public SkillEntry? Find(SkillId id) => Skills.FirstOrDefault(s => s.Id == id);

        /// <summary>Skill đang bật, cho Claude.</summary>
        public IReadOnlyList<SkillEntry> EnabledSkills() => Skills.Where(s => s.Enabled).ToList();

        /// <summary>
        /// Tìm skill đang bật theo chữ Claude hay người dùng gửi: mã đầy đủ (<c>you/nha-pho</c>), hoặc tên trơn nếu chỉ một
        /// skill đang bật có tên đó. Chữ chỉ được so với danh sách có sẵn, không bao giờ dùng làm đường dẫn.
        /// </summary>
        public SkillEntry? FindEnabled(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string trimmed = text!.Trim().TrimStart('/');
            IReadOnlyList<SkillEntry> enabled = EnabledSkills();
            if (SkillId.TryParse(trimmed, out SkillId id))
            {
                return enabled.FirstOrDefault(s => s.Id == id);
            }

            List<SkillEntry> byName = enabled.Where(s => string.Equals(s.Name, trimmed, StringComparison.OrdinalIgnoreCase)).ToList();
            return byName.Count == 1 ? byName[0] : null;
        }

        /// <summary>Đọc lại ba thư mục và file cài đặt.</summary>
        public void Reload()
        {
            lock (_lock)
            {
                _settings = SkillSettings.Load(_store.Locations.SettingsFile);
                var problems = new List<string>();
                var documents = new List<(SkillLabel Label, SkillDocument Document)>();

                foreach (SkillDocument admin in SafeAdmin().Take(SkillLimits.MaxAdminSkills))
                {
                    documents.Add((SkillLabel.Admin, admin));
                }

                foreach (SkillDocument user in ReadFolder(_store.Locations.UserDirectory, SkillLimits.MaxUserSkills, problems))
                {
                    documents.Add((SkillLabel.You, user));
                }

                if (_store.Locations.DefaultDirectory != null)
                {
                    foreach (SkillDocument shipped in ReadFolder(_store.Locations.DefaultDirectory, SkillLimits.MaxDefaultSkills, problems))
                    {
                        documents.Add((SkillLabel.Default, shipped));
                    }
                }

                _loadProblems = problems;
                Rebuild(documents);
            }

            RaiseChanged();
        }

        /// <summary>Bật / tắt. Skill Admin phải được xem (bản hiện tại) trước khi bật.</summary>
        public void SetEnabled(SkillId id, bool enabled)
        {
            lock (_lock)
            {
                SkillEntry entry = Require(id);
                if (enabled && entry.Label == SkillLabel.Admin && entry.NeedsReview)
                {
                    throw new SkillException(SkillErrors.AdminNotReviewed);
                }

                _settings.Enabled[id.ToString()] = enabled;
                SaveSettings();
                RebuildFromCurrent();
            }

            RaiseChanged();
        }

        /// <summary>
        /// Skill Admin đã bị chủ dự án xoá khỏi máy (phần D): quên "đã xem" và "bật" của chúng, để nếu được gán lại thì người dùng
        /// phải xem lại trước khi bật (Đ9). Không nạp lại; người gọi nạp lại sau.
        /// </summary>
        public void ForgetAdmin(IEnumerable<string> names)
        {
            lock (_lock)
            {
                bool changed = false;
                foreach (string name in names ?? Array.Empty<string>())
                {
                    string key;
                    try
                    {
                        key = new SkillId(SkillLabel.Admin, name).ToString();
                    }
                    catch (Exception ex) when (ex is ArgumentException || ex is SkillException)
                    {
                        continue;
                    }

                    changed |= _settings.ReviewedAdmin.Remove(key);
                    changed |= _settings.Enabled.Remove(key);
                }

                if (changed)
                {
                    SaveSettings();
                }
            }
        }

        /// <summary>
        /// Quên "đã xem" và "bật" của mọi skill Admin KHÔNG có trong <paramref name="assigned"/> (danh sách có chữ ký của máy, kể cả
        /// skill Ẩn). Cần vì skill có thể bị xoá khỏi máy lúc kho chưa mở (lần hỏi máy chủ lúc khởi động Revit chạy trước khi mở
        /// khung chat), hay thư mục chỉ xoá được nửa chừng: khi đó không ai nhận tin "đã xoá", và nếu chủ dự án gán lại thì skill
        /// tự bật lại mà khách chưa xem lại (Đ9). Chỉ gọi khi có danh sách (máy Active); không có thông tin thì không gọi.
        /// Không nạp lại; người gọi nạp lại sau.
        /// </summary>
        public void ForgetAdminExcept(IEnumerable<string> assigned)
        {
            var keep = new HashSet<string>(assigned ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            lock (_lock)
            {
                List<string> stale = _settings.ReviewedAdmin.Keys.Concat(_settings.Enabled.Keys)
                    .Where(key => SkillId.TryParse(key, out SkillId id) && id.Label == SkillLabel.Admin && !keep.Contains(id.Name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                bool changed = false;
                foreach (string key in stale)
                {
                    changed |= _settings.ReviewedAdmin.Remove(key);
                    changed |= _settings.Enabled.Remove(key);
                }

                if (changed)
                {
                    SaveSettings();
                }
            }
        }

        /// <summary>Người dùng đã xem nội dung skill Admin (phiên bản hiện tại). Chưa bật: người dùng bấm Bật sau.</summary>
        public void MarkReviewed(SkillId id)
        {
            lock (_lock)
            {
                SkillEntry entry = Require(id);
                if (entry.Label != SkillLabel.Admin)
                {
                    return;
                }

                _settings.ReviewedAdmin[id.ToString()] = entry.Version;
                SaveSettings();
                RebuildFromCurrent();
            }

            RaiseChanged();
        }

        /// <summary>Tạo skill You mới (điền mẫu, thêm từ file, nháp của Claude). Skill thêm từ ngoài truyền <paramref name="enabled"/> = false.</summary>
        public SkillEntry CreateUserSkill(SkillDocument document, bool enabled)
        {
            SkillEntry created;
            lock (_lock)
            {
                document.EnsureValid();
                EnsureNameFree(document.Name, null);
                if (_skills.Count(s => s.Label == SkillLabel.You) >= SkillLimits.MaxUserSkills)
                {
                    throw new SkillException(SkillErrors.TooManyUserSkills);
                }

                _store.WriteUserSkill(document.Name, document.ToMarkdown());
                var id = new SkillId(SkillLabel.You, document.Name);
                _settings.Enabled[id.ToString()] = enabled;
                _settings.Origins.Remove(id.ToString());
                SaveSettings();
                ReloadUserLocked();
                created = Require(id);
            }

            RaiseChanged();
            return created;
        }

        /// <summary>
        /// Lưu bản sửa. Skill You: ghi đè (đổi tên được), giữ <see cref="SkillLimits.KeptPreviousVersions"/> bản trước để hoàn
        /// lại. Skill Default / Admin: KHÔNG ghi gì vào bản gốc; tạo skill You mới ghi nguồn gốc, bản gốc tự tắt.
        /// </summary>
        public SkillEntry Save(SkillId id, SkillDocument document)
        {
            SkillEntry saved;
            lock (_lock)
            {
                SkillEntry original = Require(id);
                document.EnsureValid();
                if (original.Label == SkillLabel.You)
                {
                    bool renamed = !string.Equals(original.Name, document.Name, StringComparison.Ordinal);
                    EnsureNameFree(document.Name, original.Name);
                    _store.WriteBackup(document.Name, original.Document.ToMarkdown());
                    _store.WriteUserSkill(document.Name, document.ToMarkdown());
                    var newId = new SkillId(SkillLabel.You, document.Name);
                    if (renamed)
                    {
                        _store.DeleteUserSkill(original.Name);
                        _store.DeleteBackup(original.Name);
                        _store.WriteBackup(document.Name, original.Document.ToMarkdown());
                        Move(_settings.Enabled, id.ToString(), newId.ToString());
                        Move(_settings.Origins, id.ToString(), newId.ToString());
                    }

                    SaveSettings();
                    ReloadUserLocked();
                    saved = Require(newId);
                }
                else
                {
                    EnsureNameFree(document.Name, null);
                    if (_skills.Count(s => s.Label == SkillLabel.You) >= SkillLimits.MaxUserSkills)
                    {
                        throw new SkillException(SkillErrors.TooManyUserSkills);
                    }

                    _store.WriteUserSkill(document.Name, document.ToMarkdown());
                    var newId = new SkillId(SkillLabel.You, document.Name);
                    _settings.Enabled[newId.ToString()] = true;
                    _settings.Origins[newId.ToString()] = new SkillOrigin(original.Id, original.Version);

                    // Bản gốc tự tắt để không có hai skill giống nhau cùng bật; người dùng bật lại được.
                    _settings.Enabled[original.Id.ToString()] = false;
                    SaveSettings();
                    ReloadUserLocked();
                    saved = Require(newId);
                }
            }

            RaiseChanged();
            return saved;
        }

        /// <summary>Bản trước của skill You (null nếu chưa có).</summary>
        public SkillDocument? PreviousVersion(SkillId id)
        {
            if (id.Label != SkillLabel.You)
            {
                return null;
            }

            string path = _store.Locations.BackupFile(id.Name);
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                ParsedSkill parsed = SkillDocument.Parse(SkillFileStore.ReadText(path, SkillLimits.MaxMarkdownFileBytes));
                return parsed.AllProblems.Count == 0 ? parsed.Document.WithName(id.Name) : null;
            }
            catch (SkillException)
            {
                return null;
            }
        }

        /// <summary>Hoàn lại bản trước của skill You (bản hiện tại thành bản trước, đổi chỗ cho nhau).</summary>
        public SkillEntry RestorePrevious(SkillId id)
        {
            SkillDocument? previous = PreviousVersion(id) ?? throw new SkillException(SkillErrors.NoPreviousVersion);
            return Save(id, previous);
        }

        /// <summary>Xoá skill You (cả bản trước). Skill Default / Admin không xoá được.</summary>
        public void Delete(SkillId id)
        {
            lock (_lock)
            {
                SkillEntry entry = Require(id);
                if (!entry.IsUserOwned)
                {
                    throw new SkillException(SkillErrors.NotUserSkill);
                }

                _store.DeleteUserSkill(entry.Name);
                _store.DeleteBackup(entry.Name);
                _settings.Enabled.Remove(id.ToString());
                _settings.Origins.Remove(id.ToString());
                SaveSettings();
                ReloadUserLocked();
            }

            RaiseChanged();
        }

        /// <summary>Tên skill You đã dùng chưa.</summary>
        public bool IsUserNameTaken(string name) =>
            Skills.Any(s => s.Label == SkillLabel.You && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        // ---------------- nội bộ ----------------

        private IReadOnlyList<SkillDocument> SafeAdmin()
        {
            try
            {
                // Nguồn trả hai skill cùng tên thì chỉ lấy skill đầu (mã admin/<tên> phải duy nhất, không thì danh sách hỏng cả).
                return (_admin.Load() ?? Array.Empty<SkillDocument>())
                    .Where(d => d != null && d.Problems().Count == 0)
                    .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList();
            }
            catch (Exception)
            {
                return Array.Empty<SkillDocument>();
            }
        }

        private static List<SkillDocument> ReadFolder(string folder, int max, List<string> problems)
        {
            var result = new List<SkillDocument>();
            if (!Directory.Exists(folder))
            {
                return result;
            }

            string[] children;
            try
            {
                children = Directory.GetDirectories(folder);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                problems.Add(SkillErrors.ReadFailed(ex.Message));
                return result;
            }

            foreach (string child in children.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(child);
                string path = Path.Combine(child, SkillLocations.SkillFileName);
                if (!File.Exists(path))
                {
                    continue;
                }

                if (result.Count >= max)
                {
                    problems.Add(name + ": " + SkillErrors.TooManyUserSkills);
                    break;
                }

                if (SkillNames.Check(name) is string bad)
                {
                    problems.Add(name + ": " + bad);
                    continue;
                }

                if (SkillFileStore.PassesThroughLink(folder, path))
                {
                    // Lối tắt trong thư mục skill (vd trỏ sang .claude hay thư mục khác): không đọc qua nó.
                    problems.Add(name + ": " + SkillErrors.ReadFailed(SkillErrors.LinkedPath));
                    continue;
                }

                try
                {
                    ParsedSkill parsed = SkillDocument.Parse(SkillFileStore.ReadText(path, SkillLimits.MaxMarkdownFileBytes));

                    // Tên lấy theo thư mục (nơi lưu), không theo chữ trong file.
                    SkillDocument document = parsed.Document.WithName(name);
                    var all = parsed.Problems.Concat(document.Problems()).ToList();
                    if (all.Count > 0)
                    {
                        problems.Add(name + ": " + string.Join(" ", all));
                        continue;
                    }

                    result.Add(document);
                }
                catch (SkillException ex)
                {
                    problems.Add(name + ": " + ex.Message);
                }
            }

            return result;
        }

        private void ReloadUserLocked()
        {
            var problems = new List<string>();
            var documents = _skills.Where(s => s.Label != SkillLabel.You).Select(s => (s.Label, s.Document)).ToList();
            documents.AddRange(ReadFolder(_store.Locations.UserDirectory, SkillLimits.MaxUserSkills, problems).Select(d => (SkillLabel.You, d)));
            _loadProblems = problems;
            Rebuild(documents);
        }

        private void RebuildFromCurrent() => Rebuild(_skills.Select(s => (s.Label, s.Document)).ToList());

        private void Rebuild(List<(SkillLabel Label, SkillDocument Document)> documents)
        {
            var versions = documents.ToDictionary(d => new SkillId(d.Label, d.Document.Name).ToString(), d => d.Document.Version, StringComparer.OrdinalIgnoreCase);
            var entries = new List<SkillEntry>();
            foreach ((SkillLabel label, SkillDocument document) in documents)
            {
                var id = new SkillId(label, document.Name);
                string key = id.ToString();
                bool needsReview = label == SkillLabel.Admin
                    && !(_settings.ReviewedAdmin.TryGetValue(key, out string? reviewed) && string.Equals(reviewed, document.Version, StringComparison.OrdinalIgnoreCase));
                bool enabled;
                if (_settings.Enabled.TryGetValue(key, out bool stored))
                {
                    enabled = stored;
                }
                else
                {
                    // Mặc định: skill mẫu bật; skill You lạ (ai đó tự chép vào thư mục) và skill Admin tắt.
                    enabled = label == SkillLabel.Default;
                }

                if (needsReview)
                {
                    enabled = false;
                }

                SkillOrigin? origin = label == SkillLabel.You && _settings.Origins.TryGetValue(key, out SkillOrigin? o) ? o : null;
                bool newer = origin != null && versions.TryGetValue(origin.Source.ToString(), out string? current)
                    && !string.Equals(current, origin.Version, StringComparison.OrdinalIgnoreCase);
                entries.Add(new SkillEntry(label, document, enabled, needsReview, origin, newer));
            }

            _skills = entries
                .OrderBy(e => e.Label == SkillLabel.Admin ? 0 : e.Label == SkillLabel.You ? 1 : 2)
                .ThenBy(e => e.Name, StringComparer.Ordinal)
                .ToList();
        }

        private SkillEntry Require(SkillId id) => _skills.FirstOrDefault(s => s.Id == id) ?? throw new SkillException(SkillErrors.SkillNotFound);

        private void EnsureNameFree(string name, string? except)
        {
            bool taken = _skills.Any(s => s.Label == SkillLabel.You
                && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(s.Name, except, StringComparison.OrdinalIgnoreCase));
            if (taken || (except == null && File.Exists(_store.Locations.UserSkillFile(name))))
            {
                throw new SkillException(SkillErrors.NameTaken(name));
            }
        }

        private void SaveSettings() => _store.WriteSettings(_settings.ToJson());

        private static void Move<T>(Dictionary<string, T> map, string from, string to)
        {
            if (map.TryGetValue(from, out T value))
            {
                map.Remove(from);
                map[to] = value;
            }
        }

        private void RaiseChanged()
        {
            try
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception)
            {
                // Người nghe lỗi không được làm hỏng thao tác đã xong.
            }
        }
    }
}
