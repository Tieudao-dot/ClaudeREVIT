# Test độc lập B: S1, S2, S3, S6, S7, S11 và tài liệu chung

**Kết luận: ĐẠT trên máy cloud cho cả sáu mã, sau khi sửa hai lỗi S3 (mục dưới). Chưa mã nào chạy trên Revit thật;** S1 vẫn
chỉ là cách sửa thử, chưa chứng minh. Build add-in 2024–2027: 0 lỗi 0 cảnh báo. Test biên dịch ba nền: 0 lỗi. `dotnet test`
net10.0: 6281/6281. Nhánh `rvt/fb-dung-thu-kiem-b`, soát `git diff d782a72 HEAD`.

| Mã | Kết quả | Ghi chú |
| --- | --- | --- |
| S1 | ĐẠT phần mã (chưa chứng minh được lỗi) | IL bản 2024: `newobj ModelCurveArray`, `stloc.s 6`, rồi `ldloca.s 6` đưa vào `NewFootPrintRoof`, tức trình biên dịch không bỏ việc tạo sẵn. Tài liệu ghi trung thực là chưa chứng minh. |
| S2 | ĐẠT (trên Revit giả) | Tường, mái vẫn đúng đường cũ. `SetLayers` theo `RevitAPI.xml` 2024 đưa mọi lớp về lõi, bỏ lớp dày thay đổi và chỉ số lớp kết cấu. Revit có nhận hay không: chưa biết. |
| S3 | ĐẠT sau khi sửa | xem dưới |
| S6 | ĐẠT | Một chỗ chọn (`ParameterNamed`) cho đọc, lọc, bảng trước / sau, ghi. Trùng tên có thông số dùng chung thì vẫn từ chối. Ghi ô khung tên (`VsA6WriteInfo`) và `VsB1` đọc theo tên trên tờ, khung tên, thông tin dự án bằng đường riêng: ngoài phạm vi S6, không đổi. |
| S7 | ĐẠT | Chỉ bỏ đố, tấm kính, thanh lan can, thành phần lồng; bàn, cột trùng tại gốc vẫn bắt. |
| S11 | ĐẠT | `<>`, dấu dở dang, `<<…>>` không khớp gì; cùng tên ở drafting và model thì lấy drafting; `solid` chỉ lấy mẫu có cờ tô đặc. |

## Lỗi tìm được và đã sửa (S3)

| Mức | Lỗi | Sửa | Bài (đỏ trước, xanh sau) |
| --- | --- | --- | --- |
| Trung bình | Đường nét khách chọn (đường phân phòng, đường mô hình) với `to_level` bị `IsDependent` bỏ qua: chép đi, bản sao vẫn thuộc tầng cũ, lệnh báo thành công. Mã trước đợt sửa từ chối. | `SourceOf` từ chối `CurveElement` bằng đúng câu cũ (`LevelCopyPlan.CannotPut`) | `ARoomSeparationLine_IsStillRefused…`, `TheRevitLayer_RefusesACurveTheUserPicked` |
| Trung bình | Cột có đỉnh gắn chính tầng chân (đỉnh = tầng chân + độ lệch) bị gắn đỉnh sang tầng phía trên với độ lệch âm; mã cũ giữ đỉnh ở tầng đích. Vị trí đúng nhưng ràng buộc đổi. | `LevelCopyPlan.ColumnTopStaysOnBase` | `Column_WhoseTopIsItsOwnBaseLevel…` |
| Thấp | Cột: luôn đặt tầng đỉnh trước, độ lệch sau; hạ tầng đỉnh thì đỉnh tạm tụt (chỉ hỏng nếu Revit kiểm ngay lúc đặt: suy đoán) | thứ tự theo `SetTopLevelBeforeOffset` (ý nhánh 12-loi) | `TopLevelAndOffset_…`, `TheRevitLayer_OrdersTheColumnTop…` |

Revit giả đổi theo: đường phân phòng bị từ chối; cột không có tầng phía trên thì đỉnh gắn tầng đích (trước đó Revit giả cho
"chiều cao cố định", khác lớp Revit).

## Phép so khung bao S3 có huỷ oan không

Chỉ so Z đáy và đỉnh, chụp sau khi bản sao đã đứng đúng chỗ, sai số 1 mm, phần tử không có khung bao thì bỏ qua; đổi tầng và
độ lệch không dời hình nên theo suy luận không huỷ oan với tường, cột, sàn, cửa. Rủi ro còn lại (chỉ Revit thật trả lời):
Revit tính lại nối / gắn (tường gắn mái hay sàn, tiết diện sửa tay) làm đỉnh, đáy đổi quá 1 mm khi đổi tầng chân; khi đó cả
lệnh hoàn tác, câu lỗi gợi ý `dz_mm`, mô hình không hỏng. Tường không cửa kiểu đó trước đợt sửa có thể đã chép được. Đề xuất:
giữ nguyên, nếu máy thật huỷ oan thì xét riêng loại phần tử đó.

## Còn lại, không sửa (đều chưa xác minh trên Revit thật)

- Tường: lúc gắn lại đỉnh, `WALL_TOP_OFFSET` còn giá trị cũ một nhịp trước khi đặt lại. Tầng không đều và độ lệch đỉnh âm lớn
  thì đỉnh tạm có thể thấp hơn chân; Revit thường chỉ kiểm lúc Regenerate (giữa hai lần đặt không có). Không đặt được độ lệch
  trước khi tường "Unconnected".
- Sàn: nếu `CopyElements` trả về cả kích thước của phác thảo (không phải đường), `PutOnLevel` sẽ báo "has no base level". Mã
  cũ cũng vậy. Thử đầu tiên khi có máy thật.
