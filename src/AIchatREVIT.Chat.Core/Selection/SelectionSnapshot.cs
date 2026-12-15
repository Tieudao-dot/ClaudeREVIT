using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Chat.ViewModels;

namespace AIchatREVIT.Chat.Selection
{
    /// <summary>
    /// Phần tử đang chọn trong Revit, như khung chat thấy (đợt UX 2, đợt B, U2). Chỉ có số lượng, số theo loại (tên tiếng Việt) và, khi không quá
    /// nhiều, mã phần tử của chính mô hình; không có tên file, đường dẫn hay chữ từ máy chủ.
    /// </summary>
    public sealed class SelectionSnapshot
    {
        public static readonly SelectionSnapshot Empty = new SelectionSnapshot(0, new KeyValuePair<string, int>[0], new long[0]);

        /// <param name="count">Tổng số phần tử đang chọn.</param>
        /// <param name="kinds">Số theo loại (đã đổi sang tiếng Việt, xếp từ nhiều tới ít).</param>
        /// <param name="ids">Mã phần tử khi số lượng không vượt <c>Ux2BLimits.SelectionMaxIds</c>; quá thì rỗng (chỉ gửi số lượng).</param>
        public SelectionSnapshot(int count, IReadOnlyList<KeyValuePair<string, int>> kinds, IReadOnlyList<long> ids)
        {
            Count = Math.Max(0, count);
            Kinds = kinds ?? new KeyValuePair<string, int>[0];
            Ids = ids ?? new long[0];
        }

        public int Count { get; }

        public IReadOnlyList<KeyValuePair<string, int>> Kinds { get; }

        public IReadOnlyList<long> Ids { get; }

        /// <summary>Khoá so sánh hai ảnh chụp (cùng số lượng, loại và mã thì coi là không đổi).</summary>
        public string Key => Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|"
            + string.Join(",", Kinds.Select(k => k.Key + "=" + k.Value)) + "|" + string.Join(",", Ids);

        public bool HasWalls => Kinds.Any(k => k.Key == CategoryNames.Wall);

        /// <summary>Chữ mô tả cho nhãn: "3 phần tử: 3 tường".</summary>
        public string Describe() => ChatTexts.SelectionDescription(Count, Kinds.Take(Ux2BLimits.SelectionMaxCategories).ToList());
    }


    /// <summary>Nguồn phần đang chọn (add-in: <c>SelectionHost</c> đọc trong sự kiện rảnh của Revit; test: đặt tay).</summary>
    public interface ISelectionSource
    {
        SelectionSnapshot Current { get; }

        /// <summary>Phần chọn vừa đổi (có thể từ luồng bất kỳ).</summary>
        event EventHandler? Changed;
    }

    /// <summary>Nguồn phần chọn đặt tay (test, và chỗ add-in đẩy dữ liệu vào).</summary>
    public sealed class SelectionTracker : ISelectionSource
    {
        private readonly object _gate = new object();
        private SelectionSnapshot _current = SelectionSnapshot.Empty;

        public event EventHandler? Changed;

        public SelectionSnapshot Current
        {
            get
            {
                lock (_gate)
                {
                    return _current;
                }
            }
        }

        public void Set(SelectionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            lock (_gate)
            {
                if (_current.Key == snapshot.Key)
                {
                    return;
                }

                _current = snapshot;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Tên tiếng Việt của loại phần tử (theo <c>BuiltInCategory</c>, viết dạng chữ <c>OST_…</c>), dùng cho nhãn chọn và thẻ "Đã tạo".</summary>
    public static class CategoryNames
    {
        public const string Wall = "tường";

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["OST_Walls"] = Wall,
            ["OST_Floors"] = "sàn",
            ["OST_Roofs"] = "mái",
            ["OST_Doors"] = "cửa đi",
            ["OST_Windows"] = "cửa sổ",
            ["OST_Columns"] = "cột",
            ["OST_StructuralColumns"] = "cột kết cấu",
            ["OST_StructuralFraming"] = "dầm",
            ["OST_Stairs"] = "cầu thang",
            ["OST_StairsRailing"] = "lan can",
            ["OST_Railings"] = "lan can",
            ["OST_Ceilings"] = "trần",
            ["OST_Rooms"] = "phòng",
            ["OST_Grids"] = "trục",
            ["OST_Levels"] = "tầng",
            ["OST_Sheets"] = "sheet",
            ["OST_Views"] = "khung nhìn",
            ["OST_Dimensions"] = "kích thước",
            ["OST_CurtainWallPanels"] = "tấm kính",
            ["OST_CurtainWallMullions"] = "đố",
            ["OST_GenericModel"] = "khối chung",
            ["OST_Furniture"] = "đồ nội thất",
            ["OST_RoomSeparationLines"] = "đường phân phòng",
            ["OST_Openings"] = "ô mở",
            ["OST_ShaftOpening"] = "ô mở",
            ["OST_Tags"] = "thẻ ghi chú",
            ["OST_WallTags"] = "thẻ ghi chú",
        };

        /// <summary>
        /// Tên hiện cho khách: tên tiếng Việt nếu biết; không thì tên loại Revit trả (<paramref name="fallback"/>, đã cắt ngắn); không có cả hai thì
        /// "phần tử khác".
        /// </summary>
        public static string Vietnamese(string? builtInName, string? fallback)
        {
            if (!string.IsNullOrEmpty(builtInName) && Names.TryGetValue(builtInName!, out string? name))
            {
                return name;
            }

            // Tên loại có thể do người dùng đặt (loại phụ, lớp CAD): chỉ giữ chữ nhìn thấy, một dòng, rồi mới cắt; tên này đi vào câu bối cảnh gửi Claude.
            var flat = new System.Text.StringBuilder();
            bool space = false;
            foreach (char c in fallback ?? string.Empty)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
                {
                    space = flat.Length > 0;
                    continue;
                }

                if (space)
                {
                    flat.Append(' ');
                    space = false;
                }

                flat.Append(c);
            }

            string text = flat.ToString();
            if (text.Length == 0)
            {
                return "phần tử khác";
            }

            return text.Length <= 30 ? text.ToLowerInvariant() : text.Substring(0, 30).ToLowerInvariant();
        }

        /// <summary>Gộp danh sách (khoá loại, số) thành số theo tên hiện, xếp từ nhiều tới ít (cùng số thì theo tên).</summary>
        public static IReadOnlyList<KeyValuePair<string, int>> Group(IEnumerable<KeyValuePair<string, int>> items)
        {
            var sum = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> item in items)
            {
                sum[item.Key] = (sum.TryGetValue(item.Key, out int current) ? current : 0) + item.Value;
            }

            return sum.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).ToList();
        }
    }
}
