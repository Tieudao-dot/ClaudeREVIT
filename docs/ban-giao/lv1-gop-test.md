# Bàn giao bước test gộp đợt 1 (LV1-GOP-TEST)

Nhánh `rvt/lv1-gop-test`, tách từ `50fbc0c` (tip `rvt/lv1-gop`). Soạn 11/12/2026 bằng agent test chưa viết hay test phần nào của đợt 1.
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud Linux, không có Revit, không có WPF).

## Kết luận một dòng

**ĐẠT phần local, chờ CI.** Gộp đủ cả tám nhánh test, không mất bản sửa nào. Tìm 2 lỗi nhẹ (đã sửa) và 3 lỗ hổng test (đã thêm test). Không còn lỗi mức cao. CI GitHub đang ngừng nhận job vì thanh toán (xem mục CI).

## 1. Đã kiểm gì (theo 10 điểm của lời giao việc)

| # | Điểm | Kết quả |
| --- | --- | --- |
| 1 | Gộp đủ tám nhánh test | Đạt (bảng mục 2). Cách làm: với mỗi cặp (tip nhánh làm, tip nhánh test) lấy `git diff … -- src tests`, áp NGƯỢC lên `50fbc0c` (`git apply -R --reject`): hunk nào áp sạch thì kết quả của hunk còn nguyên; chỉ 6 hunk bị từ chối, đều do bước gộp / luồng sau sửa chồng lên chỗ đó, đã đọc từng cái (mục 2). Thêm: số `[Fact]` / `[Theory]` của MỌI file test mà nhánh test động tới vẫn bằng bản ở tip nhánh test (không file nào giảm). |
| 2 | `ProjectElevation` | Đạt, **sau một sửa nhỏ** (lỗi 1 ở mục 5). `grep` mọi `.Elevation` còn lại ở `src`: chỉ còn `create_level` (đặt tầng mới), hiện cho khách (`elevation_mm` của `list_levels`, `list_elements`, `level_elevation_mm` của dầm, danh sách tầng trong câu "không tìm thấy tầng") và so sánh loại ViewType.Elevation. Mọi so sánh / sắp xếp / hiệu giữa các tầng dùng `ProjectElevation`. Có test hai loại tầng khác gốc đo: chiều cao tường lên tầng trên, thứ tự tầng của `list_levels` (`height_to_next_mm`), cầu thang, lỗ mở, trần (`LvGopTests`, `Lv1L2Tests`, `LvL2TestTests`, `Lv1L2NghiemThuTests`). Test quét mã `LvGopTests.NoToolCoreCodeComparesLevelElevations_OnlyDisplaysThem` + `StaticRulesTests.Geometry_UsesProjectElevation_NotLevelElevation` (lớp Revit): gài thử `level.Elevation` vào 4 chỗ hình học trong bản sao (trần, tầng trên, `DrawTools`, cầu thang): cả 4 đỏ. |
| 3 | Ba trần đo lại | Đạt, không nâng trần (mục 7). |
| 4 | TB a / b / c trên mọi thẻ | Đạt: Esc = nút "Không" / "Đóng" / "Hủy hoàn tác" (không bao giờ nút đầu, không tính ô tích); Enter trên nút khác "Không" bị nuốt, thẻ không có `IsDefault`; thẻ hỏi chen trước thẻ thông báo; thiếu `IChatPrompts` thì đăng xuất và xoá lịch sử TỪ CHỐI (còn một chỗ `_prompts != null &&` cho xoá lịch sử, đúng chiều). Đọc `ChatPane.OnPanePreviewKeyDown`, `ApprovalCardViewModel.Dismiss / InsertByPriority / AdvanceCore`, `UndoController` (thẻ Hoàn tác `declineIndex = 1`, Esc = Hủy hoàn tác; thẻ chỉ có nút "Đồng ý" khi không còn gì để lùi thì Esc = chính nút đó, vô hại). Phần WPF thật chưa chạy (mục 9). |
| 5 | Bỏ `AboutWindow` | Đạt: `git grep` không còn tham chiếu nào ngoài lịch sử bàn giao cũ, các test khẳng định hai file xoá, và `CLAUDE.md` (ghi chú đã bỏ). `AboutCommand` gọi `ChatPaneHost.OpenDiagnostics`, dự phòng `ChatNotice.Show`. Danh sách `TaskDialog` ở `LvAtTestTests` hẹp còn `App.cs`, `ChatNotice.cs`, `ChatToggleCommand.cs`. |
| 6 | `run_steps` | Đạt: không còn `|| "run_steps"` ở `Lv10NenTests`; `LvRsTestTests.EveryWriteCommand_IsClassified…` ép mọi lệnh ghi hoặc cho hoặc cấm (cấy bỏ `create_ceiling` khỏi danh sách: đỏ 2 test). Rủi ro "lượt chạy thử đo 0 phần tử": xem mục 6, **không có đường thật**; thêm test ép. |
| 7 | Câu "đã hoàn tác" | Đạt, kèm 1 lỗ nhỏ đã vá (lỗi 2). Quyết định "gửi trùng câu cố định là vô hại" hợp lý (câu do add-in viết, cố định, không có chữ nào từ máy chủ hay khách; để mất câu thì Claude dùng mã phần tử cũ: hại hơn). |
| 8 | Sửa test đua `ApprovalBrokerTests.TwoRequestsAtOnce` | Đạt: diff chỉ thêm MỘT dòng chờ (`SpinWait.SpinUntil` danh sách `releases` có đủ 2 thẻ, hạn 30 giây); không bỏ kiểm nào. |
| 9 | Build, test | Mục 3 và 4. Node 146 / 146. |
| 10 | Quét an toàn chung | Đạt: `StaticRulesTests`, `SafetyBypassTests`, `PreviewGateTests`, `ToolListSnapshotTests`, `ProjectNameTests`, `TtbTests` xanh trong lượt toàn bộ; mọi lệnh ghi có mẫu `WriteToolSamples`; không có tham số confirm / force / skip; xoá chỉ qua `delete_elements`; `git grep` không có `Skip =`, `[Fact(Skip`, `[Theory(Skip`, `Explicit`, `[Ignore]` (các chữ "Explicit" thấy được chỉ nằm trong tên test). |

