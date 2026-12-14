using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Json;

namespace AIchatREVIT.Device
{
    /// <summary>
    /// Những gì add-in nhớ về thiết bị (một file chung cho mọi phiên Revit của người dùng Windows). Phong bì lưu NGUYÊN (chuỗi
    /// <c>noiDung</c> và <c>chuKy</c>), mỗi lần đọc kiểm lại chữ ký: sửa file không có tác dụng. Các mốc khác (giờ lớn nhất
    /// từng thấy, mã tin nhắn đã hiện…) không ký; sửa chúng chỉ đổi được việc hiện thẻ, không mở khoá được máy.
    /// </summary>
    public sealed class DeviceState
    {
        /// <summary>Chuỗi <c>noiDung</c> của phong bì đã lưu (null = chưa có trạng thái nào).</summary>
        public string? EnvelopeContent { get; set; }

        public string? EnvelopeSignature { get; set; }

        /// <summary>Giờ lớn nhất từng thấy (giờ máy chủ có chữ ký, và giờ máy lúc dùng), UTC.</summary>
        public DateTime? MaxSeenUtc { get; set; }

        /// <summary>Giờ máy (UTC) của lần hỏi máy chủ thành công gần nhất, của bất kỳ phiên Revit nào trên máy.</summary>
        public DateTime? LastCheckUtc { get; set; }

        /// <summary>Mã các tin nhắn đã hiện (bấm Đã đọc).</summary>
        public List<string> ShownMessages { get; set; } = new List<string>();

        /// <summary>Các mốc báo sắp hết hạn đã hiện (bấm Đã hiểu), dạng "&lt;hết hạn&gt;|&lt;số ngày&gt;".</summary>
        public List<string> ShownWarnings { get; set; } = new List<string>();

        /// <summary>Dữ liệu gửi cho chủ plugin lần gần nhất (JSON, không có nonce, không có key), để khách xem lại.</summary>
        public string? LastSentJson { get; set; }

        public DateTime? LastSentUtc { get; set; }

        /// <summary>Tên liên hệ của chủ plugin lần gần nhất máy chủ báo (đã làm sạch), để hiện khi mất mạng hay mã ngoại tuyến cũ không có. Không ký; chỉ là chữ hiện.</summary>
        public string? LastContactName { get; set; }

        /// <summary>Zalo / số điện thoại lần gần nhất máy chủ báo (đã làm sạch).</summary>
        public string? LastContactPhone { get; set; }

        /// <summary>Bản mới nhất lần gần nhất máy chủ báo (đúng dạng x.y.z).</summary>
        public string? LastLatestVersion { get; set; }

        /// <summary>Nhớ liên hệ và bản mới nhất từ một trạng thái máy đã kiểm chữ ký. Trường máy chủ không gửi (bản cũ) thì giữ nguyên bản nhớ.</summary>
        internal void RememberServerInfo(MachineRecord machine)
        {
            if (machine.ContactReported)
            {
                LastContactName = machine.Contact?.Name;
                LastContactPhone = machine.Contact?.Phone;
            }

            if (machine.LatestVersionReported)
            {
                LastLatestVersion = machine.LatestVersion;
            }
        }

        public DeviceState Clone() => new DeviceState
        {
            EnvelopeContent = EnvelopeContent,
            EnvelopeSignature = EnvelopeSignature,
            MaxSeenUtc = MaxSeenUtc,
            LastCheckUtc = LastCheckUtc,
            ShownMessages = new List<string>(ShownMessages),
            ShownWarnings = new List<string>(ShownWarnings),
            LastSentJson = LastSentJson,
            LastSentUtc = LastSentUtc,
            LastContactName = LastContactName,
            LastContactPhone = LastContactPhone,
            LastLatestVersion = LastLatestVersion,
        };

        internal static void Remember(List<string> list, string id)
        {
            if (!list.Contains(id))
            {
                list.Add(id);
                while (list.Count > DeviceLimits.MaxRememberedIds)
                {
                    list.RemoveAt(0);
                }
            }
        }

