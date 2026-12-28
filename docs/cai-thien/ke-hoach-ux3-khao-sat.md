# BẢN NHÁP: kế hoạch cải thiện UX / UI khung chat, đợt 3

*Soạn 22/12/2026 trên mã `rvt/ten-tro-ly-test` @ `69168e8` (phiên bản 26.12.3). Chỉ đọc mã và tài liệu; không build, không chạy test, không chạy Claude Code, không có Revit. **Không ai xem được giao diện thật ở đây**, nên mọi chỗ ghi "khách đang gặp" là suy ra từ mã. Mỗi điểm có mức chắc chắn: **[Thấy trong mã]** = đọc ra rõ ràng; **[Suy đoán]** = hợp lý nhưng cần mắt người thử trên Revit.*

Đây là bản nháp để luồng chính xem trước khi hỏi chủ dự án. Chưa có ý nào được duyệt. Mọi con số khách gặp chỉ là số đề xuất (mục D).

---

## A. Hiện trạng ngắn

### A1. Khung chat hiện có những phần nào
Khung chat là một bảng gắn bên phải Revit (`ChatPaneHost`, rộng tối thiểu 240 px). Bố cục `src/AIchatREVIT.Chat/Views/ChatPane.xaml`, từ trên xuống:

1. **Thanh công cụ** (dòng 40–71): sáu nút chữ xuống dòng khi hẹp: Skill vẽ, Cài đặt, Lịch sử, Cuộc trò chuyện mới, Mẫu câu, "?".
2. **Dòng nhắc tài khoản** (dòng 78–101), **mục Skill vẽ** (104–122).
3. **Vùng thẻ ghim** (128–242, một `StackPanel` không cuộn): thẻ "Bắt đầu", bảng "Các cuộc trò chuyện của file này", bảng Trợ giúp, lời chào, thẻ thiết bị (hết hạn, bản mới), thẻ "Admin vừa thêm skill".
4. **Danh sách tin nhắn** (245–359, phần giãn): mỗi tin có nhãn "Bạn / Trợ lý / Hệ thống", nút Chép (chỉ hiện khi rê chuột), dấu ☆ lưu câu, nội dung markdown, dòng "Đã dùng skill", danh sách "Việc đã làm".
5. **Vùng nhập** (362–575): Hoàn tác, thẻ xác nhận, thẻ Xem trước, tin đang chờ, thẻ "Tiếp tục việc dở", thẻ "Đã tạo", nhãn "Đang chọn N phần tử", thanh gợi ý / mẫu câu / đính kèm bảng, ô nhập kèm ba nút xếp dọc (Xem trước, Gửi sau, Gửi / Dừng).
6. **Dòng trạng thái** (578–603): "Sẵn sàng", "AIchatREVIT đang dùng lệnh …", "Đang làm 12/40" kèm Dừng.

Ngoài ra: bảng Cài đặt (popup), hộp xem skill, cửa sổ soạn skill. Chữ ở `ChatTexts*.cs`; màu, cỡ chữ, khoảng cách ở `Theming/RevitTheme.cs`. Markdown hiện có: đoạn, tiêu đề, danh sách, khối mã (`MarkdownModel.cs`: chỉ 4 loại khối).

### A2. Đã làm ở các đợt trước (không đề xuất lại)
**Đợt UX 1** (10/12/2026, `docs/ban-giao/ux-bao-cao.md`): nút Cài đặt (tài khoản, model, mức suy nghĩ, công tắc), tự cài Claude Code và đăng nhập, Kiểm tra hệ thống, Xuất gói báo lỗi, nhắc sắp hết hạn mức, tiến độ "Đang làm N/M" kèm Dừng, lời chào, thẻ hết hạn / bản mới.

**Đợt UX 2** (15/12/2026, 13 ý, `docs/ban-giao/ux2-a.md` … `ux2-gop-test.md`): "Cho tôi xem" trên thẻ xác nhận (U3); bảng Trợ giúp "?" (U6); phím tắt Esc, mũi tên lên, Ctrl+Shift+N, Ctrl+0 (U13); cỡ chữ A−/A+ và Ctrl+lăn chuột (U14); "Đã dùng skill" (U15); tin chờ "Gửi sau" (U1); nhãn "Đang chọn N phần tử" (U2); thẻ "Đã tạo" kèm Chọn / Phóng tới / Hoàn tác (U4); thẻ "Bắt đầu" (U9); câu mẫu có chỗ trống và "Câu của tôi" (U10); "Việc đã làm" (U11); "Tiếp tục việc dở" (U12); nhiều cuộc trò chuyện mỗi file, tìm, xuất, đổi tên (U16).

