# Bàn giao: đợt LV1, luồng "Gộp bước" (LV1-RS): `run_steps`, hạn thẻ không tính vào hạn lệnh, đối chiếu tạo thừa theo id

Nhánh `rvt/lv1-rs-run-steps`, tách từ `origin/rvt/lv1-at-cong-test` (`f57bea4`), rồi gộp `origin/rvt/lv1-l1-z-loai-test` (`a294eed`), `origin/rvt/lv1-l3-nhin-3d-test` (`3db1fba`) và
`origin/rvt/quy-tac-lam-viec` (đã có sẵn: "Already up to date"). Soạn 11/12/2026. Đây là **nền chung cho cả luồng** (L1 + L3 + cổng an toàn trong khung chat + gộp bước).
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, Windows, WPF; cấm `claude -p`): cách Revit gộp nhóm Transaction, cầu thang trong nhóm, thời gian chạy thử và
số phần tử phụ Revit tự sinh chỉ kiểm được bằng Revit giả; cậu thử theo `docs/checklist-lv1.md` phần RS.

## 1. Gỡ xung đột khi gộp nền (ghi để luồng sau biết)

- **Gộp `lv1-l1-z-loai-test`**: xung đột chỉ ở `CLAUDE.md`, `README.md`, `docs/checklist-lv1.md` (hai bên cùng thêm đoạn mới vào cùng chỗ): **giữ cả hai đoạn** (đoạn cổng an toàn trước, đoạn L1 sau).
  Mã tự gộp không xung đột (`ToolContext.cs`, `RevitTransactions.cs` đã gộp sạch).
- **Gộp `lv1-l3-nhin-3d-test`**: xung đột ở:
  - `src/AIchatREVIT.Tools.Core/ToolGroups.cs`: **giữ cả hai nhóm**, thứ tự `// lv1-l1:` (`TypeMaterialTools.Group`) rồi `// lv1-l3:` (`Lv1L3Tools.Group`), thêm `// lv1-rs:` (`RunStepsTools.Group`) cuối.
  - **Hai bộ đếm lệnh song song**: L1 viết `tests/.../Tools/Lv1/LvCounts.cs` (đếm theo tên nhóm `lv<số>-…`), L3 viết `Lv1Registry.cs` (đếm theo tiền tố `lv1-`), cả hai dùng ở `MGopATests`, `MGopBTests`, `MtTests`,
    `NcGop4Tests`, `NcTongTests`, `Dot2Tests`, `Nc0ChoCamTests`, `Nc0KiemLaiTests`. **Giữ MỘT bản: `LvCounts`** (đã dùng ở nhiều nơi; khớp cả `lv2-…` sau này). Xoá `Lv1Registry.cs`; chuyển `Names` sang `LvCounts`
    (`LvL3TestTests` dùng); mọi chỗ xung đột lấy phía `LvCounts`; bỏ hai dòng `registered = Lv1Registry.RegisteredBeforeLv1()` / `.Where(!IsLv1)` của L3 trong `MGopATests`, `MGopBTests` (phía `LvCounts` đã tự trừ).
  - `MGopBTests`: `Assert.Equal(36, writes - lvTools)` (L1 chỉ có lệnh ghi) sai khi L3 thêm một lệnh ĐỌC (`inspect_element`): sửa thành `writes - LvCounts.Writes`.
  - `CLAUDE.md`, `README.md`, `docs/tong-quan.md`, `docs/checklist-lv1.md`: giữ cả hai đoạn (L1 rồi L3); **số lệnh trong khối "Cấu trúc"** (`CLAUDE.md`, `README.md`, `docs/tong-quan.md`) đặt theo tổng thật:
    L1 +2 (`create_type`, `create_material`) và L3 +2 (`set_view_3d` ghi, `inspect_element` đọc) trên 48 → **52 lệnh (13 đọc, 39 ghi / xuất)**; cùng bước này thêm `run_steps`: **53 lệnh (13 đọc, 40 ghi / xuất)** + 2 lệnh skill = 55 trên
    `tools/list`. `TtbTests.Docs_StateTheRealNumberOfRevitCommands` giữ các con số đó đúng. Các dòng lịch sử của từng luồng (50 lệnh…) giữ nguyên.

