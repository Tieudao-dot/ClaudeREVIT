# Kế hoạch nâng cấp tối đa bộ lệnh vẽ

*11/12/2026. Viết cho cậu, đọc được trên điện thoại. Cậu dặn: "nâng cấp tối đa cho tool vẽ đi cho tớ. lên plan và báo cáo lại tớ". Đây là kế hoạch, chưa viết mã. Chi tiết kỹ thuật từng lệnh, từng hàm Revit API và ước lượng ký tự: `docs/cai-thien/lenh-ve-chi-tiet.md` (gọi tắt "phụ lục"). Kế hoạch chung: `docs/cai-thien/ke-hoach.md`.*

**Cách tớ kiểm Revit API:** cài gói tham chiếu `Nice3point.Revit.Api.*` của cả bốn đời (2024, 2025, 2026, 2027) rồi viết chương trình nháp ngoài repo, đọc từng lớp / hàm trong file `RevitAPI.dll` của từng đời (khoảng 150 truy vấn). Hàm nào ghi "có" nghĩa là tớ đã thấy chữ ký hàm trong gói của đời đó. Chưa chạy trên Revit thật, nên hành vi (hình học đúng hay không) phần lớn vẫn "chưa xác minh" (mục 9).

---

## 1. Tóm tắt một trang

**Hiện có:** 48 lệnh Revit + 2 lệnh skill = 50 lệnh, dài 77 776 / 80 000 ký tự. Làm được: tầng, lưới, tường, sàn, cột, dầm, mái, cầu thang, cửa, phòng, view, sheet, bảng thống kê, kích thước trục / tường, tag, kiểm lỗi, xuất PDF / DWG / IFC / Excel. Chưa làm được: trần, lan can, móng, mặt đứng, ghi chú chữ, kích thước ô cửa, loại tường theo nghề Việt Nam (220 / 110), chiều mở cửa, sàn có lỗ cầu thang, hoàn tác cả ngôi nhà một lần.

**Phát hiện mới so với bản khảo sát** (đã kiểm trong mã): file cấu hình MCP của add-in **đã ghi sẵn `alwaysLoad: true` cho cả server** từ giai đoạn 3. Nghĩa là dù thêm công cụ tìm lệnh, Claude Code vẫn nạp hết lệnh mỗi lượt. Muốn nạp theo nhu cầu phải sửa **cả ba chỗ**: bỏ cờ này, đánh dấu từng lệnh lõi, và bật công cụ tìm lệnh (mục 4.1).

**Sẽ có (đề xuất):** 36 lệnh mới và nâng cấp 29 lệnh cũ; gộp 3 lệnh cầu thang / mái thành lệnh có `kind`; 18 lệnh giữ nguyên. Tổng khoảng 83 lệnh (81 Revit + 2 skill). Mục tiêu: từ một câu, Claude dựng **bộ hồ sơ nhà ở hoàn chỉnh** (mục 2), ít lượt, ít lỗi.

**Ba việc lợi nhất cho chất lượng** (theo tớ):
1. **Lệnh "thông minh" tự tính toạ độ**: dựng tường từ danh sách phòng (tự gộp tường chung, đúng kích thước thông thủy), đặt cửa theo "giữa phòng A và B", cột theo giao điểm lưới. Claude hết phải tự cộng trừ nửa bề dày tường.
2. **Loại tường / sàn theo nghề** (tạo loại 220 / 110 nhiều lớp ngay trong dự án) và **tường theo mép**.
3. **Gộp bước**: lệnh `run_steps` làm nhiều lệnh trong một lần, một bước Ctrl+Z, hoặc cả lượt hoặc không gì cả.

**Mấy đợt:** 4 đợt (khoảng 44 lượt agent), mỗi đợt tối đa 3 luồng viết song song, mỗi luồng có agent test riêng. Đợt 5 (điện nước, điều hoà, kết cấu chi tiết) để bản sau.

**Cần cậu làm:** trả lời 7 câu ở mục 8; duyệt bảng số mục 7; thử trên Revit thật sau mỗi đợt (checklist tớ sẽ viết); thử một lần Claude Code thật với cờ nạp theo nhu cầu (việc đầu tiên, vì cả bộ lệnh lớn dựa vào nó); nếu có, gửi tiêu chuẩn kích thước của công ty.

