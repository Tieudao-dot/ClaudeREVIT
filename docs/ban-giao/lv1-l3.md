# Bàn giao: đợt LV1, luồng L3 "Nhìn 3D" (`set_view_3d`, `get_view_image` nhiều góc, `create_views` 3D đặt sẵn, `inspect_element`)

Nhánh `rvt/lv1-l3-nhin-3d`, tách từ `origin/rvt/lv1-0-nen-test` (`96c2406`), gộp `origin/rvt/quy-tac-lam-viec`. Soạn 11/12/2026.
**Chưa chạy trên Revit thật** (cloud không có Revit): mọi hành vi Revit API (hướng nhìn của máy ảnh, hộp cắt, ẩn nhóm, ảnh xuất ra) chỉ kiểm bằng Revit giả và
đọc chữ ký hàm trong gói `Nice3point.Revit.Api.*` của cả bốn đời. Cậu thử theo phần "Luồng L3" của `docs/checklist-lv1.md`.

## Đã làm

| Lệnh | Loại | Việc |
| --- | --- | --- |
| `set_view_3d` (mới) | ghi view | tạo (`create:true`) hoặc chỉnh một view 3D: góc `preset` (`iso_ne`, `iso_se`, `iso_sw`, `iso_nw`, `top`, `front`, `back`, `left`, `right`), phối cảnh `perspective {eye, target}` (mm), hộp cắt `section_box` (`levels` / `element_ids` / `min`+`max`, `margin_mm`) hoặc `section_box_off`, ẩn / hiện nhóm `hide` / `unhide` (14 nhóm: mái, trần, sàn, tường, cửa đi, cửa sổ, cột, dầm, thang, lan can, đồ đạc, phòng, trục, tầng), `style` (wireframe, hidden_line, shaded, shaded_edges, realistic) |
| `get_view_image` (nâng) | đọc | thêm `angles` (tối đa 4 góc 3D của cả mô hình một lệnh), `level` (hộp cắt theo tầng), `hide` (ẩn nhóm để nhìn vào trong); nhiều ảnh trong một kết quả |
| `create_views` (nâng) | ghi view | view loại `3d` nhận `angle` (cùng chín tên góc); góc đặt trong cùng bước ghi (một Ctrl+Z) |
| `inspect_element` (mới) | đọc | một phần tử: nhóm, tầng gốc / đỉnh, hộp bao ba chiều (mm, có Z) và kích thước, thể tích (m³), số mặt, mặt lớn nhất (m², pháp tuyến), phần tử nối hình học (kèm bên nào cắt bên nào), phần tử cắt / bị cắt (khối cắt), vật liệu |

Mã:
- `src/AIchatREVIT.Tools.Core/View3DGeometry.cs`: `Vec3`, `ViewBox3`, `View3DAngles` (hình học thuần của máy ảnh: hướng nhìn, hướng lên, vị trí mắt; không Revit).
- `Groups/View3DTools.cs` (`set_view_3d` + hàm dùng chung: tham số điểm 3D `[x, y, z]`, hộp cắt, nhóm ẩn), `Groups/InspectTools.cs`, `Groups/Lv1L3Tools.cs` (nhóm `lv1-l3-nhin-3d`, chỗ giữ `// lv1-l3:` ở `ToolGroups.cs`).
- `Groups/ViewImageTools.Lv1L3.cs` (phần `partial` của `get_view_image` cho `angles`), `ViewImageTools.cs` (thêm tham số, tách hàm `Capture` để dùng lại), `Groups/ViewTools.cs` (thêm `angle`).
- `Backend.Lv1L3.cs` (giao diện `IRevitBackend` / `IRevitWriter` mới và các DTO), `ToolLimits.Lv1L3.cs` (mọi con số).
- Revit thật: `src/AIchatREVIT.Tools/RevitWriter.Lv1L3.cs` (`SetLv1L3View3D`, chụp góc tạm), `RevitBackend.Lv1L3.cs` (hộp bao, `InspectLv1L3Element`, `ExportLv1L3Angle`).
  API dùng (cùng chữ ký ở cả bốn đời, kiểm `RevitAPI.xml` của gói 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0): `View3D.CreateIsometric / CreatePerspective / SetOrientation / SetSectionBox /
  IsSectionBoxActive / IsLocked / IsPerspective / GetOrientation`, `ViewOrientation3D(eye, up, forward)`, `View.SetCategoryHidden / CanCategoryBeHidden / DisplayStyle`,
  `Document.ExportImage`, `JoinGeometryUtils.GetJoinedElements / IsCuttingElementInJoin`, `InstanceVoidCutUtils`, `SolidSolidCutUtils`, `Element.GetMaterialIds`. Không cần `RevitCompat.Lv1L3.cs`.