## 2. Đã làm

### 2.1 `run_steps` (lệnh ghi, `Groups/RunStepsTools.cs`, thư mục `RunSteps/`)
- **Tham số:** `steps` 2 đến 40 phần tử `{tool, args, as?, label?}`. `tool` thuộc danh sách MÃ quy định (`RunStepsCatalog`, cũng là `enum` trong schema); `args` là tham số của chính lệnh đó
  (`FreeObjectSchema`: object tự do, lược đồ của lệnh con kiểm sau); `as` đặt tên bước (mặc định `step1`, `step2`…); `label` hiện ở tiến độ và thẻ.
- **Danh sách lệnh được phép** (`RunStepsCatalog`): tạo mới (`create_level`, `create_grids`, `create_walls`, `create_floor`, `place_columns`, `place_door_window`, `place_family_instance`, `copy_elements`,
  `create_curtain_walls`, `create_extrusion_roof`, `place_hosted_families`, `create_openings`, `create_roof`, `create_room_separation_lines`, `create_rooms`, ba lệnh cầu thang, `create_beams`, `create_material`, `create_type`);
  sửa (`set_parameter`, `set_parameters_by_filter`, `move_elements`, `rotate_elements`, `change_types`); xoá (`delete_elements`). **Không có:** lệnh đọc, xuất, view / sheet / bảng / kích thước / tag, `load_family`,
  `mirror_elements` (có thể sao chép), và chính `run_steps` (không lồng). Test `TheAllowedList_IsFixedInCode_…` giữ: mọi tên có thật, đều là lệnh ghi, chỉ `delete_elements` là lệnh phá.
- **Tham chiếu bước trước:** chuỗi ĐÚNG MỘT GIÁ TRỊ `"$tên.ids[0]"` (id đầu tiên bước đó tạo), `"$tên.ids"` (cả mảng), `"$tên.result.khoá[số]…"` (trường của kết quả đầy đủ; tối đa 6 đoạn, chỉ số ≤ 9999);
  `"$$…"` là chữ "$…". **Không biểu thức, phép tính, hàm hay mã**; chuỗi khác (kể cả `"1+1"`, `"$(…)"`) đi nguyên văn tới lệnh. Chỉ tham chiếu tới bước tạo mới đứng trước (kiểm trước khi làm gì); tham chiếu hỏng thì báo trước
  khi chạy; tham chiếu không có giá trị (vd `ids[9]` mà bước chỉ tạo 4) báo "Step N … produced only 4 element id(s)". `ids` của một bước = mọi thuộc tính tên `id` và mảng `ids` số nguyên trong kết quả của lệnh, theo thứ tự.
