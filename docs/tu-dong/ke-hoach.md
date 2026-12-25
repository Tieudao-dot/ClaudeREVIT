# Chế độ "Tự động": kế hoạch

Kết luận: phần làm được ngay (ô tick, chặn câu hỏi của trợ lý, báo cáo cuối lượt) không đụng cổng an toàn. Sau bản này,
tick "Tự động" **vẫn còn dừng** ở các thẻ an toàn và thẻ xin đồng ý (mục 1, nhóm B); nới các thẻ đó là việc chủ dự án
chọn.

Yêu cầu (chủ dự án, 25/12/2026, nguyên văn): "thêm check box tự động để khi giao task, tick chọn vào là Ai agent tự động
chạy không hỏi lại tớ vấn đề gì, tự nghiên cứu đưa ra phương án xử lý phù hợp nhất. Sau khi xong task thì báo cáo lại tớ
kết quả là được."

Nhánh `rvt/tu-dong` (tách từ `rvt/fb-dung-thu` @ `d81b6f8`), CI trên `rvt/tu-dong-test`.

## 1. Mọi chỗ add-in hoặc trợ lý dừng lại hỏi khách

### A. Trợ lý hỏi (không phải cổng an toàn): bản này xử lý

| Chỗ | Ai hỏi, vì sao | File | Khi "Tự động" |
| --- | --- | --- | --- |
| Cửa sổ câu hỏi (`ask_user`) | Trợ lý, cần chọn giữa vài phương án | `Tools.Core/UserDialogTools.cs` | Mã trả ngay cho trợ lý: "tự quyết, ghi bằng `record_choice`, làm tiếp". Không hiện cửa sổ |
| Câu hỏi viết trong câu trả lời rồi kết thúc lượt | Trợ lý, thiếu thông tin | lời dặn `Agent/ClaudeCode/ClaudeWorkspace.cs` | Mỗi lượt tự động gửi kèm lời dặn: không kết thúc bằng câu hỏi, tự chọn và ghi lại. Trợ lý vẫn có thể không theo: xem mục 4 |
| Câu dặn "Ask the user …" trong kết quả lệnh (đọc thư mục dự án quá hạn mức, lỗi thiếu loại…) | Chữ gửi trợ lý | nhiều file | Lời dặn của lượt đè lên: tự quyết việc vẽ; việc không quyết được thì làm phần còn lại và nêu trong báo cáo |

### B. Thẻ an toàn và xin đồng ý: bản này KHÔNG đổi

Mọi thẻ dưới đây vẫn hiện và vẫn cần khách bấm. Không bấm trong 3 phút 30 là "Không".

| Thẻ | Khi nào | File | Nếu nới (Tự động tự đồng ý): được gì | Mất gì |
| --- | --- | --- | --- | --- |
| Xoá | Mọi lệnh xoá | `Tools.Core/SafetyPolicy.cs` | Việc dọn, sửa lại chạy liền | Có thể xoá nhầm mà khách không biết; Ctrl+Z được nếu còn mở Revit |
| Sửa / tạo nhiều phần tử, cộng dồn trong lượt | Quá 50 | `SafetyPolicy.cs` | Đây là chỗ dừng hay gặp nhất khi vẽ cả tầng | Một lần hiểu sai tạo / đổi hàng trăm phần tử |
| Danh sách kế hoạch (dựng cả tầng, cả nhà) | Tạo mới quá 50 | `SafetyPolicy.cs` | Dựng nhà một mạch (trần 300 vẫn giữ) | Không xem trước được danh sách |
| Đổi file giữa chừng | Khách chuyển file sau khi gửi tin | `Tools.Core/TurnDocument.cs` | Ít lợi | Vẽ nhầm vào file khác. Đề xuất: không bao giờ nới |
| Xuất nhiều / IFC | Quá 20 sheet hoặc IFC | `SafetyPolicy.cs` | Xuất hàng loạt không dừng | Ra nhiều file trong `Documents\AIchatREVIT\Xuat`; không đụng mô hình |
| Việc khó hoàn tác (phát hành lần sửa, ghi đè mã hiệu) | Vẽ shop | `Groups/ShopRevisionTools.cs`, `ShopNumberingTools.cs` | Chạy liền | Hồ sơ đã phát hành khó sửa lại. Đề xuất: không nới |
| Ghi danh sách tờ, sổ trình duyệt | Vẽ shop | `Groups/ShopRegisterTools.cs` | Chạy liền | Ctrl+Z không lùi được. Đề xuất: không nới |
| Đọc file trong thư mục dự án | Mỗi lần đọc | `Chat.Core/Projects/ProjectReadConsent.cs` | Đọc hồ sơ rồi làm luôn | Nội dung file được gửi đi mà khách không xem danh sách |
| Gửi ảnh view | Trợ lý muốn xem view | `Tools.Core/IImageConsent.cs` | Tự kiểm hình | Ảnh mô hình được gửi đi mà khách không biết |

