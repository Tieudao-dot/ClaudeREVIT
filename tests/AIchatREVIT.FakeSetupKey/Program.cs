using System;
using System.IO;
using System.Text;

namespace AIchatREVIT.FakeSetupKey
{
    /// <summary>
    /// Trả lời cố định: local = NEED_KEY, check / resend = NEED_KEY_SENT, key đúng duy nhất là <see cref="GoodKey"/>. Ghi mỗi lần được
    /// gọi vào file ở biến môi trường AICHAT_FAKE_SETUPKEY_LOG để bài thử biết bộ cài đã gọi gì.
    /// </summary>
    internal static class Program
    {
        private const string GoodKey = "CD-AAAA-BBBB-CCCC-DDDD";

        private static int Main(string[] args)
        {
            if (args.Length < 4)
            {
                return 1;
            }

            string log = Environment.GetEnvironmentVariable("AICHAT_FAKE_SETUPKEY_LOG") ?? string.Empty;
            if (log.Length > 0)
            {
                File.AppendAllText(log, args[0] + " " + args[2] + " " + args[3] + "\r\n", Encoding.ASCII);
            }

            string code = args[0] == "local" ? "NEED_KEY" : "NEED_KEY_SENT";
            if (args[0] == "key")
            {
                code = args.Length == 5 && File.ReadAllText(args[4], Encoding.UTF8).Trim() == GoodKey ? "KEY_OK" : "KEY_WRONG";
            }

            File.WriteAllText(args[1], code + "\r\nRVT-0000-0000-0000\r\n", Encoding.ASCII);
            return 0;
        }
    }
}
