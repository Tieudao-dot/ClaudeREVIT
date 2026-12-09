# Bàn giao bước test giai đoạn 2: Kết nối Claude Code, đăng nhập và đăng xuất

Nhánh `rvt/gd2-test`, tách từ `5586c37` (commit cuối giai đoạn 2 `46bb289`, commit mã `efde4aa`, cộng bảng tiến độ).
Làm 09/12/2026 trên máy cloud Linux. **Chưa chạy trên Revit thật, chưa chạy với Claude Code thật.**

## Tiến độ

- [x] Đọc kế hoạch, bàn giao giai đoạn 2, mã giai đoạn 2; tải tài liệu Claude Code hiện hành.
- [x] Chạy bộ test gốc 5 lần liên tiếp: 369/369 cả 5 lần.
- [x] Sửa: JSON (khoá trùng, số tràn, nửa cặp UTF-16, giới hạn độ dài), bỏ `--restricted`, che chữ nhạy cảm, file quy
  tắc, lượt treo khi ống còn mở, dòng tài khoản.
- [ ] Cố ý làm hỏng mã để xem test mới có bắt.
- [ ] Viết đủ bàn giao, checklist, README, tổng quan.
- [ ] Đẩy, chờ CI.
