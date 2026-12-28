# Bàn giao: lỗi dùng thử S2, S3, S4 (mức cao, Revit 2024)

## Kết luận

Ba lỗi đã sửa và có bài test trên Revit giả (đỏ trước khi sửa, xanh sau). **Chưa lỗi nào được thử lại trên Revit thật.**
S4 còn một điểm chưa biết: phần tử thứ 5 mà Revit 2024 sinh cho mỗi sàn là gì; nếu nó không phải đường phác thảo thì lệnh
vẫn tự huỷ, nhưng câu lỗi nay ghi số phần tử theo loại.

Kiểm trên cloud: build bốn đời 0 lỗi 0 cảnh báo; biên dịch test ba nền 0 lỗi; `dotnet test` net10.0 6121 / 6121 ở đợt 1, 6144 / 6144 sau đợt 2 đạt.
`tools/list` không đổi (không sửa mô tả, lược đồ lệnh).

Nguồn API: file `RevitAPI.xml` đi kèm gói NuGet `Nice3point.Revit.Api.RevitAPI` 2024.0.0 (chỉ đọc, không chép vào repo).
`www.revitapidocs.com` và `help.autodesk.com` bị mạng của phiên chặn.

## S2. `create_type` sàn / trần có `layers`

- **Gốc:** `CreateSimpleCompoundStructure` dựng cấu trúc mà sàn, trần không nhận (`EndCap`). Theo tài liệu: sàn và mái
  phải dùng `EndCapCondition.NoEndCap`. Một bản vá công khai của dự án khác (chưa kiểm được) nêu đúng nguyên nhân này.
  Chưa giải thích được vì sao mái vẫn chạy được trên máy thật.
- **Sửa:** chỉ sàn và trần (`LayerStructurePlan`): lấy `GetCompoundStructure()` của loại vừa nhân bản rồi `SetLayers`; loại
  gốc không có cấu trúc (trả null) thì dựng mới và đặt `NoEndCap`. Tường, mái giữ đường cũ.
- **Phần sót lại từ cấu trúc gốc:** theo tài liệu `SetLayers` thay toàn bộ lớp (nên không còn lớp tôn sóng), đưa mọi lớp
  về lõi, bỏ lớp dày thay đổi và chỉ số lớp kết cấu; sau đó đặt lại số lớp vỏ như cũ. Loại mới không đánh dấu "Structural
  Material" (đường cũ cũng không đặt).
- **Test:** `CreateType_FloorAndCeiling_WithLayers_Works`, `LayerStructurePlan_ChangesOnlyFloorAndCeiling`,
  `RevitLayer_UsesTheLayerStructurePlan`.
- **Chưa kiểm:** Revit thật có nhận hay không; trần loại không có cấu trúc (Basic Ceiling) có nhận cấu trúc mới hay không.

## S3. `copy_elements` `to_level` với tường có cửa

- **Gốc (đọc mã):** chép chồng lên bản gốc, đổi tầng tường, còn cửa được bỏ qua nên đứng lại ở tầng cũ, không còn cắt
  tường.
- **Sửa:** chép thẳng với độ dịch Z bằng chênh `ProjectElevation` (`LevelCopyPlan`), mỗi nhóm cùng tầng chân / tầng đỉnh một
  lần chép; rồi đổi tầng và tính lại độ lệch từ vị trí của chính bản chép, nên không phụ thuộc việc Revit có tự đổi độ
  lệch hay tầng. Cửa, cửa sổ đi theo tường nay cũng được đổi sang tầng đích, giữ bệ cửa (`RevitWriter.FbS3.cs`).
- **Đổi hành vi:** nhiều tầng gốc trong một lệnh thì thứ tự `new_ids` theo từng nhóm. Phần tử đổi tầng bằng `LEVEL_PARAM` mà
  không phải sàn, trần (không có độ lệch ghi được) nay báo "copy it with dz_mm instead" thay vì đổi tầng.
- **Test:** `CopyToLevel_WallWithDoor_…` (bỏ bản sửa thì đỏ đúng câu "Can't cut instance"), `LevelCopyPlan_…`,
  `RevitLayer_CopiesToTheLevelThroughThePlan`; bài cũ `CopyElements_ToLevel_…` không đổi, vẫn đạt. Revit giả nay giữ tầng
  riêng cho cửa và kiểm cửa còn cắt đúng tường.
