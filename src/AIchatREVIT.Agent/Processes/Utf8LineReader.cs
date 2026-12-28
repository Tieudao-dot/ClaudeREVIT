using System;
using System.IO;
using System.Text;

namespace AIchatREVIT.Agent.Processes
{
    /// <summary>
    /// Đọc từng dòng UTF-8 từ một luồng byte (stdout của Claude Code). Tách dòng ở byte '\n' (byte này không bao giờ nằm
    /// giữa một ký tự UTF-8 nhiều byte), nên ký tự bị cắt giữa hai lần đọc vẫn ghép đúng. Bỏ BOM ở đầu luồng và '\r' ở
    /// cuối dòng (CRLF). Byte UTF-8 hỏng thành ký tự thay thế U+FFFD. Dòng dài quá <see cref="MaxLineBytes"/> bị bỏ hẳn
    /// (đếm ở <see cref="SkippedLongLines"/>) để dữ liệu xấu không ngốn bộ nhớ.
    /// </summary>
    public sealed class Utf8LineReader
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, false);

        private readonly Stream _stream;
        private readonly byte[] _buffer;
        private byte[] _line = new byte[4096];
        private int _lineLength;
        private int _bufferPos;
        private int _bufferLength;
        private bool _atStart = true;
        private bool _skipping;
        private bool _eof;

        public Utf8LineReader(Stream stream, int maxLineBytes, int bufferSize = 65536)
        {
            _stream = stream ?? throw new ArgumentNullException(nameof(stream));
            if (maxLineBytes < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxLineBytes));
            }

            MaxLineBytes = maxLineBytes;
            _buffer = new byte[Math.Max(1, bufferSize)];
        }

        public int MaxLineBytes { get; }

        /// <summary>Số dòng bị bỏ vì quá dài.</summary>
        public int SkippedLongLines { get; private set; }

        /// <summary>Dòng kế tiếp (không kèm '\n', '\r'); null khi hết luồng. Đọc đồng bộ (chặn tới khi có dòng).</summary>
        public string? ReadLine()
        {
            while (true)
            {
                if (_bufferPos >= _bufferLength)
                {
                    if (_eof)
                    {
                        return FinishAtEnd();
                    }

                    _bufferLength = _stream.Read(_buffer, 0, _buffer.Length);
                    _bufferPos = 0;
                    if (_bufferLength <= 0)
                    {
                        _bufferLength = 0;
                        _eof = true;
                        continue;
                    }
                }

                int newline = Array.IndexOf(_buffer, (byte)'\n', _bufferPos, _bufferLength - _bufferPos);
                int end = newline >= 0 ? newline : _bufferLength;
                AppendToLine(_buffer, _bufferPos, end - _bufferPos);
                _bufferPos = newline >= 0 ? newline + 1 : _bufferLength;

                if (newline >= 0)
                {
                    if (_skipping)
                    {
                        _skipping = false;
                        _lineLength = 0;
                        continue;
                    }

                    return TakeLine();
                }
            }
        }

        private string? FinishAtEnd()
        {
            if (_skipping)
            {
                _skipping = false;
                _lineLength = 0;
                return null;
            }

            if (_lineLength == 0)
            {
                return null;
            }

            // Dòng cuối không có '\n' (tiến trình bị tắt giữa chừng): vẫn trả về, bộ đọc JSON tự bỏ nếu hỏng.
            return TakeLine();
        }

        private void AppendToLine(byte[] source, int offset, int count)
        {
            if (count <= 0 || _skipping)
            {
                return;
            }

            if (_lineLength + count > MaxLineBytes)
            {
                _skipping = true;
                _lineLength = 0;
                SkippedLongLines++;
                if (_line.Length > 65536)
                {
                    _line = new byte[4096]; // trả lại bộ nhớ của dòng quá dài
                }

                return;
            }

            if (_lineLength + count > _line.Length)
            {
                int size = _line.Length;
                while (size < _lineLength + count)
                {
                    size *= 2;
                }

                Array.Resize(ref _line, Math.Min(size, Math.Max(MaxLineBytes, 1)));
            }

            Buffer.BlockCopy(source, offset, _line, _lineLength, count);
            _lineLength += count;
        }

        private string TakeLine()
        {
            int length = _lineLength;
            if (length > 0 && _line[length - 1] == (byte)'\r')
            {
                length--;
            }

            int start = 0;
            if (_atStart)
            {
                // BOM ở đầu luồng (có thể tới qua nhiều lần đọc): chỉ xét ở dòng đầu tiên.
                _atStart = false;
                if (length >= 3 && _line[0] == 0xEF && _line[1] == 0xBB && _line[2] == 0xBF)
                {
                    start = 3;
                }
            }

            string text = Utf8.GetString(_line, start, length - start);
            _lineLength = 0;
            return text;
        }
    }
}