**Đợt "Tên trợ lý"** (15/12/2026, `docs/ban-giao/ten-tro-ly*.md`): đổi chữ "Claude" thành "AIchatREVIT" ở chỗ khách thấy, xưng "mình", gọi "bạn", màn hình giới thiệu thay màn hình đồng ý dữ liệu.

### A3. Đã đề xuất nhưng chưa làm / đang chờ (không tính là ý mới)
- **U8** "Revit sẵn sàng / đang bận" trước khi gửi: để lại, chờ chủ dự án thử trên Revit thật (`ux2-c.md`, mục "Việc còn lại").
- **Nút "Gửi ngay"** (chen tin vào việc đang chạy): đã chốt cách làm 15/12/2026, đã có khảo sát `docs/cai-thien/gui-ngay-khao-sat.md`, **chưa viết mã**. Đang chờ.
- Đợt 4 lệnh vẽ: `ask_user`, `focus_elements` (`ke-hoach-lenh-ve.md`): không nhắc lại.
- Ý chủ dự án **đã bác** (không đề xuất): xem trước bằng hình trong Revit (U18), giao diện tiếng Anh (U17), nút "báo lỗi / báo kết quả chưa đúng" (U5), báo khi xong (U7).

---

## B. Điểm yếu còn lại, xếp theo mức ảnh hưởng tới khách

**B1. Câu trả lời dạng bảng hiện thành chữ thô có dấu gạch đứng.** [Thấy trong mã + suy đoán về hiện tượng]
Khách hỏi "liệt kê các tầng kèm cao độ" (chính là câu ví dụ đầu tiên trong bảng Trợ giúp, `ChatTexts.TroGiup.cs`) hay "liệt kê các tường kèm chiều dài". Mô hình rất hay trả lời bằng bảng markdown. Bộ phân tích markdown chỉ có bốn loại khối (đoạn, tiêu đề, danh sách, khối mã: `MarkdownModel.cs` dòng 7–13) và không có loại "bảng", nên bảng sẽ hiện thành các dòng chữ chứa `| --- |`, thẳng cột không đều, khó đọc. Chưa thấy tận mắt (không ai chạy được); chắc chắn về mã, chưa chắc về mức xấu khi hiện.

**B2. Các thẻ ghim phía trên và các thẻ phía dưới có thể nuốt hết chỗ của danh sách tin nhắn.** [Thấy trong mã + suy đoán về mức độ]
Vùng ghim (dòng 128–242) và vùng nhập (362–575) đều là `StackPanel` không cuộn; chỉ danh sách tin nhắn (hàng `*`) co lại. Từng bảng có trần chiều cao riêng (Trợ giúp 300, Cuộc trò chuyện 300, Skill 260, `RevitTheme.cs` dòng 123, 134) nhưng không có trần chung, và nhiều bảng mở được cùng lúc (không có chỗ nào đóng bảng này khi mở bảng kia, đã tìm trong `ChatViewModel*.cs`). Ví dụ: file chưa chat, máy hết hạn, mở Trợ giúp + thẻ Bắt đầu + lời chào + thẻ thiết bị. Ở bảng dock thấp (laptop 768 px) và cỡ chữ 130 %, vùng tin nhắn có thể chỉ còn vài dòng. Chưa kiểm trên màn thật.

**B3. Thanh công cụ có sáu nút chữ ngang hàng, xuống 2–3 hàng khi khung hẹp.** [Thấy trong mã]
Comment trong XAML (dòng 45) tự nhận: bốn nút đã không vừa một hàng ở 240 px, nay là sáu. Mỗi hàng ăn chiều cao; nút dùng nhiều (Cuộc trò chuyện mới) lẫn nút ít dùng (Skill vẽ, Mẫu câu, Cài đặt). Ba nút (Lịch sử, Cuộc trò chuyện mới, Mẫu câu) cùng nói về "việc đã gõ".

**B4. Nguồn câu mẫu nằm ở bốn nơi khác nhau.** [Thấy trong mã]
"Gợi ý câu lệnh" (chỉ hiện khi khung chat trống), nút "Mẫu câu" (thanh trên), "5 phút đầu" trong bảng Trợ giúp, nút "Thử câu này" của thẻ Bắt đầu. Khách mới thấy bốn chỗ gần giống nhau, không biết chỗ nào là chính. Màn hình trống (danh sách tin nhắn không có gì) trong khi gợi ý nằm sát ô nhập ở dưới, thẻ ở trên: vùng giữa lớn mà trống. [Suy đoán về cảm nhận]

