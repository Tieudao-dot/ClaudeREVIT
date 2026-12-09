# Bàn giao — test máy chủ quản lý thiết bị (phần A, E mức 1)

Trạng thái: xong

Agent con test của luồng `qltb-may-chu`, mở 09/12/2026; chưa viết phần nào của bước triển khai. Nhánh
`rvt/qltb-may-chu-test`, xuất phát `48e7f19` (tip của `origin/rvt/qltb-may-chu`).

## Tiến độ

| Mốc | Trạng thái |
| --- | --- |
| Đọc quy tắc, bàn giao bước trước, `giao-thuc.md`, `spec.md`, `ke-hoach.md` (A, E, mục 4–7), hướng dẫn, mã, test | Xong |
| Chạy test gốc | Xong: Node 99/99 |
| Rà mã máy chủ, đối chiếu 24 con số | Xong: 6 lỗi mã, 4 chỗ tài liệu (bảng dưới) |
| Kiểm độc lập ví dụ số và file mẫu: Python (RSA tính tay) và C# (`netstandard2.0`, chạy trên .NET 10) | Xong: đạt hết |
| Chạy thử lệnh OpenSSL của hướng dẫn trong thư mục tạm ngoài repo, xóa ngay | Xong: đạt |
| Kiểm bí mật (repo, hai commit mã của bước triển khai, file mẫu) | Xong: không có bí mật |
| Sửa lỗi, thêm `thu-lach.test.js` (17 ca) và 2 ca bảng thông báo phiên bản | Xong (`3de0700`) |
| Sửa `giao-thuc.md`, `huong-dan-chu-du-an.md`, README máy chủ, dòng tiến độ ở `docs/tong-quan.md` | Xong |
| Chạy lại đủ test sau lần sửa cuối | Xong: Node 118/118, `dotnet test` 428/428 |
| Đẩy nhánh, đọc CI | Xem mục CI |

Bị ngắt thì: đọc bảng trên và `git log` nhánh này, làm tiếp mốc dở.

## Commit

| Commit | Nội dung |
| --- | --- |
| `3de0700` | Sửa 6 lỗi mã máy chủ; thêm `server/apps-script/test/thu-lach.test.js`; 2 ca ở `thong-bao-phien-ban.test.js`; đổi email giả trong `thu-vien.test.js` |
| `56d0124` | Tài liệu: `giao-thuc.md`, `huong-dan-chu-du-an.md`, `server/apps-script/README.md`, `docs/tong-quan.md`, bàn giao này |

Không sửa `src/`, `installer/`, `.github/workflows/`, `tests/`, `docs/ban-giao/chuoi-cloud.md`, `CLAUDE.md`, bàn giao
`qltb-may-chu.md` (không thấy chỗ nào ghi sai sự thật).

## Lỗi tìm được

