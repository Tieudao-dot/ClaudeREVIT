using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// PDF có ghi chú, viết tay từng byte (không dùng PdfPig để tạo, để đối chiếu độc lập). Chữ của trang là Helvetica chuẩn
    /// (chỉ ASCII); lời ghi chú viết bằng chuỗi PDF như Acrobat, Bluebeam, Foxit ghi (ISO 32000, 12.5).
    /// </summary>
    internal sealed class CommentPdf
    {
        private readonly List<string> _objects = new List<string> { string.Empty, string.Empty };
        private readonly List<int> _pages = new List<int>();

        /// <summary>Đối tượng mới, trả số của nó.</summary>
        public int Add(string body)
        {
            _objects.Add(body);
            return _objects.Count;
        }

        /// <summary>Số của đối tượng sẽ được thêm sau <paramref name="ahead"/> đối tượng nữa (để tham chiếu trước).</summary>
        public int Next(int ahead = 0) => _objects.Count + 1 + ahead;

        public void Replace(int number, string body) => _objects[number - 1] = body;

        /// <param name="lines">Chữ của trang: (x, y, chữ) theo toạ độ của file.</param>
        /// <param name="annots">Số đối tượng, hoặc từ điển viết thẳng.</param>
        /// <param name="matrix">Hướng chữ (bốn số đầu của Tm); trang xoay thì chữ viết xoay ngược lại để người xem thấy thẳng.</param>
        public CommentPdf Page(IEnumerable<(int X, int Y, string Text)> lines, IEnumerable<string> annots, string extra = "", int width = 600, int height = 800,
            string matrix = "1 0 0 1")
        {
            var content = new StringBuilder();
            foreach ((int x, int y, string text) in lines)
            {
                content.Append("BT /F1 10 Tf ").Append(matrix).Append(' ').Append(x).Append(' ').Append(y).Append(" Tm (").Append(text).Append(") Tj ET\n");
            }

            int stream = Add("<< /Length " + content.Length + " >>\nstream\n" + content + "\nendstream");
            string list = string.Join(" ", annots);
            _pages.Add(Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + width + " " + height + "] " + extra
                + " /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> /Contents " + stream + " 0 R"
                + (list.Length > 0 ? " /Annots [" + list + "]" : string.Empty) + " >>"));
            return this;
        }

        public static string Ref(int number) => number.ToString(CultureInfo.InvariantCulture) + " 0 R";

        /// <summary>Chuỗi UTF-16BE có BOM viết dạng hex, cách Acrobat ghi chữ ngoài Latin.</summary>
        public static string Utf16(string text) => "<FEFF" + string.Concat(Encoding.BigEndianUnicode.GetBytes(text).Select(b => b.ToString("X2", CultureInfo.InvariantCulture))) + ">";

        public static string Annot(string subtype, string rect, string rest = "") => "<< /Type /Annot /Subtype /" + subtype + " /Rect [" + rect + "] " + rest + " >>";

        public byte[] Build()
        {
            _objects[0] = "<< /Type /Catalog /Pages 2 0 R >>";
            _objects[1] = "<< /Type /Pages /Count " + _pages.Count + " /Kids [" + string.Join(" ", _pages.Select(Ref)) + "] >>";
            var text = new StringBuilder("%PDF-1.7\n");
            var offsets = new List<int>();
            for (int i = 0; i < _objects.Count; i++)
            {
                offsets.Add(text.Length);
                text.Append(i + 1).Append(" 0 obj\n").Append(_objects[i]).Append("\nendobj\n");
            }

            int xref = text.Length;
            text.Append("xref\n0 ").Append(_objects.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (int offset in offsets)
            {
                text.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
            }

            text.Append("trailer\n<< /Size ").Append(_objects.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");

            // Mỗi ký tự là một byte: chữ ngoài ASCII trong chuỗi PDF phải viết bằng Utf16 hay mã thoát.
            Assert(text);
            return text.ToString().Select(c => (byte)c).ToArray();
        }

        private static void Assert(StringBuilder text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 0xFF)
                {
                    throw new InvalidOperationException("Chữ ngoài một byte trong PDF mẫu.");
                }
            }
        }
    }
}
