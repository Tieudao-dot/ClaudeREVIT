# Bàn giao — máy chủ quản lý thiết bị (phần A, E mức 1)

Agent con triển khai của luồng `qltb-may-chu`, mở 09/12/2026. Nhánh `rvt/qltb-may-chu`, xuất phát `3ae5bb4` (tách từ
`origin/rvt/gd2-test` `0d62f14`, đã gộp `origin/rvt/quy-tac-lam-viec` `3db7d97` ở merge `9937226`, rồi lấy ba file tài
liệu từ `origin/rvt/quan-ly-thiet-bi` `9cb5ae8`).

## Tiến độ

| Mốc | Trạng thái |
| --- | --- |
| Đổi tên trong `spec.md`, `ke-hoach.md`, `qltb-nghien-cuu.md`; cập nhật tình trạng duyệt | Xong (`83ec680`) |
| Mã Apps Script `server/apps-script/src/` | Xong (`dbcc1d7`) |
| Test Node `server/apps-script/test/` | Xong: 99/99 đạt |
| `docs/quan-ly-thiet-bi/giao-thuc.md`, mẫu thử chéo `test/mau/phong-bi-mau.json` | Xong |
| `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` (phần E) | Xong |
| README, `docs/tong-quan.md`, khối Cấu trúc `CLAUDE.md` (chỉ thêm dòng) | Xong |
| `dotnet test` toàn bộ | Xong: 428/428 đạt |
| Đẩy nhánh, CI | Xong: đẩy `752a593`, CI xanh (lần chạy `48213611100`) |

Bị ngắt thì: đọc bảng trên, `git log` nhánh này, làm tiếp mốc dở theo tin giao việc.

## Commit

| Commit | Nội dung |
| --- | --- |
| `83ec680` | Đổi tên dự án sang AIchatREVIT trong ba file tài liệu nghiên cứu, ghi tình trạng duyệt |
| `dbcc1d7` | Mã Apps Script và test Node (92 test lúc đó) |
| `752a593` | Giao thức, mẫu thử chéo, hướng dẫn chủ dự án, README máy chủ, dòng thêm ở tài liệu chung, bàn giao này |

## File

- `server/apps-script/src/`: `CauHinh.js`, `ThuVien.js`, `Ky.js`, `Sheet.js`, `NhatKy.js`, `Email.js`, `PhienBan.js`,
  `WebApp.js`, `ChayTay.js`, `appsscript.json` (bảng việc từng file ở `server/apps-script/README.md`).
- `server/apps-script/test/`: `gia-lap.js` (bản giả dịch vụ Google), `nap-ma.js` (nạp mã vào `vm`, khóa thử trong bộ
  nhớ, phía "add-in" viết độc lập), `thu-vien.test.js`, `thong-bao-phien-ban.test.js`, `ky.test.js`,
  `web-app.test.js`, `sheet.test.js`, `ma-nguon.test.js`, `mau.test.js`, `tao-mau.js`, `mau/phong-bi-mau.json`.
- `docs/quan-ly-thiet-bi/giao-thuc.md`: định dạng chốt cho phần B, C (lời gọi, chuyển hướng, phong bì, khóa công khai
  dạng Modulus / Exponent, mã máy, key, mã ngoại tuyến, mã lỗi, giờ, `latest.json`), có ví dụ số và mã C# mẫu.
- `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`: phần E, cho chủ dự án.
- `docs/quan-ly-thiet-bi/spec.md`, `ke-hoach.md`, `docs/ban-giao/qltb-nghien-cuu.md`: đổi tên, ghi tình trạng duyệt.
- Thêm dòng: `README.md` (khối cấu trúc, mục "Máy chủ quản lý thiết bị"), `docs/tong-quan.md` (Kiểm tra, Tài liệu, Tiến
  độ), `CLAUDE.md` (một dòng `server/apps-script/` trong khối Cấu trúc). Không sửa `src/`, `installer/`,
  `.github/workflows/`, `tests/`, `docs/ban-giao/chuoi-cloud.md`.

## Test

