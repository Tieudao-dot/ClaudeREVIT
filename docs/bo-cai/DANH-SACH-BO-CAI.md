# Danh sách các bản bộ cài AIchatREVIT

File này liệt kê mọi bản bộ cài AIchatREVIT do CI dựng ra và chạy xanh. Mỗi dòng ghi: nhánh, commit, lần chạy CI kèm
link, tên artifact, kết quả test, ngày.

- **Người giữ:** phiên cloud bộ cài (`gd6-bo-cai`, `session_01D56HmEyb8JRc1bDRZUsws2`), kiêm thread "Lưu trữ bộ cài"
  từ 09/12/2026. Có bản bộ cài mới thì phiên này thêm dòng rồi báo chủ dự án.
- **Nguồn:** lấy bằng `gh api` các lần chạy CI xanh trên nhánh `rvt/*` có dựng bộ cài, đọc nhật ký CI để lấy số test.
  Không tải file cài về, không tạo release, tag hay PR.
- **Nơi lưu:** nhánh riêng `rvt/luu-tru-bo-cai`, tách từ `rvt/quy-tac-lam-viec`, không gộp vào nhánh khác. Đây là quyết
  định tự chọn của luồng chính; chủ dự án đổi được.
- **Cách tải và cài:** xem `docs/bo-cai/HUONG-DAN-CAI-DAT.md`.

Cập nhật lần cuối: 25/12/2026 (dòng 22: đã kiểm lần chạy CI, artifact bằng gh api và tên file trong nhật ký CI; chưa tải file).

## Bản nên dùng

**Bản mới nhất: dòng số 17**, bản THỬ **26.12.6** (không quản lý thiết bị, chưa ký số), ngày 23/12/2026. Bên trong
artifact là `AIchatREVIT-Setup-26.12.6-thu.exe` (tên file theo nhật ký CI, thread này chưa mở file zip).