- **Cách chạy** (`RunStepsRunner`), trên luồng chính:
  1. **Xem trước (N10) đang bật:** không chạy gì; mỗi bước một dòng "Sẽ làm" (`WriteIntent.StepLines`, `PreviewTexts.PlanLines` hiện mỗi bước một dòng); cổng Xem trước từ chối như mọi lệnh ghi.
  2. **Chạy thử:** các bước TẠO MỚI chạy trong một nhóm Transaction tạm LUÔN hoàn tác (`WriteScope.GroupTemporary`; chỉ `ToolContext.RunGroupTemporary` gọi được, chỉ `run_steps`), qua cổng chỉ-ghi-lại
     (`RunStepsGate.Recording`). Đo bằng id số phần tử MỚI mỗi bước thật sự tạo; kế hoạch lấy `max(số lệnh tự khai, số đo)`. Bước sửa / xoá không chạy ở đây. Lỗi (tham số sai, Revit từ chối) báo ngay, **trước khi hỏi khách**.
     Quá trần cứng 300 thì dừng đếm sớm; cổng từ chối không hỏi.
  3. **Duyệt:** phần tạo mới của cả nhóm thành MỘT `CreationPlan` (`WriteIntent.ForCreationPlan`, `WriteScope.Group`) qua `ToolContext.Write`: ≤ 50 và cộng dồn trong lượt chưa quá thì không hỏi (cộng vào bộ đếm lượt);
     quá thì MỘT thẻ danh sách ("72 tường"), đồng ý xong không bị hỏi lại ngưỡng 50; Không thì từ chối, mô hình không đổi.
  4. **Chạy thật** trong MỘT `TransactionGroup` tên `AIchatREVIT: run_steps` rồi `Assimilate` (một bước Ctrl+Z). Mỗi bước là một `ToolContext` riêng (nên mỗi bước ghi đúng một lần, qua `ToolContext.Write` của chính lệnh đó),
     cổng là `RunStepsGate.Running`: **bước sửa, bước xoá và mọi ý định phá của bất kỳ bước nào đi nguyên cổng thật** (xoá luôn hỏi, quá ngưỡng thì hỏi, cộng dồn trong lượt) y như gọi riêng; **bước tạo mới chỉ trừ vào kế hoạch
     đã duyệt** (nhiều hơn thì từ chối), phần sửa cái có sẵn của bước tạo mới (nếu có) đi cổng thật. Bước sửa mà tạo ra phần tử mới (đo theo id) thì cả nhóm hoàn tác. Cuối cùng `ToolContext.Write` đối chiếu số phần tử MỚI
     (theo id) của cả nhóm với kế hoạch (`PlanOvershootAllowed` = 0): nhiều hơn thì cả nhóm hoàn tác.
  5. Bước nào ném lỗi / khách bấm Không / khách bấm Dừng thì `RollBack` cả nhóm (`RevitTransactions.RunGroup`); lỗi nêu **"Step N (lệnh): …"** và nói cả nhóm đã hoàn tác.
- **Transaction trong nhóm:** mỗi bước mở Transaction tên bên trong `ToolNames.InnerTransactionName` (như cầu thang), không mang tiền tố "AIchatREVIT: ", để khung chat (`PromptModelTracker`) đếm đúng MỘT bước Ctrl+Z cho cả nhóm.
  `RevitTransactions` chỉ còn một chỗ `new TransactionGroup` (`NewGroup`, dùng cho nhóm cầu thang nhiều tầng và nhóm `run_steps`). Cầu thang trong `run_steps`: chế độ sửa cầu thang mở BÊN TRONG nhóm, không mở nhóm con
  (`BeginStairsGroup` bỏ qua khi `_runGroup` đang mở); **Revit có cho `StairsEditScope` chạy trong nhóm đang mở hay không là điều chưa kiểm được** (xem mục 6).
- **Tiến độ và Dừng:** `IToolProgressDetail` (đơn vị "steps", nhãn bước): khung chat hiện "Đang chạy bước k/n: nhãn" (cả lượt chạy thử: "kiểm tra trước: nhãn"); Dừng kiểm trước mỗi bước và trong vòng lặp phần tử của bước, ném
  `ToolCancelledException` ("after k of n steps") và hoàn tác cả nhóm.
- **Kết quả gửi Claude:** mỗi bước `{step, as, tool, label?, <các trường vô hướng của kết quả>, <mảng>_count, ids (tối đa 50, kèm ids_total), warnings_count}`; cảnh báo Revit của mọi bước gom MỘT danh sách có trần cho cả lệnh
  (`DrawTools.Result`); câu hoàn tác nói "One Ctrl+Z … transaction AIchatREVIT: run_steps".
- `run_steps` đã là lệnh lõi nạp sẵn (`OnDemandTools.CoreToolNames` dùng `RunStepsTools.RunSteps`) và có trong lời dặn liệt kê lệnh (`OnDemandTools.Instructions`).

