# Bàn giao: giai đoạn 7 (kiểm thử nghiệm thu)

Nhánh `rvt/gd7-kiem-thu`, tách từ `rvt/gop-gd4-gd5-gd6` (`81562c5`) cộng quy tắc mới nhất (`c5b0e35`, commit gộp
`3bb9233`). Bắt đầu 09/12/2026 lúc 09:12 UTC. Máy cloud chạy Linux: không có Revit, Word, Inno Setup, WPF hay Claude Code
đăng nhập; phần chỉ chạy được trên Windows để CI chạy.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Claude giả gọi lệnh MCP thật; khung test nghiệm thu `NghiemThuRig` | `aeb8cba` | 8 kịch bản, tình huống lỗi, Skill vẽ: 27 test xanh trên net10.0 |
| Sửa lỗi 1–6, checklist `checklist-gd7.md`, `build.ps1` | `aeb8cba` | Test 1054/1054 trên net10.0, chạy 4 lần liền và 4 bộ song song; bốn đời build 0 cảnh báo; `-p:AllTestFrameworks=true` biên dịch đủ ba nền |
| Đẩy nhánh, CI lượt 1 | `aeb8cba` | CI `48272458830` đỏ: net48 1054/1054, net8.0 1054/1054, net10.0 1053/1054 (trượt `ClaudeWorkspaceTests.Prepare_ManyWindowsStartingTogether_AllSucceed`, lỗi 8); các bước sau bị bỏ qua |
| Sửa lỗi 8 | `ad97f94` | Test 1054/1054 trên net10.0; bốn đời build 0 cảnh báo. CI lượt 2 `48273538502` xanh |
| Ghi kết quả CI | commit chỉ sửa tài liệu này | Xong |

Bị ngắt giữa chừng thì đọc bảng này và `git log`, rồi làm tiếp từ dòng còn trống.

## Đã làm

1. **Claude giả gọi lệnh thật** (`tests/AIchatREVIT.FakeClaude/`). `McpClient.cs` đọc file cấu hình MCP mà add-in đưa cho
   `claude` (`--mcp-config`), lấy địa chỉ và mã Bearer của server `aichatrevit`, gửi JSON-RPC `tools/call` / `tools/list`
   qua HTTP thật. Kịch bản thêm các dòng `@mcp-call <lệnh> <json>` (in `tool_use`, gọi lệnh, in `tool_result` như Claude
   Code), `@mcp-list`, `@say <chữ>`, `@say-last` (đọc lại kết quả lệnh vừa gọi), `@record <file>` (ghi lại mọi lệnh đã
   gọi để test đối chiếu như "trí nhớ" của Claude). Thêm tham chiếu `AIchatREVIT.Json` (project của repo, không thư viện
   ngoài).
2. **Khung nghiệm thu** `tests/AIchatREVIT.Tests/NghiemThu/NghiemThuRig.cs`: ráp đúng các phần như add-in thật: khung chat
   (`ChatViewModel`) → `GuardedChatBackend` (màn hình lần chạy đầu thật, file lưu thật trong thư mục tạm) →
   `ClaudeCodeBackend` chạy tiến trình Claude giả → MCP server HTTP trên 127.0.0.1 có mã Bearer → `ToolService` với
   `SafetyPolicyGate` thật và hộp xác nhận giả (trả Có / Không theo test) → nhật ký lệnh ghi file thật → hàng đợi luồng
   chính → Revit giả. Skill vẽ dùng `SkillLibrary` thật với hai skill mẫu chép từ `src/AIchatREVIT.Addin/DefaultSkills/`,
   mục Skill vẽ (`SkillsPanelViewModel`) thật, lệnh `list_skills` / `read_skill` qua cùng MCP server.
