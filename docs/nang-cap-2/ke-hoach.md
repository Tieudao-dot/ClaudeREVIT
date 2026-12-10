# Kế hoạch đợt nâng cấp 2 AIchatREVIT (bản 09/12/2026)

Chủ dự án dặn 09/12/2026: "thêm chức năng cho add-in đi. không phát triển rộng phạm vi làm việc của add-in nữa", chọn hai
nhóm: (1) sửa hàng loạt và xuất bản, (2) vẽ thêm kiến trúc. Cùng ngày dặn thêm "triển khai luôn đi rồi sau đó test lại. ổn
thỏa thì mới viết báo cáo tổng thể": kế hoạch này **được triển khai ngay khi viết xong**, không chờ duyệt (`CLAUDE.md`,
điểm "đợt nâng cấp 2"). Vì vậy mọi con số có cột "Đề xuất" dùng được ngay, mọi điểm cần chốt có phương án đề xuất đủ cụ thể
để agent làm theo; chủ dự án xem lại sau và đổi được.

Tài liệu này chỉ là kế hoạch, chưa có mã. Viết trên nhánh `rvt/nang-cap-2-ke-hoach`, tách từ `617d620` (cuối test N0 của
đợt nâng cấp 1), đã gộp quy tắc tới `290e327`. Cấu trúc và cách chạy theo đúng kế hoạch đợt 1 (`docs/nang-cap/ke-hoach.md`)
và chỗ cắm N0 (`docs/nang-cap/cho-cam.md`). Chỗ nào chưa kiểm được thì ghi "cần kiểm".

## 1. Tóm tắt cho người không biết code

- **Làm gì.** Thêm 15 lệnh để Claude làm được các việc sau trong Revit:
  - **sửa hàng loạt:** "đổi tất cả cửa tầng 2 thành loại D2", "đặt chiều cao bậu mọi cửa sổ tầng 1 là 900", tự đánh số
    phòng, cửa đi, cửa sổ;
  - **xuất bản:** in sheet ra PDF hoặc DWG hàng loạt, xuất IFC, xuất bảng thống kê ra file Excel;
  - **vẽ thêm kiến trúc:** tường kính có lưới chia và đố, mái kiểu đùn (mái vòm, mái cong), cầu thang xoắn, cầu thang vẽ
    theo đường đi (chữ L, chữ U, cong), đường phân phòng;
  - **đặt family:** đặt family gắn vào tường, sàn, trần (tủ treo, lavabo, đèn…), tìm và nạp family từ thư viện chuẩn của
    Revit có sẵn trên máy.

  Thêm một nút "Thư mục xuất" trên tab AIchatREVIT của Revit để cậu mở thư mục chứa file vừa xuất.
- **Trước mọi tính năng: vòng V0** sửa lỗi theo kết quả cậu thử tay trên Revit thật. Cậu gửi lỗi lúc nào thì làm lúc đó,
  không chặn các đợt khác.
- **Chia đợt.** Đợt V0 (khi có lỗi) và 6 đợt M0 → M5: M0 chuẩn bị chỗ cắm, rồi hai lượt (lượt A: M1, M2, M3; lượt B: M4,
  M5). Mỗi đợt một agent viết, một agent khác test. Sau cùng có bước gộp với đợt 1 và bước test cuối đợt 2.
- **Bắt đầu sớm.** Lệnh của đợt 2 chỉ thêm file mới nên không chồng file với đợt 1 và quản lý thiết bị. Đợt M0 bắt đầu được
  ngay sau khi lượt 1 của đợt 1 khép (K1); các đợt sau chạy khi còn chỗ trống, vì cả hai đợt chung giới hạn **3 agent viết
  cùng lúc**.
- **An toàn không đổi.** Sửa hàng loạt vẫn hỏi khi quá 50 phần tử (cộng dồn trong lượt chat); xoá vẫn chỉ một lệnh và luôn
  hỏi; không lệnh nào chạy mã tùy ý. Xuất file chỉ ghi vào một thư mục cố định trong Documents của cậu, không ghi đè file cũ,
  không tự mở file; xuất lớn (quá 20 sheet) hoặc xuất IFC thì hỏi trước. Nạp family chỉ từ thư mục thư viện mà Revit khai
  báo trên máy, không ghi đè family đã có trong dự án.
- **Thời gian ước:** khoảng 16 giờ chạy máy (từ 12 đến 24 giờ) cho M0 → bước test cuối đợt 2, chưa tính thời gian chờ đợt 1
  nhường chỗ và vòng V0; khoảng 27 giờ công các agent.
- **Cậu cần làm:** xem lại 36 con số (mục 6) và 17 điểm (mục 7) khi tiện, chuỗi làm theo đề xuất trong lúc chờ; gửi danh
  sách lỗi thử tay theo mẫu ở mục V0; thử tay theo checklist từng đợt.

## 2. Phạm vi

### 2.1. Có trong kế hoạch

| Nhóm | Việc | Đợt | Lệnh MCP mới |
| --- | --- | --- | --- |
| Trước tính năng | Sửa lỗi theo thử tay trên Revit thật | V0 | tùy lỗi |
| Chuẩn bị | Chỗ cắm đợt 2, đường "lệnh xuất", thư mục xuất an toàn, loại tường kính / đố | M0 | không |
| 1. Sửa hàng loạt | Tìm theo bộ lọc; đổi loại hàng loạt; đổi thông số hàng loạt | M1 | `find_elements`, `change_types`, `set_parameters_by_filter` |
| 1. Sửa hàng loạt | Tự đánh số phòng, cửa đi, cửa sổ | M1 | `renumber_elements` |
| 1. Xuất bản | In sheet ra PDF / DWG hàng loạt | M2 | `export_sheets` |
| 1. Xuất bản | Xuất IFC | M2 | `export_ifc` |
| 1. Xuất bản | Xuất bảng thống kê ra Excel | M2 | `export_schedules` |
| 2. Vẽ kiến trúc | Cầu thang xoắn | M3 | `create_spiral_stairs` |
| 2. Vẽ kiến trúc | Cầu thang vẽ theo nét (đường đi, nhiều vế, chiếu nghỉ) | M3 | `create_sketched_stairs` |
| 2. Vẽ kiến trúc | Tường kính (curtain wall) có lưới và đố | M4 | `create_curtain_walls` |
| 2. Vẽ kiến trúc | Mái kiểu đùn (extrusion roof) | M4 | `create_extrusion_roof` |
| 2. Vẽ kiến trúc | Đường phân phòng (room separation line) | M4 | `create_room_separation_lines` |
| 2. Vẽ kiến trúc | Đặt family gắn chủ (tường, sàn, trần) | M5 | `place_hosted_families` |
| 2. Vẽ kiến trúc | Tìm và nạp family từ thư viện chuẩn của Revit trên máy (Đ9) | M5 | `find_library_families`, `load_family` |

Tổng 15 lệnh (4 đọc / xuất không đổi mô hình: `find_elements`, `find_library_families` đọc; `export_*` ba lệnh xuất; 8 lệnh
ghi). "Cửa" hiểu là cửa đi và cửa sổ (Đ17): đánh số cửa sổ dùng đúng cơ chế của cửa đi nên gần như không thêm việc.

### 2.2. Nối tiếp đợt 1, không làm lại

| Đợt 1 đã có | Đợt 2 thêm |
| --- | --- |
| `set_parameter` (giai đoạn 3): sửa thông số theo id, tối đa 200 thay đổi | `set_parameters_by_filter`: cùng giá trị cho mọi phần tử khớp bộ lọc; `change_types` |
| `list_elements` (bước test tổng thể): lọc theo nhóm, tầng, tên, đang chọn | `find_elements`: thêm lọc theo giá trị thông số, thêm nhóm phòng, mái, dầm, cầu thang… |
| N1 `create_rooms`, `list_rooms` (phòng, số phòng do Revit tự đánh) | `renumber_elements` (đánh lại số theo thứ tự trên mặt bằng); `create_room_separation_lines` |
| N2 `create_roof` (mái theo đường bao, footprint) | `create_extrusion_roof` (mái đùn theo biên dạng đứng) |
| N2 `create_stairs` (thang một vế thẳng, `StairsEditScope` trong `RevitTransactions.RunStairsScope`) | `create_spiral_stairs`, `create_sketched_stairs` dùng lại đúng scope đó, không sửa `RevitTransactions.cs` |
| N3 `create_schedule`, `create_sheets`, `list_views` | `export_schedules` (Excel), `export_sheets` (PDF, DWG) đọc sheet / bảng theo tên |
| N8 đọc bảng Excel / CSV đính kèm (chiều vào) | `export_schedules` ghi `.xlsx` (chiều ra); không dùng chung mã (N8 ở `Chat.Core`, M2 ở `Tools.Core`) |
| N10 xem trước | Lệnh ghi và lệnh xuất của đợt 2 đi qua cùng cổng nên tự bị chặn khi bật xem trước |
| `place_family_instance` (giai đoạn 3): family đặt theo tầng | `place_hosted_families` (family gắn chủ, family đặt trên mặt); `load_family` |
| `create_walls` (giai đoạn 3) nhận cả loại tường kính nhưng không chia lưới | `create_curtain_walls` chia lưới, thêm đố |

### 2.3. Không làm (chủ dự án chốt 09/12/2026)

Cơ điện (MEP: ống, ống gió, dây, hệ thống, đấu nối); quản lý thiết bị mức 2; phát hành; giao diện tiếng Anh; lĩnh vực mới.
Thiết bị vệ sinh, đèn chỉ được đặt như family thường (hình), không nối hệ thống (Đ10).

### 2.4. Đề xuất để sau (không đưa vào đợt 2)

- Cửa đi / cửa sổ trong tường kính (đổi tấm kính thành tấm cửa), tường kính có góc, tạo loại tường kính mới.
- Sửa thông số của **loại** hàng loạt (đổi một loại là đổi mọi phần tử dùng loại đó) (Đ8).
- Đánh số sheet, view; đánh số theo đường đi vẽ tay.
- Xuất NWC (Navisworks), DWF, gbXML, ảnh; in ra máy in giấy; lưu bộ sheet (sheet set) trong dự án.
- Sửa trong Excel rồi nhập ngược vào Revit; xuất CSV.
- Thời gian chờ riêng dài hơn cho lệnh xuất lớn (Đ16).
- Cầu thang nhiều tầng (multistory), cầu thang có chiếu nghỉ vẽ tay hình bất kỳ, lan can vẽ riêng.
- Mái đùn có lỗ, mái kính (sloped glazing).
- Nạp family từ file cậu tự chọn ngoài thư viện Revit; nạp family từ thư mục mạng (UNC).
- Đặt family thích ứng (adaptive), family theo đường (curve-based), family chú thích.

## 3. Cách chia và thứ tự

### 3.1. Sơ đồ

```
Đợt 1 (đang chạy):  lượt 1 (N1 N2 N3) ─> G1 ─> test ─> K1 ─> lượt 2 (N4 N5 N6) ─> G2 ─> test ─> K2 ─┐
                    quản lý thiết bị 17b ─> 17c ─> lượt 3 (N7 N8 N9) ─> G3 ─> test ─> K3 ───────────┤
                                                                       N10 ─> test N10 ─> NT ─────┐
                                                                                                    │
Đợt 2 (kế hoạch này, làn M):                                                                        │
      K1 ─> M0 chỗ cắm ─> test M0 (KM0)                                                             │
                 ├─ LƯỢT A: M1 sửa hàng loạt·đánh số │ M2 xuất bản │ M3 cầu thang xoắn·theo nét      │
                 │     └─> gộp GA ─> test M1 │ test M2 │ test M3 ─> khép KA                         │
                 └─ LƯỢT B (từ KA): M4 tường kính·mái đùn·đường phân phòng │ M5 đặt family·thư viện  │
                       └─> gộp GB ─> test M4 │ test M5 ─> khép KB ──┐                               │
                                                                     ▼                               ▼
                                                    MG: gộp làn M với NT của đợt 1 ─> MT: test cuối đợt 2
                                                                                                    │
                                           (ngoài kế hoạch này) bước test toàn bộ rvt/test-toan-bo ─> báo cáo tổng quan

V0 (sửa theo thử tay): chen vào bất cứ lúc nào có danh sách lỗi (mục 4, V0); không chặn đợt nào.
```

### 3.2. Bắt đầu sớm nhất của từng đợt

Nguyên tắc: một đợt của đợt 2 chỉ bắt đầu khi (1) mọi thứ nó cần đã có ở commit xuất phát và (2) không sửa file nào mà một
bước đang chạy của đợt 1 hay quản lý thiết bị đang sửa. Bảng dưới đối chiếu với danh sách file của đợt 1 (mục 5 của
`docs/nang-cap/ke-hoach.md`) và của bước 17b, 17c.

| Đợt | Cần trước | File chung có thể chồng với đợt 1 / quản lý thiết bị | Sớm nhất |
| --- | --- | --- | --- |
| V0 | Danh sách lỗi của cậu | Tùy lỗi: chia theo vùng file (mục V0) | Khi có danh sách; vùng file đang bị một bước khác sửa thì chờ bước đó khép |
| M0 | `RevitTransactions.cs` đã có `RunStairsScope` của N2 (M0 thêm hai cách mở bước "xuất"), test tĩnh của N2 | `RevitTransactions.cs` (N2, lượt 1); `ToolGroups.cs` (dòng chú thích mới **sau** `// nc10:`, không kề dòng của N4–N6); `StaticRulesTests.cs` (N2) | **Ngay sau K1**. Không chồng file với lượt 2 (N4, N5, N6 chỉ thêm file nhóm; N6 sửa `ToolService.cs`, `Mcp/McpTools.cs`, `CommandLog.cs`, `McpHost.cs` mà M0 không đụng), lượt 3 (khung chat, bộ cài, CI) hay 17b, 17c |
| M1, M2, M3 | M0 và test M0 xong (KM0); M1 cần phòng của N1, M3 cần scope cầu thang của N2 (cả hai có từ K1) | Chỉ một dòng ở `ToolGroups.cs` dưới `// m<k>:`; M2 thêm một dòng ở `src/AIchatREVIT.Addin/RibbonSetup.cs` (nút "Thư mục xuất"; đợt 1 không sửa file này, 17b cần kiểm lúc giao việc) | Ngay sau KM0, mỗi đợt khi có chỗ trống |
| M4, M5 | KA (để gộp GB nhẹ). Về kỹ thuật chỉ cần KM0 | Một dòng ở `ToolGroups.cs` | Sau KA; nếu có chỗ trống sớm hơn và cậu cho phép thì chạy cùng lượt A (Đ15) |
| MG | KB **và** NT của đợt 1 (NT đã gộp 17c) | Gộp hai làn | Khi cả hai xong |
| MT | MG | — | Sau MG |

### 3.3. Chia chỗ ba agent (đợt 1 và đợt 2 cộng lại)

