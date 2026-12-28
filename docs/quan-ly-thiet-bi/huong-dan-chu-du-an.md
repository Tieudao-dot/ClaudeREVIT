# Hướng dẫn chủ dự án: dựng và dùng máy chủ quản lý thiết bị AIchatREVIT

*Viết 09/12/2026 cho cậu (không cần biết lập trình). Đây là phần E mức 1 của `ke-hoach.md`. Mã máy chủ nằm ở
`server/apps-script/src/` trong repo; định dạng kỹ thuật ở `giao-thuc.md`. Tớ chưa chạy được trên Google thật (tớ không
có và không được tạo tài khoản Google), nên tên nút trên giao diện Google có thể hơi khác: chỗ nào khác thì cậu chọn mục
gần nghĩa nhất, rồi báo tớ sửa hướng dẫn.*

Chỗ ghi **[Hình …]** là chỗ để ảnh chụp: hình do chủ dự án chụp khi làm lần đầu (cậu chụp rồi chèn vào, hoặc gửi tớ
chèn). Ảnh chụp không được lộ khóa riêng hay chuỗi bí mật.

## 0. Cần gì, mất bao lâu

- Một tài khoản Google (nên là tài khoản riêng cho việc kinh doanh add-in), máy Mac có Terminal, một chỗ cất bí mật
  không nối mạng (USB cất riêng, hoặc trình quản lý mật khẩu).
- Khoảng 45 phút cho lần đầu. Sau đó mỗi lần có mã máy chủ mới chỉ mất 5 phút (mục 13.5).
- Máy chủ chạy miễn phí trên tài khoản Google của cậu. Không có máy chủ nào khác.

Tóm tắt các bước: bật xác minh 2 bước → tạo Sheet → dán mã (một file) → tạo cặp khóa và chuỗi bí mật trên Mac → dán
vào Thuộc tính tập lệnh → chạy Kiểm tra máy chủ (tự dựng các trang Sheet) → triển khai web app → thử bằng trình duyệt →
đặt link web app và khóa công khai vào GitHub Secrets (mục 8) → khi phát hành, cài bản chính thức và thử nhanh từ khung chat
(mục 9.4).

*Bổ sung 09/12/2026 (bước phần B, C):* mục 3 có thêm cách dán **một file** (nhanh hơn, ít sai hơn chín file); mục 8 ghi
cách đưa link và khoá vào add-in (viết lại 26/12/2026); mục 9.4 thử nhanh từ khung chat; mục 15 các chỗ dễ sai; mục 16 các việc không bao giờ làm.

*Bổ sung 09/12/2026 (phần D, skill `Admin` gán theo máy):* hai trang mới **Skill** và **Gán skill** (mục 10.4), cách gán,
sửa, ẩn, xóa skill cho một máy (mục 11.8), menu **Kiểm tra trang Skill**, giới hạn (mục 11.7). Mã máy chủ thêm file
`Skill.js` (mười file); đã dựng máy chủ từ trước thì dán đè `MayChu.js` mới theo mục 13.5 rồi chạy lại **Kiểm tra máy chủ**
một lần để có hai trang mới.

*Bổ sung 26/12/2026 (quyền tính năng theo máy):* trang mới **Tính năng** (mục 10.5) để cấp "Thư mục dự án" cho từng máy,
**mặc định tắt**. Mã máy chủ bản `1.1.0`, thêm file `TinhNang.js` (mười một file). Đã dựng máy chủ từ trước thì làm mục
13.6 **trước khi** phát bản add-in mới.

## 1. Bật xác minh 2 bước cho tài khoản Google

Tài khoản này là chìa khóa của cả hệ thống: ai vào được tài khoản là mở khóa được mọi máy. Vào
**Tài khoản Google ▸ Bảo mật ▸ Xác minh 2 bước** và bật.

## 2. Tạo Sheet

1. Mở Google Drive, **Mới ▸ Google Trang tính ▸ Bảng tính trống**.
2. Đặt tên `AIchatREVIT — Quản lý thiết bị` (nếu quên, máy chủ tự đổi tên khi chạy Kiểm tra máy chủ).
3. Không chia sẻ Sheet cho ai. Sheet có tên máy, tên người dùng Windows của khách.

**[Hình 1: Sheet trống vừa tạo, hình do chủ dự án chụp khi làm lần đầu]**

## 3. Dán mã Apps Script

Mở trình sửa:

1. Trong Sheet: **Tiện ích mở rộng ▸ Apps Script**. Một tab mới mở trình sửa mã. (Không thấy menu Tiện ích mở rộng: Sheet
   đang mở bằng tài khoản khác. Bấm ảnh đại diện góc trên phải, chọn đúng tài khoản Google ở mục 1.)
2. Đặt tên dự án (chữ "Dự án không có tiêu đề" ở góc trên trái) là `AIchatREVIT máy chủ`.

Có hai cách dán mã; chọn **một** cách, không làm cả hai (trùng tên hàm thì Apps Script báo lỗi).

### 3.1. Cách nhanh (đề xuất): một file

1. Có sẵn file `Mã.gs` (hoặc `Code.gs`). Bấm dấu ba chấm cạnh tên file ▸ **Đổi tên** ▸ gõ `MayChu`.
2. Bấm vào trong file, Cmd+A rồi Delete: file trống hẳn.
3. Mở repo trên GitHub (trình duyệt, đã đăng nhập `Tieudao-dot`), chọn nhánh mới nhất (`rvt/…`) ở nút chọn nhánh, mở file
   `server/apps-script/mot-file/MayChu.js`. Bấm nút **Copy raw file** (biểu tượng hai tờ giấy chồng nhau, góc trên phải
   khung mã). Phải thấy chữ "Copied!".
4. Quay lại trình sửa Apps Script, bấm vào file `MayChu`, Cmd+V. Dòng đầu phải là `/**`, gần dòng 2 có chữ `BẢN GỘP MỘT
   FILE`; cuộn xuống cuối phải thấy hàm `doGet` hoặc `onOpen` (khoảng 2.900 dòng).
5. Làm tiếp bước 5, 6 bên dưới (file `appsscript.json`, Lưu).

File `MayChu.js` do tớ sinh tự động từ mười một file ở `server/apps-script/src/`, nội dung y hệt (test kiểm điều này). Khi
có mã máy chủ mới (mục 13.5), chỉ cần dán đè lại một file này.

### 3.2. Cách mười một file (giữ để đối chiếu)

3. Có sẵn file `Mã.gs` (hoặc `Code.gs`): xóa toàn bộ chữ trong file, rồi đổi tên file thành `CauHinh` (bấm dấu ba chấm
   cạnh tên file ▸ Đổi tên).
4. Tạo thêm các file bằng nút **+ ▸ Tập lệnh**, đặt tên đúng như bảng (trình sửa tự thêm đuôi `.gs`). Với mỗi file: mở
   file cùng tên trong repo, chép **toàn bộ** chữ, dán vào.

   | Tên trong trình sửa | File trong repo |
   | --- | --- |
   | `CauHinh` | `server/apps-script/src/CauHinh.js` |
   | `ThuVien` | `server/apps-script/src/ThuVien.js` |
   | `Ky` | `server/apps-script/src/Ky.js` |
   | `Sheet` | `server/apps-script/src/Sheet.js` |
   | `NhatKy` | `server/apps-script/src/NhatKy.js` |
   | `Email` | `server/apps-script/src/Email.js` |
   | `PhienBan` | `server/apps-script/src/PhienBan.js` |
   | `WebApp` | `server/apps-script/src/WebApp.js` |
   | `ChayTay` | `server/apps-script/src/ChayTay.js` |
   | `Skill` | `server/apps-script/src/Skill.js` |
   | `TinhNang` | `server/apps-script/src/TinhNang.js` |

5. File cấu hình: bấm **Cài đặt dự án** (bánh răng bên trái), tích **Hiển thị tệp kê khai "appsscript.json" trong trình
   chỉnh sửa**. Quay lại **Trình chỉnh sửa** (dấu `< >`), mở `appsscript.json`, thay toàn bộ bằng chữ của
   `server/apps-script/src/appsscript.json`.
6. Bấm **Lưu** (biểu tượng đĩa, hoặc Cmd+S). Không có dòng đỏ báo lỗi là được.

