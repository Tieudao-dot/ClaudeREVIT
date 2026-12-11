# Bàn giao: đợt LV1, luồng L2 "Thông minh" (create_room_layout, cửa theo phòng, resolve_points, trần)

Nhánh `rvt/lv1-l2-thong-minh`, tách từ commit gộp `07b89d0` (nền LV1-RS đã gộp ba nhánh test AT `f57bea4`, L1 `a294eed`, L3 `3db1fba`; commit gộp chưa lên origin lúc bắt đầu, lấy thẳng từ bản clone của RS). Quy tắc làm việc `origin/rvt/quy-tac-lam-viec` đã nằm trong nền. Soạn 11/12/2026.
**Chưa chạy trên Revit thật, chưa chạy Claude Code thật** (cloud không có Revit, cấm `claude -p`): mọi phần gọi Revit API (`Tools/RevitBackend.Lv1L2.cs`, `RevitWriter.Lv1L2.cs`, chỗ đặt cửa ở `RevitWriter.cs`) chỉ biên dịch được cả bốn đời;
hành vi thật chờ chủ dự án thử theo phần L2 của `docs/checklist-lv1.md`.

## Đã làm

### 1. Lệnh mới (nhóm `lv1-l2-thong-minh`, `Groups/Lv1L2Tools.cs`, chỗ giữ `// lv1-l2:` ở `ToolGroups.cs`)
| Lệnh | Loại | Làm gì |
| --- | --- | --- |
| `create_room_layout` | ghi | Từ danh sách phòng chữ nhật (`name`, `x_mm`, `y_mm`, `w_mm`, `h_mm`) dựng tường (gộp tường chung, dung sai 5 mm; tường ngoài gộp thẳng hàng; loại tường ngoài / trong riêng), tuỳ chọn sàn mỗi phòng và phòng Revit mỗi phòng. `size_basis` `clear` (mặc định: hình chữ nhật là phần trống trong tường, hai phòng chung tường cách nhau đúng một bề dày tường trong) hoặc `axis` (tim tường, hai phòng sát nhau). Tối đa 60 phòng. Một Transaction. |
| `place_openings_by_room` | ghi | Cửa đi / cửa sổ theo quan hệ phòng: `wall` = `between:<phòng>`, `exterior`, `exterior:N/E/S/W`, `side:N/E/S/W`; `at` = `center` / `left:<mm>` / `right:<mm>` (nhìn từ trong phòng); `swing_into`, `sill_height_mm`, `flip_hand`. Đọc biên phòng và tường bao từ Revit. |
| `resolve_points` | đọc | Tham chiếu thành toạ độ mm: `A/1`, `grid:A∩2`, `room:<tên>[:center\|:corner:SW\|SE\|NW\|NE]`, `between:<phòng>:<phòng>`, `wall:<id>:start\|end\|mid`, đuôi `@dx,dy`. Lỗi từng tham chiếu, các tham chiếu khác vẫn giải. |
| `create_ceiling` | ghi | Một trần mỗi phòng (`rooms`) hoặc theo đường bao (`boundary`); `height_mm` mặc định = cao tầng − 500, không dưới 2 600 (tầng cuối không có tầng trên: 2 600); khách khai không dưới 2 000 và phải thấp hơn tầng trên. Dùng `TypeKind.Ceiling` của L1. |

Hình học thuần (không Revit) ở `Tools.Core/Layout/`: `RoomLayoutGeometry` (gộp tường chung theo từng đường, cắt tại mọi đầu mút, gộp các khoảng liền nhau cùng loại; tường ngoài vẽ sao cho nhà nằm bên phải chiều vẽ; lỗi chữ rõ cho
phòng chồng nhau, hai phòng sát nhau không chừa chỗ cho tường, tên trùng, phòng quá nhỏ) và `RoomSideGeometry` (đoạn biên phòng nằm trên tường nào, đoạn chung dài nhất giữa hai phòng, đoạn ngoài theo la bàn, vị trí tâm cửa, giao điểm lưới,
rút gọn đa giác). Test thuộc tính ngẫu nhiên (`Lv1L2GeometryTests`): 300 lưới ngẫu nhiên khớp công thức đóng (số tường, tổng chiều dài), 400 bố cục lưới và cắt đôi (có chữ T) mà mọi cạnh phòng được phủ đúng một lần, không hai tường chồng nhau,
không tường thừa; 300 bố cục `clear` cho đúng kích thước thông thuỷ.

