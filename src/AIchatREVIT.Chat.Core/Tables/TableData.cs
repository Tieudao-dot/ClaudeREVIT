using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Chat.Tables
{
    /// <summary>Lỗi khi đọc bảng (file hỏng, quá cỡ, định dạng chưa hỗ trợ…). Câu báo là tiếng Việt, hiện thẳng cho khách.</summary>
    public sealed class TableException : Exception
    {
        public TableException(string message)
            : base(message)
        {
        }

        public TableException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }

    /// <summary>
    /// Một bảng đã đọc và làm gọn: dòng đầu là tiêu đề, mọi dòng cùng số cột, ô là chữ một dòng đã cắt theo
    /// <see cref="PromptLimits"/>. <see cref="Notes"/> là các lưu ý cho khách (và cho Claude): đã cắt gì, chỉ đọc trang đầu…
    /// </summary>
    public sealed class TableData
    {
        internal TableData(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<string> notes)
        {
            Rows = rows;
            Notes = notes;
        }

        /// <summary>Mọi dòng, dòng 0 là tiêu đề.</summary>
        public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

        public IReadOnlyList<string> Header => Rows[0];

        /// <summary>Số dòng dữ liệu (không tính tiêu đề).</summary>
        public int DataRowCount => Rows.Count - 1;

        public int ColumnCount => Rows[0].Count;

        public IReadOnlyList<string> Notes { get; }
    }

    /// <summary>
    /// Gom dòng thô (từ CSV, dán từ Excel, .xlsx) thành <see cref="TableData"/>: bỏ dòng trống, bỏ cột trống bên phải, ô
    /// thành một dòng chữ (ký tự điều khiển, xuống dòng đổi thành dấu cách), dấu tiếng Việt dạng NFC, cắt theo giới hạn và
    /// ghi lưu ý. Dòng đầu toàn số thì coi là dữ liệu và thêm tiêu đề "Cột 1", "Cột 2"…
    /// </summary>
    internal sealed class TableBuilder
    {
        private readonly List<List<string>> _rows = new List<List<string>>();
        private readonly List<string> _notes = new List<string>();
        private int _droppedRows;
        private int _widest;
        private bool _cellCut;

        /// <summary>Đã đủ số dòng giữ lại: dòng sau chỉ đếm (để báo), không giữ.</summary>
        public bool IsFull => _rows.Count >= PromptLimits.MaxTableRows + 1;

        public void AddNote(string note)
        {
            if (!string.IsNullOrEmpty(note) && !_notes.Contains(note))
            {
                _notes.Add(note);
            }
        }

        /// <summary>Thêm một dòng (ô theo thứ tự cột). Dòng toàn ô trống bị bỏ.</summary>
        public void AddRow(IEnumerable<string?> cells)
        {
            if (IsFull)
            {
                // Đã đủ dòng: chỉ đếm dòng có chữ để báo, không làm sạch từng ô (bảng dán rất dài chạy trên luồng giao diện).
                if (cells.Any(HasVisible))
                {
                    _droppedRows++;
                }

                return;
            }

            // Chỉ làm sạch và giữ các cột trong giới hạn; cột xa hơn chỉ cần biết có chữ hay không (để báo "đã bỏ các cột bên
            // phải"). Bảng dán rộng hàng triệu ô không bị làm sạch từng ô trên luồng giao diện (bước test N8).
            var row = new List<string>();
            int lastFilled = -1;
            bool beyond = false;
            foreach (string? raw in cells)
            {
                if (row.Count >= PromptLimits.MaxTableColumns)
                {
                    beyond = beyond || HasVisible(raw);
                    continue;
                }

                string cell = Clean(raw);
                row.Add(cell);
                if (cell.Length > 0)
                {
                    lastFilled = row.Count - 1;
                }
            }

            if (lastFilled < 0 && !beyond)
            {
                return;
            }

            if (beyond)
            {
                _widest = Math.Max(_widest, PromptLimits.MaxTableColumns + 1);
            }
            else
            {
                row.RemoveRange(lastFilled + 1, row.Count - lastFilled - 1);
                _widest = Math.Max(_widest, row.Count);
            }

            _rows.Add(row);
        }

        /// <summary>Ô có chữ nhìn thấy được không (như <see cref="Clean"/> không ra chuỗi rỗng), không cấp phát chuỗi mới.</summary>
        internal static bool HasVisible(string? raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            foreach (char c in raw!)
            {
                if (!char.IsWhiteSpace(c) && !char.IsControl(c) && c != '\u2028' && c != '\u2029'
                    && char.GetUnicodeCategory(c) != UnicodeCategory.Format)
                {
                    return true;
                }
            }

            return false;
        }

        public TableData Build()
        {
            if (_rows.Count == 0)
            {
                throw new TableException(ChatTexts.TableEmpty);
            }

            int columns = _widest;
            int keptColumns = Math.Min(columns, PromptLimits.MaxTableColumns);
            var rows = new List<IReadOnlyList<string>>();
            foreach (List<string> row in _rows)
            {
                var cells = new string[keptColumns];
                for (int i = 0; i < keptColumns; i++)
                {
                    cells[i] = Cut(i < row.Count ? row[i] : string.Empty);
                }

                rows.Add(cells);
            }

            if (rows[0].All(c => c.Length == 0 || LooksNumeric(c)))
            {
                // Dòng đầu là số: không phải tiêu đề. Thêm tiêu đề "Cột N"; nếu vì thế quá số dòng thì bỏ dòng cuối.
                rows.Insert(0, Enumerable.Range(1, keptColumns).Select(ChatTexts.TableColumnName).ToArray());
                if (rows.Count > PromptLimits.MaxTableRows + 1)
                {
                    rows.RemoveAt(rows.Count - 1);
                    _droppedRows++;
                }
            }
            else
            {
                string[] header = rows[0].ToArray();
                for (int i = 0; i < header.Length; i++)
                {
                    if (header[i].Length == 0)
                    {
                        header[i] = ChatTexts.TableColumnName(i + 1);
                    }
                }

                rows[0] = header;
            }

            var notes = new List<string>(_notes);
            if (_droppedRows > 0)
            {
                notes.Add(ChatTexts.TableNoteRowsDropped(PromptLimits.MaxTableRows, _droppedRows));
            }

            if (columns > keptColumns)
            {
                notes.Add(ChatTexts.TableNoteColumnsDropped(PromptLimits.MaxTableColumns));
            }

            if (_cellCut)
            {
                notes.Add(ChatTexts.TableNoteCellsCut(PromptLimits.MaxTableCellChars));
            }

            return new TableData(rows, notes);
        }

        /// <summary>Số kiểu 12, -3.5, 1.5E-3, 6000,5 (dấu phẩy thập phân).</summary>
        internal static bool LooksNumeric(string text) =>
            double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out _);

        private string Cut(string cell)
        {
            if (cell.Length <= PromptLimits.MaxTableCellChars)
            {
                return cell;
            }

            _cellCut = true;
            int length = PromptLimits.MaxTableCellChars - 1;
            if (char.IsHighSurrogate(cell[length - 1]))
            {
                length--;
            }

            return cell.Substring(0, length) + "…";
        }

        /// <summary>
        /// Tên (tên file, tên trang tính) đưa vào dòng giới thiệu / lưu ý: làm sạch như ô và cắt còn tối đa
        /// <paramref name="maxChars"/> ký tự (thêm "…"). Tên trang tính trong file .xlsx do người khác gửi có thể chứa xuống dòng
        /// (<c>&amp;#10;</c>) và rất dài: không được thành dòng chữ riêng trong tin nhắn (bước test N8).
        /// </summary>
        internal static string Short(string? raw, int maxChars)
        {
            string text = Clean(raw);
            if (text.Length <= maxChars)
            {
                return text;
            }

            int length = maxChars - 1;
            if (char.IsHighSurrogate(text[length - 1]))
            {
                length--;
            }

            return text.Substring(0, length) + "…";
        }

        /// <summary>Ô thành một dòng: ký tự điều khiển (cả xuống dòng, tab) thành dấu cách, ký tự định dạng vô hình bị bỏ, gộp dấu cách, NFC.</summary>
        internal static string Clean(string? raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(raw!.Length);
            bool space = false;
            foreach (char c in raw)
            {
                if (char.GetUnicodeCategory(c) == UnicodeCategory.Format)
                {
                    // Ký tự định dạng vô hình (đảo chiều chữ U+202E, U+2066…, khoảng trắng rộng 0, BOM U+FEFF, gạch nối mềm): bỏ hẳn,
                    // để chữ trong khung xem trước đúng là chữ gửi Claude, không bị đảo hay giấu (bước test N8).
                    continue;
                }

                bool isSpace = char.IsWhiteSpace(c) || char.IsControl(c) || c == '\u2028' || c == '\u2029';
                if (isSpace)
                {
                    space = sb.Length > 0;
                    continue;
                }

                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }

                sb.Append(c);
            }

            string text = CombiningMarks.Limit(sb.ToString());
            try
            {
                return text.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException)
            {
                // Chuỗi có nửa cặp surrogate lẻ: giữ nguyên.
                return text;
            }
        }
    }
}
