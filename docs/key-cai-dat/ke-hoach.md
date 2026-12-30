# Kế hoạch: nhập key lúc cài đặt

*28/12/2026, chặng 1 (chỉ khảo sát và lập kế hoạch, chưa viết mã). Nhánh `rvt/key-cai-dat`, tách từ
`rvt/ban-26-12-10-gop-test` @ `afd5f9f` (cùng cây file với `main` @ `64ce262`). Điểm chờ cậu chọn, câu chữ và con số:
`cho-duyet.md`.*

## Kết luận

- **Làm được**, không cần thư viện ngoài. Bộ cài bản chính thức mang theo một chương trình phụ nhỏ (viết trong repo) để
  xin key, hỏi máy chủ và kiểm chữ ký, dùng lại đúng mã quản lý thiết bị đang có.
- **Key cài đặt khác key kích hoạt.** Nhập key cài đặt chỉ cho cài; máy vẫn "Chờ duyệt" tới khi cậu đổi Active.
- **Phải cập nhật máy chủ trước** (dán mã Apps Script mới), rồi mới phát bộ cài mới. Máy đang dùng 26.12.10 không bị ảnh
  hưởng.
- **Khách phải tự liên hệ cậu để lấy key**, vì bộ cài không hỏi tên hay số điện thoại: email cậu nhận chỉ có tên máy, tên
  tài khoản Windows và mã máy.
- **Đây là cổng lịch sự, không phải khoá chống lách.** Khoá thật vẫn là việc duyệt trên Sheet và kiểm chữ ký trong add-in.

## 1. Khách thấy gì, cậu thấy gì

### 1.1. Lần cài đầu trên một máy (có mạng)

| Bước | Khách thấy | Cậu thấy |
| --- | --- | --- |
| 1 | Trang chào, trang chọn đời Revit, trang Claude Code (như nay) | |
| 2 | Trang "Dữ liệu gửi cho chủ plugin", tích "Tôi đồng ý". Chưa bấm thì **chưa gửi gì** | |
| 3 | Bấm Tiếp: trang **"Nhập key cài đặt"**. Bộ cài tự gửi yêu cầu, thường vài giây, tối đa 15 giây | Email "Xin key cài đặt" có key; Sheet thêm một dòng "Chờ duyệt" |
| 4 | Trang hiện mã máy, số liên hệ của cậu, một ô nhập key | |
| 5 | Khách nhắn / gọi cậu, đọc mã máy | Cậu dò mã máy trong email, gửi key cho khách |
| 6 | Khách nhập key, bấm Tiếp; đúng thì cài như nay | Sheet ghi "Nhập key cài lúc" |
| 7 | Mở Revit, khung chat báo "Máy này chưa được kích hoạt, đã gửi yêu cầu lúc …" | Cậu đổi ô Trạng thái thành Active |
| 8 | Khách bấm "Kiểm tra lại" (hoặc đợi) rồi chat | |

Thời gian: phần máy chỉ vài giây; còn lại là chờ cậu trả lời. Khách **đóng bộ cài được**, lúc khác chạy lại và nhập đúng
key đã nhận (key gắn với máy, không hết hạn).

Cậu có hai việc cho mỗi máy mới: gửi key và đổi Active. Làm luôn cả hai một lượt thì khách mở Revit là chat được ngay.

### 1.2. Email cậu nhận

```
Tiêu đề: [AIchatREVIT] Xin key cài đặt: <tên máy>

Tên máy, User Windows, Mã máy, Đời Revit, Phiên bản bộ cài, Lúc (giờ Việt Nam)

KEY CÀI ĐẶT: CD-XXXX-XXXX-XXXX-XXXX
Key này chỉ cho cài. Muốn khách chat được: đổi ô Trạng thái của dòng này thành Active.
<link Sheet>
```

### 1.3. Những lần không hỏi key

