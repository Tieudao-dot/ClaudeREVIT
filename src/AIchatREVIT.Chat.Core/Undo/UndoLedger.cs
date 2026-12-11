using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Chat.Mvvm;

namespace AIchatREVIT.Chat.Undo
{
    /// <summary>Một mục trên ngăn xếp hoàn tác của Revit, như add-in nhìn thấy qua sự kiện "tài liệu vừa đổi".</summary>
    public sealed class UndoEntry
    {
        public UndoEntry(long seq, IReadOnlyList<string> names, bool addIn, long turnId, IReadOnlyList<long> added, bool addedTruncated)
        {
            Seq = seq;
            Names = names;
            AddIn = addIn;
            TurnId = turnId;
            Added = added;
            AddedTruncated = addedTruncated;
        }

        /// <summary>Số thứ tự tăng dần, duy nhất trong sổ (để đối chiếu "bước vừa hoàn tác đúng là bước đã định").</summary>
        public long Seq { get; }

        /// <summary>Tên các Transaction Revit báo cho mục này (chỉ để so loại, không hiện cho khách).</summary>
        public IReadOnlyList<string> Names { get; }

        /// <summary>Mục do add-in ghi (tên có tiền tố của add-in).</summary>
        public bool AddIn { get; }

        /// <summary>Lượt chat ghi mục này; 0 nếu không phải của add-in (khách tự sửa).</summary>
        public long TurnId { get; }

        /// <summary>Mã các phần tử mục này tạo mới (cắt ở <see cref="UndoLedger.MaxAddedIdsPerEntry"/>), để kiểm chéo sau khi hoàn tác.</summary>
        public IReadOnlyList<long> Added { get; }

        public bool AddedTruncated { get; }
    }

    /// <summary>Kết quả đưa một sự kiện của Revit vào sổ.</summary>
    public sealed class LedgerEvent
    {
        internal LedgerEvent(UndoEntry? entry, bool isAddIn, bool consistent)
        {
            Entry = entry;
            IsAddIn = isAddIn;
            Consistent = consistent;
        }

        /// <summary>Mục vừa được đẩy / lấy khỏi ngăn xếp (null nếu sự kiện không đổi ngăn xếp).</summary>
        public UndoEntry? Entry { get; }

        /// <summary>Sự kiện mang tên Transaction của add-in.</summary>
        public bool IsAddIn { get; }

        /// <summary>false: sổ không khớp thực tế (vd Revit hoàn tác một mục khách tự làm trong khi sổ nghĩ là mục của add-in); sổ của tài liệu đó đã xoá.</summary>
        public bool Consistent { get; }
    }

    /// <summary>Tóm tắt lượt chat gần nhất trên ngăn xếp hoàn tác.</summary>
    public sealed class UndoSummary
    {
        public UndoSummary(string documentKey, long turnId, int addInSteps, int manualSteps)
        {
            DocumentKey = documentKey;
            TurnId = turnId;
            AddInSteps = addInSteps;
            ManualSteps = manualSteps;
        }

        public string DocumentKey { get; }

        public long TurnId { get; }

        /// <summary>Số bước của lượt chat còn trên ngăn xếp.</summary>
        public int AddInSteps { get; }

        /// <summary>Số bước khách tự làm chen vào sau (hoặc giữa) các bước của lượt.</summary>
        public int ManualSteps { get; }

        public int TotalSteps => AddInSteps + ManualSteps;
    }

    /// <summary>Danh sách bước cần hoàn tác, từ bước trên cùng xuống.</summary>
    public sealed class UndoPlan
    {
        public UndoPlan(string documentKey, long turnId, IReadOnlyList<UndoEntry> steps, int addInSteps, int manualSteps, IReadOnlyList<long> addedIds, bool addedComplete)
        {
            DocumentKey = documentKey;
            TurnId = turnId;
            Steps = steps;
            AddInSteps = addInSteps;
            ManualSteps = manualSteps;
            AddedIds = addedIds;
            AddedComplete = addedComplete;
        }

