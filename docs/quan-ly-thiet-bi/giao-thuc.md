# Giao thức máy chủ quản lý thiết bị AIchatREVIT (bản 1)

*Viết 09/12/2026, bước máy chủ quản lý thiết bị (nhánh `rvt/qltb-may-chu`). Đây là định dạng **chốt** để phần B (add-in,
C#) và phần C (bộ cài) làm theo; chỗ nào khác minh họa trong `spec.md` thì theo file này. Mã máy chủ:
`server/apps-script/src/`. Mẫu thử chéo (khóa thử, phong bì, mã máy, key): `server/apps-script/test/mau/phong-bi-mau.json`.*

Mọi số "v" trong file này là `1`. Đổi định dạng thì tăng số này ở cả hai đầu.

## 1. Tóm tắt cho người viết phía C#

| Việc | Cách |
| --- | --- |
| Gọi máy chủ | `POST <link web app>` thân JSON UTF-8; tự đi theo một lần chuyển hướng 302 sang `script.googleusercontent.com` bằng `GET` (mục 3) |
| Tin trả lời | Chỉ tin **phong bì** `{"v":1,"noiDung":"…","chuKy":"…"}` có chữ ký đúng (mục 4) |
| Kiểm chữ ký | `RSA.ImportParameters` (Modulus, Exponent base64) + `VerifyData(Encoding.ASCII.GetBytes(noiDung), Convert.FromBase64String(chuKy), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)` |
| Nội dung | `Convert.FromBase64String(noiDung)` → UTF-8 → JSON (mục 5); kiểm `maMay`, `nonce`, `loai` |
| Mã máy | `RVT-` + 12 hex đầu (chữ hoa) của SHA-256(UTF-8 `"AIchatREVIT/ma-may/v1|" + MachineGuid đã chuẩn hóa`) (mục 6) |
| Key | Add-in **không** tính được key (không có chuỗi bí mật); chỉ chuẩn hóa chữ khách gõ rồi gửi lên (mục 7) |
| Key cài đặt | Bộ cài hỏi `xinCaiDat`, kiểm key bằng `keyCaiDat` (mục 2.5, 7.1); key cài đặt không kích hoạt máy |
| Mã ngoại tuyến | `AICR1.<noiDung>.<chuKy>`, kiểm như phong bì (mục 8) |
| Thư viện | Không cần gói ngoài: `RSA`, `SHA256`, `HttpClient`, `Convert` có trên .NET Framework 4.8, .NET Standard 2.0, .NET 8, .NET 10 |

## 2. Lời gọi

Một địa chỉ duy nhất: link web app của chủ dự án, đuôi `/exec` (dạng `https://script.google.com/macros/s/<mã>/exec`).
Add-in viết cứng link này trong DLL; chưa có link thật thì add-in coi như chưa nối máy chủ (không khóa oan khách).

### 2.1. POST (mọi việc)

- Phương thức `POST`, `Content-Type: application/json; charset=utf-8`, thân là **một đối tượng JSON** mã hóa UTF-8,
  tối đa 8.192 ký tự (quá thì lỗi `QUA_DAI`).
- Dữ liệu máy (tên máy, user…) **chỉ** nằm trong thân POST, không nằm trên đường link (không lọt vào nhật ký trung gian).
- Máy chủ chỉ đọc đúng các trường dưới đây; trường lạ bị bỏ qua và **không bao giờ** được ghi vào Sheet. Add-in không
  gửi gì về tài khoản, email, gói hay phiên đăng nhập Claude (Đ6): chỉ số phiên bản Claude Code.

| Trường | Kiểu | Bắt buộc | Giới hạn, chuẩn hóa ở máy chủ |
| --- | --- | --- | --- |
| `v` | số | có | phải là số `1` (chuỗi `"1"` cũng nhận; kiểu khác như `[1]`, `true` bị từ chối `YEU_CAU_HONG`) |
| `viec` | chuỗi | có | `trangThai`, `xinKichHoat`, `nhapKey`, `goiSkill`, `daGo`, `ping`; từ máy chủ 1.2.0 thêm `xinCaiDat`, `keyCaiDat` |
| `maMay` | chuỗi | có (trừ `ping`) | `RVT-XXXX-XXXX-XXXX`, hex; máy chủ cắt khoảng trắng và đổi chữ hoa |
| `nonce` | chuỗi | có với `trangThai`, `xinKichHoat`, `nhapKey`, `goiSkill`, `xinCaiDat`, `keyCaiDat`; không cần với `daGo` | 16–64 ký tự `A–Z a–z 0–9 _ -`; add-in sinh ngẫu nhiên **mỗi lần gọi** (vd 16 byte `RandomNumberGenerator` → hex) |
| `tenMay` | chuỗi | không (nên gửi) | `Environment.MachineName`; máy chủ bỏ ký tự điều khiển, cắt 100 ký tự |
| `userWindows` | chuỗi | không (nên gửi) | `Environment.UserName`, ghi nguyên văn (Đ7); cắt 100 ký tự |
| `phienBan` | chuỗi | không (nên gửi) | phiên bản add-in, vd `0.1.0`; cắt 32 ký tự |
| `doiRevit` | mảng chuỗi | không (nên gửi) | các đời Revit có add-in trên máy, vd `["2024","2026"]`; mỗi phần tử đúng 4 chữ số, tối đa 10, máy chủ bỏ trùng và xếp tăng |
| `doiRevitDangChay` | chuỗi | không (nên gửi) | đời Revit của phiên đang hỏi, 4 chữ số |
| `banClaudeCode` | chuỗi | không | số phiên bản `claude --version` (chỉ số); cắt 32 ký tự |
| `key` | chuỗi | có với `nhapKey`, `keyCaiDat` | chữ khách gõ, tối đa 64 ký tự (mục 7, 7.1) |
| `guiEmail` | bool | không (chỉ `xinCaiDat`) | mặc định `true`; chỉ đúng boolean `false` mới là "chỉ hỏi, không gửi email" (kiểu khác, vd chuỗi `"false"`, tính như `true`) |
| `ten` | mảng chuỗi | có với `goiSkill` | tên skill `Admin` cần tải (mục 2.4); máy chủ bỏ tên sai luật, bỏ trùng, giữ tối đa 20 |

Trường không gửi hoặc rỗng thì máy chủ **giữ** giá trị cũ trên Sheet, không xóa.

Mẫu thân `trangThai`:

```json
{"v":1,"viec":"trangThai","maMay":"RVT-78ED-5F4C-DB8A","nonce":"9f86d081884c7d65","tenMay":"MAY-THU-01",
 "userWindows":"nguoidungthu","phienBan":"0.1.0","doiRevit":["2024","2026"],"doiRevitDangChay":"2026",
 "banClaudeCode":"2.1.340"}
```

| `viec` | Làm gì | Ghi gì lên Sheet |
| --- | --- | --- |
| `trangThai` | Hỏi trạng thái (khi mở Revit, mỗi 60 phút, nút Kiểm tra lại) | Máy chưa có dòng: **không** thêm dòng, trả Chờ duyệt. Có dòng: cập nhật Lần cuối dùng (tối đa 30 phút một lần, trừ khi có gì đổi), phiên bản, đời Revit…; xóa ô Đã gỡ lúc |
| `xinKichHoat` | Nút "Gửi yêu cầu kích hoạt" | Máy mới: thêm dòng Chờ duyệt (tối đa 30 máy mới mỗi giờ cho cả máy chủ) và email chủ dự án. Trả thêm `daGuiEmail` |
| `nhapKey` | Khách nhập key | Key đúng: Active ngay (máy chưa có dòng thì thêm dòng). Disabled thắng key. Tối đa 10 lần mỗi máy mỗi giờ |
| `goiSkill` | Tải nội dung skill `Admin` (phần D, mục 2.4) | Không ghi gì |
| `xinCaiDat` | Bộ cài hỏi máy có cần key không và xin key (mục 2.5) | Máy mới cần key: thêm dòng Chờ duyệt; email chủ dự án |
| `keyCaiDat` | Bộ cài kiểm key cài đặt (mục 2.5) | Key đúng: ô Nhập key cài lúc (máy chưa có dòng thì thêm dòng Chờ duyệt). **Không đổi Trạng thái** |
| `daGo` | Bộ cài báo đã gỡ | Chỉ ghi chú ô Đã gỡ lúc của dòng đã có; không đổi trạng thái, không thêm dòng; tối đa một lần mỗi 10 phút mỗi máy |
| `ping` | Kiểm máy chủ sống | Không ghi gì; trả JSON **không ký** (mục 2.3) |

### 2.2. GET (chỉ `daGo` và `ping`)

- `GET <link>?viec=daGo&maMay=RVT-…&phienBan=0.1.0`: cho bộ cài nếu bộ cài chỉ gửi được GET (`DownloadTemporaryFile` của
  Inno Setup, **chưa kiểm**). Mã máy là chuỗi băm, không phải dữ liệu cá nhân, nên được nằm trên link. Trả lời như POST.
- `GET <link>?action=ping` (hoặc `?viec=ping`): cho chủ dự án mở bằng trình duyệt.
- GET với việc khác: lỗi `VIEC_LA` (có ký).

### 2.3. `ping`

Trả JSON thường, **không ký**, không có dữ liệu máy nào. Add-in không được đổi trạng thái gì theo `ping`.

```json
{"v":1,"ready":true,"lucMayChu":"2026-12-09T03:00:00Z","banMayChu":"1.2.0","thieu":[]}
```

`ready` = có khóa riêng ký được, có chuỗi bí mật của key, đã dựng Sheet. `thieu` liệt kê phần còn thiếu (tên thuộc tính
`KHOA_RIENG_RSA`, `BI_MAT_KEY`, hoặc `Sheet (chạy kiemTraMayChu)`).

### 2.4. `goiSkill` (phần D, thêm 09/12/2026)

Tải nội dung `SKILL.md` của các skill `Admin` chủ dự án gán cho máy. Phong bì chính (`trangThai`…) chỉ mang **danh
sách** skill (`may.skill`, mục 5.5: tên, SHA-256, số byte, Ẩn), không mang nội dung; add-in so danh sách với các file đã
có trong `skills-admin\` rồi xin nội dung của skill thiếu hoặc đã đổi bằng việc này.

```json
{"v":1,"viec":"goiSkill","maMay":"RVT-78ED-5F4C-DB8A","nonce":"0f1e2d3c4b5a69788796a5b4c3d2e1f0","ten":["nha-pho","mai-ton"]}
```

- Chỉ cần `v`, `viec`, `maMay`, `nonce`, `ten`. Add-in **không** gửi tên máy, user, phiên bản… với việc này (không cần,
  và máy chủ không ghi gì).
- Máy chủ chỉ trả skill khi máy **Active**, skill có trong danh sách `may.skill` của chính máy đó, **không** Ẩn, và nội
  dung trên Sheet vẫn khớp `sha256` của danh sách (chủ dự án vừa sửa thì skill đó bị bỏ lần này; lần hỏi trạng thái sau
  có `sha256` mới). Tên khác, máy khác, máy chưa Active: bỏ qua, không báo lỗi (trả `goiSkill: []`).
- Trả lời là phong bì thường (mục 4) với `loai: "goiSkill"`, `may: null` (**không** thay trạng thái đã lưu của add-in),
  và hai trường thêm:

| Trường | Kiểu | Ý nghĩa |
| --- | --- | --- |
| `goiSkill` | mảng | `[{"ten":"nha-pho","sha256":"<64 hex chữ thường>","noiDung":"---\nname: nha-pho\n…"}]`; chỉ ba trường này |
| `conLai` | mảng chuỗi | tên đã xin, hợp lệ, nhưng không vừa lần này; add-in xin tiếp bằng một `goiSkill` mới (nonce mới) |

- **Chia gói:** mỗi trả lời chứa skill theo thứ tự xin cho tới khi JSON các skill vượt **160 KB** (UTF-8), luôn ít nhất
  một skill. Một skill tối đa 40.000 ký tự (≤ 120 KB UTF-8, ≤ 160 KB sau khi JSON thoát ký tự) nên phong bì base64 luôn
  dưới **256 KB**, vừa giới hạn đọc của add-in (mục 5.5). Add-in xin tối đa 20 lượt cho một lần đồng bộ.
- `noiDung` là chuỗi đã chuẩn hóa xuống dòng `\n`; `sha256` = SHA-256 của **UTF-8** đúng chuỗi đó. Add-in ghi nguyên các
  byte UTF-8 này (không BOM, không đổi xuống dòng) vào `SKILL.md`, nên băm lại file trên đĩa phải ra đúng `sha256`.

### 2.5. `xinCaiDat` và `keyCaiDat` (key lúc cài đặt, máy chủ 1.2.0)

Hai việc của **bộ cài** bản chính thức. Không đổi việc cũ, không đổi số `v`. Trường máy (`tenMay`, `userWindows`,
`phienBan` = phiên bản bộ cài, `doiRevit` = các đời sắp cài) gửi như `xinKichHoat`; `banClaudeCode`, `doiRevitDangChay`
không cần. Mỗi lần gọi một `nonce` mới.

```json
{"v":1,"viec":"xinCaiDat","maMay":"RVT-78ED-5F4C-DB8A","nonce":"5d41402abc4b2a76b9719d911017c592",
 "tenMay":"MAY-THU-01","userWindows":"nguoidungthu","phienBan":"26.12.11","doiRevit":["2024"],"guiEmail":true}
```

```json
{"v":1,"viec":"keyCaiDat","maMay":"RVT-78ED-5F4C-DB8A","nonce":"7d793037a0760186574b0282f2f435e7",
 "tenMay":"MAY-THU-01","userWindows":"nguoidungthu","phienBan":"26.12.11","doiRevit":["2024"],
 "key":"CD-6NS5-CBKV-87AS-RET3"}
```

Trả lời là phong bì (mục 4), `loai` = `xinCaiDat` / `keyCaiDat`. **`may` luôn là `null`** ở hai việc này, kể cả khi lỗi:
phong bì của bộ cài không mang trạng thái máy và không được ghi đè file trạng thái của add-in (mục 5). Kiểm đủ mục 4.1
(chữ ký, `maMay`, `nonce`, `loai`) rồi mới tin.

**Nội dung đã giải của `xinCaiDat` (`ketQua: "ok"`)** có thêm trường `caiDat`:

```json
{"v":1,"loai":"xinCaiDat","ketQua":"ok","maLoi":null,"maMay":"RVT-78ED-5F4C-DB8A",
 "nonce":"5d41402abc4b2a76b9719d911017c592","lucMayChu":"2026-12-09T03:00:00Z","may":null,
 "caiDat":{"canKey":true,"email":"daGui"}}
```

| `caiDat` | Kiểu | Ý nghĩa |
| --- | --- | --- |
| `canKey` | bool | `false`: máy đang Active, hoặc đã từng nhập key cài đúng → cài luôn. `true`: phải nhập key |
| `email` | chuỗi / null | `"daGui"`: vừa gửi key vào email chủ dự án. `"daGuiTruocDo"`: đã gửi trong 30 phút gần đây, hoặc `guiEmail: false` mà máy này đã từng được gửi. `"chuaGui"`: không gửi được (hết hạn mức, lỗi gửi thư); dòng trên Sheet vẫn có. `null`: `canKey` là `false`, hoặc `guiEmail: false` mà chưa gửi lần nào |

Thứ tự máy chủ xét `xinCaiDat`: máy Disabled (một dòng Disabled là đủ) → `MAY_BI_KHOA`, không ghi, không gửi gì → Active
hoặc đã có ô "Nhập key cài lúc" → `canKey: false` → thiếu chuỗi bí mật → `CHUA_CAU_HINH` → máy mới: tính vào giới hạn 30
máy mới mỗi giờ (chung với `xinKichHoat`), quá thì `QUA_GIOI_HAN`; không thì thêm dòng Chờ duyệt có Ngày xin → email
(trừ khi `guiEmail: false`). Email dùng chung hạn mức với email xin kích hoạt (10 mỗi giờ, 40 mỗi ngày); chống trùng 1
email mỗi máy mỗi 30 phút tính riêng cho từng loại email.

**`keyCaiDat`:** `ketQua: "ok"` nghĩa là key đúng, cho cài (không có `caiDat`). Lỗi: `KEY_SAI_DINH_DANG` (không tính số
lần), `QUA_GIOI_HAN` (quá 10 lần mỗi máy mỗi giờ, đếm riêng với `nhapKey`; key đúng cũng phải đợi), `KEY_SAI` (không cho
biết gì thêm, kể cả máy đang khóa), `MAY_BI_KHOA` (key đúng nhưng máy Disabled), `CHUA_CAU_HINH`, `BAN`,
`CHUA_DUNG_SHEET`. Key đúng **không bao giờ** đổi Trạng thái: máy vẫn Chờ duyệt tới khi chủ dự án chọn Active.

Đã dán mã mới mà chưa chạy `kiemTraMayChu` (Sheet thiếu cột "Nhập key cài lúc"): hai việc này trả `CHUA_DUNG_SHEET`; việc
cũ chạy như thường. Máy chủ còn bản 1.1.0 trả `VIEC_LA` (có ký, `maMay` và `nonce` là `null`, nên không qua bước 5 của
mục 4.1): bộ cài nên coi là "máy chủ quản lý chưa sẵn sàng".

## 3. Chuyển hướng của web app

Google trả nội dung web app qua một lần chuyển hướng: lời gọi tới `script.google.com/macros/s/…/exec` nhận `302 Found`
với `Location: https://script.googleusercontent.com/macros/echo?user_content_key=…` (tài liệu Content Service của
Google, đọc 09/12/2026). Hàm `doPost` **đã chạy xong** trước khi có 302; link chuyển hướng chỉ để lấy kết quả, dùng một
lần.

