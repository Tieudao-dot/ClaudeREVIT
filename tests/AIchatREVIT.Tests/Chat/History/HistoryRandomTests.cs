using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AIchatREVIT.Chat;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.ViewModels;
using AIchatREVIT.Tests.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>
    /// Thử ngẫu nhiên có mô hình đối chiếu cho lịch sử trò chuyện: chuỗi thao tác (mở / đổi dự án, gửi, cuộc mới, mở lại, xoá cuộc,
    /// Save As, đóng dự án, giữ / nhả file, tắt / bật lưu, đóng Revit đàng hoàng hay đột ngột, hai nút xoá, hai cửa sổ xen kẽ) với hạt
    /// giống cố định. Sau mỗi bước kiểm: (B1) file đang bị giữ không đổi một byte; (B2) câu khách đã nằm trên đĩa thì còn trên đĩa,
    /// trừ khi khách xoá hoặc rơi vào ca đã chấp nhận (tin chưa ghi được khi đóng Revit; dự án khác đè lên lúc lịch sử ở đó tắt / bận).
    /// Đóng Revit bình thường (không file nào bị giữ, đang bật lưu) thì mọi câu đã gửi ở dự án đã lưu phải lên đĩa.
    /// </summary>
    /// <remarks>
    /// Chưa thử ở đây: đổi dự án lúc thẻ xác nhận xoá đang mở; hai cửa sổ kèm tắt / bật lưu; file khác chép đè lúc lịch sử bận. Ba
    /// đường đó có lỗi đang chờ chủ dự án chọn cách sửa (docs/ban-giao/ux3-test.md).
    /// </remarks>
    public sealed class HistoryRandomTests
    {

        private sealed class Yes : IChatPrompts { public bool Confirm(string t, string m, string c, string x) => true; }
        private sealed class Doc { public string Rk = ""; public string Guid = ""; public string? Path; public HashSet<string> Said = new HashSet<string>(); }

        private sealed class World : IDisposable
        {
            public readonly TempDirectory Temp = new TempDirectory();
            public readonly Random R;
            public readonly List<string> Log = new List<string>();
            private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
            private QueuedUiDispatcher _q = null!; private FakeSessionBackend _b = null!; private ChatViewModel _chat = null!; private ChatHistoryController _h = null!;
            private ChatHistoryStore _store = null!;
            private MemoryChatHistorySettings _settings = new MemoryChatHistorySettings(true);
            private readonly List<Doc> _docs = new List<Doc>();
            private Doc? _active;
            private int _rk, _msg, _guid;
            private readonly string[] _paths = { @"C:\A.rvt", @"C:\B.rvt", @"C:\C.rvt" };
            private readonly Dictionary<string, string> _fileGuid = new Dictionary<string, string>();
            private readonly Dictionary<string, FileStream> _held = new Dictionary<string, FileStream>();
            private readonly Dictionary<string, byte[]> _heldBytes = new Dictionary<string, byte[]>();
            private HashSet<string> _durable = new HashSet<string>();
            public readonly HashSet<string> Deleted = new HashSet<string>(), Excused = new HashSet<string>(); public HashSet<string> Must = new HashSet<string>();
            private readonly object?[]?[] _wins = new object?[]?[2]; private int _cur; private readonly bool _two;
            private object?[] Pack() => new object?[] { _q, _b, _chat, _h, _store, _docs.ToList(), _active, Must, _settings };
            private void Unpack(object?[] w) { _q = (QueuedUiDispatcher)w[0]!; _b = (FakeSessionBackend)w[1]!; _chat = (ChatViewModel)w[2]!; _h = (ChatHistoryController)w[3]!; _store = (ChatHistoryStore)w[4]!; _docs.Clear(); _docs.AddRange((List<Doc>)w[5]!); _active = (Doc?)w[6]; Must = (HashSet<string>)w[7]!; _settings = (MemoryChatHistorySettings)w[8]!; }
            private void SwitchWin()
            {
                _wins[_cur] = Pack(); _cur = 1 - _cur;
                if (_wins[_cur] == null) { _settings = new MemoryChatHistorySettings(true); Must = new HashSet<string>(); Boot(); } else Unpack(_wins[_cur]!);
                Log.Add("== window " + _cur);
            }
            
            public World(int seed, bool twoWindows) { _two = twoWindows; R = new Random(seed); foreach (string p in _paths) _fileGuid[p] = NewGuid(); Boot(); }
            private string NewGuid() => "6f1c2a3b-0000-4000-8000-" + (++_guid).ToString("x12");

            private void Boot()
            {
                _q = new QueuedUiDispatcher(); _b = new FakeSessionBackend();
                _chat = new ChatViewModel(_b, _q, null, new Yes());
                _store = new ChatHistoryStore(Temp.Path, () => _now);
                // Test tự giữ file thì không chờ; không giữ gì thì chờ thật (file bận thoáng qua do máy CI, vd trình diệt virus).
                _store.Pause = d => { if (_held.Count == 0) System.Threading.Thread.Sleep(d); };
                _h = new ChatHistoryController(_store, _settings, _b);
                _chat.AttachHistory(_h);
                _docs.Clear(); _active = null;
            }

            private ProjectIdentity Id(Doc d) => ProjectIdentity.From(new DocumentFacts { RuntimeKey = d.Rk, PathName = d.Path, CreationGuid = d.Guid, Title = "t" });
            private string CodeOf(string path) => ProjectIdentity.From(new DocumentFacts { RuntimeKey = "x", PathName = path }).HistoryCode!;
            private string FileOf(string path) => new ChatHistoryStore(Temp.Path).PathOf(CodeOf(path));

            private static object Get(object o, string name) =>
                (o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.GetValue(o))
                ?? o.GetType().GetProperty(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)!.GetValue(o)!;

            private static IEnumerable<string> Texts(IEnumerable<ChatHistoryMessage> m) => m.Where(x => x.Role == HistoryRole.User).Select(x => x.Text);

            private static IEnumerable<string> TextsOfFile(string f)
            {
                using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(s);
                return System.Text.RegularExpressions.Regex.Matches(sr.ReadToEnd(), "\"text\":\"(m\\d+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value).ToList();
            }

            private HashSet<string> Disk()
            {
                var set = new HashSet<string>();
                string dir = _store.Directory;
                if (!Directory.Exists(dir)) return set;
                foreach (string f in Directory.GetFiles(dir))
                {
                    if (_held.Values.Any(h => h.Name == f)) { set.UnionWith(System.Text.RegularExpressions.Regex.Matches(Encoding.UTF8.GetString(_heldBytes[f]), "\"text\":\"(m\\d+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value)); continue; }
                    set.UnionWith(TextsOfFile(f));
                }
                return set;
            }

            private void Release(string path)
            {
                string f = FileOf(path);
                if (!_held.TryGetValue(path, out var s)) return;
                s.Dispose(); _held.Remove(path); _heldBytes.Remove(f);
            }

            private void Fail(string why) => throw new Xunit.Sdk.XunitException(why + "\n" + string.Join("\n", Log));

            private void Check()
            {
                foreach (var kv in _held)
                {
                    string f = FileOf(kv.Key);
                    byte[] now;
                    if (!File.Exists(f)) Fail("B1: file đang giữ bị xoá " + kv.Key);
                    kv.Value.Position = 0; var ms = new MemoryStream(); kv.Value.CopyTo(ms); now = ms.ToArray();
                    // đọc lại theo đường dẫn: thay file (rename) không đổi nội dung handle cũ
                    var h = kv.Value; h.Dispose();
                    now = File.ReadAllBytes(f);
                    if (!now.SequenceEqual(_heldBytes[f])) Fail("B1: file đang giữ bị đổi " + kv.Key);
                    _reopen.Add(kv.Key);
                }
                foreach (string p in _reopen) _held[p] = new FileStream(FileOf(p), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                _reopen.Clear();
                var disk = Disk();
                var lost = _durable.Where(t => !disk.Contains(t) && !Deleted.Contains(t) && !Excused.Contains(t)).ToList();
                if (lost.Count > 0) Fail("B2: mất khỏi đĩa: " + string.Join(",", lost));
                _durable = disk;
            }
            private readonly List<string> _reopen = new List<string>();

            private IList Unsaved => (IList)Get(_h, "_unsaved");

            private void ExcuseMemory(IEnumerable<string> texts) { var d = Disk(); Excused.UnionWith(texts.Where(t => !d.Contains(t))); }

            private void SyncOtherFile(string path)
            {
                // Lịch sử ở đường dẫn còn mang mã tạo file cũ (Save As lúc file lịch sử bận / tắt lưu): quy tắc đã chốt là bỏ.
                string f = FileOf(path);
                if (_held.ContainsKey(path) || !File.Exists(f)) return;
                string text = File.ReadAllText(f);
                var m = System.Text.RegularExpressions.Regex.Match(text, "^\\{\"format\":1,\"creationGuid\":\"([^\"]+)\"");
                if (m.Success && m.Groups[1].Value != _fileGuid[path]) { Excused.UnionWith(TextsOfFile(f)); }
            }

            private void CloseDoc(Doc d)
            {
                Log.Add("close " + d.Rk);
                if (!_settings.Enabled || d.Path == null) Excused.UnionWith(d.Said.Where(t => !Disk().Contains(t)));
                if (!_settings.Enabled || d.Path == null) Must.ExceptWith(d.Said);
                _h.CloseDocument(d.Rk); _q.Pump();
                _docs.Remove(d); if (_active == d) _active = null;
            }

            public void Restart(bool graceful)
            {
                Log.Add("restart graceful=" + graceful + " held=" + string.Join(",", _held.Keys) + " on=" + _settings.Enabled);
                bool clean = graceful && _held.Count == 0 && _settings.Enabled;
                foreach (Doc d in _docs.Where(d => d.Path == null)) { Excused.UnionWith(d.Said); Must.ExceptWith(d.Said); }
                if (graceful) { _h.Flush(); _q.Pump(); }
                Check();
                if (clean)
                {
                    var disk = Disk();
                    var missing = Must.Where(t => !disk.Contains(t) && !Deleted.Contains(t) && !Excused.Contains(t)).ToList();
                    if (missing.Count > 0) Fail("B2: đóng Revit bình thường mà chưa lên đĩa: " + string.Join(",", missing));
                }
                else { ExcuseMemory(Must.ToList()); }
                Must.ExceptWith(Excused);
                Boot();
            }

            public void Step()
            {
                if (_two && R.Next(6) == 0) SwitchWin();
                int op = R.Next(100);
                string path = _paths[R.Next(3)];
                if (op < 14) // mở / chọn dự án
                {
                    Doc? d = _docs.FirstOrDefault(x => x.Path == path);
                    bool unsaved = R.Next(8) == 0;
                    if (_docs.Count > 0 && R.Next(2) == 0) d = _docs[R.Next(_docs.Count)];
                    else if (unsaved) { d = new Doc { Rk = "doc:" + (++_rk), Guid = NewGuid() }; _docs.Add(d); }
                    else if (d == null) { SyncOtherFile(path); d = new Doc { Rk = "doc:" + (++_rk), Guid = _fileGuid[path], Path = path }; _docs.Add(d); }
                    Log.Add("activate " + d.Rk + " " + d.Path);
                    _active = d; _h.ActivateDocument(Id(d)); _q.Pump();
                }
                else if (op < 36)
                {
                    if (_active == null || _msg >= 40) return;
                    string t = "m" + (++_msg);
                    Log.Add("say " + t + " @" + _active.Rk + " " + _active.Path);
                    _chat.InputText = t; _chat.Send(); _chat.CurrentTurn.GetAwaiter().GetResult(); _q.Pump();
                    _active.Said.Add(t); Must.Add(t);
                }
                else if (op < 42) { Log.Add("new"); _chat.NewConversation(); _q.Pump(); }
                else if (op < 48)
                {
                    var list = (List<ArchivedConversation>)Get(Get(_h, "_active"), "Archived");
                    if (list.Count == 0) return;
                    int i = R.Next(list.Count);
                    if (op < 45) { Log.Add("open " + i); _h.OpenConversation(list[i].Id); }
                    else
                    {
                        Log.Add("delete " + i + " " + string.Join(",", Texts(list[i].Messages)));
                        Deleted.UnionWith(Texts(list[i].Messages));
                        _h.Conversations.IsOpen = true;
                        _h.Conversations.Rows.Where(x => !x.IsCurrent).ElementAt(i).DeleteCommand.Execute(null);
                        _h.Conversations.IsOpen = false;
                    }
                    _q.Pump();
                }
                else if (op < 60) // Save As
                {
                    if (_active == null || _docs.Any(x => x != _active && x.Path == path)) return;
                    if (_two && _wins[1 - _cur] != null && ((List<Doc>)_wins[1 - _cur]![5]!).Any(x => x.Path == path)) return;
                    if (_fileGuid[path] != _active.Guid && (!_settings.Enabled || _held.ContainsKey(path)) && File.Exists(FileOf(path)))
                    { // đè lên dự án khác lúc lịch sử ở đó tắt / bận: ghi nhận riêng
                        var bytes = _held.ContainsKey(path) ? _heldBytes[FileOf(path)] : File.ReadAllBytes(FileOf(path));
                        Excused.UnionWith(System.Text.RegularExpressions.Regex.Matches(Encoding.UTF8.GetString(bytes), "\"text\":\"(m\\d+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value));
                    }
                    _active.Path = path; _fileGuid[path] = _active.Guid;
                    Log.Add("saveas " + _active.Rk + " " + path);
                    _h.DocumentIdentityChanged(Id(_active)); _q.Pump();
                }
                else if (op < 68) { if (_docs.Count > 0) CloseDoc(_docs[R.Next(_docs.Count)]); }
                else if (op < 76)
                {
                    if (_held.ContainsKey(path) || !File.Exists(FileOf(path))) return;
                    Log.Add("hold " + path);
                    _heldBytes[FileOf(path)] = File.ReadAllBytes(FileOf(path));
                    _held[path] = new FileStream(FileOf(path), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                }
                else if (op < 86) { if (_held.Count > 0) { string p = _held.Keys.ElementAt(R.Next(_held.Count)); Log.Add("release " + p); Release(p); } }
                else if (op < 89) { if (_two) return; _h.ToggleEnabledCommand.Execute(null); _q.Pump(); Log.Add("toggle on=" + _settings.Enabled); }
                else if (op < 95) { bool g = R.Next(4) != 0; if (R.Next(2) == 0) foreach (string p in _held.Keys.ToList()) Release(p); Restart(g); return; }
                else if (op < 97)
                {
                    if (_active?.Path == null) return;
                    foreach (string p in _held.Keys.ToList()) Release(p);
                    Log.Add("clearproject " + _active.Path);
                    var f = FileOf(_active.Path);
                    if (File.Exists(f)) Deleted.UnionWith(TextsOfFile(f));
                    Deleted.UnionWith(_active.Said);
                    object a = Get(_h, "_active");
                    Deleted.UnionWith(Texts((List<ChatHistoryMessage>)Get(a, "Messages")));
                    Deleted.UnionWith(((List<ArchivedConversation>)Get(a, "Archived")).SelectMany(x => Texts(x.Messages)));
                    foreach (object u in Unsaved) if (((ProjectIdentity)Get(u, "Identity")).HistoryCode == CodeOf(_active.Path))
                        { Deleted.UnionWith(Texts((List<ChatHistoryMessage>)Get(u, "Messages"))); Deleted.UnionWith(((List<ArchivedConversation>)Get(u, "Archived")).SelectMany(x => Texts(x.Messages))); }
                    _h.ClearProjectCommand.Execute(null); _q.Pump();
                }
                else if (op < 98)
                {
                    foreach (string p in _held.Keys.ToList()) Release(p);
                    Log.Add("clearall");
                    for (int i = 1; i <= _msg; i++) Deleted.Add("m" + i);
                    _h.ClearAllCommand.Execute(null); _q.Pump();
                }
                Check();
            }

            public void Dispose()
            {
                foreach (var s in _held.Values) s.Dispose();
                Temp.Dispose();
            }
        }

        [Fact]
        public void OneRevitWindow_RandomSequences_LoseNothing() => Run(1, 150, twoWindows: false);

        [Fact]
        public void TwoRevitWindows_RandomSequences_LoseNothing() => Run(1, 80, twoWindows: true);

        private static void Run(int from, int count, bool twoWindows)
        {
            for (int seed = from; seed < from + count; seed++)
            {
                using var world = new World(seed, twoWindows);
                try
                {
                    for (int i = 0; i < 60; i++) world.Step();
                    world.Restart(true);
                }
                catch (Exception e)
                {
                    throw new Xunit.Sdk.XunitException("Hạt giống " + seed + ": " + e + "\n" + string.Join("\n", world.Log));
                }
            }
        }
    }
}