### 2. Lệnh cũ nâng cấp
- **`place_door_window`:** `from` (`start` mặc định / `end` / `center`), `at_point` (thay `offset_mm`), `flip_hand`, `flip_facing`, `swing_toward_room`; `offset_mm` từ bắt buộc thành tuỳ chọn (đúng một trong `offset_mm` / `at_point`); kết quả thêm `facing`, `hand` (véc-tơ đơn vị trên mặt bằng). Phía Revit lật bằng `flipFacing()` / `flipHand()` (cửa không lật được mà phải lật thì lỗi, hoàn tác cả lệnh). Gọi cũ chạy y như cũ (tương thích ngược, `UpgradedByLv1` có thêm tên lệnh này).
- **`list_rooms`:** `with_boundary` thêm `boundary_mm` (mép trong tường, bỏ đỉnh thẳng hàng, tối đa 60 điểm), `wall_ids`, `neighbors` (phòng chung tường); phòng không kín thì ghi chú, không có biên.
- **`create_rooms`:** `auto: true` đặt phòng cho mọi vùng kín chưa có phòng (`NewRooms2`); số phòng đếm trước bằng `PlanTopology` và khai cho cổng như kế hoạch tạo mới; `rooms` không còn bắt buộc (đúng một trong `rooms` / `auto`). Hết vùng thì không ghi gì.

### 3. Kế hoạch tạo mới (Q2b của LV1-AT)
`create_room_layout` và `create_rooms` tự động khai bằng `WriteIntent.ForCreationPlan` do MÃ dựng ("tường N", "sàn N", "phòng N"); không tham số nào nhận kế hoạch. Quá 50 phần tử: một thẻ danh sách trong khung chat, khách đồng ý thì không bị hỏi lại ngưỡng; kế hoạch không bao giờ vượt trần 300 của cổng
(60 phòng tối đa chỉ ra tối đa 228). Sau khi chạy `ToolContext.Write` đối chiếu số phần tử thật với kế hoạch, thật nhiều hơn thì hoàn tác cả lệnh (test: bộ đếm báo thiếu, Revit tạo phòng ma diện tích 0, phòng không kín).
Mỗi lệnh chỉ có đúng một `context.Write(`: `create_rooms` hai chế độ dùng chung một lời gọi (`StaticRulesTests` đếm).

### 4. Việc sửa giao thêm từ bước test L1
- **(a) Khoét sàn của `create_stairs` (`cut_floor_above`) là sửa sàn có sẵn.** Không biết trước sàn nào chồng lên cầu thang, nên đếm cận trên: mọi sàn của tầng đỉnh cộng vào số phần tử khai cho cổng và vào `WriteIntent.ElementIds` (kiểm workshared). Khoét thì quá ngưỡng 50 / cộng dồn trong lượt sẽ hỏi như mọi lệnh sửa; không khoét thì vẫn một cầu thang, không hỏi. Cầu thang không nằm trong "kế hoạch tạo mới" (không phải lệnh gộp). Test `Stairs_CutFloorAbove_*` (3 sàn: khai 1 + 3, kiểm quyền; hơn 50 sàn: hỏi một lần, từ chối thì mô hình không đổi; sàn do người khác giữ thì lệnh khoét bị từ chối còn lệnh không khoét vẫn chạy). Test cũ `Lv1L1NghiemThuTests` cập nhật số khai (2 → 3, có một sàn tầng 2) theo đúng thiết kế mới.
- **(b) Số Z và `ProjectElevation`.** Giữ `LevelInfo.Elevation` là `Level.Elevation` (số Revit hiển thị trong Properties và `list_levels`, so tầng với nhau, `create_level` đặt đúng số đó), thêm `LevelInfo.ProjectElevation` (`Level.ProjectElevation`, hệ toạ độ hình học, cùng hệ với hộp bao `z_min_mm`). Mọi số Z báo cho Claude để so với phần tử đã vẽ dùng `ProjectElevation`: `base_z_mm` / `top_z_mm` (tường, cột), `top_z_mm` (sàn), `start_z_mm` / `end_z_mm` (dầm), `z_mm` (trần), hộp cắt theo tầng của `set_view_3d` (L3). `list_levels` thêm `project_elevation_mm` chỉ khi khác `elevation_mm`. **Lý do không đổi hẳn `GetLevels` sang `ProjectElevation`:** `create_level` ghi `Level.Elevation` và khách đọc số Revit hiển thị, nên nếu đổi thì số `list_levels` lệch với Properties của Revit khi Elevation Base không phải gốc nội bộ. Test có gốc cao độ ≠ 0 (`ZNumbers_UseTheProjectElevation_*`, nghiệm thu `GocCaoDoLech_*`).
- **(c) Khôi phục kiểm thứ tự chặt của `MGopBTests`:** hai nhóm M4, M5 phải là hai nhóm ngay trước các nhóm LV1 và sau chúng chỉ có nhóm LV1 (tính theo `LvCounts`, không viết cứng); số lệnh ghi trừ `LvCounts.Writes` (trước trừ nhầm `lvTools` vì giả định mọi lệnh LV1 là lệnh ghi, sai từ khi L3 có lệnh đọc). `MGopATests` đã chặt sẵn (`registeredDot2` bỏ lệnh LV1 rồi so đúng thứ tự) nên không đổi.

