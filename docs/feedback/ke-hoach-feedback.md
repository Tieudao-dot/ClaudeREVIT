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
| F1 | 22/12/2026 | Thẻ thông báo, thẻ kế hoạch mở ở cửa sổ riêng, không đẩy mất ô nhập | đã sửa, chờ thử trên Revit thật | `rvt/fb-dinh-kem-test` @ `3e596a4`, CI `51155493659` xanh |
| F2 | 22/12/2026 | Đính kèm ảnh, PDF, Word vào ô nhập theo từng tin | đã sửa phần ảnh và Word, chờ thử; PDF để sau | `rvt/fb-dinh-kem-test` @ `3e596a4`, CI `51155493659` xanh |
| F3 | 22/12/2026 | Báo khi dừng chờ trả lời; chế độ tự chọn làm một mạch rồi báo lại bằng popup | đã sửa, chờ thử trên Revit thật | `rvt/fb-dinh-kem-test` @ `3e596a4`, CI `51155493659` xanh |
| F4 | 22/12/2026 | Bớt thông báo lúc mới vào dùng | đã sửa, chờ thử trên Revit thật | `rvt/fb-dinh-kem-test` @ `3e596a4`, CI `51155493659` xanh |
| F5 | 22/12/2026 | Lỗi: mở lại file thiết kế thì mất cuộc trò chuyện | đã lên plan, chủ dự án báo sửa phần phòng mất; nguyên nhân gốc chờ phép thử | |
| F6 | 22/12/2026 | Tự nén cuộc trò chuyện khi gần quá dài | đã sửa, chờ thử trên máy thật | `rvt/fb-dinh-kem-test` @ `3e596a4`, CI `51155493659` xanh |

**Sau khi gộp (23/12/2026):** nhãn thẻ câu hỏi và bật tự nén cho khung chat ở `rvt/fb-gop-nhan-test` @ `ac18783`, CI
`51220810261` xanh. Giới hạn đã biết: máy khách đặt `DISABLE_COMPACT` thì có thể vẫn không tự nén (cần thử tay).

**Tự nén do add-in làm (23/12/2026):** nấc 1 (chỉ đo số token) và dòng "ước tính … USD" (chỉ hiện khi chắc) ở
`rvt/fb-tu-nen-addin-test` @ `8f58bfc`, CI `51247617983` xanh, vào bản 26.12.6. Nấc 2 (nén) chờ chủ dự án thử nấc 1
theo `docs/checklist-fb-tu-nen-nac-1.md`; số và câu chữ đã duyệt.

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

### F3 — Báo khi dừng chờ; tự chọn thì làm một mạch rồi báo cáo (22/12/2026) — chờ chủ dự án báo sửa

- **Nguyên văn:** "khi ngắt giữa chừng do có câu hỏi cần tớ xác nhận phải có thông báo. Nếu yêu cầu tự đề xuất lựa
  chọn thì làm 1 mạch đến khi xong và gửi báo cáo dạng popup lại các nội dung bạn tự đề xuất"
- **Hiểu là** (chốt bằng nút bấm 22/12/2026):
  - nói về: "Add-in trong Revit (đề xuất)";
  - cách báo khi dừng chờ: "Cửa sổ, tiếng, nháy (đề xuất)": cửa sổ nổi, tiếng báo của Windows, biểu tượng Revit nhấp
    nháy dưới thanh taskbar;
  - được tự quyết: "Chỉ tự chọn cách vẽ (đề xuất)"; thẻ hỏi xoá, sửa, tạo hàng loạt, xuất file vẫn hỏi.
- **Đổi chốt cũ:** mở rộng F1: thêm cửa sổ báo cáo và cửa sổ câu hỏi ở ngoài khung chat (chốt 11/12/2026).
- **Hiện có** (đọc từ mã `rvt/ux3-test`): không thấy tiếng báo hay nhấp nháy; trợ lý hỏi lại bằng chữ thường trong khung
  chat rồi hết lượt, add-in không biết đó là câu hỏi.
- **Cách sửa đề xuất:**
  - thêm một lệnh "hỏi khách" của add-in (câu hỏi kèm các lựa chọn) để add-in biết chắc trợ lý đang chờ, mở cửa sổ có
    nút, kêu và nháy; thẻ xác nhận cũng kêu và nháy như vậy;
  - khách viết trong tin kiểu "tự đề xuất", "tự chọn đi": trợ lý không hỏi về cách vẽ, làm tới xong, ghi lại từng điều
    đã tự chọn qua một lệnh của add-in; hết lượt add-in mở cửa sổ báo cáo, xem lại được sau khi đóng;
  - lượt bị dừng hay lỗi giữa chừng vẫn hiện báo cáo phần đã chọn.
- **Giới hạn biết trước:** thẻ xác nhận vẫn có thể ngắt giữa chừng, và hết giờ thì tính là "Không". Danh sách tự chọn do
  trợ lý khai, add-in không đảm bảo đủ. Việc dài có thể chạm giới hạn thời gian một lượt.