**Trước khi cài: chép thư mục `%LocalAppData%\AIchatREVIT\history\` (lịch sử trò chuyện) ra chỗ khác.**

- **Nên chuyển từ 26.12.5 sang:** ở bản 26.12.5, xoá một cuộc thì xoá luôn cả bản lịch sử cũ đang giữ, kể cả cuộc khác.
  Bản này đã sửa.
- **Mã:** nhánh `rvt/ban-26-12-6-gop-test`, commit `112220413a1326b43ebb9eb65e5ae20870728634` (commit sau trên nhánh chỉ
  sửa tài liệu).
- **Build:** lần chạy CI [51294530112](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51294530112) xanh, đủ
  bước nặng (thử cài, cài đè, gỡ, cài lại, bản thử, PDF, ảnh giao diện, thử ký). Test 5628 / 5628 / 5629 trên net48 /
  net8.0 / net10.0, máy chủ 164 / 164 (số test theo thread UX 3). Lần chạy 51288214890 trước đó đỏ, không dùng.
- **Artifact bản thử:** `AIchatREVIT-SetupThu-112220413a1326b43ebb9eb65e5ae20870728634`, id **17647314953**, zip
  3 782 570 byte, SHA-256 của zip `16b17ddeac8bda408ff8fe60eda9f2918250e24ca23333420ca7e456cfd81488`, hết hạn
  06/01/2027. Link (cần đăng nhập GitHub):
  <https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51294530112/artifacts/17647314953>
- **Đừng chạy lại lần CI này:** file tải về sẽ bị xoá. Link không cần đăng nhập chỉ có khi chủ dự án tạo Release.
- **Ghi chú bản (có gì mới, thử tay, chưa kiểm được, giới hạn):** `docs/ban-giao/ban-26-12-6.md` trên nhánh đó.
- **Chưa làm:** chưa chạy trên Revit thật và Claude Code thật. Thử trên Revit 2024 trước.
- **Thử tay theo thứ tự:** (1) nạp family và xuất PDF / DWG / IFC / Excel; (2) đóng Revit khi Notepad sửa skill còn mở;
  (3) số token và dòng USD; (4) xoá một cuộc trò chuyện.
- **Không cài lùi bản cũ** nếu có dự án nào hơn 20 cuộc trò chuyện.
- **Khung chat trống khi mở lại file:** đừng xoá lịch sử; gửi `%LocalAppData%\AIchatREVIT\logs\history.log` (và
  `history-*.log`).

Bản dòng 16 (26.12.5) và các bản trước không còn nên dùng. Bản có quản lý thiết bị **không phát cho khách**.

**Bản riêng cho chủ dự án thử, chưa đưa khách: dòng số 18**, **26.12.7 "vẽ shop"** (không quản lý thiết bị, chưa ký số),
ngày 24/12/2026. Bản nên dùng cho khách vẫn là dòng 17 ở trên.

- File bên trong: `AIchatREVIT-Setup-26.12.7-thu.exe` (tên theo nhật ký CI; thread này chưa mở được file zip). Số
  `26.12.7` do thread Vẽ shop đặt để phân biệt, chủ dự án chưa duyệt; không tag, không release.
- **Mã:** nhánh `rvt/ve-shop-gop-test` @ `8d720a244128216802973a9e5f4a61341c1e6224` (`rvt/ve-shop` @ `116bcd4` là bản đó
  cộng tài liệu).
- **Build:** lần chạy CI [51535943696](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51535943696) success, cả
  5 job xanh. Test 6069+3 / 6069+3 / 6070+3 trên net48 / net8.0 / net10.0 (số theo luồng chính).
- **Artifact:** `AIchatREVIT-SetupThu-8d720a244128216802973a9e5f4a61341c1e6224`, id **17747937216**, zip 4 421 315 byte,
  SHA-256 của zip `5cf186634adefe2774b2fc1a41c3b95474e70c88d25be768b5dce224e4c7edda`, hết hạn 07/01/2027. Link (cần đăng
  nhập GitHub):
  <https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51535943696/artifacts/17747937216>
  Không dùng các artifact có hậu tố `-chua-qua-test`. Đừng chạy lại lần CI này.
- **Trước khi cài:** chép `%AppData%\AIchatREVIT\` và `%LocalAppData%\AIchatREVIT\history\` ra chỗ khác.
- **Chưa chạy trên Revit thật.** Thử trên Revit 2024 với bản sao của file trước.
- **Skill `ve-shop` chưa nằm trong bộ cài:** tự thêm theo `docs/ve-shop/skill/README.md`.
- Ghi chú bản `docs/ban-giao/ban-26-12-7.md`, thử tay `docs/ve-shop/thu-tay.md`, chờ duyệt `docs/ve-shop/cho-duyet.md`
  (đều trên nhánh `rvt/ve-shop`).

**Bản mới cho chủ dự án thử trước: dòng số 22**, **26.12.9** (26.12.8 cộng ô "Tự động"; không quản lý thiết bị, chưa ký
số), ngày 25/12/2026. Chưa khuyên đưa khách: bản nên dùng cho khách vẫn là dòng 17 (26.12.6). Dòng 22 thay dòng 21 ở việc
thử lượt 2 của 12 lỗi dùng thử (mã sửa lỗi y nguyên).

- **Ô "Tự động": thử trên BẢN SAO của dự án.** Khi tick, add-in tự đồng ý mọi thẻ xác nhận, kể cả xoá, sửa nhiều phần tử,
  xuất, đọc file thư mục dự án, gửi ảnh, phát hành lần sửa và ghi sổ trình duyệt (hai việc cuối và file đã xuất Ctrl+Z
  không lùi được). Ô luôn tắt khi mở Revit; không tick thì như cũ. Đổi sang file khác sau khi gửi tin thì lượt tự động
  không ghi sang file đó.
- File bên trong: `AIchatREVIT-Setup-26.12.9-thu.exe` (tên theo nhật ký CI; chưa ai mở file zip).
- **Nguồn:** `rvt/ban-26-12-9-gop-test` @ `ea657460c5379449217560c46e69f62d7e4c7f59`.
- **Build:** lần chạy đủ [51732503519](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51732503519) xanh, 5 job
  success; test net48 6361 + 3, net8.0 6363 + 3, net10.0 6364 + 3.
- **Artifact:** `AIchatREVIT-SetupThu-ea657460c5379449217560c46e69f62d7e4c7f59`, id **17828472024**, zip 4 451 138 byte,
  SHA-256 của zip `d230132fa9e6b7e708283b8b357d6effe72a6f90e908f7cd7792f71c2746e486`, hết hạn 08/01/2027. Link (cần đăng
  nhập GitHub):
  <https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51732503519/artifacts/17828472024>
  Không lấy artifact đuôi `-chua-qua-test`. Đừng chạy lại lần CI này.
- **Trước khi cài:** đóng Revit; chép `%AppData%\AIchatREVIT\` và `%LocalAppData%\AIchatREVIT\history\` ra chỗ khác.
  Cài đè được.
- **Ghi chú bản và checklist:** `docs/ban-giao/ban-26-12-9.md`, `docs/checklist-tu-dong.md` trên nhánh `rvt/tu-dong`.
- **Chưa thử trên Revit thật:** toàn bộ ô Tự động với trợ lý thật, sửa thẻ hỏi, thẻ hỏi khi đổi file, vẽ shop, Revit 2025
  đến 2027. Không tag, không Release.

Dùng sha256 để kiểm file nhận được đúng bản (PowerShell: `Get-FileHash <file>`). Đã chạy `test-installer` trên Windows
của CI (cài, cài đè, gỡ, cài lại, cả bản thử). Chưa ký số (SmartScreen cảnh báo: bấm More info → Run anyway). Chưa thử
trên Revit thật.

Bản dòng 11 (`8d55fbf`, đã thay trong danh sách) vẫn tải được từ repo `Tieudao-dot` tới 24/12/2026, nhưng không còn nên
dùng. Hướng dẫn cài (`HUONG-DAN-CAI-DAT.md`) viết cho đường tải artifact ở repo `Tieudao-dot`; với dòng 12 chủ dự án
nhận file trực tiếp, các bước cài và cài đè không đổi.

## Bảng các bản

Giờ ghi theo UTC (giờ Việt Nam cộng 7 tiếng). Artifact của GitHub tự xoá sau 14 ngày (các bản dòng 1–9 hết hạn ngày
**23/12/2026**, dòng 10, 11 hết hạn **24/12/2026**; dòng 12 hết hạn **25/12/2026** 12:25 UTC, dòng 13 hết hạn **29/12/2026**, dòng 14 giữ 14 ngày từ 15/12/2026). Hết hạn thì xem mục "Artifact hết hạn" trong hướng dẫn cài.

Cột **Test**: số test tự động đạt / tổng số, trên ba nền: net48 (Revit 2024), net8 (Revit 2025, 2026), net10 (Revit
2027). Mọi bản trong bảng đều 0 test hỏng. Số test ở dòng 10 nhiều hơn hẳn vì có thêm các đợt nâng cấp.

Cột **Thử cài**: số điểm kiểm đạt ở bước CI "Thử cài, cài đè, gỡ, cài lại bộ cài". Bước này chạy trên máy Windows của
GitHub, có cả tài khoản Windows thường; Revit ở đó là giả, không có Revit thật.

| # | Ngày (UTC) | Nhánh | Commit mã | Phiên bản | Lần chạy CI | Artifact file cài | Test (net48 / net8 / net10) | Thử cài | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 09/12/2026 02:35 | `rvt/gd6-bo-cai` | `afb15aa` | 0.0.1 | [48214249929](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48214249929) | `AIchatREVIT-Setup-afb15aaa644a5e5a415c0c76f5d8bb3110114e5f` | 443 / 443 / 443 | 79 đạt, 0 lỗi | Bản bộ cài đầu tiên (giai đoạn 6). Chỉ có khung chat và kết nối Claude Code, chưa có lệnh vẽ |
| 2 | 09/12/2026 04:03 | `rvt/gd6-test` | `49895cf` | 0.0.1 | [48225540719](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48225540719) | `AIchatREVIT-Setup-49895cf774a08da28224b81bc8d75eb55620d8be` | 444 / 444 / 444 | 151 đạt, 0 lỗi | Bản đã qua test giai đoạn 6 (sửa 4 lỗi bộ cài). Chưa có lệnh vẽ |
| 3 | 09/12/2026 09:03 | `rvt/gop-gd4-gd5-gd6` | `45d0043` | 0.0.1 | [48266789627](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48266789627) | `AIchatREVIT-Setup-45d0043b91ca413f148de6193bb6fe84c4a4c924` | 1023 / 1025 / 1025 | 203 đạt, 0 lỗi | Gộp giai đoạn 4 (an toàn, hoàn tác), 5 (Skill vẽ) và 6 (bộ cài). Bản đầu có lệnh vẽ và skill mẫu |
| 4 | 09/12/2026 09:42 | `rvt/gd7-kiem-thu` | `ad97f94` | 0.0.1 | [48273538502](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48273538502) | `AIchatREVIT-Setup-ad97f944d9e1b653054de765f9bff18db5f162e5` | 1054 / 1054 / 1054 | 203 đạt, 0 lỗi | Giai đoạn 7 (kiểm thử nghiệm thu) |
| 5 | 09/12/2026 10:02 | `rvt/anh-giao-dien` | `440616a` | 0.0.1 | [48277009316](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48277009316) | `AIchatREVIT-Setup-440616acc59a08c2a8866660d90f1ca36b5148bd` | 1026 / 1028 / 1028 | 203 đạt, 0 lỗi | Nhánh chụp ảnh giao diện. Bước chụp ảnh bị dừng giữa chừng (khung chat lỗi khi vẽ thanh cuộn, sửa ở dòng 7; CI vẫn xanh vì bước này không chặn CI). Không nên dùng |
| 6 | 09/12/2026 10:07 | `rvt/gd7-test` | `293c03a` | 0.0.1 | [48277883435](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48277883435) | `AIchatREVIT-Setup-293c03addcb67fc7fed5e416014c1f4445fbc250` | 1062 / 1062 / 1062 | 203 đạt, 0 lỗi | Bản đã qua test giai đoạn 7 (sửa 8 lỗi) |
| 7 | 09/12/2026 10:09 | `rvt/anh-giao-dien` | `c6c7e43` | 0.0.1 | [48278265856](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48278265856) | `AIchatREVIT-Setup-c6c7e43db6adeccf53742181ead7d6921a594f4a` | 1027 / 1029 / 1029 | 203 đạt, 0 lỗi | Nhánh chụp ảnh giao diện: sửa lỗi thanh cuộn làm khung chat lỗi khi vẽ. Bước chụp ảnh còn 4 ảnh trắng (CI vẫn xanh) |
| 8 | 09/12/2026 10:30 | `rvt/anh-giao-dien` | `2a69642` | 0.0.1 | [48281872849](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48281872849) | `AIchatREVIT-Setup-2a696426e995da652212b9ab5c8d6273214a1d75` | 1027 / 1029 / 1029 | 203 đạt, 0 lỗi | Nhánh chụp ảnh giao diện, bản cuối (32 ảnh giao diện sáng / tối) |
| 9 | 09/12/2026 10:45 | `rvt/test-tong` | `d5d8791` | 0.0.1 | [48284364637](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48284364637) | `AIchatREVIT-Setup-d5d87916800beb0602ba09d5ce9dc966b25441ad` | 1112 / 1112 / 1112 | 203 đạt, 0 lỗi | Đã qua test tổng thể (gộp giai đoạn 7 và nhánh ảnh giao diện) |
| 10 | 10/12/2026 12:40 | `rvt/test-toan-bo` | `55194ef` | 0.0.1 | [48548016174](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48548016174) | `AIchatREVIT-Setup-55194ef160bf5d5714c3b0637236a3de2c4910b3` | 3172 / 3172 / 3172 | 261 đạt, 0 lỗi | Bản thử cuối chuỗi, đã qua test toàn bộ. Hết hạn 24/12/2026 |
| 11 | 10/12/2026 17:23 | `rvt/bc-fix-trang-du-lieu` | `8d55fbf` | 0.0.1 | [48603528115](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48603528115) | đầy đủ `AIchatREVIT-Setup-8d55fbfa38484f4b5197dadb7ca329b3f8a9a191`; thử `AIchatREVIT-SetupThu-8d55fbfa38484f4b5197dadb7ca329b3f8a9a191` | 3176 / 3176 / 3176 | 505 đạt, 0 lỗi (cả hai bản) | Sửa trang dữ liệu; thêm bản THỬ không quản lý thiết bị (cài trước). Hết hạn 24/12/2026 |
| 12 | 11/12/2026 12:25 | `rvt/lv1-sau-test` (build ở repo `truongbk/AIchatREVIT-build`, commit `5ba3461`) | `ff1cc5a` | 0.0.1 | [48778603591](https://github.com/truongbk/AIchatREVIT-build/actions/runs/48778603591) (lần chạy 2) | đầy đủ `AIchatREVIT-Setup-5ba3461d20851eabb2ba181b7b8b93c76801da57` (id 16521597424); thử `AIchatREVIT-SetupThu-5ba3461d20851eabb2ba181b7b8b93c76801da57` (id 16522181214) | 4020 / 4020 / 4020 | bước thử cài (kể cả tài khoản thường) và thử cài bản thử đều đạt; chưa đếm từng điểm | Đợt 1 nâng cấp lệnh vẽ; bản `-thu` đã được dòng 13 thay. Dựng ở repo riêng tư khác vì CI của `Tieudao-dot` bị chặn thanh toán; lần chạy 1 hỏng 1 test chập chờn net48, lần 2 xanh. Artifact ở repo `truongbk`, hết hạn 25/12/2026. Chủ dự án đã nhận file .exe trực tiếp |
| 13 | 15/12/2026 | `rvt/ux2-gop-test` (build ở repo `truongbk/AIchatREVIT-build`) | `75888bb` | 0.0.1 | [49504617582](https://github.com/truongbk/AIchatREVIT-build/actions/runs/49504617582) | bản thử `AIchatREVIT-SetupThu-75888bb…` (id 16860384945); 3 027 300 byte | 4202 / 4202 / 4202 (Node 146 / 146) | chưa ghi số điểm (luồng chính không gửi) | Đợt UX 2 khung chat (13 ý); dòng 14 đã thay. Chưa thử trên Revit thật, chưa thử với Claude Code thật, chưa ký số. Hết hạn 29/12/2026 |
| 14 | 15/12/2026 | `rvt/ten-tro-ly-test` (build ở repo `truongbk/AIchatREVIT-build`) | `69168e8` | 26.12.3 | [49536709917](https://github.com/truongbk/AIchatREVIT-build/actions/runs/49536709917) | bản thử `AIchatREVIT-Setup-26.12.3-thu.exe` (artifact id 16880305868, **đã bị xoá**); 3 028 751 byte | 4238 / 4238 / 4238 (máy chủ 164) | thử cài thật đạt; chưa ghi số điểm | Trợ lý tên AIchatREVIT, màn hình giới thiệu, số phiên bản kiểu mới. Chưa thử trên Revit thật, chưa ký số |
| 15 | 22/12/2026 10:13 | `rvt/ux3-gop-test` | `90d2c6c` | 26.12.4 | [51029569562](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51029569562) | bản thử `AIchatREVIT-SetupThu-90d2c6c08304f05838f8212ebb8befbac30eea9d` (id 17533834242); 2 518 377 byte (zip) | 4450 / 4450 / 4450 (máy chủ 164 / 164) | đủ bước nặng xanh (thử cài, cài đè, gỡ, cài lại, bản thử); chưa đếm điểm | Bảng thật có nút Chép, đồng hồ trong khung chat, thanh nút gọn, lịch sử chắc hơn. Chưa thử trên Revit thật, chưa ký số. Hết hạn 05/01/2027 |
| 16 | 23/12/2026 03:17 | `rvt/ban-26-12-5-gop-test` | `74af1f0` | 26.12.5 | [51233992817](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51233992817) | bản thử `AIchatREVIT-SetupThu-74af1f0177a848cdf6b51c16d9a7a3d58c526b44` (id 17620489852); 3 764 827 byte (zip) | 5397 / 5396 / 5396 (máy chủ 164 / 164) | đủ bước nặng xanh; chưa đếm điểm | Thư mục dự án, đính kèm ảnh và Word, cửa sổ thẻ, lịch sử chắc hơn. Chép thư mục history trước khi cài. Chưa thử trên Revit thật, chưa ký số. Hết hạn 06/01/2027 |
| 17 | 23/12/2026 09:33 | `rvt/ban-26-12-6-gop-test` | `1122204` | 26.12.6 | [51294530112](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51294530112) | bản thử `AIchatREVIT-SetupThu-112220413a1326b43ebb9eb65e5ae20870728634` (id 17647314953); 3 782 570 byte (zip) | 5628 / 5628 / 5629 (máy chủ 164 / 164) | đủ bước nặng xanh; chưa đếm điểm | **Bản nên dùng: chỉ bản `-thu` (không quản lý thiết bị).** Sửa xoá cuộc làm mất bản giữ, khe tráo file, cổng nội bộ, dòng USD; thêm độ dài cuộc trò chuyện. Chép thư mục history trước khi cài. Chưa thử trên Revit thật, chưa ký số. Hết hạn 06/01/2027 |
| 18 | 24/12/2026 07:42 | `rvt/ve-shop-gop-test` | `8d720a2` | 26.12.7 | [51535943696](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51535943696) | bản thử `AIchatREVIT-SetupThu-8d720a244128216802973a9e5f4a61341c1e6224` (id 17747937216); 4 421 315 byte (zip) | 6069+3 / 6069+3 / 6070+3 | đủ bước nặng xanh; chưa đếm điểm | Bản "vẽ shop", chỉ cho chủ dự án thử, chưa đưa khách. Skill ve-shop không nằm trong bộ cài. Chưa thử trên Revit thật, chưa ký số. Hết hạn 07/01/2027 |
| 19 | 24/12/2026 17:58 | `rvt/fb-dung-thu-test` | `c489f53` | 26.12.7+c489f531 | [51637726460](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51637726460) | **không phải bộ cài:** `AIchatREVIT-addin-c489f531de11c1d6f3245665d6ae43bffa66b464-chi-2024-chua-du` (id 17790370501); 6 359 288 byte (zip) | 6290+3 (chỉ net48) | không chạy | Bản build chép tay để chủ dự án thử lại 12 lỗi trên Revit 2024. Không đưa khách. Hết hạn 07/01/2027 |
| 20 | 25/12/2026 01:43 | `rvt/fb-dung-thu-test` | `4902d53` | 26.12.7+4902d538 | [51702547153](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51702547153) | **không phải bộ cài để dùng:** `AIchatREVIT-addin-4902d53832a9acd68d4bf62a8c6e213aaa6937f6-chi-2024-chua-du` (id 17815223925); 28 725 356 byte (zip) | 6307+3 (chỉ net48) | thử cài thật (theo bàn giao); chưa đếm điểm | Thử lại lượt 2, sửa gốc S5, chỉ Revit 2024. Thay dòng 19 ở việc thử lại. Không đưa khách. Hết hạn 08/01/2027 |
| 21 | 25/12/2026 02:42 | `rvt/ban-26-12-8-gop-test` | `5121076` | 26.12.8 | [51709418778](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51709418778) | bản thử `AIchatREVIT-SetupThu-5121076b9e8f962b43498f129b7f0918180665ad` (id 17818458651); 4 448 655 byte (zip) | 6316+3 / 6318+3 / 6319+3 | đủ bước nặng xanh; chưa đếm điểm | Sửa 12 lỗi dùng thử, sửa gốc thẻ hỏi, thẻ hỏi khi đổi file, vẽ shop. Chủ dự án thử trước, chưa đưa khách. Hết hạn 08/01/2027 |
| 22 | 25/12/2026 05:47 | `rvt/ban-26-12-9-gop-test` | `ea65746` | 26.12.9 | [51732503519](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/51732503519) | bản thử `AIchatREVIT-SetupThu-ea657460c5379449217560c46e69f62d7e4c7f59` (id 17828472024); 4 451 138 byte (zip) | 6361+3 / 6363+3 / 6364+3 | đủ bước nặng xanh; chưa đếm điểm | Thêm ô Tự động. Chủ dự án thử trước trên bản sao, chưa đưa khách. Hết hạn 08/01/2027 |

## Ghi chú

- **Mọi bản đều tên file `AIchatREVIT-Setup-0.0.1.exe`**, vì số phiên bản chưa đổi (số `0.0.1` còn chờ chủ dự án duyệt;
  đề xuất `0.1.0` khi phát hành). Phân biệt các bản bằng đoạn commit ở cuối tên artifact. Cài bản sau đè lên bản trước
  được; bộ cài cập nhật luôn mọi đời Revit đã có AIchatREVIT.
- **Mỗi lần chạy CI có hai artifact chứa file cài:**
  - `AIchatREVIT-Setup-<commit>`: chỉ có file cài, khoảng 1,7–1,9 MB. Nên tải cái này.
  - `AIchatREVIT-addin-<commit>`: cả thư mục `out/` (bản add-in từng đời, kết quả kiểm), khoảng 2,8–4,7 MB. File cài nằm
    ở `installer/AIchatREVIT-Setup-0.0.1.exe` bên trong.
  - Từ dòng 3 trở đi, CI còn có artifact `AIchatREVIT-pdf-probe-<commit>` (thử tạo PDF của skill). Từ dòng 5 trở đi có
    thêm `AIchatREVIT-ui-<commit>` (ảnh giao diện, trừ dòng 6). Hai loại này không chứa file cài.
- **Chưa ký số:** khi mở file cài, Windows hiện cảnh báo SmartScreen. Lần đầu nạp add-in, Revit hiện hộp "Unsigned
  Add-In". Cách bấm qua có trong hướng dẫn cài.
- **Chỉ ghi lần chạy CI xanh.** Các lần CI đỏ, hoặc xanh trên nhánh không dựng bộ cài, không vào bảng. Nhánh không có bộ
  cài là các nhánh giai đoạn 0 → 5 trước bước gộp và nhánh máy chủ quản lý thiết bị.
- **Chưa thử trên Revit thật:** chưa bản nào được thử bằng tay trên máy có Revit. Checklist thử tay nằm ở
  `docs/checklist-gd6.md` trên nhánh của từng bản (bản mới nhất: nhánh `rvt/test-tong`).

## Cách cập nhật danh sách (cho phiên giữ file)

1. Lấy các lần chạy CI xanh: `gh api 'repos/Tieudao-dot/ClaudeREVIT/actions/runs?status=success&per_page=100'`. Lọc nhánh
   `rvt/*`.
2. Với lần chạy mới, xem artifact: `gh api repos/Tieudao-dot/ClaudeREVIT/actions/runs/<id>/artifacts`. Có
   `AIchatREVIT-Setup-<commit>` thì lần đó có bộ cài.
3. Đọc nhật ký CI: `gh api repos/Tieudao-dot/ClaudeREVIT/actions/jobs/<job_id>/logs`. Lấy các dòng `Total tests:` /
   `Passed:` (ba nền, thứ tự net48, net8, net10) và dòng `RESULT: all checks passed.` của bước thử cài. Đếm các dòng
   `ok [`, và kiểm không có dòng `FAIL [`.
4. Phiên bản lấy ở `<Version>` trong `Directory.Build.props` của commit đó.
5. Thêm dòng vào bảng, sửa mục "Bản nên dùng" nếu bản mới hơn đã qua bước test. Commit chỉ sửa tài liệu, đẩy lên
   `rvt/luu-tru-bo-cai`, rồi báo chủ dự án ngắn gọn.