        internal string ToJson()
        {
            JsonValue root = JsonValue.NewObject()
                .Add("v", 1)
                .Add("noiDung", EnvelopeContent)
                .Add("chuKy", EnvelopeSignature)
                .Add("lonNhatTungThay", Format(MaxSeenUtc))
                .Add("lanHoiCuoi", Format(LastCheckUtc))
                .Add("tinDaHien", JsonValue.ArrayOf(ShownMessages))
                .Add("baoHanDaHien", JsonValue.ArrayOf(ShownWarnings))
                .Add("duLieuGuiGanNhat", LastSentJson)
                .Add("guiGanNhatLuc", Format(LastSentUtc))
                .Add("lienHeTen", LastContactName)
                .Add("lienHeSo", LastContactPhone)
                .Add("banMoiNhatLanTruoc", LastLatestVersion);
            return root.ToJson();
        }

        internal static DeviceState FromJson(string? text)
        {
            var state = new DeviceState();
            if (text == null || !JsonParser.TryParse(text, DeviceLimits.MaxStateFileChars, out JsonValue root) || root.Kind != JsonKind.Object || root["v"].AsInt64 != 1)
            {
                return state;
            }

            state.EnvelopeContent = root["noiDung"].AsString;
            state.EnvelopeSignature = root["chuKy"].AsString;
            state.MaxSeenUtc = DeviceReply.ParseTime(root["lonNhatTungThay"]);
            state.LastCheckUtc = DeviceReply.ParseTime(root["lanHoiCuoi"]);
            state.ShownMessages = root["tinDaHien"].Items.Select(i => i.AsString).Where(s => s != null).Select(s => s!).Take(DeviceLimits.MaxRememberedIds).ToList();
            state.ShownWarnings = root["baoHanDaHien"].Items.Select(i => i.AsString).Where(s => s != null).Select(s => s!).Take(DeviceLimits.MaxRememberedIds).ToList();
            state.LastSentJson = root["duLieuGuiGanNhat"].AsString;
            state.LastSentUtc = DeviceReply.ParseTime(root["guiGanNhatLuc"]);

            // Chữ không ký: đọc lại qua cùng bộ làm sạch và giới hạn như chữ từ máy chủ (sửa file không đưa được chữ dài hay ký tự lạ lên giao diện).
            DeviceContactInfo? contact = DeviceContactInfo.Create(root["lienHeTen"].AsString, root["lienHeSo"].AsString);
            state.LastContactName = contact?.Name;
            state.LastContactPhone = contact?.Phone;
            string? latest = root["banMoiNhatLanTruoc"].AsString;
            state.LastLatestVersion = VersionComparison.IsValidLatest(latest) ? latest : null;
            return state;
        }

        internal static string? Format(DateTime? utc) =>
            utc?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    /// <summary>Nơi nhớ <see cref="DeviceState"/>.</summary>
    public interface IDeviceStateStore
    {
        /// <summary>Đọc bản mới nhất (phiên Revit khác có thể vừa ghi). Lỗi thì trả trạng thái rỗng.</summary>
        DeviceState Read();

        /// <summary>Đọc – sửa – ghi trong khoá (hai phiên Revit không ghi đè nhau). Trả bản sau khi sửa.</summary>
        DeviceState Update(Action<DeviceState> change);
    }

    /// <summary>Nhớ trong bộ nhớ (test, hoặc khi thư mục không dùng được).</summary>
    public sealed class MemoryDeviceStateStore : IDeviceStateStore
    {
        private readonly object _gate = new object();
        private DeviceState _state = new DeviceState();

        public int Writes { get; private set; }

        public DeviceState Read()
        {
            lock (_gate)
            {
                return _state.Clone();
            }
        }

        public DeviceState Update(Action<DeviceState> change)
        {
            lock (_gate)
            {
                DeviceState copy = _state.Clone();
                change(copy);
                _state = copy;
                Writes++;
                return copy.Clone();
            }
        }
    }