---

## 2. Đích "tối đa" và phạm vi

**Đích đo được:** một bộ hồ sơ kiến trúc nhà ở dân dụng (nhà phố, biệt thự nhỏ, căn hộ) dựng từ lời yêu cầu, gồm:
- mô hình đủ thành phần, đúng kích thước: tầng, lưới, móng, cột, dầm, tường (loại đúng nghề), sàn (lỗ thang), trần, cửa (đúng chiều mở), cầu thang + lan can, ban công, mái, phòng, nội thất / thiết bị vệ sinh, sân;
- mặt bằng từng tầng, **4 mặt đứng, mặt cắt**, 3D, có kích thước 3 lớp (tổng, trục, ô cửa), tên phòng + diện tích, cao độ, ghi chú;
- sheet có khung tên, danh mục bản vẽ, bảng thống kê cửa / phòng / vật liệu;
- xuất PDF / DWG / IFC;
- **ít lượt**: nhà phố 3 tầng ≤ 25 lệnh (hiện ước 30 đến 40), **tối đa 3 bước Ctrl+Z** (hiện khoảng 30);
- **ít lỗi**: bộ 12 đề chuẩn (`ke-hoach.md` mục 5) thêm đề 13 "hồ sơ nhà phố hoàn chỉnh" để chấm trước / sau.

| Phạm vi | Quyết định | Vì sao |
| --- | --- | --- |
| Kiến trúc | **Làm đủ** (đợt 1 đến 4) | Đúng mục tiêu |
| Kết cấu cơ bản (cột, dầm, móng, sàn) | **Làm** (đợt 3) | API có đủ; chỉ dựng hình, không tính kết cấu |
| Nội thất, thiết bị vệ sinh | **Làm** (đặt theo bộ, đợt 3) | Phụ thuộc family có trong máy (mục 4.5) |
| Sân, địa hình | **Làm mức đơn giản** (đợt 3): nền phẳng, vài điểm cao độ | API địa hình đổi tên giữa các đời (mục phụ lục D) |
| Điện nước, điều hoà (MEP) | **Để bản sau** (đợt 5) | API có (ống, ống gió, dây), nhưng file mẫu kiến trúc thường không có loại ống / dây; cần file mẫu MEP và cách bố trí hệ thống riêng |
| Cốt thép, kết cấu chi tiết, thép hình | Không làm | Ngoài mục tiêu hồ sơ kiến trúc nhà ở |

---

## 3. Bảng tổng

| Nhóm | Lệnh hiện có | Nâng cấp | Gộp vào lệnh khác | Giữ nguyên | **Lệnh mới** |
| --- | --- | --- | --- | --- | --- |
| Đọc mô hình | 12 | 8 | 0 | 4 | **3** (`summarize_model`, `measure_elements`, `resolve_points`) |
| Tầng, lưới | 2 | 1 | 0 | 1 | 0 |
| Dựng mô hình | 17 | 12 | 3 | 2 | **10** (trần, lan can, móng, ban công, dốc, sân, bậc tam cấp, `create_room_layout`, `place_openings_by_room`, `place_in_room`) |
| Sửa | 9 | 3 | 0 | 6 | **8** (căn gióng, sửa tường, sửa cửa, nối, đổi biên, đổi tầng gốc, ghim, nhóm) |
| Bản vẽ | 5 | 5 | 0 | 0 | **9** (cài đặt view, view template, hiển thị, chữ, cao độ, kích thước tự động, tô màu phòng, nét chi tiết, revision) |
| Xuất | 3 | 0 | 0 | 3 | 0 |
| Skill | 2 | 0 | 0 | 2 | 0 |
| Vật liệu và loại | 0 | 0 | 0 | 0 | **2** (`create_material`, `create_type`) |
| Tương tác | 0 | 0 | 0 | 0 | **3** (`ask_user`, `focus_elements`, `open_view`) |
| Gộp bước | 0 | 0 | 0 | 0 | **1** (`run_steps`) |
| **Cộng** | **50** | **29** | **3** | **18** | **36** |

