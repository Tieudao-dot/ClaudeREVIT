# Kế hoạch đợt nâng cấp AIchatREVIT (bản 09/12/2026)

Chủ dự án dặn 09/12/2026: "Các phần cải thiện plugin check được chia làm 3 nhóm còn lại lên plan để triển khai làm luôn
cho tớ ngay sau khi test xong giai đoạn 7 nhé". Luồng điều phối dặn thêm cùng ngày: chia đợt để **chạy song song được
nhiều nhất**, ghi rõ file mỗi đợt sửa, xếp đợt thành "lượt" có bước gộp và bước test.

Tài liệu này chỉ là kế hoạch, chưa có mã. Viết trên nhánh `rvt/nang-cap-ke-hoach`, tách từ `67203d7` (cuối bước test
giai đoạn 7). Chỗ nào chưa kiểm được thì ghi "cần kiểm".

## 1. Tóm tắt cho người không biết code

- **Làm gì.** Thêm cho AIchatREVIT 17 lệnh mới để Claude vẽ và sửa được nhiều thứ hơn: xoay, lật đối xứng
  (mirror), lỗ mở, phòng kèm diện tích, dầm, mái, cầu thang, kích thước, ghi chú (tag), tạo view, sheet, bảng thống kê,
  kiểm lỗi mô hình, đọc đường nét từ file CAD đã link, và cho Claude xem ảnh chụp view để tự kiểm. Khung chat thêm:
  nhớ lịch sử trò chuyện theo từng file dự án khi đóng mở Revit, gợi ý câu lệnh mẫu, nút "Làm lại câu trước", đính kèm
  bảng Excel / CSV, chế độ "xem trước" (Claude nói sẽ tạo gì, cậu bấm đồng ý mới làm).
- **Chia đợt.** 11 đợt (N0 đến N10), xếp thành 1 bước chuẩn bị và 4 lượt. Trong một lượt có 2–3 đợt chạy cùng lúc, mỗi
  đợt một agent riêng. Mỗi đợt xong có agent khác test lại. Cuối cùng có một bước test tổng thể cả đợt nâng cấp.
- **Song song với quản lý thiết bị.** Các đợt thêm lệnh vẽ (N0 → N6) không đụng phần quản lý thiết bị, nên chạy cùng
  lúc với bước quản lý thiết bị đang có trong chuỗi. Các đợt sửa khung chat (N7, N8) chờ quản lý thiết bị xong vì cùng
  sửa khung chat.
- **Thời gian ước:** khoảng 18 giờ chạy máy (từ 15 đến 24 giờ, chưa tính lúc dừng vì hết hạn mức), tổng khoảng 40 giờ
  công của các agent.
- **An toàn không đổi.** Không có lệnh chạy mã tùy ý; xoá vẫn luôn hỏi; quá 50 phần tử vẫn hỏi; mọi lệnh mới đi qua đúng
  cổng an toàn đang có. Ảnh chụp view gửi tới Anthropic thì add-in hỏi cậu trước.
- **Cậu cần làm:** duyệt 46 con số (mục 6) và 14 điểm cần chốt (mục 7; chuỗi làm theo đề xuất trong lúc chờ); thử tay
  trên Revit thật theo checklist từng đợt; nếu muốn bỏ cảnh báo "phần mềm không rõ nguồn" khi cài thì mua chứng thư ký số
  (đợt N9 chỉ chuẩn bị sẵn chỗ ký).

## 2. Phạm vi

### 2.1. Có trong kế hoạch

| Nhóm | Việc | Đợt |
| --- | --- | --- |
| 1. Lỗ hổng nhỏ | Giữ lịch sử trò chuyện theo từng file dự án khi đóng / mở Revit | N7 |
| 2. Vẽ / sửa | Xoay, mirror phần tử; lỗ mở; phòng kèm diện tích | N1 |
| 2. Vẽ / sửa | Dầm; mái; cầu thang | N2 |
| 2. Vẽ / sửa | Tạo view (mặt bằng, mặt cắt, 3D); sheet; bảng thống kê | N3 |
| 2. Vẽ / sửa | Ghi kích thước; tag | N4 |
| 2. Vẽ / sửa | Kiểm lỗi mô hình: tường hở, phần tử trùng, cửa không trên tường, phòng không kín | N5 |
| 2. Vẽ / sửa | Vẽ theo dữ liệu có sẵn: đường bao từ file CAD đã link | N6 |
| 2. Vẽ / sửa | Vẽ theo dữ liệu có sẵn: bảng Excel toạ độ cột | N8 |
| 3. Trải nghiệm | Claude "nhìn" view hiện tại bằng ảnh chụp | N6 |
| 3. Trải nghiệm | Gợi ý câu lệnh mẫu; nút "Làm lại câu trước" | N8 |
| 3. Trải nghiệm | Xem trước sẽ tạo gì trước khi chạy | N10 |
| 3. Trải nghiệm | Chuẩn bị ký số bộ cài; ghi chú MCP server của Autodesk | N9 |
| 3. Trải nghiệm | Tự báo có bản mới | không làm lại, xem 2.2 |

### 2.2. Không có trong kế hoạch (để không làm trùng)

- **Bước test tổng thể** (`rvt/test-tong`, bước 15 của chuỗi, đang chạy) làm ba việc: lệnh liệt kê phần tử theo loại,
  cộng dồn ngưỡng xác nhận trong một lượt chat, lệnh di chuyển / sao chép phần tử. Lúc viết kế hoạch, nhánh đó chưa đẩy
  mã nên tên lệnh chưa chốt. Kế hoạch **giả định** tên `list_elements`, `move_elements`, `copy_elements`; đợt N0 đọc
  tên thật trên nhánh đó và sửa lại mọi chỗ tài liệu này nhắc tới. Đợt nâng cấp không viết lại ba việc này; lệnh mới tự
  được tính vào phần cộng dồn ngưỡng vì đi qua cùng `ToolContext.Write`. **N0 đã đọc tên thật (09/12/2026, nhánh
  `rvt/test-tong` tại `0b2deef`): đúng `list_elements`, `move_elements`, `copy_elements` như giả định, nên các mục 2.2, 6,
  8 không phải sửa.**
- **Quản lý thiết bị** (bước 16, 17, 17b, 17c của chuỗi): kích hoạt máy, key, thông báo, **báo có bản mới**, skill
  `Admin` từ Google Sheet. Phần báo có bản mới ghi ở `docs/quan-ly-thiet-bi/spec.md` mục 4 (nhánh
  `rvt/qltb-may-chu-test`; sẽ có trên nhánh chuỗi sau bước 16). Kế hoạch này chỉ dẫn link, không làm lại.
- Mái kiểu đùn (extrusion roof), cầu thang xoắn, cầu thang theo phác thảo, tường rèm, đường phân phòng (room separation
  line), hoàn tác tự động khi "làm lại". Ghi vào mục "Để sau" của từng đợt.

## 3. Cách chia và thứ tự

### 3.1. Sơ đồ

```
rvt/test-tong (bước 15) ─┬─> N0 chuẩn bị chỗ cắm ─> test N0
                         │        │
                         │        ├─ LƯỢT 1 (song song): N1 xoay·mirror·lỗ mở·phòng │ N2 dầm·mái·cầu thang │ N3 view·sheet·schedule
                         │        │     └─> gộp G1 ─> test N1 │ test N2 │ test N3 (song song) ─> khép K1
                         │        │
                         │        └─ LƯỢT 2 (song song): N4 kích thước·tag │ N5 kiểm lỗi mô hình │ N6 ảnh view·đường CAD
                         │              └─> gộp G2 ─> test N4 │ test N5 │ test N6 (song song) ─> khép K2  ──────┐
                         │                                                                                     │
                         └─> quản lý thiết bị 16 → 17 → 17b → 17c (chuỗi đang có)                              │
                                  │                                                                            │
                                  └─ LƯỢT 3 (song song): N7 lịch sử chat │ N8 gợi ý·làm lại·bảng │ N9 ký số·MCP Autodesk
                                        └─> gộp G3 ─> test N7 │ test N8 │ test N9 (song song) ─> khép K3 ─────┤
                                                                                                               ▼
                                                              LƯỢT 4 (nối tiếp): N10 gộp hai làn + xem trước ─> test N10
                                                                                                               ▼
                                                                                    NT: test tổng thể đợt nâng cấp, báo cáo
```

Hai "làn" chạy cùng lúc:

- **Làn lệnh** (N0, lượt 1, lượt 2): thêm lệnh MCP. Bắt đầu ngay khi bước 15 (test tổng thể) xong, chạy song song với
  quản lý thiết bị.
- **Làn khung chat** (lượt 3): sửa khung chat, bộ cài, CI. Bắt đầu khi bước 17c (test phần D quản lý thiết bị) xong.
  Không phải chờ làn lệnh; nếu tới lúc đó làn lệnh còn đang chạy thì hai làn chạy cùng lúc.

Bước báo cáo tổng quan của chuỗi (bước 18) **không chờ** đợt nâng cấp: nó viết theo kế hoạch cũ, thêm một dòng tiến độ
đợt nâng cấp lúc đó. Đợt nâng cấp có báo cáo riêng ở bước NT.

### 3.2. Vì sao phải nối tiếp ở những chỗ này

| Chỗ nối tiếp | Lý do |
| --- | --- |
| Bước 15 → N0 | Bước 15 đang sửa đúng các file N0 cần tách (`ToolNames.cs`, `ToolService.cs`, lệnh sửa / xoá, cổng an toàn). N0 làm trước thì gộp chồng nặng |
| N0 → lượt 1 | N0 tách các file dùng chung thành "chỗ cắm" (mục 3.4). Không có N0 thì ba đợt song song cùng sửa `ToolNames.cs`, `Backend.cs`, `RevitWriter.cs`, `FakeRevit.cs`… và gộp sẽ chồng ở hầu hết file |
| Lượt 1 → lượt 2 | N4 (tag) cần phòng của N1 để gắn tag phòng và cần `list_views` của N3 để chọn view; N5 (kiểm lỗi) cần cách đọc phòng của N1; N6 (ảnh view) chọn view theo tên từ `list_views` của N3 |
| Quản lý thiết bị 17c → lượt 3 | Bước 16 và 17b sửa khung chat (`ChatViewModel`, `ChatPane.xaml`, màn hình lần chạy đầu, mục Skill vẽ), bước 16 sửa `ci.yml`. Lượt 3 sửa đúng các file đó |
| Lượt 2 và lượt 3 → N10 | "Xem trước" bọc mọi lệnh ghi (phải có đủ lệnh mới của làn lệnh) và hiện thẻ trong khung chat (phải có khung chat mới của làn khung chat). N10 cũng là bước gộp hai làn |
| N10 → NT | Test tổng thể chạy trên bản đã gộp đủ |

### 3.3. Một lượt chạy thế nào

1. **Viết (song song):** mỗi đợt một agent, một bản clone riêng (`/home/user/aichat-nc<N>`), một nhánh
   `rvt/nc<N>-<việc>` tách từ commit cuối của bước khép lượt trước (lượt 1, 2 tách từ cuối test N0 / K1; lượt 3 tách
   từ cuối 17c). Agent chỉ sửa file của đợt mình (mục 5) và chỗ cắm đã giữ sẵn.
2. **Gộp `Gk` (một agent mới):** nhánh `rvt/nc-gop-<k>`. Gộp các nhánh đợt, gỡ chỗ chồng, build bốn đời, chạy toàn bộ
   test, đọc CI (tối đa 3 lượt sửa). Cập nhật các file dùng chung chỉ bước gộp được sửa (mục 3.4): `README.md`,
   `docs/tong-quan.md`, danh sách checklist trong `build.ps1`, mục "Build và test" của `CLAUDE.md` (nếu quy tắc lúc đó
   cho phép; không thì ghi đề xuất vào bàn giao cho luồng chính).
3. **Test (song song):** mỗi đợt một agent test **khác agent viết**, nhánh `rvt/nc<N>-test` tách từ cuối `Gk`, bản clone
   riêng. Rà mã, thử lách giới hạn, cấy lỗi, bổ sung test, sửa lỗi **trong file của đợt mình**; lỗi ở file đợt khác
   thì ghi vào bàn giao, không sửa.
4. **Khép `Kk` (agent mới, ngắn):** nhánh `rvt/nc-khep-<k>`. Gộp các nhánh test, chạy lại toàn bộ test, build bốn đời,
   đọc CI. Commit cuối của `Kk` là điểm xuất phát của lượt sau.

Số agent cùng lúc: tối đa 3 agent của một lượt cộng 1 agent quản lý thiết bị; khi lượt 3 chạy trùng lượt 2 thì có lúc
tới 6. Điểm Đ13 (mục 7) đề xuất giới hạn để đỡ tốn hạn mức và phút CI.

### 3.4. Giảm chồng nhau ở file dùng chung (việc của N0)

Nguyên tắc: **mỗi đợt thêm lệnh vào file riêng của mình, chỉ thêm một dòng đăng ký vào chỗ chung, và dòng đó đã có chỗ
giữ sẵn cách xa chỗ của đợt khác** (git gộp được hai thay đổi không kề nhau mà không chồng).