## 2. Bảng "gộp đủ" từng nhánh test

| Nhánh test (tip) | File src / test động tới | Hunk còn nguyên | Hunk thay bằng cái tương đương / mạnh hơn |
| --- | --- | --- | --- |
| LV1-0 `96c2406` | 1 file test (`Lv10NenTestTests.cs`, 26 test) | tất cả | không |
| AT `f57bea4` | `ApprovalCardViewModel` (`ChooseFor`), `ApprovalBroker` (chặn vào lại), `MainThreadDispatcher` (`_draining`), 2 file test | `ChooseFor`, chặn vào lại ở broker, `ThreadLocal<bool> _draining` | `MainThreadDispatcher.Drain`: sau đó RS thêm đồng hồ chờ thẻ (`finishTimeout`, `CallWaitClock`) ở quanh, phần `_draining` vẫn y nguyên (cấy bỏ: test AT đỏ). `LvAtTestTests`: thêm tham số `TimeSpan.Zero` cho `ApprovalCardViewModel`, danh sách `TaskDialog` hẹp lại, thêm dòng ghim `ApprovalIgnoreClicksFor` (đều của TB / gộp) |
| L1 `a294eed` | `Geometry.cs` (`CheckName`), `RevitTransactions.cs` (`AfterStairsScope essential`), `RevitWriter.Lv1L1.cs`, `FakeRevit.Lv1L1.cs`, 2 file test | `CheckName` (NUL, U+2028, định dạng), `EssentialSteps` + huỷ cả nhóm | `RevitTransactions` hunk 2 được mở rộng: điều kiện `session.Group != null` thành `(session.Group != null \|\| _runGroup != null)` cho nhóm của `run_steps` (cấy "chỉ cảnh báo": đỏ 1 test). `LvL1TestTests`: một dòng `Assert.Single(...Assimilate())` thành hai (có thêm nhóm `run_steps`), kèm kiểm riêng `FinishStairsGroup` |
| L3 `3db1fba` | `View3DGeometry.cs` (số không hữu hạn), `LvL3TestTests.cs` (24 test) | kiểm hữu hạn; 24 test | **một thay đổi cố ý của bước gộp**: test "hộp cắt hai góc đảo thì tự xếp lại" (do L3-test khoá hành vi) đổi thành "từ chối" (quyết định gộp số 1). Không phải mất bản sửa; ghi lại ở mục 8 |
| TB `243c6e2` | `CardPromptsTests`, `LvTbTestTests` (33 test) và các sửa src | tất cả (áp sạch) | không |
| L2 `07a6fb5` | `CeilingTools` (`ProjectElevation`), `LvL2TestTests` (14 test) | tất cả (áp sạch) | không |
| RS `4dbb4a7` | `ToolService` (quá hạn thì huỷ + hoàn tác nhóm), `FakeRevit`, `FakeRevit.Lv1Rs`, `LvRsTestTests` (25 test) | tất cả (áp sạch) | không (cấy bỏ `Cancel()`: đỏ 1 test) |
| HT `473007f` | `LvHtTestTests` (13 test) | tất cả (áp sạch) | không |