Ba lệnh gộp: `create_spiral_stairs` và `create_sketched_stairs` vào `create_stairs` (có `kind`); `create_extrusion_roof` vào `create_roof`. Tên cũ giữ làm bí danh một bản rồi bỏ, để skill và nhật ký cũ không vỡ.

**Ước lượng chữ gửi Claude:** bộ tối đa khoảng **134 000 ký tự** (khoảng 120 đến 150 nghìn) nếu nạp hết, gấp 1,7 lần hiện nay. Vì vậy nền nạp theo nhu cầu (mục 4.1) là điều kiện bắt buộc.

---

## 4. Nền phải làm trước

### 4.1 Ngân sách chữ `tools/list` (hiện 77 776 / 80 000)

Tài liệu Claude Code (trang MCP, đọc 11/12/2026) nói: tìm lệnh theo nhu cầu bật sẵn, chỉ nạp **tên lệnh và lời dặn của server** lúc đầu, lệnh nào cần mới nạp mô tả; lệnh đánh dấu `"anthropic/alwaysLoad": true` trong `_meta` thì nạp sẵn (từ Claude Code 2.1.285; máy cloud có 2.1.345). Nhưng "nếu bỏ công cụ tìm lệnh khỏi `--tools` thì lệnh MCP nạp hết" và cờ `alwaysLoad` ở cấp server cũng ép nạp hết.

**Hiện trạng (kiểm trong mã):** `--tools ""` + `"alwaysLoad": true` ở cấp server: nạp hết mỗi lượt (khoảng 20 000 token).

| Phương án | Chữ nạp mỗi lượt (ước) | Cần sửa gì | Rủi ro |
| --- | --- | --- | --- |
| Hiện nay, 50 lệnh | 77 800 ký tự (khoảng 20 000 token) | không | Hết chỗ thêm lệnh |
| Bộ tối đa, nạp hết, không tối ưu | khoảng 147 000 (38 000 token) | không | Chậm, tốn hạn mức mỗi tin: **không chấp nhận** |
| Bộ tối đa, nén + gộp, nạp hết | khoảng 134 000 (34 000 token) | nén, gộp | Vẫn quá nặng |
| **A. Nạp theo nhu cầu (chính)** | **khoảng 25 000 (6 500 token)**: 10 lệnh lõi + tên mọi lệnh + lời dặn server | (1) bỏ `alwaysLoad` ở cấp server; (2) đánh `_meta` cho 10 lệnh lõi; (3) `--tools "ToolSearch"`; (4) lời dặn server liệt kê tên lệnh theo nhóm việc (dưới 4 096 ký tự, giới hạn của Claude Code) để Claude gọi tìm đúng tên một lần | **Chưa xác minh**: tên `ToolSearch` có hợp lệ trong `--tools`, có chạy với `dontAsk`, tìm một lần đủ chưa. Cần thử Claude Code thật |
| B. Gói theo việc (dự phòng) | 45 000 đến 60 000 mỗi gói | add-in lọc `tools/list` theo gói (Dựng mô hình / Bản vẽ), chọn theo nút trên khung chat hoặc tự đoán từ câu | Claude không thấy lệnh ngoài gói; nút chọn thêm một thao tác |
| C. Lệnh nạp nhóm (dự phòng 2) | khoảng 25 000 + nhóm đã nạp | lệnh `enable_tools(nhóm)` rồi thông báo `list_changed` (Claude Code làm mới danh sách cả ở chế độ `-p`, theo tài liệu) | MCP server tự viết hiện chưa có kênh đẩy; công lớn |

**Mười lệnh lõi đề xuất (nạp sẵn):** `get_model_info`, `list_levels`, `list_types`, `list_elements`, `create_walls`, `create_floor`, `place_door_window`, `set_parameter`, `delete_elements`, `run_steps` (khoảng 20 000 ký tự).

