# Bàn giao: vẽ shop, việc B2 (nạp lệnh theo nhu cầu, chỗ cắm gói)

Nhánh `rvt/ve-shop-b2` (gồm `rvt/ve-shop` và `rvt/ve-shop-a1`). Chưa chạy trên Revit thật, chưa thử với Claude Code thật.

## Đã làm
- Gói lệnh: `src/AIchatREVIT.Tools.Core/Packs/` (`ToolPack.cs`, `ToolPacks.cs` là chỗ đăng ký duy nhất, `PackToolProvider.cs`, `PackInstructions.cs`), `RunSteps/StepSet.cs`.
- Gói `shop` đăng ký sẵn, lúc giao việc B2 chưa có lệnh (A5 đã thêm 7 lệnh sau đó): chỗ giữ cho A5, A7, A8, B1. Khi chưa có lệnh thì `tools/list`, lời dặn và mọi hành vi như trước.
- Điều kiện bật: file đang mở thuộc một dự án của add-in. Không thêm bước tay: đúng bước "gắn file vào dự án" đã có.
- Lớp gói nằm trong lớp dự án, nên lệnh ghi của gói chờ đọc quy tắc dự án như lệnh lõi. Lệnh gói chưa bật: không liệt kê, gọi thì từ chối kèm cách mở.
- `ToolService.ListTools()` / `ToolCatalog.CreateAll()` vẫn chỉ là lõi; `CreateEverything()` gồm gói.
- Sửa kèm: `McpProtocol` hỏi lớp ngoài câu giải thích trước khi báo "Unknown tool".
- Hướng dẫn: `docs/ve-shop/goi-lenh.md`.

## Đối chiếu "Cắm một gói giả để thử rồi gỡ ra, lõi không đổi"
`tests/AIchatREVIT.Tests/Tools/VsB2/ToolPackTests.cs`: gói giả cắm vào, không thuộc dự án thì danh sách giống từng ký tự; thuộc dự án thì lệnh hiện và chạy qua cổng, nhật ký, xem trước, `run_steps`, quy tắc dự án; gỡ ra thì giống hệt.
Đã thử thêm: cắm tạm vào gói shop một lệnh đọc và một lệnh ghi (mô tả 4 000 ký tự) rồi chạy toàn bộ test: chỉ test "gói đi kèm chưa có lệnh" (nay đã đổi) đỏ; lõi không phải sửa.

## Mỗi tin nhắn có lấy lại danh sách lệnh không
Theo mã: `ClaudeCodeBackend.RunTurnAsync` mở một tiến trình `claude` mới cho mỗi tin (kể cả `--resume`), tiến trình đó nối MCP và gọi `tools/list`; máy chủ không giữ trạng thái phiên. Lệnh thư mục dự án đang dựa vào đúng điều này. Chưa thử với Claude Code thật xem `--resume` có giữ danh sách cũ không.

## Quyết định tự chọn
| # | Quyết định | Vì sao |
| --- | --- | --- |
| 1 | Bật gói khi file thuộc dự án | không thêm bước; khớp "Phần shop chỉ bắt đầu khi người dùng gọi tới" và "file chưa thuộc dự án thì đề nghị tạo" |
| 2 | Lệnh gói luôn khai dạng gọn, không dùng ToolSearch khi công tắc tắt | không phụ thuộc tính năng chưa thử |
| 3 | Gói không khai được lệnh xoá trong `run_steps` | xoá chỉ qua `delete_elements` |
| 4 | Lệnh lõi và lệnh nâng cấp không chuyển vào gói | người đang dùng không thấy gì đổi |
| 5 | Công tắc "nạp lệnh theo nhu cầu" giữ mặc định TẮT | chủ dự án chưa thử |
| 6 | Mẫu lệnh ghi của gói tách riêng (`[PackWriteSampleSet]`) | test cũ của lõi không đổi |

## Con số / câu chữ chờ chủ dự án duyệt
| Gì | Ở đâu | Người dùng thấy |
| --- | --- | --- |
| Trần gói 30 000 ký tự, trần tổng 145 000 | `ToolListBudget` (test) | không thấy; mỗi lượt tốn thêm token khi file thuộc dự án và gói có lệnh |
| Câu dặn trợ lý "ask the user to create or choose a project (nút Dự án)" | `PackInstructions.HowToEnable` | trợ lý nói bằng tiếng Việt khi cần lệnh shop |
| Tên gói "Vẽ shop" | `ToolPacks.cs` | chưa hiện ở đâu |

## Chưa làm / chưa kiểm
- Không thấy Claude Code thật: danh sách đổi giữa các lượt, `ToolSearch`, lời dặn.
- Đổi file giữa lượt: danh sách của lượt đang chạy không đổi; gọi lệnh gói cho file không thuộc dự án thì bị từ chối.
- Loại phần tử của gói chưa tới được đoạn đánh số theo phòng ở lớp Revit (`RevitBackend.M1` đọc `ElementCatalog.Default`).
- File thuộc dự án hiện đã có 111 006 ký tự (lõi + 4 lệnh dự án + Skill + hỏi đáp), đã quá 110 000 trước khi có gói.

## Cách test
`dotnet build tests/AIchatREVIT.Tests -c Release` rồi `dotnet test … --filter "FullyQualifiedName~VsB2"`; toàn bộ bằng `test-shards.sh`.

## Tiến độ
Xong.
