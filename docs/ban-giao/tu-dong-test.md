# Test độc lập chế độ "Tự động" (nhánh `rvt/tu-dong-test`, từ `2ef1c79`)

Kết luận: **ĐẠT** trên máy cloud và CI, sau khi sửa các lỗi dưới. CI lần thường `51723903551` trên `a63be5c` xanh ngay lượt
đầu (build Revit 2024, net48 6352 + 3 bài). Chưa có lần chạy đủ (net8.0 mới chỉ biên dịch, chưa có ảnh giao diện). Chưa chạy
trên Revit thật, Claude Code thật.

## Lỗi tìm được và đã sửa

| Mức | Lỗi | Sửa |
| --- | --- | --- |
| Trung bình | Báo cáo ghi "Xoá N phần tử"… ngay lúc tự đồng ý, kể cả khi lệnh sau đó lỗi và hoàn tác | Lệnh lỗi thì dòng có đuôi "(Lệnh sau đó báo lỗi, việc này có thể chưa làm.)"; đọc file, xuất, ảnh đổi thành "Cho đọc / Cho xuất / Cho gửi" |
| Thấp (khe hẹp) | Lệnh đọc còn sót của lượt trước (vd `get_view_image`) chạy trong lượt tự động kế tiếp thì được tự đồng ý, tính vào số ảnh và báo cáo của lượt mới. Lệnh ghi đã bị chặn từ trước | `ToolService` từ chối mọi lệnh của lượt cũ / lượt đã Dừng khi lượt đang chạy là tự động. Lượt thường không đổi |
| Thiếu test | Bỏ nhánh "lượt tự động không ghi sang file khác" mà không bài nào đỏ | Thêm bài |
| Thiếu test | Bài quét mã không bắt được chỗ mới bật công tắc bằng `StartChatTurn(true, …)` | Thêm danh sách đóng các file nhắc `AutoTurn` |
| Nhỏ | Chú thích XML đặt sai chỗ ở `ProjectSession.cs`; tên file trong dòng đổi file chưa gộp một dòng | Sửa |

Không sửa bài test nào có từ trước nhánh `rvt/tu-dong-test`.

## Đã soi, không thấy lỗi

- Dừng lúc cổng đang xét: công tắc kiểm token trong cùng khoá ghi dòng báo cáo; việc đọc file bị huỷ theo token lượt.
- `run_steps` (bước xoá / sửa, kế hoạch), lệnh gói shop: lượt chạy thử không qua cổng thật nên không ghi hai lần.
- Lượt tự nối: chỉ khung chat đặt `ContinuesTurn`; Dừng, lỗi, Xem trước, "Lưu cách vẽ", tin chờ thì không nối; là dòng hệ
  thống nên "Làm lại câu trước" không lấy nhầm.
- Trạng thái đọc file giữ sang lượt nối chỉ làm trần chặt hơn (khoá theo mã danh sách).

## Cấy lỗi (bản sao tạm, lọc `TuDong` và `DoiFile`)

Bỏ kiểm `_on`, bỏ kiểm Dừng, bỏ thế hệ lượt, thẻ đổi file tự đồng ý, bỏ từ chối đổi file, bật công tắc từ `McpHost`,
luôn bật, đặt lại bộ đếm ở lượt nối, nối quá 1 lần, nối khi đang Xem trước, bỏ chặn lệnh sót, bỏ kiểm Dừng của lệnh sót,
bỏ đánh dấu lỗi, `ask_user` vẫn hiện: đều có bài đỏ (sau khi thêm bài). Bỏ `!turn.Auto` trong `TryAutoFollowUp` không đỏ
vì chỗ gọi đã kiểm `turn.Auto`.

## Số liệu

- `dotnet test` net10.0: 6367 / 6367.
- Build bốn đời Revit: 0 lỗi. Biên dịch test ba nền: 150 cảnh báo, bằng `d81b6f8`. `UiSnapshot`: build đạt.

## Còn lại (không sửa)

- Đóng khung chat giữa lượt tự động: lượt vẫn chạy và vẫn tự đồng ý (không thẻ nào mở lại khung chat); muốn Dừng phải mở
  lại khung. Chủ dự án chốt 25/12/2026: "Vẫn làm tiếp".
- Mở lại cuộc trò chuyện cũ từng chạy tự động: có thể không gửi câu "đã tắt"; thẻ của add-in vẫn hỏi như thường.
- Lệnh quá hạn chờ ("chưa rõ kết quả") mà sau đó lỗi: dòng báo cáo không được đánh dấu.
- Câu chữ mới, đã duyệt 25/12/2026: "Cho đọc / Cho xuất / Cho gửi" và đuôi dòng lỗi (`docs/tu-dong/cho-duyet.md`).

## Bài test chập chờn (28/12/2026, nhánh `rvt/tu-dong-test-on-dinh` từ `cc626a1`)

Kết luận: lỗi ở cách viết bài test, không ở mã add-in. `TheFollowUp_IsSentOnce_…` đỏ một lần khi chạy cả bộ trên máy cloud; lặp riêng bài đó
46.695 lần (net10.0, 6 luồng cùng lúc) thì đỏ 871 lần, do hai khe:

1. (781 lần) Bên trả lời giả đọc trường `Hold` ba lần, test đặt `Hold = null` chen giữa thì bên giả ném lỗi. Sửa: đọc một lần, báo hiệu khi lượt tới
   thay cho vòng `Task.Delay(10)`.
2. (90 lần) `InlineUiDispatcher` chạy việc giao diện ngay trên luồng nền, nên lượt nối mở trước khi `StartTurn` của lượt trước ghi `CurrentTurn`; giá
   trị mới bị ghi đè, test chờ nhầm lượt cũ. Add-in dùng `WpfUiDispatcher` (luôn `BeginInvoke`) nên không có khe này. Sửa: dùng
   `QueuedUiDispatcher`, chạy tới khi khung chat hết việc (`RunToIdleAsync`).

`TuDongReviewViewModelTests.TheAddinsOwnMessage_…` hở kiểu 2 (35 lần trên 991.637), sửa cùng cách. Sau sửa: 676.820 và 1.220.457 lần, không đỏ; cả bộ
6425 / 6425; ba lỗi cấy vào sản phẩm (bỏ ưu tiên tin chờ, nối 2 lần, mất cờ nối) đều bị bắt. Không đụng `src/`, không bỏ kiểm tra nào, thêm hai.

Mô phỏng một luồng giao diện như add-in, tin thứ hai gửi ở thời điểm ngẫu nhiên: 34.015 lần, không mất tin, không gửi hai lần, không sai thứ tự. Chưa
đo trên net48 / Windows; các bài khác dùng `InlineUiDispatcher` chưa soát. Bài mới mà có lượt tự nối hay tin xếp hàng thì dùng `RunToIdleAsync`.