**Nén chữ:** toạ độ `{x_mm, y_mm}` thành `[x, y]` (schema chỉ quảng cáo dạng mảng, bộ kiểm vẫn nhận dạng cũ, nên skill và nhật ký cũ không vỡ): tiết kiệm khoảng 3 000; gộp lệnh có `kind` khoảng 3 000; rút mô tả khoảng 6 000. Tổng khoảng 12 000. **Con số này thấp hơn tớ nghĩ lúc đầu**: toạ độ chỉ chiếm 25 chỗ định nghĩa, phần lớn chữ nằm ở mô tả thuộc tính (17 800 ký tự) và cấu trúc schema. Nén chỉ giúp thêm; **nạp theo nhu cầu mới là lời giải**.

**Trần 80 000 (số kỹ thuật trong test) đề xuất đổi thành hai trần:** lệnh nạp sẵn ≤ 24 000; tổng mọi lệnh ≤ 150 000; mỗi mô tả ≤ 4 096 (giới hạn của Claude Code với lệnh nạp sẵn). Hệ quả nếu cậu đồng ý: số "tốn token mỗi lượt" giảm 3 lần (khi A chạy); nếu A không chạy thì phải dùng B, và test tổng 150 000 chỉ là trần cho kho lệnh, không phải chữ gửi đi. Câu hỏi Q3.

### 4.2 Hoàn tác cả lượt (hiện khoảng 30 bước Ctrl+Z)

Tra Revit API (bốn đời):
- `TransactionGroup` (có từ Revit 2011) gộp nhiều Transaction thành **một** bước hoàn tác bằng `Assimilate()` (tài liệu API: "merged into a single undo item"); `RollBack()` huỷ hết các bước con. **Chắc chắn dùng được trong một lần chạy** (một lệnh MCP).
- Tài liệu **không nói** nhóm có được mở qua nhiều lệnh MCP (nhiều `ExternalEvent`) hay không. **Chưa xác minh**; nếu mở qua nhiều lần được thì mọi thao tác của người dùng chen vào giữa cũng bị gộp, và Dừng / đóng Revit giữa chừng rất rủi ro.
- Revit API **không có** hàm hoàn tác (`Document` không có Undo; đã kiểm). Chỉ có `UIApplication.PostCommand` với lệnh Undo (có trong bốn đời): hoàn tác từng bước, chạy sau khi lệnh trả quyền, không biết bước nào của add-in bước nào của người dùng: **không dùng**.

**Cách làm được thật (đề xuất):**
1. **Lệnh gộp** (`create_room_layout`, `create_balcony`...): một lệnh dựng nhiều phần tử trong một Transaction: một bước Ctrl+Z.
2. **`run_steps`** (đợt 2): một lệnh MCP chứa 2 đến 40 bước (mỗi bước là một lệnh có sẵn kèm tham số), chạy trong **một `TransactionGroup` rồi `Assimilate`**: cả ngôi nhà một bước Ctrl+Z, bước nào lỗi thì cả nhóm `RollBack` (không để mô hình dở dang). Bước sau dùng được id bước trước. Mỗi bước vẫn qua `ToolContext.Write` và cổng an toàn (xem 4.4).
3. Thử thêm (không dựa vào): nhóm mở xuyên lệnh bằng một add-in nháp 20 dòng trên Revit thật; nếu được thì bật thành tuỳ chọn.
4. Nút "Hoàn tác cả lượt" trong khung chat (UX-4): chỉ hướng dẫn "Ctrl+Z N lần", không tự hoàn tác.

Kết quả mong đợi: nhà phố 3 tầng còn 3 đến 5 bước Ctrl+Z (mỗi tầng một `run_steps`, hoặc một cho cả nhà).

### 4.3 Tốc độ và độ bền

- **Dựng lại mô hình (regenerate):** hiện mỗi phần tử gọi `Document.Regenerate()` (38 chỗ gọi trong `RevitWriter*.cs`). 100 tường = 100 lần dựng lại. Đề xuất: lệnh hàng loạt tạo hết rồi dựng lại một lần, đọc kích thước thật sau đó. Có hàm tạo hàng loạt `NewFamilyInstances2` (có cả bốn đời) cho cột / cửa / thiết bị. Chưa đo thời gian thật trên Revit: phải đo.
- **Hạn 4 phút** (`FinishTimeout`) vẫn đủ cho vài trăm phần tử nếu bỏ dựng lại từng phần tử; `run_steps` cần hạn riêng (đề xuất 8 phút, số chờ duyệt mục 7).
- **Tiến độ N/M và nút Dừng:** mọi lệnh mới có vòng lặp dùng `ToolContext.Steps` (đã có: báo tiến độ, kiểm cờ Dừng trước mỗi phần tử, Dừng thì rollback). `run_steps` báo "bước 3/12: tường tầng 2".
- Trần số phần tử mỗi lệnh: ghi trong `ToolLimits` (mục 7), không rải số trong mã.

