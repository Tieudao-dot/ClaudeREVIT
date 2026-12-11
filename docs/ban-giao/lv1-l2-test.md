# Bàn giao: bước test LV1-L2 ("thông minh")

Nhánh `rvt/lv1-l2-thong-minh-test`, tách từ `b7c5e24` (đầu nhánh `rvt/lv1-l2-thong-minh`: mã `7abb28c` + `f133e86`; gốc `07b89d0`). Soạn 11/12/2026 bởi agent chưa viết phần nào của luồng L2.
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, cấm `claude -p`).

## Kết luận

**ĐẠT phần local, chờ CI.** Build bốn đời 0 lỗi 0 cảnh báo; 3 723 / 3 723 test (net10.0); biên dịch ba nền 0 lỗi; "lệnh cũ chạy y như cũ" đúng; 18 / 18 lỗi cấy bị bắt. Tìm 1 lỗi mức nhẹ-vừa, đã sửa. CI GitHub Actions: tài khoản đang ngừng nhận job (thanh toán), xem mục "CI".

## Đã kiểm gì

1. Đọc bàn giao L2, kế hoạch, bàn giao test L1, toàn bộ mã đổi của `git diff 07b89d0..b7c5e24` (hình học bố cục, bốn lệnh mới, ba lệnh nâng cấp, ba việc sửa từ test L1).
2. **Lệnh cũ chạy y như cũ** (đo): cùng một bộ lời gọi cũ (tường, cửa với `offset_mm`, `sill_height_mm`, tường không tồn tại, vượt đầu tường, sai loại, thiếu / âm `offset_mm`, tham số lạ, cửa sổ, `create_rooms` bằng điểm hai lần và trùng, `list_rooms` có và không phân trang, `list_levels`, `get_model_info`, sàn, dầm, cầu thang, xoá, dời) chạy trên hai bản (`07b89d0` giải nén ra thư mục tạm, và nhánh này), so chữ trả về và `FakeRevit.Fingerprint()`. Kết quả: không lệnh nào đổi hành vi. Chỉ khác ở (a) thêm `facing` / `hand` vào kết quả cửa và khoá phụ `lv1l2.*` của Revit giả; (b) ba câu lỗi đổi chữ vì tham số thành tuỳ chọn (`offset_mm` thiếu → "give exactly one of offset_mm or at_point"; tham số lạ liệt kê thêm tên mới; `create_rooms` thiếu `rooms` → "give exactly one of rooms or auto"). Chương trình dò tạm, không commit.
3. **Số Z / `ProjectElevation`:** đối chiếu RevitAPI.xml: `Level.ProjectElevation` là cao độ so gốc dự án bất kể Elevation Base; `Level.Elevation` đo từ Elevation Base. Tường, sàn, trần, dầm, hộp cắt 3D dùng đúng số hình học. `create_level` ghi `Level.Elevation`, `list_levels` hiện `Elevation` (giống Properties) và thêm `project_elevation_mm` khi lệch: nhất quán khi mọi tầng cùng Elevation Base. Khi hai loại tầng có Elevation Base khác nhau thì hiệu `Elevation` không phải chiều cao thật: lỗi 1 bên dưới (đã sửa cho trần). Chỗ khác dùng hiệu `Elevation` (chiều cao tường mặc định lên tầng trên ở `DrawTools.ResolveExtent`, kiểm "tầng đỉnh phải cao hơn" của cầu thang / lỗ mở, `height_to_next_mm`): thuộc luồng L1 / cũ, không đổi, ghi ở "Còn lại".
4. **Kế hoạch tạo mới (Q2b):** `create_room_layout` / `create_rooms auto` khai kế hoạch do mã dựng; cổng so số phần tử thật (đếm trước / sau trong Transaction) với kế hoạch, thật nhiều hơn thì hoàn tác cả lệnh (`PlanOvershootAllowed = 0`); không tham số nào nhận hay tắt kế hoạch; một lệnh một `Write`. Lệnh không sửa hay xoá phần tử có sẵn (chỉ `CreateWall` / `CreateFloor` / `NewRoom`; Revit tự nối đầu tường mới với tường cũ ở bên trong `Wall.Create`, như `create_walls`). Phòng mới trùng vùng đã có phòng thì phía Revit thật báo lỗi và hoàn tác (`Nc1CreateRoom`). Khai kế hoạch dựa trên **hiệu số lượng phần tử trước / sau**, không đếm theo id mới: lệnh này không xoá gì nên hai cách như nhau (ghi chú).
5. `cut_floor_above` tính là sửa (cộng cận trên số sàn tầng đỉnh vào số khai và `ElementIds` để kiểm workshared), không nằm trong kế hoạch tạo mới; test cũ và mới đủ.
6. Trần chữ đo lại (net10.0): nạp hết **104 282 / 110 000** (còn 5 718); công tắc bật tổng 96 344; nạp sẵn **15 990 / 24 000**; lời dặn 1 555 / 4 096; mô tả lệnh mỗi cái ≤ 4 096 (test giữ). Khớp số thread làm báo. Lệnh mới đều có trong `OnDemandTools.Instructions` (test giữ).
7. **Mô tả bị rút gọn** (so 7abb28c → f133e86; lệnh cũ chỉ đổi `place_door_window`, `create_rooms`, `list_rooms`): còn đủ đơn vị mm, ý nghĩa, ràng buộc. Mất nhẹ: `resolve_points` không còn nói "bỏ `level` thì tìm mọi tầng, tên phòng trùng sẽ báo"; `create_rooms auto` không còn nhắc "phòng mang tên mặc định của Revit, đổi tên bằng set_parameter"; `create_ceiling` bỏ câu "trần treo dưới tầng trên". Không ảnh hưởng dùng đúng.
8. **Test cũ bị sửa** (`git diff` từng file): `MGopBTests` (chặt hơn: M4, M5 ngay trước nhóm LV1 và sau chúng chỉ có nhóm LV1; trừ số lệnh ghi LV1 đúng), `Lv1L1NghiemThuTests` (số khai 2 → 3 đúng thiết kế khoét sàn, vẫn so đúng số), `ToolListSnapshotTests` (thêm `place_door_window` vào danh sách nâng cấp, kiểm tương thích ngược như các lệnh khác), `ToolProgressTests`, `SchemaSamples*` (thêm khoá mới), `FakeRevit*` (hạ tầng giả, không phải assert). Không assert nào bị xoá mà không có thay thế tương đương hoặc mạnh hơn.
9. Quy tắc tĩnh (xanh): mọi lệnh ghi qua `ToolContext.Write`, có mẫu `WriteToolSamples`, không tham số confirm / force / skip, xoá chỉ qua `delete_elements`, đơn vị chỉ qua `RevitUnitConverter`, Transaction chỉ ở `RevitTransactions.cs`, `#if` chỉ ở `RevitCompat*.cs`.
10. **Test chập chờn `M2AttackTests.Seconds_Count…`:** test dùng đồng hồ thật (đo giây), không phụ thuộc mã L2; không đỏ trong 2 lần chạy đầy đủ của bước này (net10.0). Không sửa (nằm ngoài phạm vi; đã biết là chập chờn theo giờ máy CI).

