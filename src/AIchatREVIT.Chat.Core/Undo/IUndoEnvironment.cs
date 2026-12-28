using System.Collections.Generic;
using System.Threading.Tasks;

namespace AIchatREVIT.Chat.Undo
{
    /// <summary>Một bước Undo hay Redo của Revit.</summary>
    public enum UndoStepKind
    {
        Undo,
        Redo,
    }

    /// <summary>Kết quả gửi một lệnh Undo / Redo vào hàng đợi của Revit.</summary>
    public enum UndoPostResult
    {
        /// <summary>Đã gửi; Revit sẽ chạy khi rảnh và báo bằng sự kiện "tài liệu vừa đổi".</summary>
        Posted,

        /// <summary>Revit chưa nhận được lệnh (đang ở chế độ sửa, đang có hộp thoại, đang có lệnh khác chờ, hay không nhận yêu cầu).</summary>
        Busy,

        /// <summary>Tài liệu đang xem không phải tài liệu của việc cần hoàn tác (Undo của Revit tác động lên tài liệu đang xem).</summary>
        WrongDocument,

        /// <summary>Lỗi khác (Revit từ chối, ném lỗi).</summary>
        Failed,
    }

    /// <summary>
    /// Phần Revit của nút Hoàn tác (đợt LV1). Add-in: <c>UndoHost</c>. Test: Revit giả có ngăn xếp Undo / Redo giả. Chỉ add-in thật gọi
    /// <c>PostCommand</c>; hoàn tác KHÔNG phải lệnh của Claude và không có đường nào từ lệnh MCP, skill hay tin nhắn tới đây: chỉ nút trên khung
    /// chat do khách bấm (<see cref="UndoController"/>) mới gọi <see cref="PostAsync"/>.
    /// </summary>
    public interface IUndoEnvironment
    {
        /// <summary>Mã tài liệu đang xem (cùng kiểu mã với sổ), hoặc null nếu chưa biết.</summary>
        string? ActiveDocumentKey { get; }

        /// <summary>
        /// Gửi MỘT lệnh Undo hoặc Redo cho tài liệu <paramref name="expectedDocumentKey"/>. Phải kiểm lại tài liệu đang xem ngay lúc gửi
        /// (<see cref="UndoPostResult.WrongDocument"/> nếu khác). Không chờ Revit chạy lệnh.
        /// </summary>
        Task<UndoPostResult> PostAsync(UndoStepKind kind, string expectedDocumentKey);

        /// <summary>Trong các mã phần tử này còn bao nhiêu phần tử trong tài liệu (để kiểm chéo); null nếu không đọc được. Chỉ đọc.</summary>
        Task<int?> CountExistingAsync(string documentKey, IReadOnlyList<long> ids);
    }
}
