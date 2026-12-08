# ClaudeREVIT

Add-in cho Autodesk Revit: đưa khung chat vào trong Revit và dùng Claude Code đã đăng nhập trên máy để vẽ, chỉnh mô hình
theo yêu cầu bằng lời. Hỗ trợ Revit 2024, 2025, 2026, 2027.

**Trạng thái:** giai đoạn 0 (nền móng). Add-in mới có một tab và nút "Giới thiệu" để thử việc nạp vào Revit; chưa có
khung chat. Chưa thử trên Revit thật. Kế hoạch: [`docs/ke-hoach-trien-khai.md`](docs/ke-hoach-trien-khai.md); tổng
quan: [`docs/tong-quan.md`](docs/tong-quan.md).

## Cấu trúc

```
src/ClaudeREVIT.Addin/   điểm vào add-in (IExternalApplication), ribbon, file ClaudeREVIT.addin
src/ClaudeREVIT.Chat/    giao diện WPF (net48, net8.0-windows, net10.0-windows)
src/ClaudeREVIT.Agent/   chạy claude.exe, đọc luồng JSON (netstandard2.0, dùng chung ba nền)
src/ClaudeREVIT.Mcp/     MCP server HTTP nhúng (netstandard2.0, dùng chung ba nền)
src/ClaudeREVIT.Tools/   các lệnh Revit API (build riêng cho từng đời Revit)
tests/ClaudeREVIT.Tests/          test phần không phụ thuộc Revit
tests/ClaudeREVIT.LoopbackProbe/  chương trình thăm dò cổng 127.0.0.1 (giai đoạn 0)
build/Revit.props, Revit.targets  đời Revit → nền build → phiên bản gói Revit API (một chỗ duy nhất)
build.ps1                         build bốn đời + test + xếp bản add-in vào out/ (Windows)
.github/workflows/ci.yml          CI trên Windows
docs/                             tài liệu, bàn giao (docs/ban-giao/), checklist thử tay
```

## Build và test

Cần .NET SDK 10. Đặt `DOTNET_CLI_TELEMETRY_OPTOUT=1`.

| Đời Revit | Nền build | Lệnh |
| --- | --- | --- |
| 2024 | `net48` | `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2024` |
| 2025 | `net8.0-windows` | `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2025` |
| 2026 | `net8.0-windows` | `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2026` |
| 2027 | `net10.0-windows` | `dotnet build src/ClaudeREVIT.Addin -c Release -p:RevitVersion=2027` |

- Mỗi lần build tự xếp bản add-in vào `out/Revit<đời>/` (file `ClaudeREVIT.addin` + thư mục `ClaudeREVIT/`), đúng
  như cách chép vào `%AppData%\Autodesk\Revit\Addins\<đời>\`.
- `bin` và `obj` tách theo đời, build lần lượt các đời không cần xoá gì.
- Test: `dotnet test tests/ClaudeREVIT.Tests -c Release`. Trên Windows chạy net48, net8.0, net10.0; trên Mac/Linux chỉ
  net10.0 (thêm `-p:AllTestFrameworks=true` để kiểm biên dịch đủ ba nền).
- Trên Windows: `./build.ps1` làm hết (kiểm file cấm, build bốn đời, test, kiểm `out/`).
- Trên máy không phải Windows, cờ `EnableWindowsTargeting` tự bật; không cần thêm gì.

File thư viện Revit lấy từ gói NuGet cộng đồng `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI`, chỉ dùng lúc build;
không có trong repo, không có trong thư mục build (build sẽ báo lỗi nếu lọt vào).

## CI

Tự chạy khi đẩy nhánh `rvt/*` (bỏ qua lần đẩy chỉ sửa tài liệu). Nút chạy tay (`workflow_dispatch`) chỉ hiện trên tab
Actions khi file `ci.yml` đã nằm trên nhánh mặc định của repo (hiện là `rvt/quy-tac-lam-viec`, chưa có file này);
trong lúc chờ, chạy lại một lần chạy cũ bằng nút **Re-run jobs**. Build bốn đời Revit, chạy test ba nền, thử mở cổng
`127.0.0.1` bằng tài khoản thường, lưu `out/` thành artifact `ClaudeREVIT-addin-<commit>` (giữ 14 ngày). Không có chế
độ phát hành.

`tests/ClaudeREVIT.LoopbackProbe/run-as-standard-user.ps1` tạo rồi xoá một tài khoản Windows tạm, nên chỉ chạy trên máy
CI của GitHub và khi có cờ `-CreateTemporaryUser`; chạy ở máy khác nó từ chối, không tạo gì.

## Thử trên Revit

Xem [`docs/checklist-gd0.md`](docs/checklist-gd0.md).
