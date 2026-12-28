# Bàn giao: test tổng thể phần lõi vẽ shop (A1–A9, B1, B2, đổi file, sửa nhỏ)

Nhánh `rvt/ve-shop-tong` (từ `rvt/ve-shop-b1`, đã gộp `rvt/ve-shop` @ `fa8f554`). So với bản thử 26.12.6 (`85fb5bf`). **Chưa chạy trên Revit thật,
Claude Code thật.** CI Windows xanh ở `8d720a2` (mục cuối).

## Đối chiếu "Xong khi" của kế hoạch

"Giả" = chỉ chứng minh trên Revit giả / Claude giả / file do test tự tạo.

| Việc | Xong khi | Tình trạng |
| --- | --- | --- |
| 1. Thử 26.12.6 | đạt trên dự án thật, mở lại không mất | Theo lời chủ dự án trên Revit 2024; đời khác chưa |
| 2. Skill khung | hai dự án hai chuẩn, không sửa skill | Giả (`VeShopA2Tests`, kịch bản tổng). Trợ lý thật có làm theo skill hay không: chưa kiểm được |
| 3. Đọc DWG | khớp bản đối chiếu AutoCAD; ghi nguồn; chỗ không đọc được có báo | Ghi nguồn, báo lỗi, không đổi file gốc: đạt trên file tự tạo. **Khớp AutoCAD: chưa kiểm được** (chưa có DWG thật) |
| 4. Danh mục loại mở | thêm loại không sửa lệnh lõi; lệnh cũ như trước | Đạt trên Revit giả (so với 26.12.6 bên dưới) |
| 5. Bản vẽ 2D | một tờ mẫu đủ, in không chỉnh tay | Giả (`SampleSheetTests`). **In ra: chưa kiểm được** |
| 6. Đánh mã, bảng | mã khớp bảng, số khớp đếm tay | Giả |
| 7. Va chạm | tìm đủ lỗi cài sẵn, vị trí, mã | Giả (hình học giả; khối thật của Revit chưa thử) |
| 8. Bộ bản vẽ, lần sửa | xuất đủ, góp ý thì tăng đúng tờ | Giả |
| 9. Chỗ cắm gói | cắm gói giả rồi gỡ | Đạt (`ToolPackTests`); nạp theo nhu cầu chưa thử thật |
| 10. Sổ trình duyệt | khớp các lần trình | Giả |
| 11. Tự kiểm | tìm đủ lỗi cài sẵn; nói mục phải xem bằng mắt | Giả |
| 12. Đọc file Revit | khớp mở tay; gốc không đổi; bốn đời | Gốc không đổi và thông báo: giả (Revit mở ngầm giả). **Khớp mở tay, bốn đời: chưa kiểm được** (bốn đời mới chỉ build) |
| 13. Góp ý PDF | đủ ghi chú, đúng trang | Đạt trên PDF tự tạo; PDF thật của tư vấn chưa có |
| Chung | hai bộ chuẩn; dự án cũ mở còn đủ | Giả; kho dự án / quy tắc / lịch sử không đổi mã nên đọc được hai chiều |
| Chung | danh sách thử tay, chủ dự án đã thử trên 2024 | Có `docs/ve-shop/thu-tay.md`; **chưa thử** |

## Đã kiểm thêm

- `Gop/VeShopTongTests.cs`: khung chat → Claude giả → MCP HTTP thật, hai file cùng mở, hai dự án, mỗi thư mục có Word, Excel, PDF góp ý, DWG, DXF, RVT giả,
  đủ tám bước ra bộ tờ, xuất, góp ý, lần sửa; sổ không lẫn. Mọi lệnh ghi của gói: đổi file lúc chờ / lúc thẻ mở / tài liệu chỉ đọc thì không ghi gì.
  `run_steps` với ghi đè mã vẫn hỏi.
- Cổng so với 26.12.6 bằng dữ liệu: chạy mọi mẫu lệnh ghi cũ ở hai cây mã, bốn trạng thái (đồng ý / từ chối, đầu lượt / sau 50+ phần tử): kết quả, câu hỏi,
  Transaction giống hệt, trừ tên family ngẫu nhiên và trường mới `untagged_left` của `tag_elements`. Phần mã mới của cổng chỉ thêm lý do hỏi.