### 5. Trần chữ `tools/list` (net10.0, đo bằng `Lv10NenTests.ThreeBudgets_HoldInBothModes_…`)
| Số đo | Nền (54 lệnh, trước L2) | Sau L2 (58 lệnh gồm 2 lệnh skill) | Trần |
| --- | --- | --- | --- |
| Nạp hết (công tắc TẮT), tổng | 93 830 | **104 282** (+10 452) | 110 000 |
| Công tắc BẬT, tổng | 86 528 | **96 344** (+9 816) | 180 000 |
| Công tắc BẬT, phần nạp sẵn (9 lệnh lõi) | 14 999 | **15 990** (+991) | 24 000 |
| Lời dặn server (bật) | 1 428 | 1 555 | 4 096 |
Ước tính ban đầu "thêm ≤ 9 000" bị vượt khoảng 1 450 (đã rút gọn mô tả một lần, từ +12 208 xuống +10 452; còn lại là khung JSON của sáu lệnh có nhiều tham số). **Chế độ nạp hết còn dư 5 718 ký tự dưới trần 110 000**: các luồng sau (L4…) phải rút gọn hoặc nâng trần, luồng điều phối quyết.
Phần nạp sẵn tăng 991 vì `place_door_window` (lệnh lõi) có thêm tham số.

## Thay đổi file dùng chung (để bước gộp gỡ nếu chồng)
`ToolGroups.cs` (một chỗ giữ `// lv1-l2:` và `Lv1L2Tools.Group,` sau dòng của L3), `Backend.cs` (`LevelInfo.ProjectElevation`; `OpeningRequest` thêm `FlipHand` / `FlipFacing` / `SwingToward`; `CreatedInstance` thêm `Facing` / `Hand`), `PlaceTools.cs`
(`place_door_window`), `Groups/RoomTools.cs` (`list_rooms`, `create_rooms`), `Groups/StairsTools.cs` (khoét sàn), `Groups/BeamTools.cs`, `DrawTools.cs`, `DrawTools.Lv1L1.cs`, `ReadTools.cs`, `Groups/View3DTools.cs` (số Z), `OnDemandTools.cs`
(`Instructions`), `Tools/RevitBackend.cs` (`GetLevels`), `Tools/RevitWriter.cs` (`PlaceOpening` gọi `Lv1L2OrientOpening`). Không sửa `run_steps`, `RevitTransactions`, `ToolContext.Write`, thẻ / cửa sổ của TB.
Test: `FakeRevit.cs` (`PlaceOpening` giả có hướng cửa), `FakeRevit.Nc1.cs` (hàm tìm vùng kín trả được mọi mặt; đỉnh đầu tiên của vùng là đỉnh trái-thấp nhất, để thứ tự biên không đổi khi có tường khác thêm vào), `SchemaSamples.cs` / `SchemaSamples.Nc1.cs`
(khoá mới), `ToolProgressTests.cs` (ba lệnh mới báo tiến độ), `ToolListSnapshotTests.cs`, `MGopBTests.cs`, `Lv1L1NghiemThuTests.cs`.