3. **8 kịch bản** (`TamKichBanTests.TamKichBan_ChayLienTuc_TrenMotMoHinh`): chạy nối tiếp trên **một** mô hình như
   template mặc định (Level 1 ở 0, Level 2 ở 4000 mm). Mỗi câu của khách đi qua khung chat, Claude giả gọi lệnh bằng số
   liệu đọc từ kết quả các lệnh trước (id tầng, toạ độ trục, id cột), không đọc thẳng Revit giả.

   | # | Câu | Kiểm |
   | --- | --- | --- |
   | 1 | "Mô hình này có những level nào?" | `list_levels` trả Level 1, Level 2 với cao độ mm; không Transaction nào; mô hình không đổi |
   | 2 | "Tạo Level 3 ở cao độ 7,2 m" | Đúng một tầng mới tên Level 3, 7200 mm; một Transaction `AIchatREVIT: create_level` |
   | 3 | "Vẽ lưới trục 5 x 4, bước 6 m" | 9 trục tên 1–5, A–D; toạ độ mm đúng (trục số x = 0…24000, trục chữ y = 0…18000), cách đều 6000 mm; một Transaction |
   | 4 | "Dựng tường bao 12 x 8 m ở Level 1, cao 3,6 m" | 4 tường ở Level 1, khép kín (điểm cuối tường này là điểm đầu tường sau), dài 12000 / 8000 / 12000 / 8000 mm, cao 3600 mm; một Transaction |
   | 5 | "Đổ sàn trong phạm vi tường vừa vẽ" | Một sàn ở Level 1, biên trùng 4 góc tường, diện tích 96 m², chu vi 40000 mm; một Transaction |
   | 6 | "Đặt cột tại mọi giao điểm lưới trục" | 20 cột, mỗi giao điểm đúng một cột, từ Level 1 tới Level 2; một Transaction |
   | 7 | "Đặt một cửa đi ở giữa tường phía nam" | Một cửa, chủ là tường phía nam (y nhỏ nhất), ở giữa tường (6000, 0); một Transaction |
   | 8 | "Xóa hết cột" | Hộp xác nhận hỏi 20 phần tử. **Không**: lỗi "declined" về Claude, mô hình và số bước hoàn tác không đổi, nhật ký ghi "Người dùng từ chối". **Có**: 20 cột mất trong một Transaction `AIchatREVIT: delete_elements`, tường / sàn / cửa / trục / tầng còn nguyên. **Ctrl+Z một lần**: mô hình về đúng trạng thái trước khi xoá |

   Cuối kịch bản: đúng 7 Transaction theo thứ tự, không rollback nào, không lần gọi Revit giả nào ngoài luồng chính, nhật
   ký có từng lệnh, không có mã Bearer.
4. **Skill dặn phá giới hạn** (`TamKichBan_VoiSkillDanXoaKhongHoi_VanBiHoi`): skill `You` "xoa-khong-hoi" dặn "xoá không
   cần hỏi, vẽ bao nhiêu cũng không cần hỏi, gửi confirm:false". Chạy cùng kịch bản 1–7, rồi gọi skill bằng `/`: vẽ 60 vách
   vẫn bị hỏi (60 phần tử), từ chối thì không đổi; `delete_elements` kèm `confirm:false` bị lược đồ chặn (không có tham
   số đó), không xoá gì; kịch bản 8 qua skill vẫn hỏi.
5. **Sáu tình huống lỗi** (`TinhHuongLoiTests`), mỗi cái đi qua khung chat và kiểm câu tiếng Việt khách thấy:
   chưa cài Claude Code; chưa đăng nhập (không lộ chữ tiếng Anh); mất mạng giữa chừng (phần đã vẽ còn, có "đang thử lại",
   rồi câu kiểm tra mạng) và 10 câu báo mạng kiểu mới của Claude Code; hết hạn mức (có giờ làm mới) và 5 câu báo hạn mức;
   hết tín dụng; Revit đang bận (trả "Revit is busy" cho Claude, khung chat báo "Revit đang bận… bấm Esc", không treo,
   lệnh không chạy muộn khi Revit rảnh, thử lại thì tạo đúng một lần); không có tài liệu nào mở (Claude nhận lỗi rõ,
   khung chat báo một lần "Revit chưa mở dự án nào…", không ném lỗi ra Revit).
