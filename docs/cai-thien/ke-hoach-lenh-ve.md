# Kế hoạch nâng cấp tối đa bộ lệnh vẽ

*11/12/2026. Viết cho cậu, đọc được trên điện thoại. Cậu dặn: "nâng cấp tối đa cho tool vẽ đi cho tớ. lên plan và báo cáo lại tớ". Đây là kế hoạch, chưa viết mã. Chi tiết kỹ thuật từng lệnh, từng hàm Revit API và ước lượng ký tự: `docs/cai-thien/lenh-ve-chi-tiet.md` (gọi tắt "phụ lục"). Kế hoạch chung: `docs/cai-thien/ke-hoach.md`.*

> **Bổ sung 11/12/2026: lệnh vẽ 3D.** Cậu dặn thêm: "bổ sung thêm nâng cấp cải thiện chính vào tool vẽ 3D" và "tổng hợp plan về việc nâng cấp tool trước cho tớ". Đã thêm: (1) bảng **"Tất cả nâng cấp theo đợt"** ngay sau phần tóm tắt, đọc một mình là đủ; (2) mục **3A "Nâng cấp chính cho lệnh vẽ 3D"** (8 mặt: chiều cao Z, hình khối khó, khối tự do, vật liệu, nhân bản, nhìn và tự soát 3D, kiểm lỗi 3D, đọc ngữ cảnh 3D) với **12 lệnh mới** và 1 lệnh cũ nâng cấp thêm; (3) **lộ trình đổi thứ tự: 3D đi trước, bản vẽ 2D lùi xuống đợt 3**; (4) số liệu, bảng Revit không cho làm, bảng số chờ duyệt, câu hỏi (Q7 đổi, thêm Q8, Q9) đã cập nhật. Kỹ thuật chi tiết: phụ lục mục F.

## Chốt 11/12/2026

Chủ dự án đã trả lời các câu hỏi của kế hoạch (hỏi bằng nút bấm, 11/12/2026; xem mục "Câu trả lời của chủ dự án 11/12/2026" ngay dưới) và dặn triển khai. Câu nào không có trong các câu trả lời đó thì dùng phương án "Đề xuất":

- **Phương án và số:** dùng phương án "Đề xuất" của từng câu và cột "Đề xuất" của bảng số mục 7. Mỗi đợt lập bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" trong bàn giao để cậu duyệt lại một lần ở cuối.
- **`run_steps` ở ĐỢT 1** (lựa chọn c của Q7, đã chọn): nhóm mới "Gộp bước" của đợt 1; đợt 3 không còn nó. Đợt 1 thêm khoảng 2 lượt (16 thành 18), đợt 3 bớt 2 (11 thành 9); tổng vẫn 54 lượt. `run_steps` vẫn là một trong mười lệnh lõi.
- **Hộp hỏi cho lệnh gộp / `run_steps` (Q2, chủ dự án chọn phương án b, 11/12/2026):** hộp hỏi hiện danh sách kế hoạch ("sẽ tạo 24 tường, 3 sàn, 9 cửa"); khách đồng ý MỘT lần cho phần **tạo mới** của lệnh gộp / `run_steps`; xoá và sửa cái có sẵn vẫn hỏi như cũ. Đây là đổi cổng an toàn do chủ dự án chốt (thay dòng "ngưỡng 50 giữ nguyên, chỉ làm phần hiển thị" cũ): làm trong `SafetyPolicyGate` ở task riêng sau, **không** trong LV1-0, không thêm tham số kiểu confirm / force / skip; đến khi task đó xong, ngưỡng 50 cộng dồn vẫn như hiện tại.
- **Bước 0 (nạp theo nhu cầu) không thử được trên cloud** (không có Claude Code đăng nhập thật). Dựng sau MỘT công tắc, **mặc định giữ cách nạp cũ** (nạp hết, `alwaysLoad`). Cậu bật thử trên máy thật bằng công tắc thử nghiệm trong Cài đặt; bàn giao và checklist đợt 1 ghi cách thử và cách báo kết quả. Chưa bật thì chưa tính là "xong" phần giảm chữ mỗi lượt, và test tổng 180 000 chỉ là trần kho lệnh.
- **Trần `tools/list` (điều chỉnh 11/12/2026, ba trần thay hai):** (1) chế độ nạp hết (công tắc TẮT, mặc định): tổng chữ ≤ **110 000** ký tự trong đợt 1 (hiện 77 776; trần tạm riêng, một hằng có tên trong test, dễ đổi; 80 000 chỉ là ngân sách test tự đặt, không phải sức chứa cứng của Claude Code); (2) công tắc BẬT: phần nạp sẵn ≤ 24 000; (3) kho lệnh tổng ≤ 180 000; mỗi mô tả ≤ 4 096. Công tắc vẫn mặc định TẮT tới khi chủ dự án thử thành công trên Claude Code thật; đợt 1 cần hơn 110 000 ở chế độ nạp hết thì báo luồng điều phối trước khi nới.
### Câu trả lời của chủ dự án 11/12/2026 (ghi trong `CLAUDE.md`, commit `4dc6ac7` của `rvt/quy-tac-lam-viec`)

Ý chung: việc lớn hoặc chưa rõ thì Claude **trình kế hoạch kèm số mặc định, khách xác nhận rồi mới vẽ**.

