# Bàn giao bước test LV1-0 (nền đợt 1 nâng cấp lệnh vẽ)

Nhánh `rvt/lv1-0-nen-test`, tách từ `1478da7` của `rvt/lv1-0-nen` (đã gộp quy tắc, `9bbb26c`). Soạn 11/12/2026 bởi agent test (chưa viết hay test phần nào của task này).
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud cấm `claude -p`): phần "nạp lệnh theo nhu cầu" chỉ kiểm được ở mức cấu hình, dòng lệnh,
tin MCP qua HTTP thật và lớp chạy Claude Code với tiến trình giả.

## Kết luận một dòng

**ĐẠT.** Không có lỗi nặng hay vừa. Không phải sửa mã của task: chỉ thêm 74 test thử phá (một file mới) và bốn bước thử tay vào checklist. Tìm 1 điểm nhẹ
(còn lại, ghi bên dưới).

## Build và test

| Việc | Kết quả |
| --- | --- |
| Build add-in bốn đời (`-p:RevitVersion=2024` … `2027`) trên commit gốc `9bbb26c` | 0 cảnh báo, 0 lỗi mỗi đời |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, máy cloud) | **3 267 / 3 267** (3 193 cũ + 74 mới) |
| `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0) | 0 lỗi; 6 cảnh báo xUnit1031 / xUnit2029 có từ trước trong code test (`UxAgentTests`, `UxAccountTests`), file test mới không thêm cảnh báo nào |
| Node `server/apps-script/test` | không chạm `server/`; CI đạt `# pass 146`, `# fail 0` |

### CI (commit mã cuối `ceb9997`, run `48709789624`)
- Lần 1: thất bại ở **net8.0**, đúng một test: `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers` (nhận 503 thay vì 200 sau 10 giây
  chờ; net48 và net10.0 cùng lượt đó đạt 3 267 / 3 267). Đây là lỗi chập chờn MCP HTTP đã biết (test này chờ server cắt kết nối rảnh trên máy Windows bận),
  không liên quan task: file `McpServerHardeningTests.cs` không đổi, test mới của tớ dùng cổng riêng của từng test.
- Chạy lại job hỏng (`rerun-failed-jobs`, một lượt, tính một trong 3 lượt): **thành công** (attempt 2, job `149732965477`):
  `Total tests: 3267 / Passed: 3267` ở cả ba nền (net48, net8.0, net10.0); Node `# pass 146` `# fail 0`; `RESULT: all checks passed.` (hai lần: kiểm gói
  và thử cài); `== UI snapshot exit=0 images=68`.
- Các commit sau chỉ sửa tài liệu (bàn giao này), CI bỏ qua lần đẩy chỉ có `*.md`.

## Đã kiểm gì

1. **Công tắc TẮT giống từng ký tự so với `2ef4b9e`.** Dựng bản `2ef4b9e` (từ `git archive`) và bản hiện tại cùng chạy một test dò, so file kết quả: `tools/list` của
   cả 50 lệnh (`ToJson`), dòng lệnh Claude Code (cả lượt đầu lẫn lượt có `--resume`/model/effort), nội dung file cấu hình MCP, và trả lời HTTP thật của
   `tools/list`, `initialize`, `server/discover` (157 805 byte): **giống nhau từng byte** (`cmp` báo IDENTICAL).
2. **Công tắc BẬT ở lớp chạy Claude Code** (`ClaudeCodeBackend` với tiến trình giả): file cấu hình thứ hai, `--tools ToolSearch`, `--allowedTools` đúng
   `mcp__aichatrevit__*,ToolSearch` (không công cụ có sẵn nào khác ở bất kỳ cờ nào), vẫn `--strict-mcp-config`, `dontAsk`, không `--bare`, không cờ bỏ qua quyền;
   ngưỡng phiên bản đúng 2.1.285 (284 và 248 rơi về nạp hết kèm đúng một dòng báo; 285, 286, 2.2.0, 3.0.0 dùng nạp theo nhu cầu); thiếu file cấu hình thứ hai
   cũng rơi về nạp hết; **đổi công tắc giữa phiên** (tắt, bật, bật, tắt, bật, tắt) mỗi lượt theo giá trị mới, không lẫn file cấu hình, model vẫn giữ.