        public string DocumentKey { get; }

        public long TurnId { get; }

        /// <summary>Từ bước mới nhất (trên cùng) xuống bước đầu của lượt.</summary>
        public IReadOnlyList<UndoEntry> Steps { get; }

        public int AddInSteps { get; }

        public int ManualSteps { get; }

        /// <summary>Mã các phần tử cả lượt tạo mới.</summary>
        public IReadOnlyList<long> AddedIds { get; }

        /// <summary>Danh sách mã đầy đủ (không bị cắt): chỉ khi đó mới kiểm chéo được.</summary>
        public bool AddedComplete { get; }
    }

    /// <summary>
    /// "Sổ bước" (đợt LV1, nút Hoàn tác): phản ánh ngăn xếp hoàn tác của Revit từ chuỗi sự kiện <c>DocumentChanged</c> (đã ghi / hoàn tác /
    /// làm lại), theo từng tài liệu, và đánh dấu mục nào do lượt chat nào của add-in ghi (tên Transaction có tiền tố của add-in). Không dính
    /// Revit: add-in đưa tên và mã phần tử vào <see cref="OnChange"/>. Sổ chỉ ĐỌC trạng thái và không gọi gì vào Revit; mọi quyết định hoàn tác
    /// nằm ở <see cref="UndoController"/>. Sổ không chắc đúng tuyệt đối (Revit có thể có bước mà sự kiện không báo): hàng rào ở bộ điều khiển
    /// (mỗi bước hoàn tác phải đúng loại mục đã định, nếu không thì làm lại ngay và dừng) bắt trường hợp sổ sai.
    /// </summary>
    public sealed class UndoLedger
    {
        /// <summary>Số mục tối đa nhớ cho mỗi tài liệu (số kỹ thuật; mục cũ nhất bị bỏ).</summary>
        public const int MaxEntriesPerDocument = 400;

        /// <summary>Số mã phần tử tối đa nhớ cho mỗi mục (số kỹ thuật); quá thì bỏ việc kiểm chéo cho lượt đó.</summary>
        public const int MaxAddedIdsPerEntry = 2000;

        private readonly string _prefix;
        private readonly string _innerPrefix;
        private readonly object _gate = new object();
        private readonly Dictionary<string, DocumentStacks> _documents = new Dictionary<string, DocumentStacks>(StringComparer.Ordinal);
        private long _turnId;
        private string? _turnDocument;
        private bool _turnMixed;
        private long _seq;

        /// <param name="transactionPrefix">Tiền tố tên Transaction của add-in ("AIchatREVIT: ").</param>
        /// <param name="innerTransactionPrefix">Tiền tố tên Transaction BÊN TRONG một chế độ sửa / nhóm (không phải một bước riêng).</param>
        public UndoLedger(string transactionPrefix, string innerTransactionPrefix)
        {
            _prefix = string.IsNullOrEmpty(transactionPrefix) ? throw new ArgumentNullException(nameof(transactionPrefix)) : transactionPrefix;
            _innerPrefix = string.IsNullOrEmpty(innerTransactionPrefix) ? throw new ArgumentNullException(nameof(innerTransactionPrefix)) : innerTransactionPrefix;
        }

        /// <summary>Tên Transaction của add-in (bước của lệnh, hoặc Transaction bên trong một lệnh nhiều bước).</summary>
        public bool IsAddInName(string? name) =>
            name != null && (name.StartsWith(_prefix, StringComparison.Ordinal) || name.StartsWith(_innerPrefix, StringComparison.Ordinal));

        public long CurrentTurnId
        {
            get
            {
                lock (_gate)
                {
                    return _turnId;
                }
            }
        }

