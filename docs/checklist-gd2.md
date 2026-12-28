# Checklist thử tay giai đoạn 2 (nối Claude Code, đăng nhập và đăng xuất)

> Cập nhật 11/12/2026 (bước gộp đợt LV1): cửa sổ **Giới thiệu** đã bỏ. Nút **Giới thiệu** trên ribbon nay mở khung chat ở **Cài đặt > Kiểm tra hệ thống**, khối "Thông tin phiên bản" có đủ các dòng cũ và nút **Chép thông tin**. Chỗ nào bên dưới nói "cửa sổ Giới thiệu" thì đọc là khối đó.

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình. Mục đích: xem khung chat AIchatREVIT
**trả lời thật** bằng Claude Code đã cài trên máy, nhớ cuộc trò chuyện, dừng được ngay, báo lỗi dễ hiểu, và nút
**Đăng nhập** / **Đăng xuất** chạy đúng. Bản này **chưa vẽ được** trong Revit (giai đoạn 3 mới có lệnh vẽ): hỏi về mô
hình thì Claude sẽ nói chưa nối được với Revit, đó là đúng.

Đây là lần đầu AIchatREVIT chạy Claude Code thật: tớ chỉ thử được bằng một chương trình giả, nên mọi bước dưới đây đều
quan trọng. Thấy gì khác "Phải thấy" thì chụp màn hình và ghi lại.

Thử trên ít nhất một đời Revit (tốt nhất mỗi nhóm một đời):

| Nhóm | Đời Revit | Thư mục trong bản build |
| --- | --- | --- |
| Nhóm cũ (.NET Framework 4.8) | Revit 2024 | `Revit2024` |
| Nhóm .NET 8 | Revit 2025 hoặc 2026 | `Revit2025` hoặc `Revit2026` |
| Nhóm .NET 10 | Revit 2027 | `Revit2027` |

Thời gian: khoảng 30–40 phút cho đời đầu tiên, 15 phút cho mỗi đời sau.

## Chuẩn bị

- Một tài khoản Claude **trả phí** (Pro, Max…). Gói Free không dùng được Claude Code.
- Mạng Internet.
- **Chưa cần cài Claude Code trước**: bước 3 thử luôn trường hợp máy chưa có Claude Code. Nếu máy đã có Claude Code thì
  bỏ qua phần "chưa cài" ở bước 3.
