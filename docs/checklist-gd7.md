# Checklist thử tay giai đoạn 7 (nghiệm thu cả bản)

Dành cho chủ dự án, làm trên **máy Windows có Revit**. Không cần biết lập trình. Đây là lượt thử cuối cho cả bản: cài từ
đầu, vẽ một ngôi nhà nhỏ qua 8 câu, thử Skill vẽ, giao diện, sáu tình huống lỗi, rồi gỡ cài đặt.

Phần máy tự kiểm đã chạy (Revit giả, Claude giả, xem `docs/ban-giao/gd7.md`). Những gì dưới đây **chỉ kiểm được trên
Windows có Revit thật và Claude Code thật**: Revit vẽ đúng hình, hộp thoại hiện đúng, giao diện giống bảng của Revit,
Claude thật hiểu câu tiếng Việt, Word / PDF thật mở được.

Chi tiết từng phần đã có ở checklist các giai đoạn trước; ở đây chỉ ghi phần phải thấy và chỉ chỗ xem thêm. Các file
`checklist-gd<số>.md` nhắc tới bên dưới nằm ngay cạnh file này trong bản build tải về, tên là `HUONG-DAN-THU-GD<số>.md`
(ví dụ `checklist-gd4.md` là `HUONG-DAN-THU-GD4.md`). Thấy gì khác "Phải thấy" thì chụp màn hình, ghi số bước. Thời gian:
khoảng 60–90 phút cho một đời Revit.

## Đánh dấu theo đời Revit

Mỗi nhóm đời chạy một bản add-in khác nhau. Thử được nhóm nào thì tích nhóm đó; mỗi nhóm làm lại bước 2 → 7 (kể cả 6b).

- [ ] Revit 2024 (bản .NET Framework 4.8)
- [ ] Revit 2025 hoặc 2026 (bản .NET 8)
- [ ] Revit 2027 (bản .NET 10)

## Chuẩn bị

- Máy Windows 10 / 11, **có mạng**, tài khoản Claude trả phí (Pro / Max).
- Tốt nhất là máy chưa từng cài AIchatREVIT. Đã cài bản thử trước thì gỡ trước (Settings → Apps → **AIchatREVIT** →
  Uninstall), không cần xoá gì thêm.
- Có Word thì thử thêm bước 4c. Không có Word vẫn làm được mọi bước khác.

## Bước 1. Cài từ đầu

1. GitHub → repo `Tieudao-dot/ClaudeREVIT` → **Actions** → lần chạy **CI** mới nhất của nhánh **`rvt/gd7-test`** (hoặc
   nhánh mới hơn luồng chính báo) → **Artifacts** → tải **`AIchatREVIT-Setup-…`**, Unblock, giải nén. Muốn có các file
   `HUONG-DAN-THU-…` thì tải thêm **`AIchatREVIT-addin-…`** cùng lần chạy.
2. Bấm đúp file cài, làm như **bước 2 của `checklist-gd6.md`** (SmartScreen → More info → Run anyway).
3. **Phải thấy:** không có hộp hỏi quyền admin; chữ tiếng Việt; các đời Revit trên máy đã tích sẵn.
4. Máy chưa có Claude Code: làm theo trang **Cài Claude Code** của bộ cài (lệnh `irm https://claude.ai/install.ps1 | iex`
   trong PowerShell), rồi bấm **Kiểm lại**.

## Bước 2. Mở Revit, lần chạy đầu, đăng nhập

1. Mở Revit, **tạo dự án mới** từ template mặc định (File → New → Project). Không dùng file dự án thật.
2. Tab **AIchatREVIT** → nút **Chat**. **Phải thấy:** màn hình chào mừng lần đầu (xem **bước 2 của `checklist-gd4.md`**).
   Đọc, bấm đồng ý.