| Trường hợp | Hỏi key? | Nhờ đâu biết |
| --- | --- | --- |
| Cài đè lên bản đang có (kể cả 26.12.10) | Không | Máy đã có mục gỡ cài đặt của AIchatREVIT |
| Gỡ rồi cài lại, đã từng nhập key đúng | Không | File nhỏ có chữ ký máy chủ còn lại trong `%LocalAppData%\AIchatREVIT\thiet-bi\`; hoặc Sheet |
| Máy đã Active từ 26.12.10, gỡ rồi cài lại | Không | File trạng thái có chữ ký còn lại; hoặc máy chủ báo Active |
| Người dùng Windows khác trên cùng máy | Không | Mã máy giống nhau, máy chủ đã ghi |
| Cậu đã đổi Active trước khi khách nhập key | Không | Máy chủ báo Active (cậu đã duyệt) |
| Cài lại Windows, hoặc máy mới | **Có** | Mã máy mới |
| Máy bị Disabled | Không cho cài, báo liên hệ cậu | Máy chủ |

## 2. Cách làm bên trong

### 2.1. Ai nói chuyện với máy chủ

| Cách | Được | Mất |
| --- | --- | --- |
| Chỉ dùng ngôn ngữ của bộ cài (Pascal Script) | Không thêm chương trình | Gửi được (đang dùng cho "đã gỡ") nhưng **không kiểm được chữ ký RSA**; phải viết lại mã máy, đọc trả lời |
| **Chương trình phụ kèm bộ cài (đề xuất)** | Dùng lại mã máy, gửi, chuyển hướng, kiểm chữ ký đã test; test được bằng máy chủ giả | Thêm một project; phần mềm diệt virus có thể để ý một `.exe` chạy từ thư mục tạm (chưa ký số) |

- Project mới `src/AIchatREVIT.SetupKey` (`.exe`, .NET Framework 4.8; Revit 2024 đã cần nền này). Phần quyết định
  (hỏi key hay không, đọc trả lời) đặt trong `src/AIchatREVIT.Device` để test được trên máy cloud.
- Bộ cài giải nén chương trình này vào thư mục tạm, chạy ẩn, đọc file kết quả. Nó **không** được chép vào máy khách.
- Đọc `MachineGuid` bằng đúng đoạn mã của add-in (dùng chung file), nên mã máy lúc cài và lúc mở Revit trùng nhau.

### 2.2. Kiểm chữ ký

Mọi trả lời của máy chủ là phong bì có chữ ký (giao-thuc.md mục 4). Chương trình phụ kiểm chữ ký, mã máy, mã dùng một
lần và loại việc như add-in. Máy chủ giả (đổi đường mạng) không ký được nên không qua. Bộ cài **không tự tính được key**
(chuỗi bí mật chỉ ở máy chủ): key luôn do máy chủ kiểm.

### 2.3. Link máy chủ nằm ở đâu

Không đổi đường đi đã có (`docs/ban-giao/hai-nhanh.md`): chỉ khi build từ `main`, link và khoá công khai lấy từ GitHub
Secrets và nhúng vào `AIchatREVIT.Device.dll`. Bộ cài đóng gói **chính file DLL đó** cạnh chương trình phụ. Link không nằm
trong `.iss`, dòng lệnh, mã nguồn hay nhật ký CI.

Bước xin key chỉ được đưa vào bộ cài khi `build.ps1 -Official` (định nghĩa `/DNeedKey` cho ISCC). Bản `-thu` và mọi bản từ
nhánh `rvt/…` không có bước này, không kèm chương trình phụ.

### 2.4. Key cài đặt khác key kích hoạt

- Cùng cách tính (HMAC với chuỗi bí mật sẵn có) nhưng đầu vào khác (`cai-dat|<mã máy>`), dạng `CD-XXXX-XXXX-XXXX-XXXX`.
  Hai loại không thay được cho nhau; không cần thêm bí mật.
- Đúng như cậu chốt: key cài đặt không kích hoạt máy.
- Nút "Nhập key" trong khung chat: đề xuất **ẩn ở bản mới** (điểm C1). Máy chủ vẫn nhận `nhapKey` cho máy 26.12.10.

## 3. Các tình huống

| Tình huống | Xử lý |
| --- | --- |
| Máy không có mạng / máy chủ không trả lời | Không cài được bằng key ngắn. Trang hiện mã máy, nút "Thử lại", và nhận **mã ngoại tuyến** `AICR1.…` (cậu tạo bằng menu có sẵn; mã này được kiểm ngay trên máy, không cần mạng). Mã được lưu luôn nên khách không phải dán lại trong khung chat (điểm C2) |
| Máy chủ chưa cập nhật (bản 1.1.0) | Trang báo "máy chủ quản lý chưa sẵn sàng"; không cài được. Vì vậy phải cập nhật máy chủ trước |
| Cài im lặng (`/VERYSILENT`), cài đè | Chạy như nay |
| Cài im lặng, lần đầu | Cần thêm `/KEYCAI=CD-…`; thiếu hoặc sai thì dừng với mã lỗi, **không gửi gì** khi thiếu (điểm C3) |
| Nhiều đời Revit trên một máy | Một mã máy, một key; không đổi gì |
| Khách bấm Huỷ giữa chừng | Không cài gì. Dòng "Chờ duyệt" trên Sheet còn lại; chạy lại dùng đúng key cũ |
| Key sai nhiều lần | Máy chủ cho tối đa 10 lần mỗi máy mỗi giờ (đếm riêng với key kích hoạt), quá thì "thử lại sau". Sai dạng thì báo ngay, không gửi |
| Giới hạn email | Dùng chung hạn mức đang có: 1 email mỗi máy mỗi 30 phút, 10 mỗi giờ, 40 mỗi ngày, 30 máy mới mỗi giờ. Máy chủ trả rõ "vừa gửi" / "đã gửi trước đó" / "không gửi được"; không gửi được thì trang bảo khách đọc mã máy cho cậu (dòng Sheet vẫn có, cậu lấy lại key bằng menu) |
| Mở lại bộ cài nhiều lần | Đã gửi yêu cầu rồi thì không tự gửi lại; có nút "Gửi lại yêu cầu" |
| Chương trình phụ không chạy được (bị chặn) | Không cài, báo lỗi và số liên hệ. Không tự cho qua |

Để lấy lại key khi email thất lạc: thêm menu trên Sheet **"Gửi lại key cài đặt"** (gõ mã máy, máy chủ gửi vào email cậu),
giống menu mã ngoại tuyến.

## 4. Máy chủ (Apps Script)

- Bản `1.1.0` lên **`1.2.0`**. Thêm hai việc: `xinCaiDat` (ghi dòng, gửi email; cũng trả lời "máy này có cần key không")
  và `keyCaiDat` (kiểm key). Không đổi việc cũ, không đổi số `v` của giao thức.
- Sheet: máy mới xin cài được thêm dòng **"Chờ duyệt"** (không thêm trạng thái mới), điền cột `Ngày xin` như xin kích hoạt.
  Thêm một cột **"Nhập key cài lúc"**. Nhật ký thêm "Xin key cài đặt", "Nhập key cài đúng", "Key cài sai nhiều lần".
  `kiemTraMayChu` tự thêm cột vào Sheet đang có.
- Máy đã Disabled: trả lời bị khoá, không gửi key.

**Thứ tự cập nhật: máy chủ trước, bộ cài sau.**

| | Máy chủ 1.1.0 | Máy chủ 1.2.0 |
| --- | --- | --- |
| Add-in / bộ cài 26.12.10 | Chạy như nay | Chạy như nay |
| Bộ cài mới | Không cài được máy mới | Đúng thiết kế |

## 5. Câu chữ về dữ liệu

- **Trang dữ liệu của bộ cài** (bản chính thức): phải thêm "lúc cài lần đầu" vào "Gửi lúc nào", nói thông tin được gửi
  qua email cho chủ plugin, và mục đích "cấp key cài đặt". Đề xuất nguyên văn ở `cho-duyet.md`.
- **Màn hình lần chạy đầu trong add-in** (bước "Dữ liệu add-in gửi cho chủ plugin"): nói về thứ *add-in* gửi, việc đó
  không đổi, nên đề xuất **giữ nguyên**, không tăng số bản lời (`DeviceTexts.FirstRunStepVersion = 2`; số `PrivacyVersion`
  cũ đã bỏ từ 15/12). Nhờ vậy khách 26.12.10 nâng cấp không bị hỏi đồng ý lại.
- Phải sửa nếu ẩn nút "Nhập key" (C1): câu thẻ "Gửi yêu cầu kích hoạt cho chủ plugin, hoặc nhập key …", `HuongDan.txt`,
  hướng dẫn chủ dự án.
- Vẫn như nay: không gửi nội dung chat, tài khoản Claude, tên file dự án. Bộ cài **không chạy `claude`** để lấy số phiên
  bản.

## 6. Kiểm thử

| Loại | Kiểm gì |
| --- | --- |
| Node (máy chủ giả Google) | Hai việc mới, key hai loại không thay nhau, không tự Active, Disabled, giới hạn email / số lần, Sheet cũ thêm cột, việc cũ không đổi |
| .NET (khoá thử sinh lúc chạy, máy chủ giả) | Quyết định hỏi / không hỏi key theo từng dòng bảng 1.3; phong bì sai chữ ký, của máy khác, phát lại; mã ngoại tuyến; thử chéo với máy chủ Node |
| Canh tĩnh | Bộ cài thường và `-thu` không có bước key; link / khoá không vào `.iss`, log; số liên hệ trong bộ cài trùng `AddinInfo` |
| `test-installer.ps1` trên CI | Biên dịch thêm một bộ cài thử có bước key với **chương trình phụ giả** đặt trong `tests/`: thiếu key / sai key thì không cài, đúng thì cài, cài đè không gọi. Chạy chương trình phụ thật (bản chưa nối) một lần để chắc nó khởi động được trên Windows |

**Không kiểm được trên cloud:** các trang bộ cài bằng mắt và chuột; máy chủ Google thật; bộ cài nối máy chủ thật (chỉ
build được từ `main`); phản ứng của phần mềm diệt virus; Revit thật.

**Thử tay (cậu, trên bộ build từ `main`, trước khi gửi khách):** cài máy mới, email tới, nhập key sai rồi đúng, mở Revit
thấy chờ duyệt, đổi Active, gỡ rồi cài lại (không hỏi), cài đè máy 26.12.10 (không hỏi), rút mạng và dùng mã ngoại tuyến.

## 7. Giới hạn bảo mật (nói thẳng)

Key ở bộ cài **lách được** bởi người chịu khó:

- bung file `.exe` của bộ cài bằng công cụ có sẵn rồi chép file vào thư mục add-in;
- tạo tay mục gỡ cài đặt trong registry để bộ cài tưởng là cài đè;
- dùng bộ cài 26.12.10 (không hỏi key) rồi cài đè bản mới;
- sửa bộ cài.

Lớp **thật sự khoá** vẫn là add-in: chỉ chat được khi có phong bì "Active" mang đúng chữ ký của máy chủ cho đúng mã máy,
mà cái đó chỉ có khi cậu đổi Active (hoặc gửi mã ngoại tuyến / key kích hoạt). Người dịch ngược và sửa DLL thì vẫn lách
được cả lớp này (giới hạn đã biết từ đầu). Repo công khai nên ai cũng đọc được cách làm; bí mật không nằm trong repo.

Thêm một điểm: ai có link máy chủ đều gọi được "xin cài" và làm đầy Sheet bằng máy giả, trong giới hạn 30 máy mới mỗi giờ
(giống xin kích hoạt hiện nay).

## 8. Chia chặng

| Chặng | Việc | Ai | Lần chạy CI dự kiến |
| --- | --- | --- | --- |
| 2 | Máy chủ 1.2.0, giao-thuc.md, hướng dẫn dán mã | agent | 1 (test Node) |
| 3 | Phần quyết định + chương trình phụ + trang bộ cài + build + test | agent | 1–2 (lần thường, có thử cài) |
| 4 | Test độc lập: thử lách, thử phá, sửa lỗi | agent khác | 1–2 |
| 5 | Lần chạy đủ trên nhánh `…-gop-test` | | 1 (khoảng 15 phút) |
| 6 | Phát hành: chỉ khi cậu nói "phát hành" (`main`), rồi thử tay với máy chủ thật | | 1 trên `main` |

Tổng khoảng **5–7 lần**. Đụng bộ cài và quản lý thiết bị nên đi quy trình đầy đủ. Số phiên bản quyết lúc phát hành
(đổi số thuộc bản đó).