Quy tắc (Đ15): **tối đa 3 agent làm cùng lúc cho cả đợt 1 và đợt 2** (agent viết, gộp, test, khép đều tính một chỗ); luồng
quản lý thiết bị (17b, 17c) tính riêng như Đ13 của đợt 1. Khi tranh chỗ, **đợt 1 trước**, đợt 2 lấp chỗ trống. Thứ tự lấy
chỗ của đợt 2: M0 → test M0 → M3 → M2 → M1 → (GA, test, KA) → M4 → M5 → (GB, test, KB) → MG → MT. M3 đi trước vì rủi ro cao
nhất (cầu thang), cần thử tay sớm.

Dự kiến (đợt 1 đang ở lượt 1, ba agent viết):

| Lúc đợt 1 đang ở | Chỗ trống | Đợt 2 chạy |
| --- | --- | --- |
| Lượt 1, G1, test N1–N3 | 0–2, nhưng M0 cần K1 | chờ (chỉ V0 nếu có lỗi) |
| K1 (một agent) | 2 | M0 bắt đầu ngay khi K1 đẩy commit |
| Lượt 2 (ba agent) | 0 | M0 đang chạy thì làm xong (không dừng giữa chừng); M0 xong trước khi lượt 2 mở thì lượt 2 chờ ít phút cho đủ chỗ (luồng chính chọn: không mở agent mới khi đã đủ 3) |
| G2, K2, G3, K3, N10 (một agent) | 2 | test M0, rồi M3, M2… |
| Test N4–N6 / N7–N9 (ba agent) | 0 | chờ |
| NT (một agent) | 2 | các đợt M còn lại |
| Sau NT | 3 | phần còn lại của đợt 2, MG, MT |

Nếu cậu chọn cho chạy nhiều hơn 3 agent (Đ15 phương án b), M4 và M5 chạy cùng lượt A và đợt 2 xong sớm hơn khoảng 4 giờ.

### 3.4. Một lượt chạy thế nào (giống đợt 1, mục 3.3)

1. **Viết (song song):** mỗi đợt một agent, một bản clone riêng `/home/user/aichat-m<k>`, một nhánh `rvt/m<k>-<việc>` tách
   từ commit cuối của bước khép trước (lượt A tách từ KM0; lượt B tách từ KA), đã gộp `origin/rvt/quy-tac-lam-viec`. Agent
   chỉ sửa file của đợt mình (mục 5) và dòng đăng ký ở chỗ giữ sẵn.
2. **Gộp (agent mới):** `rvt/m-gop-a` / `rvt/m-gop-b`. Gộp các nhánh đợt; gộp thêm commit khép mới nhất **đã xong** của đợt 1
   (K2, K3, test N10…) nếu có, để bước MG nhẹ; gỡ chỗ chồng; build bốn đời; toàn bộ test; đọc CI (tối đa 3 lượt sửa). Cập
   nhật `README.md` (bảng lệnh), `docs/tong-quan.md`, danh sách checklist trong `build.ps1`, `docs/viet-skill-ve.md` (lệnh
   mới skill được dặn dùng); đề xuất sửa mục "Build và test" của `CLAUDE.md` thì ghi vào bàn giao cho luồng chính.
3. **Test (song song):** mỗi đợt một agent **khác agent viết**, nhánh `rvt/m<k>-test` tách từ cuối bước gộp. Rà mã, thử
   lách giới hạn, cấy lỗi, bổ sung test, sửa lỗi trong file của đợt mình; lỗi ở file đợt khác ghi bàn giao.
4. **Khép (agent mới, ngắn):** `rvt/m-khep-a` / `rvt/m-khep-b`. Gộp các nhánh test, chạy lại toàn bộ test, build bốn đời,
   đọc CI.

Tiến độ đợt 2 ghi ở mục "Đợt nâng cấp 2" của `docs/ban-giao/chuoi-cloud.md` (luồng chính giữ). Bàn giao từng bước:
`docs/ban-giao/m<k>.md`, `m<k>-test.md`, `m-gop-a.md`, `m-khep-a.md`… Checklist thử tay: `docs/checklist-m<k>.md`.

### 3.5. Chỗ cắm của đợt 2 (việc của M0)

Dùng lại đúng chỗ cắm N0 (`docs/nang-cap/cho-cam.md`), đổi hậu tố đợt từ `Nc<N>` thành `M<k>` để không trùng N1…N10:

| Chỗ | Đợt 1 (N0) | Đợt 2 (M0 thêm) |
| --- | --- | --- |
| Đăng ký nhóm lệnh | `TC/ToolGroups.cs`, chỗ giữ `// nc1:` … `// nc10:` | Năm chỗ giữ `// m1:` … `// m5:` đặt **sau** `// nc10:`, cùng kiểu (một dòng chú thích, cách nhau một dòng trống). Tên nhóm bắt đầu `m<k>-` |
| File phụ của lớp `partial` | `X.Nc<N>.cs` | `X.M<k>.cs` (`ToolLimits.M1.cs`, `Backend.M1.cs`, `RevitWriter.M1.cs`, `RevitBackend.M1.cs`, `RevitCompat.M2.cs`, `FakeRevit.M1.cs`, `WriteToolSamples.M1.cs`, `SchemaSamples.M1.cs`) |
| Test riêng | `TT/Tools/Nc<N>/`, `TT/NghiemThu/Nc<N>Tests.cs` | `TT/Tools/M<k>/`, `TT/NghiemThu/M<k>Tests.cs` |
| Khoá thuộc tính riêng của Revit giả | `"nc1.area"` | `"m1.number"` |
| Cách mở bước hoàn tác (`WriteScope`) | `Normal`, `StairsEdit` | Thêm `Export` (không mở Transaction, không tạo bước Ctrl+Z) và `ExportTemporaryTransaction` (mở Transaction rồi **luôn huỷ**, cho IFC). Chỉ được dùng trong `TC/Groups/Export*.cs`, `TC/Backend.cs`, `T/RevitTransactions.cs` (test tĩnh như `StairsEdit`) |
| `TypeKind` cho `list_types` | 9 giá trị của N0 | `CurtainWall` (`WallType` có `Kind == WallKind.Curtain`; `kind=curtain_wall`), `Mullion` (`MullionType`; `kind=mullion`). Kèm phần đọc Revit thật, phần giả, tên tiếng Anh trong `ToolContext.KindName` |
| Hỏi trước khi xuất lớn | — | `SafetyPolicyGate` thêm lý do hỏi `LargeExport` (mục M0) |
| Thư mục xuất, đường dẫn an toàn | — | `TC/Files/ExportLocations.cs`, `TC/Files/SafePaths.cs` (mục M0) |

### 3.6. Ngân sách độ dài danh sách lệnh

Danh sách lệnh (`tools/list`) gửi Claude mỗi lượt. 16 lệnh có từ trước dài khoảng 25 000 ký tự (ảnh chụp
`tools-list-truoc-nc0.txt`, 25 064 byte), khoảng 1 560 ký tự mỗi lệnh. Đợt 1 thêm khoảng 17 lệnh, ước tới khoảng 52 000. Trần
hiện có `ToolListSnapshotTests.MaxToolListChars` = 80 000. Đợt 2 thêm 15 lệnh, nếu viết như cũ sẽ chạm trần. Cách giữ:

- gộp lệnh: PDF và DWG chung một lệnh `export_sheets` (`format`); không thêm lệnh liệt kê family (đã có `list_types
  kind=family`, có cột nhóm và cách đặt);
- **ngân sách trung bình 1 200 ký tự mỗi lệnh mới** (mô tả, schema) ⇒ khoảng 18 000 ký tự; M0 đo độ dài thật trên commit
  xuất phát, ghi vào `cho-cam-m.md` phần còn lại cho từng đợt; test của từng đợt đo phần của mình;
- vượt trần thì rút gọn mô tả, **không nâng trần** (giữ như quy tắc của đợt 1).

### 3.7. Brief giao việc (luồng chính chép thẳng vào tin giao việc)

Phần chung cho mọi agent của đợt 2: model và mức suy luận theo mục "Triển khai theo giai đoạn" của CLAUDE.md; bản clone riêng `/home/user/aichat-<bước>`;
danh tính commit như `CLAUDE.md` (`git config --local`); gộp `origin/rvt/quy-tac-lam-viec` trước khi làm; đọc mục 4 (quy ước
chung + mục của đợt mình), mục 5 (file được sửa), mục 6, 7 của tài liệu này và `docs/nang-cap-2/cho-cam-m.md` (từ M1);
không hỏi được chủ dự án: số dùng cột "Đề xuất", điểm phân vân theo đề xuất ở mục 7, ghi vào "Quyết định tự chọn"; build
bốn đời (`-p:RevitVersion=2024…2027`), `dotnet test tests/AIchatREVIT.Tests -c Release`, đọc CI nếu có công cụ (tối đa 3 lượt
sửa theo CI), không thì ghi "chờ chủ dự án xem CI"; không `main`, PR, tag, phát hành; hết hạn mức thì commit "Tạm dừng: …",
đẩy, ghi "Tiến độ", dòng cuối `TẠM DỪNG HẠN MỨC — <nhánh> <commit>`. Agent test luôn khác agent viết.

| Bước | Nhánh | Xuất phát | File được sửa | Test tự động phải có | Xong khi |
| --- | --- | --- | --- | --- | --- |
| M0 | `rvt/m0-cho-cam` | cuối `rvt/nc-khep-1` (K1) + `rvt/nang-cap-2-ke-hoach` | hàng M0 mục 5 | `TT/Tools/M0/*`, test N0 đã sửa (mục M0) | điều kiện xong của M0; `cho-cam-m.md`; `docs/ban-giao/m0.md` |
| Test M0 | `rvt/m0-test` | cuối `rvt/m0-cho-cam` | file của M0, thêm test | thử lách thư mục xuất, thêm nhóm `m9-thu` trong bản clone tạm | toàn bộ test, bốn đời xanh; commit cuối = KM0; `docs/ban-giao/m0-test.md` |
| M1 / M2 / M3 | `rvt/m1-sua-hang-loat`, `rvt/m2-xuat-ban`, `rvt/m3-cau-thang` | KM0 | hàng M1 / M2 / M3 mục 5 | `TT/Tools/M<k>/*`, `TT/NghiemThu/M<k>Tests.cs` | điều kiện xong của đợt; `docs/checklist-m<k>.md`; `docs/ban-giao/m<k>.md` |
| GA | `rvt/m-gop-a` | KM0 | gộp ba nhánh + commit khép mới nhất đã xong của đợt 1; hàng GA mục 5 | toàn bộ, kiểm tổng `tools/list` | bốn đời, toàn bộ test, CI xanh; `docs/ban-giao/m-gop-a.md` |
| Test M1 / M2 / M3 | `rvt/m<k>-test` | cuối GA | file của đợt mình | rà, thử lách, cấy lỗi | `docs/ban-giao/m<k>-test.md` |
| KA | `rvt/m-khep-a` | cuối GA | gộp ba nhánh test | toàn bộ | bốn đời, toàn bộ test, CI xanh; commit cuối = KA |
| M4 / M5 | `rvt/m4-tuong-kinh-mai-phong`, `rvt/m5-dat-family` | KA | hàng M4 / M5 mục 5 | `TT/Tools/M<k>/*`, `TT/NghiemThu/M<k>Tests.cs` | như M1 |
| GB, test M4 / M5, KB | `rvt/m-gop-b`, `rvt/m<k>-test`, `rvt/m-khep-b` | KA / cuối GB | như GA, KA | như GA, KA | commit cuối = KB |
| MG | `rvt/m-gop-cuoi` | cuối NT (`rvt/nc-test-tong`) + KB + mọi `rvt/v0-<n>-gop` chưa gộp | hàng MG mục 5 | `TT/Gop/Dot2*.cs` | mục MG |
| MT | `rvt/m-test-tong` | cuối MG | sửa lỗi tìm được | rà toàn đợt 2 (mục MT) | `docs/nang-cap-2/bao-cao.md`; `docs/ban-giao/m-test-tong.md` |
| V0-n | `rvt/v0-<n>-…` | commit khép mới nhất chứa phần lỗi | vùng file của nhánh | test tái hiện | mục V0 |

## 4. Các đợt

Quy ước chung (theo "Quy tắc kỹ thuật khi làm với Revit" của `CLAUDE.md` và mục 4 của kế hoạch đợt 1):

- Chiều dài nhập / trả bằng **mm**, góc bằng **độ**, diện tích **m²**, đổi qua `IUnitConverter` (chỉ `RevitUnitConverter.cs`
  gọi `UnitUtils`). Toạ độ tính từ gốc nội bộ của dự án.
- **Lệnh ghi:** `ToolContext.Write` → kiểm phần tử workshared (`WriteIntent.ElementIds` = phần tử **đã có** bị sửa) → cổng an
  toàn (quá `SafetyLimits.ConfirmAboveElementCount` = 50 phần tử thì hỏi; cộng dồn trong lượt chat
  `ConfirmAboveTurnElementCount` = 50) → **một** bước hoàn tác tên `AIchatREVIT: <tên lệnh>`; lỗi giữa chừng thì rollback.
  Số phần tử khai cho cổng **không nhỏ hơn** số phần tử thật sự bị thêm / sửa (test chung
  `Nc0KiemLaiTests.EveryWriteTool_DeclaresAtLeastTheElementsItChanges_…`). Tài liệu chỉ đọc, family editor, không có tài liệu:
  `ToolService` từ chối trước khi chạy như mọi lệnh ghi (test chung `ToolBehaviorTests.DocumentProblems_StopEveryWriteTool`).
- **Lệnh xuất** (M2): khai `writes: true` để đi cùng đường với lệnh ghi (xem trước N10 chặn được, nhật ký ghi, tài liệu chỉ
  đọc / family editor bị từ chối), nhưng `WriteIntent` khai **0 phần tử** và `Scope = Export` / `ExportTemporaryTransaction`:
  không đổi mô hình, không có bước Ctrl+Z, không tính vào cộng dồn 50. Cổng an toàn hỏi khi xuất lớn (Đ1). Ghi đĩa chỉ vào
  thư mục do add-in dựng (Đ2), không bao giờ nhận đường dẫn từ Claude.
- Không lệnh nào có tham số chứa `confirm`, `force`, `skip`, `bypass`, `override`, `unsafe`, `silent`, `quiet`, `yes`,
  `assume`… (mục 8 của `cho-cam.md`). Tên lệnh, tham số không chứa `code`, `script`, `exec`, `macro`, `command`…
- Mô tả lệnh, lỗi tiếng Anh có gợi ý sửa; câu trong hộp xác nhận và tên lệnh ở dòng trạng thái tiếng Việt (truyền qua
  `ToolEntry` và `WriteIntent.Summary`).
- Mọi gọi Revit API chạy trên luồng chính qua hàng đợi `ExternalEvent` có sẵn (`MainThreadDispatcher`); không gọi Revit API
  từ luồng nền, kể cả đọc thư viện family hay ghi file Excel (ghi file nhỏ trên luồng chính trong cùng lệnh).
- **Hộp thoại phải tránh** (chặn luồng chính, Claude không bấm được): `PrintManager` / máy in "Microsoft Print to PDF" (mở hộp
  Save As), `PostableCommand` (mở giao diện Revit), `UIDocument.PromptForFamilyInstancePlacement`,
  `UIDocument.GetRevitUIFamilyLoadOptions` (hộp "family đã có"). Cảnh báo trong Transaction gom bằng `IFailuresPreprocessor`
  của `RevitTransactions` như cũ.