- Nhiều ảnh trong một kết quả MCP: `McpToolResult.Images` (giữ `Image` là ảnh đầu), `ToolCallExtras.AttachImages / TakeImages` (giữ `AttachImage` / `TakeImage` cũ).

### An toàn (giữ nguyên, kiểm bằng test)
- `set_view_3d` là lệnh ghi: `ToolContext.Write`, một phần tử, cổng an toàn như mọi lệnh ghi; sửa view có sẵn thì khai id view để kiểm workshared; không tham số kiểu confirm / force / skip; không xoá gì.
  View bị khoá (`IsLocked`) bị từ chối kèm gợi ý; nhóm không ẩn được (view mẫu khoá) ghi vào `skipped`, phần còn lại vẫn làm.
- `get_view_image angles`: `ViewImagePolicy` và `IImageConsent` **không đổi**. Hỏi MỘT lần cho cả lệnh (`ImageConsentRequest.ViewName` = `3D: iso_ne, top, …`), mỗi góc đếm một ảnh
  (`CountImage` từng ảnh), vẫn tối đa 5 ảnh mỗi lượt (`ToolLimits.MaxImagesPerTurn` không đổi). Xin nhiều góc hơn số ảnh còn lại thì báo lỗi **trước** khi hỏi. Không thể bỏ hỏi bằng tham số.
  Chụp hỏng ở góc thứ N (N > 1): giữ N − 1 ảnh đã chụp (đã đếm) và ghi `stopped`; hỏng ngay góc đầu thì báo lỗi, không đếm ảnh nào.
- Chụp góc: mỗi góc dựng view 3D tạm trong **Transaction tạm luôn huỷ** (cùng cơ chế `WriteScope.ExportTemporaryTransaction` của xuất IFC): mô hình và danh sách view không đổi, không có bước Ctrl+Z.
  Không đi qua cổng ghi vì không đổi mô hình; việc hỏi người dùng là cổng của lệnh này.
- `inspect_element`: chỉ đọc, không Transaction; mọi danh sách có trần (`ToolLimits.MaxInspectJoined` 30, `MaxInspectCuts` 30, `MaxInspectMaterials` 10) kèm tổng số; kết quả luôn JSON hợp lệ dưới 40 000 ký tự.

### File dùng chung đã sửa (ghi để bước gộp gỡ chồng)
| File | Sửa | Lý do |
| --- | --- | --- |
| `Groups/ViewImageTools.cs` | `partial`; thêm 3 tham số; tách `Capture` thành hai hàm | `get_view_image angles` |
| `Groups/ViewTools.cs` | thêm `angle` (schema, đọc, chạy, kết quả) | `create_views` 3D đặt sẵn |
| `ToolService.cs` (`ToolCallExtras`) | thêm `AttachImages`, `TakeImages`; ghép nhiều ảnh | nhiều ảnh một kết quả |
| `AIchatREVIT.Mcp/McpTools.cs` | `McpToolResult` giữ danh sách ảnh | như trên |
| `ToolGroups.cs` | chỗ giữ `// lv1-l3:` + 1 dòng đăng ký | nhóm mới |
| `OnDemandTools.cs` | thêm `inspect_element`, `set_view_3d` vào lời dặn | test đòi |
| Test: `Nc0ChoCamTests`, `Nc0KiemLaiTests` | nhận chỗ giữ `// lv1-<luồng>:` và tên nhóm `lv1-<luồng>-…` | chỗ giữ của đợt LV1 chưa có |
| Test: `NcTongTests`, `MtTests`, `MGopATests`, `MGopBTests`, `Dot2Tests`, `NcGop4Tests` | cộng thêm `Lv1Registry` (số lệnh của nhóm `lv1-…`), bỏ nhóm `lv1-…` khỏi phép so "nằm cuối" | các test này viết cứng "50 lệnh", "36 lệnh ghi", "lệnh lượt B nằm cuối" |
| Test: `M0StaticTests` | thêm `RevitBackend.Lv1L3.cs` vào danh sách file được dùng `ExportTemporaryTransaction` | chụp góc tạm |
| Test: `ToolBehaviorTests`, `Nc6ViewImageTests`, `SchemaSamples.Nc6.cs` | mẫu `inspect_element` ở mô hình trống; danh sách tham số `get_view_image` | tham số mới |
| `CLAUDE.md`, `README.md`, `docs/tong-quan.md` | số lệnh 50 (13 đọc, 37 ghi / xuất), mục L3 | `TtbTests` đòi số lệnh khớp |

Các luồng L1, AT cũng thêm lệnh nên sẽ cùng sửa các dòng "50 lệnh" trong tài liệu và `Lv1Registry` (nên bước gộp giữ MỘT bản `Lv1Registry.cs`, đếm mọi nhóm `lv1-…`).

