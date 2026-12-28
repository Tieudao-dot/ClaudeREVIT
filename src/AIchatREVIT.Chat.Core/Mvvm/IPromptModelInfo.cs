using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Chat.Mvvm
{
    /// <summary>Tình trạng mô hình đang mở, để chọn câu gợi ý (đợt N8). Chỉ là số đếm, không có tên file hay dữ liệu dự án.</summary>
    public enum PromptModelState
    {
        /// <summary>Chưa rõ (khung chat chạy ngoài Revit, hoặc chưa có view nào được mở từ lúc khởi động): gợi ý chung.</summary>
        Unknown,

        /// <summary>Không có tài liệu nào đang mở: không gợi ý.</summary>
        NoDocument,

        /// <summary>Đang ở family editor (add-in từ chối ghi ở đây): không gợi ý.</summary>
        FamilyDocument,

        /// <summary>Dự án chưa có lưới trục, chưa có tường.</summary>
        Empty,

        /// <summary>Có lưới trục, chưa có tường.</summary>
        GridsNoWalls,

        /// <summary>Đã có tường.</summary>
        HasWalls,
    }

    /// <summary>Ảnh chụp tình trạng mô hình: loại, và tên hai tầng thấp nhất (để câu gợi ý dùng đúng tên tầng của dự án).</summary>
    public sealed class PromptModelSnapshot
    {
        public static readonly PromptModelSnapshot Unknown = new PromptModelSnapshot(PromptModelState.Unknown, null, null);

        public PromptModelSnapshot(PromptModelState state, string? lowestLevel, string? secondLevel, IReadOnlyList<string>? levelNames = null)
        {
            State = state;
            LevelNames = levelNames ?? new string[0];
            LowestLevel = string.IsNullOrWhiteSpace(lowestLevel) ? null : lowestLevel;
            SecondLevel = string.IsNullOrWhiteSpace(secondLevel) ? null : secondLevel;
        }

        public PromptModelState State { get; }

        public string? LowestLevel { get; }

        public string? SecondLevel { get; }

        /// <summary>Đợt UX 2, đợt B (U10): tên các tầng của dự án từ thấp lên cao (tối đa <see cref="MaxLevelNames"/>), cho ô chọn tầng của câu mẫu có chỗ trống.</summary>
        public IReadOnlyList<string> LevelNames { get; }

        /// <summary>Số kỹ thuật: nhớ tối đa ngần này tên tầng.</summary>
        public const int MaxLevelNames = 20;

        /// <summary>Chọn loại theo số đếm của dự án.</summary>
        public static PromptModelSnapshot FromCounts(int grids, int walls, IReadOnlyList<string> levelsByElevation)
        {
            PromptModelState state = walls > 0 ? PromptModelState.HasWalls : grids > 0 ? PromptModelState.GridsNoWalls : PromptModelState.Empty;
            return new PromptModelSnapshot(
                state,
                levelsByElevation.Count > 0 ? levelsByElevation[0] : null,
                levelsByElevation.Count > 1 ? levelsByElevation[1] : null,
                levelsByElevation.Take(MaxLevelNames).ToList());
        }
    }

    /// <summary>
    /// Điều khung chat cần biết về mô hình cho gợi ý và "Làm lại câu trước" (đợt N8). Add-in: <c>PromptHost</c> đọc trong sự
    /// kiện của Revit (luồng chính); test: <see cref="PromptModelTracker"/> đặt tay.
    /// </summary>
    public interface IPromptModelInfo
    {
        /// <summary>Tình trạng mô hình đang mở.</summary>
        PromptModelSnapshot Snapshot { get; }

        /// <summary>
        /// Số bước hoàn tác (Ctrl+Z) của add-in còn trong mô hình, cộng dồn từ lúc mở Revit: mỗi Transaction "AIchatREVIT: …"
        /// được ghi thì +1, bị hoàn tác thì −1, làm lại (Ctrl+Y) thì +1. Khung chat lấy hiệu số đầu / cuối một lượt.
        /// </summary>
        int AddinUndoSteps { get; }

        /// <summary>Một trong hai giá trị trên vừa đổi (có thể từ luồng bất kỳ).</summary>
        event EventHandler? Changed;
    }

    /// <summary>Kiểu thao tác Revit báo trong sự kiện "tài liệu vừa đổi".</summary>
    public enum ModelChangeKind
    {
        Committed,
        Undone,
        Redone,
        Other,
    }

    /// <summary>
    /// Bản <see cref="IPromptModelInfo"/> không dính Revit: add-in đưa vào tên Transaction và số đếm đọc từ Revit, lớp này
    /// tính số bước. Dùng chung cho add-in và test.
    /// </summary>
    public sealed class PromptModelTracker : IPromptModelInfo
    {
        private readonly string _transactionPrefix;
        private readonly object _gate = new object();
        private PromptModelSnapshot _snapshot = PromptModelSnapshot.Unknown;
        private int _steps;

        /// <param name="transactionPrefix">Tiền tố tên Transaction của add-in ("AIchatREVIT: ").</param>
        public PromptModelTracker(string transactionPrefix)
        {
            _transactionPrefix = string.IsNullOrEmpty(transactionPrefix) ? throw new ArgumentNullException(nameof(transactionPrefix)) : transactionPrefix;
        }

        public event EventHandler? Changed;

        public PromptModelSnapshot Snapshot
        {
            get
            {
                lock (_gate)
                {
                    return _snapshot;
                }
            }
        }

        public int AddinUndoSteps
        {
            get
            {
                lock (_gate)
                {
                    return _steps;
                }
            }
        }

        /// <summary>Revit báo các Transaction vừa ghi / hoàn tác / làm lại; chỉ đếm tên có tiền tố của add-in.</summary>
        public void OnTransactions(ModelChangeKind kind, IEnumerable<string>? names)
        {
            if (names == null || kind == ModelChangeKind.Other)
            {
                return;
            }

            int count = 0;
            foreach (string name in names)
            {
                if (name != null && name.StartsWith(_transactionPrefix, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            if (count == 0)
            {
                return;
            }

            lock (_gate)
            {
                _steps += kind == ModelChangeKind.Undone ? -count : count;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void SetSnapshot(PromptModelSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            lock (_gate)
            {
                if (_snapshot.State == snapshot.State && _snapshot.LowestLevel == snapshot.LowestLevel && _snapshot.SecondLevel == snapshot.SecondLevel
                    && _snapshot.LevelNames.SequenceEqual(snapshot.LevelNames, StringComparer.Ordinal))
                {
                    return;
                }

                _snapshot = snapshot;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