| File dùng chung hiện nay | Sau N0 | Đợt nâng cấp sửa gì |
| --- | --- | --- |
| `Tools.Core/ToolNames.cs` (tên, danh sách, tên tiếng Việt của 13 lệnh) | Giữ tên lệnh cũ. Thêm giao diện `IToolGroup` (tên lệnh, tên tiếng Việt, `ToolSpec`). `ToolNames.All` và `DisplayNames` tính từ danh sách nhóm | Không sửa. Tên lệnh mới khai báo trong file nhóm của đợt (`Tools.Core/Groups/<Nhóm>Tools.cs`) |
| `Tools.Core/ToolService.cs` (`ToolCatalog`) | `ToolCatalog` đọc danh sách nhóm ở file mới `Tools.Core/ToolGroups.cs`, file này có sẵn 10 chỗ giữ (`// nc1`, `// nc2`…, mỗi chỗ cách nhau một dòng trống và một dòng chú thích) | Một dòng đăng ký ở đúng chỗ của mình. Riêng N6 sửa thêm phần trả ảnh trong `ToolService.cs` |
| `Tools.Core/ToolLimits.cs` | `ToolLimits`, `ToolDefaults` thành `static partial`; test "số khách gặp chỉ nằm trong ToolLimits" nhận mọi file `ToolLimits*.cs` | Số mới ở file riêng `Tools.Core/ToolLimits.Nc<N>.cs` |
| `Tools.Core/Backend.cs` (`IRevitBackend`, `IRevitWriter`, bản ghi) | Hai giao diện thành `partial interface`; thêm sẵn mọi giá trị `TypeKind` mới (mục 3.5) và đường cho `list_types`; thêm `WriteIntent.Scope` (`Normal` / `StairsEdit`) cho cầu thang | Phương thức và bản ghi mới ở `Tools.Core/Backend.Nc<N>.cs` |
| `Tools/RevitBackend.cs`, `Tools/RevitWriter.cs`, `Tools/RevitCompat.cs` | Thành `partial class`. Test tĩnh (`StaticRulesTests`) đổi từ "đúng file X" sang "file `X*.cs`" | Mã Revit mới ở `RevitBackend.Nc<N>.cs`, `RevitWriter.Nc<N>.cs`, `RevitCompat.Nc<N>.cs` |
| `Tools/RevitTransactions.cs` | N0 thêm nhánh `StairsEdit` gọi hàm `RunStairsScope` còn trống (ném "chưa hỗ trợ") | Chỉ N2 sửa (điền `RunStairsScope`) |
| `tests/…/Tools/FakeRevit.cs` | Thành `partial class`; thêm kho phần tử chung (loại, tầng, toạ độ, thuộc tính, phần tử chủ) để đợt nào cũng dựng được phần tử giả | Hành vi giả mới ở `tests/…/Tools/FakeRevit.Nc<N>.cs`; hàm phụ đặt tên có tiền tố đợt nếu dễ trùng |
| `WriteToolSamples` (trong `SafetyPolicyTests.cs`) | Gom mẫu từ mọi hàm tĩnh có thuộc tính `[WriteToolSampleSet]` trong bộ test (đọc bằng reflection) | Mẫu lệnh ghi mới ở `tests/…/Tools/WriteToolSamples.Nc<N>.cs`. `SafetyBypassTests` tự đòi mẫu cho mọi lệnh ghi mới |
| Test đếm số lệnh (`SchemaTests`: 13; `McpRebuildWithSkillsTests`: 15) | So với số lệnh của `ToolCatalog` (+2 lệnh skill), kiểm tên không trùng, lệnh nào cũng có tên tiếng Việt và schema | Mỗi đợt có test riêng kiểm lệnh của mình có mặt |
| `Agent/ClaudeCode/ClaudeWorkspace.cs` (`RevitRules`: lời dặn liệt kê 13 lệnh và câu "không tạo được view, sheet, kích thước, phòng, mái, cầu thang") | Bỏ danh sách lệnh cứng: Claude đã thấy danh sách lệnh qua MCP. Giữ các nguyên tắc chung; câu "không làm được" đổi thành "lệnh nào không có thì nói thẳng và chỉ cách làm tay" | Không sửa. Hướng dẫn riêng của lệnh nằm trong mô tả lệnh (file nhóm) |
| `SafetyTexts.cs` (câu tóm tắt trong hộp xác nhận) | Không đổi | Câu tóm tắt tiếng Việt của lệnh mới nằm trong file nhóm, truyền qua `WriteIntent.Summary` |
| `README.md`, `docs/tong-quan.md`, `build.ps1` (danh sách checklist), `CLAUDE.md` | Không đổi | Đợt không sửa. Bước gộp `Gk` cập nhật một lần cho cả lượt, lấy theo bàn giao của các đợt |
| `Chat.Core/ViewModels/ChatViewModel.cs`, `ChatTexts.cs`, `Chat/Views/ChatPane.xaml`, `Addin/ChatPaneHost.cs` (lượt 3) | Không do N0 làm (lúc N0 chạy, quản lý thiết bị còn đang sửa các file này) | N7 và N8 cùng đổi khai báo thành `partial` (thay đổi giống hệt nhau, git gộp không chồng); mỗi đợt viết phần của mình ở `ChatViewModel.LichSu.cs` / `ChatViewModel.GoiY.cs`, `ChatTexts.LichSu.cs` / `ChatTexts.GoiY.cs`, control riêng `HistoryBar.xaml` / `PromptBar.xaml`; mỗi đợt thêm đúng một dòng vào `ChatPane.xaml` ở chỗ đã định (N7: thanh trên cùng, cạnh nút "Cuộc trò chuyện mới"; N8: ngay trên ô nhập) và một dòng nối vào `ChatPaneHost.cs` |

Đổi lại: mã một lớp nằm ở nhiều file. Quy tắc "khác biệt giữa các đời gom về một nơi" vẫn giữ: nơi đó là lớp
`RevitCompat` (mọi file `RevitCompat*.cs`), không có `#if` ở chỗ khác. N0 ghi cách làm này vào bàn giao và vào chú thích
đầu mỗi lớp.

### 3.5. Kiểu loại mới N0 thêm sẵn cho `list_types`

`TypeKind` thêm: `Beam` (Structural Framing), `Roof` (`RoofType`), `Stairs` (`StairsType`), `TitleBlock` (khung tên),
`FloorPlanView`, `SectionView`, `View3D` (`ViewFamilyType` theo `ViewFamily`), `Dimension` (`DimensionType` dạng
thẳng), `Tag` (family tag của cửa đi, cửa sổ, phòng, tường, cột, dầm). N0 thêm cả phần đọc Revit trong
`RevitBackend.cs` và phần giả trong `FakeRevit.cs`, để các đợt sau không ai sửa `ReadTools.cs`, enum `kind` của
`list_types` hay `ToolContext.KindName`.

## 4. Các đợt

Quy ước chung cho mọi lệnh mới (theo "Quy tắc kỹ thuật khi làm với Revit" của `CLAUDE.md`):

- Chiều dài nhập / trả bằng **mm**, góc bằng **độ**, diện tích **m²**, đổi qua `IUnitConverter` (chỉ
  `RevitUnitConverter.cs` gọi `UnitUtils`). Toạ độ tính từ gốc nội bộ của dự án như 13 lệnh cũ.
- Lệnh ghi: đi qua `ToolContext.Write` → kiểm phần tử workshared (`WriteIntent.ElementIds`) → cổng an toàn (xoá luôn
  hỏi; quá `SafetyLimits.ConfirmAboveElementCount` = 50 phần tử thì hỏi; phần cộng dồn của bước 15) → **một**
  `Transaction` tên `AIchatREVIT: <tên lệnh>` (một bước Ctrl+Z), lỗi giữa chừng thì rollback cả lệnh.
- Lệnh nhận danh sách; trần số mục mỗi lần gọi nằm trong `ToolLimits.Nc<N>.cs`.
- Lệnh chỉ đọc không qua cổng, vẫn ghi nhật ký lệnh; kết quả dưới `ToolLimits.MaxResultChars` (40 000 ký tự), dài hơn thì
  phân trang (`offset`).
- Mô tả lệnh và lỗi tiếng Anh, có gợi ý sửa; chữ khách thấy (tên lệnh ở dòng trạng thái, câu trong hộp xác nhận)
  tiếng Việt.
- Không lệnh nào có tham số kiểu `confirm` / `force` / `skip` (test `SafetyBypassTests` chặn).
- Nguồn tra API: tớ đối chiếu tên hàm trong `RevitAPI.xml` / `RevitAPIUI.xml` của gói `Nice3point.Revit.Api.*` bốn đời
  (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0) có sẵn trong kho NuGet trên máy cloud, ngày 09/12/2026, cùng cách giai
  đoạn 3, 4 đã làm. Trang trợ giúp Autodesk (`help.autodesk.com`, `www.autodesk.com`) bị mạng của phiên chặn, chưa đọc
  được. "Có ở cả bốn đời" dưới đây nghĩa là có trong bốn file XML đó; **hành vi thật trên Revit vẫn cần kiểm**.

### N0. Chuẩn bị chỗ cắm (nối tiếp, sau bước 15)

- **Nhánh:** `rvt/nc0-cho-cam`, tách từ commit cuối của `rvt/test-tong` (gộp `origin/rvt/quy-tac-lam-viec` trước).
- **Việc:** làm đúng bảng ở mục 3.4 và 3.5; không đổi hành vi lệnh nào. Đọc tên thật ba lệnh của bước 15 và sửa lại
  tài liệu này (mục 2.2, 6, 8) nếu khác giả định. Thêm sẵn kho phần tử chung cho `FakeRevit`. Ghi `docs/nang-cap/cho-cam.md`
  (cách thêm một nhóm lệnh: tạo file nào, dòng đăng ký nào, mẫu test nào), để agent các đợt sau đọc.
- **Lệnh MCP mới:** không có. Riêng `list_types` nhận thêm các giá trị `kind` ở mục 3.5 (chỉ đọc).
- **Test tự động:** toàn bộ test cũ vẫn xanh, không sửa kỳ vọng nào ngoài các test đếm số lệnh và test tĩnh đổi tên
  file. Test mới: thêm một nhóm lệnh giả trong test (không vào `src/`) để chứng minh "chỉ thêm file + một dòng đăng ký"
  là đủ: lệnh hiện trong `tools/list`, có tên tiếng Việt, mẫu trong `WriteToolSamples` được gom.
- **Điều kiện xong:** build bốn đời 0 cảnh báo; toàn bộ test xanh trên máy cloud và CI ba nền; số lệnh, tên, schema
  gửi Claude giống hệt trước N0 trừ `list_types` có thêm `kind`; `cho-cam.md` có ví dụ đủ để làm theo.
- **Rủi ro:** tách file sai làm đổi thứ tự lệnh trong `tools/list` (test so sánh danh sách trước / sau bắt); reflection
  trong bộ test gom thiếu mẫu (test cố ý đếm).
- **Thử tay:** không có mục mới (không đổi hành vi). Checklist N0 chỉ ghi "mọi mục checklist giai đoạn 3 vẫn đạt".
- **Test N0** (agent khác, `rvt/nc0-test`): so `tools/list` trước và sau N0 (từng ký tự), thử thêm nhóm lệnh thứ hai
  theo `cho-cam.md` trong một bản clone tạm để chắc hướng dẫn đủ.

### LƯỢT 1

#### N1. Xoay, mirror, lỗ mở, phòng kèm diện tích

- **Nhánh:** `rvt/nc1-xoay-phong-lo-mo`. File nhóm: `Tools.Core/Groups/TransformTools.cs`, `RoomTools.cs`,
  `OpeningTools.cs`.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử (cổng an toàn) | Ghi chú |
| --- | --- | --- | --- | --- |
| `rotate_elements` | ghi | `element_ids` (≤ `MaxTransformIds`), `angle_deg` (−360…360, dương = ngược chiều kim đồng hồ), `center` `{x_mm, y_mm}` (không có thì lấy tâm khung bao chung của các phần tử) | số phần tử + phần tử phụ thuộc đi theo (cửa trên tường) — dùng lại `DescribeElements(withDependents: true)` như lệnh xoá; `ElementIds` = cùng tập đó (kiểm workshared) | `ElementTransformUtils.RotateElements` quanh trục đứng qua `center`. Trả vị trí mới (mm) và góc thực |
| `mirror_elements` | ghi | `element_ids`, trục: `axis` `{start, end}` (mm) **hoặc** `axis_grid` (tên trục lưới), `keep_original` (mặc định theo Đ5) | giữ bản gốc: số bản sao tạo ra (kể cả phụ thuộc), `ElementIds` rỗng; không giữ: số phần tử bị lật, `ElementIds` = các phần tử đó | `ElementTransformUtils.CanMirrorElements` kiểm trước; `MirrorElements(doc, ids, Plane.CreateByNormalAndOrigin(...), mirrorCopies)`. Trả id bản sao |
| `create_openings` | ghi | `openings` (≤ `MaxCutOpenings`), mỗi mục một kiểu: `shaft` (`base_level`, `top_level`, `boundary` điểm mm), `floor` (`host_id` sàn / mái, `boundary`), `wall` (`wall_id`, `offset_mm` từ đầu tường, `width_mm`, `sill_mm`, `height_mm`) | số lỗ mở; `ElementIds` = phần tử chủ bị cắt (tường, sàn, mái) | `Document.Create.NewOpening` ba dạng: (Level, Level, CurveArray), (Element, CurveArray, bool), (Wall, XYZ, XYZ). Kiểm đường bao bằng `PlanGeometry` đang có (tự cắt, diện tích tối thiểu). Trả id, diện tích / kích thước thực |
| `create_rooms` | ghi | `level`, `rooms` (≤ `MaxRooms`): `point` `{x_mm, y_mm}`, `name`, `number` (không có thì Revit tự đánh) | số phòng | `NewRoom(Level, UV)`; sau khi tạo, phòng nào có diện tích 0 (vùng không kín) thì rollback cả lệnh và báo điểm nào hở (Đ7); điểm đã có phòng (`Document.GetRoomAtPoint`) thì từ chối. Trả id, tên, số, diện tích m², chu vi mm |
| `list_rooms` | đọc | `level` (tuỳ chọn), `limit`, `offset` | — | Id, tên, số, tầng, diện tích m², chu vi mm, trạng thái: kín / không kín (diện tích 0) / chưa đặt (không có vị trí). Dùng `SpatialElement.Area`, `GetBoundarySegments`. Nếu `list_elements` của bước 15 đã trả diện tích phòng thì N1 bỏ lệnh này, ghi vào bàn giao |