Cách làm đề xuất cho add-in (không dựa vào chuyển hướng tự động, vì cách mỗi nền đổi POST thành GET khác nhau):

1. `HttpClientHandler { AllowAutoRedirect = false }`, thời gian chờ 15 giây cho cả lượt (mục 6 #10 của `ke-hoach.md`).
2. Gửi POST. Nếu trả `200`: đọc thân. Nếu trả `301`, `302`, `303` hoặc `307`: đọc `Location`; chỉ đi tiếp nếu là `https`
   và máy là `script.googleusercontent.com` hoặc `script.google.com`; gửi **`GET`** tới đó, **không** thân, **không** gửi
   lại dữ liệu máy. Tối đa 2 lần chuyển hướng.
3. Thân trả lời không phải JSON (vd trang HTML đăng nhập Google khi triển khai sai quyền truy cập) → coi như "máy chủ
   quản lý trả lời không hợp lệ", giữ trạng thái đã lưu.

Rủi ro **chưa kiểm** (`ke-hoach.md` mục 5): POST qua chuyển hướng từ .NET Framework 4.8 và .NET 8 / 10 trên máy thật; có
lớp chuyển hướng thêm với tài khoản Google Workspace hay không. Thử ngay khi chủ dự án có link web app (curl ở hướng
dẫn chủ dự án, mục "Thử bằng lệnh"). Vì `doPost` chạy trước chuyển hướng, gọi lại sau lỗi mạng có thể làm máy chủ làm
việc hai lần: các việc đều chịu được (email chống trùng 30 phút, `daGo` chống trùng 10 phút, `nhapKey` đúng hai lần
không sao).

## 4. Phong bì

Mọi trả lời của `trangThai`, `xinKichHoat`, `nhapKey`, `daGo`, `xinCaiDat`, `keyCaiDat` (kể cả lỗi) là phong bì:

```json
{"v":1,"noiDung":"eyJ2IjoxLCJsb2FpIjoidHJhbmdUaGFpIiwi…","chuKy":"Jr0k…=="}
```

- `noiDung` = **base64 chuẩn** (RFC 4648 mục 4: bảng chữ `A–Z a–z 0–9 + /`, có dấu `=` đệm; **không** phải base64 kiểu
  link) của các byte **UTF-8** của chuỗi JSON nội dung (mục 5).
- `chuKy` = base64 chuẩn của chữ ký **RSASSA-PKCS1-v1_5** với **SHA-256** (RFC 8017), khóa RSA **2048 bit**, ký trên
  **các byte ASCII của đúng chuỗi `noiDung`** (chuỗi base64, chưa giải mã). Chữ ký dài 256 byte (344 ký tự base64).
- Ký trên chuỗi base64 (thay vì JSON) để khỏi phụ thuộc cách viết JSON hay bảng mã: hai đầu chỉ so các byte ASCII.

Phía máy chủ: `Utilities.base64Encode(JSON.stringify(noiDung), Utilities.Charset.UTF_8)` rồi
`Utilities.base64Encode(Utilities.computeRsaSha256Signature(chuoiNoiDung, khoaRiengPem))` (`Ky.js`, hàm `dongPhongBi`).

### 4.1. Kiểm phong bì ở add-in (thứ tự bắt buộc)

1. Đọc JSON trả lời. Có trường `loi` mà không có `noiDung` → **lỗi không ký** (mục 4.3): không đổi trạng thái gì.
2. `v == 1`, `noiDung` và `chuKy` là chuỗi; `noiDung` chỉ gồm ký tự base64 (`^[A-Za-z0-9+/]*={0,2}$`).
3. Kiểm chữ ký bằng khóa công khai viết sẵn trong DLL. Sai → bỏ cả trả lời.
4. Giải `noiDung`: `Convert.FromBase64String` → `new UTF8Encoding(false, true).GetString(…)` (ném lỗi khi UTF-8 hỏng) →
   JSON. Đọc bằng bộ đọc JSON tự viết của dự án (`src/AIchatREVIT.Json`).
5. Nội dung: `v == 1`; `maMay` **trùng mã máy của chính máy** (so chuỗi đúng từng ký tự); với lời gọi có `nonce`:
   `nonce` **trùng nonce vừa gửi** và `loai` trùng `viec` vừa gửi. Sai bất kỳ điểm nào → bỏ (chống phát lại phong bì
   cũ, chống chép trả lời của máy khác).
6. Bỏ qua trường lạ (máy chủ bản sau có thể thêm).

Phong bì lỗi `YEU_CAU_HONG`, `VIEC_LA`, `MA_MAY_SAI`, `NONCE_SAI`, `QUA_DAI` mang `maMay` hoặc `nonce` là `null` (máy chủ
không đọc được chúng), nên **không** qua bước 5. Add-in coi như trả lời không hợp lệ: được ghi mã lỗi vào nhật ký nếu
chữ ký đúng (bước 3), không đổi trạng thái, không hiện chữ gì từ trả lời. Các mã lỗi khác ở mục 5.3 đều mang đúng
`maMay`, `nonce`, `loai` của lời gọi và qua đủ 6 bước (trừ `LOI_MAY_CHU` khi lỗi xảy ra ngay lúc đọc yêu cầu: khi đó
cũng `null`, xử lý như trên).

Mã C# mẫu (chạy được trên .NET Framework 4.8, .NET Standard 2.0, .NET 8, .NET 10):

```csharp
// Khóa công khai thật của chủ dự án: hai chuỗi base64 (lệnh tạo ở huong-dan-chu-du-an.md). Không dùng ImportFromPem /
// ImportSubjectPublicKeyInfo: không có trên .NET Framework 4.8 / .NET Standard 2.0.
static bool KiemChuKy(string noiDung, string chuKy, string modulusBase64, string exponentBase64)
{
    byte[] chuKyByte;
    try { chuKyByte = Convert.FromBase64String(chuKy); }
    catch (FormatException) { return false; }
    var thamSo = new RSAParameters
    {
        Modulus = Convert.FromBase64String(modulusBase64),   // 256 byte, không có byte 0 đứng đầu
        Exponent = Convert.FromBase64String(exponentBase64), // "AQAB" = 65537
    };
    using (RSA rsa = RSA.Create())
    {
        rsa.ImportParameters(thamSo);
        return rsa.VerifyData(Encoding.ASCII.GetBytes(noiDung), chuKyByte, HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
    }
}
```

### 4.1a. Đọc lại phong bì đã lưu (mở Revit lần sau, không hỏi được máy chủ)

- Kiểm lại bước 1–4 và `maMay` trùng máy mình (bước 5 phần mã máy). **Không** kiểm `nonce` và `loai` (nonce của lần hỏi
  cũ không còn).
- Phong bì đã lưu chỉ dùng để chạy khi không hỏi được máy chủ, tối đa 7 ngày tính từ `lucMayChu` của nó (mục 6 #8 của
  `ke-hoach.md`); `lucMayChu` lùi xa so với mốc lớn nhất từng thấy là dấu hiệu chép đè file cũ (mục 5.4). Hỏi được máy chủ
  thì trả lời mới luôn thay thế.
- Khách chép đè file trạng thái bằng một phong bì cũ thật của chính máy mình được tối đa phần còn lại của 7 ngày đó: đây
  là giới hạn đã chấp nhận của thiết kế (giống mất mạng), không phải lỗ hổng mới.

### 4.2. Khóa công khai nhúng trong add-in

Dạng duy nhất, dùng chung cho add-in và thuộc tính `KHOA_CONG_KHAI` của máy chủ:

```json
{"Modulus":"<base64 chuẩn, 256 byte, byte cao nhất trước, không có byte 0 đứng đầu>","Exponent":"AQAB"}
```

- Lệnh in ra đúng dòng này ở `huong-dan-chu-du-an.md` mục 3.
- **Dấu vân tay** để chủ dự án đối chiếu: 16 ký tự hex đầu (chữ hoa) của SHA-256 các byte Modulus, nhóm 4 ký tự bằng
  gạch, vd `7AC2-C0E6-1137-8311` (dấu vân tay của khóa thử trong file mẫu). `kiemTraMayChu` in số này; add-in nên in
  cùng số vào nhật ký và mục Trợ giúp.
- Chưa có khóa thật thì để trống; add-in coi như chưa nối máy chủ. Add-in bản phát hành **không** được nhận khóa thử
  của `phong-bi-mau.json` (phần B nên có test so dấu vân tay khóa nhúng khác dấu vân tay khóa thử).

### 4.3. Lỗi không ký

Khi máy chủ không ký được (thiếu hay hỏng khóa riêng), trả lời là JSON thường:

```json
{"v":1,"loi":{"maLoi":"CHUA_CAU_HINH","lucMayChu":"2026-12-09T03:00:00Z"}}
```

`maLoi` là `CHUA_CAU_HINH` (chưa có khóa riêng) hoặc `KHOA_RIENG_HONG`. Không có chữ ký nên ai cũng giả được: add-in coi
như "máy chủ quản lý chưa sẵn sàng", **không** đổi trạng thái đã lưu, không hiện chữ nào lấy từ trả lời.

## 5. Nội dung phong bì

```json
{
  "v": 1,
  "loai": "trangThai",
  "ketQua": "ok",
  "maLoi": null,
  "maMay": "RVT-78ED-5F4C-DB8A",
  "nonce": "mau-nonce-0123456789abcdef",
  "lucMayChu": "2026-12-09T03:01:00Z",
  "may": {
    "trangThai": "active",
    "daXinLuc": "2026-12-09T03:00:00Z",
    "kichHoatLuc": "2026-12-09T03:00:00Z",
    "hetHan": "2027-01-08T03:00:00Z",
    "thoiHanNgay": 30,
    "baoTruocNgay": [7, 3, 1],
    "daHetHan": false,
    "duocDung": true,
    "capNhat": { "ban": "0.2.0", "loai": "banMoi", "nutTaiVe": true },
    "tinNhan": { "ma": "fc01a44dbf659bce", "noiDung": "Chào cậu, bản 0.2.0 sửa lỗi vẽ tường.\nLiên hệ chủ plugin nếu cần." },
    "skill": null,
    "phienBanMoiNhat": "0.2.0",
    "tinhNang": { "thuMucDuAn": true }
  }
}
```

| Trường | Kiểu | Ý nghĩa |
| --- | --- | --- |
| `v` | số | `1` |
| `loai` | chuỗi / null | `viec` của yêu cầu; `ngoaiTuyen` với mã ngoại tuyến; `null` khi yêu cầu hỏng tới mức không đọc được `viec` |
| `ketQua` | chuỗi | `ok` hoặc `loi` |
| `maLoi` | chuỗi / null | mục 5.3; `null` khi `ok` |
| `maMay` | chuỗi / null | mã máy đã chuẩn hóa; `null` khi không đọc được |
| `nonce` | chuỗi / null | chép nguyên `nonce` của yêu cầu; `null` khi không có hoặc sai dạng, và với mã ngoại tuyến |
| `lucMayChu` | chuỗi | giờ máy chủ lúc trả lời (mục 5.4) |
| `may` | đối tượng / null | trạng thái máy (5.1); `null` khi lỗi xảy ra trước lúc đọc được dòng máy, với `daGo`, với `KEY_SAI`, và luôn `null` với `xinCaiDat`, `keyCaiDat` |
| `caiDat` | đối tượng | chỉ có ở `xinCaiDat` khi `ok` (mục 2.5) |
| `daGuiEmail` | bool | chỉ có ở `xinKichHoat`: máy chủ vừa gửi email cho chủ dự án (false khi chống trùng / đủ giới hạn / gửi lỗi / máy đã Active / Disabled) |
| `hieuLucDen` | chuỗi | chỉ có ở mã ngoại tuyến (mục 8) |
| `goiSkill`, `conLai` | mảng | chỉ có ở `goiSkill` (mục 2.4) |

**Quy tắc cập nhật trạng thái đã lưu của add-in:** chỉ khi phong bì qua đủ bước 4.1 **và** `may` khác `null` (dù
`ketQua` là `ok` hay `loi`, vd `MAY_BI_KHOA` có `may` thật). Lưu nguyên phong bì (chuỗi `noiDung` và `chuKy`) vào file
trạng thái để lần mở Revit sau kiểm lại chữ ký; không lưu bản đã giải.

### 5.1. `may`

| Trường | Kiểu | Ý nghĩa |
| --- | --- | --- |
| `trangThai` | chuỗi | `choDuyet` (chưa có dòng, ô trống, gõ sai, hay ô "Chờ duyệt"), `active`, `disabled`. Nhiều dòng cùng mã máy: một dòng Disabled là `disabled` |
| `daXinLuc` | chuỗi / null | lúc xin (ô Ngày xin); `null` = chưa xin (thẻ Chờ duyệt chưa có dòng "Đã gửi yêu cầu lúc …") |
| `kichHoatLuc` | chuỗi / null | lần đầu thành Active |
| `hetHan` | chuỗi / null | hết hạn sử dụng; `null` = vĩnh viễn (ô Thời hạn trống, "Vĩnh viễn", hoặc gõ sai) |
| `thoiHanNgay` | số / null | số ngày của thời hạn (7, 30, 90, 365, hay số chủ dự án gõ dạng "N ngày"); `null` khi vĩnh viễn |
| `baoTruocNgay` | mảng số | mốc báo trước (số ngày còn lại, giảm dần), vd `[7,3,1]`; rỗng khi vĩnh viễn. Add-in hiện thẻ "Sắp hết hạn" một lần cho mỗi mốc |
| `daHetHan` | bool | `hetHan` ≤ `lucMayChu` (đúng lúc hết hạn là hết hạn) |
| `duocDung` | bool | `trangThai == "active"` và chưa hết hạn, **tại `lucMayChu`**. Add-in vẫn phải tự tính lại theo đồng hồ (hạn có thể tới khi đang offline) |
| `capNhat` | đối tượng / null | thẻ phiên bản (5.2); chỉ có khi `active` |
| `tinNhan` | đối tượng / null | `{ "ma": 16 hex chữ thường, "noiDung": chuỗi ≤ 500 ký tự (đếm theo điểm mã Unicode: một biểu tượng cảm xúc là 2 `char` của C#), xuống dòng là `\n` }`; chỉ có khi `active` |
| `skill` | mảng / null | danh sách skill `Admin` gán cho máy (mục 5.5); `null` khi máy không Active |
| `phienBanMoiNhat` | chuỗi / null | ô Bản mới nhất của trang Tổng quan, bỏ chữ `v` đầu, **chỉ đúng dạng `x.y.z`** (ba số 0–999999); ô trống hoặc khác dạng thì `null`. Có ở mọi trạng thái. Add-in so với bản đang cài để hiện "bản mới nhất / có bản mới / chưa biết" ở lời chào; khác với `capNhat` (thẻ báo riêng, theo máy và Kiểu thông báo) |
| `tinhNang` | đối tượng / null | tính năng được cấp riêng cho máy (mục 5.6); đối tượng khi máy `active`, `null` khi khác |

Chữ để hiện (`tinNhan`, `capNhat.ban`, nội dung skill `Admin` đã được khách bật):

- `phienBanMoiNhat` chỉ để hiện trên giao diện (thẻ chào). **Không bao giờ đưa vào lời gửi
  Claude**, không vào ngữ cảnh cuộc trò chuyện, không làm link bấm được, không chạy markdown. Add-in kiểm lại độ dài và
  bỏ ký tự điều khiển, ký tự đảo chiều chữ khi nhận; trường sai kiểu thì coi như máy chủ không báo (không làm hỏng phong bì, giữ bản nhớ lần trước).
- Chủ dự án sửa ô Bản mới nhất trên Sheet là máy thấy ở lần hỏi sau; không phải phát hành lại.
- Mất mạng hoặc chưa nối máy chủ: add-in dùng `phienBanMoiNhat` của lần máy chủ báo gần nhất. Add-in nhớ riêng
  giá trị này (đã làm sạch, ngoài phần ký) mỗi khi nhận phong bì hoặc mã ngoại tuyến **có trường đó** (kể cả `null`:
  chủ dự án xoá ô thì máy xoá theo); phong bì hoặc mã ngoại tuyến cũ **không có trường** thì giữ bản nhớ. Máy mới chưa hỏi được lần nào: không có phiên bản
  mới nhất.
- **Liên hệ không còn đi qua máy chủ (gỡ 15/12/2026).** Trước đó phong bì có khoá `may.lienHe` (`{ten, so}`) lấy từ hai ô Tên liên hệ và Zalo / số điện thoại của
  trang Tổng quan. Từ bản 26.12.3 máy chủ không gửi khoá này và add-in không đọc: liên hệ chỉ là bản ghi sẵn trong add-in (`AddinInfo`). Lệch phiên bản không làm
  hỏng gì: add-in mới gặp máy chủ cũ còn gửi `lienHe` (đúng hay sai kiểu) thì bỏ qua khoá đó, chữ ký vẫn đúng vì tính trên cả phong bì; add-in cũ gặp máy chủ mới
  coi thiếu trường là "máy chủ không báo" và giữ liên hệ nhớ lần trước (hoặc không hiện câu liên hệ). File trạng thái cũ còn `lienHeTen`, `lienHeSo` vẫn đọc
  được, hai khoá đó bị bỏ và lần ghi sau không còn.

Tin nhắn:

- Máy chủ gửi kèm tin trong **mọi** trả lời khi ô Thông báo còn chữ; add-in hiện thẻ "Tin nhắn từ chủ plugin" **một lần
  cho mỗi `ma`** (lưu các `ma` đã hiện). `ma` = 16 ký tự hex đầu của SHA-256 (UTF-8) nội dung; đổi nội dung = tin mới.
- **Chữ từ máy chủ (tin nhắn, thông báo) không bao giờ đưa vào lời gửi Claude** và không vào ngữ cảnh cuộc trò chuyện;
  hiện dạng chữ thường, không chạy markdown, không làm link bấm được (`spec.md` mục 6).

### 5.2. `capNhat` (bảng `spec.md` mục 4.3)

`{ "ban": "0.2.0", "loai": "banMoi" | "banChoMay" | "canCapNhat", "nutTaiVe": true | false }` hoặc `null`.

| `loai` | Thẻ | Khi nào |
| --- | --- | --- |
| `banMoi` | "Có phiên bản X" | ô Cập nhật lên bản trống, Bản mới nhất (Tổng quan) mới hơn bản máy đang chạy |
| `banChoMay` | "Có phiên bản X cho máy này" | ô Cập nhật lên bản = X, khác bản đang chạy (kể cả X thấp hơn: chủ dự án cho về bản cũ) |
| `canCapNhat` | "Máy này cần cập nhật lên bản X" | bản đang chạy thấp hơn Phiên bản tối thiểu; báo cả khi Kiểu thông báo là Không báo |

- `nutTaiVe` = Kiểu thông báo là "Báo + nút Tải về" hoặc trống. Kiểu thông báo gõ sai = Chỉ báo.
- Add-in **tự ghép link tải** từ `ban` (máy chủ không bao giờ gửi link, `spec.md` mục 4.3). Chưa có repo phát hành công
  khai (Đ2, Đ15) thì add-in **không hiện nút Tải về** dù `nutTaiVe` là `true`; thẻ chỉ báo có bản mới, chủ dự án tự gửi
  file.
- `ban` là số phiên bản đã bỏ chữ `v` đầu. So sánh phiên bản: các số cách nhau bằng dấu chấm (tối đa 4 số, thiếu thì
  là 0), so từng số; có hậu tố `-…` (bản thử) nhỏ hơn không hậu tố.

### 5.3. Mã lỗi (`ketQua: "loi"`)

| `maLoi` | Khi nào | Add-in làm gì |
| --- | --- | --- |
| `YEU_CAU_HONG` | thân không phải JSON đối tượng, `v` sai | lỗi lập trình: ghi nhật ký add-in |
| `VIEC_LA` | `viec` lạ, hoặc GET với việc khác `ping` / `daGo` | như trên |
| `MA_MAY_SAI` | `maMay` sai dạng | như trên |
| `NONCE_SAI` | thiếu hoặc sai dạng `nonce` (phong bì có `nonce: null`, không qua bước 5 của mục 4.1: xem đoạn cuối mục 4.1) | như trên |
| `QUA_DAI` | thân quá 8.192 ký tự | như trên |
| `KEY_SAI_DINH_DANG` | `key` không đọc được thành 16 chữ hợp lệ (`keyCaiDat`: `CD` + 16 chữ) | "Key không đúng dạng XXXX-XXXX-XXXX-XXXX" (bộ cài: câu ở `docs/key-cai-dat/cho-duyet.md`) |
| `KEY_SAI` | key không khớp mã máy (`may: null`) | "Key không đúng" |
| `MAY_BI_KHOA` | key đúng nhưng máy Disabled (`may` có thật; với `keyCaiDat` là `null`); `xinCaiDat`: máy Disabled | cập nhật trạng thái; thẻ Bị khóa |
| `QUA_GIOI_HAN` | `xinKichHoat`, `xinCaiDat`: đủ 30 máy mới trong giờ; `nhapKey`, `keyCaiDat`: đủ 10 lần trong giờ cho máy này (đếm riêng) | "Thử lại sau ít phút" |
| `BAN` | máy chủ đang bận (chờ khóa quá 8 giây) | thử lại sau (giãn cách), giữ trạng thái đã lưu |
| `CHUA_DUNG_SHEET` | chủ dự án chưa chạy `kiemTraMayChu` | "Máy chủ quản lý chưa sẵn sàng" |
| `CHUA_CAU_HINH` | thiếu chuỗi bí mật (với `nhapKey`, `keyCaiDat`, `xinCaiDat` khi cần key); lỗi không ký khi thiếu khóa riêng | như trên |
| `LOI_MAY_CHU` | lỗi khác của máy chủ | như trên |

Add-in hiện chữ **của chính add-in** theo `maLoi`, không hiện chữ nào lấy từ máy chủ ngoài nội dung tin nhắn.

### 5.4. Giờ

- Mọi mốc giờ trong nội dung: **UTC**, dạng `yyyy-MM-ddTHH:mm:ssZ` (không phần lẻ giây), vd `2026-12-09T03:01:00Z`.
  C#: `DateTime.ParseExact(s, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
  DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)`.
- `lucMayChu` là giờ máy chủ có chữ ký: dùng làm chuẩn cho phép kiểm đồng hồ lùi (`spec.md` mục 9.2) và đặt lại mốc
  "lớn nhất từng thấy".
- Trên Sheet máy chủ ghi giờ Việt Nam (UTC+7) dạng chữ `dd/MM/yyyy HH:mm`; ô Ngày bắt đầu sửa tay theo dạng này. Hạn
  tính tới phút.

### 5.5. `may.skill`: danh sách skill `Admin` (phần D, thêm 09/12/2026)

```json
"skill": [
  { "ten": "nha-pho", "sha256": "3f9a…(64 hex)", "byte": 1834, "an": false },
  { "ten": "mai-ton", "sha256": "77c0…(64 hex)", "byte": 902, "an": true }
]
```

| Trường | Kiểu | Ý nghĩa |
| --- | --- | --- |
| `ten` | chuỗi | tên skill = tên thư mục trong `skills-admin\`; luật như tên skill của add-in (`SkillNames`): chữ thường không dấu, số, gạch nối ở giữa, 1–64 ký tự, không trùng tên thiết bị Windows (`con`, `nul`, `com1`…) |
| `sha256` | chuỗi | SHA-256 (64 hex chữ thường) của UTF-8 nội dung `SKILL.md` (đã chuẩn hóa `\n`) |
| `byte` | số | số byte UTF-8 của nội dung |
| `an` | bool | chủ dự án chọn Ẩn: add-in giữ file nhưng **không** nạp skill (không hiện, không tới Claude), không tải nội dung |

- `null`: máy không Active (Chờ duyệt, Disabled) hoặc máy chủ không có thông tin. Add-in **không** xóa gì, và không nạp
  skill `Admin` nào (danh sách đã lưu là danh sách của phong bì đã lưu; phong bì `null` nghĩa là không có skill nào được
  phép dùng).
- `[]`: không có skill nào gán (hoặc đã Xóa hết). Add-in xóa các thư mục skill `Admin` trong `skills-admin\`.
- Skill có trong danh sách: add-in giữ / tải (mục 2.4). Skill không còn trong danh sách (chủ dự án chọn Xóa, xóa dòng
  gán, xóa skill trên trang Skill, hay skill hỏng): add-in xóa thư mục của nó.
- **Giới hạn** (`CAU_HINH.skill`, mục 6 #17–19 của `ke-hoach.md`): tối đa **20** skill mỗi máy (kể cả skill Ẩn), mỗi
  skill tối đa **40.000** ký tự, tổng `byte` tối đa **400 KB**. Máy chủ chỉ đưa vào danh sách skill gán trước cho tới khi
  đủ giới hạn; skill bị bỏ thì ô Ghi chú của dòng gán ghi lý do. Add-in kiểm lại: danh sách quá 20 mục hay tổng quá 400 KB
  thì chỉ lấy phần đầu vừa giới hạn; mục sai dạng (tên sai luật, `sha256` không phải 64 hex, `byte` âm hay quá 120.000)
  thì bỏ qua mục đó.
- Danh sách nằm trong phong bì chính có chữ ký, nên file trạng thái của add-in vẫn nhỏ (20 mục × khoảng 110 ký tự). Nội
  dung skill đi riêng bằng `goiSkill`, nên phong bì chính giữ giới hạn 64 KB cũ.

Add-in dùng skill `Admin` (thứ tự bắt buộc):

1. Chỉ nạp thư mục `skills-admin\<ten>\` khi `<ten>` có trong `may.skill` của **phong bì đã lưu, kiểm lại chữ ký**
   (mục 4.1a), không Ẩn, và SHA-256 các byte của `SKILL.md` trên đĩa đúng `sha256`. Thư mục lạ, file lạ, file đã bị sửa:
   bỏ qua (không nạp, không chạy gì).
2. Chỉ ghi vào `skills-admin\` khi nội dung `goiSkill` qua đủ mục 4.1 (chữ ký, `maMay` của máy mình, `nonce` vừa gửi,
   `loai == "goiSkill"`) **và** `ten`, `sha256` khớp một mục không Ẩn của danh sách đã lưu **và** SHA-256 của `noiDung`
   đúng `sha256`. Không ghi qua lối tắt (symlink, junction), chỉ ghi `SKILL.md`, ghi kiểu thay nguyên file.
3. Chỉ xóa thư mục có tên đúng luật, không phải lối tắt, khi danh sách (khác `null`) không còn tên đó.
4. Skill mới hoặc đổi nội dung: tắt, chờ khách xem rồi mới bật (Đ9; `CLAUDE.md` mục "Skill `Admin`"). Chỉ khi đã xem và
   bật, `SKILL.md` mới tới Claude qua `list_skills` / `read_skill`. Chữ ký chỉ chứng minh nguồn, không cho thêm quyền.

### 5.6. `may.tinhNang`: quyền tính năng theo máy (thêm 26/12/2026)

```json
"tinhNang": { "thuMucDuAn": true }
```

| Khoá | Kiểu | Ý nghĩa |
| --- | --- | --- |
| `thuMucDuAn` | bool | máy được dùng "Thư mục dự án" (kèm gói lệnh vẽ shop) |

- Nguồn: trang "Tính năng" của Sheet (cột Mã máy, Tên máy, một cột ô tick cho mỗi tính năng, Ghi chú). Chỉ **ô tick thật**
  (`true`) là được cấp; chữ gõ tay khác là không. Nhiều dòng cùng mã máy: một dòng chưa tick là không cấp. Máy không có
  dòng: theo mặc định ở `CAU_HINH.tinhNang` (bản này: **tắt**).
- Máy chủ gửi đối tượng khi trạng thái là `active`, `null` khi khác; có trong cả mã ngoại tuyến (dài thêm khoảng 60 ký tự).
- Add-in: chỉ giá trị `true` (kiểu bool) trong một đối tượng là được cấp. **Thiếu trường** (máy chủ bản 1.0.0 chưa cập
  nhật), `null`, sai kiểu (chuỗi `"true"`, số `1`, mảng…): **chưa được cấp**, phong bì vẫn dùng bình thường. Khoá lạ
  trong `tinhNang` bị bỏ qua.
- Add-in cũ bỏ qua cả trường này (mục 4.1 bước 6). Không đổi số `v`. Máy chủ từ bản `1.1.0` gửi trường này.
- Quyền này chỉ ẩn / khoá tính năng trong add-in; không phải chống sao chép.

## 6. Mã máy

Add-in tính; máy chủ chỉ nhận và kiểm dạng. Mọi đời Revit, mọi người dùng Windows trên một máy cùng một mã (Đ5).

1. Đọc chuỗi `MachineGuid` ở `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography` (khung nhìn registry **64 bit**:
   `RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)`; Revit 2024–2027 đều 64 bit). Đọc
   không cần quyền admin theo hiểu biết chung, **chưa kiểm** (`spec.md` mục 2.1).
2. Chuẩn hóa: cắt khoảng trắng hai đầu (`Trim()`); bỏ **một** dấu `{` ở đầu nếu có và **một** dấu `}` ở cuối nếu có;
   đổi chữ thường `ToLowerInvariant()`. Rỗng sau chuẩn hóa → **không** tính mã (tránh mọi máy lỗi chung một mã); phần B
   dùng phương án dự phòng ở `ke-hoach.md` mục 5.
3. Chuỗi băm = `AIchatREVIT/ma-may/v1|` + chuỗi đã chuẩn hóa (tiền tố cố định, đúng từng ký tự, có dấu `|`).
4. SHA-256 các byte **UTF-8** của chuỗi băm.
5. Lấy 6 byte đầu = 12 ký tự hex **chữ hoa**; viết `RVT-` + 4 + `-` + 4 + `-` + 4.

Ví dụ số (MachineGuid bịa, không phải máy thật):

| Bước | Giá trị |
| --- | --- |
| MachineGuid | `3f2504e0-4f89-11d3-9a0c-0305e82c3301` (viết `{3F2504E0-4F89-11D3-9A0C-0305E82C3301}` cũng ra cùng mã) |
| Chuỗi băm | `AIchatREVIT/ma-may/v1|3f2504e0-4f89-11d3-9a0c-0305e82c3301` |
| SHA-256 (hex) | `78ed5f4cdb8ae6ea0f567ae45b1ec72c59190f89945c574ca1cd978c6593c941` |
| Mã máy | `RVT-78ED-5F4C-DB8A` |

```csharp
static string TinhMaMay(string machineGuid)
{
    string g = (machineGuid ?? string.Empty).Trim();
    if (g.StartsWith("{", StringComparison.Ordinal)) g = g.Substring(1);
    if (g.EndsWith("}", StringComparison.Ordinal)) g = g.Substring(0, g.Length - 1);
    g = g.ToLowerInvariant();
    if (g.Length == 0) throw new InvalidOperationException("Không có MachineGuid");
    byte[] bam;
    using (SHA256 sha = SHA256.Create())
        bam = sha.ComputeHash(Encoding.UTF8.GetBytes("AIchatREVIT/ma-may/v1|" + g));
    string hex = BitConverter.ToString(bam, 0, 6).Replace("-", string.Empty); // chữ hoa
    return "RVT-" + hex.Substring(0, 4) + "-" + hex.Substring(4, 4) + "-" + hex.Substring(8, 4);
}
```

Đổi tiền tố hay cách chuẩn hóa là đổi mã của mọi máy (chủ dự án phải duyệt lại tất cả): coi như đổi bản giao thức.

## 7. Key

Chỉ máy chủ tính và kiểm (cần chuỗi bí mật `BI_MAT_KEY` trong Script Properties). Chủ dự án nhận key trong email xin
kích hoạt và email mã ngoại tuyến.

1. HMAC-SHA256 với **khóa** = các byte UTF-8 của chuỗi bí mật (đã cắt khoảng trắng hai đầu), **dữ liệu** = các byte
   UTF-8 của mã máy đã chuẩn hóa (`RVT-XXXX-XXXX-XXXX`, chữ hoa).
2. Lấy 10 byte đầu (80 bit), đọc lần lượt 16 nhóm 5 bit từ bit cao nhất của byte đầu.
3. Mỗi nhóm (0–31) là một chữ trong bảng `23456789ABCDEFGHJKLMNPQRSTUVWXYZ` (bỏ `0`, `1`, `I`, `O` cho khỏi đọc nhầm).
4. Viết `XXXX-XXXX-XXXX-XXXX`.

Chuẩn hóa chữ khách gõ (máy chủ làm; add-in nên làm trước khi gửi để báo sớm lỗi định dạng): đổi chữ hoa
(`ToUpperInvariant`); bỏ mọi khoảng trắng, `-`, `_`, `.`; phải còn đúng 16 chữ, mỗi chữ thuộc bảng trên; viết lại có
gạch. Vd `4lhr 7ltw tlt5 sxqq` → `4LHR-7LTW-TLT5-SXQQ`. Chữ toàn khổ (`４ＬＨＲ…`, bộ gõ tiếng Nhật / Trung) **không** được nhận:
máy chủ trả `KEY_SAI_DINH_DANG`. Máy chủ so key bằng phép so không dừng sớm. Lỗi định dạng không tính vào 10 lần nhập
mỗi giờ (không lộ gì về key).

Ví dụ số với **chuỗi bí mật THỬ** (bịa cho tài liệu và test, không bao giờ dùng làm chuỗi thật):

| Bước | Giá trị |
| --- | --- |
| Chuỗi bí mật thử | `chuoi-bi-mat-THU-khong-dung-that-0123456789` |
| Mã máy | `RVT-78ED-5F4C-DB8A` |
| HMAC-SHA256 (hex) | `149f72cb3cccb23c76d6b6c2d6a60518857c3e8fb817ca37dbc727223562be0d` |
| Key | `4LHR-7LTW-TLT5-SXQQ` |

### 7.1. Key cài đặt (máy chủ 1.2.0)

Cùng cách tính và cùng chuỗi bí mật, khác hai điểm: **dữ liệu** của HMAC là `cai-dat|` + mã máy đã chuẩn hóa, và key viết
`CD-` + 4 nhóm. Vì dữ liệu khác nhau, key cài đặt không dùng được cho `nhapKey` và key kích hoạt không dùng được cho
`keyCaiDat`. Key gắn với một máy, không hết hạn.

Chuẩn hóa chữ khách gõ: đổi chữ hoa; bỏ mọi khoảng trắng, `-`, `_`, `.`, `,`; phải còn đúng **18** ký tự, mở đầu `CD`,
16 ký tự sau thuộc bảng chữ của key; viết lại `CD-XXXX-XXXX-XXXX-XXXX`. Sai dạng thì không gửi (máy chủ trả
`KEY_SAI_DINH_DANG`). Chữ tối đa 64 ký tự trước khi chuẩn hóa.

Ví dụ với **chuỗi bí mật THỬ** ở trên:

| Bước | Giá trị |
| --- | --- |
| Dữ liệu | `cai-dat|RVT-78ED-5F4C-DB8A` |
| HMAC-SHA256 (hex) | `253035263b31518bb321e754c38f0ceef873b175992b51b3f9f1e6b106237cd0` |
| Key cài đặt | `CD-6NS5-CBKV-87AS-RET3` |

Khách chép cả đoạn `AICR1.…` (mã ngoại tuyến, mục 8) vào ô key của bộ cài thì bộ cài tự kiểm như mục 8, không gửi lên
máy chủ.

## 8. Mã ngoại tuyến

Cho máy không bao giờ có mạng (`spec.md` mục 9.2). Chủ dự án gõ mã máy vào ô "Mã máy cần mã ngoại tuyến" (trang Tổng
quan) rồi chạy menu **AIchatREVIT ▸ Tạo mã ngoại tuyến**; máy chủ gửi key và mã vào email chủ dự án; chủ dự án gửi mã
cho khách; khách dán vào khung chat.

- Dạng: `AICR1.` + `noiDung` + `.` + `chuKy` — `noiDung`, `chuKy` y hệt phong bì (mục 4). Dài khoảng 900 ký tự, thêm
  khoảng 150 ký tự cho mỗi skill `Admin` gán cho máy.
- Nội dung: như mục 5 với `loai: "ngoaiTuyen"`, `nonce: null`, `capNhat: null`, `tinNhan: null` (`phienBanMoiNhat` có như thường), `skill` là danh sách
  skill `Admin` của máy (mục 5.5; máy offline giữ được skill đã tải, không tải thêm), và thêm `hieuLucDen`
  (UTC) = sớm hơn giữa `may.hetHan` và lúc tạo + **30 ngày** (mục 6 #24).
- Máy chủ chỉ tạo khi máy Active (máy chưa có dòng thì thêm dòng Active; Chờ duyệt thì chuyển Active), từ chối khi
  Disabled hay đã hết hạn.

Add-in kiểm:

1. Bỏ **mọi** khoảng trắng và xuống dòng trong chữ khách dán (email có thể ngắt dòng).
2. Tách bằng `.` → đúng 3 phần; phần đầu đúng `AICR1`.
3. Kiểm phần 2, 3 như phong bì (mục 4.1 bước 2–4); `loai == "ngoaiTuyen"`; `maMay` trùng máy mình; `nonce` là `null`.
4. Giờ máy < `hieuLucDen`; `lucMayChu` của mã **mới hơn** (lớn hơn hẳn) `lucMayChu` của trạng thái đã lưu (không cho dán
   lại mã cũ để quay về trạng thái cũ). Chưa có trạng thái đã lưu thì bỏ điều kiện sau. Phong bì trực tuyến đóng lại thành
   `AICR1.…` bị loại ở bước 3 (`loai` khác `ngoaiTuyen`, `nonce` khác `null`); ngược lại nội dung mã ngoại tuyến không dùng
   làm trả lời trực tuyến được (`nonce` `null`).
5. Đạt thì lưu như một trạng thái mới; máy dùng được tới `hieuLucDen` (và không quá `may.hetHan`) dù không hỏi được
   máy chủ. Có mạng trở lại thì trả lời của máy chủ thay thế như thường.

## 9. `latest.json` (cho phần C và máy chủ)

File đi kèm mỗi bản phát hành ở repo phát hành công khai (khi chủ dự án tạo, Đ2 / Đ15):

```json
{"v":1,"phienBan":"0.2.0","ngayPhatHanh":"2026-12-20","tenFile":"AIchatREVIT-Setup-0.2.0.exe"}
```

- Máy chủ chỉ đọc `phienBan` (bỏ chữ `v` đầu nếu có), mỗi 6 giờ, từ link https chủ dự án dán vào ô "Link latest.json"
  ở trang Tổng quan (vd `https://github.com/<chủ>/<repo-phát-hành>/releases/latest/download/latest.json`). Ô trống thì
  không đọc; chủ dự án tự gõ ô "Bản mới nhất".