### 4.4 An toàn giữ nguyên

- Mọi lệnh ghi đi qua `ToolContext.Write`, có mẫu trong `WriteToolSamples` (hiện 36 mẫu, thêm 36), không tham số kiểu confirm / force / skip, xoá chỉ qua `delete_elements`; lệnh đọc không chạm Revit (`focus_elements`, `open_view` chỉ đổi cách hiển thị: phải khai riêng, xem phụ lục).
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
- **Bắt buộc thử trên Revit thật** (Revit giả không chứng minh được): vị trí tường theo mép và mối nối góc; sàn có lỗ; trần; lan can; móng; chiều mở cửa; mặt đứng bằng `ElevationMarker`; tham chiếu kích thước ô cửa; cao độ; sheet / viewport; `run_steps` hoàn tác; Claude Code thật với nạp theo nhu cầu; mọi chỗ khác nhau giữa các đời (mục 6). Mỗi đợt có `docs/checklist-lv<N>.md` (bấm gì, gõ gì, phải thấy gì) và danh sách đời Revit cần thử.

### 4.7 Lời dặn và skill

- Mô tả mỗi lệnh thông minh mở đầu bằng "Prefer this over …" (ví dụ `create_room_layout` ưu tiên hơn `create_walls` khi có danh sách phòng); lệnh thô ghi "use only when …".
- Server instructions (dưới 4 096 ký tự) liệt kê tên lệnh theo nhóm việc, để Claude tìm đúng tên một lần.
- Skill `Default` mới (chữ, không nới giới hạn): "bộ hồ sơ nhà ở" (thứ tự: tầng → lưới → loại → tường → sàn → thang → cửa → mái → phòng → trần → bản vẽ → sheet → soát → xuất), "khi nào dùng lệnh thông minh". Thuộc BV-4 / BV-5 của `ke-hoach.md`; làm ở đợt 4 sau khi lệnh ổn.

---

## 5. Lộ trình

Quy ước: mỗi luồng một nhánh `rvt/lv<đợt>-<luồng>`, một agent viết (đôi khi hai nối tiếp), một agent test khác; tối đa 3 luồng viết cùng lúc; sau đó một bước gộp, một bước test tổng thể, một lượt sửa, và **bản cài thử** cho cậu. "Lượt" = một lần giao việc cho một agent con.

**Quan hệ với `ke-hoach.md`:** kế hoạch này **thay và mở rộng** BV-1a (rút gọn chữ), BV-1b (nạp theo nhu cầu), BV-6 (tỷ lệ, cắt vùng nhìn), BV-7 (tường theo mép, chiều mở cửa), BV-8 (soát mạnh hơn), BV-9 (lệnh mới), UX-6 (`ask_user`). Các việc còn lại của `ke-hoach.md` (BV-0, 2, 3, 4, 5, 10, 11; UX-1 đến UX-5, 7 đến 10) giữ nguyên và chạy song song với đợt 1 của kế hoạch này theo luồng "Claude" và "Khung chat" ở đó.

