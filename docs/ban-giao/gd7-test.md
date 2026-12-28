# Bàn giao: bước test giai đoạn 7 (kiểm thử nghiệm thu)

Nhánh `rvt/gd7-test`, tách từ `acf1edc` (tip `rvt/gd7-kiem-thu`: mã giai đoạn 7 ở `ad97f94`, đã có quy tắc mới nhất). Agent
test chưa viết phần nào của giai đoạn 7. Bắt đầu 09/12/2026 khoảng 09:55 UTC. Máy cloud Linux: không có Revit, Word, Inno
Setup, WPF hay Claude Code đăng nhập; phần chỉ chạy trên Windows để CI chạy.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Chạy lại test trên `acf1edc` | — | 1054/1054 (net10.0) |
| Cấy 16 lỗi vào mã sản phẩm, rà test nghiệm thu và các lỗi giai đoạn 7 đã sửa | — | Bảng "Kết quả cấy lỗi" |
| Sửa 8 lỗi, thêm test, sửa checklist, `build.ps1` | `293c03a` | 1062/1062 (net10.0); bốn đời build 0 cảnh báo; `-p:AllTestFrameworks=true` 0 cảnh báo |
| Đẩy nhánh, CI lượt 1 | `293c03a` | CI `48277883435` xanh |
| Ghi kết quả CI | commit chỉ sửa tài liệu này | Xong |

Bị ngắt giữa chừng thì đọc bảng này và `git log`, rồi làm tiếp từ dòng còn trống.

## Đã kiểm

### Test nghiệm thu có đi đường thật không

- `NghiemThuRig` ráp đúng như add-in: khung chat thật → `GuardedChatBackend` (màn hình lần chạy đầu thật) →
  `ClaudeCodeBackend` chạy tiến trình Claude giả thật → Claude giả đọc file `--mcp-config` add-in ghi, gửi JSON-RPC qua TCP
  thật tới MCP server 127.0.0.1 kèm Bearer → `ToolService` → `SafetyPolicyGate` thật → hàng đợi luồng chính → Revit giả.
  Không có chỗ gọi thẳng hàm lệnh. Toạ độ, id Claude giả dùng ở lượt sau đọc từ kết quả lệnh (file `@record`), không đọc
  thẳng Revit giả.
- Kiểm đúng kết quả: toạ độ mm qua bộ đổi đơn vị có hệ số lạ (0,004), khép kín tường, 20 cột đúng giao điểm, cửa trên đúng
  tường ở giữa, một Transaction mỗi câu, hỏi lại khi xoá, Không thì không đổi, Ctrl+Z trả lại đúng.
- Chỗ yếu tìm được và đã sửa: ảnh chụp mô hình (`FakeRevit.Fingerprint`) bỏ qua chiều cao, tầng, biên sàn, cao độ tầng và
  làm tròn toạ độ (lỗi T2); cột chỉ kiểm chiều cao, không kiểm tầng chân / tầng đỉnh (T3); test "Revit đang bận" không bắt
  được lệnh cũ chạy muộn (T1, xem cấy lỗi F9).
- Chỗ không kiểm được bằng Revit giả (ghi để thử tay): cửa đặt sát đầu tường, cột family thật (template có thể chưa có loại
  cột: checklist đã thêm cách nạp), sàn theo mép tường hay tim tường, tên trục trùng do Revit tự đặt. Revit giả có kiểm cửa
  phải có tường chủ, tầng phải có, loại phải đúng nhóm; tên trục và tên tầng trùng do lõi lệnh kiểm (không phải Revit giả).
  Rollback giữa chừng do Revit giả làm, phần thật (`RevitTransactions`) chỉ thử được trên Revit.

### Kết quả cấy lỗi

Mỗi lỗi cấy vào mã sản phẩm, chạy test, rồi trả mã về (`git status` sạch sau mỗi lượt). "Nghiệm thu" là
`FullyQualifiedName~NghiemThu` (27 test lúc đầu).

