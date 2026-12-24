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
    /// <item>File hỏng: giữ một bản <c>.hong</c> (đã có bản khác thì <c>.hong2</c>, <c>.hong3</c>…, không đè bản nào) rồi lấy lại <c>.bak</c> (hay bắt
    /// đầu trống) và báo. Lần ghi đó không đè <c>.bak</c> bằng file hỏng.</item>
    /// <item>File do bản add-in mới hơn ghi, hay lớn quá trần: không ghi, không đụng. Không đi qua lối tắt. Dữ liệu đầy thì không ghi (không xoá lịch sử).</item>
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
            TooLarge,
        }

        private sealed class ProjectBook : IShopBook
        {
            private const string Newer = "The shop data of this project was written by a newer AIchatREVIT. Nothing was read or changed; ask the user to update the add-in.";

            /// <summary>Số bản file hỏng giữ tối đa (chặn vòng lặp; mỗi bản ứng với một lần file hỏng).</summary>
            private const int MaxKeptCopies = 99;

            private const string TooLarge = "The shop data file of this project is larger than AIchatREVIT handles. Nothing was read or changed; "
                + "tell the user to check the files in %AppData%\\AIchatREVIT\\projects\\shop.";

            private const string Busy = "The shop data file is busy or cannot be opened. Nothing was changed; try again.";

            private readonly ShopStore _store;
            private readonly string _project;

            public ProjectBook(ShopStore store, string projectId)
            {
                _store = store;
                _project = projectId;
            }

            private string Main => _store.FileOf(_project);

            public string Key => _project;

            public ShopData Read()
            {
                using (Lock())
                {
                    return Load(preserve: false, out _);
                }
            }

            public ShopData Update(Action<ShopData> change)
            {
                using (Lock())
                {
                    ShopData data = Load(preserve: true, out bool mainReadable);
                    change(data);
                    byte[] bytes = new UTF8Encoding(false).GetBytes(data.ToJson());
                    if (bytes.Length > ToolLimits.MaxShopDataBytes)
                    {
                        throw new ToolException("The shop data of this project is full (history is never deleted automatically). Nothing was changed; "
                            + "export the register with export_shop_register and tell the user.");
                    }

                    try
                    {
                        // File chính hỏng thì KHÔNG đưa nó vào .bak (đã giữ ở .hong): .bak còn đọc được thì ở nguyên đó.
                        FolderAccess.WriteAtomic(Main, bytes, mainReadable ? Main + ".bak" : null, CancellationToken.None);
                    }
                    catch (Exception ex) when (FolderAccess.IsDiskError(ex))
                    {
                        throw new ToolException(Busy);
                    }

                    return data;
                }
            }

            /// <param name="preserve">Sắp ghi: file hỏng phải được giữ một bản trước.</param>
            /// <param name="mainReadable">File chính đọc được (được chuyển sang <c>.bak</c> khi ghi).</param>
            private ShopData Load(bool preserve, out bool mainReadable)
            {
                State state = ReadFile(Main, out ShopData? data, out byte[]? bytes);
                mainReadable = state == State.Ok;
                Refuse(state);
                if (state == State.Ok)
                {
                    return data!;
                }

                State backup = ReadFile(Main + ".bak", out ShopData? previous, out byte[]? backupBytes);
                if (state == State.Missing && backup == State.Missing)
                {
                    return new ShopData();
                }

                Refuse(backup);
                if (preserve)
                {
                    Preserve(bytes);
                    if (backup == State.Damaged)
                    {
                        Preserve(backupBytes);
                    }
                }

                ShopData restored = previous ?? new ShopData();
                restored.Warning = previous != null
                    ? "The shop data file was damaged or missing: the previous version was restored (the last change may be missing); a damaged file is kept as a copy. Tell the user."
                    : "The shop data file was damaged and there is no readable previous version: the list and register start empty, a copy of the damaged file is kept. Tell the user.";
                return restored;
            }

            private static void Refuse(State state)
            {
                if (state == State.Newer)
                {
                    throw new ToolException(Newer);
                }

                if (state == State.TooLarge)
                {
                    throw new ToolException(TooLarge);
                }
            }

            /// <summary>Giữ một bản file hỏng ở tên chưa dùng (<c>.hong</c>, <c>.hong2</c>…); bản giống hệt đã giữ thì thôi.</summary>
            private void Preserve(byte[]? bytes)
            {
                if (bytes == null || bytes.Length == 0)
                {
                    return; // không có gì để giữ
                }

                try
                {
                    for (int i = 1; i <= MaxKeptCopies; i++)
                    {
                        string kept = Main + ".hong" + (i == 1 ? string.Empty : ShopErrors.Number(i));
                        if (!File.Exists(kept))
                        {
                            FolderAccess.WriteAtomic(kept, bytes, null, CancellationToken.None);
                            return;
                        }

                        if (File.ReadAllBytes(kept).SequenceEqual(bytes))
                        {
                            return;
                        }
                    }
                }
                catch (Exception ex) when (FolderAccess.IsDiskError(ex))
                {
                    throw new ToolException(Busy);
                }

                throw new ToolException("There are too many kept copies of damaged shop data files. Nothing was changed; tell the user to move the .hong files "
                    + "in %AppData%\\AIchatREVIT\\projects\\shop away.");
            }

            private State ReadFile(string path, out ShopData? data, out byte[]? bytes)
            {
                data = null;
                bytes = null;
                try
                {
                    CheckLink(path);

                    if (!File.Exists(path))
                    {
                        return State.Missing;
                    }

                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (stream.Length > ToolLimits.MaxShopDataBytes)
                        {
                            return State.TooLarge;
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

                string text;
                try
                {
                    // Chặt: byte không phải UTF-8 là file hỏng (không lặng lẽ thay ký tự rồi ghi đè).
                    text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
                }
                catch (ArgumentException)
                {
                    return State.Damaged;
                }

                if (JsonParser.TryParse(text, ToolLimits.MaxShopDataBytes, out JsonValue root) && root["version"].AsInt64 > ShopData.Version)
                {
                    return State.Newer;
                }

                data = ShopData.Parse(text, ToolLimits.MaxShopDataBytes);
                return data == null ? State.Damaged : State.Ok;
            }

            private void CheckLink(string path)
            {
                if (SafePaths.PassesThroughLink(_store._locations.Directory, path))
                {
                    throw new ToolException("The shop data folder is a link, so AIchatREVIT does not read or write it. Nothing was changed.");
                }
            }

            private IDisposable Lock()
            {
                var watch = Stopwatch.StartNew();
                while (true)
                {
                    CheckLink(Main + ".lock"); // trước khi tạo gì: không tạo file khoá qua lối tắt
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