3. **File cài đặt hỏng / thiếu / sai kiểu** (rỗng, `{`, mảng, `null`, `"true"`, `1`, `[true]`, khoá viết hoa, file quá lớn, thư mục không có…): về TẮT; chỉ `true` thật mới bật.
   Chuỗi phiên bản Claude Code rỗng / lạ không tới được đây (lớp dò phiên bản ném lỗi "không nhận ra phiên bản" trước khi dựng dòng lệnh, nên không có chuyện
   "lạ mà bật"); phiên bản có hậu tố (`2.1.285-beta`) đọc như `2.1.285`.
4. **MCP qua HTTP thật:** `?load=ondemand` không Bearer / Bearer sai / hai Bearer / sai kiểu (Basic, thiếu "Bearer ") đều 401, không lộ tên lệnh, `_meta` hay lời dặn.
   Truy vấn khác đúng chữ `load=ondemand` (viết hoa, thêm tham số, `#`, `;`…) coi như đường dẫn cũ; đường dẫn khác `/mcp` (kể cả `/mcp/`, `/MCP`, `/mcp/../mcp`) 404.
   Hai chế độ liệt kê **cùng tên, cùng thứ tự, cùng mô tả và chú thích** (không lệnh nào mất, 50 lệnh); `_meta` chỉ có ở lệnh lõi, đúng `{"anthropic/alwaysLoad":true}`.
   Lệnh lạ gọi ở cả hai đường dẫn đều lỗi; `create_walls` dạng `[x, y]` trên đường dẫn gọn dựng tường như thường.
5. **Toạ độ:** 27 điểm sai (mảng 0, 1, 3, 4 phần tử, `null`, chuỗi, bool, mảng lồng, `1e999`, số vượt giới hạn, object thiếu / thừa khoá…) ở cả `start` và `end`: đều bị từ chối,
   không Transaction nào được ghi. Trộn hai dạng trong một lệnh cho kết quả y như toàn dạng cũ. Biên toạ độ (±`MaxCoordinateMm` và sát biên) dạng mảng cho cùng kết luận với dạng object.
   `ToolService` đưa lệnh dạng object kể cả khi Claude gửi mảng (lệnh đọc thẳng `x_mm`). Đầu vào không bị sửa.
6. **Ba trần chữ:** test cũ `ThreeBudgets_…` đo cả hai chế độ (nạp hết 77 825 / 110 000, nạp sẵn 12 166 / 24 000, kho 71 787 / 180 000, lời dặn 1 297 và mọi mô tả ≤ 4 096);
   thêm test khoá `OnDemandTools.Instructions < 4 096`, tối đa 10 lệnh lõi, mọi tên lệnh lõi có thật (trừ `run_steps`), cờ `_meta` không đổi chú thích chỉ-đọc / phá huỷ.
7. **An toàn xuyên suốt:** không lệnh ghi nào đi đường khác; `SafetyBypassTests`, `StaticRulesTests`, `ToolListSnapshotTests`, `McpServerTests`, `ClaudeCodeBackendTests` chạy lại đạt; không tham số
   confirm / force / skip mới; con số mới (110 000, 24 000, 180 000, 4 096, 2.1.285, 10 lệnh lõi) mỗi cái ở một chỗ (`ToolListBudget` test, `McpLimits`, `ClaudeCodeLimits`, `OnDemandTools`).
8. **Nối add-in:** `McpHost` ghi hai file (cùng mã Bearer, hai URL cùng cổng `127.0.0.1`), xoá cả hai khi Revit đóng; dọn file sót của Revit đã tắt gồm cả `-ondemand.json`.

## Bảng cấy lỗi (cấy vào mã của task, chạy bộ test lọc, phục hồi bằng `git checkout`)

Bộ lọc: `Lv10Nen`, `ToolListSnapshot`, `StaticRules`, `SafetyBypass`, `McpServerTests`, `ClaudeCodeBackendTests`, `RunPreferencesTests`, `SettingsTests` (270 đến 271 test).