- Các trường khác để người và bộ cài đọc; máy chủ không gửi link nào xuống máy.

## 10. Phạm vi bản 1 (mức 1, thêm phần D) và chỗ chừa cho mức 2

- Có: kích hoạt, trạng thái, thời hạn, báo bản mới, tin nhắn, nhật ký, key, mã ngoại tuyến, báo gỡ cài đặt.
- Phần D (thêm 09/12/2026, nhánh `rvt/qltb-skill-admin`): `may.skill` (mục 5.5) và việc `goiSkill` (mục 2.4). Thêm
  trường và thêm việc, không đổi số `v`.
- Quyền tính năng theo máy (thêm 26/12/2026): `may.tinhNang` (mục 5.6). Thêm trường, không đổi số `v`.
- Key lúc cài đặt (thêm 28/12/2026, máy chủ 1.2.0): việc `xinCaiDat`, `keyCaiDat` (mục 2.5, 7.1). Thêm việc, không đổi số `v`.
- Chưa có: email tuần, thống kê Tổng quan, bản thử theo máy, sao
  lưu tự động, lệnh hỏi bản mới trong MCP server. Thêm các phần này không đổi số `v` nếu chỉ thêm trường.

## 11. Đã kiểm và chưa kiểm

- Đã kiểm bằng test Node (`server/apps-script/test/`): máy chủ chạy với bản giả của các dịch vụ Google; phía "add-in"
  viết độc lập bằng `node:crypto` theo đúng file này kiểm được mọi phong bì, mã ngoại tuyến; sửa một byte thì kiểm sai;
  mã máy và key ở trên tính lại ra đúng.
