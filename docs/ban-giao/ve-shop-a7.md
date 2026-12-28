# Bàn giao: việc A7, dò va chạm (`check_3d`)

Nhánh `rvt/ve-shop-a7`, tách từ `rvt/ve-shop` @ `0202a40`. **Chưa chạy trên Revit thật, chưa thử với Claude Code thật.**

## Đã làm
- Lệnh chỉ đọc `check_3d` trong gói shop (nhóm `shop-a7-clash`, chỗ giữ `// a7:`), chỉ hiện khi file thuộc một dự án.
- Hai nhóm `a`, `b` (loại theo danh mục A1 hoặc id), nguồn `host` / `links` / `all` / tên file liên kết (mỗi bản đặt là một bộ phần tử riêng, `file.rvt #1`); lọc `level` (khoảng từ tầng đó tới tầng kế), `box`; `tolerance_mm`, `clearance_mm`; trang `limit` / `offset`; đọc tiếp `continue_from`; `show` chọn và phóng tới.
- Hai pha: quét hộp bao (`Clash/ClashGeometry.cs`), rồi giao khối đặc (`BooleanOperationsUtils`), tường kính soát theo tấm và đố, khối liên kết đổi theo `GetTotalTransform`.
- Bỏ và đếm: cùng phần tử, đã nối (Join, đầu tường nối, khối cắt) mà khối không còn giao (còn giao sâu thì vẫn báo, kèm `joined_in_revit`), chủ và phần tử trên nó, thành phần cùng family, chạm trong dung sai, phần tử đã phá dỡ, phương án thiết kế phụ.
- Mỗi va chạm: loại, bề sâu, thể tích giao, điểm, tầng, hai trục gần nhất (trục thẳng của mô hình đang mở), id / loại / tên hai bên, file liên kết; nhóm theo cặp loại; sắp bề sâu giảm dần.
- `verdict`: `clashes_found`, `no_clash_found`, `no_clash_in_this_part`, `nothing_to_check`, `incomplete`. Chưa soát hết (hết giờ, quá số cặp, Revit không giao được, phần tử không hình, liên kết chưa nạp) thì không bao giờ là sạch.
- Skill `ve-shop` bước 7.2 gọi `check_3d`; bỏ `check_3d` khỏi `Planned`.

## File
`Tools.Core/Groups/ClashTools.cs`, `Tools.Core/Clash/ClashGeometry.cs`, `Tools.Core/Backend.VsA7.cs`, `Tools.Core/ToolLimits.VsA7.cs`, `Tools/RevitBackend.VsA7.cs`, `Tools/VsA7ClashSession.cs`; sửa nhỏ `Packs/ToolPacks.cs` (1 dòng), `ToolService.cs` / `ToolContext.cs` (`ElementViewer`), `Addin/McpHost.cs` (1 dòng), `RevitBackend.M1.cs` (hai hàm `private` thành `internal`). Test: `tests/…/Tools/VsA7/`, `Tools/FakeRevit.VsA7.cs`.

## Điều kiện xong
| Điều kiện | Kết quả |
| --- | --- |
| Mô hình cài sẵn lỗi (dầm cắt cửa, cột kết cấu liên kết lệch vào tường): tìm đủ, có vị trí và mã | đạt trên Revit giả (`PlantedErrors_…`; liên kết có tịnh tiến và xoay 90 độ) |
| Mô hình sạch không báo nhầm | đạt trên Revit giả (`CleanModel_…`, đối chiếu vét cạn `RandomModel_…`) |
| Chỉ đọc | không Transaction, không qua `ToolContext.Write` |

## Cách test
`dotnet test tests/AIchatREVIT.Tests -c Release --filter VsA7`. Thử tay: `docs/checklist-ve-shop-a7.md`.