### 2.2 Việc giao thêm từ test LV1-AT
- **(b) Thời gian khách đọc thẻ KHÔNG tính vào hạn chờ lệnh.** `CallWaitClock` (đồng hồ của MỘT lệnh trên luồng chính): `MainThreadDispatcher` tạo đồng hồ lúc bắt đầu chạy việc, `ApprovalBroker.Ask` dừng nó (kể cả lúc xếp
  hàng sau thẻ khác); hết hạn thì dispatcher tính lại hạn còn lại theo đồng hồ (`finish − thời gian chạy không kể thời gian dừng`). Phần dừng chỉ được trừ tới **`ToolLimits.ApprovalPauseBudget` = ba thẻ (630 giây)**; đọc
  quá mức đó thì phần dư tính vào hạn như thường, nên tổng thời gian tường của một lệnh vẫn bị chặn. Lệnh chưa từng chờ khách: không đổi gì so với trước (một lần chờ `FinishTimeout`). Hai thẻ liền nhau (xoá rồi kế hoạch,
  tối đa 420 giây) không còn làm Claude nhận "chưa rõ kết quả". **`ToolLimits.ClaudeToolTimeout` vẫn suy ra từ các hằng số**, nay là thuộc tính: `BusyTimeout + max(FinishTimeout, RunStepsTimeout) + ApprovalPauseBudget + ClaudeTimeoutMargin`
  = 60 + 480 + 630 + 30 = **1200 giây (20 phút)**. Giữ hai cơ chế của test AT (nút thẻ cũ không trả lời thẻ mới; câu hỏi vào lại khi đang chờ `DispatcherFrame` bị từ chối ngay): không đụng tới.
- **(c) Đối chiếu "tạo thừa so với kế hoạch" theo id.** `IRevitBackend.CountModelElements()` thay bằng `ModelElementIds()` (tập id phần tử mô hình; Revit thật: `RevitBackend.Lv1At.cs`); `ToolContext.Write` lấy tập id trước / sau và
  đếm phần tử MỚI (có sau mà trước không có). Lệnh vừa xoá N vừa tạo thừa N so với kế hoạch giờ bị bắt (test `PlanOvershoot_CountsNewElementsById_…`). Bộ liệt kê trả null thì lệnh chạy theo kế hoạch đã khai như trước.

### 2.3 Hạn chạy dài của `run_steps` khớp với Claude Code (mục 3 của tin giao việc)
Tài liệu Claude Code (`curl https://code.claude.com/docs/en/mcp`, đọc 11/12/2026): trường `timeout` (mili giây, ≥ 1000) trong cấu hình MỘT máy chủ MCP "caps the whole call, even while the server reports progress, and
overrides `MCP_TOOL_TIMEOUT`"; không đặt thì khoảng 28 giờ; hạn "không có tin" của cuộc gọi HTTP mặc định 5 phút và "If you set a longer `timeout` on a server, its calls can stay idle that long". Add-in đã ghi `timeout` này vào file
cấu hình MCP mỗi phiên (`McpClientConfigFile.Write(…, ToolLimits.ClaudeToolTimeout)`), nên **không cần `MCP_TOOL_TIMEOUT`**; chỉ cần `ClaudeToolTimeout` ≥ thời gian dài nhất của một lệnh (đã suy ra từ hằng số, test
`TheClaudeCodeWait_IsDerivedFromTheConstants_…`). **Chưa xác minh** bằng Claude Code thật (cấm `claude -p`): lệnh chạy hơn 5 phút có thật sự không bị cắt "idle" khi `timeout` = 20 phút (theo tài liệu thì không).

## 3. Chỗ sửa ngoài `run_steps` (để luồng sau biết)
- `Backend.Lv1At.cs` (`ModelElementIds`), `ToolContext.cs` (đối chiếu theo id, `RunGroupTemporary`, `LastWriteWarnings`), `Safety.cs` (`WriteIntent.StepLines`), `SafetyPreview.cs` (mỗi bước một dòng), `ToolProgress.cs`
  (`IToolProgressDetail`, nhãn, đơn vị), `ToolErrors.CancelledByUser` (thêm đơn vị), `MainThreadDispatcher.cs` + `CallWaitClock.cs` + `ApprovalBroker.cs` + `ToolService.cs` (hạn), `ToolLimits.cs` (`ClaudeToolTimeout`),
  `OnDemandTools.cs`, `RevitTransactions.cs` (`RunGroup`, `StepTransactionName`, `NewGroup`), `RevitBackend.Lv1At.cs`; khung chat: `ToolProgressSnapshot` thêm nhãn / đếm bước, `ChatTexts.ToolProgressSteps`, `ChatViewModel`.
- `WriteScope` thêm `Group`, `GroupTemporary` (giá trị cũ giữ nguyên số).