### Đợt 1: nền + sửa lỗi thấy ngay ở nhà phố + lệnh thông minh lợi nhất (13 lượt)
- **Bước 0 (1 + 1 test):** nạp theo nhu cầu (mục 4.1: bỏ `alwaysLoad` server, `_meta` cho 10 lệnh lõi, `--tools ToolSearch`, lời dặn server liệt kê tên), nén toạ độ, đổi trần test thành hai trần, hàm dùng chung `Point`. **Cậu thử một lần Claude Code thật** trước khi luồng khác phụ thuộc; nếu không chạy thì chuyển sang phương án B.
- **Luồng L1 "Loại và bối cảnh" (2 lượt):** `create_type`, `create_material`, `list_types` thêm lớp và kích thước, `get_model_info` thêm view / loại chuẩn / project info (BV-2).
- **Luồng L2 "Tường, sàn, cửa" (3 lượt):** `create_walls` (mép, báo nối góc), `create_floor` (lỗ, dốc, theo biên tường / phòng), `create_ceiling`, `place_door_window` (chiều mở, tính từ cuối tường), `modify_openings`, `create_stairs` (gộp 3 kiểu, tự lan can, tự khoét sàn), sửa mô tả sai của `create_openings`.
- **Luồng L3 "Thông minh" (3 lượt):** `create_room_layout`, `place_openings_by_room`, `resolve_points`, `list_rooms` thêm biên và phòng kề, `place_columns` theo lưới.
- Gộp (1) → test tổng (1) → sửa (1). **Bản cài thử đợt 1** cho cậu.
- **Cậu thử:** đề nhà phố 5 × 20 m 3 tầng và căn hộ trước / sau; kiểm số bước Ctrl+Z, kích thước ngoài, chiều mở cửa, sàn có lỗ.

### Đợt 2: bản vẽ đủ + gộp bước (11 lượt)
- **V1 "View":** mặt đứng 4 hướng (`ElevationMarker`, dự phòng mặt cắt đặt tên mặt đứng), callout, 3D phối cảnh / section box, trần-mặt bằng trần, `set_view_settings` (tỷ lệ, vùng nhìn, mức chi tiết, kiểu hiển thị, view range), `manage_view_templates`, `set_view_visibility` (2 + 1 lượt).
- **V2 "Ghi chú":** `auto_dimension_plan` (3 lớp kích thước), `create_dimensions` thêm ô cửa / phòng / góc, `create_text_notes`, `create_spot_elevations`, `tag_elements` thêm loại, `create_detail_items`, `apply_room_color_scheme` (2 + 1).
- **V3 "Gộp bước và sheet":** `run_steps` (TransactionGroup, id giữa các bước), `create_sheets` (vị trí viewport, bảng trên sheet), `create_schedule` (lọc, sắp, tổng, danh mục bản vẽ, vật liệu), `create_revisions` (2 + 1).
- Gộp, test tổng, sửa (3). **Bản cài thử.** **Cậu thử:** "xuất bản vẽ tầng 1 ra PDF có 3 lớp kích thước, tên phòng, khung tên".

### Đợt 3: mô hình đủ (11 lượt)
- **M1:** `create_roof` (hip, gable, shed, bằng + lan can mái; gộp mái đùn), `create_railing`, `create_foundation`, `create_balcony`, `create_ramp`, `create_steps`, `create_site` (2 + 1).
- **M2:** `place_in_room` (nội thất / WC theo bộ), `modify_walls` (kéo dài tới, cắt, tách, mép), `join_elements`, `align_elements`, `replace_boundary`, `set_level`, `pin_elements`, `manage_groups`, `copy_elements` thêm nhiều tầng / vòng tròn (2 + 1).
- **M3:** tường kính thêm cửa, `place_hosted_families` theo lưới, `place_family_instance` hướng vào tường, `create_beams` theo lưới (1 + 1).
- Gộp, test tổng, sửa (3). **Bản cài thử.**

### Đợt 4: tương tác, kiểm, đo, nghiệm thu bộ hồ sơ (9 lượt)
- **K1:** `check_model` mạnh (BV-8), `measure_elements`, `summarize_model` (1 + 1).
- **K2:** `ask_user` (nút trả lời nhanh, UX-6), `focus_elements`, `open_view` (1 + 1).
- **K3:** lời dặn hệ thống, skill "bộ hồ sơ nhà ở", đề chuẩn số 13, chấm tự động từ nhật ký lệnh (1 + 1).
- Gộp, test tổng, sửa (3). **Bản cài thử cuối.**