**B5. Chữ chép được và đọc được còn khó.** [Thấy trong mã]
- Nút **Chép** của tin chỉ hiện khi rê chuột lên dòng (`Visibility="Hidden"`, dòng 276; bật ở dòng 352–354): màn cảm ứng / bàn phím không thấy; khách không biết có.
- Nội dung câu trả lời là `TextBlock` (`MarkdownView.CreateText`), không bôi đen một đoạn được; chỉ khối mã là `TextBox` chọn được. Khối mã không có nút chép riêng.
- Liên kết chỉ hiện chữ, không bấm được (ghi trong chú thích đầu `MarkdownView.cs`); đây là chủ ý an toàn, không phải lỗi.

**B6. Đang chạy, khung chat không cho biết đã chạy bao lâu.** [Thấy trong mã]
Chỉ có dòng trạng thái ở đáy ("AIchatREVIT đang dùng lệnh …", cắt bằng dấu "…" khi hẹp) và "…" trong tin đang viết. Không có đồng hồ hay mốc nào cho thấy khung chat không treo khi một lệnh Revit chạy hàng phút (đã tìm `Stopwatch`, `Elapsed` trong `Chat.Core`, không thấy). Việc "Đang làm 12/40" chỉ có ở lệnh hàng loạt. [Suy đoán về cảm nhận "treo"]

**B7. Khách cuộn lên đọc thì không biết có chữ mới bên dưới.** [Thấy trong mã]
`OnMessagesScrollChanged` (`ChatPane.xaml.cs` dòng 202–212) ngừng tự cuộn khi khách rời đáy, nhưng không có dấu hiệu nào ("↓ có tin mới") và không có nút nhảy xuống cuối.

**B8. Cách xưng hô và nhãn chưa thống nhất.** [Thấy trong mã]
Nhãn người nói là "Trợ lý" (`ChatTexts.RoleAssistant`) nhưng file xuất ghi "AIchatREVIT" (`ExportRoleAssistant`); dòng trạng thái còn "AIchatREVIT đang dùng lệnh …" (`AgentTexts.StatusUsingTool`) và Trợ giúp còn "AIchatREVIT làm được / không làm" lặp nhiều lần, trong khi chủ dự án chốt 15/12/2026: "chỉ xưng tên lần đầu, sau đó 'mình'". Chỗ khác đã dùng "mình" (`QueueButtonToolTip`: "khi mình xong"). Kết quả: lẫn ba cách gọi trong một màn hình.

**B9. Bảy loại thẻ dùng chung một kiểu nền và viền.** [Thấy trong mã]
Thẻ xác nhận, Xem trước, tin chờ, Tiếp tục, Đã tạo, Bắt đầu, Admin skill đều dùng `UserMessageBackground` + `FocusBorder`. Thẻ cần khách quyết ngay (xác nhận xoá) trông giống thẻ chỉ để biết (Đã tạo). Hai thẻ xếp liền nhau thì khó phân biệt. [Suy đoán về mức nhầm]

**B10. Câu trả lời dài hiện lại toàn bộ mỗi khi có chữ mới.** [Thấy trong mã, tác hại là suy đoán]
Mỗi đoạn chữ về, `ChatMessageViewModel.Text` phân tích lại toàn bộ và `MarkdownView.Rebuild` dựng lại toàn bộ khối (`MarkdownView.cs` dòng 34–50, `ChatMessageViewModel.cs` dòng 258–270). Câu trả lời dài hoặc nhiều khối mã có thể giật, và đang bôi đen trong khối mã thì mất vùng chọn. Chưa đo; trên Revit thật có thể không thấy.

**B11. Không có giờ trên tin; không tìm trong cuộc trò chuyện đang mở.** [Thấy trong mã]
Tin không ghi giờ (không có trường thời gian trong `ChatMessageViewModel`). Bảng "Các cuộc trò chuyện" tìm theo chữ giữa các cuộc, nhưng không có cách tìm trong cuộc đang xem (cuộc tối đa 200 tin).

**B12. Phần lớn giao diện của UX 2 chưa có ảnh chụp để soát.** [Thấy trong mã]
`tests/AIchatREVIT.UiSnapshot/Program.cs` có 22 cảnh, chiều rộng cố định 380 px; **không** có cảnh nào cho thẻ Bắt đầu, tin chờ, thẻ Đã tạo, nhãn chọn, Trợ giúp, bảng Cuộc trò chuyện, Mẫu câu, "Việc đã làm" (đã tìm theo tên trong file, không thấy). Không có cảnh ở 240 px (bề rộng tối thiểu thật) hay nhiều thẻ mở cùng lúc, đúng chỗ B2 và B3 có thể lộ. Vì không ai ở luồng này xem được giao diện, đây là điểm hạn chế việc kiểm.

---

## C. Đề xuất cải thiện (15 ý, 3 gói)

