using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Nhật ký chẩn đoán lỗi <c>logs\errors.log</c> (S12, dùng thử 24/12/2026): loại lỗi và vị trí trong mã của lỗi Revit bất ngờ, và lý do mỗi lần
    /// thẻ hỏi tự thành "Không". Nhật ký lệnh chỉ có câu báo nên không dò được từ xa.
    /// <para>
    /// KHÔNG ghi: câu báo lỗi (có thể chứa tên file, tên tầng, tên loại), tham số lệnh, đường dẫn, chữ chat, tài khoản. Chỉ tên lệnh, tên lớp,
    /// tên hàm, số vị trí trong hàm và mã lý do cố định. Ghi lỗi hỏng không ảnh hưởng lệnh.
    /// </para>
    /// </summary>
    public sealed class ErrorJournal
    {
        public const string FilePrefix = "errors";

        /// <summary>Dòng đầu mỗi file.</summary>
        public const string Header =
            "# Nhật ký chẩn đoán lỗi AIchatREVIT: thời điểm | tiến trình Revit | việc | lệnh | loại lỗi và vị trí trong mã. "
            + "Không ghi câu báo lỗi, tham số, tên file, đường dẫn, nội dung chat hay tài khoản.";

        /// <summary>Số hàm tối đa ghi cho một lỗi, và số lỗi lồng nhau tối đa (số kỹ thuật).</summary>
        private const int MaxFrames = 14;

        private const int MaxInner = 3;

        private readonly Action<string> _write;

        public ErrorJournal(Action<string> write) => _write = write ?? throw new ArgumentNullException(nameof(write));

        /// <summary>
        /// Một lệnh hỏng. Chỉ ghi khi có lỗi không phải do lệnh tự báo (lỗi Revit hay lỗi mã nằm bên trong), hoặc lệnh tự để lại
        /// <see cref="ToolException.Diagnostic"/>; câu báo sai tham số thông thường thì bỏ qua.
        /// </summary>
        public void ToolFailed(string tool, Exception error) => Write(() =>
        {
            string? details = Describe(error);
            return details == null ? null : "tool_error | " + tool + " | " + details;
        });

        /// <summary>Thẻ hỏi thành "Không" mà không do khách bấm nút trên thẻ. <paramref name="reason"/> là mã cố định, không phải chữ tự do.</summary>
        public void AutoDeclined(string reason, Exception? error = null) =>
            Write(() => "card_auto_no | " + reason + (error == null ? string.Empty : " | " + DescribeOne(error)));

        /// <summary>Chữ chẩn đoán của một lỗi, hoặc null nếu lệnh tự báo và không có gì để dò.</summary>
        internal static string? Describe(Exception error)
        {
            string? note = null;
            Exception? current = error;
            while (current is ToolException tool)
            {
                note = note ?? tool.Diagnostic;
                current = tool.InnerException;
            }

            if (current == null)
            {
                return note;
            }

            var parts = new List<string>();
            if (note != null)
            {
                parts.Add(note);
            }

            for (int i = 0; current != null && i < MaxInner; i++, current = current.InnerException)
            {
                parts.Add(DescribeOne(current));
            }

            return string.Join(" || inner ", parts);
        }

        private static string DescribeOne(Exception error)
        {
            var text = new StringBuilder("type=").Append(error.GetType().FullName);
            if (error is ArgumentException argument && !string.IsNullOrEmpty(argument.ParamName))
            {
                text.Append(" param=").Append(argument.ParamName);
            }

            // Không xin thông tin file nguồn (false): đường dẫn không vào nhật ký. Số IL đủ để tìm dòng bằng bản build cùng commit.
            StackFrame[] frames = new StackTrace(error, false).GetFrames() ?? new StackFrame[0];
            string at = string.Join(" < ", frames.Where(f => f != null && f.GetMethod() != null).Take(MaxFrames).Select(Frame));
            return at.Length == 0 ? text.ToString() : text.Append(" at ").Append(at).ToString();
        }

        private static string Frame(StackFrame frame)
        {
            MethodBase method = frame.GetMethod()!;
            int offset = frame.GetILOffset();
            return (method.DeclaringType?.FullName ?? "?") + "." + method.Name
                + (offset == StackFrame.OFFSET_UNKNOWN ? string.Empty : "+0x" + offset.ToString("x", CultureInfo.InvariantCulture));
        }

        /// <summary>Dựng dòng và ghi trong cùng một <c>try</c>: đọc một lỗi lạ cũng có thể ném, và lỗi đó không được thay câu trả lời của lệnh.</summary>
        private void Write(Func<string?> line)
        {
            try
            {
                string? text = line();
                if (text != null)
                {
                    _write(text);
                }
            }
            catch (Exception)
            {
                // Nhật ký không bao giờ làm hỏng lệnh.
            }
        }
    }
}
