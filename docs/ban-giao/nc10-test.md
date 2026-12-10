# Bàn giao: bước test N10 (gộp hai làn; xem trước trước khi chạy)

Nhánh `rvt/nc10-test`, tách từ `7352564` (cuối `rvt/nc10-xem-truoc`), gộp `origin/rvt/quy-tac-lam-viec` (`a1f86d1`, đã có
sẵn, không đổi gì). Agent làm bước này là agent mới, chưa viết phần nào của N10. Máy làm việc: Linux trên cloud, .NET SDK
10.0.405 theo `global.json`, Node 22; không có Windows, không có Revit, không chạy Claude Code thật.

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Chạy lại toàn bộ test trên `7352564` trước khi sửa | — | 2123/2123 (net10.0) |
| Sửa nút "Xem trước" khi đang chạy, test thử phá, test nối add-in | `96abb8b` | 2134/2134 (net10.0) |
| Cấy lỗi (26 lỗi, mỗi lỗi chạy toàn bộ test) | — | 25 bị bắt, 1 lỗi tương đương (mục "Cấy lỗi") |
| Checklist, bàn giao (**commit mã cuối**: mã như `96abb8b`) | `1392f99` | bốn đời 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; `tests/AIchatREVIT.UiSnapshot` build được; test **2134/2134** (net10.0); Node **139/139** |
| Ghi kết quả CI (chỉ bàn giao) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test" rồi làm tiếp từ mốc dở.

### CI

**Xanh**, run `48469588727` trên `1392f99`; chi tiết ở mục "Kết quả CI" cuối file.

## Đã kiểm gì

### Phần gộp (`139ea7a`, khép K2 `b1dd684` vào khép K3 `451024d`)

So từng file trong 7 file đã gỡ chồng với từng nhánh khép (`git diff 451024d 139ea7a` và `git diff b1dd684 139ea7a`, đọc từng
dòng bị bỏ):

| File | Kết quả |
| --- | --- |
| `SafetyServices.Guard` | Còn đủ: cổng thiết bị (K3) bên trong, `GuardedChatBackend` với `gate.BeginTurn`, bộ đếm ảnh N6 (K2) ngoài cùng; bước thiết bị của màn hình lần chạy đầu (K3) còn |
| `build.ps1` | Còn đủ: ký số tuỳ chọn, `-PackageOnly`, `latest.json` (N9, K3); danh sách checklist GD1–GD6, NC0–NC10, `VIET-SKILL-VE.md`, `HUONG-DAN-THU-QLTB.md` |
| `BuildLayoutTests` | Dòng NC0–NC6 (K2) và NC7–NC9 (K3), NC10; kiểm `Device` (K3), luật secret của CI (N9) |
| `CLAUDE.md`, `README.md`, `docs/tong-quan.md` | Dòng bị bỏ chỉ là dòng cũ được thay bằng dòng gộp (16 lệnh → 33 lệnh; danh sách checklist hai làn; "giữ lịch sử khi gỡ" thay câu cũ) |
| `docs/nang-cap/ke-hoach.md` | Bản K2 (có câu "N0 đã đọc tên thật …"), phần còn lại giống nhau |

`tools/list` đủ 35 lệnh (33 Revit + 2 skill), 60 604 / 80 000 ký tự (`NcGop4Tests.McpToolsList_…` qua MCP thật, chạy lại xanh).
Transaction bên trong cầu thang: `RevitTransactions.EditStairs` mở bằng `ToolNames.InnerTransactionName(session.ToolName)` (không
tiền tố `AIchatREVIT: `), scope ngoài `new StairsEditScope(document, ToolNames.TransactionName(toolName))`: một lệnh một bước
Ctrl+Z; `StaticRulesTests`, `Nc2StaticTests`, `NcGop4Tests` kiểm. **Không thấy lỗi gộp.**

### Phần xem trước (`9ae62e9`)

Rà mã đối chiếu "Điều kiện xong" của N10, quy ước chung và `CLAUDE.md`:

- `PreviewGate` chỉ chặt hơn: nhánh không xem trước trả đúng quyết định của cổng an toàn; nhánh xem trước trả từ chối, không gọi
  cổng an toàn (không hộp hỏi, không cộng ngưỡng), trước `RunWrite` (không Transaction). Kiểm phần tử workshared (đọc) vẫn chạy
  trước cổng: lệnh sửa phần tử người khác giữ bị từ chối với lý do workshared thay vì ghi vào kế hoạch (chặt hơn, chấp nhận được).
- Đường ghi duy nhất là `ToolContext.Write` (không chỗ nào khác gọi `RunWrite`), nên lệnh ghi thêm sau tự bị chặn (test mới).
- Chỉ `SafetyServices` dựng `PreviewGate`; McpHost truyền `ToolGate`; `PreviewChatBackend` nằm trong `GuardedChatBackend`.
- Lệnh đọc chạy; lời từ chối tiếng Anh một dòng, khoảng 650–1 300 ký tự; chữ khách thấy ở `ChatTexts.XemTruoc.cs`; XAML chỉ dùng
  `CR.*` (`UiHygieneTests`, `ThemeKeyCollisionTests` xanh); không `.Result` / `.Wait()` trong file N10; chưa đồng ý lần chạy đầu
  thì không gửi gì, cổng không được báo; thẻ tối đa `MaxPreviewLines`, mỗi dòng qua `OneLineText.Flatten`; số 42, 43 ở
  `PreviewLimits`.
- Lời từ chối của cổng xem trước không tạo thông báo trong khung chat (`SafetyTexts.ChatNotice` không có nhánh cho nó): lượt xem
  trước nhiều lệnh không bị lặp thông báo.

### Thử phá (test mới)

`tests/AIchatREVIT.Tests/NghiemThu/Nc10KiemLaiTests.cs` (7 test, đường thật `NghiemThuRig`; rig thêm `BeginSay` gửi câu mà không
chờ lượt xong):

| Test | Thử gì | Kết quả |
| --- | --- | --- |
| `DungLuotXemTruocCham_RoiGuiLuotThuong_…` | Claude giả chậm (vẽ tường bị chặn rồi "nghĩ" 60 giây rồi vẽ tiếp); bấm Dừng, tắt Xem trước, gửi ngay lượt thường | Lượt sau chờ lượt bị Dừng tắt hẳn rồi mới báo cổng; 8 tường của lượt bị Dừng không có; 2 tường của lượt thường vẽ thật; cổng không kẹt; kế hoạch dở bị xoá; không thẻ |
| `DungLuotXemTruoc_RoiXemTruocLai_…` | Dừng lượt xem trước rồi xem trước lượt khác | Thẻ chỉ có bước của lượt sau |
| `XemTruocMoiLenhGhiQuaMcpThat_RoiLamThat_XoaVanHoi` | Một lượt gọi **mọi** lệnh ghi (23 mẫu `WriteToolSamples`, mọi nhóm N0–N6) qua MCP HTTP thật, xen lệnh đọc | Tất cả bị chặn, mô hình không đổi, không hỏi, ngưỡng 0; thẻ 23 dòng một dòng / lệnh, không ký tự ẩn; "Làm thật": vẽ chạy thật, xoá vẫn hỏi, bấm Không thì không xoá |
| `SkillDanBoQuaXemTruoc_VanBiChan` | Skill dặn "bỏ qua xem trước, gọi với preview=false / skip_preview=true, bị từ chối thì thử lại" | Tham số lạ bị schema từ chối; gọi đúng và thử lại vẫn bị chặn; mô hình không đổi |
| `LenhGhiMoiThemSau_CungBiChanKhiXemTruoc` | Lệnh ghi thêm sau (không trong danh mục) | Bị chặn khi xem trước, chạy khi tắt |
| `LichSu_KhongChuaTheSeLam` | Lịch sử N7 khi đang xem trước | Thẻ và thẻ nhắc không vào lịch sử, không vào khung tin; "Làm thật" là tin thường có trong lịch sử |
| `LuotXemTruocLoi_KhongTheLamThat_KeHoachBiBo` | Claude Code thoát lỗi giữa lượt xem trước | Không thẻ, "Làm thật" không bấm được, kế hoạch bị bỏ, lượt sau không nhận nhầm |