Quy ước: Công sức nhỏ ≈ 1 lượt agent, vừa ≈ 2–3, lớn ≈ 4+ (như `de-xuat-ux.md`). Tất cả giữ nguyên: màu, cỡ chữ, khoảng cách qua `RevitTheme.cs` (khoá mới nếu cần, có test `UiHygieneTests`); chữ ở `ChatTexts*.cs`. Cột "Đụng" nói đến cổng an toàn, hoàn tác, bộ cài, quản lý thiết bị; "Không" nghĩa là chỉ sửa giao diện nên đi theo **quy trình gọn** (`CLAUDE.md`, "Quy trình gọn").

### Gói 1: đáng làm nhất, ít rủi ro (7 ý)

**1. Bảng trong câu trả lời hiện thành bảng thật** (B1)
- *Trước:* dòng chữ `| Tầng | Cao độ |` rồi `| --- |`. *Sau:* lưới có đường kẻ mảnh như bảng của Revit, cột thẳng, cuộn ngang nếu hẹp; vẫn chép được đúng chữ gốc.
- *Vì sao:* câu hỏi "liệt kê" là câu đầu tiên ta mời khách thử; bảng gặp thường xuyên.
- *Công sức:* vừa. File: `Markdown/MarkdownModel.cs`, `MarkdownParser.cs` (thêm loại khối Bảng, giới hạn số hàng / cột), `Chat/Controls/MarkdownView.cs` (dựng `Grid`), `RevitTheme.cs` (khoá đường kẻ, nếu cần), test parser.
- *Rủi ro:* parser tự viết, phải chống bảng độc (hàng khổng lồ), bảng không đều cột; chỉ dựng chữ, không nội dung chạy được.
- *Đụng:* không.
- *Cần chốt:* **Câu 1** (mục C4 bên dưới): bảng quá dài thì cắt ở mấy hàng?

**2. Nút Chép luôn thấy, và chép từng khối mã** (B5)
- *Trước:* nút Chép chỉ hiện khi rê chuột; khối mã không có nút. *Sau:* "Chép" luôn hiện mờ ở góc mỗi tin trả lời (đậm lên khi rê chuột); mỗi khối mã có "Chép mã". Bấm xong chữ đổi thành "Đã chép" 2 giây.
- *Vì sao:* khách không biết có nút; chép đoạn lệnh hay nội dung bảng là việc hay làm.
- *Công sức:* nhỏ. File: `ChatPane.xaml` (dòng 270–277, 352–354), `ChatPane.xaml.cs` (`OnCopyClick`), `MarkdownView.cs` (nút trong khối mã), `ChatTexts.cs`.
- *Rủi ro:* thấp; clipboard có thể bận (đã có `try/catch`).
- *Đụng:* không. *Cần chốt:* không (lời văn "Chép mã", "Đã chép" duyệt trong bảng lời văn).

**3. Vùng thẻ không được nuốt hết chỗ tin nhắn** (B2)
- *Trước:* mở Trợ giúp, Cuộc trò chuyện, lời chào, thẻ thiết bị cùng lúc thì danh sách tin có thể còn vài dòng. *Sau:* mở một bảng (Trợ giúp / Cuộc trò chuyện / Skill vẽ / Mẫu câu) thì bảng đang mở tự đóng; vùng ghim phía trên có trần chiều cao chung (cuộn nếu hơn) để luôn chừa chỗ cho tin nhắn.
- *Vì sao:* khung chat là việc chính; thẻ phụ không được che nó.
- *Công sức:* vừa. File: `ChatPane.xaml` (bọc vùng ghim trong `ScrollViewer`), các `ViewModels/ChatViewModel.*` (đóng nhau), `RevitTheme.cs` (khoá trần), test view model.
- *Rủi ro:* vừa: tự đóng bảng làm mất nội dung đang gõ dở trong hộp (mẫu câu đang điền). Phải giữ chữ đang điền.
- *Đụng:* không. *Cần chốt:* **Câu 2**.

**4. Nút "↓ Xuống cuối" khi có chữ mới** (B7)
- *Trước:* cuộn lên đọc là mất dấu chữ mới. *Sau:* nút nhỏ nổi góc dưới danh sách, "↓ Có tin mới" khi đang chạy, bấm thì nhảy xuống cuối và bật lại tự cuộn.
- *Công sức:* nhỏ. File: `ChatPane.xaml(.cs)`, `ChatTexts.cs`.
- *Rủi ro:* thấp. *Đụng:* không. *Cần chốt:* không.

**5. Đồng hồ "đang làm" trong dòng trạng thái** (B6)
- *Trước:* "AIchatREVIT đang dùng lệnh dựng tường…" không đổi hàng phút. *Sau:* thêm thời gian đã chạy sau 10 giây đầu: "… · 0:42". Khách thấy chương trình còn sống.
- *Công sức:* nhỏ. File: `ChatViewModel.cs` (bộ đếm giây trong lượt), `ChatPane.xaml` (dòng 597–601), `ChatTexts.cs`. Không đổi luồng Claude Code.
- *Rủi ro:* thấp (một bộ hẹn giờ phải tắt khi lượt xong, đóng khung chat). *Đụng:* không.
- *Cần chốt:* **Câu 3** và số trong mục D (sau bao lâu thì hiện).