| Lệnh (chạy ở thư mục gốc repo) | Kết quả |
| --- | --- |
| `node --test "server/apps-script/test/*.test.js"` | 99 test, 99 đạt (Node v22.23.5, `/opt/node22/bin/node`) |
| `dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true` | 428/428 đạt (SDK 10.0.405, chỉ net10.0 trên Linux) |

- Trước bước đổi tên, `dotnet test` có 427/428: `ProjectNameTests` bắt tên cũ trong ba file tài liệu vừa lấy về; đổi tên
  xong thì đạt. Không sửa `tests/`.
- Môi trường: .NET SDK 10.0.405 cài theo `docs/ban-giao/chuoi-cloud.md` (giải gói `.deb` của Microsoft vào
  `/opt/dotnet-ms`, lệnh bọc `/usr/local/bin/dotnet`).
- Test Node gồm: logic thuần (chuẩn hóa, chống công thức, thời hạn, mốc báo trước, phiên bản, 24 dòng bảng thông báo
  phiên bản), ký và kiểm chữ ký (khóa PKCS#8 và PKCS#1, PEM mất xuống dòng, sửa một byte thì kiểm sai, BigInt tự kiểm),
  mọi việc của web app (máy lạ, xin kích hoạt, giới hạn email / máy mới / nhập key, key đúng / sai / sai dạng, Disabled
  thắng key, nhiều dòng một máy, khóa bận, `daGo` GET / POST, `ping`, lỗi không ký, thân quá dài, trường lạ không vào
  Sheet, không có link tải), dựng Sheet (danh sách chọn, tô màu, công thức Còn lại, chạy lại không mất dữ liệu),
  `khiSuaO`, `taoMaNgoaiTuyen`, `kiemTraMayChu`, nguồn mã (không cú pháp Apps Script không chạy, không trùng tên giữa
  các file, nạp ngược thứ tự vẫn chạy, không có bí mật, mọi số nằm trong `CauHinh.js`), mẫu thử chéo.

## CI

CI (`.github/workflows/ci.yml`) chỉ build và test C# trên Windows; test Node của máy chủ **chưa** nối vào CI (luồng này
không được sửa `.github/workflows/`; bước B, C nối).

| Lần chạy | Commit | Kết quả |
| --- | --- | --- |
| `48213611100` (push) | `752a593` | success: job "Build và test (Windows)" 02:30–02:35 UTC 09/12/2026 |

Một lần chạy, không phải sửa theo CI. Commit chỉ sửa tài liệu sau đó (ghi kết quả CI vào file này) không chạy CI
(`paths-ignore`). Đọc bằng `gh api repos/Tieudao-dot/ClaudeREVIT/actions/runs?branch=rvt/qltb-may-chu`.

## Chưa kiểm (cần Google thật hoặc Windows thật)

1. Toàn bộ chạy trên Google Apps Script thật: chưa có tài khoản Google (việc của chủ dự án). Bản giả trong test làm theo
   tài liệu Google, không phải Google thật.
