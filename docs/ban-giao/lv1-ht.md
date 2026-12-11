# Bàn giao: đợt LV1, nút Hoàn tác trong khung chat (LV1-HT)

Nhánh `rvt/lv1-ht-hoan-tac`, tách từ `origin/rvt/lv1-rs-run-steps` (`27584e3`), gộp `origin/rvt/lv1-tb-thong-bao-test` (`243c6e2`), `origin/rvt/lv1-ht-ks` (`df5b200`) và `origin/rvt/quy-tac-lam-viec`. Soạn 11/12/2026.
**Chưa chạy trên Revit thật** (cloud không có Revit, Windows, WPF): mọi thứ chạm Revit (`PostCommand(Undo / Redo)` từ add-in, số mục trên ngăn xếp hoàn tác sau lệnh gộp, sự kiện khi gộp nhóm, Redo trả đúng mã phần tử) chỉ kiểm được trên Revit thật
theo `docs/checklist-lv1.md` mục "Nút Hoàn tác trong khung chat" (HT.0 … HT.8). Vì vậy công tắc **mặc định TẮT**.

## Yêu cầu và các chốt của chủ dự án (11/12/2026)
Nút "Hoàn tác" trong khung chat lùi việc Claude vừa làm xong; thẻ xác nhận ngay trong khung chat. Các chốt: dùng Undo / Redo thật của Revit kèm sổ bước, không ổn thì lùi về dự phòng, phải có công tắc tắt; một lần bấm lùi hết cả lượt;
KHÔNG BAO GIỜ lùi phần khách tự sửa trừ khi khách tích ô; thẻ hai nút "Đồng ý" (giữ, tắt nút Hoàn tác) / "Hủy hoàn tác" (Redo, nút dùng lại được); tin gõ lúc thẻ mở không gửi Claude; lượt kế báo Claude bằng câu cố định; 20 giây mỗi bước, tối đa 60 bước.

## Đã làm
**Lõi (`src/AIchatREVIT.Chat.Core/Undo/`, không dính Revit):**
- `UndoLedger`: "sổ bước" dựng lại ngăn xếp hoàn tác của Revit theo từng tài liệu từ các sự kiện ghi / hoàn tác / làm lại (`ModelChangeKind`): mỗi mục có tên Transaction, có phải của add-in không (tiền tố `AIchatREVIT: ` hoặc Transaction
  bên trong một nhóm), lượt chat nào ghi, mã phần tử tạo mới (cắt 2000 mỗi mục, tối đa 400 mục mỗi tài liệu: số kỹ thuật). Transaction BÊN TRONG nhóm / chế độ sửa (`ToolNames.InnerTransactionPrefix`) không thành mục riêng (Revit gộp vào bước của nhóm).
  `Summarize` / `Plan(includeManual)`: số bước của lượt cuối, số bước khách tự làm nằm trên, danh sách bước từ trên xuống; có phần khách tự làm mà không tích thì KHÔNG có kế hoạch. Sổ lệch (Revit hoàn tác một mục khác loại với mục sổ nghĩ) thì xoá sổ tài liệu đó, không đoán.
- `UndoController` (view model của thanh nút + máy trạng thái `UndoPhase` Idle / Working / Confirm / Done): `RequestUndo` (chỉ nút `UndoCommand` do khách bấm), lùi từng bước qua `IUndoEnvironment` (gửi một lệnh rồi chờ sự kiện `Undone`, tối đa
  `ToolLimits.UndoStepTimeout` mỗi bước), hàng rào, thẻ, Hủy hoàn tác = Redo từng bước theo thứ tự cũ, kiểm chéo mã phần tử (`CountExistingAsync`), nhật ký lệnh `user_undo` / `user_redo` (số bước, không tham số, không tên phần tử), câu báo Claude một lần.
- `IUndoEnvironment`: phần Revit (gửi một Undo / Redo cho đúng tài liệu; đếm phần tử); test dùng `FakeRevitUndo` (Revit giả có ngăn xếp Undo / Redo giả).

