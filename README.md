# AIchatREVIT

Add-in cho Autodesk Revit: đưa khung chat vào trong Revit và dùng Claude Code đã đăng nhập trên máy để vẽ, chỉnh mô hình
theo yêu cầu bằng lời. Hỗ trợ Revit 2024, 2025, 2026, 2027.

**Trạng thái:** giai đoạn 2 (nối Claude Code, đăng nhập và đăng xuất). Tab AIchatREVIT có nút **Chat** bật / tắt một
khung chat neo bên phải Revit (dockable pane), theo giao diện sáng / tối của Revit. Mỗi tin nhắn, add-in chạy nền
Claude Code (`claude.exe`) đã cài trên máy, hiện chữ trả lời dần, nhớ cuộc trò chuyện, dừng được ngay; dòng tài khoản có
nút **Đăng nhập**, **Đăng xuất**, **Kiểm lại**. Chưa vẽ được (MCP server và lệnh vẽ là giai đoạn 3). Giai đoạn 2 đã qua
bước test và sửa (nhánh `rvt/gd2-test`, bàn giao [`docs/ban-giao/gd2-test.md`](docs/ban-giao/gd2-test.md): bảng đối
chiếu cờ Claude Code, lỗi tìm được, dòng lệnh mới). Chưa thử trên Revit thật, chưa chạy với Claude Code thật. Kế hoạch: [`docs/ke-hoach-trien-khai.md`](docs/ke-hoach-trien-khai.md); tổng
quan: [`docs/tong-quan.md`](docs/tong-quan.md); bàn giao giai đoạn 2: [`docs/ban-giao/gd2.md`](docs/ban-giao/gd2.md)
(dòng lệnh add-in chạy, quyết định tự chọn, phần chưa kiểm được).

Dự án đổi tên thành AIchatREVIT ngày 09/12/2026 (bàn giao: [`docs/ban-giao/doi-ten.md`](docs/ban-giao/doi-ten.md));
tên repo trên GitHub chưa đổi. Máy đã chép bản thử trước khi đổi tên: gỡ bản đó theo bước "Gỡ bản tên cũ" trong
[`docs/checklist-gd2.md`](docs/checklist-gd2.md) rồi mới chép bản mới.

## Cấu trúc

```
src/AIchatREVIT.Addin/            điểm vào add-in, ribbon, khung chat (dockable pane), đọc theme Revit, file .addin
src/AIchatREVIT.Chat/             giao diện WPF: khung chat, cửa sổ, kiểu nút / ô nhập (net48, net8.0-windows, net10.0-windows)
src/AIchatREVIT.Chat.Core/        view model, markdown, file theme RevitTheme.cs, chữ giao diện (netstandard2.0, không WPF)
src/AIchatREVIT.Agent/            chạy claude.exe -p, đọc luồng JSON, phiên, Dừng, tài khoản (netstandard2.0)
src/AIchatREVIT.Json/             đọc / ghi JSON tự viết, dùng chung cho Agent và Mcp (netstandard2.0)
src/AIchatREVIT.Mcp/              MCP server HTTP nhúng (netstandard2.0, dùng chung ba nền)
src/AIchatREVIT.Tools/            các lệnh Revit API (build riêng cho từng đời Revit)
tests/AIchatREVIT.Tests/          test phần không phụ thuộc Revit
tests/AIchatREVIT.FakeClaude/     chương trình giả claude.exe cho test (không đóng gói)
tests/AIchatREVIT.LoopbackProbe/  chương trình thăm dò cổng 127.0.0.1 (giai đoạn 0)
build/Revit.props, Revit.targets  đời Revit → nền build → phiên bản gói Revit API (một chỗ duy nhất)
build.ps1                         build bốn đời + test + xếp bản add-in vào out/ (Windows)
.github/workflows/ci.yml          CI trên Windows
server/apps-script/               máy chủ quản lý thiết bị (Google Apps Script, Sheet); test bằng Node, không thuộc bộ cài
docs/                             tài liệu, bàn giao (docs/ban-giao/), checklist thử tay
```

## Build và test

Cần .NET SDK 10. Đặt `DOTNET_CLI_TELEMETRY_OPTOUT=1`.