- Chưa kiểm (cần Google thật hoặc Windows thật): chuyển hướng POST (mục 3); `Utilities.computeRsaSha256Signature` nhận
  khóa PEM loại nào; Apps Script có `BigInt` không (chỉ ảnh hưởng `kiemTraMayChu`); đọc `MachineGuid` không cần admin;
  `RSA.Create()` trên .NET Framework 4.8 kiểm đúng như trên (theo tài liệu thì được). Phần B làm test C# đọc
  `phong-bi-mau.json` để chốt điểm cuối.
- Bước test (nhánh `rvt/qltb-may-chu-test`, 09/12/2026) đã kiểm thêm: mã C# mẫu của mục 4.1 và mục 6 chép nguyên văn
  vào một thư viện `netstandard2.0` (C# 7.3), cùng phần key mục 7 viết theo chữ, chạy trên .NET 10 (Linux): kiểm đúng
  mọi phong bì, mã ngoại tuyến, ví dụ mã máy, key, dấu vân tay của `phong-bi-mau.json`; từ chối đủ ba phong bì phải từ
  chối, chữ ký sửa một byte và chữ ký không phải base64; `DateTime.ParseExact` ở mục 5.4 đọc ra giờ UTC. Một chương
  trình Python độc lập (RSA tính tay bằng `pow`) cũng ra cùng kết quả. Chưa chạy trên .NET Framework 4.8 (cần Windows).
- Các ca thử lách (chữ ký, mã máy khác, phát lại, giờ, key, gọi dồn dập, chống công thức, yêu cầu hỏng, mã ngoại tuyến,
  không lộ thông tin) ở `server/apps-script/test/thu-lach.test.js`, với phía add-in làm đủ mục 4.1, 4.1a và 8.