| # | Mức | Lỗi | Xử lý |
| --- | --- | --- | --- |
| 1 | Trung bình | `chonThongBaoPhienBan`: máy dưới Phiên bản tối thiểu, ô Cập nhật lên bản (hay Bản mới nhất) gõ sai dạng như "bản mới" → máy chủ gửi `capNhat.ban = "bản mới"` (so sánh trả `null`, mà `null >= 0` là `true` trong JavaScript). Add-in sẽ ghép link tải từ chữ đó | Sửa `3de0700`: so rõ với 0 và 1; 2 ca mới ở bảng thông báo phiên bản |
| 2 | Trung bình | Gửi email xin kích hoạt lỗi (MailApp ném lỗi khi hết hạn mức hay lỗi tạm của Google) → cả lượt `xinKichHoat` thành `LOI_MAY_CHU` dù dòng đã thêm; khách thấy "máy chủ chưa sẵn sàng" | Sửa `3de0700`: bắt lỗi, trả `ok` với `daGuiEmail: false`, Nhật ký ghi "Không gửi được email xin kích hoạt" |
| 3 | Thấp | `daGo` lúc khóa bận: dấu chống trùng 10 phút ghi trước khi lấy khóa, nên lần báo lại ngay sau đó bị bỏ qua và việc gỡ không được ghi | Sửa `3de0700`: khóa bận thì xóa dấu chống trùng |
| 4 | Thấp | `taoMaNgoaiTuyen`: máy Chờ duyệt đã hết hạn bị đổi sang Active rồi mới bị từ chối (từ chối mà vẫn đổi Trạng thái) | Sửa `3de0700`: kiểm hết hạn trước khi đổi |
| 5 | Thấp | `kiemYeuCau` nhận `v` là `[1]`, `["1"]` (vì `String([1])` là `"1"`) | Sửa `3de0700`: chỉ nhận số `1` hoặc chuỗi `"1"` |
| 6 | Thấp | Nửa cặp UTF-16 lẻ (`"\ud800"` hợp lệ trong JSON) và U+2028 / U+2029 (xuống dòng Unicode) lọt vào ô Sheet, Nhật ký, email | Sửa `3de0700`: bỏ khi làm sạch chuỗi |
| 7 | Trung bình (cho phần B) | `giao-thuc.md`: mục 5.3 nói phong bì `NONCE_SAI` "không nhận được qua bước 4.1; chỉ ghi nhật ký" (tự mâu thuẫn); không nói gì về các lỗi khác cũng mang `maMay` / `nonce` `null` (`YEU_CAU_HONG`, `VIEC_LA`, `MA_MAY_SAI`, `QUA_DAI`); không nói cách đọc lại phong bì đã lưu (làm đúng chữ mục 4.1 thì add-in sẽ bỏ phong bì đã lưu vì nonce cũ); mục 8 không nói khi chưa có trạng thái đã lưu | Sửa ở commit tài liệu: đoạn cuối mục 4.1, mục mới 4.1a, mục 8 bước 4, mục 7 (chữ toàn khổ, lỗi định dạng không tính lượt), `v` ở 2.1, `daGuiEmail`, độ dài tin nhắn |
| 8 | Thấp | `huong-dan-chu-du-an.md`: mục 4.3 trỏ "mục 5.2 rồi mục 5.4" (không có); mục 11.6 không nói máy chưa có dòng thì chưa chọn được Thời hạn trước khi tạo mã; mục 9.3 không báo `python3` trên Mac có thể đòi cài công cụ; mục 11.7 ghi "nhập key sai tối đa 10 lần" trong khi máy chủ đếm cả lần gõ đúng | Sửa ở commit tài liệu |
| 9 | Thấp | `thu-vien.test.js` dùng một địa chỉ email giả có tên miền `.vn` thật | Đổi sang tên miền `example.invalid` (`3de0700`) |
| 10 | Ghi chú | `chuKyDocBanGio` chỉ được 1, 2, 4, 6, 8, 12 (giới hạn `everyHours` của Apps Script); đổi số khác thì cài bộ hẹn giờ lỗi | Thêm chú thích trong `CauHinh.js` (`3de0700`) |

Để lại (có lý do):

- **Ô Thời hạn có danh sách chọn chặt** (`setAllowInvalid(false)` ở `dungSheet`), nên chủ dự án không gõ được "15 ngày";
  phần mã đọc thời hạn gõ tay và số chờ duyệt `baoTruocHanMacDinh` của bước trước gần như không bao giờ dùng tới. An
  toàn; muốn cho gõ tay thì đổi `false` thành `true` ở dòng danh sách chọn Thời hạn.
- **Đếm email trong ngày đọc 1.000 dòng Nhật ký cuối**: khi bị gọi dồn (30 máy mới mỗi giờ, khoảng 1.400 dòng một ngày)
  số email một ngày có thể vượt 40 một ít. Vẫn bị chặn bởi 10 email mỗi giờ, hạn mức của Google và phần chừa 10 lượt.
  Rủi ro thấp, không sửa.
- **Ai biết mã máy cũng hỏi được trạng thái và tin nhắn của máy đó, và ghi đè Tên máy / User Windows của máy đó**: theo
  thiết kế (mã máy không bí mật, máy tự khai; `spec.md` mục 10, 11.2). Không đổi được trạng thái. Hướng dẫn chủ dự án
  không viết điều bí mật vào ô Thông báo là việc nên thêm khi viết hướng dẫn cho khách.
- **`khiSuaO` vẫn chạy khi không lấy được khóa** (để không mất việc chủ dự án vừa sửa): chấp nhận.
- Tớ thử thêm một chỗ sửa "phòng thủ" ở `dungPhanMay` (Ngày bắt đầu trống khi khóa bận) rồi bỏ: không với tới được, vì
  `tinhChoMay_` luôn gộp việc ghi (có Ngày bắt đầu) trước khi dựng phần `may`. Ca đầu-cuối vẫn giữ trong `thu-lach.test.js`.

## Ca thử lách đã thêm (`server/apps-script/test/thu-lach.test.js`)