Ngoài ra: số `[Fact]` / `[Theory]` của 15 file test mà tám nhánh test động tới bằng nhau giữa tip nhánh test và `50fbc0c` (không file nào giảm). Các hunk bị từ chối khi áp ngược chỉ là: `MainThreadDispatcher` (1), `ApprovalBrokerTests` (1), `LvAtTestTests` (1), `RevitTransactions` (1), `LvL1TestTests` (1), `LvL3TestTests` (1); mỗi cái đã so với `git diff <tip nhánh test> HEAD` và chỉ thấy phần thêm / đổi nói trên, không có dòng nào bị bỏ ngầm.

## 3. Build (máy cloud, SDK 10.0.405)

| Việc | Kết quả |
| --- | --- |
| `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 / 2025 / 2026 / 2027` | 0 lỗi, 0 cảnh báo cả bốn (sau cả hai sửa mã) |
| `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true` (net48, net8.0, net10.0 biên dịch) | 0 lỗi (cảnh báo xUnit sẵn có) |
| `dotnet build tests/AIchatREVIT.UiSnapshot -c Release` | 0 lỗi, 0 cảnh báo (không chạy: cần WPF, chỉ CI Windows chụp) |
| `node --test "server/apps-script/test/*.test.js"` | 146 / 146 |

## 4. Test