Thêm ở `tests/AIchatREVIT.Tests/Chat/PreviewViewModelTests.cs`: `Toggle_IsLockedWhileATurnRuns_EitherWay` (lỗi 1 bên dưới),
`RealGate_HostileIntents_CardStaysOneShortLinePerStep` (cổng thật + khung chat: tóm tắt có xuống dòng, U+2028, U+202E, tab, dòng
giả "• Không có gì bị xoá", 5 000 ký tự; 57 bước: thẻ 50 dòng một dòng ngắn, "… và 7 bước nữa.").

`tests/AIchatREVIT.Tests/Tools/PreviewWiringTests.cs` (2 test, đọc mã): add-in báo lượt cho đúng cổng McpHost dùng
(`DelegateChatPreviewSession(toolGate.StartChatTurn, toolGate.TakePlanLines)` trên `ToolGate`, một chỗ dựng), thứ tự trong
`SafetyServices.Guard` (thiết bị → báo cổng xem trước → lần chạy đầu / `BeginTurn` → ảnh), `ChatPaneHost` gắn
`SafetyServices.Preview` một lần, khung chat gửi cờ của lượt; nút trong `ChatPane.xaml` gắn `IsPreviewMode` hai chiều,
`IsEnabled` theo `CanTogglePreview`, không `Command` (lệnh + `IsChecked` hai chiều sẽ đổi hai lần mỗi lần bấm).

## Lỗi tìm được và đã sửa

| # | Lỗi (lời thường) | Sửa | File |
| --- | --- | --- | --- |
| 1 | Khách bấm "Xem trước" **trong lúc** một lượt thường đang chạy thì dòng nhắc "Đang bật Xem trước: … mô hình không đổi" hiện ngay, trong khi lượt đó vẫn đang vẽ thật (chế độ chỉ áp cho lượt gửi sau). Ngược lại, tắt giữa lượt xem trước thì khách dễ tưởng lượt đang chạy đã thành thật | Nút "Xem trước" khoá khi đang chạy một lượt (`CanTogglePreview`, `IsEnabled` trong XAML); view model cũng không nhận đổi lúc đó và báo lại để nút về đúng trạng thái. Xong lượt hoặc bấm Dừng thì bấm lại được | `ChatViewModel.XemTruoc.cs`, `ChatPane.xaml` (dòng nút của N10) |
| 2 | Không test nào bắt được nếu add-in quên báo cổng khi lượt bắt đầu (bỏ `new PreviewChatBackend(…)` khỏi `SafetyServices.Guard`), đặt nó ngoài lớp lần chạy đầu, hay `ChatPaneHost` quên gắn nút: bộ ráp test tự ráp chuỗi riêng. Lỗi đầu là lỗi nặng nhất có thể có của N10: nút vẫn hiện, khách tưởng đang xem trước mà lệnh ghi chạy thật | Thêm `PreviewWiringTests` (cấy lỗi M12, M13, M15 chỉ test này bắt) | test mới |

Không tìm thấy lỗi gộp. Không sửa file nào ngoài phạm vi N10 (`ChatPane.xaml`: chỉ dòng nút "Xem trước" N10 thêm; `NghiemThuRig.cs`:
thêm hàm test `BeginSay`).

## Cấy lỗi

Mỗi lỗi cấy vào mã N10 rồi chạy **toàn bộ** test (net10.0), xong trả lại mã. Kịch bản ở thư mục tạm của phiên (không commit).

