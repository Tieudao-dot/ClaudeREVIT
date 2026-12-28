# Bàn giao: nhập key lúc cài đặt

Kế hoạch và điểm đã duyệt: `docs/key-cai-dat/ke-hoach.md`, `cho-duyet.md` (C1: ẩn nút "Nhập key" ở bản mới; C2: ô key nhận
cả mã ngoại tuyến). Nhánh `rvt/key-cai-dat`.

## Chặng 2: máy chủ 1.2.0 và tài liệu (28/12/2026)

Đã làm, chỉ trong `server/apps-script/` và `docs/`; không sửa `src/`, `installer/`, `build.ps1`, `.github/`.

- Hai việc mới `xinCaiDat`, `keyCaiDat` (định dạng: `giao-thuc.md` mục 2.5, 7.1). Không đổi việc cũ, không đổi `v`.
- Cột "Nhập key cài lúc" (cuối trang Thiết bị), ô Tổng quan "Mã máy cần gửi lại key cài đặt", menu "Gửi lại key cài đặt",
  nhật ký "Xin key cài đặt", "Nhập key cài đúng", "Key cài sai nhiều lần", "Gửi lại key cài đặt".
- Email xin kích hoạt đổi nhãn dòng key: `Key kích hoạt dự phòng (chỉ dùng cho add-in còn nút "Nhập key", tới bản
  26.12.10)`.
- Số mới ở `CauHinh.js`: `keyCaiDatToiDaMoiGio` 10, `tienToKeyCaiDat` `CD`, `duLieuKeyCaiDat` `cai-dat|`.
- Sinh lại `mot-file/MayChu.js`.

### Test

`node --test "server/apps-script/test/*.test.js"`: 206/206 (trước chặng này 183). Bài mới: `test/cai-dat.test.js` (23 bài).

Bài cũ phải sửa phần mong đợi (không bài nào bị bỏ hay nới):

| Bài | Vì sao |
| --- | --- |
| `sheet.test.js` "dungSheet: đủ bảy trang…" | thêm cột "Nhập key cài lúc" vào danh sách tiêu đề |
| `go-o-lien-he.test.js` "sau khi xóa, mọi giá trị cấu hình…" và "máy chủ không còn đọc hai nhãn cũ…" | `docTongQuan_` thêm khoá `maMayKeyCai` |
| `tinh-nang.test.js` "bản gộp một file…" | số bản máy chủ 1.1.0 → 1.2.0 |
| `web-app.test.js` "vòng đời: xin → email có key…" | nhãn dòng key trong email xin kích hoạt |

Không sinh lại `test/mau/phong-bi-mau.json` (định dạng phong bì không đổi; sinh lại là đổi khoá thử và các ví dụ số).

### Quyết định tự chọn

- `may` luôn `null` trong trả lời của hai việc mới, để phong bì của bộ cài không thành trạng thái của add-in được.
- Dòng đã có: bộ cài không ghi đè tên máy, phiên bản, đời Revit, không đụng tin nhắn, "Đã gỡ lúc"; chỉ điền Ngày xin nếu
  trống. Dòng mới ghi phiên bản bộ cài vào "Phiên bản add-in".
- Sheet thiếu cột mới: hai việc mới trả `CHUA_DUNG_SHEET` (không nhận key mà không ghi được).
- "Key cài sai nhiều lần" ghi khi quá 10 lần, chỉ cho máy đã có dòng (mã máy bịa không làm đầy Nhật ký).
- "Đã từng gửi" (`guiEmail: false`) đọc ở trang Nhật ký, vì bộ nhớ tạm của Google giữ tối đa 6 giờ.
- Menu gửi lại: từ chối máy Disabled; máy chưa có dòng vẫn gửi kèm lời nhắc kiểm mã; không tính vào 40 email một ngày.
- Email key cài đặt thêm câu "Tên máy và user do máy tự khai…" như email kích hoạt (kế hoạch mục 1.2 không có câu này).

### Cho chặng 3 (C#)

- Trả lời ok của hai việc có `may: null`; kiểm mã C# đọc phong bì hiện có chấp nhận.
- Máy chủ còn 1.1.0 trả `VIEC_LA` với `maMay`, `nonce` là `null`.
- Ô key: chữ bắt đầu `AICR1.` thì kiểm như mã ngoại tuyến, không gửi `keyCaiDat`.

### Chưa kiểm được

Máy chủ Google thật (chỉ chạy với bản giả); phía C#.