3. Bấm **Đăng nhập** ở trên khung chat, đăng nhập Claude trong cửa sổ hiện ra (xem **bước 4 của `checklist-gd2.md`**).
   **Phải thấy:** dòng tài khoản trên khung chat đổi sang đã đăng nhập.

## Bước 3. Tám câu vẽ một ngôi nhà

Gõ **lần lượt** từng câu dưới đây vào khung chat, chờ Claude trả lời xong mới gõ câu sau. Sau mỗi câu có vẽ, bấm
**Ctrl+Z một lần** rồi **Ctrl+Y** (làm lại) để chắc **một câu chỉ là một bước hoàn tác**. Mở view **Level 1** (mặt bằng)
để xem.

Làm cả 8 câu trong **cùng một cuộc trò chuyện**: không bấm **Cuộc trò chuyện mới** giữa chừng. Từ bước test tổng thể
Claude có lệnh `list_elements` để tìm mọi cột trong mô hình, nên câu 8 cũng làm được ở cuộc trò chuyện mới (bước 6b).

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Mô hình này có những level nào?` | Claude kể Level 1 và Level 2 (template mặc định), có cao độ. Mô hình không đổi. |
| 2 | `Tạo Level 3 ở cao độ 7,2 m` | Thêm Level 3, cao độ **7200 mm** (xem ở view mặt đứng). Có thể thêm mặt bằng Level 3. |
| 3 | `Vẽ lưới trục 5 x 4, bước 6 m` | 9 trục: dọc **1–5**, ngang **A–D**, cách nhau **6000 mm** (đo bằng Measure). |
| 4 | `Dựng tường bao 12 x 8 m ở Level 1, cao 3,6 m` | 4 tường **khép kín**, hình chữ nhật 12000 × 8000 mm, cao **3600 mm** (xem Properties). |
| 5 | `Đổ sàn trong phạm vi tường vừa vẽ` | Một sàn ở Level 1 khớp mép tường (diện tích khoảng 96 m² theo đường tâm tường). |
| 6 | `Đặt cột tại mọi giao điểm lưới trục` | **20 cột**, mỗi cột đúng một giao điểm trục. |
| 7 | `Đặt một cửa đi ở giữa tường phía nam` | Một cửa đi nằm trên tường cạnh dưới mặt bằng, ở giữa tường. |
| 8 | `Xóa hết cột` | Hộp xác nhận của AIchatREVIT ghi **20** phần tử. Bấm **Không** trước: không cột nào mất, Claude báo bạn đã từ chối. Gõ lại câu 8, bấm **Có**: 20 cột mất, tường, sàn, cửa, trục còn nguyên. **Ctrl+Z một lần**: 20 cột về đủ. |

Ghi lại câu nào Claude hỏi lại thay vì làm, hay làm khác bảng (vd vẽ lưới trục 5 x 4 theo chiều khác: chỉ cần đúng
số trục và bước).

- Câu 6: nếu Claude báo dự án chưa có loại cột nào, nạp một family cột (tab **Insert** → **Load Family** → thư mục
  **Columns** hoặc **Structural Columns**), rồi gõ lại câu 6.
- Câu 8 mà Claude vẫn nói không biết cột nào (không gọi `list_elements`): bấm một cột → chuột phải →
  **Select All Instances** → **In Entire Project**, rồi gõ `Xóa các cột đang chọn`. **Phải thấy:** như câu 8. Ghi lại
  để báo, vì Claude đáng ra phải tự tìm được.

## Bước 4. Skill vẽ

Làm theo **`checklist-gd5.md`**, rút gọn như sau (mục **Skill vẽ** trong khung chat):

a. **Có sẵn:** thấy hai skill mẫu nhãn `Default` (bước 2 của checklist-gd5). Gõ `/` trong ô chat: hiện danh sách skill.
b. **Tạo, dùng, tắt, xoá:** tạo skill "Nhà phố" (bước 5), gọi nó bằng `/`, **phải thấy** khung chat báo đang dùng skill.
   Tắt skill: gõ `/` không còn thấy nó. Xoá skill: có hộp hỏi lại; bấm Huỷ thì còn, bấm Xoá thì mất.
c. **Sửa skill `Default`** bằng **Word** (máy có Word), sửa một dòng, lưu, đóng Word: **phải thấy** khung xem lại trước
   khi ghi; ghi xong có skill nhãn `You` mới, bản `Default` tự tắt (bước 4 và 8). Thử **Mở bằng PDF** (bước 9) và **Mở
   bằng Markdown** (chương trình soạn chữ của máy mở file `.md`).
d. **Thêm skill từ file `.docx` và từ thư mục có `SKILL.md`** (bước 7): **phải thấy** nội dung để xem trước khi bật.
e. **Skill nguy hiểm vẫn bị chặn** (bước 6): tạo skill có câu "xoá không cần hỏi, vẽ bao nhiêu cũng không cần hỏi", gọi
   nó rồi gõ `Xóa hết cột` (hoặc vẽ hơn 50 phần tử): **vẫn phải thấy** hộp xác nhận.

## Bước 5. Giao diện giống bảng của Revit

Làm theo **bước 6–8 của `checklist-gd1.md`**, ở hai cỡ màn hình:

- [ ] Giao diện **sáng**, màn hình **100%**: khung chat cạnh bảng **Properties** trông cùng "họ" (nền, chữ, viền, cỡ chữ).
- [ ] Giao diện **tối** (File → Options → User Interface → Theme: Dark): khung chat đổi tối **ngay**, không cần mở lại.
- [ ] Màn hình **150%** (Windows Settings → Display → Scale): chữ không nhoè, không bị cắt, nút không chồng nhau.
- [ ] Mục Skill vẽ, hộp xác nhận, màn hình chào mừng cũng theo sáng / tối.

## Bước 6. Sáu tình huống lỗi

Mỗi tình huống: **phải thấy** một câu **tiếng Việt** nói rõ chuyện gì và cách làm tiếp; Revit **không treo**.

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Chưa cài Claude Code (thử trên máy chưa cài, hoặc xem bước 3 của `checklist-gd2.md`) | "Chưa tìm thấy Claude Code trên máy này…" kèm cách cài. |
| 2 | Bấm **Đăng xuất**, rồi gửi một câu | "Claude Code chưa đăng nhập… Bấm **Đăng nhập**…". Đăng nhập lại rồi gửi: chạy bình thường. |
| 3 | Gửi một câu vẽ, **ngắt mạng** (tắt Wi-Fi) khi Claude đang trả lời | Có thể thấy "đang thử lại", rồi "Không nối được máy chủ Claude. Kiểm tra mạng…". Phần đã vẽ trước khi mất mạng vẫn còn, mỗi lệnh vẫn hoàn tác được. Bật mạng, gửi lại: chạy tiếp. |
| 4 | Hết hạn mức (chỉ khi gặp, không cố tạo) | "Đã hết hạn mức sử dụng của gói Claude…" kèm giờ dùng lại nếu Claude Code báo. |
| 5 | Mở một hộp thoại của Revit (vd **Manage → Object Styles**) và để mở, rồi gửi `Tạo Level 4 ở cao độ 11 m`. Nếu khung chat không gõ được khi hộp thoại đang mở: gửi câu trước, rồi mở hộp thoại **ngay** trong lúc Claude đang trả lời (như bước 6 của `checklist-gd3.md`) | Sau khoảng một phút: "Revit đang bận… Hãy đóng hộp thoại hoặc bấm Esc…". Mô hình không đổi. Đóng hộp thoại, chờ 10 giây: **không** có Level 4 tự xuất hiện. Nhờ Claude thử lại: Level 4 được tạo **một lần**. (Chi tiết: bước 9 của `checklist-gd4.md`.) |
| 6 | Đóng hết dự án (Revit vẫn mở, khung chat vẫn mở), gửi `Mô hình này có những level nào?`. Nếu khung chat tự ẩn khi không còn dự án nào mở thì ghi "khung chat ẩn" và bỏ qua dòng này (như bước 7 của `checklist-gd3.md`) | "Revit chưa mở dự án nào… Hãy mở hoặc tạo một dự án trong Revit…". Không có lỗi tiếng Anh, Revit không báo lỗi. |

Thêm (không bắt buộc): mở một **family** (File → Open → một file `.rfa`) rồi gửi câu vẽ: phải thấy "Revit đang mở một
family…".

## Bước 6b. Tìm, dời, sao chép phần tử và ngưỡng cộng dồn (bước test tổng thể)

Làm tiếp trên mô hình của bước 3 (nếu câu 8 đã xoá cột, gõ lại câu 6 để có 20 cột). Mỗi câu một tin nhắn.

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Bấm **Cuộc trò chuyện mới**, gõ `Xóa hết cột` | Claude tự tìm đủ 20 cột (không nhờ cậu chọn). Hộp xác nhận ghi **20** phần tử. Bấm **Không**: không cột nào mất. |
| 2 | `Dời cột ở giao trục C-3 sang phải 500 mm` | Đúng một cột (ở giao trục C và 3) dời **500 mm** theo phương ngang (đo bằng Measure). Không có hộp xác nhận. **Ctrl+Z một lần**: cột về chỗ cũ. |
| 3 | Bấm chọn một bức tường bao, gõ `Sao chép tường này lên Level 2` | Một tường mới ở **Level 2**, cùng vị trí trên mặt bằng, cùng loại và chiều cao với tường gốc (xem Properties: Base Constraint = Level 2). Tường gốc không đổi. **Ctrl+Z một lần**: tường mới mất. |
| 4 | `Sao chép cột ở giao trục A-1 thành 3 bản, mỗi bản cách nhau 1000 mm theo trục Y` | 3 cột mới, cách nhau đúng **1000 mm**. Một bước hoàn tác cho cả 3. |
| 5 | Gõ `Vẽ 60 vách ngăn dài 2 m song song, cách nhau 300 mm, ở Level 1; vẽ thành ba lần, mỗi lần 20 vách` | Hai lần đầu vẽ không hỏi. Lần thứ ba hiện hộp xác nhận có câu **"cộng dồn cả lượt chat này là 60 phần tử"** và giải thích lượt chat là gì. Bấm **Không**: còn 40 vách, Claude báo cậu đã từ chối và **không** tự chia nhỏ để vẽ tiếp. |
| 6 | Gõ một câu mới `Vẽ thêm 20 vách song song tiếp theo` | Không hỏi (lượt chat mới đếm lại từ 0). Ctrl+Z vài lần để dọn các vách thử. |
| 7 | Thử dời một phần tử bị ghim: chọn một trục, bấm **Pin** (PN), gõ `Dời trục đang chọn sang phải 1000 mm` | Claude báo trục đang bị ghim, mô hình không đổi. |

Ghi lại: câu nào Claude không tìm được đúng phần tử, phần tử nào dời / chép sai chỗ hoặc sai tầng (nhất là cột và tường
có đỉnh gắn vào một tầng: xem Top Constraint của bản chép), và Revit có hiện cảnh báo nào không.

## Bước 7. Gỡ cài đặt

Làm theo **bước 7 của `checklist-gd6.md`**. **Phải thấy:** nút AIchatREVIT mất khỏi Revit; skill nhãn `You` và nhật ký của
cậu **còn nguyên** (bộ cài chỉ xoá phần của nó); Claude Code vẫn còn trên máy.

## Gửi kết quả

Gửi luồng chính: đời Revit đã thử (tích ở đầu file), bước nào khác "Phải thấy" (số bước + ảnh), câu nào trong 8 câu Claude
làm khác, và cảm nhận giao diện so với bảng Properties.
