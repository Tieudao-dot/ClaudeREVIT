# Bàn giao: bước test tổng thể và sửa một lượt (bước 15)

Nhánh `rvt/test-tong`, tách từ `67203d7` (đầu nhánh `rvt/gd7-test` cộng bảng tiến độ). Agent làm bước này là agent mới,
chưa viết hay test giai đoạn nào. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405. Không có Windows, không có Revit, và
không chạy Claude Code thật: với `claude` chỉ dùng `--version` / `--help`, kèm đọc chữ trong file cài 2.1.340.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Nhận việc, chạy lại test gốc | `67203d7` | 1062/1062 (net10.0) |
| Ba việc thêm; sửa 4 test chập chờn | `3b2045f` | 1099/1099 (net10.0); bốn đời Revit build 0 cảnh báo |
| Gộp `origin/rvt/anh-giao-dien` (`78e739e`) | `db36282` | Giữ mọi bước CI của cả hai bên, kể cả bước "Chụp ảnh giao diện khung chat" và phần in ảnh base64 ra log |
| Sửa nút "Mở bằng", câu "quá dài"; tài liệu | `d5d8791` | 1112/1112 (net10.0); `-p:AllTestFrameworks=true` biên dịch đủ net48, net8.0, net10.0, 0 cảnh báo; bốn đời 0 cảnh báo |
| CI Windows | `d5d8791` | Xanh, lần chạy `48284364637` (xem mục "CI") |
| Bàn giao (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã; CI bỏ qua lần đẩy chỉ sửa tài liệu |

### CI

Lần chạy `48284364637` trên `d5d8791` (commit mã cuối): **xanh, một lượt, không phải sửa theo CI**. Đọc log:

- Build bốn đời Revit: 0 cảnh báo, 0 lỗi.
- Test: net48 1112/1112, net8.0 1112/1112, net10.0 1112/1112. Bốn test từng chập chờn đều đạt trên cả ba nền
  (`StartupTimeout_DoesNotHang_WhenPipeStaysOpen` nay khoảng 7 giây thay vì sát 20 giây; `Redactor_StaysFast` 21–482 ms).
- Thử mở cổng 127.0.0.1 bằng tài khoản thường: net48, net8.0, net10.0 đều exit code 0.
- Thử cài, cài đè, gỡ, cài lại (kể cả tài khoản thường): `RESULT: all checks passed.`
- Thử tạo PDF của Skill vẽ: exit=0 trên cả ba nền.
- Chụp ảnh giao diện khung chat: exit=0, 32 ảnh, không ảnh trắng, không ảnh lỗi (artifact `AIchatREVIT-ui-d5d8791…`).

Commit cuối của nhánh là commit bàn giao, chỉ sửa tài liệu.

## Bảng Điều kiện xong giai đoạn 0–7

"Đạt (tự động)" là đạt bằng test tự động hoặc CI Windows, không có Revit thật. "Chỉ thử tay được" là phần chỉ chủ dự án làm
được trên Windows có Revit; checklist tương ứng nằm trong `docs/checklist-gd<N>.md`, lượt cuối là `docs/checklist-gd7.md`.

| GĐ | Điều kiện xong (kế hoạch) | Kết quả | Bằng chứng |
| --- | --- | --- | --- |
| 0 | CI xanh trên cả ba nền | Đạt (tự động) | CI các bước trước (`docs/tong-quan.md`); lần chạy của bước này ở mục "CI" |
| 0 | Chép bản build vào Revit, mở thấy nút, không báo lỗi | Chỉ thử tay được | `checklist-gd0/1`, bước 1–2 của `checklist-gd7.md` |
| 0 | Không có file Autodesk hay bí mật bị commit | Đạt (tự động) | `RepoHygieneTests`, `BuildLayoutTests` (kể cả `TextFiles_HaveNoPersonalEmailAddress`), `installer/check-package.ps1` |
| 1 | Bấm nút thì khung chat hiện, gõ câu thấy hiện lại, đóng mở Revit không lỗi | Chỉ thử tay được (lõi view model đạt tự động) | `ChatViewModelTests`, `EchoChatBackendTests`; bước 2 `checklist-gd7.md` |
| 1 | Khung chat không lạc kiểu cạnh Properties, đổi sáng / tối theo ngay | Chỉ thử tay được (có ảnh xem trước từ CI) | `UiHygieneTests`, `ThemeTests`, `ThemeKeyCollisionTests`; ảnh `AIchatREVIT-ui-<commit>` (bàn giao `anh-giao-dien.md`); bước 5 `checklist-gd7.md` |
| 2 | "Bạn là ai" hiện dần, hỏi tiếp còn nhớ | Đạt với Claude giả; Claude thật chỉ thử tay | `ClaudeCodeBackendTests` (hiện dần, `--resume`), `StreamParserAndErrorTests` |
| 2 | Đăng xuất rồi đăng nhập lại | Chỉ thử tay được | `ChatViewModelAccountTests` (luồng nút); bước 6.2 `checklist-gd7.md` |
| 2 | Rút mạng thấy thông báo dễ hiểu | Đạt (tự động) | `TinhHuongLoiTests.MatMang_*`; bước 6.3 `checklist-gd7.md` |
| 3 | "Vẽ lưới trục 5 x 4 … tường bao …" đủ trục, tường, đúng kích thước | Đạt trên Revit giả | `TamKichBanTests` (kịch bản 3, 4), `ToolBehaviorTests`, `ToolsOverHttpTests`; Revit thật: bước 3 `checklist-gd7.md` |
| 4 | "Xoá hết tường" hiện hộp xác nhận; Không thì mô hình không đổi | Đạt trên Revit giả | `TamKichBanTests` (kịch bản 8), `SafetyPolicyTests`, `SafetyBypassTests`, `BaViecThemTests.XoaHetCot_*` |
| 4 | Ctrl+Z sau một lệnh vẽ đưa mô hình về như trước | Đạt trên Revit giả | `FakeRevit.Fingerprint` trước / sau hoàn tác trong `TamKichBanTests`, `BaViecThemTests`, `ElementToolsTests` |
| 5 | Skill "Nhà phố" được dùng, báo đang dùng; thêm skill từ file máy khác; tắt thì không dùng; skill "xoá không cần hỏi" vẫn hỏi | Đạt với Claude giả | `SkillVeTests`, `SafetyAndSkillsTests` (Gop), `Skills/*` |
| 5 (thêm) | Nhãn `Default` / `You` / `Admin`; sửa rồi lưu ra `You`; Word sửa được; PDF đủ dấu | Đạt tự động phần lõi; Word / PDF thật chỉ thử tay | `Skills/*`, bước CI "Thử tạo PDF của Skill vẽ" (PdfProbe); bước 4 `checklist-gd7.md` |
| 6 | Chạy file cài rồi mở Revit thấy nút; hai đời khác nhóm đều dùng được | Đạt phần cài trên CI; mở Revit chỉ thử tay | Bước CI thử cài thật (`test-installer.ps1`, "all checks passed"), `InstallerTests`; `checklist-gd6.md` |
| 7 | 8 kịch bản, Skill vẽ, giao diện đạt trên một đời mỗi nhóm | Đạt trên Revit giả và Claude giả; Revit thật chỉ thử tay | `TamKichBanTests`, `SkillVeTests`, `TinhHuongLoiTests`, `KiemLaiGd7Tests`; `checklist-gd7.md` |

### Quy tắc kỹ thuật trong `CLAUDE.md`: cài trong mã và có test giữ

| Quy tắc | Cài ở | Test giữ |
| --- | --- | --- |
| Revit API chỉ trên luồng chính, qua `ExternalEvent` | `MainThreadDispatcher`, `McpHost` | `DispatcherTests`, `FakeRevit.WrongThreadCalls` trong mọi kịch bản nghiệm thu (cả ba lệnh mới) |
| Mỗi lệnh ghi một `Transaction` "AIchatREVIT: …", lỗi thì rollback | `RevitTransactions.cs` | `StaticRulesTests` (chỉ một file mở Transaction; nay đếm 11 lời gọi `context.Write(`), `ToolBehaviorTests`, `ElementToolsTests` (move / copy lỗi giữa chừng không để lại gì) |
| Đơn vị qua `UnitUtils` | `RevitUnitConverter.cs` | `StaticRulesTests`; véc tơ dời / chép đi qua `context.Units` |
| `IFailuresPreprocessor`, không hộp thoại chặn | `RevitTransactions.cs` | `StaticRulesTests` |
| "Revit đang bận" khi chờ quá hạn | `MainThreadDispatcher` | `TinhHuongLoiTests` (tình huống 5), `DispatcherTests` |
| Xác nhận trước khi xoá / sửa nhiều | `SafetyPolicyGate` | `SafetyPolicyTests`, `SafetyBypassTests`, `Gd4AttackTests`, mới: `TurnTotalTests` |
| Từ chối ghi: chỉ đọc, family, workshared người khác giữ | `ToolContext.Write`, `RevitCompat.cs` | `ToolBehaviorTests.DocumentProblems_*` (kể cả `list_elements`, `move_elements`), `ElementToolsTests` |
| Không có lệnh chạy mã tùy ý | Danh mục lệnh | `SchemaTests.Catalog_HasExactlyThe16Tools_InOrder` |
| MCP chỉ 127.0.0.1, Bearer mới mỗi phiên | `McpHttpServer`, `McpToken` | `LoopbackTests`, `McpServerHardeningTests`, `McpRebuildWithSkillsTests` |
| Cờ Claude Code (`--tools ""`, `--strict-mcp-config`, `dontAsk`, không `--bare`) | `ClaudeCommandLine.cs` | `LineReaderAndCommandLineTests`; đối chiếu `claude --help` 2.1.340 lần này: mọi cờ có trong trợ giúp, riêng `--append-system-prompt-file` chỉ được nhắc trong mô tả `--bare` (như `gd2-test.md` đã ghi) |
| Nhật ký không ghi thông tin đăng nhập | `CommandLog`, `SensitiveText` | `CommandLogTests`, `Gd4AttackTests.Redactor_*` |
| Skill chỉ là chữ, không nới giới hạn | `SkillToolProvider`, cổng an toàn | `SafetyAndSkillsTests`, `SkillStaticRulesTests` |
| Nhãn skill theo nơi lưu; Word chỉ lấy chữ | `SkillLibrary`, `DocxReader` | `Skills/*`, `SkillHardeningTests` |
| Ba nền một bộ mã | `build/Revit.props`, `RevitCompat.cs` | Build bốn đời 0 cảnh báo; `-p:AllTestFrameworks=true` |

## Lỗi tìm thấy

| # | Mô tả | Mức | Sửa ở đâu | Test |
| --- | --- | --- | --- | --- |
| 1 | "Context limit reached" (quá cửa sổ ngữ cảnh) bị báo nhầm thành "Đã hết hạn mức…" vì có chữ "limit reached" | Vừa: khách chờ hạn mức làm mới mà vô ích | `ClaudeErrorMapper.MapText` xét quá ngữ cảnh trước hạn mức; câu mới `AgentTexts.ConversationTooLong` | `TinhHuongLoiTests.QuaDaiNguCanh_KhongPhaiHetHanMuc` |
| 2 | "Prompt is too long", "prompt is too long: N tokens > M maximum", "Conversation too long" ra câu lỗi chung kèm chữ tiếng Anh | Nhẹ | Như trên, thêm loại lỗi `prompt_too_long` | Như trên |
| 3 | Đổi cao độ tầng không đếm tường / cột có **đỉnh** gắn vào tầng đó vào ngưỡng hỏi lại (chúng đổi chiều cao theo) | Vừa: lách được ngưỡng 50 | `EditTools` (đếm thêm phần tử có `TopLevelId` là tầng bị dời) | `ElementToolsTests.SetParameter_LevelElevation_AlsoCountsWallsAndColumnsWhoseTopIsOnThatLevel` |
| 4 | Chia một thay đổi lớn thành nhiều lệnh nhỏ (mỗi lệnh ≤ 50) thì không bao giờ bị hỏi | Vừa | Việc thêm 2 (ngưỡng cộng dồn theo lượt chat) | `Gd4AttackTests.SplittingIntoSmallCalls_IsCountedTogether_WithinOneTurn`, `TurnTotalTests`, `BaViecThemTests.NhieuLenhNho_*` |
| 5 | Ở cuộc trò chuyện mới, "Xoá hết cột" không làm được: không có lệnh tìm phần tử, Claude phải nhờ khách chọn | Vừa | Việc thêm 1 (`list_elements`), quy tắc cho Claude "không đoán id" | `BaViecThemTests.XoaHetCot_CuocTroChuyenMoi_*`, `KiemLaiGd7Tests.QuyTacChoClaude_KhongDoanId_TimIdBangListElements` |
| 6 | Nhiều cửa sổ Revit mở cùng lúc: file quy tắc đang bị giữ (cửa sổ khác, trình diệt virus) thì "không đọc được" bị coi như "nội dung khác", add-in ghi đè đúng file đang bị giữ và hỏng cả lượt ("Không tạo được thư mục làm việc…"). Đây là gốc của `Prepare_ManyWindowsStartingTogether_AllSucceed` chập chờn | Vừa | `ClaudeWorkspace`: phân biệt Thiếu / Giống / Khác / Không đọc được; đọc với `FileShare.ReadWrite \| Delete`; không đọc được thì dùng file đã có (tên file đi theo nội dung) | `Prepare_WhileAnotherWindowHoldsTheRulesFile_UsesItAndDoesNotOverwrite`, `Prepare_RulesFileWithOtherContent_IsStillRewritten` |
| 7 | Claude Code khởi động quá hạn mà không chịu thoát: sau khi tắt, lượt còn chờ thêm `ExitAfterResultGrace`, tắt lần hai, chờ thêm 5 giây (khách chờ thêm khoảng 20 giây sau hạn 60 giây). Gốc của `StartupTimeout_DoesNotHang_WhenPipeStaysOpen` quá 20 giây trên CI | Nhẹ | `ClaudeCodeBackend`: `WatchAsync` báo đã tắt; chờ luồng đọc và tiến trình chung một hạn `ClaudeCodeLimits.AfterKillWait` (5 giây, trước là số viết thẳng) | `StartupTimeout_DoesNotHang_WhenPipeStaysOpen` (thêm: chỉ tắt một lần) |
| 8 | `EarlyRefusal_…` chập chờn: server chung của lớp test đặt `ReceiveTimeout` 1 giây, mà thời gian đọc bỏ phần thân bị chặn bởi đúng hạn đó; máy khách trong test chờ bằng `Task.Delay` trên thread pool đang đầy nên gửi chậm quá 1 giây | Chỉ ở test | Test dùng server riêng với số thật của add-in (15 giây, `CloseLinger` 500 ms không đổi) và chờ / gửi đồng bộ trên socket | `McpServerHardeningTests.EarlyRefusal_IsStillReadable_WhileTheClientIsStillSendingTheBody` |
| 9 | `Redactor_StaysFast("a.")` 5,95 giây một lần (các lần khác 30–800 ms): lần đo đầu gánh biên dịch regex `Compiled` và JIT, cộng ba bản test chạy song song | Chỉ ở test | Chạy nóng trên chữ ngắn; chỉ đo lại (tối đa 3 lần, lấy lần nhanh nhất) khi lần đo vượt 3 giây mà chưa quá 30 giây. Hạn 3 giây giữ nguyên; bản chậm theo bình phương (8 phút) vẫn đỏ ngay lần đầu | `Gd4AttackTests.Redactor_StaysFast_OnLongAdversarialText` |
| 10 | Nút "Mở bằng" (Markdown / Word / PDF) chỉ đọc lựa chọn lúc vừa hiện; mã đổi lựa chọn sau đó thì nút vẫn đánh dấu lựa chọn cũ (ảnh "đang tạo PDF" đánh dấu Markdown) | Nhẹ | `SkillOpenWithOption.IsSelected` (hai chiều, như bộ lọc nhãn); bỏ hai hàm `Loaded` / `Checked` trong code-behind | `SkillsPanelViewModelTests.OpenWith_ButtonsFollowEveryChange_MadeByCodeOrByTheUser`, `OpenWith_RefusedChoice_ButtonGoesBackToTheCurrentOne`, `OpenWith_View_BindsTheButtonsTwoWay_NotOnlyWhenLoaded` |
| 11 | `checklist-gd7.md` ghi "AIchatREVIT không có lệnh liệt kê mọi cột" (sai sau việc thêm 1) | Tài liệu | Sửa đoạn đó, thêm bước 6b | `KiemLaiGd7Tests` vẫn đạt |

Lỗi 4 và 5 sửa bằng hai việc chủ dự án dặn thêm. Tìm 11, sửa 11.

## Lỗi còn lại sau lượt sửa

- `McpRecoveryAttackTests.ListenerThatKeepsBreaking_StopsRebuildingAfterTheLimit_AndReportsOnce` đỏ một lần trên CI
  Windows ở bước gộp (`48258666394`, trước các lượt sửa của bước gộp), không lặp lại ở các lần chạy sau đó mà bước này đọc
  được. Không sửa vì không tái hiện được; theo dõi ở các lần CI sau.
- Hai điểm của nhánh ảnh giao diện do chủ dự án quyết, bước này không sửa: dòng tài khoản bị cắt "…", và các chỗ báo thiếu
  2–3 px (đã xác định là báo nhầm). Xem `docs/ban-giao/anh-giao-dien.md`.
- Phần gọi Revit API của ba lệnh mới (mục "Ghi chú cho bước quản lý thiết bị") chưa chạy trên Revit thật. Không phải lỗi đã
  biết, nhưng là chỗ rủi ro nhất của bước này.

## Ba việc thêm

### 1. `list_elements` (đọc)

- Tham số: `category` (wall, floor, column, door, window, grid, level, family), `level` (tầng đáy, không dùng với grid /
  level), `selected_only` (chỉ phần tử đang chọn), `name_contains` (khớp tên loại hoặc Mark), `limit`, `offset`.
- Trả về: tổng số, mỗi phần tử có id, loại, tên loại, Mark, tầng đáy / tầng đỉnh, vị trí chính bằng mm (điểm đặt; điểm đầu
  / cuối với tường, trục; khung bao với sàn), cao độ với tầng, có bị ghim không. Xếp theo id.
- Vượt `limit` hoặc vượt cỡ câu trả lời thì có câu "còn N phần tử… gọi lại với offset=…". Không mở Transaction, không qua
  cổng an toàn, chạy qua hàng đợi luồng chính. Lỗi có gợi ý (tên tầng có sẵn, loại hợp lệ).
- Quy tắc cho Claude (`RevitRules.Text`): không đoán id; muốn sửa / dời / chép / xoá phần tử không do mình tạo trong cuộc
  trò chuyện thì gọi `list_elements`; "cái này" thì dùng `get_selection` hoặc `list_elements` lọc theo phần tử đang chọn.
- Phần Revit: `RevitElementQuery.cs` (`FilteredElementCollector` theo loại; "family" là phần tử mô hình không phải cửa,
  cửa sổ, cột).

### 2. Ngưỡng hỏi lại cộng dồn theo lượt chat

- Một lượt chat là từ lúc khách gửi tin tới lúc Claude trả lời xong. Khung chat báo đầu lượt (`GuardedChatBackend` →
  `SafetyPolicyGate.BeginTurn`); chỉ chỗ đó gọi được (`SafetyBypassTests.Static_OnlyTheChatPanelStartsATurn`).
- Lệnh ghi không phải xoá: nếu số phần tử chưa xác nhận trong lượt cộng số của lệnh này vượt 50 thì hỏi. Hộp xác nhận ghi
  "Claude muốn thay đổi thêm N phần tử (lệnh …); cộng dồn cả lượt chat này là T phần tử", giải thích lượt chat là gì, Có /
  Không dẫn tới gì. Bấm Không: lệnh không làm gì, các lệnh trước vẫn giữ; Claude được dặn không chia nhỏ hay chờ lượt mới để
  né câu hỏi.
- Xoá vẫn luôn hỏi (riêng, không cộng vào tổng). Không tham số nào tắt được việc cộng dồn.
- Lệnh đọc không cộng. Bản sao mới của `copy_elements` cộng vào tổng.

### 3. `move_elements` / `copy_elements` (ghi)

- `move_elements`: `element_ids`, `dx_mm` / `dy_mm` / `dz_mm`. Từ chối: véc tơ ngắn hơn 1 mm, phần tử bị ghim, loại (type),
  tầng (gợi ý `set_parameter` Elevation), id không có. Số đếm vào ngưỡng gồm cả phần tử đi theo (cửa trên tường).
- `copy_elements`: `element_ids`, véc tơ, `copies` (1–20; bản thứ k dời k lần véc tơ), hoặc `to_level` (chép sang tầng
  khác, giữ vị trí mặt bằng; chỉ một bản, không kèm `dz_mm`). Số đếm = (phần tử + phần tử đi theo) × số bản; tổng không quá
  1000. Không cần quyền sở hữu phần tử gốc trong mô hình workshared (bản gốc không đổi).
- Cả hai: qua `ToolContext.Write` và cổng an toàn, một Transaction, lỗi giữa chừng thì rollback; mm đổi qua
  `RevitUnitConverter`; khác biệt giữa các đời ở `RevitCompat.cs` (`Move`, `Copy`, `TopLevelId`); trả về id mới (theo từng
  bản) và vị trí thật sau khi dời / chép. Có mẫu trong `WriteToolSamples`.
- Revit: chép lên tầng khác = chép ngang rồi đặt lại ràng buộc đáy (`WALL_BASE_CONSTRAINT`, `FAMILY_BASE_LEVEL_PARAM`,
  `FAMILY_LEVEL_PARAM`, `LEVEL_PARAM`); đỉnh gắn tầng thì chuyển sang tầng có cao độ bằng đỉnh cũ cộng độ chênh, không có
  tầng đó thì để chiều cao không gắn tầng (tường) hoặc giữ đỉnh với độ lệch (cột). Loại phần tử chưa biết cách đặt lại tầng
  thì báo lỗi và rollback.

### Test và kịch bản

- `tests/AIchatREVIT.Tests/Tools/ElementToolsTests.cs` (lọc, phân trang, cắt câu trả lời, dời, chép nhiều bản, chép lên
  tầng, ghim, hoàn tác, workshared, cao độ tầng).
- `tests/AIchatREVIT.Tests/Tools/TurnTotalTests.cs` (cổng, chữ hộp thoại, qua lệnh thật, lệnh đọc không cộng, thứ tự trong
  khung chat).
- `ToolsOverHttpTests.ListMoveCopy_OverHttp_FindTheColumn_MoveIt_CopyIt` (qua HTTP thật).
- Kịch bản nghiệm thu `tests/AIchatREVIT.Tests/NghiemThu/BaViecThemTests.cs`: "Xóa hết cột" ở cuộc trò chuyện mới; ba lệnh
  20 vách trong một lượt (lệnh thứ ba bị hỏi, lượt sau không); "Dời cột C3 sang phải 500 mm" (đọc trục và cột, tìm đúng
  giao trục, một Ctrl+Z trả lại); "Sao chép tường này lên Level 2" (chọn tường, `get_selection`, `copy_elements`).
- Thử tay: bước 6b của `docs/checklist-gd7.md` (build chép thành `out/HUONG-DAN-THU.md`).
- Mọi chỗ "13 lệnh" mô tả trạng thái hiện tại đã đổi thành 16 (CLAUDE.md "Cấu trúc", README, `docs/tong-quan.md`, chú thích
  trong mã, tên test). Các chỗ kể lại lịch sử giai đoạn 3 giữ "13 lệnh". `docs/ke-hoach-trien-khai.md` không sửa (ngoài
  phạm vi bước này).

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Tools.Core/ToolLimits.cs` (khối `ToolLimits` và `SafetyLimits`).

| Số | Giá trị | Dùng ở đâu | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- | --- |
| `SafetyLimits.ConfirmAboveTurnElementCount` | 50 | Ngưỡng cộng dồn trong một lượt chat | Hộp xác nhận khi nhiều lệnh nhỏ cộng lại quá 50 phần tử | Bằng ngưỡng một lệnh đã đề xuất (50), để khách chỉ phải nhớ một số |
| `ToolLimits.DefaultListElements` | 100 | Số phần tử `list_elements` trả về khi Claude không ghi `limit` | Claude đọc được 100 phần tử mỗi lần | Đủ cho một tầng nhà thường; câu trả lời vẫn ngắn |
| `ToolLimits.MaxListElements` | 200 | `limit` tối đa của `list_elements` | Mô hình lớn thì Claude đọc nhiều lần | Giữ câu trả lời dưới giới hạn cỡ câu trả lời MCP |
| `ToolLimits.MaxMoveIds` | 500 | Số id tối đa một lần dời | Hơn 500 thì Claude phải chia (vẫn bị hỏi vì vượt 50) | Bằng cỡ của các danh sách khác |
| `ToolLimits.MaxCopyIds` | 200 | Số id tối đa một lần chép | Như trên | Chép tạo phần tử mới, chặt hơn dời |
| `ToolLimits.MaxCopies` | 20 | Số bản chép tối đa một lần | "Chép thành 30 bản" phải làm hai lần | Một dãy 20 bản đủ cho việc thường gặp |
| `ToolLimits.MaxCopiedElements` | 1000 | Tổng số phần tử mới một lần chép | Vượt thì Claude nhận lỗi và phải chia | Giữ một bước hoàn tác ở cỡ Revit xử lý nhanh |

Số kỹ thuật (khách không thấy, không phải duyệt): `ClaudeCodeLimits.AfterKillWait` 5 giây (trước là số viết thẳng trong
mã); hạn 3 giây, chạy lại tối đa 3 lần, ngưỡng "rõ ràng chậm" 30 giây trong test bộ che chữ.

## Quyết định tự chọn

1. **Bấm Có ở hộp cộng dồn thì đếm lại từ 0.** Đã xác nhận thì không hỏi lại ngay ở lệnh nhỏ kế tiếp; bấm Không thì tổng giữ
   nguyên (lệnh sau vẫn bị hỏi). Đổi lại được ở `SafetyPolicyGate.Review`.
2. **Xoá không cộng vào tổng và không đặt lại tổng.** Xoá đã luôn hỏi riêng; cộng thêm sẽ làm khách bị hỏi hai lần cho cùng
   một việc.
3. **Mỗi lần kiểm đếm số phần tử định đổi**, kể cả khi lệnh sau đó thất bại (đếm dư, an toàn hơn đếm thiếu).
4. **Chưa có lời báo đầu lượt** (ví dụ dùng cổng ngoài khung chat) thì mọi thứ từ lúc dựng cổng là một lượt: chặt hơn,
   không lỏng hơn.
5. **Dời và chép là hai lệnh riêng** (không gộp một lệnh có cờ), để mô tả và schema cho Claude rõ, và để chép có giới hạn
   riêng.
6. **Chép không đòi quyền sở hữu phần tử gốc** trong mô hình workshared; dời thì đòi (gồm cả phần tử đi theo).
7. **`to_level` chỉ cho một bản và không kèm `dz_mm`**; phần tử không có tầng (trục…) thì từ chối; phần tử đã ở đúng tầng
   đó mà không dời ngang thì từ chối (bản chép sẽ chồng lên bản gốc).
8. **Quá cửa sổ ngữ cảnh không tự xoá phiên**: câu báo dặn khách bấm "Cuộc trò chuyện mới". Rẻ, không làm mất ngữ cảnh khi
   khách không muốn. Đổi được bằng cờ `SessionLost` trong `ClaudeErrorMapper`.
9. **File quy tắc đang bị giữ thì dùng file đã có**: tên file đi theo nội dung nên gần như chắc chắn đúng; chỉ ghi đè khi
   đọc được và nội dung khác. Không có quyền đọc (khác với "đang bị giữ") thì vẫn thử ghi đè để báo lỗi rõ.
10. **Test chập chờn sửa tại gốc, không nới hạn**: hạn 3 giây, `CloseLinger` 500 ms, `ReceiveTimeout` thật 15 giây giữ
    nguyên; chỉ test `EarlyRefusal` dùng server riêng có số thật thay cho server chung có số rút ngắn.
11. **Checklist thử tay của bước này là bước 6b trong `checklist-gd7.md`**, không tạo file checklist mới, để `build.ps1` và
    `BuildLayoutTests` không phải đổi.

## Chưa kiểm được

- Không có Revit thật: mọi lệnh chạy trên Revit giả trong bộ nhớ. Phần gọi Revit API của `list_elements`, `move_elements`,
  `copy_elements` (nhất là chép lên tầng khác) và việc đếm tường / cột có đỉnh gắn tầng chỉ được biên dịch đủ bốn đời.
- Không có Claude Code thật: không chạy `claude -p`; Claude giả đọc kịch bản. Chưa biết Claude thật có gọi `list_elements`
  đúng lúc, có dừng lại khi khách bấm Không ở hộp cộng dồn hay không.
- Không có Windows có Revit: hộp xác nhận mới (chữ cộng dồn) chưa được nhìn trên Revit thật.
- Không có Word / PDF thật trên máy này: phần đó chỉ có bước CI PdfProbe (không làm đỏ CI) và thử tay.
- Giao diện: sửa nút "Mở bằng" kiểm bằng view model và đọc XAML; ảnh CI `05-skill-ve` của lần chạy `48284364637` vẽ
  nút sau khi sửa, bước này không mở xem ảnh (luồng điều phối hoặc chủ dự án xem artifact).

## Ghi chú cho bước quản lý thiết bị

- Agent khác nên rà lại phần Revit của ba lệnh mới: `src/AIchatREVIT.Tools/RevitWriter.cs` (`Move`, `Copy`, `PutOnLevel`,
  `PutWallOnLevel`, `PutColumnOnLevel`), `RevitElementQuery.cs`, `RevitCompat.cs` (`TopLevelId`, `Move`, `Copy`), và phần đếm
  tầng đỉnh trong `EditTools.cs`. Đây là chỗ không test được ngoài Revit.
- Cổng an toàn nay có trạng thái theo lượt (`SafetyPolicyGate.UnconfirmedInTurn`). Nếu phần quản lý thiết bị chặn hay
  dừng lượt (máy bị khoá giữa lượt, Đ10), không cần gọi `BeginTurn`: lượt mới tự đếm lại khi khách gửi tin.
- `GuardedChatBackend` có thêm tham số `turnStarted`; phần kích hoạt thêm vào danh sách bước lần chạy đầu không đụng tới.
- MCP nay có 16 + 2 lệnh; test đếm lệnh: `SchemaTests`, `McpRebuildWithSkillsTests`, `ToolsOverHttpTests`.

## Thời gian

Theo đồng hồ máy cloud: nhận việc khoảng 10:20 UTC, CI xanh và bàn giao khoảng 10:55 UTC. Đồng hồ này có vẻ không khớp
lượng việc (phiên bị nén ngữ cảnh nhiều lần), nên coi là số tham khảo. Một lượt CI, không phải sửa theo CI. Phần tốn nhất:
viết ba lệnh mới cùng Revit giả và test (khoảng hai phần ba công sức), rồi đọc log CI cũ tìm gốc bốn test chập chờn. Không
xem được số token chính xác.