## Test và build
- Build add-in bốn đời (`-p:RevitVersion=2024` … `2027`): 0 lỗi, 0 cảnh báo. `-p:AllTestFrameworks=true`: 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, cloud): **3 696 đạt / 0 lỗi** (nền 3 630: thêm 66). Test mới: `Tools/Lv1/Lv1L2GeometryTests.cs` (12), `Lv1L2Tests.cs` (lệnh, nâng cấp, Z, khoét sàn), `Lv1L2NghiemThuTests.cs` (3), `Lv1L2StaticTests.cs` (5).
- Nghiệm thu qua đường thật (khung chat + Claude giả + MCP HTTP 127.0.0.1 có Bearer + cổng an toàn có thẻ + nhật ký + Revit giả): nhà phố 5 × 20 m, 14 phòng (thẻ kế hoạch "23 tường, 14 sàn, 14 phòng" đúng một lần) → cửa giữa hai phòng / cửa chính / cửa sổ tường tây → trần ba phòng → `list_rooms` có biên và phòng kề; ba lệnh ghi là ba bước Ctrl+Z, hoàn tác hết thì mô hình y như trước; khách từ chối thẻ thì không dựng gì; gốc cao độ lệch 1 500 / 2 000 mm.
- CI: run `48739268312` trên commit mã `f133e86`: **thành công**, `Total tests: 3696 / Passed: 3696` ở cả ba nền (net48, net8.0, net10.0); Node `# pass 146`, `# fail 0`; `RESULT: all checks passed.` (kiểm gói và thử cài); ảnh giao diện `images=72 blank=0 failed=0`. Run trước `48737571851` (commit `7abb28c`) hỏng một test chạy theo giờ `M2AttackTests.Seconds_CountOnlyTheExport_NotTheTimeTheUserSpendsOnTheQuestion` (chập chờn đã biết, không đụng tới phần L2; không chạy lại vì commit sau đã đẩy và đạt).

## Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy | Đề xuất / lý do |
| --- | --- | --- | --- |
| Tối đa 60 phòng mỗi `create_room_layout` | `ToolLimits.MaxLayoutRooms` | lỗi khi vượt | 60 (kế hoạch mục 7) |
| Dung sai gộp tường chung 5 mm | `ToolLimits.LayoutToleranceMm` | hai mép lệch ≤ 5 mm coi là một | 5 (kế hoạch mục 7, số bên trong) |
| Cạnh phòng nhỏ nhất 500 mm | `MinRoomSideMm` | lỗi "phải ít nhất 500 mm" | chặn nhập nhầm đơn vị |
| Trần: cao = cao tầng − 500 mm, không dưới 2 600 mm | `CeilingBelowStoreyMm`, `MinDefaultCeilingHeightMm` | cao độ trần | 500 / 2 600 (kế hoạch mục 7) |
| Trần khách khai không dưới 2 000 mm | `MinCeilingHeightMm` | lỗi "nghi nhầm đơn vị" | 2 000 |
| Tối đa 60 trần / lệnh, 60 tham chiếu / `resolve_points`, 100 cửa / `place_openings_by_room` | `MaxCeilings`, `MaxResolveRefs`, `MaxRoomOpenings` | lỗi khi vượt | số kỹ thuật |
| Biên phòng trong `list_rooms` tối đa 60 điểm | `MaxRoomBoundaryPoints` | `boundary_truncated` | số kỹ thuật |
| Cửa cách hai đầu đoạn tường chung ít nhất 100 mm | `OpeningEdgeClearanceMm` | lỗi "keep it within 100 mm" khi đặt sát mép | 100 |
| Ngưỡng hỏi lại 50 cộng dồn; kế hoạch tối đa 300 | cổng an toàn | | **giữ nguyên** |

