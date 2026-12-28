using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>Một file Revit đã gắn vào dự án (danh tính của <see cref="ProjectIdentity"/>, không lưu đường dẫn file).</summary>
    public sealed class BoundFile
    {
        internal BoundFile(string code, string name, string? creationGuid)
        {
            Code = code;
            Name = name;
            CreationGuid = creationGuid;
        }

        public string Code { get; }

        /// <summary>Tên file để hiện cho khách.</summary>
        public string Name { get; }

        public string? CreationGuid { get; }

        /// <summary>Cùng đường dẫn mà mã tạo file khác là file khác chép đè (như lịch sử trò chuyện).</summary>
        internal bool Matches(ProjectIdentity identity) =>
            string.Equals(Code, identity.HistoryCode, StringComparison.Ordinal)
            && (CreationGuid == null || identity.CreationGuid == null || string.Equals(CreationGuid, identity.CreationGuid, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Thông tin một file quy tắc (nội dung đọc riêng).</summary>
    public sealed class RuleInfo
    {
        internal RuleInfo(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; internal set; }

        public bool Enabled { get; internal set; } = true;

        /// <summary>Mã nội dung add-in ghi vào thư mục dự án lần cuối (hay khách đã chấp nhận); null nếu chưa ghi được lần nào.</summary>
        internal string? FolderHash { get; set; }
    }

    public sealed class ProjectInfo
    {
        internal ProjectInfo(string id, string name, string folder)
        {
            Id = id;
            Name = name;
            Folder = folder;
        }

        public string Id { get; }

        public string Name { get; internal set; }

        public string Folder { get; }

        /// <summary>Công tắc "Áp dụng quy tắc dự án".</summary>
        public bool ApplyRules { get; internal set; } = true;

        public IReadOnlyList<BoundFile> Files => BoundFiles;

        public IReadOnlyList<RuleInfo> Rules => RuleList;

        internal List<BoundFile> BoundFiles { get; } = new List<BoundFile>();

        internal List<RuleInfo> RuleList { get; } = new List<RuleInfo>();
    }

    /// <summary>
    /// Kho dự án: một file <c>projects.json</c>. Mỗi thay đổi: lấy khoá (file <c>projects.lock</c>, chặn phiên Revit khác), đọc lại
    /// từ đĩa, sửa, ghi nguyên tử (bản trước giữ ở <c>.bak</c>). File hỏng thì báo <see cref="ProjectError.StoreDamaged"/> và không
    /// bao giờ ghi đè. Kho không tạo, sửa hay xoá gì trong thư mục của khách.
    /// </summary>
    public sealed class ProjectStore
    {
        private const int Version = 1;

        /// <param name="locations">Chỗ lưu dữ liệu.</param>
        /// <param name="folderTimeout">Hạn chờ mỗi việc chạm thư mục của khách; null là <see cref="ProjectLimits.FileTimeout"/>.</param>
        /// <param name="cloud">Cách nhận OneDrive / ổ đồng bộ; null là theo máy đang chạy.</param>
        public ProjectStore(ProjectLocations locations, TimeSpan? folderTimeout = null, CloudFolders? cloud = null)
        {
            Cloud = cloud ?? new CloudFolders();
            Locations = locations ?? throw new ArgumentNullException(nameof(locations));
            FolderTimeout = folderTimeout ?? ProjectLimits.FileTimeout;
        }

        public ProjectLocations Locations { get; }

        internal TimeSpan FolderTimeout { get; }

        internal CloudFolders Cloud { get; }

        public IReadOnlyList<ProjectInfo> Load() => Read();

        public ProjectInfo Get(string projectId) => Find(Read(), projectId);

        public ProjectInfo Create(string name, string folder, CancellationToken token = default)
        {
            string cleanName = CleanName(name);
            if (FolderAccess.IsWholeVolume(folder))
            {
                throw new ProjectException(ProjectError.FolderIsDriveRoot);
            }

            string full = FolderAccess.Normalize(folder) ?? throw new ProjectException(ProjectError.FolderInvalid);
            ProjectError? problem = Inspect(full, token, out string real);
            if (problem != null)
            {
                throw new ProjectException(problem.Value);
            }

            // Hai đường dẫn khác nhau cùng về một chỗ thật cũng là trùng thư mục. Lần trước khi lấy khoá: ổ mạng chậm không được
            // làm phiên Revit khác chờ.
            IDictionary<string, string> realFolders = RealFolders(Read().Select(p => p.Folder), token);

            return Mutate(projects =>
            {
                ProjectInfo? holder = projects.FirstOrDefault(p =>
                    SameFolder(p.Folder, full) || SameFolder(realFolders.TryGetValue(p.Folder, out string? other) ? other : p.Folder, real));
                if (holder != null)
                {
                    throw new ProjectException(ProjectError.FolderInUse, holder.Id);
                }

                if (projects.Count >= ProjectLimits.MaxProjects)
                {
                    throw new ProjectException(ProjectError.TooManyProjects);
                }

                var project = new ProjectInfo(NewId(), cleanName, full);
                projects.Add(project);
                return project;
            });
        }

        public ProjectInfo Rename(string projectId, string name)
        {
            string cleanName = CleanName(name);
            return Mutate(projects =>
            {
                ProjectInfo project = Find(projects, projectId);
                project.Name = cleanName;
                return project;
            });
        }

        /// <summary>Gỡ khỏi danh sách. Không xoá gì: thư mục của khách và bản quy tắc trong dữ liệu add-in đều còn.</summary>
        public void Remove(string projectId) => Mutate(projects => projects.Remove(Find(projects, projectId)));

        public ProjectInfo SetApplyRules(string projectId, bool apply) => Mutate(projects =>
        {
            ProjectInfo project = Find(projects, projectId);
            project.ApplyRules = apply;
            return project;
        });

        public ProjectInfo BindFile(string projectId, ProjectIdentity identity)
        {
            CheckSaved(identity);
            return Mutate(projects =>
            {
                ProjectInfo project = Find(projects, projectId);
                if (projects.Any(p => p != project && p.BoundFiles.Any(f => f.Matches(identity))))
                {
                    throw new ProjectException(ProjectError.FileAlreadyBound);
                }

                // Cùng đường dẫn nhưng mã tạo khác: file cũ không còn, bỏ dòng cũ.
                foreach (ProjectInfo other in projects)
                {
                    other.BoundFiles.RemoveAll(f => f.Code == identity.HistoryCode);
                }

                project.BoundFiles.Add(new BoundFile(identity.HistoryCode!, TableBuilder.Clean(identity.DisplayName), identity.CreationGuid));
                return project;
            });
        }

        /// <summary>
        /// "Lưu thành": gắn file mới vào cùng dự án của file cũ (file cũ vẫn gắn). Hỏi khách trước khi gọi (TM4). File cũ chưa gắn
        /// dự án nào thì <see cref="ProjectError.ProjectNotFound"/>.
        /// </summary>
        public ProjectInfo BindSaveAs(ProjectIdentity oldFile, ProjectIdentity newFile)
        {
            CheckSaved(oldFile);
            ProjectInfo project = FindByFile(oldFile) ?? throw new ProjectException(ProjectError.ProjectNotFound);
            return BindFile(project.Id, newFile);
        }

        /// <summary>Danh sách đang hỏng và còn bản liền trước đọc được.</summary>
        public bool CanRestorePrevious()
        {
            using (Lock())
            {
                return IsDamaged() && !IsFromNewerVersion() && ReadBackup() != null;
            }
        }

        /// <summary>
        /// Lấy lại bản liền trước khi danh sách hỏng. Bản hỏng được để riêng (<c>projects.json.hong-…</c>), không xoá. Quy tắc đã
        /// xoá sau bản đó (không còn nội dung) không hiện lại.
        /// </summary>
        public IReadOnlyList<ProjectInfo> RestorePrevious()
        {
            using (Lock())
            {
                List<ProjectInfo>? previous = IsDamaged() && !IsFromNewerVersion() ? ReadBackup() : null;
                if (previous == null)
                {
                    throw new ProjectException(ProjectError.NothingToRestore);
                }

                foreach (ProjectInfo project in previous)
                {
                    project.RuleList.RemoveAll(r => !File.Exists(Locations.RuleFile(project.Id, r.Id)));
                }

                try
                {
                    if (File.Exists(Locations.IndexFile))
                    {
                        File.Move(Locations.IndexFile, Locations.IndexFile + ".hong-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "-" + NewId().Substring(0, 6));
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new ProjectException(ProjectError.StoreUnavailable, ex);
                }

                Write(previous);
                return previous;
            }
        }

        private bool IsDamaged()
        {
            try
            {
                Read();
                return false;
            }
            catch (ProjectException ex) when (ex.Error == ProjectError.StoreDamaged)
            {
                return true;
            }
        }

        /// <summary>Danh sách do bản add-in mới hơn ghi thì không phải hỏng: không đưa bản cũ đè lên.</summary>
        private bool IsFromNewerVersion()
        {
            try
            {
                var info = new FileInfo(Locations.IndexFile);
                return info.Exists && info.Length <= ProjectLimits.MaxStoreBytes
                    && JsonParser.TryParse(Encoding.UTF8.GetString(File.ReadAllBytes(info.FullName)), ProjectLimits.MaxStoreBytes, out JsonValue root)
                    && root["version"].AsInt64 > Version;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Không đọc được thì không chắc: không đụng.
                return true;
            }
        }

        private List<ProjectInfo>? ReadBackup()
        {
            try
            {
                var info = new FileInfo(Locations.IndexFile + ".bak");
                return info.Exists && info.Length <= ProjectLimits.MaxStoreBytes ? Parse(File.ReadAllBytes(info.FullName)) : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        public void UnbindFile(ProjectIdentity identity)
        {
            CheckSaved(identity);
            Mutate(projects => projects.Sum(p => p.BoundFiles.RemoveAll(f => f.Matches(identity))));
        }

        /// <summary>Dự án của file Revit đang mở; null nếu chưa gắn (file chưa lưu luôn null).</summary>
        public ProjectInfo? FindByFile(ProjectIdentity identity) =>
            identity == null || !identity.IsSaved ? null : Read().FirstOrDefault(p => p.BoundFiles.Any(f => f.Matches(identity)));

        /// <summary>So hai thư mục đã chuẩn hoá: không phân biệt hoa thường, không kể dấu phân cách cuối.</summary>
        private static bool SameFolder(string a, string b) =>
            string.Equals(
                (FolderAccess.Normalize(a) ?? a).TrimEnd(Path.DirectorySeparatorChar),
                (FolderAccess.Normalize(b) ?? b).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);

        /// <summary>Thư mục còn mở được không; null là dùng được.</summary>
        public ProjectError? CheckFolder(string folder, CancellationToken token = default) => Inspect(folder, token, out _);

        /// <summary>
        /// Vị trí thật của từng thư mục, hỏi cùng lúc trong một hạn chờ. Thư mục không trả lời thì không có trong kết quả (so theo
        /// đường đã lưu).
        /// </summary>
        private IDictionary<string, string> RealFolders(IEnumerable<string> folders, CancellationToken token)
        {
            var found = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            List<Thread> threads = folders.Distinct(StringComparer.Ordinal).Select(folder => new Thread(() =>
            {
                try
                {
                    string? real = Cloud.RealPath(folder);
                    if (real != null)
                    {
                        found[folder] = real;
                    }
                }
                catch (Exception)
                {
                    // Không lần ra được: so theo đường đã lưu.
                }
            })
            {
                IsBackground = true,
                Name = "AIchatREVIT folder",
            }).ToList();
            threads.ForEach(t => t.Start());
            var watch = Stopwatch.StartNew();
            foreach (Thread thread in threads)
            {
                while (!thread.Join(20) && watch.Elapsed < FolderTimeout)
                {
                    token.ThrowIfCancellationRequested();
                }
            }

            return new Dictionary<string, string>(found, StringComparer.Ordinal);
        }

        private ProjectError? Inspect(string folder, CancellationToken token, out string realFolder)
        {
            realFolder = folder;
            string? normalized = FolderAccess.Normalize(folder);
            if (FolderAccess.IsWholeVolume(folder) || (normalized != null && (FolderAccess.IsDriveRoot(normalized) || FolderAccess.IsWholeVolume(normalized))))
            {
                return ProjectError.FolderIsDriveRoot;
            }

            try
            {
                (ProjectError? problem, string real) = FolderAccess.Run<(ProjectError?, string)>(
                    _ =>
                    {
                        // OneDrive trước: từ chối cả khi thư mục đang không mở được, cùng một lý do ở mọi máy.
                        if (Cloud.IsCloud(folder))
                        {
                            return (ProjectError.FolderIsCloudSynced, folder);
                        }

                        var directory = new DirectoryInfo(folder);
                        if (!directory.Exists)
                        {
                            return (ProjectError.FolderUnavailable, folder);
                        }

                        if (FolderAccess.IsLink(directory))
                        {
                            return (ProjectError.FolderIsLink, folder);
                        }

                        // Thư mục nằm trong một lối tắt: xét trên vị trí thật.
                        switch (Cloud.Locate(folder, string.Empty, out string located))
                        {
                            case CloudFolders.Place.Cloud:
                                return (ProjectError.FolderIsCloudSynced, folder);
                            case CloudFolders.Place.Unresolved:
                                return (ProjectError.FolderUnresolved, folder);
                            default:
                                return ((ProjectError?)null, located);
                        }
                    },
                    FolderTimeout,
                    token);
                realFolder = real;
                return problem;
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                return ProjectError.FolderUnavailable;
            }
        }

        internal static ProjectInfo Find(IEnumerable<ProjectInfo> projects, string projectId) =>
            projects.FirstOrDefault(p => p.Id == projectId) ?? throw new ProjectException(ProjectError.ProjectNotFound);

        internal static string NewId() => Guid.NewGuid().ToString("N");

        /// <summary>Lấy khoá, đọc, chạy <paramref name="change"/>, ghi. <paramref name="change"/> ném lỗi thì không ghi.</summary>
        internal T Mutate<T>(Func<List<ProjectInfo>, T> change)
        {
            using (Lock())
            {
                List<ProjectInfo> projects = Read();
                T result = change(projects);
                Write(projects);
                return result;
            }
        }

        /// <summary>Như <see cref="Mutate{T}"/> nhưng chỉ ghi khi <paramref name="change"/> trả true.</summary>
        internal void Update(Func<List<ProjectInfo>, bool> change)
        {
            using (Lock())
            {
                List<ProjectInfo> projects = Read();
                if (change(projects))
                {
                    Write(projects);
                }
            }
        }

        /// <summary>
        /// Khoá riêng cho việc ghi vào thư mục của một dự án. Lấy TRONG luồng làm việc đĩa và giữ tới khi việc đĩa xong thật (kể cả
        /// khi luồng gọi đã hết hạn chờ), để một lần ghi treo không đè lên lần ghi sau. Không lấy khi đang giữ <see cref="Lock"/>.
        /// </summary>
        internal IDisposable LockFolder(string projectId, CancellationToken token)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    Directory.CreateDirectory(Locations.Directory);
                    return new FileStream(Locations.FolderLockFile(projectId), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Thread.Sleep(15);
                }
            }
        }

        internal IDisposable Lock()
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    Directory.CreateDirectory(Locations.Directory);
                    return new FileStream(Locations.LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (watch.Elapsed >= ProjectLimits.StoreLockWait)
                    {
                        throw new ProjectException(ex is IOException ? ProjectError.StoreBusy : ProjectError.StoreUnavailable, ex);
                    }

                    Thread.Sleep(15);
                }
            }
        }

        private static void CheckSaved(ProjectIdentity identity)
        {
            if (identity == null || identity.IsNone || !identity.IsSaved)
            {
                throw new ProjectException(ProjectError.FileNotSaved);
            }
        }

        private static string CleanName(string? name)
        {
            string clean = TableBuilder.Clean(name);
            return clean.Length == 0 ? throw new ProjectException(ProjectError.NameEmpty) : clean;
        }

        private List<ProjectInfo> Read()
        {
            string path = Locations.IndexFile;
            byte[] bytes;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (!File.Exists(path))
                    {
                        // Còn bản .bak mà mất bản chính: coi là hỏng, không bắt đầu danh sách rỗng đè lên.
                        if (File.Exists(path + ".bak"))
                        {
                            // Đang đổi tên ở phiên khác thì thử lại đã.
                            if (attempt < 20)
                            {
                                Thread.Sleep(15);
                                continue;
                            }

                            throw new ProjectException(ProjectError.StoreDamaged);
                        }

                        return new List<ProjectInfo>();
                    }

                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (stream.Length > ProjectLimits.MaxStoreBytes)
                        {
                            throw new ProjectException(ProjectError.StoreDamaged);
                        }

                        using (var memory = new MemoryStream())
                        {
                            stream.CopyTo(memory);
                            bytes = memory.ToArray();
                        }
                    }

                    break;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (attempt >= 20)
                    {
                        throw new ProjectException(ProjectError.StoreUnavailable, ex);
                    }

                    Thread.Sleep(15);
                }
            }

            return Parse(bytes) ?? throw new ProjectException(ProjectError.StoreDamaged);
        }

        /// <summary>Đọc chặt: một mục sai là cả file hỏng, để lần ghi sau không lặng lẽ làm mất mục đó.</summary>
        private static List<ProjectInfo>? Parse(byte[] bytes)
        {
            if (!JsonParser.TryParse(Encoding.UTF8.GetString(bytes), ProjectLimits.MaxStoreBytes, out JsonValue root)
                || root["version"].AsInt64 != Version || root["projects"].Kind != JsonKind.Array)
            {
                return null;
            }

            var projects = new List<ProjectInfo>();
            foreach (JsonValue item in root["projects"].Items)
            {
                string? id = item["id"].AsString;
                string? name = item["name"].AsString;
                string? folder = item["folder"].AsString;
                bool? apply = item["applyRules"].AsBoolean;
                if (!IsId(id) || string.IsNullOrEmpty(name) || FolderAccess.Normalize(folder) == null || apply == null
                    || item["files"].Kind != JsonKind.Array || item["rules"].Kind != JsonKind.Array || projects.Any(p => p.Id == id))
                {
                    return null;
                }

                var project = new ProjectInfo(id!, name!, folder!) { ApplyRules = apply.Value };
                foreach (JsonValue file in item["files"].Items)
                {
                    string? code = file["code"].AsString;
                    if (!IsId(code))
                    {
                        return null;
                    }

                    project.BoundFiles.Add(new BoundFile(code!, file["name"].AsString ?? string.Empty, file["creation"].AsString));
                }

                foreach (JsonValue rule in item["rules"].Items)
                {
                    string? ruleId = rule["id"].AsString;
                    string? ruleName = rule["name"].AsString;
                    bool? enabled = rule["enabled"].AsBoolean;
                    if (!IsId(ruleId) || ruleName == null || !ProjectRuleStore.IsValidName(ruleName) || enabled == null)
                    {
                        return null;
                    }

                    project.RuleList.Add(new RuleInfo(ruleId!, ruleName) { Enabled = enabled.Value, FolderHash = rule["folderHash"].AsString });
                }

                projects.Add(project);
            }

            return projects;
        }

        /// <summary>32 chữ số hex: mã dùng làm tên thư mục / file, không được chứa gì khác.</summary>
        private static bool IsId(string? id) => id != null && id.Length == 32 && id.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        private void Write(List<ProjectInfo> projects)
        {
            JsonValue list = JsonValue.NewArray();
            foreach (ProjectInfo project in projects)
            {
                JsonValue files = JsonValue.NewArray();
                foreach (BoundFile file in project.BoundFiles)
                {
                    files.Append(JsonValue.NewObject().Add("code", file.Code).Add("name", file.Name).Add("creation", file.CreationGuid));
                }

                JsonValue rules = JsonValue.NewArray();
                foreach (RuleInfo rule in project.RuleList)
                {
                    rules.Append(JsonValue.NewObject().Add("id", rule.Id).Add("name", rule.Name).Add("enabled", rule.Enabled).Add("folderHash", rule.FolderHash));
                }

                list.Append(JsonValue.NewObject().Add("id", project.Id).Add("name", project.Name).Add("folder", project.Folder)
                    .Add("applyRules", project.ApplyRules).Add("files", files).Add("rules", rules));
            }

            byte[] bytes = new UTF8Encoding(false).GetBytes(JsonValue.NewObject().Add("version", Version).Add("projects", list).ToJson());
            if (bytes.Length > ProjectLimits.MaxStoreBytes)
            {
                throw new ProjectException(ProjectError.StoreUnavailable);
            }

            try
            {
                FolderAccess.WriteAtomic(Locations.IndexFile, bytes, Locations.IndexFile + ".bak", CancellationToken.None);
            }
            catch (Exception ex) when (FolderAccess.IsDiskError(ex))
            {
                throw new ProjectException(ProjectError.StoreUnavailable, ex);
            }
        }
    }
}