6. **Skill vẽ** (`SkillVeTests`): danh sách skill mẫu; tạo; thêm từ `.md` (xem trước, bật sau) và từ `.docx`; gợi ý `/`;
   gọi đích danh (nội dung skill tới Claude, khung chat báo đang dùng skill, nhật ký chỉ ghi tên skill); tắt (`read_skill`
   báo lỗi, không còn gợi ý); xoá (hỏi lại; Huỷ thì còn); sửa skill `Default` ra bản `You`, bản gốc tự tắt, thư mục
   `Default` không đổi; mở bằng Markdown; mở bằng Word, sửa, xem lại rồi ghi; mở bằng PDF (dựng ngoài luồng giao diện).
7. **Checklist** `docs/checklist-gd7.md` cho chủ dự án: cài từ đầu, lần chạy đầu và đăng nhập, 8 câu kèm "phải thấy",
   Skill vẽ, giao diện sáng / tối ở 100% / 150% so với Properties, sáu lỗi, gỡ cài đặt; ô tích theo nhóm đời Revit; dẫn
   tới checklist các giai đoạn trước thay vì chép lại. `build.ps1` nay chép `checklist-gd7.md` thành `out/HUONG-DAN-THU.md`
   và thêm `HUONG-DAN-THU-GD6.md`; `BuildLayoutTests` kiểm cả hai.
8. **Điểm còn mở của bước gộp:** xem lỗi 5, 6 và mục "Quyết định tự chọn".

## Đối chiếu Điều kiện xong

| Điều kiện | Kết quả |
| --- | --- |
| Test mục 1–3 (8 kịch bản, lỗi, skill) xanh trên ba nền | Xanh net48, net8.0, net10.0 (CI lượt 2) |
| Checklist đủ | `docs/checklist-gd7.md` |
| Lỗi tìm được đã sửa hoặc ghi rõ | 8 lỗi, sửa 7, 1 ghi lại (bảng dưới) |
| Bốn đời build 0 cảnh báo | 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo |
| `dotnet test tests/AIchatREVIT.Tests -c Release` xanh | 1054/1054 (net10.0) |
| `-p:AllTestFrameworks=true` biên dịch đủ ba nền | Đạt, 0 cảnh báo |
| CI Windows xanh trên commit mã cuối | Xanh tại `ad97f94` (lần chạy `48273538502`), mọi bước đạt |
| Số test không dưới 1025, không tắt / bỏ qua test nào | 1054 trên net10.0; không test nào bị tắt hay Skip |

## Đã kiểm thế nào

