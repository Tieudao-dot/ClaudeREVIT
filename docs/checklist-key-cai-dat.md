# Checklist thử tay: nhập key lúc cài đặt

Làm trên bản **chính thức** build từ `main` (chỉ bản đó có bước key). Bản `-thu` và bản từ nhánh `rvt/…` không có bước này.
Thử **Revit 2024 trước**. Dùng một máy (hoặc tài khoản Windows) chưa từng cài AIchatREVIT.

## 0. Trước hết: cập nhật máy chủ (bắt buộc, làm TRƯỚC khi phát bộ cài)

Theo mục 13.7 của `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`: dán `MayChu.js` mới, chạy `kiemTraMayChu`, triển khai
**Phiên bản mới**. Mở `?action=ping` phải thấy `"banMayChu":"1.2.0"`.

## 1. Cài lần đầu, có mạng

| Làm | Phải thấy |
| --- | --- |
| Chạy bộ cài, bấm tới trang "Dữ liệu add-in gửi cho chủ plugin" | Có câu "khi cài đặt lần đầu (để chủ plugin cấp key cài đặt, qua email)". Chưa tích thì không bấm Tiếp được, chưa có email nào |
| Tích "Tôi đồng ý", bấm Tiếp | "Đang gửi yêu cầu…", rồi trang **Nhập key cài đặt**: câu hướng dẫn có tên và số của cậu, mã máy `RVT-…`, ô key |
| Xem hộp thư và Sheet | Email "Xin key cài đặt" có key `CD-…`; trang Thiết bị có dòng mới "Chờ duyệt" |
| Bấm **Chép mã máy**, dán vào Notepad | Đúng mã máy đang hiện |
| Nhìn trang ở mức phóng to Windows 100 %, 125 %, 150 % | Không chữ nào bị cắt, không nút nào lọt khỏi cửa sổ |
| Gõ `abc`, bấm Tiếp | "Key không đúng dạng CD-XXXX-XXXX-XXXX-XXXX." |
| Gõ một key sai đúng dạng, bấm Tiếp | "Key không đúng." |
| Bấm Huỷ, mở lại bộ cài, đi tới trang key | "Yêu cầu đã được gửi trước đó."; không có email mới |
| Bấm **Gửi lại yêu cầu** | Trong vòng 30 phút: vẫn "đã được gửi trước đó" (máy chủ chống gửi trùng) |
| Dán key trong email, bấm Tiếp | Cài tiếp bình thường; Sheet có giờ ở cột "Nhập key cài lúc"; trạng thái vẫn "Chờ duyệt" |
| Mở Revit 2024, mở khung chat | Thẻ "Máy này chưa được kích hoạt", **không có nút "Nhập key"** |
| Đổi Trạng thái thành Active, bấm Kiểm tra lại | Chat được |

## 2. Những lần không được hỏi key

| Làm | Phải thấy |
| --- | --- |
| Chạy lại bộ cài khi đang có bản cài (cài đè) | Không có trang key |
| Máy đang dùng 26.12.10: cài đè bản mới | Không có trang key |
| Gỡ cài đặt rồi cài lại | Không có trang key (kể cả khi rút mạng) |

## 3. Không có mạng

| Làm | Phải thấy |
| --- | --- |
| Máy mới, rút mạng, chạy bộ cài | Trang key báo "Không kết nối được máy chủ quản lý…", có nút **Thử lại**, có mã máy |
| Tạo mã ngoại tuyến cho mã máy đó trên Sheet, dán cả đoạn `AICR1.…` vào ô key (dán được nhiều dòng), bấm Tiếp | Cài được. Mở Revit: chat được, không phải dán lại |

## 4. Máy bị khoá và cài im lặng

| Làm | Phải thấy |
| --- | --- |
| Đặt Trạng thái **Disabled** cho một máy chưa cài, chạy bộ cài | "Máy này đang bị tạm khoá. Liên hệ …", không bấm Tiếp được |
| Máy mới: `AIchatREVIT-Setup-….exe /VERYSILENT /REVIT=2024` | Không cài gì (mã thoát 7), không có email |
| Thêm `/KEYCAI=CD-…` đúng key của máy | Cài được |

## Nếu có gì lạ

Chạy bộ cài với `/LOG=C:\cai.log`, gửi file đó. Lưu ý: file log ghi cả dòng lệnh, nên có cả key nếu đã dùng `/KEYCAI`.