Chỉ dán `mot-file/MayChu.js` (cách 3.1) hoặc thư mục `src/` (cách 3.2). Thư mục `server/apps-script/test/` là test của
tớ, không dán.

Bước 5, 6 ở trên áp dụng cho cả hai cách. Xong, trình sửa có `MayChu.gs` (hoặc mười một file) và `appsscript.json`.

**[Hình 2: trình sửa Apps Script có file MayChu (hoặc đủ 11 file) và appsscript.json, hình do chủ dự án chụp khi làm lần đầu]**

## 4. Tạo cặp khóa trên máy Mac

Cặp khóa gồm **khóa riêng** (bí mật, chỉ nằm trong Apps Script và bản cất ngoại tuyến của cậu) và **khóa công khai**
(không bí mật, tớ viết vào add-in). Máy chủ dùng khóa riêng để "đóng dấu" mọi trả lời; add-in dùng khóa công khai để
kiểm dấu, nên không ai giả được trả lời của máy chủ để mở khóa add-in.

Mở **Terminal** (Cmd+Space, gõ Terminal). Chép từng khối lệnh dưới đây, dán vào Terminal, Enter.

### 4.1. Tạo khóa

```bash
mkdir -p ~/khoa-aichatrevit && cd ~/khoa-aichatrevit
openssl genrsa -out khoa-rsa.pem 2048
openssl pkcs8 -topk8 -nocrypt -in khoa-rsa.pem -out khoa-rieng.pem
rm khoa-rsa.pem
head -1 khoa-rieng.pem
```

Dòng cuối phải in ra `-----BEGIN PRIVATE KEY-----`. Đó là khóa RSA 2048 bit **loại PKCS#8** (loại Google thường nhận).
Lệnh không in khóa ra màn hình; đừng mở file bằng lệnh `cat` hay ứng dụng xem trước.

### 4.2. Lấy khóa công khai (gửi tớ, không bí mật)

```bash
cd ~/khoa-aichatrevit
openssl rsa -in khoa-rieng.pem -pubout -out khoa-cong-khai.pem
M=$(openssl rsa -in khoa-rieng.pem -noout -modulus | cut -d= -f2 | tr -d '\n' | perl -pe 's/([0-9A-Fa-f]{2})/chr(hex($1))/ge' | base64 | tr -d '\n')
echo "{\"Modulus\":\"$M\",\"Exponent\":\"AQAB\"}" > khoa-cong-khai.json
cat khoa-cong-khai.json
openssl rsa -in khoa-rieng.pem -noout -modulus | cut -d= -f2 | tr -d '\n' | perl -pe 's/([0-9A-Fa-f]{2})/chr(hex($1))/ge' | shasum -a 256 | cut -c1-16 | tr 'a-f' 'A-F' | sed 's/..../&-/g; s/-$//'
```

- Lệnh `cat` in một dòng dạng `{"Modulus":"…","Exponent":"AQAB"}`: đây là **khóa công khai**, chép được, gửi tớ được.
- Dòng cuối in **dấu vân tay**, dạng `XXXX-XXXX-XXXX-XXXX`: ghi lại. Kiểm tra máy chủ và add-in sẽ in cùng số này; khác
  số là dán nhầm khóa.
- Giữ `khoa-cong-khai.pem` và `khoa-cong-khai.json` (không bí mật) để kiểm tay về sau (mục 9.3).

### 4.3. Tạo chuỗi bí mật của key

Key là chuỗi `XXXX-XXXX-XXXX-XXXX` cậu gửi khách để kích hoạt ngay một máy (mục 10.2). Máy chủ tính key từ mã máy và một
chuỗi bí mật:

```bash
openssl rand -base64 48 | tr -d '\n' | pbcopy
```

Lệnh chép chuỗi bí mật (64 ký tự) thẳng vào bộ nhớ dán, **không** in ra màn hình. Làm ngay bước 1 rồi bước 2 của mục 5
(dán vào `BI_MAT_KEY`, cất bản sao); đừng chép gì khác vào bộ nhớ dán ở giữa.

## 5. Dán vào Thuộc tính tập lệnh

Trong Apps Script: **Cài đặt dự án** (bánh răng) ▸ kéo xuống **Thuộc tính tập lệnh** ▸ **Thêm thuộc tính tập lệnh**.
Tên thuộc tính phải gõ **đúng từng chữ** (chữ hoa, gạch dưới).

| Thuộc tính | Giá trị | Bí mật? |
| --- | --- | --- |
| `KHOA_RIENG_RSA` | toàn bộ file `khoa-rieng.pem`, gồm cả dòng `BEGIN` và `END` | **Có** |
| `BI_MAT_KEY` | chuỗi bí mật mục 4.3 | **Có** |
| `KHOA_CONG_KHAI` | dòng `{"Modulus":"…","Exponent":"AQAB"}` mục 4.2 | Không |

Máy chủ tự thêm thuộc tính `ID_BANG_TINH` khi chạy Kiểm tra máy chủ; không sửa, không xóa.

1. **`BI_MAT_KEY`**: thêm thuộc tính, gõ tên, bấm vào ô giá trị, Cmd+V (chuỗi từ mục 4.3). Bấm **Lưu thuộc tính tập
   lệnh**.
2. Cất bản sao chuỗi bí mật: mở trình quản lý mật khẩu (hoặc file văn bản trên USB cất riêng), Cmd+V, lưu. Mất chuỗi
   này thì key cũ không tính lại được nữa (mục 13.4).
3. **`KHOA_RIENG_RSA`**: trong Terminal chạy
   ```bash
   pbcopy < ~/khoa-aichatrevit/khoa-rieng.pem
   ```
   rồi thêm thuộc tính, dán vào ô giá trị. Ô một dòng có thể làm mất xuống dòng: không sao, máy chủ tự sửa. Lưu.
4. Cất bản sao khóa riêng: chép file `khoa-rieng.pem` vào USB cất riêng, hoặc dán (Cmd+V) vào một mục ghi chú bảo mật
   của trình quản lý mật khẩu.
5. **`KHOA_CONG_KHAI`**: dán dòng `{"Modulus":…}` mục 4.2. Lưu.
6. Xóa khóa riêng trên máy và xóa bộ nhớ dán:
   ```bash
   rm ~/khoa-aichatrevit/khoa-rieng.pem
   echo -n "" | pbcopy
   ```
   (Chỉ chạy `rm` **sau** khi đã có bản cất ở bước 4. Giữ lại hai file `khoa-cong-khai.*`.)

Không gửi khóa riêng hay chuỗi bí mật cho ai, kể cả tớ. Tớ chỉ cần khóa công khai và link web app.

**[Hình 3: mục Thuộc tính tập lệnh có ba thuộc tính, phần giá trị đã che, hình do chủ dự án chụp khi làm lần đầu]**

### 5.1. Khóa loại kia (khi Kiểm tra máy chủ báo khóa riêng không ký được)

Khóa ở mục 4.1 là loại PKCS#8 (dòng đầu `BEGIN PRIVATE KEY`). Nếu Google không nhận loại này, đổi sang loại PKCS#1 (dòng
đầu `BEGIN RSA PRIVATE KEY`) từ bản cất:

```bash
cd ~/khoa-aichatrevit
# chép khoa-rieng.pem từ bản cất vào thư mục này trước
openssl rsa -in khoa-rieng.pem -traditional -out khoa-rieng-pkcs1.pem
head -1 khoa-rieng-pkcs1.pem
pbcopy < khoa-rieng-pkcs1.pem
```

Báo lỗi không nhận chữ `-traditional` (bản OpenSSL cũ trên Mac) thì chạy lại dòng đó bỏ chữ `-traditional`. Dòng `head`
phải in `-----BEGIN RSA PRIVATE KEY-----`. Dán đè vào thuộc tính `KHOA_RIENG_RSA`, rồi xóa cả hai file khóa riêng và bộ
nhớ dán như bước 6 ở trên (`rm khoa-rieng.pem khoa-rieng-pkcs1.pem`). Khóa công khai không đổi.

## 6. Chạy Kiểm tra máy chủ

1. Trong trình sửa, mở file `ChayTay` (cách một file: mở `MayChu`). Trên thanh trên cùng, ô chọn hàm (cạnh nút **Gỡ
   lỗi**): chọn **`kiemTraMayChu`**, bấm **Chạy**. Hàm này cũng **dựng các trang Sheet** (Thiết bị, Nhật ký, Phiên bản,
   Tổng quan, cột, danh sách chọn, tô màu) và cài hai bộ hẹn giờ; không cần chạy hàm nào khác. (Muốn dựng lại riêng các
   trang: chọn hàm `dungSheet`, bấm Chạy; dữ liệu giữ nguyên.)