## Lỗi tìm được

| # | Mức | Lỗi (lời thường) | Sửa |
| --- | --- | --- | --- |
| 1 | nhẹ-vừa | `create_ceiling` tính chiều cao tầng (để đặt trần mặc định "cao tầng − 500" và để từ chối trần cao quá tầng trên) bằng hiệu `Level.Elevation`. Khi hai tầng thuộc hai loại tầng có "Elevation Base" khác nhau (một đo từ Project Base Point, một từ Survey Point), hiệu đó khác chiều cao thật. Ví dụ: tầng 1 Elevation 0 / hình học 0; tầng 2 Elevation 4 000 / hình học 5 500: trần mặc định ra 3 500 (đúng phải 5 000), và trần xin 4 800 bị từ chối oan "reaches the level above". Số `z_mm` trả về đã đúng (dùng ProjectElevation) nên chỉ lệch ở mặc định và kiểm. | `CeilingTools.Height` dùng hiệu `ProjectElevation`. Test `Ceiling_DefaultHeight_UsesTheGeometricStoreyHeight_WhenElevationBasesDiffer` (cấy lại lỗi: chỉ test này bắt) |

Không có lỗi nặng. Không có lỗi trong hình học bố cục (phòng chồng / lồng nhau, dung sai 4,9 / 5,0 / 5,1 mm cho cả `axis` và `clear`, hai phòng chạm góc, số NaN / vô cực / 1e999 / 1e12 / âm / 0, 60 phòng) và bộ chọn tường (đã có test sẵn và test thêm).

## Còn lại / rủi ro (chỉ Revit thật mới rõ)

| Mức | Nội dung |
| --- | --- |
| thấp | Hiệu `Level.Elevation` vẫn dùng ở chỗ L1 / cũ (chiều cao tường lên tầng trên, kiểm thứ tự tầng của cầu thang và lỗ mở, `height_to_next_mm`): chỉ lệch khi hai loại tầng khác Elevation Base. Ghi cho luồng điều phối quyết có làm một lượt chung không. |
| thấp | `place_openings_by_room` không đọc bề rộng cửa: cửa rộng hơn đoạn tường chung ngắn, hoặc hai cửa trùng chỗ / trùng cửa có sẵn, vẫn được gửi cho Revit (chỉ giữ tâm cửa cách hai đầu đoạn ≥ 100 mm). Thêm vào checklist L2.8. |
| thấp | `place_door_window` `swing_toward_room` xác định phía bằng trung bình các đỉnh biên phòng: phòng không lồi (chữ L) có thể ra sai phía. Phòng chữ nhật (lệnh dựng thường tạo) đúng. Checklist L2.8. |
| thấp | `resolve_points` `room:…:corner:` là góc của hộp bao biên phòng (phòng không chữ nhật: góc có thể nằm ngoài phòng). Tên lưới có dấu cách, tên phòng có dấu hai chấm không dùng được trong tham chiếu (có lỗi chữ rõ). |
| nhẹ | Cổng đếm kế hoạch theo hiệu số phần tử chứ không theo id mới (lệnh L2 không xoá nên như nhau). |
| chưa kiểm | Nối góc và chữ T của tường dựng bằng `Wall.Create` ở tim, `Room.GetBoundarySegments`, `NewRooms2`, `Ceiling.Create`, `flipFacing` / `flipHand` và chiều mở thật (`DoorSwingsAgainstFacing`), `ProjectElevation` khi Survey Point lệch, phòng tự động, sàn khoét: đều cần Revit thật (checklist L2). |