- Nguồn tra API: tớ đối chiếu từng lớp / hàm nêu dưới đây trong `RevitAPI.xml` / `RevitAPIUI.xml` của gói
  `Nice3point.Revit.Api.*` bốn đời (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0) trong kho NuGet trên máy cloud, ngày 09/12/2026,
  và so danh sách thành viên đời 2024 với 2027 của các lớp dùng tới. "Có ở cả bốn đời" nghĩa là có trong bốn file XML đó;
  **hành vi thật trên Revit vẫn cần kiểm**. Trang trợ giúp Autodesk và revitapidocs bị mạng của phiên chặn (thử 09/12/2026,
  proxy trả 403).

### V0. Sửa theo thử tay trên Revit thật (chen vào khi có lỗi)

Chưa biết lỗi. V0 là một **vòng lặp**: mỗi lần cậu gửi danh sách lỗi là một vòng `V0-<n>` (n = 1, 2, …).

- **Cậu gửi lỗi thế nào.** Gõ trong phiên luồng chính, mỗi lỗi một dòng theo mẫu (thiếu ô nào cũng được, luồng chính hỏi lại):

  | # | Đời Revit | Checklist, mục | Cậu làm / gõ gì | Thấy gì | Mong thấy gì | Mức cậu thấy | Kèm theo |
  | --- | --- | --- | --- | --- | --- | --- | --- |
  | 1 | 2025 | `checklist-nc2.md` mục 3 | "đặt thang thẳng rộng 1200…" | Revit báo lỗi, không có thang | Có thang | Nặng | ảnh chụp; đoạn `%LocalAppData%\AIchatREVIT\logs\commands.log` quanh lúc lỗi |

  Không gửi file `.rvt` hay bản vẽ thật của khách; ảnh chụp chỉ của dự án thử. Luồng chính chép danh sách vào
  `docs/nang-cap-2/loi-thu-tay-<n>.md` (trên nhánh của vòng đó).
- **Phân loại (agent phân loại, mới, ~30 phút, nhánh `rvt/v0-<n>-phan-loai`):** đọc danh sách, tìm chỗ trong mã, gán:
  - **mức A, chặn:** Revit treo / văng; mô hình hỏng hay mất dữ liệu; cổng an toàn không hỏi khi phải hỏi; ghi file ra ngoài
    thư mục cho phép; lộ thông tin đăng nhập;
  - **mức B, sai kết quả:** lệnh tạo sai vị trí, sai số đo, sai đơn vị, báo lỗi sai;
  - **mức C:** giao diện lệch kiểu Revit, lời văn, chậm;
  - **D, không phải lỗi:** yêu cầu mới. Thuộc hai nhóm của đợt 2 thì chuyển vào đợt M tương ứng (nếu đợt đó chưa chạy) hoặc
    ghi "đề xuất để sau"; ngoài phạm vi thì ghi "để sau", không làm.

  Kèm vùng file: **lệnh** (`Tools.Core`, `Tools`, `Mcp`), **khung chat** (`Chat`, `Chat.Core`, `Agent`, phần giao diện của
  `Addin`), **bộ cài** (`installer/`, `build.ps1`, CI). Ghi bảng vào `loi-thu-tay-<n>.md`.
- **Sửa:** mỗi vùng có lỗi một agent (tối đa 3, tính vào giới hạn chung), nhánh `rvt/v0-<n>-lenh`, `rvt/v0-<n>-khung-chat`,
  `rvt/v0-<n>-bo-cai`, tách từ **commit khép mới nhất đã xong** của làn đang giữ vùng đó (K1, K2, K3, NT, KM0, KA, KB… — chọn
  commit mới nhất chứa phần bị lỗi). Mỗi lỗi: viết test tái hiện trên Revit giả nếu tái hiện được (test đỏ trước, xanh sau);
  không tái hiện được ngoài Revit thật thì sửa theo nguyên nhân đọc được và ghi "chưa kiểm được trên Revit thật".
- **Test:** mỗi nhánh sửa một agent test khác (`rvt/v0-<n>-test-<vùng>`); rồi gộp ngắn `rvt/v0-<n>-gop` (toàn bộ test, bốn
  đời, CI). Bước gộp kế tiếp của làn (G/K của đợt 1, GA/GB/MG của đợt 2) gộp `rvt/v0-<n>-gop` vào.
- **Ưu tiên (Đ14):** lỗi mức A sửa ngay ở chỗ trống đầu tiên, trước mọi đợt M chưa bắt đầu; mức B, C vào chỗ trống kế tiếp
  theo thứ tự của mục 3.3 (sau đợt 1, trước đợt M chưa bắt đầu). Vùng file đang bị một bước khác sửa thì chờ bước đó khép.
  V0 không dừng đợt nào đang chạy.
- **Điều kiện xong một vòng:** mọi lỗi A, B có commit sửa hoặc lý do không sửa; test tái hiện xanh; toàn bộ test, bốn đời, CI
  xanh; `docs/checklist-v0-<n>.md` liệt kê đúng các mục cậu thử lại; bàn giao `docs/ban-giao/v0-<n>.md`.
- **Rủi ro:** lỗi chỉ có trên Revit thật (đồ hoạ, hộp thoại) không tái hiện được ⇒ cần cậu thử lại; sửa lỗi ở file mà một đợt
  song song cũng sửa ⇒ chờ khép; lỗi do Claude Code đổi bản ⇒ ghi phiên bản Claude Code cậu dùng.

### M0. Chỗ cắm đợt 2 và đường "lệnh xuất" (nối tiếp, ngay sau K1)

- **Nhánh:** `rvt/m0-cho-cam`, bản clone `/home/user/aichat-m0`, tách từ commit cuối của `rvt/nc-khep-1` (K1), gộp
  `origin/rvt/quy-tac-lam-viec` và nhánh `rvt/nang-cap-2-ke-hoach` (để có tài liệu này).
- **Việc:**
  1. `TC/ToolGroups.cs`: năm chỗ giữ `// m1:` … `// m5:` sau `// nc10:`. Sửa test của N0 cho nhận cả hai kiểu
     (`Nc0ChoCamTests.ToolGroupsFile_HasTenPlaceholders_…` → mười lăm chỗ; regex `// (nc|m)(\d+): `; tên nhóm `m<k>-` nằm dưới
     `// m<k>:`). Test tĩnh (`StaticRulesTests`, `Nc0KiemLaiTests`, `AdversarialToolTests`) nhận file `X.M<k>.cs` như
     `X.Nc<N>.cs`.
  2. `WriteScope.Export` và `WriteScope.ExportTemporaryTransaction` (`TC/Backend.cs`); `T/RevitTransactions.cs` thêm hai nhánh:
     - `Export`: kiểm không có Transaction nào đang mở (`!document.IsModifiable`), chạy việc **ngoài** Transaction, trả cảnh
       báo rỗng; lỗi thì `ToolException` rõ;
     - `ExportTemporaryTransaction`: mở Transaction tên `AIchatREVIT: <lệnh>` có `FailureCollector`, chạy việc, **luôn
       `RollBack()`** kể cả khi thành công (mô hình không đổi, không có bước Ctrl+Z). Lý do: `Document.Export(…,
       IFCExportOptions)` ghi trong XML "requires that document is modifiable, therefore there must be a transaction already
       open".

     Test tĩnh mới: hai giá trị này chỉ có trong `TC/Groups/Export*.cs`, `TC/Backend.cs`, `T/RevitTransactions.cs`; lệnh khai
     `Scope` xuất phải khai 0 phần tử và tên bắt đầu `export_`. `RevitTransactions.cs` vẫn không `partial`. Revit giả
     (`FakeRevit.cs`, M0 được sửa): `RunWrite` với scope xuất đánh dấu "đang xuất"; hàm ghi giả nào gọi trong lúc đó
     (`WriteOp()`) thì ném lỗi; hàm xuất giả gọi `ExportOp()` (kiểm đang ở scope xuất, ghi file giả vào thư mục tạm của test).
     `CommittedScopes` ghi scope xuất để test thấy "không có bước hoàn tác".
  3. **Cổng an toàn hỏi khi xuất lớn** (Đ1): `WriteIntent` thêm `ExportItems` (số sheet / view / bảng sẽ xuất) và
     `ExportTarget` (chữ: định dạng, thư mục rút gọn), chỉ đặt được qua hàm dựng riêng `WriteIntent.ForExport(…)` (đặt luôn
     `ElementCount = 0`, `Scope`). `SafetyPolicyGate.ReasonFor`: thêm `ConfirmationReason.LargeExport` khi `ExportItems >
     ToolLimits.ConfirmAboveExportItems` hoặc `Scope == ExportTemporaryTransaction` (IFC luôn hỏi). Không tính vào cộng dồn,
     không reset cộng dồn. `SafetyTexts.cs` thêm câu hỏi tiếng Việt: "Claude muốn xuất 24 sheet ra PDF vào thư mục
     Documents\AIchatREVIT\Xuat\…\2026-12-09_143005. Revit sẽ bận trong lúc xuất. Xuất không?" (nút Có / Không, mặc định Không);
     `src/AIchatREVIT.Addin/RevitConfirmation.cs` hiện câu đó. Từ chối thì Claude nhận "the user declined the export".
     `SafetyBypassTests` thêm: không có đường xuất nào không qua `ToolContext.Write`; `ForExport` không nhận số phần tử khác 0.
  4. **Thư mục xuất** (`TC/Files/ExportLocations.cs`, thuần .NET, test được): gốc `Environment.SpecialFolder.MyDocuments` +
     `AIchatREVIT\Xuat\` (Đ2); thư mục con `<tên file dự án làm sạch>\<yyyy-MM-dd_HHmmss>\` tạo mới mỗi lệnh xuất (trùng giây
     thì thêm `_2`, `_3`); không bao giờ ghi vào thư mục đã có file. Tên làm sạch: bỏ ký tự `\ / : * ? " < > |` và ký tự điều
     khiển, bỏ dấu chấm / khoảng trắng cuối, chặn tên thiết bị Windows (`CON`, `PRN`, `AUX`, `NUL`, `COM1`…), cắt
     `MaxExportFileNameChars`; tên rỗng thì `AIchatREVIT`. Kiểm dung lượng trống (`DriveInfo.AvailableFreeSpace` ≥
     `ExportMinFreeDiskMb`) trước khi xuất. Gốc thay được bằng hàm dựng `internal` cho test (thư mục tạm ngẫu nhiên); add-in
     dùng gốc mặc định, **không sửa `McpHost.cs`** (N6, N10 sửa file đó).
  5. **Đường dẫn an toàn** (`TC/Files/SafePaths.cs`): chuẩn hoá (`Path.GetFullPath`), kiểm nằm trong gốc (so theo thư mục,
     không theo chuỗi đầu), không `..`, không đường dẫn mạng (`\\`), không đi qua junction / symlink (thuộc tính
     `FileAttributes.ReparsePoint` trên từng tầng, cùng cách `SkillFileStore.PassesThroughLink` nhưng viết lại trong
     `Tools.Core`, không tham chiếu `AIchatREVIT.Skills`). Dùng cho thư mục xuất (M2) và thư viện family (M5).
  6. **Giới hạn lệnh xuất mỗi lượt chat:** `ToolLimits.MaxExportsPerTurn`; cổng đếm số lệnh xuất đã chạy trong lượt (cùng
     chỗ đếm cộng dồn, đặt lại ở `BeginTurn`), quá thì từ chối kèm lời giải thích (chặn Claude lặp xuất).
  7. `TypeKind.CurtainWall`, `TypeKind.Mullion` (mục 3.5): `Backend.cs`, `ReadTools.KindNames`, `ToolContext.KindName`,
     `RevitBackend.cs` (`FilteredElementCollector.OfClass(typeof(WallType))` lọc `Kind == WallKind.Curtain`;
     `OfClass(typeof(MullionType))`), `FakeRevit.Kho.cs` (một loại tường kính "Curtain Wall: Storefront", một loại đố
     "Rectangular Mullion: 50 x 150mm"). `list_types kind=wall` giữ nguyên (vẫn liệt kê cả tường kính, để ảnh chụp
     `tools/list` của N0 không đổi ngoài câu nối thêm cho `kind` mới).
  8. Đọc bàn giao N2 (`docs/ban-giao/nc2.md`) và mã `RunStairsScope`: ghi vào `cho-cam-m.md` cách M3 tạo **nhiều vế, cung,
     chiếu nghỉ** trong cùng một scope. Nếu cách của N2 chỉ cho thang thẳng (ví dụ scope tự gọi `CreateStraightRun`), M0 tổng
     quát hoá phần chung (scope nhận một hàm việc tùy ý trên id cầu thang mới) để M3 **không** phải sửa `RevitTransactions.cs`.
  9. Đo độ dài `tools/list` trên commit xuất phát; ghi phần ngân sách còn lại cho M1…M5 (mục 3.6).
  10. Viết `docs/nang-cap-2/cho-cam-m.md` (ngắn, chỉ phần khác `docs/nang-cap/cho-cam.md`: hậu tố, chỗ giữ, đường lệnh xuất,
      `ExportLocations`, `SafePaths`, `TypeKind` mới, cách viết mẫu `WriteToolSamples` cho lệnh xuất: thư mục xuất của test
      là thư mục tạm).
- **Lệnh MCP mới:** không. `list_types` nhận thêm `kind=curtain_wall`, `kind=mullion`.
- **Revit API dùng:** `WallType.Kind`, `WallKind.Curtain`, `MullionType` (bốn đời, XML 09/12/2026). Không có chỗ khác
  giữa các đời.
- **Test tự động:** toàn bộ test cũ xanh, không sửa kỳ vọng ngoài test đếm chỗ giữ, regex hậu tố, ảnh chụp `tools/list` (chỉ
  thêm câu mô tả `kind` mới). Test mới `TT/Tools/M0/`: nhóm lệnh xuất **giả** trong test (không vào `src/`) chứng minh: không
  mở Transaction (scope `Export`), Transaction tạm luôn huỷ (mô hình giả không đổi, không có bước hoàn tác), cổng hỏi khi quá
  `ConfirmAboveExportItems` và luôn hỏi với scope tạm, Không thì không có file, xem trước (nếu N10 đã có ở commit xuất phát;
  không thì để MG kiểm) chặn lệnh xuất, quá `MaxExportsPerTurn` bị từ chối; `ExportLocations`: tên độc (`..\..\x`, `CON`,
  ký tự cấm, 300 ký tự, chỉ dấu chấm), hai lần xuất cùng giây không trùng thư mục, gốc là junction thì từ chối (Windows; trên
  Linux dùng symlink), thiếu dung lượng thì từ chối; `SafePaths` các ca vượt gốc.
- **Điều kiện xong:** build bốn đời 0 cảnh báo; toàn bộ test xanh máy cloud và CI ba nền; `tools/list` của mọi lệnh cũ giống
  hệt trước M0 trừ câu `kind` mới; `cho-cam-m.md` đủ để làm theo; bàn giao `docs/ban-giao/m0.md` có bảng con số.
