# Checklist thử tay đợt nâng cấp N6 (Claude xem ảnh view, đọc đường nét CAD)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N6 thêm hai lệnh cho Claude:

- **Xem ảnh chụp view**: Claude xin chụp một view (mặt bằng, mặt cắt, 3D, sheet) để tự nhìn. Ảnh được gửi tới Anthropic
  qua Claude Code, nên **trước mỗi lần gửi AIchatREVIT hỏi cậu** bằng một hộp của Revit.
- **Đọc đường nét CAD**: Claude đọc các đường, cung, đường tròn của file DWG / DXF đã link hay nhập vào dự án, theo lớp
  (layer), rồi dựng lại bằng các lệnh vẽ có sẵn (tường, sàn…).

Hai lệnh này **chưa chạy trên Revit thật** và **chưa chạy với Claude Code thật** (tớ chỉ thử được bằng Revit giả và
Claude giả trên máy Linux), nên mọi bước dưới đây đều cần cậu xem.

Thời gian: khoảng 30 phút.

## Bước 1. Tải bản build, chuẩn bị dự án thử

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/nc6-anh-cad`** (hoặc
  nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template kiến trúc hệ mét mặc định của Revit (không dùng dự án thật).
- [ ] Gõ: `Vẽ tường bao hình chữ nhật 10 x 6 m ở Level 1, bỏ hở một góc khoảng 300 mm`. Chờ Claude xong.
- [ ] Mở mặt bằng **Level 1** trong Project Browser.
- [ ] Tự vẽ một file CAD mẫu (AutoCAD hoặc phần mềm khác, **không dùng bản vẽ thật của khách**): một hình chữ nhật
  8 000 × 5 000 mm ở lớp `A-WALL`, vài cung cửa ở lớp `A-DOOR`, một dòng chữ ở lớp `A-TEXT`. Lưu thành `mau-tang1.dwg`.

## Bước 2. Hộp hỏi trước khi gửi ảnh

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Gõ `Nhìn view hiện tại xem tường đã kín chưa` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Xem ảnh chụp view…". Một hộp của Revit hiện ra, tiêu đề giống hộp xác nhận xoá của AIchatREVIT, theo giao diện sáng / tối của Revit. Dòng chính (từ 15/12/2026): AIchatREVIT muốn xem ảnh của view «Level 1» để phân tích. Cho phép gửi ảnh này? Không còn câu về Anthropic hay Claude Code lưu một bản. Ba nút lớn: **Cho xem lần này**, **Cho xem tới khi đóng Revit**, **Không**; ô tích **Tắt hẳn…** ở dưới. |
| 2 | Nhìn hộp, **không bấm gì**, nhấn **Enter** | Hộp đóng, coi như **Không** (nút mặc định là Không). Claude nói không được xem ảnh và làm tiếp bằng dữ liệu mô hình (hoặc hỏi cậu mô tả). Khung chat hiện câu báo cậu đã từ chối (nếu có). |
| 3 | Gõ lại câu ở dòng 1, bấm **Không** | Như dòng 2. Không có ảnh nào được gửi. |
| 4 | Gõ lại câu ở dòng 1, bấm dấu **X** đóng hộp (hoặc Esc) | Như dòng 2. |
| 5 | Gõ lại câu ở dòng 1, bấm **Cho xem lần này** | Revit có thể khựng một chút lúc chụp. Claude mô tả đúng mặt bằng: thấy góc tường bị hở. Ghi lại khoảng bao nhiêu giây từ lúc bấm tới lúc Claude trả lời. |
| 6 | Gõ `Nhìn lại lần nữa` | Hộp lại hiện (chỉ cho "lần này"). Bấm **Cho xem tới khi đóng Revit**: Claude xem được. |
| 7 | Gõ `Mở mặt cắt hoặc mặt đứng South và nhìn xem` | **Không** có hộp hỏi nữa (đã cho tới khi đóng Revit). Claude mô tả mặt đứng South. |
| 8 | Gõ `Nhìn lần lượt 6 view: East, North, South, West, Level 1, Level 2` | Claude xem được 5 ảnh; ảnh thứ 6 bị từ chối và Claude nói đã hết lượt xem ảnh trong tin này. |
| 9 | Đóng Revit, mở lại, mở dự án thử, gõ câu ở dòng 1. Khi hộp hiện, tích ô **Tắt hẳn…** rồi bấm bất kỳ nút nào | Hộp hỏi lại hiện (lời cho phép chỉ giữ tới khi đóng Revit). Sau khi tích ô và bấm nút: Claude nói cậu đã tắt việc xem ảnh, không có ảnh nào được gửi. |
| 10 | Gõ câu ở dòng 1 lần nữa | **Không** có hộp hỏi; Claude nói việc xem ảnh đã tắt. |
| 11 | Bật lại: đóng Revit, xoá file `%LocalAppData%\AIchatREVIT\settings\view-images.json` (dán đường dẫn này vào thanh địa chỉ của File Explorer), mở lại Revit, gõ câu ở dòng 1 | Hộp hỏi hiện lại như dòng 1. |

## Bước 3. Không để lại ảnh trên máy, nhật ký không chứa ảnh

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Sau bước 2, mở thư mục `%LocalAppData%\AIchatREVIT\tmp\` | Thư mục rỗng hoặc không có thư mục con nào bắt đầu bằng `view-` (ảnh tạm bị xoá ngay sau khi đọc). |
| 2 | Mở `%LocalAppData%\AIchatREVIT\logs\commands.log` bằng Notepad, tìm `get_view_image` | Dòng thành công ghi dạng "ảnh PNG 1024×768, 85 KB"; dòng bị từ chối ghi lý do. **Không** có chuỗi chữ dài lộn xộn (dữ liệu ảnh). |

## Bước 4. Ảnh các loại view

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Tạo một view 3D rồi nhìn nó` | Claude tạo view 3D, xin xem ảnh (hộp hỏi nếu cần), mô tả được khối tường. |
| 2 | `Nhìn mặt bằng trần Level 1` | Claude chọn đúng mặt bằng trần (không nhầm với mặt bằng sàn cùng tên). |
| 3 | `Nhìn sheet đầu tiên` (nếu dự án có sheet; không có thì nhờ Claude tạo một sheet có mặt bằng Level 1) | Claude xem được ảnh sheet. |
| 4 | `Nhìn view Level 1 với ảnh thật to` | Ảnh không quá 1 568 điểm ảnh cạnh dài (Claude nói cỡ ảnh trong câu trả lời nếu cậu hỏi). |