| # | Lỗi cấy | Kết quả | Test bắt |
| --- | --- | --- | --- |
| 1 | Bỏ `Normalize` khỏi `ToolService` | bắt sau khi thêm test mới (lần đầu **không bắt**: `Args.PointMm` vẫn đọc được mảng nên mọi test cũ vẫn xanh) | `ToolService_HandsTheToolTheObjectForm_EvenWhenClaudeSentAnArray` (mới) |
| 2 | Mặc định công tắc `ClaudeRunPreferences` thành bật | bắt (9 test) | `Preferences_OnDemandToggle_DefaultsOff…`, `RunPreferencesTests`, `Backend_SwitchOff_…` |
| 3 | `--tools` thành `ToolSearch,Bash` | bắt (8 test) | `Backend_SwitchOn_…`, `CommandLine_…` |
| 4 | Bỏ `--strict-mcp-config` khi bật | bắt (8) | `CommandLine_SwitchOffIsExactlyAsBefore…`, `AssertSafeFlags` |
| 5 | Ngưỡng phiên bản 2.1.285 thành 2.1.0 | bắt (2) | `Backend_SwitchOn_VersionThreshold_Is_2_1_285` (284, 248) |
| 6 | Bỏ `_meta` ở lệnh lõi | bắt (2) | `OverHttp_…`, `BothModes_ListTheSameTools…` |
| 7 | Lời dặn dài hơn 4 096 | bắt (2) | `ThreeBudgets_…`, `OnDemand_InstructionsAndMetaBudget_Protections` |
| 8 | `PointForms` nhận mảng 3 phần tử | bắt (1) | `PointForms_ReadBothShapes` |
| 9 | Bộ kiểm schema nhận mảng 3 phần tử | bắt (3) | `PointSchema_…`, `BadPoints_AreRejected…` |
| 10 | `IsOnDemandTarget` khớp theo tiền tố | bắt (1) | `OnDemandQuery_VariantsOtherThanExact…` |
| 11 | Bỏ kiểm Bearer khi `?load=ondemand` | bắt (1) | `OnDemandPath_WithoutBearerOrWrongBearer…` |
| 12 | File cấu hình chế độ tắt bỏ `alwaysLoad` | bắt (1) | `Config_EagerKeepsAlwaysLoad…` |
| 13 | Đọc cài đặt: `null` / thiếu trường thành bật | bắt (15) | `PreferencesFile_BadOrMissingToggle_LoadsAsOff`, `SettingsTests` |
| 14 | Thêm `Bash` vào `--allowedTools` khi bật | bắt (4) | `Backend_SwitchOn_…`, `CommandLine_AllowedTools_…` |
| 15 | Bỏ kiểm phiên bản ở backend | bắt (2) | `Backend_SwitchOn_VersionThreshold…` |
| 16 | Chế độ cũ luôn trả lời dặn gọn | bắt (2) | `OverHttp_…`, `LongInstructionsOption_…` |
| 17 | Chế độ cũ dùng schema gọn | bắt (3) | `ToolListSnapshotTests`, `ThreeBudgets_…`, `OverHttp_…` |
| 18 | Lưu cài đặt luôn ghi `onDemandTools` | bắt (3) | `Preferences_OnDemandToggle_…`, `SettingsTests` |
| 19 | Bật công tắc mà vẫn dùng file cấu hình cũ | bắt (6) | `Backend_ToggleChangedBetweenTurns…`, `…VersionThreshold…` |
| 20 | Chuẩn hoá mọi mảng ≥ 2 phần tử (không kiểm kiểu số) | bắt (3) | `PointSchema_…`, `BadPoints_…` |
| 21 | `PointForms` bỏ kiểm NaN / vô cực | **không bắt, mã tương đương:** `JsonValue.AsDouble` luôn trả null cho số tràn / vô cực nên không có đường nào tới nhánh đó | không cần |
| 22 | Mặc định công tắc `ChatPreferences` thành bật | bắt (14) | `PreferencesFile_BadOrMissingToggle…`, `SettingsTests` |