## 4. Test và build
- Build add-in bốn đời (`-p:RevitVersion=2024 … 2027`): **0 lỗi, 0 cảnh báo**.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, cloud): **3697 đạt**, 0 lỗi (nền trước khi thêm: 3630). Biên dịch `-p:AllTestFrameworks=true` (net48, net8.0, net10.0): 0 lỗi.
- Test mới (`tests/AIchatREVIT.Tests/Tools/Lv1Rs/`, `NghiemThu/Lv1RsTests.cs`, `FakeRevit.Lv1Rs.cs`):
  - `RunStepsTests` (45): nhà một tầng 6 bước một lệnh = **một bước Ctrl+Z** (`UndoSteps == 1`, `Committed == [AIchatREVIT: run_steps]`, Ctrl+Z đưa mô hình về như trước), tham chiếu id (cửa nằm đúng trên tường), bước 4 lỗi ở lượt chạy
    thử (báo trước khi hỏi) và chỉ ở lượt thật (hoàn tác cả ba Transaction đã commit trong nhóm), `Assimilate` thất bại, bước xoá hỏi như riêng (từ chối thì cả nhà hoàn tác, đồng ý thì một Ctrl+Z), thẻ kế hoạch một lần (72 phần tử,
    12 bước), từ chối thẻ, quá trần cứng không hỏi, kế hoạch nhỏ vẫn cộng dồn, kế hoạch khai thấp hơn thật bị hoàn tác, đo thật vượt số khai vẫn vào thẻ, đối chiếu theo id, Dừng giữa chừng / trước bước đầu, thử lách (lệnh ngoài
    danh sách ×8, lồng `run_steps`, 1 và 41 bước, tham chiếu hỏng ×7, tham chiếu bước sửa, tham chiếu id không có, tên bước, tham số lạ, chuỗi giống mã), cổng từng bước, danh sách lệnh cố định, phạm vi dùng `WriteScope.Group`, lượt chạy thử luôn hoàn tác.
  - `ApprovalPauseTests` (10): đọc thẻ không tính vào hạn; thời gian chạy vẫn tính; không dừng thì hạn như cũ; quá ngân sách thì bị cắt (đồng hồ tường bị chặn); hạn riêng cho một cuộc gọi; hai thẻ chậm liền nhau qua broker thật vẫn ra kết quả thật;
    thẻ không ai bấm không giữ lệnh mãi; `ClaudeToolTimeout` suy ra từ hằng số.
  - `RunStepsStaticTests` (4): lớp Revit thật (`RunGroup` `Assimilate` / `RollBack`, tên bên trong, một chỗ tạo nhóm), chỉ `run_steps` gọi lượt chạy thử, đúng một lời gọi ghi cho cả nhóm, cổng từng bước.
  - `Lv1RsTests` (8, đường thật: khung chat + Claude giả + MCP HTTP + cổng + thẻ): nhà một tầng 6 bước một Ctrl+Z; bước 4 lỗi rồi gọi lại; bước xoá qua thẻ (Không → cả nhà hoàn tác; Đồng ý → một Ctrl+Z); thẻ kế hoạch 72 phần tử một lần (Đồng ý / Không);
    Dừng giữa chừng; Xem trước hiện từng bước rồi "Làm thật"; thử lách qua MCP thật.
- Test cũ sửa có lý do: `StaticRulesTests` (hai chỗ: tên Transaction qua `StepTransactionName`, `NewGroup`, tên chế độ sửa cầu thang), `Nc2StaticTests`, `LvL1TestTests` (hai nơi `Assimilate`), `WriteScopeTests` (thêm hai giá trị),
  `SchemaTests` (object tự do `FreeObjectSchema` có `additionalProperties: true`; cách làm hỏng cho nó), `ToolProgressTests` (`run_steps` báo tiến độ), bốn test đếm dòng thẻ "Sẽ làm" (`PreviewGateTests`, `Dot2Tests`, `MtTests`,
  `Nc10KiemLaiTests`: mỗi bước một dòng, qua `WriteToolSamples.PreviewLineCount`), `ApprovalStaticTests` / `CreationPlanGateTests` (`ModelElementIds`), `NghiemThuRig` (tham số `progress`). Không bỏ hay tắt test nào.