| Đời Revit | Nền build | Lệnh |
| --- | --- | --- |
| 2024 | `net48` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` |
| 2025 | `net8.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2025` |
| 2026 | `net8.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2026` |
| 2027 | `net10.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2027` |

- Mỗi lần build tự xếp bản add-in vào `out/Revit<đời>/` (file `AIchatREVIT.addin` + thư mục `AIchatREVIT/`), đúng
  như cách chép vào `%AppData%\Autodesk\Revit\Addins\<đời>\`.
- `bin` và `obj` tách theo đời, build lần lượt các đời không cần xoá gì.
- Test: `dotnet test tests/AIchatREVIT.Tests -c Release`. Trên Windows chạy net48, net8.0, net10.0; trên Mac/Linux chỉ
  net10.0 (thêm `-p:AllTestFrameworks=true` để kiểm biên dịch đủ ba nền).
- Trên Windows: `./build.ps1` làm hết (kiểm file cấm, build bốn đời, test, kiểm `out/`).
- Trên máy không phải Windows, cờ `EnableWindowsTargeting` tự bật; không cần thêm gì. Phần WPF chỉ kiểm biên dịch;
  view model, markdown và theme (`Chat.Core`) chạy test thật trên mọi máy.
- Đổi màu, phông, cỡ chữ, khoảng cách của khung chat: sửa một file `src/AIchatREVIT.Chat.Core/Theming/RevitTheme.cs`;
  chữ giao diện ở `src/AIchatREVIT.Chat.Core/ChatTexts.cs`. Test báo lỗi nếu XAML viết cứng các giá trị này.
- Phần chạy Claude Code: các con số (thời gian chờ, độ dài tin…) ở
  `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeLimits.cs`; chữ báo lỗi tiếng Việt ở `AgentTexts.cs` cùng thư mục; dòng
  lệnh ở `ClaudeCommandLine.cs`. Test chạy `tests/AIchatREVIT.FakeClaude` thay cho `claude.exe` thật, không gọi
  Anthropic, không cần đăng nhập.
- Trên máy thử, biến môi trường `AIchatREVIT_CLAUDE_PATH` trỏ tới một `claude.exe` cụ thể nếu add-in không tự tìm thấy.

File thư viện Revit lấy từ gói NuGet cộng đồng `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI`, chỉ dùng lúc build;
không có trong repo, không có trong thư mục build (build sẽ báo lỗi nếu lọt vào).

## Máy chủ quản lý thiết bị

Mã Google Apps Script ở `server/apps-script/src/` (chủ dự án dán vào Apps Script theo
[`docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`](docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md)); định dạng trao đổi với
add-in ở [`docs/quan-ly-thiet-bi/giao-thuc.md`](docs/quan-ly-thiet-bi/giao-thuc.md). Test chạy bằng Node 18 trở lên, không
cần gói npm, không gọi mạng: `node --test "server/apps-script/test/*.test.js"` (xem [`server/apps-script/README.md`](server/apps-script/README.md)).

## CI

Tự chạy khi đẩy nhánh `rvt/*` (bỏ qua lần đẩy chỉ sửa tài liệu). Nút chạy tay (`workflow_dispatch`) chỉ hiện trên tab
Actions khi file `ci.yml` đã nằm trên nhánh mặc định của repo (hiện là `rvt/quy-tac-lam-viec`, chưa có file này);
trong lúc chờ, chạy lại một lần chạy cũ bằng nút **Re-run jobs**. Build bốn đời Revit, chạy test ba nền, thử mở cổng
`127.0.0.1` bằng tài khoản thường, lưu `out/` thành artifact `AIchatREVIT-addin-<commit>` (giữ 14 ngày). Không có chế
độ phát hành.

`tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` tạo rồi xoá một tài khoản Windows tạm, nên chỉ chạy trên máy
CI của GitHub và khi có cờ `-CreateTemporaryUser`; chạy ở máy khác nó từ chối, không tạo gì.

## Thử trên Revit

Xem [`docs/checklist-gd2.md`](docs/checklist-gd2.md) (bản build cũng có file này, tên `HUONG-DAN-THU.md`). Checklist
các giai đoạn trước: [`docs/checklist-gd1.md`](docs/checklist-gd1.md), [`docs/checklist-gd0.md`](docs/checklist-gd0.md).