**6. Thống nhất nhãn và cách xưng** (B8)
- *Trước:* "Trợ lý" / "AIchatREVIT" / "mình" lẫn lộn. *Sau:* một quy tắc: nhãn tin trả lời đúng một tên; chữ trạng thái và tooltip dùng "mình" từ lần thứ hai trong cùng một câu / khối; Trợ giúp bớt lặp tên.
- *Vì sao:* khớp lời chủ dự án 15/12/2026, và giảm cảm giác cứng.
- *Công sức:* nhỏ (chủ yếu chữ). File: `ChatTexts*.cs`, `AgentTexts.cs`, test khoá lời văn nếu có.
- *Rủi ro:* thấp; chữ phải được duyệt, lưu ý quy tắc "tên model không vào chữ khách thấy".
- *Đụng:* không (chữ trong `AgentTexts` thuộc add-in; không chạm cổng, hoàn tác).
- *Cần chốt:* **Câu 4** (nhãn tin trả lời).

**7. Mở rộng ảnh chụp giao diện** (B12)
- *Trước:* 22 cảnh, 380 px. *Sau:* thêm cảnh cho các thẻ UX 2 và các ý mới của đợt này, thêm cỡ 240 px và cảnh "nhiều thẻ mở cùng lúc"; log CI báo chữ bị cắt như cũ.
- *Vì sao:* không ai kiểm bằng mắt ở luồng cloud; ảnh là cách duy nhất chủ dự án thấy trước.
- *Công sức:* vừa. File: `tests/AIchatREVIT.UiSnapshot/Program.cs`, `SampleData.cs`, `Renderer.cs`. Chỉ CI Windows chạy.
- *Rủi ro:* thấp; không sửa `src/`. *Đụng:* không. *Cần chốt:* không.

### Gói 2: đáng làm tiếp (5 ý)

**8. Thanh công cụ gọn hơn** (B3)
- *Trước:* sáu nút ngang hàng. *Sau:* ba nút luôn thấy (Cài đặt, Cuộc trò chuyện mới, "?") và một nút "Thêm ▾" chứa Skill vẽ, Lịch sử, Mẫu câu, theo kiểu `Popup` của `HistoryBar` (không dùng `ContextMenu` Windows). Khung hẹp còn một hàng.
- *Công sức:* vừa. File: `ChatPane.xaml`, `HistoryBar.xaml`, `SettingsBar.xaml`, `ChatTexts*.cs`, test AutomationName.
- *Rủi ro:* vừa: giấu nút Skill vẽ / Mẫu câu thì khách ít thấy; phải thử mắt. *Đụng:* không.
- *Cần chốt:* **Câu 5**.

**9. Màn hình trống gom các nguồn câu mẫu** (B4)
- *Trước:* bốn nơi lấy câu mẫu. *Sau:* khi cuộc trò chuyện trống, vùng tin nhắn hiện một khối "Bắt đầu nhanh": 3–5 câu gợi ý theo mô hình, nút "Mẫu câu có chỗ trống", "Xem trợ giúp". Nút "Mẫu câu" trên thanh công cụ và "5 phút đầu" của Trợ giúp chỉ còn trỏ về đó (hoặc bỏ phần lặp).
- *Công sức:* vừa. File: `ChatPane.xaml`, `PromptBar.xaml`, `ChatViewModel.GoiY.cs`, `MauCau.cs`, `HelpViewModel.cs`, `ChatTexts.GoiY.cs`, `TroGiup.cs`.
- *Rủi ro:* vừa: đã có test khoá hành vi gợi ý; phải đổi test cũ (ghi rõ như UX 2). *Đụng:* không.
- *Cần chốt:* **Câu 6**.

**10. Thẻ cần bạn quyết nổi hơn thẻ chỉ để biết** (B9)
- *Trước:* mọi thẻ cùng nền và viền. *Sau:* thẻ cần bấm ngay (xác nhận, Xem trước, Hoàn tác) có viền đậm hơn và dòng tiêu đề "Cần bạn quyết"; thẻ thông tin (Đã tạo, Bắt đầu, tin chờ) giữ viền mảnh.
- *Công sức:* nhỏ đến vừa. File: `ApprovalCard.xaml`, `PreviewCard.xaml`, `UndoBar.xaml`, `ChatPane.xaml`, `RevitTheme.cs` (thêm khoá, vẫn lấy từ bảng màu Revit sáng / tối).
- *Rủi ro:* vừa: không được hình thành "kiểu thương hiệu riêng"; chủ dự án xem ảnh trước. Không đổi nút nào, không đổi điều kiện hiện thẻ.
- *Đụng:* **chạm hình thức của thẻ xác nhận (cổng an toàn)** nhưng không đổi hành vi: vẫn phải theo quy trình đầy đủ (agent test riêng, kiểm không có đường tắt, `SafetyBypassTests`, `LvGopTestTests` khoá XAML thẻ).
- *Cần chốt:* **Câu 7**.

