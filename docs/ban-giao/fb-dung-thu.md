# Sửa lỗi của đợt dùng thử bản 26.12.6

Nhánh `rvt/fb-dung-thu-12-loi` (test: `rvt/fb-dung-thu-12-loi-test`), tách từ `rvt/ve-shop` @ `cc9d1a9`, đã gộp quy tắc `0748660`. Chủ dự án dặn 24/12/2026: "bắt đầu fix các lỗi còn lại cho tớ
ở thread này. quy tắc làm việc như quy tắc dùng cho cả dự án nhé". Danh sách lỗi: `docs/dung-thu/selftest-26-12-6.md`.

Cùng lúc đó thread "Sửa lỗi dùng thử" sửa trùng S2 đến S9 trên `rvt/fb-dung-thu` (`7a1b929`) và ba nhánh con `-s234` (`dd4bdf4`), `-s5` (`d71732b`), `-s6789`
(`67212b6`). Bản này không gộp các nhánh đó, chỉ đọc và lấy ý: `run_steps` kiểm phần tử không xoá được trước mọi thẻ; bỏ phần phụ Revit chép kèm khi
chép sang tầng; S2 chỉ đụng sàn và trần; bảng giả thuyết và phương án A của S5.

**Chưa chạy trên Revit thật.** S1 chỉ coi là xong khi vẽ được mái trên Revit 2024.

## Đã làm

| Mã | Chỗ sửa |
| --- | --- |
| S1 | `RevitWriter.Nc2.cs`: `var modelCurves = new ModelCurveArray();` trước `NewFootPrintRoof(…, out modelCurves)` |
| S2 | `RevitWriter.Lv1L1.cs`: `structure.EndCap` lấy theo loại gốc, chỉ cho sàn và trần (tài liệu `EndCapCondition`: sàn và mái phải là `NoEndCap`); tường, mái đang chạy nên không đụng |
| S3 | `RevitWriter.cs`: `Copy` sang tầng chép theo Z bằng chênh cao, rồi `AttachToLevel`; tầng giữ đỉnh chọn ở `Tools.Core/LevelCopy.cs`; đáy bản sao lệch quá `PointToleranceMm` thì huỷ cả lệnh |
| S4 | `RevitBackend.Lv1At.cs`: `ModelElementIds` dùng chung bộ lọc `IsUserVisible` với thẻ xoá (bỏ sketch, mặt phẳng sketch, nét sketch) |
| S6 | `RevitBackend.M1.cs`, `M1Parameter.CountAmbiguous`: các thông số có sẵn trùng tên tính là một, đọc bằng `LookupParameter` |
| S7 | `RevitCompat.IsPartOfAnother`, `Nc5Placed.IsPart` |
| S8 | `ElementInfo.CanDelete` (`DocumentValidation.CanDeleteElement`), `EditTools.RefuseLocked` kiểm trước khi hỏi, `run_steps` kiểm mọi bước xoá trước thẻ đầu tiên; Revit vẫn từ chối lúc xoá thì báo rõ, hoàn tác |
| S9 | `RevitWriter.Lv1L2.cs`, `RoomTools.cs`: gỡ phòng diện tích 0 vừa tạo, trả `skipped_areas`; mọi phòng đều diện tích 0 thì lỗi và hoàn tác như cũ |
| S10 | `StairsRequest.RemoveRailings`, `RevitWriter.Lv1L1.cs` `RemoveOwnRailings`: chạy trước khi nối tầng, trong `TransactionGroup` của lệnh |
| S11 | `Tools.Core/FillPatternNames.cs` |
| S12 | `Tools.Core/ErrorJournal.cs` → `logs\errors.log` (cùng giới hạn cỡ, số file và bộ che chữ với nhật ký lệnh). `ToolException.Diagnostic`: ghi chú chỉ dành cho nhật ký này |

## S5: thẻ hỏi tự thành "Không"

Mới điều tra, **chưa đổi hành vi**; thuộc cổng an toàn nên chờ chủ dự án chọn. Thẻ không tự thành "Đồng ý" ở đường nào.

Đã loại trừ: bấm đúp hay bấm lạc trên nút (nút bỏ qua 0,5 giây đầu, hai lần gặp chỉ 55 và 109 ms). Ba chỗ nghi, chưa chứng minh:

| | Nghi | Phương án | Mã trong `errors.log` nếu đúng |
| --- | --- | --- | --- |
| a | `ApprovalHost.EnsureChatPaneShown` hỏi `IsShown()` ngay sau `Show()`, Revit chưa kịp báo là đã hiện: không có thẻ nào lên, không dấu vết | Chờ ngắn rồi hỏi lại, vẫn chưa hiện thì "Không" như cũ | `chat_pane: …`, `chat_pane_not_shown` |
| b | Cửa sổ thẻ gắn vào cửa sổ do Windows đoán (`Process.MainWindowHandle`), có lúc là một cửa sổ tạm của Revit; cửa sổ tạm mất thì thẻ mất theo | Dùng `UIApplication.MainWindowHandle` do Revit đưa | `card_window_failed`, `card_window_closed_from_outside` |
| c | Vòng chờ thoát sớm, hoặc một phím Esc lạc (Esc không bị khoá 0,5 giây đầu) | Theo mã ghi được | `wait_error`, `wait_ended_without_answer after N ms`, `closed_by_esc_or_x after N ms` |

