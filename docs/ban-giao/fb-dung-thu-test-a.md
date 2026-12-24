# Test độc lập lỗi dùng thử, nhóm A (S4, S5, S8, S9, S10, S12)

**Kết luận: sáu mã đều ĐẠT trên máy cloud, sau khi sửa bốn chỗ tìm được. Chưa mã nào chạy trên Revit thật.**

Nhánh `rvt/fb-dung-thu-kiem-a`, soát `git diff d782a72`. Agent test không viết phần được test.

Kiểm sau lần sửa cuối (`675e579`): build Revit 2024–2027 0 lỗi 0 cảnh báo; biên dịch test ba nền 0 lỗi; `dotnet test` net10.0
6261 / 6261 đạt. `tools/list` không đổi (không sửa mô tả hay lược đồ lệnh).

| Mã | Kết quả | Ghi chú |
| --- | --- | --- |
| S4 | ĐẠT | Luật "tạo thừa thì huỷ" còn nguyên. Lớp đếm Revit chỉ kiểm bằng đọc mã; hiệu năng chưa đo |
| S5 | ĐẠT | Không tìm được đường nào từ "chưa hỏi được" sang đồng ý, hay hạ bộ đếm cộng dồn |
| S8 | ĐẠT sau sửa | Lỗi 1 |
| S9 | ĐẠT | |
| S10 | ĐẠT sau sửa | Lỗi 4 |
| S12 | ĐẠT sau sửa | Lỗi 2, 3 |

## Lỗi tìm và sửa

| # | Mức | Lỗi | Sửa | Bài |
| --- | --- | --- | --- | --- |
| 1 | Trung bình | S8: bước xoá của `run_steps` trộn id thật với `$tên.ids[0]` lọt lần kiểm sớm: khách thấy thẻ kế hoạch rồi mới báo không xoá được (đã đỏ trước khi sửa) | Kiểm mọi số ghi thẳng trong mọi bước xoá | `S8_ADeleteStepMixing…` |
| 2 | Thấp | S12: `ParamName` do bên ngoài đặt là tên file hay tên miền (`NhaKhachBinh.rvt`) được ghi vào `errors.log` và gói báo lỗi (đã đỏ) | Tên tham số không dấu chấm, dưới 32 ký tự; còn lại ghi `?`. Bộ lọc gói báo lỗi cùng luật | `S12_AParameterName…`, `S12_ALongToken…` |
| 3 | Thấp | S12: `errors.log` không qua bộ che chữ lúc ghi | Cả khối qua `SensitiveText.RedactKeepingLongNames` (như `Redact`, bỏ luật "dãy từ 32 ký tự" vì nó xoá mất tên như `ModificationOutsideTransactionException`); che hỏng thì không ghi | `S12_TheWholeBlock…`, `S12_TheRedactor…` |
| 4 | Thấp | S10: nếu Revit từ chối gỡ lan can, cảnh báo gửi trợ lý nói "cả lệnh đã hoàn tác" trong khi cầu thang vẫn được tạo (đọc mã; trợ lý có thể vẽ lại thành hai cầu thang) | Câu riêng "Revit refused to delete them." | `S10_AFailedRemoval…` (đọc mã) |

## Bài thử thêm

`tests/AIchatREVIT.Tests/Tools/FbDungThu/KiemATests.cs`: S5 (mọi tổ hợp phần sửa + thẻ kế hoạch hụt không hạ bộ đếm; lệnh
chen lúc thẻ mở; đếm lại sau một lần hỏi được), S8, S9 (lỗi sau khi xoá và đánh số thì mô hình như cũ; một Ctrl+Z; bước sau
của `run_steps` chỉ thấy phòng được giữ), S10, S12 (lỗi không đọc được; file bị khoá; lồng 5000 tầng, 5000 lỗi song song).

## Cấy lỗi (22 chỗ, gỡ hay đảo cách sửa rồi phục hồi)

- Bắt ngay: 17. Gồm bỏ từng lần kiểm xoá; chưa hỏi được thành đồng ý (38 bài đỏ); bộ đếm, suất xuất; luật phác thảo;
  phòng có trước; lan can có trước; ghi lỗi đã lường trước; bộ lọc gói.
- Lọt lúc đầu, đã thêm bài, cấy lại thì đỏ: không xoá dấu "đã hụt" (S5); đảo luật phác thảo ở lớp Revit (S4); bỏ kiểm
  "Delete kéo theo cầu thang / lan can cũ" (S10); thu hẹp `try` khi đọc `ParamName` (S12).
- Vẫn lọt, không phải lỗ hổng: bỏ chốt `_diagnosed`. Trên mọi đường hiện có lần dựng sau ghi đè lần trước nên vẫn ghi
  một lần.

## Bài canh cũ bị sửa

Không bài nào bị xoá, Skip hay nới hạn chờ. `CommandLogTests` (thêm trường `Cards`, thêm kiểm kiểu), `FileAtSendTests`
(đổi câu mong đợi khi khung chat không hiện), `Lv1L1StaticTests` (thêm điều kiện), `Lv1L2Tests` (hành vi theo chốt 24/12;
ca mọi vùng diện tích 0 có bài mới), `SafetyBypassTests` (+2 chỗ xoá theo chốt), `Nc3AttackTests` (2 → 4 lời gọi `Delete`,
kèm kiểm nguồn id), `SchemaSamples` (`<Solid fill>`).