**Hàng rào (đúng chốt "Undo nhầm bước không có tiền tố thì Redo ngay và dừng", tổng quát hơn):** mỗi bước Undo phải báo đúng mục sổ đã định (cùng `Seq`) và cùng loại (add-in hay khách tự làm); sai thì gửi Redo ngay một lần để trả bước vừa lùi nhầm rồi dừng; không trả lại
được thì báo rõ ("bấm Ctrl+Y ngay"). Bước Redo chỉ cần đúng loại (sổ có thể đã bị làm mới giữa chừng). Giữa các bước còn kiểm: file đang xem vẫn là file của việc (nếu không dừng); thay đổi khác xen vào (sự kiện ghi) thì dừng; quá 20 giây không có sự kiện thì dừng.

**Thẻ và khung chat:** thẻ "Đã đưa mô hình về trước việc vừa rồi (N bước). Giữ trạng thái này?" dùng lại `ApprovalCardViewModel` (một thẻ một lúc, chống bấm đúp 0,5 giây, tin gõ lúc thẻ mở không gửi Claude, nhắc hoàn thành thẻ trước); thêm
`ApprovalRequest.Hint` để thẻ có dòng nhắc riêng. Thanh nút `Views/UndoBar.xaml` (nút, ô tích, dòng lý do) nằm trên ô nhập. `ChatViewModel.HoanTac.cs` nối vòng đời lượt (nút ẩn khi đang chạy, `MarkTurnStart` mỗi lượt kể cả Xem trước, đang hoàn tác thì Gửi và Cuộc trò chuyện mới chờ).
**Add-in:** `UndoHost` (nghe `DocumentChanged`, đóng file, đồng bộ trung tâm, tải lại bản mới nhất, đổi view; `ExternalEvent` riêng gửi Undo / Redo và đếm phần tử). **Cài đặt:** công tắc "Nút Hoàn tác tự động (thử nghiệm)" ở mục Thử nghiệm, `ChatPreferences.AutoUndo`.

## Công tắc và dự phòng
- Tắt (mặc định): nút vẫn hiện sau việc Claude ghi vào mô hình nhưng chỉ hiện dòng "bấm Ctrl+Z N lần" (N = bước của lượt, kèm số bước khách tự sửa nếu có); không gửi gì cho Revit. Bật ở Cài đặt, hiệu lực ngay.
- Thử trên Revit thật không đạt (nhất là HT.7 điều 1 hoặc 5): tắt công tắc, hướng dẫn Ctrl+Z vẫn dùng được. Không gắn thẻ xác nhận thì cũng tự về chế độ hướng dẫn.

## Tương tác với phần khác
- **Cổng an toàn / ngưỡng 50:** hoàn tác không phải lệnh ghi, không qua `ToolContext.Write`, không cộng ngưỡng; không có lệnh MCP, tham số hay skill nào chạm tới. `tools/list` KHÔNG đổi (không thêm lệnh, không thêm chữ); `NoMcpToolOrSkillCommand_UndoesAnything` giữ điều đó.
- **`PostCommand`:** chỉ một chỗ (`Addin/UndoHost.cs`), kiểm tài liệu đang xem + `CanPostCommand` ngay trước khi gửi; `SafetyBypassTests.PostCommand_IsCalledByExactlyOnePlace_TheUndoButtonHost` giữ danh sách cho phép (hai dòng) kèm lý do.
- **Xem trước (N10):** lượt xem trước không ghi gì nên không có mục nào của lượt: nút ẩn. Lượt hỏi đáp cũng vậy.
- **Lịch sử:** các tin "Đã hoàn tác việc vừa rồi" / "Đã hủy hoàn tác" là tin hệ thống trong khung chat, lưu như tin hệ thống khác. Không lưu trạng thái nút (mở lại file thì ngăn xếp Revit đã mất, nút ẩn).
- **Dừng, file khác, đóng file:** Dừng chỉ có khi lượt chạy (lúc đó nút ẩn). Đổi sang file khác: nút tắt; thẻ đang mở rồi đổi file: Hủy hoàn tác chỉ chạy được khi quay về đúng file (nếu không báo "bạn đã đổi sang file khác"). Đóng file lúc thẻ mở: thôi chờ, không Redo, báo và coi như đã hoàn tác (Claude được báo).
- **Câu báo Claude:** sau Đồng ý (hoặc việc hoàn tác dừng ở trạng thái đã lùi) lượt kế được thêm đúng một câu cố định (`ChatTexts.UndoNoteForClaude`) ĐẦU lời gửi; khách chỉ thấy câu mình gõ; không có chữ nào từ máy chủ hay khách. Cuộc trò chuyện mới xoá câu đó. Hủy hoàn tác: không báo gì.
- Không sửa `PromptHost` / `PromptModelTracker` (câu nhắc Ctrl+Z của "Làm lại câu trước" vẫn dùng cách đếm cũ): `UndoHost` nghe sự kiện riêng.

