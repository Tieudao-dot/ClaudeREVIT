# Hướng dẫn cài AIchatREVIT vào Revit

Hướng dẫn này dành cho người không biết code. Có ba việc: tải file cài từ GitHub, cài vào Revit, gỡ cài đặt.

Cập nhật 30/12/2026 cho **bản chính thức 26.12.11** (nối máy chủ quản lý thiết bị, hỏi key cài đặt ở lần cài đầu). Chưa ai làm theo hướng dẫn này trên
máy có Revit thật, nên chữ trên màn hình có thể khác một chút.

Danh sách các bản bộ cài và bản nên dùng: `docs/bo-cai/DANH-SACH-BO-CAI.md`.

## Cần có trước

- Máy Windows 10 hoặc 11, bản 64-bit.
- Revit 2024, 2025, 2026 hoặc 2027 đã cài. Revit 2023 trở về trước không dùng được, Revit LT cũng không (LT không chạy
  add-in).
- Tài khoản GitHub (chỉ để tải file từ trang CI; khách nhận file `.exe` từ chủ plugin thì không cần).
- Tài khoản Claude trả phí (Pro, Max…), để đăng nhập trong khung chat sau khi cài.
- Claude Code trên máy: chưa có cũng được. Bản mới có nút **Đăng nhập** trong khung chat tự cài giúp (bước 3, phần e).
- **Không cần quyền admin.** Bộ cài chỉ cài cho tài khoản Windows đang đăng nhập. Ai dùng tài khoản Windows khác thì phải
  cài lại cho tài khoản đó.

## Việc của chủ plugin trước khi gửi khách (làm một lần)

**1. Cập nhật máy chủ lên bản 1.2.0** (bộ cài mới gặp máy chủ cũ thì máy mới không cài được):

1. Mở <https://github.com/Tieudao-dot/ClaudeREVIT/blob/main/server/apps-script/mot-file/MayChu.js>, bấm biểu tượng
   **Copy raw file** (hai ô vuông chồng nhau, góc phải khung mã). Xong khi nút hiện dấu tích.
2. Mở <https://script.google.com/home>, bấm vào dự án máy chủ AIchatREVIT, bấm file `MayChu`, bấm Ctrl+A rồi Ctrl+V, bấm
   Ctrl+S. Xong khi không còn dấu chấm "chưa lưu" cạnh tên file.
3. Ở ô chọn hàm phía trên, chọn **kiemTraMayChu**, bấm **Chạy**. Xong khi nhật ký bên dưới không có dòng `LỖI`.
4. Bấm **Triển khai** ▸ **Quản lý triển khai** ▸ biểu tượng bút chì ▸ ô **Phiên bản** chọn **Phiên bản mới** ▸ **Triển khai**.
   **Không** bấm "Triển khai mới" (link sẽ đổi).
5. Mở link web app của cậu, thêm `?action=ping` vào cuối. Xong khi thấy `"banMayChu":"1.2.0"`.

**2. Báo cho máy đang dùng 26.12.10 biết có bản mới:** mở <https://docs.google.com/spreadsheets/>, mở bảng
**AIchatREVIT — Quản lý thiết bị**, trang **Tổng quan**, ô **Bản mới nhất**: gõ `26.12.11` rồi Enter.

## 1. Tải file cài (chủ plugin)

1. Bấm link tải ở `docs/bo-cai/DANH-SACH-BO-CAI.md`, mục "Bản nên dùng". Đăng nhập GitHub nếu được hỏi. Xong khi trình
   duyệt tải về một file `.zip`.
2. Chuột phải file `.zip` → **Extract All…** → **Extract**. Xong khi thấy `AIchatREVIT-Setup-26.12.11.exe`.
3. Trình duyệt cảnh báo file "không thường được tải" thì chọn **Keep**: file chưa ký số.
4. Dấu vân tay khoá của bản này là `8A13-B222-9250-20C9` (trùng bản 26.12.10 cậu đã so).
5. Nên cài thử trên một máy chưa từng cài trước khi gửi khách.

Không lấy artifact `AIchatREVIT-Setup-…` hay `SetupThu` của nhánh `rvt/…`, cũng không lấy file đuôi `-chua-qua-test`.

### Artifact hết hạn

