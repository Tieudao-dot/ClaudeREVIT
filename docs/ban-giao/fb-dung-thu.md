# Sửa lỗi dùng thử S1–S12 (bàn giao chung)

**Kết luận:** 10 trong 12 lỗi đã sửa mã và có bài test trên Revit giả (S2, S3, S4, S6–S12). S1 mới có cách sửa thử, chưa chứng
minh. S5 mới ghi đúng lý do, chưa chữa gốc. **Chưa lỗi nào chạy trên Revit thật.**

Nhánh `rvt/fb-dung-thu`, tách từ `rvt/ve-shop` @ `cc9d1a9`. Danh sách lỗi `docs/dung-thu/selftest-26-12-6.md`; thử lại trên máy
thật `docs/dung-thu/can-thu-lai.md`; câu chữ chờ duyệt `docs/dung-thu/cho-duyet.md`; checklist `docs/checklist-fb-dung-thu.md`.

| Phần | Bàn giao chi tiết |
| --- | --- |
| S1 (nghiên cứu, cách sửa thử) | `fb-dung-thu-s1-nghien-cuu.md` |
| S2, S3, S4 | `fb-dung-thu-s234.md` |
| S5 | `fb-dung-thu-s5.md`, điều tra `fb-dung-thu-s5-dieu-tra.md` |
| S6, S7, S8, S9 | `fb-dung-thu-s6789.md` |
| S10, S11 | `fb-dung-thu-s10-s11.md` |
| S12 | `fb-dung-thu-s12.md` |

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | S9 đổi hai bài canh đường xoá (`SafetyBypassTests`, `Nc3AttackTests.SectionSelfCheck_…`), mỗi bài thêm đúng một chỗ gọi, kiểm id chỉ là phòng do chính lệnh vừa tạo | Hệ quả trực tiếp của chốt S9; luồng chính chấp nhận 24/12/2026 |
| 2 | S10 đổi cùng hai bài đó và `Lv1L1StaticTests` (điều kiện mở nhóm) | Đúng ngoại lệ chủ dự án chốt cho S10 |
| 3 | S10: không gỡ được lan can thì giữ cầu thang và báo | Không bỏ phần khách xin chỉ vì việc phụ hỏng |
| 4 | S8: có một id không xoá được thì từ chối cả lệnh trước khi hỏi | Một lệnh, một kết quả; trợ lý gọi lại được ngay vì có id |
| 5 | S5: cửa sổ thẻ bị đóng từ ngoài vẫn tính là khách từ chối, chỉ ghi mã riêng | Chưa phân biệt chắc với khách bấm X |
| 6 | S1: đưa cách sửa thử vào mã dù chưa chứng minh | Thay đổi nhỏ, đúng mẫu gọi thường gặp, không có bằng chứng chống; S12 sẽ cho biết gốc nếu vẫn hỏng |

## So với nhánh `rvt/fb-dung-thu-12-loi` @ `67bb8c0`

Nhánh đó sửa cùng danh sách, làm song song. Chỉ đọc để tham khảo, không gộp.

| Mã | Lấy | Không lấy, vì sao |
| --- | --- | --- |
| S1 | Tạo sẵn `ModelCurveArray` trước khi gọi (hai bên cùng ra) | |
| S2 | | Họ dựng cấu trúc mới rồi chép `EndCap` của loại gốc, đổi cả mái. Bản này sửa cấu trúc của chính loại vừa nhân bản, giữ nguyên đường tường và mái đang chạy được |
| S3 | So cao độ trước / sau khi gắn tầng, lệch thì hoàn tác (thêm cả đỉnh); chọn tầng đỉnh gần nhất | |
| S4 | Ghi chú từ máy thật: 5 nét phác mỗi sàn; bỏ `OST_SketchLines` | Họ ghi loại phần tử thừa vào nhật ký; bản này ghi vào câu lỗi để trợ lý thấy ngay |
| S5 | Giả thuyết cửa sổ chủ là cửa sổ tạm (ghi vào tài liệu); căn cứ loại bấm đúp | Họ chỉ ghi nhật ký; bản này sửa cả câu báo sai "khách từ chối" và cho thử lại đúng một lần |
| S6, S7 | | Hai bản tương đương |
| S8 | Báo rõ khi Revit từ chối lúc xoá | |
| S9 | | Họ không chụp danh sách phòng có trước và không đánh lại số; bản này chặt hơn |
| S10 | Gỡ trước khi nối tầng (hai bên cùng ra) | Họ không chụp danh sách lan can có trước và không có đường dự phòng khi không chung được một bước Ctrl+Z |
| S11 | Bỏ dấu `< >` khi so tên | Bản này thêm `IsSolidFill` cho Revit ngôn ngữ khác |
| S12 | Đối chiếu số khung, IL offset, lỗi Revit bọc trong lỗi của lệnh | Định dạng file khác nhau; bản này đưa thêm vào gói báo lỗi |

Hai nhánh cùng tạo `logs\errors.log` với hai định dạng: **không gộp cả hai**.

## Phát hiện ngoài phạm vi, chưa sửa

- File `.dll`, `.pdb` trong bộ cài mang đường dẫn thư mục mã nguồn trên máy build (có từ trước). Build ở máy riêng thì có thể lộ
  tên tài khoản Windows. Cách sửa: `PathMap` trong `Directory.Build.props`; chờ chủ dự án quyết.
- `copy_elements to_level` từ chối dầm; chép lẫn phần tử đã ở tầng đích thì bản sao chồng lên gốc (có từ trước).
- Q1 đến Q5 của danh sách chưa làm (chỉ ghi nhận).
