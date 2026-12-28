# Thử tay vẽ shop trên Revit 2024 (bản gom)

Chưa phần nào chạy trên Revit thật. Làm **trên bản sao** hoặc dự án mới từ mẫu, không dùng file công trình đang làm. Làm từ trên xuống: rủi ro cao trước.
Muốn kỹ hơn thì mở checklist chi tiết `docs/checklist-ve-shop-*.md` của từng việc.

Chuẩn bị chung: hai dự án mới A và B cùng mở trong một Revit; A gắn vào một dự án của add-in (nút **Dự án**). Trong A có vài tường (ba cái dài 4 m, hai cái 2,5 m),
một cửa, hai cột, một dầm, hai trục mỗi phương, hai tầng, khung tên, ba tờ A101, A102, A103 (mặt bằng đặt trên A101, mặt cắt trên A102).

## 1. Ghi nhầm, mất dữ liệu (làm trước)

| # | Bấm / gõ | Phải thấy |
| --- | --- | --- |
| 1 | Ở A: "vẽ 60 đoạn tường cách nhau 1 m". Thẻ hiện thì chuyển sang view của B rồi bấm **Đồng ý** | Không file nào có tường mới; trợ lý hỏi làm ở file nào |
| 1a | Ở A gõ "tạo tầng cao 9 m", bấm Gửi rồi **đổi ngay** sang view của B (trước khi trợ lý vẽ) | Cửa sổ thẻ "Bạn đã đổi sang file «B» sau khi gửi tin.", nêu cả tên A; chưa file nào đổi |
| 1b | Bấm **Không** | Không file nào có tầng mới; trợ lý hỏi làm ở file nào, không hiện thẻ lại trong lượt đó |
| 1c | Đổi về A, làm lại 1a, bấm **Ghi vào file này** | Tầng được tạo ở B; lệnh ghi tiếp trong cùng lượt vào B không hỏi lại |
| 2 | Ở A: "xoá bức tường vừa vẽ", đổi sang B, bấm **Đồng ý** | Tường ở A còn nguyên |
| 3 | Ở A: nhờ xoá một tường, thẻ hiện thì đổi sang B rồi bấm **Cho tôi xem** | B không bị chọn gì; thẻ ghi "Bạn đang xem file khác…". Đổi về A bấm lại thì Revit chọn tường |
| 4 | Ở A chưa lưu: vẽ, **Lưu**, vẽ tiếp, **Lưu thành** tên khác, vẽ tiếp | Đều chạy, không báo đổi file |
| 5 | Sửa tay Mark một tường thành CU-1, gõ "đánh mã lại hết tường, ghi đè mã cũ" | Thẻ ghi số mã bị ghi đè, kể cả khi dưới 50 tường. Bấm **Không**: mã giữ nguyên |
| 6 | "Đánh dấu lần sửa đó là đã phát hành" (sau bước 14) | Thẻ ghi "ĐÃ PHÁT HÀNH". Không: không đổi. Đồng ý: thêm mây vào lần sửa đó bị từ chối |
| 7 | Bất kỳ lệnh ghi nào ở trên, rồi **Ctrl+Z** một lần | Mất đúng cả việc đó, không mất việc trước |

## 2. Đọc file Revit trong thư mục (Revit mở ngầm)

Thư mục thử có: một `.rvt` lưu bằng 2024, một đời cũ hơn, một file trung tâm workshared, một `.rfa`, một `.txt` đổi đuôi `.rvt`. Ghi ngày sửa từng file.

| # | Bấm / gõ | Phải thấy |
| --- | --- | --- |
| 8 | "Đọc file số N", bấm **Đọc** | Revit bận một lúc, không hộp thoại đứng chờ, không view mới, lịch sử chat không nhảy |
| 9 | Đọc file đời cũ, file trung tâm, file `.txt` đổi đuôi | Đời cũ mở được; trung tâm không bị chạm (không có thư mục backup mới); file giả báo hỏng, Revit vẫn chạy |
| 10 | Xem ngày sửa và dung lượng các file thử; mở `%LocalAppData%\AIchatREVIT\temp\revit-read` | Không đổi; thư mục tạm trống |

## 3. Bản vẽ, mã, tờ, lần sửa