        /// <summary>Một lượt chat mới bắt đầu (kể cả lượt Xem trước): các mục add-in ghi từ đây thuộc lượt này.</summary>
        public void MarkTurnStart()
        {
            lock (_gate)
            {
                _turnId++;
                _turnDocument = null;
                _turnMixed = false;
            }
        }

        /// <summary>Cuộc trò chuyện mới / không còn "việc vừa rồi": không có gì để hoàn tác cho tới lượt kế.</summary>
        public void ForgetTurn() => MarkTurnStart();

        /// <summary>Quên hẳn ngăn xếp của một tài liệu (đóng file, đồng bộ trung tâm, tải lại bản mới nhất).</summary>
        public void ResetDocument(string documentKey)
        {
            lock (_gate)
            {
                _documents.Remove(documentKey ?? string.Empty);
            }
        }

        public void ResetAll()
        {
            lock (_gate)
            {
                _documents.Clear();
            }
        }

        /// <summary>
        /// Revit báo một Transaction vừa ghi / hoàn tác / làm lại ở tài liệu <paramref name="documentKey"/> (luồng bất kỳ).
        /// </summary>
        public LedgerEvent OnChange(string documentKey, ModelChangeKind kind, IEnumerable<string>? names, IEnumerable<long>? added)
        {
            if (kind == ModelChangeKind.Other)
            {
                return new LedgerEvent(null, false, true);
            }

            List<string> nameList = names == null ? new List<string>() : names.Where(n => n != null).ToList();
            bool addIn = nameList.Any(IsAddInName);
            bool innerOnly = nameList.Count > 0 && nameList.All(n => n.StartsWith(_innerPrefix, StringComparison.Ordinal));
            string key = documentKey ?? string.Empty;

            lock (_gate)
            {
                if (!_documents.TryGetValue(key, out DocumentStacks? stacks))
                {
                    stacks = new DocumentStacks();
                    _documents[key] = stacks;
                }

                switch (kind)
                {
                    case ModelChangeKind.Committed:
                        if (innerOnly)
                        {
                            // Transaction bên trong một chế độ sửa / nhóm: Revit gộp vào bước của cả nhóm, không phải một bước riêng.
                            return new LedgerEvent(null, true, true);
                        }

                        UndoEntry entry = NewEntry(nameList, addIn, added);
                        stacks.Undo.Add(entry);
                        if (stacks.Undo.Count > MaxEntriesPerDocument)
                        {
                            stacks.Undo.RemoveAt(0);
                        }

                        stacks.Redo.Clear(); // Revit bỏ ngăn "làm lại" khi có thay đổi mới
                        if (addIn)
                        {
                            if (_turnDocument == null)
                            {
                                _turnDocument = key;
                            }
                            else if (!string.Equals(_turnDocument, key, StringComparison.Ordinal))
                            {
                                _turnMixed = true;
                            }
                        }

                        return new LedgerEvent(entry, addIn, true);

                    case ModelChangeKind.Undone:
                        if (stacks.Undo.Count == 0)
                        {
                            // Mục bên dưới sổ (có từ trước khi add-in nghe): chỉ nhớ để "làm lại" khớp.
                            UndoEntry unknown = NewEntry(nameList, addIn, null, turnId: 0);
                            stacks.Redo.Add(unknown);
                            return new LedgerEvent(unknown, addIn, true);
                        }

                        UndoEntry top = stacks.Undo[stacks.Undo.Count - 1];
                        if (top.AddIn != addIn)
                        {
                            _documents.Remove(key); // sổ sai: bỏ, không đoán
                            return new LedgerEvent(top, addIn, false);
                        }

                        stacks.Undo.RemoveAt(stacks.Undo.Count - 1);
                        stacks.Redo.Add(top);
                        return new LedgerEvent(top, addIn, true);

                    default: // Redone
                        if (stacks.Redo.Count == 0)
                        {
                            UndoEntry restored = NewEntry(nameList, addIn, null, turnId: 0);
                            stacks.Undo.Add(restored);
                            return new LedgerEvent(restored, addIn, true);
                        }

                        UndoEntry next = stacks.Redo[stacks.Redo.Count - 1];
                        if (next.AddIn != addIn)
                        {
                            _documents.Remove(key);
                            return new LedgerEvent(next, addIn, false);
                        }

                        stacks.Redo.RemoveAt(stacks.Redo.Count - 1);
                        stacks.Undo.Add(next);
                        return new LedgerEvent(next, addIn, true);
                }
            }
        }