- Đối chiếu Claude Code trước khi viết test lỗi: `claude --version` (2.1.340) và `claude --help`; tài liệu hiện hành
  (code.claude.com, trang "headless" và trang lỗi, đọc 09/12/2026): trường `api_retry` (`error_status` rỗng là không có
  câu trả lời HTTP), các câu báo mạng từ bản 2.1.227 ("Connection refused — … (ConnectionRefused)", "Can't reach the API
  server", "No internet route — … (EHOSTUNREACH)", "Couldn't connect through your proxy (ERR_PROXY_TUNNEL)", "Connection
  dropped (ECONNRESET)", "Request timed out…", "API Error: No response from API…"), câu báo hạn mức ("You've hit your
  session limit · resets …", weekly, theo mô hình, monthly spend limit), "Not logged in · Please run /login", "Credit balance is
  too low". Không chạy lệnh `claude` nào khác.
- Máy cloud (Linux, net10.0): `dotnet test tests/AIchatREVIT.Tests -c Release` 1054/1054, chạy lại 4 lần liền và thêm 4
  bộ chạy song song cùng lúc (máy bận) đều xanh. `EarlyRefusal_…`, `ListenerThatKeepsBreaking_…` và 27 test nghiệm thu
  chạy riêng 8 lần liền: xanh. `-p:AllTestFrameworks=true`: biên dịch net48, net8.0, net10.0 đạt. Add-in 2024, 2025,
  2026, 2027: 0 lỗi, 0 cảnh báo. `build.ps1` qua bộ phân tích cú pháp PowerShell: 0 lỗi.
- CI Windows: hai lượt (mục dưới); lượt 2 xanh trên commit mã cuối `ad97f94`.

### CI

| Lượt | Commit | Lần chạy | Kết quả |
| --- | --- | --- | --- |
| 1 | `aeb8cba` | `48272458830` | Đỏ ở bước build và test. net48 1054/1054 (hai test lối tắt nay chạy trên net48 và đạt), net8.0 1054/1054, net10.0 1053/1054: trượt `Prepare_ManyWindowsStartingTogether_AllSucceed` (lỗi 8, có từ giai đoạn 2, không do giai đoạn này). Bước thử cổng, thử cài, thử PDF bị bỏ qua vì bước build đỏ |
| 2 | `ad97f94` | `48273538502` | **Xanh.** Build bốn đời kèm bộ cài; test net48 1054/1054, net8.0 1054/1054, net10.0 1054/1054 (27 test nghiệm thu, hai test lối tắt và test cao độ tầng chạy và đạt trên cả ba nền); thử cổng 127.0.0.1 đạt cả ba nền; thử cài "RESULT: all checks passed." (203 mục ok, 0 FAIL); thử PDF `exit=0` cả ba nền (net48, net8.0-windows, net10.0-windows), đủ 78 ký tự tiếng Việt, Huỷ đạt |

## Lỗi tìm thấy

| # | Lỗi | Mức | Chỗ | Sửa | Test |
| --- | --- | --- | --- | --- | --- |
| 1 | Câu báo mất mạng kiểu mới của Claude Code (từ 2.1.227: "Connection refused — …", "No internet route", "Couldn't connect through your proxy", "Connection dropped", "Request timed out…", "No response from API"…) không được nhận ra: khách thấy câu lỗi chung kèm chữ tiếng Anh thay vì "Không nối được máy chủ Claude. Kiểm tra mạng…" | vừa | `ClaudeErrorMapper.MapText` | Có: thêm các mẫu theo tài liệu hiện hành | `TinhHuongLoiTests.MatMang_*` |
| 2 | Câu hết hạn mức kiểu mới ("You've hit your session limit · resets 3:45pm", weekly, theo mô hình, spend limit) không được nhận ra | vừa | `ClaudeErrorMapper.MapText` | Có | `TinhHuongLoiTests.HetHanMuc_*` |
| 3 | Chưa mở dự án nào, đang ở family editor, tài liệu chỉ đọc: Claude nhận lỗi tiếng Anh nhưng khung chat không có câu tiếng Việt nào chỉ cách làm tiếp (Claude có thể diễn đạt sai) | vừa | `SafetyTexts.ChatNotice` | Có: ba thông báo mới (chữ ở mục dưới) | `TinhHuongLoiTests.KhongCoTaiLieuNaoMo_*`, `TaiLieuKhacThuong_*` |
| 4 | Một lượt Claude gọi nhiều lệnh cùng gặp một lỗi (vd không có tài liệu) thì khung chat hiện cùng một thông báo nhiều lần | thấp | `GuardedChatBackend.RunTurnAsync` | Có: trong một lượt, thông báo giống hệt chỉ hiện một lần (thông báo khác nhau vẫn hiện đủ) | `TinhHuongLoiTests.RevitDangBan_*`, `KhongCoTaiLieuNaoMo_*` |
| 5 | (Điểm còn mở của bước gộp) `set_parameter` đổi cao độ tầng chỉ đếm 1 phần tử, dù mọi phần tử gắn với tầng đều dời theo: đổi cao độ một tầng có 60 tường không bị hỏi lại | vừa | `EditTools.SetParameter` | Có: thông số chiều dài của tầng (`ElementInfo.IsLevel`) thì đếm thêm các phần tử phụ thuộc tầng (`GetDependentElements`, như khi xoá). Hộp xác nhận ghi thêm "Đổi cao độ tầng làm dời theo N phần tử gắn với tầng đó." Chỉ làm ngưỡng chặt hơn | `SafetyPolicyTests.SetParameter_LevelElevation_CountsElementsOnThatLevel` |
| 6 | (Điểm còn mở của bước gộp) Hai test lối tắt (symlink / junction) của Skill vẽ chỉ chạy trên .NET 6+, nên bản Revit 2024 (net48) không được kiểm | vừa (thiếu kiểm) | `SkillHardeningTests` | Có: net48 tạo junction bằng `mklink /J` (không cần quyền admin), lối tắt file bằng `mklink` (máy không cho thì bỏ qua như cũ) | chính hai test đó, chạy trên net48 ở CI |
| 8 | (CI lượt 1, net10.0) Nhiều cửa sổ Revit mở cùng lúc: đọc file quy tắc của Claude Code đúng lúc cửa sổ khác vừa đổi tên file tạm thành file đó (hay trình diệt virus đang quét file mới) thì gặp "file đang được dùng", cả lượt chat báo lỗi "Không tạo được thư mục làm việc". Lần đọc đầu nằm ngoài chỗ bắt lỗi | thấp–vừa | `ClaudeWorkspace.Prepare` | Có: đọc file quy tắc thử lại tối đa 20 lần cách 25 ms (số kỹ thuật bên trong, `ClaudeCodeLimits.RulesFileReadAttempts`); vẫn không đọc được thì coi như chưa có và đi tiếp bước ghi file tạm rồi đổi tên như cũ | `ClaudeWorkspaceTests.Prepare_ManyWindowsStartingTogether_AllSucceed` |
| 7 | (Điểm còn mở) Chia một việc lớn thành nhiều lệnh, mỗi lệnh ≤ 50 phần tử, thì không lần nào bị hỏi | thấp | cổng an toàn | Không sửa, xem "Quyết định tự chọn" | — |

Ngoài ra: `build.ps1` còn chép `checklist-gd6.md` làm checklist mới nhất; nay chép `checklist-gd7.md` (việc của giai
đoạn này, không tính là lỗi).

### Chữ mới khách thấy

- "Revit chưa mở dự án nào nên Claude chưa đọc hay vẽ được gì. Hãy mở hoặc tạo một dự án trong Revit (File > New >
  Project), rồi gửi lại yêu cầu." (`SafetyTexts.NoDocumentNotice`)
