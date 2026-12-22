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
| F2 | 22/12/2026 | Đính kèm ảnh, PDF, Word vào ô nhập theo từng tin | chờ chủ dự án báo sửa | |

## Chi tiết từng mục

### F1 — Thẻ hỏi / thông báo mở cửa sổ riêng (22/12/2026) — chờ chủ dự án báo sửa

- **Nguyên văn:** "popup thông báo và lên plan mở ra ngoài, không đẩy vào trong khung nội dung chat làm mất ô nhập nội
  dung chat"
- **Hiểu là** (chốt bằng nút bấm 22/12/2026):
  - chỗ mở: "Cửa sổ riêng (đề xuất)", một cửa sổ nhỏ nổi trên Revit;
  - thẻ chuyển đi: "Thẻ hỏi và thông báo (đề xuất)": thẻ kế hoạch chờ đồng ý, thẻ "Sẽ làm" (xem trước), hỏi xoá, thông
    báo. Hoàn tác, "Đã tạo", tin đang chờ vẫn ở chỗ cũ.
- **Đổi chốt cũ:** phần "mọi thông báo và hỏi xác nhận nằm trong khung chat" của 11/12/2026, riêng cho các thẻ trên.
  Luồng chính đã ghi vào `CLAUDE.md`.
- **Luồng chính lưu ý (22/12/2026):** thẻ hỏi xoá và "Sẽ làm" là mặt ngoài của cổng an toàn và hạn chờ của lệnh
  (`ApprovalPause`): cửa sổ riêng không được chặn luồng chính của Revit vô hạn. Nhánh mới nhất của khung chat:
  `rvt/ux3-test` @ `d7c5a45`; khi được báo sửa thì hỏi lại nhánh xuất phát.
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

### F2 — Đính kèm ảnh, PDF, Word vào ô nhập (22/12/2026) — chờ chủ dự án báo sửa

- **Nguyên văn:** "chưa gửi được hình ảnh, file tài liệu vào ô input để làm tài liệu mẫu"
- **Hiểu là** (chốt bằng nút bấm 22/12/2026):
  - kiểu dùng: "Đính kèm theo tin (đề xuất)", dùng trong cuộc trò chuyện đó, không thành thư viện mẫu;
  - loại file: "Ảnh (PNG, JPG),PDF,Word (.docx)"; CAD (DWG) không chọn;
  - cách đưa vào: "Cả ba cách (đề xuất)": nút đính kèm, kéo thả, Ctrl+V ảnh chụp màn hình.
- **Hiện có** (đọc từ mã): khung chat chỉ có "Đính kèm bảng" (.csv, .txt, .tsv, .xlsx) trên `rvt/ux3-gop-test`. Bộ đọc
  Word đã có (`src/AIchatREVIT.Skills/Docx/DocxReader.cs`). Bộ đọc PDF có chữ (`src/AIchatREVIT.PdfReader/`) đang làm ở
  việc thư mục dự án, nhánh `rvt/tmda-gop-ux3`, chưa có trong bản thử. Chưa thấy đường nào gửi ảnh của khách đi.
- **Cách sửa đề xuất:**
  - thêm nút đính kèm, kéo thả, dán ảnh; file đã chọn hiện thành nhãn nhỏ cạnh ô nhập, bỏ được trước khi gửi;
  - Word và PDF: add-in lấy chữ rồi gửi kèm tin; không mở quyền đọc file cho trợ lý;
  - ảnh: gửi kèm tin dưới dạng ảnh. Trước khi viết phải tra tài liệu Claude Code hiện hành để chọn cách gửi;
  - dùng lại bộ đọc Word và PDF có sẵn, không thêm bộ đọc thứ hai.
- **Chia bước:** (1) ảnh và Word; (2) PDF, sau khi việc thư mục dự án có bộ đọc PDF ổn định.
- **Giới hạn biết trước:** PDF scan và bản vẽ chỉ có nét trong PDF chưa đọc được; Word chỉ lấy chữ, không lấy hình.
- **Rủi ro:** vừa. Gửi thêm dữ liệu của khách tới máy chủ mô hình; file lạ từ ngoài; tốn hạn mức hơn. Chưa thử được
  với Claude Code thật ở đây.
- **Quy trình:** đầy đủ.
- **Chờ duyệt khi làm:** số file mỗi tin, dung lượng tối đa mỗi file, số trang PDF, chữ trên nút và câu báo lỗi; file
  đính kèm có lưu vào lịch sử trò chuyện không.
- **Đụng việc đang chạy:** thư mục dự án (bộ đọc PDF, bộ cài), lịch sử trò chuyện, F1 (cùng `ChatPane.xaml`).
- **Đổi chốt cũ:** không.
- **Phải trình chủ dự án trước khi viết mã** (luồng chính nêu 22/12/2026):
  - đường đưa ảnh, file tới mô hình khi Claude Code chạy với công cụ có sẵn bị tắt, thư mục làm việc trống; tra tài
    liệu hiện hành; có nới giới hạn nào không;
  - câu báo cho khách rằng ảnh, tài liệu được gửi lên máy chủ mô hình, và có tăng số bản lời báo dữ liệu không;
  - số file và dung lượng tối đa.
- **An toàn khi đọc Word:** như quy tắc Skill vẽ: chỉ lấy chữ, không chạy macro, không mở liên kết hay nội dung nhúng,
  tắt DTD, giới hạn cỡ trước và sau giải nén.
- **Khác gì việc thư mục dự án:** ở đó khách gắn một thư mục cho dự án, trợ lý đọc file trong đó và rút thành quy tắc
  dùng lâu dài; F2 là gửi kèm vài file vào đúng một tin, không lưu thành quy tắc. Dùng chung bộ đọc Word, PDF.
- **Thử tay trên Revit:** dán ảnh chụp mặt bằng rồi gõ "vẽ tường theo ảnh này"; kéo một file Word ghi chiều cao tường;
  bỏ một file trước khi gửi; thử file quá lớn và file sai loại.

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
