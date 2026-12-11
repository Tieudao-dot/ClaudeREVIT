# Phụ lục kỹ thuật: bộ lệnh vẽ "tối đa"

*11/12/2026. Đi kèm `docs/cai-thien/ke-hoach-lenh-ve.md`. Viết cho người làm kỹ thuật (agent, người rà). Không sửa mã sản phẩm.*

Quy ước:
- **Cỡ:** nhỏ = dưới nửa ngày một agent; vừa = khoảng một ngày; lớn = vài ngày hoặc cần hai lượt agent.
- **Ký tự** = ước lượng phần tăng của `tools/list` (mô tả + schema). Số lệnh cũ đo thật bằng cách dựng `ToolCatalog.CreateAll()` ngoài repo (48 lệnh Revit: 76 095 ký tự; cộng hai lệnh skill: 77 776). Số lệnh mới là **ước lượng** theo lệnh cùng cỡ đã có.
- **R / W / D** = đọc / ghi / ghi có phá huỷ (đi qua hộp hỏi xoá).
- **Đời** = có trong gói tham chiếu của Revit 2024 / 2025 / 2026 / 2027. "Cả bốn" nghĩa là tớ đã thấy chữ ký hàm đó trong cả bốn gói. "Chưa xác minh" = chưa kiểm hoặc không kiểm được bằng gói tham chiếu.

---

## A. Rà từng lệnh đang có (50 lệnh)

Cột "Nâng cấp" ghi tham số thêm / kết quả trả thêm / gợi ý lỗi. "Đủ" = chưa thấy thiếu cho hồ sơ nhà ở.

### A.1 Đọc mô hình