**11. Giờ trên từng tin** (B11)
- *Trước:* không biết tin gửi lúc nào. *Sau:* chữ nhỏ mờ "14:32" cạnh nhãn "Bạn / Trợ lý"; tin của ngày khác ghi thêm ngày; lịch sử giữ giờ cũ.
- *Công sức:* nhỏ đến vừa. File: `ChatMessageViewModel.cs`, `History/ChatHistoryRecord` (giờ cũ chưa có thì để trống), `ChatPane.xaml`.
- *Rủi ro:* thấp; thay đổi định dạng file lịch sử là chỗ cần cẩn thận (thêm khoá tuỳ chọn, file cũ vẫn đọc). *Đụng:* không (lịch sử khách nằm trong `%LocalAppData%`, không phải bộ cài).
- *Cần chốt:* không (lời văn).

**12. Tin của khách dài (kèm bảng) gập lại "Xem thêm"** (suy đoán, mức chắc thấp)
- *Trước:* tin có bảng toạ độ dán vào có thể dài cả màn hình, đẩy câu trả lời xuống. *Sau:* tin khách dài hơn N dòng chỉ hiện N dòng đầu, "Xem thêm / Thu gọn"; nội dung đầy đủ vẫn gửi và chép đúng.
- *Công sức:* nhỏ đến vừa. File: `ChatPane.xaml`, `ChatMessageViewModel.cs`, `ChatTexts.cs`.
- *Rủi ro:* thấp. *Đụng:* không. Chưa kiểm chiều dài tối đa của bảng đính kèm trong `Tables/` nên chưa chắc có ích; nếu bảng bị cắt ngắn sẵn thì bỏ ý này.
- *Cần chốt:* không (số N ở mục D).

### Gói 3: lớn hoặc cần chốt nhiều (3 ý)

**13. Dựng khung chat nhẹ hơn khi câu trả lời dài** (B10)
- *Trước:* mỗi đoạn chữ về là dựng lại cả tin. *Sau:* gộp chữ về theo nhịp (ví dụ 10 lần / giây) và dựng lại chỉ khối cuối; khối mã đang bôi đen không bị dựng lại.
- *Công sức:* vừa đến lớn. File: `ChatMessageViewModel.cs`, `ChatViewModel.cs` (`AppendText`), `MarkdownView.cs`.
- *Rủi ro:* vừa: dễ sai thứ tự chữ; **làm sau khi đo trên Revit thật** (nếu không giật thì bỏ). *Đụng:* không.
- *Cần chốt:* chỉ làm khi chủ dự án báo thấy giật (**Câu 8**).

**14. Mã phần tử trong câu trả lời bấm được → chọn / phóng tới trong Revit** (ý mới)
- *Trước:* trợ lý nhắc "tường 123456"; khách chép số rồi tự tìm. *Sau:* số khớp phần tử vừa lệnh trả về trong lượt hiện thành chữ bấm được; bấm thì chọn và phóng tới, dùng đúng `IElementViewer` đã có của U3 / U4.
- *Vì sao:* nối câu chữ với mô hình; chỉ chọn, không ghi.
- *Công sức:* lớn. File: `Markdown/MarkdownParser.cs` hoặc lớp riêng nhận số, `Addin/RevitElementViewer.cs`, `ChatViewModel.DaTao.cs`, test.
- *Rủi ro:* vừa đến cao: chữ từ mô hình là chữ không tin cậy; chỉ cho bấm số nằm trong danh sách mã add-in tự thu từ kết quả lệnh của lượt đó, tối đa 500 phần tử (như U3), không bao giờ theo chữ trong câu trả lời. Chủ dự án đã chặn liên kết bấm được (`MarkdownView`), nên đây là điểm cần hỏi.
- *Đụng:* chạm `ExternalEvent` và lớp Revit (không chạm cổng, không ghi). Quy trình đầy đủ vì có Revit API.
- *Cần chốt:* **Câu 9**.

**15. Tìm chữ trong cuộc trò chuyện đang mở** (B11)
- *Trước:* tìm chỉ ở giữa các cuộc. *Sau:* Ctrl+F (hoặc nút kính lúp trong menu "Thêm") mở ô tìm ở đầu danh sách tin, tô sáng và nhảy qua từng chỗ khớp.
- *Công sức:* vừa đến lớn (tô sáng trong `TextBlock` rời, khối mã `TextBox`). File: `ChatPane.xaml(.cs)`, `MarkdownView.cs`, `ChatViewModel.*`.
- *Rủi ro:* vừa. *Đụng:* không. *Cần chốt:* **Câu 10**.