Phía "add-in" trong file làm đủ mục 4.1, 4.1a, 8 của `giao-thuc.md` (kiểm dạng, chữ ký, UTF-8 chặt, mã máy, nonce,
loai), viết độc lập bằng `node:crypto`.

1. Chữ ký: không chữ ký, chữ ký rỗng, `v` khác 1, đổi một ký tự base64 của nội dung ở 4 vị trí, sửa một byte chữ ký ở 3
   vị trí, thêm byte, nội dung viết base64 kiểu link hay có khoảng trắng, kẻ giả tự ký nội dung "active" bằng khóa khác,
   lỗi không ký giả mang "active".
2. Mã máy và phát lại: chép trả lời của máy khác; phát lại phong bì Active cũ sau khi bị Disabled; phong bì của việc khác
   cùng nonce; mã máy chữ thường.
3. Giờ: khách gửi `lucMayChu`, `trangThai`, `hetHan`, `duocDung`, `may` lên thì bị bỏ; hạn tính theo đồng hồ máy chủ;
   một giây trước hạn còn dùng, đúng lúc hết hạn là hết.
4. Khóa bận và Ngày bắt đầu còn trống: vẫn trả hạn tính từ lúc này.
5. Key: key sai một chữ, key của máy khác, chữ `0 O 1 I`, thiếu / thừa chữ, chữ toàn khổ, kiểu số / null / mảng / đối
   tượng, quá 64 ký tự, có `=`, gạch chéo → sai dạng; 6 biến thể gõ của key đúng (chữ thường, không gạch, khoảng trắng,
   dấu chấm, gạch dưới, " - ") đều nhận và không mở máy khác; Sheet không chứa key.
6. Dò key: 20 lần sai dạng không tính lượt; 10 lần sai thì lần 11–15 và cả key đúng bị `QUA_GIOI_HAN`; máy khác không bị
   ảnh hưởng; giờ sau dùng lại được.
7. Gọi dồn dập: một máy xin 50 lần = một dòng, một email; 30 máy mới trong giờ, máy thứ 31 bị từ chối (thẻ không ghi
   "Đã gửi yêu cầu"); tối đa 10 email mỗi giờ; báo gỡ 90 lần (POST, GET, máy lạ) = một dòng Nhật ký, không thêm dòng, không
   đổi trạng thái; báo gỡ lúc khóa bận rồi báo lại; gửi email lỗi.
8. Chống công thức ở mọi trường chữ: `=HYPERLINK`, `+`, `-`, `@`, tab / xuống dòng / CRLF / khoảng trắng đứng trước `=`,
   ký tự đảo chiều, BOM, U+2028, nửa cặp UTF-16, ký tự điều khiển, chữ tổ hợp dấu (NFC), biểu tượng cảm xúc 150 cái cắt
   còn 100 → không ô nào thành công thức, tiêu đề email một dòng; chuỗi 3.000 ký tự cắt còn 100 / 32; thân trên 8.192
   ký tự bị `QUA_DAI`, không thêm dòng.
9. Yêu cầu hỏng: 11 kiểu thân không phải đối tượng JSON; 10 giá trị `v` sai; 9 giá trị `viec` sai (kể cả `__proto__`,
   `constructor`, `toString`); 11 mã máy sai; 9 nonce sai; trường lạ, `__proto__` / `constructor` trong JSON, trường đúng
   tên mà sai kiểu → bỏ qua, không vào Sheet, không làm bẩn `Object.prototype`.
10. Người lạ: hỏi trạng thái, báo gỡ, key sai, GET các việc khác `ping` / `daGo` → không thêm dòng, không Nhật ký; máy
    Active / Disabled không bị kéo về Chờ duyệt; Disabled xin lại không có email.
11. Disabled thắng key kể cả khi có thêm một dòng Active cùng mã; máy hết hạn nhập key 3 lần không đổi hạn.
12. Mã ngoại tuyến: dán có ngắt dòng CRLF; mã của máy khác; đúng lúc hết hiệu lực; mã không mới hơn trạng thái đã lưu;
    tiền tố sai; thừa phần; sửa một ký tự; trả lời trực tuyến đóng thành mã; mã ngoại tuyến dùng làm trả lời trực tuyến;
    máy hết hạn thì không tạo mã và không đổi Trạng thái.
