using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: xếp thứ tự, sinh số, kiểm trùng cho <c>renumber_elements</c>. Hàm thuần (không chạm Revit), toạ độ là
    /// đơn vị nội bộ.
    /// </summary>
    internal static class Numbering
    {
        public const string Sequence = "sequence";
        public const string ByRoom = "by_room";
        public const string Rows = "rows";
        public const string Columns = "columns";
        public const string AsListed = "as_listed";

        public static readonly string[] Modes = { Sequence, ByRoom };

        public static readonly string[] Orders = { Rows, Columns, AsListed };

        /// <summary>
        /// Xếp thứ tự: <see cref="Rows"/> (hàng từ trên xuống, trong hàng từ trái sang), <see cref="Columns"/> (cột từ trái sang,
        /// trong cột từ trên xuống), <see cref="AsListed"/> (giữ thứ tự đưa vào). Hai phần tử lệch nhau theo chiều dọc (hàng) / chiều
        /// ngang (cột) không quá <paramref name="tolerance"/> so với phần tử đầu hàng / đầu cột thì cùng hàng / cột. Phần tử không có
        /// điểm (<see cref="M1Element.Point"/>) phải được bỏ trước khi gọi (trừ <see cref="AsListed"/>).
        /// </summary>
        public static List<M1Element> Order(IReadOnlyList<M1Element> elements, string order, double tolerance)
        {
            if (order == AsListed)
            {
                return elements.ToList();
            }

            bool rows = order == Rows;

            // Trục "hàng": Y giảm dần (trên xuống) cho hàng; X tăng dần (trái sang) cho cột.
            Func<M1Element, double> across = rows ? (Func<M1Element, double>)(e => -e.Point!.Value.Y) : e => e.Point!.Value.X;
            Func<M1Element, double> along = rows ? (Func<M1Element, double>)(e => e.Point!.Value.X) : e => -e.Point!.Value.Y;
            var result = new List<M1Element>();
            var line = new List<M1Element>();
            double lineStart = 0;
            foreach (M1Element element in elements.OrderBy(across).ThenBy(along).ThenBy(e => e.Id))
            {
                if (line.Count > 0 && across(element) - lineStart > tolerance)
                {
                    result.AddRange(line.OrderBy(along).ThenBy(across).ThenBy(e => e.Id));
                    line.Clear();
                }

                if (line.Count == 0)
                {
                    lineStart = across(element);
                }

                line.Add(element);
            }

            result.AddRange(line.OrderBy(along).ThenBy(across).ThenBy(e => e.Id));
            return result;
        }

        /// <summary>Số chạy: tiền tố + (start + i × step, thêm số 0 cho đủ <paramref name="digits"/> chữ số) + hậu tố.</summary>
        public static List<string> SequenceNumbers(int count, string prefix, string suffix, int start, int step, int digits) =>
            Enumerable.Range(0, count)
                .Select(i => prefix + Padded(start + ((long)i * step), digits) + suffix)
                .ToList();

        /// <summary>
        /// Theo phòng (Đ6): tiền tố + số phòng + chữ A, B, C… (theo thứ tự đã xếp, đếm riêng từng phòng) + hậu tố. Mọi phần tử phải có
        /// <see cref="M1Element.RoomNumber"/>.
        /// </summary>
        public static List<string> ByRoomNumbers(IReadOnlyList<M1Element> ordered, string prefix, string suffix)
        {
            var next = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var numbers = new List<string>();
            foreach (M1Element element in ordered)
            {
                string room = element.RoomNumber!;
                next.TryGetValue(room, out int index);
                next[room] = index + 1;
                numbers.Add(prefix + room + Letters(index) + suffix);
            }

            return numbers;
        }

        /// <summary>0 → "A", 25 → "Z", 26 → "AA", 27 → "AB"… (như tên cột Excel).</summary>
        public static string Letters(int index)
        {
            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            string text = string.Empty;
            int n = index + 1;
            while (n > 0)
            {
                n--;
                text = (char)('A' + (n % 26)) + text;
                n /= 26;
            }

            return text;
        }

        /// <summary>Số không âm, thêm số 0 đằng trước cho đủ <paramref name="digits"/> chữ số.</summary>
        public static string Padded(long value, int digits) =>
            value.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(1, digits), '0');

        /// <summary>
        /// Số mới lặp lại trong chính tập được đánh (so như <see cref="Conflicts"/>: không phân biệt hoa thường, bỏ khoảng trắng hai
        /// đầu). Trả các cặp (số lặp, id phần tử thứ hai trở đi nhận số đó), theo thứ tự đánh.
        /// </summary>
        public static List<KeyValuePair<string, long>> Repeated(IReadOnlyList<string> newNumbers, IReadOnlyList<M1Element> ordered)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var repeated = new List<KeyValuePair<string, long>>();
            for (int i = 0; i < newNumbers.Count; i++)
            {
                string number = newNumbers[i].Trim();
                if (!seen.Add(number))
                {
                    repeated.Add(new KeyValuePair<string, long>(number, ordered[i].Id));
                }
            }

            return repeated;
        }

        /// <summary>
        /// Số mới trùng số hiện có của phần tử cùng nhóm KHÔNG được đánh lại lần này (Đ7): từ chối cả lệnh. So không phân biệt hoa
        /// thường, bỏ khoảng trắng hai đầu; số trống không tính. Trả các cặp (số trùng, id phần tử đang giữ số đó).
        /// </summary>
        public static List<KeyValuePair<string, long>> Conflicts(IEnumerable<string> newNumbers, IEnumerable<M1Element> others)
        {
            var wanted = new HashSet<string>(newNumbers.Select(n => n.Trim()), StringComparer.OrdinalIgnoreCase);
            return others
                .Where(e => !string.IsNullOrWhiteSpace(e.Number) && wanted.Contains(e.Number!.Trim()))
                .OrderBy(e => e.Id)
                .Select(e => new KeyValuePair<string, long>(e.Number!.Trim(), e.Id))
                .ToList();
        }
    }
}
