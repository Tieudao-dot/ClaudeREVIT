# Máy chủ quản lý thiết bị AIchatREVIT (Google Apps Script)

Mã máy chủ của Sheet "AIchatREVIT — Quản lý thiết bị" (phần A mức 1 của `docs/quan-ly-thiet-bi/ke-hoach.md`).
Không thuộc bộ cài, không build bằng `dotnet`. Định dạng trao đổi với add-in: `docs/quan-ly-thiet-bi/giao-thuc.md`.
Cách chủ dự án dựng và dùng: `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`.

## `src/`: dán vào Apps Script

Mỗi file `.js` là một file trong trình sửa Apps Script, tên bỏ đuôi (`CauHinh.js` → `CauHinh`). Apps Script dùng chung
một phạm vi cho mọi file, nên các file chỉ khai báo hàm và hằng, không chạy gì lúc nạp; thứ tự file không quan trọng
(test kiểm cả khi nạp ngược thứ tự).

| File | Việc |
| --- | --- |
| `CauHinh.js` | mọi con số, tên trang, tên cột, tên thuộc tính (một chỗ dễ đổi); không có bí mật |
| `ThuVien.js` | logic thuần: chuẩn hóa, chống công thức, thời hạn, phiên bản, kiểm yêu cầu, công thức Sheet |
| `Ky.js` | đọc Script Properties, ký RSA SHA-256, đóng phong bì, tính key, mã ngoại tuyến, dấu vân tay khóa |
| `Sheet.js` | đọc / ghi trang Thiết bị và Tổng quan, `dungSheet` (dựng cấu trúc, danh sách chọn, tô màu, công thức) |
| `NhatKy.js` | trang Nhật ký, `khiSuaO` (bộ kích hoạt khi sửa ô, cài bằng `kiemTraMayChu`) |
| `TinhNang.js` | trang "Tính năng": quyền dùng tính năng theo máy (ô tick), thêm dòng cho máy, nhật ký khi đổi |
| `Email.js` | email xin kích hoạt và xin key cài đặt (chung giới hạn) |
| `PhienBan.js` | `docBanMoi`: đọc `latest.json` mỗi 6 giờ |
| `Skill.js` | phần D: trang Skill và Gán skill (dựng, kiểm, ghi chú lỗi, tăng Phiên bản khi sửa), danh sách `may.skill`, việc `goiSkill` |
| `WebApp.js` | `doPost`, `doGet`: các việc `trangThai`, `xinKichHoat`, `nhapKey`, `goiSkill`, `daGo`, `xinCaiDat`, `keyCaiDat`, `ping` |
| `ChayTay.js` | menu AIchatREVIT và hàm chủ dự án chạy tay: `kiemTraMayChu`, `taoMaNgoaiTuyen`, `guiLaiKeyCaiDat`, `dungSheet`, `kiemTraSkill` |
| `appsscript.json` | tệp kê khai (múi giờ, V8, web app chạy dưới tài khoản chủ dự án, ai cũng gọi được) |

## `mot-file/MayChu.js`: bản gộp một file

Mười một file `src/*.js` nối lại theo thứ tự chữ cái, để chủ dự án dán **một** file `MayChu` thay cho mười một file (hướng dẫn
mục 3.1). Sinh bằng `node server/apps-script/test/tao-mot-file.js` sau mỗi lần sửa `src/`; `test/mot-file.test.js` báo
lỗi nếu bản gộp cũ hơn `src/`, và chạy bản gộp như bản nhiều file (dựng Sheet, Kiểm tra máy chủ, phong bì có chữ ký).

Bí mật (khóa riêng RSA `KHOA_RIENG_RSA`, chuỗi bí mật của key `BI_MAT_KEY`) chỉ nằm trong Script Properties; không có
trong repo.

## `test/`: test bằng Node, không dán

```bash
node --test "server/apps-script/test/*.test.js"
```

- Node 18 trở lên (đã chạy với Node 22), chỉ dùng `node:test`, `node:assert`, `node:crypto`, `node:vm`; không gói npm,
  không gọi mạng. Chạy từ thư mục gốc repo; phải để dấu nháy quanh mẫu tên file.
- `nap-ma.js` nạp đúng các file `src/` vào một ngữ cảnh `vm` cùng bản giả của dịch vụ Google (`gia-lap.js`:
  SpreadsheetApp, Utilities, CacheService, LockService, PropertiesService, MailApp, UrlFetchApp, ScriptApp, Session…).
- Khóa RSA thử sinh trong bộ nhớ lúc chạy test, không ghi ra đĩa. Phía "add-in" trong test viết độc lập bằng
  `node:crypto` theo `giao-thuc.md`.
- `thu-lach.test.js`: các ca thử lách của bước test (chữ ký giả, phong bì máy khác, phát lại, giờ, dò key, gọi dồn dập,
  chống công thức, yêu cầu hỏng, người lạ, mã ngoại tuyến, không lộ bí mật); phía "add-in" trong file này làm đủ các bước
  kiểm của `giao-thuc.md` mục 4.1, 4.1a, 8.
- `cai-dat.test.js` (máy chủ 1.2.0): `xinCaiDat`, `keyCaiDat`, menu Gửi lại key cài đặt; key hai loại không thay nhau,
  không tự Active, Disabled, giới hạn, công thức, Sheet cũ thiếu cột.
- `skill.test.js` (phần D): luật tên và nội dung skill, gán theo máy (dòng dưới thắng, Ẩn, Xóa), giới hạn 20 skill /
  40.000 ký tự / 400 KB, `goiSkill` chia gói dưới 256 KB, máy khác hay máy chưa Active không lấy được nội dung.
- `mau/phong-bi-mau.json`: mẫu thử chéo cho phần B (C#) với **khóa thử** (chỉ khóa công khai thử, không có khóa riêng).
  Sinh lại bằng `node server/apps-script/test/tao-mau.js` (mỗi lần sinh một khóa thử mới); `mau.test.js` kiểm file mẫu
  tự khớp và khớp các ví dụ số trong `giao-thuc.md`.

Phần chưa kiểm được trên Google thật: xem mục "Chưa kiểm" của `docs/ban-giao/qltb-may-chu.md`.