- **Chưa chạy:** toàn bộ `RevitWriter.FbS3.cs` (cột, sàn, trần, family, cửa). Đối chiếu thật duy nhất: chép bằng `dz_mm` 3900
  chạy được (selftest). Tài liệu ghi `CopyElements(doc, ids, XYZ)` không gắn lại chủ: chép riêng một cửa (không chép tường)
  lên tầng khác vẫn đặt trên tường cũ, có thể bị Revit từ chối.

## S4. `create_room_layout` có sàn tự huỷ

- **Gốc:** bộ đếm kế hoạch đếm cả phần tử phụ của phác thảo sàn.
- **Sửa:** bỏ (a) phác thảo, mặt phẳng phác, (b) mọi phần tử thuộc `Sketch.GetAllElements()` (tài liệu: đường mô hình, mặt
  phẳng tham chiếu, kích thước của phác thảo), (c) đường kiểu nét `<Sketch>` (`OST_SketchLines`). Tường, sàn, cửa, phòng,
  đường phân phòng, đường mô hình khách vẽ vẫn đếm. `PlanOvershootAllowed` vẫn 0; `SafetyPolicyGate`, `ApprovalBroker` không đổi.
- **Suy đoán:** 4 trong 5 phần tử thừa là 4 đường phác; phần tử thứ 5 chưa biết. Revit giả cho nó là một đường `<Sketch>`
  ngoài phác thảo.
- **Câu lỗi:** thêm thống kê loại của MỌI phần tử mới (không phân biệt được phần nào thừa), không có tên phần tử.
- **Test:** `RoomLayout_WithFloors_IsNotRolledBack`, `RunSteps_WithAFloorAndACeiling_…`,
  `ExtraElements_StillRollBack…`, `SketchHelpers_…`, `RevitLayer_CountsWithTheSketchRule…`.

## Đợt 2: so với nhánh song song `rvt/fb-dung-thu-12-loi` @ `67bb8c0` (chỉ đọc)

Đã gộp `origin/rvt/fb-dung-thu` (S6–S9) trước khi làm. Mỗi chỗ lấy về có bài đỏ trước, xanh sau.

| Điểm | Lấy / sửa gì | Nguồn | Bài |
| --- | --- | --- | --- |
| S3: kiểm sau khi gắn tầng | Khung bao ngay sau khi chép so với sau khi gắn tầng; lệch quá `PointToleranceMm` thì huỷ cả lệnh. Đối chiếu cả đáy lẫn đỉnh (nhánh kia chỉ đáy). Cùng câu báo | nhánh song song | `CopyToLevel_ACopyThatLosesItsHeight_…`, `RevitLayer_ChecksTheHeightAfterAttaching` |
| S3: Revit tự đổi tầng lúc chép (chú thích mã nhánh kia nêu với tường, cửa; chưa có bằng chứng từ máy thật) | Công thức cũ đã đúng (độ lệch tính từ tầng HIỆN tại của bản chép, không cộng hai lần): bài kiểm xanh sẵn. Sửa thêm: family, sàn, trần đã được Revit gắn đúng tầng thì không đòi thông số độ lệch nữa | tự kiểm | `…AlreadyRelevelsTheCopy_…` (xanh sẵn), `…AlreadyAttached_NeedsNoOffsetParameter` |
| S3: tầng đỉnh khi các tầng không đều | Trước: chỉ nhận tầng đúng cao độ, không có thì tường bỏ ràng buộc đỉnh, cột gắn tầng đích. Nay: tầng đúng cao độ trước; không có thì tầng phía trên tầng đích gần đỉnh nhất, bù độ lệch (đỉnh, chiều cao không đổi). Khác nhánh kia: (a) ưu tiên tầng giữ nguyên độ lệch đỉnh, không chỉ tầng gần đỉnh thật; (b) phía trên không có tầng nào thì tường thành chiều cao cố định, cột gắn tầng đích (nhánh kia để đỉnh ở tầng cũ, thấp hơn chân) | `LevelCopy.TopLevelFor` | `LevelCopyPlan_TopLevelFor`, `…UnevenLevels_…` |
| S4: luật đếm | Nhánh kia: phác thảo, mặt phẳng phác, `OST_SketchLines`. Giữ thêm `Sketch.GetAllElements()` nhưng **thu hẹp còn `CurveElement`**, nên tường, sàn, cửa không thể lọt dù Revit trả gì. Giữ vì nét phác có kiểu nét khác `<Sketch>` (nếu có) vẫn bỏ được | tự xét | `SketchMembers_OnlyCurvesAreSketchHelpers` |
| S8: Revit từ chối lúc xoá | `RevitWriter.Delete` bắt `ArgumentException`, báo câu rõ. Không đổi việc hỏi, không đường xoá mới, `SafetyBypassTests` không sửa | nhánh song song | `Delete_RefusedByRevit…`, `RevitLayer_TurnsARefusedDeletion…` |