13. Không lộ: chuỗi bí mật, key đúng (có và không gạch), email và link Sheet của chủ dự án, chữ `PRIVATE KEY`, một dòng
    của khóa riêng thử, thông điệp lỗi bên trong không có trong bất kỳ trả lời nào (trạng thái, xin, key sai, sai dạng,
    quá lượt, gỡ, yêu cầu hỏng, ping, khóa bận, lỗi bất ngờ, thiếu chuỗi bí mật, thiếu khóa riêng).

## Kiểm giao thức cho phía C#

- **Python độc lập** (chỉ thư viện chuẩn, RSA kiểm bằng `pow`, không dùng mã của repo): ví dụ mã máy (3 cách viết
  MachineGuid), HMAC và key, dấu vân tay, Modulus 256 byte không có byte 0 đầu, 6 phong bì mẫu (chữ ký 344 ký tự, chữ ký
  đúng, nội dung giải khớp, mã tin nhắn), 3 phong bì phải từ chối, mã ngoại tuyến (907 ký tự), lỗi không ký: đạt hết.
- **C#** (thư mục tạm ngoài repo, đã bỏ): mã mẫu mục 4.1 và mục 6 chép nguyên văn vào thư viện `netstandard2.0`
  (C# 7.3), phần key mục 7 viết theo chữ (`HMACSHA256`), chương trình chạy `net10.0` trên Linux đọc
  `phong-bi-mau.json`: 29/29 đạt (mã máy hai cách viết, HMAC, key, dấu vân tay, 6 chữ ký, 6 nội dung giải bằng
  `UTF8Encoding(false, true)`, 6 giờ đọc bằng `DateTime.ParseExact` ra UTC, 3 phong bì phải từ chối, chữ ký sửa một byte,
  chữ ký không phải base64, mã ngoại tuyến). `RSA.Create()` trên .NET 10 trả `RSAWrapper`. Chưa chạy trên .NET Framework
  4.8 (cần Windows).
- Sinh lại file mẫu bằng mã đã sửa (khóa thử mới) rồi so: nội dung giải của 6 phong bì, mã ngoại tuyến, lỗi không ký
  không đổi; không commit file sinh lại (giữ dấu vân tay `7AC2-C0E6-1137-8311` đã ghi trong tài liệu).

## Kiểm bí mật

- `git ls-files`: không có `*.pem`, `*.pfx`, `*.p12`, `*.key`, `.env`.
- Quét nội dung hai commit mã của bước triển khai (`dbcc1d7`, `752a593`) và `48e7f19`: chuỗi `BEGIN … PRIVATE KEY` chỉ là
  chữ trong hướng dẫn, biểu thức nhận dạng, khóa giả hỏng (`AAAA…`) trong test; không có thân khóa (`MII…`), link web app
  thật, token GitHub, email thật.
- `phong-bi-mau.json` chỉ có khóa công khai thử, ghi rõ "KHÓA THỬ, KHÔNG PHẢI KHÓA THẬT".
- Khóa thử của test chỉ sinh trong bộ nhớ (`nap-ma.js`); `tao-mau.js` chỉ ghi file mẫu (không có khóa riêng).
- Lệnh OpenSSL của hướng dẫn (mục 4.1, 4.2, 4.3, 5.1, 9.3) chạy thử bằng OpenSSL 3.0.13 trong thư mục tạm ngoài repo:
  dòng đầu `BEGIN PRIVATE KEY`, khóa PKCS#1 `BEGIN RSA PRIVATE KEY`, dòng `{"Modulus":…}` khớp khóa công khai, dấu vân tay
  của lệnh trùng dấu vân tay tính bằng Node, chuỗi bí mật 64 ký tự, `openssl dgst -verify` in `Verified OK`. Thư mục tạm
  đã xóa ngay. Lệnh `pbcopy` chỉ có trên Mac, không thử.

## Rà hướng dẫn phần E

Đủ các bước mục 4 của `ke-hoach.md` (xác minh 2 bước, tạo Sheet, dán mã, cặp khóa, chuỗi bí mật, Kiểm tra máy chủ,
triển khai, ping, nâng cấp mã, repo phát hành, token); tên thuộc tính (`KHOA_RIENG_RSA`, `BI_MAT_KEY`, `KHOA_CONG_KHAI`,
`ID_BANG_TINH`), tên hàm, tên menu, tên trang, tên cột, nhãn Tổng quan khớp mã; không bước nào bắt gửi khóa riêng hay
chuỗi bí mật cho ai. Các chỗ sửa ở lỗi số 8.

## Test

| Lệnh (thư mục gốc repo) | Kết quả sau lần sửa cuối |
| --- | --- |
| `node --test "server/apps-script/test/*.test.js"` | 118 test, 118 đạt (Node v22.23.5; trước bước này 99) |
| `dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true` | 428/428 đạt (SDK 10.0.405, net10.0 trên Linux) |

Trên mã chưa sửa, 7 ca mới hỏng (5 ca của `thu-lach.test.js`, 2 ca bảng thông báo phiên bản): các ca này bắt đúng lỗi
đã sửa. Không build lại bốn đời add-in: bước này không sửa gì ngoài `server/` và `docs/`.

## CI

CI (`.github/workflows/ci.yml`) chỉ build và test C# trên Windows; test Node của máy chủ chưa nối vào CI (phần B, C nối).

| Lần chạy | Commit | Kết quả |
| --- | --- | --- |
| 48226261451 | `56d0124` (gồm `3de0700`) | Xanh: job "Build và test (Windows)" đạt (build bốn đời, test C# trên Windows) |

## Chưa kiểm được (cần Google thật hoặc Windows thật)

Như mục "Chưa kiểm" của `docs/ban-giao/qltb-may-chu.md` (12 điểm: Apps Script thật, loại PEM Google nhận, `BigInt`,
chuyển hướng POST từ .NET, `setFormula` với vùng Việt Nam, dấu `'` ở ô định dạng chữ, bộ kích hoạt khi chọn lại giá trị
cũ, ô thuộc tính làm mất xuống dòng, `getActiveSpreadsheet` trong web app, email thật, tên nút tiếng Việt, OpenSSL trên
Mac), thêm:

13. Mã C# mẫu chạy trên .NET Framework 4.8 (`RSA.Create()` ở đó trả `RSACryptoServiceProvider`).
14. Danh sách chọn chặt ở ô Thời hạn có chặn cả dán (paste) không.

## Con số chờ chủ dự án duyệt

Không có số mới. Bảng ba số của bước trước (mốc báo trước cho thời hạn gõ tay, chừa 10 lượt mail, 10 lần nhập key mỗi
giờ) giữ nguyên; xem `docs/ban-giao/qltb-may-chu.md`.

## Quyết định tự chọn

1. Lỗi định dạng key không tính vào 10 lần nhập mỗi giờ (giữ hành vi của bước trước: không lộ gì về key), ghi vào
   `giao-thuc.md` mục 7.
2. Chữ toàn khổ trong key không được nhận (không chuẩn hóa NFKC), để hai đầu đơn giản; ghi vào `giao-thuc.md` mục 7.
3. Mã máy có khoảng trắng hay xuống dòng hai đầu vẫn nhận (đúng như `giao-thuc.md` mục 2.1 ghi); test ghi rõ.
4. Gửi email lỗi thì trả `ok` + `daGuiEmail: false` (không trả lỗi), vì dòng máy đã có và chủ dự án vẫn thấy máy trên
   Sheet; Nhật ký ghi lỗi để chủ dự án biết.
5. Không sinh lại `phong-bi-mau.json` (nội dung không đổi; giữ dấu vân tay khóa thử đã ghi trong tài liệu).
6. Phong bì đã lưu chấp nhận rủi ro "chép đè bằng phong bì cũ thật của chính máy" trong phần còn lại của 7 ngày, ghi rõ
   ở `giao-thuc.md` mục 4.1a, không thêm cơ chế mới (sẽ cần số mới và nơi lưu ngoài file trạng thái).

## Việc còn lại cho phần B, C

- **B**: như bàn giao bước trước, thêm: làm theo đoạn cuối mục 4.1 (lỗi có `maMay` / `nonce` `null`: chỉ ghi nhật ký) và
  mục 4.1a (đọc lại phong bì đã lưu: không kiểm nonce, tối đa 7 ngày từ `lucMayChu`); mục 8 bước 4 khi chưa có trạng
  thái đã lưu. Lấy `server/apps-script/test/thu-lach.test.js` (hàm `moNhuAddin`, `kiemMaNgoaiTuyen`) làm danh sách ca
  cho test C#. Không tin `capNhat.ban` mù quáng: kiểm dạng số phiên bản trước khi ghép link.
- **Test C# chéo** đọc `phong-bi-mau.json` (bước này đã chứng minh mã mẫu của giao thức chạy được trên `netstandard2.0`).
- **C**: như bàn giao bước trước.
- **CI**: thêm bước `node --test "server/apps-script/test/*.test.js"` vào `.github/workflows/ci.yml`.