## Gỡ xung đột khi gộp
Gộp `lv1-tb-thong-bao-test`: xung đột ở `CLAUDE.md` và `docs/checklist-lv1.md` (hai bên đều chỉ THÊM đoạn ở cuối cùng một chỗ): giữ cả hai bên, bỏ dấu xung đột. `README.md`, `docs/tong-quan.md`, `ToolGroups.cs`, `OnDemandTools` gộp tự động không xung đột
(số lệnh trong các tài liệu khớp danh mục thật: `TtbTests` đạt). Gộp `lv1-ht-ks` (chỉ thêm hai file tài liệu) và `quy-tac-lam-viec` (thêm 5 dòng vào `CLAUDE.md`) không xung đột.

## Kết quả build và test (máy cloud, Linux)
- Build add-in bốn đời Revit 2024, 2025, 2026, 2027 (`-p:RevitVersion=<đời>`): 0 lỗi, 0 cảnh báo.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0 chạy thật): **3815 đạt, 0 lỗi** (3751 + 64 test mới ở `tests/AIchatREVIT.Tests/Chat/Undo/`: `UndoLedgerTests`, `UndoControllerTests`, `UndoChatViewModelTests`, `UndoStaticTests`, cộng test tĩnh ở `SafetyBypassTests`).
  Ba nền net48 / net8.0 / net10.0: `dotnet build tests/AIchatREVIT.Tests -p:AllTestFrameworks=true` 0 lỗi (net48 và net8.0 chỉ kiểm biên dịch trên Linux).
- Build `tests/AIchatREVIT.UiSnapshot`: 0 lỗi (thêm ảnh `20-nut-hoan-tac`, `21-the-hoan-tac`; ảnh do CI Windows chụp).
- Test cũ sửa có lý do: `DocumentCloseTrackerTests` (thêm `UndoHost` vào các nơi nghe đóng file theo cùng cách), `StaticRulesTests.RevitApi_OnlyInRevitProjects` (`ExternalEvent.Create` có hai nơi: `McpHost` và `UndoHost`, `Drain` vẫn một nơi).
- Số ký tự `tools/list`: không đổi so với nhánh nền (không thêm lệnh nào).

## CI
Theo chốt 11/12/2026 (quy tắc `e8bb812`): `.github/workflows/ci.yml` chỉ tự chạy khi đẩy nhánh `rvt/**-test` và `rvt/lv1-gop*` (giữ `workflow_dispatch`, `paths-ignore` docs và `*.md`; không bỏ bước hay test nào); `BuildLayoutTests` cập nhật theo. Nhánh này không tự chạy CI: báo cáo là "test local đạt, CI chạy ở bước test".

CI đang bị chặn vì thanh toán (Billing): KHÔNG bấm Re-run, không tìm cách lách. Đã đẩy nhánh thì ghi dưới đây; "chờ Billing / chờ chủ dự án xem CI".

## Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy gì | Đề xuất | Lý do |
| --- | --- | --- | --- | --- |
| Chờ Revit làm xong mỗi bước hoàn tác / trả lại | `ToolLimits.UndoStepTimeout` (`ToolLimits.Lv1Ht.cs`) | Quá thì dừng, báo "Revit đang bận", hướng dẫn Ctrl+Z / Ctrl+Y | 20 giây | Một Undo thường dưới 1 giây |
| Số bước tối đa mỗi lần hoàn tác tự động | `ToolLimits.UndoMaxSteps` | Nhiều hơn thì nút tắt, chỉ hướng dẫn Ctrl+Z N lần | 60 | Cao hơn trần 40 bước của `run_steps` vì một lượt chat gồm nhiều lệnh |

Số kỹ thuật bên trong (không khách thấy): 400 mục mỗi tài liệu và 2000 mã phần tử mỗi mục trong sổ (`UndoLedger`).