GitHub tự xoá artifact sau 14 ngày (bản 26.12.11: hết hạn 13/01/2027), nên tải về và giữ file `.exe`. **Đừng bấm chạy lại
lần CI:** chạy lại làm mất file tải về. Hết hạn thì nhờ luồng chính.

## Key cài đặt ở lần cài đầu

Chỉ máy **cài lần đầu** bị hỏi. Cài đè, cài lại sau khi đã nhập đúng key, hoặc máy đã **Active** thì không hỏi.

**Khách:**

1. Đóng Revit, chạy `AIchatREVIT-Setup-26.12.11.exe`. Windows báo "Windows protected your PC" thì bấm **More info** ▸ **Run
   anyway**.
2. Ở trang **Dữ liệu add-in gửi cho chủ plugin**: đọc, tích **Tôi đồng ý**, bấm **Tiếp >**. Xong khi thấy chữ "Đang gửi yêu
   cầu…" rồi trang **Nhập key cài đặt**.
3. Bấm **Chép mã máy**, gửi mã đó cho chủ plugin (số liên hệ ghi ngay trên trang). Đóng bộ cài rồi mở lại sau cũng được,
   key không đổi.
4. Dán key dạng `CD-XXXX-XXXX-XXXX-XXXX` vào ô **Key cài đặt**, bấm **Tiếp >**. Xong khi bộ cài đi tiếp.

**Chủ plugin:**

1. Khi khách cài lần đầu, cậu nhận email **"Xin key cài đặt: tên máy"**. Dò đúng mã máy, gửi cho khách dòng **KEY CÀI ĐẶT**.
2. Khách mất key hay cậu không thấy email: mở bảng Sheet, trang **Tổng quan**, gõ mã máy vào ô **Mã máy cần gửi lại key cài
   đặt**, rồi menu **AIchatREVIT** ▸ **Gửi lại key cài đặt**. Xong khi email tới.
3. **Máy không có mạng:** menu **AIchatREVIT** ▸ **Tạo mã ngoại tuyến** cho mã máy đó, gửi cả đoạn `AICR1.…`; khách dán vào
   ô **Key cài đặt** (dán nhiều dòng được). Mã này cũng mở máy luôn, tối đa 30 ngày.

**Gặp lỗi ở bước key:** chụp màn hình (che key) gửi chủ plugin. Máy mất mạng thì bấm **Thử lại** sau khi có mạng.

## Sau khi cài: máy phải được duyệt

Key cài đặt **chỉ cho cài**, chưa cho chat. Máy vẫn ở **Chờ duyệt**.

1. Chủ plugin: bảng Sheet, trang **Thiết bị**, ô **Trạng thái** của máy đó chọn **Active**.
2. Máy nào được dùng Thư mục dự án và vẽ shop: trang **Tính năng**, tick **Thư mục dự án**.
3. Khách: mở Revit, tab **AIchatREVIT** ▸ **Chat**, bấm **Kiểm tra lại**. Xong khi ô nhập mở ra.

Máy đang dùng 26.12.10 hay bản thử: cài đè được, dự án và lịch sử giữ nguyên; máy chưa Active thì vẫn phải được duyệt.

## 2. Cài lần đầu

1. **Đóng mọi cửa sổ Revit** (nhớ lưu việc đang làm).
2. Nháy đúp file cài.
3. **Cảnh báo của Windows (SmartScreen).** Có thể hiện hộp xanh "Windows protected your PC". Bấm **More info** (Thông
   tin thêm), rồi **Run anyway** (Vẫn chạy).
   - Lý do: file cài chưa ký số. Việc mua chứng thư ký số còn chờ chủ dự án quyết.
   - Một số máy công ty chặn hẳn file chưa ký. Gặp trường hợp đó thì tạm chưa cài được trên máy ấy.
4. Bộ cài **không** hỏi quyền admin. Nếu hiện hộp "Do you want to allow this app to make changes…" đòi mật khẩu admin
   thì đó không phải bộ cài này: bấm No và kiểm lại file.