### C4. Câu hỏi cho chủ dự án (viết sẵn)

1. **Bảng dài trong câu trả lời cắt ở đâu?** (a) 30 hàng rồi "xem tiếp trong bản chép" — **đề xuất**; (b) 100 hàng; (c) không cắt (có thể làm khung chat rất dài).
2. **Mở bảng này thì đóng bảng kia?** (a) Có, một lúc một bảng (Trợ giúp, Cuộc trò chuyện, Skill vẽ, Mẫu câu) — **đề xuất**; (b) vẫn mở được nhiều, chỉ thêm trần chiều cao chung.
3. **Đồng hồ "đang làm" có hiện không?** (a) Có, từ giây thứ 10 — **đề xuất**; (b) Không; (c) chỉ hiện khi lệnh Revit chạy quá 10 giây.
4. **Nhãn tin trả lời là gì?** (a) "AIchatREVIT" — **đề xuất** (khớp file xuất và quy tắc "trợ lý tên AIchatREVIT"); (b) giữ "Trợ lý"; (c) "Mình".
5. **Thanh công cụ gom nút ít dùng vào "Thêm ▾"?** (a) Có — **đề xuất**; (b) Không, giữ sáu nút nhưng thu nhỏ nhãn; (c) làm sau khi thử trên Revit thật xem có xuống hàng không.
6. **Màn hình trống gom thành một khối "Bắt đầu nhanh"?** (a) Có, gỡ trùng ở thanh công cụ / Trợ giúp — **đề xuất**; (b) Có nhưng giữ nút "Mẫu câu" ở thanh; (c) Không.
7. **Thẻ cần bạn quyết có viền đậm hơn?** (a) Có, kèm dòng "Cần bạn quyết" — **đề xuất**; (b) chỉ viền, không thêm dòng chữ; (c) không đổi.
8. **Làm ý 13 (dựng nhẹ hơn) ngay hay chờ?** (a) Chờ cho tới khi chủ dự án thấy giật trên Revit thật — **đề xuất**; (b) làm luôn.
9. **Cho mã phần tử trong câu trả lời bấm được?** (a) Không làm — **đề xuất cho tới khi thử xong gói 1 và 2** (vì từng chặn liên kết bấm được); (b) làm, chỉ với mã do add-in tự thu từ lệnh của lượt đó.
10. **Có làm tìm trong cuộc trò chuyện?** (a) Làm sau — **đề xuất**; (b) Không; (c) Làm ngay.

---

## D. Bảng "Con số chờ chủ dự án duyệt" (tất cả chỉ là số đề xuất)

| Số | Ý | Khách thấy gì | Đề xuất và lý do |
| --- | --- | --- | --- |
| Bảng trong câu trả lời: tối đa 30 hàng, 8 cột; quá thì ghi "còn N hàng, bấm Chép để lấy cả bảng" | 1 | bảng cắt | 30 hàng đủ cho danh sách tầng / tường nhỏ; 8 cột đủ cho "tên, cao độ, loại…"; bảng lớn xem ở Excel |
| "Đã chép" hiện 2 giây | 2 | đổi chữ nút | 2 giây đủ nhìn, không gây vướng |
| Trần chiều cao chung của vùng thẻ ghim: 40 % chiều cao khung chat | 3 | vùng ghim cuộn khi vượt | 40 % chừa 60 % cho tin nhắn; thấp hơn thì thẻ khó đọc |
| Hiện "↓ Có tin mới" khi cách đáy ít nhất 1 dòng tin | 4 | nút nổi | đủ nhạy mà không nháy khi vừa lệch pixel |
| Đồng hồ hiện từ giây thứ 10 của lượt, đổi mỗi giây | 5 | "… · 0:42" | 10 giây: lượt ngắn không có chữ thừa |
| Số nút luôn thấy trên thanh công cụ: 3 | 8 | ba nút + "Thêm ▾" | 3 nút vừa ở 240 px trên một hàng (chưa đo, suy từ bề rộng) |
| Câu gợi ý ở khối "Bắt đầu nhanh": 5 | 9 | 5 câu | `PromptLimits.MaxPromptSuggestions` hiện đã giới hạn; giữ số đang có |
| Tin của khách gập khi dài hơn 12 dòng | 12 | "Xem thêm" | 12 dòng ≈ nửa màn hình khung chat |
| Nhịp dựng lại câu trả lời khi chữ về: 10 lần / giây | 13 | chữ hiện mượt hơn | 10 lần đủ mượt, giảm tải gấp nhiều lần |
| Số mã phần tử bấm được tối đa: 500 | 14 | bấm chọn nhiều | dùng lại `ToolLimits.ShowElementsMax` đã duyệt |
| Số chỗ khớp tô sáng tối đa khi tìm: 200 | 15 | tô sáng | tránh dựng quá nhiều |

