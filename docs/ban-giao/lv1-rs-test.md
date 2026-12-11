# Bàn giao: bước test LV1-RS (`run_steps`, hạn thẻ không tính vào hạn lệnh, đối chiếu tạo thừa theo id)

Nhánh `rvt/lv1-rs-run-steps-test`, tách từ `27584e3` (tip `rvt/lv1-rs-run-steps`; mã chính `5bada52`, mã cuối `b637339`, hai commit sau chỉ sửa tài liệu). Làm ngày 11/12/2026 bằng agent test chưa viết phần nào của luồng này.
Nền RS = LV1-AT-test + LV1-L1-test (gộp `8465705`) + LV1-L3-test (gộp `07b89d0`); CHƯA có L2. Rà `07b89d0..27584e3`.
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, Windows, WPF; cấm `claude -p`).

## 1. Kết luận
**ĐẠT phần local, chờ CI** (GitHub Actions đang ngừng nhận job vì thanh toán; xem mục 6). Tìm và sửa **một lỗi** (lệnh quá hạn vẫn chạy tiếp rồi commit sau lưng Claude); thêm 50 test; cấy lỗi 26/26 bị test bắt (sau khi bổ sung test cho một lỗi cấy lọt).

## 2. Đã kiểm gì
Rà mã (`RunSteps/*`, `Groups/RunStepsTools.cs`, `CallWaitClock.cs`, `MainThreadDispatcher.cs`, `ApprovalBroker.cs`, `ToolContext.cs`, `ToolService.cs`, `RevitTransactions.cs`, `ToolLimits*.cs`) rồi viết test thử phá:
1. **Lách cổng.** Sửa 60 phần tử chia 6 bước × 10: hỏi đúng số thẻ như gọi lẻ 6 lần (cổng thật, cộng dồn theo lượt); khách bấm Không ở thẻ ngưỡng thì cả nhóm (kể cả tường mới dựng) hoàn tác. Tạo mới chia 5 bước × 10 = 50 thì không hỏi, 51 thì MỘT thẻ; 31 bước × 10 = 310 bị từ chối không hỏi; đúng 300 hỏi một thẻ và chạy được, 301 từ chối. Xoá 70 phần tử trong nhóm hỏi đúng MỘT thẻ xoá dù trong kế hoạch lớn; thẻ kế hoạch đồng ý rồi thẻ xoá bị Không: cả nhà hoàn tác, nhật ký ghi `DeclinedByUser`. Xem trước (`PreviewGate` thật) từ chối `run_steps`: không chạy thử, không nhóm, không hỏi, mỗi bước một dòng.
2. **Tham chiếu `$…`.** 26 chuỗi lạ (chỉ số âm, quá lớn, `[0]` + xuống dòng / ký tự NUL / ký tự đảo chiều chữ, chữ số toàn góc, viết hoa, biểu thức `-1`, `;`, `$(…)`, hai tham chiếu dính nhau, đường dẫn quá sâu, `$` trơ…) đều bị từ chối ở bước ĐỌC tham số (câu lỗi nêu `steps[1].args`), trước cả lượt chạy thử; tham chiếu chính nó / bước sau / tên bước trùng tên mặc định bị từ chối; chuỗi rất dài bị chặn trước khi chạy regex; `$` lồng trong chuỗi khác, tên khoá, hoặc chữ bắt đầu bằng dấu cách là chữ thường, không bao giờ được thay. Không có đường chạy mã.
3. **Danh sách lệnh cho phép.** Do mã quy định (`RunStepsCatalog`), không nới được bằng tham số. Test mới `EveryWriteCommand_IsClassified…` ép MỌI lệnh ghi trong danh mục phải nằm trong danh sách cho phép hoặc trong danh sách cấm tường minh kèm lý do (13 lệnh cấm); thêm lệnh ghi mới mà chưa xếp loại thì test đỏ (trước đây chỉ kiểm chiều "lệnh được phép đều là lệnh ghi", lệnh ghi mới thêm không bị ép xếp loại).
4. **RollBack.** Lỗi giữa chừng, Không, Dừng (lúc đếm, giữa chừng, sát bước cuối), `Assimilate` hỏng, bước sửa tạo phần tử mới: mô hình y như trước (`FakeRevit.Fingerprint`), `UndoSteps == 0`, nhật ký đúng. Lỗi: lệnh quá hạn không hoàn tác (mục 4).
5. **Lượt chạy thử.** Luôn hoàn tác; không để lại dòng nhật ký (đúng MỘT dòng cho cả lệnh); không cộng ngưỡng cộng dồn lần hai (31 + 19 = 50 không hỏi, phần tử thứ 51 hỏi); Dừng lúc đếm dừng ngay (không chạy hết lượt đếm), không hiện thẻ.
6. **`CallWaitClock`.** Trừ tối đa ngân sách (đo bằng cận dưới, không đo thời gian tuyệt đối); hai thẻ chồng nhau chỉ trừ một lần, huỷ hai lần không trừ hai lần; gọi `Pause` khi không có đồng hồ vô hại; đồng hồ theo từng luồng. Thẻ thứ tư / thẻ kẹt không treo vô hạn (test sẵn của luồng + cấy lỗi).
7. **`ClaudeToolTimeout`.** Là thuộc tính suy từ hằng số (60 + 480 + 630 + 30 = 1200 giây), biểu thức không có chữ số rời, bao trọn lệnh dài nhất cộng ba thẻ; file cấu hình MCP ghi đúng (test sẵn `AdversarialToolTests`).
8. **Sửa của luồng.** `FakeConfirmation.Asked` khoá ghi: đúng, vì test gọi từ tám luồng; không che lỗi của mã thật. Các test hạn thẻ mới không đo thời gian tuyệt đối, chỉ cận dưới: không che lỗi (cấy lỗi M07, M19 vẫn bị bắt).
9. **Gỡ xung đột nền.** `LvCounts` thay `Lv1Registry`: các test thứ tự của `MGopATests`/`MGopBTests`/`Dot2Tests`/`MtTests` vẫn kiểm chặt (nhóm `lv…-` đăng ký sau cùng, số lệnh `48 / 36 / 50` trừ phần LV1). Test cũ bị sửa so với `07b89d0` (xem mục 5): không cái nào yếu đi.
10. **Trần chữ.** `tools/list` 55 lệnh: nạp hết **96 363 / 110 000**; công tắc bật tổng 89 097, nạp sẵn **17 568 / 24 000** (10 lệnh lõi), lời dặn 1 550. Trần 110 000 không nâng.