## Bước 5. Đọc đường nét CAD

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Gõ `Dự án có file CAD nào không?` (chưa link file nào) | Claude nói chưa có file CAD và gợi ý Insert > Link CAD. |
| 2 | Trong Revit: **Insert › Link CAD**, chọn `mau-tang1.dwg`, Current view only **tắt**, Units **Auto-Detect**, Positioning **Auto - Origin to Internal Origin**, Place at **Level 1** | File hiện trong mặt bằng Level 1. |
| 3 | Gõ `Dự án có file CAD nào, có những lớp nào?` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Đọc đường nét CAD…". Claude kể `mau-tang1.dwg`, đã link, ở Level 1, các lớp A-WALL, A-DOOR, A-TEXT (và lớp `0` nếu có). |
| 4 | Gõ `Dựng tường theo lớp A-WALL của file CAD tầng 1` | Claude đọc lớp A-WALL rồi vẽ 4 tường trùng đúng hình chữ nhật 8 000 × 5 000 mm. Ẩn file CAD (Visibility/Graphics) để so: tường nằm đúng chỗ nét CAD. Ctrl+Z một lần là bỏ cả 4 tường. |
| 5 | Dời file CAD đi một đoạn và xoay 30° (Move, Rotate), rồi gõ lại câu ở dòng 4 (sau khi Ctrl+Z) | Tường mới vẫn trùng nét CAD ở chỗ mới, đúng góc xoay. |
| 6 | **Insert › Import CAD** cùng file, đặt ở Level 2, gõ `Đọc nét lớp A-DOOR của file CAD ở Level 2` | Claude phân biệt được hai lần đặt (link và import), hỏi hoặc chọn theo mã; kể được các cung cửa. |
| 7 | Nếu có một bản vẽ CAD lớn (nhiều nghìn nét, không phải bản vẽ của khách): link vào, gõ `Đọc hết nét của file đó` | Claude đọc từng trang (500 nét mỗi lần), không treo Revit. Ghi lại thời gian. |

## Bước 6. Bổ sung của bước test N6 (chỉ kiểm được trên Revit thật)

Bước test N6 (`docs/ban-giao/nc6-test.md`) đã thử các trường hợp dưới đây bằng Revit giả; trên Revit thật cần xem lại:

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Đổi tên view Level 1 thành `Mặt bằng "A" & B` (có ngoặc kép, dấu &), gõ `Nhìn view hiện tại`, cho xem lần này | Hộp hỏi ghi đúng tên view. Claude xem được ảnh. Nếu Revit báo lỗi tên file, ghi lại nguyên văn câu báo của Claude. |
| 2 | Mở **hai** cửa sổ Revit (hai phiên Revit, cùng máy), mỗi bên một dự án thử. Ở cả hai, gõ `Nhìn view hiện tại` gần như cùng lúc, cho xem lần này | Cả hai bên đều nhận ảnh, không bên nào báo "Revit did not produce a picture". Sau đó thư mục `%LocalAppData%\AIchatREVIT\tmp\` không còn thư mục `view-…` nào. |
| 3 | Gõ `Nhìn view hiện tại`, khi hộp hỏi hiện thì **chờ hơn 4 phút** rồi mới bấm **Cho xem lần này** | Claude đã báo không rõ kết quả (hết giờ chờ) trước khi cậu bấm; ảnh chụp sau đó **không** được gửi, thư mục `tmp\` không còn file ảnh. Gõ lại câu thì hộp hỏi lại hiện. |
| 4 | Thử chụp một bảng thống kê (schedule) hoặc legend: gõ `Nhìn bảng thống kê cửa` (nếu có) | Claude nhận lỗi rõ ("Revit could not take a picture…" hoặc không có view đó), Revit không hiện hộp lỗi, không treo. |
| 5 | Link một file DWG có polyline rất dài (vài nghìn đỉnh) hoặc nhiều lớp tên dài (hơn 60 ký tự), gõ `Đọc nét của file CAD đó` | Claude đọc từng trang, không có câu "The result is too large". |

## Kết quả cần báo lại luồng chính

- Hộp hỏi có đúng kiểu Revit, nút mặc định có đúng là **Không**, lời văn có dễ hiểu không (bảng "Lời văn chờ duyệt" trong
  `docs/ban-giao/nc6.md`).
- Thời gian chụp một ảnh (bước 2 dòng 5) và đọc file CAD (bước 5 dòng 4, 7).
- Claude có thật sự "thấy" ảnh không (mô tả đúng góc tường hở, đúng mặt đứng).
- Có lỗi đồ hoạ hay thông báo lạ nào của Revit khi chụp không.
- Đời Revit đã thử (2024, 2025, 2026, 2027).