- **Rủi ro:** test chung của N0 đếm chỗ giữ cứng (sửa đúng chỗ, không nới); Transaction tạm cho IFC có thể bị Revit coi là
  "đang sửa" với phần tử workshared người khác giữ (huỷ nên không lưu gì; cần kiểm); câu hỏi xuất phải phân biệt rõ với câu hỏi
  ghi (khách không nghĩ là đổi mô hình).
- **Thử tay:** không có mục mới (không đổi hành vi). Checklist M0 ghi "mọi mục checklist giai đoạn 3 vẫn đạt; `list_types
  kind=curtain_wall` liệt kê đúng các loại tường kính của template".
- **Test M0** (agent khác, `rvt/m0-test`): so `tools/list` trước / sau; thử thêm nhóm lệnh `m9-thu` theo `cho-cam-m.md` trong
  bản clone tạm; thử lách thư mục xuất (Claude gửi tên file có `..`, đường dẫn tuyệt đối, tên dài, Unicode, tên thiết bị).
  Commit cuối là **KM0**.

### LƯỢT A (từ KM0)

#### M1. Sửa hàng loạt, tự đánh số

- **Nhánh:** `rvt/m1-sua-hang-loat`, bản clone `/home/user/aichat-m1`. File nhóm: `TC/Groups/BulkEditTools.cs`,
  `TC/Groups/NumberingTools.cs`; bộ lọc dùng chung trong đợt: `TC/Bulk/ElementFilter.cs` (đọc tham số, so sánh, không chạm
  Revit), `TC/Bulk/Numbering.cs` (xếp thứ tự, sinh số, kiểm trùng).
- **Bộ lọc** (`filter`, dùng chung cho bốn lệnh):
  - `category` (bắt buộc): `wall`, `curtain_wall`, `floor`, `ceiling`, `roof`, `column`, `beam`, `door`, `window`, `room`,
    `stairs`, `railing`, `family` (đồ đạc, thiết bị… như `list_elements`). Không có tầng, trục (đổi chúng làm dời phần tử
    khác: dùng `set_parameter`);
  - `level` (tên tầng, tuỳ chọn); `type` (đúng "Family: Type" hoặc đúng tên loại, tuỳ chọn); `selected_only` (tuỳ chọn);
  - `where` (≤ `MaxFilterConditions`): `parameter` (tên như bảng Properties), `op` (`equals`, `not_equals`, `contains`,
    `greater_than`, `less_than`, `is_empty`, `is_not_empty`), `value`. Đọc thông số phần tử trước, không có thì thông số loại
    (lọc theo thông số loại được, sửa thì không). Số so theo mm / độ / m² (đổi qua `IUnitConverter`), `equals` chiều dài có
    dung sai `PointToleranceMm`; chữ không phân biệt hoa thường; tên thông số không có thì lỗi liệt kê tối đa 30 tên thông
    số có của phần tử đầu tiên.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử (cổng an toàn) | Ghi chú |
| --- | --- | --- | --- | --- |
| `find_elements` | đọc | `filter`, `limit` (≤ `ToolLimits.MaxListElements` 200 có sẵn), `offset` | — | Trả tổng số khớp, mỗi phần tử: id, "Family: Type", tầng, giá trị các thông số trong `where`. Để Claude nói với cậu trước "sẽ đổi 35 cửa" |
| `change_types` | ghi | `element_ids` (≤ `MaxBulkElements`) **hoặc** `filter`; `new_type` | số phần tử đổi loại; `ElementIds` = các phần tử đó | `Element.IsValidType(doc, ids, typeId)` kiểm trước; sai thì lỗi liệt kê loại hợp lệ chung (`Element.GetValidTypes(doc, ids)`, tối đa 30). `Element.ChangeTypeId(doc, ICollection<ElementId>, typeId)` một lần; Revit trả map phần tử mới khi đổi tấm tường kính ↔ tường thường: báo id mới. Phần tử trong nhóm (group) hay trong family đã nạp: XML ghi ném `InvalidOperationException` ⇒ lỗi rõ, không đổi gì. Trả số phần tử đã đổi, loại cũ → mới (gom theo loại cũ) |
| `set_parameters_by_filter` | ghi | `element_ids` **hoặc** `filter`; `changes` (≤ `MaxBulkParameterChanges`): `parameter`, `value` (cùng giá trị cho mọi phần tử) | số phần tử bị sửa; `ElementIds` = các phần tử đó | Chỉ thông số phần tử (instance), như `set_parameter`; đổi giá trị bằng `ParameterConversion` có sẵn (`internal` trong `Tools.Core`, gọi được). Kiểm **mọi** phần tử trước khi mở bước hoàn tác (thông số có, không chỉ đọc, đúng kiểu); một phần tử sai thì không sửa gì và nêu phần tử đó. Ghi bằng `IRevitWriter.SetParameter` có sẵn (vòng lặp trong một lần ghi). Thông số Mark / Number trùng nhau sau khi sửa: Revit chỉ cảnh báo, gom vào `warnings` |
| `renumber_elements` | ghi | `category` (`room`, `door`, `window`); `element_ids` **hoặc** `filter` (thường chỉ `level`); `mode` **bắt buộc** với cửa: `sequence` hoặc `by_room` (Đ6); `prefix`, `suffix`, `start`, `step`, `digits` (số chữ số, thêm 0 đằng trước); `order` (`rows` trái → phải rồi trên → dưới, `columns` trên → dưới rồi trái → phải, `as_listed` theo `element_ids`) | số phần tử đổi số (phần tử giữ nguyên số không tính); `ElementIds` = các phần tử đó | Phòng: thông số `ROOM_NUMBER` (`SpatialElement.Number`); cửa đi, cửa sổ: `ALL_MODEL_MARK`. Xếp thứ tự theo điểm đặt (phòng: điểm vị trí; cửa: điểm đặt), cùng hàng khi chênh Y dưới `RowToleranceMm`. `by_room`: số phòng của `FamilyInstance.ToRoom` (không có thì `FromRoom`; cả hai theo giai đoạn cuối của dự án) + chữ A, B, C… theo thứ tự; cửa không thuộc phòng nào thì không đánh, liệt kê. Số mới trùng số của phần tử **ngoài** tập (cùng loại) thì từ chối cả lệnh, liệt kê (Đ7). Trả bảng số cũ → mới |

- **Workshared / chỉ đọc / family editor:** `ElementIds` đủ để `ToolContext.Write` từ chối phần tử người khác giữ (cả tập,
  không làm nửa vời). Tập 2 000 phần tử: kiểm workshared từng phần tử trước (`WorksharingUtils.GetCheckoutStatus` có sẵn ở
  `RevitCompat`).
- **Khác biệt giữa các đời:** `Element.ChangeTypeId(Document, ICollection<ElementId>, ElementId)`, `IsValidType`,
  `GetValidTypes`, `LookupParameter`, `SpatialElement.Number`, `FamilyInstance.ToRoom` / `FromRoom`,
  `BuiltInParameter.ROOM_NUMBER` / `ALL_MODEL_MARK` có ở cả bốn đời. 2027 thêm `Element.GetChangeTypeElementType` (không
  dùng). Không cần `RevitCompat.M1.cs`.
- **Giao diện:** không có. Hộp xác nhận có sẵn hiện "Đổi loại 60 cửa đi sang D2: 900 x 2100." khi quá 50.
- **Test tự động:** `TT/Tools/M1/`: bộ lọc (từng `op`, số đơn vị mm / độ, dung sai, chữ hoa thường, thông số loại chỉ để
  lọc, tên thông số sai có gợi ý); `change_types` (loại không hợp lệ liệt kê loại đúng; 60 phần tử thì hỏi, Không thì mô hình
  không đổi; cộng dồn: 30 + 30 trong một lượt thì lần hai hỏi); `set_parameters_by_filter` (một phần tử sai thì không sửa gì;
  thông số chỉ đọc; không nhận tầng); `renumber_elements` (thứ tự hàng / cột / dung sai hàng, `digits`, `by_room` có phòng
  hai cửa → 101A, 101B, cửa không phòng bị bỏ và liệt kê, trùng số ngoài tập bị từ chối, `mode` thiếu với cửa bị từ chối); một
  bước hoàn tác; rollback khi lỗi giữa chừng (`FailAtWrite`); qua HTTP thật. Nghiệm thu `TT/NghiemThu/M1Tests.cs`: "đổi tất
  cả cửa tầng 2 thành loại D2" (Claude giả gọi `find_elements` rồi `change_types`), "đặt chiều cao bậu cửa sổ tầng 1 là 900",
  "đánh số phòng tầng 1 từ 101", "đánh số cửa theo phòng".
- **Điều kiện xong:** 4 lệnh trong `tools/list`, mẫu ghi đủ (`WriteToolSamples.M1.cs`, ba lệnh ghi khai ở
  `CountsExistingElements`), mẫu schema đủ; trong ngân sách độ dài; build bốn đời 0 cảnh báo; toàn bộ test xanh; checklist
  `docs/checklist-m1.md`; bàn giao `docs/ban-giao/m1.md` có bảng con số và quyết định tự chọn.
- **Rủi ro:** tên thông số theo ngôn ngữ Revit (bản tiếng Việt / tiếng Anh) ⇒ lỗi trả tên thật; lọc 2 000 phần tử trên luồng
  chính chậm (đo trên Revit thật, ghi thời gian vào bàn giao); `ToRoom` / `FromRoom` theo giai đoạn cuối có thể khác giai đoạn
  của view cậu đang xem (mô tả lệnh nói rõ); phòng chưa đặt (không vị trí) không xếp được ⇒ bỏ và liệt kê.
- **Thử tay (dự kiến `checklist-m1.md`):** "có bao nhiêu cửa ở tầng 2" khớp bảng thống kê; "đổi tất cả cửa tầng 2 thành loại
  D2" (tạo trước loại D2): đúng số cửa, Ctrl+Z một lần về như cũ; làm với hơn 50 cửa thì có hộp hỏi; "đánh số phòng tầng 1 từ
  101 theo hàng từ trái sang" khớp mặt bằng; "đánh số cửa theo phòng" ra 101A, 101B; số trùng phòng tầng khác thì Claude báo,
  mô hình không đổi.

#### M2. Xuất bản: PDF, DWG, IFC, Excel

- **Nhánh:** `rvt/m2-xuat-ban`, bản clone `/home/user/aichat-m2`. File nhóm: `TC/Groups/ExportSheetTools.cs`,
  `TC/Groups/ExportIfcTools.cs`, `TC/Groups/ExportScheduleTools.cs` (tên bắt đầu `Export` theo test tĩnh của M0); ghi `.xlsx`:
  `TC/Export/XlsxWriter.cs`; nút ribbon: `src/AIchatREVIT.Addin/Commands/OpenExportFolderCommand.cs` + một dòng ở
  `src/AIchatREVIT.Addin/RibbonSetup.cs`.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Cổng | Ghi chú |
| --- | --- | --- | --- | --- |
| `export_sheets` | xuất | `format` (`pdf` / `dwg`); `sheets` (số sheet hoặc tên, ≤ `MaxExportSheetsPdf` / `MaxExportSheetsDwg`) **hoặc** `all_sheets: true`; `views` (tên view, tuỳ chọn, cùng trần); `combine` (chỉ PDF; mặc định theo Đ4); `file_name` (tên gợi ý, được làm sạch); `dwg_setup` (tên thiết lập xuất DWG đã lưu trong dự án; không có thì thiết lập mặc định) | `WriteIntent.ForExport`, `Scope = Export`, `ExportItems` = số sheet + view; hỏi khi quá `ConfirmAboveExportItems` | Kiểm `View.CanBePrinted` từng view trước, view không in được thì bỏ và liệt kê. **PDF:** `Document.Export(folder, IList<ElementId>, PDFExportOptions)`; `PaperFormat = ExportPaperFormat.Default` (khổ theo sheet), `Combine`, `FileName` (khi gộp), `StopOnError = false` rồi kiểm file thật có trên đĩa; khi không gộp thì xuất **từng sheet một lần gọi** với `Combine = true` và `FileName` = "<số sheet> - <tên sheet>" đã làm sạch (tên đoán trước được, không phụ thuộc quy tắc đặt tên của Revit). Revit 2025+ có `PDFExportOptions.SetExportInBackground` (2024 không có): đặt `false` qua `RevitCompat.M2.cs` để lệnh chỉ trả lời khi file đã ghi xong. **DWG:** `Document.Export(folder, name, ICollection<ElementId>, DWGExportOptions)`, mỗi sheet một lần gọi; `DWGExportOptions.GetPredefinedOptions(doc, setup)` (tên sai thì lỗi liệt kê `ExportDWGSettings.ListNames(doc)`), `MergedViews = true` (một file mỗi sheet, không sinh file xref rời). Trả thư mục, danh sách file (tên, KB), view bị bỏ kèm lý do, thời gian chạy |
| `export_ifc` | xuất | `version` (`ifc2x3_cv2` mặc định theo Đ5, `ifc4_rv`, `ifc4_dtv`); `view` (tên view 3D: chỉ xuất phần tử thấy trong view; không có thì cả mô hình); `file_name` | `ForExport`, `Scope = ExportTemporaryTransaction`, `ExportItems` = 1; **luôn hỏi** (Đ1) | `Document.Export(folder, name, IFCExportOptions)`; `IFCExportOptions.FileVersion` (`IFCVersion.IFC2x3CV2`, `IFC4RV`, `IFC4DTV`, có ở cả bốn đời; `IFC4x3RV` / `IFC4x3DTV` chỉ có ở 2027: không đưa vào danh sách bản này), `FilterViewId`. Chạy trong Transaction tạm của M0 (huỷ sau khi xuất: mô hình không đổi, không có bước Ctrl+Z). Lỗi XML nêu: mô-đun IFC không có (`OptionalFunctionalityNotAvailableException`), tài liệu đang ở chế độ sửa, xuất tạm bị tắt ⇒ câu lỗi rõ. Revit dùng bộ xuất IFC đang cài (bản đi kèm Revit hoặc bản cậu tự cập nhật) |
| `export_schedules` | xuất | `schedules` (tên, ≤ `MaxSchedulesPerWorkbook`) **hoặc** `all_schedules: true`; `file_name` | `ForExport`, `Scope = Export`, `ExportItems` = số bảng | Đọc trên luồng chính: `ViewSchedule.GetTableData().GetSectionData(SectionType.Header / Body)`, `NumberOfRows`, `NumberOfColumns`, `TableView.GetCellText(SectionType, row, col)` (có ở cả bốn đời; `ViewSchedule.GetCellText` không có). Bỏ bảng revision của khung tên (`IsTitleblockRevisionSchedule`) và bảng keynote (`IsInternalKeynoteSchedule`). Bảng quá `MaxScheduleRows` dòng thì cắt, báo. Ghi **một** file `.xlsx`, mỗi bảng một trang (tên trang làm sạch, ≤ 31 ký tự, không trùng). Không dùng `ViewSchedule.Export` (ra file chữ `.txt`) |

- **`.xlsx` tự viết (Đ3), không thêm thư viện:** `XlsxWriter` dùng `System.IO.Compression.ZipArchive` (có trong
  netstandard2.0; Skill vẽ đã dùng cho `.docx` và chạy được trong Revit cả ba nền). Gồm `[Content_Types].xml`, `_rels/.rels`,
  `xl/workbook.xml`, `xl/_rels/workbook.xml.rels`, `xl/styles.xml` (một kiểu đậm cho dòng tiêu đề), `xl/worksheets/sheet<n>.xml`.
  Ô chữ ghi dạng **inline string** (`t="inlineStr"`): Excel không coi là công thức dù chữ bắt đầu bằng `=`, `+`, `-`, `@`
  (chặn kiểu tấn công "chèn công thức" của CSV). Ô chỉ có số (dạng invariant, không đơn vị) ghi dạng số để cộng được. Ký tự
  XML không hợp lệ bị bỏ; ô dài quá 32 767 ký tự (giới hạn của Excel, số kỹ thuật) bị cắt. Ghi vào file tạm cùng thư mục
  rồi đổi tên. Không ghi công thức, macro, liên kết.
- **Nút "Thư mục xuất" trên tab AIchatREVIT** (thay cho việc tự mở file): `OpenExportFolderCommand` mở thư mục gốc xuất
  (tạo nếu chưa có) bằng Explorer qua **chỗ gọi tiến trình đã được phép** (`SystemProcessLauncher` của `Agent` hoặc
  `ExternalEditing` của Skill vẽ; test tĩnh `SkillStaticRulesTests` chỉ cho `ProcessStartInfo` ở hai file đó — agent chọn cách
  không phải thêm chỗ mới). Biểu tượng và chữ theo cách các nút hiện có trong `RibbonSetup.cs`. Add-in **không bao giờ** tự mở
  file vừa xuất. Không sửa khung chat (khung chat đang do lượt 3 của đợt 1 sửa).
- **Nhật ký lệnh:** ghi tên lệnh, định dạng, số file, thư mục rút gọn; không ghi nội dung.
- **Khác biệt giữa các đời:** chỉ `SetExportInBackground` (2025+) ⇒ `RevitCompat.M2.cs`. Các hàm còn lại
  (`Document.Export` ba dạng trên, `PDFExportOptions`, `DWGExportOptions.GetPredefinedOptions`, `ACADExportOptions.MergedViews`,
  `ExportDWGSettings.ListNames`, `IFCExportOptions.FileVersion` / `FilterViewId`, `View.CanBePrinted`, `TableView.GetCellText`,
  `TableData.GetSectionData`) có ở cả bốn đời. 2024 có `ViewSchedule.ImageRowHeight` mà 2027 bỏ (không dùng).
- **Giao diện:** hộp hỏi xuất của M0; nút "Thư mục xuất".
- **Test tự động:** `TT/Tools/M2/`: Revit giả ghi file giả có tên đúng như Revit thật sẽ ghi; tên sheet độc (`../`, `CON`,
  `A101: Mặt bằng*`); hai lần xuất liền không ghi đè; quá 20 sheet thì hỏi, Không thì thư mục không có file; IFC luôn hỏi,
  mô hình giả không đổi, không có bước hoàn tác; view không in được bị bỏ và liệt kê; quá `MaxExportsPerTurn` bị từ chối;
  `XlsxWriter` (mở lại bằng `ZipArchive` + đọc XML có tắt DTD: đúng số trang, ô chữ có `=SUM(A1)` vẫn là chữ, số là số, tên
  trang trùng / dài / ký tự cấm, ký tự điều khiển bị bỏ); nếu N8 đã có ở commit xuất phát thì đọc lại file bằng bộ đọc
  `.xlsx` của N8 (không thì bước MG thêm test này). Nghiệm thu `TT/NghiemThu/M2Tests.cs`: "in tất cả sheet ra PDF", "xuất DWG
  sheet A101 đến A105", "xuất IFC cả mô hình" (hỏi), "xuất bảng thống kê cửa và phòng ra Excel".
- **Điều kiện xong:** 3 lệnh có mặt, mẫu ghi đủ (lệnh xuất khai 0 phần tử); nút ribbon build bốn đời; toàn bộ test xanh;
  checklist `docs/checklist-m2.md`; bàn giao `docs/ban-giao/m2.md` ghi rõ "chưa xuất thật trên Revit".
- **Rủi ro:** cao nhất của lượt A cùng M3. Xuất lâu làm Revit đứng (giới hạn số sheet mỗi lần; quá `FinishTimeout` 4 phút thì
  Claude nhận "chưa rõ kết quả", file vẫn được ghi, Claude đọc lại thư mục bằng lần gọi sau — Đ16); `Document.Export` PDF
  ném lỗi khi Revit.ini tắt chạy nền (XML) ⇒ câu lỗi rõ; Documents đồng bộ OneDrive thì file xuất lên mây của cậu (Đ2 ghi
  rõ); thiết lập DWG của văn phòng đặt lớp / màu khác ý (dùng đúng thiết lập cậu chọn); IFC trong tài liệu workshared cần kiểm.
- **Thử tay (dự kiến `checklist-m2.md`):** "in sheet A101, A102 ra PDF": file trong `Documents\AIchatREVIT\Xuat\…`, đúng khổ;
  nút "Thư mục xuất" mở đúng chỗ; "in 25 sheet" thì có hộp hỏi; "xuất DWG theo thiết lập <tên>" mở được trong AutoCAD / trình
  xem DWG; "xuất IFC IFC2x3" hỏi rồi ra file mở được bằng trình xem IFC miễn phí, Ctrl+Z không có bước "export_ifc"; "xuất
  bảng thống kê cửa ra Excel" mở được trong Excel, cột đúng, số cộng được; gỡ cài đặt không xoá thư mục xuất.

#### M3. Cầu thang xoắn, cầu thang theo nét

- **Nhánh:** `rvt/m3-cau-thang`, bản clone `/home/user/aichat-m3`. File nhóm: `TC/Groups/StairsSpiralTools.cs`,
  `TC/Groups/StairsSketchTools.cs` (tên bắt đầu `Stairs` để test tĩnh của N0 cho dùng `WriteScope.StairsEdit`); hình học:
  lớp mới `TC/Stairs/SketchedRunGeometry.cs` (thuần toán, không chạm Revit, test được).
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử | Ghi chú |
| --- | --- | --- | --- | --- |
| `create_spiral_stairs` | ghi | `base_level`, `top_level`, `stairs_type` (tuỳ chọn), `stairs` (≤ `MaxSpiralStairs`): `center` `{x_mm, y_mm}`, `radius_mm` (bán kính đường đi giữa vế), `start_angle_deg`, `clockwise` (mặc định `false`: đi lên ngược chiều kim đồng hồ), `included_angle_deg` (tuỳ chọn), `width_mm` (tuỳ chọn) | theo đúng cách đếm của N2 cho một cầu thang (cầu thang + vế + lan can tự tạo) | Trong `StairsEditScope` của N2 (`WriteScope.StairsEdit`, một bước hoàn tác): `StairsRun.CreateSpiralRun(doc, stairsId, center, radius, startAngle, includedAngle, clockwise, StairsRunJustification.Center)`; tâm Z = cao độ chân thang (XML: tâm sai Z thì ném lỗi). Không nói `included_angle_deg` thì tính từ số bậc Revit đặt cho loại thang (`Stairs.DesiredRisersNumber` sau khi tạo cầu thang rỗng) × chiều sâu bậc / bán kính; quá `MaxSpiralAngleDeg` thì từ chối, gợi ý tăng bán kính. Bán kính ngoài [`MinSpiralRadiusMm`, `MaxSpiralRadiusMm`] từ chối (XML: Revit chỉ nhận ≤ 30 000 feet, quá nhỏ so với bề rộng thì `ArgumentsInconsistentException`). Trả số bậc, chiều cao bậc, góc thực, bán kính |
| `create_sketched_stairs` | ghi | `base_level`, `top_level`, `stairs_type`, `width_mm`, `runs` (≤ `MaxSketchedRuns`): mỗi vế một đường đi `path` (≤ `MaxStairsPathPoints` điểm mm, đoạn thẳng nối nhau; đoạn cung khai bằng điểm giữa `arc_through`) | một cầu thang (như trên) | Đ13. Mỗi vế: add-in tính hai đường biên (đường đi lệch ±`width_mm`/2), các đường bậc vuông góc đường đi chia đều theo chiều dài, rồi `StairsRun.CreateSketchedRun(doc, stairsId, baseElevation, boundaryCurves, riserCurves, stairsPath)`; số bậc chia cho các vế theo chiều dài (tổng = số bậc Revit đặt cho loại thang), cao độ chân mỗi vế cộng dồn. Giữa hai vế liền nhau: `StairsLanding.CreateAutomaticLanding(doc, run1, run2)`; không được thì `StairsLanding.CreateSketchedLanding(doc, stairsId, CurveLoop, baseElevation)` hình chữ nhật ở chỗ gặp. Đường đi tự cắt, góc gấp trong một vế (không tiếp tuyến), vế ngắn hơn hai bậc ⇒ từ chối với lý do. Thang chữ L, chữ U = hai, ba vế thẳng |

- **Một bước hoàn tác:** dùng `RunStairsScope` của N2 (đã điền ở lượt 1) đúng như N2 dùng, theo hướng dẫn M0 ghi trong
  `cho-cam-m.md`. **Không sửa `RevitTransactions.cs`.** Nếu thấy thiếu chỗ cắm thì báo luồng chính, không tự sửa.
- **Khác biệt giữa các đời:** `CreateSpiralRun`, `CreateSketchedRun`, `CreateSketchedRunWithSlopeData`,
  `StairsLanding.CreateAutomaticLanding`, `CreateSketchedLanding`, `StairsEditScope.Start(ElementId, ElementId)`, các thuộc
  tính `Stairs.ActualRisersNumber`, `ActualRiserHeight`, `ActualTreadDepth`, `DesiredRisersNumber`,
  `GetAssociatedRailings` có ở cả bốn đời. Chưa thấy chỗ khác.
- **Giao diện:** không có.
- **Test tự động:** `TT/Tools/M3/`: hình học (đường biên song song đúng khoảng, đường bậc vuông góc, chia bậc theo chiều dài,
  cung qua ba điểm, đường tự cắt / góc gấp bị từ chối, vế quá ngắn); xoắn (góc tự tính đúng công thức, quá 360° bị từ chối,
  chiều quay); scope cầu thang là một bước hoàn tác trong Revit giả; lỗi giữa chừng không để lại gì; qua HTTP thật. Nghiệm thu
  `TT/NghiemThu/M3Tests.cs`: "đặt cầu thang xoắn bán kính 1000 tâm (5000, 5000) từ Level 1 lên Level 2", "cầu thang chữ L
  rộng 1100: vế 1 từ (0,0) lên (0,3000), quay phải tới (2500,3000)", "cầu thang cong theo cung".
- **Điều kiện xong:** 2 lệnh có mặt; build bốn đời; test xanh; checklist `docs/checklist-m3.md`; bàn giao `docs/ban-giao/m3.md`.
- **Rủi ro:** cao nhất của đợt 2. Revit từ chối hình học "sketched run" mà API không nói rõ lý do (`RegenerationFailedException`
  ⇒ báo cả kích thước đã thử); chiếu nghỉ tự động không tạo được với vế cong; lan can tự tạo theo loại thang có thể chồng
  tường; bản Revit thật có thể đòi chiều cao vế khớp đúng bội số chiều cao bậc. Cần thử tay sớm (vì vậy M3 lấy chỗ đầu lượt A).
- **Thử tay (dự kiến `checklist-m3.md`):** thang xoắn đúng tâm, đúng bán kính, đi đúng tầng dưới lên tầng trên, chiều quay đúng;
  thang chữ L và chữ U có chiếu nghỉ, nhìn 3D liền; thang cong; Ctrl+Z một lần bỏ hết (kể cả lan can, chiếu nghỉ); xem
  `Stairs` Properties số bậc khớp kết quả Claude báo.

**Gộp GA** (`rvt/m-gop-a`, từ KM0): gộp M1, M2, M3 và commit khép mới nhất đã xong của đợt 1 (mục 3.4). Chỗ chồng dự kiến:
ba dòng ở ba chỗ giữ của `ToolGroups.cs`; một dòng `RibbonSetup.cs` (nếu 17b / bước 16 đã sửa file này thì gỡ tay). Kiểm
tổng độ dài `tools/list`. **Test M1, M2, M3** song song (`rvt/m1-test`, `rvt/m2-test`, `rvt/m3-test`). **Khép KA**
(`rvt/m-khep-a`).

### LƯỢT B (từ KA)

#### M4. Tường kính, mái đùn, đường phân phòng

- **Nhánh:** `rvt/m4-tuong-kinh-mai-phong`, bản clone `/home/user/aichat-m4`. File nhóm: `TC/Groups/CurtainWallTools.cs`,
  `TC/Groups/ExtrusionRoofTools.cs`, `TC/Groups/RoomSeparationTools.cs`; hình học biên dạng đứng:
  `TC/Roofs/ProfileGeometry.cs`.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử | Ghi chú |
| --- | --- | --- | --- | --- |
| `create_curtain_walls` | ghi | `level`, `curtain_type` (`list_types kind=curtain_wall`), `segments` (≤ `MaxCurtainWalls`) `{start, end}` mm, `height_mm` **hoặc** `top_level`, `base_offset_mm`; `grid` (tuỳ chọn): `vertical_spacing_mm`, `horizontal_spacing_mm` (≥ `MinCurtainSpacingMm`), `mullion_type` (tuỳ chọn, `list_types kind=mullion`) | tường + đường lưới + đố, **tính trước đúng số**: đố trên một đường lưới = số ô nó cắt qua (đường đứng: số đường ngang + 1; ngược lại) | `Wall.Create(doc, line, typeId, levelId, height, offset, false, false)` như `create_walls`, nhưng chỉ nhận `WallType` có `Kind == WallKind.Curtain` (loại khác ⇒ gợi ý `create_walls`). Lưới thêm vào **từng tường** (Đ11): `wall.CurtainGrid.AddGridLine(isUGridLine, point, false)` tại khoảng cách đều từ đầu tường / từ chân tường (điểm trên mặt phẳng tường); đố: `CurtainGridLine.AddMullions(segment, mullionType, false)` cho mọi đoạn (`AllSegmentCurves`). Không đổi thông số loại. Loại tường kính đã có lưới tự động theo loại thì báo "loại này đã tự chia, lưới thêm sẽ chồng" và từ chối `grid`. Trả id tường, số ô, kích thước ô thực. **Cần kiểm trên Revit thật:** đường U là ngang hay đứng với tường kính, toạ độ `point` có phải nằm trên mặt tường |
| `create_extrusion_roof` | ghi | `level`, `roof_type`, `plane` `{start, end}` mm (đường trên mặt bằng; biên dạng vẽ trong mặt phẳng đứng qua đường này); `profile` (≤ `MaxRoofProfilePoints`): điểm `{u_mm, z_mm}` (u dọc `plane` tính từ `start`, z cao hơn tầng), đoạn cung bằng `arc_through`; `extrude_from_mm`, `extrude_to_mm` (đo vuông góc mặt phẳng, dương về **bên trái** hướng start → end nhìn từ trên) | 2 (mặt phẳng tham chiếu + mái) | `Document.Create.NewReferencePlane(bubbleEnd, freeEnd, cutVec, view)` (mặt phẳng đứng; `view` = mặt bằng của tầng nếu có, cần kiểm có nhận `null` không), đặt tên "AIchatREVIT roof <số>" (Đ12); rồi `Document.Create.NewExtrusionRoof(CurveArray profile, ReferencePlane, Level, RoofType, extrusionStart, extrusionEnd)`. XML: biên dạng phải liền, **hở** (một đường không khép), không tự cắt, nằm trong mặt phẳng; kiểm trước trong `ProfileGeometry`. Trả id mái, id mặt phẳng, chiều dài đùn, cao độ đỉnh. **Cần kiểm:** chiều pháp tuyến của mặt phẳng tham chiếu (để `extrude_from/to` đúng phía) |
| `create_room_separation_lines` | ghi | `level`, `lines` (≤ `MaxRoomSeparationLines`) `{start, end}` mm | số đường + 1 nếu phải tạo mặt phẳng vẽ mới | `SketchPlane.Create(doc, levelId)`, `Document.Create.NewRoomBoundaryLines(sketchPlane, CurveArray, view)`; `view` = mặt bằng của tầng (không có thì lỗi kèm gợi ý `create_views` của N3). Đọc phòng trên tầng trước / sau (hàm đọc riêng của đợt trong `Backend.M4.cs`, không dùng chung hàm N1) để trả "phòng đổi diện tích: 101 từ 40,2 m² còn 22,1 m²; vùng kín mới chưa có phòng ở …" giúp Claude gọi `create_rooms` tiếp |

- **Khác biệt giữa các đời:** `Wall.Create`, `WallType.Kind`, `Wall.CurtainGrid`, `CurtainGrid.AddGridLine` /
  `GetUGridLineIds` / `GetVGridLineIds` / `GetMullionIds`, `CurtainGridLine.AddMullions`, `MullionType`,
  `ItemFactoryBase.NewReferencePlane`, `Creation.Document.NewExtrusionRoof`, `NewRoomBoundaryLines`, `SketchPlane.Create(Document,
  ElementId)` có ở cả bốn đời. `Wall` của 2027 thêm nhóm hàm "attachment / wrapping" (không dùng). Không cần `RevitCompat.M4.cs`.
- **Giao diện:** không có.
- **Test tự động:** `TT/Tools/M4/`: số phần tử khai cho cổng đúng bằng số Revit giả tạo (tường, lưới, đố) — bộ đếm chung của
  N0 bắt; 4 tường kính × lưới 1 500 mm vượt 50 thì hỏi; loại tường thường bị từ chối; khoảng lưới nhỏ hơn tối thiểu bị từ chối;
  biên dạng mái khép kín / tự cắt / dưới 2 điểm bị từ chối; cung qua ba điểm thẳng hàng bị từ chối; chiều `extrude_from/to`;
  đường phân phòng không có mặt bằng thì gợi ý; kết quả liệt kê phòng đổi diện tích. Nghiệm thu `TT/NghiemThu/M4Tests.cs`:
  "dựng mặt tiền kính dài 12 m cao 7 m chia ô 1 500 × 1 750 có đố", "lợp mái vòm cung cao 2 m trên hiên rộng 6 m dài 10 m",
  "chia phòng khách bếp bằng đường phân phòng rồi tạo hai phòng".
- **Điều kiện xong:** 3 lệnh có mặt; build bốn đời; test xanh; checklist `docs/checklist-m4.md`; bàn giao `docs/ban-giao/m4.md`.
- **Rủi ro:** hướng U/V và cách lấy điểm của lưới tường kính (cần kiểm, có thể phải đổi công thức sau thử tay); mặt phẳng
  tham chiếu hiện trên mặt bằng (Đ12); xoá mặt phẳng tham chiếu có thể làm hỏng mái (ghi trong lời dặn); đường phân phòng trùng
  tường làm Revit cảnh báo (gom vào `warnings`).
- **Thử tay (dự kiến `checklist-m4.md`):** tường kính đúng chiều dài, chiều cao, ô chia đúng khoảng, có đố, Ctrl+Z một lần bỏ
  hết; mái vòm nhìn 3D đúng phía, đúng chiều dài đùn; đường phân phòng hiện trên mặt bằng, phòng tách đúng diện tích.

#### M5. Đặt family gắn chủ; tìm và nạp family từ thư viện Revit

- **Nhánh:** `rvt/m5-dat-family`, bản clone `/home/user/aichat-m5`. File nhóm: `TC/Groups/HostedFamilyTools.cs`,
  `TC/Groups/LibraryFamilyTools.cs`; tìm file: `TC/Library/LibraryIndex.cs` (thuần .NET, dùng `SafePaths` của M0); phần Revit
  nạp family: `T/RevitWriter.M5.cs` và lớp mới `T/NoOverwriteFamilyLoadOptions.cs` (cài `IFamilyLoadOptions`).
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử | Ghi chú |
| --- | --- | --- | --- | --- |
| `place_hosted_families` | ghi | `family_type` (`list_types kind=family`, cột cách đặt `hosted` / `work_plane`), `instances` (≤ `MaxHostedInstances`), mỗi mục **một** kiểu chủ: `wall` (`wall_id`, `along_mm` từ đầu tường, `elevation_mm` từ chân tường, `side` `exterior` / `interior`) hoặc `floor` (`floor_id`, điểm `{x_mm, y_mm}`, đặt trên mặt trên) hoặc `ceiling` (`ceiling_id`, điểm, đặt ở mặt dưới); `rotation_deg` | số family đặt; `ElementIds` rỗng (chỉ tạo mới; chủ không bị sửa) | Theo `PlacementKind` có sẵn: `Hosted` (`OneLevelBasedHosted`, ví dụ tủ treo, lavabo gắn tường) ⇒ `Document.Create.NewFamilyInstance(XYZ, FamilySymbol, Element host, Level, StructuralType.NonStructural)`; `WorkPlane` (family đặt trên mặt, face-based) ⇒ `NewFamilyInstance(Reference face, XYZ, XYZ refDir, FamilySymbol)` với mặt lấy từ `HostObjectUtils.GetSideFaces(host, ShellLayerType.Exterior / Interior)`, `GetTopFaces`, `GetBottomFaces`; xoay bằng hướng `refDir`. `FamilySymbol.Activate()` như cột. Family theo tầng ⇒ gợi ý `place_family_instance`; cửa đi / cửa sổ ⇒ `place_door_window`. Điểm nằm ngoài chủ (ngoài chiều dài tường, ngoài biên sàn) ⇒ từ chối trước khi ghi. Trả id, điểm thực, chủ |
| `find_library_families` | đọc | `name_contains` (bắt buộc), `folder_contains` (tuỳ chọn), `limit` (≤ `MaxLibraryResults`), `offset` | — | Đ9. Gốc = `Application.GetLibraryPaths()` (các thư mục Revit khai trong Options › File Locations › Places, kể cả thư viện chuẩn), **chỉ** thư mục trên ổ của máy (bỏ `\\` mạng), không đi qua junction / symlink. Tìm file `.rfa`, sâu tối đa `MaxLibrarySearchDepth` tầng, dừng sau `MaxLibraryFilesScanned` file (báo "chưa tìm hết"). Trả tên thư viện, đường dẫn **tương đối**, cỡ KB, đời Revit đã lưu (`BasicFileInfo.Extract(path).Format`; family mới hơn Revit đang chạy ⇒ đánh dấu "không nạp được"). Kết quả lưu trong bộ nhớ của phiên cho `load_family` |
| `load_family` | ghi | `library` (tên thư viện từ `find_library_families`), `path` (đường dẫn tương đối từ kết quả đó), `types` (tuỳ chọn: chỉ nạp các loại này) | 1 family (cộng số loại nạp); `ElementIds` rỗng | Kiểm lại đường dẫn bằng `SafePaths` (trong gốc, không `..`, không tuyệt đối, không mạng, không junction), đuôi `.rfa`, cỡ ≤ `MaxFamilyFileMb`, không mới hơn đời Revit. Family cùng tên đã có trong dự án ⇒ từ chối, báo dùng bản đã có (**không ghi đè**). Nạp: `Document.LoadFamilySymbol(path, type, options, out symbol)` cho từng loại, hoặc `Document.LoadFamily(path, options, out family)` khi không nói loại; `options` = `NoOverwriteFamilyLoadOptions` (`OnFamilyFound` / `OnSharedFamilyFound` trả "không ghi đè"). Không dùng `UIDocument.GetRevitUIFamilyLoadOptions` (hộp thoại). Trong một bước hoàn tác `AIchatREVIT: load_family` (XML không nói rõ có cần Transaction; dự án dùng Transaction như mọi lệnh ghi — cần kiểm). Quá `MaxFamilyLoadsPerTurn` trong một lượt thì từ chối |

- **Bản quyền nội dung Autodesk:** add-in chỉ nạp family từ thư viện Revit **đã cài trên máy của cậu** vào dự án của cậu, như
  cậu tự bấm Load Family. Bộ cài **không** đóng gói family nào của Autodesk; test chỉ dùng file `.rfa` giả dựng lúc chạy
  (Revit giả không đọc nội dung `.rfa`).
- **An toàn của file `.rfa`:** nạp family không mở family đó thành tài liệu đang làm việc, nên macro tài liệu (nếu có) không
  chạy — **cần kiểm** trên Revit thật với cài đặt bảo mật macro mặc định. Đ9 có phương án "chỉ family đã nạp" nếu cậu không
  muốn rủi ro này; khi đó bỏ hai lệnh thư viện, `place_hosted_families` vẫn làm.
- **Khác biệt giữa các đời:** `NewFamilyInstance` các dạng trên, `HostObjectUtils.GetSideFaces / GetTopFaces /
  GetBottomFaces`, `FamilySymbol.Activate`, `Application.GetLibraryPaths`, `Document.LoadFamily(String, IFamilyLoadOptions,
  out Family)`, `LoadFamilySymbol(String, String, IFamilyLoadOptions, out FamilySymbol)`, `IFamilyLoadOptions`,
  `BasicFileInfo.Extract` / `Format` / `IsSavedInLaterVersion` có ở cả bốn đời. 2027 thêm `FamilySymbol.Origin` (không dùng).
- **Giao diện:** không có.
- **Test tự động:** `TT/Tools/M5/`: đặt gắn tường (vị trí theo `along_mm` / `elevation_mm`, ngoài chiều dài tường bị từ chối,
  loại đặt theo tầng được gợi ý lệnh đúng); `LibraryIndex` trên thư mục tạm (độ sâu, giới hạn số file, không theo junction /
  symlink, bỏ đường mạng, chỉ `.rfa`, phân trang); `load_family` (đường dẫn có `..`, tuyệt đối, đuôi khác, quá cỡ, không có
  trong kết quả tìm, family trùng tên ⇒ từ chối; thành công ⇒ một bước hoàn tác); qua HTTP thật. Nghiệm thu
  `TT/NghiemThu/M5Tests.cs`: "đặt tủ treo bếp dọc tường 12345 cao 1 500", "tìm và nạp bàn ăn tròn từ thư viện rồi đặt giữa
  phòng 101".
- **Điều kiện xong:** 3 lệnh có mặt; build bốn đời; test xanh; checklist `docs/checklist-m5.md`; bàn giao `docs/ban-giao/m5.md`.
- **Rủi ro:** máy không cài thư viện chuẩn (từ Revit 2023 thư viện tải riêng) ⇒ lệnh tìm báo "Revit chưa khai thư viện nào",
  gợi ý cậu tải trong Revit; family đặt trên mặt cần đúng mặt (tường nhiều lớp, mặt cong ⇒ từ chối); quét thư viện lớn chậm
  trên luồng chính (giới hạn số file; đo trên Revit thật).
- **Thử tay (dự kiến `checklist-m5.md`):** tủ treo gắn đúng tường, đúng cao độ, đúng mặt trong / ngoài; đèn ốp trần dưới trần;
  "tìm bàn ăn trong thư viện" ra danh sách; nạp rồi đặt; nạp lại family đã có thì Claude báo, không ghi đè; Ctrl+Z một lần bỏ
  family vừa nạp.

**Gộp GB** (`rvt/m-gop-b`, từ KA): gộp M4, M5 và commit khép mới nhất đã xong của đợt 1. **Test M4, M5** song song
(`rvt/m4-test`, `rvt/m5-test`). **Khép KB** (`rvt/m-khep-b`).

### MG. Gộp làn đợt 2 với đợt 1

- **Nhánh:** `rvt/m-gop-cuoi`, agent mới, tách từ commit cuối của NT (`rvt/nc-test-tong`, đã gộp hai làn của đợt 1 và quản lý
  thiết bị 17c), gộp KB và mọi `rvt/v0-<n>-gop` chưa gộp.
- **Việc:** gỡ chỗ chồng (dự kiến ít: đợt 2 chỉ thêm file và dòng đăng ký); chạy toàn bộ test, build bốn đời, đọc CI. Bổ sung
  test chỗ giao nhau chưa kiểm được lúc đợt 1 chưa xong: xem trước (N10) chặn mọi lệnh ghi và lệnh xuất mới (dùng
  `WriteToolSamples`: không có file nào trong thư mục xuất); `.xlsx` của M2 đọc lại được bằng bộ đọc của N8; lịch sử (N7)
  không lưu nội dung file xuất; tổng độ dài `tools/list` (cả khoảng 48 lệnh) dưới 80 000.
- **Điều kiện xong:** toàn bộ test, bốn đời, CI xanh; bàn giao `docs/ban-giao/m-gop-cuoi.md`.

### MT. Test cuối đợt 2

- **Nhánh:** `rvt/m-test-tong`, agent chưa viết hay test đợt nào của đợt 2. Rà chỗ giao nhau: lệnh mới với cộng dồn ngưỡng,
  với skill (skill dặn "đổi loại không cần hỏi" vẫn bị hỏi khi quá 50), với xem trước, với lịch sử; lệnh xuất với cổng (không
  tính vào cộng dồn, IFC luôn hỏi); thư mục xuất và thư viện family với mọi kiểu đường dẫn độc; bộ cài không chứa file mới của
  Autodesk hay Claude Code, gỡ cài đặt không xoá `Documents\AIchatREVIT\Xuat` (thêm kiểm vào `test-installer.ps1` nếu MG chưa
  làm); số lệnh và độ dài `tools/list`; bốn đời; toàn bộ test; CI. Sửa một lượt, chạy lại đủ test.
- Viết `docs/nang-cap-2/bao-cao.md`: đã làm gì, kết quả từng bước, gom mọi bảng "Con số chờ chủ dự án duyệt" và "Quyết định
  tự chọn", checklist thử tay gộp, việc chỉ chủ dự án làm được, việc còn lại.
- **Sau MT** (ngoài kế hoạch này, `CLAUDE.md` 290e327): bước test toàn bộ `rvt/test-toan-bo` chạy khi cả 17c, NT và MT xong;
  rồi mới tới báo cáo tổng quan.

## 5. File mỗi đợt sửa

Chữ tắt: `TC` = `src/AIchatREVIT.Tools.Core/`, `T` = `src/AIchatREVIT.Tools/`, `TT` = `tests/AIchatREVIT.Tests/`,
`A` = `src/AIchatREVIT.Addin/`. "Một dòng" = chỉ thêm dòng đăng ký ở chỗ giữ sẵn.

| Đợt | File riêng (tạo mới) | File chung chạm tới |
| --- | --- | --- |
| V0 | `docs/nang-cap-2/loi-thu-tay-<n>.md`, `docs/checklist-v0-<n>.md`, `docs/ban-giao/v0-<n>.md`, test tái hiện | Tùy lỗi, trong đúng vùng file của nhánh (lệnh / khung chat / bộ cài) |
| M0 | `TC/Files/ExportLocations.cs`, `TC/Files/SafePaths.cs`, `TC/ToolLimits.M0.cs`, `TT/Tools/M0/*`, `docs/nang-cap-2/cho-cam-m.md`, `docs/ban-giao/m0.md`, `docs/checklist-m0.md` | `TC/ToolGroups.cs` (năm dòng chú thích sau `// nc10:`), `TC/Backend.cs` (`WriteScope`, `TypeKind`), `TC/Safety.cs` (`WriteIntent.ForExport`), `TC/SafetyPolicy.cs`, `TC/SafetyTexts.cs`, `TC/ReadTools.cs` (`kind` mới), `TC/ToolContext.cs` (`KindName`), `T/RevitTransactions.cs`, `T/RevitBackend.cs`, `A/RevitConfirmation.cs`, `TT/Tools/FakeRevit.cs`, `TT/Tools/FakeRevit.Kho.cs`, `TT/Tools/StaticRulesTests.cs`, `TT/Tools/SafetyBypassTests.cs`, `TT/Tools/Nc0/Nc0ChoCamTests.cs`, `TT/Tools/Nc0/Nc0KiemLaiTests.cs`, `TT/Tools/AdversarialToolTests.cs`, `TT/Tools/Nc0/ToolListSnapshotTests.cs` + ảnh chụp (câu `kind` mới) |
| M1 | `TC/Groups/BulkEditTools.cs`, `NumberingTools.cs`, `TC/Bulk/*`, `TC/ToolLimits.M1.cs`, `TC/Backend.M1.cs`, `T/RevitBackend.M1.cs`, `T/RevitWriter.M1.cs`, `TT/Tools/FakeRevit.M1.cs`, `WriteToolSamples.M1.cs`, `SchemaSamples.M1.cs`, `TT/Tools/M1/*`, `TT/NghiemThu/M1Tests.cs`, `docs/checklist-m1.md`, `docs/ban-giao/m1.md` | `TC/ToolGroups.cs` (một dòng) |
| M2 | như M1 với hậu tố `M2`, nhóm `ExportSheetTools.cs`, `ExportIfcTools.cs`, `ExportScheduleTools.cs`, `TC/Export/XlsxWriter.cs`, `T/RevitCompat.M2.cs`, `A/Commands/OpenExportFolderCommand.cs` | `TC/ToolGroups.cs` (một dòng), `A/RibbonSetup.cs` (một nút) |
| M3 | như M1 với hậu tố `M3`, nhóm `StairsSpiralTools.cs`, `StairsSketchTools.cs`, `TC/Stairs/SketchedRunGeometry.cs` | `TC/ToolGroups.cs` (một dòng). Không sửa `T/RevitTransactions.cs` |
| M4 | như M1 với hậu tố `M4`, nhóm `CurtainWallTools.cs`, `ExtrusionRoofTools.cs`, `RoomSeparationTools.cs`, `TC/Roofs/ProfileGeometry.cs` | `TC/ToolGroups.cs` (một dòng) |
| M5 | như M1 với hậu tố `M5`, nhóm `HostedFamilyTools.cs`, `LibraryFamilyTools.cs`, `TC/Library/LibraryIndex.cs`, `T/NoOverwriteFamilyLoadOptions.cs` | `TC/ToolGroups.cs` (một dòng) |
| GA, GB, KA, KB | `docs/ban-giao/m-gop-<a|b>.md`, `m-khep-<a|b>.md` | `README.md`, `docs/tong-quan.md`, `build.ps1` (danh sách checklist), `docs/viet-skill-ve.md` |
| MG | `docs/ban-giao/m-gop-cuoi.md`, test chỗ giao nhau `TT/Gop/Dot2*.cs` | như GA; `tests/AIchatREVIT.InstallerTest/test-installer.ps1` (thư mục xuất còn nguyên sau gỡ) |
| MT | `docs/nang-cap-2/bao-cao.md`, `docs/ban-giao/m-test-tong.md` | sửa lỗi tìm được |

Ba đợt trong lượt A, hai đợt trong lượt B **không có file chung** ngoài `TC/ToolGroups.cs` (dòng ở chỗ giữ riêng). So với
đợt 1 đang chạy: M0 chỉ chạm `RevitTransactions.cs` / `StaticRulesTests.cs` sau khi N2 đã khép (K1); không chạm
`ToolService.cs`, `Mcp/`, `CommandLog.cs`, `McpHost.cs`, `SafetyServices.cs` (N6, N10), khung chat (N7, N8, 17b), bộ cài và CI
(N9). M2 chạm `A/RibbonSetup.cs` mà kế hoạch đợt 1 không sửa.

## 6. Con số chờ chủ dự án duyệt

Chuỗi dùng ngay cột "Đề xuất" (dặn 09/12/2026). Mỗi số nằm ở `ToolLimits.M<k>.cs` / `ToolDefaults` của đợt (cột "Ở đâu"),
đổi một chỗ. Ngưỡng hỏi lại 50 phần tử, cộng dồn 50 trong lượt và mọi số của đợt 1 giữ nguyên.

| # | Đề xuất | Ở đâu | Khách thấy gì | Vì sao |
| --- | --- | --- | --- | --- |
| 1 | 20 sheet / view | `ToolLimits.ConfirmAboveExportItems` (M0) | Xuất quá 20 sheet / view / bảng một lần thì Revit hỏi trước | Xuất lớn làm Revit đứng vài phút; 20 sheet vừa một bộ hồ sơ nhỏ |
| 2 | Luôn hỏi | `SafetyPolicyGate` (M0) | Xuất IFC luôn có hộp hỏi | IFC xuất cả mô hình, lâu nhất (Đ1) |
| 3 | 1 024 MB | `ExportMinFreeDiskMb` (M0) | Ổ còn dưới 1 GB thì không xuất, Claude báo | Tránh đầy ổ hệ thống giữa chừng |
| 4 | 80 ký tự | `MaxExportFileNameChars` (M0) | Tên file xuất dài hơn bị cắt | Đường dẫn Windows dài quá 260 ký tự hay lỗi |
| 5 | 10 lệnh | `MaxExportsPerTurn` (M0) | Một lượt chat Claude xuất tối đa 10 lần | Chặn Claude lặp xuất đầy ổ |
| 6 | `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>` | `ExportLocations` (M0) | Mọi file xuất nằm ở đây, mỗi lần một thư mục mới | Đ2 |
| 7 | 2 000 | `MaxBulkElements` (M1) | Một lần sửa hàng loạt tối đa 2 000 phần tử (quá 50 vẫn hỏi) | Đủ cửa / phòng của một công trình lớn; giữ luồng chính không đứng lâu |
| 8 | 5 | `MaxFilterConditions` (M1) | Một bộ lọc tối đa 5 điều kiện | Câu yêu cầu thường 1–3 điều kiện |
| 9 | 10 | `MaxBulkParameterChanges` (M1) | Một lần đổi tối đa 10 thông số cho cả tập | Nhiều hơn thì nên tách cho dễ kiểm |
| 10 | 1 000 | `MaxRenumberElements` (M1) | Một lần đánh số tối đa 1 000 phần tử | Đủ một công trình |
| 11 | Bắt đầu 1, bước 1, không thêm số 0 | `ToolDefaults` (M1) | Không nói gì thì đánh 1, 2, 3… | Không đoán kiểu "101" thay cậu; Claude hỏi nếu cậu muốn khác |
| 12 | Theo hàng: trái → phải, trên → dưới | `ToolDefaults` (M1) | Không nói thứ tự thì đánh như đọc sách | Cách đánh số phổ biến trên mặt bằng |
| 13 | 1 000 mm | `RowToleranceMm` (M1) | Phòng / cửa lệch nhau theo chiều dọc dưới 1 m coi như cùng hàng | Tránh hàng bị xé vì lệch vài trăm mm |
| 14 | 30 ký tự | `MaxNumberChars` (M1) | Số phòng / Mark dài hơn bị từ chối | Chặn nhầm |
| 15 | 50 sheet | `MaxExportSheetsPdf` (M2) | Một lần in PDF tối đa 50 sheet (Claude chia nhiều lần nếu hơn) | Giữ mỗi lần dưới khoảng 4 phút |
| 16 | 20 sheet | `MaxExportSheetsDwg` (M2) | Một lần xuất DWG tối đa 20 sheet | DWG chậm hơn PDF |
| 17 | Gộp một file | `ToolDefaults.PdfCombine` (M2) | In nhiều sheet ra một file PDF, trừ khi cậu nói "mỗi sheet một file" | Giống mặc định hộp Export PDF của Revit (Đ4) |
| 18 | Có (merged) | `ToolDefaults.DwgMergedViews` (M2) | Mỗi sheet một file DWG, không kèm file xref rời | Dễ gửi đi |
| 19 | IFC2x3 CV 2.0 | `ToolDefaults.IfcVersion` (M2) | Không nói phiên bản thì xuất IFC2x3 | Đ5 |
| 20 | 20 bảng | `MaxSchedulesPerWorkbook` (M2) | Một file Excel tối đa 20 trang bảng | Đủ bộ thống kê thường gặp |
| 21 | 20 000 dòng | `MaxScheduleRows` (M2) | Bảng dài hơn bị cắt, Claude báo | Đọc ô trên luồng chính, giữ Revit không đứng lâu |
| 22 | 5 | `MaxSpiralStairs` (M3) | Tối đa 5 thang xoắn mỗi lần | Thang ít, mỗi cái nhiều phần tử phụ |
| 23 | 500 / 10 000 mm | `MinSpiralRadiusMm`, `MaxSpiralRadiusMm` (M3) | Bán kính thang xoắn ngoài khoảng này bị từ chối | Chặn số vô lý; Revit cũng từ chối bán kính quá nhỏ so với bề rộng |
| 24 | 360° | `MaxSpiralAngleDeg` (M3) | Thang xoắn quay quá một vòng bị từ chối, gợi ý tăng bán kính | Quá một vòng thì thang chồng lên chính nó |
| 25 | Ngược chiều kim đồng hồ | `ToolDefaults.SpiralClockwise = false` (M3) | Không nói chiều thì đi lên ngược chiều kim đồng hồ | Chọn một chiều cố định, kết quả ghi rõ |
| 26 | 4 vế / 50 điểm | `MaxSketchedRuns`, `MaxStairsPathPoints` (M3) | Thang theo nét tối đa 4 vế, đường đi tối đa 50 điểm | Đủ chữ L, chữ U, thang cong |
| 27 | 50 | `MaxCurtainWalls` (M4) | Tối đa 50 tường kính mỗi lần | Mặt tiền nhiều đoạn |
| 28 | 300 / 12 000 mm | `MinCurtainSpacingMm`, `MaxCurtainSpacingMm` (M4) | Khoảng chia lưới ngoài khoảng này bị từ chối | Chặn nhập nhầm đơn vị |
| 29 | 200 | `MaxCurtainGridLines` (M4) | Một tường kính tối đa 200 đường lưới | Giữ số đố hợp lý |
| 30 | 50 điểm / 300 000 mm | `MaxRoofProfilePoints`, `MaxExtrusionMm` (M4) | Biên dạng mái tối đa 50 điểm; mái đùn dài tối đa 300 m | Chặn số vô lý |
| 31 | 200 | `MaxRoomSeparationLines` (M4) | Tối đa 200 đường phân phòng mỗi lần | Bằng trần tường |
| 32 | 200 | `MaxHostedInstances` (M5) | Tối đa 200 family gắn chủ mỗi lần (quá 50 vẫn hỏi) | Ít hơn family thường |
| 33 | 50 kết quả; 8 tầng thư mục; 50 000 file | `MaxLibraryResults`, `MaxLibrarySearchDepth`, `MaxLibraryFilesScanned` (M5) | Tìm thư viện trả tối đa 50 family mỗi trang; quét không quá sâu, không quá nhiều | Thư viện chuẩn khoảng vài nghìn file; giữ Revit không đứng |
| 34 | 50 MB | `MaxFamilyFileMb` (M5) | File family lớn hơn không nạp | Family thường dưới 5 MB |
| 35 | 10 | `MaxFamilyLoadsPerTurn` (M5) | Một lượt chat nạp tối đa 10 family | Chặn nạp tràn lan làm nặng dự án |
| 36 | 1 200 ký tự trung bình mỗi lệnh mới; trần 80 000 giữ nguyên | test của M0 và từng đợt | Không thấy trực tiếp; danh sách lệnh gửi Claude mỗi lượt không quá dài | Mục 3.6 |

Số kỹ thuật khách không thấy (không cần duyệt, ghi ở bàn giao từng đợt): định dạng tên thư mục con, số lần thử khi trùng
giây, giới hạn 32 767 ký tự mỗi ô của Excel, số tên thông số liệt kê trong lỗi (30), thứ tự đăng ký nhóm lệnh.

## 7. Điểm cần chủ dự án chốt

Chuỗi làm theo **đề xuất** ngay (dặn 09/12/2026); mọi đề xuất đổi lại được sau. Agent ghi điểm đã làm theo vào "Quyết định
tự chọn" của bàn giao.

| # | Câu hỏi (lời thường) | Các lựa chọn và hệ quả | Đề xuất (làm ngay) |
| --- | --- | --- | --- |
| Đ1 | Claude xuất file (PDF, DWG, IFC, Excel) có phải hỏi cậu trước không? Xuất không đổi bản vẽ nhưng ghi file ra ổ và có thể làm Revit đứng vài phút | (a) Xuất nhỏ không hỏi; quá 20 sheet hoặc IFC thì hỏi. (b) Lần nào cũng hỏi: chắc chắn nhưng phiền khi chỉ xuất một bảng. (c) Không bao giờ hỏi | **(a)**. Mọi lần xuất vẫn chỉ ghi vào thư mục riêng, không ghi đè, Claude báo đường dẫn |
| Đ2 | File xuất để ở đâu? | (a) `Documents\AIchatREVIT\Xuat\<tên dự án>\<ngày_giờ>\`: dễ tìm, có nút "Thư mục xuất"; nếu Documents của cậu đồng bộ OneDrive thì file cũng lên OneDrive. (b) Cạnh file dự án: tiện nhưng có thể ghi vào thư mục mạng dùng chung của văn phòng. (c) Thư mục ẩn của add-in: an toàn nhưng khó tìm | **(a)**, tên thư mục không dấu để trình xuất DWG / IFC cũ không lỗi đường dẫn |
| Đ3 | Xuất bảng thống kê ra dạng gì? | (a) File Excel `.xlsx` do add-in tự viết, không thêm thư viện. (b) CSV: rẻ hơn chút, nhưng Excel mở CSV có thể lỗi dấu phẩy thập phân và chạy công thức lạ trong ô. (c) Dùng thư viện Excel bên ngoài: nhiều định dạng hơn, rủi ro xung đột trong Revit | **(a)** |
| Đ4 | In nhiều sheet ra PDF: một file hay mỗi sheet một file? | (a) Gộp một file (như Revit), nói "mỗi sheet một file" thì tách. (b) Mỗi sheet một file mặc định | **(a)** |
| Đ5 | Xuất IFC mặc định phiên bản nào? | (a) IFC2x3 Coordination View 2.0: phổ biến nhất, phần mềm nào cũng đọc. (b) IFC4 Reference View: mới hơn, một số phần mềm cũ chưa đọc tốt | **(a)**, nói "IFC4" thì xuất IFC4 |
| Đ6 | Đánh số cửa kiểu nào? | (a) Bắt Claude nói rõ một trong hai kiểu: số chạy (D01, D02…) hoặc theo phòng (101A, 101B); không nói thì Claude hỏi cậu. (b) Mặc định số chạy. (c) Mặc định theo phòng | **(a)**: không đoán thay cậu |
| Đ7 | Số mới trùng số của phòng / cửa khác không nằm trong lần đánh số thì sao? | (a) Không đánh gì, Claude báo số trùng để cậu chọn cách khác. (b) Vẫn đánh, Revit hiện cảnh báo trùng | **(a)** |
| Đ8 | Có cho sửa thông số của **loại** hàng loạt (đổi một loại là đổi mọi phần tử dùng loại đó)? | (a) Không ở bản này; đổi loại cho phần tử thì dùng "đổi loại". (b) Có, kèm hỏi lại | **(a)**, ghi "để sau" |
| Đ9 | Đặt family: chỉ family đã có trong dự án, hay cho nạp thêm từ thư viện Revit trên máy? | (a) Cho nạp, nhưng chỉ từ các thư mục thư viện Revit khai báo trên máy (không thư mục mạng), chỉ file `.rfa` dưới 50 MB, không ghi đè family đã có, mỗi lượt tối đa 10. (b) Chỉ family đã nạp: an toàn nhất, cậu tự nạp bằng Load Family. (c) Cho chọn file bất kỳ: linh hoạt nhất, rủi ro nhất | **(a)**. Nếu cậu chọn (b) thì bỏ hai lệnh thư viện, phần còn lại của M5 giữ nguyên. Không đóng gói family của Autodesk |
| Đ10 | Thiết bị vệ sinh, đèn (thuộc nhóm cơ điện trong Revit) có được đặt không? | (a) Được đặt như đồ đạc (chỉ hình), không nối ống / điện. (b) Chặn các nhóm cơ điện | **(a)**: lệnh đặt family hiện có đã cho; không thêm tính năng cơ điện |
| Đ11 | Tường kính chia ô thế nào? | (a) Thêm đường chia vào từng bức tường theo khoảng cậu nói, không đổi loại tường. (b) Tạo loại tường kính mới có khoảng chia: đổi loại ảnh hưởng mọi tường cùng loại | **(a)** |
| Đ12 | Mái đùn cần một mặt phẳng tham chiếu (đường gạch chấm hiện trên mặt bằng). Giữ hay giấu? | (a) Tạo và giữ, đặt tên "AIchatREVIT roof <số>" để cậu nhận ra; Claude dặn không xoá (xoá có thể hỏng mái). (b) Tạo rồi ẩn trong view: thêm việc, dễ quên | **(a)** |
| Đ13 | "Cầu thang vẽ theo nét" làm tới đâu? | (a) Claude đưa đường đi (thẳng, cong), add-in tự dựng biên, bậc, chiếu nghỉ giữa các vế: làm được chữ L, U, cong. (b) Claude tự vẽ từng đường biên, đường bậc: linh hoạt nhưng dễ sai. (c) Chỉ thang xoắn | **(a)** |
| Đ14 | Cậu gửi lỗi thử tay lúc các đợt đang chạy thì xử lý thế nào? | (a) Lỗi nặng (treo, mất dữ liệu, an toàn) sửa ngay ở chỗ trống đầu tiên; lỗi khác sửa ở chỗ trống kế tiếp, không dừng đợt đang chạy. (b) Dừng mọi đợt để sửa trước. (c) Gom tới cuối đợt 2 | **(a)** |
| Đ15 | Đợt 1 và đợt 2 chung mấy agent cùng lúc, ai được trước? | (a) Tối đa 3 cho cả hai đợt, đợt 1 trước, đợt 2 lấp chỗ trống. (b) Cho đợt 2 chạy song song thêm (có lúc 5–6 agent): xong sớm hơn vài giờ, hết hạn mức nhanh hơn, CI chạy nhiều hơn | **(a)** (đúng quy tắc tối đa 3 agent) |
| Đ16 | Xuất lâu hơn 4 phút (IFC mô hình lớn) thì sao? | (a) Giữ thời gian chờ hiện có; quá 4 phút Claude nhận "chưa rõ kết quả", Revit vẫn xuất xong, file vẫn có trong thư mục; giới hạn số sheet mỗi lần. (b) Cho riêng lệnh xuất chờ tới 15 phút: phải sửa phần chờ chung đang bị đợt 1 sửa | **(a)**; (b) ghi "để sau" |
| Đ17 | "Tự đánh số cửa" có gồm cửa sổ? | (a) Gồm cửa đi và cửa sổ (cùng cách làm, gần như không thêm việc). (b) Chỉ cửa đi | **(a)** |

Còn mở, không chặn chuỗi: lời văn hộp hỏi xuất (bàn giao M0 có bảng "Lời văn chờ duyệt"); tên nút "Thư mục xuất" (M2).

## 8. Phần phải sửa ở chỗ đang có

- **Chỗ giữ và test của N0** (`TC/ToolGroups.cs`, `Nc0ChoCamTests`, `Nc0KiemLaiTests`, `StaticRulesTests`,
  `AdversarialToolTests`): nhận `// m<k>:`, nhóm `m<k>-`, file `X.M<k>.cs` (M0). Không nới luật nào khác.
- **`WriteScope`, `RevitTransactions.cs`:** hai cách mở cho lệnh xuất (M0); `RunStairsScope` của N2 không đổi, trừ khi M0 phải
  tổng quát hoá phần chung cho M3 (mục M0, việc 8).
- **Cổng an toàn** (`Safety.cs`, `SafetyPolicy.cs`, `SafetyTexts.cs`, `A/RevitConfirmation.cs`): lý do hỏi `LargeExport`,
  `WriteIntent.ForExport`, đếm lệnh xuất mỗi lượt (M0). `SafetyBypassTests` thêm luật cho lệnh xuất. Ngưỡng 50 không đổi.
- **`TypeKind`, `list_types`:** `curtain_wall`, `mullion` (M0); ảnh chụp `tools/list` chỉ thêm câu mô tả `kind`.
- **`FakeRevit`:** scope xuất (`ExportOp`), loại tường kính / đố giả (M0).
- **Danh sách lệnh:** `README.md` bảng lệnh; `docs/tong-quan.md`; `docs/viet-skill-ve.md` (lệnh mới skill được dặn dùng); có thể
  thêm skill mẫu "Xuất bộ hồ sơ" ở `A/DefaultSkills/` (đề xuất ở GA, không bắt buộc; thêm thì `installer/check-package.ps1` tự
  đòi đủ).
- **Checklist:** `docs/checklist-m<k>.md` mỗi đợt; bước gộp thêm vào danh sách chép của `build.ps1` và `BuildLayoutTests`.
- **Bộ cài:** không thêm file. Gỡ cài đặt **không** xoá `Documents\AIchatREVIT\Xuat\` (file của cậu); `test-installer.ps1`
  thêm kiểm (MG).
- **`CLAUDE.md`:** mục "Cấu trúc" (thư mục `TC/Files`, `TC/Bulk`, `TC/Export`, `TC/Stairs`, `TC/Roofs`, `TC/Library`), mục
  "Build và test" (hậu tố `M<k>`, đường lệnh xuất, thư mục xuất, `SafePaths`), danh bạ thread: việc của luồng chính trên nhánh
  quy tắc; bước gộp ghi đề xuất vào bàn giao.
- **Lời dặn Claude** (`ClaudeWorkspace.RevitRules`): không sửa (không còn danh sách lệnh); hướng dẫn riêng nằm trong mô tả
  lệnh (vd "không xoá mặt phẳng tham chiếu của mái đùn", "hỏi kiểu đánh số cửa nếu cậu chưa nói").
- **Màn hình lần chạy đầu:** không đổi (file xuất nằm trên máy, không gửi đi đâu); không tăng `PrivacyVersion`.

## 9. Ước lượng thời gian

Số đo thật (bàn giao đợt 1 và chuỗi, 09/12/2026): một đợt 3–4 lệnh trên nền có sẵn viết 1,5–2 giờ, test 1–1,5 giờ; gộp khoảng
1 giờ; khép 0,5 giờ; mỗi lượt CI 5–8 phút (có lần 27 phút). N0 viết khoảng 1,5 giờ.

| Bước | Viết | Test | Ghi chú |
| --- | --- | --- | --- |
| M0 + test | 2 giờ | 1 giờ | Nối tiếp, ngay sau K1 khi có chỗ |
| Lượt A: M1, M2, M3 | 2 / 2,5 / 2,5 giờ (song song) | 1,25 / 1,5 / 1,5 giờ (song song) | + GA 1 giờ, KA 0,5 giờ → khoảng 5,5 giờ |
| Lượt B: M4, M5 | 2 / 2 giờ | 1,25 / 1,25 giờ | + GB 0,75 giờ, KB 0,5 giờ → khoảng 4,5 giờ |
| MG | 1 giờ | — | Sau NT của đợt 1 |
| MT | — | 2,5 giờ | Nối tiếp |
| Một vòng V0 | 0,5 phân loại + 1,5–3 sửa (song song) | 1 giờ + gộp 0,5 | Khoảng 3,5–5 giờ máy mỗi vòng, tuỳ số lỗi |

- **Thời gian chạy máy của đợt 2** (M0 → lượt A → lượt B → MG → MT, khi có đủ chỗ): khoảng **16 giờ** (12–24 giờ). Thực tế
  phụ thuộc lúc đợt 1 nhường chỗ (mục 3.3): M0 và lượt A chủ yếu chạy chen vào các bước một agent của đợt 1; phần lớn lượt B,
  MG, MT chạy sau NT. Ước đợt 2 xong khoảng **8–12 giờ sau NT**.
- **Tổng giờ công các agent:** khoảng **27 giờ** (M0 3; lượt A khoảng 12,75; lượt B khoảng 7,75; MG 1; MT 2,5), cộng khoảng
  6–9 giờ công mỗi vòng V0.
- Chưa tính: dừng vì hết hạn mức (làm theo quy tắc "Tạm dừng"), CI xếp hàng, thời gian cậu thử tay (6 checklist M0–M5 và mỗi
  vòng V0).

## 10. Việc chỉ chủ dự án làm được

- Thử tay đợt 1 và gửi lỗi theo mẫu ở mục V0 (không gửi file `.rvt` thật).
- Xem lại 36 con số (mục 6) và 17 điểm (mục 7), lời văn hộp hỏi xuất; chuỗi đã làm theo đề xuất, đổi thì báo luồng chính.
- Thử tay trên Revit thật theo `docs/checklist-m1.md` … `m5.md`, ít nhất một đời mỗi nền (2024; 2025 hoặc 2026; 2027): xuất
  PDF / DWG / IFC / Excel thật, mở file bằng phần mềm của cậu; thang xoắn, thang theo nét; tường kính; mái đùn; nạp family từ
  thư viện.
- Nếu muốn thử nạp từ thư viện: cài thư viện family chuẩn của Revit (Revit 2023 trở lên tải riêng trong Revit hoặc từ trang
  Autodesk) — việc của cậu, add-in không tải gì.
- Kiểm Documents có đồng bộ OneDrive không, nếu không muốn file xuất lên mây thì báo để đổi Đ2.

## 11. Nguồn đã đọc ngày 09/12/2026

- Trên nhánh này: `CLAUDE.md` (tới `290e327`), `docs/nang-cap/ke-hoach.md`, `docs/nang-cap/cho-cam.md`,
  `docs/ban-giao/nc0.md`, `docs/ban-giao/chuoi-cloud.md`; mã `src/AIchatREVIT.Tools.Core/` (`ToolGroups.cs`,
  `Groups/CoreTools.cs`, `ToolContext.cs`, `Safety.cs`, `SafetyPolicy.cs`, `ToolLimits.cs`, `Backend.cs`, `EditTools.cs`,
  `PlaceTools.cs`, `ElementTools.cs`), `src/AIchatREVIT.Tools/` (`RevitTransactions.cs`, `RevitCompat.cs`, `RevitWriter.cs`,
  `RevitBackend.cs`), `src/AIchatREVIT.Addin/McpHost.cs`; test `tests/AIchatREVIT.Tests/Tools/Nc0/`,
  `Tools/Data/tools-list-truoc-nc0.txt` (25 064 byte). Mã N1–N3 chưa lên GitHub: chỉ đọc mô tả trong kế hoạch đợt 1.
- `RevitAPI.xml`, `RevitAPIUI.xml` của gói `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI` bản 2024.0.0, 2025.0.2, 2026.0.4,
  2027.0.0 (kho NuGet trên máy cloud, phiên bản theo `build/Revit.props`): có mặt, mô tả, ngoại lệ của mọi hàm nêu ở mục 4;
  so danh sách thành viên 2024 với 2027 của `ViewSchedule`, `TableSectionData`, `PDFExportOptions`, `DWGExportOptions`,
  `ACADExportOptions`, `IFCExportOptions`, `CurtainGrid`, `StairsRun`, `Room`, `Wall`, `FootPrintRoof`, `ExtrusionRoof`,
  `Element`, `FamilyInstance`, `ViewSheet`, `Creation.Document`, `Family`, `FamilySymbol`, `Document`. Điểm đáng chú ý:
  `PDFExportOptions.SetExportInBackground` chỉ có từ 2025; `IFCVersion.IFC4x3RV` / `IFC4x3DTV` chỉ có ở 2027;
  `Document.Export(…, IFCExportOptions)` đòi Transaction đang mở; `StairsEditScope.Start` chỉ chạy khi không có Transaction.
- Không đọc được (proxy của phiên trả 403, thử 09/12/2026): <https://help.autodesk.com/view/RVT/2025/ENU/>,
  <https://www.revitapidocs.com/2025/>. Các điểm "cần kiểm" ở mục 4 vì vậy phải thử trên Revit thật.