| # | Lỗi cấy | Chỗ | Nghiệm thu | Cả bộ test |
| --- | --- | --- | --- | --- |
| F1 | Đổi mm lệch 0,1% (`Mm(x)` thành `x * 1.001`) | `Units.cs` | Đỏ (2 test) | — |
| F2 | Xoá không hỏi lại | `SafetyPolicy.cs` | Đỏ (2) | — |
| F3 | Mỗi lệnh ghi thêm một Transaction rỗng | `ToolContext.Write` | Đỏ (5) | — |
| F4 | Nới ngưỡng hỏi lại 50 thành 70 | `SafetyPolicy.cs` | Đỏ (1: skill dặn vẽ 60 vách) | — |
| F5 | Trục số đặt sai tên | `DrawTools.PlanRectangular` | Đỏ (2) | — |
| F6 | Tường bao không khép kín | `DrawTools` (closed) | Đỏ (2) | — |
| F7 | Cửa lệch vị trí (offset chia đôi) | `PlaceTools` | Đỏ (2) | — |
| F8 | Sàn đảo thứ tự biên | `DrawTools` (floor) | Đỏ (2) | — |
| F9 | Lệnh hết giờ "Revit đang bận" không bị huỷ, chạy muộn khi Revit rảnh | `MainThreadDispatcher` | **Xanh** (lỗi T1). Sau khi sửa test: đỏ | Đỏ (4 test của dispatcher) |
| F10 | Bỏ mẫu "connection dropped" | `ClaudeErrorMapper` | Xanh | Xanh: câu thật luôn kèm "(ECONNRESET)", mẫu đó vẫn bắt; không đổi hành vi |
| F11 | Bỏ gộp thông báo trùng | `GuardedChatBackend` | Đỏ (2) | — |
| F12 | Đổi cao độ tầng không đếm phần tử theo tầng | `EditTools.SetParameter` | — | Đỏ (`SetParameter_LevelElevation_…`) |
| F13 | Bỏ thông báo "chưa mở dự án" | `SafetyTexts` | Đỏ (2) | — |
| F14 | `read_skill` đọc cả skill đã tắt | `SkillToolProvider` | Đỏ (1) | — |
| F15 | MCP nhận mọi mã Bearer | `McpHttpServer` | Xanh (nghiệm thu không thử mã sai) | Đỏ (8 test MCP) |
| F16 | Bỏ chặn khi chưa đồng ý lần chạy đầu | `GuardedChatBackend` | Xanh (rig luôn đồng ý trước) | Đỏ (3 test) |
| F17 | Bỏ mẫu "connection lost" (lỗi C1 mới sửa) | `ClaudeErrorMapper` | Đỏ (1) | — |
| F18 | Thông báo chạy muộn không ghi giờ (lỗi C2 mới sửa) | `SafetyTexts` | Đỏ (1) | — |

Tóm lại: 16 lỗi cấy vào mã có sẵn, cả bộ test bắt 15 (F10 không đổi hành vi), riêng test nghiệm thu bắt 12, sau khi sửa
test bắt 13. F17, F18 kiểm test của hai lỗi sửa ở bước này.

### Rà các lỗi giai đoạn 7 đã sửa

| Lỗi giai đoạn 7 | Kết luận |
| --- | --- |
| 1, 2. Câu báo mất mạng / hết hạn mức kiểu mới | Đối chiếu chữ có trong bản Claude Code 2.1.340 đã cài (tìm chuỗi trong file cài `/opt/claude-code/bin/claude`, không chạy lệnh): có "Connection refused — a firewall or proxy may be blocking it (", "Can't reach the API server — check your internet or DNS (", "No internet route — check your connection or VPN (", "Couldn't connect through your proxy (ERR_PROXY_TUNNEL", "Request timed out. Check your internet connection and proxy settings", "No response from API within the first-byte window", "You've hit your session limit", "You've hit your monthly spend limit", "Usage limit reached", "Credit balance too low". Các mẫu giai đoạn 7 thêm đều khớp. **Thiếu** "Connection lost while your computer was asleep" (máy ngủ giữa lượt): lỗi C1, đã sửa. Mẫu `internet connection` hơi rộng nhưng chỉ xét khi lượt đã lỗi: giữ. Không nới giới hạn nào |
| 5. `set_parameter` đổi cao độ tầng | Đúng: chỉ làm ngưỡng chặt hơn, đếm qua `GetDependentElements` như lệnh xoá. Còn thiếu (ghi lại, không sửa): phần tử có **đỉnh** gắn tầng đó (cột Level 1 → Level 2, tường có top constraint) cũng đổi chiều cao khi dời Level 2 nhưng Revit không coi là "phụ thuộc", nên không được đếm. Sửa cần thêm hàm Revit mới, không thử được ở đây: xem "Ghi chú" |
| 8. Đọc file quy tắc thử lại khi bị khoá | Đúng; tối đa 20 × 25 ms, chỉ chặn luồng gọi lâu nhất khoảng 0,5 giây khi nhiều cửa sổ Revit mở cùng lúc. Chỉ thử lại với `IOException`; Windows báo "Access denied" (file đang chờ xoá) thì không thử lại mà đi bước ghi như cũ: chấp nhận |
| 6. Test lối tắt bằng `mklink /J` trên net48 | Sửa đúng, nhưng hai test đó **tự bỏ qua mà vẫn xanh** khi máy không cho tạo lối tắt, và trên .NET 8 / 10 dùng symlink (cần quyền), nên kết quả CI không chứng minh chúng đã kiểm (lỗi T4). Thêm test junction bắt buộc trên Windows, cả ba nền |
| 3. Ba câu tiếng Việt mới | Đúng chỗ (lệnh đọc và ghi khi chưa mở dự án, family, chỉ đọc), có hướng dẫn làm tiếp, không lộ tiếng Anh |
| 4. Một thông báo hiện nhiều lần | Gộp đúng, nhưng gây lỗi mới: hai lệnh cùng tên **chạy xong muộn** cho hai câu giống hệt, khách chỉ thấy một câu "bấm Ctrl+Z" dù có hai bước hoàn tác (lỗi C2, đã sửa: câu ghi giờ chạy xong) |