## Đã kiểm, không thấy vấn đề

- S4: tường, sàn, cửa, phòng, đường mô hình khách vẽ, đường phân phòng không rơi vào luật bỏ (chỉ phác thảo, mặt phẳng
  phác, nét `<Sketch>`, đường thuộc phác thảo).
- S5: mọi giá trị lý do (kể cả lạ) và nút ngoài tầm là "Không"; Không / Esc / Dừng / hết giờ không gợi ý thử lại; thử lại
  đi qua thẻ đầy đủ; `run_steps` giữ nghĩa "chưa hỏi được".
- S9: phòng có trước không bị bỏ hay đổi số; số đánh lại không trùng tạm thời.
- S10: lan can có trước không bị gỡ; `railings:false` kèm `railing_type` không dựng lan can; trong `run_steps` một Ctrl+Z.
  `Delete` kéo theo nhiều id hơn là bình thường với lan can (tay vịn, trụ); phần tử có từ trước không thể phụ thuộc vào
  lan can vừa sinh, và cầu thang, lan can cũ được kiểm lại.

## Đối chiếu nhánh 12-loi @ 85e2d14

Chỉ đọc (`git diff 67bb8c0 85e2d14`, `docs/ban-giao/fb-dung-thu-test.md`, `SelftestFixAttackTests.cs`); không gộp, không đẩy.

| Điểm | Bản này dính? | Vì sao |
| --- | --- | --- |
| 1. Đọc lỗi lạ làm mất câu trả lời | Không (phần chẩn đoán) | `Capture` nằm trọn trong `try`, không đọc `Message`, `Data`, `StackTrace` của lỗi; nơi gọi cũng bọc `try`. Thêm bài với lỗi mà bốn thuộc tính đều ném |
| 2. `errors.log` không qua bộ che | **Có** | Đã sửa (lỗi 3) |
| 3a. Gỡ lần kiểm sớm mà test vẫn xanh | Không | Cấy lỗi M1 đỏ 3 bài |
| 3b. Xem trước của `run_steps` không báo phần tử khoá | **Có** | Xem trước chỉ liệt kê bước; `delete_elements` gọi riêng thì có báo. Để làm giới hạn (đổi là đổi hành vi) |
| 3c. Thẻ "ghi vào file này?" hiện trước lần kiểm | **Có** (chỉ `run_steps`) | Để nguyên: hỏi file trước rồi mới xét phần tử của file đó; không hỏi xoá |
| 3d. Bước trước làm đố hết khoá mà lần kiểm sớm vẫn từ chối | **Có** | Giới hạn; sau lỗi 1 áp cả bước trộn tham chiếu |
| 4. Gỡ lan can hỏng: giữ cầu thang, có bài | Có bài sẵn | `S10_WhenTheyCannotBeRemoved…`; thêm bài canh "không phải việc bắt buộc" và sửa câu báo (lỗi 4) |
| 5. 23 bài tấn công của họ (phần S5, S8, S9, S10, S12) | Thiếu vài ca | Viết lại vào `KiemATests` (theo ý của `SelftestFixAttackTests`): id khoá lặp hai lần; bước xoá tốt trước bước khoá không được hỏi; một Ctrl+Z trả mô hình S9; `railing_type` kèm `railings:false`; lỗi không đọc được. Ca trả lời lạ, Dừng khi thẻ mở, tên file trong câu báo đã có sẵn. Ca S3 thuộc agent kia |

## Còn lại (không sửa)

- S10: nếu Revit huỷ riêng việc gỡ lúc commit, kết quả có thể vẫn ghi `railings_removed` dù lan can còn (kèm
  `railings_note` "could not be removed"). Đọc mã, chưa dựng lại.
- S12: tên tham số trông như một từ thường (không dấu chấm, dưới 32 ký tự) vẫn được ghi, kể cả khi bên ngoài nhét tên
  riêng vào đó. `ToolErrors.Unexpected` vẫn đọc `ex.Message` (có từ trước): lỗi mà `Message` ném thì câu trả lời của lệnh
  hỏng. Lỗi bất ngờ bọc sâu hơn 8 lớp không được ghi.
- S4: `ModelElementIds` nay gom cả danh sách phần tử và hỏi từng phác thảo, gọi hai lần cho lệnh có kế hoạch tạo mới; chưa
  đo trên mô hình lớn.
- S5: "thử lại một lần" chỉ là lời dặn trợ lý, cổng không chặn lần sau (lần sau vẫn phải qua thẻ).

## Chờ chủ dự án duyệt (tiếng Anh, trợ lý đọc)

| Chữ cũ | Chữ mới | Hiện ở đâu |
| --- | --- | --- |
| "…cannot be deleted on their own…The whole command was rolled back; nothing was deleted…" (trong cảnh báo gỡ lan can) | "Could not remove the railings Revit made for the stairs: Revit refused to delete them." | cảnh báo của `create_stairs` |

## Chưa kiểm được

Toàn bộ `src/AIchatREVIT.Tools`, `Addin`, WPF (chỉ biên dịch và đọc mã); test net48 / net8.0 chỉ biên dịch.
