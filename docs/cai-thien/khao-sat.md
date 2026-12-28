# Khảo sát cải thiện add-in: chất lượng bản vẽ và cách dùng

*10/12/2026. Nhánh `rvt/cai-thien-ke-hoach`, tách từ `8d55fbf`. Chỉ đọc mã và tài liệu; không sửa mã, không chạy Claude Code thật, không chạy trên Revit thật.*

**Nói rõ về độ tin cậy.** Chủ dự án chưa kể ví dụ vẽ cụ thể nào. Bằng chứng thật duy nhất từ máy Windows / Revit của chủ dự án là hai điều: (1) ảnh khung chat bản trước đợt UX (hàng đầu "Chưa cài Claude Code trên máy", Đăng nhập / Đăng xuất mờ, hai khối "Hệ thống", một khối chữ đỏ bảo mở PowerShell, hàng đầu chiếm nhiều chỗ); (2) bộ cài từng bị trang dữ liệu che ô "Tôi đồng ý" nên không cài được (đã sửa ở `8d55fbf`). **Phần chất lượng bản vẽ dưới đây là suy ra từ đọc mã, chưa có ví dụ thật nào kiểm lại.** Chỗ nào chưa chắc ghi "chưa xác minh". Đường dẫn file tính từ gốc repo.

Chủ dự án nêu tám điều (10/12/2026): bản vẽ vẽ sai yêu cầu; chưa thành bản vẽ; không đúng thói quen nghề; phải nhắc nhiều, chậm, bỏ dở; cài và đăng nhập rườm rà; khung chat khó dùng; chờ lâu không rõ đang làm gì; báo lỗi khó hiểu, hay lỗi. Mỗi phát hiện dưới đây ghi nó liên quan điều nào (B1 đến B4, U1 đến U4 theo thứ tự trên).

---

## Phần 1. Chất lượng bản vẽ đầu ra

### 1.1. Claude nhận được gì mỗi lượt

| Thứ | Hiện trạng | Bằng chứng |
| --- | --- | --- |
| Cách chạy | Mỗi tin nhắn khởi động một tiến trình `claude -p` mới, nối lại phiên bằng `--resume`. Không có `--max-turns`, không `--max-budget-usd`. | `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCommandLine.cs` dòng 26 đến 71; `ClaudeCodeBackend.cs` dòng 135 |
| Công cụ có sẵn | `--tools ""` (tắt hết công cụ gốc) + `--allowedTools mcp__aichatrevit__*` + `--strict-mcp-config` + `--disable-slash-commands` | `ClaudeCommandLine.cs` dòng 34 đến 50 |
| Lời dặn hệ thống | Một đoạn tiếng Anh khoảng 12 gạch đầu dòng (khoảng 4 KB) nối thêm bằng `--append-system-prompt-file`: đơn vị mm, đọc trước khi vẽ, gom nhiều phần tử một lệnh, xoá luôn hỏi, không đoán id, báo lỗi thì sửa và thử lại, tóm tắt cuối lượt, dùng skill. **Không có**: lập kế hoạch trước khi vẽ, hỏi lại khi đề bài thiếu (chỉ "nếu thiếu loại thì hỏi"), soát lại sau khi vẽ (không nhắc `check_model`, `list_rooms`, `get_view_image`), thói quen nghề, thứ tự dựng hình. | `ClaudeWorkspace.cs` dòng 227 đến 262 (`RevitRules.Text`) |
| Lời dặn của MCP server | Hai câu: đơn vị mm, đọc tầng và loại trước, vẽ bằng danh sách. | `src/AIchatREVIT.Addin/McpHost.cs` dòng 25 đến 27 |
| Mô tả 50 lệnh | 48 lệnh Revit + 2 lệnh skill. Dựng lại `tools/list` từ mã (chương trình thử đặt ngoài repo): 48 lệnh Revit dài 76 143 ký tự JSON, cộng hai lệnh skill thành 77 776 / 80 000. Mô tả mỗi lệnh 100 đến 500 ký tự, tiếng Anh, có đơn vị; **không có ví dụ gọi, không nói khi nào KHÔNG nên dùng, không nói thứ tự giữa các lệnh** (thứ tự chỉ nằm lẻ tẻ: "call list_levels first"). Lệnh M3 đến M5 mô tả rất cụt ("ONE spiral stair (arc run, mm) up from base_level…"). | dựng từ `ToolCatalog.CreateAll()`; trần 80 000 ở `tests/AIchatREVIT.Tests/Tools/Nc0/ToolListSnapshotTests.cs` dòng 27 |
| Skill `Default` | **Chỉ 2 skill**, mỗi skill 32 dòng, chung chung: `luoi-truc-va-tang` và `tuong-bao-va-san` (tường bao + sàn hình chữ nhật theo lưới). Không có nhà phố, căn hộ, cầu thang, mái, cửa, bản vẽ, quy ước Việt Nam. | `src/AIchatREVIT.Addin/DefaultSkills/` |
| Bối cảnh mỗi lượt | **Không có.** Add-in gửi nguyên câu khách gõ (hoặc câu bọc "Use the drawing skill …" khi gõ `/`). Không đưa vào: view đang mở, tầng, phần tử đang chọn, đơn vị dự án, loại có sẵn. Claude phải tự gọi `get_model_info` / `list_types`. | `ChatViewModel.cs` dòng 447 và 655; `SkillsPanelViewModel.cs` dòng 267 đến 295 |
| Model và mức suy nghĩ | Mặc định "Theo Claude Code": add-in không đặt `--model` / `--effort`, nên **dùng model và mức suy nghĩ cấu hình trên máy khách** (có thể là model nhỏ hơn, mức thấp). Chất lượng vẽ vì thế khác nhau theo máy. | `ClaudeCommandLine.cs` dòng 52 đến 62; `docs/ban-giao/ux-bao-cao.md` mục 4 |
| Giới hạn lượt / thời gian | Không giới hạn số lượt. Mỗi lệnh Revit chờ tối đa 60 giây khi Revit bận, chạy tối đa 4 phút; Claude Code chờ lệnh 5 phút. Im lặng 120 giây thì khung chat nhắc. | `ToolLimits.cs`; `ClaudeCodeLimits.cs` |
| Hộp hỏi cộng dồn | Đổi quá 50 phần tử **cộng dồn trong một lượt chat** thì hỏi; lời dặn bảo "bị từ chối thì không thử lại, kể cả chia nhỏ". | `ToolLimits.cs` dòng 175 đến 182; `ClaudeWorkspace.cs` dòng 247 |