### Điểm còn mở giai đoạn 7 để lại

1. **Nhiều lệnh dưới 50 phần tử không cộng dồn.** Kế hoạch giai đoạn 4 ghi "hỏi trước mọi lệnh sửa quá ngưỡng số phần tử":
   tính theo từng lệnh, nên không phải lỗi so với kế hoạch. Giữ như giai đoạn 7 quyết; đề xuất cho chủ dự án ở "Ghi chú".
2. **Không có lệnh liệt kê phần tử theo loại.** Kịch bản 8 của kế hoạch chạy ngay sau câu 6, cùng cuộc trò chuyện, nên
   Claude có id cột: không phải lỗi so với kịch bản. Ở cuộc trò chuyện mới thì khó (lỗi C3). Cách rẻ, không thêm lệnh hay
   con số: quy tắc cho Claude dặn không đoán id, nhờ khách chọn (Select All Instances) rồi đọc bằng `get_selection`;
   checklist ghi cách làm. Thêm lệnh thứ 14 vẫn là đề xuất cho chủ dự án.

### Checklist `docs/checklist-gd7.md`

Đọc như người không biết code. Đủ 8 kịch bản, Skill vẽ, giao diện sáng / tối 100% / 150%, sáu lỗi, gỡ cài; có ô theo
nhóm đời Revit; mỗi bước có bấm gì / gõ gì / phải thấy gì. Đã sửa (lỗi D1):

- trỏ tới nhánh cũ `rvt/gd7-kiem-thu`: nay `rvt/gd7-test`, và nói tải thêm artifact `AIchatREVIT-addin-…` để có các file
  hướng dẫn;
- chỉ sang `checklist-gd1.md`, `gd2`, `gd3` nhưng `build.ps1` không chép ba file đó ra `out/`: nay chép thành
  `HUONG-DAN-THU-GD1.md` … `-GD3.md`, đầu checklist giải thích tên file; test `KiemLaiGd7Tests` báo lỗi nếu checklist nhắc
  tới file mà `build.ps1` không chép;
- câu 8 cần cùng một cuộc trò chuyện: ghi rõ, kèm cách làm khi Claude không biết id cột; câu 6 khi template chưa có loại
  cột;
- tình huống 5: hộp thoại modal có thể khoá cả khung chat, nên ghi cách gửi câu trước rồi mở hộp thoại (như checklist giai
  đoạn 3), và kiểm "không có Level 4 tự xuất hiện";
- tình huống 6: khung chat có thể tự ẩn khi không có dự án nào mở (checklist giai đoạn 1, 3 đã ghi): ghi lại và bỏ qua.

`build.ps1` chép `docs/checklist-gd7.md` thành `out/HUONG-DAN-THU.md` (đúng; `BuildLayoutTests` kiểm).

## Đối chiếu Điều kiện xong

Điều kiện xong của giai đoạn 7 trong kế hoạch: "cả 8 kịch bản cùng các kịch bản Skill vẽ và giao diện đạt trên một đời
Revit của mỗi nhóm; mọi lỗi tìm thấy đã sửa hoặc được cậu đồng ý để lại".