| Việc | Kết quả |
| --- | --- |
| Nền `50fbc0c`, `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, chạy thật) | **4 005 / 4 005** |
| Sau sửa và thêm test của bước này | **4 009 / 4 009** (thêm 4 test, file `tests/AIchatREVIT.Tests/Tools/Lv1Gop/LvGopTestTests.cs`) |
| Chưa chạy | net48 và net8.0 chạy thật (cloud chỉ có runtime net10): chờ CI |

### CI
Máy chủ CI của GitHub đang ngừng nhận job vì thanh toán (chủ dự án chốt tạm chạy local). Đã đẩy `rvt/lv1-gop-test` (khớp mẫu `rvt/**-test`), kiểm đúng MỘT lần; kết quả ghi ở mục "Tiến độ" cuối file. Không khởi động lại, không re-run.

## 5. Lỗi tìm / sửa / còn lại

| Mức | Lỗi (lời thường) | Xử lý |
| --- | --- | --- |
| Nhẹ đến vừa | **Câu báo lỗi thứ tự tầng tự mâu thuẫn.** Cầu thang, lỗ mở xuyên tầng và cầu thang theo nét so tầng bằng cao độ thật (`ProjectElevation`) nhưng câu lỗi in số `Level.Elevation` (số Revit hiển thị). Với hai loại tầng khác gốc đo, Claude đọc "tầng C (3000 mm) không cao hơn tầng B (1000 mm)": mâu thuẫn, khó tự sửa. Bàn giao gộp ghi là đã đổi nhưng ba file chưa đổi | Sửa: bốn câu lỗi ở `StairsTools.cs`, `StairsSketchTools.cs`, `OpeningTools.cs` nêu `ProjectElevation`. Test mới `LevelOrderErrors_QuoteTheGeometricElevations_TheSameOnesTheyCompare` (cấy trả về `Elevation`: đỏ 4) |
| Nhẹ | **Dừng trước khi bên trả lời kịp được gọi làm mất câu "đã hoàn tác".** `Task.Run(..., token)` bỏ việc chưa chạy khi token đã huỷ; nhánh bắt `OperationCanceledException` không trả câu báo hoàn tác lại (chỉ nhánh chờ lượt trước có trả). Hiếm (bấm Dừng trong vài mili giây sau Gửi) | Sửa: cờ `backendCalled`, chưa gọi bên trả lời thì `RestoreUndoNote`. **Không có test xác định được** (cuộc đua với hàng đợi luồng); cấy bỏ sửa này không bị test nào bắt (dòng 21 mục 8). Đọc mã đủ rõ; đề nghị chủ dự án để ý khi thử tay |
| Lỗ hổng test | Không test nào ghim đúng dạng phần chặn Enter ở `ChatPane.xaml.cs` (test cũ chỉ tìm chữ `!choice.IsDecline`: vô hiệu hoá điều kiện bằng `false &&` vẫn xanh) | Thêm test ghim dạng câu lệnh (cấy: đỏ) |
| Lỗ hổng test | Ba trần ký tự chỉ là hằng số trong file test: nâng 110 000 lên 130 000 vẫn xanh | Thêm test ghim bốn hằng số (cấy: đỏ) |
| Lỗ hổng test | Không test ép "mọi lệnh tạo mới trong `run_steps` đều ra kế hoạch ≥ 1 phần tử" (mục 6) | Thêm test (xanh; không phải lỗi) |
| Ghi nhận, không sửa | Danh sách tầng trong câu "không tìm thấy tầng" (`FindLevel`) và `level_elevation_mm` của `create_beams` vẫn nêu `Level.Elevation`: đó là số hiển thị, cùng số với `elevation_mm` của `list_levels` (kèm `project_elevation_mm` khi khác). Không dùng để so sánh | Giữ |
| Ghi nhận | Một dòng thụt sai nhẹ ở `LvGopTests.cs` (khoảng trắng thừa trước `Assert.Equal(5500, …)`) | Không sửa (vô hại) |

Không còn lỗi nặng hay vừa. Không đổi con số khách gặp; không đổi hành vi ngoài hai sửa trên (cả hai chỉ làm câu chữ / việc trả lại câu báo đúng với ý bàn giao gộp).

## 6. Rủi ro "lượt chạy thử đo 0 phần tử" của `run_steps` (điểm 6)

Kết luận: **không phải lỗi thật, không có đường tới được.** Lý do (đọc `RunStepsRunner`, `RunStepsGate`, `ToolContext.Write`):
- kế hoạch rỗng (`dry.Plan == null`) chỉ khi mọi bước tạo mới khai và đo đều 0. Cổng từng bước ở lượt chạy thật trừ theo số lệnh KHAI (`intent.Plan.Total` hay `ElementCount`), không theo số đo, và `ToolContext.Write` đối chiếu "tạo thừa theo id" nếu kế hoạch có;
- vậy chỉ có đường thật nếu MỘT lệnh tạo mới khai 0 phần tử với tham số hợp lệ. Test mới `EveryCreateStep_OfRunSteps_PlansAtLeastOneElement_SoTheOvershootCheckAlwaysRuns` chạy từng lệnh tạo mới trong danh sách `run_steps` (24 lệnh, mẫu `WriteToolSamples`) làm một bước cùng một bước sửa chặn kế hoạch rỗng: mọi lệnh cho kế hoạch ≥ 1. Lệnh mới sau này khai 0 sẽ làm test đỏ;
- bước sửa / xoá bị bỏ ở lượt thử (không tạo mới); bước sửa mà lỡ tạo phần tử thì lượt thật báo `EditCreatedElements` và hoàn tác cả nhóm (có test của RS).
Còn lại chỉ ở Revit thật: lệnh tạo ra NHIỀU hơn đã khai khi một bước sửa trước đó (bỏ qua ở lượt thử) thay đổi mô hình; trường hợp có kế hoạch thì bị đối chiếu tạo thừa bắt.

## 7. Ba trần thật (đo bằng `Lv10NenTests.ThreeBudgets_HoldInBothModes_AndEveryDescriptionFits`, 59 lệnh gồm 2 lệnh skill)

| Trần | Giới hạn | Đo được |
| --- | --- | --- |
| Nạp hết (công tắc tắt, mặc định) | ≤ 110 000 | **106 878** (còn 3 122) |
| Nạp sẵn (công tắc bật, 10 lệnh lõi) | ≤ 24 000 | **18 622** |
| Toàn danh mục (công tắc bật, schema gọn) | ≤ 180 000 | **98 976** |
| Mô tả mỗi lệnh / lời dặn server | ≤ 4 096 | lời dặn server 1 677; mọi mô tả đạt |

Không nâng trần, không cắt mô tả. Còn dư 3 122 ký tự ở chế độ nạp hết: đợt sau thêm lệnh phải rút gọn mô tả (giữ đơn vị mm, ý nghĩa tham số). Bốn hằng số nay được ghim bằng test (`TheThreeToolListBudgets_ArePinned…`).

## 8. Bảng cấy lỗi (bản sao ở thư mục tạm, chạy TOÀN BỘ bộ test mỗi lần, phục hồi sau mỗi lần)

21 lỗi cấy; **bắt 20 / 21**; 1 lỗi (dòng 21) không bắt được (xem mục 5). Ba lỗi (3, 6, 13) lúc đầu hoặc chưa cấy được hoặc không bị bắt; đã thêm test và cấy lại: nay bắt.

| # | Lỗi cấy | Kết quả | Test bắt |
| --- | --- | --- | --- |
| 1 | AT: bỏ chặn `Drain` vào lại | bắt | `LvAtTestTests.TheMainThreadQueue_DoesNotRunAnotherCommand…` |
| 2 | L1: `CheckName` không chặn ký tự điều khiển (NUL) | bắt (5) | `GeometryTests.Names_Reject…`, `AdversarialToolTests`, `LvL1TestTests.BadNames…` |
| 3 | L3: bỏ chặn số không hữu hạn của máy ảnh | bắt (4) | `LvL3TestTests.EyeAndTarget_WithNonFinite…` |
| 4 | L2: trần dùng `Level.Elevation` | bắt (3) | `Lv1L2Tests.ZNumbers_…`, `Lv1L2NghiemThuTests`, `LvGopTests.NoToolCore…` |
| 5 | Tầng trên (`LevelAbove`) so bằng `Level.Elevation` | bắt (1, chỉ test quét mã) | `LvGopTests.NoToolCoreCodeComparesLevelElevations…` |
| 6 | TB: Enter trên nút khác "Không" không còn bị nuốt | **không bắt lúc đầu**; thêm test, nay bắt | `LvGopTestTests.ThePaneSwallowsEnterOn…` (mới) |
| 7 | TB: Esc chọn nút đầu thay vì nút Không | bắt (3) | `LvGopChatTests.Dismiss_…` |
| 8 | TB: thiếu `IChatPrompts` thì cho đăng xuất chạy | bắt (1) | `LvGopChatTests.Logout_WithoutAPromptSurface…` |
| 9 | RS: lệnh ghi không xếp loại (bỏ `create_ceiling`) | bắt (2) | `LvRsTestTests.EveryWriteCommand_IsClassified…`, `LvGopTests.RunSteps_Accepts…` |
| 10 | RS: bỏ huỷ `run_steps` khi bên chờ bỏ cuộc | bắt (1) | `LvRsTestTests.WhenTheWaiterGivesUp…` |
| 11 | HT: câu hoàn tác bị lấy dù lượt bị chặn | bắt (1) | `LvGopChatTests.TheUndoNote_SurvivesATurnTheDeviceLayerBlocked…` |
| 12 | `AboutWindow` quay lại (tham chiếu) | bắt (1) | `LvGopChatTests.AboutWindowIsGone…` |
| 13 | Nới trần nạp hết 110 000 → 130 000 | **không bắt lúc đầu**; thêm test ghim, nay bắt | `LvGopTestTests.TheThreeToolListBudgets_ArePinned…` (mới) |
| 14 | Hộp cắt hai góc đảo được chấp nhận lại | bắt (4) | `LvGopTests.SectionBox_WithMin…`, `LvL3TestTests.SectionBox_Inverted…` |
| 15 | Ảnh nhiều góc: không báo tài liệu chỉ đọc trước khi hỏi | bắt (2) | `LvGopTests.Angles_OnAReadOnlyDocument…` |
| 16 | Gài `level.Elevation` vào hình học (`DrawTools`) | bắt (1, test quét mã) | `LvGopTests.NoToolCoreCodeComparesLevelElevations…` |
| 17 | TB: thẻ hỏi không chen trước thẻ thông báo | bắt (2) | `LvGopChatTests.AQuestion_JumpsAhead…`, `QuestionsKeepTheirOwnOrder…` |
| 18 | RS: bước tạo mới không trừ kế hoạch đã duyệt | bắt (1) | `RunStepsTests.TheStepGate_NeverAllows…` |
| 19 | L1: việc thiết yếu sau scope cầu thang chỉ cảnh báo | bắt (1) | `LvL1TestTests.StairsFollowUp_AnEssentialStep…` |
| 20 | Cầu thang so tầng bằng `Level.Elevation` | bắt (4) | `LvGopTests.Stairs_…`, `LvGopTestTests.LevelOrderErrors…` |
| 21 | Bỏ bản sửa của tớ (trả câu hoàn tác khi Dừng trước lúc gọi bên trả lời) | **không bắt** (cuộc đua với hàng đợi luồng, không dựng được test xác định) | không có |

## 9. Phần chưa kiểm được

- **Chưa chạy trên Revit thật, chưa thử Claude Code thật, chưa chạy WPF thật.** Nặng nhất: Esc / Enter trên thẻ trong khung dockable của Revit (tiêu điểm bàn phím có thể không tới `ChatPane`, nên Esc có thể không tới), `TransactionGroup` + `Assimilate` của `run_steps`, `StairsEditScope` trong nhóm, `PostCommand(Undo / Redo)`, hướng ba chiều và chiều mở cửa, ảnh nhiều góc trong Transaction tạm.
- Test net48 và net8.0 chỉ kiểm biên dịch; UiSnapshot chỉ build, không chạy (ảnh do CI Windows chụp).
- Bộ cài (`AIchatREVIT-Setup-<commit>`) và `test-installer.ps1`: chờ CI.

## 10. Con số chờ chủ dự án duyệt và Quyết định tự chọn

Bàn giao gộp (`lv1-gop.md` mục 5 và 6) đã gom đủ các con số và quyết định của đợt 1; bước này **không thêm con số nào mà khách thấy** và không đổi con số nào. Bổ sung của bước test:

**Quyết định tự chọn thêm:**
1. Câu lỗi thứ tự tầng nêu cao độ hình học (cùng hệ với `base_z_mm`, `top_z_mm`, `project_elevation_mm`); `elevation_mm` của `list_levels` vẫn là số Revit hiển thị. Rẻ, đổi lại được bằng một dòng.
2. Ghi nhận (không sửa): bước gộp đổi hành vi "hộp cắt hai góc đảo" từ tự xếp lại (L3-test từng khoá bằng test) sang từ chối (cần chủ dự án duyệt, đã ở mục 7 của `lv1-gop.md`, điểm 4).
3. Ghim bằng test bốn hằng số trần chữ của `tools/list`: nâng trần phải sửa cả test, tức là phải qua chủ dự án.

## 11. Việc thread làm cần sửa (nếu có)

- Không còn việc phải trả về cho các luồng cũ. Nếu bước gộp được làm lại: nhớ câu lỗi của cầu thang / lỗ mở (đã sửa ở nhánh này) và cờ `backendCalled` của `RunTurnAsync`.

## 12. Điểm cần chủ dự án quyết

- Không có điểm mới. Các điểm của `lv1-gop.md` mục 7 vẫn còn (lan can mặc định bật, 8 phút của `run_steps`, hai công tắc mặc định tắt, hộp cắt đảo góc bị từ chối, Esc / Enter thử trên WPF thật, thẻ thông báo không hạn giờ, quy ước hướng, lời văn `FirstRunTexts`, skill mẫu chưa cập nhật, các con số, đổi tên repo và bật lại CI).

## Cách chạy riêng

`dotnet test tests/AIchatREVIT.Tests -c Release --filter "FullyQualifiedName~Lv1Gop"` (4 test của bước này); toàn bộ: bỏ `--filter`. Checklist thử tay: `docs/checklist-lv1.md` (bảng thứ tự đầu file, mục G.10 bài nhà phố 5 × 20 m 3 tầng, G.11).

## Tiến độ

- Xong: kiểm đủ 10 điểm, sửa 2 lỗi nhẹ, thêm 4 test, cấy 21 lỗi, build bốn đời, test 4 009 / 4 009 (net10), node 146 / 146.
- Mã cuối: `cf60484` (mã và test). Commit cuối chỉ sửa bàn giao và checklist.
- CI: đã đẩy `rvt/lv1-gop-test`; kiểm đúng một lần bằng `gh run list --branch rvt/lv1-gop-test`: **không có lần chạy nào** (job không khởi động, khớp việc GitHub Actions ngừng nhận job vì thanh toán). Không re-run, không lách. Kết luận: ĐẠT phần local, chờ CI.
