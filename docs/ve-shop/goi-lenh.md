# Viết một gói lệnh (A5, A7, A8, B1 làm theo)

## Một gói gồm gì
| Phần | Khai ở `ToolPack` | Ghi chú |
| --- | --- | --- |
| Mã, tên | `code` (chữ thường, số), `name` | gói vẽ shop: `shop`, "Vẽ shop" |
| Nhóm lệnh | `groups` (`IToolGroup`) | tên nhóm bắt đầu bằng `<mã>-`, vd `shop-a5-view` |
| Điều kiện bật | `condition(PackContext)` | shop: file đang mở thuộc một dự án (`FileBelongsToProject`) |
| Lời dặn | `guidance` (tiếng Anh, ngắn) | chỉ vào lời dặn server khi gói có lệnh |
| Bước `run_steps` | `steps`: `PackStep.Create(tên, "loại")` / `PackStep.Edit(tên)` | chỉ lệnh ghi không phá của chính gói; không có bước xoá |
| Loại phần tử thêm | `elementKinds` (`ElementCategoryDef`) | chỉ dùng được khi gói bật; loại chung cho mọi người thì thêm thẳng vào `ElementCatalog` |
| Skill đi kèm | `skills` | chỉ ghi tên; skill nằm ở mục Skill vẽ |

## Đăng ký ở đâu
Chỉ `src/AIchatREVIT.Tools.Core/Packs/ToolPacks.cs`. Gói shop có sẵn chỗ giữ `// a5:`, `// a7:`, `// a8:`, `// b1:`: thêm dòng `XxxTools.Group,` ngay dưới chỗ của mình; `steps` thêm vào danh sách của gói.
Lệnh viết như lệnh lõi (`Groups/`, `ToolContext.Write`, `X.Vs<việc>.cs`), không khai thêm gì ở `ToolGroups`.
**Lệnh nâng cấp của lệnh lõi** (`create_views`, `create_dimensions`, `tag_elements`…) vẫn ở lõi và phải gọn chữ: lõi kể cả lệnh skill và hỏi đáp còn khoảng 1 300 ký tự (108 638 / 110 000).

## Lệnh của gói hiện thế nào
- Mỗi tin nhắn chạy một tiến trình Claude Code mới, nên `tools/list` được lấy lại mỗi lượt (kể cả `--resume`); gắn dự án xong thì lượt sau có lệnh.
- Chuỗi: `ProjectToolProvider(PackToolProvider(Composite(lệnh vẽ, Skill vẽ, hỏi đáp)))`. Lệnh của gói cũng phải chờ đọc quy tắc dự án, qua cổng an toàn, xem trước, nhật ký.
- Lệnh của gói luôn khai dạng gọn (điểm `[x, y]`), không cần ToolSearch. Công tắc "nạp lệnh theo nhu cầu" bật: lệnh của gói nạp khi cần, tên được nối vào lời dặn.
- Gói chưa bật: lệnh không liệt kê; gọi thì bị từ chối kèm cách mở (tạo hoặc chọn dự án ở nút "Dự án").
- Khách đổi sang file Revit khác trong lúc lệnh của gói (hay `run_steps` có bước của gói) đang chờ Revit thì lệnh bị từ chối, không chạy trên file kia.

## Add-in từ chối khởi động MCP khi gói khai sai
Trùng tên lệnh (với lõi, gói khác, skill, hỏi đáp), lệnh khai là lệnh phá, bước `run_steps` là lệnh đọc / phá / `export_` / không thuộc gói, trùng tên loại phần tử. Test bắt trước khi tới tay khách.
Bước `run_steps` của gói CHỈ được đổi mô hình Revit: lượt chạy thử của `run_steps` chạy lệnh tạo mới thật trong nhóm rồi hoàn tác, nên việc ghi file hay dữ liệu dự án ngoài mô hình (danh sách tờ, lần sửa) sẽ xảy ra thật. Lệnh như vậy không khai làm bước.
Loại phần tử của gói không tự hiện trong mô tả lệnh (mô tả dựng từ danh mục lõi): nêu tên loại trong `guidance` để trợ lý biết.

## Test phải làm
- Lệnh ghi của gói: thêm mẫu bằng `[PackWriteSampleSet]` (`tests/AIchatREVIT.Tests/Tools/VsB2/PackWriteSamples.cs`, hàm ở file của việc mình; **không** dùng `[WriteToolSampleSet]`). `ToolPackTests` chạy mẫu qua xem trước và cổng; thiếu mẫu thì đỏ.
- `ToolHarness` coi file thuộc dự án nên gọi được lệnh của gói. Rig tự dựng `new ToolService(...)` muốn gọi lệnh của gói phải đặt `PackContextSource = () => new PackContext(true)`.
- Revit giả, `FakeRevit.<việc>.cs` như mọi lệnh.
- `ToolCatalog.CreateAll()` / `ToolNames.All` chỉ là lõi; `CreateEverything()` gồm gói (test tĩnh đếm `context.Write` dùng nó).

## Trần chữ (`ToolListBudget`)
| Trần | Số | Đo |
| --- | --- | --- |
| Lõi, không gói (`EagerAllMax`) | 110 000 | 59 lệnh hiện 107 217 |
| Mỗi gói, dạng gọn (`PackMax`) | 30 000 | ước lượng A5, A7, A8, B1 cần 15 000–25 000 |
| Cả danh sách ở file thuộc dự án (`ActiveTotalMax`) | 145 000 | lõi + Skill + hỏi đáp + 4 lệnh dự án hiện 111 006 |
| Mô tả một lệnh, lời dặn | 4 096 | giới hạn Claude Code |

Vượt trần thì gọn mô tả trước; nới trần phải ghi vào bàn giao.