5. Trang **Chào mừng bạn đến với bộ cài AIchatREVIT**: bấm **Tiếp >**.
6. Trang **Chọn đời Revit**: danh sách Revit 2024 → 2027.
   - Đời bộ cài tìm thấy trên máy đã được tích sẵn, ghi "đã tìm thấy". Đời không có trên máy ghi "không thấy trên máy".
   - Bỏ tích đời nào không muốn cài.
   - Revit cài ở chỗ lạ mà ghi "không thấy trên máy" thì tự tích đời đó. Khi thử tay, ghi lại đời nào bị dò sót: phần dò
     Revit trên máy thật chưa được kiểm.
   - Phải tích ít nhất một đời. Không tích gì mà bấm Tiếp thì bộ cài nhắc.
   - Bấm **Tiếp >**.
7. Trang **Cài Claude Code**: chỉ hiện khi bộ cài không tìm thấy Claude Code trên máy.
   - Cách cài Claude Code ở bước 3, phần e. Cài xong thì bấm **Kiểm lại**: dòng chữ đổi thành "Đã thấy Claude Code trên
     máy".
   - Bấm **Tiếp >** để bỏ qua: bản này tự cài giúp khi bạn bấm Đăng nhập trong khung chat.
8. Trang **Sẵn sàng cài**: liệt kê các đời Revit và thư mục sẽ chép vào. Bấm **Cài đặt**.
   - Nếu hiện "Revit đang mở. Hãy lưu công việc và đóng mọi cửa sổ Revit, rồi bấm Thử lại.": đóng Revit rồi bấm **Thử
     lại**.
   - Bấm **Hủy** thì dừng cài, máy chưa bị thay đổi gì.
9. Trang **Hướng dẫn dùng**: tóm tắt 4 bước dùng. Đọc rồi bấm **Tiếp >**, rồi **Xong**.