## 3. Build và test (cloud, Linux, SDK 10.0.405)
- Build add-in bốn đời (`-p:RevitVersion=2024 … 2027`): 0 lỗi, 0 cảnh báo.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **3747 đạt**, 0 lỗi (nền 3697 + 50 test mới của bước này).
- `-p:AllTestFrameworks=true` (net48, net8.0, net10.0): 0 lỗi biên dịch (84 cảnh báo phân tích xUnit có sẵn; test mới không thêm cảnh báo).
- Test mới: `tests/AIchatREVIT.Tests/Tools/Lv1Rs/LvRsTestTests.cs` (50 test, tính cả các dòng của Theory); thêm `FakeRevit.ExtraElementsPerEdit` (`FakeRevit.Lv1Rs.cs`, một dòng gọi ở `SetParameter`) để thử bước sửa lén tạo phần tử.

## 4. Lỗi tìm được
| Mức | Lỗi | Xử lý |
| --- | --- | --- |
| **Vừa** | `run_steps` quá hạn (8 phút) hoặc yêu cầu bị huỷ khi lệnh đã chạy: bên chờ trả "chưa rõ kết quả" nhưng lệnh vẫn nằm trên luồng chính, chạy tiếp rồi `Assimilate` (commit) SAU lưng Claude. Claude được dặn "đọc lại mô hình rồi mới thử lại" nên có thể dựng đôi. Tái hiện bằng test: giữ thẻ kế hoạch, hạn hết, thả thẻ → mô hình đổi. Trái điều kiện "quá hạn thì mô hình như trước". | **Đã sửa** (`ToolService.CallToolAsync`): khi `run_steps` rơi vào `OutcomeUnknownException`, báo huỷ riêng lệnh đó (`CallProgress.Cancel`, đã giữ tham chiếu của đúng lệnh nên không huỷ nhầm lệnh khác); tới điểm kiểm kế tiếp nó hoàn tác cả nhóm. Lệnh thường giữ như cũ. Test `WhenTheWaiterGivesUp_TheLongRun_IsCancelledNotLeftToCommitBehindClaudesBack`; cấy lỗi M26 bị bắt. Câu báo cho Claude giữ "chưa rõ kết quả" (đúng, vì có thể lệnh vừa xong). |
| Nhẹ | Danh sách lệnh cho phép chỉ được kiểm chiều "được phép thì phải là lệnh ghi"; lệnh ghi mới thêm sau này không bị ép xếp loại có / không. | Đã thêm test ép xếp loại (mục 2.3). |
| Nhẹ | Bước tạo mới đứng một mình trong nhóm mà lượt chạy thử đo 0 phần tử (kế hoạch rỗng) thì bước cuối của nhóm không có đối chiếu "tạo thừa" theo id (chỉ còn cổng từng bước theo số lệnh khai). Không dựng được đường thật nào làm lệnh khai 0 mà tạo >0 (mọi lệnh tạo mới khai ≥ 1); ghi để biết. | Chưa sửa (không có đường tái hiện; đổi sẽ chạm hành vi). |
| Nhẹ | `Lv10NenTests.Instructions_NameEveryTool_AndNoGhostTool` còn ngoại lệ `|| m.Value == "run_steps"` từ trước khi lệnh có thật; nay thừa và có thể che lệnh ma tên đó. | Chưa sửa (ngoài phạm vi bước này, vô hại). |

