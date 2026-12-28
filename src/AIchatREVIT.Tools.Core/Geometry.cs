using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Hình học mặt bằng dùng để kiểm tham số trước khi gửi Revit (đơn vị mm).</summary>
    public static class PlanGeometry
    {
        /// <summary>Diện tích có dấu (dương nếu ngược chiều kim đồng hồ).</summary>
        public static double SignedArea(IReadOnlyList<XY> polygon)
        {
            double sum = 0;
            for (int i = 0; i < polygon.Count; i++)
            {
                XY a = polygon[i];
                XY b = polygon[(i + 1) % polygon.Count];
                sum += (a.X * b.Y) - (b.X * a.Y);
            }

            return sum / 2;
        }

        public static double Perimeter(IReadOnlyList<XY> polygon)
        {
            double sum = 0;
            for (int i = 0; i < polygon.Count; i++)
            {
                sum += polygon[i].DistanceTo(polygon[(i + 1) % polygon.Count]);
            }

            return sum;
        }

        /// <summary>
        /// Chuẩn hoá biên sàn: bỏ điểm cuối trùng điểm đầu, kiểm điểm trùng, diện tích, tự cắt; trả đa giác ngược chiều kim
        /// đồng hồ. Lỗi thì ném <see cref="ToolException"/> nói rõ điểm nào.
        /// </summary>
        public static List<XY> NormalizeBoundary(IReadOnlyList<XY> points, string path)
        {
            var polygon = new List<XY>(points);
            if (polygon.Count > 3 && polygon[0].DistanceTo(polygon[polygon.Count - 1]) < ToolLimits.PointToleranceMm)
            {
                polygon.RemoveAt(polygon.Count - 1);
            }

            if (polygon.Count < 3)
            {
                throw new ToolException(path + ": a floor boundary needs at least 3 distinct points.");
            }

            for (int i = 0; i < polygon.Count; i++)
            {
                int next = (i + 1) % polygon.Count;
                if (polygon[i].DistanceTo(polygon[next]) < ToolLimits.MinSegmentMm)
                {
                    throw new ToolException(path + "[" + I(i) + "] and " + path + "[" + I(next) + "] are closer than "
                        + I(ToolLimits.MinSegmentMm) + " mm. Remove the duplicate point. Nothing was changed.");
                }
            }

            for (int i = 0; i < polygon.Count; i++)
            {
                for (int j = i + 1; j < polygon.Count; j++)
                {
                    bool adjacent = j == i + 1 || (i == 0 && j == polygon.Count - 1);
                    if (adjacent)
                    {
                        continue;
                    }

                    if (SegmentsIntersect(polygon[i], polygon[(i + 1) % polygon.Count], polygon[j], polygon[(j + 1) % polygon.Count]))
                    {
                        throw new ToolException(path + ": the boundary crosses itself (edge " + I(i) + "→" + I((i + 1) % polygon.Count) + " meets edge "
                            + I(j) + "→" + I((j + 1) % polygon.Count) + "). List the corners in order around the floor. Nothing was changed.");
                    }
                }
            }

            double area = Math.Abs(SignedArea(polygon));
            if (area < ToolLimits.MinFloorAreaMm2)
            {
                throw new ToolException(path + ": the boundary encloses almost no area (" + UnitConverterExtensions.Round(area, 0).ToString(CultureInfo.InvariantCulture)
                    + " mm², at least " + I(ToolLimits.MinFloorAreaMm2) + " mm² needed). Check that the points are not all on one line. Nothing was changed.");
            }

            for (int i = 0; i < polygon.Count; i++)
            {
                // Hai cạnh liền nhau đi ngược chiều nhau (biên gập lại trên chính nó).
                XY before = polygon[(i + polygon.Count - 1) % polygon.Count];
                XY at = polygon[i];
                XY after = polygon[(i + 1) % polygon.Count];
                double ax = at.X - before.X, ay = at.Y - before.Y, bx = after.X - at.X, by = after.Y - at.Y;
                double cross = (ax * by) - (ay * bx);
                double dot = (ax * bx) + (ay * by);
                if (dot < 0 && Math.Abs(cross) <= 1e-9 * Math.Sqrt(((ax * ax) + (ay * ay)) * ((bx * bx) + (by * by))))
                {
                    throw new ToolException(path + ": the boundary crosses itself (it doubles back at point " + I(i) + "). List the corners in order around the floor. Nothing was changed.");
                }
            }

            if (SignedArea(polygon) < 0)
            {
                polygon.Reverse();
            }

            return polygon;
        }

        /// <summary>Hai đoạn thẳng có điểm chung (kể cả chạm đầu mút, chồng lên nhau).</summary>
        public static bool SegmentsIntersect(XY p1, XY p2, XY q1, XY q2)
        {
            double d1 = Cross(q1, q2, p1);
            double d2 = Cross(q1, q2, p2);
            double d3 = Cross(p1, p2, q1);
            double d4 = Cross(p1, p2, q2);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
            {
                return true;
            }

            return (d1 == 0 && OnSegment(q1, q2, p1)) || (d2 == 0 && OnSegment(q1, q2, p2))
                || (d3 == 0 && OnSegment(p1, p2, q1)) || (d4 == 0 && OnSegment(p1, p2, q2));
        }

        private static double Cross(XY a, XY b, XY c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

        private static bool OnSegment(XY a, XY b, XY p) =>
            Math.Min(a.X, b.X) <= p.X && p.X <= Math.Max(a.X, b.X) && Math.Min(a.Y, b.Y) <= p.Y && p.Y <= Math.Max(a.Y, b.Y);

        private static string I(double value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Tên trục: số (1, 2, 3…) và chữ (A, B… Z, AA, AB…) bỏ các chữ dễ nhầm trong <see cref="ToolDefaults.SkippedGridLetters"/>.</summary>
    public static class GridLabels
    {
        private static readonly char[] Alphabet = Enumerable.Range('A', 26).Select(c => (char)c)
            .Where(c => ToolDefaults.SkippedGridLetters.IndexOf(c) < 0).ToArray();

        /// <summary>Ký tự Revit không cho dùng trong tên trục / tầng.</summary>
        public const string ForbiddenNameChars = "\\:{}[]|;<>?`~";

        public static IReadOnlyList<string> Numbers(int first, int count) =>
            Enumerable.Range(0, count).Select(i => (first + i).ToString(CultureInfo.InvariantCulture)).ToList();

        public static IReadOnlyList<string> Letters(string first, int count)
        {
            int start = LetterIndex(first);
            if (start < 0)
            {
                throw new ToolException("first_letter \"" + first + "\" is not a valid grid letter. Use capital letters A–Z without "
                    + string.Join(", ", ToolDefaults.SkippedGridLetters.ToCharArray()) + " (for example \"A\" or \"AA\").");
            }

            return Enumerable.Range(start, count).Select(LetterAt).ToList();
        }

        /// <summary>Nhãn thứ <paramref name="index"/> (0 → A, 23 → Z, 24 → AA…).</summary>
        public static string LetterAt(int index)
        {
            var builder = new StringBuilder();
            int n = index + 1;
            while (n > 0)
            {
                n--;
                builder.Insert(0, Alphabet[n % Alphabet.Length]);
                n /= Alphabet.Length;
            }

            return builder.ToString();
        }

        /// <summary>Vị trí của nhãn chữ, hoặc -1 nếu nhãn không hợp lệ.</summary>
        public static int LetterIndex(string label)
        {
            if (string.IsNullOrEmpty(label) || label.Length > ToolLimits.MaxGridLetterLength)
            {
                return -1;
            }

            int n = 0;
            foreach (char c in label)
            {
                int digit = Array.IndexOf(Alphabet, c);
                if (digit < 0)
                {
                    return -1;
                }

                n = (n * Alphabet.Length) + digit + 1;
            }

            return n - 1;
        }

        /// <summary>Kiểm tên trục / tầng; trả câu lỗi hoặc null.</summary>
        public static string? CheckName(string name)
        {
            if (name.Trim().Length == 0)
            {
                return "must not be empty";
            }

            // Không dùng FirstOrDefault + so với default(char): ký tự NUL chính là default(char) nên lọt qua (bước test LV1-L1). Ký tự định
            // dạng và dấu ngắt dòng / đoạn (U+2028, U+2029, U+202E…) cũng không được vào tên: hộp hỏi và nhật ký hiện tên này.
            foreach (char c in name)
            {
                System.Globalization.UnicodeCategory category = char.GetUnicodeCategory(c);
                bool invisible = char.IsControl(c) || category == System.Globalization.UnicodeCategory.Format
                    || category == System.Globalization.UnicodeCategory.LineSeparator || category == System.Globalization.UnicodeCategory.ParagraphSeparator;
                if (invisible || ForbiddenNameChars.IndexOf(c) >= 0)
                {
                    return "contains a character Revit does not allow in names (" + (invisible ? "control or invisible character" : "'" + c + "'") + ")";
                }
            }

            return null;
        }
    }
}