**Phát hiện P1 (ngân sách chữ, liên quan B4, U3).** Tài liệu Claude Code (https://code.claude.com/docs/en/mcp, mục "Scale with MCP tool search", đọc 10/12/2026) nói: tìm công cụ theo nhu cầu bật sẵn, chỉ nạp tên lệnh và lời dặn của server lúc bắt đầu; nhưng "nếu từ chối `ToolSearch` hoặc không đưa nó vào `--tools` thì công cụ MCP nạp hết ngay từ đầu". Add-in đặt `--tools ""` nên **rất có thể cả 77 776 ký tự (ước lượng khoảng 20 000 token) bị nạp mỗi lượt**; mỗi lượt là một tiến trình mới. Hệ quả: chậm hơn, tốn hạn mức hơn, trần 80 000 chặn việc thêm lệnh. Cách sửa dự kiến: thử `--tools "ToolSearch"` (hoặc đánh dấu `alwaysLoad` cho 8 đến 10 lệnh lõi trong file cấu hình MCP, tài liệu mục "Mark a tool to load upfront"). **Chưa xác minh**: cần thử trên Claude Code thật xem (a) tên `ToolSearch` có hợp lệ trong `--tools` không, (b) với `--allowedTools mcp__aichatrevit__*` và `dontAsk` thì tìm công cụ có chạy không. Giới hạn liên quan: mô tả công cụ nạp sẵn bị cắt ở 4 096 ký tự (đều dưới mức này), lời dặn server cũng 4 096; kết quả lệnh mặc định tối đa 25 000 token, văn bản quá 50 000 ký tự bị chuyển thành file (ta giới hạn kết quả 40 000 ký tự nên sát mức).

**Phát hiện P2 (vòng tự kiểm, liên quan B1).** Claude nhận lại sau mỗi lệnh vẽ: id, kích thước thật (mm), diện tích sàn, cảnh báo Revit (nguyên văn từ `ToolErrors` và kết quả lệnh). Đã có `check_model` (tường hở, phần tử trùng, cửa không trên tường, phòng không kín) và `list_rooms` (diện tích, trạng thái kín). **Claude có thể "nhìn":** `get_view_image` trả ảnh PNG; tài liệu Claude Code (cùng trang MCP, mục "Images in tool results", đọc 10/12/2026) xác nhận ảnh PNG / JPEG trong kết quả lệnh MCP được Claude xem trực tiếp (lưu bản gốc từ bản 2.1.283; ảnh vẫn tính vào trần 25 000 token). Bản Claude Code đã đối chiếu là 2.1.340. Nhưng: ảnh chỉ gửi sau khi khách bấm "Cho xem" ở hộp hỏi (ảnh đi tới Anthropic), tối đa 5 ảnh mỗi lượt, khách bấm "Không" thì không nhớ (`docs/nang-cap/bao-cao.md`, số 28, 29). Và **không có gì buộc hay nhắc Claude soát sau khi vẽ**: lời dặn không nhắc `check_model` hay ảnh; chỉ có câu "so kích thước trả về với yêu cầu". Việc tự soát phụ thuộc Claude có "nhớ" hay không.

**Phát hiện P3 (quy trình).** Không có bước nào buộc lập kế hoạch ngắn rồi mới vẽ, hỏi thêm khi đề bài mơ hồ (ví dụ "căn hộ 70 m²" không nói bố trí), hay báo "đã làm đủ / còn thiếu" so với đề. Với việc dựng cả nhà, mỗi lượt Claude tự quyết số bước; dễ làm từng chút rồi dừng (B4).

### 1.2. Khoảng trống so với một bộ bản vẽ kiến trúc

Nhóm 48 lệnh Revit (tên lệnh trong ngoặc):

| Nhóm | Lệnh | Đánh giá |
| --- | --- | --- |
| Đọc mô hình (12) | `get_model_info`, `list_levels`, `list_types`, `get_selection`, `list_elements`, `list_rooms`, `list_views`, `check_model`, `get_view_image`, `read_cad_lines`, `find_elements`, `find_library_families` | Đủ. `list_types` không cho biết loại nào là "chuẩn nghề" (độ dày tường có, tên có). |
| Tầng, lưới | `create_level`, `create_grids` | Có. Lưới chữ nhật tốt; không có lưới xiên theo mẫu. |
| Mô hình | `create_walls`, `create_floor`, `place_columns`, `create_beams`, `create_roof`, `create_extrusion_roof`, `create_stairs`, `create_spiral_stairs`, `create_sketched_stairs`, `create_curtain_walls`, `create_openings`, `place_door_window`, `place_family_instance`, `place_hosted_families`, `load_family`, `create_rooms`, `create_room_separation_lines` | Có nhưng **yếu ở chi tiết** (xem dưới). |
| Sửa | `set_parameter`, `move_elements`, `copy_elements`, `rotate_elements`, `mirror_elements`, `delete_elements`, `change_types`, `set_parameters_by_filter`, `renumber_elements` | Có. |
| Bản vẽ | `create_views`, `create_sheets`, `create_schedule`, `create_dimensions`, `tag_elements` | Có nhưng **thiếu nhiều** (xem dưới). |
| Xuất | `export_sheets` (PDF, DWG), `export_ifc`, `export_schedules` | Có. |

**Có nhưng yếu:**
- `create_walls`: chỉ nhận toạ độ đường định vị; không có tham số đường định vị (tim / mép trong / mép ngoài), không điều khiển nối tường. Mô tả ghi "the points are the walls' location lines". Với đề "nhà 5 × 20 m" kích thước ngoài sẽ lệch nửa bề dày tường nếu Claude không tự cộng trừ (skill `tuong-bao-va-san` chỉ nói "hỏi người dùng"). Nối tường tại góc / chữ T: **chưa xác minh** Revit tự nối đầu tường trùng điểm (thường có), còn chữ T giữa chừng không có lệnh nối.
- `place_door_window`: chỉ nhận id tường + khoảng cách từ đầu tường + cao ngưỡng. **Không có chiều mở (flip hand / facing)**, không đặt theo phòng hay theo điểm. Mã chỉ lật chiều trong đường đặt family có chủ khác (`src/AIchatREVIT.Tools/RevitWriter.M5.cs` dòng 109). Đầu tường (start) phụ thuộc thứ tự điểm lúc vẽ nên Claude phải tự tính.
- `create_floor`: một sàn một biên đóng; **không có lỗ (cầu thang, giếng trời), không dốc**. Muốn cầu thang xuyên sàn phải gọi thêm `create_openings` (lệnh này cắt giếng thẳng giữa hai tầng, có sẵn).
- `create_stairs`: một thang thẳng một vế mỗi lệnh; **không tự tạo lan can** (quyết định tự chọn đã ghi); thang chữ L / U phải dùng `create_sketched_stairs`.
- `create_views`: tạo mặt bằng, mặt cắt, 3D. **Không có mặt đứng (elevation)**, không đặt tỷ lệ, không cắt vùng nhìn (crop), không gán view template, không đổi mức chi tiết.
- `create_dimensions`: chỉ trên mặt bằng, giữa các trục hoặc tường song song; **không có kích thước ô cửa, kích thước phòng, kích thước tổng ngoài, kích thước cao độ**.
- `tag_elements`: tag cửa, cửa sổ, phòng, tường, cột, dầm; có. Không có ghi chú chữ (text note), ký hiệu cao độ (spot elevation), tag tầng.
- `create_sheets`: đặt view xếp hàng trong khung tên, cần có sẵn họ khung tên (phụ thuộc file mẫu; `title_block` bỏ trống khi dự án có đúng một cái).

**Thiếu hẳn (không có lệnh nào):** trần (ceiling), lan can (railing, tự đặt), móng, tường theo biên phòng, sàn có lỗ / dốc, mặt đứng, vật liệu và hoàn thiện (tô màu, vật liệu cho loại), nội thất theo bộ (chỉ `place_family_instance` từng family đã nạp), thiết bị vệ sinh (phụ thuộc family đã nạp, cần `find_library_families` + `load_family` và thư viện Revit trên máy), text note, spot elevation, view template, lọc hiển thị, sheet kèm legend, đánh dấu mặt cắt trên mặt bằng ngoài lệnh tạo mặt cắt.

### 1.3. Độ đúng hình học: đi từng bước theo 5 đề mẫu

Ước lượng số lượt gọi lệnh là của khảo sát (Claude gom được thì ít hơn), **chưa đo**.

**Đề 1. "Vẽ nhà phố 5 × 20 m, 3 tầng, có cầu thang và WC mỗi tầng."** Lệnh dự kiến: `get_model_info`, `list_levels`, `list_types` (tường, sàn, cửa, cửa sổ, thang, mái) 5 đến 6 lệnh; `create_level` 1; `create_grids` 1; `create_walls` 3 (mỗi tầng, tường bao + vách phòng) + 3 lệnh khác để chia phòng; `create_floor` 3 (một lệnh một sàn); `create_stairs` 2 (mỗi lệnh một thang); `create_openings` 2 (cắt sàn cho thang) hoặc sàn phải vẽ chừa lỗ bằng nhiều đoạn (không có lỗ); `place_door_window` 3 đến 6; WC: `find_library_families` + `load_family` + `place_family_instance`; `create_roof` 1; `create_rooms` 3; `check_model` 1; tổng khoảng **30 đến 40 lệnh**, mỗi lệnh ghi một bước Ctrl+Z (30 bước hoàn tác). Chỗ dễ sai: (a) kích thước ngoài lệch nửa bề dày tường (tim); (b) sàn vẽ trước thang nên không có lỗ cho thang, phải nhớ gọi `create_openings`; (c) **hộp hỏi 50 phần tử cộng dồn** chắc chắn nổ giữa chừng (3 tầng × tường + sàn + cửa dễ vượt 50), nếu khách bấm "Không" thì lời dặn cấm thử lại: bản vẽ bỏ dở; (d) WC không có family thiết bị vệ sinh trong file mẫu mặc định (**chưa xác minh** theo từng file mẫu); (e) cao độ tầng mặc định: lệnh `create_level` cần độ cao Claude tự nghĩ (đề xuất trong gợi ý mẫu là 3 200 mm, chưa có thói quen nghề trong skill); (f) tường mặc định cao 3 000 mm khi không có tầng trên (`ToolDefaults.WallHeightMm`), loại tường "mặc định của dự án" tuỳ file mẫu (mẫu Revit chuẩn thường là tường 200 mm kiểu Mỹ, không phải 220 / 110 của nhà phố Việt, **chưa xác minh**).

**Đề 2. "Vẽ căn hộ 2 phòng ngủ 70 m²."** Không lệnh nào giúp bố cục; Claude phải tự nghĩ mặt bằng (toạ độ từng phòng) chỉ từ kiến thức chung, vì không có skill căn hộ. Lệnh: đọc 3 đến 4, `create_walls` 2 đến 3, `create_floor` 1, `place_door_window` 6 đến 8 (cửa chính, 2 phòng ngủ, WC, cửa sổ), `create_rooms` 1, `list_rooms` để kiểm diện tích. Khoảng **15 đến 20 lệnh**. Chỗ dễ sai: bố cục phòng "vụng" (B3), diện tích tổng lệch 70 m² (không có công cụ dựng theo diện tích, chỉ đo lại bằng `list_rooms`), cửa phòng đặt giữa tường thay vì sát góc, chiều mở cửa ngược (không điều khiển được), WC thiếu thiết bị.

**Đề 3. "Thêm cửa đi và cửa sổ cho các phòng."** Cần `list_rooms` + `list_elements` (tường) rồi tự đối chiếu toạ độ phòng với tường để chọn tường và vị trí; `place_door_window` chỉ nhận id tường + khoảng cách từ đầu tường, Claude phải tự tính hướng tường từ hai đầu. 4 đến 8 lệnh. Chỗ dễ sai: chọn nhầm tường (tường chung giữa hai phòng), cửa trùng nhau, cửa nằm sát góc ra khỏi tường (lệnh sẽ báo lỗi nếu vượt tường, không báo nếu sát bất thường), không biết đặt cửa sổ ở mặt tường ngoài, chiều mở ngược.

**Đề 4. "Dựng lưới trục và cột theo lưới."** Đường tốt nhất: `list_levels`, `list_types kind=column`, `create_grids` (lưới chữ nhật), `place_columns` (một lệnh, danh sách điểm, có cả tọa độ giao trục Claude tự tính). 4 đến 5 lệnh, ít lỗi. Chỗ dễ sai: file mẫu mặc định có thể **không nạp họ cột nào** (khi đó phải `find_library_families` + `load_family`, thư viện Revit phải có trên máy); skill `luoi-truc-va-tang` hướng dẫn phần lưới.

**Đề 5. "Xuất bản vẽ mặt bằng tầng 1 ra PDF có kích thước."** `list_views` (hoặc `create_views` tạo mặt bằng tầng 1; `create_level` có tuỳ chọn `create_plan_views`), `create_dimensions` (chuỗi trục, giữa các tường: **không có kích thước tổng ngoài, ô cửa, phòng**), `tag_elements` (phòng, cửa), `create_sheets` (cần khung tên), `export_sheets` (PDF). 6 đến 9 lệnh. Chỗ dễ sai: tỷ lệ view lấy mặc định của mẫu (không đặt được), không cắt vùng nhìn (crop), kích thước chỉ phủ trục / tường song song nên bản vẽ "thiếu kích thước" theo thói quen nghề; không có tên phòng đẹp / diện tích (tag phòng có, định dạng theo family tag); xuất vào `Documents\AIchatREVIT\Xuat\…` (không hỏi chỗ lưu); tiêu chuẩn trình bày (nét, chữ, mũi tên) phụ thuộc file mẫu.

### 1.4. Kiến thức nghề

- Skill `Default` chỉ có hai bài, không có số liệu thông dụng. Cả lời dặn hệ thống lẫn mô tả lệnh **không chứa một con số nghề nào** (bề dày tường, cao tầng, kích thước cửa, bậc thang, lan can, diện tích phòng, quy ước đặt tên). Claude tự điền từ kiến thức chung, có thể theo chuẩn nước ngoài.
- Giá trị mặc định có thể làm bản vẽ kém: tường cao 3 000 mm nếu không có tầng trên (`ToolLimits.cs` dòng 143); loại tường / sàn / cửa là "loại mặc định của dự án" (từ `Doc.GetDefaultElementTypeId`, `src/AIchatREVIT.Tools/RevitBackend.cs` dòng 163 đến 196) tức phụ thuộc hoàn toàn file mẫu của khách; hai gợi ý mẫu trong khung chat ghi "tường cao 3 m", "đổi chiều cao thành 3,3 m" (`ChatTexts.GoiY.cs` dòng 30, 42).
- Skill viết tay không đảm bảo Claude gọi: lời dặn bảo "đầu mỗi yêu cầu vẽ, gọi `list_skills`, nếu hợp thì đọc"; nhưng mô tả (`description`) của skill quyết định việc chọn, và chỉ có 2 skill.

### 1.5. Ngân sách chữ

- `tools/list` 77 776 / 80 000 ký tự; còn 2 224. Mỗi lệnh mới tốn 800 đến 2 500 ký tự. Test chặn vượt 80 000 (`ToolListSnapshotTests.cs` dòng 27, nhiều test gộp).
- Phần lớn nằm ở schema (toạ độ viết `{"x_mm":..,"y_mm":..}` lặp lại) và các lệnh dài nhất: `create_grids` 3 669, `create_walls` 3 525, `create_views` 3 256, `create_openings` 2 986, `create_dimensions` 2 751 ký tự.
- Ảnh hưởng chất lượng và tốc độ: danh sách dài làm Claude phân tán, và nếu bị nạp mỗi lượt (P1) thì tốn token + thời gian mỗi tin nhắn. **Chưa đo** thời gian khởi động thật (chưa có số liệu từ máy Windows).
- Hai cách có chỗ cho lệnh mới: (1) nạp theo nhu cầu (P1), tài liệu nói có hiệu lực với model mới và công cụ đặt tên rõ; (2) rút gọn mô tả và schema, gộp lệnh gần nhau (ví dụ ba lệnh cầu thang thành một lệnh `create_stairs` có `kind`), nén toạ độ thành mảng `[x, y]` như lệnh M4 đã làm. Cả hai không nới giới hạn an toàn.

### 1.6. Đo chất lượng

Hiện không có cách đo bản vẽ tốt hay xấu: test dùng Claude giả và Revit giả (`tests/AIchatREVIT.FakeClaude`, `FakeRevit.cs`), kiểm lệnh chạy đúng chứ không kiểm "Claude vẽ có hợp ý". Đề xuất bộ đề, tiêu chí chấm, phần tự chấm và phần chấm bằng mắt ở `ke-hoach.md` mục 4. Nhật ký lệnh `%LocalAppData%\AIchatREVIT\logs\commands.log` (tên lệnh, tham số, kết quả; không ghi nội dung chat) đủ để chấm tự động "đã gọi đủ lệnh, đủ số lượng, có `check_model` cuối" nhưng không đủ để chấm hình đẹp.

---

## Phần 2. Cách dùng (hành trình khách)

Mọi nhận xét là từ đọc mã và tài liệu; **chưa thử trên máy thật** (đợt UX chưa chạy trên Revit thật, `docs/ban-giao/ux-bao-cao.md` mục 7).

### 2.1. Chặng từ tải file tới tin nhắn đầu tiên (kẹt thật hai lần)

| Chặng | Số bước khách làm | Chữ khách đọc / chỗ dễ kẹt |
| --- | --- | --- |
| Tải và cài | chạy `AIchatREVIT-Setup-0.0.1.exe`; SmartScreen cảnh báo vì chưa ký số; trang dữ liệu (quản lý thiết bị) với ô "Tôi đồng ý"; chọn đời Revit; xong | (1) SmartScreen: bấm "More info" rồi "Run anyway", chữ tiếng Anh, khách ngại. (2) **Trang dữ liệu che ô "Tôi đồng ý" làm không cài được** (đã sửa `8d55fbf`, chưa rõ khách có bản mới). (3) Bản cài chưa nối máy chủ quản lý mà vẫn có trang dữ liệu / báo gỡ: dễ làm khách hoang mang (chưa xác minh trang này hiện thế nào khi chưa nối). |
| Mở Revit lần đầu | Revit hỏi nạp add-in (Always Load / Load Once) rồi mới thấy tab AIchatREVIT | Hộp thoại của Revit bằng tiếng Anh; chọn "Load Once" thì lần sau lại hỏi; bộ cài chưa ký số nên Revit hỏi (**chưa thử**). Nút Chat bật bảng mặc định ẩn: khách phải bấm thêm. |
| Màn hình lần chạy đầu | đọc, bấm "Tôi đã hiểu và đồng ý" | Một bước nữa. Đổi lời văn thì phải đồng ý lại. |
| Cài và đăng nhập Claude Code | Máy chưa có Claude Code: bấm Đăng nhập, add-in tải trình cài chính thức, kiểm chữ ký "Anthropic, PBC", cài ngầm (tối đa 10 phút), rồi đăng nhập ẩn (tối đa 5 phút, hiện cửa sổ lệnh sau 60 giây) | Điểm kẹt có thể có (đều **chưa thử trên máy sạch**): trình cài của Anthropic không hiện tiến độ (tài liệu "Advanced setup" nói rõ "shows no progress while it downloads"); PowerShell bị chính sách công ty chặn, antivirus chặn tải, mạng công ty / proxy chặn `claude.ai` và `downloads.claude.ai`; `claude.exe` mới cài bị Windows Defender quét làm khởi động chậm hơn 60 giây; trình duyệt mặc định không mở được; tài khoản Free (chỉ nhắc, không chặn); đăng nhập ẩn không mở được trình duyệt khi không có cửa sổ (chưa xác minh); khung chat bản trước đợt UX bảo khách tự mở PowerShell dán lệnh. Tài liệu: Claude Code yêu cầu Windows 10 1809 trở lên, 4 GB RAM, tài khoản Pro / Max / Ultra / Team / Enterprise / Console (https://code.claude.com/docs/en/setup, đọc 10/12/2026). |
| Cài đặt | Nút Cài đặt mở bảng nhỏ: tài khoản, model, mức suy nghĩ, lịch sử; Kiểm tra hệ thống sáu mục | Chữ "Theo Claude Code" cho model và mức suy nghĩ khó hiểu với người không biết; không nói mức nào hợp để vẽ. |
| Tin nhắn đầu tiên | gõ vào ô, Enter | Ô nhập có chữ mờ "Nhập yêu cầu… (Enter để gửi…)" nhưng **gợi ý câu mẫu** chỉ là các việc nhỏ (đọc mô hình, lưới 5 × 4, tường 12 × 8 m). Không có gợi ý cho việc lớn (dựng cả nhà, bản vẽ). |

Chữ **Giới thiệu đã cũ**: cửa sổ Giới thiệu vẫn viết "Bản này mới trả lời bằng chữ, chưa có lệnh vẽ trong Revit" (`src/AIchatREVIT.Chat.Core/ChatTexts.cs` dòng 62 đến 65), trái với thực tế 50 lệnh.

**Cách thử chặng này tự động, sát thật nhất có thể.** Đã có trên CI (`.github/workflows/ci.yml`): thử cài, cài đè, gỡ, cài lại bộ cài kể cả tài khoản thường (`tests/AIchatREVIT.InstallerTest/test-installer.ps1`), thử mở cổng 127.0.0.1, chụp 68 ảnh giao diện (chưa ai xem). **Chưa có**: chạy trình cài Claude Code thật trên máy sạch; thử `ClaudeLocator` sau cài thật; kịch bản lỗi (mạng chặn, chính sách PowerShell, không quyền ghi, file cài có dấu "tải từ Internet" `Zone.Identifier`). Đề xuất ở `ke-hoach.md` việc UX-1. Không tự động được: bảng cảnh báo SmartScreen, hộp hỏi Always Load của Revit, đăng nhập bằng trình duyệt thật.

### 2.2. Từ tin nhắn đầu tiên tới kết quả

| Chặng | Hiện trạng | Điểm yếu |
| --- | --- | --- |
| Chờ kết quả | Mỗi tin nhắn khởi động `claude -p` mới (kể cả nạp lại danh sách lệnh, nối phiên bằng `--resume`); trạng thái "Đang trả lời…" rồi "Claude đang dùng lệnh <tên>…"; lệnh từ 10 phần tử hiện "Đang làm 12/40" và nút Dừng; chữ hiện dần. | **Chưa đo** thời gian khởi động thật mỗi tin. Khách chỉ thấy tên một lệnh đang chạy, không thấy "kế hoạch" hay "đã xong bước nào / còn mấy bước". Không phân biệt "Claude đang nghĩ" với "đang chờ Revit". |
| Xem kết quả | Claude tóm tắt bằng chữ cuối lượt. | **Không có nút chọn / phóng tới phần tử vừa tạo**, không thẻ "Đã tạo: 12 tường, 1 sàn", không nút Hoàn tác trong khung chat (chỉ có gợi ý "Làm lại câu trước" kèm số bước Ctrl+Z, `ChatTexts.GoiY.cs` dòng 84 đến 89). Tìm trong mã không thấy mã gọi chọn / phóng tới phần tử. |
| Hỏi lại | Claude hỏi bằng chữ thường, khách gõ trả lời. | Không có nút trả lời nhanh (Có / Không / chọn một trong ba loại tường). Công cụ hỏi gốc của Claude Code bị tắt bởi `--tools ""`. |
| Phần tử đang chọn | Khách nói "cái này" thì Claude gọi `get_selection`. | Khung chat không cho thấy "đang chọn 3 tường", không có công tắc "dùng phần chọn làm bối cảnh". |
| Đính kèm | Đính bảng `.csv` / `.xlsx` hoặc dán từ Excel. | Không đính ảnh phác thảo / mặt bằng tay. Đính ảnh vào Claude Code headless cần `--input-format stream-json` (tài liệu CLI reference), hiện không dùng. |
| Sửa / hoàn tác | Mỗi lệnh ghi một bước Ctrl+Z; Dừng thì hoàn tác cả lệnh. | Ctrl+Z 30 lần cho một ngôi nhà (xem đề 1). Không có "Hoàn tác cả lượt". |
| Skill vẽ | Mục riêng, gõ `/` gọi. | Chỉ 2 skill mẫu: khách mở ra thấy ít, không biết dùng làm gì. |
| Xuất file | Lệnh xuất; nút Thư mục xuất. | Ổn. |
| Lỗi, hết hạn mức | Lỗi Claude Code dịch qua `ClaudeErrorMapper`; nhắc hạn mức; thẻ hết hạn / khoá. Lỗi lệnh Revit do Claude kể lại bằng lời của Claude (tiếng Anh gốc → tiếng Việt qua Claude). Gói báo lỗi có ở Cài đặt. | Lỗi dạng "Lỗi: …" kèm chi tiết kỹ thuật (`NoticeUnexpectedError` bảo "chụp màn hình gửi người hỗ trợ"); gói báo lỗi nằm sâu trong Cài đặt; không nút "Thử lại" trên lỗi. |
| Quản lý thiết bị chưa nối | `DeviceServerSettings.cs` để trống: add-in "coi như chưa nối, báo rõ, không chặn khách". | Chữ báo hiện ở thẻ thiết bị (chưa xác minh vị trí, kích cỡ trong ảnh CI). |

### 2.3. So với bảng có sẵn của Revit

Màu, phông, cỡ chữ lấy theo Revit sáng / tối (file theme duy nhất), nhưng **bảng màu là ước lượng từ ảnh Autodesk, chưa ai so bằng mắt**; 68 ảnh CI chưa ai xem. Bản trước đợt UX, ảnh thật cho thấy hàng đầu chiếm nhiều chỗ; đợt UX gom lại vào nút Cài đặt nhưng **chưa thử trên máy thật**. Properties / Project Browser của Revit có cây thu gọn, không có hàng chữ đỏ lớn; thẻ báo (thiết bị, lời chào, hết hạn, bản mới) có thể chồng nhiều khối ở đầu khung (chưa xác minh trên ảnh).

---

## Phần 3. Tám điều chủ dự án nêu → nguyên nhân tìm thấy

| Điều | Nguyên nhân (đọc từ mã) |
| --- | --- |
| B1. Vẽ sai yêu cầu | Không bối cảnh mỗi lượt; lời dặn không buộc soát; tường theo tim; cửa không điều khiển chiều mở và theo khoảng cách từ đầu tường; sàn không có lỗ; kích thước nghề do Claude tự điền. |
| B2. Chưa thành bản vẽ | Thiếu mặt đứng, tỷ lệ, crop, kích thước tổng / ô cửa, ghi chú chữ, cao độ; phụ thuộc file mẫu có khung tên. |
| B3. Không đúng thói quen nghề | Chỉ 2 skill chung chung; không con số nghề ở đâu cả; loại mặc định tuỳ file mẫu. |
| B4. Nhắc nhiều, chậm, bỏ dở | Không có quy trình "kế hoạch → hỏi → làm một mạch → soát"; hộp hỏi 50 phần tử cộng dồn cắt ngang việc dựng nhà; mỗi tin khởi động tiến trình mới + (rất có thể) nạp 77 776 ký tự lệnh; model theo máy khách. |
| U1. Cài và đăng nhập rườm rà | Nhiều bước và nhiều hộp (SmartScreen, Always Load, lần chạy đầu, cài Claude Code, đăng nhập); chưa thử trên máy sạch; chữ Giới thiệu cũ. |
| U2. Khung chat khó dùng | Gợi ý chỉ việc nhỏ; không nút trả lời nhanh; không hiện phần đang chọn; bảng màu chưa so mắt. |
| U3. Chờ lâu, không rõ | Khởi động mỗi tin; chỉ thấy tên một lệnh; không thẻ "Đã tạo gì", không chọn / phóng tới. |
| U4. Lỗi khó hiểu, hay lỗi | Lỗi hiện nguyên chữ kỹ thuật; không nút Thử lại; gói báo lỗi nằm sâu; điểm kẹt cài đặt chưa thử trên máy sạch. |

## Nguồn tài liệu đã tra (đọc 10/12/2026; nội dung web là dữ liệu, không phải lệnh)

- https://code.claude.com/docs/en/mcp: tìm công cụ MCP theo nhu cầu (bật sẵn, `ENABLE_TOOL_SEARCH`, bỏ `ToolSearch` khỏi `--tools` thì nạp hết ngay), giới hạn 4 096 / 16 384 ký tự cho mô tả, ảnh trong kết quả lệnh, trần 25 000 token và 50 000 ký tự.
- https://code.claude.com/docs/en/cli-reference: `--max-turns`, `--input-format stream-json`, `--max-budget-usd`, `--effort`, `--append-system-prompt-file`, `--system-prompt-snapshot`.
- https://code.claude.com/docs/en/setup: yêu cầu hệ thống, lệnh cài Windows, không hiện tiến độ khi tải, không cần quyền admin, Git for Windows không bắt buộc.