| # | Bấm / gõ | Phải thấy |
| --- | --- | --- |
| 11 | "Tạo mặt cắt 1-1 cắt ngang nhà và mặt đứng phía nam" rồi "tự ghi kích thước mặt bằng tầng 1" | Đúng hướng nhìn; kích thước bốn phía đúng số, không đè nhau |
| 12 | Trên mặt cắt: "ghi cao độ hai tầng và mặt sàn" | Giá trị đúng; dời dầm thì số đổi theo |
| 13 | "Đánh mã tường, giống nhau chung mã", "gắn tag", "lập bảng khối lượng tường", "đặt mặt bằng và bảng lên tờ S-01", "đối chiếu mã tờ S-01 với bảng" | Số lượng theo mã khớp đếm tay; bảng và view không chồng, không đè khung tên. Tường cửa lệch đầu khác nhau phải ra hai mã |
| 14 | "Góp ý A101: dời tường đông. Tạo lần sửa, đánh mây quanh tường" | Mây bướu hướng ra ngoài; khung tên A101 có lần sửa, A102 / A103 không đổi |
| 15 | "Xuất bộ A103, A101, A102 ra một PDF" | Trang đúng thứ tự A103, A101, A102 |
| 16 | "Xuất từng tờ" rồi "xuất DWG 2013, tường ra layer A-WALL màu 3" | Tên file đúng số tờ, tên, lần sửa; mở DWG thấy đúng layer |
| 17 | Thêm một tờ giữ chỗ (Sheet List, New Row) số A900, xin xuất cả A900 | Trợ lý nói A900 là tờ giữ chỗ, không nói là không có |

## 4. Dò va chạm

| # | Bấm / gõ | Phải thấy |
| --- | --- | --- |
| 18 | Dầm xuyên cửa chồng 100 mm: "dò va chạm dầm và cửa đi", "cho mình xem" | Đúng 1 va chạm, sâu khoảng 100 mm; Revit chọn đúng hai cái; mô hình không đổi |
| 19 | Link một file có cột lệch vào tường (thử đặt lệch, xoay 90°); rồi Unload link và hỏi lại | Báo đúng, có tên file liên kết; khi Unload phải nói chưa soát, không nói sạch |

## 5. Đọc PDF, DWG, loại phần tử, skill

| # | Bấm / gõ | Phải thấy |
| --- | --- | --- |
| 20 | Thư mục có PDF đã ghi chú (ghi chú dán, đám mây, gạch ngang): "đọc góp ý và lập bảng cần sửa" | Đủ mọi ghi chú, đúng trang; số tờ đúng hoặc để trống |
| 21 | Thư mục có DWG (có chữ font `.VnTime`): "đọc và tóm tắt layer, khung tên" | Khớp AutoCAD; chữ font cũ được báo là không đọc |
| 22 | "Liệt kê dầm", "đánh số đồ đạc Mark từ F1", bấm chọn một cửa | Danh sách đúng; một bước Ctrl+Z; nhãn "Đang chọn" ghi "cửa đi" |
| 23 | **Thêm ▾** → Skill vẽ → Thêm `SKILL-VE-SHOP.md`, bật, gõ `/ve-shop làm bộ shop tường và cửa tầng 1` | Hỏi trước khi đọc file; dừng chờ duyệt sau danh sách tờ và sau mỗi tờ |
| 24 | Ở B (không thuộc dự án): nhờ dò va chạm | Trợ lý bảo tạo hoặc chọn dự án ở nút **Dự án**; vẽ tường thường vẫn như trước |

## 6. Danh sách tờ, sổ trình duyệt, tự kiểm

| # | Bấm / gõ | Phải thấy |
| --- | --- | --- |
| 25 | "Đề xuất danh sách tờ theo quy tắc rồi lưu" | Thẻ liệt kê đủ từng tờ; **Không** thì không ghi, **Đồng ý** thì ghi |
| 26 | "Tự kiểm bộ tờ" (bỏ trống một ô khung tên bắt buộc, kéo một view ra ngoài khung) | Báo đúng tờ, đúng lỗi; có mục chưa kiểm và mục xem bằng mắt; không nói "đạt" |
| 27 | Xuất PDF rồi "tớ đã gửi tư vấn hôm nay" | Thẻ ghi lần trình, đúng tờ và lần sửa |
| 28 | Chép PDF có ghi chú vào thư mục, "đọc góp ý rồi ghi vào sổ" | Thẻ có mã GY-, trang, lời |
| 29 | Sửa, tạo lần sửa, "đánh dấu góp ý đã sửa", tự kiểm lại | Không còn mục đó; lần sửa chỉ tăng ở tờ đã sửa |
| 30 | "Xuất sổ trình duyệt" | Excel mở được, khớp các lần trình |
| 31 | Đóng Revit, mở lại, "cho xem sổ" | Còn nguyên |
| 32 | Bật **Xem trước**, bảo thêm một tờ | Chỉ thẻ "Sẽ làm", không ghi |

Chụp lại hoặc chép câu trả lời ở mọi bước không đúng, ghi số bước.