- **Khác biệt giữa các đời:** `ElementTransformUtils.RotateElements` / `MirrorElements` / `CanMirrorElements`,
  `Plane.CreateByNormalAndOrigin`, ba dạng `NewOpening`, `NewRoom(Level, UV)`, `Document.GetRoomAtPoint`,
  `SpatialElement.Area`, `GetBoundarySegments` có ở cả bốn đời (XML, 09/12/2026). Chưa thấy chỗ khác; `RevitCompat.Nc1.cs`
  chỉ tạo nếu lúc viết thấy khác. Cần kiểm trên Revit thật: mirror phần tử có cửa đi kèm; lỗ mở tường cong (đề xuất từ
  chối, chỉ nhận tường thẳng).
- **Giao diện:** không có.
- **Test tự động:** `tests/…/Tools/Nc1/` (schema, đổi đơn vị, đếm phần tử, cổng an toàn: xoay 60 phần tử thì hỏi, người
  dùng từ chối thì mô hình không đổi; workshared; một Transaction; rollback khi một phòng không kín); qua HTTP thật (như
  `ToolsOverHttpTests`); nghiệm thu `tests/…/NghiemThu/Nc1Tests.cs`: "xoay cột ở C3 góc 45 độ", "lật đối xứng 3 phòng tầng
  1 qua trục 3, giữ bản gốc", "mở lỗ thang máy 2 × 2 m xuyên từ Level 1 tới Level 3", "tạo phòng cho mọi vùng kín ở Level
  1 rồi báo diện tích".
- **Điều kiện xong:** 5 lệnh (hoặc 4 nếu bỏ `list_rooms`) có trong `tools/list`, mẫu trong `WriteToolSamples`; build bốn
  đời; toàn bộ test xanh; checklist `docs/checklist-nc1.md`; bàn giao `docs/ban-giao/nc1.md` có bảng con số và quyết định
  tự chọn.
- **Rủi ro:** `NewRoom` tự regenerate và có thể tạo phòng "không kín" mà không báo lỗi (đã tính bằng kiểm diện tích);
  mirror tường kéo theo cửa làm số phần tử thực lớn hơn số đếm (đếm phụ thuộc trước); phần tử chỉ thuộc một view (ghi chú)
  không mirror cùng phần tử mô hình được (Revit ném lỗi; bắt và báo rõ).
- **Thử tay:** xoay cột và một cụm tường có cửa, Ctrl+Z một lần về như cũ; mirror qua trục lưới có / không giữ bản gốc;
  lỗ mở sàn, tường, shaft hiện đúng chỗ và cắt đúng; tạo phòng ở vùng kín thấy diện tích khớp bảng Properties; tạo phòng ở
  vùng hở thì Claude báo, mô hình không đổi.

#### N2. Dầm, mái, cầu thang

- **Nhánh:** `rvt/nc2-dam-mai-cau-thang`. File nhóm: `Groups/BeamTools.cs`, `RoofTools.cs`, `StairsTools.cs`. Đợt duy
  nhất sửa `Tools/RevitTransactions.cs` ở lượt 1.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử | Ghi chú |
| --- | --- | --- | --- | --- |
| `create_beams` | ghi | `level`, `beam_type` (Structural Framing; không có thì loại mặc định nếu có), `segments` (≤ `MaxBeams`) `{start, end}` mm, `z_offset_mm` | số dầm | `Document.Create.NewFamilyInstance(Curve, FamilySymbol, Level, StructuralType.Beam)`; `FamilySymbol.Activate()` như cột. Trả id, chiều dài, cao độ thực |
| `create_roof` | ghi | `level`, `roof_type`, `boundary` (≤ `MaxFloorPoints`, mm), `slope_deg` (một số cho mọi cạnh, hoặc `edge_slopes_deg` theo từng cạnh, `null` = cạnh không dốc), `overhang_mm`, `base_offset_mm` | 1 mái mỗi lần gọi | `NewFootPrintRoof(CurveArray, Level, RoofType, out ModelCurveArray)` rồi `DefinesSlope` / `SlopeAngle` / `Overhang` theo từng cạnh. **`SlopeAngle` của Revit là tỉ số dốc (0,5 = 26,57°), không phải độ**: đổi độ → tỉ số bằng tan trong `Tools.Core` (phép toán, không phải đổi đơn vị) và trả cả hai. Không nói độ dốc thì mái bằng, kết quả ghi rõ |
| `create_stairs` | ghi | `base_level`, `top_level`, `stairs` (≤ `MaxStairs`): `start` mm, `direction_deg` hoặc `end` mm, `width_mm` (tuỳ chọn), `stairs_type` (tuỳ chọn) | số cầu thang | Chỉ thang một vế thẳng ở bản này. `StairsEditScope.Start(baseLevelId, topLevelId)` rồi `StairsRun.CreateStraightRun(doc, stairsId, Line, StairsRunJustification.Center)` trong Transaction bên trong. Số bậc do Revit tính theo loại thang; kết quả trả số bậc, chiều cao bậc, bề rộng bậc thực. Lan can tự tạo hay không: cần kiểm |

- **Cầu thang và quy tắc "một Transaction":** tài liệu XML ghi `StairsEditScope` chỉ bắt đầu được khi **không** có
  Transaction nào đang mở, và mọi Transaction bên trong được gộp thành **một** bước hoàn tác mang tên của scope. Nên
  `create_stairs` dùng `WriteIntent.Scope = StairsEdit` (N0 thêm), cổng an toàn vẫn hỏi trước; `RevitTransactions` mở
  scope tên `AIchatREVIT: create_stairs`, gắn `IFailuresPreprocessor` khi commit, lỗi thì huỷ scope. Test tĩnh mở rộng:
  `StairsEditScope` chỉ được tạo trong `RevitTransactions.cs`. **Cần kiểm trên Revit thật:** Ctrl+Z một lần có bỏ hết
  cầu thang (kể cả lan can) không.
- **Khác biệt giữa các đời:** `NewFamilyInstance(Curve, …, StructuralType)`, `NewFootPrintRoof`,
  `FootPrintRoof.DefinesSlope / SlopeAngle / Overhang`, `StairsEditScope`, `StairsRun.CreateStraightRun`,
  `StairsRunJustification`, `StairsLanding.CreateAutomaticLanding`, `Railing.Create` có ở cả bốn đời. Bản 2027 có thêm
  `ParameterTypeId.StairsRunCreateOffset` (không dùng). Chưa thấy chỗ phải gom vào `RevitCompat`.
- **Giao diện:** không có.
- **Test tự động:** `tests/…/Tools/Nc2/` (đổi độ dốc độ ↔ tỉ số, mái bằng khi không nói dốc, đường bao tự cắt bị từ
  chối, cầu thang tầng trên thấp hơn tầng dưới bị từ chối, scope cầu thang được đếm là một bước hoàn tác trong Revit giả,
  lỗi giữa chừng thì không còn gì); HTTP; nghiệm thu `NghiemThu/Nc2Tests.cs`: "đặt dầm 300×600 nối các đầu cột trục A",
  "lợp mái dốc 30° có đua 600 mm theo tường bao tầng 2", "đặt thang thẳng rộng 1200 từ Level 1 lên Level 2 tại (2000, 3000)
  hướng lên trên".
- **Điều kiện xong:** 3 lệnh có mặt, mẫu ghi đủ; `RunStairsScope` có test tĩnh; build bốn đời; test xanh; checklist
  `docs/checklist-nc2.md`; bàn giao `docs/ban-giao/nc2.md`.
- **Rủi ro:** cao nhất là cầu thang (scope riêng, số bậc do loại thang quyết, lan can); dầm trên tầng không có dầm mặc
  định trong template kiến trúc (lỗi kèm gợi ý nạp family Structural Framing); mái có cạnh trùng tường có thể bị Revit cảnh
  báo (gom vào kết quả như cũ).
- **Thử tay:** dầm hiện đúng cao độ, đúng loại; mái dốc nhìn 3D đúng hướng dốc, đúng đua; mái bằng; thang đi đúng từ tầng
  dưới lên tầng trên, số bậc hợp lý; Ctrl+Z một lần bỏ hết cầu thang.

#### N3. View, sheet, bảng thống kê

- **Nhánh:** `rvt/nc3-view-sheet-schedule`. File nhóm: `Groups/ViewTools.cs`, `SheetTools.cs`, `ScheduleTools.cs`.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử | Ghi chú |
| --- | --- | --- | --- | --- |
| `list_views` | đọc | `kind` (floor_plan, ceiling_plan, section, 3d, sheet, schedule; không có = tất cả), `limit`, `offset` | — | Id, tên, kiểu, tầng, tỉ lệ, đang nằm trên sheet nào, view đang mở |
| `create_views` | ghi | `views` (≤ `MaxViews`): `floor_plan` (`level`), `section` (`start`, `end` mm, `depth_mm`, `bottom_level` / `top_level` hoặc `height_mm`), `3d` (isometric, tuỳ chọn hộp cắt theo một tầng); `name` | số view | `ViewPlan.Create`, `ViewSection.CreateSection(doc, typeId, BoundingBoxXYZ)`, `View3D.CreateIsometric`; loại view lấy từ `ViewFamilyType` (N0 đã thêm vào `list_types`). Tên trùng thì từ chối kèm gợi ý. Tỉ lệ để theo loại view của template (Đ không cần số) |
| `create_sheets` | ghi | `sheets` (≤ `MaxSheets`): `number`, `name`, `title_block` (tuỳ chọn), `views` (≤ `MaxViewsPerSheet` tên view) | số sheet + số viewport | `ViewSheet.Create`, `Viewport.CanAddViewToSheet` kiểm trước (view đã nằm sheet khác thì báo), `Viewport.Create` rồi xếp lưới đơn giản bằng `SetBoxCenter` / `GetBoxOutline`. Không dùng `Viewport.ViewportPositioning` (có ở 2024, **không còn ở 2027**: 2027 thay bằng `ViewPosition` / `ViewAnchor`) |
| `create_schedule` | ghi | `category` (walls, doors, windows, rooms, floors, columns, beams…), `fields` (≤ `MaxScheduleFields` tên thông số), `name`, `sort_by` (tuỳ chọn) | 1 | `ViewSchedule.CreateSchedule(doc, categoryId)`, `ScheduleDefinition.GetSchedulableFields` rồi `AddField` theo tên (`SchedulableField.GetName`); tên thông số không có thì liệt kê tên có sẵn. Trả id, các cột đã thêm, số dòng hiện tại |

- **Khác biệt giữa các đời:** chỗ khác đã thấy là vị trí viewport (trên) và `IndependentTag` (N4). Gom hàm đặt / đọc vị trí
  viewport vào `RevitCompat.Nc3.cs` dù hiện chỉ dùng hàm có chung (`SetBoxCenter`, `GetBoxOutline`), để đời sau đổi chỉ
  sửa một chỗ. Revit 2027 có thêm "sheet collection" (`ViewSheet.SheetCollectionId`): bản này không dùng. Mọi hàm còn lại
  có ở cả bốn đời.
- **Giao diện:** không có. View mới tạo không tự mở (để không giật màn hình của cậu); Claude nói tên view.
- **Test tự động:** `tests/…/Tools/Nc3/`; HTTP; nghiệm thu `NghiemThu/Nc3Tests.cs`: "tạo mặt bằng cho mọi tầng chưa có",
  "cắt một mặt cắt dọc qua trục 2", "tạo sheet A101 đặt mặt bằng tầng 1", "lập bảng thống kê cửa gồm loại, rộng, cao, số
  lượng".
- **Điều kiện xong:** 4 lệnh có mặt; build bốn đời; test xanh; checklist `docs/checklist-nc3.md`; bàn giao.
- **Rủi ro:** template không có loại view hoặc khung tên (lỗi kèm gợi ý); tên thông số bảng thống kê theo ngôn ngữ Revit
  (tiếng Anh / bản địa) làm Claude gọi sai tên (lỗi trả danh sách tên thật); mặt cắt hướng ngược (quy ước hướng nhìn ghi
  trong mô tả lệnh).
- **Thử tay:** mở từng view mới thấy đúng tầng, đúng vùng cắt; sheet có khung tên và các view không chồng nhau; bảng
  thống kê đúng cột, đúng số dòng.

**Gộp G1** (`rvt/nc-gop-1`): gộp N1, N2, N3 lên cuối test N0. Chỗ chồng dự kiến: không có ngoài `ToolGroups.cs` (ba dòng
ở ba chỗ giữ khác nhau). Cập nhật `README.md`, `docs/tong-quan.md`, danh sách checklist `build.ps1`. Kiểm tổng số lệnh,
tổng độ dài `tools/list` dưới `MaxToolListChars` (mục 6). **Test N1, N2, N3** song song trên nhánh `rvt/nc1-test`,
`rvt/nc2-test`, `rvt/nc3-test` từ cuối G1. **Khép K1** (`rvt/nc-khep-1`).