2. Lần đầu Google hỏi quyền: **Xem xét quyền ▸** chọn tài khoản. Thấy "Google chưa xác minh ứng dụng này" thì bấm
   **Nâng cao ▸ Đi tới AIchatREVIT máy chủ (không an toàn)**: đây là script của chính cậu nên bình thường. Bấm **Cho
   phép**. Script xin quyền: sửa Sheet này, gửi email từ tài khoản cậu, đọc link bên ngoài (latest.json), chạy theo
   hẹn giờ.

   Quyền nên chọn: chọn **đúng tài khoản Google** sở hữu Sheet; nếu Google cho tích từng quyền thì tích **đủ** các quyền
   trên (thiếu quyền email thì không nhận email "Có máy mới"; thiếu quyền hẹn giờ thì Sheet không tự xử lý khi cậu sửa
   ô). Script không xin quyền đọc Drive, Gmail hay danh bạ của cậu; thấy hộp xin quyền nào khác các quyền trên thì dừng,
   bấm Hủy và báo tớ.
3. Xem **Nhật ký thực thi** ở dưới (hoặc hộp thoại trong Sheet). Mỗi dòng mở đầu:
   - `ĐẠT`: tốt;
   - `LỖI`: phải sửa theo chữ trong dòng, rồi chạy lại;
   - `CHÚ Ý`: không chặn, đọc để biết (vd chưa có link latest.json là bình thường lúc đầu).
4. Kiểm: dòng "Dấu vân tay khóa công khai" trùng số cậu ghi ở mục 4.2; có dòng ĐẠT "Khóa riêng và khóa công khai cùng
   một cặp" (nếu là CHÚ Ý thì kiểm tay ở mục 9.3); hộp thư nhận email "Email thử".
5. Quay lại tab Sheet, tải lại trang: có menu **AIchatREVIT** và các trang Thiết bị, Tính năng, Skill, Gán skill, Nhật ký, Phiên bản, Tổng quan.

Kiểm tra máy chủ chạy lại bao nhiêu lần cũng được: nó không xóa dữ liệu, chỉ thêm phần còn thiếu.

**[Hình 4: kết quả Kiểm tra máy chủ toàn ĐẠT, hình do chủ dự án chụp khi làm lần đầu]**

## 7. Triển khai web app

1. Trong Apps Script: **Triển khai ▸ Triển khai mới**. Bấm bánh răng cạnh "Chọn loại" ▸ **Ứng dụng web**.
2. Mô tả: `bản 1`. *Thực thi dưới dạng*: **Tôi** (tài khoản của cậu). *Người có quyền truy cập*: **Bất kỳ ai** (không phải
   "Bất kỳ ai có tài khoản Google": máy khách không đăng nhập Google).
3. Bấm **Triển khai**, cho phép quyền nếu được hỏi. Chép **URL ứng dụng web** (đuôi `/exec`).

Link này không phải bí mật tuyệt đối (nằm trong add-in) nhưng đừng đăng công khai. Người lạ gọi vào link cũng không làm
được gì ngoài thêm dòng "Chờ duyệt" (tối đa 30 máy mới mỗi giờ); máy chủ không bao giờ tự cho máy dùng.

**[Hình 5: hộp thoại Triển khai mới với hai lựa chọn trên, hình do chủ dự án chụp khi làm lần đầu]**

## 8. Đưa link và khoá vào bản chính thức (GitHub Secrets)

*Viết lại 26/12/2026: không còn ghi link hay khoá vào mã. Repo đang công khai, ghi vào mã là đăng link cho cả thế giới.*

Có hai loại bản:

| Bản | Build từ | Máy chủ quản lý |
| --- | --- | --- |
| Bản thử (`…-thu.exe`), và mọi bản build từ nhánh `rvt/…` | nhánh `rvt/…` | **Không nối**: không hỏi máy chủ, không khoá ai |
| Bản chính thức (đưa khách) | **chỉ** nhánh `main` | **Nối**: máy khách phải được cậu duyệt trên Sheet |

Nhánh `main` chưa có; nó chỉ được tạo khi cậu nói "phát hành". Cậu làm việc dưới đây **một lần, trước lần phát hành đầu tiên**.
Chỉ cậu làm được: tớ không đặt và không đọc được Secrets.

Cần hai thứ đã có sẵn: URL ứng dụng web (đuôi `/exec`, mục 7) và dòng `{"Modulus":"…","Exponent":"AQAB"}` (mục 4.2). Ghi lại cả
dấu vân tay `XXXX-XXXX-XXXX-XXXX` (mục 4.2) để đối chiếu.

### 8.1. Đặt hai Secrets

Đặt ở repo **`Tieudao-dot/ClaudeREVIT`** (repo chạy CI cho nhánh `main`), **không** phải repo build `truongbk/AIchatREVIT-build`.

1. Mở <https://github.com/Tieudao-dot/ClaudeREVIT> trên trình duyệt, đăng nhập bằng tài khoản `Tieudao-dot`.
2. Bấm tab **Settings** (hàng tab trên cùng của repo, bên phải).
3. Cột trái, mục "Security": bấm **Secrets and variables**, rồi bấm **Actions**.
4. Chọn tab **Secrets** (không phải tab Variables).
5. Bấm nút xanh **New repository secret**.
6. Ô **Name**: gõ đúng `AICHAT_WEBAPP_URL`. Ô **Secret**: dán URL ứng dụng web (đuôi `/exec`). Bấm **Add secret**.
7. Bấm **New repository secret** lần nữa. Ô **Name**: gõ đúng `AICHAT_PUBLIC_KEY`. Ô **Secret**: dán nguyên dòng
   `{"Modulus":"…","Exponent":"AQAB"}`. Bấm **Add secret**.
8. Kiểm: mục **Repository secrets** có đúng hai tên đó. GitHub không cho xem lại giá trị; muốn sửa thì bấm hình cây bút cạnh
   tên rồi dán lại.

Lưu ý khi dán: mỗi giá trị **một dòng**, không thêm dấu nháy, không xuống dòng. **Không bao giờ** dán khoá riêng
(`BEGIN PRIVATE KEY`) hay chuỗi bí mật (`BI_MAT_KEY`) vào đây.

### 8.2. Khi phát hành

1. Cậu nói "phát hành". Luồng chính đưa bản đã duyệt lên `main`; CI tự build và chạy đủ test.
2. Mở trang **Actions**, mở lần chạy của `main`, job "Build và test", bước "Build bản chính thức": phải có dòng
   `Server settings in Revit2024: connected, public key fingerprint XXXX-XXXX-XXXX-XXXX` (và 2025, 2026, 2027), số **trùng**
   dấu vân tay mục 4.2. Link không bao giờ được in ra.
3. Chỉ lấy bộ cài từ lần chạy **xanh cả**: artifact `AIchatREVIT-ChinhThuc-<commit>` (không có đuôi `-chua-qua-test`).
   Artifact tên `AIchatREVIT-Setup-<commit>` là bản của nhánh khác, chưa nối máy chủ: không đưa cho khách.

CI đỏ ở bước đó thì không có bản chính thức nào; đọc câu lỗi:

| Câu lỗi | Sửa |
| --- | --- |
| `Official build: missing AICHAT_…` | Chưa đặt Secret đó, hoặc gõ sai tên |
| `… must each be a single line` | Giá trị có xuống dòng: dán lại |
| `(BadWebAppUrl)` | Link phải là `https://script.google.com/macros/s/…/exec` (không phải link Sheet) |
| `(BadPublicKey)` | Dán lại đúng dòng khoá công khai mục 4.2 |
| `(TestKey)` | Đã dán khoá thử của bộ mẫu: dán khoá của cậu |

Sửa Secret xong, nhắn luồng chính tạo **lần chạy mới** (đừng bấm "Re-run": GitHub xoá file của lần cũ).

### 8.3. Điều nên biết

