using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.Tables;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>
    /// Sửa bộ tách CSV cho hết chậm theo bình phương: kết quả phải y nguyên bộ tách cũ (chép nguyên từ commit 33bf18a làm mốc).
    /// </summary>
    public sealed class CsvSplitterTests
    {
        private static readonly string[] Pieces =
        {
            "\"", "\"", "\"\"", "\"\"\"", ",", ";", "\t", "|", "\r", "\n", "\r\n", " ", "  ", "\u00a0", "\u3000", "\u200b", "\ufeff", "\u000b", "\u0085", "\u2028",
            "a", "1,5", "Tường", "😀", "\0",
        };

        private static void Same(string text)
        {
            foreach (char delimiter in new[] { ',', ';', '\t' })
            {
                List<List<string>> expected = OldRecords(text, delimiter).ToList();
                List<List<string>> actual = DelimitedTableReader.Records(text, delimiter).ToList();
                bool same = expected.Count == actual.Count && expected.Zip(actual, (e, a) => e.SequenceEqual(a, StringComparer.Ordinal)).All(x => x);
                Assert.True(same, "Khác bộ tách cũ, dấu " + (int)delimiter + ", đầu vào: " + string.Join(" ", text.Select(c => ((int)c).ToString("x"))));
            }
        }

        [Fact]
        public void RandomInputs_GiveTheSameRecordsAsTheOldSplitter()
        {
            var random = new Random(20261222);
            var text = new StringBuilder();
            for (int n = 0; n < 60000; n++)
            {
                text.Clear();
                int length = random.Next(0, n % 50 == 0 ? 300 : 30);
                for (int i = 0; i < length; i++)
                {
                    text.Append(Pieces[random.Next(Pieces.Length)]);
                }

                Same(text.ToString());
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("\"")]
        [InlineData("\"\"")]
        [InlineData("a,\"chưa đóng\n,b")]
        [InlineData("\" \" \"x\",y")]
        [InlineData("  \"a\r\nb\"  ,c\r\n")]
        [InlineData("\"\"\"\" \"\",z")]
        [InlineData("a\"b\"\",c")]
        public void EdgeInputs_GiveTheSameRecordsAsTheOldSplitter(string input) => Same(input);

        [Fact]
        public void FiveMegabytesOfQuotes_FinishQuickly()
        {
            const int size = 5 * 1024 * 1024;
            foreach (string text in new[]
            {
                "a" + new string('"', size - 1),
                new string(' ', size / 2) + "a" + new string('"', size / 2),
                new string('"', size),
                "\"" + new string(' ', size / 2) + "\"" + new string('"', size / 2),
            })
            {
                var watch = Stopwatch.StartNew();
                DelimitedTableReader.Records(text, ',').Count();
                try
                {
                    DelimitedTableReader.Parse(text, null);
                }
                catch (TableException)
                {
                    // Bảng không có dữ liệu cũng được: chỉ đo thời gian.
                }

                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), watch.Elapsed.ToString());
            }
        }

        [Fact]
        public void Splitting_CanBeCancelledInTheMiddleOfOneRecord()
        {
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                Assert.ThrowsAny<OperationCanceledException>(() => DelimitedTableReader.Records("a" + new string('"', 100), ',', cancel.Token).ToList());
            }
        }

        // ---------------- mốc: bộ tách cũ ----------------

        private static IEnumerable<List<string>> OldRecords(string text, char delimiter)
        {
            var record = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            bool any = false;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i += 2;
                            continue;
                        }

                        quoted = false;
                        i++;
                        continue;
                    }

                    cell.Append(c);
                    i++;
                    continue;
                }

                if (c == '"' && cell.ToString().Trim().Length == 0)
                {
                    cell.Clear();
                    quoted = true;
                    any = true;
                    i++;
                    continue;
                }

                if (c == delimiter)
                {
                    record.Add(cell.ToString());
                    cell.Clear();
                    any = true;
                    i++;
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    i++;
                    record.Add(cell.ToString());
                    cell.Clear();
                    yield return record;
                    record = new List<string>();
                    any = false;
                    continue;
                }

                cell.Append(c);
                any = true;
                i++;
            }

            if (any || cell.Length > 0 || record.Count > 0)
            {
                record.Add(cell.ToString());
                yield return record;
            }
        }
    }
}
