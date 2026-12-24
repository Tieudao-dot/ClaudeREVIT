# Test độc lập việc A7 (dò va chạm `check_3d`)

Nhánh `rvt/ve-shop-a7-kiem` (từ `rvt/ve-shop-a7` @ `46acb5f` đã gộp `rvt/ve-shop` có A5, commit `22ef4be`). Chưa chạy trên Revit thật.

## Lỗi tìm được và đã sửa
| # | Mức | Lỗi (trước khi sửa) | Sửa |
| --- | --- | --- | --- |
| 1 | cao | Bề sâu lấy `6V/A`: ống, máng thành mỏng xuyên hẳn qua dầm ra khoảng 3 lần bề dày, dưới dung sai thì không báo | bỏ `6V/A`; dùng bề rộng theo pháp tuyến mặt phẳng |
| 2 | cao | Cặp đã Join / nối đầu tường bị bỏ mà không soát khối: hai tường nối đầu nhưng chồng dọc bị che | soát khối; còn giao quá dung sai thì báo, kèm `joined_in_revit` |
| 3 | cao | Workset đang đóng (mô hình hoặc file liên kết): phần tử không đọc được mà vẫn có thể báo "sạch" | `incomplete` và nhắc mở workset |
| 4 | cao | "wall" bỏ tường dựng tại chỗ và DirectShape thuộc Walls (file từ IFC) | `check_3d` soát cả chúng (danh mục và lệnh khác không đổi) |
| 5 | cao | Đọc phần tử quá 90 giây thì mỗi lượt soát 0 cặp, `continue_from` không bao giờ tiến | luôn soát tối thiểu một cặp và 20 giây |
| 6 | vừa | Con trỏ chỉ gồm mã cặp: dời phần tử, đổi dung sai / khoảng hở vẫn đọc tiếp | dấu vân tay gồm hộp bao, dung sai, khoảng hở |
| 7 | vừa | Chỉ soát mô hình đang mở mà có file liên kết: kết quả không nói gì | `linked_files_not_checked` và lời nhắc |
| 8 | vừa | Liên kết lồng (Attachment) không soát mà vẫn "sạch" | `incomplete` |
| 9 | vừa | Hình dạng mesh bị bỏ im | cặp báo không soát đủ |
| 10 | vừa | Tường kính và tấm là tường thường của chính nó bị báo va chạm; tường xếp tầng mẹ soát trùng thành phần | coi là chủ / thành phần; bỏ tường mẹ khi chọn theo loại |
| 11 | thấp | Tên file liên kết lấy `Title` (có thể không đuôi); hộp bao phần tử bỏ qua `Transform` | tên loại liên kết; áp `Transform` |

Lỗi 9, 10, 11 nằm ở lớp Revit: chỉ kiểm được bằng build, không có test trên Revit giả.

## Test thêm
`tests/AIchatREVIT.Tests/Tools/VsA7/ClashAuditTests.cs`: đối chiếu vét cạn viết riêng (liên kết xoay 90·k độ, lật, tịnh tiến; dung sai; khoảng hở; chia lượt `continue_from` và chia trang `offset`, không trùng không sót), cộng test cho lỗi 1–8.
Sửa một dòng test của người viết (`Depth_…`: lát mỏng nay khai `Width`); Revit giả: cặp đã nối thì phần giao rỗng trừ khi test khai vẫn giao.

## Cấy lỗi
Chín trên mười lỗi cấy bị test bắt (phép đổi 2 góc, quét bỏ tay, dung sai gấp đôi, con trỏ không kèm hộp, con trỏ lệch một cặp, bỏ workset, bỏ cặp không soát được, bỏ cặp đã nối, bỏ tường không phải lớp Wall). Lỗi còn lại (bỏ `index > start`) là biến đổi tương đương. Mã phục hồi sau mỗi lỗi.

## Đã xem, không sửa
`show` chỉ chọn phần tử (không Transaction), nằm trong gói nên bị chốt đổi file; mã phần tử liên kết đưa nhầm vào `show` sẽ chọn phần tử cùng mã của mô hình đang mở (mô tả lệnh đã nói chỉ host). `RevitBackend.M1` đổi private sang internal không đổi hành vi. Lớp Revit của A7 không mở Transaction.

## Chưa kiểm được
Toàn bộ phần Revit thật (phép giao, `PlanarWidth`, Join, workset, liên kết lồng / lật, tường xếp tầng). Giới hạn: xem `ve-shop-a7.md`.

## Quyết định tự chọn và con số chờ duyệt
- Cặp đã nối còn giao thì báo (có thể báo thừa với kiểu nối không cắt khối, đã gắn `joined_in_revit`); phép giao của cặp đã nối bị lỗi thì vẫn đếm là đã nối.
- Thời gian soát cặp tối thiểu 20 giây (`ToolLimits.ClashMinPairTime`, `ToolLimits.VsA7.cs`): người dùng không thấy, lượt dò trên mô hình rất lớn có thể lâu hơn 90 giây chừng đó.
