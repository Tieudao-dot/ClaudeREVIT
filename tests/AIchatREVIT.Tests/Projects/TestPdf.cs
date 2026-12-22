using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// Dựng file PDF tối giản ngay trong test (không thư viện): font Type0 không nhúng kèm bảng ToUnicode, mật khẩu chuẩn
    /// RC4 40 bit, form XObject lồng nhau. Mọi chữ do test tự viết.
    /// </summary>
    internal sealed class TestPdf
    {
        private readonly List<PageSpec> _pages = new List<PageSpec>();

        private sealed class PageSpec
        {
            public string[] Lines = new string[0];
            public bool Image;
            public bool Broken;
            public int Nested;
        }

        public string FontName { get; set; } = "Arial";

        public TestPdf Text(params string[] lines)
        {
            _pages.Add(new PageSpec { Lines = lines });
            return this;
        }

        public TestPdf ImagePage()
        {
            _pages.Add(new PageSpec { Image = true });
            return this;
        }

        public TestPdf Empty()
        {
            _pages.Add(new PageSpec());
            return this;
        }

        /// <summary>Trang có luồng nội dung khai bộ nén nhưng dữ liệu rác.</summary>
        public TestPdf BrokenPage()
        {
            _pages.Add(new PageSpec { Broken = true });
            return this;
        }

        /// <summary>Trang gọi một form XObject, form đó gọi form kế tiếp, sâu <paramref name="depth"/> tầng.</summary>
        public TestPdf NestedForms(int depth)
        {
            _pages.Add(new PageSpec { Nested = depth });
            return this;
        }

        /// <param name="userPassword">null: không mã hoá.</param>
        public byte[] Build(string? userPassword = null)
        {
            var codes = new Dictionary<char, int>();
            var objects = new List<(string Dictionary, byte[]? Stream)>();
            int Add(string dictionary, byte[]? stream = null)
            {
                objects.Add((dictionary, stream));
                return objects.Count;
            }

            int catalog = Add(string.Empty);
            int pagesRoot = Add(string.Empty);
            int font = Add(string.Empty);
            int image = Add("<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8 >>", new byte[] { 128 });
            var kids = new List<int>();
            foreach (PageSpec page in _pages)
            {
                var content = new StringBuilder();
                string resources = "/Font << /F1 " + font + " 0 R >>";
                string extra = string.Empty;
                if (page.Lines.Length > 0)
                {
                    content.Append("BT /F1 12 Tf 50 780 Td\n");
                    foreach (string line in page.Lines)
                    {
                        content.Append('<');
                        foreach (char c in line)
                        {
                            if (!codes.TryGetValue(c, out int code))
                            {
                                codes[c] = code = codes.Count + 1;
                            }

                            content.Append(code.ToString("X4", CultureInfo.InvariantCulture));
                        }

                        content.Append("> Tj 0 -20 Td\n");
                    }

                    content.Append("ET\n");
                }

                if (page.Image)
                {
                    content.Append("q 500 0 0 700 50 50 cm /Im1 Do Q\n");
                    resources += " /XObject << /Im1 " + image + " 0 R >>";
                }

                if (page.Nested > 0)
                {
                    int next = 0;
                    for (int i = 0; i < page.Nested; i++)
                    {
                        string inner = next == 0 ? string.Empty : "/Fm Do";
                        string innerResources = next == 0 ? string.Empty : " /Resources << /XObject << /Fm " + next + " 0 R >> >>";
                        next = Add("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10]" + innerResources + " >>", Encoding.ASCII.GetBytes(inner));
                    }

                    content.Append("/Fm Do\n");
                    resources += " /XObject << /Fm " + next + " 0 R >>";
                }

                int stream = page.Broken
                    ? Add("<< /Filter /NoSuchFilter >>", new byte[] { 1, 2, 3, 4 })
                    : Add("<< >>", Encoding.ASCII.GetBytes(content.ToString()));
                kids.Add(Add("<< /Type /Page /Parent " + pagesRoot + " 0 R /MediaBox [0 0 595 842] /Resources << " + resources + " >> /Contents " + stream + " 0 R" + extra + " >>"));
            }

            var cmap = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CMapName /T def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
            foreach (List<KeyValuePair<char, int>> group in codes.Select((p, i) => (p, i)).GroupBy(x => x.i / 100).Select(g => g.Select(x => x.p).ToList()))
            {
                cmap.Append(group.Count).Append(" beginbfchar\n");
                foreach (KeyValuePair<char, int> pair in group)
                {
                    cmap.Append('<').Append(pair.Value.ToString("X4", CultureInfo.InvariantCulture)).Append("> <").Append(((int)pair.Key).ToString("X4", CultureInfo.InvariantCulture)).Append(">\n");
                }

                cmap.Append("endbfchar\n");
            }

            cmap.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");
            int toUnicode = Add("<< >>", Encoding.ASCII.GetBytes(cmap.ToString()));
            int descriptor = Add("<< /Type /FontDescriptor /FontName /" + FontName + " /Flags 4 /FontBBox [0 -200 1000 900] /ItalicAngle 0 /Ascent 900 /Descent -200 /CapHeight 700 /StemV 80 >>");
            int descendant = Add("<< /Type /Font /Subtype /CIDFontType2 /BaseFont /" + FontName + " /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor " + descriptor + " 0 R /DW 500 /W [" + string.Join(" ", codes.Where(p => CharUnicodeInfo.GetUnicodeCategory(p.Key) == UnicodeCategory.NonSpacingMark).Select(p => p.Value + " [0]")) + "] >>");
            objects[font - 1] = ("<< /Type /Font /Subtype /Type0 /BaseFont /" + FontName + " /Encoding /Identity-H /DescendantFonts [" + descendant + " 0 R] /ToUnicode " + toUnicode + " 0 R >>", null);
            objects[catalog - 1] = ("<< /Type /Catalog /Pages " + pagesRoot + " 0 R >>", null);
            objects[pagesRoot - 1] = ("<< /Type /Pages /Count " + kids.Count + " /Kids [" + string.Join(" ", kids.Select(k => k + " 0 R")) + "] >>", null);

            return Write(objects, userPassword);
        }

        private static readonly byte[] Padding =
        {
            0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
            0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A,
        };

        private static byte[] Write(List<(string Dictionary, byte[]? Stream)> objects, string? password)
        {
            var id = new byte[16];
            byte[]? key = null;
            string encrypt = string.Empty;
            if (password != null)
            {
                byte[] user = Pad(password);
                byte[] owner = Rc4(Md5(Pad("chu-file")).Take(5).ToArray(), user);
                key = Md5(user.Concat(owner).Concat(BitConverter.GetBytes(-4)).Concat(id).ToArray()).Take(5).ToArray();
                encrypt = "<< /Filter /Standard /V 1 /R 2 /P -4 /O <" + Hex(owner) + "> /U <" + Hex(Rc4(key, Padding)) + "> >>";
            }

            var output = new MemoryStream();
            void Ascii(string text)
            {
                byte[] bytes = Encoding.ASCII.GetBytes(text);
                output.Write(bytes, 0, bytes.Length);
            }

            Ascii("%PDF-1.6\n");
            var offsets = new List<long>();
            for (int i = 0; i < objects.Count; i++)
            {
                offsets.Add(output.Position);
                Ascii((i + 1) + " 0 obj\n");
                (string dictionary, byte[]? stream) = objects[i];
                if (stream == null)
                {
                    Ascii(dictionary);
                }
                else
                {
                    byte[] data = key == null ? stream : Rc4(Md5(key.Concat(new[] { (byte)(i + 1), (byte)((i + 1) >> 8), (byte)((i + 1) >> 16), (byte)0, (byte)0 }).ToArray()).Take(10).ToArray(), stream);
                    Ascii(dictionary.Substring(0, dictionary.LastIndexOf(">>", StringComparison.Ordinal)) + "/Length " + data.Length + " >>\nstream\n");
                    output.Write(data, 0, data.Length);
                    Ascii("\nendstream");
                }

                Ascii("\nendobj\n");
            }

            int count = objects.Count + 1;
            if (password != null)
            {
                offsets.Add(output.Position);
                Ascii(count + " 0 obj\n" + encrypt + "\nendobj\n");
                count++;
            }

            long xref = output.Position;
            Ascii("xref\n0 " + count + "\n0000000000 65535 f \n");
            foreach (long offset in offsets)
            {
                Ascii(offset.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
            }

            Ascii("trailer\n<< /Size " + count + " /Root 1 0 R /ID [<" + Hex(id) + "> <" + Hex(id) + ">]"
                + (password != null ? " /Encrypt " + (count - 1) + " 0 R" : string.Empty) + " >>\nstartxref\n" + xref + "\n%%EOF\n");
            return output.ToArray();
        }

        private static byte[] Pad(string password) => Encoding.ASCII.GetBytes(password).Concat(Padding).Take(32).ToArray();

        private static string Hex(byte[] bytes) => string.Concat(bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));

        private static byte[] Md5(byte[] data)
        {
            using (MD5 md5 = MD5.Create())
            {
                return md5.ComputeHash(data);
            }
        }

        private static byte[] Rc4(byte[] key, byte[] data)
        {
            byte[] s = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
            for (int i = 0, k = 0; i < 256; i++)
            {
                k = (k + s[i] + key[i % key.Length]) & 255;
                (s[i], s[k]) = (s[k], s[i]);
            }

            var result = new byte[data.Length];
            for (int n = 0, i = 0, j = 0; n < data.Length; n++)
            {
                i = (i + 1) & 255;
                j = (j + s[i]) & 255;
                (s[i], s[j]) = (s[j], s[i]);
                result[n] = (byte)(data[n] ^ s[(s[i] + s[j]) & 255]);
            }

            return result;
        }
    }
}