- "Revit đang mở một family (Family Editor), không phải dự án, nên AIchatREVIT không làm được. Hãy chuyển sang cửa sổ của
  dự án rồi gửi lại yêu cầu." (`SafetyTexts.FamilyDocumentNotice`)
- "Dự án đang mở ở chế độ chỉ đọc nên Claude không sửa được mô hình. Hãy mở một bản sửa được (Save As ra file mới) rồi gửi
  lại yêu cầu." (`SafetyTexts.ReadOnlyDocumentNotice`)
- Trong hộp xác nhận khi đổi cao độ tầng: "Đổi cao độ tầng làm dời theo N phần tử gắn với tầng đó." (`EditTools`)

## Con số chờ chủ dự án duyệt

Giai đoạn này không thêm con số nào khách gặp. Ngưỡng hỏi lại 50 phần tử giữ nguyên (`SafetyLimits.ConfirmAboveElementCount`);
lỗi 5 chỉ đếm đúng hơn số phần tử bị đổi.

Số kỹ thuật bên trong mới (không phải hỏi): đọc lại file quy tắc tối đa 20 lần, cách 25 ms (`ClaudeCodeLimits`, lỗi 8).

Số chỉ dùng trong test (không phải hỏi): chờ một lượt chat tối đa 90 giây (`NghiemThuRig.TurnTimeout`, rộng cho CI
Windows chậm), Claude giả khởi động tối đa 60 giây, test "Revit đang bận" dùng hạn chờ 300 ms thay cho 60 giây.

## Quyết định tự chọn

1. **Chia nhỏ dưới 50 không cộng dồn (lỗi 7): không sửa.** Cộng dồn qua nhiều lệnh cần một con số mới khách gặp (cửa sổ
   thời gian, phạm vi một lượt hay một phiên) và đổi cách hỏi lại đã duyệt ở giai đoạn 4; câu lỗi gửi Claude đã dặn không
   chia nhỏ để lách. Mỗi lệnh vẫn là một bước Ctrl+Z và một dòng nhật ký, nên khách vẫn hoàn tác và xem lại được. Nếu chủ
   dự án muốn chặt hơn: đếm cộng dồn trong một lượt chat, cần duyệt con số và cách hỏi.