- Link **nằm trong add-in**: ai có bộ cài chính thức đều lấy ra được. Secrets chỉ giữ nó khỏi mã và nhật ký CI.
- Repo công khai thì người đã đăng nhập GitHub có thể tải artifact của CI, kể cả bộ cài chính thức (theo hiểu biết của tớ,
  chưa kiểm). Máy của họ vẫn ở "Chờ duyệt" cho tới khi cậu duyệt.
- Ai đẩy được mã lên repo đều có thể viết lệnh CI đọc Secrets. Đừng mời thêm người vào repo.

### 8.4. Kiểm sau khi cài bản chính thức

Mở Revit ▸ tab AIchatREVIT ▸ **Giới thiệu**. Phần "Quản lý thiết bị" phải ghi "Khoá công khai: XXXX-XXXX-XXXX-XXXX"
**trùng** dấu vân tay mục 4.2. Khác số: dán nhầm khoá vào `AICHAT_PUBLIC_KEY`, không đưa bản đó cho khách.

## 9. Thử bằng lệnh

### 9.1. Trình duyệt

Mở `<URL ứng dụng web>?action=ping`. Phải thấy chữ có `"ready":true` và `"thieu":[]`. Thấy `"ready":false` thì
`thieu` ghi phần còn thiếu. Thấy trang đăng nhập Google thì mục 7 bước 2 chọn sai "Người có quyền truy cập".

### 9.2. Terminal

```bash
LINK='<dán URL ứng dụng web vào đây, giữ dấu nháy>'
curl -sL "$LINK?action=ping"; echo
curl -sL -H 'Content-Type: application/json' -d '{"v":1,"viec":"trangThai","maMay":"RVT-0000-0000-0000","nonce":"kiemtaycapkhoa0001"}' "$LINK" > ~/khoa-aichatrevit/tra-loi.json
cat ~/khoa-aichatrevit/tra-loi.json; echo
```

Lệnh thứ hai giả một máy hỏi trạng thái (máy không có thật, máy chủ không thêm dòng). Phải ra dạng
`{"v":1,"noiDung":"…","chuKy":"…"}`. Đây cũng là cách thử chuyển hướng của Google mà phần B cần biết; ra trang HTML thay
vì dòng trên thì báo tớ.

### 9.3. Kiểm tay cặp khóa

Dùng khi Kiểm tra máy chủ báo CHÚ Ý về chữ ký, hoặc khi muốn chắc chắn. Sau mục 9.2 (lần đầu gõ `python3`, máy Mac có
thể hỏi cài "công cụ dòng lệnh": bấm Cài đặt, chờ xong rồi chạy lại):

```bash
cd ~/khoa-aichatrevit
python3 -c "import json,base64;j=json.load(open('tra-loi.json'));open('nd.txt','w').write(j['noiDung']);open('ck.bin','wb').write(base64.b64decode(j['chuKy']));print(base64.b64decode(j['noiDung']).decode())"
openssl dgst -sha256 -verify khoa-cong-khai.pem -signature ck.bin nd.txt
rm nd.txt ck.bin tra-loi.json
```

Phải in `Verified OK` (khóa riêng trên máy chủ khớp khóa công khai gửi tớ). In `Verification Failure` thì dán nhầm khóa:
dán lại `KHOA_RIENG_RSA` từ bản cất, hoặc tạo lại cặp khóa từ đầu (mục 4) nếu add-in chưa phát hành.

### 9.4. Thử nhanh từ khung chat

Làm trên máy Windows có Revit, sau khi cài **bản chính thức** (mục 8). Bản thử không nối máy chủ nên không thử được mục này. Mỗi bước: làm gì → phải thấy gì.

1. Mở Revit, mở khung chat (tab AIchatREVIT ▸ **Chat**). Lần đầu có màn hình lần chạy đầu, trong đó bước "Quản lý thiết
   bị" ghi tên máy và tên đăng nhập Windows nguyên văn; bấm đồng ý.
   → Đầu khung chat có thẻ **"Máy này chưa được kích hoạt"**, có mã máy `RVT-…`; ô nhập bị khóa, dưới ô ghi "Chưa chat
   được: …". Đăng xuất Claude vẫn bấm được.
2. Bấm **Gửi yêu cầu kích hoạt**.
   → Thẻ báo đã gửi; hộp thư cậu nhận email "Có máy mới xin kích hoạt" (có key dự phòng); trang **Thiết bị** có dòng mới:
   cùng mã máy, Tên máy, User Windows, Trạng thái **Chờ duyệt**.
3. Cấp quyền: ở Sheet, ô Trạng thái của dòng đó chọn **Active**, rồi trong khung chat bấm **Kiểm tra lại**. (Bản tới
   26.12.10 còn có nút **Nhập key** để dán key trong email; bản sau đã ẩn nút này.)
   → Thẻ biến mất, ô nhập mở, gõ "xin chào" gửi được. Trang Nhật ký có dòng tương ứng.
   Máy đã Active thì khung chat không có nút hỏi lại máy chủ. Add-in tự hỏi: 5–60 giây sau khi mở Revit, rồi mỗi 60
   phút, và lúc khách bấm Gửi nếu lần hỏi trước đã quá 15 phút. Cách nhanh nhất để thấy thay đổi ở các bước 4, 5 dưới
   đây: **đóng Revit, mở lại, mở khung chat, chờ khoảng 1 phút**.
4. Đặt hạn: ô **Thời hạn** chọn **7 ngày**, rồi đóng mở lại Revit như trên.
   → Thẻ **"Sắp hết thời hạn sử dụng"** (còn 7 ngày) hiện một lần; bấm **Đã hiểu** thì ẩn.
5. Tin nhắn: gõ vào ô **Thông báo** của dòng đó, rồi đóng mở lại Revit.
   → Thẻ **"Tin nhắn từ chủ plugin"** hiện đúng chữ; bấm **Đã đọc** thì ẩn. Chữ này không bao giờ được gửi cho Claude.
6. Khóa giữa lượt: Trạng thái chọn **Disabled**. Chờ ít nhất 15 phút kể từ lần hỏi được gần nhất (mục Giới thiệu trong Cài đặt ghi
   giờ), rồi gửi một câu dài trong khung chat: add-in hỏi lại máy chủ ngay lúc gửi, ở luồng nền.
   → Lượt vừa gửi vẫn chạy và trả lời xong (không bị cắt); thẻ **"Máy này đang bị tạm khoá"** hiện, ô nhập khóa cho lượt
   sau. Đăng xuất Claude vẫn bấm được.
7. Mở lại: Trạng thái chọn **Active**, bấm **Kiểm tra lại** → chat lại được.
8. Mất mạng: tắt Wi-Fi, đóng mở lại Revit, gửi "xin chào" → khung chat vẫn dùng được (máy Active được dùng 7 ngày kể
   từ lần hỏi được cuối; Claude cần mạng nên câu trả lời báo lỗi mạng, đó là bình thường). Bật lại Wi-Fi.
9. Mục **Giới thiệu trong Cài đặt** ghi lần hỏi được máy chủ gần nhất và đúng dòng dữ liệu đã gửi (không có key, không có gì về tài
   khoản Claude ngoài số phiên bản Claude Code).

Thấy khác những gì ghi sau dấu → thì chụp màn hình (che mã máy nếu muốn) và mục Giới thiệu trong Cài đặt, gửi luồng chính.

## 10. Đọc Sheet

### 10.1. Trang Thiết bị

Mỗi máy tính khách một dòng. Cột trắng do máy chủ ghi; cột cậu sửa là **Trạng thái, Ghi chú, Cập nhật lên bản, Kiểu
thông báo, Thông báo, Thời hạn** (và Ngày bắt đầu khi cần chỉnh tay). Được đổi chỗ cột, chèn cột riêng; **không đổi chữ
tiêu đề** (máy chủ tìm cột theo tiêu đề).

