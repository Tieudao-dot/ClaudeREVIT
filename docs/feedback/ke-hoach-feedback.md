# Feedback của chủ dự án và kế hoạch sửa

Thread "Feedback" giữ file này, trên nhánh `rvt/feedback` (chỉ tài liệu). Quy tắc chung: `CLAUDE.md`.

## Cách làm

- Chủ dự án gõ feedback vào thread Feedback. Mỗi feedback ghi **nguyên văn** kèm ngày, đánh số F1, F2…, rồi lên kế hoạch.
- **Chỉ sửa mã khi chủ dự án báo sửa** (ví dụ "sửa F2", "sửa hết").
- Khi được báo sửa: báo luồng chính mục và vùng mã sẽ đụng, chờ nhánh xuất phát; nhánh `rvt/fb-<việc>` và nhánh test
  kết thúc bằng `-test`; agent viết và agent test khác nhau.
- Repo đang công khai: không đưa ảnh chụp, file `.rvt`, dữ liệu dự án thật hay thông tin cá nhân vào file này.

## Trạng thái

`mới ghi` → `đã lên plan` → `chờ chủ dự án báo sửa` → `đang sửa` → `đã sửa` (kèm nhánh, commit, CI); hoặc `không làm`.

## Bảng theo dõi

| Số | Ngày | Tóm tắt | Trạng thái | Nhánh / commit / CI |
| --- | --- | --- | --- | --- |
| F1 | 22/12/2026 | Thẻ thông báo, thẻ kế hoạch mở ở cửa sổ riêng, không đẩy mất ô nhập | chờ chủ dự án báo sửa | |

## Chi tiết từng mục

### F1 — Thẻ hỏi / thông báo mở cửa sổ riêng (22/12/2026) — chờ chủ dự án báo sửa

- **Nguyên văn:** "popup thông báo và lên plan mở ra ngoài, không đẩy vào trong khung nội dung chat làm mất ô nhập nội
  dung chat"
- **Hiểu là** (chốt bằng nút bấm 22/12/2026):
  - chỗ mở: "Cửa sổ riêng (đề xuất)", một cửa sổ nhỏ nổi trên Revit;
  - thẻ chuyển đi: "Thẻ hỏi và thông báo (đề xuất)": thẻ kế hoạch chờ đồng ý, thẻ "Sẽ làm" (xem trước), hỏi xoá, thông
    báo. Hoàn tác, "Đã tạo", tin đang chờ vẫn ở chỗ cũ.
- **Đổi chốt cũ:** phần "mọi thông báo và hỏi xác nhận nằm trong khung chat" của 11/12/2026, riêng cho các thẻ trên.
  Luồng chính cần ghi vào `CLAUDE.md`.
- **Chỗ liên quan trong mã** (đọc trên `rvt/ux3-gop-test` @ `90d2c6c`, bản thử 26.12.4):
  - `src/AIchatREVIT.Chat/Views/ChatPane.xaml`: hàng 4 (ô nhập) cao tự động, `ApprovalCard` và `PreviewCard` gắn phía
    trên ô nhập; thẻ cao thì ô nhập bị đẩy khỏi khung. Suy từ mã, chưa dựng lại trên Revit;
  - `Views/ApprovalCard.xaml`, `Views/PreviewCard.xaml`;
  - `src/AIchatREVIT.Chat.Core/Safety/CardPrompts.cs`, `ApprovalCardViewModel.cs`;
  - mẫu cửa sổ theo giao diện Revit đã có: `Views/SkillEditorWindow.xaml`.
- **Cách sửa đề xuất:** dùng lại nội dung thẻ, đặt trong một cửa sổ không chặn (Revit vẫn xoay, phóng được), thuộc cửa
  sổ Revit, theo sáng / tối. Giữ nguyên các luật: chỉ nút trên cửa sổ mới đồng ý được; đóng cửa sổ, hết giờ, Dừng là
  "Không"; mỗi lúc một thẻ. Khung chat còn một dòng nhắc nhỏ "đang chờ bạn trả lời".
- **Rủi ro:** vừa đến cao, vì đụng cổng an toàn (cửa sổ bị che, mất, hoặc lỡ tự đồng ý).
- **Quy trình:** đầy đủ (viết và test bằng hai agent khác nhau).
- **Chờ duyệt khi làm:** tiêu đề cửa sổ, câu dòng nhắc, cửa sổ hiện ở đâu và cỡ bao nhiêu.
- **Đụng việc đang chạy:** thư mục dự án (thẻ hỏi trước khi đọc file) và lịch sử trò chuyện (thẻ hỏi xoá) có thể dùng
  cùng thẻ và cùng `ChatPane`; chọn nhánh xuất phát sau khi hỏi luồng chính.
- **Thử tay trên Revit:** bảo vẽ nhiều phần tử để hiện thẻ kế hoạch → cửa sổ riêng mở, ô nhập vẫn thấy; bấm Không, bấm
  X, bấm Dừng → mô hình không đổi; đổi sáng / tối; thu hẹp và hạ thấp khung chat.

Mẫu cho mỗi mục:

### F<số> — <tên ngắn> (<ngày>) — <trạng thái>

- **Nguyên văn:** "…"
- **Hiểu là:** … (điểm đã hỏi lại và câu trả lời)
- **Chỗ liên quan trong mã:** nhánh, commit, file, dòng
- **Cách sửa đề xuất:** …
- **Rủi ro:** thấp / vừa / cao, vì …
- **Quy trình:** gọn / đầy đủ
- **Câu chữ, con số chờ duyệt:** …
- **Đụng việc đang chạy:** …
- **Thử tay trên Revit:** bấm gì, gõ gì, phải thấy gì