## Quyết định tự chọn
| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Chỗ xem va chạm: tham số `show` dùng `IElementViewer` đang có, không thêm thẻ mới ở khung chat | rẻ, không đụng phần giao diện A5 có thể đang sửa; không ghi mô hình |
| 2 | `show` chỉ chọn được phần tử của mô hình đang mở; phần tử liên kết thì đưa mã và toạ độ | cách chọn bằng id của Revit không chạm phần tử liên kết |
| 3 | Không thêm bước "hỏi dò tiếp" tự động; hết 90 giây thì trả phần đã soát và con trỏ | giữ Revit không đứng lâu; lệnh đọc chạy trên luồng chính |
| 4 | Con trỏ `continue_from` kèm dấu vân tay danh sách cặp; mô hình đổi thì từ chối | tránh bỏ sót khi phần tử thay đổi giữa hai lần |
| 5 | Bề sâu = cạnh nhỏ nhất của hộp bao phần giao, không quá bề rộng nhỏ nhất theo pháp tuyến các mặt phẳng (bản đầu dùng 6V/A, test độc lập bỏ vì ống, máng thành mỏng xuyên qua bị coi là chạm) | lát mỏng nghiêng không bị phóng đại, không bỏ sót thành mỏng |
| 6 | Khoảng hở đo trên lưới tam giác (mặt cong gần đúng) | Revit API không có hàm khoảng cách giữa hai khối |
| 7 | `level` là khoảng không gian từ tầng đó tới tầng kế, không phải thuộc tính tầng của phần tử | dùng được cho cả file liên kết |
| 8 | Không soát liên kết lồng trong liên kết | hiếm, rủi ro thấp; đã ghi |

## Con số / câu chữ chờ chủ dự án duyệt
Tất cả ở `Tools.Core/ToolLimits.VsA7.cs`; tên hiện ở dòng trạng thái "Dò va chạm" ở `ClashTools.cs`.

| Con số | Giá trị | Người dùng thấy gì | Vì sao |
| --- | --- | --- | --- |
| Dung sai chạm mặt | 5 mm | chồng tới 5 mm không bị báo | sai số dựng hình |
| Khoảng hở tối đa được xin | 2 000 mm | | đủ cho hành lang kỹ thuật |
| Phần tử mỗi nhóm | 5 000 | lỗi đòi thu hẹp | giữ Revit phản hồi |
| Cặp tối đa / mỗi lần gọi | 200 000 / 20 000 | lỗi / đọc tiếp | như trên |
| Hạn mỗi lần soát | 90 giây | trả phần đã soát | dưới hạn chờ lệnh 4 phút |
| Va chạm mỗi trang | 30 (tối đa 100) | | dưới trần chữ kết quả |

## Chưa kiểm được / giới hạn
- Toàn bộ phần Revit thật: phép giao với hình khó (Revit có thể ném lỗi, khi đó cặp bị báo không soát được), quan hệ Join / cắt, đầu tường nối, tường kính, liên kết xoay, thời gian trên mô hình lớn, `show` khi view hiện tại không thấy phần tử.
- Trong lúc lệnh soát chạy trên luồng chính, nút Dừng của khung chat có thể không bấm được (như các lệnh hàng loạt khác; giao diện nằm cùng luồng); hạn 90 giây là chốt chặn. Test chỉ chứng minh cờ huỷ dừng đúng và đóng lượt soát.
- Đọc phần tử (trước khi soát từng cặp) không bị ngắt bởi hạn giờ.
- Một phép giao đơn lẻ rất lâu thì không ngắt giữa chừng được.
- Khoảng hở không xét trường hợp một khối nằm trọn trong khối kia không giao (phần giao khối đã bắt trước).
- Phần tử mỏng hơn hoặc bằng dung sai (tấm 5 mm trở xuống) không bao giờ bị báo giao; muốn soát thì đặt `tolerance_mm` nhỏ hơn chiều dày.
- Đổi hình mà hộp bao giữ nguyên giữa hai lượt `continue_from` thì con trỏ không phát hiện.
- Trang sau (`offset`) của một lượt bị cắt vì hết giờ soát lại từ đầu lượt, ranh giới có thể lệch vài cặp; đi tiếp bằng `continue_from` của trang cuối đã đọc.
- Liên kết lật (mirror): `SolidUtils.CreateTransformed` có thể từ chối, khi đó cặp bị báo không soát được.
- Liên kết lồng kiểu Attachment không được soát và kết quả là "incomplete"; "gần trục" chỉ dùng trục thẳng của mô hình đang mở.

## Tiến độ
Xong: mã, Revit giả, test, tài liệu. Build bốn đời 0 lỗi 0 cảnh báo; biên dịch test ba nền 0 lỗi; `test-shards.sh` GREEN, 5820 test (net10.0).
