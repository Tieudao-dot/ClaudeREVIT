using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Chat.Tables;
using AIchatREVIT.Skills;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Giới hạn dấu chồng không được dựa vào bảng Unicode của nền (.NET Framework 4.8: Unicode 8.0).</summary>
    public class CombiningMarkTableTests
    {
        /// <summary>
        /// 98 dấu mà bản net48 bỏ sót trên CI: Unicode 9.0 đến 11.0, có lớp tổ hợp khác 0 (tính từ UnicodeData.txt 16.0 trừ
        /// các dấu đã có ở 8.0, theo DerivedAge.txt).
        /// </summary>
        private const string MissedOnNet48 =
            "7FD 8D3-8E1 9FE D3B-D3C 1DF6-1DF9 1DFB 10D24-10D27 10F46-10F50 1133B 11442 11446 1145E 11839-1183A 11A34 11A47 " +
            "11A99 11C3F 11D42 11D44-11D45 11D97 1E000-1E006 1E008-1E018 1E01B-1E021 1E023-1E024 1E026-1E02A 1E944-1E94A";

        [Fact]
        public void MarksUnknownToNet48_AreInTheOwnTable()
        {
            List<int> codes = MissedOnNet48.Split(' ').SelectMany(part =>
            {
                int[] ends = part.Split('-').Select(x => int.Parse(x, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
                return Enumerable.Range(ends[0], ends[ends.Length - 1] - ends[0] + 1);
            }).ToList();
            Assert.Equal(98, codes.Count);
            Assert.All(codes, code => Assert.True(CombiningMarks.IsInTable(code), code.ToString("X4")));
        }

        /// <summary>Chạy trên cả ba nền: một ký tự bị giới hạn khi và chỉ khi nằm trong bảng tự giữ.</summary>
        [Fact]
        public void EveryCodePoint_IsLimitedExactlyByTheOwnTable()
        {
            var different = new List<string>();
            for (int code = 0; code <= 0x10FFFF; code++)
            {
                if (code >= 0xD800 && code <= 0xDFFF)
                {
                    continue;
                }

                string c = char.ConvertFromUtf32(code);
                string run = string.Concat(Enumerable.Repeat(c, CombiningMarks.MaxPerLetter + 1));
                if ((CombiningMarks.Limit(run).Length < run.Length) != CombiningMarks.IsInTable(code))
                {
                    different.Add(code.ToString("X4"));
                }
            }

            Assert.True(different.Count == 0, string.Join(",", different.Take(20)) + " / " + different.Count);
        }

        /// <summary>Gộp với khung chat: bảng dán từ Excel và file Excel đính kèm cũng theo giới hạn 30 dấu.</summary>
        [Fact]
        public void PastedAndAttachedTables_AreLimitedToo()
        {
            string marks = "a" + new string('\u0316', CombiningMarks.MaxPerLetter + 500);
            Assert.True(DelimitedTableReader.TryParsePasted("X\tY\n" + marks + "\t1\n", out TableData? pasted));
            TableData attached = XlsxTableReader.Read(ProjectSandbox.Xlsx(("A",
                "<row r=\"1\">" + ProjectSandbox.Cell("A1", "X") + "</row><row r=\"2\">" + ProjectSandbox.Cell("A2", marks) + "</row>")));
            foreach (TableData table in new[] { pasted!, attached })
            {
                Assert.Equal("a" + new string('\u0316', CombiningMarks.MaxPerLetter), table.Rows[1][0]);
            }
        }

#if NET10_0_OR_GREATER
        /// <summary>Bảng tự giữ khớp từng ký tự với bảng của .NET 10. Đỏ sau khi nâng .NET thì sinh lại bảng.</summary>
        [Fact]
        public void OwnTable_EqualsTheNet10Categories()
        {
            var different = new List<string>();
            for (int code = 0; code <= 0x10FFFF; code++)
            {
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(code);
                bool mark = category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark
                    || category == UnicodeCategory.EnclosingMark;
                if (mark != CombiningMarks.IsInTable(code))
                {
                    different.Add(code.ToString("X4"));
                }
            }

            Assert.True(different.Count == 0, string.Join(",", different.Take(20)) + " / " + different.Count);
        }
#endif
    }
}
