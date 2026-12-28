using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Nơi nhận chẩn đoán lỗi bất ngờ (lỗi S12). Tách làm hai bước: <see cref="Capture"/> dựng nội dung ngay chỗ bắt lỗi (stack còn
    /// nguyên, có thể là luồng chính của Revit), việc ghi đĩa trả về dạng <see cref="Action"/> để nơi gọi chạy sau, ngoài luồng chính.
    /// </summary>
    public interface IErrorLog
    {
        /// <summary>Null nếu lỗi là lỗi đã lường trước (không có gì để ghi). Không bao giờ ném.</summary>
        Action? Capture(string tool, Exception error);
    }

    /// <summary>
    /// File chẩn đoán <c>logs\errors.log</c>: loại lỗi, HResult, tên tham số trong mã và stack trace của lỗi bất ngờ. KHÔNG ghi câu báo
    /// (<c>Message</c>), <c>Data</c>, tham số lệnh, chữ chat, đường dẫn hay tên file dự án: mọi chữ trong file lấy từ siêu dữ liệu của mã
    /// (tên kiểu, tên hàm, tên file nguồn không kèm thư mục). Cùng cỡ / số file / xoay vòng với nhật ký lệnh; ghi hỏng thì bỏ qua.
    /// </summary>
    public sealed class ErrorLogFile : ICommandLog, IErrorLog
    {
        public const string FilePrefix = "errors";

        public const string FileName = FilePrefix + CommandLogFile.FileExtension;

        public const string Header =
            "# Chẩn đoán lỗi bất ngờ của AIchatREVIT: thời điểm | tiến trình Revit | lệnh | phiên bản add-in | đời Revit, sau đó là loại lỗi và "
            + "chỗ trong mã. Không ghi câu báo lỗi, tham số lệnh, nội dung chat, tên file hay đường dẫn.";

        /// <summary>Số kỹ thuật: tối đa chừng này lỗi trong một chuỗi (inner, AggregateException) và chừng này khung mỗi lỗi.</summary>
        internal const int MaxExceptions = 8;

        internal const int MaxFrames = 80;

        private const int FramesKeptAtEnd = 20;
        private const int MaxNameChars = 300;

        private readonly CommandLogFile _file;
        private readonly Func<string, string> _redact;
        private readonly Func<string?>? _addinVersion;
        private readonly Func<string?>? _revit;

        /// <param name="redact">Bộ che chữ chạy trên cả khối trước khi ghi đĩa (add-in đưa bộ che của Agent, không che tên dài trong mã).</param>
        public ErrorLogFile(string directory, Func<string?>? addinVersion = null, Func<string?>? revit = null,
            long maxFileBytes = SafetyLimits.LogMaxFileBytes, int maxFiles = SafetyLimits.LogMaxFiles, Func<string, string>? redact = null)
        {
            _redact = redact ?? (text => text);
            _file = new CommandLogFile(directory, text => text, maxFileBytes, maxFiles, FilePrefix, Header);
            _addinVersion = addinVersion;
            _revit = revit;
        }

        public string CurrentPath => _file.CurrentPath;

        /// <summary>Lỗi ghi gần nhất (để chẩn đoán / test), hoặc null.</summary>
        public Exception? LastError => _file.LastError;

        /// <summary>Dòng nhật ký lệnh không vào file này.</summary>
        public void Record(CommandLogEntry entry)
        {
        }

        /// <summary>
        /// Dựng nội dung ngay (chỉ lỗi bất ngờ: trong chuỗi có lỗi không phải <see cref="ToolException"/> hay huỷ), trả việc ghi đĩa.
        /// </summary>
        public Action? Capture(string tool, Exception error)
        {
            try
            {
                if (error == null)
                {
                    return null;
                }

                List<KeyValuePair<Exception, int>> chain = Chain(error);
                if (chain.TrueForAll(link => IsExpected(link.Key)))
                {
                    return null;
                }

                string block = Format(tool, chain);
                return () =>
                {
                    string safe;
                    try
                    {
                        safe = _redact(block);
                    }
                    catch (Exception)
                    {
                        return; // không che được thì không ghi
                    }

                    _file.AppendBlock(safe);
                };
            }
            catch (Exception)
            {
                return null; // chẩn đoán không bao giờ làm hỏng lệnh
            }
        }

        private static bool IsExpected(Exception error) => error is ToolException || error is OperationCanceledException;

        /// <summary>Mọi lỗi trong cây (InnerException, AggregateException), lỗi ngoài trước; số đi kèm là số thứ tự của lỗi bọc nó (0 = ngoài cùng).</summary>
        private static List<KeyValuePair<Exception, int>> Chain(Exception error)
        {
            var chain = new List<KeyValuePair<Exception, int>> { new KeyValuePair<Exception, int>(error, 0) };
            var seen = new HashSet<Exception> { error };
            for (int i = 0; i < chain.Count; i++)
            {
                Exception current = chain[i].Key;
                IEnumerable<Exception?> inner = current is AggregateException aggregate
                    ? (IEnumerable<Exception?>)aggregate.InnerExceptions
                    : new[] { current.InnerException };
                foreach (Exception? next in inner)
                {
                    if (next != null && chain.Count < MaxExceptions && seen.Add(next))
                    {
                        chain.Add(new KeyValuePair<Exception, int>(next, i + 1));
                    }
                }
            }

            return chain;
        }

        private string Format(string tool, List<KeyValuePair<Exception, int>> chain)
        {
            var sb = new StringBuilder();
            sb.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture))
                .Append(" | pid ").Append(ProcessId.Value.ToString(CultureInfo.InvariantCulture))
                .Append(" | ").Append(tool != null && ToolName.IsMatch(tool) ? tool : "?")
                .Append(" | add-in ").Append(Version(_addinVersion))
                .Append(" | Revit ").Append(Version(_revit));
            for (int i = 0; i < chain.Count; i++)
            {
                Exception error = chain[i].Key;
                sb.Append("\r\n  error ").Append((i + 1).ToString(CultureInfo.InvariantCulture));
                if (chain[i].Value > 0)
                {
                    sb.Append(" (inner of ").Append(chain[i].Value.ToString(CultureInfo.InvariantCulture)).Append(')');
                }

                sb.Append(" | ").Append(Name(error.GetType().FullName))
                    .Append(" | HResult 0x").Append(error.HResult.ToString("X8", CultureInfo.InvariantCulture));
                string? parameter = ParameterName(error);
                if (parameter != null)
                {
                    sb.Append(" | param ").Append(parameter);
                }

                AppendFrames(sb, error);
            }

            return sb.ToString();
        }

        /// <summary>
        /// <c>ParamName</c> đọc bằng phản chiếu: lỗi tham số của Revit (<c>Autodesk.Revit.Exceptions.ArgumentException</c>) không kế
        /// thừa lỗi cùng tên của .NET. Chỉ giữ khi có dạng một tên biến trong mã: không dấu chấm (tên file, tên miền) và dưới 32 ký tự
        /// (mã khoá dài); còn lại ghi "?".
        /// </summary>
        private static string? ParameterName(Exception error)
        {
            try
            {
                if (!error.GetType().Name.Contains("Argument"))
                {
                    return null;
                }

                string? name = error is ArgumentException argument
                    ? argument.ParamName
                    : error.GetType().GetProperty("ParamName", typeof(string))?.GetValue(error, null) as string;
                if (string.IsNullOrEmpty(name))
                {
                    return null;
                }

                return Identifier.IsMatch(name!) ? name : "?";
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void AppendFrames(StringBuilder sb, Exception error)
        {
            StackFrame[] frames;
            try
            {
                frames = new StackTrace(error, true).GetFrames() ?? new StackFrame[0];
            }
            catch (Exception)
            {
                return;
            }

            // Khung đầu là chỗ ném: cắt thì bỏ khúc giữa, giữ đầu và cuối.
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames.Length > MaxFrames && i == MaxFrames - FramesKeptAtEnd)
                {
                    int omitted = frames.Length - MaxFrames;
                    sb.Append("\r\n    ... ").Append(omitted.ToString(CultureInfo.InvariantCulture)).Append(" frames omitted");
                    i += omitted - 1;
                    continue;
                }

                try
                {
                    sb.Append("\r\n    at ").Append(Frame(frames[i]));
                }
                catch (Exception)
                {
                    sb.Append("\r\n    at ?");
                }
            }
        }

        /// <summary>
        /// <c>Kiểu.Hàm(Kiểu tham số) [assembly] File.cs line 12 IL 0x001A</c>. Số dòng chỉ có khi nạp được pdb; vị trí IL luôn ghi
        /// (nếu biết) để truy dòng từ đúng bản dll.
        /// </summary>
        private static string Frame(StackFrame frame)
        {
            var sb = new StringBuilder();
            MethodBase? method = frame.GetMethod();
            if (method == null)
            {
                sb.Append('?');
            }
            else
            {
                if (method.DeclaringType != null)
                {
                    sb.Append(Name(method.DeclaringType.FullName ?? method.DeclaringType.Name)).Append('.');
                }

                sb.Append(Name(method.Name)).Append('(');
                System.Reflection.ParameterInfo[] parameters = method.GetParameters();
                for (int i = 0; i < parameters.Length; i++)
                {
                    sb.Append(i > 0 ? ", " : string.Empty).Append(Name(parameters[i].ParameterType.Name));
                }

                sb.Append(") [").Append(Name(method.Module.Assembly.GetName().Name)).Append(']');
            }

            // Đường dẫn file nguồn là đường dẫn trên máy build: chỉ giữ tên file (tách cả hai loại dấu gạch).
            string? path = frame.GetFileName();
            if (!string.IsNullOrEmpty(path) && frame.GetFileLineNumber() > 0)
            {
                sb.Append(' ').Append(Name(path!.Substring(path.LastIndexOfAny(new[] { '\\', '/' }) + 1)))
                    .Append(" line ").Append(frame.GetFileLineNumber().ToString(CultureInfo.InvariantCulture));
            }

            int offset = frame.GetILOffset();
            if (offset != StackFrame.OFFSET_UNKNOWN)
            {
                sb.Append(" IL 0x").Append(offset.ToString("X4", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        /// <summary>Tên lấy từ siêu dữ liệu của mã; vẫn chỉ cho ký tự của tên đi qua.</summary>
        private static string Name(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "?";
            }

            // Tên kiểu generic đóng kèm tên assembly đầy đủ trong ngoặc vuông kép: bỏ phần đó.
            int generic = text!.IndexOf("[[", StringComparison.Ordinal);
            string name = generic > 0 ? text.Substring(0, generic) : text;
            name = NotNameCharacter.Replace(name, "?");
            return name.Length <= MaxNameChars ? name : name.Substring(0, MaxNameChars);
        }

        private static string Version(Func<string?>? source)
        {
            try
            {
                string? value = source?.Invoke();
                return value != null && VersionText.IsMatch(value) ? value : "?";
            }
            catch (Exception)
            {
                return "?";
            }
        }

        private static readonly Regex ToolName = new Regex(@"\A[a-z0-9_]{1,64}\z", RegexOptions.CultureInvariant);
        private static readonly Regex Identifier = new Regex(@"\A[A-Za-z_][A-Za-z0-9_]{0,30}\z", RegexOptions.CultureInvariant);
        private static readonly Regex VersionText = new Regex(@"\A[0-9A-Za-z.+\-]{1,64}\z", RegexOptions.CultureInvariant);
        private static readonly Regex NotNameCharacter = new Regex(@"[^\w.`<>|+,\[\]&*$=\- ]", RegexOptions.CultureInvariant);

        private static readonly Lazy<int> ProcessId = new Lazy<int>(() =>
        {
            try
            {
                using (Process process = Process.GetCurrentProcess())
                {
                    return process.Id;
                }
            }
            catch (Exception)
            {
                return 0;
            }
        });
    }
}