- **Trần chữ** (`Lv10NenTests.ThreeBudgets_…`): `tools/list` **55 lệnh** (53 Revit + 2 skill): nạp hết (công tắc tắt) **96 363 ≤ 110 000**; công tắc bật: tổng **89 097**, nạp sẵn **17 568 ≤ 24 000** (10 lệnh lõi, gồm
  `run_steps`), lời dặn **1 550 ≤ 4 096**; mô tả `run_steps` < 800 ký tự (test `SchemaTests`).

## 5. Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy | Đề xuất / lý do |
| --- | --- | --- | --- |
| Số bước một `run_steps`: 2 đến 40 | `ToolLimits.MinRunSteps`, `MaxRunSteps` | quá thì Claude nhận lỗi, chia nhỏ | 2 / 40 (kế hoạch chốt 11/12/2026) |
| Hạn chạy riêng của `run_steps`: 8 phút (gồm cả lượt chạy thử; không gồm lúc đọc thẻ) | `ToolLimits.RunStepsTimeout` | chờ lâu hơn khi dựng nhà lớn; quá hạn Claude nhận "chưa rõ kết quả" | 8 (kế hoạch chốt); thử trên Revit thật rồi chỉnh |
| Thời gian đọc thẻ không tính vào hạn: tối đa ba thẻ = 630 giây | `ToolLimits.ApprovalPauseBudget` (= 3 × `ApprovalAnswerTimeout`) | khách đọc thẻ chậm (tới 10 phút 30 giây) vẫn nhận kết quả thật | 3 thẻ: hai thẻ liền nhau (xoá + kế hoạch) và dư một |
| Hạn Claude Code chờ một lệnh: 20 phút (suy ra, không có số riêng) | `ToolLimits.ClaudeToolTimeout` | Claude Code chờ tối đa chừng đó trước khi tự bỏ | suy ra từ 60 + 480 + 630 + 30 giây |
| Nhãn bước ≤ 60 ký tự, tên bước ≤ 24, tham chiếu ≤ 6 đoạn và chỉ số ≤ 9999, giữ ≤ 5000 id mỗi bước, in lại ≤ 50 id, `args` ≤ 60 000 ký tự, ≤ 40 dòng "Sẽ làm" | `ToolLimits.Lv1Rs.cs` | nhãn và dòng "Sẽ làm" (cắt nếu dài) | số kỹ thuật |
| Trần kế hoạch 300 / ngưỡng thẻ 50 / hết giờ thẻ 210 giây (giữ nguyên của LV1-AT) | `SafetyLimits` | như bảng của `docs/ban-giao/lv1-at.md` | không đổi |

## 6. Quyết định tự chọn
1. **Lượt chạy thử hoàn tác để ĐO số phần tử, thay vì đếm theo tham số.** Lý do: bước sau tham chiếu id bước trước (không biết trước khi chạy); mỗi lệnh khai số phần tử theo cách riêng và Revit sinh thêm phần tử phụ (sàn, mái,
   cầu thang), nên chỉ đo thật mới có kế hoạch đúng để khách duyệt và để đối chiếu sau. Giá: **chạy hai lần** (hạn 8 phút gồm cả hai) và mô hình đổi tạm trước khi hỏi khách (hoàn tác trong nhóm tạm; bước sửa / xoá không chạy ở đó).
   Phương án khác: bộ đếm theo tham số cho từng lệnh (rẻ, nhưng lệch số thật và phải viết cho từng lệnh). Đổi lại được: bỏ `RunGroupTemporary` và dùng số khai.
2. **Kế hoạch lấy `max(khai, đo)` mỗi bước**, nhãn theo bảng trong mã (`RunStepsCatalog`): thẻ nói số thật, không thể thấp hơn số lệnh tự khai.
3. **Bước xoá / sửa hỏi NGAY LÚC tới bước đó (nhóm đang mở, không có Transaction nào mở)** thay vì gom hỏi trước. Lý do: xoá cần danh sách phần tử phụ thuộc đọc đúng lúc đó; hỏi trước phải chạy thử cả bước xoá (không nên). Rủi ro:
   khi thẻ mở, Revit bơm tin nhắn nên khách có thể bấm lệnh khác của Revit trong lúc nhóm đang mở (chỉ kiểm được trên Revit thật, mục RS.4, RS.7).