## Quyết định tự chọn
1. **Hai cách hiểu kích thước phòng (`size_basis`), mặc định `clear`** (đúng lời kế hoạch "kích thước thông thuỷ"). `clear` đòi các phòng chung tường cách nhau đúng bề dày tường trong; khe khác thì lỗi nói rõ (gợi ý dùng `axis`). Phần cạnh chỉ chung một phần với phòng khác thì tim đặt theo tường trong và có ghi chú phòng hẹp đi vài mm.
2. **Phòng Revit tạo luôn trong lệnh (`create_rooms` mặc định true)**, vì cửa theo phòng và trần cần phòng; phòng không kín thì hoàn tác cả lệnh (không để lại phòng "Not Enclosed").
3. **Sàn mỗi phòng theo hình chữ nhật tim tường** (hai sàn kề nhau chung đúng một đường, không chồng; phần dưới tường nằm trong sàn).
4. **Tường vẽ theo tim** (`location_line` mặc định), không dựa vào đường định vị theo mép chưa xác minh; hình học mép tính trong lõi.
5. **Cửa theo phòng chỉ nhận cạnh trên tường thẳng**; đoạn biên là đường phân phòng, cột, tường cong bị bỏ; chỗ đặt dựa trên id tường trong biên phòng (`BoundarySegment.ElementId`) và đường định vị của tường (`Nc1DescribeHost`).
6. **Quy ước chiều mở: cánh mở NGƯỢC hướng mặt trước (`FacingOrientation`)**, gom ở MỘT hằng số `DoorSwingsAgainstFacing` (`RevitWriter.Lv1L2.cs`). Chưa xác minh trên Revit thật; ngược thì đổi một chữ, test tĩnh giữ đúng một chỗ định nghĩa.
7. **`from_room` / `to_room` của cửa không trả** (phụ thuộc phase và hiệu lực sau Regenerate, chưa xác minh); thay bằng `between` (tên hai phòng) khi đặt theo phòng và `facing` / `hand`.
8. **`resolve_points`: lưới giao bằng đường thẳng kéo dài** (không kiểm có nằm trong đoạn lưới hay không); lưới cong báo lỗi; hộp bao phòng tính theo mép trong tường.
9. **`create_rooms` tự động đếm bằng `PlanTopology` bỏ vòng ngoài cùng (`Area ≤ 0`) và vòng đã có phòng** (`IsRoomLocated`); đếm lệch thì cổng hoàn tác (tạo nhiều hơn kế hoạch) hoặc khai thừa, không gây hại. Chưa xác minh trên Revit thật.
10. **Không làm `upper_limit` của `create_rooms`** (kế hoạch nhắc, để sau): Revit mặc định giới hạn trên theo tầng.
11. **Thông điệp "Nothing was changed." cho lệnh đọc `resolve_points`** (tái dùng `FindRoom`): chỉ là câu chữ, không đổi hành vi.

## Phần chưa kiểm được ("chưa chạy trên Revit thật, chưa thử Claude Code thật")
- `Room.GetBoundarySegments` (mép trong, có thật là `Finish` và `ElementId` là tường không), `PlanTopology` đếm vùng kín, `NewRooms2`, `Ceiling.Create` (cao độ đặt đường bao, `CEILING_HEIGHTABOVELEVEL_PARAM`), `flipFacing` / `flipHand` và **chiều mở thật**, nối góc và chữ T của tường dựng bằng `Wall.Create` ở tim, phòng Revit tạo ngay sau tường trong cùng Transaction (`NewRoom` tự Regenerate), `ProjectElevation` khi Survey Point lệch.
- Claude có tự chọn `create_room_layout` thay `create_walls` khi có danh sách phòng, và tự gọi `place_openings_by_room`, hay không.
- Đời Revit: build bốn đời đạt, thử tay chưa làm được đời nào.

## Tiến độ
- [x] Mã, test net10.0 (3 696 đạt), build bốn đời 0 cảnh báo, biên dịch net48 / net8.0: commit mã `7abb28c` và `f133e86` đã đẩy lên `origin/rvt/lv1-l2-thong-minh`.
- [x] Tài liệu: bàn giao này, checklist phần "Luồng L2" (`docs/checklist-lv1.md`), `CLAUDE.md`, `README.md`, `docs/tong-quan.md`.
- [x] CI xanh trên `f133e86` (run `48739268312`); các commit sau chỉ sửa tài liệu nên CI bỏ qua.
- [ ] Việc chỉ chủ dự án làm được: thử tay phần L2 trên Revit thật, nhất là chiều mở cửa (L2.2), trần (L2.4), phòng tự động (L2.5), gốc cao độ lệch (L2.6).
