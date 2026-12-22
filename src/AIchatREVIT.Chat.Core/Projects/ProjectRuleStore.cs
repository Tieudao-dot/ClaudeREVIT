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
            return _projects.Mutate(projects =>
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
                return new RuleSaveResult(rule, Hash(text), WriteFolder(project, rule, text, null, null, token));
            });
        }

        /// <param name="expectedHash">Mã nội dung lúc khách mở để sửa; khác bản đang lưu thì báo <see cref="ProjectError.RuleChanged"/>.</param>
        public RuleSaveResult Save(string projectId, string ruleId, string content, string? expectedHash = null, CancellationToken token = default)
        {
            string text = Checked(content);
            return _projects.Mutate(projects =>
            {
                ProjectInfo project = ProjectStore.Find(projects, projectId);
                RuleInfo rule = Find(project, ruleId);
                string previous = ReadAddin(project, rule);
                if (expectedHash != null && Hash(previous) != expectedHash)
                {
                    throw new ProjectException(ProjectError.RuleChanged);
                }

                WriteAddin(project, rule, text);
                return new RuleSaveResult(rule, Hash(text), WriteFolder(project, rule, text, previous, null, token));
            });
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
            List<RuleSyncStatus> statuses = project.RuleList.Select(rule => Compare(project, rule, ReadAddin(project, rule), token)).ToList();
            if (!statuses.Any(NeedsRecord))
            {
                return statuses;
            }

            return _projects.Mutate(projects =>
            {
                // So lại dưới khoá: phiên Revit khác có thể vừa lưu hay xoá.
                ProjectInfo current = ProjectStore.Find(projects, projectId);
                return current.RuleList.Select(rule =>
                {
                    string text = ReadAddin(current, rule);
                    RuleSyncStatus status = Compare(current, rule, text, token);
                    if (status.State == RuleFolderState.InSync)
                    {
                        rule.FolderHash = Hash(text);
                    }
                    else if (NeedsWrite(status)
                        && WriteFolder(current, rule, text, null, null, token) == RuleFolderState.InSync)
                    {
                        return new RuleSyncStatus(rule, RuleFolderState.InSync, null, Hash(text)) { Updated = true };
                    }

                    return status;
                }).ToList();
            });

            // Cần ghi: bản cũ phải cập nhật, hay hai bản giống nhau mà dấu vân tay lưu sẵn đã cũ.
            bool NeedsRecord(RuleSyncStatus status) =>
                NeedsWrite(status)
                || (status.State == RuleFolderState.InSync && status.Rule.FolderHash != status.FolderHash);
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

            return _projects.Mutate(projects =>
            {
                ProjectInfo project = ProjectStore.Find(projects, projectId);
                if (project.RuleList.Count + chosen.Count > ProjectLimits.MaxRuleFiles)
                {
                    throw new ProjectException(ProjectError.TooManyRules);
                }

                var ready = new List<(RuleInfo Rule, string Text)>();
                foreach (ImportCandidate candidate in chosen)
                {
                    if (candidate.Problem != null)
                    {
                        throw new ProjectException(candidate.Problem.Value);
                    }

                    var rule = new RuleInfo(ProjectStore.NewId(), candidate.Name);
                    if (project.RuleList.Concat(ready.Select(r => r.Rule)).Any(r => string.Equals(r.Name, rule.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        throw new ProjectException(ProjectError.NameTaken);
                    }

                    FolderFile file;
                    try
                    {
                        file = FolderAccess.Run(_ => ReadFolder(project.Folder, FolderPath(project, rule), _projects.Cloud), _projects.FolderTimeout, token);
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

                foreach ((RuleInfo rule, string text) in ready)
                {
                    WriteAddin(project, rule, text);
                    project.RuleList.Add(rule);
                }

                return ready.Select(r => r.Rule).ToList();
            });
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

            if (SafePaths.PassesThroughLink(project.Folder, sub))
            {
                return new ImportListing(RuleFolderState.Unsafe, none);
            }

            if (!Directory.Exists(sub))
            {
                return new ImportListing(File.Exists(sub) ? RuleFolderState.Unavailable : (RuleFolderState?)null, none);
            }

            Func<FileSystemInfo, bool> isCloud = _projects.Cloud.EntryCheck();
            var candidates = new List<ImportCandidate>();
            foreach (FileInfo info in new DirectoryInfo(sub).EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                if (!string.Equals(info.Extension, Extension, StringComparison.OrdinalIgnoreCase) || FolderAccess.IsLink(info) || isCloud(info))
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

                FolderFile file = ReadFolder(project.Folder, info.FullName, _projects.Cloud);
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
        /// Khách chọn lấy bản nào. <paramref name="seenFolderHash"/> là <see cref="RuleSyncStatus.FolderHash"/> khách đã xem: file
        /// đổi tiếp từ lúc đó thì không làm gì và báo <see cref="ProjectError.RuleChanged"/>.
        /// </summary>
        public RuleSaveResult Resolve(string projectId, string ruleId, RuleSide side, string? seenFolderHash, CancellationToken token = default)
        {
            return _projects.Mutate(projects =>
            {
                ProjectInfo project = ProjectStore.Find(projects, projectId);
                RuleInfo rule = Find(project, ruleId);
                string text = ReadAddin(project, rule);
                RuleSyncStatus status = Compare(project, rule, text, token);
                if (status.State == RuleFolderState.Unavailable || status.State == RuleFolderState.Unsafe || status.State == RuleFolderState.CloudSynced)
                {
                    return new RuleSaveResult(rule, Hash(text), status.State);
                }

                if (status.FolderHash != seenFolderHash)
                {
                    throw new ProjectException(ProjectError.RuleChanged);
                }

                if (side == RuleSide.Addin)
                {
                    return new RuleSaveResult(rule, Hash(text), WriteFolder(project, rule, text, null, seenFolderHash, token));
                }

                if (status.State == RuleFolderState.InSync)
                {
                    rule.FolderHash = Hash(text);
                    return new RuleSaveResult(rule, Hash(text), RuleFolderState.InSync);
                }

                if (status.State == RuleFolderState.Missing || status.FolderText == null)
                {
                    throw new ProjectException(status.State == RuleFolderState.Missing ? ProjectError.RuleChanged : ProjectError.RuleDamaged);
                }

                string taken = Checked(status.FolderText);
                WriteAddin(project, rule, taken);
                rule.FolderHash = Hash(taken);
                return new RuleSaveResult(rule, Hash(taken), RuleFolderState.InSync);
            });
        }

        /// <summary>
        /// Quy tắc áp dụng cho file Revit đang mở: các file đang bật (bản trong add-in) của dự án chứa file đó, khi công tắc bật.
        /// </summary>
        public IReadOnlyList<(string Name, string Text)> EffectiveRules(ProjectIdentity identity)
        {
            ProjectInfo? project = _projects.FindByFile(identity);
            if (project == null || !project.ApplyRules)
            {
                return new (string, string)[0];
            }

            return project.RuleList.Where(r => r.Enabled).Select(r => (r.Name, ReadAddin(project, r))).ToList();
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
                var info = new FileInfo(_projects.Locations.RuleFile(project.Id, rule.Id));
                if (!info.Exists || info.Length > MaxFolderFileBytes)
                {
                    throw new ProjectException(ProjectError.RuleDamaged);
                }

                return Normalize(TextDecoding.Decode(File.ReadAllBytes(info.FullName)) ?? throw new ProjectException(ProjectError.RuleDamaged));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new ProjectException(ProjectError.StoreUnavailable, ex);
            }
        }

        private void WriteAddin(ProjectInfo project, RuleInfo rule, string text)
        {
            try
            {
                Directory.CreateDirectory(_projects.Locations.RulesDirectory(project.Id));
                string path = _projects.Locations.RuleFile(project.Id, rule.Id);
                FolderAccess.WriteAtomic(path, new UTF8Encoding(false).GetBytes(text), path + ".bak", CancellationToken.None);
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
            public string? Text;
            public string? Hash;
        }

        /// <summary>Đọc file trong thư mục khách (chạy trên luồng có hạn chờ).</summary>
        private static FolderFile ReadFolder(string root, string path, CloudFolders cloud)
        {
            if (cloud.IsCloud(path))
            {
                return new FolderFile { Problem = RuleFolderState.CloudSynced };
            }

            var directory = new DirectoryInfo(root);
            if (!directory.Exists)
            {
                return new FolderFile { Problem = RuleFolderState.Unavailable };
            }

            string sub = Path.GetDirectoryName(path)!;
            if (SafePaths.PassesThroughLink(root, path) || FolderAccess.IsLink(directory))
            {
                return new FolderFile { Problem = RuleFolderState.Unsafe };
            }

            if (File.Exists(sub) || Directory.Exists(path))
            {
                return new FolderFile { Problem = RuleFolderState.Unavailable };
            }

            if (!File.Exists(path))
            {
                return new FolderFile();
            }

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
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
        }

        private static string FolderPath(ProjectInfo project, RuleInfo rule) => Path.Combine(project.Folder, FolderName, rule.Name + Extension);

        private static RuleFolderState StateOf(FolderFile file, RuleInfo rule, string addinText) =>
            file.Problem ?? (!file.Exists ? RuleFolderState.Missing
                : file.Text == addinText ? RuleFolderState.InSync
                : file.Hash == rule.FolderHash ? RuleFolderState.Stale
                : RuleFolderState.Changed);

        private RuleSyncStatus Compare(ProjectInfo project, RuleInfo rule, string addinText, CancellationToken token)
        {
            try
            {
                FolderFile file = FolderAccess.Run(_ => ReadFolder(project.Folder, FolderPath(project, rule), _projects.Cloud), _projects.FolderTimeout, token);
                return new RuleSyncStatus(rule, StateOf(file, rule, addinText), file.Text == addinText ? null : file.Text, file.Hash);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return new RuleSyncStatus(rule, RuleFolderState.Unavailable, null, null);
            }
        }

        /// <summary>
        /// Ghi bản trong thư mục khi an toàn: chưa có file, file giống, file là bản add-in ghi lần trước, hoặc giống bản add-in
        /// ngay trước lần lưu này (<paramref name="previous"/>: không mất chữ nào).
        /// <paramref name="replaceHash"/>: khách đã xem và chọn ghi đè đúng nội dung đó.
        /// </summary>
        private RuleFolderState WriteFolder(ProjectInfo project, RuleInfo rule, string text, string? previous, string? replaceHash, CancellationToken token)
        {
            try
            {
                string path = FolderPath(project, rule);
                string? known = rule.FolderHash;
                RuleFolderState state = FolderAccess.Run(
                    cancel =>
                    {
                        FolderFile file = ReadFolder(project.Folder, path, _projects.Cloud);
                        if (file.Problem != null)
                        {
                            return file.Problem.Value;
                        }

                        if (file.Exists && file.Text != text && file.Hash != known && (previous == null || file.Text != previous)
                            && (replaceHash == null || file.Hash != replaceHash))
                        {
                            return RuleFolderState.Changed;
                        }

                        if (file.Text != text)
                        {
                            cancel.ThrowIfCancellationRequested();

                            // Chỉ tạo thư mục con: thư mục dự án mất thì ReadFolder đã báo, không dựng lại.
                            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                            if (SafePaths.PassesThroughLink(project.Folder, path))
                            {
                                return RuleFolderState.Unsafe;
                            }

                            FolderAccess.WriteAtomic(path, new UTF8Encoding(false).GetBytes(text), null, cancel);
                        }

                        return RuleFolderState.InSync;
                    },
                    _projects.FolderTimeout,
                    token);
                if (state == RuleFolderState.InSync)
                {
                    rule.FolderHash = Hash(text);
                }

                return state;
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex) || ex is OperationCanceledException)
            {
                // Bản trong add-in đã ghi: vẫn ghi danh sách, chỉ báo bản trong thư mục chưa ghi được.
                return RuleFolderState.Unavailable;
            }
        }
    }
}
