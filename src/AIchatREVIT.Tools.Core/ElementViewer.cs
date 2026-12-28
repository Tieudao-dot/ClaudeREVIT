using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Kết quả của nút "Cho tôi xem" (đợt UX 2, U3).</summary>
    public sealed class ElementViewResult
    {
        private ElementViewResult(int shown, int requested, int missing, bool failed)
        {
            Shown = shown;
            Requested = requested;
            Missing = missing;
            Failed = failed;
        }

        /// <summary>Số phần tử đã chọn trong Revit.</summary>
        public int Shown { get; }

        /// <summary>Số phần tử đã xin chọn (sau khi cắt theo <see cref="ToolLimits.ShowElementsMax"/>).</summary>
        public int Requested { get; }

        /// <summary>Số phần tử xin chọn mà không còn trong tài liệu đang mở.</summary>
        public int Missing { get; }

        /// <summary>Khách đã đổi sang file khác với file của các id: không chọn gì.</summary>
        public bool SwitchedFile { get; private set; }

        public static ElementViewResult OtherFile() => new ElementViewResult(0, 0, 0, false) { SwitchedFile = true };

        /// <summary>Revit không chọn được (không có tài liệu, hay lỗi): không đổi gì.</summary>
        public bool Failed { get; }

        public static ElementViewResult Success(int shown, int requested, int missing) => new ElementViewResult(shown, requested, missing, false);

        public static ElementViewResult Failure() => new ElementViewResult(0, 0, 0, true);
    }

    /// <summary>
    /// Cho khách xem các phần tử mà thẻ xác nhận nói tới: Revit chọn và phóng tới chúng. KHÔNG ghi mô hình, không mở Transaction, không
    /// trả lời thẻ thay khách. Chỉ nút trên thẻ do khách bấm gọi tới (không có lệnh MCP, skill hay tham số nào chạm tới). Gọi trên luồng chính
    /// của Revit (cùng luồng giao diện của khung chat); mọi lỗi trả <see cref="ElementViewResult.Failure"/>, không ném ra ngoài.
    /// </summary>
    public interface IElementViewer
    {
        /// <summary>Mã của file khách đang xem ngay lúc hỏi, null khi không biết. Id chỉ có nghĩa trong file đã đưa ra nó.</summary>
        string? DocumentKey { get; }

        ElementViewResult Show(IReadOnlyList<long> ids);
    }
}