2. `Utilities.computeRsaSha256Signature` nhận khóa PEM loại nào (PKCS#8 hay PKCS#1); hướng dẫn có cách đổi loại (mục 5.1).
3. Apps Script có `BigInt` không: chỉ ảnh hưởng bước tự kiểm cặp khóa của `kiemTraMayChu` (báo CHÚ Ý, kiểm tay mục 9.3).
4. POST qua chuyển hướng 302 sang `script.googleusercontent.com` từ .NET Framework 4.8 / .NET 8 / .NET 10 (giao thức mục
   3); thử bằng curl ở hướng dẫn mục 9.2 khi có link.
5. `setFormula` nhận cú pháp công thức tiếng Anh (dấu phẩy) với Sheet đặt vùng Việt Nam: theo tài liệu Google thì được.
6. Ô định dạng chữ (`@`) có hiện dấu `'` chống công thức không; danh sách chọn, tô màu trông thế nào.
7. Bộ kích hoạt khi sửa ô có chạy khi chọn lại đúng giá trị cũ ở ô Thời hạn không (gia hạn "chọn lại mốc cũ").
8. Ô Thuộc tính tập lệnh có làm mất xuống dòng của PEM không (mã đã tự sửa cả hai trường hợp).
9. Web app có `getActiveSpreadsheet()` không (mã dùng `ID_BANG_TINH` làm dự phòng).
10. Gửi email thật, hạn mức `MailApp` thật của tài khoản chủ dự án.
11. Tên nút tiếng Việt trên giao diện Google trong hướng dẫn (chỗ "Người có quyền truy cập: Bất kỳ ai"…).
12. Lệnh OpenSSL trong hướng dẫn: đã thử trên Linux (OpenSSL 3.0.13) trong thư mục tạm rồi xóa ngay; chưa thử trên Mac
    (LibreSSL). Cách lấy Modulus dùng `perl` (có sẵn trên Mac) thay cho `xxd`.

## Con số (24 số đã duyệt 09/12/2026, cột "Đề xuất" của `ke-hoach.md` mục 6)

Mọi số của máy chủ nằm trong `server/apps-script/src/CauHinh.js` (`CAU_HINH`). Số dùng ở add-in, bộ cài thì phần B, C
đặt.

| # | Số | Chỗ |
| --- | --- | --- |
| 1 | Mốc thời hạn 7 / 30 / 90 / 365 ngày / Vĩnh viễn | `mocThoiHan`, `chuVinhVien` |
| 2 | Báo trước hạn 365→30,7,1; 90→15,7,1; 30→7,3,1; 7→3,1 | `baoTruocHan` |
| 3 | Ô Thời hạn trống = Vĩnh viễn | `docThoiHan` (`ThuVien.js`) |
| 4–11 | Trễ lần hỏi đầu, chu kỳ 60 phút, hỏi thêm 15 phút, Kiểm tra lại 1 lần / phút, 7 ngày không hỏi được, đồng hồ lùi 10 phút, chờ máy chủ 15 giây, chờ báo gỡ 5 giây | Add-in / bộ cài (phần B, C); không ở máy chủ |
| 12 | Ghi Lần cuối dùng / Phiên bản tối đa 30 phút một lần | `ghiLanCuoiDungPhut` |
| 13 | Tô vàng / đỏ dòng sau 7 / 30 ngày không dùng | `toVangSauNgay`, `toDoSauNgay` |
| 14 | Tô cam ô Còn lại ≤ 7 ngày | `toCamConLaiNgay` |
| 15 | Ngưỡng Tổng quan, email tuần (mức 2) | `mucHai.nguongLauKhongDungNgay`, `mucHai.nguongSapHetHanNgay` |
| 16 | Tin nhắn 500 ký tự | `doDaiTinNhan` |
| 17–19 | Skill (mức 2): 20 skill, 40.000 ký tự, 400 KB | `mucHai.soSkillMoiMay`, `doDaiSkill`, `tongGoiSkillKB` |
| 20 | Email: chống trùng 30 phút, 10 / giờ, 40 / ngày, 30 máy mới / giờ | `email.*` |
| 21 | Email tuần Thứ Hai 8–9 giờ (mức 2) | `mucHai.emailTuan` |
| 22 | Nhật ký giữ 5.000 dòng | `soDongNhatKy` |
| 23 | Đọc `latest.json` mỗi 6 giờ | `chuKyDocBanGio` |
| 24 | Mã ngoại tuyến tối đa 30 ngày | `maNgoaiTuyenToiDaNgay` |

Số kỹ thuật (khách không thấy, không cần duyệt): nhớ ô Tổng quan 300 giây; chờ khóa 8.000 ms; cắt chuỗi máy 100 ký tự,
phiên bản 32 ký tự; thân yêu cầu 8.192 ký tự; tối đa 10 đời Revit; key gõ tối đa 64 ký tự; `daGo` chống trùng 10 phút;
sự kiện lặp ghi Nhật ký tối đa 6 giờ một lần; đếm email trong ngày trên 1.000 dòng Nhật ký cuối; xóa Nhật ký khi dư 200
dòng; thời hạn gõ tay tối đa 3.650 ngày; nonce 16–64 ký tự; mã máy 12 hex; RSA 2048 bit; key 80 bit (16 chữ).

## Con số chờ chủ dự án duyệt (số mới, ngoài 24 số)

| Số | Dùng ở đâu | Ai thấy | Vì sao |
| --- | --- | --- | --- |
| Mốc báo trước 7, 3, 1 ngày cho thời hạn gõ tay ngoài danh sách (vd "15 ngày"); bỏ mốc không nhỏ hơn thời hạn | `baoTruocHanMacDinh` | Khách (thẻ Sắp hết hạn) | Bảng số 2 chỉ có 4 mốc; số 30 ngày là mốc gần nhất |
| Chừa 10 lượt trong hạn mức gửi mail hằng ngày của Google (còn ít hơn thì không gửi email xin kích hoạt) | `email.chuaLaiHanMuc` | Chủ dự án (thiếu email) | Giữ chỗ cho email thử, email mã ngoại tuyến |
| Nhập key tối đa 10 lần mỗi máy mỗi giờ | `nhapKeyToiDaMoiGio` | Khách ("thử lại sau") | Chống dò key; 10 lần đủ cho gõ nhầm |

## Quyết định tự chọn

1. **Ký trên chuỗi base64** của nội dung (không ký JSON) để hai đầu không phụ thuộc cách viết JSON; RSASSA-PKCS1-v1_5
   SHA-256 (hàm có sẵn của Apps Script, có trên .NET Framework 4.8).
2. **Khóa công khai dạng `{"Modulus","Exponent"}` base64** (`RSAParameters`), không PEM: .NET Framework 4.8 không có
   `ImportFromPem`. Lưu thêm ở thuộc tính không bí mật `KHOA_CONG_KHAI` để máy chủ in dấu vân tay và tự kiểm cặp khóa.
3. **Dấu vân tay khóa**: 16 hex đầu SHA-256 của Modulus, để chủ dự án đối chiếu Sheet ↔ add-in.
4. **Chống phát lại**: add-in gửi `nonce` ngẫu nhiên, máy chủ chép lại trong nội dung có ký; add-in kiểm `maMay`,
   `nonce`, `loai`. `daGo` không cần nonce (bộ cài không đọc trả lời).
5. **Máy lạ hỏi `trangThai`: không thêm dòng** (chỉ `xinKichHoat` thêm), để người lạ không làm đầy Sheet bằng lời hỏi.
6. **`nhapKey` với máy chưa có dòng: thêm dòng Active** (key là quyền chủ dự án đã cấp). **Disabled thắng key.**
7. **Ô gõ sai**: Trạng thái lạ = Chờ duyệt; Thời hạn lạ = vĩnh viễn kèm chữ báo ở ô Hết hạn (không khóa oan khách);
   Kiểu thông báo lạ = Chỉ báo, trống = Báo + nút Tải về. Nhiều dòng một máy: dùng dòng trên cùng, một dòng Disabled là
   khóa.
8. **Giờ trên Sheet là chữ `dd/MM/yyyy HH:mm` giờ Việt Nam** (ô định dạng chữ), không dùng ô ngày của Sheets để khỏi
   phụ thuộc vùng của Sheet; công thức Còn lại tự đọc chữ đó. Giờ trong phong bì là UTC.
9. **Tìm cột theo tiêu đề**, không theo vị trí: chủ dự án đổi chỗ, chèn cột được.
10. **Đếm giới hạn bằng CacheService** (cửa sổ cố định), không ghi Script Properties; số email trong ngày đếm từ Nhật ký
    (bền hơn bộ nhớ tạm).
11. **Khóa bận**: `trangThai` vẫn trả lời (bỏ phần ghi), các việc khác trả `BAN`.
12. **Lỗi không ký** (`{"v":1,"loi":…}`) chỉ khi thiếu / hỏng khóa riêng; add-in không đổi gì theo nó.
13. **GET** chỉ cho `ping` và `daGo` (bộ cài có thể chỉ gửi được GET); dữ liệu máy khác chỉ đi bằng POST.
14. **Mã ngoại tuyến** `AICR1.<noiDung>.<chuKy>`, gửi vào email chủ dự án; chủ dự án nhập mã máy ở ô Tổng quan rồi chạy
    menu (Apps Script không có hộp hỏi chữ khi chạy từ trình sửa).
15. **`ID_BANG_TINH`** tự ghi khi dựng Sheet, để web app mở đúng Sheet dù không có "bảng tính đang mở".
16. **Không khai `oauthScopes`** trong `appsscript.json`: Apps Script tự dò quyền theo mã (ít lỗi hơn khi thêm hàm).
17. **Không có `onEdit` đơn giản**: dùng bộ kích hoạt cài đặt `khiSuaO` (cần quyền ghi Nhật ký, đọc thuộc tính).
18. **Hướng dẫn OpenSSL dùng `perl`** để đổi hex → byte (có sẵn trên Mac) thay cho `xxd`; khóa tạo bằng `genrsa` rồi
    đổi sang PKCS#8.

## Việc chỉ chủ dự án làm được

Theo `ke-hoach.md` mục 4 và `huong-dan-chu-du-an.md`: bật xác minh 2 bước; tạo Sheet; dán mã; tạo cặp khóa và chuỗi bí
mật trên Mac, dán vào Thuộc tính tập lệnh, cất bản sao ngoại tuyến; chạy Kiểm tra máy chủ; triển khai web app; gửi
luồng chính link web app, dòng khóa công khai, dấu vân tay; chụp hình cho hướng dẫn. Trước khi phát hành: repo phát hành
công khai, token GitHub, hỏi Anthropic về bán theo thời hạn (Đ14), hỏi người hiểu luật về dữ liệu cá nhân (Đ7).

## Việc còn lại cho phần B, C

- **B (add-in, project mới `src/AIchatREVIT.Device/`)**: làm theo `giao-thuc.md` từng mục: mã máy (MachineGuid 64 bit),
  gọi POST + xử lý chuyển hướng thủ công, kiểm phong bì (thứ tự mục 4.1), lưu nguyên phong bì, tự tính hạn theo đồng hồ
  và `lucMayChu`, mã ngoại tuyến, các số 4–11 và 24 ở một chỗ dễ đổi. Chỗ điền khóa công khai và link web app để trống
  tới khi chủ dự án gửi; trống thì báo "chưa nối máy chủ", không chặn khách.
- **Test C# chéo**: đọc `server/apps-script/test/mau/phong-bi-mau.json` (khóa thử, phong bì, mã ngoại tuyến, phong bì
  phải từ chối, ví dụ mã máy); thêm test khóa nhúng thật **khác** dấu vân tay khóa thử `7AC2-C0E6-1137-8311`.
