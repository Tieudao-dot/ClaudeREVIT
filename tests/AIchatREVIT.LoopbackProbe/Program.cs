using System;
using System.IO;
using System.Text;

namespace AIchatREVIT.LoopbackProbe
{
    /// <summary>
    /// Chương trình thăm dò cho câu hỏi kỹ thuật (a) của giai đoạn 0.
    /// CI chạy nó hai lần trên Windows: bằng tài khoản admin của máy CI và bằng một tài khoản thường
    /// tạo tạm (xem run-as-standard-user.ps1). Tham số: --out &lt;file&gt; để ghi kết quả ra file.
    /// Mã thoát 0 khi cách 1 (TcpListener, cách MCP server sẽ dùng) chạy được, 1 khi không.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string? outFile = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--out")
                {
                    outFile = args[i + 1];
                }
            }

            LoopbackCheckResult tcp = LoopbackChecks.TcpListenerOnLoopback();
            LoopbackCheckResult httpIp = LoopbackChecks.HttpListenerPrefix("127.0.0.1");
            LoopbackCheckResult httpLocalhost = LoopbackChecks.HttpListenerPrefix("localhost");

            var report = new StringBuilder();
            report.AppendLine("AIchatREVIT loopback probe");
            report.AppendLine("utc=" + DateTime.UtcNow.ToString("o"));
            report.AppendLine(LoopbackChecks.DescribeEnvironment());
            report.AppendLine(tcp.ToString());
            report.AppendLine(httpIp.ToString());
            report.AppendLine(httpLocalhost.ToString());

            string text = report.ToString();
            Console.Write(text);
            if (!string.IsNullOrEmpty(outFile))
            {
                File.WriteAllText(outFile!, text, new UTF8Encoding(false));
            }

            return tcp.Success ? 0 : 1;
        }
    }
}