### C. Chỗ dừng khác (không thuộc trợ lý hỏi, giữ nguyên)

- "Revit đang bận" (khách đang mở hộp thoại hay đang trong lệnh khác): phải tự đóng.
- Hết hạn mức, mất mạng, chưa đăng nhập: lượt dừng kèm câu báo.
- Thẻ "Sẽ làm" (khách tự bật "Xem trước"), thẻ hoàn tác, xoá lịch sử, xoá skill, đăng xuất: do khách bấm mà ra.
- Bật skill `Admin` mới: khách xem rồi bật, ngoài lượt chat.

## 2. Ô tick

- **Chỗ đặt:** ô tick "Tự động" ngay trên nút "Xem trước", cạnh ô nhập. Màu, chữ, khoảng cách theo theme.
- **Nhớ trạng thái:** mặc định TẮT, nhớ theo máy (`settings\chat-preferences.json`, chỉ ghi `"autoMode":true` khi bật).
- **Lúc đang chạy:** khoá, như "Xem trước". Chế độ tính lúc bấm gửi.
- **Tin xếp hàng, "Tiếp tục việc dở", "Làm thật":** theo ô tick lúc tin được gửi đi.
- **"Xem trước" cùng bật:** không hỏi, không ghi gì; vẫn ra thẻ "Sẽ làm" và chờ khách bấm (khách tự bật Xem trước).
- **"Gửi ngay" (chen tin):** chưa có trong mã; khi làm thì tin chen dùng ô tick lúc bấm.
- **"Lưu cách vẽ vừa rồi":** không chạy chế độ tự động (khách cần xem nháp).
- **Lịch sử:** không đổi định dạng; lời dặn kèm theo không hiện và không lưu vào lịch sử.
- **Tắt lại:** lượt thường đầu tiên sau một lượt tự động gửi kèm một câu báo trợ lý là đã tắt.

## 3. Báo cáo cuối lượt

- Trợ lý tóm tắt kết quả như mọi lượt (quy tắc sẵn có).
- Có điều tự chọn thì cửa sổ "đã tự chọn" hiện như hiện nay (`record_choice`), xem lại được bằng nút.
- Lượt tự động xong bình thường thì thêm một dòng trong khung chat, ví dụ: "Chế độ Tự động: xong. Mình tự chọn 3 điểm,
  bấm «Xem lại lựa chọn» để xem." Dừng hay lỗi thì không có dòng "xong".
- Danh sách tự chọn do trợ lý khai; add-in không bảo đảm là đủ.

## 4. Trợ lý vẫn hỏi bằng chữ cuối câu trả lời

Bản này: chỉ dặn (mục 1A). Hai cách chặn chắc hơn, **chưa làm** vì đụng cổng an toàn hoặc vẫn phải bấm:

1. Add-in tự gửi thêm một câu "tự quyết và làm tiếp" (tối đa 1 lần mỗi tin). Nếu gửi như tin thường thì bộ đếm "quá 50
   phần tử trong một lượt" bị đặt lại, tức nới cổng; làm đúng thì lượt nối phải **không** đặt lại bộ đếm, sửa ở
   `Chat.Core/Safety/GuardedChatBackend.cs` (chỉ chặt hơn). Cần hỏi trước.
2. Hiện nút "Để trợ lý tự quyết" dưới câu trả lời: an toàn, nhưng khách vẫn phải bấm.

## 5. Nếu chủ dự án chọn nới thẻ

Mọi thẻ ở mục 1B đều đi qua một hàm: `ApprovalBroker.Ask` (`Tools.Core/ApprovalBroker.cs`). Nới sẽ sửa ở đó: khi lượt
đang chạy là lượt tự động (`AutoTurn`) và loại thẻ nằm trong danh sách được chọn thì trả "đồng ý" và ghi vào báo cáo.
Mỗi nơi tạo thẻ phải ghi thêm loại thẻ. Bản này không có đường đó; `SafetyBypassTests` và các bài canh giữ nguyên.

## 6. Cách chặn trong mã (bản này)

- `Tools.Core/AutoTurn.cs`: một cờ "lượt đang chạy là tự động", an toàn đa luồng.
- `Chat.Core/Safety/AutoChatBackend.cs`: đầu mỗi lượt đặt cờ theo `ChatTurnRequest.Auto` và gắn lời dặn vào lời gửi.
- `UserDialogTools`: cờ bật thì `ask_user` trả ngay, không đưa câu hỏi lên.
- Không thêm lệnh MCP, không đổi mô tả lệnh (trần danh sách lệnh không đổi).
