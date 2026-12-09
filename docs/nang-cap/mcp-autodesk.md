# Ghi chú: MCP server của Autodesk cho Revit

Chép từ mục 9 của `docs/nang-cap/ke-hoach.md` (bản 09/12/2026) ở đợt nâng cấp N9, cập nhật cùng ngày. Đây chỉ là ghi chú,
**không làm gì trong mã** (điểm Đ11 của kế hoạch, đề xuất (a): không dùng ở bản này).

## Nguồn và mức tin cậy

- Kết quả tìm kiếm ngày 09/12/2026 (lúc viết kế hoạch và lúc làm N9): bài blog Autodesk 17/06/2026 "Introducing the Revit
  Public MCP Server", trang trợ giúp "Revit Public MCP Server", "Setting Up Revit Public MCP Server", "revitmcp tools",
  trang "Có gì mới trong Revit 2027" mục "Revit Public MCP Server (Tech Preview)", bài "What's new in Revit 2027.3 and
  2027.4", bài trên blog nhà phát triển Autodesk (tiếng Nhật) "Revit MCP サーバー更新" (cập nhật Revit MCP server).
- Trang của Autodesk (`www.autodesk.com`, `help.autodesk.com`) bị mạng của phiên chặn (thử lại ngày 09/12/2026 ở N9: không
  phân giải được tên máy). Chỉ đọc được **phần tóm tắt của kết quả tìm kiếm, chưa đọc toàn văn**.

Link:

- <https://www.autodesk.com/blogs/aec/2026/06/17/revit-public-mcp-server/>
- <https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-RevitMcp/files/ADSKMCP_RevitMcp_revit_mcp_server_html.html>
- <https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-RevitMcp/files/ADSKMCP_RevitMcp_setting_up_revit_mcp_server_html.html>
- <https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-RevitMcp/files/revitmcp_tools.html>
- <https://help.autodesk.com/cloudhelp/2027/ENU/Revit-WhatsNew/files/GUID-97697CBF-0E11-484E-96E5-4277E3E8D61F.htm>
- <https://www.autodesk.com/blogs/aec/2026/11/10/whats-new-in-revit-2027-3-and-2027-4/>
- <https://blog.autodesk.io/revit-mcp-server-update/>

## Điều đã biết (theo phần tóm tắt)

- Là bản **thử nghiệm (Technical Preview)**. Trang trợ giúp ghi chỉ chạy trên **Revit 2027.2**; bài cập nhật trên blog nhà
  phát triển ghi cần Revit 2027 đã cài **bản cập nhật 2027.2 trở lên**. Tính năng, danh sách lệnh, hành vi có thể đổi
  trước bản chính thức (GA).
- Có ba bản: **chỉ đọc**, **ghi**, **thử nghiệm**; bản ghi và thử nghiệm cài riêng (mỗi bản một bộ cài từ bản 2027.2). Bản
  ghi và thử nghiệm sửa được mô hình. Autodesk khuyên xem lại thay đổi trước khi nhận và sao lưu mô hình trước khi ghi.
- Nói chuyện qua stdio, dùng với Claude Desktop, Cursor hay ứng dụng MCP khác. Revit 2027.3 có thêm DynamoMCP (bản thử).
- Trên mạng có nhiều MCP server cho Revit của bên thứ ba (dự án trên GitHub, sản phẩm thương mại). Chúng **không phải** của
  Autodesk; số đời Revit chúng hỗ trợ không áp dụng cho server của Autodesk.

## Đề xuất: không dùng ở bản này

- Dự án hỗ trợ Revit 2024–2027; server của Autodesk chỉ chạy Revit 2027 (bản cập nhật 2027.2 trở lên).
- Đang là bản thử nên lệnh có thể đổi bất cứ lúc nào.
- Các giới hạn an toàn của AIchatREVIT (một Transaction mỗi lệnh, hỏi trước khi xoá, ngưỡng 50 phần tử, nhật ký lệnh, xem
  trước) nằm trong MCP server của add-in; dùng server khác thì mất các giới hạn đó.
- Dùng hai server cùng lúc thì Claude có hai bộ lệnh trùng việc, và phải nới `--strict-mcp-config` / `--allowedTools` mà
  add-in đang khoá chặt (quy tắc "Chạy Claude Code" trong `CLAUDE.md`).

Xem lại khi Autodesk ra bản chính thức và hỗ trợ nhiều đời Revit: khi đó có thể học cách đặt tên, mô tả lệnh của họ để
Claude dùng quen hơn, vẫn giữ lệnh trong add-in.

## Việc còn lại

- Khi mạng cho vào trang Autodesk (hoặc cậu mở trên máy mình): đọc toàn văn trang trợ giúp và trang "revitmcp tools", ghi
  danh sách lệnh, đời Revit hỗ trợ và ngày đọc vào đây.
