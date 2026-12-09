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

Tóm tắt các bước: bật xác minh 2 bước → tạo Sheet → dán mã → tạo cặp khóa và chuỗi bí mật trên Mac → dán vào Thuộc tính
tập lệnh → chạy Kiểm tra máy chủ → triển khai web app → thử → gửi tớ link web app và khóa công khai.

## 1. Bật xác minh 2 bước cho tài khoản Google

Tài khoản này là chìa khóa của cả hệ thống: ai vào được tài khoản là mở khóa được mọi máy. Vào
**Tài khoản Google ▸ Bảo mật ▸ Xác minh 2 bước** và bật.

## 2. Tạo Sheet

1. Mở Google Drive, **Mới ▸ Google Trang tính ▸ Bảng tính trống**.
2. Đặt tên `AIchatREVIT — Quản lý thiết bị` (nếu quên, máy chủ tự đổi tên khi chạy Kiểm tra máy chủ).
3. Không chia sẻ Sheet cho ai. Sheet có tên máy, tên người dùng Windows của khách.

**[Hình 1: Sheet trống vừa tạo, hình do chủ dự án chụp khi làm lần đầu]**

## 3. Dán mã Apps Script

1. Trong Sheet: **Tiện ích mở rộng ▸ Apps Script**. Một tab mới mở trình sửa mã.
2. Đặt tên dự án (chữ "Dự án không có tiêu đề" ở góc trên trái) là `AIchatREVIT máy chủ`.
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

5. File cấu hình: bấm **Cài đặt dự án** (bánh răng bên trái), tích **Hiển thị tệp kê khai "appsscript.json" trong trình
   chỉnh sửa**. Quay lại **Trình chỉnh sửa** (dấu `< >`), mở `appsscript.json`, thay toàn bộ bằng chữ của
   `server/apps-script/src/appsscript.json`.
6. Bấm **Lưu** (biểu tượng đĩa, hoặc Cmd+S). Không có dòng đỏ báo lỗi là được.

Chỉ dán thư mục `src/`. Thư mục `server/apps-script/test/` là test của tớ, không dán.

**[Hình 2: trình sửa Apps Script có đủ 9 file và appsscript.json, hình do chủ dự án chụp khi làm lần đầu]**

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

1. Trong trình sửa, mở file `ChayTay`. Trên thanh trên cùng, chọn hàm **`kiemTraMayChu`**, bấm **Chạy**.
2. Lần đầu Google hỏi quyền: **Xem xét quyền ▸** chọn tài khoản. Thấy "Google chưa xác minh ứng dụng này" thì bấm
   **Nâng cao ▸ Đi tới AIchatREVIT máy chủ (không an toàn)**: đây là script của chính cậu nên bình thường. Bấm **Cho
   phép**. Script xin quyền: sửa Sheet này, gửi email từ tài khoản cậu, đọc link bên ngoài (latest.json), chạy theo
   hẹn giờ.
3. Xem **Nhật ký thực thi** ở dưới (hoặc hộp thoại trong Sheet). Mỗi dòng mở đầu:
   - `ĐẠT`: tốt;
   - `LỖI`: phải sửa theo chữ trong dòng, rồi chạy lại;
   - `CHÚ Ý`: không chặn, đọc để biết (vd chưa có link latest.json là bình thường lúc đầu).
4. Kiểm: dòng "Dấu vân tay khóa công khai" trùng số cậu ghi ở mục 4.2; có dòng ĐẠT "Khóa riêng và khóa công khai cùng
   một cặp" (nếu là CHÚ Ý thì kiểm tay ở mục 9.3); hộp thư nhận email "Email thử".
5. Quay lại tab Sheet, tải lại trang: có menu **AIchatREVIT** và bốn trang Thiết bị, Nhật ký, Phiên bản, Tổng quan.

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

## 8. Gửi tớ

Gửi tớ (qua luồng chính) ba thứ, đều không bí mật:

1. URL ứng dụng web (đuôi `/exec`);
2. dòng `{"Modulus":"…","Exponent":"AQAB"}`;
3. dấu vân tay `XXXX-XXXX-XXXX-XXXX`.

Tớ viết chúng vào add-in (phần B). Chưa có ba thứ này, add-in báo "chưa nối máy chủ quản lý" và không khóa ai.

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
| Bản mới nhất | máy chủ tự điền từ latest.json; chưa có link thì cậu tự gõ khi phát hành bản mới |
| Link latest.json | để trống tới khi có repo phát hành công khai (mục 12) |
| Mã máy cần mã ngoại tuyến | gõ mã máy rồi chạy menu Tạo mã ngoại tuyến (mục 11.6) |

### 10.3. Trang Nhật ký, Phiên bản

- **Nhật ký**: mỗi việc một dòng (máy xin, cậu đổi Trạng thái / Thời hạn / Thông báo, máy nhập key, gỡ cài đặt, lỗi
  máy chủ). Giữ 5.000 dòng gần nhất. Không cần sửa trang này.
- **Phiên bản**: máy chủ ghi mỗi bản mới đọc được từ latest.json; cậu tự thêm dòng được. Danh sách ở cột A là gợi ý
  cho ô Cập nhật lên bản.

## 11. Việc hằng ngày

### 11.1. Duyệt máy mới

1. Khách bấm "Gửi yêu cầu kích hoạt" trong khung chat → cậu nhận email "Có máy mới xin kích hoạt" (tên máy, user
   Windows, mã máy, đời Revit, link Sheet, và key dự phòng).
2. Mở Sheet, dòng của máy đó: Trạng thái **Chờ duyệt** → chọn **Active**. Chọn Thời hạn nếu bán theo hạn.
3. Khách bấm "Kiểm tra lại" (hoặc đợi tối đa 60 phút, hoặc mở lại Revit) là dùng được.

Không muốn đợi? Gửi khách **key** trong email; khách nhập key là Active ngay, không cần cậu mở Sheet.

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
  tạo cặp khóa mới (mục 4, 5), dán `KHOA_RIENG_RSA` và `KHOA_CONG_KHAI` mới, chạy Kiểm tra máy chủ, gửi tớ khóa công
  khai mới. Tớ phát hành bản add-in mới; mọi máy phải cài bản mới (bản cũ sẽ không tin máy chủ nữa). Dữ liệu Sheet giữ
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

## 14. Danh sách kiểm sau lần dựng đầu

- [ ] Xác minh 2 bước đã bật.
- [ ] Kiểm tra máy chủ toàn ĐẠT; dấu vân tay trùng số đã ghi; nhận email thử.
- [ ] `?action=ping` có `"ready":true`.
- [ ] Kiểm tay cặp khóa in `Verified OK` (mục 9.3).
- [ ] Bản cất khóa riêng và chuỗi bí mật nằm ngoài máy, đã xóa file khóa riêng trên máy.
- [ ] Đã gửi tớ: link web app, dòng khóa công khai, dấu vân tay.
