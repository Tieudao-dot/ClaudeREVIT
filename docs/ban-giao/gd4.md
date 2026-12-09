# Bàn giao giai đoạn 4: An toàn và hoàn tác

Nhánh `rvt/gd4-an-toan`, tách từ `4d3d160` (= commit cuối test giai đoạn 3 `76ec088` + gộp quy tắc). Chạy song song với
giai đoạn 5 (`rvt/gd5-skill-ve`, cùng điểm xuất phát). 09/12/2026. **Chưa chạy trên Revit thật.**

## Tiến độ

Cập nhật sau mỗi mốc (bị ngắt thì agent sau đọc mục này rồi làm tiếp).

- [x] Đọc quy tắc, kế hoạch (giai đoạn 4), bàn giao `gd3.md`, `gd3-test.md`, `gd1-test.md`, `gd2-test.md`; rà mã cổng an toàn,
  hàng đợi, MCP server, khung chat.
- [x] Mốc 1 (mã lõi): cổng `SafetyPolicyGate` (xoá luôn hỏi, quá 50 phần tử thì hỏi), kiểm phần tử workshared người khác giữ
  trước khi hỏi, lỗi rõ khi Revit ở chế độ sửa, nhật ký lệnh, vòng nhận kết nối MCP tự dựng lại / báo dừng, hạn giờ ghi câu
  trả lời, màn hình lần chạy đầu, chặn gửi tin khi chưa đồng ý, thông báo an toàn trong khung chat. Build bốn đời 0 cảnh báo;
  test cũ 620/620.
- [ ] Mốc 2: test mới (cổng, nhật ký, màn hình lần chạy đầu, MCP tự dựng lại, không nới được bằng lời).
- [ ] Mốc 3: tài liệu (checklist, README, tổng quan, CLAUDE.md), đẩy nhánh, CI.
- [ ] Mốc 4: ghi kết quả CI.