| Cột | Ai ghi | Ý nghĩa |
| --- | --- | --- |
| Mã máy | máy chủ | `RVT-XXXX-XXXX-XXXX`, khách thấy cùng mã trong khung chat |
| Tên máy, User Windows | máy chủ | tên máy tính và tên đăng nhập Windows, ghi nguyên văn (khách được báo trước) |
| Ngày xin, Ngày kích hoạt | máy chủ | giờ Việt Nam, dạng `09/12/2026 10:00` |
| Trạng thái | **cậu** | Chờ duyệt / Active / Disabled (chọn từ danh sách) |
| Lần cuối dùng | máy chủ | lần cuối add-in hỏi máy chủ (ghi tối đa 30 phút một lần) |
| Phiên bản add-in, Đời Revit, Đời Revit gần nhất, Bản Claude Code | máy chủ | để cậu biết máy đang chạy gì |
| Ghi chú | **cậu** | ghi gì cũng được (tên khách, số hóa đơn…) |
| Cập nhật lên bản | **cậu** | để trống = báo bản mới nhất; ghi số bản = báo riêng máy này lên bản đó |
| Kiểu thông báo | **cậu** | Không báo / Chỉ báo / Báo + nút Tải về (trống = Báo + nút Tải về) |
| Thông báo | **cậu** | tin nhắn gửi riêng máy này (tối đa 500 ký tự), hiện một lần trong khung chat |
| Thông báo đã gửi lúc | máy chủ | lúc máy nhận tin; sửa ô Thông báo thì ô này tự xóa |
| Đã gỡ lúc | máy chủ | bộ cài báo khách gỡ add-in; máy dùng lại thì ô tự xóa |
| Thời hạn | **cậu** | 7 / 30 / 90 / 365 ngày / Vĩnh viễn; trống = vĩnh viễn |
| Ngày bắt đầu | máy chủ | tự điền lúc cậu chọn Thời hạn; sửa tay được, gõ đúng dạng `dd/MM/yyyy HH:mm` |
| Hết hạn | máy chủ | Ngày bắt đầu + Thời hạn |
| Còn lại (ngày) | công thức | số ngày còn lại; trống khi vĩnh viễn |

Màu: ô Còn lại **đỏ** = đã hết hạn, **cam** = còn 7 ngày trở xuống; cả dòng **vàng** = hơn 7 ngày không dùng, **đỏ
nhạt** = hơn 30 ngày không dùng.

Một máy hiện hai dòng (vd cậu chép dòng): máy chủ dùng dòng trên cùng; một dòng Disabled là máy bị khóa. Nhật ký ghi
"nhiều dòng" để cậu xóa bớt.

**[Hình 6: trang Thiết bị có vài dòng thử, hình do chủ dự án chụp khi làm lần đầu]**

### 10.2. Trang Tổng quan

| Ô | Cậu làm gì |
| --- | --- |
| Phiên bản tối thiểu | gõ số bản (vd `0.2.0`); máy chạy bản thấp hơn luôn được nhắc "cần cập nhật". Trống = tắt |
| Bản mới nhất | máy chủ tự điền từ latest.json; chưa có link thì cậu tự gõ khi phát hành bản mới, dạng `x.y.z` (vd `0.2.0`). Khung chat hiện số này ở lời chào ("Phiên bản mới nhất") và so với bản khách đang cài; gõ sai dạng thì khung chat bỏ dòng này |
| Link latest.json | để trống tới khi có repo phát hành công khai (mục 12) |
| Mã máy cần mã ngoại tuyến | gõ mã máy rồi chạy menu Tạo mã ngoại tuyến (mục 11.6) |
| Mã máy cần gửi lại key cài đặt | gõ mã máy rồi chạy menu Gửi lại key cài đặt (mục 13.7) |

Ô phiên bản mới nhất là chữ chỉ để hiện cho khách; máy chủ không gửi nó cho Claude.

**Liên hệ không còn nằm trên Sheet (từ bản 26.12.3).** Tên và Zalo / số điện thoại hiện ở màn hình giới thiệu, lời chào, thẻ hết thời hạn và
thẻ "Phiên bản mới" là thông tin ghi sẵn trong add-in; muốn đổi thì sửa trong mã add-in và phát hành bản mới, không sửa ở Sheet.

**Cập nhật mã máy chủ lần này (làm đủ ba việc, theo thứ tự):**

1. Dán mã mới (`MayChu.js`) đè mã cũ trong Apps Script (mục 13.5).
2. Chạy **Kiểm tra máy chủ** một lần.
3. **Triển khai ▸ Quản lý triển khai ▸ sửa bản triển khai đang dùng ▸ Phiên bản mới ▸ Triển khai**. **Không** bấm "Triển khai mới" (link web app sẽ đổi và máy khách mất kết nối).

**Mã tự xoá hẳn hai dòng cũ.** Khi chạy **Kiểm tra máy chủ**, mã tìm trang Tổng quan có hai dòng cũ "Tên liên hệ" và "Zalo / số điện thoại" (nhãn ở cột A phải KHỚP
NGUYÊN VĂN từng ký tự) và **xoá hẳn đúng hai dòng đó** (không để dòng trống; các dòng bên dưới dịch lên, mã luôn tìm theo nhãn nên không hỏng). Mã xoá từ dòng dưới lên cho khỏi lệch dòng, không đụng
trang nào khác; không thấy hai dòng thì không làm gì; chạy lại nhiều lần không hại; nhãn gõ khác (thừa khoảng trắng, đổi hoa thường, thêm chữ) thì để nguyên; nhãn trùng thì chỉ dòng đầu bị xoá. Kết quả
"Kiểm tra máy chủ" có dòng "Trang Tổng quan: đã xóa hẳn dòng ô cũ …" (kèm số dòng trước khi xoá) cho mỗi dòng đã xoá. Việc xoá dòng không hoàn lại được: cậu cần giữ số điện thoại cũ ở đâu thì **chép ra trước** khi chạy.
Dòng có công thức (cột A là công thức tính ra đúng nhãn, hoặc ô khác của dòng là công thức) **cũng bị xoá**; dòng báo ghi thêm "dòng có công thức". Chép ra trước nếu cần giữ. Nếu cậu tự đặt vùng đặt tên hay vùng bảo vệ trỏ vào số dòng cụ thể của trang Tổng quan thì kiểm lại sau khi chạy (mã của dự án không có thứ nào như vậy).
Chưa dán mã mới thì máy chủ cũ vẫn gửi liên hệ, add-in mới bỏ qua nên không hỏng.

### 10.3. Trang Nhật ký, Phiên bản

- **Nhật ký**: mỗi việc một dòng (máy xin, cậu đổi Trạng thái / Thời hạn / Thông báo, máy nhập key, gỡ cài đặt, lỗi
  máy chủ). Giữ 5.000 dòng gần nhất. Không cần sửa trang này.
- **Phiên bản**: máy chủ ghi mỗi bản mới đọc được từ latest.json; cậu tự thêm dòng được. Danh sách ở cột A là gợi ý
  cho ô Cập nhật lên bản.

### 10.4. Trang Skill và Gán skill (phần D)

Skill `Admin` là bài hướng dẫn vẽ cậu soạn một lần rồi gán cho từng máy. Khách thấy skill đó trong mục **Skill vẽ** của
khung chat với nhãn `Admin`, kèm thẻ "Admin vừa thêm skill"; khách phải bấm **Xem** đọc nội dung rồi mới bật được. Chỉ
khi khách đã bật, Claude mới đọc được skill. Skill chỉ là chữ: không chạy được gì, không nới được giới hạn an toàn nào
của add-in (xác nhận trước khi xóa, ngưỡng số phần tử…).

**Trang Skill**: mỗi skill một dòng.

| Cột | Ai ghi | Ý nghĩa |
| --- | --- | --- |
| Tên | **cậu** | tên skill: chữ thường không dấu, số, gạch nối ở giữa, tối đa 64 ký tự (vd `nha-pho-5-tang`) |
| Phiên bản | máy chủ | số tăng mỗi lần cậu sửa ô Nội dung (để cậu biết máy đã nhận bản nào) |
| Nội dung SKILL.md | **cậu** | cả bài, dạng dưới đây, tối đa 40.000 ký tự |
| Ghi chú | máy chủ | `OK (12 KB)` hoặc `LỖI: …` (lý do); skill lỗi không được gửi xuống máy nào |

Ô Nội dung phải có phần đầu như sau (dòng `name:` trùng cột Tên; dòng `description:` một dòng, nói skill dùng khi nào,
tối đa 1.024 ký tự), rồi một dòng trống và bài hướng dẫn:

```
---
name: nha-pho-5-tang
description: Dùng khi vẽ nhà phố 5 tầng theo chuẩn của văn phòng.
---

Tường ngoài 220 mm, tường trong 110 mm. Mỗi tầng cao 3.300 mm…
```