- Family có tầng nhưng không có độ lệch ghi được: nay từ chối ("copy it with dz_mm"), trước chỉ đổi tầng. Thu hẹp hành vi,
  bàn giao S234 đã ghi.
- Cửa nếu không nằm trong danh sách id `CopyElements` trả về thì giữ tầng cũ (cao độ đúng). Chưa xác minh.

## Đối chiếu nhánh 12-loi @ 85e2d14 (chỉ đọc, không gộp)

| Điểm | Bản ta | Vì sao |
| --- | --- | --- |
| 1. Thứ tự tầng đỉnh / độ lệch khi chép xuống: tường | Không dính lỗi của họ | Tường bỏ ràng buộc đỉnh (chiều cao cố định) trước khi đổi tầng chân, nên không có bước "đổi tầng đỉnh khi đang ràng". Khi Revit đã tự đổi tầng lúc chép, chiều cao tính từ tầng HIỆN tại của bản chép: không cộng hai lần (`Wall_CopiedDown_…` hai nhánh). Còn một nhịp độ lệch cũ, xem "Còn lại". |
| 1. Như trên: cột | Dính một phần (suy đoán), đã sửa | Đi xuống đổi chân trước nên chân an toàn; cặp tầng đỉnh / độ lệch nay theo thứ tự của họ, so với tầng đỉnh hiện tại của bản chép nên đúng cả khi Revit đã tự đổi. |
| 2. Phác thảo, Opening, family lồng | Không dính | `IsDependent` bỏ qua `Sketch`, `SketchPlane`, `CurveElement`, `Opening` có chủ được chép, family lồng. Trước chỉ có lớp Revit giữ luật này và không bài nào canh: thêm bài tĩnh. Revit giả không trả phác thảo khi chép nên "sàn chép được" chưa được chứng minh bằng chạy. |
| 3. Đường nét khách chọn | **Dính**, đã sửa | bảng lỗi trên |
| 4. 23 bài của họ, phần thuộc S1, S2, S3, S6, S7, S11 | Thêm ca thứ tự tầng đỉnh (viết lại theo `LevelCopyPlan`) | Ca "nhiều tầng phía trên": `LevelCopyPlan_TopLevelFor` đã có; bản ta chủ ý ưu tiên tầng giữ nguyên độ lệch, khác "gần đỉnh nhất" của họ, không phải lỗi. Họ không có ca S2, S6, S7, S11 trong tệp đó; các ca S5, S8, S9, S10, S12 thuộc agent kia. |

Nguồn lấy: ý `SetTopLevelBeforeOffset` và bài thứ tự đỉnh (`LevelCopy.cs`, `SelftestFixAttackTests.cs`), ý từ chối đường nét.

## Bài thử thêm

`Tools/FbDungThu/FbS3AttackTests.cs` (chép xuống, hai tầng gốc một lệnh kèm `dx`, `copies` với `to_level`, cột, đường phân
phòng, canh lớp Revit), `FbKiemBAttackTests.cs` (S6, S7, S11).

Bài test cũ (`git diff d782a72 HEAD -- tests`): không bài nào bị Skip hay xoá; các bài đổi trước / sau đã kê trong bàn giao
S6789, S10-S11 và ứng với đổi hành vi được chốt.

## Cấy lỗi (rồi phục hồi)

| Cấy | Kết quả |
| --- | --- |
| S1 (bỏ tạo sẵn mảng) | bị bắt (chỉ bài đọc mã) |
| S2: bỏ luật sàn / trần; bỏ `NoEndCap`; áp cả cho mái | bị bắt |
| S3: cột cùng tầng; thứ tự đỉnh; chọn tầng giữ đỉnh; phép so cao độ; bỏ qua đường phác; từ chối đường chọn; cửa đi cùng chủ; công thức độ lệch; dịch Z = 0 | bị bắt |
| S3: bỏ vòng đổi tầng cho cửa ở lớp Revit | **lọt**, thêm bài, nay bị bắt |
| S6: ba cấy (luôn rõ, luôn không rõ, không dùng `ParameterNamed`) | bị bắt |
| S7: bỏ lọc; bỏ family lồng | bị bắt |
| S7: tính luật nhưng bỏ kết quả ở lớp Revit | **lọt**, thêm bài, nay bị bắt |
| S11: bỏ khớp không dấu; bỏ cờ tô đặc; đảo drafting / model | bị bắt |

## Tài liệu

- Tham số trong `docs/dung-thu/can-thu-lai.md` và bàn giao S234, S6789, S10-S11 gọi trên Revit giả: không lỗi lược đồ, chỉ
  lỗi vì dữ liệu giả khác (tên tầng, tên loại, id).
- `can-thu-lai.md` dặn build từ `rvt/fb-dung-thu-test`: lúc soát chưa có nhánh đó trên remote; luồng điều phối cần tạo hoặc
  sửa câu.
- Đã sửa hai chỗ nói "đã thấy trên Revit 2024" về việc Revit tự đổi tầng lúc chép: không có bằng chứng máy thật.
- Câu chữ mới: không thêm chữ nào ngoài `cho-duyet.md` (từ chối đường nét dùng câu có sẵn).
- `tools/list` (file thuộc dự án, gói bật): ngoài gói 109.270 / 110.000, gói shop 32.541 / 34.000, tổng 144.263 / 145.000.
  Đợt kiểm này không đổi; tổng còn dư 737 ký tự.

## Chưa kiểm được

Toàn bộ `src/AIchatREVIT.Tools` trên Revit thật (đặc biệt `RevitWriter.FbS3.cs`); test net48, net8.0 chỉ biên dịch.