### LƯỢT 2

#### N4. Kích thước, tag

- **Nhánh:** `rvt/nc4-kich-thuoc-tag`. File nhóm: `Groups/AnnotationTools.cs`.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Đếm phần tử | Ghi chú |
| --- | --- | --- | --- | --- |
| `create_dimensions` | ghi | `view` (tên; không có = view đang mở, phải là mặt bằng / mặt cắt), `dimensions` (≤ `MaxDimensions`), mỗi mục: `grid_chain` (tên các trục, `offset_mm` từ đầu trục) hoặc `between_walls` (các `wall_id` song song, đo giữa mặt tường hay tim tường theo `measure`) | số đường kích thước | `Document.Create.NewDimension(View, Line, ReferenceArray)`; tham chiếu trục bằng `new Reference(grid)`, mặt tường bằng `HostObjectUtils.GetSideFaces`. Trả id, các số đo Revit hiện (mm) để Claude tự kiểm |
| `tag_elements` | ghi | `view`, chọn phần tử bằng `element_ids` **hoặc** `category` (doors, windows, rooms, walls, columns, beams: mọi phần tử loại đó thấy trong view), `tag_type` (tuỳ chọn), `skip_tagged` (mặc định có), `leader` (mặc định không) | số tag tạo (tag hàng loạt quá 50 thì hỏi như mọi lệnh) | Tag phòng: `NewRoomTag(LinkElementId, UV, ElementId)`; còn lại: `IndependentTag.Create(doc, tagTypeId, viewId, Reference, addLeader, TagOrientation, XYZ)`; bỏ qua phần tử đã có tag (`IndependentTag.GetTaggedLocalElementIds`) |

- **Khác biệt giữa các đời:** `IndependentTag.Create(Document, ElementId, ElementId, Reference, bool, TagOrientation,
  XYZ)` có ở cả bốn đời; dạng `(…, Reference, XYZ, double)` có ở 2024 nhưng **không còn ở 2027**: chỉ dùng dạng có
  `TagOrientation`, gom lời gọi vào `RevitCompat.Nc4.cs`. Bản 2027 thêm `LeaderStartCondition`, `TagByExample`: không
  dùng. `NewDimension`, `GetSideFaces`, `NewRoomTag`, `GetTaggedLocalElementIds` có ở cả bốn đời.
- **Giao diện:** không có.
- **Test tự động:** `tests/…/Tools/Nc4/` (trục không cùng phương thì từ chối, tường không song song thì từ chối, view 3D
  thì từ chối kèm gợi ý, `skip_tagged`); nghiệm thu `NghiemThu/Nc4Tests.cs`: "ghi kích thước trục A–E và 1–5 ở mặt bằng
  tầng 1", "tag mọi cửa và mọi phòng ở mặt bằng tầng 1".
- **Điều kiện xong:** 2 lệnh có mặt; build bốn đời; test xanh; checklist `docs/checklist-nc4.md`; bàn giao.
- **Rủi ro:** lấy tham chiếu hình học là chỗ Revit API khó nhất (không lấy được mặt tường nhiều lớp, tường bị nối): trả
  lỗi rõ, không vẽ kích thước sai; tag chồng lên nhau khi nhiều phần tử sát nhau (vị trí tag = tâm phần tử, bản này không
  tự dàn).
- **Thử tay:** kích thước trục đúng số đo, đúng khoảng cách tới đầu trục; kích thước giữa tường đúng; tag cửa / phòng
  đúng chữ, không tag lại phần tử đã có tag.

#### N5. Kiểm lỗi mô hình

- **Nhánh:** `rvt/nc5-kiem-loi`. File nhóm: `Groups/CheckTools.cs`. Đọc phòng bằng hàm riêng trong `Backend.Nc5.cs`
  (không dùng chung hàm của N1, để hai đợt không chạm cùng file; bước khép K2 có thể gom lại).
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Ghi chú |
| --- | --- | --- | --- |
| `check_model` | đọc | `checks` (mặc định tất cả): `wall_gaps`, `duplicates`, `doors_without_wall`, `rooms_not_enclosed`; `level` (tuỳ chọn); `limit` mỗi loại (≤ `MaxFindingsPerCheck`) | Chỉ báo, không sửa (Đ8). Mỗi lỗi: loại, id phần tử, tầng, vị trí mm, câu mô tả, gợi ý sửa bằng lệnh nào. Tổng số lỗi mỗi loại kể cả phần bị cắt |

  Cách kiểm:
  - **Tường hở:** đầu tường (đường định vị) không nối với tường nào (`LocationCurve.get_ElementsAtJoin` rỗng) mà cách
    một tường khác cùng tầng trong khoảng (`ToolLimits.PointToleranceMm`, `WallGapMaxMm`]: báo "hở X mm".
  - **Phần tử trùng:** cảnh báo của chính Revit (`Document.GetWarnings`, lọc
    `BuiltInFailures.OverlapFailures.DuplicateInstances`) cộng kiểm riêng: cùng loại, cùng vị trí trong
    `DuplicateToleranceMm`.
  - **Cửa không trên tường:** cửa đi / cửa sổ có `FamilyInstance.Host` rỗng hoặc chủ không phải tường.
  - **Phòng không kín / chưa đặt:** diện tích 0 mà có vị trí (không kín), không có vị trí (chưa đặt), cộng cảnh báo
    `BuiltInFailures.RoomFailures.RoomNotEnclosed`.
- **Khác biệt giữa các đời:** mọi hàm trên có ở cả bốn đời (`GetWarnings`, `FailureMessage.GetFailureDefinitionId`,
  `GetFailingElements`, hai mã cảnh báo, `ElementsAtJoin`, `FamilyInstance.Host`).
- **Giao diện:** không có (Claude kể lại kết quả). Sửa lỗi đi qua lệnh ghi thường, nên vẫn hỏi như mọi lệnh ghi.
- **Test tự động:** `tests/…/Tools/Nc5/` dựng mô hình giả có đủ bốn loại lỗi và mô hình sạch (không báo nhầm); kiểm
  ngưỡng khe đúng biên (đúng `WallGapMaxMm` thì báo, hơn thì không); nghiệm thu `NghiemThu/Nc5Tests.cs`: "kiểm lỗi mô hình
  tầng 1 rồi sửa các tường hở".
- **Điều kiện xong:** lệnh có mặt; mô hình sạch ra 0 lỗi; build bốn đời; test xanh; checklist `docs/checklist-nc5.md`;
  bàn giao.
- **Rủi ro:** báo nhầm tường hở ở chỗ cố ý để hở (cửa đi không cánh, lối đi): câu mô tả ghi "có thể cố ý"; mô hình lớn
  chạy lâu trên luồng chính (giới hạn theo tầng, đếm và cắt số lỗi; đo thời gian trên Revit thật).
- **Thử tay:** tạo cố ý một khe 20 mm, hai cột trùng, một cửa rồi xoá tường chủ, một phòng hở; Claude báo đủ, không báo
  gì ở mô hình sạch.

#### N6. Claude nhìn ảnh view; đọc đường nét CAD đã link

- **Nhánh:** `rvt/nc6-anh-cad`. File nhóm: `Groups/ViewImageTools.cs`, `CadTools.cs`. Đợt duy nhất của lượt 2 sửa
  `Mcp/McpTools.cs` và phần trả kết quả trong `Tools.Core/ToolService.cs`.
- **Lệnh MCP mới:**

