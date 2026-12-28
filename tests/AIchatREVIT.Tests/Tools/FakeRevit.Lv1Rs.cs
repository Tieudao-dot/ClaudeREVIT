using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt LV1, luồng "Gộp bước": phần giả của <c>TransactionGroup</c>. <see cref="WriteScope.Group"/> mở một nhóm, các Transaction bên trong
    /// (tên <see cref="ToolNames.InnerTransactionName"/>) vào <see cref="GroupInnerCommitted"/>; xong thì <c>Assimilate</c> (nhóm là MỘT bước hoàn
    /// tác, một mục trong <see cref="Committed"/>); lỗi thì <c>RollBack</c> cả nhóm (mô hình về như lúc mở nhóm, không bước hoàn tác nào,
    /// <see cref="RolledBack"/> ghi tên nhóm). <see cref="WriteScope.GroupTemporary"/> luôn <c>RollBack</c> và chỉ đếm vào <see cref="TemporaryGroups"/>.
    /// </summary>
    internal sealed partial class FakeRevit
    {
        private bool _inGroup;

        /// <summary>
        /// Số phần tử phụ Revit giả tự sinh thêm mỗi khi tạo một tường (như phần tử phụ của sàn / mái / cầu thang ở Revit thật). Mặc định 0. Test đặt
        /// khác 0 (cả lúc chạy thử hay chỉ sau đó, qua <see cref="AfterTemporaryGroup"/>) để thử "kế hoạch khai thấp hơn thật".
        /// </summary>
        public int ExtraElementsPerWall { get; set; }

        /// <summary>Gọi ngay sau mỗi nhóm tạm (lượt chạy thử của run_steps) đã hoàn tác: test đổi hành vi của Revit giả cho lượt chạy thật.</summary>
        public Action? AfterTemporaryGroup { get; set; }

        /// <summary>Bước test LV1-RS: số phần tử mới mà MỖI lần <c>SetParameter</c> (một lệnh "sửa") lén tạo thêm, để thử "bước sửa mà tạo phần tử mới thì cả nhóm hoàn tác".</summary>
        public int ExtraElementsPerEdit { get; set; }

        private void AddLv1RsEditExtras()
        {
            for (int i = 0; i < ExtraElementsPerEdit; i++)
            {
                Add(new FakeElement { Id = _nextId++, Category = "Walls", Name = "Phần tử phụ do bước sửa " + i });
            }
        }

        private void AddLv1RsExtraElements(FakeElement wall)
        {
            for (int i = 0; i < ExtraElementsPerWall; i++)
            {
                Add(new FakeElement { Id = _nextId++, Category = "Walls", Name = "Phần tử phụ " + i, LevelId = wall.LevelId, Start = wall.Start, End = wall.End });
            }
        }

        /// <summary>Tên các Transaction bên trong nhóm đã commit (mọi nhóm, kể cả nhóm sau đó bị huỷ), theo thứ tự.</summary>
        public List<string> GroupInnerCommitted { get; } = new List<string>();

        /// <summary>Số nhóm tạm (lượt chạy thử) đã mở và huỷ.</summary>
        public int TemporaryGroups { get; private set; }

        /// <summary>Số nhóm đã gộp thành một bước hoàn tác (Assimilate).</summary>
        public int AssimilatedGroups { get; private set; }

        /// <summary>Ép <c>Assimilate</c> thất bại (Revit giả từ chối gộp nhóm): cả nhóm bị huỷ.</summary>
        public bool FailAssimilate { get; set; }

        /// <summary>Đang trong một nhóm (để test kiểm cách chạy).</summary>
        public bool InGroup => _inGroup;

        private WriteOutcome<T> RunGroup<T>(string toolName, WriteScope scope, Func<IRevitWriter, T> work)
        {
            if (_inGroup || _inTransaction || _exportScope != null)
            {
                throw new InvalidOperationException("Nhóm Transaction lồng nhau hoặc mở khi đang có Transaction");
            }

            string name = ToolNames.TransactionName(toolName);
            List<FakeElement> snapshot = _elements.Select(e => e.Clone()).ToList();
            List<LevelInfo> levels = Levels.ToList();
            List<string> grids = GridNames.ToList();
            List<TypeInfo> types = Types.ToList();
            long nextId = _nextId;
            int undoBefore = _undo.Count;
            _inGroup = true;
            try
            {
                T value = work(this);
                if (scope == WriteScope.GroupTemporary)
                {
                    Restore(snapshot, levels, grids, types, nextId, undoBefore);
                    TemporaryGroups++;
                    AfterTemporaryGroup?.Invoke();
                    return new WriteOutcome<T>(value, new string[0]);
                }

                if (FailAssimilate)
                {
                    throw new ToolException("Revit could not finish " + toolName + " (Failed). The whole command was rolled back; nothing was changed.");
                }

                while (_undo.Count > undoBefore)
                {
                    _undo.Pop();
                }

                _undo.Push(new UndoStep(name, snapshot, levels, grids, types, nextId));
                Committed.Add(name);
                CommittedScopes.Add(scope);
                AssimilatedGroups++;
                return new WriteOutcome<T>(value, new string[0]);
            }
            catch (Exception ex)
            {
                Restore(snapshot, levels, grids, types, nextId, undoBefore);
                RolledBack.Add(name);
                if (ex is ToolException)
                {
                    throw;
                }

                throw new ToolException(ToolErrors.Unexpected(toolName, ex), ex);
            }
            finally
            {
                _inGroup = false;
            }
        }

        private void Restore(List<FakeElement> elements, List<LevelInfo> levels, List<string> grids, List<TypeInfo> types, long nextId, int undoBefore)
        {
            while (_undo.Count > undoBefore)
            {
                _undo.Pop();
            }

            _elements.Clear();
            _elements.AddRange(elements);
            Levels.Clear();
            Levels.AddRange(levels);
            GridNames.Clear();
            GridNames.AddRange(grids);
            Types.Clear();
            Types.AddRange(types);
            _nextId = nextId;
        }
    }
}
