# Bàn giao giai đoạn 5: Skill vẽ

Nhánh `rvt/gd5-skill-ve`, tách từ `4d3d160`. Bản này đang viết; mục "Tiến độ" cập nhật sau mỗi mốc để bị ngắt thì đọc lại và
làm tiếp.

## Tiến độ

| Mốc | Nội dung | Trạng thái |
| --- | --- | --- |
| 1 | Project `src/AIchatREVIT.Skills` (lưu trữ, ba nhãn, nhập / xuất, chuyển Markdown ↔ .docx, lệnh MCP `list_skills` / `read_skill`, mở bằng ứng dụng ngoài), `CompositeToolProvider` trong Mcp, test `tests/AIchatREVIT.Tests/Skills/` | xong, test 712/712 (net10.0), biên dịch đủ ba nền test |
| 2 | Khung chat: view model mục "Skill vẽ" (Chat.Core), giao diện WPF, nối vào add-in và MCP server, luật cho Claude; hai skill mẫu trong `src/AIchatREVIT.Addin/DefaultSkills/` chép vào `out/Revit<đời>/AIchatREVIT/skills/`; bộ in PDF `XpsPdfRenderer` (chưa thử trên Windows) | xong, test 748/748 (net10.0), build bốn đời 0 cảnh báo |
| 3 | Chương trình thăm dò PDF `tests/AIchatREVIT.PdfProbe` (ba nền, không nằm trong solution), bước CI chạy nó (không chặn CI), build.ps1 kiểm skill mẫu trong out/ và chép checklist / hướng dẫn | xong mã, chờ kết quả CI |
| 4 | Build bốn đời, tài liệu, checklist, CI | chưa làm |