Mẹo: trong ô Sheet, xuống dòng bằng **Cmd+Enter** (Mac) hoặc **Ctrl+Enter** (Windows). Soạn trong Word / Ghi chú rồi dán
vào ô cũng được. Không dán link tải, mật khẩu, key hay khóa vào ô Nội dung: khách đọc được hết.

**Trang Gán skill**: mỗi dòng gán một skill cho một máy.

| Cột | Ai ghi | Ý nghĩa |
| --- | --- | --- |
| Mã máy | **cậu** | chép từ trang Thiết bị (`RVT-XXXX-XXXX-XXXX`) |
| Tên skill | **cậu** | chọn từ danh sách (lấy từ cột Tên của trang Skill) |
| Hành động | **cậu** | **Thêm** (trống cũng là Thêm), **Ẩn**, **Xóa** |
| Ghi chú | máy chủ | `LỖI: …` khi dòng sai; `Không gửi: …` khi máy đã đủ giới hạn; trống = ổn |

- Cùng một máy và một skill có nhiều dòng: **dòng dưới cùng thắng** (muốn đổi thì thêm dòng mới ở dưới hoặc sửa dòng cũ).
- **Ẩn**: skill biến khỏi khung chat của máy đó, file vẫn giữ trên máy; chọn lại Thêm là hiện lại ngay, không phải tải lại.
- **Xóa** (hoặc xóa dòng gán, hoặc xóa skill ở trang Skill): máy xóa skill ở lần hỏi kế tiếp. Gán lại sau đó thì khách
  phải xem lại trước khi bật.
- Chỉ máy **Active** nhận skill. Máy bị khóa (Disabled) hay chưa duyệt: không nhận gì và không nạp skill `Admin` nào.

**[Hình 8: trang Skill và Gán skill có một skill thử gán cho một máy, hình do chủ dự án chụp khi làm lần đầu]**

### 10.5. Trang Tính năng (quyền dùng tính năng theo máy)

| Cột | Ai ghi | Ghi chú |
| --- | --- | --- |
| Mã máy | máy chủ | một dòng cho mỗi máy, thêm cùng lúc với dòng ở trang Thiết bị |
| Tên máy | máy chủ | cập nhật khi trang Thiết bị đổi tên máy |
| Thư mục dự án | **cậu** | ô tick. Tick = máy được dùng Thư mục dự án (kèm các lệnh vẽ shop). **Chưa tick = không được** |
| Ghi chú | cậu | tuỳ ý |

- Máy phải **Active** ở trang Thiết bị thì ô tick mới có tác dụng.
- Máy không được cấp: nút thư mục ẩn hẳn, không có lệnh vẽ shop, quy tắc dự án không áp dụng và không báo gì. Danh sách
  dự án và quy tắc trên máy khách không bị xoá; cấp lại là dùng tiếp.
- Bộ cài chưa nối máy chủ (gồm bản thử) không hỏi quyền: vẫn dùng được.
- Chỉ ô tick thật mới tính; gõ chữ vào ô không có tác dụng. Một mã máy có hai dòng: một dòng chưa tick là không cấp.
- **Đừng chèn ô tick cho cả cột** (không cần: máy chủ tự đặt ô tick cho từng dòng máy).
- Đổi ô tick có hiệu lực ở lần máy hỏi kế tiếp: thường trong 60 phút khi Revit đang mở, chậm nhất khoảng 90 phút; máy
  mất mạng thì tới khi hỏi lại được, tối đa 7 ngày. Lượt chat đang chạy được làm xong với quyền lúc bắt đầu.

## 11. Việc hằng ngày

### 11.1. Duyệt máy mới

1. Khách bấm "Gửi yêu cầu kích hoạt" trong khung chat → cậu nhận email "Có máy mới xin kích hoạt" (tên máy, user
   Windows, mã máy, đời Revit, link Sheet, và key dự phòng).
2. Mở Sheet, dòng của máy đó: Trạng thái **Chờ duyệt** → chọn **Active**. Chọn Thời hạn nếu bán theo hạn.
3. Khách bấm "Kiểm tra lại" (hoặc đợi tối đa 60 phút, hoặc mở lại Revit) là dùng được.

Khách đang dùng bản tới 26.12.10 thì có thể gửi **key** trong email để khách nhập trong khung chat. Bản sau đã ẩn nút
"Nhập key": muốn mở máy thì đổi Trạng thái (hoặc gửi mã ngoại tuyến cho máy không có mạng).

Cấp thêm "Thư mục dự án" cho máy đó: trang **Tính năng**, tick ô của máy (mục 10.5).

### 11.2. Khóa máy

Trạng thái → **Disabled**. Máy bị khóa ở lần hỏi kế tiếp (khoảng 15 phút nếu khách đang dùng, tối đa 60 phút, hoặc khi mở Revit); lượt chat đang chạy được
làm xong. Máy bị khóa vẫn Đăng xuất Claude được. Mở lại: chọn Active.

### 11.3. Gia hạn

Chọn lại ô **Thời hạn** (kể cả chọn lại đúng mốc cũ): Ngày bắt đầu thành lúc này, Hết hạn tính lại. Muốn cộng nối tiếp
hạn cũ thì sửa tay ô Ngày bắt đầu. Khách được báo trước khi hết hạn (vd hạn 30 ngày: báo lúc còn 7, 3, 1 ngày).

### 11.4. Gửi tin nhắn cho một máy

Gõ vào ô **Thông báo**. Máy hiện tin một lần ở lần hỏi kế tiếp; ô "Thông báo đã gửi lúc" cho biết lúc máy nhận. Gửi tin
mới: sửa chữ trong ô. Tin chỉ là chữ: không chèn được link bấm được, và không bao giờ được gửi cho Claude.

### 11.5. Báo bản mới

- Phát hành bản mới: cập nhật ô Bản mới nhất (tự động nếu có latest.json) → mọi máy Active thấy "Có phiên bản X".
- Bắt một máy lên (hoặc về) một bản: ghi số bản vào ô Cập nhật lên bản của máy đó.
- Bắt mọi máy phải cập nhật: ô Phiên bản tối thiểu ở Tổng quan.
- Chưa có repo phát hành công khai: khung chat chỉ báo có bản mới, **không** có nút Tải về; cậu tự gửi file cài.

### 11.6. Máy không bao giờ có mạng: mã ngoại tuyến

1. Khách đọc mã máy trong khung chat, gửi cậu.
2. Gõ mã máy vào ô **Mã máy cần mã ngoại tuyến** (trang Tổng quan), chọn Thời hạn cho máy đó nếu cần. Máy chưa có dòng
   trên trang Thiết bị thì lần chạy đầu tự thêm dòng Active, Vĩnh viễn (mã hiệu lực 30 ngày); muốn hạn ngắn hơn thì sau
   lần đó chọn Thời hạn ở dòng mới, gõ lại mã máy rồi chạy lại bước 3.
3. Menu **AIchatREVIT ▸ Tạo mã ngoại tuyến**. Cậu nhận email có key và một đoạn mã dài bắt đầu `AICR1.`.
4. Gửi khách nguyên đoạn mã; khách dán vào khung chat. Mã có hiệu lực tối đa 30 ngày (hoặc tới hết hạn, lấy mốc sớm
   hơn); hết thì làm lại.

### 11.7. Giới hạn đã cài

Email xin kích hoạt: tối đa 10 email mỗi giờ, 40 mỗi ngày, mỗi máy một email mỗi 30 phút; quá thì máy vẫn vào Sheet,
chỉ không có email (Nhật ký ghi lại). Tối đa 30 máy mới mỗi giờ. Mỗi máy nhập key tối đa 10 lần mỗi giờ (gõ sai dạng không tính); quá thì khách phải chờ
giờ sau, kể cả khi lần sau gõ đúng.