**Tổng cấy 22, bắt 21** (1 lỗi cấy không bắt được lúc đầu và đã thêm test cho bắt; 1 lỗi cấy tương đương, không thể phân biệt bằng hành vi). `git status` sạch sau mỗi lỗi.

## Lỗi tìm thấy

| Mức | Điều | Xử lý |
| --- | --- | --- |
| Nhẹ (lỗ hổng test) | Không test nào chứng minh `ToolService` thật sự đưa lệnh dạng object khi Claude gửi mảng; bỏ bước đó vẫn xanh vì `Args.PointMm` đọc được cả hai dạng | Thêm test `ToolService_HandsTheToolTheObjectForm_…` (đã bắt lỗi cấy số 1) |
| Nhẹ (còn lại, không sửa) | `McpClientConfigFile.Write`: nếu ghi file thứ hai (`-ondemand.json`) thất bại thì xoá file thứ nhất và ném lỗi, nên `McpHost.Start` báo MCP không chạy **cả khi công tắc tắt**. Điều kiện hiếm (cùng thư mục với file thứ nhất vừa ghi được), nhưng file thứ hai chỉ là tính năng thử nghiệm. Đề xuất cho luồng làm tiếp: bắt lỗi ghi file thứ hai, để `OnDemandPath = null` (backend đã tự rơi về nạp hết kèm dòng báo). Không sửa vì khó dựng lỗi ghi có kiểm soát trong test và là đổi hành vi ngoài phạm vi sửa tối thiểu | Ghi nhận |
| Nhẹ (ghi chú) | Dòng báo "cần Claude Code từ bản 2.1.285" chỉ hiện một lần mỗi phiên làm việc của backend (kể cả khi khách tắt rồi bật lại công tắc) | Hành vi chủ ý, ghi nhận |

Không có lỗi nặng hay vừa. Không đổi mã nguồn (`src/`), không đổi con số khách gặp.

## Phần chưa kiểm được

- **Chưa chạy trên Revit thật** và **chưa thử Claude Code thật** (cloud cấm `claude -p`): chưa biết `--tools ToolSearch` có hợp lệ với `-p` + `dontAsk` không, Claude có tìm đúng lệnh
  bằng ToolSearch không, `_meta["anthropic/alwaysLoad"]` có tác dụng đúng như tài liệu không, và mức giảm hạn mức thật. Đã soát `claude --version` / `--help`: không chạy gì khác.
- Giao diện công tắc (Cài đặt › Thử nghiệm) chỉ kiểm bằng view model và ảnh giao diện CI (68 ảnh); mắt người chưa xem.
- Test chạy thật chỉ trên net10.0 ở cloud; net48 và net8.0 chạy thật ở CI Windows (đạt 3 267 mỗi nền ở lượt chạy lại).

## Checklist thử tay (`docs/checklist-lv1.md`, mục "Bước 0")

Đã soát, bước 0.1 đến 0.4 đủ cho các việc cơ bản. Thêm bốn mục cho cậu tự thử (ghi rõ "Bước test LV1-0 thêm"): (1) an toàn khi bật: nhờ Claude đọc file / chạy lệnh máy phải bị từ chối;
(2) đổi công tắc giữa một cuộc trò chuyện, không mở trò chuyện mới; (3) gõ toạ độ cả hai kiểu `[x, y]` và `x=…, y=…`; (4) hai Revit cùng lúc và hai file trong `%LocalAppData%\AIchatREVIT\mcp\`.

## Tệp thêm / sửa

- `tests/AIchatREVIT.Tests/Tools/Lv1/Lv10NenTestTests.cs` (mới, 74 test).
- `docs/checklist-lv1.md` (thêm bốn mục thử tay).
- `docs/ban-giao/lv1-0-test.md` (file này).

## Thời gian
Khoảng 2 giờ; tốn nhất: ba lần build / chạy lọc cho 22 lần cấy lỗi và chờ CI Windows (khoảng 17 phút mỗi lượt, hai lượt). Không đo được số token chính xác.
