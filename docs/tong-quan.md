# Tổng quan AIchatREVIT

Cập nhật 08/12/2026 (giai đoạn 0), 09/12/2026 (giai đoạn 1, bước đổi tên dự án thành AIchatREVIT, bước test giai đoạn 1, giai đoạn 2, bước test giai đoạn 2). Luồng chính giữ bảng tiến độ ở cuối file này.

## AIchatREVIT là gì

Add-in cho Autodesk Revit 2024–2027. Người dùng gõ yêu cầu bằng lời trong khung chat ngay trong Revit (vd "vẽ lưới trục
5 x 4 bước 6 m"); add-in chạy Claude Code (`claude.exe`) đã cài và đăng nhập trên máy; Claude Code gọi các lệnh Revit
qua một MCP server nhúng trong Revit để vẽ, sửa mô hình. Chỉ Claude Code nói chuyện với Anthropic; add-in không giữ
tài khoản hay mật khẩu.

## Các phần

```
Revit
 └─ AIchatREVIT.Addin        điểm vào, ribbon, đăng ký khung chat, đọc theme sáng / tối của Revit
     ├─ AIchatREVIT.Chat     khung chat WPF (dockable pane), cửa sổ, kiểu nút / ô nhập
     │   └─ AIchatREVIT.Chat.Core   view model, markdown, file theme, chữ giao diện (không WPF, test được)
     ├─ AIchatREVIT.Agent    chạy claude.exe -p ẩn mỗi tin nhắn, đọc luồng JSON, giữ phiên, Dừng, đăng nhập / đăng xuất
     ├─ AIchatREVIT.Json     đọc / ghi JSON tự viết, dùng chung cho Agent và Mcp
     ├─ AIchatREVIT.Mcp      MCP server HTTP trên 127.0.0.1, cổng ngẫu nhiên, mã Bearer mỗi phiên
     └─ AIchatREVIT.Tools    13 lệnh Revit API (4 đọc, 9 ghi), chạy trên luồng chính của Revit
```

## Ba nền build, bốn đời Revit, một bộ mã

| Đời Revit | Nền .NET của Revit | Nền build của add-in | Gói Revit API lúc build |
| --- | --- | --- | --- |
| 2024 | .NET Framework 4.8 | `net48` | `Nice3point.Revit.Api.*` 2024.0.0 |
| 2025 | .NET 8 | `net8.0-windows` | 2025.0.2 |
| 2026 | .NET 8 | `net8.0-windows` | 2026.0.4 |
| 2027 | .NET 10 | `net10.0-windows` | 2027.0.0 |

- Bảng trên nằm ở một chỗ duy nhất: `build/Revit.props`. Chọn đời bằng `-p:RevitVersion=<đời>`.
- `Agent`, `Json`, `Mcp` và `Chat.Core` không dính Revit hay WPF: build một lần (`netstandard2.0`) dùng chung cho cả ba nền.
- `Chat` (WPF) build ba nền một lần, dùng chung cho các đời cùng nền.
- `Addin` và `Tools` tham chiếu Revit API nên build riêng cho từng đời.
- Mỗi đời một bản add-in trong `out/Revit<đời>/`; bộ cài (giai đoạn 6) chép đúng bản vào từng đời Revit trên máy.

## Bộ cài

Một file `AIchatREVIT-Setup-<phiên bản>.exe` (Inno Setup 6, script ở `installer/`), làm ở giai đoạn 6. Cài theo từng
người dùng, không cần quyền admin, không ghi HKLM hay Program Files. Dò Revit 2024–2027 trên máy, tích sẵn đời tìm
thấy (đời đã có AIchatREVIT luôn được cập nhật cùng), chép nguyên `out/Revit<đời>/` vào
`%AppData%\Autodesk\Revit\Addins\<đời>\`. Kiểm Claude Code và chỉ đường cài
bằng trình cài chính thức của Anthropic (không đóng gói, không tự tải). Gỡ cài đặt chỉ xoá file đã chép. Chưa ký số.
Chi tiết: `docs/ban-giao/gd6.md`; kết quả test giai đoạn 6: `docs/ban-giao/gd6-test.md`.

## Kiểm tra

1. Test tự động (`tests/AIchatREVIT.Tests`): phần không dính Revit; trên Windows chạy trên cả net48, net8.0, net10.0.
2. CI trên Windows (GitHub Actions): build bốn đời, chạy test, lưu bản build làm artifact. Chủ dự án xem kết quả trên
   tab Actions và báo lại.
3. Thử tay trên Revit thật: chủ dự án làm theo `docs/checklist-gd<N>.md`.

## Tài liệu

- Quy tắc làm việc: `CLAUDE.md`
- Kế hoạch triển khai: `docs/ke-hoach-trien-khai.md`
- Bàn giao từng giai đoạn: `docs/ban-giao/gd<N>.md`
- Checklist thử tay: `docs/checklist-gd<N>.md`

## Tiến độ

| Giai đoạn | Nội dung | Trạng thái (09/12/2026) |
| --- | --- | --- |
| 0 | Nền móng: solution ba nền, add-in rỗng, CI | Đã làm (`rvt/gd0-nen-mong`), đã test và sửa (`rvt/gd0-test`, xem `docs/ban-giao/gd0-test.md`); chờ chủ dự án xem CI và thử tay |
| 1 | Khung add-in và khung chat | Đã làm (`rvt/gd1-khung-chat`, xem `docs/ban-giao/gd1.md`); đã test và sửa (`rvt/gd1-test`, xem `docs/ban-giao/gd1-test.md`; CI Windows xanh cả ba nền, lần chạy `48191117464`); chờ chủ dự án thử tay (`docs/checklist-gd1.md`) |
| — | Đổi tên dự án thành AIchatREVIT trong mã và tài liệu | Đã làm (`rvt/doi-ten`, xem `docs/ban-giao/doi-ten.md`); đã kiểm ở bước test giai đoạn 1 |
| 2 | Kết nối Claude Code, đăng nhập, đăng xuất | Đã làm (`rvt/gd2-claude-code`, xem `docs/ban-giao/gd2.md`); đã test và sửa (`rvt/gd2-test`, xem `docs/ban-giao/gd2-test.md`; CI Windows xanh cả ba nền, lần chạy `48206909385`; tìm 14 lỗi, sửa 11, bỏ `--restricted` thay bằng `--settings {"disableAllHooks":true}`); chưa chạy với Claude Code thật; chờ chủ dự án thử tay (`docs/checklist-gd2.md`) |
| 3 | MCP server nhúng và 13 lệnh | Chưa bắt đầu |
| 4 | An toàn và hoàn tác | Chưa bắt đầu |
| 5 | Skill vẽ | Chưa bắt đầu |
| 6 | Bộ cài một file | Đã làm (`rvt/gd6-bo-cai`, luồng bộ cài chạy song song, xem `docs/ban-giao/gd6.md`); test giai đoạn 6 xong (`rvt/gd6-test`, `docs/ban-giao/gd6-test.md`, CI xanh); chờ chủ dự án thử tay (`docs/checklist-gd6.md`) |
| 7 | Kiểm thử nghiệm thu | Chưa bắt đầu |
| — | Test tổng thể và sửa một lượt | Chưa bắt đầu |
