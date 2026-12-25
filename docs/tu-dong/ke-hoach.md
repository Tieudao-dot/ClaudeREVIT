# Chế độ "Tự động": kế hoạch

Kết luận (cập nhật 25/12/2026): chủ dự án đã chốt **"Tự đồng ý hết"** (CLAUDE.md của `rvt/quy-tac-lam-viec` @
`9e9d3f9`): lượt gửi có tick "Tự động" thì trợ lý không hỏi lại, và add-in tự đồng ý các thẻ xoá, quá ngưỡng, cộng dồn,
kế hoạch tạo mới, dữ liệu dự án, việc không hoàn tác, xuất nhiều / IFC, đọc file dự án, gửi ảnh. Không tick thì như cũ.
Mục 1 là bảng khảo sát ban đầu; cột "nếu nới" nay là việc đã làm, trừ thẻ đổi file.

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

### B. Thẻ an toàn và xin đồng ý: tự đồng ý ở lượt tự động

Không tick: mọi thẻ dưới đây hiện và cần khách bấm như cũ (không bấm trong 3 phút 30 là "Không"). Tick: tự đồng ý, ghi
mã `AutoApproved…` vào nhật ký lệnh và liệt kê trong báo cáo cuối. **Thẻ đổi file là ngoại lệ:** không hỏi và cũng
không ghi sang file khác.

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

- **Chỗ đặt:** ô tick "Tự động" ngay trên nút "Xem trước"; đang bật thì có một dòng nhắc phía trên ô nhập.
- **Nhớ trạng thái:** mặc định TẮT mỗi lần mở Revit, chỉ nhớ trong phiên, KHÔNG lưu ra đĩa. File
  `chat-preferences.json` chỉ nhớ `"autoWarningSeen":true` (đã đọc lời báo), không bật được gì.
- **Lần đầu tick:** hỏi một lần bằng thẻ (kể cả khi xoá cũng không hỏi nữa); không hỏi được hay khách không đồng ý thì
  không bật.
- **Lúc đang chạy:** khoá. Chế độ tính lúc bấm gửi; tin xếp hàng giữ trạng thái lúc bấm; "Làm thật", "Tiếp tục việc
  dở" theo ô tick lúc bấm; "Lưu cách vẽ vừa rồi" không tự động.
- **"Xem trước" cùng bật:** không ghi gì, không tự gửi lượt nối.
- **Lịch sử:** không đổi định dạng; lời dặn kèm theo không hiện và không lưu.
- **Tắt lại:** lượt thường đầu tiên sau một lượt tự động gửi kèm một câu báo trợ lý là đã tắt.

## 3. Báo cáo cuối

- Lượt xong: dòng "Chế độ Tự động: xong. Mình tự chọn N điểm…" kèm danh sách đã tự đồng ý (xoá bao nhiêu phần tử, lệnh
  nào vượt ngưỡng, đọc file nào, xuất gì, ảnh view nào) và lần không ghi vì đổi file.
- Dừng hay lỗi: chỉ báo khi đã có lần tự đồng ý hoặc từ chối.
- Danh sách tự chọn do trợ lý khai (`record_choice`), add-in không bảo đảm là đủ. Danh sách tự đồng ý do add-in ghi.
  Một dòng nghĩa là add-in đã đồng ý, không bảo đảm lệnh chạy thành công.

## 4. Câu trả lời kết thúc bằng câu hỏi

Lượt tự động xong không lỗi mà dòng cuối kết thúc bằng "?": add-in tự gửi một lần "tự quyết và làm tiếp" (tối đa
`AutoFollowUpsPerMessage` = 1 mỗi tin), hiện rõ là do add-in gửi. Lượt nối không đặt lại bộ đếm phần tử cộng dồn, số
ảnh, số nạp family, giới hạn đọc file. Không tự gửi khi Dừng, lỗi, xem trước, "Lưu cách vẽ", hay đang có tin chờ.

## 5. Cách làm trong mã

- `Tools.Core/AutoTurn.cs`: công tắc duy nhất. Chỉ `Chat.Core/Safety/AutoChatBackend.cs` bật, trong lúc lượt chạy; tắt khi
  lượt xong / lỗi và ngay khi Dừng.
- `ApprovalBroker.Ask`: chỗ duy nhất tự đồng ý; chỉ thẻ mang `AutoApproval` (mặc định không).
- `FileSwitchGate`: lượt tự động thì từ chối thay vì hỏi. `UserDialogTools`: `ask_user` trả ngay.
- `SafetyPolicyGate`, `ToolContext.Write`, trần số lượng, từ chối ghi, DocumentGuard: không đổi.
- Không thêm lệnh MCP, không đổi mô tả lệnh (trần danh sách lệnh không đổi). Một số mô tả lệnh vẫn nói "asks the user";
  lời dặn của lượt tự động nói rõ add-in tự đồng ý.