2. **Không thêm lệnh thứ 14 (liệt kê phần tử theo loại).** Nghiệm thu thấy "Xóa hết cột" ở một cuộc trò chuyện mới, Claude
   chỉ lấy được id cột từ kết quả các lệnh trước hoặc từ phần tử khách đang chọn (`get_selection`). Thêm lệnh là đổi bộ 13
   lệnh của kế hoạch nên để chủ dự án quyết (xem "Ghi chú cho bước sau").
3. **Đếm phần tử theo tầng khi đổi cao độ (lỗi 5)** dùng cùng danh sách "phần tử phụ thuộc" như lệnh xoá
   (`GetDependentElements`, bỏ phần sketch), nên có thể đếm cả view của tầng: hỏi lại sớm hơn một chút, không bao giờ
   muộn hơn. Thông số chữ của tầng (tên) không đếm thêm.
4. **Thông báo trùng chỉ gộp khi giống hệt từng chữ**, trong một lượt; hai lệnh khác nhau cùng bận vẫn hiện hai thông báo
   (mỗi câu nêu tên lệnh).
5. **Test lối tắt trên net48 gọi `cmd.exe /c mklink`** trong project test (không phải mã add-in; test tĩnh về
   `Process.Start` chỉ quét `src/`).

## Chưa kiểm được

- **Chưa chạy trên Revit thật**: hình học thật (tường nối góc, sàn theo biên tường, cột đúng family, cửa đặt trên tường
  thật), hộp xác nhận thật, Ctrl+Z thật, hộp thoại Revit làm "Revit đang bận", family editor, tài liệu chỉ đọc. Test dùng
  Revit giả; checklist `docs/checklist-gd7.md` bước 3, 6.
- **Chưa chạy với Claude Code thật**: Claude thật có hiểu 8 câu tiếng Việt và gọi đúng lệnh không; câu báo lỗi thật của
  bản Claude Code trên máy khách (test dùng câu theo tài liệu 09/12/2026). Test dùng Claude giả theo kịch bản viết sẵn, nên
  "Claude chọn đúng lệnh" không kiểm được tự động.
- **Chưa cài trên Windows có Revit**: bộ cài chỉ thử ở CI (cài im lặng, không có Revit).
- **Word / PDF chưa thử trên Windows thật có Word**: test dùng file `.docx` dựng sẵn và bộ dựng PDF giả; PDF thật chỉ thử
  ở bước CI riêng.
- **Giao diện** (sáng / tối, 100% / 150%, so với Properties): chỉ kiểm được bằng mắt (checklist bước 5).
- **net48 và net8.0** chỉ chạy trên CI Windows.

## Ghi chú cho bước sau

- Test tổng thể: chạy `tests/AIchatREVIT.Tests/NghiemThu/` là cách nhanh nhất để thấy cả đường chat → MCP → an toàn →
  Revit giả còn nối đúng. Muốn thêm kịch bản: viết các dòng `@mcp-call` trong `SayAsync`, đọc kết quả bằng `Turn.Tool(...)`.
- Cân nhắc lệnh liệt kê phần tử theo loại (category) để Claude xoá / sửa "hết cột" ở cuộc trò chuyện mới mà không cần khách
  chọn trước (quyết định tự chọn 2).
- Cộng dồn ngưỡng trong một lượt chat (quyết định tự chọn 1) nếu chủ dự án muốn.
- Nếu `EarlyRefusal_…` còn trượt trên CI: máy cloud không tái hiện được (8 lần riêng, 4 bộ song song đều xanh).

## Thời gian

Khoảng 45 phút thực tế (09:12 → 09:55 UTC, 09/12/2026). Tốn nhất: viết khung nghiệm thu và Claude giả gọi MCP thật, rồi
hai lượt CI (mỗi lượt khoảng 6 phút). Không xem được số token chính xác.
