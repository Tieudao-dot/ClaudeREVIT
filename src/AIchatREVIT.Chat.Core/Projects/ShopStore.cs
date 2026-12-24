using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Vẽ shop, việc B1: file dữ liệu shop RIÊNG của từng dự án (<c>%AppData%\AIchatREVIT\projects\shop\&lt;mã dự án&gt;.json</c>). Không đụng
    /// <c>projects.json</c> nên bản add-in cũ mở dự án như cũ; dự án chưa có file này thì mọi thứ như cũ.
    /// <list type="bullet">
    /// <item>Ghi: lấy khoá (hai phiên Revit không đè nhau), đọc lại, sửa, ghi qua file tạm; bản trước giữ ở <c>.bak</c>.</item>
    /// <item>File hỏng: giữ một bản <c>.hong</c> rồi lấy lại <c>.bak</c> (hay bắt đầu trống) và báo; đã có <c>.hong</c> khác thì không ghi.</item>
    /// <item>File do bản add-in mới hơn ghi: không đọc, không ghi, không đụng. Không đi qua lối tắt. Quá dung lượng thì không ghi (không xoá lịch sử).</item>
    /// </list>
    /// </summary>
    public sealed class ShopStore
    {
        private readonly ProjectLocations _locations;

        public ShopStore(ProjectLocations locations) => _locations = locations ?? throw new ArgumentNullException(nameof(locations));

        public string FileOf(string projectId) => Path.Combine(_locations.Directory, "shop", projectId + ".json");

        public IShopBook Book(string projectId) => new ProjectBook(this, projectId);

        /// <summary>Dữ liệu shop của dự án của file Revit đang mở, hoặc null khi file chưa thuộc dự án nào.</summary>
        public static IShopBook? OpenFor(ProjectSession? session) =>
            session?.ActiveProject() is ProjectInfo project ? new ShopStore(session.Store.Locations).Book(project.Id) : null;

        private enum State
        {
            Ok,
            Missing,
            Damaged,
            Newer,
        }

        private sealed class ProjectBook : IShopBook
        {
            private const string Newer = "The shop data of this project was written by a newer AIchatREVIT. Nothing was read or changed; ask the user to update the add-in.";

            private const string Busy = "The shop data file is busy or cannot be opened. Nothing was changed; try again.";

            private readonly ShopStore _store;
            private readonly string _project;

            public ProjectBook(ShopStore store, string projectId)
            {
                _store = store;
                _project = projectId;
            }

            private string Main => _store.FileOf(_project);

            public ShopData Read()
            {
                using (Lock())
                {
                    return Load(preserve: false);
                }
            }

            public ShopData Update(Action<ShopData> change)
            {
                using (Lock())
                {
                    ShopData data = Load(preserve: true);
                    change(data);
                    byte[] bytes = new UTF8Encoding(false).GetBytes(data.ToJson());
                    if (bytes.Length > ToolLimits.MaxShopDataBytes)
                    {
                        throw new ToolException("The shop data of this project is full (history is never deleted automatically). Nothing was changed; "
                            + "export the register with export_shop_register and tell the user.");
                    }

                    try
                    {
                        FolderAccess.WriteAtomic(Main, bytes, Main + ".bak", CancellationToken.None);
                    }
                    catch (Exception ex) when (FolderAccess.IsDiskError(ex))
                    {
                        throw new ToolException(Busy);
                    }

                    return data;
                }
            }

            /// <param name="preserve">Sắp ghi: file hỏng phải được giữ một bản trước.</param>
            private ShopData Load(bool preserve)
            {
                State state = ReadFile(Main, out ShopData? data, out byte[]? bytes);
                if (state == State.Newer)
                {
                    throw new ToolException(Newer);
                }

                if (state == State.Ok)
                {
                    return data!;
                }

                State backup = ReadFile(Main + ".bak", out ShopData? previous, out _);
                if (state == State.Missing && backup == State.Missing)
                {
                    return new ShopData();
                }

                if (backup == State.Newer)
                {
                    throw new ToolException(Newer);
                }

                if (preserve && bytes != null)
                {
                    Preserve(bytes);
                }

                ShopData restored = previous ?? new ShopData();
                restored.Warning = previous != null
                    ? "The shop data file was damaged: the previous version was restored (the last change may be missing) and a copy of the damaged file is kept. Tell the user."
                    : "The shop data file was damaged and there is no readable previous version: the list and register start empty, a copy of the damaged file is kept. Tell the user.";
                return restored;
            }

            private void Preserve(byte[] bytes)
            {
                string kept = Main + ".hong";
                try
                {
                    if (!File.Exists(kept))
                    {
                        using (var stream = new FileStream(kept, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            stream.Write(bytes, 0, bytes.Length);
                        }
                    }
                    else if (!File.ReadAllBytes(kept).SequenceEqual(bytes))
                    {
                        throw new ToolException("The shop data file is damaged and a kept copy of an earlier damaged file already exists. Nothing was changed; "
                            + "tell the user to move the .hong file in %AppData%\\AIchatREVIT\\projects\\shop away first.");
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new ToolException(Busy);
                }
            }

            private State ReadFile(string path, out ShopData? data, out byte[]? bytes)
            {
                data = null;
                bytes = null;
                try
                {
                    if (SafePaths.PassesThroughLink(_store._locations.Directory, path))
                    {
                        throw new ToolException("The shop data folder is a link, so AIchatREVIT does not read or write it. Nothing was changed.");
                    }

                    if (!File.Exists(path))
                    {
                        return State.Missing;
                    }

                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (stream.Length > ToolLimits.MaxShopDataBytes)
                        {
                            return State.Damaged;
                        }

                        using (var memory = new MemoryStream())
                        {
                            stream.CopyTo(memory);
                            bytes = memory.ToArray();
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new ToolException(Busy);
                }

                string text = Encoding.UTF8.GetString(bytes);
                if (JsonParser.TryParse(text, ToolLimits.MaxShopDataBytes, out JsonValue root) && root["version"].AsInt64 > ShopData.Version)
                {
                    return State.Newer;
                }

                data = ShopData.Parse(text, ToolLimits.MaxShopDataBytes);
                return data == null ? State.Damaged : State.Ok;
            }

            private IDisposable Lock()
            {
                var watch = Stopwatch.StartNew();
                while (true)
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(Main)!);
                        return new FileStream(Main + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        if (watch.Elapsed >= ProjectLimits.StoreLockWait)
                        {
                            throw new ToolException(Busy);
                        }

                        Thread.Sleep(15);
                    }
                }
            }
        }
    }
}