## Test và build
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **3 330 đạt**, 0 lỗi (gồm 63 test mới ở `tests/AIchatREVIT.Tests/Tools/Lv1/Lv1L3*.cs`: hình học máy ảnh và thuộc tính ngẫu nhiên 2 000 mắt / đích;
  `set_view_3d` (chín góc, bốn góc khác nhau, phối cảnh, hộp cắt ba cách, ẩn / hiện, view mẫu khoá, view khoá, tên trùng, mô hình trống, cổng an toàn, tài liệu chỉ đọc, rollback giữa chừng);
  `get_view_image angles` (bốn góc: một câu hỏi, đếm bốn, không để view, Transaction tạm; level + hide; vượt số ảnh còn lại; từ chối; hỏng giữa chừng; luật kết hợp tham số);
  nhiều ảnh qua MCP; `create_views` có góc; `inspect_element` (đơn vị mm / m² / m³, nối và cắt, cắt danh sách, tên dài); một kịch bản nghiệm thu qua **MCP HTTP thật** trên 127.0.0.1 có Bearer:
  dựng nhà → `set_view_3d` bốn góc → `get_view_image` ba góc → `inspect_element`). Mẫu `WriteToolSamples.Lv1L3.cs` và `SchemaSamples.Lv1L3.cs` có đủ.
- `-p:AllTestFrameworks=true`: biên dịch net48, net8.0, net10.0, 0 lỗi (cảnh báo xUnit có từ trước).
- Build add-in bốn đời `-p:RevitVersion=2024 … 2027`: 0 lỗi, 0 cảnh báo mỗi đời.
- CI: xem "Tiến độ".

### Số ký tự `tools/list` (52 lệnh gồm 2 lệnh skill; đo bằng `Lv10NenTests.ThreeBudgets_…`)
| Chế độ | Trước (LV1-0) | Sau L3 | Trần |
| --- | --- | --- | --- |
| Nạp hết (công tắc tắt, mặc định) | 77 825 | **84 083** (+6 258) | 110 000 |
| Công tắc bật: tổng kho | 71 787 | **78 041** (+6 254) | 180 000 |
| Công tắc bật: phần nạp sẵn | 12 166 | **12 166** (không đổi: lệnh L3 không phải lệnh lõi) | 24 000 |
| Lời dặn server (`OnDemandTools.Instructions`) | 1 297 | 1 341 | 4 096 |

Phần L3 thêm khoảng 6 250 ký tự, dưới mức ước 8 000. Nếu bước gộp thấy chật, có thể thêm `set_view_3d` / `get_view_image` làm lệnh lõi (kế hoạch mục 4.1: +khoảng 5 000 nạp sẵn).

## Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy | Đề xuất / lý do |
| --- | --- | --- | --- |
| `MaxAnglesPerImageCall = 4` | `ToolLimits.Lv1L3.cs` | số góc một lần xin ảnh | 4 (kế hoạch mặt 6; 4 góc + 1 ảnh sau khi sửa vừa 5 ảnh mỗi lượt) |
| `ViewEyeDistanceFactor = 1,5` | như trên | không thấy (vị trí mắt của view trục đo: 1,5 lần đường chéo hộp bao) | 1,5 |
| `MinEyeTargetDistanceMm = 100` | như trên | báo lỗi khi mắt và đích gần hơn 100 mm | 100 |
| `MaxSectionBoxLevels = 2`, `MaxSectionBoxElements = 200`, `MaxHiddenCategories = 14` | như trên | giới hạn tham số | như ghi |
| `SectionBoxElementMarginMm = 300` | `ToolDefaults` | hộp cắt bao phần tử nở 300 mm mỗi phía (khi không khai `margin_mm`) | 300 |
| Hộp cắt theo tầng dùng `ToolDefaults.SectionMarginMm` (1 000 mm, số của N3) và, khi chỉ một tầng, tầng trên liền kề hoặc cộng `WallHeightMm` (3 000 mm) | `set_view_3d`, `get_view_image level` | độ rộng hộp cắt | dùng lại số có sẵn |
| `MaxInspectJoined = 30`, `MaxInspectCuts = 30`, `MaxInspectMaterials = 10` | `inspect_element` | số mục liệt kê (kèm tổng số) | 30 / 30 / 10 |
| Chín tên góc nhìn và nghĩa: `iso_ne` = camera ở Đông Bắc nhìn về Tây Nam và xuống, `top` = từ trên (Bắc ở phía trên ảnh), `front` = camera ở phía Nam nhìn về Bắc, `back` Bắc → Nam, `left` Tây → Đông, `right` Đông → Tây | `View3DAngles` | tên Claude dùng | như ghi; cậu xác nhận quy ước hướng trên Revit thật |
| Tên 14 nhóm ẩn được | `Lv1L3Categories` | `hide` / `unhide` | như ghi |

