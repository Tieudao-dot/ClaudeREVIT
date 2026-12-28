using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace AIchatREVIT.Chat.Projects
{
    /// <summary>
    /// Xem nhanh một file .rvt / .rfa KHÔNG mở bằng Revit: file là "compound file" (OLE), trong đó luồng <c>BasicFileInfo</c>
    /// ghi chữ UTF-16 như "Worksharing: Not enabled", "Format: 2024". Định dạng này Autodesk không công bố nên đây chỉ là xem
    /// nhanh: không đọc được thì là "chưa rõ". Chỗ quyết định có mở hay không vẫn là <c>BasicFileInfo</c> của Revit
    /// (<see cref="Tools.Core.IBackgroundRevit.Inspect"/>). Dữ liệu không tin cậy: mọi chuỗi sector và cỡ đều có trần.
    /// </summary>
    public sealed class RevitFileHeader
    {
        private static readonly byte[] Signature = { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };

        private const int MaxChain = 1 << 16;
        private const int MaxStreamBytes = 64 * 1024;
        private const uint EndOfChain = 0xFFFFFFFE;
        private const uint MaxRegular = 0xFFFFFFFA;

        private RevitFileHeader(int year, bool? workshared, bool central)
        {
            Year = year;
            Workshared = workshared;
            Central = central;
        }

        /// <summary>Đời Revit đã lưu file; 0 là chưa rõ.</summary>
        public int Year { get; }

        /// <summary>Null là chưa rõ.</summary>
        public bool? Workshared { get; }

        public bool Central { get; }

        public static RevitFileHeader Unknown { get; } = new RevitFileHeader(0, null, false);

        /// <summary>Đọc phần đầu file. Không ném lỗi vì nội dung file: sai định dạng thì <see cref="Unknown"/>.</summary>
        public static RevitFileHeader Read(Stream stream, CancellationToken token)
        {
            try
            {
                byte[]? info = Extract(stream, "BasicFileInfo", token);
                return info == null ? Unknown : Parse(info);
            }
            catch (InvalidDataException)
            {
                return Unknown;
            }
        }

        internal static RevitFileHeader Parse(byte[] info)
        {
            string? format = After(info, "Format: ");
            int year = Year4(format);
            if (year == 0)
            {
                year = Year4(After(info, "Revit Build: "));
            }

            string? worksharing = After(info, "Worksharing: ");
            string central = After(info, "Central Model Path: ") ?? string.Empty;
            bool? workshared = null;
            bool isCentral = false;
            if (worksharing != null && worksharing.Trim().Length > 0)
            {
                workshared = worksharing.IndexOf("Not enabled", StringComparison.OrdinalIgnoreCase) < 0;
                isCentral = worksharing.IndexOf("Central", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            else if (central.Trim().Length > 0)
            {
                workshared = true;
            }

            return new RevitFileHeader(year, workshared, isCentral);
        }

        private static int Year4(string? text)
        {
            if (text == null)
            {
                return 0;
            }

            for (int i = 0; i + 4 <= text.Length; i++)
            {
                if (text[i] == '2' && text[i + 1] == '0' && char.IsDigit(text[i + 2]) && char.IsDigit(text[i + 3])
                    && (i + 4 == text.Length || !char.IsDigit(text[i + 4])))
                {
                    return 2000 + ((text[i + 2] - '0') * 10) + (text[i + 3] - '0');
                }
            }

            return 0;
        }

        /// <summary>Phần còn lại của dòng sau <paramref name="label"/> (chữ UTF-16LE, có thể bắt đầu ở byte lẻ).</summary>
        private static string? After(byte[] data, string label)
        {
            byte[] pattern = Encoding.Unicode.GetBytes(label);
            for (int i = 0; i + pattern.Length <= data.Length; i++)
            {
                int k = 0;
                while (k < pattern.Length && data[i + k] == pattern[k])
                {
                    k++;
                }

                if (k < pattern.Length)
                {
                    continue;
                }

                var line = new StringBuilder();
                for (int p = i + pattern.Length; p + 1 < data.Length && line.Length < 300; p += 2)
                {
                    char c = (char)(data[p] | (data[p + 1] << 8));
                    if (c == '\0' || c == '\r' || c == '\n')
                    {
                        break;
                    }

                    line.Append(c);
                }

                return line.ToString();
            }

            return null;
        }

        // ---------------- compound file ----------------

        private static byte[]? Extract(Stream stream, string name, CancellationToken token)
        {
            var header = new byte[512];
            if (!ReadAt(stream, 0, header, header.Length))
            {
                return null;
            }

            for (int i = 0; i < Signature.Length; i++)
            {
                if (header[i] != Signature[i])
                {
                    return null;
                }
            }

            int shift = header[0x1E] | (header[0x1F] << 8);
            int miniShift = header[0x20] | (header[0x21] << 8);
            if ((shift != 9 && shift != 12) || miniShift != 6)
            {
                return null;
            }

            int sector = 1 << shift;
            var fat = new FatTable(stream, header, sector, token);

            // Thư mục: tìm mục theo tên, đồng thời lấy mục gốc (chứa dòng mini).
            uint directory = U32(header, 0x30);
            uint rootStart = EndOfChain;
            long rootSize = 0;
            uint start = EndOfChain;
            long size = -1;
            var buffer = new byte[sector];
            bool first = true;
            for (int count = 0; directory <= MaxRegular && count < 4096 && size < 0; count++, directory = fat.Next(directory))
            {
                token.ThrowIfCancellationRequested();
                if (!ReadAt(stream, Offset(directory, sector), buffer, sector))
                {
                    return null;
                }

                for (int entry = 0; entry + 128 <= sector; entry += 128)
                {
                    int type = buffer[entry + 66];
                    if (first && entry == 0)
                    {
                        rootStart = U32(buffer, entry + 116);
                        rootSize = U32(buffer, entry + 120);
                    }

                    int nameBytes = buffer[entry + 64] | (buffer[entry + 65] << 8);
                    if (type == 2 && nameBytes >= 2 && nameBytes <= 64
                        && string.Equals(Encoding.Unicode.GetString(buffer, entry, nameBytes - 2), name, StringComparison.Ordinal))
                    {
                        start = U32(buffer, entry + 116);
                        size = U32(buffer, entry + 120);
                        break;
                    }
                }

                first = false;
            }

            if (size <= 0 || size > MaxStreamBytes)
            {
                return null;
            }

            var result = new byte[size];
            uint cutoff = U32(header, 0x38);
            if (size >= cutoff)
            {
                int done = 0;
                for (uint s = start; s <= MaxRegular && done < result.Length; s = fat.Next(s))
                {
                    int take = Math.Min(sector, result.Length - done);
                    if (!ReadAt(stream, Offset(s, sector), buffer, take))
                    {
                        return null;
                    }

                    Array.Copy(buffer, 0, result, done, take);
                    done += take;
                }

                return done == result.Length ? result : null;
            }

            // Luồng nhỏ nằm trong dòng mini của mục gốc, sector 64 byte, bảng miniFAT.
            var rootChain = new List<uint>();
            for (uint s = rootStart; s <= MaxRegular && rootChain.Count < MaxChain && (long)rootChain.Count * sector < rootSize; s = fat.Next(s))
            {
                rootChain.Add(s);
            }

            var miniFat = new List<uint>();
            for (uint s = U32(header, 0x3C); s <= MaxRegular && miniFat.Count < MaxChain; s = fat.Next(s))
            {
                if (!ReadAt(stream, Offset(s, sector), buffer, sector))
                {
                    return null;
                }

                for (int i = 0; i + 4 <= sector; i += 4)
                {
                    miniFat.Add(U32(buffer, i));
                }
            }

            int written = 0;
            uint mini = start;
            var small = new byte[64];
            while (written < result.Length)
            {
                token.ThrowIfCancellationRequested();
                long at = (long)mini * 64;
                int index = (int)(at / sector);
                if (mini > MaxRegular || index >= rootChain.Count || !ReadAt(stream, Offset(rootChain[index], sector) + (at % sector), small, 64))
                {
                    return null;
                }

                int take = Math.Min(64, result.Length - written);
                Array.Copy(small, 0, result, written, take);
                written += take;
                mini = mini < miniFat.Count ? miniFat[(int)mini] : EndOfChain;
            }

            return result;
        }

        private static long Offset(uint sector, int size) => (sector + 1L) * size;

        private static uint U32(byte[] b, int at) => (uint)(b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24));

        private static bool ReadAt(Stream stream, long offset, byte[] into, int count)
        {
            if (offset < 0 || offset + count > stream.Length)
            {
                return false;
            }

            stream.Position = offset;
            int done = 0;
            while (done < count)
            {
                int read = stream.Read(into, done, count - done);
                if (read <= 0)
                {
                    return false;
                }

                done += read;
            }

            return true;
        }

        private sealed class FatTable
        {
            private readonly Stream _stream;
            private readonly int _sector;
            private readonly List<uint> _fatSectors = new List<uint>();
            private readonly Dictionary<uint, byte[]> _cache = new Dictionary<uint, byte[]>();
            private readonly CancellationToken _token;
            private int _steps;

            public FatTable(Stream stream, byte[] header, int sector, CancellationToken token)
            {
                _stream = stream;
                _sector = sector;
                _token = token;
                for (int i = 0; i < 109; i++)
                {
                    uint s = U32(header, 0x4C + (i * 4));
                    if (s <= MaxRegular)
                    {
                        _fatSectors.Add(s);
                    }
                }

                uint difat = U32(header, 0x44);
                var buffer = new byte[sector];
                for (int n = 0; difat <= MaxRegular && n < 512 && _fatSectors.Count < MaxChain; n++)
                {
                    token.ThrowIfCancellationRequested();
                    if (!ReadAt(stream, Offset(difat, sector), buffer, sector))
                    {
                        break;
                    }

                    for (int i = 0; i + 8 <= sector; i += 4)
                    {
                        uint s = U32(buffer, i);
                        if (s <= MaxRegular)
                        {
                            _fatSectors.Add(s);
                        }
                    }

                    difat = U32(buffer, sector - 4);
                }
            }

            public uint Next(uint sectorId)
            {
                // Chặn vòng lặp trong file hỏng hay cố ý.
                if (++_steps > MaxChain * 4)
                {
                    throw new InvalidDataException();
                }

                _token.ThrowIfCancellationRequested();
                int perSector = _sector / 4;
                uint index = sectorId / (uint)perSector;
                if (index >= _fatSectors.Count)
                {
                    return EndOfChain;
                }

                if (!_cache.TryGetValue(index, out byte[]? table))
                {
                    table = new byte[_sector];
                    if (!ReadAt(_stream, Offset(_fatSectors[(int)index], _sector), table, _sector))
                    {
                        return EndOfChain;
                    }

                    if (_cache.Count < 64)
                    {
                        _cache[index] = table;
                    }
                }

                return U32(table, (int)(sectorId % (uint)perSector) * 4);
            }
        }
    }
}