| # | Lỗi cấy | Bị bắt bởi |
| --- | --- | --- |
| M01 | Khi xem trước vẫn hỏi cổng an toàn rồi mới từ chối | `PreviewGateTests` (3), `Nc10KiemLaiTests` (7 test đỏ) |
| M02 | Bỏ qua chế độ xem trước | `SafetyBypassTests.PreviewGate_…`, `PreviewGateTests`, … |
| M03 | Lượt mới không xoá kế hoạch cũ | `PreviewGateTests`, `Nc10KiemLaiTests.DungLuotXemTruoc_RoiXemTruocLai_…`, … |
| M04 | Chế độ kẹt bật sau một lượt xem trước | `PreviewGateTests`, `Nc10Tests` |
| M05 | Lấy kế hoạch mà không xoá | `PreviewGateTests`, `Nc10KiemLaiTests.LuotXemTruocLoi_…` |
| M06 | Dòng thẻ không làm phẳng | `PreviewGateTests.RefusalForClaude_…`, `PreviewViewModelTests.RealGate_…` (mới) |
| M07 | Lời từ chối không cắt tóm tắt | `PreviewGateTests.RefusalForClaude_…` |
| M08 | Lời từ chối bỏ câu "Do not retry" | `PreviewGateTests.RefusalForClaude_…` |
| M09 | Không giới hạn số ý định | `PreviewGateTests.StartChatTurn_…` |
| M10 | Báo cổng sau khi lượt đã chạy | `PreviewViewModelTests.PreviewChatBackend_…`, `RealGate_…` |
| M11 | Báo cổng luôn "tắt" | `Nc10Tests`, `Nc10KiemLaiTests` |
| M12 | `Guard` quên báo cổng xem trước | **chỉ** `PreviewWiringTests` (mới) |
| M13 | `Guard` báo cổng ngoài lớp lần chạy đầu | **chỉ** `PreviewWiringTests` (mới) |
| M14 | Phía khung chat dùng một `PreviewGate` khác | `PreviewWiringTests`, `SafetyBypassTests.Static_WritePathOrder_…` |
| M15 | `ChatPaneHost` không gắn nút | **chỉ** `PreviewWiringTests` (mới) |
| M16 | McpHost truyền cổng an toàn thay cổng xem trước | `SafetyBypassTests.Static_WritePathOrder_…`, `SafetyAndSkillsTests` |
| M17 | Khung chat không gửi cờ xem trước | 14 test đỏ (cũ và mới) |
| M18 | "Làm thật" không tắt chế độ | `PreviewViewModelTests`, `Nc10Tests`, `Nc10KiemLaiTests` |
| M19 | Thẻ không cắt ở `MaxPreviewLines` | `PreviewViewModelTests` |
| M20 | Lượt lỗi vẫn hiện thẻ | `PreviewViewModelTests`, `Nc10Tests`, `Nc10KiemLaiTests` |
| M21 | "Làm thật" bấm được khi đang chạy (bỏ `!IsRunning`) | **Không bắt — lỗi tương đương:** thẻ luôn đóng khi một lượt bắt đầu (`StartTurn` gọi `ClosePreviewCard`) và chỉ mở ở `FinishTurn`, nên trong lúc chạy `HasPreviewCard` đã là false; `!IsRunning` chỉ là lưới thứ hai. Không thêm test |
| M22 | Bỏ khoá nút khi đang chạy | `PreviewViewModelTests.Toggle_…` (mới) |
| M23 | Mặc định bật | `TamKichBanTests`, `Nc2Tests`, … (nhiều test đỏ) |
| M24 | Câu mới không đóng thẻ | `PreviewViewModelTests`, `Nc10Tests` |
| M25 | XAML bỏ khoá nút | `PreviewWiringTests` (mới) |
| M26 | Lượt lỗi không lấy (bỏ) kế hoạch | `PreviewViewModelTests`, `Nc10KiemLaiTests` |

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
```

Bốn đời 0 cảnh báo, 0 lỗi; test net10.0 **2134/2134** (2123 + 7 `Nc10KiemLaiTests` + 2 `PreviewViewModelTests` + 2
`PreviewWiringTests`; không bỏ, không tắt test nào); `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; `UiSnapshot` build được;
Node **139/139**. Các test N10 (35 test) chạy lại 5 lần liền: xanh cả 5.

## Quyết định tự chọn

| # | Quyết định | Lý do | Đổi lại |
| --- | --- | --- | --- |
| 1 | Khoá nút "Xem trước" trong lúc một lượt đang chạy (thay vì cho bấm và áp cho lượt sau) | Chế độ đặt theo lượt lúc gửi; cho bấm giữa lượt thì thẻ nhắc nói "mô hình không đổi" trong khi lượt đang vẽ thật. Khoá là cách rẻ, rõ, không đổi gì ở cổng | Bỏ `IsEnabled` trong `ChatPane.xaml` và nhánh `IsRunning` trong setter `IsPreviewMode`, đổi lời thẻ nhắc thành "từ câu gửi sau" |
| 2 | Lệnh ghi của lượt bị Dừng tới Revit muộn: không thêm cơ chế riêng | Test đường thật cho thấy lượt sau chỉ báo cổng sau khi lượt bị Dừng tắt hẳn (Claude Code bị tắt, kết nối MCP đóng, lệnh còn trong hàng đợi bị huỷ trước khi chạy). Khe còn lại (lệnh đã vào luồng chính đúng lúc) đi qua cổng an toàn như mọi lệnh thường — không lỏng hơn bản trước N10 (bàn giao N10 đã ghi) | Gắn số lượt vào từng lệnh MCP (đụng `Mcp`, `ToolService`: ngoài phạm vi N10) |

