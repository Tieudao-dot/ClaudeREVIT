# Vẽ shop: những điểm chờ cậu duyệt

Gom từ các bàn giao `docs/ban-giao/ve-shop-*.md`. Số lấy đúng trong mã hiện tại. Phần **B1** (danh sách tờ, sổ trình duyệt, tự kiểm) ở cuối bảng. Chưa phần nào được thử trên Revit thật.

Cậu không trả lời thì mọi thứ giữ đúng như cột "Đang dùng".

## Ba điểm cần cậu quyết

| # | Điểm | Đang dùng | Các cách chọn |
| --- | --- | --- | --- |
| 1 | Cậu gửi tin ở file A, đổi sang file B **trước khi** trợ lý bắt đầu làm: lệnh sẽ ghi vào B | Chưa chặn (đổi file trong lúc lệnh đang chờ thì đã chặn) | **a)** hiện một thẻ hỏi "Bạn đã đổi sang file B. Ghi vào file này?" (đề xuất: rõ nhất, thêm một thẻ); **b)** từ chối lần ghi đầu, dặn trợ lý hỏi lại cậu (rẻ hơn, phụ thuộc trợ lý có hỏi); **c)** giữ như hiện nay |
| 2 | Danh sách lệnh gửi cho trợ lý có trần độ dài (dài hơn thì mỗi lượt chat tốn thêm hạn mức) | Phần lõi 110 000 ký tự, tổng khi file thuộc dự án 145 000. Việc B1 đã nâng gói shop từ 30 000 lên 34 000. Đo lại 24/12 sau khi gộp đủ: gói shop 32 541; tổng khi file thuộc dự án 144 184 (còn 816 tới trần tổng); phần ngoài dự án 109 191 (còn 809 tới 110 000) | **a)** đồng ý 34 000 (đang dùng); **b)** trở về 30 000 và rút gọn mô tả (có lệnh sẽ mô tả sơ sài hơn); **c)** bật "nạp lệnh theo nhu cầu" (chưa thử với Claude Code thật) |
| 3 | Câu dặn trợ lý "bảo người dùng tạo hoặc chọn dự án ở nút Dự án" được gửi kèm ở **mọi file**, kể cả file không liên quan vẽ shop | Gửi ở mọi file; cậu chỉ thấy khi nhờ một việc cần lệnh shop mà file chưa thuộc dự án | **a)** giữ (đề xuất: nhờ câu này trợ lý biết chỉ đường); **b)** bỏ, khi đó trợ lý có thể chỉ nói "mình không làm được" |

## Con số, câu chữ và lựa chọn đã tự quyết