## Kết quả build và test

- Build add-in bốn đời `-p:RevitVersion=2024|2025|2026|2027`: **0 lỗi, 0 cảnh báo** cả bốn. `dotnet build tests/AIchatREVIT.Tests -p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0): 0 lỗi (cảnh báo xUnit có từ trước).
- Cloud (net10.0): nền `b7c5e24` 3 696 / 3 696; sau bước này **3 723 / 3 723** (thêm 27 test: `Tools/Lv1/LvL2TestTests.cs`). Test thêm: kế hoạch khai bằng số thật trên 25 lưới ngẫu nhiên (số khai = số tạo = số trong kết quả, đúng một thẻ khi quá 50); tạo cạnh tường có sẵn không sửa tường cũ; trùng tên phòng không sửa phòng cũ; dung sai 4,9 / 5,0 / 5,1 mm (`axis` và `clear`); hai phòng chạm góc; phòng lồng nhau; số độc (1e999, NaN, Infinity, 1e12, âm, 0); đúng 60 phòng (kế hoạch ≤ 300 khớp thật); lệnh đọc không mở Transaction và không đổi mô hình; 60 tham chiếu dài nhất vẫn dưới trần kết quả; chiều mở của hai lệnh cửa khớp nhau; `at` xấu; trần khi khác Elevation Base.
- CI: xem dưới.

## Bảng cấy lỗi (18 lỗi, trong bản sao thư mục, phục hồi sau mỗi lỗi; chạy nhóm test L2, nghiệm thu, an toàn, cổng kế hoạch, snapshot)

| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| 1 | bỏ kiểm "tạo nhiều hơn kế hoạch thì hoàn tác" | bắt (4) |
| 2 | kế hoạch khai thiếu một tường | bắt (38) |
| 3 | trần 60 phòng → 61 | bắt (2) |
| 4 | dung sai 5 → 6 mm | bắt (3) |
| 5 | `clear` tính như `axis` | bắt (18) |
| 6 | trần cao tầng − 400 | bắt (6) |
| 7 | trần tính chiều cao tầng bằng `Elevation` | bắt (1, **chỉ test mới**) |
| 8 | `cut_floor_above` không tính vào số khai | bắt (4) |
| 9 | `AddZ` dùng `Elevation` | bắt (3) |
| 10 | đảo chiều `swing_into` | bắt (3) |
| 11 | trần tối thiểu 2 600 → 2 500 | bắt (3) |
| 12 | cửa chừa mép 100 → 50 | bắt (3) |
| 13 | kế hoạch luôn khai sàn | bắt (2) |
| 14 | khoét sàn bỏ danh sách kiểm workshared | bắt (3) |
| 15 | `list_rooms` luôn trả biên | bắt (2) |
| 16 | cho phép vượt kế hoạch thêm 5 phần tử | bắt (4) |
| 17 | `create_rooms auto` khai 1 phòng | bắt (2) |
| 18 | `flip_facing` bị bỏ qua | bắt (2) |

Tổng: cấy 18, bắt 18 (lỗi 7 chỉ bắt được nhờ test mới).

## CI

Chưa có kết quả CI: GitHub Actions của tài khoản đang không nhận job (thanh toán), theo tin điều phối. Đã đẩy nhánh; kiểm một lần sau khi đẩy (ghi dưới), không chạy lại lặp. Khi CI chạy được: cần `Total tests` ở cả ba nền, Node `# pass`, thử cài, ảnh giao diện, và theo dõi test chập chờn đã biết.

Kiểm một lần sau khi đẩy commit mã `5e88fc9`: run `48744255819` kết thúc `failure` với 0 bước chạy; chú thích của job: "The job was not started because recent account payments have failed or your spending limit needs to be increased". Đây là lỗi thanh toán của tài khoản, không phải lỗi mã: **chưa có kết quả CI** (không bấm chạy lại, không lách; không tính vào 3 lượt sửa theo CI). Cần chủ dự án xử lý thanh toán rồi bấm Re-run jobs trên run này.