    /// <summary>
    /// File <c>%LocalAppData%\AIchatREVIT\thiet-bi\trang-thai.json</c>. Hai phiên Revit (hai đời, hai cửa sổ) cùng ghi: mỗi lần
    /// ghi giữ file khoá <c>trang-thai.lock</c> (mở độc quyền, chờ tối đa <see cref="DeviceLimits.StateLockWait"/>), ghi ra
    /// file tạm rồi đổi tên nên không bao giờ để lại file dở. File hỏng thì coi như chưa có trạng thái (Chờ duyệt).
    /// <para>
    /// Hai chỗ từng làm mất dòng ghi khi hai bên ghi dồn dập (test <c>TwoRevitSessions_ShareOneStateFile</c> lúc đạt lúc hỏng
    /// trên Windows, 14/12/2026): (1) khoá file không công bằng: bên đang ghi liên tục mở lại khoá ngay khi vừa nhả, bên kia
    /// chỉ thử lại sau mỗi 20 ms nên có thể đói tới hết hạn rồi bị bỏ lượt; trong cùng một tiến trình nay xếp hàng theo thứ tự
    /// đến (<see cref="FairGate"/>), giữa hai tiến trình vẫn dùng khoá file; (2) đọc file lỗi tạm thời (phần mềm quét virus,
    /// file đang được đổi tên) bị coi là "chưa có trạng thái" rồi ghi đè: nay đọc lại vài lần, vẫn lỗi thì không ghi.
    /// </para>
    /// </summary>
    public sealed class DeviceStateFile : IDeviceStateStore
    {
        public const string FolderName = "thiet-bi";
        public const string FileName = "trang-thai.json";
        public const string LockFileName = "trang-thai.lock";

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, FairGate> Gates =
            new System.Collections.Concurrent.ConcurrentDictionary<string, FairGate>(StringComparer.OrdinalIgnoreCase);

        private readonly TimeSpan _lockWait;
        private readonly FairGate _gate;

        public DeviceStateFile(string addinDataDirectory)
            : this(addinDataDirectory, DeviceLimits.StateLockWait)
        {
        }

        /// <summary>Cho test: chờ khoá ngắn hơn mặc định để thử "chờ quá hạn" mà không phải đợi lâu.</summary>
        public DeviceStateFile(string addinDataDirectory, TimeSpan lockWait)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            Folder = System.IO.Path.Combine(addinDataDirectory, FolderName);
            Path = System.IO.Path.Combine(Folder, FileName);
            _lockWait = lockWait;
            _gate = Gates.GetOrAdd(System.IO.Path.GetFullPath(Path), _ => new FairGate());
        }

        public string Folder { get; }

        public string Path { get; }

        public DeviceState Read()
        {
            try
            {
                return File.Exists(Path) ? DeviceState.FromJson(ReadTextWithRetry(DateTime.UtcNow + TimeSpan.FromMilliseconds(200))) : new DeviceState();
            }
            catch (Exception)
            {
                return new DeviceState();
            }
        }

        public DeviceState Update(Action<DeviceState> change)
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }

            Directory.CreateDirectory(Folder);
            DateTime deadline = DateTime.UtcNow + _lockWait;
            bool inGate = _gate.Enter(_lockWait);
            try
            {
                using (FileStream? held = inGate ? AcquireLock(deadline) : null)
                {
                    DeviceState? state = held == null ? null : ReadForUpdate(deadline);
                    if (state == null)
                    {
                        // Không giành được khoá (phiên khác treo giữ khoá) hoặc file đang đọc không được: không ghi để khỏi
                        // đè dữ liệu của phiên đó. Trả bản đọc được (nếu có) để chỗ gọi vẫn chạy tiếp.
                        DeviceState fallback = Read();
                        change(fallback);
                        return fallback;
                    }

                    change(state);
                    Write(state.ToJson());
                    return state;
                }
            }
            finally
            {
                if (inGate)
                {
                    _gate.Exit();
                }
            }
        }

        /// <summary>Bản trong file để sửa. File chưa có hoặc nội dung hỏng thì là trạng thái rỗng; file không mở được thì null.</summary>
        private DeviceState? ReadForUpdate(DateTime deadline)
        {
            if (!File.Exists(Path))
            {
                return new DeviceState();
            }

            string? text;
            try
            {
                text = ReadTextWithRetry(deadline);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }

            try
            {
                return DeviceState.FromJson(text);
            }
            catch (Exception)
            {
                return new DeviceState();
            }
        }

        private string? ReadTextWithRetry(DateTime deadline)
        {
            while (true)
            {
                try
                {
                    return ReadText();
                }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && File.Exists(Path))
                {
                    if (DateTime.UtcNow >= deadline)
                    {
                        throw;
                    }

                    Thread.Sleep(10);
                }
            }
        }

        private string? ReadText()
        {
            using (var stream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length > DeviceLimits.MaxStateFileChars * 4L)
                {
                    return null;
                }

                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        private FileStream? AcquireLock(DateTime deadline)
        {
            string lockPath = System.IO.Path.Combine(Folder, LockFileName);
            int denied = 0;
            while (true)
            {
                try
                {
                    return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Windows đôi khi báo "từ chối truy cập" thay cho "đang bị dùng" (file vừa được mở / đóng); thử lại vài lần
                    // rồi mới coi là thư mục không ghi được.
                    if (ex is UnauthorizedAccessException && ++denied > 5)
                    {
                        return null;
                    }

                    if (DateTime.UtcNow >= deadline)
                    {
                        return null;
                    }

                    Thread.Sleep(5);
                }
            }
        }

        private void Write(string json)
        {
            string temporary = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(Path))
                        {
                            File.Replace(temporary, Path, null);
                        }
                        else
                        {
                            File.Move(temporary, Path);
                        }

                        return;
                    }
                    catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 5)
                    {
                        // Phần mềm quét virus hay trình lập chỉ mục có thể giữ file một lúc: thử lại.
                        Thread.Sleep(20 * attempt);
                    }
                }
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }

        /// <summary>Khoá trong một tiến trình, xếp hàng theo thứ tự đến (bên chờ lâu nhất được vào trước), có hạn chờ.</summary>
        private sealed class FairGate
        {
            private readonly object _sync = new object();
            private readonly LinkedList<Waiter> _queue = new LinkedList<Waiter>();
            private bool _held;

            public bool Enter(TimeSpan wait)
            {
                Waiter waiter;
                lock (_sync)
                {
                    if (!_held && _queue.Count == 0)
                    {
                        _held = true;
                        return true;
                    }

                    waiter = new Waiter();
                    waiter.Node = _queue.AddLast(waiter);
                }

                try
                {
                    if (waiter.Signal.Wait(wait))
                    {
                        return true;
                    }
                }
                finally
                {
                    lock (_sync)
                    {
                        if (!waiter.Granted && waiter.Node != null && waiter.Node.List != null)
                        {
                            _queue.Remove(waiter.Node);
                        }
                    }
                }

                // Hết hạn: nếu đúng lúc đó được trao khoá thì vẫn tính là đã vào.
                lock (_sync)
                {
                    return waiter.Granted;
                }
            }

            public void Exit()
            {
                lock (_sync)
                {
                    if (_queue.Count > 0)
                    {
                        Waiter next = _queue.First!.Value;
                        _queue.RemoveFirst();
                        next.Granted = true;
                        next.Signal.Release();
                    }
                    else
                    {
                        _held = false;
                    }
                }
            }

            private sealed class Waiter
            {
                public readonly SemaphoreSlim Signal = new SemaphoreSlim(0);
                public LinkedListNode<Waiter>? Node;
                public bool Granted;
            }
        }
    }

    /// <summary>
    /// File nhỏ cho bộ cài báo "đã gỡ" (installer/AIchatREVIT.iss đọc lúc gỡ): <c>thiet-bi\bao-go.txt</c>, mỗi dòng
    /// <c>khoá=giá trị</c>, chữ ASCII. Chỉ ghi khi đã nối máy chủ. Bộ cài kiểm dạng mã máy và link trước khi dùng.
    /// </summary>
    public static class UninstallReportFile
    {
        public const string FileName = "bao-go.txt";

        public static string Compose(string machineCode, Uri webApp, string addinVersion) =>
            "maMay=" + machineCode + "\r\nlink=" + webApp.AbsoluteUri + "\r\nphienBan=" + (DeviceVersion.IsValid(addinVersion) ? addinVersion : string.Empty) + "\r\n";

        /// <summary>Ghi (chỉ khi nội dung khác). Lỗi thì bỏ qua: bộ cài không báo được "đã gỡ" là chuyện nhỏ.</summary>
        public static void Write(string folder, string machineCode, Uri webApp, string addinVersion)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string path = System.IO.Path.Combine(folder, FileName);
                string text = Compose(machineCode, webApp, addinVersion);
                if (File.Exists(path) && File.ReadAllText(path, Encoding.ASCII) == text)
                {
                    return;
                }

                File.WriteAllText(path, text, Encoding.ASCII);
            }
            catch (Exception)
            {
                // Không ghi được: bỏ qua.
            }
        }
    }
}
