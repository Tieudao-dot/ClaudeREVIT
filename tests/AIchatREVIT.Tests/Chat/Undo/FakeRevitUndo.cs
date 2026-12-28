using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Mvvm;
using AIchatREVIT.Chat.Undo;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Chat.Undo
{
    /// <summary>
    /// Revit giả có ngăn xếp Undo / Redo giả cho nút Hoàn tác (đợt LV1-HT). Mỗi <see cref="Commit"/> đẩy một mục (tên Transaction, mã phần tử tạo mới); Undo
    /// lấy mục trên cùng, bỏ các phần tử nó tạo; Redo trả lại. Mỗi thao tác báo cho <see cref="Controller"/> như sự kiện <c>DocumentChanged</c> của Revit
    /// (cùng luồng, ngay trong lời gọi). Có "núm" để thử các tình huống xấu: Revit bận, không phản hồi, ném lỗi, sổ lệch (<see cref="CommitSilently"/>).
    /// </summary>
    internal sealed class FakeRevitUndo : IUndoEnvironment
    {
        private readonly List<Entry> _undo = new List<Entry>();
        private readonly List<Entry> _redo = new List<Entry>();

        public string DocumentKey { get; set; } = "doc:1";

        public string? ActiveDocumentKey { get; set; } = "doc:1";

        public UndoController? Controller { get; set; }

        /// <summary>Phần tử đang có trong mô hình.</summary>
        public HashSet<long> Elements { get; } = new HashSet<long>();

        /// <summary>Đặt thì <see cref="PostAsync"/> trả đúng kết quả này mà không làm gì.</summary>
        public UndoPostResult? PostOverride { get; set; }

        public bool ThrowOnPost { get; set; }

        /// <summary>Revit nhận lệnh nhưng không bao giờ báo sự kiện (Revit đang bận / treo).</summary>
        public bool NeverReport { get; set; }

        /// <summary>Chỉ báo sự kiện cho N lệnh đầu, sau đó như <see cref="NeverReport"/>.</summary>
        public int? ReportOnlyFirst { get; set; }

        public bool CountFails { get; set; }

        /// <summary>Chạy khi một lệnh được nhận nhưng Revit không báo sự kiện (<see cref="NeverReport"/>): mô phỏng thay đổi khác xen vào.</summary>
        public Action? OnNoReport { get; set; }

        /// <summary>Phần tử còn lại sau khi hoàn tác (kiểm chéo phải bắt được).</summary>
        public HashSet<long> Sticky { get; } = new HashSet<long>();

        /// <summary>Chạy sau mỗi sự kiện Undo / Redo vừa báo cho bộ điều khiển.</summary>
        public Action? AfterEvent { get; set; }

        /// <summary>Đặt thì lệnh gửi đi chờ tới khi hoàn tất (mô phỏng đang hoàn tác dở).</summary>
        public TaskCompletionSource<bool>? Hold { get; set; }

        public int PostedUndos { get; private set; }

        public int PostedRedos { get; private set; }

        public int UndoDepth => _undo.Count;

        public int RedoDepth => _redo.Count;

        public IReadOnlyList<string> UndoNames => _undo.Select(e => e.Name).ToList();

        /// <summary>Số lệnh gửi qua <see cref="PostAsync"/> (kể cả bị từ chối).</summary>
        public int PostAttempts { get; private set; }

        public static string AddIn(string tool) => ToolNames.TransactionName(tool);

        /// <summary>Một Transaction của add-in ghi vào mô hình (sự kiện Committed).</summary>
        public void Commit(string name, params long[] added) => Commit(name, true, added);

        /// <summary>Khách tự sửa Revit: tên không có tiền tố của add-in.</summary>
        public void UserCommit(string name, params long[] added) => Commit(name, true, added);

        /// <summary>Ghi vào ngăn xếp của Revit mà KHÔNG báo sự kiện (mô phỏng sổ bị lệch).</summary>
        public void CommitSilently(string name, params long[] added) => Commit(name, false, added);

        public void RaiseInnerCommit(string tool)
        {
            // Transaction bên trong một nhóm / chế độ sửa: Revit báo sự kiện nhưng không thêm mục riêng.
            Controller?.OnDocumentChanged(DocumentKey, ModelChangeKind.Committed, new[] { ToolNames.InnerTransactionName(tool) }, new long[0]);
        }

        private void Commit(string name, bool notify, long[] added)
        {
            _undo.Add(new Entry(name, added));
            _redo.Clear();
            foreach (long id in added)
            {
                Elements.Add(id);
            }

            if (notify)
            {
                Controller?.OnDocumentChanged(DocumentKey, ModelChangeKind.Committed, new[] { name }, added);
            }
        }

        public async Task<UndoPostResult> PostAsync(UndoStepKind kind, string expectedDocumentKey)
        {
            if (Hold != null)
            {
                await Hold.Task;
            }

            PostAttempts++;
            if (ThrowOnPost)
            {
                throw new InvalidOperationException("Revit từ chối");
            }

            if (PostOverride.HasValue)
            {
                return PostOverride.Value;
            }

            if (ActiveDocumentKey != null && !string.Equals(ActiveDocumentKey, expectedDocumentKey, StringComparison.Ordinal))
            {
                return UndoPostResult.WrongDocument;
            }

            if (kind == UndoStepKind.Undo)
            {
                PostedUndos++;
            }
            else
            {
                PostedRedos++;
            }

            bool report = !NeverReport && (!ReportOnlyFirst.HasValue || PostedUndos + PostedRedos <= ReportOnlyFirst.Value);
            if (report)
            {
                Apply(kind);
            }
            else
            {
                OnNoReport?.Invoke();
            }

            return UndoPostResult.Posted;
        }

        public Task<int?> CountExistingAsync(string documentKey, IReadOnlyList<long> ids)
        {
            if (CountFails)
            {
                return Task.FromResult<int?>(null);
            }

            return Task.FromResult<int?>(ids.Count(Elements.Contains));
        }

        /// <summary>Khách bấm Ctrl+Z / Ctrl+Y trong Revit (có báo sự kiện).</summary>
        public void UserUndo() => Apply(UndoStepKind.Undo);

        public void UserRedo() => Apply(UndoStepKind.Redo);

        private void Apply(UndoStepKind kind)
        {
            if (kind == UndoStepKind.Undo)
            {
                if (_undo.Count == 0)
                {
                    return;
                }

                Entry top = _undo[_undo.Count - 1];
                _undo.RemoveAt(_undo.Count - 1);
                _redo.Add(top);
                foreach (long id in top.Added)
                {
                    if (!Sticky.Contains(id))
                    {
                        Elements.Remove(id);
                    }
                }

                Controller?.OnDocumentChanged(DocumentKey, ModelChangeKind.Undone, new[] { top.Name }, new long[0]);
                AfterEvent?.Invoke();
            }
            else
            {
                if (_redo.Count == 0)
                {
                    return;
                }

                Entry next = _redo[_redo.Count - 1];
                _redo.RemoveAt(_redo.Count - 1);
                _undo.Add(next);
                foreach (long id in next.Added)
                {
                    Elements.Add(id);
                }

                Controller?.OnDocumentChanged(DocumentKey, ModelChangeKind.Redone, new[] { next.Name }, new long[0]);
                AfterEvent?.Invoke();
            }
        }

        private sealed class Entry
        {
            public Entry(string name, long[] added)
            {
                Name = name;
                Added = added;
            }

            public string Name { get; }

            public long[] Added { get; }
        }
    }

    /// <summary>Nhật ký lệnh giả: ghi lại các dòng.</summary>
    internal sealed class ListLog : ICommandLog
    {
        public List<CommandLogEntry> Entries { get; } = new List<CommandLogEntry>();

        public void Record(CommandLogEntry entry) => Entries.Add(entry);
    }
}
