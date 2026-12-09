# Checklist thử tay đợt nâng cấp N0 (chuẩn bị chỗ cắm)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N0 chỉ sắp xếp lại mã bên trong để các đợt nâng cấp sau thêm lệnh mới dễ hơn. **Claude vẫn dùng đúng 16 lệnh như
trước**, cách vẽ, hộp xác nhận, Ctrl+Z không đổi. Điểm mới duy nhất cậu thấy được: lệnh "Xem danh sách loại" đọc thêm
được loại dầm, mái, cầu thang, khung tên, loại khung nhìn, kiểu ghi kích thước và tag. Phần đọc thêm này **chưa chạy trên
Revit thật** (tớ chỉ thử được bằng Revit giả), nên bước 3 dưới đây là chỗ cần cậu xem nhất.

Thời gian: khoảng 15 phút cho bước 3 nếu đã làm checklist giai đoạn 3 và 7 trên bản này; làm lại hai checklist đó thì
theo thời gian ghi trong chính chúng.

## Bước 1. Tải bản build

Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/nc0-cho-cam`** (hoặc nhánh
mới hơn luồng chính báo). Dùng dự án mới tạo từ template mặc định của Revit, không dùng dự án thật.

## Bước 2. Mọi thứ cũ vẫn đạt

- [ ] Mọi mục của `docs/checklist-gd3.md` (Claude vẽ lưới trục, tường, sàn, cột, cửa, sửa thông số, xoá có hỏi; mỗi lệnh
  một bước Ctrl+Z; "Revit đang bận") vẫn đạt.
- [ ] Bước 6b của `docs/checklist-gd7.md` (tìm, dời, sao chép phần tử, ngưỡng cộng dồn trong một lượt chat) vẫn đạt.

Thấy khác "Phải thấy" ở bất kỳ mục nào thì ghi lại số bước, câu đã gõ, ảnh chụp: đó là lỗi của N0 (N0 không được đổi hành
vi lệnh nào).

## Bước 3. "Xem danh sách loại" với các loại mới

Mỗi câu một tin nhắn, trong cùng một cuộc trò chuyện. Claude gọi lệnh "Xem danh sách loại" (dòng trạng thái hiện "Claude
đang dùng lệnh Xem danh sách loại…") rồi kể tên các loại. So với Revit: **Project Browser → Families** (dầm, khung tên,
tag) hoặc chọn một phần tử rồi xem ô loại trong **Properties**.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Liệt kê các loại dầm kết cấu có trong dự án` | Đúng các loại trong Project Browser → Families → Structural Framing. Template không có dầm thì Claude nói không có loại nào (đúng). |
| 2 | `Liệt kê các loại mái` | Các loại mái (Basic Roof…) như trong Properties khi vẽ mái (Architecture → Roof). |
| 3 | `Liệt kê các loại cầu thang` | Các loại cầu thang (Assembled Stair, Cast-In-Place Stair…) như khi vẽ cầu thang (Architecture → Stair). |
| 4 | `Liệt kê các khung tên (title block)` | Các khung tên trong Project Browser → Families → Annotation Symbols / Title Blocks (vd A1 metric). |
| 5 | `Liệt kê các loại khung nhìn mặt bằng, mặt cắt và 3D` | Claude gọi lệnh ba lần (mặt bằng, mặt cắt, 3D) và kể các loại như Floor Plan, Building Section, 3D View. **Không** có loại Ceiling Plan, Elevation, Drafting View lẫn vào. |
| 6 | `Liệt kê các kiểu ghi kích thước thẳng` | Các kiểu kích thước dạng thẳng (Linear Dimension Style…). **Không** có kiểu góc, bán kính, cao độ điểm. |
| 7 | `Liệt kê các loại tag` | Tag cửa đi, cửa sổ, phòng, tường, cột, dầm có trong dự án (vd M_Door Tag, M_Room Tag). Không có loại tường, cửa hay phần tử mô hình lẫn vào. |
| 8 | Sau 7 câu trên | Không câu nào tạo, sửa hay xoá gì trong mô hình (Ctrl+Z không có bước nào mới của AIchatREVIT). Không có hộp xác nhận nào hiện ra. |

Ghi lại: câu nào Claude báo lỗi (chép nguyên văn), loại nào có trong Revit mà Claude không kể, hoặc Claude kể thứ không
đúng loại.

## Gửi kết quả

Gửi luồng chính: đời Revit đã thử, bước 2 đạt hay không (mục nào khác), bảng bước 3 (số câu + điều thấy khác + ảnh).
