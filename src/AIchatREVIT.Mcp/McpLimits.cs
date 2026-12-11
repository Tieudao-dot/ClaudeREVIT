using System;
using System.Collections.Generic;

namespace AIchatREVIT.Mcp
{
    /// <summary>
    /// Giới hạn kỹ thuật của MCP server (khách không thấy, không làm đổi kết quả): chặn yêu cầu quá lớn, chậm hay quá
    /// nhiều làm nghẽn Revit. Ghi trong bàn giao giai đoạn 3. Test đổi các số này qua <see cref="McpServerOptions"/>.
    /// </summary>
    public static class McpLimits
    {
        /// <summary>Thân yêu cầu tối đa (byte). Một lệnh vẽ vài trăm phần tử chỉ vài chục KB.</summary>
        public const int MaxBodyBytes = 1024 * 1024;

        /// <summary>Phần đầu HTTP (dòng yêu cầu + header) tối đa (byte).</summary>
        public const int MaxHeaderBytes = 16 * 1024;

        /// <summary>Số kết nối xử lý cùng lúc; quá thì trả 503.</summary>
        public const int MaxConcurrentConnections = 16;

        /// <summary>Thời gian tối đa để nhận xong một yêu cầu (header + thân); chậm hơn thì đóng kết nối.</summary>
        public static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(15);

        /// <summary>Khoảng kiểm kết nối của Claude Code còn mở trong lúc chờ lệnh chạy (đóng = huỷ lệnh chưa chạy).</summary>
        public static readonly TimeSpan DisconnectPollInterval = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Đọc bỏ phần yêu cầu chưa đọc trước khi đóng kết nối (để câu trả lời lỗi sớm không bị RST xoá mất trên Windows):
        /// dừng khi máy khách im quá khoảng này (tính lại sau mỗi lần nhận dữ liệu), và không quá <see cref="ReceiveTimeout"/>
        /// tính từ lúc bắt đầu đọc bỏ (bước gộp giai đoạn 4, 5, 6: trước đó là hạn cố định từ lúc bắt đầu, máy CI bận thì
        /// phần gửi sau tới muộn hơn hạn và câu trả lời lỗi vẫn mất).
        /// </summary>
        public static readonly TimeSpan CloseLinger = TimeSpan.FromMilliseconds(500);

        /// <summary>
        /// Lời dặn của server và mô tả lệnh nạp sẵn dài tối đa ngần này; Claude Code cắt phần dài hơn (tài liệu MCP của Claude Code,
        /// đọc 11/12/2026). Số kỹ thuật bên ngoài, khách không thấy.
        /// </summary>
        public const int MaxInstructionsChars = 4096;

        // ----- Giai đoạn 4 (số kỹ thuật, khách không thấy) -----

        /// <summary>
        /// Thời gian tối đa ghi xong một câu trả lời. Bên nhận không đọc (tiến trình treo) thì đóng kết nối, không để nó giữ
        /// một chỗ kết nối mãi (lỗi 11 của bước test giai đoạn 3).
        /// </summary>
        public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

        /// <summary>Số lần liên tiếp nhận kết nối lỗi mà vẫn coi là lỗi lẻ (nhận tiếp); quá thì dựng lại cổng nghe.</summary>
        public const int MaxTransientAcceptErrors = 10;

        /// <summary>Số lần thử dựng lại cổng nghe (cùng số cổng) khi vòng nhận kết nối hỏng; hết lượt thì báo "kết nối đã dừng".</summary>
        public const int ListenerRestartAttempts = 3;

        /// <summary>Tổng số lần dựng lại cổng nghe trong một phiên Revit; quá thì coi là hỏng hẳn (chặn vòng lặp vô tận).</summary>
        public const int MaxListenerRestarts = 20;

        /// <summary>Chờ giữa hai lần thử dựng lại cổng nghe.</summary>
        public static readonly TimeSpan ListenerRestartDelay = TimeSpan.FromSeconds(1);
    }

    /// <summary>Thiết lập của một MCP server; mặc định lấy từ <see cref="McpLimits"/>.</summary>
    public sealed class McpServerOptions
    {
        public int MaxBodyBytes { get; set; } = McpLimits.MaxBodyBytes;

        public int MaxHeaderBytes { get; set; } = McpLimits.MaxHeaderBytes;

        public int MaxConcurrentConnections { get; set; } = McpLimits.MaxConcurrentConnections;

        public TimeSpan ReceiveTimeout { get; set; } = McpLimits.ReceiveTimeout;

        public TimeSpan DisconnectPollInterval { get; set; } = McpLimits.DisconnectPollInterval;

        public TimeSpan CloseLinger { get; set; } = McpLimits.CloseLinger;

        public TimeSpan SendTimeout { get; set; } = McpLimits.SendTimeout;

        public int ListenerRestartAttempts { get; set; } = McpLimits.ListenerRestartAttempts;

        public TimeSpan ListenerRestartDelay { get; set; } = McpLimits.ListenerRestartDelay;

        /// <summary>Lời dặn ngắn (tiếng Anh) gửi kèm kết quả bắt tay để Claude biết cách dùng server.</summary>
        public string? Instructions { get; set; }

        /// <summary>
        /// Lời dặn dùng cho chế độ nạp lệnh theo nhu cầu (đường dẫn <see cref="McpServerDefaults.OnDemandQuery"/>): liệt kê tên lệnh
        /// theo nhóm việc để Claude tìm đúng lệnh. Null / rỗng thì dùng <see cref="Instructions"/>. Claude Code cắt lời dặn dài hơn
        /// 4 096 ký tự (<see cref="McpLimits.MaxInstructionsChars"/>).
        /// </summary>
        public string? OnDemandInstructions { get; set; }

        /// <summary>Tên các lệnh lõi: ở chế độ nạp theo nhu cầu được đánh dấu <c>_meta["anthropic/alwaysLoad"]</c> để nạp sẵn.</summary>
        public IReadOnlyCollection<string> AlwaysLoadTools { get; set; } = Array.Empty<string>();

        /// <summary>Phiên bản add-in ghi trong <c>serverInfo</c>.</summary>
        public string ServerVersion { get; set; } = "0.0.0";
    }
}