Bộ cài chép add-in vào thư mục add-in riêng của tài khoản Windows đang dùng, mỗi đời Revit một thư mục:
`%AppData%\Autodesk\Revit\Addins\<đời>\`. Trình gỡ cài đặt và trang hướng dẫn nằm ở
`%LocalAppData%\Programs\AIchatREVIT\`. Bộ cài không ghi vào Program Files, không tạo lối tắt trên màn hình.

## 3. Mở Revit và dùng lần đầu

a. Mở Revit (đời vừa cài).

b. **Hộp "Security - Unsigned Add-In"** của Revit có thể hiện ra, hỏi có nạp AIchatREVIT không. Bấm **Always Load**
(luôn nạp). Hộp này hiện vì add-in chưa ký số.

c. Trên thanh ribbon, mở tab **AIchatREVIT**, bấm nút **Chat**. Khung chat hiện ở cạnh phải cửa sổ Revit.

d. Lần mở đầu tiên, khung chat hiện màn hình giới thiệu: add-in ghi gì trên máy, khi nào phải hỏi lại bạn. Đọc rồi bấm
**Tôi đã hiểu và đồng ý**. Chưa đồng ý thì chưa gửi được tin nhắn.

e. **Chưa có Claude Code?** Bản này không cần cài tay: bấm **Đăng nhập** ở phần f, add-in tải trình cài chính thức của
Anthropic, kiểm chữ ký số "Anthropic, PBC" rồi cài giúp. Nếu lỗi, khung chat hiện lệnh để bạn tự chép. Cài tay:
   1. Bấm Start, gõ `PowerShell`, Enter.
   2. Dán lệnh sau rồi Enter (trình cài chính thức của Anthropic, không cần quyền admin; hướng dẫn gốc ở
      <https://code.claude.com/docs/en/setup>):

      ```
      irm https://claude.ai/install.ps1 | iex
      ```

   3. Cài xong, bấm **Kiểm lại** trong khung chat.

f. Bấm **Đăng nhập** trong khung chat (hoặc nút **Cài đặt** → tài khoản). Cửa sổ đăng nhập của Claude Code mở ra; đăng
nhập bằng tài khoản Claude trả phí. Mỗi máy chỉ cần một lần. Đăng nhập chạy ẩn; quá khoảng một phút chưa xong thì hiện
cửa sổ lệnh có chỗ dán mã.

g. Gõ yêu cầu vào ô dưới cùng của khung chat, ví dụ "Vẽ lưới trục 5 x 4, bước 6 m", rồi bấm **Gửi** (hoặc Enter). Mỗi
thay đổi hoàn tác được bằng Ctrl+Z.

h. **Nút Cài đặt** (đợt cải thiện UX): hiện tài khoản và gói, nút Đăng nhập / Đăng xuất, chọn model (mặc định "Theo Claude
Code"), mức suy nghĩ (Thấp, Vừa, Cao), tuỳ chọn lưu lịch sử trò chuyện. Có thêm **Kiểm tra hệ thống** (sáu mục, mục lỗi có
"cách sửa") và **gói báo lỗi** `.zip` đã che đường dẫn, email, tên Windows; gói này không tự gửi đi đâu. Đăng xuất xoá đăng
nhập trên máy.

Máy có hai đời Revit (ví dụ 2024 và 2025): mở từng đời và làm lại các bước a → c. Mỗi đời nhận đúng bản add-in của nó.
Đăng nhập Claude chỉ cần một lần cho cả máy.

## 4. Cài bản mới đè lên bản cũ

1. Tải file cài của bản mới (bước 1), đóng Revit.
2. Chạy file cài như bước 2.
   - Ở trang Chọn đời Revit, đời đã có AIchatREVIT ghi "đã có AIchatREVIT, sẽ cập nhật". Dòng đó luôn được tích và không
     bỏ tích được: mọi đời trên máy luôn chạy cùng một bản.
   - Muốn bỏ hẳn một đời thì dùng Gỡ cài đặt (bước 5), rồi cài lại cho các đời còn muốn dùng.
3. Cài đè **không xoá** skill vẽ bạn tự thêm hay tự tạo (nhãn You, Admin), cài đặt, nhật ký và lịch sử trò chuyện của add-in. Skill mẫu đi kèm bộ
   cài (nhãn Default) được thay bằng bản mới.

## 5. Gỡ cài đặt

1. Đóng mọi cửa sổ Revit.
2. Mở **Settings** (Cài đặt) → **Apps** → **Installed apps**. Trên Windows 10: Settings → Apps → Apps & features.
3. Tìm **AIchatREVIT**, bấm **⋯** (hoặc bấm vào dòng đó), chọn **Uninstall** (Gỡ cài đặt), xác nhận.
4. Revit còn mở thì trình gỡ hỏi đóng Revit, rồi bấm **Thử lại**. Bấm **Hủy** thì dừng gỡ.

Gỡ cài đặt **chỉ xoá file của add-in** mà bộ cài đã chép: file `AIchatREVIT.addin` và thư mục `AIchatREVIT` trong thư
mục add-in của từng đời, cùng `%LocalAppData%\Programs\AIchatREVIT\`. Gỡ cài đặt **không xoá**:

- Claude Code và phiên đăng nhập Claude trên máy;
- skill vẽ bạn tự thêm hay tự tạo (nhãn You, Admin);
- cài đặt, nhật ký lệnh và lịch sử trò chuyện của add-in trong `%LocalAppData%\AIchatREVIT\`;
- mô hình Revit của bạn.

Muốn cài lại thì chạy lại file cài như bước 2.

## Gặp sự cố

| Thấy gì | Làm gì |
| --- | --- |
| Không tải được artifact, trang báo 404 | Chưa đăng nhập GitHub, hoặc artifact đã bị xoá. Đăng nhập rồi mở lại link. |
| Mục Artifacts trống hoặc "expired" | Artifact đã hết hạn: xem "Artifact hết hạn" ở bước 1. Đừng chạy lại lần CI. |
| "Windows protected your PC" | More info → Run anyway (file chưa ký số). |
| "Revit đang mở…" khi cài hoặc gỡ | Lưu việc, đóng mọi cửa sổ Revit, bấm Thử lại. |
| Trang Chọn đời Revit không tích sẵn đời mình có | Tự tích đời đó. Ghi lại đời Revit và nơi cài để báo luồng chính. |
| Mở Revit không thấy tab AIchatREVIT | Kiểm lại đã cài đúng đời Revit đang mở. Nếu từng bấm "Do Not Load" ở hộp Unsigned Add-In thì đóng Revit, mở lại, chọn Always Load. |
| Khung chat báo chưa có Claude Code | Bấm Đăng nhập để add-in tự cài; lỗi thì cài tay theo bước 3, phần e, rồi bấm Kiểm lại. |
| Đăng nhập báo tài khoản không dùng được | Cần tài khoản Claude trả phí (Pro, Max…). Gói Free không dùng được Claude Code. |

Lỗi khác: chụp màn hình hoặc ghi lại chữ báo lỗi, gửi về luồng chính. Không gửi file mô hình `.rvt` thật.