| Mục | Đang dùng | Cậu / khách thấy gì | Vì sao |
| --- | --- | --- | --- |
| **A1. Loại phần tử** | | | |
| Tên tiếng Việt các loại mới | tường kính, tấm tường kính, đố tường kính, cột kết cấu, cột kiến trúc, móng, đồ đạc, mô hình chung, tủ bếp / tủ gắn tường, thiết bị chuyên dụng, vệ sinh, cơ, điện, ổ cắm / công tắc, đèn, ống nước, ống gió và phụ kiện, miệng gió, máng cáp, ống luồn dây điện | Trong thẻ hỏi khi đánh số, gắn tag, lập bảng | Tên quen dùng |
| **A2. Skill vẽ shop** | | | |
| Lời skill `ve-shop` và ba quy tắc "Chuẩn trình bày", "Quy cách số liệu", "Quy trình trình duyệt" | Theo `docs/ve-shop/skill/` | Xem và sửa được trong mục Skill vẽ. Người dùng tự thêm, chưa có trong bộ cài | Lấy tên đúng như kế hoạch |
| File chưa thuộc dự án | Dừng vẽ shop, nhờ tạo / chọn dự án | Trợ lý không vẽ gì | Theo kế hoạch |
| **A3. Đọc DWG, DXF** | | | |
| Cỡ file, thời gian đọc | 30 MB, 60 giây | Lớn hơn hoặc lâu hơn thì báo không đọc được | DWG vẽ shop thường vài MB |
| Độ dài bản tóm tắt | 200 layer, 40 kiểu, 80 block, 60 layout, 8 khung nhìn mỗi layout, 300 đoạn chữ (30 mỗi layer, 160 ký tự mỗi đoạn), 8 khung tên, 20 số đo hay gặp, 60 chỗ ghi đè, 40 file tham chiếu | "Còn N mục không liệt kê" | Không đổ hết vào khung chat |
| Chữ font cũ, file tham chiếu (xref), DXF bị cắt | Bỏ đoạn chữ font cũ; chỉ nêu tên xref; DXF thiếu đoạn cuối vẫn đọc phần đầu | Trợ lý nói rõ phần thiếu | Không đoán chữ, không tự mở file khác |
| **A4. Đọc file Revit trong thư mục** | | | |
| Cỡ file, số file | `.rvt` 300 MB, `.rfa` 50 MB, 5 file mỗi tin | Vượt thì báo "quá lớn" hoặc hỏi ở tin sau | Mỗi lần mở Revit bị đứng |
| Thời gian chờ | Xem đầu file 15 giây, chép 3 phút, mở 10 phút, chờ Revit nhận 60 giây | "Lâu quá" hoặc "Revit đang bận" | Ngắn hơn hạn chờ lệnh |
| Độ dài tóm tắt | 100 mục mỗi phần, 30 loại mỗi nhóm, 40 cột, 30 loại family, 120 ký tự mỗi tên | "Còn N mục không liệt kê" | Vừa khung chat |
| Câu trên thẻ hỏi | "Trong đó có N file Revit (tổng X MB): mình nhờ chính Revit này mở ngầm một bản sao rồi đóng, không lưu. Trong lúc mở, Revit sẽ bận, bạn chưa thao tác được và khó dừng giữa chừng. File đời cũ hơn mở lâu hơn." | Thẻ xin phép đọc | Báo trước là Revit sẽ đứng |
| Cách mở | Đóng workset (ghi "số lượng có thể thiếu"); hộp thoại lúc mở thì bấm Đóng / Huỷ, không bao giờ đồng ý; mỗi lệnh một file Revit; đọc lại cùng file thì hỏi lại | | An toàn cho file gốc |
| **A5. Bản vẽ 2D** | | | |
| Vị trí kích thước tự ghi (mm trên giấy) | Chuỗi đầu cách nhà 10, hai chuỗi cách nhau 8; đoạn ngắn hơn 6 thì chữ dời 4; chỉ tính tường trong dải 600 mm ngoài cùng | Kích thước trên mặt bằng | Khoảng cách quen dùng; quy tắc dự án đổi được |
| Tag, vùng cắt, mặt đứng | Tag chiếm 12 × 6 mm; lề cắt 500 mm; mặt đứng 1:100 | Vị trí tag, vùng nhìn | |
| Số tối đa mỗi lần | 50 view, 500 phần tử ẩn / đổi nét, 100 ghi chú (1 000 chữ), 100 cao độ, 200 nét / vùng / chi tiết, 100 đỉnh vùng tô | Vượt thì trợ lý chia nhiều lần | |
| Chưa làm được | Tự ghi kích thước chỉ cho tường thẳng ngang / dọc; không xoá mẫu view bằng lệnh riêng (xoá vẫn hỏi) | Trợ lý báo số tường bị bỏ | Không ra số sai |
| **A6. Đánh mã, bảng, đặt lên tờ** | | | |
| "Giống nhau thì chung mã" | Cùng loại, cùng hình khối, cùng cửa / lỗ mở, vật liệu; lệch không quá 1 mm, 0,01 m², 0,001 m³ (đỉnh khối tối thiểu 0,1 mm). Gương là khác | Phần tử nào chung mã. Tường nối / cắt khác nhau thường tách mã | Sai mã nguy hiểm hơn thừa mã |
| Mã đang có | Mặc định giữ; hai cái giống nhau mang hai mã thì để trống phần còn lại và báo | Trợ lý hỏi mã nào đúng | Không ghi đè im lặng |
| **Mới:** thẻ khi ghi đè mã | Luôn hỏi, kể cả dưới 50 phần tử: "AIchatREVIT muốn ghi đè N mã đang có." … "N mã đang có sẽ bị thay bằng mã mới; bản vẽ hay bảng đã in theo mã cũ sẽ không còn khớp. Làm xong vẫn hoàn tác được bằng Ctrl+Z." … "Bạn có đồng ý ghi đè không?" | Thẻ xác nhận. Lệnh đánh số cũ (`renumber_elements`) giữ như trước | Bảng và tag đã in sẽ lệch |
| Số tối đa | 16 view / bảng và 40 ô khung tên mỗi lần, 8 bộ lọc, 6 số lẻ, 100 view đối chiếu, liệt kê 200 mã (10 phần tử mỗi mã) | Vượt thì chia lần | |
| Đặt lên tờ | Lề 20 mm, cách nhau 10 mm; hết chỗ thì không đặt gì cả | Không để tờ dở dang | |
| **A7. Dò va chạm** | | | |
| Ngưỡng | Chồng tới 5 mm coi là chạm (xin đến 100 mm); khoảng hở xin đến 2 000 mm | Cái gì bị báo va chạm | Sai số dựng hình |
| Giới hạn mỗi lần | 5 000 phần tử mỗi nhóm, 200 000 cặp, mỗi lần gọi 20 000 cặp hoặc 90 giây (luôn soát thêm ít nhất 20 giây), 30 kết quả mỗi trang (tối đa 100) | "Chưa soát hết, gõ soát tiếp" | Revit không đứng lâu |
| Xem chỗ va chạm | Revit chọn và phóng tới, chỉ phần tử của file đang mở; phần tử ở file liên kết thì đưa mã và toạ độ. Đã đổi file thì không chọn | | |
| **A8. Lần sửa và xuất bộ** | | | |
| Mây, tên file | Mây cách phần tử 5 mm; tên file `{số tờ} - {tên} - {lần sửa}` | Tên file từng tờ | |
| Số tối đa | 100 tờ, 20 mây, 50 đỉnh, 250 ký tự, 40 layer, 100 lần sửa liệt kê, 20 tờ ngoài danh sách | Vượt thì chia lần | |
| Thẻ phát hành | "AIchatREVIT muốn đánh dấu lần sửa là ĐÃ PHÁT HÀNH." … "Sau khi phát hành sẽ không thêm được mây sửa đổi và không sửa được thông tin lần sửa này; chỉ quay lại được bằng Ctrl+Z ngay sau đó." … "Bạn có đồng ý phát hành không?" | Cửa sổ xác nhận, luôn hỏi | Khó đảo ngược |
| Lần sửa đã phát hành | Không thêm tờ, không thêm mây; không đổi cách đánh số của dự án | Trợ lý báo không làm được | Không đổi hồ sơ đã gửi |
| Tờ giữ chỗ (placeholder) | Báo đúng là tờ giữ chỗ, không xuất được | | Không nhầm với "không có" |
| **A9. Góp ý trên PDF** | | | |
| Giới hạn | 1 000 góp ý, 200 000 ký tự mỗi file, 2 000 ký tự mỗi lời, 500 chữ bị đánh dấu, 200 chữ gần đó (12 từ), 100 tên người, 20 giây | "Chưa đọc hết góp ý" | Chặn file hỏng cố ý |
| Số tờ, bản sao lưu | Số tờ chỉ lấy khi có nhãn rõ trên khung tên; `ten.0001.rvt` không liệt kê khi có `ten.rvt` cạnh | Có thể để trống số tờ | Không đoán |
| Chữ mới | "Góp ý trên PDF (n mục)", "Trang n, tờ X", tên loại, vị trí, "trạng thái: …", "Lời:", "Chữ bị đánh dấu:", "Chữ gần đó trên bản vẽ:", "Trả lời" | Trong câu trả lời | |
| **Gói lệnh và đổi file** | | | |
| Khi nào có lệnh shop | Khi file đang mở thuộc một dự án | Ngoài dự án: như bản trước | Không thêm bước |
| Nạp lệnh theo nhu cầu | Vẫn tắt | | Cậu chưa thử |
| Lưu / Lưu thành lúc lệnh đang chờ | Lệnh thường vẫn chạy; lệnh shop bị từ chối, nhờ gửi lại | | Việc vào dự án của file có thể đổi |
| Đổi file lúc lệnh chờ | Không ghi gì; trợ lý hỏi làm ở file nào | | Không ghi nhầm file |
| **Mới:** nút "Cho tôi xem" sau khi đổi file | "Bạn đang xem file khác nên mình chưa chọn gì. Thẻ vẫn chờ bạn." | Dưới thẻ xác nhận | Phần tử ở file khác trùng mã số |
| **Tên lệnh mới trên dòng trạng thái** | "Cài đặt view", "Mẫu view", "Ẩn hiện trong view", "Ghi chú chữ", "Ghi cao độ", "Vẽ nét chi tiết", "Tự ghi kích thước mặt bằng", "Đánh số theo quy tắc", "Đối chiếu mã bản vẽ và bảng", "Lập bảng khối lượng", "Đặt lên tờ", "Dò va chạm", "Lần sửa và mây sửa đổi", "Xem các lần sửa", "Xuất bộ bản vẽ" | Trong khung chat và thẻ | |
| **B1. Danh sách tờ, sổ trình duyệt, tự kiểm** | | | |
| Duyệt danh sách tờ và sổ | Thẻ Đồng ý / Không liệt kê đủ từng dòng; muốn sửa thì bấm Không rồi nói | Thẻ "AIchatREVIT muốn ghi vào sổ của dự án: …" kèm "Đây là dữ liệu dự án lưu trên máy này (không đổi mô hình Revit, Ctrl+Z không hoàn tác được)…" | Không thêm bảng mới trong khung chat |
| Trạng thái, kết quả | Tờ: chưa vẽ, đang vẽ, xong. Lần trình: đang chờ, duyệt, duyệt có góp ý, trả lại | Trong thẻ và file Excel | Theo kế hoạch |
| Số tối đa | 200 tờ (60 mỗi lần), 200 lần trình, 500 góp ý mỗi lần trình (60 mỗi lần gọi), 20 ô khung tên, 10 mục thiếu, 100 file, 200 / 500 ký tự, 60 lỗi liệt kê, 10 lần trình và 60 góp ý khi xem, 2 MB mỗi dự án | Vượt thì báo lỗi, không tự xoá lịch sử | Giữ kết quả gọn |
| Tiêu chí tự kiểm | Lấy từ quy tắc dự án, lưu cùng danh sách; không khai thì ghi là "chưa kiểm" | Không tự đặt chuẩn | Theo kế hoạch |
| Lưu ở đâu | `%AppData%\AIchatREVIT\projects\shop\`, không ghi vào thư mục dự án; xuất Excel khi cần | Bản add-in cũ vẫn mở dự án như cũ | Một bản, khỏi lệch |
| Tên lệnh | "Danh sách tờ", "Sổ trình duyệt", "Tự kiểm bản vẽ shop", "Xuất sổ trình duyệt" | Dòng trạng thái | |
| **Mới:** file đã trình | Chỉ giữ tên file; không thấy trong thư mục xuất của dự án thì ghi "(chưa thấy file trong thư mục xuất)" trên thẻ, "(chưa thấy file)" trong Excel. Vẫn ghi vào sổ | Trên thẻ và Excel | Trợ lý đưa tên, add-in không coi là đã xuất khi không thấy; khách có thể đổi tên file |
| **Mới:** sổ bị hỏng | Thẻ thêm dòng đầu "CHÚ Ý: file sổ của dự án bị hỏng hoặc mất, đang dựa trên bản đọc được gần nhất (có thể thiếu lần ghi cuối)."; bản hỏng giữ ở `.hong`, `.hong2`… | Thẻ xác nhận | Không kẹt, không đè bản nào |
