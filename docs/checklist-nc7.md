# Checklist thử tay — đợt N7: lịch sử trò chuyện theo từng file dự án

*09/12/2026. Nhánh `rvt/nc7-lich-su`. **Chưa chạy trên Revit thật**: máy build là Linux, không có Revit. Mọi bước dưới đây
chờ chủ dự án thử trên Windows có Revit (nên thử ít nhất một đời nhóm cũ 2024 và một đời nhóm mới 2025 trở lên).*

Chuẩn bị: cài bản add-in của nhánh này; tạo hai file dự án mới từ template mặc định, lưu thành `Thu-A.rvt` và `Thu-B.rvt` ở
một thư mục thử (không dùng file dự án thật của khách). Thư mục dữ liệu: `%LocalAppData%\AIchatREVIT\`.

## 1. Màn hình lần chạy đầu (lời văn mới)

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 1.1 | Mở Revit, mở khung chat (máy đã từng đồng ý bản cũ) | Màn hình "dữ liệu và an toàn" hiện lại một lần (lời văn đổi nên hỏi lại) |
| 1.2 | Đọc màn hình | Có hai đoạn mới: lịch sử trò chuyện của từng file lưu trên máy, không gửi đi đâu, không mã hoá, tắt / xoá ở menu "Lịch sử"; ảnh chụp view chỉ gửi tới Anthropic khi bạn cho phép |
| 1.3 | Bấm đồng ý, đóng rồi mở lại Revit | Màn hình không hiện lại |

## 2. Lưu và hiện lại lịch sử khi mở lại Revit

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 2.1 | Mở `Thu-A.rvt`. Trên thanh trên cùng của khung chat, cạnh nút "Cuộc trò chuyện mới", bấm "Lịch sử" | Bảng nhỏ (màu theo giao diện sáng / tối của Revit) ghi "Đang lưu lịch sử trò chuyện của "Thu-A.rvt"…", ba mục: "Tắt lưu lịch sử trò chuyện", "Xoá lịch sử của file này", "Xoá toàn bộ lịch sử" |
| 2.2 | Bấm ra ngoài bảng | Bảng đóng |
| 2.3 | Gõ "Vẽ 4 tường bao 6 × 4 m ở tầng 1" và chờ Claude làm xong | Như trước đây |
| 2.4 | Mở `%LocalAppData%\AIchatREVIT\history\` | Có một file tên là chuỗi chữ số (32 ký tự) `.json`; tên file không có chữ "Thu-A". Mở bằng Notepad: có câu của bạn, câu trả lời; không có đường dẫn hay tên file dự án, không có email / mã đăng nhập |
| 2.5 | Đóng Revit hẳn, mở lại, mở `Thu-A.rvt` | Khung chat hiện dòng "Lịch sử trò chuyện đã lưu của "Thu-A.rvt" (… tin)." rồi đúng các tin cũ |
| 2.6 | Gõ "Tường vừa vẽ dài bao nhiêu?" | Claude trả lời theo đúng cuộc trò chuyện cũ (nhớ đã vẽ 4 tường), không hỏi lại từ đầu |

## 3. Hai file không lẫn lịch sử

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 3.1 | Mở thêm `Thu-B.rvt` (vẫn mở `Thu-A.rvt`) | Khung chat chuyển sang cuộc trò chuyện trống của `Thu-B` (có dòng "Khung chat đang theo file "Thu-B.rvt"."), không còn tin của `Thu-A` |
| 3.2 | Gõ "Tạo lưới trục 3 × 3, bước 5 m" | Claude làm trên `Thu-B` |
| 3.3 | Bấm sang một view của `Thu-A` (thanh tab view hoặc Window › Switch Windows) | Khung chat hiện lại đúng cuộc trò chuyện của `Thu-A` |
| 3.4 | Bấm lại sang view của `Thu-B` | Đúng cuộc trò chuyện của `Thu-B` |
| 3.5 | Ở `Thu-A`, gõ một câu dài để Claude trả lời lâu; trong lúc Claude đang trả lời, bấm sang view của `Thu-B` | Khung chat báo "Bạn vừa chuyển sang file dự án khác: khung chat sẽ chuyển theo khi AIchatREVIT trả lời xong câu này."; Claude trả lời xong thì khung chat mới chuyển sang `Thu-B`; quay lại `Thu-A` thấy đủ câu trả lời |

## 4. Xoá, tắt

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 4.1 | Ở `Thu-B`: "Lịch sử" › "Xoá lịch sử của file này" | Hộp hỏi lại có nút "Xoá"; bấm Huỷ thì không đổi gì; bấm "Xoá" thì khung chat trống, file `.json` của `Thu-B` mất; `Thu-A` không đổi |
| 4.2 | Ở `Thu-A`: bấm "Cuộc trò chuyện mới" | Khung chat trống, file `.json` của `Thu-A` bị xoá (như trước đây: cuộc trò chuyện cũ bỏ đi) |
| 4.3 | Chat vài câu ở cả hai file rồi "Lịch sử" › "Xoá toàn bộ lịch sử", bấm "Xoá" | Thư mục `history\` không còn file `.json` nào; khung chat trống; báo "Đã xoá toàn bộ lịch sử trò chuyện trên máy này." |
| 4.4 | "Lịch sử" › "Tắt lưu lịch sử trò chuyện", chat một câu, đóng Revit, mở lại file | Không có file mới trong `history\`; mở lại không thấy câu vừa chat. `settings\chat-history.json` ghi `"enabled":false` |
| 4.5 | "Lịch sử" › "Bật lưu lịch sử trò chuyện" | Báo "Đã bật lưu lịch sử trò chuyện cho từng file dự án."; từ câu sau lịch sử được lưu lại |

## 5. File chưa lưu, Save As, đóng file

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 5.1 | File › New › Project (chưa lưu), chat một câu; mở bảng "Lịch sử" | Ghi "…chưa được lưu: cuộc trò chuyện chỉ giữ tới khi đóng file…"; `history\` chưa có file mới |
| 5.2 | Lưu file đó thành `Thu-C.rvt` | Có file `.json` mới trong `history\` chứa câu vừa chat |
| 5.3 | Mở `Thu-A.rvt`, File › Save As › `Thu-A2.rvt` | Khung chat giữ nguyên cuộc trò chuyện; đóng Revit, mở `Thu-A2.rvt` thấy lịch sử đó |
| 5.4 | Đóng `Thu-C.rvt` (đóng hết view của nó) | Không báo lỗi; mở lại `Thu-C.rvt` thấy lịch sử |
| 5.5 | (Thêm ở bước test N7) Mở `Thu-A.rvt`, chat một câu, sửa mô hình một chút (vd vẽ thêm một tường tay) cho có thay đổi chưa lưu; bấm đóng file (File › Close); ở hộp "lưu thay đổi?" bấm **Cancel** | File vẫn mở và khung chat **vẫn hiện đúng cuộc trò chuyện** của `Thu-A` (không trống, không có dòng "Chưa mở file dự án nào"); chat tiếp được; câu mới vẫn vào lịch sử của `Thu-A` |
| 5.6 | (Thêm ở bước test N7) Trong lúc Claude đang trả lời một câu dài ở `Thu-A`, đóng `Thu-A` (chọn không lưu), rồi mở ngay `Thu-B.rvt` | Claude trả lời xong thì khung chat chuyển sang đúng lịch sử của `Thu-B`; đóng Revit, mở lại `Thu-A` thấy cả câu trả lời vừa rồi; lịch sử của `Thu-B` không lẫn tin của `Thu-A` |

## 6. Làm việc nhóm và cloud (nếu có điều kiện)

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 6.1 | File workshared: tạo bản local từ file trung tâm, chat, đóng; tạo bản local thứ hai từ cùng file trung tâm, mở | Thấy lịch sử của bản local thứ nhất (cùng file trung tâm thì dùng chung lịch sử trên máy này) |
| 6.2 | Mô hình trên Autodesk Docs (nếu có): mở, chat, đóng Revit, mở lại | Thấy lịch sử |

## 7. Claude không nhớ tiếp (lịch sử vẫn hiện)

| Bước | Làm gì | Phải thấy |
| --- | --- | --- |
| 7.1 | Có lịch sử ở `Thu-A`; cài bản add-in mới hơn (số phiên bản khác), mở `Thu-A` | Tin cũ vẫn hiện, cuối có dòng "AIchatREVIT vừa được cập nhật nên Claude bắt đầu cuộc trò chuyện mới…"; câu kế tiếp Claude không nhớ câu cũ |
| 7.2 | (Tuỳ chọn) Mở `history\<mã>.json` bằng Notepad, xoá vài ký tự cho hỏng JSON, mở lại file dự án | Khung chat báo "Lịch sử đã lưu của file này bị hỏng…", không treo, chat tiếp được; lần lưu sau ghi đè file hỏng |

## 8. Không treo, không lỗi

- Trong mọi bước trên Revit không hiện hộp lỗi của add-in; đóng Revit khi khung chat đang mở không treo.
- Đổi giao diện sáng / tối của Revit khi bảng "Lịch sử" đang mở: màu bảng đổi theo.