## Lời văn chờ duyệt
Mọi chữ mới ở `src/AIchatREVIT.Chat.Core/ChatTexts.HoanTac.cs` (nút, lý do tắt, thẻ, tin hệ thống, hướng dẫn Ctrl+Z, câu báo Claude, chữ công tắc ở Cài đặt).

## Quyết định tự chọn
1. **Công tắc mặc định TẮT**, ở Cài đặt > Thử nghiệm (cạnh "Nạp lệnh theo nhu cầu"), lưu `"autoUndo":true` chỉ khi bật. Bật lúc nào cũng được, không cần đóng Revit. Đổi sang mặc định bật là một chỗ (`ChatPreferences.Default`) sau khi chủ dự án thử đạt.
2. **Ô tích đặt ở thanh nút (trước khi lùi), không ở thẻ sau khi lùi**, vì phải quyết có lùi phần khách tự sửa hay không TRƯỚC khi bấm. Thẻ sau khi lùi là hai nút như yêu cầu gốc.
3. **Có phần khách tự sửa mà chưa tích: nút tắt kèm lý do** (không phải bấm rồi mới báo). **Xoá bù (dự phòng 2, chỉ cho lượt chỉ tạo mới) CHƯA LÀM**: cần thêm một đường ghi + xoá ở lớp Revit (Transaction mới tên mới, `Delete`, sửa các test tĩnh về Transaction / xoá),
   không thử được ở cloud, dễ xoá lan sang phần khách thêm (cửa vào tường vừa tạo…); lối tích ô đã bao mọi trường hợp. Làm sau nếu chủ dự án muốn: đường "Hủy hoàn tác" của nó là Undo bước xoá bù.
4. **Đóng thẻ không chọn (Dừng, cuộc trò chuyện mới, khung chat đóng thẻ) = "Hủy hoàn tác"** (Redo, trả lại như trước khi bấm Hoàn tác), không phải "Đồng ý": coi "không xác nhận" là "chưa có gì xảy ra". Riêng khi Revit / khung chat đang đóng hẳn (Dispose) thì không gửi gì cho Revit. **Thẻ không có hạn giờ**
   (khách đang xem mô hình để so sánh, không có lệnh nào đang chờ). Không gắn phím Esc / Enter (hạ tầng thẻ hiện không gắn phím; Enter không là "Đồng ý").
5. **Khách sửa Revit lúc thẻ mở** (Revit bỏ ngăn Redo): thẻ đổi thành thẻ một nút "Đồng ý" kèm giải thích; không tự Redo.
6. **Lượt cuối thôi**: chỉ hoàn tác được lượt chat gần nhất có ghi vào mô hình; lượt sau (kể cả hỏi đáp, Xem trước) ẩn nút. Lượt ghi vào hai file thì không có kế hoạch.
7. **Việc thẻ của Claude chen lên trước thẻ thông báo** (việc (c) của test TB): không làm, không chạm vào thẻ Hoàn tác.
8. **Sổ lệch** thì quên sổ của tài liệu đó (nút ẩn) thay vì đoán; hàng rào lo phần an toàn.
9. **Chỉ một nút hướng dẫn khi tắt**: không thêm thẻ hay hộp mới cho trường hợp đó, chỉ dòng chữ dưới nút.

## Chưa kiểm được (chưa chạy trên Revit thật)
Cả năm điều ở checklist HT.7: (1) `PostCommand(Undo)` từ add-in chạy đúng một bước mỗi lần; (2) số mục sau lệnh gộp / `StairsEditScope`; (3) sự kiện thừa khi gộp nhóm; (4) đồng bộ trung tâm / tải lại bản mới nhất có xoá ngăn xếp Undo; (5) Redo trả đúng mã phần tử, và ngăn xếp
chung hay riêng giữa các file. Thêm: giao diện thanh nút / thẻ thật (sáng / tối, 100% và 150%), `ExternalEvent` raise lúc có hộp thoại của Revit, Undo trong lúc khung chat thả nổi ở màn hình thứ hai.

## Tiến độ
Mã, test, tài liệu xong; nhánh đã gộp ba nhánh nền. Việc còn lại: chủ dự án thử theo `docs/checklist-lv1.md` mục HT và báo kết quả; xem CI khi Billing mở lại; quyết định bật mặc định và có làm xoá bù không.
