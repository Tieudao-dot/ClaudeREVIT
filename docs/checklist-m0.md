# Checklist thử tay bước M0 của đợt nâng cấp 2 (chỗ cắm và đường lệnh xuất)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

M0 chỉ chuẩn bị mã bên trong cho đợt nâng cấp 2: chỗ cắm cho các bước M1…M5 và đường đi chung của các lệnh xuất file (PDF,
DWG, IFC, Excel sẽ có ở M2). **Claude chưa có lệnh xuất nào**, cách vẽ, hộp xác nhận, Ctrl+Z không đổi. Điểm mới duy nhất cậu
thấy được: lệnh "Xem danh sách loại" đọc thêm được **loại tường kính** và **loại đố tường kính**. Phần đọc thêm này **chưa
chạy trên Revit thật** (tớ chỉ thử được bằng Revit giả), nên bước 3 là chỗ cần cậu xem nhất.

Thời gian: khoảng 10 phút cho bước 3 nếu đã làm checklist giai đoạn 3 trên bản này.

## Bước 1. Tải bản build

Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/m0-cho-cam`** (hoặc nhánh mới
hơn luồng chính báo). Dùng dự án mới tạo từ template mặc định của Revit (template kiến trúc hệ mét), không dùng dự án thật.

## Bước 2. Mọi thứ cũ vẫn đạt

- [ ] Mọi mục của `docs/checklist-gd3.md` (Claude vẽ lưới trục, tường, sàn, cột, cửa, sửa thông số, xoá có hỏi; mỗi lệnh
  một bước Ctrl+Z; "Revit đang bận") vẫn đạt.

Thấy khác "Phải thấy" ở bất kỳ mục nào thì ghi lại số bước, câu đã gõ, ảnh chụp: đó là lỗi của M0 (M0 không được đổi hành
vi lệnh nào).

## Bước 3. "Xem danh sách loại" với tường kính và đố

Mỗi câu một tin nhắn. Claude gọi lệnh "Xem danh sách loại" (dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Xem danh sách
loại…") rồi kể tên các loại. So với Revit: bấm **Architecture → Wall**, mở danh sách loại ở đầu bảng **Properties**.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Liệt kê các loại tường kính (curtain wall) có trong dự án` | Đúng các loại có chữ **Curtain Wall** trong danh sách loại tường ở Properties (template hệ mét thường có Curtain Wall, Exterior Glazing, Storefront). **Không** có tường thường (Basic Wall, Generic…). |
| 2 | `Liệt kê các loại đố tường kính (mullion)` | Các loại trong Project Browser → Families → **Curtain Wall Mullions** (vd Rectangular Mullion, Circular Mullion, L Corner Mullion…). Template không có thì Claude nói không có loại nào (đúng). |
| 3 | `Liệt kê các loại tường` | Như trước M0: các loại tường thường **và** các loại tường kính (Revit coi tường kính là một kiểu tường). |

Kết quả bước 3 khác "Phải thấy" thì ghi lại câu Claude trả lời và ảnh danh sách loại trong Properties.