Skill `Admin` (mục 11.8): mỗi máy tối đa 20 skill (kể cả skill Ẩn), mỗi skill tối đa 40.000 ký tự, tổng các skill của một
máy tối đa 400 KB (chữ không dấu 1 byte, chữ có dấu 2–3 byte: khoảng mười skill dài nhất bằng chữ không dấu, hoặc ba
skill dài nhất toàn chữ có dấu). Quá giới hạn thì máy chủ gửi các skill gán trước, skill gán sau ghi "Không gửi: …" ở cột
Ghi chú. Ba số này là cột "Đề xuất" cậu đã duyệt 09/12/2026 (mục 6 #17–19 của `ke-hoach.md`).

### 11.8. Gán skill cho một máy

1. Trang **Skill**: thêm dòng, gõ Tên, dán Nội dung. Cột Ghi chú phải ra `OK (… KB)`; ra `LỖI: …` thì sửa theo lý do.
2. Trang **Gán skill**: thêm dòng, dán Mã máy, chọn Tên skill, Hành động **Thêm**. Ghi chú trống là được.
3. Máy nhận skill ở lần hỏi kế tiếp (khách bấm "Kiểm tra lại", đợi tối đa 60 phút, hoặc mở lại Revit). Khách thấy thẻ
   "Admin vừa thêm skill", bấm **Xem**, đọc rồi bật.
4. Sửa skill: sửa ô Nội dung; Phiên bản tự tăng; mọi máy được gán nhận bản mới ở lần hỏi kế tiếp, và khách phải xem lại
   bản mới trước khi bật lại.
5. Menu **AIchatREVIT ▸ Kiểm tra trang Skill**: kiểm lại cả hai trang (ghi lại cột Ghi chú), báo số skill dùng được và số
   dòng lỗi. Chạy sau khi dán nhiều dòng một lúc.

Khách sửa một skill `Admin` trong khung chat rồi lưu thì được một skill `You` mới của riêng khách; bản `Admin` của cậu
không đổi và tự tắt trên máy đó.

## 12. Trước khi phát hành (cậu làm hoặc cho phép rõ)

1. Tạo repo GitHub **công khai** riêng chỉ để chứa file cài (tên do cậu chọn, gắn với việc chọn tên sản phẩm).
2. Mỗi bản phát hành kèm file `latest.json` (dạng ở `giao-thuc.md` mục 9). Dán link
   `https://github.com/<tài khoản>/<repo phát hành>/releases/latest/download/latest.json` vào ô Link latest.json; máy
   chủ đọc mỗi 6 giờ.
3. Token GitHub "fine-grained" chỉ cho repo phát hành, chỉ quyền ghi nội dung, có hạn: dán vào Settings ▸ Secrets của
   repo AIchatREVIT với tên tớ đưa khi làm phần đó. Không gửi token cho ai.

## 13. Khi có sự cố

### 13.1. Máy chủ hỏng hoặc Google ngừng

Add-in không khóa khách vì máy chủ hỏng: máy Active vẫn dùng được 7 ngày kể từ lần hỏi được cuối (khung chat hiện nhắc
nhẹ), máy chưa từng Active vẫn chờ. Cậu làm:

1. Mở `?action=ping` (mục 9.1): đọc `thieu`.
2. Apps Script ▸ **Lần thực thi** (biểu tượng danh sách bên trái): xem lần chạy lỗi, chữ lỗi.
3. Chạy lại Kiểm tra máy chủ; sửa dòng LỖI.
4. Vẫn hỏng: gửi tớ chữ lỗi (không gửi khóa). Trang Nhật ký cũng ghi "Lỗi máy chủ".

Sheet bị xóa nhầm: khôi phục ở Thùng rác Drive hoặc **Tệp ▸ Nhật ký phiên bản**. Mất hẳn Sheet: tạo Sheet mới, làm lại
từ mục 3; các máy Active cũ thành Chờ duyệt, cậu duyệt lại (hoặc gửi lại key: key không đổi nếu giữ chuỗi bí mật cũ).

### 13.2. Khách xin xóa dữ liệu

1. Hỏi mã máy (khung chat có).
2. Trang Thiết bị: xóa cả dòng của máy đó (chuột phải số dòng ▸ Xóa hàng).
3. Trang Nhật ký: lọc theo mã máy (**Dữ liệu ▸ Tạo bộ lọc**), xóa các dòng có mã đó.
4. Email "Có máy mới xin kích hoạt" của máy đó trong Gmail: xóa.
5. Báo khách đã xóa. Add-in trên máy khách vẫn chạy thì lần hỏi sau máy thành "Chờ duyệt" (không thêm dòng tới khi
   khách bấm Gửi yêu cầu); muốn không bao giờ dùng nữa thì khách gỡ add-in.

Trước khi phát hành rộng, hỏi người hiểu luật về dữ liệu cá nhân (tên máy, user Windows là dữ liệu cá nhân).

### 13.3. Mất hoặc lộ khóa riêng

- **Lộ** (gửi nhầm, chụp màn hình, máy bị trộm khi còn file): coi như ai cũng giả được trả lời "Active". Làm ngay:
  tạo cặp khóa mới (mục 4, 5), dán `KHOA_RIENG_RSA` và `KHOA_CONG_KHAI` mới, chạy Kiểm tra máy chủ, sửa Secret
  `AICHAT_PUBLIC_KEY` (mục 8.1) rồi nói "phát hành" bản add-in mới; mọi máy phải cài bản mới (bản cũ sẽ không tin máy chủ nữa). Dữ liệu Sheet giữ
  nguyên.
- **Mất** (không còn bản cất, nhưng thuộc tính trong Apps Script còn): máy chủ vẫn chạy; tạo bản cất mới không được (Apps
  Script không cho xem lại an toàn). Nên làm như "lộ" vào dịp phát hành kế tiếp.
- **Mất cả thuộc tính lẫn bản cất**: làm như "lộ".

### 13.4. Mất hoặc lộ chuỗi bí mật của key

- **Lộ**: ai biết chuỗi là tự tính key cho mọi máy. Tạo chuỗi mới (mục 4.3), dán đè `BI_MAT_KEY`. Key cũ hết dùng được
  (máy đã Active vẫn Active). Không phải phát hành add-in mới.
- **Mất**: như lộ. Key đã gửi khách mà khách chưa nhập thì gửi lại key mới (menu Tạo mã ngoại tuyến cũng gửi key).

### 13.5. Có mã máy chủ mới

1. Dán lại các file thay đổi (tớ ghi file nào trong bàn giao), Lưu.
2. Chạy Kiểm tra máy chủ.
3. **Triển khai ▸ Quản lý triển khai ▸** bấm bút chì ở triển khai đang dùng ▸ *Phiên bản*: **Phiên bản mới** ▸
   **Triển khai**. Link giữ nguyên.

**Không** bấm "Triển khai mới": sẽ ra link mới, máy khách không tìm thấy máy chủ.

**[Hình 7: hộp thoại Quản lý triển khai, chỗ chọn Phiên bản mới, hình do chủ dự án chụp khi làm lần đầu]**

### 13.6. Cập nhật máy chủ đã dựng để có trang Tính năng (26/12/2026)

Làm theo thứ tự này, **máy chủ trước, add-in sau**. Add-in mới gặp máy chủ cũ coi mọi máy là chưa được cấp, nút thư mục
biến mất mà không báo gì (kể cả máy của cậu).

1. Dán đè `server/apps-script/mot-file/MayChu.js` mới vào file `MayChu` (cách mười một file: dán lại `CauHinh`, `ThuVien`,
   `Sheet`, `NhatKy`, `WebApp` và thêm file `TinhNang`). Lưu.
2. Chạy **Kiểm tra máy chủ**: có trang **Tính năng**, kèm một dòng cho mỗi máy đã có (chưa tick).
3. **Triển khai ▸ Quản lý triển khai ▸** bút chì ▸ *Phiên bản*: **Phiên bản mới** ▸ **Triển khai** (không bấm "Triển khai
   mới").
4. Mở `?action=ping`: phải thấy `"banMayChu":"1.1.0"`.
5. Tick ô "Thư mục dự án" cho các máy được dùng.
6. Sau đó mới phát bản add-in mới.

### 13.7. Cập nhật máy chủ lên 1.2.0 để hỏi key lúc cài đặt

**Làm máy chủ TRƯỚC, phát bộ cài mới SAU.** Bộ cài mới gặp máy chủ cũ thì máy mới không cài được. Máy đang dùng add-in
(kể cả 26.12.10) không bị ảnh hưởng khi cậu cập nhật máy chủ. Theo đúng thứ tự:

1. Dán đè `server/apps-script/mot-file/MayChu.js` mới vào file `MayChu` rồi lưu (mục 13.5).
2. Trong trình sửa, chạy **`kiemTraMayChu`**. Nó thêm cột **Nhập key cài lúc** ở cuối trang Thiết bị và ô **Mã máy cần
   gửi lại key cài đặt** ở trang Tổng quan. Đọc kết quả, không được có dòng `LỖI`.
3. **Triển khai ▸ Quản lý triển khai ▸** bút chì ▸ *Phiên bản*: **Phiên bản mới** ▸ **Triển khai** (không bấm "Triển khai
   mới": link sẽ đổi).
4. Mở `?action=ping`: phải thấy `"banMayChu":"1.2.0"`.
5. Tải lại trang Sheet: menu **AIchatREVIT** có thêm **Gửi lại key cài đặt**.

Máy khách **không có mạng** lúc cài: tạo mã ngoại tuyến cho mã máy đó (menu đang có) rồi gửi cả đoạn `AICR1.…`; khách
dán vào ô key của bộ cài. Mã này cũng mở máy luôn (tối đa 30 ngày).

**Sau khi có bộ cài mới, mỗi máy mới cậu có hai việc:**

1. **Gửi key cài đặt cho khách.** Khách cài lần đầu thì cậu nhận email *"Xin key cài đặt: tên máy"*. Khách liên hệ cậu và
   đọc mã máy; dò đúng mã máy trong email rồi gửi dòng **KEY CÀI ĐẶT** (dạng `CD-XXXX-XXXX-XXXX-XXXX`). Key này **chỉ cho
   cài**, chưa cho chat.
2. **Đổi Trạng thái của máy đó thành Active** (trang Thiết bị). Làm luôn cả hai một lượt thì khách mở Revit là chat được.

Không thấy email (thất lạc, hay quá hạn mức 40 email một ngày): trang **Tổng quan**, gõ mã máy vào ô **Mã máy cần gửi lại
key cài đặt**, rồi menu **AIchatREVIT ▸ Gửi lại key cài đặt**. Key gửi vào email của cậu; trạng thái máy không đổi.

Muốn một máy phải nhập key lại ở lần cài sau: xoá chữ ở ô **Nhập key cài lúc** của dòng đó (máy đã giữ sẵn dấu đã nhập
key từ lần trước có thể vẫn không bị hỏi). Muốn chặn hẳn: chọn **Disabled**.

Key cài đặt khác key kích hoạt. Email "Máy mới xin kích hoạt" vẫn có key kích hoạt dự phòng, chỉ dùng cho bản add-in còn
nút **Nhập key** (tới 26.12.10).

## 14. Danh sách kiểm sau lần dựng đầu

- [ ] Xác minh 2 bước đã bật.
- [ ] Kiểm tra máy chủ toàn ĐẠT; dấu vân tay trùng số đã ghi; nhận email thử.
- [ ] `?action=ping` có `"ready":true`.
- [ ] Kiểm tay cặp khóa in `Verified OK` (mục 9.3).
- [ ] Bản cất khóa riêng và chuỗi bí mật nằm ngoài máy, đã xóa file khóa riêng trên máy.
- [ ] Đã đặt hai Secrets `AICHAT_WEBAPP_URL`, `AICHAT_PUBLIC_KEY` (mục 8.1).
- [ ] Khi phát hành: cài bản chính thức; mục Giới thiệu trong Cài đặt ghi đúng dấu vân tay (mục 8.4).
- [ ] Thử nhanh từ khung chat (mục 9.4) đúng từng bước.
- [ ] Trang Tính năng: tick ô cho máy của cậu, khung chat hiện nút thư mục (mục 10.5).

## 15. Chỗ dễ sai

| Chỗ | Dấu hiệu | Cách sửa |
| --- | --- | --- |
| Dán cả `MayChu.js` lẫn mười một file `src/` | Lưu báo trùng tên hàm (`... has already been declared`) | Giữ một cách: xóa mười một file kia, hoặc xóa `MayChu` |
| Chép thiếu một đoạn mã | Lưu báo lỗi cú pháp ở cuối file | Xóa hết chữ trong file, chép lại bằng nút Copy raw file |
| Tên thuộc tính gõ sai (`Khoa_Rieng_RSA`, có dấu cách) | Kiểm tra máy chủ báo LỖI thiếu thuộc tính | Xóa thuộc tính sai, thêm lại đúng tên mục 5 |
| Dán khóa công khai vào `KHOA_RIENG_RSA` | Kiểm tra máy chủ báo khóa riêng không ký được | Dán lại từ bản cất khóa riêng (mục 5 bước 3) |
| Người có quyền truy cập: "Bất kỳ ai có tài khoản Google" | `?action=ping` ra trang đăng nhập Google; khung chat báo máy chủ chưa sẵn sàng | Quản lý triển khai ▸ bút chì ▸ chọn **Bất kỳ ai** ▸ Triển khai |
| Bấm "Triển khai mới" khi cập nhật mã | Link web app đổi; mọi máy báo không hỏi được máy chủ | Dùng lại link cũ: Quản lý triển khai ▸ bút chì ▸ Phiên bản mới (mục 13.5); triển khai thừa thì Lưu trữ |
| Dán link Sheet (`docs.google.com/…`) thay link web app | CI của `main` đỏ: "(BadWebAppUrl)" | Link phải là `https://script.google.com/macros/s/…/exec` |
| Xuống dòng hoặc thêm dấu nháy khi dán khóa vào Secret | CI của `main` đỏ: "single line" hoặc "(BadPublicKey)" | Mục 8.1 bước 8, dán lại nguyên một dòng |
| Đổi chữ tiêu đề cột trên trang Thiết bị | Máy chủ không tìm thấy cột, Nhật ký ghi lỗi | Đổi lại đúng chữ mục 10.1, hoặc chạy `dungSheet` để thêm cột thiếu |
| Đồng hồ máy khách sai nhiều | Khung chat báo "đồng hồ máy đang chậm" | Khách chỉnh giờ Windows tự động theo mạng, rồi bấm Kiểm tra lại |
| Chạy `rm khoa-rieng.pem` trước khi có bản cất | Không còn khóa riêng ngoài Apps Script | Mục 13.3 ("Mất") |
| Cập nhật mã máy chủ nhưng chưa chạy lại Kiểm tra máy chủ | Không thấy trang Skill, Gán skill | Chạy **Kiểm tra máy chủ** một lần (tự dựng hai trang) |
| Dòng `name:` khác cột Tên, thiếu `description:`, quên dòng `---` | Ghi chú trang Skill ghi `LỖI: …`; máy không nhận skill | Sửa đúng mẫu ở mục 10.4 |
| Gõ tên skill có dấu, chữ hoa, dấu cách (`Nhà phố`) | Ghi chú ghi `LỖI: Tên chỉ được…` | Dùng `nha-pho` (chữ thường không dấu, gạch nối) |
| Gõ Hành động khác Thêm / Ẩn / Xóa | Ghi chú trang Gán skill ghi `LỖI: Hành động…` | Chọn từ danh sách |
| Khách không thấy skill dù đã gán | Máy chưa Active, hoặc Ghi chú ghi "Không gửi: …" | Duyệt máy; bớt skill hoặc rút gọn nội dung (mục 11.7) |

## 16. Không bao giờ làm

- Không gửi khóa riêng (`KHOA_RIENG_RSA`, file `khoa-rieng.pem`) hay chuỗi bí mật (`BI_MAT_KEY`) cho bất kỳ ai, kể cả
  tớ và luồng chính; không dán vào chat, email, Sheet, repo, ảnh chụp màn hình.
- Không commit khóa riêng, chuỗi bí mật hay file `.pem` vào repo nào.
- Không chia sẻ Sheet (có tên máy, tên người dùng Windows của khách) và không chia sẻ dự án Apps Script.
- Không đổi "Thực thi dưới dạng" sang người khác, không đổi "Người có quyền truy cập" sang loại cần đăng nhập.
- Không bấm "Triển khai mới" khi chỉ cập nhật mã (mục 13.5): link đổi, máy khách mất máy chủ.
- Không xóa thuộc tính `ID_BANG_TINH`, không sửa chữ tiêu đề cột.
- Không dán khóa, key, mật khẩu, email hay link tải vào ô Nội dung của trang Skill: khách đọc được và Claude đọc được
  (khi khách bật).
- Không dán link web app, mã máy chủ hay khóa công khai vào file cấu hình cạnh add-in trên máy khách: add-in chỉ tin giá
  trị build sẵn.
- Không tắt xác minh 2 bước của tài khoản Google này.
- Không mở file khóa riêng bằng `cat`, Quick Look hay trình soạn thảo trên máy dùng chung.
