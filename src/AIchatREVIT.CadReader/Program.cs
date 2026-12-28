using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ACadSharp;
using ACadSharp.Exceptions;
using ACadSharp.IO;
using AIchatREVIT.Chat.Projects;
using AIchatREVIT.Json;

namespace AIchatREVIT.CadReader
{
    /// <summary>
    /// Đọc MỘT file DWG hoặc DXF: toàn bộ byte vào qua stdin, dữ liệu rút ra (JSON) qua stdout. Không nhận tham số, đường dẫn hay
    /// lệnh; không mở file nào (kể cả xref, ảnh đính kèm), không dùng mạng, không ghi file. Định dạng đầu ra (dòng kết thúc bằng
    /// LF, bên đọc: AIchatREVIT.Chat.Core/Projects/CadHelperOutput.cs):
    /// <code>
    /// AICHATCAD 1
    /// status ok | damaged | toobig | unsupported
    /// version ACxxxx        (khi unsupported)
    /// J số-byte             (khi ok) rồi đúng ngần ấy byte UTF-8 và một LF
    /// end
    /// </code>
    /// </summary>
    internal static class Program
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private static readonly string[] DwgVersions = { "AC1012", "AC1014", "AC1015", "AC1018", "AC1021", "AC1024", "AC1027", "AC1032" };

        private static int Main()
        {
            HideCrashDialogs();
#if NET
            // .NET không có sẵn bảng mã Windows (1252, 1258...) mà DWG, DXF đời cũ dùng.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
            using (new Timer(_ => Environment.Exit(3), null, CadLimits.HelperSelfExitMilliseconds, Timeout.Infinite))
            {
                try
                {
                    using (Stream output = new BufferedStream(Console.OpenStandardOutput()))
                    {
                        Write(output, "AICHATCAD 1\n");
                        byte[]? content = ReadInput();
                        if (content == null)
                        {
                            Write(output, "status toobig\nend\n");
                        }
                        else
                        {
                            Run(content, output);
                        }
                    }

                    return 0;
                }
                catch (Exception)
                {
                    // Không in nội dung lỗi: có thể chứa chữ của bản vẽ. Add-in coi mã khác 0 là file này không đọc được.
                    return 2;
                }
            }
        }

        private static void Run(byte[] content, Stream output)
        {
            bool dwg = content.Length >= 6 && content[0] == 'A' && content[1] == 'C' && content[2] >= '0' && content[2] <= '9';
            if (dwg)
            {
                string version = Encoding.ASCII.GetString(content, 0, 6);
                if (Array.IndexOf(DwgVersions, version) < 0)
                {
                    bool plain = version.Length == 6 && char.IsDigit(version[3]) && char.IsDigit(version[5]);
                    Write(output, "status unsupported\nversion " + (plain ? version : "?") + "\nend\n");
                    return;
                }
            }

            bool truncated = false;
            if (!dwg && !DxfText.LooksLikeCompleteDxf(content))
            {
                // DXF bị cắt: đọc phần còn lại và nói rõ là đọc một phần.
                byte[]? closed = DxfText.CloseTruncated(content);
                if (closed == null)
                {
                    Write(output, "status damaged\nend\n");
                    return;
                }

                content = closed;
                truncated = true;
            }

            JsonValue? result;
            try
            {
                result = Read(content, dwg, truncated);
            }
            catch (CadNotSupportedException)
            {
                Write(output, "status damaged\nend\n");
                return;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                Write(output, "status damaged\nend\n");
                return;
            }

            if (result == null)
            {
                Write(output, "status damaged\nend\n");
                return;
            }

            byte[] bytes = Utf8.GetBytes(result.ToJson());
            Write(output, "status ok\nJ " + bytes.Length + "\n");
            output.Write(bytes, 0, bytes.Length);
            Write(output, "\nend\n");
        }

        private static JsonValue? Read(byte[] content, bool dwg, bool truncated)
        {
            string? version = null;
            if (!dwg)
            {
                content = DxfText.FromVietnameseCodePage(content, out version);
            }

            int errors = 0;
            NotificationEventHandler notify = (sender, e) =>
            {
                if (e.NotificationType == NotificationType.Error)
                {
                    Interlocked.Increment(ref errors);
                }
            };

            CadDocument document;
            using (var stream = new MemoryStream(content, false))
            {
                if (dwg)
                {
                    using (var reader = new DwgReader(stream, notify))
                    {
                        // Đối tượng riêng của Civil 3D, MEP... phải giữ lại để đếm và báo.
                        reader.Configuration.KeepUnknownEntities = true;
                        document = reader.Read();
                    }
                }
                else
                {
                    using (var reader = new DxfReader(stream, notify))
                    {
                        reader.Configuration.KeepUnknownEntities = true;
                        document = reader.Read();
                    }
                }
            }

            return Extractor.Extract(document, dwg, errors, truncated, version);
        }

        private static byte[]? ReadInput()
        {
            using (Stream input = Console.OpenStandardInput())
            using (var buffer = new MemoryStream())
            {
                var chunk = new byte[81920];
                int read;
                while ((read = input.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (buffer.Length + read > CadLimits.MaxBytes)
                    {
                        return null;
                    }

                    buffer.Write(chunk, 0, read);
                }

                return buffer.ToArray();
            }
        }

        private static void Write(Stream output, string line)
        {
            byte[] bytes = Utf8.GetBytes(line);
            output.Write(bytes, 0, bytes.Length);
        }

        /// <summary>Sập thì tắt luôn, không hiện hộp thoại của Windows (SEM_FAILCRITICALERRORS, SEM_NOGPFAULTERRORBOX, SEM_NOOPENFILEERRORBOX).</summary>
        private static void HideCrashDialogs()
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                SetErrorMode(0x0001 | 0x0002 | 0x8000);
            }
        }

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint SetErrorMode(uint uMode);
    }
}