**Sau test độc lập (`fb-dung-thu-test-b.md`):** cột có đỉnh gắn chính tầng chân giữ đỉnh ở tầng đích (không nhảy sang tầng
trên); tầng đỉnh và độ lệch của cột đặt theo thứ tự không làm đỉnh tụt tạm thời; đường nét khách chọn (đường phân phòng, đường
mô hình) lại bị từ chối với `to_level` như trước đợt sửa.

**Giới hạn có từ trước (không sửa):** chép lẫn phần tử đã ở tầng đích (không dời ngang) thì bản sao của nó nằm chồng lên
gốc, trước và sau đợt này như nhau (chỉ khi MỌI phần tử đã ở tầng đích lệnh mới từ chối). Dầm vẫn bị từ chối "no base level".

## Chờ chủ dự án duyệt

| Chữ cũ | Chữ / con số mới | Hiện ở đâu |
| --- | --- | --- |
| (không có) | " New elements by category: Walls 4, Floors 1, …." (tối đa `ToolLimits.MaxListItems` loại; loại không đọc được: "(unknown category)") | nối sau câu "The command created N elements but its approved plan listed only M…" (trợ lý đọc, có thể thuật lại) |
| "Revit reported an error while running delete_elements: …" (câu thô của Revit) | "Revit does not allow one or more of these elements to be deleted on their own (…). The whole command was rolled back; nothing was deleted. Delete the elements one by one to find which, or delete the element that contains them if the user wants that." | `delete_elements`, `run_steps` (trợ lý đọc) |
| (không có) | "… did not keep its height when it was put on <tầng>; copy it with dz_mm instead. The whole command was rolled back; nothing was changed." | `copy_elements to_level` (trợ lý đọc) |
| (không có) | nhãn "Offset", "Base Offset" trong câu có sẵn "Revit did not accept \"…\" for the new …" | lỗi của `copy_elements to_level` |

## Cần thử lại trên Revit 2024 thật (trên bản sao)

1. `create_type` `{"kind":"floor","name":"ST sàn 120","based_on":"Floor: Concrete 6\"","layers":[{"material":"Concrete, Cast-in-Place gray","thickness_mm":120,"function":"structure"}]}`
   → tạo được, Edit Structure thấy một lớp 120. Thử thêm với `based_on` là sàn có tôn sóng (deck) và nhiều lớp vỏ.
2. `create_type` `{"kind":"ceiling","name":"ST trần 50","based_on":"Compound Ceiling: 5/8\" GWB on Metal Stud","layers":[{"material":"Gypsum Wall Board","thickness_mm":50,"function":"structure"}]}`
   → tạo được; thử thêm `based_on` là một Basic Ceiling.
3. `copy_elements` `{"element_ids":[<tường có cửa, cửa sổ>],"to_level":"Tầng 2"}` → thành công; cửa, cửa sổ ở tầng 2, bệ cửa
   như cũ; đỉnh tường lên tầng 3 (hoặc giữ chiều cao); Ctrl+Z một lần mất hết. Thử thêm: cột, sàn có độ lệch, trần, đồ đạc,
   một lệnh có phần tử ở hai tầng gốc.
4. `create_room_layout` `{"level":"Tầng 1","floors":true,"rooms":[{"name":"A","x_mm":30000,"y_mm":0,"w_mm":4000,"h_mm":3000}]}`
   → không bị huỷ. Nếu vẫn huỷ: chép nguyên câu lỗi (đã có thống kê loại).
5. `run_steps` gồm `create_floor` rồi `create_ceiling` → không bị huỷ.