| Mục | Kết quả |
| --- | --- |
| 8 kịch bản | Tự động: đạt (Revit giả, Claude giả). Trên Revit thật mỗi nhóm: **chưa**, chờ chủ dự án theo checklist bước 3 |
| Skill vẽ (tạo, thêm từ file, dùng, tắt, xoá, skill nguy hiểm, sửa `Default` ra `You`, mở Word / PDF / Markdown, thêm từ `.docx`) | Tự động: đạt. Word / PDF thật: chờ checklist bước 4 |
| Giao diện sáng / tối, 100% / 150% | Chỉ thử bằng mắt: chờ checklist bước 5 |
| Sáu tình huống lỗi | Tự động: đạt. Thật: chờ checklist bước 6 |
| Gỡ cài đặt | CI thử cài / gỡ; trên Revit thật: chờ checklist bước 7 |
| Lỗi tìm thấy đã sửa hoặc được đồng ý để lại | 8 lỗi bước này: sửa cả 8. Lỗi 7 giai đoạn 7 và hai đề xuất: chờ chủ dự án |
| Bốn đời build 0 cảnh báo | 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo |
| `dotnet test` xanh; `-p:AllTestFrameworks=true` biên dịch đủ ba nền | 1062/1062 (net10.0); ba nền biên dịch 0 cảnh báo |
| CI Windows xanh trên commit mã cuối | Xanh tại `293c03a` (lần chạy `48277883435`), mọi bước đạt |
| Số test không giảm so với 1054, không tắt / bỏ qua test nào | 1062 (+8); không test nào bị tắt hay Skip |

## Lỗi tìm thấy

| # | Lỗi | Mức | Sửa ở đâu | Test |
| --- | --- | --- | --- | --- |
| T1 | Test "Revit đang bận" không bắt được lệnh hết giờ vẫn chạy muộn: nó so mô hình trước khi Revit được chạy việc, rồi ở lượt thử lại lệnh cũ tạo Level 3 thay lệnh mới (lệnh mới báo "đã có") mà test vẫn xanh (cấy lỗi F9) | vừa (thiếu kiểm) | `TinhHuongLoiTests.RevitDangBan_…`: cho Revit chạy việc (Raise) trước khi so; kiểm chính lệnh thử lại thành công và cả bài chỉ một lần tạo | chính test đó (F9 nay đỏ) |
| T2 | Ảnh chụp mô hình của Revit giả bỏ qua chiều cao, tầng, tầng trên, biên sàn, cao độ tầng và làm tròn toạ độ: "mô hình không đổi" / "Ctrl+Z trả lại đúng" không thấy các thay đổi đó | vừa (thiếu kiểm) | `FakeRevit.Fingerprint` | mọi test dùng `Fingerprint` (vẫn xanh) |
| T3 | Kịch bản 6 chỉ kiểm chiều cao cột, không kiểm tầng chân / tầng đỉnh / loại cột | thấp | `TamKichBanTests.Scenario6_Columns` | chính test đó |
| T4 | Hai test lối tắt của Skill vẽ tự bỏ qua mà vẫn xanh khi máy không cho tạo lối tắt; trên .NET 8 / 10 dùng symlink (cần quyền) chứ không dùng junction (tài khoản thường tạo được) | vừa (thiếu kiểm) | `SkillHardeningTests.Junction_InYouFolder_IsNeverFollowed_OnEveryFrameworkOnWindows`: Windows bắt buộc tạo được junction, cả ba nền | chính test đó |
| C1 | Máy ngủ giữa lượt: Claude Code báo "Connection lost while your computer was asleep", khách thấy câu lỗi chung kèm chữ tiếng Anh | thấp | `ClaudeErrorMapper.MapText` (mẫu `connection lost`) | `TinhHuongLoiTests.MatMang_MoiCauBaoCuaClaudeCode_…` (dòng mới) |
| C2 | Lỗi mới của giai đoạn 7 (gộp thông báo): hai lệnh cùng tên chạy xong muộn trong một lượt chỉ hiện một câu "bấm Ctrl+Z" dù có hai bước hoàn tác | thấp | `SafetyTexts.ChatNotice` (câu ghi giờ chạy xong) | `KiemLaiGd7Tests.HaiLenhCungTenChayXongMuon_…` |
| C3 | "Xóa hết cột" ở cuộc trò chuyện mới: không lệnh nào liệt kê cột, quy tắc cho Claude không nói phải làm gì nên Claude có thể đoán | thấp | `RevitRules.Text` (nhờ khách chọn, đọc `get_selection`); checklist | `KiemLaiGd7Tests.QuyTacChoClaude_…` |
| D1 | Checklist: nhánh cũ, chỉ sang checklist không có trong `out/`, thiếu cách làm khi hộp thoại khoá khung chat / khung chat ẩn / template chưa có cột / cuộc trò chuyện mới | vừa (tài liệu) | `docs/checklist-gd7.md`, `build.ps1`, `docs/checklist-gd4.md` (câu mới của C2) | `KiemLaiGd7Tests.ChecklistGd7_…`, `BuildLayoutTests` (3 dòng mới) |

Đếm: 8 lỗi (4 ở test, 3 ở mã, 1 ở tài liệu), sửa cả 8.

### Chữ mới khách thấy