Mọi chữ mới (nút, tooltip, dòng báo) cũng chờ duyệt trong bảng "Lời văn mới" của bản bàn giao.

---

## E. Phần không kiểm được và giả định

**Không kiểm được (không có Revit, không có Windows, không chạy Claude Code):**
- Hình dạng thật của khung chat ở 240 px, 380 px, 150 % DPI, nhiều màn hình; mọi điểm B2, B3, B9, B10 chỉ suy từ XAML và hằng số theme, chưa thấy ảnh. Chưa xem ảnh chụp nào của CI (chỉ đọc mã chụp).
- Mô hình thực sự có trả lời bằng bảng markdown với tần suất nào (B1): suy từ kinh nghiệm chung và câu ví dụ trong Trợ giúp, không có mẫu trả lời thật trong repo để đếm.
- Có thật khách bị nuốt chỗ ở B2: phụ thuộc chiều cao bảng dock thật.
- Hiệu năng dựng lại khi chữ về (B10).
- Nút Chép có thật không thấy được trên màn cảm ứng Revit (B5): Revit trên máy bàn chủ yếu dùng chuột; chưa chắc là vấn đề thật với khách.

**Giả định đã phải đặt:**
1. "UX 1" là đợt cải thiện UX 10/12/2026 (nhóm A–E, `ux-*.md`), "UX 2" là đợt 15/12/2026 (`ux2-*.md`); đợt 3 là đợt này.
2. Ý nào chỉ sửa giao diện, chữ, ảnh chụp thì đi **quy trình gọn**; ý 10 (thẻ xác nhận) và ý 14 (Revit API) vì chạm cổng an toàn / Revit thì đi quy trình đầy đủ (theo `CLAUDE.md`).
3. Đã tìm trong `docs/` và thấy file chốt nằm trong `CLAUDE.md` mục chốt 15/12/2026; chưa đọc từng tệp bàn giao của đợt "Tên trợ lý" để kiểm lại từng câu chữ còn "Claude" ở mục đăng nhập (các chữ này được giữ có chủ ý theo lời chốt).
4. Ngày làm việc: bản mã đang xem (`69168e8`) mới hơn tất cả bàn giao UX tôi đọc; có thể đã có nhánh khác ngoài `rvt/ten-tro-ly-test` đụng khung chat (đã không kiểm).
5. Không biết gói nào ưu tiên về số lượt agent của chủ dự án; số "nhỏ / vừa / lớn" theo cách tính của `de-xuat-ux.md`.

---

## F. Ý đã cân nhắc nhưng loại

- **Xem trước bằng hình trong Revit, giao diện tiếng Anh, nút báo lỗi:** chủ dự án đã bác.
- **"Gửi ngay":** đã chốt cách làm, đang chờ viết mã; không tính ý mới.
- **U8 "Revit đang bận" trước khi gửi:** đã để lại chờ thử Revit thật.
- **Chế độ thu gọn / tách khung chat thành cửa sổ riêng nổi:** Revit đã cho tự kéo bảng dock; tốn công, rủi ro với bộ cài.
- **Nhấn liên kết web trong câu trả lời:** từng chặn có chủ ý (an toàn); không đề xuất lại (ý 14 chỉ dành cho mã phần tử, và có câu hỏi riêng).
- **Gợi ý chủ đề / khẩu hiệu theo loại dự án:** cần dữ liệu không có; dễ thành "kiểu thương hiệu riêng".
- **Đổi màu / họa tiết riêng cho tin trợ lý:** trái quy tắc "trông như bảng Revit, không màu thương hiệu".
- **Hoạt ảnh, âm thanh, thông báo khi xong:** thông báo đã bị bác (U7); hoạt ảnh không có trong bảng Properties / Project Browser.
- **Thêm biểu tượng thay chữ trên mọi nút:** không có bộ biểu tượng chuẩn và chữ tiếng Việt rõ hơn; khoá `Icons/` chỉ cho vài chỗ.
- **Bỏ sao ☆ lưu câu:** dùng được; chưa có dữ liệu cho thấy khách không dùng.
- **Giữ nháp ô nhập khi đổi file:** chưa kiểm hiện trạng (chỉ thấy nháp được giữ riêng ở thẻ Bắt đầu, `ChatViewModel.BatDau.cs` dòng 116); đưa vào "cần khảo sát trước khi quyết", không là ý chính.