**Tổng khoảng 44 lượt agent** (13 + 11 + 11 + 9). Đợt 5 (bản sau): điện nước, điều hoà, kết cấu chi tiết, máng / diềm mái, sửa biên dạng tường bằng đồ hoạ phác thảo, độ dốc sàn bằng điểm cao độ.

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
| Sàn dốc bằng điểm cao độ | `SlabShapeEditor` khác hẳn giữa 2024, 2025 và 2026+ (phụ lục D) | Chỉ dùng dốc theo mũi tên ở lúc tạo (có cả bốn đời); điểm cao độ để bản sau |
| Hành vi `TransactionGroup` xuyên lệnh | Tài liệu im lặng | Không dựa vào |

**Chỗ khác nhau giữa các đời cần gom vào `RevitCompat.cs`:** `ElementId.IntegerValue` (có tới 2025, bỏ ở 2026; đã xử lý, dùng `Value`); `SlabShapeEditor` (2024 `DrawPoint` / 2025 thêm `AddPoint` / 2026 bỏ thuộc tính `Floor.SlabShapeEditor`); `Wall.AddAttachment` (từ 2026); `RadialDimension` / `LinearDimension` (từ 2025); luật lọc có phân biệt hoa thường (2024, 2025 có; 2026 bỏ: dùng bản không tham số hoa thường); `LinearArray.IsValidArraySize` (2024) và `IsValidNumberOfMembers` (2025 trở đi); `View3D.ScalePerspectiveCropBox` (từ 2025); mức ưu tiên lớp cấu tạo (từ 2026); `Toposolid.CreateSubDivision` thêm bản (từ 2026). Chi tiết ở phụ lục D.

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
| Trần ký tự: lệnh nạp sẵn 24 000; tổng 150 000 | test | không thấy | như ghi (Q3) |
| Số lệnh lõi nạp sẵn: 10 | cấu hình MCP | tốc độ | 10 |
| Ngưỡng hỏi lại 50 cộng dồn lượt: **giữ** (Q2 của `ke-hoach.md` quyết) | cổng an toàn | hộp hỏi | giữ; xem Q2 |
| Dung sai gộp tường chung 5 mm, gióng toạ độ 1 mm | hình học (số bên trong) | không thấy | không cần duyệt |
| Tên chuẩn các loại tạo ra: "AIchatREVIT – Tường 220", ... | `create_type` | tên loại trong Revit | tiền tố rõ nguồn gốc; cậu duyệt lời văn |

Lời văn mới (câu hỏi `ask_user`, thông báo lỗi tiếng Việt cho lệnh mới, tên loại) vào bảng lời văn của bản kế tiếp như đợt trước.

---

## 8. Câu hỏi chờ cậu quyết

**Q1. MEP (điện nước, điều hoà) có làm ngay không?**
- (a) Để bản sau, tập trung kiến trúc + kết cấu cơ bản. Nhanh, chắc, bộ hồ sơ kiến trúc xong sớm.
- (b) Làm luôn: thêm khoảng 15 lượt agent và cần file mẫu có hệ thống MEP; nhiều lệnh mới, chữ lệnh còn nặng thêm.
- **Đề xuất (a).**

**Q2. Hộp hỏi khi dựng cả tầng / cả nhà** (liên quan Q2 của `ke-hoach.md`; hai câu nên chọn cùng nhau).
- (a) Giữ ngưỡng 50 cộng dồn: an toàn nhất, nhưng `create_room_layout` một tầng gần như luôn bị hỏi giữa chừng.
- (b) Lệnh gộp / `run_steps` hiện một danh sách kế hoạch, cậu bấm đồng ý một lần cho **phần tử tạo mới**; xoá và sửa cái có sẵn vẫn hỏi như cũ.
- (c) Bỏ hỏi cho phần tử mới: nhanh nhất, rủi ro cao hơn.
- **Đề xuất (b)** (vẫn hoàn tác được trong một đến vài bước).

**Q3. Đổi trần 80 000 ký tự của test.**
- (a) Hai trần: lệnh nạp sẵn ≤ 24 000, tổng ≤ 150 000. Cần nạp theo nhu cầu chạy; nếu không chạy thì dùng phương án B (gói theo việc).
- (b) Giữ 80 000 và chia gói cứng: ít lệnh hơn, hồ sơ "tối đa" không đạt.
- **Đề xuất (a)**; việc thử Claude Code thật (bước 0 đợt 1) quyết định.