- Cách cài Claude Code (dùng ở bước 3): mở **PowerShell** (bấm Start, gõ `PowerShell`, Enter), dán lệnh sau rồi Enter:

  ```
  irm https://claude.ai/install.ps1 | iex
  ```

  Đây là trình cài chính thức của Anthropic (hướng dẫn đầy đủ: <https://code.claude.com/docs/en/setup>). Nếu trình cài
  báo cần thêm phần mềm (vd Git for Windows) thì cài theo đúng hướng dẫn nó hiện. Cài xong **đóng PowerShell**.

## Bước 0. Gỡ bản tên cũ (nếu có)

Nếu trước đây cậu đã chép bản thử mang tên cũ, phải gỡ trước: hai bản cùng mã add-in nằm cạnh nhau thì Revit báo trùng.

1. Đóng Revit.
2. **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025`, Enter (đời khác thay số; làm cho từng đời đã chép).
3. Nếu thấy file `ClaudeREVIT.addin` và thư mục `ClaudeREVIT`: **xoá cả hai**. Chưa từng chép bản cũ thì bỏ qua.

## Bước 1. Tải bản build

1. Mở repo `Tieudao-dot/ClaudeREVIT` trên GitHub (tài khoản `Tieudao-dot`), tab **Actions**.
2. Bấm lần chạy **CI** mới nhất của nhánh **`rvt/gd2-test`** (bản đã qua bước test giai đoạn 2; hoặc nhánh mới hơn
   luồng chính báo).
3. Dấu tích xanh: làm tiếp. Dấu X đỏ: bấm vào bước có dấu X, chụp phần chữ đỏ gửi lại; vẫn tải bản build nếu có.
4. Cuối trang, mục **Artifacts**, tải `AIchatREVIT-addin-…` (file `.zip`).
5. Chuột phải file `.zip` → **Properties** → tích **Unblock** nếu có → **OK**. Giải nén.

## Bước 2. Chép add-in vào Revit

1. Đóng Revit.
2. **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025`, Enter (đời khác thay số).
3. Nếu đã có bản AIchatREVIT cũ: **xoá** file `AIchatREVIT.addin` và thư mục `AIchatREVIT` cũ trước.
4. Chép **cả hai** thứ trong thư mục `Revit2025` của bản giải nén sang: file `AIchatREVIT.addin` và thư mục
   `AIchatREVIT`. Trong thư mục `AIchatREVIT` phải có **7** file `.dll` bắt đầu bằng `AIchatREVIT.` (có thêm
   `AIchatREVIT.Json.dll` so với giai đoạn 1).

## Bước 3. Mở khung chat, máy chưa có Claude Code

Máy đã có Claude Code thì làm mục 5–6 rồi sang bước 4.

1. Mở Revit (hộp **Security - Unsigned Add-In** thì bấm **Always Load**), mở hoặc tạo một dự án mới từ template mặc
   định (không dùng dự án thật). Tab **AIchatREVIT** → **Chat**.
2. **Phải thấy:** ngay dưới thanh có nút **Skill vẽ** / **Cuộc trò chuyện mới** có thêm **phần tài khoản**: một
   dòng chữ xám, ngay dưới là ba nút **Đăng nhập**, **Đăng xuất**, **Kiểm lại** canh phải. Lúc đầu dòng chữ là "Đang kiểm Claude Code
   và tài khoản…", vài giây sau đổi thành **"Chưa cài Claude Code trên máy"**.
3. **Phải thấy** thêm một tin **Hệ thống** chữ đỏ hướng dẫn cài Claude Code (có lệnh `irm https://claude.ai/install.ps1 | iex`).
   Nút **Đăng nhập** và **Đăng xuất** mờ (không bấm được).
4. Gõ `xin chào`, Enter. **Phải thấy:** tin đỏ "Lỗi: Chưa tìm thấy Claude Code trên máy này…" kèm cách cài.
5. Cài Claude Code theo mục "Chuẩn bị" (để Revit mở cũng được). Cài xong bấm **Kiểm lại**.
6. **Phải thấy:** dòng tài khoản đổi thành **"Chưa đăng nhập Claude Code · Claude Code 2.x.y"** (số phiên bản của máy
   cậu) hoặc, nếu máy đã đăng nhập Claude Code từ trước, **"Đã đăng nhập bằng tài khoản Claude (gói Pro, Max, Team…) ·
   Claude Code 2.x.y"**. Ghi lại số phiên bản.
   - Nếu có tin hệ thống "Claude Code trên máy là bản …, mới hơn bản AIchatREVIT đã đối chiếu…": ghi lại, vẫn làm tiếp.
   - Rê chuột lên dòng tài khoản: hiện đủ dòng chữ (khi khung hẹp, dòng bị cắt bớt).

## Bước 4. Đăng nhập

Máy đã đăng nhập sẵn thì làm bước 8 (đăng xuất) trước rồi quay lại đây, để thử được nút Đăng nhập.

1. Bấm **Đăng nhập**.
2. **Phải thấy:** tin hệ thống giải thích sẽ có cửa sổ lệnh màu đen và trang đăng nhập; dòng tài khoản "Đang chờ đăng
   nhập trong cửa sổ lệnh…"; một **cửa sổ lệnh đen** của Claude Code mở ra, và trình duyệt mở trang đăng nhập Claude
   (nếu trình duyệt không tự mở, cửa sổ lệnh có đường link: bấm giữ Ctrl rồi bấm link, hoặc chép sang trình duyệt).
3. Đăng nhập bằng tài khoản Claude trả phí. Nếu trang hiện một mã: chép mã, dán vào cửa sổ lệnh đen, Enter.
4. **Phải thấy:** cửa sổ lệnh tự đóng (hoặc báo xong và chờ Enter); trong Revit có tin "Đăng nhập Claude Code xong.";
   dòng tài khoản **"Đã đăng nhập bằng tài khoản Claude (gói Pro, Max, Team…) · Claude Code 2.x.y"**; nút **Đăng xuất**
   bấm được.
5. Thử đóng ngang: bấm **Đăng nhập** lần nữa rồi **đóng cửa sổ lệnh đen bằng dấu X** mà không đăng nhập. **Phải thấy:**
   Revit không treo; dòng tài khoản quay về trạng thái đúng (vẫn đã đăng nhập vì lần trước đã đăng nhập).
6. Trong lúc chờ đăng nhập, dòng chữ hay nút nào trông lạ thì chụp lại.

## Bước 5. Trò chuyện

1. Gõ `xin chào, bạn là ai?`, Enter.
   - **Phải thấy:** dòng trạng thái lần lượt "Đang mở Claude Code…", "Đang chờ AIchatREVIT trả lời…", "Đang trả lời…"; tin
     **Trợ lý** hiện chữ dần bằng **tiếng Việt**. Không có cửa sổ đen nào nháy lên.
   - Xong: dòng trạng thái **"Sẵn sàng · xong sau … giây"**, có thể kèm "Claude Code ước tính … USD theo giá API" (con
     số Claude Code tự tính theo giá API; với gói Pro / Max cậu **không bị trừ tiền** theo số này). Ghi lại thời gian
     chờ tới chữ đầu tiên (đếm nhẩm).
2. Gõ `Tôi vừa hỏi bạn câu gì?`, Enter. **Phải thấy:** Claude nhắc đúng câu ở mục 1 (nhớ cuộc trò chuyện).
3. Gõ một câu có dấu nháy, xuống dòng (Shift+Enter) và chữ có dấu, ví dụ:

   ```
   Nhắc lại nguyên văn: "Tường dày 200 mm"
   dòng 2: trục A–D, 'tầng 1'
   ```

   **Phải thấy:** Claude nhắc lại đúng từng chữ, dấu nháy, dấu gạch dài.
4. Gõ `Mô hình đang mở có bao nhiêu tầng?`. **Phải thấy:** Claude nói chưa nối được với Revit / chưa có công cụ đọc mô
   hình, **không** bịa ra số tầng. (Giai đoạn 3 mới nối.)
5. Gõ `Bạn đang có những công cụ nào? Hãy liệt kê tên.`. **Phải thấy:** Claude nói không có công cụ nào (hoặc không
   đọc / sửa được file, không chạy được lệnh). Nếu Claude kể ra công cụ như Bash, Read, Write, WebFetch hay tên MCP
   server của riêng cậu: **chụp lại**, đây là lỗi cách ly quan trọng.
6. Bấm **Cuộc trò chuyện mới**, rồi gõ `Tôi vừa hỏi bạn câu gì?`. **Phải thấy:** Claude không nhớ các câu trước.

## Bước 6. Dừng

1. Gõ `Viết một bài dài khoảng 1500 chữ về lịch sử kiến trúc Việt Nam`, Enter. Khi chữ đang hiện, bấm **Dừng**.
   - **Phải thấy:** chữ ngừng ngay (dưới 1 giây), tin "Đã dừng theo yêu cầu.", nút trở lại **Gửi**, Revit không đơ.
2. Mở **Task Manager** (Ctrl+Shift+Esc) → tab **Details** (Chi tiết), sắp theo tên. **Phải thấy:** không còn
   `claude.exe` nào chạy (chờ tối đa 5 giây). Nếu cậu đang mở Claude Code ở chỗ khác thì có `claude.exe` của chỗ đó:
   đóng nó trước khi thử bước này.
3. Gõ `Bạn vừa viết về chủ đề gì?`. **Phải thấy:** Claude vẫn nhớ chủ đề (Dừng không làm mất cuộc trò chuyện). Ghi lại
   nếu Claude không nhớ.
4. Gửi câu dài như mục 1, bấm **Dừng**, rồi bấm ngay **Cuộc trò chuyện mới**, rồi gõ `Tôi vừa hỏi gì?`. **Phải
   thấy:** Claude không nhớ gì; không có chữ của câu cũ lẫn vào.
5. Gửi câu dài như mục 1 rồi **đóng Revit** khi chữ đang hiện. **Phải thấy:** Revit đóng bình thường; trong Task
   Manager không còn `claude.exe` (chờ tối đa 10 giây).

## Bước 7. Mất mạng

1. Mở lại Revit, khung chat. Tắt Wi-Fi hoặc rút dây mạng.
2. Gõ `xin chào`, Enter. **Phải thấy** (có thể sau vài giây đến vài phút): tin hệ thống "Claude Code chưa nối được máy
   chủ Claude … đang tự thử lại…", dòng trạng thái "Chưa nối được máy chủ Claude, đang thử lại (lần …)…". Cuối cùng tin
   đỏ "Lỗi: Không nối được máy chủ Claude. Kiểm tra mạng Internet…". Chờ quá 3 phút thì bấm **Dừng** và ghi lại đã
   thấy những gì.
3. Bật mạng lại, gửi câu khác. **Phải thấy:** trả lời bình thường.

## Bước 8. Đăng xuất

1. Bấm **Đăng xuất**. **Phải thấy:** hộp hỏi cùng màu với Revit, tiêu đề "Đăng xuất Claude Code", nói rõ đăng xuất ở
   đây là **đăng xuất Claude Code trên cả máy**; hai nút **Đăng xuất** và **Huỷ** (Enter hoặc Esc là Huỷ).
2. Bấm **Huỷ**: không có gì thay đổi.
3. Bấm **Đăng xuất** → **Đăng xuất**. **Phải thấy:** tin "Đã đăng xuất Claude Code trên máy này."; dòng tài khoản
   "Chưa đăng nhập Claude Code · …"; nút Đăng xuất mờ.
4. Gõ `xin chào`. **Phải thấy:** tin đỏ "Lỗi: Claude Code chưa đăng nhập, hoặc phiên đăng nhập đã hết hạn. Bấm
   **Đăng nhập**…". Không có chữ tiếng Anh kiểu "Not logged in".
5. Mở PowerShell, gõ `claude`, Enter: Claude Code cũng phải yêu cầu đăng nhập (xác nhận đăng xuất là cả máy). Gõ
   `/exit` để thoát.
6. Đăng nhập lại bằng nút **Đăng nhập** (bước 4) và gửi một câu: trả lời bình thường.

## Bước 9. Hết hạn mức (chỉ khi gặp)

Không cố tình làm hết hạn mức. Nếu trong lúc thử mà gói Claude báo hết lượt: **phải thấy** tin đỏ "Lỗi: Đã hết hạn
mức sử dụng của gói Claude trong lúc này. Hạn mức làm mới lúc …" (có giờ). Chụp lại tin đó và ghi giờ trên đồng hồ.

## Bước 10. Thư mục làm việc và giao diện

1. **Windows + R**, gõ `%LocalAppData%\AIchatREVIT`, Enter. **Phải thấy:** thư mục `claude-work` (trống hoặc gần
   trống) và thư mục `claude` có file `revit-rules-….md` (quy tắc vẽ gửi kèm mỗi tin, chữ tiếng Anh; phần `…` là một
   dãy chữ số và chữ a–f, đổi khi bản add-in có quy tắc mới. Máy đã thử bản trước bước test có thể còn file cũ
   `revit-rules.md`: xoá được, không ảnh hưởng gì). Không có file nào
   chứa mật khẩu hay mã đăng nhập.
2. Đổi giao diện Revit sang **Dark** (File → Options → Colors → UI active theme). **Phải thấy:** dòng tài khoản, ba
   nút mới và hộp hỏi Đăng xuất (bấm Đăng xuất rồi Huỷ) đều theo nền tối. Chụp một ảnh khung chat cạnh Properties.
   Đổi lại **Light**.
5. Kéo mép khung chat cho **hẹp hết mức** (khoảng 240 px). **Phải thấy:** dòng chữ tài khoản vẫn đọc được (bị cắt bớt
   cuối thì rê chuột để xem đủ); ba nút nằm ở hàng riêng bên dưới, không đè lên chữ; khung quá hẹp thì nút tự xuống
   hàng, không bị che mất nút nào.
3. Bấm **Giới thiệu** (mũi tên nhỏ dưới tên nhóm). **Phải thấy:** đoạn giới thiệu mới "AIchatREVIT là khung chat
   trong Revit… chạy Claude Code đã cài trên máy này…", không còn chữ "trả lời giả".
4. Rê chuột lên nút **Chat** trên ribbon: phần mô tả dài không còn chữ "trả lời giả".

## Bước 11. Claude Code riêng của cậu không bị ảnh hưởng (nếu cậu có dùng)

Nếu cậu dùng Claude Code ngoài Revit với cài đặt riêng (file CLAUDE.md, MCP server, hook…):

1. Sau các bước trên, mở Claude Code như mọi khi: cài đặt riêng của cậu vẫn còn nguyên, không có gì lạ.
2. Trong Revit, gửi một câu: không có dấu hiệu Claude dùng CLAUDE.md hay MCP server riêng của cậu (vd không nhắc tới
   quy tắc riêng của cậu).
3. Nếu cậu có **hook** (lệnh tự chạy, khai trong `settings.json` của Claude Code): gửi một câu trong Revit. **Phải
   thấy:** hook không chạy (vd hook phát tiếng hay ghi file thì không có tiếng, không có file mới). AIchatREVIT tắt hook
   cho riêng các lượt chat của nó; ngoài Revit hook vẫn chạy như cũ.

## Bước 12. Đăng nhập kiểu khác gói Claude (chỉ khi máy có sẵn)

Bỏ qua nếu cậu chỉ đăng nhập bằng tài khoản Claude (Pro, Max…). Bước này dành cho máy đăng nhập Claude Code bằng API
key qua cài đặt (`apiKeyHelper`), hoặc qua Amazon Bedrock / Google Vertex / máy chủ trung gian khai trong `env` của
file cài đặt Claude Code.

1. Mở khung chat. **Phải thấy:** dòng tài khoản nói đang dùng cách đăng nhập đó (vd "Đang dùng API key do cấu hình
   apiKeyHelper cấp" hay "Đang dùng Claude qua nhà cung cấp đám mây…").
2. Gửi `xin chào`. **Phải thấy:** Claude trả lời bình thường, **không** có tin đỏ "chưa đăng nhập". Nếu có tin đỏ đó
   trong khi dòng tài khoản báo đã đăng nhập: chụp lại, ghi số phiên bản Claude Code. (Bản trước bước test dùng một tuỳ
   chọn bỏ qua cài đặt riêng nên sẽ hỏng ở đây; bản này đã bỏ tuỳ chọn đó.)

## Gửi kết quả

Mỗi đời đã thử một đoạn, ví dụ:

> Revit 2025, Claude Code 2.1.3xx: bước 3 đạt; bước 4 đạt (cửa sổ lệnh hiện, đăng nhập bằng trình duyệt, không cần
> dán mã); bước 5 chữ đầu tiên sau ~5 giây, mục 5 Claude nói không có công cụ; bước 6 Dừng ngay, Task Manager sạch;
> bước 7 sau 2 phút báo mất mạng; bước 8 đạt; bước 10 ảnh tối (ảnh 1).

Kèm ảnh ở các bước có chụp. Ghi rõ số phiên bản Claude Code (bước 3 mục 6).

## Thấy lỗi thì làm gì

- **Tin đỏ có chữ "Claude Code không nhận một tuỳ chọn mà AIchatREVIT dùng" hoặc "dừng bất thường (mã thoát …)":**
  chụp nguyên tin, ghi số phiên bản Claude Code. Đây là dấu hiệu Claude Code đã đổi cách chạy nền.
- **Đã đăng nhập mà gửi tin vẫn báo chưa đăng nhập:** chụp tin, ghi số phiên bản; mở PowerShell gõ `claude`, xem Claude
  Code có đòi đăng nhập không, ghi lại.
- **Trên Revit 2024, Claude nói câu hỏi bắt đầu bằng ký tự lạ, hoặc nhắc lại câu có ký tự lạ ở đầu:** ghi lại kèm
  việc Windows có bật "Beta: Use Unicode UTF-8 for worldwide language support" không (Settings → Time & language →
  Language & region → Administrative language settings → Change system locale).
- **Có cửa sổ đen nháy lên mỗi lần gửi tin:** ghi lại; quay video ngắn nếu được.
- **Bấm Dừng mà chữ vẫn chạy, hoặc Task Manager còn `claude.exe`:** chụp Task Manager.
- **Revit đơ khi đang trả lời:** chờ 30 giây; nếu vẫn đơ, chụp màn hình, ghi đời Revit.
- Không gửi file dự án `.rvt`, dữ liệu dự án thật, hay ảnh có địa chỉ email / mã đăng nhập.

## Gỡ add-in sau khi thử

Đóng Revit, xoá file `AIchatREVIT.addin` và thư mục `AIchatREVIT` trong `%AppData%\Autodesk\Revit\Addins\<đời>\`.
Thư mục `%LocalAppData%\AIchatREVIT` xoá được (chỉ có thư mục làm việc và file quy tắc). Claude Code vẫn ở trên máy;
gỡ Claude Code là việc riêng, không cần cho việc thử.