| Lệnh | Hiện làm được | Thiếu | Nâng cấp | Khách thấy | Cỡ | +ký tự |
| --- | --- | --- | --- | --- | --- | --- |
| `get_model_info` | Tên dự án, bản Revit, view đang mở, tầng, đếm tường / sàn / cột / cửa / lưới | Loại view và tầng của view, phần đang chọn, loại chuẩn, đơn vị, thông tin dự án, có khung tên chưa, đếm trần / mái / thang / phòng, số cảnh báo | Trả thêm `view{id,name,kind,level,scale}`, `selection_count`, `default_types`, `has_title_block`, `project_info{id,name,number,address,client,status,issue_date,author}` (từ `Document.ProjectInformation`, có cả bốn đời), đếm thêm. Mô tả: "Call first; use project_info.id with set_parameter to fill the title block" | Ít bị hỏi lại, đặt đúng loại | vừa | +120 |
| `list_levels` | Tầng, cao độ, chiều cao tầng kế | Id view mặt bằng, mặt bằng trần | Trả `plan_view_id`, `ceiling_plan_id` | Không đổi | nhỏ | +40 |
| `list_types` | Loại tường / sàn / cột / cửa / mái / thang / khung tên / view / kích thước / tag / tường kính / đố; bề dày tường, sàn | Không có kind: trần, lan can, móng, tag phòng, chữ, cao độ, vật liệu, mẫu hình, view template, vùng tô; không liệt kê lớp cấu tạo; cửa không có rộng / cao | Thêm 10 kind vào enum; trả `layers[{material,thickness_mm,function}]` (từ `CompoundStructure.GetLayers`), `width_mm`, `height_mm` cho cửa / cửa sổ | Claude thấy "220: tô 15 + gạch 190 + tô 15" | vừa | +160 |
| `get_selection` | Phần đang chọn | Hộp bao | Trả `bbox` | Không đổi | nhỏ | +20 |
| `list_elements` | Tường, sàn, cột, cửa, lưới, tầng, family: id, tên, tầng, vị trí | Thiếu dầm, mái, trần, thang, lan can, phòng, móng; không cho thấy chủ của cửa, hai phòng hai bên cửa, đường định vị tường, loại | Thêm category; `include:["bbox","host","rooms","location_line"]`; tường trả dày, dài, cao, `location_line` | Claude chọn đúng tường mà không đoán | vừa | +200 |
| `list_rooms` | Phòng, diện tích, chu vi, trạng thái | Biên phòng, tường bao quanh, phòng kề | Trả `boundary` (từ `Room.GetBoundarySegments`, `SpatialElementBoundaryOptions` cả bốn đời), `wall_ids`, `neighbors` | Lệnh thông minh dùng được | vừa | +60 |
| `list_views` | View, sheet, bảng; tỷ lệ, sheet chứa view | Không có view template, vùng cắt, mức chi tiết | `include_templates`, thêm `template_id`, `crop_active`, `detail_level`, `discipline` | Không đổi | nhỏ | +80 |
| `find_elements` | Tìm theo loại, tầng, tham số | Thiếu móng, tường kính; không tìm theo vùng / diện tích | Thêm category; trả `area_m2`, `bbox` khi có | Không đổi | nhỏ | +100 |
| `check_model` | Tường hở, trùng, cửa không trên tường, phòng không kín | Tường chồng, sàn thiếu lỗ thang, cửa vượt tường, phòng bất thường, phần tử ngoài tầng, trần / lan can thiếu, mái hở | Thêm checks; mỗi lỗi kèm cách sửa bằng đúng tên lệnh (`fix:"modify_walls kind=extend_to"`) | Lỗi tự bắt trong lượt | vừa | +300 |
| `get_view_image` | Ảnh PNG view (hỏi khách trước) | Không chọn góc 3D, không cắt vùng | `eye`, `target` (tạo view 3D tạm), `crop_mm`; vẫn qua hộp hỏi | Không đổi | vừa | +160 |
| `read_cad_lines` | Đường nét CAD theo lớp | — | **Đủ** | — | — | 0 |
| `find_library_families` | Tìm .rfa trong thư viện Revit | Không tìm theo loại; không có thư mục riêng của add-in | Thêm `category`; thêm `Documents\AIchatREVIT\Mau\` vào chỗ tìm | Tìm được family do cậu làm | nhỏ | +60 |

### A.2 Tầng, lưới

| Lệnh | Hiện làm được | Thiếu | Nâng cấp | Khách thấy | Cỡ | +ký tự |
| --- | --- | --- | --- | --- | --- | --- |
| `create_level` | Tầng theo cao độ, mặt bằng kèm theo | — | **Đủ** (trả `plan_view_id`) | — | — | 0 |
| `create_grids` | Lưới chữ nhật hoặc danh sách đường | Lưới xiên theo mẫu | Nén toạ độ (4.1 của kế hoạch): `[x,y]` | Không đổi | nhỏ | -900 |

### A.3 Dựng mô hình

| Lệnh | Hiện làm được | Thiếu | Nâng cấp | Khách thấy | Cỡ | +ký tự |
| --- | --- | --- | --- | --- | --- | --- |
| `create_walls` | Tường thẳng theo đoạn hoặc đường gấp, cao theo tầng | Chỉ theo tim; không cung; không báo nối góc; không chọn mép; không gắn mái | `location_line` (tim, mép trong, mép ngoài, lõi; qua `WALL_KEY_REF_PARAM`, cả bốn đời), `arc_through` (cung), `joins` trong kết quả (đầu tường nối với tường nào), `top_offset_mm`, `grid_path`; `attach_to` chỉ 2026+ | Nhà đúng kích thước ngoài | vừa | +450 |
| `create_floor` | Một sàn một biên đóng | Không lỗ, không dốc, không lấy biên từ phòng / tường | `holes:[[pts]]` (nhiều `CurveLoop`, cả bốn đời), `slope{arrow_start,arrow_end,deg}` (`Floor.Create` có bản dốc), `boundary_from{room}` hoặc `{walls,side}` | Cầu thang xuyên sàn đúng | vừa | +400 |
| `place_columns` | Cột tại điểm, cao theo tầng | Không theo giao điểm lưới | `at_grids:["A/1","B/2"]` hoặc `grid_range`, `top_offset_mm`, `join_to` | Cột đúng lưới, không cộng trừ | nhỏ | +150 |
| `place_door_window` | Cửa / cửa sổ vào tường theo id và khoảng cách từ đầu tường | Không chiều mở, không tính từ cuối tường, không đặt theo điểm / phòng | `from:"start|end|center"`, `flip_hand`, `flip_facing`, `swing_toward_room`, `at_point{x,y}` (tường gần nhất); trả `hand`, `facing`, `from_room`, `to_room` | Cửa mở đúng chiều | vừa | +350 |
| `place_family_instance` | Family theo tầng tại điểm | Không hướng vào tường, không kiểm va chạm | `face_wall_id`, `check_overlap`; trả `bbox` | Thiết bị quay đúng | nhỏ | +200 |
| `place_hosted_families` | Family gắn tường / sàn / trần | Không theo lưới, không lặp | `repeat{count,spacing_mm}` | Đèn trần theo hàng | nhỏ | +100 |
| `create_beams` | Dầm thẳng giữa hai điểm | Không theo lưới | `between_grids:["A/1","A/4"]` | Dầm đúng trục | nhỏ | +120 |
| `create_roof` | Mái theo biên, dốc, đua | Không kiểu hip / gable / shed; không lan can mái; mái đùn là lệnh riêng | `style:"hip|gable|shed|flat"`, `ridge_along:"x|y"`, `parapet_mm`, `kind:"footprint|extrusion"` (gộp `create_extrusion_roof`) | Mái nhà thông dụng một lệnh | lớn | +500 |
| `create_extrusion_roof` | Mái đùn theo biên dạng | — | **Gộp** vào `create_roof` | — | — | -1 300 |
| `create_stairs` | Một thang thẳng một vế | Không lan can tự động, không khoét sàn trên, không chiếu nghỉ, không số bậc | `kind:"straight|l|u|spiral|sketched"`, `railing_type`, `cut_floor_above:true`, `landing`, `risers`; trả bậc cao / rộng, id lan can | Thang đủ lan can, sàn có lỗ | lớn | +450 |
| `create_spiral_stairs` | Thang xoắn | — | **Gộp** vào `create_stairs` | — | — | -1 200 |
| `create_sketched_stairs` | Thang chữ L / U theo nét | — | **Gộp** vào `create_stairs` | — | — | -1 160 |
| `create_curtain_walls` | Tường kính lưới + đố | Mô tả cụt; không thay ô bằng cửa | Viết lại mô tả; `door_panels:[{col,row,type}]` (thay panel bằng `Element.ChangeTypeId`, có cả bốn đời) | Mặt tiền kính có cửa | vừa | +200 |
| `create_openings` | Lỗ giếng, lỗ sàn / mái / trần, lỗ tường chữ nhật | **Mô tả lỗi:** nói "use place_openings", không có lệnh đó | Sửa thành `place_door_window` | Không đổi | nhỏ | 0 |
| `create_rooms` | Đặt phòng tại điểm | Không tự tạo mọi phòng kín của tầng; không đặt giới hạn trên | `auto:true` (dùng `NewRooms2(Level)`, cả bốn đời), `upper_limit` | Phòng một lần cho cả tầng | nhỏ | +120 |
| `create_room_separation_lines` | Đường phân phòng | — | **Đủ** | — | — | 0 |
| `load_family` | Nạp family từ thư viện | — | **Đủ** | — | — | 0 |

### A.4 Sửa

| Lệnh | Hiện làm được | Thiếu | Nâng cấp | Khách thấy | Cỡ | +ký tự |
| --- | --- | --- | --- | --- | --- | --- |
| `set_parameter` | Đổi tham số **thể hiện** | Không đổi tham số **loại**; không đặt tham số kiểu tầng theo tên | `on:"instance|type"`, nhận tên tầng cho tham số kiểu id | Đổi kích thước cửa theo loại | vừa | +180 |
| `move_elements` | Dời theo vectơ | Không "dời tới" toạ độ | `to{x,y}` cho phần tử điểm | Không đổi | nhỏ | +80 |
| `copy_elements` | Sao chép theo vectơ hoặc sang một tầng | Không nhiều tầng một lần; không xoay vòng | `to_levels:[...]`, `radial{center,angle_deg,count}` (`RadialArray` có cả bốn đời; dùng `ArrayElementsWithoutAssociation`) | "Tầng điển hình" một lệnh | vừa | +180 |
| `delete_elements` | Xoá, luôn hỏi | — | **Đủ** | — | — | 0 |
| `rotate_elements` | Xoay | — | **Đủ** | — | — | 0 |
| `mirror_elements` | Lật đối xứng | — | **Đủ** | — | — | 0 |
| `change_types` | Đổi loại hàng loạt | — | **Đủ** | — | — | 0 |
| `set_parameters_by_filter` | Đổi tham số hàng loạt | — | **Đủ** | — | — | 0 |
| `renumber_elements` | Đánh số lại phòng / cửa | — | **Đủ** | — | — | 0 |

### A.5 Bản vẽ

| Lệnh | Hiện làm được | Thiếu | Nâng cấp | Khách thấy | Cỡ | +ký tự |
| --- | --- | --- | --- | --- | --- | --- |
| `create_views` | Mặt bằng, mặt cắt, 3D đẳng cự | Mặt đứng, mặt bằng trần, callout, phối cảnh, tỷ lệ, cắt vùng nhìn, view template | `kind` thêm `ceiling_plan`, `elevation`, `callout`, `perspective`; `scale`, `crop`, `detail_level`, `template`; hướng 3D `eye`/`target` | Có mặt đứng, in đúng tỷ lệ | lớn | +900 |
| `create_sheets` | Sheet + khung tên + xếp view thành hàng | Không đặt vị trí viewport; không bảng trên sheet; không điền thông tin sheet | `viewports:[{view_id,x_mm,y_mm}]` (`Viewport.SetBoxCenter` cả bốn đời), `schedule_ids` (`ScheduleSheetInstance.Create`), `params`, `revisions` | Sheet đẹp, đủ bảng | vừa | +350 |
| `create_schedule` | Bảng thống kê cơ bản | Không lọc, sắp, tổng, danh mục bản vẽ, vật liệu | `kind:"standard|material_takeoff|sheet_list|view_list|key"`, `filters`, `sort`, `totals`, `place_on_sheet` (`CreateSheetList`, `CreateMaterialTakeoff`, `ScheduleFilter`, `ScheduleSortGroupField`, `ShowGrandTotal`: cả bốn đời) | Danh mục bản vẽ tự lập | vừa | +500 |
| `create_dimensions` | Chuỗi giữa trục hoặc tường song song | Không ô cửa, phòng, góc, bán kính, mặt cắt / mặt đứng | `kind:"openings|room|angle|radial"`; mặt cắt / mặt đứng; radial chỉ 2025+ | Kích thước ô cửa | vừa | +600 |
| `tag_elements` | Tag cửa, cửa sổ, phòng, tường, cột, dầm | Thiếu thang, sàn, trần, nội thất; không hướng chữ | Thêm `categories`, `orientation`; phòng kèm diện tích qua tag type | Tên phòng + diện tích | vừa | +250 |

### A.6 Xuất, skill

| Lệnh | Hiện làm được | Nâng cấp | Cỡ |
| --- | --- | --- | --- |
| `export_sheets`, `export_ifc`, `export_schedules` | PDF / DWG, IFC, Excel vào `Documents\AIchatREVIT\Xuat\…`, không ghi đè | **Đủ.** Chưa đọc kỹ mã xuất để kiểm tên file theo số sheet (chưa xác minh) | — |
| `list_skills`, `read_skill` | Đọc skill | **Đủ** | — |

**Tổng ký tự nâng cấp lệnh cũ:** cộng các cột khoảng +6 700; trừ khi gộp (−3 660) và nén toạ độ (−900 đến −3 000): còn khoảng −300 đến +3 000 ròng cho phần cũ.

---

## B. Đặc tả lệnh mới (36 lệnh)

Cột "Kết quả trả" luôn gồm id và kích thước thật (mm) như các lệnh hiện có. Mọi lệnh ghi đi qua `ToolContext.Write`, có mẫu trong `WriteToolSamples`, một Transaction tên "AIchatREVIT: <tên lệnh>", mô tả tiếng Anh, lỗi trả kèm gợi ý. Mô tả mở đầu "Prefer this over…" ghi ở cột "Làm gì" khi có.

### B.1 Mô hình (7)

| Tên | Làm gì (lời thường) | Tham số chính | Kết quả trả | Loại | Cỡ | Ký tự | Rủi ro |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `create_ceiling` | Làm trần cho phòng hoặc vùng, cao bằng "tầng cộng cao độ trần" | `level`, `ceiling_type`, `boundary` hoặc `room`, `holes`, `height_mm`, `slope` | id, diện tích, cao độ thật | W | vừa | 1 700 | Cần loại trần trong mẫu (`list_types` thêm kind `ceiling`); `Ceiling.Create` cả bốn đời |
| `create_railing` | Lan can theo đường (ban công, mép sân thượng, thang) | `level`, `railing_type`, `path:[[x,y]…]` hoặc `stairs_id`, `side` | id, chiều dài, cao | W | vừa | 1 800 | Đường phải liền mạch (`Railing.IsValidPathForRailing`); thang đã có lan can tự động thì không tạo trùng |
| `create_foundation` | Móng băng dưới tường, móng đơn dưới cột, móng bè | `kind:"strip|isolated|mat"`, `wall_ids`, `points` hoặc `at_grids`, `foundation_type`, `boundary` | id, kích thước | W | lớn | 2 300 | Móng băng: `WallFoundation.Create`; móng đơn: family cần có (kind `footing`); móng bè: `Floor.Create` với loại sàn móng (`FloorType.IsFoundationSlab`): chưa xác minh hình học |
| `create_balcony` | Ban công / lô gia: sàn nhô ra + lan can (+ tường chắn) | `level`, `wall_id`, `from_mm`, `width_mm`, `depth_mm`, `railing_type`, `floor_type` | id sàn, lan can | W | vừa | 2 000 | Dựng bằng `Floor.Create` + `Railing.Create`: nhiều phần tử, một Transaction |
| `create_ramp` | Dốc (xấp xỉ) cho xe / người | `level`, `path`, `width_mm`, `slope_percent`, `railing_type` | id, độ dốc thật | W | vừa | 1 600 | Revit API không có lớp Ramp; dựng bằng sàn dốc; ghi rõ cho khách |
| `create_site` | Nền đất / sân: bề mặt địa hình hoặc nền phẳng | `kind:"toposolid|pad"`, `points:[[x,y,z]]`, `boundary`, `level` | id, diện tích | W | vừa | 2 000 | `Toposolid.Create`, `BuildingPad.Create`: có cả bốn đời; chưa thử trên Revit thật; địa hình 2024 chưa xác minh |
| `create_steps` | Bậc tam cấp / bậc ngoài sân | `level`, `start`, `direction_deg`, `width_mm`, `risers`, `riser_mm`, `tread_mm` | id các tấm bậc | W | nhỏ | 1 400 | Dựng bằng chồng sàn nhỏ (ổn định hơn `StairsEditScope` vốn cần hai tầng); không phải "thang" trong Revit |

### B.2 Lệnh thông minh (8)

| Tên | Làm gì | Tham số chính | Kết quả trả | Loại | Cỡ | Ký tự | Rủi ro |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `create_room_layout` | **Prefer over create_walls** khi có danh sách phòng. Dựng tường từ danh sách phòng chữ nhật, tự gộp tường chung, chia tường ngoài / trong, kích thước thông thủy đúng bằng phòng, tuỳ chọn sàn và đặt phòng | `level`, `rooms:[{name,x_mm,y_mm,w_mm,h_mm}]` (kích thước **trong lòng**), `exterior_type`, `interior_type`, `floors:true/false`, `create_rooms:true/false`, `grid_align` | các tường (id, cạnh, phòng kề), phòng, sàn, diện tích, danh sách cạnh `between` (để đặt cửa) | W | lớn | 3 600 | Hình học thuần (gộp cạnh, bù nửa bề dày) đặt ở `Tools.Core` test ngẫu nhiên không cần Revit; nối góc / chữ T trên Revit thật chưa xác minh; thường vượt 50 phần tử (Q2) |
| `place_openings_by_room` | Đặt cửa / cửa sổ theo quan hệ: giữa A và B, trên tường ngoài của A, hướng bắc / nam, ở giữa hoặc cách góc, mở vào phòng nào | `items:[{kind,type,room,wall:"between:B|exterior|side:N",at:"center|corner:mm",swing_into}]` | id, vị trí, chiều mở | W | lớn | 2 600 | Dùng `Room.GetBoundarySegments`, `FamilyInstance.FromRoom/ToRoom`, `flipHand`, `FlipFromToRoom` (cả bốn đời); chiều mở thật chưa xác minh; cần phòng đã đặt |
| `place_in_room` | Đặt nội thất / thiết bị theo vị trí tương đối trong phòng (góc, sát tường, giữa), quay mặt vào tường / tâm | `room`, `items:[{family_type,anchor:"corner:SW|wall:N|center",dx_mm,dy_mm,face:"wall|center|room:X"}]` | id, vị trí thật | W | lớn | 2 400 | Phụ thuộc family đã nạp; không có "bộ" dựng sẵn trong mã (bộ do skill diễn tả bằng chữ) |
| `resolve_points` | Đổi "A/1", "giữa tường W", "góc phòng R" thành toạ độ mm để Claude dùng cho lệnh khác | `refs:["A/1","grid:A∩2","room:Bedroom1:corner:SW","wall:123:end"]` | danh sách toạ độ | R | nhỏ | 1 200 | Giao điểm lưới tính ở `Tools.Core`; lưới xiên cần kiểm |
| `align_elements` | Căn mặt tường / cột / cửa theo tường hoặc trục chuẩn | `ids`, `to:{wall_id,face}` hoặc `to_grid`, `side` | vị trí mới | W | vừa | 1 300 | Revit API không có hàm căn gióng; làm bằng `ElementTransformUtils.MoveElement` (cả bốn đời) |
| `modify_walls` | Kéo dài / cắt tường tới một tường khác hoặc điểm; tách tường; đổi đường định vị; lật | `ids`, `kind:"extend_to|trim_to|split|set_location_line|flip|offset"`, `to`, `at` | id mới / cũ | W | lớn | 2 300 | Sửa `LocationCurve.Curve` (cả bốn đời); tách = tạo hai tường + xoá (đổi id, mất cửa nếu có); nối góc chưa xác minh |
| `modify_openings` | Lật chiều mở, dời, đổi tường chủ, đổi loại cho cửa / cửa sổ có sẵn | `ids`, `flip_hand`, `flip_facing`, `wall_id`, `offset_mm`, `type` | id mới nếu đổi tường | W | vừa | 1 700 | Đổi tường chủ = tạo lại + xoá (đổi id, và `delete` là phá huỷ nhỏ: qua cổng) |
| `join_elements` | Nối / tách / đổi thứ tự cắt giữa tường, sàn, dầm, cột | `pairs:[[a,b]]`, `action:"join|unjoin|switch"` | kết quả từng cặp | W | nhỏ | 1 000 | `JoinGeometryUtils` cả bốn đời |

### B.3 Sửa (4)

| Tên | Làm gì | Tham số chính | Trả | Loại | Cỡ | Ký tự | Rủi ro |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `replace_boundary` | Đổi biên dạng sàn / trần / mái bằng cách tạo lại theo biên mới (giữ loại, tầng, độ lệch) | `id`, `boundary`, `holes` | id mới, id cũ đã xoá | D | vừa | 1 500 | Xoá phần tử cũ (qua hộp hỏi xoá); đổi id; sửa trực tiếp bản phác thảo (`SketchEditScope`) để bản sau |
| `set_level` | Đổi tầng gốc / tầng trên của tường, cột; đổi tầng của phần tử gắn tầng | `ids`, `base_level`, `top_level`, `offset_mm` | trước / sau | W | nhỏ | 1 100 | Đổi hình học hàng loạt (đếm vào ngưỡng) |
| `pin_elements` | Ghim / bỏ ghim phần tử | `ids`, `pinned` | số đổi | W | nhỏ | 700 | `Element.Pinned` cả bốn đời; ghim không đổi hình học |
| `manage_groups` | Nhóm phần tử, đặt lại nhóm ở chỗ khác, rã nhóm | `action:"create|place|ungroup"`, `ids`, `name`, `at` | id nhóm | W | vừa | 1 500 | `NewGroup`, `PlaceGroup`, `UngroupMembers` cả bốn đời |

### B.4 Bản vẽ (9)

| Tên | Làm gì | Tham số chính | Trả | Loại | Cỡ | Ký tự | Rủi ro |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `set_view_settings` | Tỷ lệ, vùng cắt nhìn, mức chi tiết, kiểu hiển thị, phạm vi nhìn của mặt bằng, hộp cắt 3D | `view`, `scale`, `crop{min,max}`, `detail_level`, `display_style`, `view_range{cut,top,bottom,depth}`, `section_box` | giá trị thật | W | vừa | 2 600 | Cả bốn đời; đổi tỷ lệ làm đổi kích thước chữ / kích thước trên giấy |
| `manage_view_templates` | Tạo view template từ view mẫu, gán, liệt kê | `action:"create|apply|list"`, `from_view`, `views`, `name` | id | W | nhỏ | 1 400 | `View.CreateViewTemplate`, `ViewTemplateId` cả bốn đời |
| `set_view_visibility` | Ẩn / hiện nhóm đối tượng, lọc theo tham số, tô màu / nét | `view`, `hide_categories`, `filters:[{name,category,rule,overrides}]` | số đổi | W | vừa | 2 200 | `ParameterFilterElement`, `OverrideGraphicSettings` cả bốn đời; luật chuỗi: chỉ dùng bản không phân biệt hoa thường (bản `caseSensitive` bỏ từ 2026) |
| `create_text_notes` | Ghi chú chữ (có đường dẫn) | `view`, `notes:[{text,x_mm,y_mm,width_mm,leader}]`, `text_type` | id | W | nhỏ | 1 300 | `TextNote.Create`, `AddLeader` cả bốn đời |
| `create_spot_elevations` | Ký hiệu cao độ trên mặt bằng / mặt cắt | `view`, `targets:[{element_id,point}]`, `type` | id, cao độ hiện | W | vừa | 1 500 | `NewSpotElevation` cần `Reference` của mặt: lấy từ `HostObjectUtils` (cả bốn đời); chưa xác minh trên Revit thật; không có spot slope |
| `auto_dimension_plan` | Kích thước tự động cho mặt bằng: tổng ngoài, trục, ô cửa, phòng (bao nhiêu lớp) | `view`, `strings:["overall","grids","openings","rooms"]`, `sides`, `offset_mm` | id các chuỗi, giá trị | W | lớn | 2 300 | Lấy tham chiếu mặt tường (`HostObjectUtils.GetSideFaces`), mép cửa (`FamilyInstance.GetReferences`), trục; chưa xác minh hình học thật; tường nhiều lớp / nối làm thiếu tham chiếu |
| `apply_room_color_scheme` | Tô màu phòng theo tên / công năng, kèm chú giải | `view`, `by:"name|parameter"`, `colors`, `legend_at` | lược đồ, id chú giải | W | vừa | 1 700 | Không tạo lược đồ mới: nhân bản có sẵn (`ColorFillScheme.Duplicate`), cần có sẵn trong mẫu |
| `create_detail_items` | Nét chi tiết, vùng tô hatch, khung (kể cả khung tên giả trên sheet) | `view`, `lines`, `regions:[{boundary,fill_type}]` | id | W | vừa | 2 000 | `NewDetailCurve`, `FilledRegion.Create` cả bốn đời; vẽ trên sheet chưa xác minh |
| `create_revisions` | Tạo revision và đám mây revision, gán cho sheet | `revisions:[{description,date}]`, `clouds`, `sheets` | id | W | nhỏ | 1 300 | `Revision.Create`, `RevisionCloud.Create`, `SetAdditionalRevisionIds` cả bốn đời |

### B.5 Vật liệu và loại (2), kiểm / đo (2), tương tác (3), gộp bước (1)

| Tên | Làm gì | Tham số chính | Trả | Loại | Cỡ | Ký tự | Rủi ro |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `create_material` | Tạo vật liệu đơn giản (tên, màu, độ trong, mẫu hatch có sẵn) | `name`, `color{r,g,b}`, `transparency`, `cut_pattern`, `surface_pattern` | id | W | nhỏ | 1 200 | `Material.Create` (trả `ElementId`), `Color`, `Transparency`, `*PatternId` cả bốn đời; mẫu hatch tra theo tên (`FillPatternElement.GetFillPatternElementByName`) |
| `create_type` | **Giải quyết "loại tường mẫu không hợp nghề"**: nhân bản loại có sẵn, đặt lớp / vật liệu / bề dày; hoặc loại cửa theo kích thước | `kind:"wall|floor|roof|ceiling|door|window|column"`, `name`, `based_on`, `layers:[{material,thickness_mm,function}]`, `width_mm`, `height_mm` | id loại, tổng bề dày | W | lớn | 3 000 | `ElementType.Duplicate`, `CompoundStructure.CreateSimpleCompoundStructure`, `SetCompoundStructure`, `CompoundStructureLayer(width,function,materialId)` cả bốn đời; cửa: nhân bản `FamilySymbol` + đặt tham số rộng / cao (tên tham số tuỳ family); tên có tiền tố rõ nguồn gốc |
| `measure_elements` | Khoảng cách, diện tích, chiều dài giữa phần tử / điểm | `a`, `b`, `what:"distance|area|length"` | số đo mm / m² | R | nhỏ | 1 300 | Đọc hộp bao / đường định vị |
| `summarize_model` | Tóm tắt mô hình theo tầng: đếm, diện tích, hộp bao tổng, phòng, khác biệt so với đề (kích thước đề bài nhập) | `level`, `expect{width_mm,depth_mm,rooms}` | bảng tóm tắt, cảnh báo lệch | R | vừa | 900 | Chỉ đọc |
| `ask_user` | Hỏi khách, hiện nút trả lời nhanh | `question`, `options:[2..5]` | lựa chọn của khách | R | vừa | 1 000 | Chờ khách quá hạn → "chưa có trả lời"; cần khung chat nhận nút (UX-6) |
| `focus_elements` | Chọn và phóng to tới phần tử trong Revit | `ids`, `select`, `zoom` | số phần tử | R* | nhỏ | 800 | `UIDocument.Selection.SetElementIds`, `ShowElements`, `UIView.ZoomAndCenterRectangle` cả bốn đời; đổi giao diện chứ không đổi mô hình: khai riêng, không qua Transaction; chưa có đường UI trong backend (cần `UIDocument` từ `ExternalEvent`) |
| `open_view` | Mở view cho khách xem | `view` | tên view | R* | nhỏ | 600 | `UIDocument.RequestViewChange` / `ActiveView` cả bốn đời; xem như `focus_elements` |
| `run_steps` | Chạy nhiều lệnh một lượt, **một `TransactionGroup` + `Assimilate`**, một bước Ctrl+Z; lỗi thì huỷ cả nhóm | `steps:[{tool,args,as}]`, `$ref` kiểu `"$s1.walls[0].id"` | kết quả từng bước | W / D nếu bước có xoá | lớn | 2 000 | Mỗi bước vẫn qua `ToolContext.Write` (cần phần mở rộng cho phép nhiều lần ghi trong một nhóm), cổng an toàn cộng dồn, xem trước ("Sẽ làm" từng bước); bước xoá vẫn hỏi; không cho `run_steps` lồng `run_steps`; trần 40 bước; hạn riêng |

**Tổng ký tự lệnh mới ước lượng:** B.1 12 800 + B.2 16 100 + B.3 4 800 + B.4 16 300 + B.5 (vật liệu và loại 4 200, kiểm 2 200, tương tác 2 400, gộp bước 2 000) = khoảng **60 800**.

(Còn thêm lệnh MEP ở đợt 5: dự kiến `create_pipes`, `create_ducts`, `create_wires`, `place_mep_fixture`, `create_mep_system`: khoảng 9 000 ký tự, chưa tính trong tổng.)

---

## C. Bảng khả thi Revit API theo đời

Cách kiểm: đọc metadata trong `RevitAPI.dll` / `RevitAPIUI.dll` của bốn gói (`Nice3point.Revit.Api.*` bản 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0) bằng chương trình nháp ngoài repo; "có" = thấy hàm với chữ ký như ghi. Đây là kiểm **chữ ký**, không phải kiểm hành vi.

| Nhu cầu | Lớp / hàm dự định dùng | 2024 | 2025 | 2026 | 2027 | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- |
| Trần | `Ceiling.Create(doc, IList<CurveLoop>, typeId, levelId[, slopeArrow, slope])`; cao độ `CEILING_HEIGHTABOVELEVEL_PARAM` | có | có | có | có | 2026+ thêm `GetCeilingGridLines` (không cần) |
| Sàn có lỗ, dốc | `Floor.Create(doc, IList<CurveLoop>, typeId, levelId[, isStructural, slopeArrow, slope])` | có | có | có | có | Nhiều `CurveLoop` = lỗ (tài liệu: các vòng không được cắt nhau) |
| Sàn dốc bằng điểm | `Floor.GetSlabShapeEditor()` + `DrawPoint` / `AddPoint` | `DrawPoint`, `DrawSplitLine` | cả hai họ hàm | `AddPoint(s)`, `AddSplitLine`, bỏ thuộc tính `Floor.SlabShapeEditor` | như 2026 | Gom `RevitCompat`; đợt 5 |
| Lan can theo đường / thang | `Railing.Create(doc, CurveLoop, railingTypeId, baseLevelId)`; `Railing.Create(doc, stairsOrRampId, typeId, RailingPlacementPosition)`; `Railing.SetPath` | có | có | có | có | Lan can của thang: `Stairs.GetAssociatedRailings` |
| Móng băng | `WallFoundation.Create(doc, typeId, wallId)` | có | có | có | có | Cần `WallFoundationType` trong mẫu |
| Móng đơn | `NewFamilyInstance(XYZ, FamilySymbol, Level, StructuralType.Footing)` | có | có | có | có | Cần family móng |
| Móng bè | `Floor.Create` với loại sàn móng, `FloorType.IsFoundationSlab` | có | có | có | có | Hành vi chưa xác minh |
| Mái | `Document.Create.NewFootPrintRoof`, `FootPrintRoof.SlopeAngle / DefinesSlope / Overhang` (đã dùng); `NewExtrusionRoof` | có | có | có | có | Kiểu hip / gable / shed là sinh biên + dốc từng cạnh ở `Tools.Core` |
| Máng nước, diềm mái, gờ sàn | `Document.Create.NewGutter / NewFascia / NewSlabEdge(type, Reference)` | có | có | có | có | Cần `Reference` cạnh mái: đợt 5 |
| Tường: đường định vị | `WALL_KEY_REF_PARAM`, `WallLocationLine` (6 giá trị) | có | có | có | có | Chưa xác minh hình học |
| Tường: nối đầu | `WallUtils.AllowWallJoinAtEnd / DisallowWallJoinAtEnd / IsWallJoinAllowedAtEnd`; `LocationCurve.JoinType / ElementsAtJoin` | có | có | có | có | |
| Tường theo biên dạng | `Wall.Create(doc, IList<Curve> profile, typeId, levelId, structural[, normal])` | có | có | có | có | Dùng cho đầu hồi ở 2024, 2025 |
| Gắn tường lên mái / sàn | `Wall.AddAttachment(targetId, AttachmentLocation)`, `RemoveAttachment`, `GetAttachmentIds`, `IsValidTargetAttachment` | **không** | **không** | có | có | Tài liệu: mục tiêu là mái, sàn, trần, toposolid hoặc tường |
| Lật tường | `Wall.Flip()`, `Wall.Flipped` | có | có | có | có | |
| Nối hình học | `JoinGeometryUtils.JoinGeometry / UnjoinGeometry / SwitchJoinOrder / AreElementsJoined / GetJoinedElements` | có | có | có | có | |
| Chiều mở cửa | `FamilyInstance.flipHand()`, `flipFacing()`, `FlipFromToRoom()`, `CanFlipHand`, `HandFlipped`, `FacingFlipped`, `FromRoom`, `ToRoom` | có | có | có | có | |
| Phòng kề / biên | `Room.GetBoundarySegments(SpatialElementBoundaryOptions)`, `BoundarySegment.ElementId / GetCurve`, `Document.GetRoomAtPoint`, `SpatialElementGeometryCalculator` | có | có | có | có | |
| Loại nhiều lớp | `ElementType.Duplicate(name)`, `CompoundStructure.CreateSimpleCompoundStructure`, `CompoundStructureLayer(width, function, materialId)`, `HostObjAttributes.SetCompoundStructure` | có | có | có | có | 2026+ thêm ưu tiên lớp (không cần) |
| Vật liệu | `Material.Create(doc, name)` (trả `ElementId`), `Material.Color / Transparency / SurfaceForegroundPatternId / CutForegroundPatternId`; `FillPatternElement.GetFillPatternElementByName` | có | có | có | có | |
| Cầu thang | `StairsEditScope`, `StairsRun.Create*` (đã dùng); `Railing.Create` cho thang | có | có | có | có | Hai tầng bắt buộc (`Start(baseLevelId, topLevelId)`): bậc tam cấp làm bằng sàn |
| Ramp | — | **không có lớp** | **không** | **không** | **không** | Sàn dốc thay thế |
| Địa hình | `Toposolid.Create(doc, points, typeId, levelId)` (và bản có biên); `TopographySurface.Create(doc, points)`; `BuildingPad.Create(doc, typeId, levelId, loops)`; `TopographyEditScope` | có | có | có | có | `Toposolid.CreateSubDivision` khác chữ ký từ 2026 (thêm tham số loại) |
| Mặt đứng | `ElevationMarker.CreateElevationMarker(doc, viewFamilyTypeId, origin, scale)`, `CreateElevation(doc, viewPlanId, index)`, `ViewFamily.Elevation` | có | có | có | có | Hướng nhìn ngoài nhà chưa xác minh; dự phòng mặt cắt |
| Callout / chi tiết | `ViewSection.CreateCallout(doc, parentViewId, typeId, p1, p2)`, `CreateDetail` | có | có | có | có | |
| Mặt bằng trần | `ViewPlan.Create` với `ViewFamily.CeilingPlan` | có | có | có | có | |
| 3D phối cảnh | `View3D.CreatePerspective`, `SetOrientation(ViewOrientation3D)`, `SetSectionBox`, `IsSectionBoxActive` | có | có (+ `ScalePerspectiveCropBox`) | có | có | |
| Cài đặt view | `View.Scale`, `CropBox`, `CropBoxActive`, `CropBoxVisible`, `DetailLevel`, `DisplayStyle`, `ViewTemplateId`, `CreateViewTemplate()`, `ViewPlan.GetViewRange/SetViewRange`, `PlanViewRange.SetOffset/SetLevelId` | có | có | có | có | |
| Hiển thị | `View.SetCategoryHidden`, `AddFilter`, `SetFilterVisibility`, `SetFilterOverrides`, `ParameterFilterElement.Create(doc,name,categories,ElementFilter)`, `ParameterFilterRuleFactory.CreateEqualsRule / CreateContainsRule` | có | có | có | có | Bản có `caseSensitive` bỏ từ 2026: dùng bản ngắn |
| Kích thước tuyến tính | `Document.Create.NewDimension(view, Line, ReferenceArray[, DimensionType])`; `FamilyInstance.GetReferences(Left/Right)`; `HostObjectUtils.GetSideFaces` | có | có | có | có | |
| Kích thước góc | `AngularDimension.Create(doc, view, arc, refs, type)` | có | có | có | có | |
| Kích thước bán kính / dài cung | `RadialDimension.Create`, `ArcLengthDimension.Create` | **không** | có | có | có | 2024: báo lỗi rõ |
| Cao độ | `Document.Create.NewSpotElevation / NewSpotCoordinate` | có | có | có | có | Không có `NewSpotSlope` |
| Chữ | `TextNote.Create(doc, viewId, position, [width,] text, TextNoteOptions|typeId)`, `AddLeader` | có | có | có | có | |
| Tag | `IndependentTag.Create(doc, viewId, Reference, addLeader, TagMode, TagOrientation, pnt)` (đã dùng); `NewRoomTag` | có | có | có | có | |
| Vùng tô, nét chi tiết | `FilledRegion.Create(doc, typeId, viewId, loops)`, `Document.Create.NewDetailCurve(view, curve)` | có | có | có | có | |
| Lược đồ màu phòng | `ColorFillScheme.Duplicate/SetEntries/AddEntry`, `View.SetColorFillSchemeId`, `ColorFillLegend.Create(doc, viewId, categoryId, origin)` | có | có | có | có | Không có `Create` lược đồ mới |
| Bảng thống kê | `ViewSchedule.CreateSchedule / CreateKeySchedule / CreateMaterialTakeoff / CreateSheetList / CreateViewList / CreateRevisionSchedule`; `ScheduleDefinition.AddFilter / AddSortGroupField / ShowGrandTotal / IsItemized`; `ScheduleSheetInstance.Create` | có | có | có | có | |
| Sheet, viewport | `ViewSheet.Create`, `Viewport.Create`, `SetBoxCenter`, `GetBoxOutline`; `Revision.Create`, `RevisionCloud.Create`, `ViewSheet.SetAdditionalRevisionIds` | có | có | có | có | |
| Thông tin dự án | `Document.ProjectInformation` (`Name`, `Number`, `Address`, `ClientName`, `Status`, `IssueDate`, `Author`, `BuildingName`) | có | có | có | có | |
| Chọn, phóng, mở view | `UIDocument.Selection.SetElementIds`, `ShowElements`, `RequestViewChange`, `ActiveView {set}`, `UIView.ZoomAndCenterRectangle` | có | có | có | có | Cần `UIApplication` từ `ExternalEvent`; chưa nối trong backend |
| Nhóm, mảng | `NewGroup`, `PlaceGroup`, `Group.UngroupMembers`; `LinearArray.Create`, `RadialArray.Create`, `ArrayElementsWithoutAssociation` | có | có | có | có | `IsValidArraySize` chỉ 2024; `IsValidNumberOfMembers` từ 2025 |
| Căn gióng, cắt, tách | Không có hàm công khai; chỉ `PostableCommand.Align / TrimOrExtend* / SplitElement` (tương tác) | — | — | — | — | Thay bằng sửa đường định vị |
| Đổi chủ (host) | Không có hàm | — | — | — | — | Tạo lại |
| Ghim | `Element.Pinned` | có | có | có | có | |
| Gộp bước hoàn tác | `TransactionGroup(Start, Assimilate, RollBack)` | có | có | có | có | Xuyên lệnh: chưa xác minh |
| Hoàn tác theo chương trình | `Document` không có; `PostCommand(Undo)` | — | — | — | — | Không dùng |
| Tạo hàng loạt | `Document.Create.NewFamilyInstances2(List<FamilyInstanceCreationData>)` | có | có | có | có | Giảm số lần dựng lại |
| `ElementId` 64 bit | `ElementId.Value` (Int64); `IntegerValue` | cả hai | cả hai | chỉ `Value` | chỉ `Value` | Đã gom ở `RevitCompat` |
| MEP (đợt 5) | `Pipe.Create`, `Duct.Create`, `Wire.Create`, `ElectricalSystem.Create`, `MechanicalSystem.Create` | có | có | có | có | Cần loại hệ thống trong mẫu |
| Chặn ghi / kiểm | `Document.GetWarnings`, `IsWorkshared`, `Element.Pinned` | có | có | có | có | Đã dùng ở cổng an toàn |

**Danh sách phải gom vào `RevitCompat.cs` (khác biệt giữa các đời):** (1) `Wall.AddAttachment` (từ 2026; đời cũ rơi về tường theo biên dạng); (2) `SlabShapeEditor` (3 họ hàm khác nhau; đợt 5); (3) kích thước tuyến tính / bán kính / dài cung (lớp riêng từ 2025); (4) luật lọc chữ có phân biệt hoa thường (chỉ 2024, 2025); (5) kiểm số phần tử mảng (`IsValidArraySize` / `IsValidNumberOfMembers`); (6) `View3D.ScalePerspectiveCropBox` (từ 2025); (7) `Toposolid.CreateSubDivision`; (8) `ElementId.IntegerValue` (đã có).

---

## D. Ước lượng ký tự `tools/list` (E.1 của brief)

| Thành phần | Ký tự | Cách ước lượng |
| --- | --- | --- |
| Hiện nay: 48 lệnh Revit (mô tả 13 769 + schema 52 073, đếm thật) + 2 lệnh skill | 77 776 | `ToolCatalog.CreateAll()` dựng ngoài repo; trong schema, mô tả thuộc tính chiếm 17 796 |
| Nâng cấp 29 lệnh cũ (bảng A) | +6 700 | tổng cột "+ký tự" |
| Gộp 3 lệnh (stairs, roof) | −3 660 | đo thật 3 lệnh |
| Nén toạ độ `[x,y]` (25 chỗ định nghĩa) | −3 000 | ước ≈ 120 ký tự mỗi chỗ |
| Rút mô tả và mô tả thuộc tính (cắt khoảng 25%) | −6 000 | ước lượng |
| 36 lệnh mới | +60 800 | bảng B |
| **Bộ "tối đa", nạp hết** | **khoảng 132 000** | làm tròn ra khoảng 134 000 trong kế hoạch (dư địa) |
| Lệnh lõi nạp sẵn (10 lệnh) | khoảng 20 000 | `get_model_info` 0,5k + `list_levels` 0,4k + `list_types` 1,9k + `list_elements` 2,0k + `create_walls` 4,0k + `create_floor` 2,0k + `place_door_window` 1,9k + `set_parameter` 1,5k + `delete_elements` 0,9k + `run_steps` 2,0k + dư |
| Tên mọi lệnh + lời dặn server (dưới 4 096) | khoảng 3 000 | 83 tên × 20 ký tự + nhóm |
| **Gửi mỗi lượt theo phương án A** | **khoảng 23 000 đến 25 000** | |

Quy đổi ký tự ra token: khảo sát cũ dùng khoảng 3,9 ký tự một token (77 776 ký tự ≈ 20 000 token). Mỗi lượt chat là một tiến trình Claude Code mới, nên số này lặp lại mỗi tin nhắn.

**Giới hạn của Claude Code liên quan** (trang MCP, đọc 11/12/2026): mô tả lệnh nạp sẵn và lời dặn server bị cắt ở 4 096 ký tự; mô tả lệnh nạp theo nhu cầu cắt ở 16 384; kết quả lệnh mặc định tối đa 25 000 token (có thể nâng riêng từng lệnh bằng `_meta."anthropic/maxResultSizeChars"` cho các lệnh liệt kê lớn); `_meta."anthropic/alwaysLoad"` cần Claude Code 2.1.285 trở lên.

**Cách thử phương án A (một lần, trên máy có Claude Code thật, do cậu hoặc phiên có sẵn):**
1. Dựng thử file cấu hình MCP không có `"alwaysLoad"` ở cấp server, `tools/list` có `_meta` cho 10 lệnh lõi.
2. Chạy lượt chat với `--tools "ToolSearch"` (các cờ còn lại như hiện nay: `--allowedTools`, `--strict-mcp-config`, `--permission-mode dontAsk`).
3. Gõ "Dựng tường bao 12 × 8 m rồi thêm cửa đi": kiểm Claude có tự tìm được `place_door_window` (lệnh lõi) và một lệnh ngoài lõi (ví dụ `create_ceiling`) mà không bị từ chối quyền.
4. Đọc nhật ký lệnh và thời gian trước / sau.
Chỉ dùng `claude --version` / `--help` / chạy thật lượt chat; không dùng cờ tài khoản.

---

## E. Rủi ro tập trung

1. **Cả bộ lệnh dựa vào nạp theo nhu cầu.** Không chạy thì mất hơn nửa lợi (phương án B giữ được nhưng phải chọn gói).
2. **Hình học chỉ kiểm được trên Revit thật.** Mọi lệnh mới có thể "tạo đúng id" mà sai vị trí. Giảm bằng: hình học thuần ở `Tools.Core` có test ngẫu nhiên; lệnh nào trả kích thước thật để Claude tự kiểm; `check_model` và `summarize_model` đối chiếu với đề; checklist thử tay từng đợt.
3. **Mô tả lệnh dài làm Claude phân tán.** Giữ mô tả ngắn, mở đầu "Prefer this over", chỉ dẫn nằm ở skill / lời dặn.
4. **Cổng an toàn và `run_steps`.** Phải kiểm bằng test tĩnh rằng không có đường nào tạo / sửa mà bỏ qua cổng, kể cả qua `run_steps` lồng nhau; `SafetyBypassTests` mở rộng.
5. **Đổi tên lệnh cũ (gộp).** Skill và nhật ký cũ gọi tên cũ: giữ bí danh một bản.
