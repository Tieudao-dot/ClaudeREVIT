# Dựng máy chủ quản lý AIchatREVIT: làm từng bước

*Viết 27/12/2026. Làm lần lượt từ bước 1 đến bước 10, khoảng 45 phút. Giải thích dài hơn nằm ở
`huong-dan-chu-du-an.md`. Chưa ai chạy trên Google thật: tên nút có thể hơi khác (trong ngoặc là tên tiếng Anh).*

**Chuẩn bị:** một tài khoản Google dành riêng cho add-in, một máy Mac, một chỗ cất bí mật (trình quản lý mật khẩu hoặc USB).

## Bước 1. Bật xác minh 2 bước

1. Mở [trang Xác minh 2 bước](https://myaccount.google.com/signinoptions/two-step-verification), đăng nhập tài khoản dùng cho add-in.
2. Bấm **Bật** (Turn on) và làm theo hướng dẫn trên màn hình.

**Xong khi:** trang ghi xác minh 2 bước đang bật.

## Bước 2. Tạo Sheet

1. Mở [sheets.new](https://sheets.new) (tự tạo một bảng tính trống). Kiểm ảnh đại diện góc trên phải đúng tài khoản ở bước 1.
2. Bấm chữ tên bảng tính ở góc trên trái, gõ `AIchatREVIT — Quản lý thiết bị`, Enter.
3. Không bấm Chia sẻ cho ai.

## Bước 3. Mở Apps Script

1. Trong Sheet vừa tạo, bấm menu **Tiện ích mở rộng** (Extensions) ▸ **Apps Script**. Một tab mới mở ra.
2. Bấm chữ **Dự án không có tiêu đề** (Untitled project), gõ `AIchatREVIT máy chủ`, Enter.

Sau này mở lại: [danh sách dự án Apps Script](https://script.google.com/home).

## Bước 4. Dán mã

1. Ở cột trái, cạnh file `Mã.gs` (Code.gs), bấm dấu ba chấm ▸ **Đổi tên** (Rename), gõ `MayChu`, Enter.
2. Bấm vào khung mã, nhấn **Cmd+A** rồi **Delete** cho trống.
3. Mở [file MayChu.js trên GitHub](https://github.com/Tieudao-dot/ClaudeREVIT/blob/rvt/key-cai-dat/server/apps-script/mot-file/MayChu.js).
4. Bấm biểu tượng **hai tờ giấy chồng nhau** (Copy raw file) ở góc trên phải khung mã.
5. Quay lại Apps Script, bấm vào khung mã, **Cmd+V**, rồi **Cmd+S** để lưu.

**Xong khi:** dòng 1 là `/**`, gần đó có chữ `BẢN GỘP MỘT FILE`, file dài khoảng 3.450 dòng, không có dòng báo lỗi đỏ.

## Bước 5. Dán file cấu hình

1. Bấm **bánh răng** ở cột trái (Cài đặt dự án / Project Settings).
2. Tích **Hiển thị tệp kê khai "appsscript.json" trong trình chỉnh sửa** (Show "appsscript.json" manifest file in editor).
3. Bấm biểu tượng `< >` (Trình chỉnh sửa / Editor), mở file `appsscript.json`.
4. Cmd+A, dán đè đoạn dưới đây, Cmd+S.

```json
{
  "timeZone": "Asia/Ho_Chi_Minh",
  "dependencies": {},
  "exceptionLogging": "STACKDRIVER",
  "runtimeVersion": "V8",
  "webapp": {
    "executeAs": "USER_DEPLOYING",
    "access": "ANYONE_ANONYMOUS"
  }
}
```

## Bước 6. Tạo khoá và đặt vào Apps Script

Khoá giúp add-in biết câu trả lời đúng là từ máy chủ của cậu. **Không gửi khoá riêng và chuỗi bí mật cho ai, kể cả tớ.**

Mở **Terminal** trên Mac (nhấn Cmd+Space, gõ `Terminal`, Enter). Mỗi khối lệnh: chép, dán vào Terminal, Enter.

Ở Apps Script, mở **bánh răng** ▸ kéo xuống **Thuộc tính tập lệnh** (Script Properties) ▸ **Thêm thuộc tính** (Add script property).

### 6a. Chuỗi bí mật `BI_MAT_KEY`

```bash
openssl rand -base64 48 | tr -d '\n' | pbcopy
```

Màn hình không hiện gì là đúng: chuỗi đã nằm trong bộ nhớ dán. Ngay lập tức:

1. Ở Apps Script, ô **Thuộc tính** gõ `BI_MAT_KEY`, ô **Giá trị** nhấn Cmd+V, bấm **Lưu thuộc tính tập lệnh**.
2. Mở chỗ cất bí mật, Cmd+V, lưu một bản.

### 6b. Khoá riêng `KHOA_RIENG_RSA`

```bash
mkdir -p ~/khoa-aichatrevit && cd ~/khoa-aichatrevit
openssl genrsa -out khoa-rsa.pem 2048
openssl pkcs8 -topk8 -nocrypt -in khoa-rsa.pem -out khoa-rieng.pem
rm khoa-rsa.pem
pbcopy < khoa-rieng.pem
```

1. Thêm thuộc tính `KHOA_RIENG_RSA`, Cmd+V vào ô giá trị, Lưu.
2. Cmd+V vào chỗ cất bí mật, lưu một bản (phải có dòng `BEGIN PRIVATE KEY` và dòng `END PRIVATE KEY`).

### 6c. Khoá công khai `KHOA_CONG_KHAI` (không bí mật)

```bash
cd ~/khoa-aichatrevit
openssl rsa -in khoa-rieng.pem -pubout -out khoa-cong-khai.pem
M=$(openssl rsa -in khoa-rieng.pem -noout -modulus | cut -d= -f2 | tr -d '\n' | perl -pe 's/([0-9A-Fa-f]{2})/chr(hex($1))/ge' | base64 | tr -d '\n')
echo "{\"Modulus\":\"$M\",\"Exponent\":\"AQAB\"}" > khoa-cong-khai.json
openssl rsa -in khoa-rieng.pem -noout -modulus | cut -d= -f2 | tr -d '\n' | perl -pe 's/([0-9A-Fa-f]{2})/chr(hex($1))/ge' | shasum -a 256 | cut -c1-16 | tr 'a-f' 'A-F' | sed 's/..../&-/g; s/-$//'
pbcopy < khoa-cong-khai.json
```

1. Dòng in ra dạng `XXXX-XXXX-XXXX-XXXX` là **dấu vân tay**: ghi lại.
2. Thêm thuộc tính `KHOA_CONG_KHAI`, Cmd+V, Lưu.

### 6d. Dọn

Chỉ chạy sau khi đã cất bản sao khoá riêng ở 6b:

```bash
rm ~/khoa-aichatrevit/khoa-rieng.pem
echo -n "" | pbcopy
```

**Xong khi:** Thuộc tính tập lệnh có đúng ba dòng `BI_MAT_KEY`, `KHOA_RIENG_RSA`, `KHOA_CONG_KHAI`.

## Bước 7. Chạy kiểm tra máy chủ

1. Về **Trình chỉnh sửa** (`< >`), mở file `MayChu`.
2. Trên thanh trên, ở ô chọn hàm chọn **kiemTraMayChu**, bấm **Chạy** (Run).
3. Google hỏi quyền: **Xem xét quyền** (Review permissions) ▸ chọn tài khoản ▸ **Nâng cao** (Advanced) ▸
   **Đi tới AIchatREVIT máy chủ (không an toàn)** ▸ **Cho phép** (Allow). Cảnh báo này hiện vì script do chính cậu tạo, chưa qua Google xét duyệt.
4. Đọc **Nhật ký thực thi** ở dưới: dòng `LỖI` thì sửa theo chữ trong dòng rồi chạy lại; `CHÚ Ý` không chặn.

**Xong khi:** không còn dòng `LỖI`, dấu vân tay trùng số ghi ở 6c, hộp thư nhận "Email thử", Sheet (tải lại trang) có menu
**AIchatREVIT** và các trang Thiết bị, Tính năng, Skill, Gán skill, Nhật ký, Phiên bản, Tổng quan.

## Bước 8. Triển khai thành web app

1. Ở Apps Script, góc trên phải: **Triển khai** (Deploy) ▸ **Triển khai mới** (New deployment).
2. Bấm **bánh răng** cạnh "Chọn loại" ▸ **Ứng dụng web** (Web app).
3. Mô tả: `bản 1`. **Thực thi dưới dạng** (Execute as): **Tôi**. **Người có quyền truy cập** (Who has access): **Bất kỳ ai** (Anyone).
4. Bấm **Triển khai**, chép **URL ứng dụng web** (kết thúc bằng `/exec`) và cất lại.

Sau này cập nhật mã thì **không** bấm "Triển khai mới" nữa (link sẽ đổi): **Triển khai ▸ Quản lý triển khai ▸ bút chì ▸ Phiên bản mới ▸ Triển khai**.

## Bước 9. Thử máy chủ

1. Dán URL ứng dụng web vào thanh địa chỉ trình duyệt, thêm `?action=ping` vào cuối, Enter.

**Xong khi:** thấy `"ready":true` và `"thieu":[]`. Nếu ra trang đăng nhập Google: làm lại bước 8, chọn **Bất kỳ ai**.

## Bước 10. Đặt hai Secrets trên GitHub

1. Mở [trang tạo Secret mới](https://github.com/Tieudao-dot/ClaudeREVIT/settings/secrets/actions/new), đăng nhập `Tieudao-dot`.
2. **Name:** `AICHAT_WEBAPP_URL`. **Secret:** URL ở bước 8. Bấm **Add secret**.
3. Mở lại trang đó. **Name:** `AICHAT_PUBLIC_KEY`. **Secret:** nguyên một dòng `{"Modulus":"…","Exponent":"AQAB"}`
   (lấy lại bằng lệnh `pbcopy < ~/khoa-aichatrevit/khoa-cong-khai.json`). Bấm **Add secret**.
4. Kiểm ở [danh sách Secrets](https://github.com/Tieudao-dot/ClaudeREVIT/settings/secrets/actions): có đúng hai tên đó.

Không bao giờ dán khoá riêng hay `BI_MAT_KEY` vào GitHub.

## Dùng hằng ngày (sau khi có bản chính thức)

Máy chủ dựng xong nhưng **chưa có máy nào hỏi nó**: bản thử không nối máy chủ. Máy khách chỉ hiện trên Sheet sau khi cậu nói
"phát hành", cài bản chính thức và bấm **Gửi yêu cầu kích hoạt** trong khung chat.

| Cậu muốn | Làm ở Sheet |
| --- | --- |
| Gửi key cho máy sắp cài (bộ cài mới) | Email **Xin key cài đặt**: dò mã máy khách đọc, gửi dòng **KEY CÀI ĐẶT** |
| Gửi lại key cài đặt | Trang **Tổng quan**, gõ mã máy vào ô **Mã máy cần gửi lại key cài đặt**, menu **AIchatREVIT ▸ Gửi lại key cài đặt** |
| Duyệt máy | Trang **Thiết bị**, ô **Trạng thái** chọn **Active** |
| Khoá máy | Cùng ô đó, chọn **Disabled** |
| Đặt hạn dùng | Ô **Thời hạn**: 7 / 30 / 90 / 365 ngày hoặc Vĩnh viễn |
| Cho dùng Thư mục dự án và lệnh vẽ shop | Trang **Tính năng**, tick ô **Thư mục dự án** (mặc định tắt) |
| Nhắn riêng một máy | Trang **Thiết bị**, ô **Thông báo** |
| Báo bản mới | Trang **Tổng quan**, ô **Bản mới nhất**, gõ dạng `26.12.10` |

Thay đổi tới máy khách trong khoảng 60 đến 90 phút.

Mỗi máy mới cài bản có hỏi key thì làm hai việc: **gửi key cài đặt**, rồi **đổi Trạng thái thành Active**. Key cài đặt chỉ
cho cài, chưa cho chat.

## Đã dựng máy chủ từ trước: cập nhật lên 1.2.0

Làm **trước** khi phát bộ cài mới. Máy đang dùng add-in không bị ảnh hưởng.

1. Làm lại **bước 4** (dán đè mã mới vào file `MayChu`, lưu).
2. Làm lại **bước 7** (chạy **kiemTraMayChu**): Sheet có thêm cột **Nhập key cài lúc** và menu **Gửi lại key cài đặt**.
3. **Triển khai ▸ Quản lý triển khai ▸ bút chì ▸ Phiên bản mới ▸ Triển khai** (không bấm "Triển khai mới").
4. Làm lại **bước 9**: phải thấy `"banMayChu":"1.2.0"`.

Khoá và hai Secrets trên GitHub giữ nguyên.

## Kẹt thì sao

| Thấy | Làm |
| --- | --- |
| Lưu mã báo `already been declared` | Đang dán trùng: chỉ giữ một file `MayChu` |
| Kiểm tra máy chủ báo thiếu thuộc tính | Sai tên thuộc tính ở bước 6: xoá, thêm lại đúng chữ |
| Báo khoá riêng không ký được | Dán lại `KHOA_RIENG_RSA` từ bản cất; vẫn lỗi thì báo tớ |
| Không thấy menu Tiện ích mở rộng | Đang mở Sheet bằng tài khoản Google khác |

Kẹt chỗ khác: chụp màn hình gửi tớ, che khoá trước khi chụp.