- **Rủi ro:** vừa. Đụng cách hỏi của cổng an toàn (chỉ thêm cách báo, không nới luật).
- **Quy trình:** đầy đủ. Làm sau hoặc cùng F1 (chung cửa sổ).
- **Chờ duyệt khi làm:** câu chữ cửa sổ câu hỏi và báo cáo, có công tắc tắt tiếng không, thời gian chờ câu trả lời.
- **Thử tay trên Revit:** bảo vẽ một phòng mà thiếu chiều cao → phải có cửa sổ, tiếng, nháy (thử khi đang ở phần mềm
  khác); gõ "tự đề xuất, làm luôn" → không hỏi cách vẽ, cuối lượt hiện báo cáo.

F4, F5, F6 đến trong cùng một tin, **nguyên văn** (22/12/2026): "tắt bớt các thông báo khi vừa mới vào dùng đi. Lưu
giữ lịch sử cuộc trò chuyện theo file thiết kế. Tự nén phiên khi lượng token đến ngưỡng gần giới hạn"

### F4 — Bớt thông báo lúc mới vào (22/12/2026) — chờ chủ dự án báo sửa

- **Hiểu là** (nút bấm): thừa là "Thẻ giới thiệu, lời chào,Dòng tin hệ thống,Thẻ cài, đăng nhập, skill". Khối "Bắt đầu
  nhanh" không chọn, giữ nguyên.
- **Hiện có** (`rvt/ux3-gop-test`, `ChatPane.xaml`): các thẻ ghim đầu khung chat: thẻ "Bắt đầu" (cài, đăng nhập), lời
  chào ở file chưa có chat, thẻ thiết bị, thẻ "Admin vừa thêm skill".
- **Cách sửa đề xuất:** lời giới thiệu chỉ hiện lần đầu trên máy (xem lại trong Cài đặt); thẻ cài, đăng nhập chỉ hiện
  khi thật sự chưa dùng được, gọn một dòng; thẻ skill mới gọn một dòng, hiện một lần; bỏ các dòng tin hệ thống chỉ để
  báo cho biết, giữ tin lỗi và tin liên quan dữ liệu (chưa lưu được, chưa mở được lịch sử).
- **Không tắt được:** thẻ bắt buộc của quản lý thiết bị (kích hoạt, hết hạn).
- **Đổi chốt cũ:** chưa thấy; khi làm phải trình danh sách từng thẻ, từng dòng giữ hay bỏ.
- **Rủi ro:** thấp đến vừa. **Quy trình:** gọn; đầy đủ nếu đụng thẻ quản lý thiết bị.
- **Thử tay trên Revit:** máy đã đăng nhập, mở file mới và file cũ, đếm xem còn thẻ, dòng nào.

### F5 — Mở lại file thiết kế thì mất chat (22/12/2026) — đã lên plan, chủ dự án báo sửa phần phòng mất

- **Chốt ở luồng chính** (theo tin luồng chính 22/12/2026, chủ dự án bấm nút): việc phòng mất dữ liệu "Làm cả bốn",
  bản giữ lại "Chỉ giữ, không hiện". Thread lịch sử làm sau đợt 2; thread Feedback không sửa. Nguyên nhân gốc chờ phép
  thử do thread lịch sử nhờ chủ dự án.

- **Hiểu là** (nút bấm): "Mở lại file thì mất chat". Đây là lỗi, không phải tính năng mới.
- **Hiện có** (đọc từ mã): lịch sử lưu theo từng file đã lưu, công tắc "Lưu lịch sử trò chuyện" mặc định bật. File chưa
  lưu lần nào thì không lưu.
- **Chưa biết nguyên nhân.** Cần: số phiên bản đang dùng, các bước đã làm, file là file thường, file trung tâm hay bản
  sao, có dòng báo nào không. Việc sửa lịch sử đang làm ở thread khác (`docs/cai-thien/ke-hoach-lich-su.md`).
- **Cách lặp lại** (chủ dự án bấm chọn 22/12/2026): bộ cài "26.12.4"; file "Mới, chat rồi mới lưu"; "Tắt Revit rồi mở
  lại"; khung chat "Trống hẳn". Hỏi thêm cùng ngày: Revit "2024"; "Lưu khi Revit
  còn mở"; "Không có gì" (ổ trong máy, không đổi tên, không chuyển, không làm việc nhóm); dòng "Lịch sử trò chuyện đã
  lưu của…": "Không thấy". Còn chờ: thử lại và xem thư mục lịch sử. Đã báo luồng chính để
  chuyển thread lịch sử; thread Feedback không sửa phần này.
- **Cách sửa đề xuất:** đối chiếu với các lỗi mất lịch sử đã biết; viết bài test dựng lại đúng các bước; chỉ sửa khi
  dựng được lỗi. Có thể thread lịch sử làm thay, tránh hai bên cùng sửa.
- **Rủi ro:** cao (dữ liệu của khách). **Quy trình:** đầy đủ.
- **Thử tay trên Revit:** chat vài câu, lưu file, đóng Revit, mở lại file → tin cũ hiện lại.

### F6 — Tự nén cuộc trò chuyện khi gần quá dài (22/12/2026) — chờ chủ dự án báo sửa