Thêm một điểm sai nhìn thấy được: khi không ai bấm, trợ lý vẫn được báo là khách đã từ chối. Phương án A (thread kia đề xuất): vẫn là "Không", nhưng báo trợ lý
"thẻ không hiện hoặc không chờ được, chưa đổi gì, khách không từ chối", cho gọi lại tối đa một lần; thẻ mới vẫn phải bấm.

Mọi lần "Không" không do bấm nút trên thẻ đều ghi một mã lý do. Bấm nút "Không" thì không ghi.

## Cách test

`tests/AIchatREVIT.Tests/Tools/DungThu/SelftestFixTests.cs` (45 bài), test độc lập thêm 23 bài ở `SelftestFixAttackTests.cs` (`docs/ban-giao/fb-dung-thu-test.md`). Revit giả thêm các điểm chặt hơn ở `FakeRevit.DungThu.cs`; mỗi điểm ghi đã đối chiếu
Revit thật hay suy đoán. S1, S2 và phần gắn tầng của S3 chỉ canh được bằng cách đọc mã nguồn: giữ cho cách sửa không bị gỡ mất, không chứng minh Revit chấp nhận.

Bài canh cũ đổi nội dung, đúng phạm vi đã duyệt:

| Bài | Đổi | Vì sao |
| --- | --- | --- |
| `SafetyBypassTests.EveryDeleteInTheRevitLayer_IsAKnownOne_…` | thêm hai lời gọi `Delete(ownRailings)`, `Delete(emptyRooms)` | S9, S10 đã duyệt; `SelfCreatedDeletes_…` canh rằng id chỉ lấy từ thứ lệnh đó vừa tạo |
| `Nc3AttackTests.SectionSelfCheck_IsTheOnlyOtherDelete_…` | đếm 4 thay vì 2, nêu đích danh hai lời gọi mới | như trên |
| `Lv1L1StaticTests.StairsFollowUp_…` | điều kiện mở nhóm thêm `RemoveRailings`; thêm canh gỡ lan can đứng trước nối tầng | S10 |
| `Lv1L2Tests.CreateRooms_Auto_…` | phòng diện tích 0: từ "huỷ cả lệnh" sang "bỏ riêng phòng đó" | S9; ca mọi phòng diện tích 0 vẫn huỷ có bài riêng |

Kết quả (sau test độc lập và hai sửa cuối: che chữ `errors.log`, từ chối đường nét ở `to_level`): net10.0 6164/6164; add-in 2024, 2025, 2026, 2027 build 0 lỗi 0 cảnh báo.

CI mức thường xanh trên `85e2d14`: lần chạy `51620676851` (build Revit 2024, net48 6151 + 3 bài). Gọi chạy tay vì nhánh test trỏ vào commit đã có. Chưa có lần chạy đủ;
phải có một lần xanh trước khi giao bản.

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | S3: đỉnh bản sao bám tầng phía trên tầng đích gần đỉnh nhất, bù độ lệch để không dời | hình đúng cả khi các tầng cao không đều |
| 2 | S3: phần tử không có thông số độ lệch thì báo lỗi, khuyên chép bằng `dz_mm` | không để bản sao nằm sai chỗ mà không báo |
| 3 | S8: danh sách có một phần tử không xoá được thì từ chối cả lệnh | giữ luật "một lệnh, một kết quả"; trợ lý gọi lại được ngay vì có id |
| 4 | S12: không ghi câu báo lỗi của Revit | câu đó có thể chứa tên loại, tên tầng, tên file |
| 5 | S12: chưa đưa `errors.log` vào gói báo lỗi | phải đổi chữ khách thấy, chờ duyệt |

## Chờ chủ dự án duyệt

Không có con số mới khách gặp. Câu chữ mới đều là tiếng Anh cho trợ lý đọc; dòng tiếng Việt mới duy nhất là dòng đầu của `errors.log`:
"Nhật ký chẩn đoán lỗi AIchatREVIT: thời điểm | tiến trình Revit | việc | lệnh | loại lỗi và vị trí trong mã. Không ghi câu báo lỗi, tham số, tên file,
đường dẫn, nội dung chat hay tài khoản."

## Giới hạn, chưa kiểm được

- Mọi phần trong `src/AIchatREVIT.Tools` và cửa sổ thẻ chưa chạy trên Revit thật. Checklist: `docs/checklist-fb-dung-thu.md`.
- `copy_elements` sang tầng còn từ chối dầm (đọc nhầm là không có tầng chân); chọn lẫn phần tử đã ở tầng đích thì bản sao của nó nằm chồng lên gốc. Có từ trước.
- S3 kiểm cao độ đáy bản sao, không kiểm đỉnh. S8: chế độ Xem trước của `run_steps` không kiểm phần tử khoá.
- S10: gỡ lan can hỏng thì cầu thang vẫn được tạo, kèm cảnh báo (không huỷ cả lệnh).
- Q1 đến Q5 của danh sách chưa làm.