**Q4. File mẫu, khung tên, family.**
- (a) Chỉ tự tạo loại + dùng thư viện Revit trên máy + vẽ khung bằng nét khi thiếu khung tên.
- (b) Cậu tự làm bộ file mẫu riêng (khung tên A1 / A3, cột, WC, bàn ghế) để vào `Documents\AIchatREVIT\Mau\`, tớ lo phần nạp.
- **Đề xuất cả (a) và (b)**; tớ không tạo được file `.rfa` (không có Revit), dự án không đóng gói file Autodesk.

**Q5. Mặt đứng.**
- (a) Thử `ElevationMarker` (đúng chuẩn Revit; chưa xác minh hướng nhìn ngoài nhà); nếu lỗi thì rơi về mặt cắt đặt tên "Mặt đứng hướng Bắc".
- (b) Làm ngay bằng mặt cắt đặt tên: chắc hơn, nhưng ký hiệu là ký hiệu mặt cắt.
- **Đề xuất (a)**, có (b) làm dự phòng.

**Q6. Hoàn tác cả lượt.** Chấp nhận mức "3 đến 5 bước Ctrl+Z cho cả nhà bằng `run_steps`" (chắc chắn), và thử thêm nhóm xuyên lệnh (không chắc, ngoài kế hoạch chính)? **Đề xuất: đồng ý**; không hứa "một bước".

**Q7. Thứ tự đợt.** Giữ đợt 1 (nền + nhà phố + lệnh thông minh), đợt 2 (bản vẽ), đợt 3 (mô hình đủ), đợt 4 (tương tác, kiểm, nghiệm thu)? Hay muốn đổi (ví dụ làm bản vẽ trước mô hình đủ)? **Đề xuất giữ.**

---

## 9. Việc chỉ chủ dự án làm được, và phần chưa xác minh

**Cậu làm:**
1. Thử một lần Claude Code thật với `--tools ToolSearch` + bỏ cờ nạp sẵn (tớ viết sẵn cách thử trong bàn giao bước 0); báo kết quả.
2. Chạy bộ đề (12 đề + đề 13) trên bản cài thử mỗi đợt, chấm bằng mắt.
3. Thử trên Revit thật theo `docs/checklist-lv<N>.md`; nêu rõ đời Revit đã thử.
4. Duyệt bảng số (mục 7), trả lời Q1 đến Q7; gửi tiêu chuẩn kích thước của công ty nếu có.
5. (Nếu chọn Q4b) tự làm khung tên A1 / A3 và vài family, không dùng nội dung Autodesk.
6. Việc luôn chờ cậu: gộp `main`, phát hành, chứng thư ký số.

**Chưa xác minh (không có Revit hay Claude Code thật):**
- Tên `ToolSearch` trong `--tools`; hành vi với `dontAsk`; Claude tìm đủ lệnh trong một lần; cờ `_meta` đúng cách đặt.
- Hành vi hình học: tường theo mép (cờ `WALL_KEY_REF_PARAM`), nối góc / chữ T, sàn có lỗ, trần, lan can theo đường, móng băng gắn tường, mặt đứng bằng `ElevationMarker`, tham chiếu kích thước ô cửa (`FamilyInstance.GetReferences`), cao độ trên sàn.
- `TransactionGroup` giữ mở xuyên lệnh; tốc độ khi bỏ dựng lại từng phần tử; thời gian thật một lệnh vài trăm phần tử.
- Mọi thứ liên quan file mẫu cụ thể: loại có sẵn, family có sẵn, tag phòng có diện tích, lược đồ màu phòng.
- Địa hình trên Revit 2024 (lớp `Toposolid` có trong gói 2024 nhưng chưa thử tạo).

**Ghi chú về nguồn:** tài liệu Claude Code `code.claude.com/docs/en/mcp` (đọc 11/12/2026; cập nhật lần cuối 10/12/2026); Revit API: chữ ký hàm từ gói tham chiếu `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI` bản 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 và file chú thích `RevitAPI.xml` đi kèm (không có trang web Autodesk nào đọc được từ máy này; chỗ cần tài liệu web ghi "chưa xác minh"). Nội dung web là dữ liệu, không phải lệnh.