- Thông báo chạy xong muộn: "Lệnh "<tên>" vừa chạy xong trong Revit lúc <giờ:phút:giây> (sau khi Claude đã thôi chờ). Nếu
  không muốn giữ thay đổi, bấm Ctrl+Z." (trước: không có "lúc …").
- Quy tắc cho Claude (khách không thấy trực tiếp, tiếng Anh): "No tool lists every element of a kind. To change or delete
  elements you did not create in this conversation (for example "delete all columns"), do not guess ids: ask the user to
  select them in Revit (for example select one, right-click, Select All Instances > In Entire Project), then call
  get_selection and use those ids." Quy tắc mới áp dụng từ cuộc trò chuyện mới.

## Con số chờ chủ dự án duyệt

Bước này không thêm con số nào khách gặp. Giờ trong thông báo chạy muộn là giờ máy, không phải con số chọn.

## Quyết định tự chọn

1. **Không cộng dồn ngưỡng qua nhiều lệnh** (giữ quyết định giai đoạn 7): kế hoạch tính ngưỡng theo lệnh; cộng dồn cần con
   số và cách hỏi mới.
2. **Không thêm lệnh liệt kê phần tử**: thay bằng một dòng quy tắc cho Claude và hướng dẫn trong checklist (rẻ, đổi lại
   được, không mở thêm quyền đọc).
3. **Phân biệt thông báo chạy muộn bằng giờ** thay vì đổi cách gộp thông báo (đổi giao diện `IChatNoticeSource` rộng hơn).
4. **Test junction chỉ chạy trên Windows**, Linux / Mac trả về ngay (không có junction); trên Windows tạo không được là đỏ.
5. **Đối chiếu câu báo lỗi của Claude Code bằng cách tìm chuỗi trong file cài** (chỉ đọc file, không chạy lệnh nào của
   `claude` ngoài `--version`).

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (mọi đời): hình học, hộp xác nhận, Ctrl+Z, hộp thoại làm "Revit đang bận", khung chat khi
  không có dự án, family editor, tài liệu chỉ đọc, `GetDependentElements` của tầng.
- **Chưa chạy với Claude Code thật** (đăng nhập): Claude có hiểu 8 câu, có làm theo dòng quy tắc mới (nhờ khách chọn) không;
  câu báo lỗi thật lúc chạy (chỉ đối chiếu chuỗi có trong file cài 2.1.340).
- **Chưa cài trên Windows có Revit**: bộ cài chỉ thử ở CI.
- **Word / PDF thật**: chưa thử trên Windows có Word; PDF thật chỉ ở bước CI riêng.
- **Giao diện**: chỉ kiểm được bằng mắt.
- **net48, net8.0**: chỉ chạy trên CI Windows.

## Ghi chú cho bước test tổng thể

- Test nghiệm thu không thử mã Bearer sai hay chưa đồng ý lần chạy đầu (F15, F16): các test khác đã bắt; không cần lặp.
- `ClaudeErrorMapper` (có từ giai đoạn 2): "Context limit reached" khớp mẫu `limit reached` nên báo "hết hạn mức" (sai), và
  "Prompt is too long · automatic compaction failed" ra câu lỗi chung tiếng Anh. Chưa rõ hai câu này có tới chế độ `-p`
  không; đề nghị xem lại.
- Đổi cao độ tầng: thêm đếm phần tử có **đỉnh** gắn tầng đó (cột, tường có top constraint) cần hàm mới trong
  `RevitBackend` (lọc theo thông số tầng đỉnh), chỉ thử được trên Revit thật.
- Đề xuất cho chủ dự án: (1) lệnh thứ 14 liệt kê phần tử theo loại; (2) cộng dồn ngưỡng 50 trong một lượt chat (cần duyệt
  con số và cách hỏi).

## CI

| Lượt | Commit | Lần chạy | Kết quả |
| --- | --- | --- | --- |
| 1 | `293c03a` | `48277883435` | **Xanh.** Build bốn đời 0 cảnh báo kèm bộ cài; test net48 1062/1062, net8.0 1062/1062, net10.0 1062/1062 (test junction mới chạy và đạt trên cả ba nền, không bỏ qua); thử cổng 127.0.0.1 bằng tài khoản thường đạt; thử cài "RESULT: all checks passed."; thử PDF `exit=0` cả ba nền |

## Thời gian

Khoảng 20 phút thực tế (09:55 → 10:15 UTC, 09/12/2026). Tốn nhất: cấy 18 lỗi (mỗi lượt build lại và chạy test, khoảng 10
phút cộng dồn) và một lượt CI (khoảng 6 phút). Không xem được số token chính xác.
