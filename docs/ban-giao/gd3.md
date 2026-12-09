# Bàn giao giai đoạn 3: MCP server nhúng và 13 lệnh

Nhánh `rvt/gd3-mcp`, tách từ `0d62f14` (= tip `rvt/gd2-test` `bb6e002` + bảng tiến độ). Agent con của luồng điều phối
chuỗi trên cloud, 09/12/2026.

## Tiến độ

Cập nhật sau mỗi mốc (agent có thể bị nén ngữ cảnh: đọc mục này trước khi làm tiếp).

- [x] Đọc quy tắc, kế hoạch, bàn giao giai đoạn 0–2; tra đặc tả MCP (2025-11-25 và 2026-07-28) và trang MCP của Claude
  Code (xem "Nguồn tra cứu").
- [x] Mốc 1: MCP server (`src/AIchatREVIT.Mcp`) + test giao thức qua HTTP thật (commit `e3787e6`).
- [x] Mốc 2: bộ chuyển lệnh sang luồng chính (`MainThreadDispatcher`) + test hàng đợi / quá hạn.
- [x] Mốc 3: lõi 13 lệnh (`src/AIchatREVIT.Tools.Core`): schema, kiểm tham số, hình học, kết quả + test.
- [x] Mốc 4: phần gọi Revit API (`src/AIchatREVIT.Tools`): lệnh đọc, rồi từng nhóm lệnh ghi; build bốn đời.
- [x] Mốc 5: nối vào add-in (khởi động / tắt server, file cấu hình, ExternalEvent, hộp xác nhận xoá, tên lệnh tiếng
  Việt ở dòng trạng thái).
  Mốc 2–5 cùng một commit: build bốn đời đạt, test 546/546 trên net10.0. Test tĩnh đã có (StaticRulesTests).
- [ ] Mốc 6: test tĩnh (đơn vị, Transaction, luồng), cố ý làm hỏng mã, tài liệu, checklist.
- [ ] Mốc 7: đẩy, CI Windows.
