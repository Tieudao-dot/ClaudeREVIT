# Test độc lập: đo độ dài cuộc trò chuyện (nấc 1) và dòng "ước tính … USD" (23/12/2026)

Nhánh `rvt/fb-tu-nen-addin-test`, từ `rvt/fb-tu-nen-addin` @ `def7aae`, gộp thêm `1922c45` (dòng USD). Người test chưa viết
phần được test. **Chưa chạy trên Revit thật, chưa thử trên Claude Code thật** (`message_start` / `message_delta` / `result`
thật, `total_cost_usd` thật, `--settings` đè `DISABLE_COMPACT`).

## Lỗi tìm được và đã sửa

1. Nhật ký `context.log` ghi `tokens=?` cho lượt đã đo được, khi Claude Code nén sau lần gọi cuối (checklist hiểu `?` là
   "không đọc được số"). Nay ghi số đã đo của chính lượt đó; khung Kiểm tra hệ thống vẫn về "chưa đo" như trước.
2. Cửa sổ model bị đoán khi mơ hồ: `modelUsage` của phiên nối lại có thể còn cả model thường lẫn bản `[1m]`; lấy mục đầu
   / mục trùng tên. Nay khác nhau thì không ghi cửa sổ.
3. Checklist C bảo chạy lệnh trong PowerShell: PowerShell 5.1 bỏ tham số rỗng `""`, nên `--tools` nuốt
   `--strict-mcp-config` (kết nối MCP riêng của người dùng được nạp). Nay dùng Command Prompt.
4. Checklist B bảo sửa `settings.json` của người dùng mà không sao lưu (có thể làm hỏng file). Nay ghi rõ là tuỳ chọn, sao
   lưu trước, trả lại sau, không tạo khối `env` thứ hai. Phần này vẫn là **người thử tự sửa file cài đặt Claude** của
   mình; add-in không sửa.

## Đã soát, không thấy lỗi

- Hành vi khách thấy: chỉ thêm một dòng ở Kiểm tra hệ thống; dòng USD chỉ khác ở chỗ có hay không có phần tiền.
- Số đo không theo sang cuộc khác, file khác, phiên khác; luồng đọc và giao diện khoá cùng thứ tự (`_gate` rồi
  `_sessionGate`); lỗi ghi nhật ký bị nuốt; `context.log` chỉ có giờ, số tiến trình và số, chung giới hạn cỡ / số file,
  không vào gói báo lỗi; không gửi thêm gì ra khỏi máy.
- Dòng USD: nối lại, fork có ảnh, Dừng, lỗi, treo, mã thoát khác 0, mở lại add-in, đổi file, đổi / không rõ phiên bản, mã
  phiên đổi, hiệu âm: đều không hiện số cộng dồn (theo Claude Code giả). Thêm test đổi bản giữa các lượt.
- Test cũ `CostLine_ShowsTotalCostUsdAsReceived` được người viết thay bằng `TurnCostTests` (chủ dự án đổi hành vi).

## Giới hạn còn lại (không sửa, suy từ mã và tài liệu)

- Cùng một phiên được nối lại từ **hai cửa sổ Revit** (cùng mở một file): hiệu của cửa sổ này gồm cả tiền của cửa sổ kia.
- Quy tắc trừ tin theo tài liệu cho bản từ 2.1.277. Nếu bản sau đổi cách cộng dồn, hoặc không lưu được tổng dù thoát sạch,
  số có thể sai; checklist U1 để kiểm.