- Lệnh đọc: khác duy nhất là loại phần tử nhận thêm và câu lỗi loại lạ.
- Người không dùng dự án: ngoài câu dặn tạo dự án, mô tả / tham số của `create_views`, `create_dimensions`, `tag_elements`, `renumber_elements`,
  `list_elements`, `find_elements`, `create_schedule` cũng rộng hơn (nâng cấp A1, A5, A6). Không bớt lệnh hay tham số.
- Bộ cài (`check-package.ps1`, bốn đời): 227 file, đạt; `.exe` chỉ có `pdf\…PdfReader.exe` và `cad\…CadReader.exe`; giấy phép ACadSharp, PdfPig đi cùng.
  Revit 2024: 9,47 MB → 12,12 MB (+2,65 MB mỗi đời, riêng `cad\` 1,9 MB). Tiến trình Revit chỉ nạp DLL `AIchatREVIT.*`. Dung lượng file cài sau nén: chưa đo.
- Đã thêm `projects\projects.json`, `projects\shop\` vào thử cài đè / gỡ của `test-installer.ps1` (chưa chạy: cần Windows).
- Windows / net48: clone CRLF chạy đủ test xanh; chạy đủ với văn hoá `vi-VN` không lỗi (chỉ một test tạm của mình đỏ, đã bỏ); test biên dịch ba nền.
  Đọc mã không thấy lỗi đường dẫn, mã hoá, symlink; thời gian, khoá file, net48 thật chỉ CI mới chứng minh.
- Không file `.rvt` / `.dwg` / khoá / email trong commit mới; không test nào bị tắt. Một test CI cũ được thay bằng test khác ở commit `2284e20` (việc CI ba máy, không thuộc vẽ shop).

## Đã sửa

`docs/tong-quan.md` có ba dòng B2 (do gộp): giữ một. `test-installer.ps1` thiếu `projects\shop\`. Số ký tự trong `cho-duyet.md`. Không thấy lỗi mã trong `src/`.

## Còn lại, ghi nhận

- Ba commit `02042b0`, `de9693f`, `62dc6c4` có dòng thừa `Claude-Session:` ở lời commit (trái quy tắc dự án); không viết lại lịch sử.
- Trần chữ còn khoảng 800 ký tự ở cả hai trần: thêm lệnh là phải gọn mô tả.
- Đổi file sau khi gửi tin, trước khi trợ lý gọi lệnh: chưa chặn (chờ chủ dự án, `cho-duyet.md` điểm 1).

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | Kịch bản tổng dùng hộp xác nhận giả thay thẻ thật | đường thẻ thật đã có `SwitchedFileHttpTests` |
| 2 | `test-installer.ps1` kiểm cả `projects.json` cùng `shop\` | cùng loại dữ liệu khách, rẻ |

## CI Windows

- Lần 1, `51532738748` trên `a80976d`: build, bộ cài, thử cài, net8.0, net10.0 xanh; net48 đỏ đúng một bài (hai ca)
  `ProjectCadTests.OldDxfInTheVietnameseCodePage_ReadsWithItsAccents`. Gốc: **lỗi của bài test**, không phải của bộ đọc DXF.
  `Assert.DoesNotContain(string, string)` so theo ngôn ngữ máy; .NET Framework coi `U+FFFD` là rỗng nên luôn "tìm thấy" ở vị trí 0,
  trong khi các dòng kiểm chữ Việt ngay trên đều đạt. Sửa: so `Ordinal`. Đã rà mã mới trong `src/`: không chỗ nào so chuỗi theo ngôn
  ngữ máy. Kèm sửa cảnh báo biên dịch ở `CodeRules.cs`, `VeShopTongTests.cs`.
- Lần 2, `51535943696` trên `8d720a2`: **xanh toàn bộ** (16 phút): bốn đời Revit, bộ cài, thử cài đè và gỡ (có `projects\shop\`), test net48 6 072,
  net8.0 6 072, net10.0 6 073 (kể cả 3 bài nhóm chập chờn). Bộ cài 4,7 MB. Bản tên đầy đủ do job `publish` lưu.
