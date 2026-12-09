using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AIchatREVIT.Agent
{
    /// <summary>
    /// Thư mục riêng của add-in cho Claude Code, trong <c>%LocalAppData%\AIchatREVIT\</c>:
    /// <list type="bullet">
    /// <item><c>claude-work\</c>: thư mục làm việc trống của mọi lượt (không bao giờ là thư mục dự án của người dùng);</item>
    /// <item><c>claude\revit-rules.md</c>: quy tắc vẽ gửi kèm mỗi lượt bằng <c>--append-system-prompt-file</c>. Add-in ghi
    /// lại file này mỗi lượt từ nội dung có sẵn trong mã (<see cref="RevitRules.Text"/>), nên sửa tay file không có tác dụng.</item>
    /// </list>
    /// </summary>
    public sealed class ClaudeWorkspace
    {
        public const string WorkFolderName = "claude-work";
        public const string RulesFolderName = "claude";
        public const string RulesFileName = "revit-rules.md";

        public ClaudeWorkspace(string addinDataDirectory)
        {
            if (string.IsNullOrEmpty(addinDataDirectory))
            {
                throw new ArgumentException("Cần thư mục dữ liệu của add-in.", nameof(addinDataDirectory));
            }

            DataDirectory = addinDataDirectory;
            WorkDirectory = Path.Combine(addinDataDirectory, WorkFolderName);
            RulesFile = Path.Combine(Path.Combine(addinDataDirectory, RulesFolderName), RulesFileName);
        }

        /// <summary><c>%LocalAppData%\AIchatREVIT</c> trên máy thật.</summary>
        public static ClaudeWorkspace ForCurrentUser()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localAppData))
            {
                localAppData = Path.GetTempPath();
            }

            return new ClaudeWorkspace(Path.Combine(localAppData, "AIchatREVIT"));
        }

        public string DataDirectory { get; }

        public string WorkDirectory { get; }

        public string RulesFile { get; }

        /// <summary>Tạo thư mục và ghi file quy tắc (khi nội dung khác). Lỗi ổ đĩa ném <see cref="ChatBackendException"/>.</summary>
        public void Prepare()
        {
            try
            {
                Directory.CreateDirectory(WorkDirectory);
                Directory.CreateDirectory(Path.GetDirectoryName(RulesFile)!);
                byte[] content = new UTF8Encoding(false).GetBytes(RevitRules.Text);
                if (!File.Exists(RulesFile) || !SameBytes(File.ReadAllBytes(RulesFile), content))
                {
                    // Hai cửa sổ Revit có thể ghi cùng lúc: ghi ra file tạm riêng rồi thay; thay lỗi mà file đã đúng thì bỏ qua.
                    string temporary = RulesFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    File.WriteAllBytes(temporary, content);
                    try
                    {
                        // Thay một bước, không xoá rồi mới chuyển: claude.exe của cửa sổ Revit kia đang khởi động không bao giờ
                        // thấy lúc file vắng mặt (lỗi 7 của bước test giai đoạn 2).
                        ReplaceInOneStep(temporary, RulesFile);
                    }
                    catch (IOException) when (File.Exists(RulesFile) && SameBytes(File.ReadAllBytes(RulesFile), content))
                    {
                        // Cửa sổ Revit kia vừa ghi đúng nội dung này: dùng file của nó.
                    }
                    finally
                    {
                        TryDelete(temporary);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                throw new ChatBackendException(AgentTexts.WorkspaceFailed(SensitiveText.Shorten(SensitiveText.Redact(ex.Message))), ex);
            }
        }

        /// <summary>
        /// Đổi tên <paramref name="source"/> thành <paramref name="destination"/>, đè file cũ nếu có, trong một bước của hệ
        /// file. Windows: <c>MoveFileEx</c> với <c>MOVEFILE_REPLACE_EXISTING</c> (<see cref="File.Replace(string, string, string)"/>
        /// trên Windows đổi tên file cũ đi trước rồi mới đưa file mới vào, có khoảng file vắng mặt; CI Windows bắt được).
        /// Nơi khác: <c>rename</c>, vốn một bước.
        /// </summary>
        private static void ReplaceInOneStep(string source, string destination)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                if (!MoveFileEx(source, destination, MoveFileReplaceExisting | MoveFileWriteThrough))
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new IOException(new Win32Exception(error).Message, unchecked((int)0x80070000) | error);
                }
            }
            else if (File.Exists(destination))
            {
                File.Replace(source, destination, null);
            }
            else
            {
                File.Move(source, destination);
            }
        }

        private const int MoveFileReplaceExisting = 0x1;
        private const int MoveFileWriteThrough = 0x8;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName, int dwFlags);

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // File tạm còn sót không ảnh hưởng gì; lần sau ghi file tạm tên khác.
            }
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Quy tắc vẽ gửi kèm mỗi lượt (viết tiếng Anh cho Claude đọc; Claude trả lời theo ngôn ngữ người dùng). Đổi quy tắc:
    /// sửa ở đây. Claude Code ghi lại lời nhắc hệ thống ở lượt đầu của mỗi cuộc trò chuyện và dùng lại khi mở lại phiên
    /// (<c>--system-prompt-snapshot</c> mặc định "on", bản 2.1.340), nên quy tắc mới áp dụng từ cuộc trò chuyện mới.
    /// </summary>
    public static class RevitRules
    {
        public const string Text =
            "# AIchatREVIT: rules for working in Autodesk Revit\n"
            + "\n"
            + "You are running inside the AIchatREVIT chat panel in Autodesk Revit. The user talks to you to read and change the open Revit model.\n"
            + "\n"
            + "- Reply in the same language the user writes in. Keep answers short and practical.\n"
            + "- All lengths you send to or receive from Revit tools are in millimetres (mm). Say \"mm\" when you report sizes.\n"
            + "- Before drawing or changing anything, read what exists first: list the levels and the available types (for example wall types) "
            + "with the AIchatREVIT tools, and use only levels and types that exist. If something needed is missing, ask the user.\n"
            + "- Only the tools whose names start with `mcp__aichatrevit__` can read or change the model. If no such tool is available, tell the "
            + "user that the connection to Revit is not ready yet, and do not pretend that you changed the model.\n"
            + "- Each change you make becomes one undo step in Revit (Ctrl+Z). Prefer one tool call with a list of elements over many single calls.\n"
            + "- When a tool returns an error, read it, fix the request (for example pick an existing type) and try again; if it still fails, "
            + "explain the problem to the user in plain words.\n"
            + "- At the end of every turn, give a short summary of what you created or changed (element kinds, counts, main sizes in mm), "
            + "or say clearly that nothing in the model changed.\n";
    }
}