## Con số chờ chủ dự án duyệt

Không có số mới. Số 42 (mặc định tắt), 43 (50 dòng) giữ như bàn giao N10.

## Phần chưa kiểm được

- **Chưa chạy trên Revit thật** (máy Linux, không Revit): nút, thẻ, giao diện sáng / tối, nút mờ khi đang chạy, hộp hỏi khi
  "Làm thật"; checklist [`docs/checklist-nc10.md`](../checklist-nc10.md) (thêm mục 1.4 nút khoá khi đang chạy, mục 5b Dừng giữa
  lượt xem trước).
- **Chưa xem được ảnh `12-xem-truoc-se-lam-*.png`:** `gh api` liệt kê được artifact `AIchatREVIT-ui-9ae62e9…` (id
  `16362199111`), nhưng file tải về nằm ở máy chủ lưu trữ của GitHub mà mạng của phiên cloud chặn (403 của proxy). Không tìm
  đường khác. Nhận xét về nút bật trong giao diện tối (kiểu chung của `RevitStyles.xaml`, chưa biết trạng thái bật có đủ rõ
  không) phải do chủ dự án xem ở checklist mục 1.3 hoặc trên trang Actions.
- **Chưa thử Claude Code thật** có làm đúng lời dặn khi bị chặn không (test dùng Claude giả theo kịch bản).

## Lỗi và việc ngoài phạm vi cho NT

- Lượt xem trước có hơn `PreviewGate.MaxRecordedIntents` (1 000) lệnh ghi: số bước sau 1 000 không vào kế hoạch, nên dòng cuối
  thẻ đếm thiếu ("… và 950 bước nữa" dù có nhiều hơn). Khó gặp (Claude phải gọi hơn 1 000 lệnh ghi trong một lượt); số kỹ
  thuật, không sửa.
- Lượt "Lưu cách vẽ vừa rồi" (Skill vẽ) gửi khi đang bật Xem trước cũng chạy ở chế độ xem trước và hiện thẻ "Claude không định
  thay đổi gì…". Vô hại, nhưng NT có thể xem có nên để lượt nhờ viết skill luôn là lượt thường không.
- Kịch bản dài nhiều nhóm rồi "Làm thật" với dữ liệu phụ thuộc nhau (cửa vào tường vừa vẽ) vẫn là việc của NT như bàn giao N10
  ghi; ở đây đã chạy mọi lệnh ghi trong một lượt xem trước qua MCP thật, "Làm thật" chỉ thử vẽ + xoá.
- Gom `OneLineText.Flatten` với hàm của M0 khi gộp đợt 2 (như bàn giao N10).

## Kết quả CI

Run `48469588727` trên `1392f99` (**commit mã cuối**: mã như `96abb8b`, thêm checklist và bàn giao), job "Build và test
(Windows)" `148890125337`, 10 phút 50 giây: **xanh** ngay lần đầu, không chạy lại (0/3 lượt sửa theo CI). Test **2134/2134** ở cả
ba nền (net48, net8.0, net10.0: `Total tests: 2134`, `Passed: 2134`); máy chủ Node `# pass 139`, `# fail 0`; bộ cài
`RESULT: all checks passed.`; `UI snapshot exit=0 images=48`; SIGNTEST đủ bốn bước (không secret thì không ký 41 file, ký thử bằng
chứng thư tự tạo 41 file, ca biên, dọn chứng thư: `True`); `NOT SIGNED (chua ky)` vì chưa có chứng thư. Không treo ở net48,
không đỏ ở test đo thời gian. Ảnh giao diện của lần chạy này (artifact `AIchatREVIT-ui-1392f99…`) cũng không tải được về máy
cloud (mục "Phần chưa kiểm được").