- **Hiểu là** (nút bấm): "Cuộc chat quá dài (đề xuất)", không phải hạn mức gói.
- **Hiện có:** quá dài thì add-in báo, bảo bấm "Cuộc mới". Claude Code có việc tự nén của nó; chưa kiểm nó có chạy theo
  cách add-in gọi không.
- **Cách sửa đề xuất:** tra tài liệu Claude Code hiện hành trước. Có sẵn việc tự nén thì tìm vì sao vẫn báo quá dài;
  không có thì add-in tự xin tóm tắt khi gần ngưỡng rồi mở phiên mới kèm tóm tắt, khách vẫn thấy đủ tin cũ.
- **Giới hạn biết trước:** nén là tóm tắt nên trợ lý có thể quên chi tiết (kích thước, loại đã nói). Một tin đơn quá
  lớn thì nén không cứu được.
- **Rủi ro:** vừa. **Quy trình:** đầy đủ (đụng lịch sử và phiên).
- **Chờ duyệt khi làm:** ngưỡng nén, câu báo đã nén.
- **Thử tay trên Revit:** chat thật dài, tới lúc nén vẫn chat tiếp được và trợ lý còn nhớ việc đang làm.

### Chủ dự án báo sửa (22/12/2026)

- **Nguyên văn:** "triển khai làm các feed back đi cho tớ". Phạm vi: F1, F2, F3, F4, F6 (F5 do thread lịch sử).
- **F2, chốt** (nút bấm; câu đầu chủ dự án tự gõ): "như ý A nhưng nâng ảnh và word lên 10MB" (hiểu: 5 file mỗi tin, ảnh
  và Word 10 MB, PDF 20 MB); "Có dòng nhỏ (đề xuất)": "File đính kèm được gửi tới máy chủ mô hình cùng tin nhắn.";
  lịch sử "Chỉ giữ tên file (đề xuất)".
- **F3, chốt:** "Có nút tắt (đề xuất)" cho tiếng báo, mặc định bật tiếng.
- **Tra tài liệu Claude Code** (22/12/2026, chỉ đọc, chưa chạy thử): ảnh gửi được qua `--input-format stream-json` (mẫu
  tin nằm ở tài liệu Agent SDK, chưa ghi riêng cho dòng lệnh); ảnh tối đa 10 MB sau khi mã hoá base64 (máy chủ mô hình),
  nên add-in phải thu nhỏ ảnh trước khi gửi; `-p` và `--resume` tự nén phiên sẵn, có sự kiện `compact_boundary`. Vậy F6
  chủ yếu là kiểm vì sao vẫn báo quá dài và hiện một dòng khi đã nén.
- **Cần kiểm (chưa xác minh):** tin của khách có `@đường-dẫn` có thể làm Claude Code đọc file trên máy dù đã tắt công cụ;
  biến `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1` chặn việc này. Đã báo luồng chính.

### Cụm 1 (F1 + F3 + vá `@file`), duyệt ngày 22/12/2026 (nút bấm)

- Nhánh xuất phát (luồng chính): `rvt/ux3-test` @ `d7c5a45` gộp `rvt/on-dinh-3-test` @ `ff8e986`.
- Chữ: "Dùng bộ này (đề xuất)": "AIchatREVIT cần bạn trả lời"; "Đang chờ bạn trả lời ở cửa sổ riêng."; "Mở cửa sổ";
  "Những điều mình đã tự chọn"; "Đóng"; "Xem lại lựa chọn"; "Tiếng báo khi chờ trả lời".
- Cửa sổ: "Giữa màn Revit (đề xuất)", kéo đi được, nhớ chỗ trong phiên Revit.
- Chờ câu trả lời: "3 phút 30 (đề xuất)"; hết giờ thì trợ lý dừng, ghi câu hỏi trong khung chat, không tự đoán.
- Chỗ hở `@đường-dẫn`: "Vá luôn (đề xuất)".

### Vá `@đường-dẫn` (việc riêng, làm trước) — đã sửa, chờ thử trên máy thật

- `rvt/fb-chan-file-mention-test` @ `61d93c1`, CI `51115499817` xanh. Chặn bằng biến môi trường và add-in tự vô hiệu `@`
  khi gửi; lớp `blockReadsOutsideWorkingDirectories` để sau (luồng chính quyết). Thử tay:
  `docs/checklist-fb-chan-file-mention.md`. Chưa chạy Claude Code thật, chưa chạy Revit thật.

- Chủ dự án chốt ở luồng chính (22/12/2026, theo tin luồng chính): "Chặn ngay, làm trước". Nhánh
  `rvt/fb-chan-file-mention` và `-test`, có CI xanh trước cụm 1; cụm 1 gộp nhánh vá sau.
- Luồng chính đồng ý P/Invoke `user32 FlashWindowEx` cho cụm 1 (chỉ hàm này, không lấy tiêu điểm khỏi lệnh Revit đang
  chạy). Bàn giao cụm 1 phải nói rõ số chờ 210 giây là hằng số sẵn có nào, so với hạn Claude Code chờ một lệnh.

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
