# Bàn giao: lỗi dùng thử S10, S11 và cách sửa thử S1 (nhánh `rvt/fb-dung-thu-s10-s11`)

## Kết luận

S10, S11 đã sửa và có bài test trên Revit giả (đỏ trước, xanh sau). S1: đã đưa cách sửa thử, chờ Revit thật
(`fb-dung-thu-s1-nghien-cuu.md`). Chưa lỗi nào được thử trên Revit thật.

Tham khảo nhánh `rvt/fb-dung-thu-12-loi` @ `67bb8c0` (chỉ đọc): cách sửa S1 (giống hệt), ý gỡ lan can trước khi nối tầng
(trùng với bản này), ý khớp tên mẫu tô khi bỏ cặp `< >`. Khác: bản này chụp lan can có trước, không gỡ khi không chung
được một bước Ctrl+Z, và nhận thêm cờ `IsSolidFill`.

## S10. `create_stairs railings:false` vẫn có lan can

- Gốc (đọc mã + selftest): `railings:false` chỉ nghĩa là "không dựng bù"; Revit tự dựng lan can cho cầu thang tạo qua API.
- Sửa (chủ dự án chốt 24/12): chụp id mọi lan can trước khi tạo cầu thang; sau khi chế độ sửa cầu thang đóng, gỡ đúng lan
  can vừa gắn với cầu thang mới (`GetAssociatedRailings`) và không có trong ảnh chụp (`StairsRailingCleanup`), trong một
  Transaction, trước khi nối tầng; cả lệnh bọc `TransactionGroup` (một Ctrl+Z); không thẻ hỏi. Gỡ mà kéo theo cầu thang hay
  lan can có sẵn thì huỷ việc gỡ. `run_steps` dùng nhóm sẵn có của nó.
- `create_spiral_stairs`, `create_sketched_stairs` không có tham số `railings` (có bài test), không đổi.
- `railings` true hay bỏ trống: như cũ.
- **Khi không gỡ được** (Revit không cho scope chạy trong nhóm, hay gỡ lỗi): giữ cầu thang và lan can, kết quả báo rõ
  (`railings_note`). Không huỷ cả lệnh vì cầu thang vẫn hoàn chỉnh, chỉ thừa thứ trước đây vẫn có; huỷ cả lệnh thì nếu Revit
  luôn từ chối, `railings:false` sẽ không tạo được cầu thang nào. Không gỡ thành bước Ctrl+Z riêng vì trái chốt "một bước".
- Chưa chắc (chỉ theo tài liệu hoặc suy đoán):
  - lan can sinh lúc nào: tài liệu gói không nói; gỡ sau khi scope commit (và `Regenerate`) nên bắt được cả hai thời điểm,
    trừ khi Revit sinh muộn hơn nữa;
  - Revit có cho `StairsEditScope` bắt đầu trong `TransactionGroup` không: cùng giả định với đường nối tầng / khoét sàn, chưa
    thử. Nếu `Start` ném lỗi trong nhóm thì `railings:false` sẽ báo lỗi (trước đây chạy được): **cần thử đầu tiên**;
  - nút Hoàn tác trên khung chat đếm đúng một bước cho lệnh cầu thang có nhóm: chưa thử.

## S11. `create_material` không nhận "Solid fill"

- Gốc: `GetFillPatternElementByName` đòi đúng tên "<Solid fill>".
- Sửa: `FillPatternNames`: khớp đúng tên; rồi khớp khi bỏ `< >`; rồi "solid" / "solid fill" lấy mẫu có cờ `IsSolidFill` (cho
  bản Revit ngôn ngữ khác). Mẫu drafting trước mẫu model ở mỗi bước. Mô tả lệnh và `SchemaSamples` dùng "<Solid fill>".
- Tra tên có `< >` ở chỗ khác (chỉ liệt kê, không cùng hàm, không sửa): kiểu nét của `create_detail_items`
  (`ShopAnnotateTools.Style`, khớp đúng tên, nên "Thin Lines" không khớp "<Thin Lines>"); hàm `Style` đó cũng tra loại chữ,
  vùng tô, chi tiết.

## Bài test cũ / bài canh đã đổi

| Bài | Trước | Sau | Lý do |
| --- | --- | --- | --- |
| `SafetyBypassTests.EveryDeleteInTheRevitLayer_…` | danh sách không có `RevitWriter.Lv1L1.cs` | thêm `Delete(own);` | ngoại lệ S10 được giao |
| `Nc3AttackTests.SectionSelfCheck_…` | 3 lời gọi `Delete` | 4, kèm kiểm chỗ mới chỉ gỡ lan can của cầu thang vừa tạo, ảnh chụp trước khi tạo | cùng ngoại lệ |
| `Lv1L1StaticTests.StairsFollowUp_…` | nhóm mở khi nối tầng / khoét sàn; `QueueStairsFollowUp` 3 tham số | thêm `RemoveRailings`, tham số ảnh chụp; thêm kiểm gỡ trước khi nối tầng | một bước Ctrl+Z |
| Revit giả `Lv1L1FillPatterns` | "Solid fill" | "<Solid fill>" | giống Revit thật |

Revit giả tự dựng lan can được mô phỏng bằng `Nc2RailingsPerStairs = 2` trong bài S10; mặc định vẫn 0 (bài cũ về dựng bù).

`tools/list` lõi: 107.579 → 107.658 ký tự (trần 110.000); gói shop không đổi.

## Chờ chủ dự án duyệt (tiếng Anh cho trợ lý đọc, có thể thuật lại cho khách)

| Chữ cũ | Chữ mới | Hiện ở đâu |
| --- | --- | --- |
| "Make sure the stairs have railings: if Revit made none, add them (default true). false = no railings." | "true (default): railings are added if Revit made none. false: no railings, the ones Revit makes are removed." | mô tả `create_stairs` |
| (không có) | "railings_removed": N | kết quả `create_stairs` |
| (không có) | "railings is false, but the railings Revit made for these stairs could not be removed, so they are still there. Tell the user; remove them only if the user asks." | `railings_note` |
| (không có) | "Could not remove the railings Revit made for the stairs: …" | cảnh báo khi gỡ lỗi |
| "Name of an existing fill pattern for the surface (for example \"Solid fill\")." | "Existing fill pattern for the surface, for example \"<Solid fill>\" (< > optional)." | mô tả `create_material` |

Không đổi chữ tiếng Việt. Quyết định tự chọn: giữ cầu thang khi không gỡ được lan can (mục S10).

## Cần thử lại trên Revit 2024 thật (trên bản sao)

1. `create_stairs` `{"base_level":"…","top_level":"…","start":[0,0],"direction_deg":90,"railings":false}`: tạo được, không
   còn lan can, `railings_removed` đúng số, không thẻ hỏi, một Ctrl+Z xoá cả cầu thang. Lan can có sẵn (của thang khác, đứng
   riêng gần đó) còn nguyên. Kiểm thêm nút Hoàn tác trên khung chat.
2. Như trên, bỏ `railings`: vẫn có lan can như cũ.
3. Như 1 kèm `through_levels` (3 tầng): không tầng nào có lan can. Như 1 đặt trong `run_steps` hai bước.
4. `create_material` `{"name":"Thử","surface_pattern":"Solid fill","cut_pattern":"<Solid fill>"}`: tạo được, mẫu đúng.
5. `create_roof`: xem phép thử trong `fb-dung-thu-s1-nghien-cuu.md`.

## Chưa kiểm được

Toàn bộ phần `src/AIchatREVIT.Tools` (chỉ biên dịch bốn đời và canh tĩnh). Test net48 / net8.0 chỉ kiểm biên dịch.
