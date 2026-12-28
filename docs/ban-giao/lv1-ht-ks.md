# Bàn giao LV1-HT-KS: khảo sát nút "Hoàn tác" trong khung chat

Ngày 11/12/2026. Nhánh `rvt/lv1-ht-ks`, tách từ `origin/rvt/lv1-ke-hoach-chot` (bed6f62), đã gộp `origin/rvt/quy-tac-lam-viec` (4dc6ac7). Chỉ tài liệu, không viết mã.

## Đã làm

- Đọc `ke-hoach-lenh-ve.md` mục 4.2, 6; `lenh-ve-chi-tiet.md`; `RevitTransactions.cs`, `ToolContext.Write`, `MainThreadDispatcher`, `McpHost`, `PromptHost`, `PromptModelTracker`, `ChatViewModel.GoiY`.
- Kiểm chữ ký API thật bằng chương trình nháp ngoài repo (`System.Reflection.MetadataLoadContext` đọc gói `Nice3point.Revit.Api.*` bốn đời; file nằm ở thư mục tạm, không commit, không chứa file Autodesk) và đọc XML doc của gói.
- Viết `docs/cai-thien/hoan-tac-khao-sat.md` (tóm tắt một trang rồi phần kỹ thuật, bảng so sánh bốn cách, máy trạng thái, đề cương thử tay, câu cần chốt).

## Kết luận

1. Revit không có hàm hoàn tác cho add-in (đã quét `Document`, bốn đời). Chỉ có `PostCommand(PostableCommand.Undo / Redo)`, có đủ cả bốn đời, chữ ký giống nhau.
2. `TransactionGroup.RollBack` không làm lại được (tài liệu API nói rõ) nên không thể có "Hủy hoàn tác" thật; giữ nhóm mở xuyên lệnh còn chặn đóng file (`Document.Close` ném lỗi) và gộp việc của người dùng: loại.
3. Thao tác bù (xoá cái vừa tạo, khôi phục giá trị) không trả lại đúng mã phần tử và phần tử bị xoá / sửa: chỉ làm dự phòng hẹp cho lượt chỉ tạo mới.
4. "Hủy hoàn tác" của chủ dự án chính là Redo của Revit.
5. Cần "sổ ngăn xếp hoàn tác" (`UndoLedger`) dựng từ `DocumentChanged` để biết bước nào của lượt chat nằm trên cùng; add-in đã có sẵn nửa đầu (`PromptModelTracker`).

## Đề xuất

Cách 3: Undo / Redo thật của Revit qua `PostCommand` + sổ bước + hàng rào (Undo nhầm bước không phải của add-in thì Redo ngay) + kiểm chéo bằng id. Dự phòng: nút chỉ hướng dẫn Ctrl+Z N lần (đã có ở N8); dự phòng hẹp: xoá bù cho lượt chỉ tạo mới. Khoảng 6 việc. Hoàn tác không phải lệnh của Claude: không qua `ToolContext.Write`, không cổng ngưỡng, không lệnh MCP mới; nhật ký thêm một dòng riêng; `SafetyBypassTests` thêm danh sách cho phép chỗ gọi `PostCommand`.

## Chưa kiểm được ("chưa chạy trên Revit thật")

`PostCommand(Undo/Redo)` gọi từ `ExternalEvent`; số mục ngăn xếp sau `Assimilate` và `StairsEditScope`; có sự kiện thừa khi `Assimilate`; ngăn xếp có bị xoá khi đồng bộ trung tâm / tải lại; ngăn xếp chung giữa các file; Redo trả đúng mã phần tử. Đề cương thử 12 bước ở mục 8 của tài liệu khảo sát.

## Con số chờ chủ dự án duyệt

| Số | Dùng ở đâu | Khách thấy gì | Đề xuất | Lý do |
| --- | --- | --- | --- | --- |
| Chờ mỗi bước hoàn tác / làm lại | `UndoHost` | Quá thì báo "Revit đang bận", dừng, hướng dẫn Ctrl+Z | 20 giây | Hạn mức bước lệnh khác nhỏ hơn; một Undo thường dưới 1 giây |
| Số bước tối đa mỗi lần hoàn tác tự động | `UndoLedger` | Lớn hơn thì nút tắt, chỉ hướng dẫn Ctrl+Z | 60 | Lượt chat nhiều lệnh hơn trần 40 bước của `run_steps` |

## Quyết định tự chọn

- Không dùng nhóm giữ mở xuyên lệnh (lý do ở mục 2.3 tài liệu khảo sát).
- Chỉ hoàn tác lượt cuối, chỉ khi chưa có thay đổi nào chen vào; khoá ô nhập khi thẻ xác nhận đang mở; không cho Dừng giữa lúc đang hoàn tác (đều ghi ở "Điểm cần chủ dự án chốt", mục 9).
- Không viết mã, không thêm thư viện, không đụng CI (không cần CI).

## Điểm cần chủ dự án chốt

Năm điểm ở mục 9 của `docs/cai-thien/hoan-tac-khao-sat.md` (hoàn tác một lần hết nhiều bước; cậu đã tự sửa thì tắt nút; gõ tin mới khi thẻ mở; báo Claude biết đã hoàn tác; hai con số ở bảng trên).

## Tiến độ

Xong. Không có việc dở. Bước kế: chủ dự án duyệt hướng và năm điểm, rồi luồng điều phối giao bước triển khai (khoảng 6 việc, mục 2.6 tài liệu khảo sát).