Lỗi còn lại sau bước này: **không có lỗi mức cao hay vừa**; hai mục nhẹ ở trên.

## 5. Soát test cũ bị sửa (so `07b89d0..27584e3`)
`StaticRulesTests` (hai chỗ: tên Transaction qua `StepTransactionName`, đếm `Assimilate` = 2 với một chỗ cho cầu thang), `Nc2StaticTests` (`NewGroup`), `LvL1TestTests`, `WriteScopeTests` (thêm hai giá trị cuối), `SchemaTests` (object tự do có mô tả, thêm cách làm hỏng), `ToolProgressTests` (thêm `run_steps`), bốn test đếm dòng thẻ "Sẽ làm" (`PreviewGate`, `Dot2`, `Mt`, `Nc10KiemLai`: `PreviewLineCount`, mỗi bước một dòng; các kiểm chữ tiếng Việt, không trống, không ký tự điều khiển giữ nguyên), `ApprovalStaticTests`/`CreationPlanGateTests` (`ModelElementIds`), `MGopBTests` (`LvCounts.Writes`), `NghiemThuRig` (tham số `progress`), `FakeConfirmation` (khoá). Kết luận: **không cái nào yếu đi**; mỗi chỗ vẫn khẳng định cùng điều với cùng độ chặt hoặc chặt hơn. (Test cũ `Lv10NenTests` ngoại lệ `run_steps`: xem mục 4.)

## 6. CI
Xem mục "CI" ở cuối file.

