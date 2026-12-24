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
    /// Chế độ mở rộng (test độc lập đợt 1 "Lịch sử trò chuyện") thêm: tắt / bật lưu ở cả hai cửa sổ, thư mục lịch sử thành lối tắt,
    /// và (B3) câu đã được báo là xoá thì không nằm trên đĩa lần nào nữa, ở bất cứ cửa sổ nào (xoá lẻ một cuộc: chỉ một cửa sổ, đợt 3).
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
            public bool Extended;
            public bool CopyOver; // thêm thao tác "chép file khác đè lên đường dẫn" (test độc lập đợt 2, mục 1)
            public int Copies;
            public bool Broken; // thêm thao tác "file lịch sử bị hỏng" (chốt 23/12/2026: file hỏng không đè bản giữ còn đọc được)
            public int Skipped; // số lần không cất file hỏng vì bản giữ còn quý
            private const string BrokenItem = "{\"id\":\"hong\"}"; // cuộc cất thiếu mọi thứ: file thành hỏng một phần
            private readonly Dictionary<string, string> _keptBefore = new Dictionary<string, string>();

            /// <summary>Đĩa hỏng: thành rác (câu trong đó mất vì bên ngoài) hoặc hỏng một phần (phần đọc được còn nguyên).</summary>
            private void Damage(string path)
            {
                string f = FileOf(path);
                if (_linked || _held.ContainsKey(path) || !File.Exists(f)) return;
                string text = File.ReadAllText(f);
                if (R.Next(2) == 0)
                {
                    var held = TextsIn(text).ToList();
                    File.WriteAllText(f, "rac{");
                    ExcuseMemory(held);
                    Log.Add("junk " + path);
                }
                else
                {
                    if (text.Contains(BrokenItem) || !text.EndsWith("}", StringComparison.Ordinal)) return;
                    File.WriteAllText(f, text.Contains("\"archived\":[")
                        ? text.Replace("\"archived\":[", "\"archived\":[" + BrokenItem + ",")
                        : text.Substring(0, text.Length - 1) + ",\"archived\":[" + BrokenItem + "]}");
                    Log.Add("partly " + path);
                }
            }

            private static bool ReadableWhole(string json)
            {
                if (!AIchatREVIT.Json.JsonParser.TryParse(json, (int)HistoryLimits.MaxReadBytes, out var root)) return false;
                return ChatHistoryRecord.FromJson(root, out bool partly) != null && !partly;
            }

            private static bool ReadableWithCustomerText(string json)
            {
                if (!AIchatREVIT.Json.JsonParser.TryParse(json, (int)HistoryLimits.MaxReadBytes, out var root)) return false;
                var record = ChatHistoryRecord.FromJson(root);
                return record != null && Texts(record.Messages.Concat(record.Archived.SelectMany(a => a.Messages))).Any();
            }

            /// <summary>
            /// Bản giữ còn đọc được và có câu của khách không bao giờ bị thay bằng nội dung hỏng: rác, hay bản hỏng một phần mà mọi câu
            /// đọc được đã có trong file chính. Được xoá (nút xoá, dọn) và được thay bằng lịch sử của mã khác chưa nằm trong file chính.
            /// </summary>
            private void CheckKeptCopies()
            {
                foreach (string path in _paths)
                {
                    string f = FileOf(path), kept = f + ".hong";
                    if (!File.Exists(kept)) { _keptBefore.Remove(path); continue; }
                    string now = File.ReadAllText(kept);
                    if (_keptBefore.TryGetValue(path, out var before) && before != now
                        && !before.Contains(BrokenItem) && ReadableWithCustomerText(before))
                    {
                        var main = new HashSet<string>(File.Exists(f) ? TextsOfFileOrHeld(f) : Enumerable.Empty<string>());
                        if (!ReadableWithCustomerText(now) || (now.Contains(BrokenItem) && TextsIn(now).All(main.Contains)))
                        {
                            Fail("file hỏng đè bản giữ còn đọc được " + path);
                        }
                    }

                    _keptBefore[path] = now;
                }
            }
            private int _step;
            private readonly Dictionary<string, int> _saidAt = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, List<string>> _guidsAt = new Dictionary<string, List<string>>();
            private readonly Dictionary<string, (string Text, int Step)> _seenFile = new Dictionary<string, (string, int)>();

            /// <summary>Chuỗi ngắn hay gặp ở lỗi "cuộc kẹt": lịch sử bận, mở bản đang nằm ở đường dẫn, gõ một tin, đóng, nhả file.</summary>
            private void LeaveStuckConversation(string path)
            {
                if (_msg >= 40 || _held.ContainsKey(path) || !File.Exists(FileOf(path)) || _docs.Any(d => d.Path == path)) return;
                CopyFileOver(path);
                Log.Add("stuck " + path);
                _heldBytes[FileOf(path)] = File.ReadAllBytes(FileOf(path));
                _held[path] = new FileStream(FileOf(path), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                var d = new Doc { Rk = "doc:" + (++_rk), Guid = _fileGuid[path], Path = path };
                _docs.Add(d); _active = d; _h.ActivateDocument(Id(d)); _q.Pump();
                string t = "m" + (++_msg);
                _saidAt[t] = _step;
                _chat.InputText = t; SendStep();
                d.Said.Add(t); Must.Add(t);
                CloseDoc(d);
                Check();
                Release(path);
            }

            private void CopyFileOver(string path)
            {
                if (_docs.Any(d => d.Path == path) || (_wins[1 - _cur] != null && ((List<Doc>)_wins[1 - _cur]![5]!).Any(d => d.Path == path)))
                {
                    return;
                }

                if (!_guidsAt.TryGetValue(path, out var guids)) _guidsAt[path] = guids = new List<string> { _fileGuid[path] };
                if (R.Next(2) == 0) { _fileGuid[path] = guids[R.Next(guids.Count)]; }
                else { _fileGuid[path] = NewGuid(); guids.Add(_fileGuid[path]); }
                Copies++;
                Log.Add("copy over " + path + " guid " + _fileGuid[path].Substring(24));
            }

            /// <summary>
            /// Chế độ chép đè: lịch sử của mã tạo file này bị thay bằng của mã khác chỉ hợp lệ khi bên thay có câu khách gõ SAU lần ghi
            /// cuối của lịch sử bị thay. Chỉ mở file (không gõ) mà lịch sử người ta ghi sau đó biến mất thì B2 bắt.
            /// </summary>
            private void ExcuseOnlyTypedReplacements()
            {
                foreach (string path in _paths)
                {
                    string f = FileOf(path);
                    if (!File.Exists(f) || _held.ContainsKey(path)) continue;
                    string now = File.ReadAllText(f);
                    if (_seenFile.TryGetValue(path, out var old))
                    {
                        if (old.Text == now) continue;
                        if (GuidIn(old.Text) != GuidIn(now))
                        {
                            var added = TextsIn(now).Except(TextsIn(old.Text));
                            if (added.Any(t => _saidAt[t] > old.Step))
                            {
                                var left = Disk();
                                Excused.UnionWith(TextsIn(old.Text).Where(t => !left.Contains(t)));
                            }
                        }
                    }

                    _seenFile[path] = (now, _step);
                }
            }

            private static string GuidIn(string json) => System.Text.RegularExpressions.Regex.Match(json, "\"creationGuid\":\"([^\"]+)\"").Groups[1].Value;

            private static IEnumerable<string> TextsIn(string json) =>
                System.Text.RegularExpressions.Regex.Matches(json, "\"text\":\"(m\\d+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value).ToList();
            public int Kept; // số lần giữ bản lịch sử cũ của mã tạo file khác (lỗi F5, S2)
            public int Drops, OverFull; // chế độ đông cuộc: đã bỏ cuộc lúc gửi tin đầu của cuộc mới / đã thấy file dư quá giới hạn
            private readonly List<string> _seeded = new List<string>();

            /// <summary>Đợt 2: mỗi đường dẫn có sẵn gần đủ hoặc hơn số cuộc tối đa, để gộp, Save As và "Cuộc mới" chạm giới hạn.</summary>
            public void Crowd()
            {
                int next = 1000;
                foreach (string path in _paths)
                {
                    var record = new ChatHistoryRecord { CreationGuid = _fileGuid[path], LastOpened = _now };
                    int count = HistoryLimits.MaxConversationsPerFile - 2 + R.Next(6);
                    for (int i = 0; i < count; i++)
                    {
                        string text = "m" + (++next);
                        _seeded.Add(text);
                        var conversation = new ArchivedConversation(next.ToString("x32"), text, _now);
                        conversation.Messages.Add(new ChatHistoryMessage(HistoryRole.User, text));
                        record.Archived.Add(conversation);
                    }

                    Directory.CreateDirectory(_store.Directory);
                    File.WriteAllBytes(FileOf(path), ChatHistoryStore.Serialize(record));
                }

                _durable = Disk();
            }

            /// <summary>Cuộc đang mở vừa tạo bằng "Cuộc mới" mà khách chưa gửi tin: mô hình đối chiếu riêng, không đọc cờ của bộ điều khiển.</summary>
            private readonly HashSet<object> _fresh = new HashSet<object>();

            private List<ArchivedConversation> ArchivedNow() => ((List<ArchivedConversation>)Get(Get(_h, "_active"), "Archived")).ToList();

            /// <summary>Bỏ đúng <paramref name="expected"/> cuộc cũ nhất. Mọi chỗ khác mất cuộc đều bị B2 bắt.</summary>
            private void ExpectDropped(List<ArchivedConversation> before, int expected, string step)
            {
                var after = ArchivedNow().Select(a => a.Id).ToList();
                var gone = before.Where(a => !after.Contains(a.Id)).ToList();
                if (gone.Count != expected || (expected == 1 && !ReferenceEquals(gone[0], before[before.Count - 1])))
                {
                    Fail(step + ": mong bỏ " + expected + " cuộc cũ nhất, đã bỏ " + gone.Count + " trên " + before.Count);
                }

                Drops += gone.Count;
                Excused.UnionWith(gone.SelectMany(a => Texts(a.Messages)));
            }

            private void NewConversationStep()
            {
                _q.Pump();
                var before = ArchivedNow();
                bool said = _chat.Messages.Any(m => m.Role == ChatRole.User);
                _chat.NewConversation();
                var after = ArchivedNow().Select(a => a.Id).ToList();
                if (before.Any(a => !after.Contains(a.Id)) || after.Count != before.Count + (said ? 1 : 0))
                {
                    Fail("cuộc mới: không được bỏ cuộc nào, trước " + before.Count + " sau " + after.Count);
                }

                _fresh.Add(Get(_h, "_active"));
                _q.Pump();
            }

            /// <summary>Gửi tin: tin đầu của cuộc mới bỏ đúng 0 hoặc 1 cuộc; mọi tin khác không bỏ.</summary>
            private void SendStep()
            {
                var before = ArchivedNow();
                bool first = _fresh.Remove(Get(_h, "_active")) && !_chat.Messages.Any(m => m.Role == ChatRole.User);
                _chat.Send();
                if (_chat.IsRunning)
                {
                    ExpectDropped(before, first && before.Count >= HistoryLimits.MaxConversationsPerFile ? 1 : 0, "gửi tin");
                }

                _chat.CurrentTurn.GetAwaiter().GetResult(); _q.Pump();
            }
            private readonly HashSet<string> _gone = new HashSet<string>(); // "Xoá toàn bộ": không file nào được có lại
            private readonly Dictionary<string, HashSet<string>> _goneFrom = new Dictionary<string, HashSet<string>>(); // theo từng file

            private void GoneFrom(string file, IEnumerable<string> texts)
            {
                if (!_goneFrom.TryGetValue(file, out var set)) _goneFrom[file] = set = new HashSet<string>();
                set.UnionWith(texts);
            }
            private bool _linked;

            private HashSet<string> Elsewhere(string? file)
            {
                var set = new HashSet<string>();
                if (Directory.Exists(_store.Directory))
                    foreach (string f in Directory.GetFiles(_store.Directory)) if (f != file) set.UnionWith(TextsOfFileOrHeld(f));
                return set;
            }

            private IEnumerable<string> MemoryTexts(object conversation) =>
                Texts((List<ChatHistoryMessage>)Get(conversation, "Messages"))
                    .Concat(((List<ArchivedConversation>)Get(conversation, "Archived")).SelectMany(x => Texts(x.Messages)));

            /// <summary>Tin đang nằm trong bộ nhớ (cả hai cửa sổ) dưới tên file khác: bản đó là lịch sử riêng của tên đó, không bị xoá.</summary>
            private HashSet<string> UnderOtherNames(string? code)
            {
                var set = new HashSet<string>();
                var controllers = new List<object> { _h };
                if (_two && _wins[1 - _cur] != null) controllers.Add(_wins[1 - _cur]![3]!);
                foreach (object h in controllers)
                    foreach (object c in ((IDictionary)Get(h, "_conversations")).Values.Cast<object>().Concat(((IList)Get(h, "_unsaved")).Cast<object>()))
                        if (((ProjectIdentity)Get(c, "Identity")).HistoryCode != code) set.UnionWith(MemoryTexts(c));
                return set;
            }

            /// <summary>
            /// Giới hạn đã biết: cuộc đã sang tên file mới mà file cũ đang bị giữ thì không biết file cũ có bị xoá ở cửa sổ kia không,
            /// nên tin trong bộ nhớ đi theo tên mới (và về lại được nếu Save As trở lại).
            /// </summary>
            private void ForgiveWhileTheOldFileIsBusy()
            {
                var controllers = new List<object> { _h };
                if (_two && _wins[1 - _cur] != null) controllers.Add(_wins[1 - _cur]![3]!);
                foreach (object h in controllers)
                    foreach (object c in ((IDictionary)Get(h, "_conversations")).Values.Cast<object>().Concat(((IList)Get(h, "_unsaved")).Cast<object>()))
                    {
                        var stamp = c.GetType().GetProperty("StampCode")!.GetValue(c) as string;
                        if (stamp != null && stamp != ((ProjectIdentity)Get(c, "Identity")).HistoryCode && _held.Keys.Any(p => CodeOf(p) == stamp))
                        {
                            var texts = MemoryTexts(c).ToList();
                            _gone.ExceptWith(texts);
                            foreach (var set in _goneFrom.Values) set.ExceptWith(texts);
                        }
                    }
            }

            private void Unlink()
            {
                if (!_linked) return;
                Directory.Delete(_store.Directory);
                Directory.Move(_store.Directory + "-that", _store.Directory);
                _linked = false;
                Log.Add("unlink");
            }

            private HashSet<ChatMessageViewModel> _seen = new HashSet<ChatMessageViewModel>();
            private void Mark() => _seen = new HashSet<ChatMessageViewModel>(_chat.Messages);
            private bool Said(params string[] notices) => _chat.Messages.Any(m => !_seen.Contains(m) && notices.Contains(m.Text));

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
                // Chế độ chép đè: xem ngay sau mỗi lần thay file, để hai lần ghi trong cùng một bước không bị gộp làm một.
                var replace = _store.Replace;
                _store.Replace = (from, to) =>
                {
                    string? before = to.EndsWith(".json", StringComparison.Ordinal) && File.Exists(to) ? File.ReadAllText(to) : null;
                    replace(from, to);
                    if (before != null) KeptWhenReplacedByAnotherFile(to, before);
                    if (CopyOver) ExcuseOnlyTypedReplacements();
                };
                var copy = _store.CopyReplaced;
                _store.CopyReplaced = (from, to) =>
                {
                    // Bất biến S2 cho phép đúng một đường mất: bản giữ cũ bị bản giữ mới hơn đè.
                    var overwritten = File.Exists(to) ? TextsOfFile(to).ToList() : new List<string>();
                    copy(from, to);
                    Kept++;
                    var left = Disk();
                    Excused.UnionWith(overwritten.Where(t => !left.Contains(t)));
                };
                _store.CopySkipped = (code, why, stamp) => Skipped++;
                _store.Pause = d => { if (_held.Count == 0) System.Threading.Thread.Sleep(d); };
                _h = new ChatHistoryController(_store, _settings, _b);
                _chat.AttachHistory(_h);
                _docs.Clear(); _active = null;
            }

            /// <summary>Bất biến S2: câu bị thay vì mã tạo file khác phải còn ở file mới hay ở bản giữ, trừ khi khách đã xoá.</summary>
            private void KeptWhenReplacedByAnotherFile(string file, string before)
            {
                string after = File.ReadAllText(file);
                if (GuidIn(before).Length == 0 || GuidIn(after).Length == 0 || GuidIn(before) == GuidIn(after)) return;
                var held = new HashSet<string>(TextsIn(after));
                if (File.Exists(file + ".hong")) held.UnionWith(TextsOfFile(file + ".hong"));
                var lost = TextsIn(before).Where(t => !held.Contains(t) && !Deleted.Contains(t)).ToList();
                if (lost.Count > 0) Fail("S2: thay bằng mã khác mà không giữ: " + string.Join(",", lost));
            }

            /// <summary>
            /// Sau khi xoá một cuộc, bản giữ không còn câu nào của nó. Trừ một ca chờ chủ dự án quyết (hạt 1220): cuộc trong bản giữ
            /// còn câu khách nói tiếp SAU cuộc đã xoá thì được giữ, vì gỡ nó là mất câu khách chưa hề xoá.
            /// </summary>
            private void NoKeptCopy(string file, IEnumerable<string> deleted)
            {
                string hong = file + ".hong";
                if (!File.Exists(hong) || !TextsOfFile(hong).Intersect(deleted).Any()) return;
                string json = File.ReadAllText(hong);
                if (ReadableWhole(json) && AIchatREVIT.Json.JsonParser.TryParse(json, (int)HistoryLimits.MaxReadBytes, out var root))
                {
                    ChatHistoryRecord record = ChatHistoryRecord.FromJson(root)!;
                    if (new[] { record.Messages }.Concat(record.Archived.Select(a => a.Messages)).Select(m => Texts(m).ToList())
                        .All(t => !t.Intersect(deleted).Any() || !deleted.Contains(t[t.Count - 1]))) return;
                }

                Fail("S2: bản giữ còn nội dung đã xoá " + file);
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

            private IEnumerable<string> TextsOfFileOrHeld(string f) =>
                _heldBytes.TryGetValue(f, out var bytes)
                    ? System.Text.RegularExpressions.Regex.Matches(Encoding.UTF8.GetString(bytes), "\"text\":\"(m\\d+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value)
                    : TextsOfFile(f);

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
                if (_chat.Messages.Any(m => m.Role == ChatRole.User)) _fresh.Remove(Get(_h, "_active"));
                CheckKeptCopies();
                var disk = Disk();
                if (CopyOver) ExcuseOnlyTypedReplacements();
                if (_seeded.Count > 0) ExcuseReplacedFiles(); // chỉ chế độ đông cuộc: bốn chế độ cũ giữ nguyên điều được kiểm
                var lost = _durable.Where(t => !disk.Contains(t) && !Deleted.Contains(t) && !Excused.Contains(t)).ToList();
                if (lost.Count > 0) Fail("B2: mất khỏi đĩa: " + string.Join(",", lost));
                _durable = disk;
                if (_seeded.Count > 0 && Directory.Exists(_store.Directory)
                    && Directory.GetFiles(_store.Directory, "*.json").Any(f => TextsOfFileOrHeld(f).Count() > HistoryLimits.MaxConversationsPerFile + 1)) OverFull++;
                if (Extended) ForgiveWhileTheOldFileIsBusy();
                var back = _gone.Where(disk.Contains).ToList();
                foreach (var kv in _goneFrom)
                {
                    if (File.Exists(kv.Key)) back.AddRange(TextsOfFileOrHeld(kv.Key).Where(kv.Value.Contains));
                    if (File.Exists(kv.Key + ".hong")) back.AddRange(TextsOfFile(kv.Key + ".hong").Where(kv.Value.Contains));
                }
                if (back.Count > 0) Fail("B3: đã báo xoá mà còn / sống lại: " + string.Join(",", back));
            }
            private readonly List<string> _reopen = new List<string>();

            /// <summary>Lần kiểm trước: file lịch sử nào còn mang mã tạo file của file đã bị chép đè, và chứa những câu nào.</summary>
            private Dictionary<string, List<string>> _stale = new Dictionary<string, List<string>>();

            /// <summary>
            /// Quy tắc đã chốt: lịch sử của file không còn ở đường dẫn bị bỏ khi file đang ở đó ghi lịch sử của nó (kể cả muộn, từ cuộc
            /// kẹt). Chỉ tha đúng ca đó: trước mang mã cũ, nay mang mã của file đang ở đường dẫn.
            /// </summary>
            private void ExcuseReplacedFiles()
            {
                var now = new Dictionary<string, List<string>>();
                foreach (string path in _paths)
                {
                    string f = FileOf(path);
                    if (!File.Exists(f) || _held.ContainsKey(path)) { if (_stale.TryGetValue(path, out var kept)) now[path] = kept; continue; }
                    string text = File.ReadAllText(f);
                    bool current = System.Text.RegularExpressions.Regex.IsMatch(text, "^\\{\"format\":1,\"creationGuid\":\"" + _fileGuid[path] + "\"");
                    if (!current) now[path] = TextsOfFile(f).ToList();
                    else if (_stale.TryGetValue(path, out var replaced)) { var left = Disk(); Excused.UnionWith(replaced.Where(t => !left.Contains(t))); } // chỉ tha câu mất đúng lúc này
                }

                _stale = now;
            }

            private IList Unsaved => (IList)Get(_h, "_unsaved");

            private void ExcuseMemory(IEnumerable<string> texts) { var d = Disk(); Excused.UnionWith(texts.Where(t => !d.Contains(t))); }

            private void SyncOtherFile(string path)
            {
                // Lịch sử ở đường dẫn còn mang mã tạo file cũ (Save As lúc file lịch sử bận / tắt lưu): quy tắc đã chốt là bỏ.
                if (CopyOver) return; // chế độ chép đè có bộ kiểm chặt hơn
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
                if ((Extended || Broken) && !_settings.Enabled && Get(_h, "_conversations") is IDictionary open && open.Contains(d.Rk))
                { // cuộc dùng lại từ chỗ chưa lưu được: đang tắt lưu mà đóng là mất (đã chấp nhận)
                    var held = MemoryTexts(open[d.Rk]!).ToList(); ExcuseMemory(held); Must.ExceptWith(held.Where(t => Excused.Contains(t)));
                }
                _h.CloseDocument(d.Rk); _q.Pump();
                _docs.Remove(d); if (_active == d) _active = null;
            }

            public void Restart(bool graceful)
            {
                Unlink();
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
                _step++;
                if (_two && R.Next(6) == 0) SwitchWin();
                if (Broken && R.Next(6) == 0) { Damage(_paths[R.Next(3)]); CheckKeptCopies(); }
                if (CopyOver && R.Next(8) == 0) CopyFileOver(_paths[R.Next(3)]);
                if (CopyOver && !_linked && R.Next(8) == 0) LeaveStuckConversation(_paths[R.Next(3)]);
                if (Extended && R.Next(25) == 0)
                {
                    if (_linked) Unlink();
                    else if (_held.Count == 0 && Directory.Exists(_store.Directory))
                    {
                        Directory.Move(_store.Directory, _store.Directory + "-that");
                        AIchatREVIT.Tests.Device.AdminSkillLinks.MakeDirectoryLink(_store.Directory, _store.Directory + "-that");
                        _linked = true;
                        Log.Add("link");
                    }
                }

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
                    _saidAt[t] = _step;
                    Log.Add("say " + t + " @" + _active.Rk + " " + _active.Path);
                    _chat.InputText = t; SendStep();
                    _active.Said.Add(t); Must.Add(t);
                }
                else if (op < 42) { Log.Add("new"); NewConversationStep(); }
                else if (op < 48)
                {
                    var list = (List<ArchivedConversation>)Get(Get(_h, "_active"), "Archived");
                    if (list.Count == 0) return;
                    int i = R.Next(list.Count);
                    if (op < 45) { Log.Add("open " + i); _fresh.Remove(Get(_h, "_active")); _h.OpenConversation(list[i].Id); }
                    else
                    {
                        Log.Add("delete " + i + " " + string.Join(",", Texts(list[i].Messages)));
                        var target = list[i];
                        var texts = Texts(target.Messages).ToList();
                        string? hong = _active?.Path == null ? null : FileOf(_active.Path) + ".hong";
                        var keptBefore = hong != null && File.Exists(hong) ? TextsOfFile(hong).ToList() : new List<string>();
                        bool keptWhole = hong != null && File.Exists(hong) && ReadableWhole(File.ReadAllText(hong));
                        string guidBefore = _active?.Path != null && File.Exists(FileOf(_active.Path)) && !_held.ContainsKey(_active.Path) ? GuidIn(File.ReadAllText(FileOf(_active.Path))) : "";
                        _h.Conversations.IsOpen = true;
                        _h.Conversations.Rows.Where(x => !x.IsCurrent).ElementAt(i).DeleteCommand.Execute(null);
                        _h.Conversations.IsOpen = false;
                        if (!list.Contains(target) && _active?.Path != null)
                        {
                            NoKeptCopy(FileOf(_active.Path), texts);
                            // Xoá một cuộc chỉ gỡ cuộc đó khỏi bản giữ đọc trọn được; bản không đọc trọn mới bị xoá cả.
                            if (hong != null && !keptWhole && !File.Exists(hong)) { var left = Disk(); Excused.UnionWith(keptBefore.Where(t => !left.Contains(t))); }
                            string main = FileOf(_active.Path);
                            string guidAfter = File.Exists(main) && !_held.ContainsKey(_active.Path) ? GuidIn(File.ReadAllText(main)) : "";
                            if (keptWhole && (guidAfter == guidBefore || guidAfter.Length == 0)) // đổi mã thì bản giữ được thay theo luật F5
                            {
                                var after = File.Exists(hong!) ? new HashSet<string>(TextsOfFile(hong!)) : new HashSet<string>();
                                var lost = keptBefore.Where(t => !texts.Contains(t) && !after.Contains(t)).ToList();
                                if (lost.Count > 0) { Fail("xoá một cuộc làm mất cuộc khác ở bản giữ: " + string.Join(",", lost)); }
                            }
                        }
                        if (!Extended || !list.Contains(target))
                        {
                            Deleted.UnionWith(texts);
                            string? file = _active?.Path == null ? null : FileOf(_active.Path);
                            if (Extended && !_two && file != null) GoneFrom(file, texts.Except(Elsewhere(file)).Except(UnderOtherNames(CodeOf(_active!.Path!))));
                        }
                    }
                    _q.Pump();
                }
                else if (op < 60) // Save As
                {
                    if (_active == null || _docs.Any(x => x != _active && x.Path == path)) return;
                    if (_two && _wins[1 - _cur] != null && ((List<Doc>)_wins[1 - _cur]![5]!).Any(x => x.Path == path)) return;
                    if (!CopyOver && _fileGuid[path] != _active.Guid && (!_settings.Enabled || _held.ContainsKey(path)) && File.Exists(FileOf(path)))
                    { // đè lên dự án khác lúc lịch sử ở đó tắt / bận: ghi nhận riêng
                        var bytes = _held.ContainsKey(path) ? _heldBytes[FileOf(path)] : File.ReadAllBytes(FileOf(path));
                        Excused.UnionWith(System.Text.RegularExpressions.Regex.Matches(Encoding.UTF8.GetString(bytes), "\"text\":\"(m\\d+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value));
                    }
                    if (Extended && _active.Path != null && _held.ContainsKey(_active.Path) && Get(_h, "_conversations") is IDictionary mine && mine.Contains(_active.Rk))
                    { // cùng giới hạn: đổi tên đúng lúc file cũ bị giữ
                        var texts = MemoryTexts(mine[_active.Rk]!).ToList();
                        _gone.ExceptWith(texts);
                        foreach (var set in _goneFrom.Values) set.ExceptWith(texts);
                    }
                    _active.Path = path; _fileGuid[path] = _active.Guid;
                    Log.Add("saveas " + _active.Rk + " " + path);
                    _h.DocumentIdentityChanged(Id(_active)); _q.Pump();
                }
                else if (op < 68) { if (_docs.Count > 0 && !_linked) CloseDoc(_docs[R.Next(_docs.Count)]); }
                else if (op < 76)
                {
                    if (_linked || _held.ContainsKey(path) || !File.Exists(FileOf(path))) return;
                    Log.Add("hold " + path);
                    _heldBytes[FileOf(path)] = File.ReadAllBytes(FileOf(path));
                    _held[path] = new FileStream(FileOf(path), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                }
                else if (op < 86) { if (_held.Count > 0) { string p = _held.Keys.ElementAt(R.Next(_held.Count)); Log.Add("release " + p); Release(p); } }
                else if (op < 89) { if (_two && !Extended) return; _h.ToggleEnabledCommand.Execute(null); _q.Pump(); Log.Add("toggle on=" + _settings.Enabled); }
                else if (op < 95) { bool g = R.Next(4) != 0; if (R.Next(2) == 0) foreach (string p in _held.Keys.ToList()) Release(p); Restart(g); return; }
                else if (op < 97)
                {
                    if (_active?.Path == null) return;
                    Mark();
                    foreach (string p in _held.Keys.ToList()) Release(p);
                    Log.Add("clearproject " + _active.Path);
                    var f = FileOf(_active.Path);
                    var onDisk = File.Exists(f) ? TextsOfFile(f).ToList() : new List<string>();
                    if (Extended && _linked)
                    {
                        _h.ClearProjectCommand.Execute(null); _q.Pump();
                        if (!Said(ChatTexts.HistoryDeleteLinked)) Fail("lối tắt mà không báo");
                        Check();
                        return;
                    }
                    var gone = onDisk.Concat(MemoryTexts(Get(_h, "_active"))).Except(Elsewhere(f)).Except(UnderOtherNames(CodeOf(_active.Path))).ToList();
                    Deleted.UnionWith(onDisk);
                    if (File.Exists(f + ".hong")) Deleted.UnionWith(TextsOfFile(f + ".hong")); // nút xoá xoá luôn bản giữ
                    Deleted.UnionWith(_active.Said);
                    object a = Get(_h, "_active");
                    Deleted.UnionWith(Texts((List<ChatHistoryMessage>)Get(a, "Messages")));
                    Deleted.UnionWith(((List<ArchivedConversation>)Get(a, "Archived")).SelectMany(x => Texts(x.Messages)));
                    foreach (object u in Unsaved) if (((ProjectIdentity)Get(u, "Identity")).HistoryCode == CodeOf(_active.Path))
                        { Deleted.UnionWith(Texts((List<ChatHistoryMessage>)Get(u, "Messages"))); Deleted.UnionWith(((List<ArchivedConversation>)Get(u, "Archived")).SelectMany(x => Texts(x.Messages))); }
                    _h.ClearProjectCommand.Execute(null); _q.Pump();
                    if (ArchivedNow().Count == 0) _fresh.Remove(Get(_h, "_active"));
                    if (!Said(ChatTexts.HistoryDeleteBusy, ChatTexts.HistoryDeleteLinked) && File.Exists(f + ".hong")) Fail("S2: xoá file này mà còn bản giữ");
                    if (Extended && !Said(ChatTexts.HistoryDeleteBusy, ChatTexts.HistoryDeleteLinked)) GoneFrom(f, gone);
                }
                else if (op < 98)
                {
                    foreach (string p in _held.Keys.ToList()) Release(p);
                    Log.Add("clearall");
                    Mark();
                    if (Extended && _linked)
                    {
                        _h.ClearAllCommand.Execute(null); _q.Pump();
                        if (Said(ChatTexts.HistoryAllCleared) || !Said(ChatTexts.HistoryDeleteLinked)) Fail("lối tắt mà báo đã xoá / không báo");
                    }
                    else
                    {
                        var before = Disk().Concat(MemoryTexts(Get(_h, "_active"))).ToList();
                        for (int i = 1; i <= _msg; i++) Deleted.Add("m" + i);
                        Deleted.UnionWith(_seeded);
                        _h.ClearAllCommand.Execute(null); _q.Pump();
                        if (!Said(ChatTexts.HistoryClearFailed, ChatTexts.HistoryDeleteLinked) && Directory.Exists(_store.Directory)
                            && Directory.GetFiles(_store.Directory, "*.hong").Length > 0) Fail("S2: xoá toàn bộ mà còn bản giữ");
                        if (ArchivedNow().Count == 0) _fresh.ExceptWith(((IDictionary)Get(_h, "_conversations")).Values.Cast<object>()); // chỉ cửa sổ này được làm trống
                        if (Extended && Said(ChatTexts.HistoryAllCleared)) _gone.UnionWith(before);
                    }
                }
                Check();
            }

            public void Dispose()
            {
                Unlink();
                foreach (var s in _held.Values) s.Dispose();
                Temp.Dispose();
            }
        }

        [Fact]
        public void OneRevitWindow_RandomSequences_LoseNothing() => Run(1, 150, twoWindows: false);

        [Fact]
        public void TwoRevitWindows_RandomSequences_LoseNothing() => Run(1, 80, twoWindows: true);

        [Fact]
        public void OneRevitWindow_WithDeletesAndLinks_NothingComesBack() => Run(1, 150, twoWindows: false, extended: true);

        [Fact]
        public void TwoRevitWindows_WithDeletesAndLinks_NothingComesBack() => Run(1, 150, twoWindows: true, extended: true);

        [Fact]
        public void OneRevitWindow_WithCrowdedHistories_TrimsOnlyOnTheFirstMessageOfANewConversation() => Run(1, 100, twoWindows: false, crowded: true);

        [Fact]
        public void TwoRevitWindows_WithCrowdedHistories_TrimsOnlyOnTheFirstMessageOfANewConversation() => Run(1, 100, twoWindows: true, extended: true, crowded: true);

        [Fact]
        public void TwoRevitWindows_WithFilesCopiedOver_OnlyTypingReplacesAnotherFilesHistory() => Run(1, 150, twoWindows: true, copyOver: true);

        [Fact]
        public void OneRevitWindow_WithDamagedFiles_NeverOverwritesAReadableKeptCopy() => Run(1, 150, twoWindows: false, broken: true, copyOver: true);

        [Fact]
        public void TwoRevitWindows_WithDamagedFiles_NeverOverwritesAReadableKeptCopy() => Run(1, 150, twoWindows: true, broken: true, copyOver: true);

        private static void Run(int from, int count, bool twoWindows, bool extended = false, bool crowded = false, bool copyOver = false,
            bool broken = false)
        {
            int drops = 0, overFull = 0, kept = 0, skipped = 0;
            // Chạy lại một hạt giống: AICHAT_HISTORY_FROM=<hạt> AICHAT_HISTORY_SEEDS=1.
            if (int.TryParse(Environment.GetEnvironmentVariable("AICHAT_HISTORY_FROM"), out int first)) { from = first; }
            if (int.TryParse(Environment.GetEnvironmentVariable("AICHAT_HISTORY_SEEDS"), out int more)) count = more;
            for (int seed = from; seed < from + count; seed++)
            {
                // Chạy tay thêm hạt giống: AICHAT_HISTORY_SEEDS=20000 (bộ test chỉ chạy số ghi ở trên).
                using var world = new World(seed, twoWindows) { Extended = extended, CopyOver = copyOver, Broken = broken };
                try
                {
                    if (crowded) world.Crowd();
                    for (int i = 0; i < 60; i++) world.Step();
                    world.Restart(true);
                    kept += world.Kept;
                    skipped += world.Skipped;
                    drops += world.Drops;
                    overFull += world.OverFull;
                }
                catch (Exception e)
                {
                    throw new Xunit.Sdk.XunitException("Hạt giống " + seed + ": " + e + "\n" + string.Join("\n", world.Log));
                }
            }

            if (copyOver && count >= 100)
            {
                Assert.True(kept > 0, "bộ thử không tạo bản giữ lần nào");
            }

            if (broken && count >= 100)
            {
                Assert.True(skipped > 0, "bộ thử không lần nào gặp bản giữ còn quý khi file hỏng");
            }

            if (crowded && count >= 100)
            {
                Assert.True(drops > 0 && overFull > 0, "bộ thử không chạm giới hạn: bỏ " + drops + ", dư " + overFull);
            }
        }
    }
}