| Lệnh | Loại | Tham số chính | Ghi chú |
| --- | --- | --- | --- |
| `get_view_image` | đọc (gửi ảnh ra ngoài: phải được đồng ý) | `view` (tên; không có = view đang mở), `max_size_px` (≤ `ViewImageMaxPx`) | `Document.ExportImage(ImageExportOptions)` ra file PNG tạm trong `%LocalAppData%\AIchatREVIT\tmp\`, đọc, **xoá ngay**, trả nội dung ảnh MCP (`{"type":"image","data":<base64>,"mimeType":"image/png"}`) kèm một dòng chữ (tên view, tỉ lệ, cỡ ảnh). `ZoomType = FitToPage`, `PixelSize` = cạnh dài |
| `read_cad_lines` | đọc | `cad` (tên file CAD đã link / nhập; không có thì liệt kê các file và lớp), `layers` (tên lớp), `level` (để quy cao độ), `limit`, `offset` | Đọc hình của `ImportInstance` (đã link hay nhập đều được: `ImportInstance.IsLinked` để báo), đi qua `GeometryInstance` → `Line`, `Arc`, `PolyLine`; áp phép biến đổi của instance; lớp lấy từ `GraphicsStyle.GraphicsStyleCategory.Name`. Trả theo toạ độ mm của dự án, gom theo lớp; cung trả ba điểm. Claude dùng kết quả để gọi `create_walls` / `create_floor` (đi qua cổng như thường) |

- **Đồng ý gửi ảnh (Đ4):** trước khi chụp, add-in hỏi bằng hộp kiểu Revit (`TaskDialog`, giống hộp xác nhận xoá, file mới
  `src/AIchatREVIT.Addin/RevitImageConsent.cs`, giao diện `IImageConsent` trong `Tools.Core`): "Claude muốn xem ảnh chụp
  view 'Level 1'. Ảnh sẽ được gửi tới Anthropic qua Claude Code và Claude Code lưu một bản trên máy này tới khi nó tự dọn
  (mặc định 30 ngày)." Ba nút: "Cho xem lần này", "Cho xem tới khi đóng Revit", "Không" (mặc định "Không"). Có công tắc
  tắt hẳn (cài đặt trong `%LocalAppData%\AIchatREVIT\settings\`). Không hỏi được thì coi như "Không". Quá
  `MaxImagesPerTurn` ảnh trong một lượt chat thì từ chối kèm lời giải thích cho Claude.
- **Nhật ký lệnh:** chỉ ghi "ảnh PNG W×H, N KB", không ghi dữ liệu ảnh.
- **Tài liệu Claude Code đọc 09/12/2026** (trang MCP, mục "Images in tool results", "MCP output limits"): lệnh MCP trả
  ảnh PNG / JPEG / GIF / WebP thì Claude thấy ảnh ngay trong cuộc trò chuyện (có thể bị thu nhỏ); Claude Code lưu bản gốc
  vào thư mục `tool-results` của phiên dưới `~/.claude/projects/` (từ bản 2.1.283), tự xoá sau `cleanupPeriodDays`
  (mặc định 30 ngày); kết quả có ảnh vẫn chịu giới hạn `MAX_MCP_OUTPUT_TOKENS` (mặc định 25 000 token); thân trả lời HTTP
  quá 16 MiB thì hỏng. **Cần kiểm với Claude Code thật** (máy build cấm chạy `claude -p`).
- **Khác biệt giữa các đời:** `Document.ExportImage`, `ImageExportOptions` (`PixelSize`, `ZoomType`, `ExportRange`,
  `SetViewsAndSheets`, `HLRandWFViewsFileType`), `ImportInstance.IsLinked`, `GraphicsStyle.GraphicsStyleCategory` có ở cả
  bốn đời. XML ghi `ExportImage` có thể ném lỗi khi "ứng dụng đang ở chế độ không cho xuất" hoặc "mất thiết bị DirectX":
  bắt và báo "không chụp được view này". **Cần kiểm:** gọi `ExportImage` trong `ExternalEvent` có được không, có cần
  ngoài Transaction không (dự kiến gọi ngoài Transaction vì là lệnh đọc), thời gian chụp.
- **Giao diện:** hộp hỏi đồng ý (Revit). Khung chat không đổi (dòng trạng thái "Claude đang xem ảnh view…" lấy từ tên
  tiếng Việt của lệnh).
- **Test tự động:** `tests/…/Mcp/` (kết quả có ảnh đúng định dạng MCP, base64, `isError` false; ảnh lỗi thì chỉ có chữ);
  `tests/…/Tools/Nc6/` (hỏi đồng ý đúng một lần khi chọn "tới khi đóng Revit"; "Không" thì Claude nhận lỗi rõ và không
  có ảnh; file tạm bị xoá kể cả khi lỗi; nhật ký không chứa base64; CAD: phép biến đổi, lọc lớp, phân trang); nghiệm thu
  `NghiemThu/Nc6Tests.cs`: Claude giả gọi `get_view_image` qua HTTP thật, kiểm thân trả lời; "dựng tường theo lớp
  A-WALL của file CAD tầng 1".
- **Điều kiện xong:** 2 lệnh có mặt; hộp đồng ý có test; build bốn đời; test xanh; checklist `docs/checklist-nc6.md`;
  bàn giao ghi rõ phần "cần kiểm với Claude Code thật".
- **Rủi ro:** ảnh lớn làm tốn hạn mức (giới hạn cỡ và số ảnh); `ExportImage` chậm hoặc lỗi đồ hoạ trên máy yếu; ảnh view
  có thể chứa thông tin riêng (tên dự án, ghi chú) — vì vậy phải hỏi; CAD nhiều nét (giới hạn và phân trang); CAD nhập
  theo đơn vị lạ (dùng toạ độ Revit đã quy đổi nên không phụ thuộc đơn vị file CAD).
- **Thử tay:** hỏi "nhìn view hiện tại xem tường đã kín chưa": hộp hỏi hiện, chọn Không thì Claude nói không xem được,
  chọn Có thì Claude mô tả đúng; link một file DWG mẫu tự vẽ, "dựng tường theo lớp tường của file CAD".

**Gộp G2** (`rvt/nc-gop-2`) từ cuối K1: gộp N4, N5, N6. Kiểm lại tổng độ dài `tools/list`. **Test N4, N5, N6** song
song (`rvt/nc4-test`, `rvt/nc5-test`, `rvt/nc6-test`). **Khép K2** (`rvt/nc-khep-2`).

### LƯỢT 3 (làn khung chat, sau bước 17c)

Ba đợt tách từ commit cuối của `rvt/qltb-skill-admin-test` (bước 17c), gộp `origin/rvt/quy-tac-lam-viec`.

#### N7. Lịch sử trò chuyện theo từng file dự án

- **Nhánh:** `rvt/nc7-lich-su`. File: `src/AIchatREVIT.Chat.Core/History/` (mới), `ChatViewModel.LichSu.cs`,
  `ChatTexts.LichSu.cs`, `src/AIchatREVIT.Chat/Views/HistoryBar.xaml`, `src/AIchatREVIT.Addin/HistoryHost.cs` (mới),
  `Agent/ClaudeCode/ClaudeCodeBackend.cs` (nhận mã phiên lưu sẵn), `Chat.Core/Safety/FirstRunTexts.cs` (lời văn, tăng
  `PrivacyVersion`), một dòng vào `ChatPane.xaml` và `ChatPaneHost.cs`.
- **Lệnh MCP mới:** không có.
- **Hai lớp "nhớ":**
  1. **Lịch sử hiện trong khung chat:** add-in tự lưu (câu của cậu, câu trả lời, thông báo), file JSON trong
     `%LocalAppData%\AIchatREVIT\history\<mã>.json`. `<mã>` là chuỗi băm của danh tính file dự án, để tên file dự án không
     lộ ra trong tên file lịch sử.
  2. **Claude nhớ ngữ cảnh:** lưu kèm mã phiên Claude Code (`session_id`), lượt đầu sau khi mở lại thì chạy
     `--resume <mã>` (đã có trong `ClaudeCommandLine.ForTurn`). Không nối lại (bắt đầu phiên Claude mới, lịch sử vẫn hiện,
     khung chat báo một dòng) khi: add-in đổi bản hoặc quy tắc gửi Claude đổi (Claude Code giữ lời dặn hệ thống của lượt
     đầu suốt phiên, tài liệu CLI "system prompt"), phiên quá `HistoryKeepDays` (Claude Code tự xoá bản ghi phiên sau
     `cleanupPeriodDays`, mặc định 30 ngày), hoặc Claude Code báo mất phiên (đã có `SessionLost`).
- **Danh tính file dự án (Đ2):** file trên cloud: mã mô hình (`Document.GetCloudModelPath().GetModelGUID()`); file
  workshared: đường dẫn file trung tâm (`GetWorksharingCentralModelPath`), để mọi bản local của cùng file trung tâm dùng
  chung lịch sử trên máy này; file thường: đường dẫn file (`PathName`). Lưu kèm `Document.CreationGUID` (có từ Revit
  2024) để nhận ra "đường dẫn cũ nhưng là file khác" thì bắt đầu lịch sử mới. File chưa lưu: chỉ giữ trong bộ nhớ; lưu
  lần đầu (sự kiện `DocumentSavedAs`) thì ghi ra đĩa. Save As sang tên khác: lịch sử đi theo file mới. Hàm đọc danh tính
  gom vào `RevitUiCompat.cs` của add-in (mọi hàm trên có ở cả bốn đời theo XML).
- **Đổi qua lại giữa các file đang mở:** khung chat theo file của view đang mở (sự kiện `ViewActivated`); đang có lượt
  chạy thì đổi sau khi lượt xong. Đóng file: ghi lịch sử rồi xoá khỏi bộ nhớ.
- **Dung lượng, xoá:** giữ tối đa `HistoryMaxMessages` tin mỗi file (bỏ tin cũ nhất), mỗi file lịch sử ≤
  `HistoryMaxFileBytes`, tối đa `HistoryMaxProjects` file (bỏ file lâu không mở nhất), tự xoá lịch sử không mở quá
  `HistoryKeepDays` ngày. "Cuộc trò chuyện mới" xoá lịch sử của file đó (giống hành vi hiện nay: trước đây đóng Revit là
  mất). Thêm "Xoá lịch sử của file này" và "Xoá toàn bộ lịch sử" ở menu khung chat; công tắc "Lưu lịch sử trò chuyện" (Đ1).
- **Riêng tư:** lịch sử nằm trong hồ sơ Windows của người dùng, không gửi đi đâu, không mã hoá (giống bản ghi phiên của
  Claude Code trong `~/.claude/`; mã hoá bằng DPAPI cần P/Invoke `crypt32` hoặc thêm gói NuGet, để Đ1 quyết). Không
  ghi thông tin đăng nhập. Ghi file bằng file tạm rồi đổi tên; không đi qua symlink / junction (dùng lại cách của
  `SkillFileStore.PassesThroughLink`). Màn hình lần chạy đầu thêm hai câu: lịch sử lưu trên máy; ảnh chụp view (N6) gửi
  tới Anthropic khi cậu cho phép. Tăng `FirstRunTexts.PrivacyVersion` một lần cho cả hai câu (khách đồng ý lại một lần).
- **Test tự động:** `tests/…/Chat/History/` (danh tính bốn kiểu file, file chưa lưu, Save As, cắt tin cũ, cắt theo
  dung lượng, xoá theo ngày, file hỏng thì bỏ qua và báo một dòng, không đi qua junction); `ClaudeCodeBackendTests`
  (nối lại đúng mã phiên; không nối lại khi đổi quy tắc); nghiệm thu `NghiemThu/Nc7Tests.cs` (đóng / mở lại rig: lịch sử
  hiện lại, lượt sau chạy `--resume` đúng mã; hai file dự án xen kẽ không lẫn lịch sử).
- **Điều kiện xong:** đóng / mở lại khung chat giả thấy đúng lịch sử từng file; xoá được; tắt được; lời văn lần chạy đầu
  mới có test dấu vân tay; build bốn đời; test xanh; checklist `docs/checklist-nc7.md`; bàn giao.
- **Rủi ro:** file trung tâm đổi đường dẫn (mạng nội bộ đổi tên ổ) làm mất lịch sử; nối lại phiên Claude cũ có lời dặn
  cũ (đã chặn bằng kiểm mã quy tắc); hai cửa sổ Revit mở cùng một file (ghi file tạm rồi đổi tên, bản ghi sau thắng);
  lịch sử dài làm khung chat mở chậm (giới hạn số tin).
- **Thử tay:** trò chuyện ở file A, đóng Revit, mở lại file A thấy lịch sử và Claude nhớ việc trước; mở file B thấy lịch sử
  riêng; file mới chưa lưu, lưu xong đóng mở lại vẫn còn; "Xoá lịch sử của file này" và công tắc tắt đều đúng.

#### N8. Gợi ý câu lệnh mẫu, "Làm lại câu trước", đính kèm bảng Excel / CSV

- **Nhánh:** `rvt/nc8-goi-y-lam-lai-bang`. File: `ChatViewModel.GoiY.cs`, `ChatTexts.GoiY.cs`,
  `src/AIchatREVIT.Chat.Core/Tables/` (mới: đọc CSV và `.xlsx`), `src/AIchatREVIT.Chat/Views/PromptBar.xaml`,
  `src/AIchatREVIT.Chat/WpfTablePicker.cs`, một dòng vào `ChatPane.xaml` và `ChatPaneHost.cs`.
- **Lệnh MCP mới:** không có.
- **Gợi ý câu mẫu:** khi khung chat trống, hiện tối đa `MaxPromptSuggestions` câu mẫu bấm vào là điền vào ô nhập (không
  gửi ngay). Câu mẫu nằm trong `ChatTexts.GoiY.cs` (chữ tiếng Việt, chờ duyệt lời văn), chọn theo tình trạng mô hình lúc
  mở (chưa có tầng / có tầng chưa có tường…) — không gọi Claude để sinh gợi ý (không tốn hạn mức).
- **Làm lại câu trước:** nút trên câu trả lời cuối: điền lại câu cuối của cậu vào ô nhập để sửa rồi gửi (Đ10: không tự
  gửi, không tự Ctrl+Z). Nếu lượt đó đã đổi mô hình (nhật ký lệnh có lệnh ghi thành công) thì hiện một dòng: "Lượt trước
  đã đổi mô hình N bước. Muốn bỏ thì bấm Ctrl+Z N lần trong Revit trước khi gửi lại." Revit API có
  `PostableCommand.Undo` nhưng chỉ đặt lệnh chạy sau và không biết chắc đang hoàn tác bước nào, nên không dùng.
- **Đính kèm bảng (Đ6):**
  - dán thẳng từ Excel vào ô nhập đã chạy được (Excel chép dạng chữ cách bằng tab); thêm nhận dạng: dán bảng thì đổi
    thành bảng Markdown gọn, báo số dòng / cột;
  - nút "Đính kèm bảng" mở hộp chọn file `.csv`, `.txt`, `.xlsx`; đọc, hiện bảng xem trước, chèn vào tin nhắn dạng bảng
    Markdown. Giới hạn `MaxTableRows`, `MaxTableColumns`, `MaxTableCellChars`, `MaxTableFileBytes`;
  - `.xlsx` tự viết, không thêm thư viện: chỉ đọc trang đầu, chỉ lấy giá trị (công thức lấy giá trị đã tính sẵn trong
    file), dùng lại cách đọc an toàn của bộ chuyển `.docx` giai đoạn 5 (giới hạn cỡ trước và sau giải nén, tắt DTD, không
    mở liên kết / macro). Phương án khác cho Đ6: chỉ CSV (rẻ nhất); thư viện ExcelDataReader (giấy phép MIT) hoặc ClosedXML
    (MIT, kéo theo DocumentFormat.OpenXml) — không đề xuất vì dễ xung đột assembly trong Revit (lý do như giai đoạn 5);
  - Claude không đọc được file trên máy (`--tools ""`): bảng đi trong tin nhắn, nên cậu thấy đúng thứ gửi đi.
- **Test tự động:** `tests/…/Chat/Tables/` (CSV dấu phẩy / chấm phẩy / tab, dấu thập phân phẩy kiểu Việt Nam, ô có ngoặc
  kép, UTF-8 có / không BOM; `.xlsx` mẫu dựng lúc chạy: chuỗi chung, số, ô trống, công thức có giá trị sẵn; file độc: zip
  bom, DTD, quá cỡ, quá số dòng); view model (gợi ý chỉ hiện khi trống; làm lại điền đúng câu, không gửi; câu nhắc Ctrl+Z
  đúng số bước); nghiệm thu `NghiemThu/Nc8Tests.cs`: đính kèm CSV 12 cột, Claude giả gọi `place_columns` đúng toạ độ.
- **Điều kiện xong:** ba tính năng có test; build bốn đời; test xanh; giao diện qua `UiHygieneTests` (không màu / cỡ chữ
  viết cứng); checklist `docs/checklist-nc8.md`; bàn giao có bảng "Lời văn chờ duyệt" cho câu mẫu.
- **Rủi ro:** bảng lớn làm tin nhắn dài, tốn hạn mức (giới hạn dòng); `.xlsx` lạ (nhiều trang, ô gộp, ngày tháng dạng số)
  — báo rõ "chỉ đọc trang đầu, ngày tháng hiện dạng số"; dán nhầm dữ liệu riêng (bảng xem trước trước khi gửi).
- **Thử tay:** khung chat trống thấy gợi ý, bấm thì điền vào ô; làm lại câu trước sau một lượt vẽ thấy câu nhắc Ctrl+Z;
  dán 10 dòng từ Excel; đính kèm file `.xlsx` và `.csv` toạ độ cột rồi "đặt cột theo bảng".

#### N9. Chuẩn bị ký số bộ cài; ghi chú MCP server của Autodesk

- **Nhánh:** `rvt/nc9-ky-so`. File: `build.ps1`, `.github/workflows/ci.yml`, `installer/AIchatREVIT.iss`,
  `installer/check-package.ps1` (nếu cần), `docs/nang-cap/ky-so.md` (mới), `docs/nang-cap/mcp-autodesk.md` (mới). Không
  sửa `src/`.
- **Ký số — phần chuẩn bị:**
  - `build.ps1` thêm bước ký tuỳ chọn: chỉ chạy khi có biến môi trường trỏ tới chứng thư (ví dụ `AICHAT_SIGN_PFX` và mật
    khẩu, hoặc tên chứng thư trong kho Windows); không có thì bỏ qua và in "chưa ký". Ký các `.dll` của add-in trong
    `out/Revit<đời>/` trước khi đóng gói, rồi ký file cài, kèm dấu thời gian (timestamp) để chữ ký còn giá trị khi chứng thư
    hết hạn. Dùng `signtool.exe` có sẵn trong Windows SDK của máy CI;
  - `AIchatREVIT.iss` thêm `SignTool` chỉ khi `build.ps1` truyền vào (Inno Setup ký cả trình gỡ cài đặt);
  - `ci.yml`: bước ký chỉ chạy khi secret của repo có giá trị (đọc secret qua biến môi trường của bước, ghi `.pfx` ra thư
    mục tạm của máy CI rồi xoá; không in ra log); không có secret thì bỏ qua, CI vẫn xanh. Không thêm bước phát hành;
  - test: `InstallerTests` / bước CI kiểm "không có chứng thư thì bỏ qua sạch"; quét repo không có `.pfx`, `.pem`
    (`RepoHygieneTests` đã có, kiểm lại);
  - `ky-so.md`: việc của chủ dự án (chọn loại chứng thư, mua, xác minh danh tính, đưa vào secret của repo), cách thử
    lại, chi phí cần tra lại lúc mua. Thread không mua, không tạo, không đọc chứng thư thật.
- **MCP server của Autodesk — ghi chú ngắn (không làm):** xem mục 9. `mcp-autodesk.md` chép mục đó và cập nhật nếu lúc
  làm đọc được trang Autodesk.
- **Điều kiện xong:** CI xanh khi không có secret; `build.ps1` chạy được trên máy không chứng thư; tài liệu đủ để chủ dự án
  làm theo; checklist `docs/checklist-nc9.md` (cách thử khi đã có chứng thư: chuột phải file cài → Properties → Digital
  Signatures).
- **Rủi ro:** CI in lộ mật khẩu nếu viết sai (test đọc log của bước giả lập bằng chứng thư tự ký sinh lúc chạy, xoá sau);
  ký làm chậm build (chỉ khi có chứng thư).

**Gộp G3** (`rvt/nc-gop-3`): gộp N7, N8, N9. Chỗ chồng dự kiến: dòng khai báo `partial` của `ChatViewModel` / `ChatTexts`
(giống nhau), hai dòng trong `ChatPane.xaml`, hai dòng trong `ChatPaneHost.cs`. **Test N7, N8, N9** song song. **Khép
K3** (`rvt/nc-khep-3`).

### LƯỢT 4 (nối tiếp)

#### N10. Gộp hai làn; xem trước trước khi chạy

- **Nhánh:** `rvt/nc10-xem-truoc`, tách từ K3, gộp K2 (làn lệnh). Chỗ chồng dự kiến: ít (làn lệnh sửa `Tools*`, `Mcp`,
  `Agent/ClaudeWorkspace.cs`; làn khung chat sửa `Chat*`, `Agent/ClaudeCodeBackend.cs`, bộ cài, CI). Chạy toàn bộ test
  và CI trước khi làm phần xem trước.
- **Xem trước:**
  - nút bật / tắt "Xem trước" cạnh nút Gửi, mặc định tắt (Đ9). Bật thì lượt chat chạy với một cổng bọc ngoài cổng an
    toàn (`PreviewGate` trong `Tools.Core/Safety*`): **mọi lệnh ghi bị từ chối trước khi mở Transaction**, cổng ghi lại ý
    định (`WriteIntent`: tên lệnh, số phần tử, câu tóm tắt, chi tiết). Claude nhận lời từ chối dạng "Preview mode: not
    executed. Would create …" và được dặn (trong mô tả lỗi) tiếp tục liệt kê các bước còn lại rồi dừng. Lệnh đọc chạy
    bình thường;
  - xong lượt, khung chat hiện thẻ "Sẽ làm" liệt kê các ý định (tối đa `MaxPreviewLines` dòng) và hai nút "Làm thật" /
    "Thôi". "Làm thật" gửi tiếp "Hãy làm đúng các bước vừa xem trước." với chế độ xem trước tắt; mọi lệnh ghi vẫn qua cổng
    an toàn như thường (xoá vẫn hỏi, quá ngưỡng vẫn hỏi);
  - cổng xem trước chỉ chặt hơn, không nới gì; ý định bị chặn không tính vào cộng dồn ngưỡng của bước 15;
  - giới hạn ghi rõ cho khách: bước sau phụ thuộc kết quả bước trước (ví dụ cửa cần id tường vừa vẽ) thì xem trước chỉ mô
    tả bằng lời, không có số đo thật.
- **Test tự động:** cổng xem trước với mọi lệnh ghi (dùng `WriteToolSamples`: mọi mẫu đều bị chặn, mô hình không đổi,
  không hỏi người dùng); thẻ "Sẽ làm"; "Làm thật" tắt chế độ; nghiệm thu `NghiemThu/Nc10Tests.cs`: xem trước "vẽ 4 tường
  bao" rồi "Làm thật".
- **Điều kiện xong:** hai làn đã gộp, toàn bộ test xanh, CI xanh; xem trước có test với mọi lệnh ghi; checklist
  `docs/checklist-nc10.md`; bàn giao.
- **Rủi ro:** Claude không làm đúng lời dặn khi bị từ chối (tốn thêm một lượt): đo trên Claude Code thật; khách quên tắt
  chế độ (thẻ nhắc trong khung chat khi đang bật).
- **Thử tay:** bật xem trước, "vẽ lưới trục 4 × 3 bước 6 m": mô hình không đổi, thẻ liệt kê đúng; bấm "Làm thật" thì vẽ.
- **Test N10** (agent khác, `rvt/nc10-test`).

#### NT. Test tổng thể đợt nâng cấp và báo cáo

- **Nhánh:** `rvt/nc-test-tong`, agent chưa viết hay test đợt nào. Rà chỗ giao nhau: lệnh mới với cộng dồn ngưỡng (bước
  15), với skill (skill dặn "xoay không cần hỏi" vẫn bị hỏi khi quá ngưỡng), với xem trước, với lịch sử (nối lại phiên sau
  khi quy tắc đổi); số lệnh và tổng độ dài `tools/list`; build bốn đời; toàn bộ test; CI; bộ cài chứa đủ (không có file
  mới nào của Autodesk hay Claude Code).
- Viết `docs/nang-cap/bao-cao.md`: đã làm gì, kết quả từng bước, gom mọi bảng "Con số chờ chủ dự án duyệt" và "Quyết
  định tự chọn", checklist thử tay gộp, việc chỉ chủ dự án làm được, việc còn lại.

## 5. File mỗi đợt sửa

Chữ tắt: `TC` = `src/AIchatREVIT.Tools.Core/`, `T` = `src/AIchatREVIT.Tools/`, `TT` = `tests/AIchatREVIT.Tests/`.
"Một dòng" = chỉ thêm đúng một dòng ở chỗ giữ sẵn.

| Đợt | File riêng (tạo mới) | File chung chạm tới |
| --- | --- | --- |
| N0 | `TC/ToolGroups.cs`, `TC/IToolGroup.cs`, `docs/nang-cap/cho-cam.md`, `docs/ban-giao/nc0.md` | `TC/ToolNames.cs`, `TC/ToolService.cs`, `TC/ToolLimits.cs`, `TC/Backend.cs`, `TC/ToolContext.cs` (`WriteIntent.Scope`), `TC/Safety.cs`, `TC/ReadTools.cs` (`kind` mới), `T/RevitBackend.cs`, `T/RevitWriter.cs`, `T/RevitCompat.cs`, `T/RevitTransactions.cs`, `src/AIchatREVIT.Agent/ClaudeCode/ClaudeWorkspace.cs` (`RevitRules`), `TT/Tools/FakeRevit.cs`, `TT/Tools/SafetyPolicyTests.cs` (`WriteToolSamples`), `TT/Tools/SchemaTests.cs`, `TT/Tools/StaticRulesTests.cs`, `TT/Tools/AdversarialToolTests.cs`, `TT/Gop/McpRebuildWithSkillsTests.cs`, các test có số 13 / 15 (mục 8) |
| N1 | `TC/Groups/TransformTools.cs`, `RoomTools.cs`, `OpeningTools.cs`, `TC/ToolLimits.Nc1.cs`, `TC/Backend.Nc1.cs`, `T/RevitBackend.Nc1.cs`, `T/RevitWriter.Nc1.cs`, (`T/RevitCompat.Nc1.cs` nếu cần), `TT/Tools/FakeRevit.Nc1.cs`, `TT/Tools/WriteToolSamples.Nc1.cs`, `TT/Tools/Nc1/*`, `TT/NghiemThu/Nc1Tests.cs`, `docs/checklist-nc1.md`, `docs/ban-giao/nc1.md` | `TC/ToolGroups.cs` (một dòng) |
| N2 | như N1 với hậu tố `Nc2`, nhóm `BeamTools.cs`, `RoofTools.cs`, `StairsTools.cs` | `TC/ToolGroups.cs` (một dòng), `T/RevitTransactions.cs` (`RunStairsScope`), `TT/Tools/StaticRulesTests.cs` (một kiểm tra `StairsEditScope`) |
| N3 | như N1 với hậu tố `Nc3`, nhóm `ViewTools.cs`, `SheetTools.cs`, `ScheduleTools.cs`, `T/RevitCompat.Nc3.cs` | `TC/ToolGroups.cs` (một dòng) |
| N4 | như N1 với hậu tố `Nc4`, nhóm `AnnotationTools.cs`, `T/RevitCompat.Nc4.cs` | `TC/ToolGroups.cs` (một dòng) |
| N5 | như N1 với hậu tố `Nc5`, nhóm `CheckTools.cs` | `TC/ToolGroups.cs` (một dòng) |
| N6 | như N1 với hậu tố `Nc6`, nhóm `ViewImageTools.cs`, `CadTools.cs`; `TC/IImageConsent.cs`; `src/AIchatREVIT.Addin/RevitImageConsent.cs`; `TT/Mcp/McpImageResultTests.cs` | `TC/ToolGroups.cs` (một dòng), `src/AIchatREVIT.Mcp/McpTools.cs` (kết quả có ảnh), `TC/ToolService.cs` (trả ảnh), `TC/CommandLog.cs` (không ghi base64), `src/AIchatREVIT.Addin/McpHost.cs` (một dòng nối hộp đồng ý) |
| N7 | `src/AIchatREVIT.Chat.Core/History/*`, `ChatViewModel.LichSu.cs`, `ChatTexts.LichSu.cs`, `src/AIchatREVIT.Chat/Views/HistoryBar.xaml(.cs)`, `src/AIchatREVIT.Addin/HistoryHost.cs`, `TT/Chat/History/*`, `TT/NghiemThu/Nc7Tests.cs`, `docs/checklist-nc7.md`, `docs/ban-giao/nc7.md` | `ChatViewModel.cs`, `ChatTexts.cs` (chỉ thêm `partial`), `ChatPane.xaml` (một dòng, thanh trên), `ChatPaneHost.cs` (một dòng), `src/AIchatREVIT.Addin/RevitUiCompat.cs` (danh tính file), `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeBackend.cs`, `Chat.Core/Safety/FirstRunTexts.cs`, `TT/Chat/FirstRunTests.cs` (dấu vân tay mới) |
| N8 | `src/AIchatREVIT.Chat.Core/Tables/*`, `ChatViewModel.GoiY.cs`, `ChatTexts.GoiY.cs`, `src/AIchatREVIT.Chat/Views/PromptBar.xaml(.cs)`, `src/AIchatREVIT.Chat/WpfTablePicker.cs`, `Chat.Core/Mvvm/ITablePicker.cs`, `TT/Chat/Tables/*`, `TT/NghiemThu/Nc8Tests.cs`, `docs/checklist-nc8.md`, `docs/ban-giao/nc8.md` | `ChatViewModel.cs`, `ChatTexts.cs` (chỉ thêm `partial`), `ChatPane.xaml` (một dòng, trên ô nhập), `ChatPaneHost.cs` (một dòng) |
| N9 | `docs/nang-cap/ky-so.md`, `docs/nang-cap/mcp-autodesk.md`, `docs/checklist-nc9.md`, `docs/ban-giao/nc9.md` | `build.ps1`, `.github/workflows/ci.yml`, `installer/AIchatREVIT.iss`, có thể `TT/InstallerTests.cs` |
| N10 | `TC/SafetyPreview.cs`, `ChatViewModel.XemTruoc.cs`, `ChatTexts.XemTruoc.cs`, thẻ "Sẽ làm" (`src/AIchatREVIT.Chat/Views/PreviewCard.xaml`), `TT/Tools/PreviewGateTests.cs`, `TT/NghiemThu/Nc10Tests.cs`, `docs/checklist-nc10.md`, `docs/ban-giao/nc10.md` | `src/AIchatREVIT.Addin/McpHost.cs`, `SafetyServices.cs` (bọc cổng), `ChatPane.xaml` (một dòng), `ChatPaneHost.cs` |
| G1, G2, G3, K1–K3 | `docs/ban-giao/nc-gop-<k>.md`, `nc-khep-<k>.md` | `README.md`, `docs/tong-quan.md`, `build.ps1` (danh sách checklist), mục "Build và test" của `CLAUDE.md` nếu được phép |

Ba đợt trong một lượt không có file chung nào ngoài `TC/ToolGroups.cs` (lượt 1, 2) hoặc các dòng đã kể (lượt 3). N2 là
đợt duy nhất sửa `RevitTransactions.cs`; N6 là đợt duy nhất sửa `Mcp/` và `ToolService.cs` sau N0; N9 là đợt duy nhất
sửa bộ cài và CI.

## 6. Con số chờ chủ dự án duyệt

Số đề xuất, chuỗi dùng ngay trong lúc chờ (theo lời dặn "triển khai hết plan"); mỗi số để ở một chỗ dễ đổi (cột "Ở đâu").
Ngưỡng hỏi lại 50 phần tử và các giới hạn của 13 lệnh cũ giữ nguyên, không lặp lại ở đây.

| # | Số đề xuất | Ở đâu | Khách thấy gì | Vì sao |
| --- | --- | --- | --- | --- |
| 1 | 500 | `ToolLimits.Nc1.MaxTransformIds` | Một lần xoay / mirror tối đa 500 phần tử; hơn thì Claude chia nhỏ | Bằng trần lệnh xoá đang có |
| 2 | Tâm khung bao chung | `ToolDefaults` (N1) | Không nói tâm xoay thì xoay quanh tâm cụm phần tử | Giống thao tác tay hay dùng; kết quả ghi rõ tâm |
| 3 | 100 | `MaxCutOpenings` | Tối đa 100 lỗ mở mỗi lần | Lỗ mở ít hơn cửa rất nhiều |
| 4 | 50 mm | `MinOpeningSizeMm` | Lỗ mở nhỏ hơn 50 mm bị từ chối | Chặn nhập nhầm đơn vị; lỗ kỹ thuật nhỏ hơn thường không mô hình |
| 5 | 200 | `MaxRooms` | Tối đa 200 phòng mỗi lần | Một tầng nhà lớn |
| 6 | 200 | `MaxBeams` | Tối đa 200 dầm mỗi lần | Bằng trần tường |
| 7 | 0 mm, không dốc | `ToolDefaults` (N2) | Không nói thì mái bằng, không đua | Không đoán thay cậu; kết quả ghi rõ |
| 8 | 75° | `MaxRoofSlopeDeg` | Dốc hơn 75° bị từ chối | Chặn số vô lý; mái dốc thật hiếm khi quá 60° |
| 9 | 3 000 mm | `MaxRoofOverhangMm` | Đua mái quá 3 m bị từ chối | Chặn nhập nhầm |
| 10 | 10 | `MaxStairs` | Tối đa 10 cầu thang mỗi lần | Cầu thang ít; mỗi cái tạo nhiều phần tử phụ |
| 11 | 600 / 3 000 mm | `MinStairsWidthMm`, `MaxStairsWidthMm` | Bề rộng thang ngoài khoảng này bị từ chối | Chặn số vô lý; mức tối thiểu theo quy chuẩn để cậu xem lại |
| 12 | 20 | `MaxViews` | Tối đa 20 view mỗi lần | Đủ một bộ mặt bằng các tầng |
| 13 | 5 000 mm | `ToolDefaults.SectionDepthMm` | Mặt cắt không nói chiều sâu nhìn thì nhìn xa 5 m | Đủ thấy một gian nhà; đổi được trong Revit |
| 14 | 1 000 mm | `ToolDefaults.SectionMarginMm` | Mặt cắt không nói chiều cao thì lấy từ tầng thấp nhất − 1 m tới tầng cao nhất + 1 m | Thấy đủ móng và mái |
| 15 | 20 | `MaxSheets` | Tối đa 20 sheet mỗi lần | Bộ bản vẽ nhỏ |
| 16 | 8 | `MaxViewsPerSheet` | Một sheet tối đa 8 view | Khổ A1 đặt nhiều view hơn thì khó đọc |
| 17 | 30 | `MaxScheduleFields` | Bảng thống kê tối đa 30 cột | Đủ cho bảng thường gặp |
| 18 | 50 | `MaxDimensions` | Tối đa 50 đường kích thước mỗi lần | Một mặt bằng |
| 19 | 800 mm | `ToolDefaults.GridDimensionOffsetMm` | Kích thước trục đặt cách đầu trục 800 mm | Nằm ngoài nhà, trong phần trục dư 1 500 mm đang dùng |
| 20 | 500 | `MaxTags` | Tối đa 500 tag mỗi lần (hơn 50 thì vẫn hỏi) | Bằng trần đặt family |
| 21 | Không đường dẫn | `ToolDefaults.TagLeader` | Tag không có đường dẫn (leader) | Bản vẽ gọn; đổi được |
| 22 | 100 mm | `WallGapMaxMm` | Đầu tường không nối mà cách tường khác 1–100 mm thì báo "tường hở" | Lỗi vẽ thường là vài mm tới vài chục mm; xa hơn thường là cố ý |
| 23 | 1 mm | `DuplicateToleranceMm` | Hai phần tử cùng loại cách nhau dưới 1 mm coi là trùng | Bằng sai số điểm đang dùng |
| 24 | 100 | `MaxFindingsPerCheck` | Mỗi loại lỗi liệt kê tối đa 100 dòng (vẫn báo tổng số) | Giữ kết quả ngắn |
| 25 | 1 024 px | `ViewImageDefaultPx` | Ảnh view gửi Claude cạnh dài 1 024 điểm ảnh | Đủ đọc mặt bằng; khoảng 1 400 token mỗi ảnh |
| 26 | 1 568 px | `ViewImageMaxPx` | Claude xin ảnh to hơn cũng không quá 1 568 | Ảnh lớn hơn bị thu nhỏ khi tới Claude (cần kiểm số này trên tài liệu Claude hiện hành) |
| 27 | PNG | `ViewImageFormat` | Ảnh dạng PNG | Nét chữ, nét vẽ rõ hơn JPEG |
| 28 | 5 | `MaxImagesPerTurn` | Một lượt chat Claude xem tối đa 5 ảnh | Hạn chế tốn hạn mức |
| 29 | Hỏi một lần mỗi phiên Revit | `ImageConsent` (N6) | Hộp hỏi khi Claude muốn xem ảnh lần đầu | Đ4 |
| 30 | 500 | `MaxCadSegments` | Đọc CAD tối đa 500 nét mỗi lần, xin thêm bằng `offset` | Giữ dưới 40 000 ký tự |
| 31 | 200 | `MaxCadLayersListed` | Liệt kê tối đa 200 lớp CAD | File CAD lớn có rất nhiều lớp |
| 32 | 200 tin | `HistoryMaxMessages` | Mỗi file dự án giữ 200 tin gần nhất | Đủ vài ngày làm việc, mở nhanh |
| 33 | 30 ngày | `HistoryKeepDays` | Lịch sử không mở quá 30 ngày tự xoá; Claude cũng không nhớ tiếp | Khớp mặc định Claude Code tự xoá bản ghi phiên |
| 34 | 2 MB | `HistoryMaxFileBytes` | Lịch sử một file dự án tối đa 2 MB | Mở nhanh |
| 35 | 100 | `HistoryMaxProjects` | Lịch sử tối đa 100 file dự án (bỏ file lâu không mở) | Tổng dưới 200 MB |
| 36 | Bật | `HistoryEnabledByDefault` | Lịch sử lưu mặc định, tắt được | Đ1 |
| 37 | 6 | `MaxPromptSuggestions` | Tối đa 6 câu gợi ý | Vừa một khung nhỏ |
| 38 | 500 | `MaxTableRows` | Bảng đính kèm tối đa 500 dòng | Đủ toạ độ cột một công trình; giữ tin nhắn vừa hạn mức |
| 39 | 20 | `MaxTableColumns` | Tối đa 20 cột | Bảng toạ độ thường dưới 10 cột |
| 40 | 200 ký tự | `MaxTableCellChars` | Ô dài hơn bị cắt | Chặn dán nhầm văn bản dài |
| 41 | 5 MB | `MaxTableFileBytes` | File bảng tối đa 5 MB (`.xlsx` giải nén tối đa 20 MB) | Giống giới hạn file `.docx` của Skill vẽ |
| 42 | Tắt | `PreviewEnabledByDefault` | Xem trước mặc định tắt | Đ9 |
| 43 | 50 dòng | `MaxPreviewLines` | Thẻ "Sẽ làm" hiện tối đa 50 dòng | Đọc được trong khung chat hẹp |
| 44 | Giữ bản gốc | `ToolDefaults.MirrorKeepOriginal` | Mirror không nói gì thì tạo bản đối xứng, giữ bản cũ | Giống Revit (ô "Copy" tích sẵn); Đ5 |
| 45 | 80 000 ký tự | `MaxToolListChars` (test, N0) | Không thấy trực tiếp; danh sách lệnh gửi Claude mỗi lượt không vượt số này | Thêm 17 lệnh làm mỗi lượt tốn thêm hạn mức; giữ mô tả ngắn |
| 46 | 3 | Số agent viết cùng lúc (điều phối) | Không thấy trực tiếp; ảnh hưởng tốc độ và hạn mức / phút CI | Đ13 |

Số kỹ thuật khách không thấy (không cần duyệt, ghi ở bàn giao từng đợt): cách đặt tên file lịch sử, số lần thử ghi
file, thứ tự đăng ký nhóm lệnh, kích thước bộ đệm đọc `.xlsx`.

## 7. Điểm cần chủ dự án chốt

Chuỗi làm theo **đề xuất** khi chưa có trả lời; mọi đề xuất đổi lại được sau.

| # | Câu hỏi (lời thường) | Các lựa chọn và hệ quả | Đề xuất |
| --- | --- | --- | --- |
| Đ1 | Có lưu lịch sử trò chuyện trên máy khách mặc định không? | (a) Lưu mặc định, tắt được: khách mở lại Revit thấy ngay cuộc trò chuyện cũ; nội dung nằm trên máy họ, không mã hoá. (b) Mặc định không lưu, khách tự bật: riêng tư hơn nhưng phần lớn khách sẽ không biết có tính năng. (c) Lưu và mã hoá: thêm việc, phải dùng thêm thư viện hoặc gọi thẳng Windows | **(a)**, kèm câu báo ở màn hình lần chạy đầu và nút xoá; giống cách Claude Code tự lưu phiên |
| Đ2 | Lịch sử gắn theo cái gì của file dự án? | (a) Theo vị trí file (file thường), file trung tâm (làm việc nhóm), mã mô hình (cloud): mọi bản local của cùng file trung tâm dùng chung lịch sử; chuyển file sang thư mục khác thì mất lịch sử. (b) Theo mã tạo file bên trong Revit: chuyển thư mục vẫn giữ, nhưng hai bản "Save As" của cùng file sẽ lẫn lịch sử | **(a)**, có kiểm mã tạo file để không lẫn file khác |
| Đ3 | Mở lại Revit, Claude có nhớ tiếp cuộc trò chuyện cũ không? | (a) Có (dùng lại phiên Claude Code), trừ khi add-in vừa cập nhật hoặc quá 30 ngày. (b) Chỉ hiện lịch sử, Claude bắt đầu lại | **(a)** |
| Đ4 | Claude muốn xem ảnh chụp view (ảnh gửi tới Anthropic): hỏi khách thế nào? | (a) Hỏi lần đầu mỗi lần mở Revit, ba nút: lần này / tới khi đóng Revit / không. (b) Hỏi mọi lần: chắc chắn nhất nhưng phiền. (c) Không hỏi, chỉ báo ở màn hình lần chạy đầu: tiện nhất nhưng khách có thể không nhớ | **(a)**, mặc định nút "Không", có công tắc tắt hẳn |
| Đ5 | Lật đối xứng (mirror) mặc định giữ bản cũ hay lật luôn bản cũ? | (a) Giữ bản cũ, tạo bản đối xứng (giống Revit tích sẵn ô "Copy"). (b) Lật luôn bản cũ | **(a)** |
| Đ6 | Bảng Excel: nhận những gì? | (a) Dán từ Excel + file CSV + file `.xlsx` (đọc tự viết, chỉ trang đầu, chỉ giá trị). (b) Chỉ dán và CSV: rẻ nhất, khách phải "Save As CSV". (c) Dùng thư viện đọc Excel (miễn phí, giấy phép MIT): đọc được nhiều kiểu hơn nhưng có rủi ro xung đột với Revit | **(a)**; nếu đợt N8 quá thời gian thì làm (b) trước, `.xlsx` để đợt sau |
| Đ7 | Claude tạo phòng ở chỗ tường chưa kín thì sao? | (a) Từ chối cả lệnh, báo điểm nào hở: mô hình không có phòng "lỗi". (b) Vẫn tạo phòng "không kín" như Revit cho phép | **(a)** |
| Đ8 | Kiểm lỗi mô hình có tự sửa không? | (a) Chỉ báo; muốn sửa thì Claude dùng lệnh vẽ / sửa (vẫn hỏi như thường). (b) Có lệnh "tự sửa" | **(a)**: an toàn, không thêm đường ghi mới |
| Đ9 | Chế độ "xem trước" bật lúc nào? | (a) Khách bấm nút bật, mặc định tắt. (b) Luôn xem trước với lệnh lớn (quá 50 phần tử): trùng với hộp xác nhận đang có. (c) Luôn bật: chậm gấp đôi, tốn gấp đôi | **(a)** |
| Đ10 | "Làm lại câu trước" có tự hoàn tác (Ctrl+Z) những gì lượt trước đã vẽ không? | (a) Không: chỉ điền lại câu, nhắc khách tự Ctrl+Z bao nhiêu lần. (b) Có: Revit không có cách chắc chắn để add-in hoàn tác đúng số bước, dễ hoàn tác nhầm việc của khách | **(a)** |
| Đ11 | Dùng MCP server của chính Autodesk thay cho phần lệnh tự viết? | (a) Không dùng ở bản này (mục 9). (b) Thử thay một phần trên Revit 2027 | **(a)**, xem lại khi Autodesk ra bản chính thức |
| Đ12 | Ký số bộ cài: mua chứng thư lúc nào, loại gì? | (a) Chưa mua; chuẩn bị sẵn chỗ ký, khi nào phát hành rộng thì mua. (b) Mua ngay chứng thư thường (OV): cảnh báo của Windows giảm dần theo số người tải. (c) Mua ngay loại EV / dịch vụ ký trên mây: giảm cảnh báo nhanh hơn, đắt hơn, thủ tục lâu hơn (giá và điều kiện cần tra lúc mua) | **(a)** |
| Đ13 | Chạy bao nhiêu agent cùng lúc? | (a) Tối đa 3 agent viết + luồng quản lý thiết bị. (b) Không giới hạn (lượt 2 và 3 trùng nhau có lúc 6 agent): nhanh hơn vài giờ, hết hạn mức nhanh hơn, CI chạy nhiều hơn (repo riêng tư có giới hạn phút CI miễn phí mỗi tháng, chưa kiểm con số) | **(a)** |
| Đ14 | Đợt nâng cấp chạy cùng lúc với quản lý thiết bị hay sau? | (a) Làn lệnh chạy cùng lúc ngay sau test tổng thể; làn khung chat chờ quản lý thiết bị xong. (b) Đợi quản lý thiết bị xong hết mới bắt đầu: chậm hơn khoảng 6–8 giờ | **(a)** |

Còn mở, không chặn chuỗi: lời văn câu gợi ý mẫu, câu trong hộp hỏi xem ảnh, hai câu thêm vào màn hình lần chạy đầu (các
bàn giao N6, N7, N8 có bảng "Lời văn chờ duyệt").

## 8. Phần phải sửa ở chỗ đang có

- **Số lệnh trong mã và test:** `ToolNames.All` và chú thích "13 lệnh" (`ToolNames.cs`, `ToolService.cs`,
  `ToolLimits.cs`, `ToolsModule.cs`, hai `.csproj`, `Mcp/CompositeToolProvider.cs`); test `SchemaTests` (`Equal(13…)`),
  `Gop/McpRebuildWithSkillsTests` (`Equal(15…)`), và các test có chữ "13 lệnh" / "13 + 2" (`Gop/SafetyAndSkillsTests.cs`,
  `NghiemThu/NghiemThuRig.cs`, `NghiemThu/KiemLaiGd7Tests.cs`, `Tools/AdversarialToolTests.cs`,
  `Tools/ToolBehaviorTests.cs`, `Tools/FakeRevit.cs`, `Tools/ToolsOverHttpTests.cs`, `Agent/ClaudeCodeBackendTests.cs`,
  `BuildLayoutTests.cs`): N0 đổi sang đếm theo danh mục.
- **`WriteToolSamples`** (`TT/Tools/SafetyPolicyTests.cs`): N0 đổi sang gom theo thuộc tính; mỗi đợt thêm mẫu cho mọi
  lệnh ghi của mình (`SafetyBypassTests` tự báo thiếu).
- **`ToolNames.cs`:** tên tiếng Việt của lệnh mới khai trong file nhóm; `DisplayNames` gom lại (N0).
- **Lời dặn cho Claude** (`RevitRules` trong `src/AIchatREVIT.Agent/ClaudeCode/ClaudeWorkspace.cs`): N0 bỏ danh sách lệnh
  cứng và câu "không tạo được view, sheet, kích thước, phòng, mái, cầu thang"; câu "không có lệnh liệt kê phần tử" do
  bước 15 sửa. Đổi lời dặn chỉ có hiệu lực ở cuộc trò chuyện mới (N7 lo phần nối lại phiên).
- **Test tĩnh** (`TT/Tools/StaticRulesTests.cs`, `AdversarialToolTests.cs`): nhận các file `X*.cs` (N0); thêm kiểm
  `StairsEditScope` chỉ trong `RevitTransactions.cs` (N2); `Process.Start` vẫn chỉ ở hai file đang cho phép (N8 mở hộp
  chọn file bằng WPF, không mở tiến trình).
- **Nhật ký lệnh** (`TC/CommandLog.cs`): không ghi dữ liệu ảnh (N6); bảng đính kèm nằm trong tin nhắn, không vào nhật ký
  lệnh.
- **Màn hình lần chạy đầu** (`FirstRunTexts.cs`): hai câu mới, tăng `PrivacyVersion` một lần (N7), cập nhật dấu vân tay
  trong `FirstRunTests`.
- **Skill vẽ:** `docs/viet-skill-ve.md` thêm danh sách lệnh mới mà skill được dặn dùng (bước gộp G1, G2); có thể thêm skill
  mẫu dùng lệnh mới (ví dụ "Bộ bản vẽ mặt bằng") ở `src/AIchatREVIT.Addin/DefaultSkills/` — bước gộp G2 đề xuất, không
  bắt buộc; nếu thêm thì `installer/check-package.ps1` tự đòi đủ (đã có).
- **Checklist:** mỗi đợt `docs/checklist-nc<N>.md`; bước gộp sửa `build.ps1` để chép checklist mới nhất thành
  `out/HUONG-DAN-THU.md` (hiện cố định `checklist-gd7.md`) và kèm các checklist đợt; `BuildLayoutTests` theo đó.
- **Tài liệu:** `README.md` (bảng lệnh), `docs/tong-quan.md` (tiến độ), `docs/ke-hoach-trien-khai.md` (thêm một mục dẫn
  tới tài liệu này — việc của luồng chính trên nhánh quy tắc), `CLAUDE.md` mục "Cấu trúc" và "Build và test" (thư mục
  `Groups/`, `History/`, `Tables/`, quy ước file `X.Nc<N>.cs`, tên nhánh `rvt/nc…`; luồng chính sửa hoặc bước gộp sửa
  nếu quy tắc cho phép), danh bạ thread (luồng chính).
- **Bộ cài:** không thêm file; chỉ phần ký (N9). Lịch sử trò chuyện nằm trong `%LocalAppData%\AIchatREVIT\history\`: gỡ
  cài đặt **không** xoá (giống nhật ký và cài đặt hiện nay); `test-installer.ps1` thêm kiểm thư mục này còn nguyên.

## 9. Ghi chú: MCP server của Autodesk

Nguồn: kết quả tìm kiếm ngày 09/12/2026 (bài blog Autodesk 17/06/2026 "Introducing the Revit Public MCP Server", trang
trợ giúp "Revit Public MCP Server", trang "Có gì mới trong Revit 2027" mục "Revit Public MCP Server (Tech Preview)", bài
"What's new in Revit 2027.3 and 2027.4"). Trang Autodesk bị mạng của phiên chặn nên chỉ đọc được phần tóm tắt của kết quả
tìm kiếm; **chưa đọc toàn văn**.

- Là bản **thử nghiệm (Technical Preview)**, chỉ chạy trên **Revit 2027.2**; tính năng, danh sách lệnh, hành vi có thể đổi
  trước bản chính thức.
- Có ba bản: chỉ đọc, ghi, thử nghiệm; bản ghi và thử nghiệm cài riêng. Autodesk khuyên xem lại thay đổi trước khi nhận
  và sao lưu mô hình trước khi ghi.
- Nói chuyện qua stdio, dùng với Claude Desktop, Cursor hay ứng dụng MCP khác. Revit 2027.3 có thêm DynamoMCP (bản thử).

**Đề xuất: không dùng ở bản này.** Lý do: dự án hỗ trợ Revit 2024–2027, server Autodesk chỉ chạy 2027.2; bản thử nên lệnh
có thể đổi bất cứ lúc nào; các giới hạn an toàn của AIchatREVIT (một Transaction mỗi lệnh, hỏi trước khi xoá, ngưỡng 50,
nhật ký, xem trước) nằm trong MCP server của add-in, dùng server khác thì mất; dùng hai server cùng lúc thì Claude có
hai bộ lệnh trùng việc và phải nới `--strict-mcp-config` / `--allowedTools`. Xem lại khi Autodesk ra bản chính thức và hỗ
trợ nhiều đời: khi đó có thể học cách đặt tên, mô tả lệnh của họ để Claude dùng quen hơn.

## 10. Ước lượng thời gian

Số đo thật của chuỗi (bàn giao 09/12/2026): giai đoạn 4 viết 35 phút, giai đoạn 5 viết 64 phút, giai đoạn 7 viết 45
phút; các bước test 20–94 phút; bước gộp 4–5–6 khoảng 1 giờ 25 phút (kể cả 40 phút dừng vì hết hạn mức); mỗi lượt CI
5–8 phút (có lần 27 phút). Giai đoạn 3 (13 lệnh và nền MCP) mất 6–7 giờ. Một đợt 3–4 lệnh trên nền có sẵn ước 1,5–2 giờ.

| Bước | Viết | Test | Ghi chú |
| --- | --- | --- | --- |
| N0 + test | 1,5 giờ | 1 giờ | Nối tiếp |
| Lượt 1: N1, N2, N3 | 2 giờ (song song) | 1,25 giờ (song song) | + G1 1 giờ, K1 0,5 giờ → khoảng 4,75 giờ |
| Lượt 2: N4, N5, N6 | 2 giờ | 1,25 giờ | + G2 1 giờ, K2 0,5 giờ → khoảng 4,75 giờ |
| Lượt 3: N7, N8, N9 | 2 giờ (N9 1 giờ) | 1,25 giờ | + G3 0,75 giờ, K3 0,5 giờ → khoảng 4,5 giờ; chạy trùng thời gian với lượt 1, 2 |
| N10 + test | 2 giờ | 1,25 giờ | Nối tiếp |
| NT | — | 2,5 giờ | Nối tiếp |

- **Thời gian chạy máy** (đường dài nhất: N0 → lượt 1 → lượt 2 → N10 → NT): khoảng **18 giờ**, có thể 15–24 giờ. Lượt 3
  không kéo dài thêm nếu quản lý thiết bị (bước 16 → 17c) xong trong khoảng 7 giờ đầu sau bước 15.
- **Tổng giờ công các agent:** khoảng **40 giờ** (N0 2,5; lượt 1 khoảng 11; lượt 2 khoảng 11; lượt 3 khoảng 9,5; N10
  3,25; NT 2,5).
- Chưa tính: dừng vì hết hạn mức (chạy nhiều agent cùng lúc thì dễ gặp hơn), CI xếp hàng, và thời gian cậu thử tay trên
  Revit (10 checklist).

## 11. Việc chỉ chủ dự án làm được

- Duyệt 46 con số (mục 6) và 14 điểm (mục 7); duyệt lời văn câu gợi ý mẫu, hộp hỏi xem ảnh, màn hình lần chạy đầu.
- Thử tay trên Revit thật theo `docs/checklist-nc1.md` … `nc10.md`, ít nhất một đời mỗi nền (2024; 2025 hoặc 2026;
  2027); thử ảnh view và lịch sử với Claude Code thật.
- Ký số: chọn và mua chứng thư, xác minh danh tính, đưa chứng thư vào secret của repo (hướng dẫn ở
  `docs/nang-cap/ky-so.md`, đợt N9).
- Chuẩn bị một file DWG mẫu tự vẽ (không dùng bản vẽ thật của khách) để thử đọc CAD.

## 12. Nguồn đã đọc ngày 09/12/2026

- Mã và tài liệu trên nhánh này: `CLAUDE.md`, `docs/ke-hoach-trien-khai.md`, `docs/ban-giao/gd3.md`, `gd4.md`, `gd5.md`,
  `gd7.md`, `gd7-test.md`, `chuoi-cloud.md`; `src/AIchatREVIT.Tools.Core/`, `src/AIchatREVIT.Tools/`,
  `src/AIchatREVIT.Agent/ClaudeCode/`, `src/AIchatREVIT.Mcp/McpTools.cs`, `src/AIchatREVIT.Chat.Core/ViewModels/`; test ở
  `tests/AIchatREVIT.Tests/Tools/`, `NghiemThu/`.
- `docs/quan-ly-thiet-bi/spec.md` trên nhánh `origin/rvt/qltb-may-chu-test` (mục 4: phiên bản và báo bản mới).
- `RevitAPI.xml`, `RevitAPIUI.xml` của gói `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI` bản 2024.0.0, 2025.0.2,
  2026.0.4, 2027.0.0 (kho NuGet trên máy cloud): có mặt và mô tả của các hàm nêu ở mục 4; so danh sách hàm 2024 và 2027
  của view, sheet, viewport, tag, schedule, ảnh, CAD.
- Tài liệu Claude Code: <https://code.claude.com/docs/en/mcp.md> (mục "MCP output limits and warnings", "Images in tool
  results"), <https://code.claude.com/docs/en/claude-directory.md> (mục "Cleaned up automatically",
  `cleanupPeriodDays` mặc định 30 ngày), <https://code.claude.com/docs/en/cli-reference.md> (`--resume`,
  `--no-session-persistence`, lời dặn hệ thống giữ nguyên khi nối lại phiên).
- Kết quả tìm kiếm về MCP server của Autodesk (chỉ đọc phần tóm tắt; trang Autodesk bị mạng của phiên chặn):
  - <https://www.autodesk.com/blogs/aec/2026/06/17/revit-public-mcp-server/>
  - <https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-RevitMcp/files/ADSKMCP_RevitMcp_revit_mcp_server_html.html>
  - <https://help.autodesk.com/cloudhelp/2027/ENU/Revit-WhatsNew/files/GUID-97697CBF-0E11-484E-96E5-4277E3E8D61F.htm>
  - <https://www.autodesk.com/blogs/aec/2026/11/10/whats-new-in-revit-2027-3-and-2027-4/>
- Chưa đọc được (mạng chặn): trang trợ giúp Revit API của Autodesk về `ExportImage`, `StairsEditScope`, giới hạn ảnh của
  mô hình Claude (số 1 568 px ở mục 6 cần kiểm), giá và điều kiện chứng thư ký số.