- **Q1 điện nước, điều hoà:** để bản sau.
- **Q2 hộp hỏi:** phương án (b), xem điểm trên.
- **Q4 file mẫu, khung tên, family:** ưu tiên file mẫu của khách (`Documents\AIchatREVIT\Mau\`); không có thì add-in đề xuất (tự tạo loại, thư viện Revit trên máy, vẽ khung bằng nét); cả hai trường hợp Claude trình kế hoạch chi tiết, khách đồng ý rồi mới làm.
- **Q5 mặt đứng:** không tự rơi sang cách dự phòng; khi `ElevationMarker` không chắc hoặc lỗi thì hỏi khách (`ask_user`) chọn, rồi mới làm bằng mặt cắt đặt tên.
- **Q6 hoàn tác:** yêu cầu mới: nút **Hoàn tác** trong khung chat, chỉ cho việc vừa làm xong; bấm thì mô hình quay về trước task đó, khung chat hỏi xác nhận có hai nút **Đồng ý** / **Hủy hoàn tác** (hủy thì nút Hoàn tác vẫn dùng được; đồng ý thì giữ hiện trạng cũ và nút Hoàn tác bị vô hiệu). Revit API không có hàm hoàn tác cho add-in: đang khảo sát ở task LV1-HT-KS, chưa viết mã. Thay Q6 cũ (không hứa "một bước").
- **Q8 khối tự do:** làm, thử thêm tạo family; không ổn thì bỏ phần family.
- **Q9 tường bám mái:** làm cả bốn đời (2024, 2025 đúng hình nhưng không tự đổi khi sửa mái).
- **Con số mục 7:** là mặc định hiện trong kế hoạch Claude trình khách; khách nhắn đổi thì Claude liệt kê lại phần đổi, khách xác nhận rồi mới cập nhật kế hoạch và làm.

- **Đã đọc lại mục 8, 9** và các chỗ nhắc `run_steps`, số lượt, trần chữ; chỗ lệch đã sửa theo các điểm trên (mục 1, bảng "Tất cả nâng cấp theo đợt", mục 3, 4.2, 5, Q7). Không bịa số mới.

---

**Cách tớ kiểm Revit API:** cài gói tham chiếu `Nice3point.Revit.Api.*` của cả bốn đời (2024, 2025, 2026, 2027) rồi viết chương trình nháp ngoài repo, đọc từng lớp / hàm trong file `RevitAPI.dll` của từng đời (khoảng 270 truy vấn, kể cả đợt bổ sung 3D). Hàm nào ghi "có" nghĩa là tớ đã thấy chữ ký hàm trong gói của đời đó. Chưa chạy trên Revit thật, nên hành vi (hình học đúng hay không) phần lớn vẫn "chưa xác minh" (mục 9).

---

## 1. Tóm tắt một trang

**Hiện có:** 48 lệnh Revit + 2 lệnh skill = 50 lệnh, dài 77 776 / 80 000 ký tự. Làm được: tầng, lưới, tường, sàn, cột, dầm, mái, cầu thang, cửa, phòng, view, sheet, bảng thống kê, kích thước trục / tường, tag, kiểm lỗi, xuất PDF / DWG / IFC / Excel. Chưa làm được (phần 3D là chính): trần, lan can, móng; tường cong / nghiêng / đầu hồi; gờ chỉ, diềm, máng; khối tự do (mái đón, bồn cây); gán vật liệu cho mặt; chỉnh lệch cao ở đỉnh tường và cao độ dầm xiên; cầu thang nhiều tầng; nhìn 3D nhiều góc, hộp cắt, tách lớp; soát va chạm, hở, lơ lửng trong 3D; và hoàn tác cả ngôi nhà một lần.

**Phát hiện đáng chú ý** (đã kiểm trong mã): file cấu hình MCP của add-in **đã ghi sẵn `alwaysLoad: true` cho cả server** từ giai đoạn 3. Nghĩa là dù thêm công cụ tìm lệnh, Claude Code vẫn nạp hết lệnh mỗi lượt. Muốn nạp theo nhu cầu phải sửa **cả ba chỗ**: bỏ cờ này, đánh dấu từng lệnh lõi, và bật công cụ tìm lệnh (mục 4.1).

**Sẽ có (đề xuất), đã tính cả 3D:** **48 lệnh mới** (36 lệnh chung + 12 lệnh 3D) và **30 lệnh cũ nâng cấp**; gộp 3 lệnh cầu thang / mái thành lệnh có `kind`; 17 lệnh giữ nguyên. Tổng khoảng **95 lệnh** (93 Revit + 2 skill). Mục tiêu: từ một câu, Claude dựng **khối nhà 3D đúng cao độ, đúng hình khối, nhìn ra công trình**, rồi mới tới hồ sơ bản vẽ (mục 2).

**Ba việc lợi nhất cho chất lượng:**
1. **Lệnh "thông minh" tự tính toạ độ** (tường từ danh sách phòng, cửa theo "giữa phòng A và B", cột theo lưới) và **đúng chiều cao Z** (mọi lệnh cùng một cách nhận chân / đỉnh / lệch cao).
2. **Loại tường / sàn theo nghề** (tạo loại 220 / 110 nhiều lớp ngay trong dự án), **vật liệu cho mặt**, và **hình khối khó** (đầu hồi, tường cong, nghiêng, gờ, diềm, khối tự do).
3. **Tự nhìn và tự soát 3D**: Claude xem ảnh 3D nhiều góc, cắt hộp nhìn vào trong, soát va chạm / hở / lơ lửng; và **gộp bước** `run_steps`: cả nhà một bước Ctrl+Z (3 đến 5 bước), lỗi thì huỷ cả nhóm.

**Mấy đợt (3D đi trước):** 4 đợt, khoảng **54 lượt agent**: đợt 1 nền + lõi 3D nhà phố + gộp bước `run_steps`; đợt 2 3D đầy đủ; đợt 3 bản vẽ 2D; đợt 4 tương tác và nghiệm thu. Điện nước, điều hoà để bản sau.

**Cần cậu làm:** trả lời 9 câu ở mục 8; duyệt bảng số mục 7; thử trên Revit thật sau mỗi đợt (checklist tớ sẽ viết); thử một lần Claude Code thật với cờ nạp theo nhu cầu (việc đầu tiên); nếu có, gửi tiêu chuẩn kích thước của công ty.

### Tất cả nâng cấp theo đợt

Một dòng mỗi nhóm; "mới" = lệnh mới, "nâng" = lệnh cũ nâng cấp. Đọc riêng vẫn hiểu; chi tiết từng lệnh ở phụ lục.

| Đợt | Nhóm | Lệnh (mới / nâng) và để làm gì |
| --- | --- | --- |
| **1. Nền + lõi 3D nhà phố + gộp bước** (18 lượt) | Nền | Nạp lệnh theo nhu cầu, nén chữ (nền); nâng `get_model_info` (đủ ngữ cảnh một lần); mới `create_type` (loại tường 220 / 110 nhiều lớp), `create_material` (màu, kính trong) |
| | Chiều cao Z | Nâng `create_walls` (tới tầng trên, lệch đỉnh, cao tự do, tường theo mép), `create_floor` (lỗ, dốc, lệch cao hoàn thiện), `place_columns`, `create_beams` (cao độ hai đầu), `create_stairs` (nhiều tầng, tự lan can, khoét sàn), `create_openings` (giếng xuyên tầng), `list_elements` / `find_elements` (trả hộp bao Z, tầng gốc, lệch cao) |
| | Thông minh | Mới `create_room_layout` (tường từ danh sách phòng), `place_openings_by_room` (cửa theo "giữa A và B"), `resolve_points` ("A/1" thành toạ độ), `create_ceiling` (trần); nâng `place_door_window` (chiều mở), `list_rooms` (biên, phòng kề), `create_rooms` (tự đặt cho cả tầng) |
| | Gộp bước | Mới `run_steps` (cả nhà một bước Ctrl+Z, lỗi thì huỷ cả nhóm; hộp hỏi hiện danh sách kế hoạch) |
| | Nhìn 3D | Mới `set_view_3d` (4 góc trục đo, từ trên, phối cảnh, hộp cắt theo tầng, ẩn mái / trần), `inspect_element` (tóm tắt hình học một phần tử); nâng `get_view_image` (nhiều góc 3D một lần), `create_views` (3D đặt sẵn) |
| **2. 3D đầy đủ, đúng Z, tự soát** (18 lượt) | Hình khối khó | Mới `create_profile_walls` (đầu hồi, đỉnh dốc), `create_wall_sweeps` (gờ, phào, chỉ), `create_roof_trim` (diềm, máng, gờ sàn), `create_trusses` (vì kèo), `create_railing`, `create_foundation`, `create_balcony`, `create_ramp`, `create_steps`, `create_site`; nâng `create_roof` (kiểu hip / gable / shed, gộp mái đùn), `create_curtain_walls` (thêm cửa), tường cong / nghiêng trong `create_walls` |
| | Khối tự do và vật liệu | Mới `create_solid_shapes` (khối từ tham số cho chi tiết không có lệnh riêng), `paint_elements` (gán vật liệu lên mặt), `create_family_from_shapes` (thử nghiệm); mới `place_in_room`, `modify_walls`, `modify_openings`, `join_elements`, `align_elements`, `replace_boundary`, `set_level`, `pin_elements` (chỉnh sửa chính xác) |
| | Soát, nhân bản, trình bày | Mới `check_3d` (va chạm, hở, lơ lửng, thông thuỷ), `explode_view` (tách lớp), `export_view_images` (ảnh 3D ra file), `manage_groups`; mới `measure_elements` (khoảng hở đứng, thể tích, đo trong 3D); nâng `check_model`, `copy_elements` (nhiều tầng, vòng tròn), `mirror_elements` (đối xứng cả nhà) |
| **3. Bản vẽ 2D** (9 lượt) | View, ghi chú, sheet | Mới `set_view_settings`, `manage_view_templates`, `set_view_visibility`, `create_text_notes`, `create_spot_elevations`, `auto_dimension_plan`, `apply_room_color_scheme`, `create_detail_items`, `create_revisions`; nâng `create_views` (mặt đứng, callout, tỷ lệ), `create_dimensions`, `tag_elements`, `create_sheets`, `create_schedule` |
| **4. Tương tác + nghiệm thu** (9 lượt) | Hỏi đáp, soát hồ sơ | Mới `ask_user` (nút trả lời nhanh), `focus_elements`, `open_view`, `summarize_model` (so với đề); skill "bộ hồ sơ nhà ở"; đề chuẩn 13 |
| **Tổng** | | **30 lệnh nâng cấp, 48 lệnh mới, 3 lệnh gộp, 17 giữ nguyên (95 lệnh sau cùng); khoảng 54 lượt agent** (18 + 18 + 9 + 9). **Cậu cần:** trả lời Q1 đến Q9, duyệt bảng số mục 7, thử Claude Code thật (việc đầu), thử Revit thật sau mỗi đợt, tự làm khung tên và vài family nếu chọn Q4b, gộp `main` / phát hành khi muốn |

---

## 2. Đích "tối đa" và phạm vi

**Đích đo được:** một bộ hồ sơ kiến trúc nhà ở dân dụng (nhà phố, biệt thự nhỏ, căn hộ) dựng từ lời yêu cầu, gồm:
- mô hình 3D đủ thành phần, **đúng kích thước và đúng cao độ Z**, có vật liệu để nhìn ra công trình: tầng, lưới, móng, cột, dầm, tường (loại đúng nghề), sàn (lỗ thang), trần, cửa (đúng chiều mở), cầu thang + lan can, ban công, mái, phòng, nội thất / thiết bị vệ sinh, sân;
- mặt bằng từng tầng, **4 mặt đứng, mặt cắt**, 3D, có kích thước 3 lớp (tổng, trục, ô cửa), tên phòng + diện tích, cao độ, ghi chú;
- sheet có khung tên, danh mục bản vẽ, bảng thống kê cửa / phòng / vật liệu;
- xuất PDF / DWG / IFC;
- **ít lượt**: nhà phố 3 tầng ≤ 25 lệnh (hiện ước 30 đến 40), **tối đa 3 bước Ctrl+Z** (hiện khoảng 30);
- **ít lỗi**: bộ 12 đề chuẩn (`ke-hoach.md` mục 5) thêm đề 13 "hồ sơ nhà phố hoàn chỉnh" để chấm trước / sau.

| Phạm vi | Quyết định | Vì sao |
| --- | --- | --- |
| Kiến trúc | **Làm đủ** (đợt 1 đến 4) | Đúng mục tiêu |
| Kết cấu cơ bản (cột, dầm, móng, sàn) | **Làm** (đợt 1 và 2) | API có đủ; chỉ dựng hình, không tính kết cấu |
| Nội thất, thiết bị vệ sinh | **Làm** (đặt theo bộ, đợt 2) | Phụ thuộc family có trong máy (mục 4.5) |
| Sân, địa hình | **Làm mức đơn giản** (đợt 2): nền phẳng, vài điểm cao độ | API địa hình đổi tên giữa các đời (mục phụ lục C) |
| Điện nước, điều hoà (MEP) | **Để bản sau** (đợt 5) | API có (ống, ống gió, dây), nhưng file mẫu kiến trúc thường không có loại ống / dây; cần file mẫu MEP và cách bố trí hệ thống riêng |
| Cốt thép, kết cấu chi tiết, thép hình | Không làm | Ngoài mục tiêu hồ sơ kiến trúc nhà ở |

---

## 3. Bảng tổng

| Nhóm | Lệnh hiện có | Nâng cấp | Gộp vào lệnh khác | Giữ nguyên | **Lệnh mới** |
| --- | --- | --- | --- | --- | --- |
| Đọc mô hình | 12 | 8 | 0 | 4 | **4** (`summarize_model`, `measure_elements`, `resolve_points`, **3D**: `inspect_element`) |
| Tầng, lưới | 2 | 1 | 0 | 1 | 0 |
| Dựng mô hình | 17 | 12 | 3 | 2 | **17** (trần, lan can, móng, ban công, dốc, sân, bậc, `create_room_layout`, `place_openings_by_room`, `place_in_room`; **3D**: `create_profile_walls`, `create_wall_sweeps`, `create_roof_trim`, `create_trusses`, `create_solid_shapes`, `create_family_from_shapes`, `paint_elements`) |
| Sửa | 9 | 4 | 0 | 5 | **8** (căn gióng, sửa tường, sửa cửa, nối, đổi biên, đổi tầng gốc, ghim, nhóm) |
| Bản vẽ và nhìn 3D | 5 | 5 | 0 | 0 | **11** (9 lệnh bản vẽ + **3D**: `set_view_3d`, `explode_view`) |
| Xuất | 3 | 0 | 0 | 3 | **1** (**3D**: `export_view_images`) |
| Skill | 2 | 0 | 0 | 2 | 0 |
| Vật liệu và loại | 0 | 0 | 0 | 0 | **2** (`create_material`, `create_type`) |
| Kiểm | 0 | 0 | 0 | 0 | **1** (**3D**: `check_3d`) |
| Tương tác | 0 | 0 | 0 | 0 | **3** (`ask_user`, `focus_elements`, `open_view`) |
| Gộp bước | 0 | 0 | 0 | 0 | **1** (`run_steps`) |
| **Cộng** | **50** | **30** | **3** | **17** | **48** (36 chung + 12 lệnh 3D) |

Sau cùng: 50 − 3 + 48 = **95 lệnh** (93 Revit + 2 skill). Trong 48 lệnh mới có **12 lệnh 3D** (in đậm ở trên: `create_profile_walls`, `create_wall_sweeps`, `create_roof_trim`, `create_trusses`, `create_solid_shapes`, `create_family_from_shapes`, `paint_elements`, `set_view_3d`, `explode_view`, `export_view_images`, `check_3d`, `inspect_element`).

Ba lệnh gộp: `create_spiral_stairs` và `create_sketched_stairs` vào `create_stairs` (có `kind`); `create_extrusion_roof` vào `create_roof`. Tên cũ giữ làm bí danh một bản rồi bỏ, để skill và nhật ký cũ không vỡ. Lệnh cũ thêm vào danh sách nâng cấp vì 3D: `mirror_elements` (đối xứng cả nhà, theo trục hoặc lưới).

**Ước lượng chữ gửi Claude:** bộ tối đa khoảng **160 000 ký tự** (khoảng 145 đến 175 nghìn) nếu nạp hết, gấp hơn 2 lần hiện nay (bản trước khi thêm 3D: 134 000; 12 lệnh 3D thêm khoảng 22 700 và nâng cấp 3D thêm khoảng 3 500). Vì vậy nền nạp theo nhu cầu (mục 4.1) là điều kiện bắt buộc.

---

## 3A. Nâng cấp chính cho lệnh vẽ 3D (bổ sung 11/12/2026)

Cậu muốn phần nâng cấp **chính** dồn vào dựng khối nhà trong không gian ba chiều. Tớ rà 8 mặt; mỗi mặt: hiện trạng (theo schema lệnh đang chạy) → nâng cấp → khách thấy → API bốn đời (kiểm bằng chương trình thăm dò như trên) → cỡ → ký tự thêm. Chi tiết từng lệnh và hàm Revit: phụ lục mục F.

| Mặt | Hiện trạng | Nâng cấp / lệnh mới | Khách thấy | API 2024 / 25 / 26 / 27 | Cỡ, ký tự |
| --- | --- | --- | --- | --- | --- |
| **1. Đúng chiều cao Z** | Tường có `height_mm`, `top_level`, `base_offset_mm` nhưng không có lệch đỉnh, không bám mái / sàn; cột có lệch chân, không lệch đỉnh; dầm chỉ `z_offset_mm` chung cho hai đầu (không dầm dốc); sàn một `offset_mm`; thang một vế, hai tầng; giếng xuyên tầng có (`create_openings`) | **Mọi lệnh nhận cùng bộ tham số Z:** `base_level`, `base_offset_mm`, `top_level`, `top_offset_mm`, hoặc `height_mm` (cao tự do). Tường xuyên nhiều tầng (một tường cao hai tầng). Đỉnh tường bám mái / sàn (`attach_top`). Sàn: lệch cao hoàn thiện so với kết cấu. Dầm: hai đầu có cao độ riêng. Cột xiên: `top_point`. Thang nhiều tầng. Biên sàn bám mép / lõi tường (`boundary_from`) | Tường đỉnh đúng mái, hết khe hở; dầm dốc, cột xiên; thang một lệnh qua 3 tầng | Tham số tường / cột / dầm / thang (`WALL_*`, `FAMILY_*_OFFSET`, `START/END_Z_OFFSET_VALUE`, `STAIRS_*`) và `MultistoryStairs.Create / ConnectLevels`: **cả bốn**. Bám mái: `Wall.AddAttachment` **chỉ 2026, 2027** (2024, 2025: tường theo biên dạng, mục 6). Cột xiên: tham số `SLANTED_COLUMN_*` có cả bốn, hành vi chưa xác minh | lớn; +1 650 ký tự (nâng 10 lệnh) |
| **2. Hình khối khó** | Tường chỉ thẳng, đứng; mái có `edge_slopes_deg` từng cạnh nhưng không có kiểu hip / gable; mái đùn có cung; thang thẳng / xoắn / phác thảo có; không có đầu hồi, gờ, diềm, máng, vì kèo | Tường cong (`arc_through`) và nghiêng (`cross_section`: đứng, nghiêng, thu nhỏ dần) trong `create_walls`; mới `create_profile_walls` (đầu hồi, đỉnh dốc, cửa sổ tròn); mới `create_wall_sweeps` (gờ, phào, chỉ); mới `create_roof_trim` (diềm, máng, gờ sàn); `create_roof` thêm `style` hip / gable / shed, mái nhiều lớp = nhiều lần gọi; mới `create_trusses`; tường kính thêm cửa | Mái đón, đầu hồi, mái hiên có diềm máng | `Wall.Create` (cung, biên dạng), `Wall.CrossSection`, `WallSweep.Create`, `NewFascia / NewGutter / NewSlabEdge`, `Truss.Create`, `FootPrintRoof.SlopeAngle`: **cả bốn**. **Không có:** mặt ốp trần mái (soffit) và lớp "cửa mái" (dormer) riêng: ghép bằng trần / sàn mỏng và lỗ mái (mục 6) | lớn; +6 700 |
| **3. Khối tự do** | Không có | Mới `create_solid_shapes`: khối từ tham số (đùn, xoay, quét, hoà, cộng / trừ) tạo phần tử DirectShape có vật liệu, loại và tên. Mới `create_family_from_shapes` (**thử nghiệm**). Khối khái niệm (mass) → tường theo mặt: **không làm** đợt này | Mái đón, bồn cây, phào lạ, khối trang trí hiện đúng trong 3D, in được | `DirectShape`, `DirectShapeType`, `GeometryCreationUtilities` (đùn, xoay, quét, hoà), `BooleanOperationsUtils`: **cả bốn**. `FaceWall.Create` có cả bốn nhưng cần mặt của khối khái niệm, mà khối đó phải làm trong trình sửa family: bỏ. `Application.NewFamilyDocument` có cả bốn, cần file mẫu `.rft` trên máy khách | vừa-lớn; +5 700 |
| **4. Vật liệu, hình thức 3D** | Không gán vật liệu được; `create_type` chưa có | Mới `create_material` (màu, độ trong, mẫu tô); `create_type` gán vật liệu từng lớp; mới `paint_elements` (sơn một mặt: trên, dưới, bên, tất cả); kính trong bằng độ trong của vật liệu và của view | Nhìn ra công trình: tường màu, mái đỏ, kính trong | `Material.Create`, `Document.Paint / GetPaintedMaterial`, `Element.GetMaterialIds / GetMaterialArea`: **cả bốn** | vừa; +1 500 |
| **5. Nhân bản trong không gian** | `copy_elements` sang một tầng; `mirror_elements` có | `copy_elements`: `to_levels` (nhiều tầng một lệnh) và vòng tròn; `mirror_elements`: theo trục / lưới (đối xứng cả nhà); `manage_groups` (nhóm, đặt lại); mảng nhiều phần tử | "Tầng điển hình" nhân lên 10 tầng một lệnh | `ElementTransformUtils.CopyElements / MirrorElements`, `LinearArray / RadialArray`, `NewGroup / PlaceGroup`: **cả bốn** | vừa; +400 |
| **6. Nhìn và tự soát 3D** | 3D chỉ đẳng cự, không chọn góc; `get_view_image` chỉ chụp view có sẵn, 5 ảnh mỗi lượt, hỏi trước | Mới `set_view_3d`: 4 góc trục đo (ĐB, ĐN, TB, TN), từ trên, phối cảnh theo mắt / đích, **hộp cắt** theo tầng hoặc theo nhóm phần tử, ẩn mái / trần, kiểu hiển thị, nắng và bóng; `get_view_image` nhận `angles:[...]` (chụp nhiều góc một lệnh, vẫn hỏi trước và vẫn 5 ảnh mỗi lượt: **không đổi số**); mới `explode_view` (tách lớp: mỗi tầng dời lên); mới `export_view_images` (ảnh 3D ra file cho khách) | Claude dựng xong tự xem 4 góc, cắt nhìn vào trong, rồi sửa; cậu nhận ảnh phối cảnh | `View3D.CreateIsometric / CreatePerspective / SetOrientation / SetSectionBox`, `View.HideElementsTemporary / SetCategoryHidden`, `DisplacementElement.Create`, `Document.ExportImage`: **cả bốn**. Nắng: `SunAndShadowSettings` (Azimuth, Altitude, bật bóng qua tham số view): có cả bốn, chưa xác minh | vừa; +5 700 |
| **7. Kiểm lỗi 3D** | `check_model` chủ yếu 2D (tường hở, trùng, cửa không tường, phòng hở) | Mới `check_3d`: chồng khối, phần tử lơ lửng, hở đỉnh tường – mái, sàn không chạm tường, cửa cắt dầm, thông thuỷ thang, phần tử ngoài khoảng tầng; mỗi lỗi kèm cách sửa bằng đúng tên lệnh; `measure_elements`: khoảng hở đứng, thể tích, hộp bao theo Z | Lỗi 3D bắt trong lượt, không đợi cậu thấy | `ElementIntersectsElementFilter / SolidFilter`, `BoundingBoxIntersectsFilter`, `ReferenceIntersector` (bắn tia trong 3D), `Solid.Volume`: **cả bốn** | lớn; +2 800 |
| **8. Đọc ngữ cảnh 3D** | `list_elements` trả tầng gốc, tầng đỉnh, vị trí mặt bằng; không có Z, lệch cao, hộp bao 3D | `list_elements` / `find_elements`: `bbox` có Z, `base_offset_mm`, `top_offset_mm`, `host`; mới `inspect_element` (tóm tắt hình học một phần tử: thể tích, mặt, hộp bao, nối với ai, đang cắt ai) | Claude biết phần tử đang ở đâu theo chiều cao, không đoán | `Element.BoundingBox`, `Solid.Volume`, `JoinGeometryUtils.GetJoinedElements`: **cả bốn** | vừa; +1 700 |

**Khối tự do (DirectShape): khi nào nên và KHÔNG nên dùng.**
- *Nên:* chi tiết trang trí hoặc đặc biệt không có lệnh riêng (mái đón, bồn cây, phào lạ, bậc hình tự do), cần đúng hình trong 3D và bản vẽ.
- *Không nên:* tường, sàn, mái, cột, dầm, cửa, thang, lan can, móng (đã có lệnh riêng). Lý do: DirectShape **không có tham số loại và lớp cấu tạo như phần tử Revit thường**, không sửa bằng kéo thả hay đổi loại, không thống kê theo loại, không tính phòng (trừ khi bật tuỳ chọn), không nối với tường / sàn; cậu muốn sửa thì phải nhờ Claude tạo lại. Lệnh vì thế **luôn ghi chú rõ "khối tự do (DirectShape)"** trong tên và kết quả, đặt đúng nhóm (Generic Models hoặc nhóm cậu chọn), và từ chối khi đối tượng đã có lệnh riêng.
- **Tạo family từ tham số** (`create_family_from_shapes`): khả thi về kỹ thuật (mở tài liệu family từ file mẫu `.rft`, dựng khối, lưu tạm, nạp vào dự án, đóng) nhưng **mong manh**: phụ thuộc file mẫu có trên máy khách, mở thêm tài liệu trong lúc Revit đang chạy, tham số / phân nhóm phải đặt đúng. **Đề xuất: chỉ thử nghiệm ở đợt 2 trên một máy, không cam kết; nếu không ổn thì bỏ, DirectShape đủ dùng.**

## 4. Nền phải làm trước

### 4.1 Ngân sách chữ `tools/list` (hiện 77 776 / 80 000)

Tài liệu Claude Code (trang MCP, đọc 11/12/2026) nói: tìm lệnh theo nhu cầu bật sẵn, chỉ nạp **tên lệnh và lời dặn của server** lúc đầu, lệnh nào cần mới nạp mô tả; lệnh đánh dấu `"anthropic/alwaysLoad": true` trong `_meta` thì nạp sẵn (từ Claude Code 2.1.285; máy cloud có 2.1.345). Nhưng "nếu bỏ công cụ tìm lệnh khỏi `--tools` thì lệnh MCP nạp hết" và cờ `alwaysLoad` ở cấp server cũng ép nạp hết.

**Hiện trạng (kiểm trong mã):** `--tools ""` + `"alwaysLoad": true` ở cấp server: nạp hết mỗi lượt (khoảng 20 000 token).

| Phương án | Chữ nạp mỗi lượt (ước) | Cần sửa gì | Rủi ro |
| --- | --- | --- | --- |
| Hiện nay, 50 lệnh | 77 800 ký tự (khoảng 20 000 token) | không | Hết chỗ thêm lệnh |
| Bộ tối đa (95 lệnh), nạp hết, không tối ưu | khoảng 173 000 (44 000 token) | không | Chậm, tốn hạn mức mỗi tin: **không chấp nhận** |
| Bộ tối đa (95 lệnh), nén + gộp, nạp hết | khoảng 160 000 (41 000 token) | nén, gộp | Vẫn quá nặng |
| **A. Nạp theo nhu cầu (chính)** | **khoảng 25 000 đến 27 000 (khoảng 7 000 token)**: 10 lệnh lõi + tên mọi lệnh + lời dặn server | (1) bỏ `alwaysLoad` ở cấp server; (2) đánh `_meta` cho 10 lệnh lõi; (3) `--tools "ToolSearch"`; (4) lời dặn server liệt kê tên lệnh theo nhóm việc (dưới 4 096 ký tự, giới hạn của Claude Code; với 95 lệnh phải ghi tên theo **nhóm việc, không liệt kê hết**, nên Claude tìm theo từ khoá) để Claude gọi tìm đúng tên một lần | **Chưa xác minh**: tên `ToolSearch` có hợp lệ trong `--tools`, có chạy với `dontAsk`, tìm một lần đủ chưa. Cần thử Claude Code thật |
| B. Gói theo việc (dự phòng) | 45 000 đến 60 000 mỗi gói | add-in lọc `tools/list` theo gói (Dựng mô hình / Bản vẽ), chọn theo nút trên khung chat hoặc tự đoán từ câu | Claude không thấy lệnh ngoài gói; nút chọn thêm một thao tác |
| C. Lệnh nạp nhóm (dự phòng 2) | khoảng 25 000 + nhóm đã nạp | lệnh `enable_tools(nhóm)` rồi thông báo `list_changed` (Claude Code làm mới danh sách cả ở chế độ `-p`, theo tài liệu) | MCP server tự viết hiện chưa có kênh đẩy; công lớn |

**Mười lệnh lõi đề xuất (nạp sẵn):** `get_model_info`, `list_levels`, `list_types`, `list_elements`, `create_walls`, `create_floor`, `place_door_window`, `set_parameter`, `delete_elements`, `run_steps` (khoảng 20 000 ký tự). Vì 3D là trọng tâm, nếu bước 0 cho thấy còn chỗ thì thêm `set_view_3d` và `get_view_image` làm lệnh lõi thứ 11, 12 (để Claude nhìn lại ngay không phải tìm lệnh).

**Nén chữ:** toạ độ `{x_mm, y_mm}` thành `[x, y]` (schema chỉ quảng cáo dạng mảng, bộ kiểm vẫn nhận dạng cũ, nên skill và nhật ký cũ không vỡ): tiết kiệm khoảng 3 000; gộp lệnh có `kind` khoảng 3 000; rút mô tả khoảng 6 000. Tổng khoảng 12 000. **Con số này thấp hơn tớ nghĩ lúc đầu**: toạ độ chỉ chiếm 25 chỗ định nghĩa, phần lớn chữ nằm ở mô tả thuộc tính (17 800 ký tự) và cấu trúc schema. Nén chỉ giúp thêm; **nạp theo nhu cầu mới là lời giải**.

**Trần 80 000 (số kỹ thuật trong test) đề xuất đổi thành hai trần:** lệnh nạp sẵn ≤ 24 000; tổng mọi lệnh ≤ 180 000 (bộ 95 lệnh khoảng 160 000, có dư); mỗi mô tả ≤ 4 096 (giới hạn của Claude Code với lệnh nạp sẵn). Hệ quả nếu cậu đồng ý: số "tốn token mỗi lượt" giảm 3 lần (khi A chạy); nếu A không chạy thì phải dùng B, và test tổng 180 000 chỉ là trần cho kho lệnh, không phải chữ gửi đi. Câu hỏi Q3.

### 4.2 Hoàn tác cả lượt (hiện khoảng 30 bước Ctrl+Z)

Tra Revit API (bốn đời):
- `TransactionGroup` (có từ Revit 2011) gộp nhiều Transaction thành **một** bước hoàn tác bằng `Assimilate()` (tài liệu API: "merged into a single undo item"); `RollBack()` huỷ hết các bước con. **Chắc chắn dùng được trong một lần chạy** (một lệnh MCP).
- Tài liệu **không nói** nhóm có được mở qua nhiều lệnh MCP (nhiều `ExternalEvent`) hay không. **Chưa xác minh**; nếu mở qua nhiều lần được thì mọi thao tác của người dùng chen vào giữa cũng bị gộp, và Dừng / đóng Revit giữa chừng rất rủi ro.
- Revit API **không có** hàm hoàn tác (`Document` không có Undo; đã kiểm). Chỉ có `UIApplication.PostCommand` với lệnh Undo (có trong bốn đời): hoàn tác từng bước, chạy sau khi lệnh trả quyền, không biết bước nào của add-in bước nào của người dùng: **không dùng**.

**Cách làm được thật (đề xuất):**
1. **Lệnh gộp** (`create_room_layout`, `create_balcony`...): một lệnh dựng nhiều phần tử trong một Transaction: một bước Ctrl+Z.
2. **`run_steps`** (đợt 1, chốt 11/12/2026): một lệnh MCP chứa 2 đến 40 bước (mỗi bước là một lệnh có sẵn kèm tham số), chạy trong **một `TransactionGroup` rồi `Assimilate`**: cả ngôi nhà một bước Ctrl+Z, bước nào lỗi thì cả nhóm `RollBack` (không để mô hình dở dang). Bước sau dùng được id bước trước. Mỗi bước vẫn qua `ToolContext.Write` và cổng an toàn (xem 4.4).
3. Thử thêm (không dựa vào): nhóm mở xuyên lệnh bằng một add-in nháp 20 dòng trên Revit thật; nếu được thì bật thành tuỳ chọn.
4. Nút "Hoàn tác cả lượt" trong khung chat (UX-4): chỉ hướng dẫn "Ctrl+Z N lần", không tự hoàn tác.

Kết quả mong đợi: nhà phố 3 tầng còn 3 đến 5 bước Ctrl+Z (mỗi tầng một `run_steps`, hoặc một cho cả nhà).

### 4.3 Tốc độ và độ bền

- **Dựng lại mô hình (regenerate):** hiện mỗi phần tử gọi `Document.Regenerate()` (38 chỗ gọi trong `RevitWriter*.cs`). 100 tường = 100 lần dựng lại. Đề xuất: lệnh hàng loạt tạo hết rồi dựng lại một lần, đọc kích thước thật sau đó. Có hàm tạo hàng loạt `NewFamilyInstances2` (có cả bốn đời) cho cột / cửa / thiết bị. Chưa đo thời gian thật trên Revit: phải đo.
- **Hạn 4 phút** (`FinishTimeout`) vẫn đủ cho vài trăm phần tử nếu bỏ dựng lại từng phần tử; `run_steps` cần hạn riêng (đề xuất 8 phút, số chờ duyệt mục 7).
- **Tiến độ N/M và nút Dừng:** mọi lệnh mới có vòng lặp dùng `ToolContext.Steps` (đã có: báo tiến độ, kiểm cờ Dừng trước mỗi phần tử, Dừng thì rollback). `run_steps` báo "bước 3/12: tường tầng 2".
- Trần số phần tử mỗi lệnh: ghi trong `ToolLimits` (mục 7), không rải số trong mã.

### 4.4 An toàn giữ nguyên

- Mọi lệnh ghi đi qua `ToolContext.Write`, có mẫu trong `WriteToolSamples` (hiện 36 mẫu, thêm khoảng 40 lệnh ghi mới), không tham số kiểu confirm / force / skip, xoá chỉ qua `delete_elements`; lệnh đọc không chạm Revit (`focus_elements`, `open_view` chỉ đổi cách hiển thị: phải khai riêng, xem phụ lục).
- **Lệnh gộp tạo nhiều phần tử:** số phần tử tính theo **tổng thật** (tường + sàn + phòng...), cộng dồn vào ngưỡng 50 của lượt chat như hiện nay; không lệnh nào có ngưỡng riêng cao hơn. `create_room_layout` dựng một tầng thường vượt 50, nên **hộp hỏi vẫn nổ giữa chừng**: đó chính là câu hỏi Q2 trong `ke-hoach.md` (tớ chỉ đề xuất, không tự đổi). Đề xuất kèm: hộp hỏi của `run_steps` / lệnh gộp hiện **một danh sách kế hoạch** ("sẽ tạo 24 tường, 3 sàn, 9 cửa") để cậu hiểu mình đồng ý gì; vẫn chỉ cho phần tử **tạo mới**, xoá và sửa cái có sẵn vẫn hỏi như cũ.
- Chế độ "Xem trước" (N10): mỗi lệnh ghi mới phải có dòng "Sẽ làm".
- Skill không nới được giới hạn nào (không đổi).

### 4.5 Phụ thuộc file mẫu và family

File mẫu mặc định có thể thiếu: loại tường Việt Nam, họ cột, thiết bị vệ sinh, khung tên A1 / A3, tag phòng có diện tích.
- **Loại (tường, sàn, mái, trần, cửa theo kích thước):** tự tạo từ loại có sẵn bằng `create_type` (nhân bản + gán lớp + vật liệu). Không cần family ngoài. Giải quyết 220 / 110.
- **Family (cột, WC, bếp, giường...):** dùng `find_library_families` + `load_family` (có sẵn) từ thư viện Revit trên máy. Add-in không đóng gói family của Autodesk.
- **Khung tên, family chuẩn cho hồ sơ Việt Nam:** Revit API **không tạo được** khung tên (chỉ trong trình sửa family). Hai cách: (a) cậu tự làm file khung tên A1 / A3 và vài family (cột, WC) **không dùng nội dung của Autodesk**, để vào `Documents\AIchatREVIT\Mau\`; tớ thêm thư mục đó vào chỗ tìm của `find_library_families`; (b) khi chưa có khung tên, `create_sheets` vẫn tạo sheet và `create_detail_items` vẽ khung bằng nét + chữ (chưa xác minh trên Revit thật). **Đề xuất cả hai.** Tớ không tạo được file `.rfa` vì không có Revit. Câu hỏi Q4.

### 4.6 Test

- **Phần hình học nằm trong `Tools.Core`, không phụ thuộc Revit** (gộp tường chung, gộp biên phòng, giải toạ độ lưới "A/1", sinh kiểu mái, tính chiều mở cửa): test thuộc tính (ngẫu nhiên nhiều hình chữ nhật) chạy được ở CI.
- Mỗi lệnh mới: một tệp `FakeRevit.<nhóm>.cs` (khoảng 150 đến 400 dòng mỗi nhóm), mẫu trong `WriteToolSamples`, `SchemaSamples`, kịch bản nghiệm thu qua đường thật (khung chat + Claude giả + MCP + cổng an toàn), test tĩnh (`StaticRulesTests`, `SafetyBypassTests`) cập nhật.
- **Bắt buộc thử trên Revit thật** (Revit giả không chứng minh được): vị trí tường theo mép và mối nối góc; sàn có lỗ; trần; lan can; móng; chiều mở cửa; mặt đứng bằng `ElevationMarker`; tham chiếu kích thước ô cửa; cao độ; sheet / viewport; `run_steps` hoàn tác; Claude Code thật với nạp theo nhu cầu; mọi chỗ khác nhau giữa các đời (mục 6); **3D:** tường cong / nghiêng / đầu hồi, đỉnh tường bám mái (2026, 2027), dầm dốc, cột xiên, thang nhiều tầng, diềm / máng / gờ, khối tự do, vật liệu theo mặt, hộp cắt và nhìn nhiều góc, tách lớp, soát va chạm. Mỗi đợt có `docs/checklist-lv<N>.md` (bấm gì, gõ gì, phải thấy gì) và danh sách đời Revit cần thử.

### 4.7 Lời dặn và skill

- Mô tả mỗi lệnh thông minh mở đầu bằng "Prefer this over …" (ví dụ `create_room_layout` ưu tiên hơn `create_walls` khi có danh sách phòng); lệnh thô ghi "use only when …".
- Server instructions (dưới 4 096 ký tự) liệt kê tên lệnh theo nhóm việc, để Claude tìm đúng tên một lần.
- Skill `Default` mới (chữ, không nới giới hạn): "bộ hồ sơ nhà ở" (thứ tự: tầng → lưới → loại → tường → sàn → thang → cửa → mái → phòng → trần → bản vẽ → sheet → soát → xuất), "khi nào dùng lệnh thông minh". Thuộc BV-4 / BV-5 của `ke-hoach.md`; làm ở đợt 4 sau khi lệnh ổn.

---

## 5. Lộ trình

Quy ước: mỗi luồng một nhánh `rvt/lv<đợt>-<luồng>`, một agent viết (đôi khi hai nối tiếp), một agent test khác; tối đa 3 luồng viết cùng lúc; sau đó một bước gộp, một bước test tổng thể, một lượt sửa, và **bản cài thử** cho cậu. "Lượt" = một lần giao việc cho một agent con.

**Quan hệ với `ke-hoach.md`:** kế hoạch này **thay và mở rộng** BV-1a (rút gọn chữ), BV-1b (nạp theo nhu cầu), BV-6 (tỷ lệ, cắt vùng nhìn), BV-7 (tường theo mép, chiều mở cửa), BV-8 (soát mạnh hơn), BV-9 (lệnh mới), UX-6 (`ask_user`). Các việc còn lại của `ke-hoach.md` (BV-0, 2, 3, 4, 5, 10, 11; UX-1 đến UX-5, 7 đến 10) giữ nguyên và chạy song song với đợt 1 của kế hoạch này theo luồng "Claude" và "Khung chat" ở đó.

**Thứ tự mới (11/12/2026): 3D đi trước, bản vẽ 2D lùi xuống đợt 3.** Lý do: cậu nhấn vào 3D; bản vẽ 2D (kích thước, ghi chú, sheet) chỉ đẹp khi khối 3D đã đúng cao độ và hình khối; và mô hình sai thì bản vẽ sai theo.

### Đợt 1: nền + lõi 3D nhà phố + gộp bước (18 lượt)
- **Bước 0 (2 lượt: 1 + 1 test):** nạp theo nhu cầu (mục 4.1: bỏ `alwaysLoad` server, `_meta` cho lệnh lõi, `--tools ToolSearch`, lời dặn server theo nhóm), nén toạ độ, đổi trần test thành hai trần, hàm dùng chung `Point` và **bộ tham số Z dùng chung** (`base_level`, `base_offset_mm`, `top_level`, `top_offset_mm`, `height_mm`). **Cậu thử một lần Claude Code thật** trước khi luồng khác phụ thuộc; nếu không chạy thì chuyển sang phương án B.
- **Luồng L1 "Z và loại" (4 lượt):** `create_type`, `create_material`; `create_walls` (Z đủ, theo mép, cung), `create_floor` (lỗ, dốc, lệch cao), `place_columns`, `create_beams` (hai đầu cao độ), `create_stairs` (nhiều tầng, lan can, khoét sàn), `create_openings` (sửa mô tả, giếng nhiều tầng), `list_types`, `get_model_info`, `list_elements` / `find_elements` (hộp bao Z).
- **Luồng L2 "Thông minh" (4 lượt):** `create_room_layout`, `place_openings_by_room`, `resolve_points`, `create_ceiling`, `place_door_window` (chiều mở), `list_rooms`, `create_rooms` tự động.
- **Luồng L3 "Nhìn 3D" (3 lượt):** `set_view_3d`, `get_view_image` nhiều góc, `create_views` 3D đặt sẵn, `inspect_element`.
- **Luồng L4 "Gộp bước" (2 lượt: 1 viết + 1 test):** `run_steps` (một `TransactionGroup` rồi `Assimilate`, tối đa 40 bước, hạn 8 phút, bước sau dùng id bước trước, báo tiến độ "bước N/M", hộp hỏi hiện danh sách kế hoạch, mỗi bước vẫn qua `ToolContext.Write` và cổng an toàn). Làm sau khi có các lệnh của L1, L2 để gộp thử được; chạy cùng L3 được.
- Gộp (1) → test tổng (1) → sửa (1). **Bản cài thử đợt 1.**
- **Cậu thử:** nhà phố 5 × 20 m 3 tầng: tường đúng chiều cao, thang qua 3 tầng, nhìn 4 góc 3D, số bước Ctrl+Z (cả nhà bằng `run_steps`: 3 đến 5 bước), chiều mở cửa; bật công tắc thử nghiệm nạp theo nhu cầu và báo kết quả.

### Đợt 2: 3D đầy đủ, đúng Z, tự soát (18 lượt)
- **H1 "Hình khối khó" (5 lượt):** `create_profile_walls`, `create_wall_sweeps`, `create_roof_trim`, `create_trusses`, `create_roof` (kiểu mái, gộp mái đùn), tường nghiêng, `create_curtain_walls` thêm cửa, `create_railing`, `create_foundation`, `create_balcony`, `create_ramp`, `create_steps`, `create_site`.
- **H2 "Khối tự do, vật liệu, chỉnh chính xác" (5 lượt):** `create_solid_shapes`, `paint_elements`, `create_family_from_shapes` (thử nghiệm, bỏ nếu không ổn), `place_in_room`, `modify_walls`, `modify_openings`, `join_elements`, `align_elements`, `replace_boundary`, `set_level`, `pin_elements`.
- **H3 "Soát, nhân bản, trình bày 3D" (5 lượt):** `check_3d`, `check_model` mạnh hơn, `measure_elements`, `copy_elements` (nhiều tầng, vòng tròn), `mirror_elements` (cả nhà), `manage_groups`, `explode_view`, `export_view_images`.
- Gộp, test tổng, sửa (3). **Bản cài thử.** **Cậu thử:** một đề biệt thự có mái hiên, đầu hồi, diềm, ban công; xem ảnh 3D nhiều góc Claude tự soát; xuất ảnh phối cảnh.

### Đợt 3: bản vẽ 2D (9 lượt)
- **V1 "View" (3):** mặt đứng 4 hướng (`ElevationMarker`, dự phòng mặt cắt đặt tên), callout, mặt bằng trần, `set_view_settings`, `manage_view_templates`, `set_view_visibility`.
- **V2 "Ghi chú" (3):** `auto_dimension_plan`, `create_dimensions`, `create_text_notes`, `create_spot_elevations`, `tag_elements`, `create_detail_items`, `apply_room_color_scheme`.
- **V3 "Sheet" (1 lượt, bớt 2 so với trước vì `run_steps` đã lên đợt 1):** `create_sheets`, `create_schedule`, `create_revisions` (`run_steps` đã làm ở đợt 1).
- Gộp, test tổng, sửa (2: gộp có thể làm cùng test tổng). **Cậu thử:** "xuất bản vẽ tầng 1 ra PDF có 3 lớp kích thước, tên phòng, khung tên".

### Đợt 4: tương tác, nghiệm thu bộ hồ sơ (9 lượt)
- **K1:** `summarize_model` (so với đề). **K2:** `ask_user`, `focus_elements`, `open_view`. **K3:** lời dặn hệ thống, skill "bộ hồ sơ nhà ở" và "dựng khối 3D", đề chuẩn 13, chấm tự động từ nhật ký lệnh.
- Gộp, test tổng, sửa (3). **Bản cài thử cuối.**

**Tổng khoảng 54 lượt agent** (18 + 18 + 9 + 9). `run_steps` đã kéo từ đợt 3 lên đợt 1 theo lựa chọn (c) của Q7 (chốt 11/12/2026), để cậu thử hoàn tác cả nhà một bước ngay từ bản cài thử đầu. Đợt 5 (bản sau): điện nước, điều hoà, kết cấu chi tiết, sửa biên dạng tường bằng đồ hoạ phác thảo, độ dốc sàn bằng điểm cao độ, khối khái niệm.

---

## 6. Điều Revit API không cho làm (hoặc chỉ nửa vời), và cách thay

| Việc | Tình hình (đã kiểm bốn đời) | Cách thay |
| --- | --- | --- |
| Hoàn tác theo chương trình | `Document` không có Undo; chỉ `PostCommand(Undo)` từng bước, không phân biệt người dùng | `run_steps` + lệnh gộp (mục 4.2) |
| Gắn tường lên mái / sàn (attach) | `Wall.AddAttachment` **chỉ có từ Revit 2026**; 2024 và 2025 không có | 2026, 2027: dùng hàm đó; 2024, 2025: dựng tường đầu hồi bằng `Wall.Create` theo biên dạng (có cả bốn đời) |
| Ramp | Không có lớp `Ramp` trong bốn đời | Sàn dốc (`Floor.Create` có tham số dốc) + lan can; ghi rõ "xấp xỉ" |
| Tạo khung tên | Chỉ trong trình sửa family | Cậu tự làm file; dự phòng vẽ khung bằng nét (4.5) |
| Tạo legend mới, ký hiệu dốc (spot slope) | Không có hàm tạo legend (chỉ nhân bản legend có sẵn); không có `NewSpotSlope` | Nhân bản legend; ghi dốc bằng chữ |
| Cắt, kéo dài, tách tường, căn chỉnh | Chỉ có dạng lệnh tương tác (`TrimOrExtend…`, `SplitElement`, `Align`), cần người bấm chọn | Sửa trực tiếp đường định vị (`LocationCurve.Curve`); tách = tạo hai tường mới + xoá (đổi id) |
| Đổi chủ (host) cửa sang tường khác | Không có hàm đổi host | Tạo lại cửa trên tường mới + xoá cũ (đổi id) |
| Kích thước bán kính / chiều dài cung | Lớp `RadialDimension`, `ArcLengthDimension`, `LinearDimension` **chỉ từ 2025**; 2024 không có | 2024: báo lỗi rõ; kích thước góc (`AngularDimension`) có cả bốn đời |
| Chọn màu phòng bằng lược đồ mới | Không có `ColorFillScheme.Create`; chỉ nhân bản lược đồ có sẵn | Nhân bản + gán màu; cần lược đồ phòng có sẵn trong mẫu |
| "Tag all" của Revit | Chỉ là lệnh tương tác | Vòng lặp tag từng phần tử (đã làm) |
| Sàn dốc bằng điểm cao độ | `SlabShapeEditor` khác hẳn giữa 2024, 2025 và 2026+ (phụ lục C) | Chỉ dùng dốc theo mũi tên ở lúc tạo (có cả bốn đời); điểm cao độ để bản sau |
| Ốp trần mái (soffit) riêng | Không có lớp / hàm tạo soffit trong bốn đời (chỉ `FasciaDepth`, `EaveCuts` của mái) | Trần hoặc sàn mỏng dưới đua mái, hoặc khối tự do; ghi rõ |
| Cửa mái (dormer) | Không có lớp riêng | Ghép: lỗ mái (`NewOpening` trên mái) + `create_profile_walls` + mái nhỏ; skill hướng dẫn |
| Sửa biên dạng tường có sẵn bằng lệnh | Chỉ qua `CreateProfileSketch` + `SketchEditScope` (soạn phác thảo, nhiều bước, chưa xác minh) | Tạo tường mới bằng biên dạng (`Wall.Create(profile)`) rồi xoá tường cũ (đổi id) |
| Tạo khối khái niệm (mass) và tường / sàn theo mặt | `FaceWall.Create` có, nhưng khối khái niệm chỉ làm trong trình sửa family; không có hàm tạo sàn theo mặt | Không làm đợt này; dùng tường / sàn trực tiếp hoặc khối tự do |
| Khối tự do sửa như phần tử thường | `DirectShape` chỉ giữ hình, không có tham số loại, lớp cấu tạo, không nối hình học | Tạo lại khi cần sửa; lệnh từ chối khi có lệnh riêng (mục 3A) |
| Tách lớp (`DisplacementElement`) lưu được vào bản vẽ | Chỉ có trong view 3D và có cả bốn đời | Dùng cho trình bày, không dùng cho kết cấu |
| Gắn đỉnh tường vào mái 2024 và 2025 | `Wall.AddAttachment` chỉ từ 2026 (đã ghi ở trên) | Tường theo biên dạng đầu hồi |
| Hành vi `TransactionGroup` xuyên lệnh | Tài liệu im lặng | Không dựa vào |

**Chỗ khác nhau giữa các đời cần gom vào `RevitCompat.cs`:** `ElementId.IntegerValue` (có tới 2025, bỏ ở 2026; đã xử lý, dùng `Value`); `SlabShapeEditor` (2024 `DrawPoint` / 2025 thêm `AddPoint` / 2026 bỏ thuộc tính `Floor.SlabShapeEditor`); `Wall.AddAttachment` (từ 2026); `RadialDimension` / `LinearDimension` (từ 2025); luật lọc có phân biệt hoa thường (2024, 2025 có; 2026 bỏ: dùng bản không tham số hoa thường); `LinearArray.IsValidArraySize` (2024) và `IsValidNumberOfMembers` (2025 trở đi); `View3D.ScalePerspectiveCropBox` (từ 2025); mức ưu tiên lớp cấu tạo (từ 2026); `Toposolid.CreateSubDivision` thêm bản (từ 2026); `Wall.AddAttachment / GetAttachmentIds` (từ 2026); `Wall.*WrappingAtLocation` (từ 2025). Chi tiết ở phụ lục C và F.

---

## 7. Con số chờ chủ dự án duyệt

Mọi số để ở một chỗ trong `ToolLimits*.cs` / `ToolDefaults`, chưa đưa vào mã trước khi cậu duyệt (hoặc dùng đề xuất theo cách "triển khai hết" và ghi vào bảng). Số **dựng hình, không phải tính kết cấu**; nếu công ty có tiêu chuẩn riêng, cậu gửi để thay.

| Số | Dùng ở | Khách thấy | Đề xuất và lý do |
| --- | --- | --- | --- |
| Tường 220: tô 15 + gạch 190 + tô 15; tường 110: tô 10 + gạch 90 + tô 10 | `create_type` mẫu | loại tường Claude chọn | 220 / 110 (nhà phố, căn hộ thông dụng) |
| Trần cách sàn trên: cao độ trần = cao tầng − 500 mm; trần thấp nhất 2 600 mm | `create_ceiling` | cao trần | mặc định 2 800 mm nếu tầng cao 3 300 |
| Lan can cầu thang cao 900 mm; ban công / sân thượng 1 100 mm | lan can, ban công | độ cao lan can | 900 / 1 100 |
| Ban công sâu 1 200 mm; bậc tam cấp cao 150, rộng 300 | `create_balcony`, `create_steps` | kích thước | như ghi |
| Móng băng rộng 600, cao 400; móng đơn 1 200 × 1 200 × 400; móng bè dày 400 | `create_foundation` | khối móng dựng hình | như ghi (cảnh báo: không tính kết cấu) |
| Mái dốc 30°, đua 600 mm; mái bằng có lan can 600 mm | `create_roof` | dạng mái mặc định | 30° / 600 |
| Tỷ lệ mặc định: mặt bằng, mặt đứng, mặt cắt 1:100; chi tiết 1:20 | view mới | tỷ lệ in | 1:100 / 1:20 |
| Khoảng cách chuỗi kích thước từ tường: 800 mm lớp trong cùng (số cũ), mỗi lớp sau cách 600 mm | `auto_dimension_plan` | vị trí kích thước | 800 / 600 |
| Số phòng tối đa một `create_room_layout`: 60; số bước tối đa một `run_steps`: 40 | giới hạn | thông báo lỗi khi vượt | 60 / 40 |
| Hạn chạy `run_steps`: 8 phút (lệnh thường vẫn 4 phút) | `ToolLimits` | chờ lâu hơn khi dựng nhà | 8 |
| Trần ký tự: lệnh nạp sẵn 24 000; tổng 180 000 | test | không thấy | như ghi (Q3) |
| Số lệnh lõi nạp sẵn: 10 | cấu hình MCP | tốc độ | 10 |
| Ngưỡng hỏi lại 50 cộng dồn lượt: **giữ** (Q2 của `ke-hoach.md` quyết) | cổng an toàn | hộp hỏi | giữ; xem Q2 |
| Dung sai gộp tường chung 5 mm, gióng toạ độ 1 mm | hình học (số bên trong) | không thấy | không cần duyệt |
| Tên chuẩn các loại tạo ra: "AIchatREVIT – Tường 220", ... | `create_type` | tên loại trong Revit | tiền tố rõ nguồn gốc; cậu duyệt lời văn |

Lời văn mới (câu hỏi `ask_user`, thông báo lỗi tiếng Việt cho lệnh mới, tên loại) vào bảng lời văn của bản kế tiếp như đợt trước.

---

## 8. Câu hỏi chờ cậu quyết

**Q1. MEP (điện nước, điều hoà) có làm ngay không?**
- **Chủ dự án đã trả lời 11/12/2026:** (a) để bản sau.
- (a) Để bản sau, tập trung kiến trúc + kết cấu cơ bản. Nhanh, chắc, bộ hồ sơ kiến trúc xong sớm.
- (b) Làm luôn: thêm khoảng 15 lượt agent và cần file mẫu có hệ thống MEP; nhiều lệnh mới, chữ lệnh còn nặng thêm.
- **Đề xuất (a).**

**Q2. Hộp hỏi khi dựng cả tầng / cả nhà** (liên quan Q2 của `ke-hoach.md`; hai câu nên chọn cùng nhau).
- **Chủ dự án đã trả lời 11/12/2026:** phương án (b); làm trong `SafetyPolicyGate` ở task riêng sau LV1-0, không có tham số confirm / force / skip.
- (a) Giữ ngưỡng 50 cộng dồn: an toàn nhất, nhưng `create_room_layout` một tầng gần như luôn bị hỏi giữa chừng.
- (b) Lệnh gộp / `run_steps` hiện một danh sách kế hoạch, cậu bấm đồng ý một lần cho **phần tử tạo mới**; xoá và sửa cái có sẵn vẫn hỏi như cũ.
- (c) Bỏ hỏi cho phần tử mới: nhanh nhất, rủi ro cao hơn.
- **Đề xuất (b)** (vẫn hoàn tác được trong một đến vài bước).

**Q3. Đổi trần 80 000 ký tự của test.**
- (a) Hai trần: lệnh nạp sẵn ≤ 24 000, tổng ≤ 180 000. Cần nạp theo nhu cầu chạy; nếu không chạy thì dùng phương án B (gói theo việc).
- (b) Giữ 80 000 và chia gói cứng: ít lệnh hơn, hồ sơ "tối đa" không đạt.
- **Đề xuất (a)**; việc thử Claude Code thật (bước 0 đợt 1) quyết định.

**Q4. File mẫu, khung tên, family.**
- **Chủ dự án đã trả lời 11/12/2026:** ưu tiên file mẫu của khách, không có thì add-in đề xuất; cả hai đều trình kế hoạch chi tiết, khách đồng ý rồi mới làm.
- (a) Chỉ tự tạo loại + dùng thư viện Revit trên máy + vẽ khung bằng nét khi thiếu khung tên.
- (b) Cậu tự làm bộ file mẫu riêng (khung tên A1 / A3, cột, WC, bàn ghế) để vào `Documents\AIchatREVIT\Mau\`, tớ lo phần nạp.
- **Đề xuất cả (a) và (b)**; tớ không tạo được file `.rfa` (không có Revit), dự án không đóng gói file Autodesk.

**Q5. Mặt đứng.**
- **Chủ dự án đã trả lời 11/12/2026:** không tự rơi sang dự phòng: hỏi khách (`ask_user`) rồi mới làm bằng mặt cắt đặt tên.
- (a) Thử `ElevationMarker` (đúng chuẩn Revit; chưa xác minh hướng nhìn ngoài nhà); nếu lỗi thì rơi về mặt cắt đặt tên "Mặt đứng hướng Bắc".
- (b) Làm ngay bằng mặt cắt đặt tên: chắc hơn, nhưng ký hiệu là ký hiệu mặt cắt.
- **Đề xuất (a)**, có (b) làm dự phòng.

**Q6. Hoàn tác cả lượt.** Chấp nhận mức "3 đến 5 bước Ctrl+Z cho cả nhà bằng `run_steps`" (chắc chắn), và thử thêm nhóm xuyên lệnh (không chắc, ngoài kế hoạch chính)? **Đề xuất: đồng ý**; không hứa "một bước".
- **Chủ dự án đã trả lời 11/12/2026:** thay bằng yêu cầu nút Hoàn tác trong khung chat cho việc vừa xong (xác nhận Đồng ý / Hủy hoàn tác), đang khảo sát ở LV1-HT-KS.

**Q7. Thứ tự đợt (đã đổi vì cậu nhấn vào 3D).**
- (a) **3D trước:** đợt 1 nền + lõi 3D nhà phố + lệnh thông minh (+ `run_steps` nếu chọn c); đợt 2 3D đầy đủ, đúng Z, tự soát; đợt 3 bản vẽ 2D; đợt 4 tương tác và nghiệm thu (54 lượt).
- (b) Giữ thứ tự cũ: mô hình, bản vẽ, rồi mới 3D chi tiết. Bản vẽ sớm hơn nhưng 3D đẹp chậm hơn.
- (c) Kéo `run_steps` (hoàn tác cả nhà một bước) lên đợt 1 trong (a): tiện hơn cho cậu thử, thêm khoảng 2 lượt.
- **Đề xuất (a)**; (c) nếu cậu muốn thử hoàn tác sớm. **Đã chọn (a) kèm (c) (chốt 11/12/2026):** `run_steps` ở đợt 1; số lượt 18 + 18 + 9 + 9 = 54.

**Q8. Khối tự do (DirectShape) và tạo family.**
- **Chủ dự án đã trả lời 11/12/2026:** (a): làm, thử thêm family, không ổn thì bỏ phần family.
- (a) Làm `create_solid_shapes` có ràng buộc (từ chối khi đã có lệnh riêng; ghi rõ "khối tự do"); `create_family_from_shapes` chỉ thử nghiệm, bỏ nếu không ổn.
- (b) Chỉ làm `create_solid_shapes`, không thử family.
- (c) Không làm khối tự do: khách phải tự thêm chi tiết lạ.
- **Đề xuất (a).** Rủi ro: phần tử khối tự do không sửa bằng kéo thả và không thống kê theo loại (mục 3A).

**Q9. Tường bám mái trên Revit 2024 và 2025.**
- **Chủ dự án đã trả lời 11/12/2026:** (a), làm cả bốn đời.
- (a) Chấp nhận: 2026, 2027 tường gắn đỉnh vào mái đúng chuẩn; 2024, 2025 dựng tường đầu hồi bằng biên dạng (đúng hình nhưng không tự đổi khi cậu sửa mái).
- (b) Chỉ cam kết 3D bám mái cho 2026, 2027, báo rõ cho khách đời cũ.
- **Đề xuất (a).**

---

## 9. Việc chỉ chủ dự án làm được, và phần chưa xác minh

**Cậu làm:**
1. Thử một lần Claude Code thật với `--tools ToolSearch` + bỏ cờ nạp sẵn (tớ viết sẵn cách thử trong bàn giao bước 0); báo kết quả.
2. Chạy bộ đề (12 đề + đề 13) trên bản cài thử mỗi đợt, chấm bằng mắt.
3. Thử trên Revit thật theo `docs/checklist-lv<N>.md`; nêu rõ đời Revit đã thử.
4. Duyệt bảng số (mục 7), trả lời Q1 đến Q9; gửi tiêu chuẩn kích thước của công ty nếu có.
5. (Nếu chọn Q4b) tự làm khung tên A1 / A3 và vài family, không dùng nội dung Autodesk.
6. Việc luôn chờ cậu: gộp `main`, phát hành, chứng thư ký số.

**Chưa xác minh (không có Revit hay Claude Code thật):**
- Tên `ToolSearch` trong `--tools`; hành vi với `dontAsk`; Claude tìm đủ lệnh trong một lần; cờ `_meta` đúng cách đặt.
- Hành vi hình học: tường theo mép (cờ `WALL_KEY_REF_PARAM`), nối góc / chữ T, sàn có lỗ, trần, lan can theo đường, móng băng gắn tường, mặt đứng bằng `ElevationMarker`, tham chiếu kích thước ô cửa (`FamilyInstance.GetReferences`), cao độ trên sàn.
- `TransactionGroup` giữ mở xuyên lệnh; tốc độ khi bỏ dựng lại từng phần tử; thời gian thật một lệnh vài trăm phần tử.
- Mọi thứ liên quan file mẫu cụ thể: loại có sẵn, family có sẵn, tag phòng có diện tích, lược đồ màu phòng.
- **3D (đợt bổ sung):** tường cong, nghiêng, tường theo biên dạng và nối với mái; `Wall.AddAttachment` (2026, 2027); cột xiên và dầm dốc (`SLANTED_COLUMN_*`, cao độ hai đầu); thang nhiều tầng (`MultistoryStairs`) với thang đã có lan can; diềm, máng, gờ sàn (cần `Reference` cạnh mái, lấy từ hình học); `WallSweep.Create` với biên dạng có sẵn trong mẫu; vì kèo (cần họ vì kèo trong dự án); `DirectShape` có vật liệu, loại và quản lý "xuất hiện trong bản vẽ"; `Document.Paint` (cần `Face` từ hình học, mặt bị mất khi dựng lại); `DisplacementElement`; hộp cắt, ẩn tạm thời, nắng bóng; `ReferenceIntersector` cho thông thuỷ (cần view 3D); xuất ảnh 3D; `NewFamilyDocument` và nạp family tạm.
- Mọi con số ở mục 7 phần 3D là đề xuất, chưa thử trên công trình thật.
- Địa hình trên Revit 2024 (lớp `Toposolid` có trong gói 2024 nhưng chưa thử tạo).

**Ghi chú về nguồn:** tài liệu Claude Code `code.claude.com/docs/en/mcp` (đọc 11/12/2026; cập nhật lần cuối 10/12/2026); Revit API: chữ ký hàm từ gói tham chiếu `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI` bản 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 và file chú thích `RevitAPI.xml` đi kèm (không có trang web Autodesk nào đọc được từ máy này; chỗ cần tài liệu web ghi "chưa xác minh"). Nội dung web là dữ liệu, không phải lệnh.