        /// <summary>
        /// Lượt chat hiện tại: còn bao nhiêu bước của nó trên ngăn xếp, và bao nhiêu bước khách tự làm nằm trên chúng. Null nếu lượt không ghi gì
        /// (hỏi đáp, Xem trước), đã hoàn tác hết, hoặc ghi vào hai tài liệu.
        /// </summary>
        public UndoSummary? Summarize()
        {
            lock (_gate)
            {
                return SummarizeLocked(out _, out _);
            }
        }

        /// <summary>
        /// Kế hoạch hoàn tác lượt hiện tại. Có bước khách tự làm nằm trên thì chỉ có kế hoạch khi <paramref name="includeManual"/> (lùi cả phần
        /// đó); không thì null (không bao giờ lùi phần khách tự làm nếu khách không chọn).
        /// </summary>
        public UndoPlan? Plan(bool includeManual)
        {
            lock (_gate)
            {
                UndoSummary? summary = SummarizeLocked(out DocumentStacks? stacks, out int lowest);
                if (summary == null || stacks == null)
                {
                    return null;
                }

                if (summary.ManualSteps > 0 && !includeManual)
                {
                    return null;
                }

                var steps = new List<UndoEntry>();
                for (int i = stacks.Undo.Count - 1; i >= lowest; i--)
                {
                    steps.Add(stacks.Undo[i]);
                }

                var ids = new List<long>();
                bool complete = true;
                foreach (UndoEntry step in steps)
                {
                    if (step.TurnId != summary.TurnId)
                    {
                        continue;
                    }

                    ids.AddRange(step.Added);
                    complete &= !step.AddedTruncated;
                }

                return new UndoPlan(summary.DocumentKey, summary.TurnId, steps, summary.AddInSteps, summary.ManualSteps, ids, complete);
            }
        }

        private UndoSummary? SummarizeLocked(out DocumentStacks? stacks, out int lowest)
        {
            stacks = null;
            lowest = -1;
            if (_turnDocument == null || _turnMixed || !_documents.TryGetValue(_turnDocument, out DocumentStacks? found))
            {
                return null;
            }

            int low = -1;
            int mine = 0;
            for (int i = 0; i < found.Undo.Count; i++)
            {
                if (found.Undo[i].TurnId == _turnId)
                {
                    if (low < 0)
                    {
                        low = i;
                    }

                    mine++;
                }
            }

            if (low < 0)
            {
                return null;
            }

            stacks = found;
            lowest = low;
            return new UndoSummary(_turnDocument, _turnId, mine, found.Undo.Count - low - mine);
        }

        private UndoEntry NewEntry(List<string> names, bool addIn, IEnumerable<long>? added, long? turnId = null)
        {
            var ids = new List<long>();
            bool truncated = false;
            if (added != null)
            {
                foreach (long id in added)
                {
                    if (ids.Count >= MaxAddedIdsPerEntry)
                    {
                        truncated = true;
                        break;
                    }

                    ids.Add(id);
                }
            }

            return new UndoEntry(++_seq, names, addIn, turnId ?? (addIn ? _turnId : 0), ids, truncated);
        }

        private sealed class DocumentStacks
        {
            /// <summary>Gốc ở đầu danh sách, mục mới nhất ở cuối.</summary>
            public List<UndoEntry> Undo { get; } = new List<UndoEntry>();

            public List<UndoEntry> Redo { get; } = new List<UndoEntry>();
        }
    }
}