## Quyết định tự chọn
1. **Không làm nắng và bóng** (`SunAndShadowSettings`): kế hoạch ghi "chưa xác minh hành vi" (kiểu nắng phải là "Still", ngày giờ…); để lại, không có tham số `sun`. Thêm sau khi cậu thử được trên Revit thật.
2. **Không có `isolate_ids`** (ẩn tạm thời): chế độ tạm của Revit không nằm trong bước hoàn tác và mất khi đóng view; `hide` theo nhóm đủ cho việc "nhìn vào trong".
3. **`set_view_3d` mỗi lần một view**; muốn nhiều view một lần thì dùng `create_views` với `angle` (một bước Ctrl+Z cho cả lô).
4. **View có sẵn của khách chỉ đổi khi Claude gọi đúng tên / id**; mô tả lệnh dặn ưu tiên `create:true`. Không tự mở view (Revit API không cho add-in đổi view đang mở từ luồng MCP ở đây): kết quả dặn Claude báo tên view cho khách.
5. **`get_view_image angles` ngắn hơn lệnh cũ ở cái gì được chụp:** chỉ view 3D trục đo tạm của cả mô hình (không chụp view có sẵn: dùng `view` như cũ). `level` và `hide` có để nhìn vào bên trong mà không phải tạo view thật.
6. **Chụp góc đi qua Transaction tạm chứ không qua cổng ghi:** mô hình không đổi, và lệnh này đã có hộp hỏi riêng (luật ảnh). Thêm một file (`RevitBackend.Lv1L3.cs`) vào danh sách được dùng `ExportTemporaryTransaction` ở `M0StaticTests`.
   Không dùng `TransactionGroup` (test N2 cấm, chưa thử được).
7. **Thể tích, mặt, hộp bao lấy từ `Element.get_Geometry` mức Fine** (cộng các khối đặc, đọc cả family lồng); phần tử không có khối thì bỏ trống `volume_m3` và `faces.count` = 0.
8. **Hộp bao của view cắt theo tầng dùng toạ độ XY của cả mô hình** (như `create_views` 3D của N3), không chỉ riêng tầng đó.
9. **Hộp hỏi ảnh nhiều góc dùng tên `3D: iso_ne, top, …`** vì `ImageConsentRequest` chỉ có tên view và cỡ; chữ hộp chưa nói số ảnh. LV1-AT đang đổi cách hỏi sang thẻ trong khung chat: bước gộp nên cho thẻ đó nêu số ảnh (`angles.Count`).

## Phần chưa kiểm được (chưa chạy trên Revit thật)
- **Rủi ro lớn nhất:** `Document.ExportImage` gọi khi Transaction tạm còn mở và view 3D vừa tạo chưa commit (chụp góc). Có thể ảnh trống, hoặc Revit từ chối; lỗi được bắt và báo cho Claude kèm cách dự phòng
  (`set_view_3d create:true` rồi `get_view_image view=<tên>`, đường đã commit). Nếu cậu thử thấy không chạy, cách sửa là dựng view tạm bằng đường commit rồi xoá ở một bước thứ hai
  (cần `TransactionGroup` hoặc chấp nhận hai bước Ctrl+Z).
- Quy ước hướng `iso_*`, `front`… và hướng lên của máy ảnh trên Revit thật (kiểm bằng mắt); `ViewOrientation3D(eye, up, forward)` nhận ba vectơ đơn vị vuông góc như đã dựng.
- `SetCategoryHidden` khi view có view template (đã bắt, ghi `skipped`); `CanCategoryBeHidden` với nhóm lan can (`OST_StairsRailing`) và cột (hai nhóm).
- Thể tích / mặt của family lồng (đọc `GetInstanceGeometry`), `IsCuttingElementInJoin` với cặp phần tử không nối (đã bắt lỗi, trả `joined`), các hàm `InstanceVoidCutUtils` / `SolidSolidCutUtils` với phần tử không hỗ trợ (đã bắt, trả rỗng).
- Hộp cắt đọc lại từ view khi người dùng đã xoay hộp (đổi sang toạ độ dự án bằng `Transform`: hai góc, gần đúng).
- Hộp bao của phần tử xoay là hộp theo trục (`get_BoundingBox(null)`): phần tử xiên cho hộp rộng hơn thực tế.
- Chữ của hộp hỏi ảnh (xem quyết định 9).

## Tiến độ
- [x] Mã, test net10.0 (3 330 đạt), biên dịch net48 / net8.0, build bốn đời.
- [x] Commit mã `2a76e31`; commit test, tài liệu, bàn giao `766c95d`.
- [x] CI run `48715847790` trên `766c95d`: **thành công** (job Build và test Windows; lần chạy `48714290574` trên `2a76e31` đỏ vì chưa có test cập nhật, đã sửa ở `766c95d`). Không phải chạy lại job.