4. **Khách bấm Không ở một bước xoá = hoàn tác cả nhóm** (không "bỏ qua bước đó"): mô hình không bao giờ ở trạng thái nửa chừng; Claude được báo bước nào bị từ chối.
5. **Danh sách lệnh được phép giữ hẹp** (không `mirror_elements`, view, sheet, bảng, tag, kích thước, nạp family, xuất): `mirror_elements` có thể sao chép (đếm khó), phần còn lại không phải việc dựng mô hình hay có phần ngoài mô hình. Thêm
   lệnh vào danh sách là sửa một dòng (`RunStepsCatalog`) kèm test.
6. **Bước sửa không được tạo phần tử mới** (đo theo id sau bước): nếu tạo thì cả nhóm hoàn tác. Giữ bất biến "mọi phần tử mới nằm trong kế hoạch khách đã duyệt".
7. **Tham chiếu chỉ tới bước tạo mới**, cú pháp chuỗi một giá trị (không biểu thức); `ids` rút từ kết quả theo luật cố định. Gọn, kiểm chặt được, không có đường chạy mã.
8. **Tên Transaction của bước là tên bên trong** (không tiền tố) để khung chat đếm một bước Ctrl+Z; phụ thuộc Revit báo tên nhóm khi gộp (như cầu thang; chưa kiểm).
9. **Cầu thang trong nhóm không mở nhóm con** (nhóm ngoài đã gộp). Nếu Revit không cho `StairsEditScope` chạy trong nhóm đang mở thì lệnh cầu thang báo lỗi, cả nhóm hoàn tác, Claude được dặn gọi cầu thang riêng; xem checklist RS.7.
10. **Ngân sách đọc thẻ = ba thẻ** (số, không phải đếm thẻ): đơn giản, suy ra được `ClaudeToolTimeout`, và không cần biết lệnh sẽ hỏi bao nhiêu thẻ.
11. **`CountModelElements` thay bằng `ModelElementIds`** (tập id) thay vì thêm hàm thứ hai: một đường đối chiếu duy nhất; chi phí bộ nhớ vài chục nghìn số nguyên mỗi lần ghi có kế hoạch.
12. **Xem trước không chạy thử** (không đổi mô hình dù chỉ tạm thời): thẻ "Sẽ làm" chỉ có tên bước và nhãn, không có số phần tử.

## 7. Phần chưa kiểm được (chưa chạy trên Revit thật)
- `TransactionGroup` lồng Transaction: `Assimilate` có gộp đúng một mục Undo mang tên nhóm không; sự kiện `DocumentChanged` có báo tên nhóm (để khung chat đếm 1 bước) không.
- `StairsEditScope` bên trong nhóm đang mở (`create_stairs`, `create_spiral_stairs`, `create_sketched_stairs` làm bước).
- Thời gian thật của lượt chạy thử (nhà 6 bước, nhà ~20 bước) so với hạn 8 phút; chạy thử có làm Revit "nhấp nháy" hay chậm bất thường không.
- Số phần tử phụ Revit tự sinh (sàn, mái, cầu thang, tường kính) so với số đo ở lượt chạy thử: có lệnh bị hoàn tác oan ("approved plan listed only N") không (`SafetyLimits.PlanOvershootAllowed`).
- Revit bơm tin nhắn khi thẻ mở và nhóm đang mở (RS.4); thẻ đọc lâu (RS.7).
- Claude Code thật: lệnh dài hơn 5 phút không bị cắt "idle" khi `timeout` = 20 phút; `run_steps` trong chế độ nạp theo nhu cầu (nạp sẵn).
- Giao diện dòng tiến độ "Đang chạy bước k/n: nhãn" (chỉ kiểm văn bản và view model; ảnh giao diện do CI Windows chụp, cảnh `17-tien-do-lenh-dai` không đổi).