## 7. Cấy lỗi (bản sao `/tmp/.../lvrs-cay`, phục hồi sau mỗi lỗi): 26/26 bị bắt
| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| M01 | `mirror_elements` vào danh sách cho phép | Bắt (3 test) |
| M02 | cho lồng `run_steps` (vào danh sách) | Bắt (3) |
| M03 | tham chiếu chấp nhận chỉ số âm | **Lọt ở bản test đầu**; thêm kiểm "bị từ chối ở bước đọc tham số" → bắt (2) |
| M04 | bỏ `RollBack` khi lỗi (`RevitTransactions`) | Bắt (test tĩnh) |
| M05 | `Assimilate` thay bằng `Commit` | Bắt (test tĩnh) |
| M06 | lượt chạy thử đi qua cổng thật (cộng ngưỡng hai lần) | Bắt (13) |
| M07 | `CallWaitClock` trừ không giới hạn | Bắt (3) |
| M08 | `ClaudeToolTimeout` thành số rời | Bắt (1) |
| M09 | đối chiếu theo hiệu số thay vì id mới | Bắt (2) |
| M10 | xoá trong `run_steps` không hỏi | Bắt (5) |
| M11 | trần kế hoạch 300 → 301 | Bắt (4) |
| M12 | bỏ kiểm "bước sửa tạo phần tử mới" | **Chưa có test nào** → thêm `AnEditStep_ThatQuietlyMakesNewElements…` → bắt (1) |
| M13 | cho tham chiếu tới bước sửa | Bắt (1) |
| M14 | bỏ điểm kiểm Dừng ở lượt chạy thử | Bắt (1; test mới) |
| M15 | số bước tối đa 41 | Bắt (3) |
| M16 | ngân sách đọc thẻ 4 thẻ | Bắt (3) |
| M17 | bước tạo mới không trừ kế hoạch ("vay" thêm) | Bắt (1) |
| M18 | Xem trước không chặn `run_steps` | Bắt (3) |
| M19 | bộ chờ lệnh bỏ đồng hồ thẻ | Bắt (4) |
| M20 | lượt chạy thử không hoàn tác | Bắt (test tĩnh) |
| M21 | bước sửa không đi cổng | Bắt (14) |
| M22 | bỏ hạn riêng 8 phút | Bắt (3) |
| M23 | `$$` không thoát | Bắt (2) |
| M24 | lấy id không giới hạn độ sâu | Bắt (1) |
| M25 | bước chạy thật không kiểm cờ Dừng | Bắt (3) |
| M26 | bên chờ bỏ cuộc mà lệnh không bị huỷ (bỏ bản sửa mục 4) | Bắt (1) |

## 8. Phần chưa kiểm được
Chưa chạy trên Revit thật, chưa thử Claude Code thật: `TransactionGroup` + `Assimilate` thật gộp đúng một mục Undo và khung chat đếm 1 bước; `RollBack` nhóm khi trong nhóm có `StairsEditScope` (cầu thang); thời gian thật của lượt chạy thử so với hạn 8 phút; số phần tử phụ Revit tự sinh có làm "approved plan listed only N" oan không; Revit bơm tin nhắn khi thẻ mở trong nhóm đang mở; việc bên chờ bỏ cuộc rồi `CallProgress.Cancel` thật sự dừng nhóm đang chờ thẻ trên Revit thật; Claude dùng tham chiếu `$tên.ids[0]` đúng; lệnh dài hơn 5 phút không bị Claude Code cắt "idle" khi `timeout` = 20 phút. Checklist RS (`docs/checklist-lv1.md`) bổ sung ba mục: quá hạn thì hoàn tác, thẻ xoá để im, bấm lệnh khác lúc thẻ mở.

## 9. Việc thread làm cần xem lại / điểm cần chủ dự án quyết
- Không có việc bắt buộc sửa lại ở thread làm.
- Điểm chọn: sau hạn 8 phút lệnh bị huỷ và hoàn tác (bản sửa mục 4) thay vì để chạy tiếp. Đảo lại bằng cách bỏ ba dòng trong `ToolService` (khối `OutcomeUnknownException`).
- Con số (2–40 bước, 8 phút, 630 giây, 20 phút, 300, 50, 210 giây) giữ nguyên; test `TheNumbersTheCustomerMeets_ArePinned…` ghim chúng: đổi số thì phải sửa test, tức là có người duyệt.

## CI
Đẩy commit mã `7144480`; kiểm CI một lần (run `48746506093`): job "Build và test (Windows)" **không khởi động** (0 bước, kết thúc sau 3 giây), annotation: "The job was not started because recent account payments have failed or your spending limit needs to be increased". Không bấm chạy lại, không tìm cách lách. **Chưa có kết quả CI**: chờ chủ dự án xử lý Billing của tài khoản `Tieudao-dot` rồi bấm Re-run jobs trên run đó và báo kết quả.