- **C (bộ cài)**: trang báo dữ liệu kèm ô "Tôi đồng ý"; báo gỡ cài đặt bằng `daGo` (POST, hoặc GET
  `?viec=daGo&maMay=…&phienBan=…`), chờ tối đa 5 giây, không đọc trả lời.
- **CI**: thêm bước `node --test "server/apps-script/test/*.test.js"` vào `.github/workflows/ci.yml` (máy Windows của
  GitHub có sẵn Node; trên Windows cần dấu nháy kép). `paths-ignore` hiện bỏ qua `**/*.md` và `docs/**`, nên sửa mã máy
  chủ vẫn chạy CI.

## Kiểm bí mật

- Không sinh, không đọc khóa riêng thật hay chuỗi bí mật thật. Khóa thử sinh trong bộ nhớ khi chạy test; lệnh OpenSSL
  chỉ thử trong thư mục tạm, xóa ngay.
- `git ls-files` không có `*.pem`, `*.pfx`, `.env`. Chuỗi `BEGIN … PRIVATE KEY` trong repo chỉ là biểu thức nhận dạng,
  khóa giả hỏng (`AAAA…`) trong test và ví dụ dòng đầu trong hướng dẫn. `phong-bi-mau.json` chỉ có khóa công khai thử
  (test `mau.test.js` và `ma-nguon.test.js` kiểm).
- Không có email chủ dự án trong repo (máy chủ lấy bằng `Session.getEffectiveUser()` lúc chạy).
- Chuỗi bí mật key trong `giao-thuc.md` là chuỗi thử ghi rõ "THỬ", không dùng thật.
