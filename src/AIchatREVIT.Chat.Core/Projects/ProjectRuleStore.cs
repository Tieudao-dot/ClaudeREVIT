using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Tình trạng bản quy tắc trong thư mục dự án so với bản trong add-in.</summary>
    public enum RuleFolderState
    {
        /// <summary>Hai bản giống nhau (không tính kiểu xuống dòng).</summary>
        InSync,

        /// <summary>Thư mục chưa có file.</summary>
        Missing,

        /// <summary>File trong thư mục là bản cũ do add-in ghi, chưa ai sửa (lần lưu trước không ghi được vào thư mục).</summary>
        Stale,

        /// <summary>File trong thư mục đã bị sửa từ bên ngoài: chờ khách chọn, add-in không ghi đè.</summary>
        Changed,

        /// <summary>Thư mục mất, ổ mạng rớt, chỉ đọc hay không trả lời kịp.</summary>
        Unavailable,

        /// <summary>Thư mục dự án, thư mục con AIchatREVIT hay file là lối tắt: không đọc, không ghi.</summary>
        Unsafe,

        /// <summary>Trong OneDrive / ổ đồng bộ đám mây: không đọc, không ghi.</summary>
        CloudSynced,

        /// <summary>
        /// Bản trong dữ liệu add-in mất hoặc hỏng: quy tắc này không áp dụng. <see cref="RuleSyncStatus.FolderText"/> khác null thì
        /// lấy lại được bằng <see cref="ProjectRuleStore.Resolve"/> (<see cref="RuleSide.Folder"/>).
        /// </summary>
        AddinDamaged,
    }

    /// <summary>Quy tắc đang áp dụng, và tên các quy tắc đang bật bị bỏ ra vì bản trong add-in mất hoặc hỏng.</summary>
    public sealed class EffectiveRuleSet : IReadOnlyList<(string Name, string Text)>
    {
        private readonly List<(string Name, string Text)> _rules;

        internal EffectiveRuleSet(List<(string Name, string Text)> rules, List<string> damaged)
        {
            _rules = rules;
            Damaged = damaged;
        }

        public IReadOnlyList<string> Damaged { get; }

        public int Count => _rules.Count;

        public (string Name, string Text) this[int index] => _rules[index];

        public IEnumerator<(string Name, string Text)> GetEnumerator() => _rules.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public sealed class RuleSaveResult
    {
        internal RuleSaveResult(RuleInfo rule, string hash, RuleFolderState folder)
        {
            Rule = rule;
            Hash = hash;
            Folder = folder;
        }

        public RuleInfo Rule { get; }

        /// <summary>Mã nội dung vừa lưu trong add-in; đưa lại khi lưu tiếp để không đè lên lần lưu của phiên Revit khác.</summary>
        public string Hash { get; }

        /// <summary><see cref="RuleFolderState.InSync"/>: đã ghi cả hai bản. Khác đi: bản trong add-in đã lưu, bản kia chưa.</summary>
        public RuleFolderState Folder { get; }
    }

    public sealed class RuleSyncStatus
    {
        internal RuleSyncStatus(RuleInfo rule, RuleFolderState state, string? folderText, string? folderHash)
        {
            Rule = rule;
            State = state;
            FolderText = folderText;
            FolderHash = folderHash;
        }

        public RuleInfo Rule { get; }

        public RuleFolderState State { get; }

        /// <summary>Chữ của file trong thư mục khi khác bản add-in; null nếu quá lớn hoặc không phải UTF-8 / UTF-16.</summary>
        public string? FolderText { get; }

        /// <summary>
        /// Mã bản trong add-in lúc kiểm (null: bản đó mất hoặc hỏng); đưa vào <see cref="ProjectRuleStore.Resolve"/> cùng
        /// <see cref="FolderHash"/>, để bản phiên Revit khác vừa lưu không bị thay.
        /// </summary>
        public string? AddinHash { get; internal set; }

        /// <summary>Mã của file khách vừa được xem; đưa vào <see cref="ProjectRuleStore.Resolve"/>.</summary>
        public string? FolderHash { get; }

        /// <summary>Lần kiểm này vừa ghi lại bản cũ trong thư mục (báo khách một dòng).</summary>
        public bool Updated { get; internal set; }
    }

    /// <summary>Một file quy tắc có sẵn trong thư mục con AIchatREVIT mà dự án chưa có.</summary>
    public sealed class ImportCandidate
    {
        internal ImportCandidate(string name, string? text, string? hash, ProjectError? problem)
        {
            Name = name;
            Text = text;
            Hash = hash;
            Problem = problem;
        }

        public string Name { get; }

        /// <summary>Nội dung để khách xem trước; null khi không đọc được.</summary>
        public string? Text { get; }

        internal string? Hash { get; }

        /// <summary>Vì sao không nhập được (<see cref="ProjectError.RuleTooLong"/>, <see cref="ProjectError.RuleDamaged"/>, <see cref="ProjectError.NameInvalid"/>); null là nhập được.</summary>
        public ProjectError? Problem { get; }
    }

    public sealed class ImportListing
    {
        internal ImportListing(RuleFolderState? problem, IReadOnlyList<ImportCandidate> candidates)
        {
            Problem = problem;
            Candidates = candidates;
        }

        /// <summary><see cref="RuleFolderState.Unavailable"/>, <see cref="RuleFolderState.Unsafe"/> hay <see cref="RuleFolderState.CloudSynced"/>; null là đọc được.</summary>
        public RuleFolderState? Problem { get; }

        public IReadOnlyList<ImportCandidate> Candidates { get; }
    }

    public enum RuleSide
    {
        Addin,
        Folder,
    }

    /// <summary>
    /// Quy tắc dự án: mỗi file một chủ đề, lưu hai bản: trong dữ liệu add-in (bản được dùng) và
    /// <c>&lt;thư mục dự án&gt;\AIchatREVIT\&lt;tên&gt;.md</c>. Trong thư mục của khách chỉ ghi đúng thư mục con đó, và không bao
    /// giờ tự ghi đè file đã bị người khác sửa.
    /// </summary>
    public sealed class ProjectRuleStore
    {
        public const string FolderName = "AIchatREVIT";
        private const string Extension = ".md";
        private const int MaxFolderFileBytes = (ProjectLimits.MaxRuleChars * 4) + 4;

        private static readonly char[] BadNameChars = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        private readonly ProjectStore _projects;

        public ProjectRuleStore(ProjectStore projects)
        {
            _projects = projects ?? throw new ArgumentNullException(nameof(projects));
        }

        /// <summary>Tên quy tắc cũng là tên file trên Windows.</summary>
        public static bool IsValidName(string? name) =>
            !string.IsNullOrEmpty(name) && name!.Trim() == name && !name.EndsWith(".", StringComparison.Ordinal)
            && name.Length + Extension.Length <= 255 // giới hạn tên file của Windows
            && name.IndexOfAny(BadNameChars) < 0 && !name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
            && !SafePaths.IsReservedDeviceName(name) && !ProjectScanner.HasLoneSurrogate(name);

        public static string Normalize(string? text) => (text ?? string.Empty).TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');

        internal static string Hash(string normalized) => ProjectIdentity.Code(ProjectIdentityKind.File, normalized);

        public (string Text, string Hash) Read(string projectId, string ruleId)
        {
            ProjectInfo project = _projects.Get(projectId);
            string text = ReadAddin(project, Find(project, ruleId));
            return (text, Hash(text));
        }

        public RuleSaveResult Create(string projectId, string name, string content, CancellationToken token = default)
        {
            string clean = (name ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
            if (!IsValidName(clean))
            {
                throw new ProjectException(clean.Length == 0 ? ProjectError.NameEmpty : ProjectError.NameInvalid);
            }

            string text = Checked(content);
            RuleInfo created = _projects.Mutate(projects =>
            {
                ProjectInfo project = ProjectStore.Find(projects, projectId);
                if (project.RuleList.Count >= ProjectLimits.MaxRuleFiles)
                {
                    throw new ProjectException(ProjectError.TooManyRules);
                }

                if (project.RuleList.Any(r => string.Equals(r.Name, clean, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ProjectException(ProjectError.NameTaken);
                }

                var rule = new RuleInfo(ProjectStore.NewId(), clean);
                WriteAddin(project, rule, text);
                project.RuleList.Add(rule);
                return rule;
            });
            return SyncFolder(projectId, created, text, null, token);
        }

        /// <param name="expectedHash">Mã nội dung lúc khách mở để sửa; khác bản đang lưu thì báo <see cref="ProjectError.RuleChanged"/>.</param>
        public RuleSaveResult Save(string projectId, string ruleId, string content, string? expectedHash = null, CancellationToken token = default)
        {
            string text = Checked(content);
            string previous;
            RuleInfo rule;
            using (_projects.Lock())
            {
                ProjectInfo project = _projects.Get(projectId);
                rule = Find(project, ruleId);
                previous = ReadAddin(project, rule);
                if (expectedHash != null && Hash(previous) != expectedHash)
                {
                    throw new ProjectException(ProjectError.RuleChanged);
                }

                WriteAddin(project, rule, text);
            }

            return SyncFolder(projectId, rule, text, previous, token);
        }

        /// <summary>
        /// Đưa bản trong add-in vào thư mục dự án, KHÔNG giữ khoá kho lúc chờ ổ đĩa. Ghi bản đang lưu lúc ghi (không phải bản lúc
        /// gọi): phiên Revit khác vừa lưu tiếp thì thư mục vẫn nhận bản mới nhất, không bị bản cũ hơn đè.
        /// </summary>
        private RuleSaveResult SyncFolder(string projectId, RuleInfo saved, string text, string? previous, CancellationToken token)
        {
            try
            {
                return InFolder(
                    projectId,
                    cancel =>
                    {
                        Snapshot? now = TakeSnapshot(projectId, saved.Id);
                        if (now?.Text == null)
                        {
                            return new RuleSaveResult(saved, Hash(text), RuleFolderState.Unavailable);
                        }

                        RuleFolderState state = WriteFolder(now.Project, now.Rule, now.Text, previous, null, cancel);
                        if (state == RuleFolderState.InSync)
                        {
                            Record(projectId, now.Rule, Hash(now.Text));
                        }

                        return new RuleSaveResult(now.Rule, Hash(text), state);
                    },
                    token);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex) || ex is OperationCanceledException || ex is ProjectException)
            {
                // Bản trong add-in đã lưu: chỉ báo bản trong thư mục chưa ghi được.
                return new RuleSaveResult(saved, Hash(text), RuleFolderState.Unavailable);
            }
        }

        /// <summary>Việc với thư mục dự án: có hạn chờ, dưới khoá thư mục của dự án.</summary>
        private T InFolder<T>(string projectId, Func<CancellationToken, T> work, CancellationToken token) =>
            FolderAccess.Run(
                cancel =>
                {
                    using (_projects.LockFolder(projectId, cancel))
                    {
                        return work(cancel);
                    }
                },
                _projects.FolderTimeout,
                token);

        private sealed class Snapshot
        {
            public ProjectInfo Project = null!;
            public RuleInfo Rule = null!;

            /// <summary>Bản trong add-in; null nếu mất, hỏng hay không đọc được.</summary>
            public string? Text;
            public ProjectException? Problem;
        }

        /// <summary>Đọc nhanh dưới khoá kho; null nếu quy tắc (hay dự án) không còn.</summary>
        private Snapshot? TakeSnapshot(string projectId, string ruleId)
        {
            using (_projects.Lock())
            {
                ProjectInfo? project = _projects.Load().FirstOrDefault(p => p.Id == projectId);
                RuleInfo? rule = project?.RuleList.FirstOrDefault(r => r.Id == ruleId);
                if (rule == null)
                {
                    return null;
                }

                var snapshot = new Snapshot { Project = project!, Rule = rule };
                snapshot.Text = TryReadAddin(project!, rule, out snapshot.Problem);
                return snapshot;
            }
        }

        private string? TryReadAddin(ProjectInfo project, RuleInfo rule, out ProjectException? problem)
        {
            try
            {
                problem = null;
                return ReadAddin(project, rule);
            }
            catch (ProjectException ex)
            {
                problem = ex;
                return null;
            }
        }

        /// <summary>Ghi nhớ nội dung vừa có trong thư mục. Không ghi được thì lần kiểm sau coi là "đã đổi" và hỏi khách: không mất chữ.</summary>
        private void Record(string projectId, RuleInfo rule, string hash)
        {
            rule.FolderHash = hash;
            try
            {
                _projects.Update(projects =>
                {
                    RuleInfo? stored = projects.FirstOrDefault(p => p.Id == projectId)?.RuleList.FirstOrDefault(r => r.Id == rule.Id);
                    if (stored == null || stored.FolderHash == hash)
                    {
                        return false;
                    }

                    stored.FolderHash = hash;
                    return true;
                });
            }
            catch (ProjectException)
            {
            }
        }

        public void SetEnabled(string projectId, string ruleId, bool enabled) => _projects.Mutate(projects =>
        {
            RuleInfo rule = Find(ProjectStore.Find(projects, projectId), ruleId);
            rule.Enabled = enabled;
            return rule;
        });

        /// <summary>
        /// So hai bản của mọi quy tắc. Tự ghi (<see cref="RuleSyncStatus.Updated"/>) khi chắc không đè lên gì của ai: bản trong thư
        /// mục đúng là bản add-in ghi lần cuối (lần lưu sau không ghi được), hoặc chưa từng ghi được và thư mục chưa có file đó.
        /// Đã có người sửa thì chỉ trả trạng thái lệch; đã ghi được mà nay mất file thì chỉ báo <see cref="RuleFolderState.Missing"/>.
        /// </summary>
        public IReadOnlyList<RuleSyncStatus> Check(string projectId, CancellationToken token = default)
        {
            ProjectInfo project = _projects.Get(projectId);
            var statuses = new List<RuleSyncStatus>();

            // Thư mục treo hay không vào được thì thôi các file sau: chúng cùng một thư mục (chủ dự án chốt 22/12/2026).
            bool stop = false;
            foreach (RuleInfo rule in project.RuleList)
            {
                token.ThrowIfCancellationRequested();
                if (!stop)
                {
                    try
                    {
                        (RuleSyncStatus? status, bool gone) = InFolder(projectId, cancel => CheckOne(projectId, rule.Id, cancel), token);
                        stop = gone;
                        if (status != null)
                        {
                            statuses.Add(status);
                        }

                        continue;
                    }
                    catch (TimeoutException)
                    {
                        stop = true;
                    }
                    catch (Exception ex) when (FolderAccess.IsDiskError(ex))
                    {
                        // Riêng file này: báo bên dưới.
                    }
                }

                string? addin = TryReadAddin(project, rule, out _);
                statuses.Add(new RuleSyncStatus(rule, addin == null ? RuleFolderState.AddinDamaged : RuleFolderState.Unavailable, null, null)
                {
                    AddinHash = addin == null ? null : Hash(addin),
                });
            }

            return statuses;
        }

        /// <summary>Kiểm một quy tắc, chạy dưới khoá thư mục. Gone: không thấy cả thư mục dự án.</summary>
        private (RuleSyncStatus?, bool Gone) CheckOne(string projectId, string ruleId, CancellationToken token)
        {
            Snapshot? now = TakeSnapshot(projectId, ruleId);
            if (now == null)
            {
                return (null, false);
            }

            ProjectInfo project = now.Project;
            RuleInfo rule = now.Rule;
            string? text = now.Text;
            FolderFile? file = null;
            try
            {
                file = ReadFolder(project.Folder, FolderPath(project, rule), token);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
            }

            bool gone = file?.RootMissing == true;
            if (text == null)
            {
                return (new RuleSyncStatus(rule, RuleFolderState.AddinDamaged, file?.Text, file?.Hash), gone);
            }

            if (file == null)
            {
                return (new RuleSyncStatus(rule, RuleFolderState.Unavailable, null, null) { AddinHash = Hash(text) }, false);
            }

            var status = new RuleSyncStatus(rule, StateOf(file, rule, text), file.Text == text ? null : file.Text, file.Hash) { AddinHash = Hash(text) };
            if (status.State == RuleFolderState.InSync)
            {
                Record(projectId, rule, Hash(text));
            }
            else if (NeedsWrite(status) && WriteFolder(project, rule, text, null, null, token) == RuleFolderState.InSync)
            {
                Record(projectId, rule, Hash(text));
                return (new RuleSyncStatus(rule, RuleFolderState.InSync, null, Hash(text)) { Updated = true, AddinHash = Hash(text) }, false);
            }

            return (status, gone);
        }

        private static bool NeedsWrite(RuleSyncStatus status) =>
            status.State == RuleFolderState.Stale || (status.State == RuleFolderState.Missing && status.Rule.FolderHash == null);

        /// <summary>Xoá một quy tắc: chỉ bản trong dữ liệu add-in; file trong thư mục dự án giữ nguyên. Hỏi khách trước khi gọi (TM4).</summary>
        public void Delete(string projectId, string ruleId)
        {
            _projects.Mutate(projects =>
            {
                ProjectInfo project = ProjectStore.Find(projects, projectId);
                return project.RuleList.Remove(Find(project, ruleId));
            });

            // Danh sách đã ghi; file còn sót (đang bị giữ) không hiện ra ở đâu nữa.
            string path = _projects.Locations.RuleFile(projectId, ruleId);
            foreach (string file in new[] { path, path + ".bak" })
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }
            }
        }

        /// <summary>Cách mở file trong thư mục khách; test chen hành động qua đây.</summary>
        internal GuardedFiles Files { get; } = new GuardedFiles();

        /// <summary>
        /// File <c>.md</c> có sẵn trong <c>&lt;thư mục dự án&gt;\AIchatREVIT\</c> mà dự án chưa có, để khách xem trước khi chọn
        /// nhập. Chỉ đọc. Gọi lúc vừa tạo dự án.
        /// </summary>
        public ImportListing FindImportable(string projectId, CancellationToken token = default)
        {
            ProjectInfo project = _projects.Get(projectId);
            try
            {
                return FolderAccess.Run(cancel => ScanRules(project, cancel), ProjectLimits.ListTimeout, token);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return new ImportListing(RuleFolderState.Unavailable, new ImportCandidate[0]);
            }
        }

        /// <summary>
        /// Nhập các file khách đã chọn, cả lượt hoặc không gì: quá 10 file, quá 40 000 ký tự hay file đã đổi từ lúc xem thì không
        /// nhập. File trong thư mục giữ nguyên.
        /// </summary>
        public IReadOnlyList<RuleInfo> Import(string projectId, IReadOnlyList<ImportCandidate> chosen, CancellationToken token = default)
        {
            if (chosen == null)
            {
                throw new ArgumentNullException(nameof(chosen));
            }

            // Đọc file trong thư mục trước khi lấy khoá kho: ổ mạng chậm không được làm phiên Revit khác chờ.
            ProjectInfo snapshot = _projects.Get(projectId);
            CheckRoom(snapshot, chosen.Count);
            var ready = new List<(RuleInfo Rule, string Text)>();
            foreach (ImportCandidate candidate in chosen)
            {
                if (candidate.Problem != null)
                {
                    throw new ProjectException(candidate.Problem.Value);
                }

                var rule = new RuleInfo(ProjectStore.NewId(), candidate.Name);
                CheckName(snapshot.RuleList.Concat(ready.Select(r => r.Rule)), rule.Name);

                FolderFile file;
                try
                {
                    file = FolderAccess.Run(cancel => ReadFolder(snapshot.Folder, FolderPath(snapshot, rule), cancel), _projects.FolderTimeout, token);
                }
                catch (Exception ex) when (FolderAccess.IsDiskError(ex))
                {
                    throw new ProjectException(ProjectError.FolderUnavailable, ex);
                }

                if (file.Problem != null || file.Text == null || file.Hash != candidate.Hash)
                {
                    throw new ProjectException(ProjectError.RuleChanged);
                }

                string text = Checked(file.Text);
                rule.FolderHash = Hash(text);
                ready.Add((rule, text));
            }

            return _projects.Mutate(projects =>
            {
                ProjectInfo project = ProjectStore.Find(projects, projectId);
                CheckRoom(project, ready.Count);
                foreach ((RuleInfo rule, string _) in ready)
                {
                    CheckName(project.RuleList, rule.Name);
                }

                foreach ((RuleInfo rule, string text) in ready)
                {
                    WriteAddin(project, rule, text);
                    project.RuleList.Add(rule);
                }

                return ready.Select(r => r.Rule).ToList();
            });
        }

        private static void CheckRoom(ProjectInfo project, int adding)
        {
            if (project.RuleList.Count + adding > ProjectLimits.MaxRuleFiles)
            {
                throw new ProjectException(ProjectError.TooManyRules);
            }
        }

        private static void CheckName(IEnumerable<RuleInfo> rules, string name)
        {
            if (rules.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ProjectException(ProjectError.NameTaken);
            }
        }

        private ImportListing ScanRules(ProjectInfo project, CancellationToken token)
        {
            var none = new ImportCandidate[0];
            string sub = Path.Combine(project.Folder, FolderName);
            if (_projects.Cloud.IsCloud(sub))
            {
                return new ImportListing(RuleFolderState.CloudSynced, none);
            }

            if (!Directory.Exists(project.Folder))
            {
                return new ImportListing(RuleFolderState.Unavailable, none);
            }

            if (!Files.LinkFree(project.Folder, sub, token))
            {
                return new ImportListing(RuleFolderState.Unsafe, none);
            }

            CloudFolders.Place place = _projects.Cloud.Locate(project.Folder, FolderName, out string realRoot);
            if (place != CloudFolders.Place.Ok)
            {
                return new ImportListing(place == CloudFolders.Place.Cloud ? RuleFolderState.CloudSynced : RuleFolderState.Unavailable, none);
            }

            if (!Directory.Exists(sub))
            {
                return new ImportListing(File.Exists(sub) ? RuleFolderState.Unavailable : (RuleFolderState?)null, none);
            }

            Func<FileSystemInfo, bool> isCloud = _projects.Cloud.EntryCheck(project.Folder, realRoot);
            var candidates = new List<ImportCandidate>();
            foreach (FileInfo info in new DirectoryInfo(sub).EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                // "~$…": file tạm Word tạo khi đang mở một file quy tắc (chủ dự án chốt 22/12/2026: bỏ khỏi danh sách).
                if (!string.Equals(info.Extension, Extension, StringComparison.OrdinalIgnoreCase) || info.Name.StartsWith("~$", StringComparison.Ordinal)
                    || FolderAccess.IsLink(info) || isCloud(info))
                {
                    continue;
                }

                string name = info.Name.Substring(0, info.Name.Length - info.Extension.Length);
                if (project.RuleList.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                // Đường ghi sau này là "<tên>.md": đuôi khác kiểu chữ hay tên không hợp lệ thì không nhập được.
                if (!IsValidName(name) || name != name.Normalize(NormalizationForm.FormC) || info.Extension != Extension)
                {
                    candidates.Add(new ImportCandidate(ProjectScanner.Display(name), null, null, ProjectError.NameInvalid));
                    continue;
                }

                FolderFile file = ReadFolder(project.Folder, info.FullName, token);
                ProjectError? problem = file.Text == null ? (file.TooLarge ? ProjectError.RuleTooLong : ProjectError.RuleDamaged)
                    : file.Text.Length > ProjectLimits.MaxRuleChars ? ProjectError.RuleTooLong
                    : (ProjectError?)null;
                candidates.Add(new ImportCandidate(name, file.Text, file.Hash, problem));
                if (candidates.Count >= ProjectLimits.MaxListedFiles)
                {
                    break;
                }
            }

            return new ImportListing(null, candidates);
        }

        /// <summary>
        /// Khách chọn lấy bản nào. <paramref name="seenFolderHash"/> và <paramref name="seenAddinHash"/> là
        /// <see cref="RuleSyncStatus.FolderHash"/> / <see cref="RuleSyncStatus.AddinHash"/> của thẻ khách đã xem: một trong hai bản
        /// đổi tiếp từ lúc đó (vd phiên Revit khác vừa lưu) thì không ghi gì và báo <see cref="ProjectError.RuleChanged"/>, để hiện
        /// lại thẻ với bản mới nhất (chủ dự án chốt 22/12/2026).
        /// </summary>
        public RuleSaveResult Resolve(string projectId, string ruleId, RuleSide side, string? seenFolderHash, string? seenAddinHash, CancellationToken token = default) =>
            Resolve(projectId, ruleId, side, seenFolderHash, true, seenAddinHash, token);

        /// <summary>Không so bản trong add-in với thẻ: chỉ cho test của TM1; giao diện phải dùng hàm nhận đủ hai mã.</summary>
        internal RuleSaveResult Resolve(string projectId, string ruleId, RuleSide side, string? seenFolderHash, CancellationToken token = default) =>
            Resolve(projectId, ruleId, side, seenFolderHash, false, null, token);

        private RuleSaveResult Resolve(string projectId, string ruleId, RuleSide side, string? seenFolderHash, bool checkAddin, string? seenAddinHash, CancellationToken token)
        {
            try
            {
                return InFolder(projectId, cancel => ResolveInFolder(projectId, ruleId, side, seenFolderHash, checkAddin, seenAddinHash, cancel), token);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                ProjectInfo project = _projects.Get(projectId);
                RuleInfo rule = Find(project, ruleId);
                string? text = TryReadAddin(project, rule, out _);
                return new RuleSaveResult(rule, text == null ? string.Empty : Hash(text), RuleFolderState.Unavailable);
            }
        }

        private RuleSaveResult ResolveInFolder(string projectId, string ruleId, RuleSide side, string? seenFolderHash, bool checkAddin, string? seenAddinHash, CancellationToken token)
        {
            Snapshot now = TakeSnapshot(projectId, ruleId) ?? Missing(projectId, ruleId);
            ProjectInfo project = now.Project;
            RuleInfo rule = now.Rule;
            string? text = now.Text;

            // Chỉ bản mất / hỏng mới được thay bằng bản trong thư mục; không đọc được (đang bị giữ) thì không đè.
            if (now.Problem != null && now.Problem.Error != ProjectError.RuleDamaged)
            {
                throw now.Problem;
            }

            string hash = text == null ? string.Empty : Hash(text);
            if (checkAddin && (text == null ? null : hash) != seenAddinHash)
            {
                throw new ProjectException(ProjectError.RuleChanged);
            }

            FolderFile file = ReadFolder(project.Folder, FolderPath(project, rule), token);
            if (file.Problem != null)
            {
                return new RuleSaveResult(rule, hash, file.Problem.Value);
            }

            if (file.Hash != seenFolderHash)
            {
                throw new ProjectException(ProjectError.RuleChanged);
            }

            if (side == RuleSide.Addin)
            {
                if (text == null)
                {
                    throw new ProjectException(ProjectError.RuleDamaged);
                }

                RuleFolderState state = WriteFolder(project, rule, text, null, seenFolderHash, token);
                if (state == RuleFolderState.InSync)
                {
                    Record(projectId, rule, hash);
                }

                return new RuleSaveResult(rule, hash, state);
            }

            if (text != null && file.Text == text)
            {
                Record(projectId, rule, hash);
                return new RuleSaveResult(rule, hash, RuleFolderState.InSync);
            }

            if (!file.Exists || file.Text == null)
            {
                throw new ProjectException(!file.Exists && text != null ? ProjectError.RuleChanged : ProjectError.RuleDamaged);
            }

            string taken = Checked(file.Text);
            token.ThrowIfCancellationRequested();
            _projects.Mutate(projects =>
            {
                ProjectInfo current = ProjectStore.Find(projects, projectId);
                RuleInfo stored = Find(current, ruleId);

                // Phiên Revit khác vừa lưu bản mới trong lúc đọc thư mục: không đè, để khách xem lại.
                if (TryReadAddin(current, stored, out _) != text)
                {
                    throw new ProjectException(ProjectError.RuleChanged);
                }

                // Bản đang hỏng không được thay bản .bak tốt trước đó.
                WriteAddin(current, stored, taken, keepBackup: text != null);
                stored.FolderHash = Hash(taken);
                rule.FolderHash = stored.FolderHash;
                return stored;
            });
            return new RuleSaveResult(rule, Hash(taken), RuleFolderState.InSync);
        }

        private Snapshot Missing(string projectId, string ruleId)
        {
            Find(_projects.Get(projectId), ruleId);
            throw new ProjectException(ProjectError.RuleNotFound);
        }

        /// <summary>
        /// Quy tắc áp dụng cho file Revit đang mở: các file đang bật (bản trong add-in) của dự án chứa file đó, khi công tắc bật.
        /// </summary>
        public EffectiveRuleSet EffectiveRules(ProjectIdentity identity)
        {
            var rules = new List<(string Name, string Text)>();
            var damaged = new List<string>();
            ProjectInfo? project = _projects.FindByFile(identity);
            if (project != null && project.ApplyRules)
            {
                foreach (RuleInfo rule in project.RuleList.Where(r => r.Enabled))
                {
                    string? text = TryReadAddin(project, rule, out _);
                    if (text == null)
                    {
                        damaged.Add(rule.Name);
                    }
                    else
                    {
                        rules.Add((rule.Name, text));
                    }
                }
            }

            return new EffectiveRuleSet(rules, damaged);
        }

        private static RuleInfo Find(ProjectInfo project, string ruleId) =>
            project.RuleList.FirstOrDefault(r => r.Id == ruleId) ?? throw new ProjectException(ProjectError.RuleNotFound);

        private static string Checked(string content)
        {
            string text = Normalize(content);
            return text.Length > ProjectLimits.MaxRuleChars ? throw new ProjectException(ProjectError.RuleTooLong) : text;
        }

        private string ReadAddin(ProjectInfo project, RuleInfo rule)
        {
            try
            {
                string path = _projects.Locations.RuleFile(project.Id, rule.Id);
                byte[] bytes = FolderAccess.ReadSteadily(() =>
                    // Length ném FileNotFoundException khi không có file: được thử lại, vì phiên Revit khác có thể đang thay nó.
                    new FileInfo(path).Length > MaxFolderFileBytes ? throw new ProjectException(ProjectError.RuleDamaged) : File.ReadAllBytes(path));
                return Normalize(TextDecoding.Decode(bytes) ?? throw new ProjectException(ProjectError.RuleDamaged));
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                // Mất thật.
                throw new ProjectException(ProjectError.RuleDamaged, ex);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new ProjectException(ProjectError.StoreUnavailable, ex);
            }
        }

        private void WriteAddin(ProjectInfo project, RuleInfo rule, string text, bool keepBackup = true)
        {
            try
            {
                Directory.CreateDirectory(_projects.Locations.RulesDirectory(project.Id));
                string path = _projects.Locations.RuleFile(project.Id, rule.Id);
                FolderAccess.WriteAtomic(path, new UTF8Encoding(false).GetBytes(text), keepBackup ? path + ".bak" : null, CancellationToken.None);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                throw new ProjectException(ProjectError.StoreUnavailable, ex);
            }
        }

        private sealed class FolderFile
        {
            public RuleFolderState? Problem;
            public bool Exists;
            public bool TooLarge;
            public bool RootMissing;
            public string? Text;
            public string? Hash;
        }

        /// <summary>Đọc file trong thư mục khách (chạy trên luồng có hạn chờ).</summary>
        private FolderFile ReadFolder(string root, string path, CancellationToken token)
        {
            CloudFolders cloud = _projects.Cloud;
            if (cloud.IsCloud(path))
            {
                return new FolderFile { Problem = RuleFolderState.CloudSynced };
            }

            var directory = new DirectoryInfo(root);
            if (!directory.Exists)
            {
                return new FolderFile { Problem = RuleFolderState.Unavailable, RootMissing = true };
            }

            string sub = Path.GetDirectoryName(path)!;
            if (!Files.LinkFree(root, path, token) || FolderAccess.IsLink(directory))
            {
                return new FolderFile { Problem = RuleFolderState.Unsafe };
            }

            // Thư mục dự án nằm trong lối tắt: xét đồng bộ trên vị trí thật.
            CloudFolders.Place place = cloud.Locate(root, path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar), out _);
            if (place != CloudFolders.Place.Ok)
            {
                return new FolderFile { Problem = place == CloudFolders.Place.Cloud ? RuleFolderState.CloudSynced : RuleFolderState.Unavailable };
            }

            if (File.Exists(sub) || Directory.Exists(path))
            {
                return new FolderFile { Problem = RuleFolderState.Unavailable };
            }

            if (!Directory.Exists(sub))
            {
                return new FolderFile();
            }

            try
            {
                // Vắng, bị giữ hay nghi ngờ một khoảnh khắc (đang được lưu): thử lại cả vòng kiểm → mở → kiểm lại.
                return Files.Read(root, path, ReadFolderFile, token);
            }
            catch (UnsafePathException)
            {
                return new FolderFile { Problem = RuleFolderState.Unsafe };
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return new FolderFile();
            }
        }

        private static FolderFile ReadFolderFile(FileStream stream)
        {
            byte[]? bytes = TextDecoding.ReadUpTo(stream, MaxFolderFileBytes);
            if (bytes == null)
            {
                // Quá lớn để so: chắc chắn không phải bản add-in ghi.
                return new FolderFile { Exists = true, TooLarge = true, Hash = "size:" + stream.Length };
            }

            string? text = TextDecoding.Decode(bytes);
            string? normalized = text == null ? null : Normalize(text);
            return new FolderFile
            {
                Exists = true,
                Text = normalized,
                Hash = Hash(normalized ?? "bytes:" + BitConverter.ToString(bytes)),
            };
        }

        private static string FolderPath(ProjectInfo project, RuleInfo rule) => Path.Combine(project.Folder, FolderName, rule.Name + Extension);

        private static RuleFolderState StateOf(FolderFile file, RuleInfo rule, string addinText) =>
            file.Problem ?? (!file.Exists ? RuleFolderState.Missing
                : file.Text == addinText ? RuleFolderState.InSync
                : file.Hash == rule.FolderHash ? RuleFolderState.Stale
                : RuleFolderState.Changed);

        /// <summary>
        /// Ghi bản trong thư mục khi an toàn: chưa có file, file giống, file là bản add-in ghi lần trước, hoặc giống bản add-in
        /// ngay trước lần lưu này (<paramref name="previous"/>: không mất chữ nào).
        /// <paramref name="replaceHash"/>: khách đã xem và chọn ghi đè đúng nội dung đó. Gọi trong <see cref="InFolder{T}"/>.
        /// </summary>
        private RuleFolderState WriteFolder(ProjectInfo project, RuleInfo rule, string text, string? previous, string? replaceHash, CancellationToken token)
        {
            try
            {
                string path = FolderPath(project, rule);
                FolderFile file = ReadFolder(project.Folder, path, token);
                if (file.Problem != null)
                {
                    return file.Problem.Value;
                }

                if (file.Exists && file.Text != text && file.Hash != rule.FolderHash && (previous == null || file.Text != previous)
                    && (replaceHash == null || file.Hash != replaceHash))
                {
                    return RuleFolderState.Changed;
                }

                if (file.Text != text)
                {
                    token.ThrowIfCancellationRequested();

                    // Chỉ tạo thư mục con: thư mục dự án mất thì ReadFolder đã báo, không dựng lại.
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    if (!Files.LinkFree(project.Folder, path, token))
                    {
                        return RuleFolderState.Unsafe;
                    }

                    // Chữ chỉ được ghi vào file tạm đã kiểm là nằm trong thư mục dự án (kiểm trên chính file đang mở).
                    List<string> roots = RealPaths.RootForms(project.Folder);
                    Files.BeforeWrite?.Invoke();
                    FolderAccess.WriteAtomic(path, new UTF8Encoding(false).GetBytes(text), null, token,
                        temporary => Files.CheckInside(project.Folder, roots, temporary));
                }

                return RuleFolderState.InSync;
            }
            catch (UnsafePathException)
            {
                return RuleFolderState.Unsafe;
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return RuleFolderState.Unavailable;
            }
        }
    }
}