## 8. Cách chạy test
`dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0); riêng luồng này: `--filter "FullyQualifiedName~Lv1Rs"`. Kiểm biên dịch đủ ba nền: thêm `-p:AllTestFrameworks=true`. Build add-in:
`dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` (rồi 2025, 2026, 2027).

## Tiến độ
- Mã: commit `5bada52` (run_steps, hạn thẻ, đối chiếu theo id); `e0d0aac` (test, bàn giao, checklist, tài liệu); `38dd982` (test hạn thẻ không đo thời gian); `b637339` (khoá danh sách câu hỏi của `FakeConfirmation`);
  nền gộp: `8465705` (L1 test), `07b89d0` (L3 test). Commit cuối của nhánh: xem `git log` (commit tài liệu cuối chỉ sửa `docs/`).
- Local (Linux, net10.0): **3697 đạt**, 0 lỗi; build add-in bốn đời 0 lỗi 0 cảnh báo; biên dịch test ba nền (`-p:AllTestFrameworks=true`) 0 lỗi; `tests/AIchatREVIT.UiSnapshot` build được.
- **CI: CHƯA XANH TRÊN COMMIT CUỐI VÌ GITHUB ACTIONS KHÔNG CHẠY ĐƯỢC NỮA (xem mục "CI"): cậu cần xem Billing của tài khoản `Tieudao-dot`.**

## CI
Ba lượt sửa theo CI đã dùng hết (cộng hai lượt chạy lại vì test chập chờn có sẵn). Từng lượt (đọc bằng `gh api`, repo `Tieudao-dot/ClaudeREVIT`):
| Run | Commit | Kết quả |
| --- | --- | --- |
| `48736027201` lần 1 | `e0d0aac` | net48 3697 / 3697, net8.0 3696 / 3697 (lỗi chập chờn có sẵn `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers`, nhận 200 thay vì 503, không liên quan thay đổi này), net10.0 3697 / 3697. Chạy lại job. |
| `48736027201` lần 2 | `e0d0aac` | Test của chính luồng này chập chờn: `ApprovalPauseTests.WaitingForTheCustomerBeyondTheBudget_…` (đo thời gian 1863 ms > 1500 ms trên máy CI bận). **Sửa (lượt 1):** viết lại các test hạn thẻ để không đo thời gian (bật cờ sau khi bên chờ trả lời), `38dd982`. |
| `48739290109` | `38dd982` | net48 và net10.0 3697 / 3697; net8.0 3696 / 3697: `CreationPlanGateTests.ConcurrentPlans_EachGetItsOwnCard` (của LV1-AT): `FakeConfirmation.Asked` là `List` không khoá, tám luồng cùng thêm làm mất một câu hỏi (7 thay vì 8). **Sửa (lượt 2):** khoá `FakeConfirmation.Confirm`, `b637339`. |
| `48740268785` lần 1 | `b637339` | net48 3697 / 3697, net8.0 3697 / 3697, net10.0 3696 / 3697: `DeviceServiceTests.TwoRevitSessions_ShareOneStateFile` (có sẵn, hai luồng ghi chung file trạng thái, 39 thay vì 40 dòng; không liên quan thay đổi này). |
| `48740268785` lần 2 và 3 (chạy lại) | `b637339` | **Không chạy được:** "The job was not started because recent account payments have failed or your spending limit needs to be increased. Please check the 'Billing & plans' section in your settings" (annotation của check-run `149835059885`; job kết thúc sau 4 giây, không có runner). |
Kết luận: trên commit mã cuối `b637339` cả ba nền đều chạy đủ 3697 test ở lần chạy đầu và chỉ một test chập chờn có sẵn đỏ (khác nhau mỗi lượt); **chưa có lượt xanh trọn vẹn** và các bước sau test (thử cài, ảnh giao diện, Node) không đọc lại được vì Actions ngừng. Việc cần cậu: mở Settings › Billing của `Tieudao-dot`
(giới hạn chi tiêu / thanh toán), rồi bấm Re-run jobs trên run `48740268785`. Hai test chập chờn có sẵn (`McpServerHardeningTests.IdleConnections_AreCut_…`, `DeviceServiceTests.TwoRevitSessions_ShareOneStateFile`) chưa được sửa gốc (ngoài phạm vi), nên một lượt đỏ oan vẫn có thể xảy ra.
